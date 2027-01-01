using System.Collections.Immutable;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A XAML file as a model of its objects, members and values, for the WPF, WinUI and MAUI imports (#479). It is data only:
/// no type is loaded, no object created and no extension evaluated. <c>docs/designer.md</c> ("The XAML model") specifies it.
/// </summary>
internal sealed class XamlDocument {
  /// <summary>How deep elements may nest.</summary>
  internal const int MaxDepth = 150;

  private readonly string _path;
  private readonly MigrationReport _report;
  private readonly HashSet<XamlMember> _refused = [];

  internal XamlDialect Dialect { get; private set; } = XamlDialect.Wpf;

  /// <summary>The root object; <see langword="null"/> when the file is not well-formed, which the report then says.</summary>
  internal XamlObject? Root { get; private set; }

  private XamlDocument(string path, MigrationReport report) => (_path, _report) = (path, report);

  /// <summary>The file's name for the report.</summary>
  internal string Path => _path;

  /// <summary>Reads a file.</summary>
  /// <param name="reader">Its text.</param>
  /// <param name="path">Its name for the report.</param>
  /// <param name="report">Takes what cannot be read, with its line.</param>
  /// <param name="dialect">The dialect the project uses; without one the root decides.</param>
  internal static XamlDocument Read(TextReader reader, string path, MigrationReport report, XamlDialect? dialect = null) {
    var result = new XamlDocument(path, report);
    XElement root;
    try {
      using var xml = XmlReader.Create(reader, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
      root = XDocument.Load(xml, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace).Root!;
    } catch (XmlException e) {
      result.Report(Math.Max(1, e.LineNumber), System.IO.Path.GetFileName(path), $"The file cannot be read as XML: {e.Message}");
      return result;
    }

    // A MAUI project has WinUI files too, for its Windows head.
    var isForeign = dialect is null || !dialect.IsOwn(root.GetDefaultNamespace().NamespaceName);
    result.Dialect = !isForeign ? dialect! : XamlDialect.Of(root.Name.LocalName, [.. root.Attributes().Where(a => a.IsNamespaceDeclaration).Select(a => a.Value), root.Name.NamespaceName]);
    result.Root = result.Object(root, new(ImmutableHashSet<string>.Empty, ImmutableHashSet<XName>.Empty, false), 1, isData: false);
    return result;
  }

  /// <summary>The value of a member as its type has it: a value of <see cref="XamlValues"/>, a text, or the object the file writes.</summary>
  /// <param name="target">The object with the member.</param>
  /// <param name="member">The member's name.</param>
  /// <param name="owner">The type that attaches it, for an attached one.</param>
  /// <returns><see langword="null"/> when the member is not set, or when its type does not take the text, which the report then says.</returns>
  internal object? Value(XamlObject target, string member, string? owner = null) {
    if ((owner is null ? target[member] : target.Attached(owner, member)) is not { Value: { } value } found)
      return null;
    return this.Value(target.Type, member, owner, found, value);
  }

  /// <summary>A value as the type of a member has it, wherever it is written: at the element, or in a style or resource.</summary>
  /// <param name="target">The type of the element.</param>
  /// <param name="member">The member's name.</param>
  /// <param name="owner">The type that attaches it, for an attached one.</param>
  /// <param name="written">Where the value comes from; one that its type does not take is reported once for it.</param>
  /// <param name="value">The value.</param>
  internal object? Value(XamlTypeName target, string member, string? owner, XamlMember written, XamlValue value) {
    if (value is not XamlText text)
      return value;

    var type = owner is null ? this.Dialect.Find(target)?.Property(member) : this.Dialect.Find(owner)?.Attached(member) ?? this.Dialect.Find(owner)?.Property(member);
    if (type is null)
      return text.Text;

    var result = this.Dialect == XamlDialect.Maui ? MauiValue(owner, member, text.Text) : null;
    result ??= XamlValues.Convert(type, text.Text, this.Dialect);
    if (result is null && _refused.Add(written))
      this.Report((value == written.Value ? text.Position : written.Position).Line, $"{owner ?? target.Name}.{member}", $"\"{text.Text}\" is not a {type.TrimEnd('?')}. Set the value by hand.");
    return result;
  }

  /// <summary>The members to which MAUI gives a converter of their own: the named font sizes, and bounds with <c>AutoSize</c>.</summary>
  private static object? MauiValue(string? owner, string member, string text) => (owner, member) switch {
    (null, "FontSize") when text.Trim() is "Default" or "Micro" or "Small" or "Medium" or "Large" or "Body" or "Header" or "Title" or "Subtitle" or "Caption"
      => new XamlEnum("NamedSize", [text.Trim()]),
    ("AbsoluteLayout", "LayoutBounds") => XamlValues.Bounds(text),
    _ => null,
  };

  private void Report(int line, string item, string detail) => _report.Add(new(_path, line, item, MigrationOutcome.NeedsAttention, detail));

  private static XamlPosition PositionOf(IXmlLineInfo node) => new(node.LineNumber, node.LinePosition);

  /// <summary>What <c>mc:Ignorable</c> and <c>mc:ProcessContent</c> say, and <c>xml:space</c>, for an element and what is in it.</summary>
  private sealed record Scope(ImmutableHashSet<string> Ignorable, ImmutableHashSet<XName> ProcessContent, bool KeepSpace);

  private Scope Enter(XElement element, Scope scope) {
    foreach (var attribute in element.Attributes()) {
      if (attribute.Name == XNamespace.Xml + "space")
        scope = scope with { KeepSpace = attribute.Value == "preserve" };
      if (attribute.Name.NamespaceName != XamlDialect.Compatibility)
        continue;

      var names = attribute.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
      switch (attribute.Name.LocalName) {
        case "Ignorable":
          scope = scope with { Ignorable = scope.Ignorable.Union(names.Select(n => Resolve(element, n)).OfType<string>()) };
          break;
        case "ProcessContent":
          scope = scope with {
            ProcessContent = scope.ProcessContent.Union(names.Select(n => n.Split(':')).Where(n => n.Length == 2)
              .Select(n => (Space: Resolve(element, n[0]), Name: n[1])).Where(n => n.Space is not null).Select(n => XName.Get(n.Name == "*" ? "_all" : n.Name, n.Space!))),
          };
          break;
        case "MustUnderstand":
          foreach (var name in names)
            if (Resolve(element, name) is not { } space || !this.Dialect.Understands(Canonical(space)))
              this.Report(PositionOf(attribute).Line, "mc:MustUnderstand", $"The file needs a reader that knows the namespace {name} ({Resolve(element, name)}).");
          break;
      }
    }

    return scope;
  }

  /// <summary>The namespace of a prefix at an element, the default one for none; <see langword="null"/> for an unknown prefix.</summary>
  private static string? Resolve(XElement element, string prefix)
    => prefix.Length == 0 ? element.GetDefaultNamespace().NamespaceName : prefix == "xml" ? XNamespace.Xml.NamespaceName : Prefix(element, prefix);

  private static string? Prefix(XElement element, string prefix) {
    try {
      XmlConvert.VerifyNCName(prefix);
    } catch (XmlException) {
      return null;
    }

    return element.GetNamespaceOfPrefix(prefix)?.NamespaceName is { } space ? Canonical(space) : null;
  }

  /// <summary>A WinUI namespace without its condition (<c>…?IsApiContractPresent(…)</c>): the import takes the newest system.</summary>
  private static string Canonical(string space) => space.EndsWith(')') && space.IndexOf('?') is > 0 and var at ? space[..at] : space;

  /// <summary>Whether a name is one to keep apart: of the design-time namespace, of an ignorable one that is not known, or for older systems only.</summary>
  private bool IsApart(string space, Scope scope)
    => space is "http://schemas.microsoft.com/expression/blend/2008" or "http://xamarin.com/schemas/2014/forms/design" or "http://schemas.microsoft.com/dotnet/2021/maui/design"
      // Whether brushes are frozen, which only WPF's own objects need.
        or "http://schemas.microsoft.com/winfx/2006/xaml/presentation/options"
      || space.Contains("NotPresent(", StringComparison.Ordinal)
      || scope.Ignorable.Contains(space) && !this.Dialect.Understands(Canonical(space));

  private XamlTypeName TypeOf(XElement element) => new(Canonical(element.Name.NamespaceName), element.Name.LocalName);

  /// <summary>Reads an element with its members and what is in it.</summary>
  /// <param name="element">The element.</param>
  /// <param name="outer">What applies around it.</param>
  /// <param name="depth">How deep it is; the root is at 1.</param>
  /// <param name="isData">Whether the names in it are not the framework's: a design-time element, or the XML in an <c>x:XData</c>.</param>
  private XamlObject Object(XElement element, Scope outer, int depth, bool isData) {
    var scope = this.Enter(element, outer);
    var name = this.TypeOf(element);
    if (XamlDialect.IsLanguage(name.Namespace) && name.Name.EndsWith("Extension", StringComparison.Ordinal))
      name = name with { Name = name.Name[..^"Extension".Length] };
    if (element.Attributes().FirstOrDefault(a => XamlDialect.IsLanguage(a.Name.NamespaceName) && a.Name.LocalName == "TypeArguments") is { } generic) {
      var arguments = XamlTypeNames.Parse(generic.Value, p => Resolve(element, p));
      if (arguments.Count == 0)
        this.Report(PositionOf(generic).Line, name.Name + ".x:TypeArguments", $"\"{generic.Value}\" is not a list of types.");
      name = name with { Arguments = arguments };
    }

    var result = new XamlObject(PositionOf(element), name, XamlForm.Element, p => Resolve(element, p));
    isData |= name.Name is "XData" or "Code" && XamlDialect.IsLanguage(name.Namespace);
    var known = isData || this.Dialect.Knows(name);
    if (!known)
      this.Report(result.Position.Line, name.Name, $"{this.Dialect.Name} has no {name.Name}{(name.Namespace.Length == 0 || this.Dialect.IsOwn(name.Namespace) ? "" : $" in {name.Namespace}")} that the import knows. It is kept with what is in it.");

    foreach (var attribute in element.Attributes())
      this.Attribute(result, element, attribute, scope, known && !isData);

    if (depth == MaxDepth && this.Nodes(element, scope).Any(n => n.Node is XElement)) {
      this.Report(result.Position.Line, name.Name, $"Elements nest deeper than {MaxDepth} levels; what is in this one is left out.");
      return result;
    }

    this.Children(result, element, scope, depth, known && !isData, isData);
    return result;
  }

  private void Attribute(XamlObject target, XElement element, XAttribute attribute, Scope scope, bool check) {
    var space = attribute.Name.NamespaceName;
    if (attribute.IsNamespaceDeclaration || space == XamlDialect.Compatibility || XamlDialect.IsLanguage(space) && attribute.Name.LocalName == "TypeArguments")
      return;

    var apart = this.IsApart(space, scope);
    var member = this.Member(target, element, attribute.Name, PositionOf(attribute), check && !apart);
    member.Values.Add(this.AttributeValue(target, element, member, attribute.Value, !apart));
    if (apart)
      target.Apart.Members.Add(member);
    else
      this.Add(target, member);
  }

  private XamlValue AttributeValue(XamlObject target, XElement element, XamlMember member, string text, bool check) {
    // Line breaks survive only as character references; WPF drops the carriage returns among them.
    text = text.Replace("\r", "", StringComparison.Ordinal);
    if (!text.StartsWith('{'))
      return new XamlText(member.Position, text);
    if (text.StartsWith("{}", StringComparison.Ordinal))
      return new XamlText(member.Position, text[2..]);

    var extension = new XamlExtensionReader(text, member.Position, this.Dialect, p => Resolve(element, p)).Read(out var error);
    if (extension is null) {
      this.Report(member.Position.Line, ItemOf(target, member), $"{text} is not a markup extension: {error}.");
      return new XamlText(member.Position, text);
    }

    if (check)
      this.CheckExtension(extension);
    return extension;
  }

  private void CheckExtension(XamlObject extension) {
    if (!this.Dialect.Knows(extension.Type))
      this.Report(extension.Position.Line, $"{{{extension.Type.Name}}}", $"{this.Dialect.Name} has no markup extension {extension.Type.Name} that the import knows. It is kept with its arguments.");
    foreach (var value in extension.Members.SelectMany(m => m.Values).OfType<XamlObject>())
      this.CheckExtension(value);
  }

  private static string ItemOf(XamlObject target, XamlMember member) => member.Kind switch {
    XamlMemberKind.Attached => $"{member.Owner!.Name}.{member.Name}",
    XamlMemberKind.Directive => $"{target.Type.Name}.x:{member.Name}",
    _ => $"{target.Type.Name}.{member.Name}",
  };

  /// <summary>The member a name stands for at an object, without its values.</summary>
  private XamlMember Member(XamlObject target, XElement element, XName name, XamlPosition position, bool check) {
    var space = Canonical(name.NamespaceName);
    if (XamlDialect.IsLanguage(space) || space == XNamespace.Xml.NamespaceName)
      return new(position, XamlMemberKind.Directive, null, name.LocalName);

    var dot = name.LocalName.LastIndexOf('.');
    if (dot < 0) {
      var member = new XamlMember(position, XamlMemberKind.Own, null, name.LocalName);
      if (check && (space.Length > 0 && space != target.Type.Namespace
          || this.Dialect.Find(target.Type) is { Item: null } type && type.Property(member.Name) is null && type.Attached(member.Name) is null && !type.HasEvent(member.Name) && !IsNameOf(type, member.Name)))
        this.Report(position.Line, ItemOf(target, member), $"{this.Dialect.Name}'s {target.Type.Name} has no {member.Name} that the import knows. It is kept as written.");
      return member;
    }

    var owner = new XamlTypeName(name.NamespaceName.Length == 0 ? Resolve(element, "")! : space, name.LocalName[..dot]);
    var own = name.LocalName[(dot + 1)..];
    var info = this.Dialect.Find(owner);
    // Grid.Row on a grid within a grid is the outer grid's, not its own.
    if (owner.Name == target.Type.Name && owner.Namespace == target.Type.Namespace && (info?.Attached(own) is null || info.Property(own) is not null)
        || info is not null && info.Attached(own) is null && this.Dialect.Find(target.Type)?.Bases.Contains(info) == true)
      return new(position, XamlMemberKind.Own, null, own);

    var attached = new XamlMember(position, XamlMemberKind.Attached, owner, own);
    if (check && (info is null ? !this.Dialect.Knows(owner) : info.Attached(own) is null && info.Property(own) is null && !info.HasEvent(own)))
      this.Report(position.Line, ItemOf(target, attached), $"{this.Dialect.Name} has no {owner.Name}.{own} that the import knows. It is kept as written.");
    return attached;
  }

  /// <summary>Every framework takes a <c>Name</c> where it takes an <c>x:Name</c>, also where the type declares none.</summary>
  private static bool IsNameOf(XamlTypeInfo type, string member) => member == "Name" && type.Bases.Last().Values is null;

  /// <summary>Adds a member; a second one of the same name keeps the values of both.</summary>
  private void Add(XamlObject target, XamlMember member, int at = -1) {
    if (target.Members.Find(m => m.Kind == member.Kind && m.Name == member.Name && m.Owner == member.Owner) is { } earlier) {
      this.Report(member.Position.Line, ItemOf(target, member), "It is set twice. Keep one of the values.");
      earlier.Values.AddRange(member.Values);
      earlier.IsContent |= member.IsContent;
    } else if (at < 0)
      target.Members.Add(member);
    else
      target.Members.Insert(at, member);
  }

  /// <summary>What is in an element after markup compatibility: the choices that count, and no compatibility elements.</summary>
  private IEnumerable<(XNode Node, Scope Scope, bool IsApart)> Nodes(XElement parent, Scope scope) {
    foreach (var node in parent.Nodes()) {
      if (node is not XElement element) {
        if (node is XText)
          yield return (node, scope, false);
        continue;
      }

      var space = element.Name.NamespaceName;
      if (space == XamlDialect.Compatibility) {
        var inner = this.Enter(element, scope);
        if (element.Name.LocalName != "AlternateContent") {
          this.Report(PositionOf(element).Line, "mc:" + element.Name.LocalName, "It is not within an mc:AlternateContent and is left out.");
          continue;
        }

        var choice = element.Elements().FirstOrDefault(e => e.Name.NamespaceName == XamlDialect.Compatibility
          && (e.Name.LocalName == "Fallback" || e.Name.LocalName == "Choice" && this.Holds(e)));
        if (choice is not null)
          foreach (var chosen in this.Nodes(choice, this.Enter(choice, inner)))
            yield return chosen;
        continue;
      }

      var apart = this.IsApart(space, scope);
      if (apart && (scope.ProcessContent.Contains(element.Name) || scope.ProcessContent.Contains(XName.Get("_all", space)))) {
        foreach (var kept in this.Nodes(element, this.Enter(element, scope)))
          yield return kept;
        continue;
      }

      yield return (element, scope, apart);
    }
  }

  private bool Holds(XElement choice)
    => choice.Attribute("Requires")?.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } names
      && names.All(n => Resolve(choice, n) is { } space && this.Dialect.Understands(space));

  private void Children(XamlObject target, XElement element, Scope scope, int depth, bool check, bool isData) {
    var content = new List<(XNode Node, Scope Scope)>();
    var at = -1;
    foreach (var (node, inner, apart) in this.Nodes(element, scope)) {
      if (node is XElement child && (child.Name.LocalName.Contains('.') || IsDirective(child))) {
        var member = this.Member(target, element, child.Name, PositionOf(child), check && !apart);
        foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration && a.Name.Namespace != XNamespace.Xml && a.Name.NamespaceName != XamlDialect.Compatibility))
          this.Report(PositionOf(attribute).Line, ItemOf(target, member), $"A property element takes no attribute; {attribute.Name.LocalName} is left out.");
        var type = this.TypeOfMember(target, member);
        var values = this.Nodes(child, this.Enter(child, inner)).ToArray();
        target.Apart.Objects.AddRange(values.Where(n => n.IsApart).Select(n => this.Object((XElement)n.Node, n.Scope, depth + 1, isData: true)));
        this.Fill(member, [.. values.Where(n => !n.IsApart).Select(n => (n.Node, n.Scope))], this.Enter(child, inner), type, depth, target, isData || apart);
        if (apart)
          target.Apart.Members.Add(member);
        else
          this.Add(target, member);
      } else if (apart)
        target.Apart.Objects.Add(this.Object((XElement)node, inner, depth + 1, isData: true));
      else {
        content.Add((node, inner));
        if (at < 0 && (node is XElement || !XamlWhitespace.IsSpace(((XText)node).Value)))
          at = target.Members.Count;
      }
    }

    if (content.Count == 0)
      return;

    var info = this.Dialect.Find(target.Type);
    var isArray = XamlDialect.IsLanguage(target.Type.Namespace) && target.Type.Name == "Array";
    var first = PositionOf(content[0].Node);
    var name = isArray ? "Items" : info?.Content is { } property ? property : info?.Item is not null || target.Type.Name == "ResourceDictionary" && info is not null ? XamlMember.Items
      : info is not null && content.TrueForAll(c => c.Node is XText) ? XamlMember.Initialization : XamlMember.Unknown;
    var implicitMember = new XamlMember(first, XamlMemberKind.Own, null, name) { IsContent = true };
    this.Fill(implicitMember, content, scope, name.StartsWith('_') ? info : this.TypeOfMember(target, implicitMember), depth, target, isData);
    if (implicitMember.Values.Count == 0)
      return;

    if (name == XamlMember.Unknown && info is not null && check)
      this.Report(implicitMember.Values[0].Position.Line, target.Type.Name, $"{this.Dialect.Name}'s {target.Type.Name} takes no content. It is kept with what is in it.");
    this.Add(target, implicitMember, Math.Min(at, target.Members.Count));
  }

  private static bool IsDirective(XElement element)
    => XamlDialect.IsLanguage(element.Name.NamespaceName) && element.Name.LocalName is "Key" or "Name" or "Uid" or "Class" or "Subclass" or "ClassModifier"
      or "FieldModifier" or "Shared" or "Arguments" or "FactoryMethod" or "Members" or "DataType";

  private XamlTypeInfo? TypeOfMember(XamlObject target, XamlMember member) {
    var owner = member.Kind == XamlMemberKind.Attached ? this.Dialect.Find(member.Owner!) : this.Dialect.Find(target.Type);
    return (owner?.Property(member.Name) ?? owner?.Attached(member.Name)) is { } type ? this.Dialect.Find(type.TrimEnd('?')) : null;
  }

  /// <summary>Reads the values among nodes, with the whitespace rules of the collection they go to.</summary>
  private void Fill(XamlMember member, List<(XNode Node, Scope Scope)> nodes, Scope scope, XamlTypeInfo? type, int depth, XamlObject target, bool isData) {
    for (var i = 0; i < nodes.Count; ++i) {
      if (nodes[i].Node is XElement element) {
        member.Values.Add(this.Object(element, nodes[i].Scope, depth + 1, isData));
        continue;
      }

      // A comment between two texts splits them in the file only.
      var start = i;
      var text = new StringBuilder();
      for (; i < nodes.Count && nodes[i].Node is XText part; ++i)
        text.Append(this.Dialect == XamlDialect.Maui ? part.Value.Trim() : part.Value);
      --i;
      if (this.Text(text.ToString(), scope, type, start == 0 ? null : nodes[start - 1].Node as XElement, i + 1 == nodes.Count ? null : nodes[i + 1].Node as XElement) is not { Length: > 0 } value)
        continue;

      var position = PositionOf((XText)nodes[start].Node);
      if (type?.Wrapper is { } wrapper) {
        var run = new XamlObject(position, target.Type with { Name = wrapper, Arguments = [] }, XamlForm.Implicit, target.Resolve);
        var content = new XamlMember(position, XamlMemberKind.Own, null, "Text");
        content.Values.Add(new XamlText(position, value));
        run.Members.Add(content);
        member.Values.Add(run);
      } else
        member.Values.Add(new XamlText(position, value));
    }
  }

  private string Text(string text, Scope scope, XamlTypeInfo? type, XElement? before, XElement? after) {
    if (this.Dialect == XamlDialect.Maui)
      return text;

    var isSpace = XamlWhitespace.IsSpace(text);
    var keeps = type?.KeepsSpace == true;
    if (scope.KeepSpace)
      return isSpace && !keeps ? "" : text;

    var result = XamlWhitespace.Collapse(text);
    if (before is null || this.Trims(before))
      result = result.TrimStart(' ');
    if (after is null || this.Trims(after))
      result = result.TrimEnd(' ');
    return isSpace && !keeps ? "" : result;
  }

  private bool Trims(XElement element) => this.Dialect.Find(this.TypeOf(element))?.Trims == true;
}
