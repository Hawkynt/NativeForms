using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>One grid row or column definition with its length, pixel bounds and optional shared-size group.</summary>
internal readonly record struct XamlTrack(XamlGridLength Length, int MinimumSize = 0, int MaximumSize = 0, string? SharedSizeGroup = null) {
  /// <summary>The element that defines it, when it is one.</summary>
  internal ViewElement? Definition { get; init; }
}

/// <summary>An element of a view as the conversion asks for it: of XAML, on the XAML model, or of a WebForms page.</summary>
internal abstract class ViewElement(string kind, int line) {
  internal string Kind => kind;
  internal int Line => line;

  /// <summary>The elements in it, without those that only have its text.</summary>
  internal abstract IReadOnlyList<ViewElement> Children { get; }

  /// <summary>Its place in a grid.</summary>
  internal (int Row, int Column, int RowSpan, int ColumnSpan) Cell { get; set; } = (0, 0, 1, 1);

  /// <summary>The literal value of a member; <see langword="null"/> when it is not set or not a literal.</summary>
  internal abstract string? Get(string name);

  /// <summary>Where it goes along an axis when neither it nor its style says so.</summary>
  internal virtual string DefaultAlignment(bool horizontal) => "Stretch";

  /// <summary>The literal value of a member when <paramref name="accept"/> accepts it; leaves rejected values unread so they stay in the report.</summary>
  internal virtual string? GetIf(string name, Func<string, bool> accept) => this.Get(name) is { } value && accept(value) ? value : null;

  /// <summary>The name of the element referenced by <c>{Binding ElementName=…}</c> or <c>{x:Reference …}</c>; <see langword="null"/> otherwise.</summary>
  internal virtual string? ElementTarget(string name) => null;

  /// <summary>The line of a member, or of the element without it.</summary>
  internal virtual int LineOf(string name) => line;

  /// <summary>Whether something around it keeps its place while it is hidden.</summary>
  internal bool KeepsPlace { get; set; }

  /// <summary>Whether it is a text in a box that fills its cell only when it stretches; a label aligns its text itself.</summary>
  internal bool IsBox { get; set; }

  /// <summary>About the height its text has, when that is known.</summary>
  internal int? TextHeight { get; set; }

  /// <summary>How far a shape is from the place it has in a canvas.</summary>
  internal System.Drawing.Point Offset { get; set; }

  /// <summary>Whether it is a resource an element refers to, and not written in the element.</summary>
  internal bool IsResource { get; init; }

  /// <summary>A member's value by its type, an object as an element, a colour of the theme as its name; <see cref="Accept"/> says that it was used.</summary>
  internal virtual object? Typed(string name) => null;

  /// <summary>Notes that a member did what it says.</summary>
  internal virtual void Accept(string name) {
  }

  /// <summary>A number with its fraction; <see langword="null"/> when it is not set or none.</summary>
  internal virtual double? Real(string name) => null;

  /// <summary>The members nothing asked for.</summary>
  internal virtual IEnumerable<string> Unread => [];

  /// <summary>The size of its picture in units of XAML, when it has one, or the size a shape wants.</summary>
  internal (double Width, double Height)? Natural { get; set; }

  /// <summary>The literal value of a member, without noting that it was asked for.</summary>
  internal string? Peek(string name) {
    string? seen = null;
    this.GetIf(name, value => {
      seen = value;
      return false;
    });
    return seen;
  }

  /// <summary>The address a member has as a text, and the file it is written in, which a relative one starts from; <see langword="null"/> when it has none.</summary>
  internal virtual (string Address, string File)? Address(string name) => null;

  /// <summary>The <c>BitmapImage</c> a member has, and whether it is written there and not a resource.</summary>
  internal virtual (ViewElement Element, bool IsOwn)? Bitmap(string name) => null;

  /// <summary>Whether a member is set, without taking note of its value.</summary>
  internal abstract bool Has(string name);

  /// <summary>What is written inside it, a text as a <c>Run</c>; none where that is a binding or resource.</summary>
  internal virtual IReadOnlyList<ViewElement> Inner => [];

  /// <summary>Notes that <see cref="Inner"/> is converted.</summary>
  internal virtual void TakeInner() {
  }

  /// <summary>The elements a member has as a property element: <c>&lt;DataGrid.Columns&gt;</c>.</summary>
  internal virtual IReadOnlyList<ViewElement> Parts(string name) => [];

