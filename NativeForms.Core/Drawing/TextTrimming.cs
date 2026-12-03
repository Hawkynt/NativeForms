namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// What <see cref="IGraphics.DrawText(string, Font, System.Drawing.Color, System.Drawing.Rectangle, ContentAlignment, TextTrimming)"/>
/// does with text wider than its rectangle. Either way nothing is painted outside the rectangle.
/// </summary>
public enum TextTrimming {
  /// <summary>The text is drawn as given and clipped at the rectangle's edges.</summary>
  None,

  /// <summary>
  /// The text is shortened to the longest prefix of whole characters that fits together with a
  /// trailing "…" (see <see cref="IGraphics.Ellipsize"/>).
  /// </summary>
  Ellipsis,
}
