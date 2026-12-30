namespace Hawkynt.NativeForms;

/// <summary>Which scroll bars a multiline <see cref="TextBox"/> shows.</summary>
public enum ScrollBars {
  /// <summary>No scroll bar; the text still scrolls with the caret.</summary>
  None,

  /// <summary>A horizontal bar. It only has something to scroll while <see cref="TextBox.WordWrap"/> is off.</summary>
  Horizontal,

  /// <summary>A vertical bar.</summary>
  Vertical,

  /// <summary>Both bars.</summary>
  Both,
}