  /// <summary>The one element a member has.</summary>
  internal ViewElement? Part(string name) => this.Parts(name) is [var only] ? only : null;

  /// <summary>The path of a member's binding, where it is one name.</summary>
  internal virtual string? Path(string name) => null;

  /// <summary>The object a member has, an extension included, which counts as read; <see langword="null"/> when it has none <paramref name="accept"/> takes.</summary>
  internal virtual XamlObject? Node(string name, Func<XamlObject, bool>? accept = null) => null;

  /// <summary>The text a member has in the file, whatever its type; <see langword="null"/> when it has none.</summary>
  internal virtual string? Raw(string name) => this.Get(name);

  /// <summary>The element of the XAML file; <see langword="null"/> for another one.</summary>
  internal virtual XamlObject? Written => null;

  /// <summary>Its data context at design time.</summary>
  internal virtual XamlObject? DesignContext => null;

  /// <summary>Follows a reference to a resource from here.</summary>
  internal virtual XamlValue? Follow(XamlValue value) => value;

  /// <summary>A length or a number.</summary>
  internal abstract int Number(string name, int fallback = 0);

  /// <summary>The text it shows: the first of the members that is set, else the text in it.</summary>
  internal abstract string? Caption(params ReadOnlySpan<string> names);

  /// <summary>Distances from the four sides; <see langword="null"/> when they are not set.</summary>
  internal abstract XamlThickness? Spacing(string name);

  /// <summary>The colour of a brush: a <see cref="System.Drawing.Color"/>, or the name of the theme's colour it follows; <see langword="null"/> when it is not set or no single colour.</summary>
  internal virtual object? Colour(string name) => null;

  /// <summary>The named resources a member has its value from, the one it names first; <see langword="null"/> when it has it from none.</summary>
  /// <param name="name">The member.</param>
  /// <param name="text">The text it must have; <see langword="null"/> when that does not matter.</param>
  internal virtual IReadOnlyList<XamlResource>? From(string name, string? text = null) => null;

  /// <summary>The heights of a grid's <c>Row</c>s or the widths of its <c>Column</c>s.</summary>
  internal virtual IReadOnlyList<XamlTrack> Tracks(string axis) => [];

  /// <summary>Reports what the conversion did not ask for.</summary>
  internal abstract void Review(MarkupView view);

  private protected static int Whole(double value) => (int)Math.Clamp(Math.Round(value), -32000, 32000);
}

/// <summary>An element the conversion adds: a stack around several roots, a label for text beside elements, a grid for labels in one cell.</summary>
internal sealed class AddedElement(string kind, int line, params IReadOnlyList<ViewElement> children) : ViewElement(kind, line) {
  internal string? Text { get; init; }
  internal IReadOnlyList<XamlGridLength> Rows { get; init; } = [];
  internal IReadOnlyList<XamlGridLength> Columns { get; init; } = [];

  /// <summary>Its height, when it has one of its own.</summary>
  internal int? Height { get; init; }

  /// <summary>Its width, when it has one of its own.</summary>
  internal int? Width { get; init; }
  internal override IReadOnlyList<ViewElement> Children => children;
  internal override string? Get(string name) => null;
  internal override bool Has(string name) => false;
  internal override int Number(string name, int fallback = 0) => name switch { "Width" => this.Width, "Height" => this.Height, _ => null } ?? fallback;
  internal override string? Caption(params ReadOnlySpan<string> names) => this.Text;
  internal override XamlThickness? Spacing(string name) => null;
  internal override IReadOnlyList<XamlTrack> Tracks(string axis)
    => (axis == "Row" ? this.Rows : this.Columns).Select(static l => new XamlTrack(l)).ToArray();

  internal override void Review(MarkupView view) {
  }
}

/// <summary>An element of a XAML file. It remembers which members were asked for, so that the report has the others.</summary>
internal sealed class XamlViewElement : ViewElement {
  private readonly XamlDocument _document;
  private readonly XamlObject _node;
  private readonly XamlResources _resources;
  private readonly XamlScope _scope;
  private readonly XamlStyle? _style;

  /// <summary>The <see cref="XamlMember"/>s of the element and the <see cref="XamlSetter"/>s of its style that were asked for.</summary>
  private readonly HashSet<object> _read = new(ReferenceEqualityComparer.Instance);
  private readonly List<XamlObject> _formatted = [];

