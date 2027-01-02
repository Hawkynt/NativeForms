namespace Hawkynt.NativeForms;

/// <summary>
/// Which scroll bars a <see cref="RichTextBox"/> shows. The plain values show a bar only while the
/// document overflows that way; the <c>Forced</c> values keep it on screen at all times.
/// </summary>
public enum RichTextBoxScrollBars {
  /// <summary>No scroll bar; the text still scrolls with the caret.</summary>
  None = 0,

  /// <summary>A horizontal bar while the text is wider than the box.</summary>
  Horizontal = 1,

  /// <summary>A vertical bar while the text is taller than the box.</summary>
  Vertical = 2,

  /// <summary>Each bar while the text overflows that way (the default).</summary>
  Both = 3,

  /// <summary>A horizontal bar at all times.</summary>
  ForcedHorizontal = 17,

  /// <summary>A vertical bar at all times.</summary>
  ForcedVertical = 18,

  /// <summary>Both bars at all times.</summary>
  ForcedBoth = 19,
}
