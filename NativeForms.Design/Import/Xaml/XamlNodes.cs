namespace Hawkynt.NativeForms.Design;

/// <summary>A place in a file; both count from 1.</summary>
internal readonly record struct XamlPosition(int Line, int Column);

/// <summary>The name of a type as the file writes it: its XML namespace, its name without <c>Extension</c>, and its type arguments.</summary>
internal sealed record XamlTypeName(string Namespace, string Name) {
  internal IReadOnlyList<XamlTypeName> Arguments { get; init; } = [];

  /// <summary>The CLR namespace of a <c>clr-namespace:</c> or <c>using:</c> address; <see langword="null"/> for another one.</summary>
  internal string? ClrNamespace {
    get {
      foreach (var scheme in (ReadOnlySpan<string>)["clr-namespace:", "using:"])
        if (this.Namespace.StartsWith(scheme, StringComparison.Ordinal))
          return this.Namespace[scheme.Length..].Split(';')[0].Trim();
      return null;
    }
  }

  public bool Equals(XamlTypeName? other) => other is not null && this.Namespace == other.Namespace && this.Name == other.Name && this.Arguments.SequenceEqual(other.Arguments);

  public override int GetHashCode() => HashCode.Combine(this.Namespace, this.Name, this.Arguments.Count);

  public override string ToString() => this.Arguments.Count == 0 ? this.Name : $"{this.Name}({string.Join(", ", this.Arguments)})";
}

/// <summary>A value of a member: a <see cref="XamlText"/> or a <see cref="XamlObject"/>.</summary>
internal abstract class XamlValue(XamlPosition position) {
  internal XamlPosition Position => position;
}

/// <summary>A text. An escape (<c>{}</c>) is gone, and whitespace is as XAML hands it on.</summary>
internal sealed class XamlText(XamlPosition position, string text) : XamlValue(position) {
  internal string Text => text;
}

/// <summary>How a file writes an object.</summary>
internal enum XamlForm {
  Element,

  /// <summary>In braces: <c>{Binding Title}</c>.</summary>
  Extension,

  /// <summary>Not at all: a text that its collection wraps, such as the <c>Run</c> of an inline text.</summary>
  Implicit,
}

/// <summary>An element or a markup extension.</summary>
internal sealed class XamlObject(XamlPosition position, XamlTypeName type, XamlForm form, Func<string, string?> resolve) : XamlValue(position) {
  internal XamlTypeName Type => type;
  internal XamlForm Form => form;

  /// <summary>An extension as the file writes it; <see langword="null"/> for an element, and for an extension within another.</summary>
  internal string? Source { get; set; }

  /// <summary>Gives the namespace of a prefix where the object is; <see langword="null"/> for an unknown one.</summary>
  internal Func<string, string?> Resolve => resolve;

  internal List<XamlMember> Members { get; } = [];

  /// <summary>What the file marks as not for this reader: design-time members and elements, and those of other ignorable namespaces.</summary>
  internal (List<XamlMember> Members, List<XamlObject> Objects) Apart { get; } = ([], []);

  /// <summary>The object's own member of that name.</summary>
  internal XamlMember? this[string name] => this.Members.Find(m => m.Kind == XamlMemberKind.Own && m.Name == name);

  /// <summary>The member that has the content without a property element.</summary>
  internal XamlMember? Content => this.Members.Find(m => m.IsContent);

  /// <summary>An extension's arguments without a name that the extension gives none, in order.</summary>
  internal IEnumerable<XamlMember> Arguments => this.Members.Where(m => m.IsArgument && m.Name.StartsWith('_'));

  /// <summary>The <c>x:Name</c>, or the <c>Name</c>.</summary>
  internal string? Name => this.Directive("Name")?.Text ?? this.Text("Name");

  internal XamlMember? Attached(string owner, string name) => this.Members.Find(m => m.Kind == XamlMemberKind.Attached && m.Name == name && m.Owner!.Name == owner);

  internal XamlMember? Directive(string name) => this.Members.Find(m => m.Kind == XamlMemberKind.Directive && m.Name == name);

  /// <summary>The text of an own member; <see langword="null"/> where it is not set or not a text.</summary>
  internal string? Text(string name) => this[name]?.Text;

  /// <summary>Reads a type name such as <c>local:Order</c> with the prefixes known here; <see langword="null"/> when it is not one.</summary>
  internal XamlTypeName? TypeNamed(string text) => XamlTypeNames.Parse(text, resolve) is [var single] ? single : null;
}

/// <summary>What a member is.</summary>
internal enum XamlMemberKind {
  /// <summary>Of the object itself, inherited ones included.</summary>
  Own,

  /// <summary>Of another type: <c>Grid.Row</c>.</summary>
  Attached,

  /// <summary>Of XAML or XML: <c>x:Name</c>, <c>xml:space</c>.</summary>
  Directive,
}

/// <summary>A member with its values, whether the file writes it as an attribute, as a property element or as content.</summary>
internal sealed class XamlMember(XamlPosition position, XamlMemberKind kind, XamlTypeName? owner, string name) {
  /// <summary>The name of the content of a collection or dictionary, which goes to no property.</summary>
  internal const string Items = "_Items";

  /// <summary>The name of the text a value such as a <c>SolidColorBrush</c> is made of.</summary>
  internal const string Initialization = "_Initialization";

  /// <summary>The name of content whose property is not known.</summary>
  internal const string Unknown = "_Content";

  internal XamlPosition Position => position;
  internal XamlMemberKind Kind => kind;

  /// <summary>The type an attached member belongs to.</summary>
  internal XamlTypeName? Owner => owner;

  internal string Name => name;
  internal List<XamlValue> Values { get; } = [];
  internal bool IsContent { get; set; }

  /// <summary>An extension's argument without a name in the file.</summary>
  internal bool IsArgument { get; init; }

  /// <summary>The value where there is exactly one.</summary>
  internal XamlValue? Value => this.Values is [var single] ? single : null;

  internal string? Text => (this.Value as XamlText)?.Text;
}