  /// <summary>The members with a value from a named resource, and whether the view took the resource with it.</summary>
  private readonly Dictionary<string, (XamlResource[] From, bool IsTaken)> _named = new(StringComparer.Ordinal);
  private readonly List<XamlViewElement> _tracks = [];
  private Dictionary<string, XamlViewElement[]>? _parts;

  /// <param name="document">Its file.</param>
  /// <param name="node">The element.</param>
  /// <param name="resources">The project's resources.</param>
  /// <param name="around">Those known around it.</param>
  internal XamlViewElement(XamlDocument document, XamlObject node, XamlResources resources, XamlScope around) : base(node.Type.Name, node.Position.Line) {
    (_document, _node, _resources) = (document, node, resources);
    _scope = resources.Enter(node, document, document.Path, around);
    _style = resources.Style(node, document, _scope);
    this.Cell = (this.Number("Grid.Row"), this.Number("Grid.Column"), this.Number("Grid.RowSpan", 1), this.Number("Grid.ColumnSpan", 1));
  }

  /// <remarks>Only WPF's own splitter starts at the right; the one of the Community Toolkit for WinUI stretches.</remarks>
  internal override string DefaultAlignment(bool horizontal)
    => horizontal && this.Kind == "GridSplitter" && _document.Dialect == XamlDialect.Wpf ? "Right" : base.DefaultAlignment(horizontal);

  private XamlMember? Find(string name) => name.IndexOf('.') is > 0 and var dot ? _node.Attached(name[..dot], name[(dot + 1)..]) : name switch {
    "Name" => _node.Directive(name) ?? _node[name],
    "Class" => _node.Directive(name),
    _ => _node[name],
  };

  internal override int LineOf(string name) => this.Find(name)?.Position.Line ?? this.Line;

  /// <summary>A member's value by its type: what the element sets, whatever it is, else what its style does. References to resources are followed.</summary>
  /// <returns>The value, and the text it is made of; no value when it is not set, no literal, or not one its type takes.</returns>
  private (object? Value, string? Text) Value(string name) => this.Value(name, out _);

  /// <param name="name">The member.</param>
  /// <param name="home">The resource that has the value, or the style with it; <see langword="null"/> when the element has it.</param>
  private (object? Value, string? Text) Value(string name, out XamlResource? home) {
    home = null;
    if (this.Find(name) is not { } member) {
      if (_style?.Value(name, _node.Type) is not { } styled)
        return default;
      // A value its type does not take, or a resource that is not there, has its report entry already.
      if (styled.Value is null)
        _read.Add(styled.Setter);
      this.Remember(name, styled.Value, styled.From);
      home = styled.From.Count > 0 ? styled.From[^1] : styled.Setter.Style;
      return (styled.Value, styled.Text);
    }

    if (member is { Kind: XamlMemberKind.Directive, Text: { } directive }) {
      _read.Add(member);
      return (directive, directive);
    }
    if (member.Value is not { } written)
      return default;

    var from = new List<XamlResource>();
    var resolved = _resources.Resolve(written, _node, _document.Path, _scope, from);
    var value = resolved is null ? null : _document.Value(_node.Type, member.Name, member.Owner?.Name, member, resolved);
    if (value is null)
      _read.Add(member);
    this.Remember(name, value, from);
    home = from.Count > 0 ? from[^1] : null;
    return (value, (resolved as XamlText)?.Text);
  }

  private void Remember(string name, object? value, IReadOnlyList<XamlResource> from) {
    if (from.Count > 0 && value is not null and not XamlObject && !_named.ContainsKey(name) && from.Where(static r => ViewConstants.KeyOf(r) is not null).ToArray() is { Length: > 0 } named)
      _named[name] = (named, false);
  }

  internal override IReadOnlyList<XamlResource>? From(string name, string? text = null) {
    var written = this.Value(name).Text;
    if (!_named.TryGetValue(name, out var known) || text is not null && text != written)
      return null;

    _named[name] = (known.From, true);
    return known.From;
  }

  private T Read<T>(string name, T value) {
    this.Take(name);
    return value;
  }

  /// <summary>Notes that a member did what it says, wherever it is set.</summary>
  private void Take(string name) {
    if (this.Find(name) is { } member)
      _read.Add(member);
    else if (_style?.Setters.GetValueOrDefault(name) is { } setter)
      _read.Add(setter);
  }

