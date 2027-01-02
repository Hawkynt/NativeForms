namespace Hawkynt.NativeForms.Design;

/// <summary>What the code of the view has to know about its elements (#491).</summary>
internal sealed partial class MarkupView {
  private readonly Dictionary<string, CodeElement> _elements = new(StringComparer.Ordinal);
  private readonly HashSet<(string Kind, string Type, bool HasThreeStates)> _kinds = [];
  private readonly Dictionary<string, string> _types = new(StringComparer.Ordinal);
  private readonly HashSet<string> _plain = new(StringComparer.Ordinal);

  /// <summary>The elements the code can name.</summary>
  internal IReadOnlyDictionary<string, CodeElement> Elements => _elements;

  /// <summary>The types of all elements, with the controls they became.</summary>
  internal IReadOnlyCollection<(string Kind, string Type, bool HasThreeStates)> Kinds => _kinds;

  /// <summary>The control each field is, by its name in code: <c>this.go</c>.</summary>
  internal IReadOnlyDictionary<string, string> Types => _types;

  private void NoteElement(ViewElement element, string type, string name, string? sourceName) {
    _types["this." + name] = type;
    _kinds.Add((element.Kind, type, type == "CheckBox" && element.Has("IsThreeState")));
    if (sourceName == name)
      _elements.TryAdd(name, new(element.Kind, type, element, name));
  }

  /// <summary>Whether a colour is set from the theme, by <c>this.go.BackColor</c>.</summary>
  internal bool Follows(string property) => _follows.Exists(f => f.StartsWith(property + " ", StringComparison.Ordinal));

  /// <summary>Lets text blocks show an <c>&amp;</c> in the texts the code gives them. One whose text in the view has one already keeps its two.</summary>
  internal void ShowPlain(IEnumerable<string> names) {
    foreach (var name in names)
      if (_elements.GetValueOrDefault(name)?.Element is { } element && element.Caption("Text")?.Contains('&') != true && !_bindings.Exists(b => b.Scope.Element == element && b.Member.Name == "Text") && _plain.Add(name))
        this.BindingStatements.Add(new($"this.{name}.UseMnemonic = false;", element.Line, "Text", name));
  }
}
