namespace Hawkynt.NativeForms.Design;

/// <summary>A resource: what the file writes for it, and where, as its own references start from there.</summary>
internal sealed record XamlResource(XamlObject Node, XamlDocument Document, string File, XamlScope Scope);

/// <summary>A place references are looked up from: the resources of an element, the application or a dictionary file, and what is around them.</summary>
internal sealed class XamlScope(XamlScope? outer) {
  private readonly Dictionary<string, XamlResource> _own = new(StringComparer.Ordinal);

  internal XamlScope? Outer => outer;
  internal List<XamlScope> Merged { get; } = [];
  internal bool Add(string key, XamlResource resource) => _own.TryAdd(key, resource);
  internal IEnumerable<XamlResource> Own => _own.Values;

  /// <summary>Finds a resource from here outwards. In a dictionary its own keys come first, then the last file it merges.</summary>
  /// <param name="key">Its key.</param>
  /// <param name="skip">Tells the resources that do not count, which are looked past.</param>
  internal XamlResource? Find(string key, Func<XamlResource, bool> skip) {
    for (var scope = this; scope is not null; scope = scope.Outer)
      if (scope.Within(key, skip) is { } found)
        return found;

    return null;
  }

  private XamlResource? Within(string key, Func<XamlResource, bool> skip) {
    if (_own.TryGetValue(key, out var own) && !skip(own))
      return own;
    for (var i = this.Merged.Count; --i >= 0;)
      if (this.Merged[i].Within(key, skip) is { } merged)
        return merged;

    return null;
  }
}

/// <summary>
/// The resources of a project (#483): of the application, of the dictionary files it and the views merge, and of the elements;
/// and what a reference to one stands for. It reads the files only, no object is made.
/// </summary>
/// <param name="read">Reads a file of the project by its path in the report, with slashes; <see langword="null"/> when there is none.</param>
/// <param name="home">The project's folder from where the paths start, with slashes; empty when that is it.</param>
/// <param name="assembly">The project's assembly, which a pack address can name.</param>
/// <param name="report">Takes what cannot be found or read.</param>
/// <param name="dialect">The project's dialect.</param>
internal sealed partial class XamlResources(Func<string, string?> read, string home, string assembly, MigrationReport report, XamlDialect dialect) {
  private readonly Dictionary<string, XamlDocument?> _documents = new(StringComparer.OrdinalIgnoreCase);
  private readonly HashSet<(string, int, string)> _reported = [];

  /// <summary>What each dictionary file reports, and how much of it was there when it was read: the rest is about values elements took.</summary>
  private readonly List<(MigrationReport Own, int Read)> _reports = [];

  /// <summary>Takes the named values the views share; without it they have plain ones.</summary>
  internal ViewConstants? Constants { get; init; }

  /// <summary>The application's resources, around every view.</summary>
  internal XamlScope Application { get; } = new(null);

  private void Report(string file, int line, string item, string detail, MigrationOutcome outcome = MigrationOutcome.NeedsAttention) {
    if (_reported.Add((file, line, item)))
      report.Add(new(file.Replace('/', Path.DirectorySeparatorChar), line, item, outcome, detail));
  }

  internal void ReadApplication(string file) {
    if (this.Document(file)?.Root is { } root)
      this.Fill(this.Application, root["Resources"], _documents[file]!, file, [file]);
  }

  /// <summary>The scope within an element: its own resources, when it has any, before those around it.</summary>
  internal XamlScope Enter(XamlObject element, XamlDocument document, string file, XamlScope outer) {
    if (element["Resources"] is not { } resources)
      return outer;

    var scope = new XamlScope(outer);
    this.Fill(scope, resources, document, file, [file]);
    return scope;
  }

  private XamlDocument? Document(string file) {
    if (_documents.TryGetValue(file, out var known))
      return known;

    XamlDocument? document = null;
    if (read(file) is { } text) {
      // What a dictionary has for templates and types of the project is not converted: only a file that cannot be read counts.
      var own = new MigrationReport();
      document = XamlDocument.Read(new StringReader(text), file.Replace('/', Path.DirectorySeparatorChar), own, dialect);
      if (document.Root is null)
        foreach (var item in own.Items)
          report.Add(item);
      _reports.Add((own, own.Items.Count));
    }

    return _documents[file] = document;
  }

  private void Fill(XamlScope scope, XamlMember? resources, XamlDocument document, string file, string[] around) {
    if (resources is null)
      return;
    if (resources.Values is [XamlObject { Type.Name: "ResourceDictionary" } dictionary] && dictionary.Directive("Key") is null)
      this.Fill(scope, dictionary, document, file, around);
    else
      this.Add(scope, resources.Values, document, file);
  }