  internal override void Accept(string name) => this.Take(name);

  internal override object? Typed(string name) => this.Value(name, out var home).Value switch {
    XamlObject { Form: XamlForm.Extension } reference => reference.Type.Name == "Null" ? System.Drawing.Color.Transparent : XamlResources.ThemeColour(reference),
    XamlObject { Form: XamlForm.Element } node => new XamlViewElement(home?.Document ?? _document, node, _resources, home?.Scope ?? _scope) { IsResource = home is not null },
    var value => value,
  };

  internal override double? Real(string name) => this.Value(name).Value switch {
    double number when double.IsFinite(number) => this.Read(name, number),
    int number => this.Read(name, (double)number),
    _ => null,
  };

  internal override IEnumerable<string> Unread => _node.Members.Where(m => m.Kind == XamlMemberKind.Own && !_read.Contains(m)).Select(static m => m.Name);

  /// <summary>What a member has once references are followed, and the file and the scope that is written in.</summary>
  private (XamlValue Value, string File, XamlResource? From)? Followed(string name) {
    var from = new List<XamlResource>();
    XamlValue? value;
    var file = _document.Path;
    if (this.Find(name) is { } member)
      value = member.Value is { } written ? _resources.Resolve(written, _node, file, _scope, from) : null;
    else if (_style?.Setters.GetValueOrDefault(name) is { Written.Value: { } set } setter) {
      file = setter.Style.File;
      value = _resources.Resolve(set, setter.Node, file, setter.Style.Scope, from);
    } else
      return null;

    return value is null ? null : (value, from.Count > 0 ? from[^1].File : file, from.LastOrDefault());
  }

  internal override (string Address, string File)? Address(string name)
    => this.Followed(name) is ({ } value, var file, _) && value is XamlText text ? this.Read(name, (text.Text.Trim(), file)) : null;

  internal override (ViewElement Element, bool IsOwn)? Bitmap(string name) {
    if (this.Followed(name) is not ({ } value, _, var from) || value is not XamlObject { Form: XamlForm.Element, Type.Name: "BitmapImage" } bitmap)
      return null;

    this.Take(name);
    var isOwn = from is null && this.Find(name) is not null;
    from ??= isOwn ? null : _style!.Setters[name].Style;
    _resources.Take(bitmap);
    return (new XamlViewElement(from?.Document ?? _document, bitmap, _resources, from?.Scope ?? _scope), isOwn);
  }

  internal override bool Has(string name) => this.Find(name) is not null || _style?.Setters.ContainsKey(name) == true;

  internal override object? Colour(string name) => this.Value(name).Value switch {
    System.Drawing.Color { A: 0 or 255 } color => this.Read<object>(name, color),
    XamlObject { Form: XamlForm.Extension } reference when XamlResources.ThemeColour(reference) is { } follows => this.Read(name, follows),
    // No brush: what is behind it shows.
    XamlObject { Form: XamlForm.Extension, Type.Name: "Null" } => this.Read<object>(name, System.Drawing.Color.Transparent),
    _ => null,
  };

  internal override string? Get(string name) => this.Value(name) is var (value, written) ? value switch {
    null or XamlObject => null,
    XamlEnum values => this.Read(name, string.Join(", ", values.Values)),
    bool flag => this.Read(name, flag ? "True" : "False"),
    // Only bold is a weight of a font here.
    XamlFontWeight { Value: >= 700 } => this.Read(name, "Bold"),
    XamlFontWeight { Value: 400 } => this.Read(name, "Normal"),
    XamlFontWeight => null,
    _ => this.Read(name, written),
  } : null;

  internal override int Number(string name, int fallback = 0) => this.Value(name).Value switch {
    double number => this.Read(name, double.IsFinite(number) ? Whole(number) : fallback),
    int number => this.Read(name, Whole(number)),
    // A member of a type the import does not know.
    string text when XamlValues.Length(text, _document.Dialect) is { } number && double.IsFinite(number) => this.Read(name, Whole(number)),
    _ => fallback,
  };

  internal override XamlThickness? Spacing(string name)
    => (this.Value(name).Value switch { XamlThickness known => known, string text => XamlValues.Thickness(text, _document.Dialect), _ => (XamlThickness?)null }) is { } sides
      && new[] { sides.Left, sides.Top, sides.Right, sides.Bottom }.All(side => side is >= 0 and <= 10000) ? this.Read(name, sides) : null;

