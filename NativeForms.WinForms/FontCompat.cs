using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// The members of GDI+'s <c>System.Drawing.Font</c> that the toolkit's <see cref="Font"/> descriptor does not carry
/// (#768). A NativeForms font is an immutable family name, point size and style; these read it in GDI+'s shape.
/// </summary>
public static class FontCompat {
  /// <summary>
  /// The line spacing GDI+ fonts commonly have, in ems, for a font measured without a backend: the line of a
  /// font is its ascent, descent and line gap, about 1.2 times its size for the usual UI and text faces.
  /// </summary>
  private const float EstimatedLineSpacing = 1.2f;

  extension(Font font) {
    /// <summary>The family name, as GDI+'s <c>Font.Name</c>; <see cref="Font.Family"/>.</summary>
    public string Name => font.Family;

    /// <summary>The family name the font was asked for, as GDI+'s <c>Font.OriginalFontName</c>; NativeForms keeps no other.</summary>
    public string OriginalFontName => font.Family;

    /// <summary>The family, as GDI+'s <c>Font.FontFamily</c>: a <see cref="FontFamily"/> of <see cref="Font.Family"/>.</summary>
    public FontFamily FontFamily => new(font.Family);

    /// <summary>The size in <c>Unit</c>, as GDI+'s <c>Font.Size</c>; <see cref="Font.SizeInPoints"/>.</summary>
    public float Size => font.SizeInPoints;

    /// <summary>The unit of <c>Size</c>: always <see cref="GraphicsUnit.Point"/>, as a NativeForms font is sized in points.</summary>
    public GraphicsUnit Unit => GraphicsUnit.Point;

    /// <summary>Whether the style is bold.</summary>
    public bool Bold => (font.Style & FontStyle.Bold) != 0;

    /// <summary>Whether the style is italic.</summary>
    public bool Italic => (font.Style & FontStyle.Italic) != 0;

    /// <summary>Whether the style is underlined.</summary>
    public bool Underline => (font.Style & FontStyle.Underline) != 0;

    /// <summary>Whether the style is struck through.</summary>
    public bool Strikeout => (font.Style & FontStyle.Strikeout) != 0;

    /// <summary>
    /// Whether the font is one of WinForms' <c>SystemFonts</c>: always <see langword="false"/>, as a NativeForms font
    /// is a plain descriptor; the theme supplies the system font as one.
    /// </summary>
    public bool IsSystemFont => false;

    /// <summary>The name of the system font this is, as GDI+'s <c>Font.SystemFontName</c>: always empty, as no NativeForms font is one.</summary>
    public string SystemFontName => "";

    /// <summary>The GDI character set, as GDI+ answers for a font made without one: 1, <c>DEFAULT_CHARSET</c>.</summary>
    public byte GdiCharSet => 1;

    /// <summary>Whether the font is a vertical GDI font: always <see langword="false"/>.</summary>
    public bool GdiVerticalFont => false;

    /// <summary>
    /// The line spacing in whole 96-DPI pixels, rounded up, as GDI+'s <c>Font.Height</c>: the height of a line of
    /// text the running backend measures, in the logical pixels NativeForms lays controls out in.
    /// </summary>
    /// <remarks>Without a registered backend it is estimated as 1.2 times the point size in pixels.</remarks>
    public int Height => (int)Math.Ceiling(LineAt96(font));

    /// <summary>The line spacing in 96-DPI pixels, as GDI+'s <c>Font.GetHeight()</c>; see <c>Height</c>.</summary>
    public float GetHeight() => LineAt96(font);

    /// <summary>The line spacing in pixels at <paramref name="dpi"/> dots per inch, as GDI+'s <c>Font.GetHeight(float)</c>.</summary>
    public float GetHeight(float dpi) => LineAt96(font) * dpi / 96f;

    /// <summary>The line spacing in pixels at the resolution of <paramref name="graphics"/>, as GDI+'s <c>Font.GetHeight(Graphics)</c>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="graphics"/> is <see langword="null"/>.</exception>
    public float GetHeight(Graphics graphics) {
      ArgumentNullException.ThrowIfNull(graphics);
      return LineAt96(font) * graphics.DpiY / 96f;
    }

    /// <summary>The font itself, as GDI+'s <c>Font.Clone()</c>: a NativeForms font is an immutable value.</summary>
    public Font Clone() => font;

    /// <summary>Does nothing, as GDI+'s <c>Font.Dispose()</c> has nothing to release here: the backend owns the native font.</summary>
    public void Dispose() { }
  }

  /// <summary>A line of the font in 96-DPI pixels: what the backend measures, over its DPI scale.</summary>
  private static float LineAt96(Font font) {
    var backend = Backend();
    if (backend is null)
      return font.SizeInPoints * 96f / 72f * EstimatedLineSpacing;

    var scale = backend.GetDpiScale();
    var line = backend.MeasureText("Ag", font).Height;
    return (float)(scale > 0 ? line / scale : line);
  }

  // Resolve answers without allocating; only a process without a backend pays for the exception.
  internal static IPlatformBackend? Backend() {
    try {
      return BackendRegistry.Resolve();
    } catch (PlatformNotSupportedException) {
      return null;
    }
  }
}