  private void Fill(XamlScope scope, XamlObject dictionary, XamlDocument document, string file, string[] around) {
    if (dictionary.Text("Source") is { } source)
      this.Merge(scope, source, dictionary, file, around);
    foreach (var merged in dictionary["MergedDictionaries"]?.Values.OfType<XamlObject>() ?? [])
      if (merged.Text("Source") is { } from)
        this.Merge(scope, from, merged, file, around);
      else {
        var inner = new XamlScope(scope);
        this.Fill(inner, merged, document, file, around);
        scope.Merged.Add(inner);
      }

    foreach (var member in dictionary.Members.Where(static m => m.IsContent))
      this.Add(scope, member.Values, document, file);
  }

  private void Merge(XamlScope scope, string source, XamlObject from, string file, string[] around) {
    if (this.PathOf(source, file) is not { } path) {
      this.Report(file, from.Position.Line, source, "This dictionary is in another assembly. What the views take from it keeps its default; set it by hand.");
      return;
    }
    if (around.Contains(path, StringComparer.OrdinalIgnoreCase))
      return;
    if (this.Document(path) is not { } document) {
      this.Report(file, from.Position.Line, source, "The project has no such dictionary. What the views take from it keeps its default; set it by hand.");
      return;
    }
    if (document.Root is not { } root)
      return;

    // What a dictionary refers to can be in a file merged before it.
    var inner = new XamlScope(scope);
    this.Fill(inner, root, document, path, [.. around, path]);
    scope.Merged.Add(inner);
  }

  /// <summary>The file an address stands for: <c>Styles/A.xaml</c> beside the file, <c>/Styles/A.xaml</c>, <c>/Store;component/Styles/A.xaml</c> those as pack addresses, and <c>ms-appx:///Styles/A.xaml</c> of WinUI.</summary>
  /// <returns>Its path; <see langword="null"/> for another assembly.</returns>
  internal string? PathOf(string source, string file) {
    const string pack = "pack://application:,,,";
    const string packaged = "ms-appx://";
    source = Uri.UnescapeDataString(source.Trim()).Replace('\\', '/');
    if (source.StartsWith(pack, StringComparison.OrdinalIgnoreCase))
      source = source[pack.Length..];
    else if (source.StartsWith(packaged + "/", StringComparison.OrdinalIgnoreCase))
      source = source[packaged.Length..];
    else if (source.Contains("://", StringComparison.Ordinal))
      return null;

    var component = source.IndexOf(";component/", StringComparison.OrdinalIgnoreCase);
    var isRooted = source.StartsWith('/') || component >= 0;
    if (component >= 0) {
      if (!source[..component].Trim('/').Split(';')[0].Equals(assembly, StringComparison.OrdinalIgnoreCase))
        return null;
      source = source[(component + ";component/".Length)..];
    }

    var parts = new List<string>(isRooted ? home.Split('/', StringSplitOptions.RemoveEmptyEntries) : file.Replace('\\', '/').Split('/')[..^1]);
    foreach (var part in source.Split('/', StringSplitOptions.RemoveEmptyEntries))
      if (part == "..") {
        if (parts.Count > 0)
          parts.RemoveAt(parts.Count - 1);
      } else if (part != ".")
        parts.Add(part);
    return string.Join('/', parts);
  }

  private void Add(XamlScope scope, IEnumerable<XamlValue> values, XamlDocument document, string file) {
    foreach (var node in values.OfType<XamlObject>()) {
      this.Count(node, file);
      if (this.KeyOf(node) is { } key && !scope.Add(key, new(node, document, file, scope)))
        this.Report(file, node.Position.Line, key, "The key is there twice in one dictionary; the first one counts.");
    }
  }

  /// <summary>The key a resource is found by: the one it is given, else the type a style is for.</summary>
  private string? KeyOf(XamlObject node)
    => node.Directive("Key") is { Value: { } key } ? this.KeyOf(key, node)
      : node.Type.Name == "Style" && this.TargetOf(node) is { } target ? this.KeyOf(target) : node.Directive("Name")?.Text;

  private string? KeyOf(XamlValue key, XamlObject at) => key switch {
    XamlText text => text.Text,
    XamlObject { Type.Name: "Type" } type => Argument(type, "TypeName") is XamlText name && at.TypeNamed(name.Text) is { } named ? this.KeyOf(named) : null,
    XamlObject { Type.Name: "Static" } constant => Argument(constant, "Member") is XamlText member ? "static " + member.Text : null,
    _ => null,
  };

  private string KeyOf(XamlTypeName type) => "type " + (dialect.IsOwn(type.Namespace) ? type.Name : (type.ClrNamespace ?? type.Namespace) + ":" + type.Name);

  /// <summary>What an extension is given: its first argument, by name or without one.</summary>
  private static XamlValue? Argument(XamlObject extension, string name) => (extension[name] ?? extension.Members.Find(static m => m.IsArgument) ?? extension.Content)?.Value;

