namespace Hawkynt.NativeForms.Design;

/// <summary>A setter of a style: what it sets, and which kinds of element did not take it.</summary>
/// <param name="Member">The member, <c>Owner.Member</c> for an attached one.</param>
/// <param name="Node">The setter in the file.</param>
/// <param name="Style">The style that has it.</param>
internal sealed record XamlSetter(string Member, XamlObject Node, XamlResource Style) {
  internal XamlMember? Written => this.Node["Value"] ?? this.Node.Content;

  /// <summary>The kinds of element that have the setter and do nothing with it.</summary>
  internal SortedSet<string> Missed { get; } = new(StringComparer.Ordinal);
}

/// <summary>What a setter gives an element.</summary>
/// <param name="Setter">The setter.</param>
/// <param name="Value">The value by the member's type; an object that is no such value, as a gradient; <see langword="null"/> when there is none.</param>
/// <param name="Text">The text it is made of.</param>
/// <param name="From">The resources it comes from, the one the setter names first.</param>
internal sealed record XamlStyled(XamlSetter Setter, object? Value, string? Text, IReadOnlyList<XamlResource> From);

/// <summary>A style with those it is based on: for each member the setter that counts.</summary>
internal sealed class XamlStyle(XamlResources resources, IReadOnlyDictionary<string, XamlSetter> setters) {
  internal IReadOnlyDictionary<string, XamlSetter> Setters => setters;

  /// <summary>What the style sets a member of an element to; <see langword="null"/> when it does not.</summary>
  internal XamlStyled? Value(string member, XamlTypeName type) => setters.TryGetValue(member, out var setter) ? resources.ValueOf(setter, type) : null;
}

internal sealed partial class XamlResources {
  private readonly Dictionary<XamlObject, XamlStyle> _styles = new(ReferenceEqualityComparer.Instance);
  private readonly List<XamlSetter> _setters = [];

  /// <summary>How many styles of the project elements have.</summary>
  internal int StyleCount => _styles.Count;

  /// <summary>How many elements have a style.</summary>
  internal int StyledCount { get; private set; }

  /// <summary>The style of an element: the one it names, else the one for exactly its type, as WPF looks for it.</summary>
  /// <param name="element">The element.</param>
  /// <param name="document">Its file.</param>
  /// <param name="scope">Where it is, its own resources among them.</param>
  internal XamlStyle? Style(XamlObject element, XamlDocument document, XamlScope scope) {
    XamlResource? found;
    if (element["Style"] is { } member) {
      var isReported = false;
      found = member.Value switch {
        XamlObject reference when IsReference(reference) => this.Find(reference, element, document.Path, scope, [], out isReported),
        XamlObject { Form: XamlForm.Element, Type.Name: "Style" } own => new(own, document, document.Path, scope),
        _ => null,
      };
      if (found is null) {
        // A type's own style is the framework's, which the control has.
        if (member.Value is not XamlObject { Type.Name: "Null" } && !isReported && !(member.Value is XamlObject named && IsReference(named) && Argument(named, "ResourceKey") is XamlObject { Type.Name: "Type" }))
          this.Report(document.Path, member.Position.Line, "Style", $"Recreate the style {(member.Value as XamlObject)?.Source ?? "in the original view"}.");
        return null;
      }
      if (found.Node.Type.Name != "Style" || this.TargetOf(found.Node) is { } target && dialect.Find(target) is { } info && dialect.Find(element.Type) is { } type && !type.Bases.Contains(info)) {
        this.Report(document.Path, member.Position.Line, "Style", $"The style is not one for a {element.Type.Name}; WPF refuses it.");
        return null;
      }
    } else if ((found = scope.Find(this.KeyOf(ClassOf(element) ?? element.Type), static r => r.Node.Type.Name != "Style")) is null)
      return null;

    ++this.StyledCount;
    if (_styles.TryGetValue(found.Node, out var known))
      return known;

    var setters = new Dictionary<string, XamlSetter>(StringComparer.Ordinal);
    this.Collect(found, setters, []);
    return _styles[found.Node] = new(this, setters);
  }

  /// <summary>The class a view declares: WPF looks for the style of <c>MainWindow</c>, not of <c>Window</c>.</summary>
  private static XamlTypeName? ClassOf(XamlObject element)
    => element.Directive("Class")?.Text is { } name && name.LastIndexOf('.') is var dot ? new("clr-namespace:" + (dot < 0 ? "" : name[..dot]), name[(dot + 1)..]) : null;

  /// <summary>Takes the setters of a style after those of the style it is based on.</summary>
  private void Collect(XamlResource style, Dictionary<string, XamlSetter> setters, List<XamlObject> derived) {
    derived.Add(style.Node);
    if (style.Node["BasedOn"]?.Value is XamlObject based && IsReference(based)
        && this.Find(based, style.Node, style.File, style.Scope, derived, out _) is { Node.Type.Name: "Style" } parent)
      this.Collect(parent, setters, derived);

    if (style.Node["Triggers"] is { } triggers)
      this.Report(style.File, triggers.Position.Line, "Style.Triggers", $"The triggers of the style are not converted (#{WpfMapping.Default.AreaOf(["TriggerBase"]).Issue}). Its setters are.");
    foreach (var node in (style.Node["Setters"]?.Values ?? []).OfType<XamlObject>())
      if (node.Type.Name != "Setter")
        this.Report(style.File, node.Position.Line, node.Type.Name, "Not converted. Attach the handler to the elements with this style.");
      else if (node.Text("Property") is { } property) {
        var setter = new XamlSetter(this.MemberOf(property.Trim()), node, style);
        _setters.Add(setter);
        setters[setter.Member] = setter;
      }
  }

  /// <summary><c>Margin</c> for <c>Control.Margin</c>, but <c>Grid.Row</c> for what a type attaches to others.</summary>
  private string MemberOf(string property) {
    if (property.LastIndexOf('.') is not (> 0 and var dot))
      return property;

    var (owner, name) = (property[..dot].Split(':')[^1], property[(dot + 1)..]);
    return dialect.Find(owner) is { } info && info.Attached(name) is not null && info.Property(name) is null ? $"{owner}.{name}" : name;
  }

  /// <summary>The value of a setter on an element of a type.</summary>
  internal XamlStyled ValueOf(XamlSetter setter, XamlTypeName type) {
    var from = new List<XamlResource>();
    if (setter.Written?.Value is not { } written || this.Resolve(written, setter.Node, setter.Style.File, setter.Style.Scope, from) is not { } value)
      return new(setter, null, null, []);

    var dot = setter.Member.IndexOf('.');
    return new(setter, setter.Style.Document.Value(type, setter.Member[(dot + 1)..], dot < 0 ? null : setter.Member[..dot], setter.Written, value), (value as XamlText)?.Text, from);
  }
}
