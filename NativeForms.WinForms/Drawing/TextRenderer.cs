using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.TextRenderer</c> on a <see cref="Graphics"/>: <see cref="TextFormatFlags"/>
/// become the toolkit's alignment, wrapping and ellipsis. A rectangle without flags centres the text, as in
/// WinForms; a point puts its top left there. Ampersands mark hotkeys and are not drawn unless
/// <see cref="TextFormatFlags.NoPrefix"/> is set.
/// </summary>
public static class TextRenderer {
  private const TextFormatFlags _Centred = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;

  /// <summary>Draws text with its top left at <paramref name="pt"/>.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Point pt, Color foreColor) => DrawText(dc, text, font, pt, foreColor, Color.Empty, TextFormatFlags.Default);

  /// <summary>Draws text at <paramref name="pt"/>.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Point pt, Color foreColor, TextFormatFlags flags) => DrawText(dc, text, font, pt, foreColor, Color.Empty, flags);

  /// <summary>Draws text with its top left at <paramref name="pt"/> on <paramref name="backColor"/>.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Point pt, Color foreColor, Color backColor) => DrawText(dc, text, font, pt, foreColor, backColor, TextFormatFlags.Default);

  /// <summary>Draws text at <paramref name="pt"/> on <paramref name="backColor"/>.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Point pt, Color foreColor, Color backColor, TextFormatFlags flags) {
    ArgumentNullException.ThrowIfNull(dc);
    if (string.IsNullOrEmpty(text))
      return;
    var shown = Shown(text, flags);
    var size = dc.Measure(shown, dc.Scaled(font), int.MaxValue);
    DrawText(dc, shown, font, new Rectangle(pt, size), foreColor, backColor, (flags & ~(_Centred | TextFormatFlags.Right | TextFormatFlags.Bottom)) | TextFormatFlags.NoPrefix);
  }

  /// <summary>Draws text centred in <paramref name="bounds"/>.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Rectangle bounds, Color foreColor) => DrawText(dc, text, font, bounds, foreColor, Color.Empty, _Centred);

  /// <summary>Draws text in <paramref name="bounds"/> as <paramref name="flags"/> say.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Rectangle bounds, Color foreColor, TextFormatFlags flags) => DrawText(dc, text, font, bounds, foreColor, Color.Empty, flags);

  /// <summary>Draws text centred in <paramref name="bounds"/> on <paramref name="backColor"/>.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Rectangle bounds, Color foreColor, Color backColor) => DrawText(dc, text, font, bounds, foreColor, backColor, _Centred);

  /// <summary>Draws text in <paramref name="bounds"/> on <paramref name="backColor"/>, as <paramref name="flags"/> say.</summary>
  public static void DrawText(Graphics dc, string? text, Font font, Rectangle bounds, Color foreColor, Color backColor, TextFormatFlags flags) {
    ArgumentNullException.ThrowIfNull(dc);
    if (backColor.A != 0)
      dc.Fill(backColor, bounds);
    if (string.IsNullOrEmpty(text))
      return;

    var h = (flags & TextFormatFlags.Right) != 0 ? 2 : (flags & TextFormatFlags.HorizontalCenter) != 0 ? 1 : 0;
    var v = (flags & TextFormatFlags.Bottom) != 0 ? 2 : (flags & TextFormatFlags.VerticalCenter) != 0 ? 1 : 0;
    var wrap = (flags & TextFormatFlags.WordBreak) != 0 && (flags & TextFormatFlags.SingleLine) == 0;
    var trimming = (flags & (TextFormatFlags.EndEllipsis | TextFormatFlags.WordEllipsis | TextFormatFlags.PathEllipsis)) != 0 ? TextTrimming.Ellipsis : TextTrimming.None;
    dc.DrawBlock(Shown(text, flags), dc.Scaled(font), foreColor, dc.DeviceRect(bounds), h, v, wrap, trimming);
  }

  /// <summary>The size of the text on one line per hard break, measured by the running backend.</summary>
  /// <exception cref="PlatformNotSupportedException">No NativeForms backend is registered.</exception>
  public static Size MeasureText(string? text, Font font) => MeasureText(text, font, Size.Empty, TextFormatFlags.Default);

  /// <summary>The size of the text, measured by the running backend.</summary>
  /// <exception cref="PlatformNotSupportedException">No NativeForms backend is registered.</exception>
  public static Size MeasureText(string? text, Font font, Size proposedSize) => MeasureText(text, font, proposedSize, TextFormatFlags.Default);

  /// <summary>The size of the text, wrapped at the proposed width with <see cref="TextFormatFlags.WordBreak"/>, measured by the running backend.</summary>
  /// <exception cref="PlatformNotSupportedException">No NativeForms backend is registered.</exception>
  public static Size MeasureText(string? text, Font font, Size proposedSize, TextFormatFlags flags) {
    if (string.IsNullOrEmpty(text))
      return Size.Empty;
    var backend = BackendRegistry.Resolve();
    var shown = Shown(text, flags);
    var width = Wrapping(proposedSize, flags);
    var height = backend.MeasureText("Ag", font).Height;
    var lines = 0;
    var widest = 0;
    foreach (var paragraph in shown.ReplaceLineEndings("\n").Split('\n')) {
      var line = "";
      foreach (var word in paragraph.Split(' ')) {
        var candidate = line.Length == 0 ? word : line + " " + word;
        if (line.Length > 0 && backend.MeasureText(candidate, font).Width > width) {
          widest = Math.Max(widest, backend.MeasureText(line, font).Width);
          ++lines;
          line = word;
        } else
          line = candidate;
      }

      widest = Math.Max(widest, backend.MeasureText(line, font).Width);
      ++lines;
    }

    return new(widest, lines * height);
  }

  /// <summary>The size of the text on one line per hard break, measured on <paramref name="dc"/>.</summary>
  public static Size MeasureText(Graphics dc, string? text, Font font) => MeasureText(dc, text, font, Size.Empty, TextFormatFlags.Default);

  /// <summary>The size of the text, measured on <paramref name="dc"/>.</summary>
  public static Size MeasureText(Graphics dc, string? text, Font font, Size proposedSize) => MeasureText(dc, text, font, proposedSize, TextFormatFlags.Default);

  /// <summary>The size of the text, wrapped at the proposed width with <see cref="TextFormatFlags.WordBreak"/>, measured on <paramref name="dc"/>.</summary>
  public static Size MeasureText(Graphics dc, string? text, Font font, Size proposedSize, TextFormatFlags flags) {
    ArgumentNullException.ThrowIfNull(dc);
    return string.IsNullOrEmpty(text) ? Size.Empty : dc.Measure(Shown(text, flags), font, Wrapping(proposedSize, flags));
  }

  private static int Wrapping(Size proposed, TextFormatFlags flags)
    => (flags & TextFormatFlags.WordBreak) != 0 && (flags & TextFormatFlags.SingleLine) == 0 && proposed.Width > 0 ? proposed.Width : int.MaxValue;

  private static string Shown(string text, TextFormatFlags flags) {
    if ((flags & TextFormatFlags.SingleLine) != 0)
      text = text.ReplaceLineEndings(" ");
    return (flags & TextFormatFlags.NoPrefix) != 0 ? text : Graphics.Prefix(text, HotkeyPrefix.Hide);
  }
}