  internal override IReadOnlyList<XamlTrack> Tracks(string axis) {
    var name = axis + "Definitions";
    if (this.Find(name) is not { } member)
      return [];
    if (member.Text is { } text) {
      var lengths = text.Split(',').Select(t => XamlValues.GridLength(t, _document.Dialect)).ToArray();
      return lengths.Contains(null) ? [] : this.Read(name, lengths.Select(l => new XamlTrack(l!.Value)).ToArray());
    }

    var measure = axis == "Row" ? "Height" : "Width";
    var minName = axis == "Row" ? "MinHeight" : "MinWidth";
    var maxName = axis == "Row" ? "MaxHeight" : "MaxWidth";
    var definitions = member.Values.OfType<XamlObject>().Where(o => o.Form == XamlForm.Element).ToArray();
    if (definitions.Length != member.Values.Count)
      return [];

    _tracks.AddRange(definitions.Select(d => new XamlViewElement(_document, d, _resources, _scope)));
    return this.Read(name, _tracks[^definitions.Length..].Select(t => new XamlTrack(
      t.Value(measure).Value is XamlGridLength length ? t.Read(measure, length) : new(1, XamlGridUnit.Star),
      Math.Max(0, t.Number(minName)),
      Math.Max(0, t.Number(maxName)),
      t.Get("SharedSizeGroup") is { Length: > 0 } group ? group : null) { Definition = t }).ToArray());
  }

  internal override string? Caption(params ReadOnlySpan<string> names) {
    foreach (var name in names)
      if (this.Find(name) is { } member)
        return this.Flat(member) ?? this.Referenced(name, member);
      else if (_style?.Setters.ContainsKey(name) == true && (_node.Content ?? _node["Inlines"]) is null)
        return this.Get(name);

    return (_node.Content ?? _node["Inlines"] ?? _node["FormattedText"]) is { } content ? this.Flat(content) : null;
  }

  /// <summary>The text of a member that refers to a resource.</summary>
  private string? Referenced(string name, XamlMember member) {
    if (member.Value is not XamlObject { Form: XamlForm.Extension } reference)
      return null;

    var resolved = _resources.Resolve(reference, _node, _document.Path, _scope);
    if (resolved is null)
      _read.Add(member);
    return resolved is XamlText text ? this.Read(name, text.Text) : null;
  }

  /// <summary>The text of a member where it has nothing but text, with or without formatting.</summary>
  private string? Flat(XamlMember member) {
    var formatted = new List<XamlObject>();
    var text = new StringBuilder();
    if (!Append(member.Values))
      return null;

    _formatted.AddRange(formatted);
    _read.Add(member);
    return text.ToString();

    bool Append(List<XamlValue> values) {
      foreach (var value in values)
        if (value is XamlText plain)
          text.Append(plain.Text);
        else if (value is not XamlObject { Form: not XamlForm.Extension } part || !Part(part))
          return false;
      return true;
    }

    bool Part(XamlObject part) {
      if (part.Type.Name == "LineBreak") {
        text.Append('\n');
        return true;
      }

      if (part.Type.Name is not ("Run" or "Span" or "Bold" or "Italic" or "Underline" or "Hyperlink" or "FormattedString" or "TextBlock" or "AccessText" or "Label" or "String"))
        return false;

      var inner = part["Text"] ?? part.Content ?? part["Spans"] ?? part["Inlines"];
      // A run of a binding or resource has no text yet, and the report says so.
      var isExpression = inner?.Value is XamlObject { Form: XamlForm.Extension };
      if (part.Form == XamlForm.Element && (isExpression || part.Type.Name is "Bold" or "Italic" or "Underline" or "Hyperlink" || part.Members.Exists(m => m != inner)))
        formatted.Add(part);
      return inner is null || isExpression || Append(inner.Values);
    }
  }

  internal override IReadOnlyList<ViewElement> Children => field ??= this.Contents().ToArray();

  internal override IReadOnlyList<ViewElement> Parts(string name) {
    if (_parts?.GetValueOrDefault(name) is { } known)
      return known;
    if (this.Find(name) is not { Values.Count: > 0 } member || !member.Values.TrueForAll(static v => v is XamlObject { Form: XamlForm.Element }))
      return [];

    _read.Add(member);
    return (_parts ??= [])[name] = member.Values.Select(v => new XamlViewElement(_document, (XamlObject)v, _resources, _scope)).ToArray();
  }