  /// <summary>The type a style is for.</summary>
  private XamlTypeName? TargetOf(XamlObject style) => style["TargetType"]?.Value switch {
    XamlText text => style.TypeNamed(text.Text),
    XamlObject { Type.Name: "Type" } type when Argument(type, "TypeName") is XamlText name => style.TypeNamed(name.Text),
    _ => null,
  };

  /// <summary>Finds what a reference names, and reports one that names nothing.</summary>
  /// <param name="reference"><c>{StaticResource …}</c> or <c>{DynamicResource …}</c>.</param>
  /// <param name="at">The object with the reference.</param>
  /// <param name="file">The file it is in.</param>
  /// <param name="scope">Where it is.</param>
  /// <param name="within">What the reference is part of, which it cannot name.</param>
  /// <param name="isReported">Whether the report has it as missing.</param>
  private XamlResource? Find(XamlObject reference, XamlObject at, string file, XamlScope scope, IReadOnlyCollection<XamlObject> within, out bool isReported) {
    isReported = false;
    if (Argument(reference, "ResourceKey") is not { } written || this.KeyOf(written, at) is not { } key)
      return null;

    // WPF reads a file from its start: a static reference knows only what is written before it.
    XamlResource? later = null;
    var isStatic = reference.Type.Name == "StaticResource";
    var found = scope.Find(key, candidate => {
      if (within.Contains(candidate.Node))
        return true;
      if (!isStatic || candidate.File != file || Before(candidate.Node.Position, reference.Position))
        return false;
      later ??= candidate;
      return true;
    });
    if (found is not null && !isStatic)
      _dynamic.TryAdd(key, (file, reference.Position.Line));
    // Without a style of the project, a type's own is the framework's, and constants and the colours of the theme are the system's.
    isReported = found is null && !key.StartsWith("type ", StringComparison.Ordinal) && !key.StartsWith("static ", StringComparison.Ordinal) && ThemeColour(reference) is null;
    if (isReported)
      this.Report(file, reference.Position.Line, key, later is null
        ? "No resource of the project has this key. The value keeps its default; set it by hand."
        : $"It is used before its definition in line {later.Node.Position.Line}, which WPF does not find either. Move the definition up, or set the value by hand.");
    return found;
  }

  /// <summary>Whether the application has a resource, so that all views share it.</summary>
  internal bool IsShared(XamlObject resource) {
    return Has(this.Application);

    bool Has(XamlScope scope) => scope.Own.Any(r => r.Node == resource) || scope.Merged.Exists(Has);
  }

  private static bool IsReference(XamlObject node) => node is { Form: XamlForm.Extension, Type.Name: "StaticResource" or "DynamicResource" or "ThemeResource" };

  private static bool Before(XamlPosition a, XamlPosition b) => a.Line < b.Line || a.Line == b.Line && a.Column < b.Column;

  /// <summary>What a value stands for: a reference followed to its resource, and a solid brush, a colour, a number or a text as its text.</summary>
  /// <param name="value">The value to follow.</param>
  /// <param name="at">The object the value is set on.</param>
  /// <param name="file">The file the value is in.</param>
  /// <param name="scope">The resources in reach of it.</param>
  /// <param name="from">Takes the resources on the way, the one the value names first.</param>
  /// <returns>A text, an object that is none of these, or <see langword="null"/> for a reference that names nothing.</returns>
  internal XamlValue? Resolve(XamlValue value, XamlObject at, string file, XamlScope scope, List<XamlResource>? from = null) {
    var within = new List<XamlObject>();
    for (;;) {
      if (value is not XamlObject node)
        return value;
      if (node.Form == XamlForm.Extension) {
        if (!IsReference(node))
          return value;
        if (this.Find(node, at, file, scope, within, out var isReported) is not { } found)
          return isReported ? null : value;
        (value, at, file, scope) = (found.Node, found.Node, found.File, found.Scope);
        within.Add(found.Node);
        from?.Add(found);
        continue;
      }
      if (SolidColour(node) is { } color) {
        value = color;
        continue;
      }

      return PlainText(node) is { } text ? new XamlText(node.Position, text) : node;
    }
  }

  /// <summary>The colour of a brush of one colour. A brush that lets something through is none.</summary>
  private static XamlValue? SolidColour(XamlObject node)
    => node.Type.Name == "SolidColorBrush" && node["Opacity"] is null or { Text: "1" } ? (node["Color"] ?? node.Content)?.Value : null;

  /// <summary>The text of <c>&lt;Thickness>4&lt;/Thickness></c> or <c>&lt;sys:Double>12&lt;/sys:Double></c>, which have nothing else.</summary>
  private static string? PlainText(XamlObject node)
    => node.Members.Where(static m => m.Kind != XamlMemberKind.Directive).ToArray() is [{ IsContent: true, Text: { } text }] ? text : null;
}