  private XamlMember? InnerMember => _node.Content ?? (_document.Dialect.Find(_node.Type)?.Content is { } name ? _node[name] : null);

  internal override IReadOnlyList<ViewElement> Inner => field ??= this.InnerMember is { } member && !member.Values.Exists(static v => v is XamlObject { Form: XamlForm.Extension })
    ? member.Values.Select(v => v is XamlObject child ? (ViewElement)new XamlViewElement(_document, child, _resources, _scope) : new AddedElement("Run", v.Position.Line) { Text = ((XamlText)v).Text }).ToArray()
    : [];

  internal override void TakeInner() {
    // A binding or resource stays for the report.
    if (this.Inner.Count > 0)
      _read.Add(this.InnerMember!);
  }

  internal override string? GetIf(string name, Func<string, bool> accept) {
    var (raw, written) = this.Value(name);
    var value = raw switch {
      null or XamlObject => null,
      XamlEnum values => string.Join(", ", values.Values),
      bool flag => flag ? "True" : "False",
      _ => written,
    };
    return value is not null && accept(value) ? this.Read(name, value) : null;
  }

  internal override string? ElementTarget(string name) {
    if (this.Find(name) is not { Value: XamlObject { Form: XamlForm.Extension } extension } member)
      return null;

    if (extension.Type.Name == "Binding"
        && extension["ElementName"]?.Text is { Length: > 0 } elementName
        && extension.Members.TrueForAll(static m => m.Name is "ElementName" or "Mode")) {
      _read.Add(member);
      return elementName;
    }

    if (extension.Type.Name == "Reference"
        && XamlDialect.IsLanguage(extension.Type.Namespace)
        && (extension["Name"] ?? extension["_0"])?.Text is { Length: > 0 } referenced) {
      _read.Add(member);
      return referenced;
    }

    return null;
  }

  internal override XamlObject? Node(string name, Func<XamlObject, bool>? accept = null) {
    if (this.Find(name) is not { Value: XamlObject node } member || accept?.Invoke(node) == false)
      return null;

    _read.Add(member);
    return node;
  }

  internal override XamlObject Written => _node;

  internal override string? Raw(string name) {
    if (this.Find(name) is not { Text: { } text } member)
      return null;

    _read.Add(member);
    return text;
  }

  internal override XamlObject? DesignContext => _node.Apart.Members.Find(static m => m.Name == "DataContext")?.Value as XamlObject;

  internal override XamlValue? Follow(XamlValue value) => _resources.Resolve(value, _node, _document.Path, _scope);

  internal override string? Path(string name) {
    if (this.Find(name) is not { Value: XamlObject { Type.Name: "Binding", Form: XamlForm.Extension } binding } member || binding["Path"]?.Text is not { } path || !CodeNames.IsValid(path))
      return null;

    // What else it says, such as a converter or a format, stays in the report.
    if (binding.Members.TrueForAll(static m => m.Name is "Path" or "Mode"))
      _read.Add(member);
    return path;
  }

  private IEnumerable<ViewElement> Contents() {
    var content = _document.Dialect.Find(_node.Type)?.Content;
    foreach (var member in _node.Members.Where(m => m.Kind == XamlMemberKind.Own && !_read.Contains(m) && (m.IsContent || m.Name == content || m.Name is "Content" or "Children" or "Items"))) {
      if (member.Values.Exists(v => v is XamlObject { Form: XamlForm.Extension }))
        continue;

      _read.Add(member);
      foreach (var value in member.Values)
        if (value is XamlObject child)
          yield return new XamlViewElement(_document, child, _resources, _scope);
        else if (value is XamlText text && !string.IsNullOrWhiteSpace(text.Text))
          yield return new AddedElement("Label", text.Position.Line) { Text = text.Text };
    }
  }

  internal override void Review(MarkupView view) {
    // The resources have their own entries, and the style those of its setters.
    foreach (var member in _node.Members.Where(m => !_read.Contains(m) && !(m is { Kind: XamlMemberKind.Own, Name: "Resources" or "Style" }) && !(m.Kind == XamlMemberKind.Directive && m.Name is "Name" or "Class" or "space" or "lang" or "base"))) {
      var name = member.Kind switch { XamlMemberKind.Directive => "x:" + member.Name, XamlMemberKind.Attached => $"{member.Owner!.Name}.{member.Name}", _ => member.Name };
      if (view.IsWpf && (member.Kind == XamlMemberKind.Attached ? WpfMapping.Default.Reason(member.Owner!.Name, member.Name) : WpfMapping.Default.ReasonOn(this.Kind, member.Name)) is { } reason)
        view.Record(member.Position.Line, name, $"Left out: {reason}", MigrationOutcome.Adjusted);
      else if (member.Value is XamlObject { Form: XamlForm.Extension } extension)
        view.Record(member.Position.Line, name, $"Recreate the binding, resource or expression {extension.Source}.");
      else if (member.Text is { } text)
        view.Record(member.Position.Line, name, $"Review {this.Kind}.{name} = {text} in the original view.");
      else
        view.Record(member.Position.Line, member.Kind == XamlMemberKind.Own ? $"{this.Kind}.{name}" : name, "Review this property or template in the original view.");
    }

    foreach (var (name, setter) in _style?.Setters ?? new Dictionary<string, XamlSetter>())
      if (!_read.Contains(setter) && (name.IndexOf('.') is > 0 and var dot ? _node.Attached(name[..dot], name[(dot + 1)..]) : _node[name]) is null)
        setter.Missed.Add(this.Kind);

    foreach (var (name, (from, isTaken)) in _named)
      if (!isTaken && (this.Find(name) is { } set ? _read.Contains(set) : _style?.Setters.GetValueOrDefault(name) is { } setter && _read.Contains(setter)))
        _resources.Constants?.WrittenOut(from[0], name, _document.Path, this.LineOf(name));

    foreach (var part in _formatted)
      view.Record(part.Position.Line, part.Type.Name, (part["Text"] ?? part.Content)?.Value is XamlObject { Form: XamlForm.Extension } expression
        ? $"Recreate the binding, resource or expression {expression.Source}." : "Its text is in the caption. Recreate its formatting, name and links.");
    foreach (var track in _tracks)
      track.Review(view);
    if (_node.Apart.Members.Count + _node.Apart.Objects.Count > 0)
      view.ReportApart(_node.Apart.Members.Count > 0 ? _node.Apart.Members[0].Position.Line : _node.Apart.Objects[0].Position.Line);
  }
}

/// <summary>An element of a WebForms page, under the name the XAML element for the same purpose has.</summary>
internal sealed class HtmlViewElement(string kind, int line, Dictionary<string, string> attributes, IReadOnlyList<ViewElement> children, string text) : ViewElement(kind, line) {
  internal override IReadOnlyList<ViewElement> Children => children;
  internal override bool Has(string name) => this.Get(name) is not null;
  internal override string? Get(string name) => attributes.GetValueOrDefault(name);

  internal override int Number(string name, int fallback = 0) {
    var value = this.Get(name)?.Trim();
    if (value?.EndsWith("px", StringComparison.OrdinalIgnoreCase) == true)
      value = value[..^2];
    return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? Whole(number) : fallback;
  }

  internal override string? Caption(params ReadOnlySpan<string> names) {
    var value = text;
    foreach (var name in names)
      if (this.Get(name) is { } found) {
        value = found;
        break;
      }
    return value.StartsWith('{') || value.Contains("<%", StringComparison.Ordinal) ? null : value;
  }

  internal override XamlThickness? Spacing(string name) => null;

  internal override void Review(MarkupView view) {
    foreach (var (name, value) in attributes)
      if (value.StartsWith('{') || value.Contains("<%", StringComparison.Ordinal))
        view.Record(this.Line, name, $"Recreate the binding, resource or expression {value}.");
      else if (name.ToLowerInvariant() is not ("name" or "class" or "id" or "runat" or "title" or "text" or "content" or "value" or "header" or "width" or "height"
          or "orientation" or "enabled" or "visible" or "checked" or "readonly" or "acceptsreturn" or "placeholder" or "textmode"
          or "click" or "onclick" or "clicked" or "textchanged" or "ontextchanged" or "selectedindexchanged" or "onselectedindexchanged" or "selectionchanged"
          or "checkedchanged" or "oncheckedchanged" or "selectedindex"))
        view.Record(this.Line, name, $"Review {this.Kind}.{name} = {value} in the original view.");
  }
}
