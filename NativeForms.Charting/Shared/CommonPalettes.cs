using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The colour tables charts and diagrams have in common, and the palette derived from the theme. The diagram
/// package compiles this file as its own source, so neither package needs the other.
/// </summary>
internal static class CommonPalettes {
  internal static readonly Color[] Soft = [
    Color.FromArgb(174, 198, 207), Color.FromArgb(255, 179, 186), Color.FromArgb(255, 223, 186),
    Color.FromArgb(255, 255, 186), Color.FromArgb(186, 255, 201), Color.FromArgb(186, 225, 255),
  ];

  internal static readonly Color[] Vivid = [Color.Red, Color.Orange, Color.Yellow, Color.Green, Color.Blue, Color.Purple];

  internal static readonly Color[] Dark = [Color.DarkRed, Color.DarkOrange, Color.DarkGoldenrod, Color.DarkGreen, Color.DarkBlue, Color.DarkViolet];

  internal static readonly Color[] Monochrome = [
    Color.FromArgb(50, 50, 50), Color.FromArgb(100, 100, 100), Color.FromArgb(150, 150, 150), Color.FromArgb(200, 200, 200),
  ];

  internal static readonly Color[] Category10 = [
    Color.FromArgb(31, 119, 180), Color.FromArgb(255, 127, 14), Color.FromArgb(44, 160, 44), Color.FromArgb(214, 39, 40),
    Color.FromArgb(148, 103, 189), Color.FromArgb(140, 86, 75), Color.FromArgb(227, 119, 194), Color.FromArgb(127, 127, 127),
    Color.FromArgb(188, 189, 34), Color.FromArgb(23, 190, 207),
  ];

  internal static readonly Color[] Tableau10 = [
    Color.FromArgb(78, 121, 167), Color.FromArgb(242, 142, 44), Color.FromArgb(225, 87, 89), Color.FromArgb(118, 183, 178),
    Color.FromArgb(89, 161, 79), Color.FromArgb(237, 201, 73), Color.FromArgb(175, 122, 161), Color.FromArgb(255, 157, 167),
    Color.FromArgb(156, 117, 95), Color.FromArgb(186, 176, 171),
  ];

  internal static readonly Color[] Material = [
    Color.FromArgb(244, 67, 54), Color.FromArgb(233, 30, 99), Color.FromArgb(156, 39, 176), Color.FromArgb(103, 58, 183),
    Color.FromArgb(63, 81, 181), Color.FromArgb(33, 150, 243), Color.FromArgb(0, 188, 212), Color.FromArgb(0, 150, 136),
    Color.FromArgb(76, 175, 80), Color.FromArgb(255, 193, 7),
  ];

  /// <summary>How many colours the theme palette has before it repeats.</summary>
  internal const int ThemeColors = 10;

  /// <summary>
  /// Fills <paramref name="into"/> with the theme palette: the accent first, then hues stepped by the
  /// golden angle so neighbours stay apart however many series there are, at the accent's saturation and
  /// brightness clamped to a range that reads on both light and dark backgrounds. High contrast uses the
  /// pure primaries instead.
  /// </summary>
  internal static void FillTheme(ITheme theme, Span<Color> into) {
    if (theme.IsHighContrast) {
      ReadOnlySpan<Color> primaries = [Color.Yellow, Color.Cyan, Color.Lime, Color.Magenta, Color.White, Color.Red, Color.DodgerBlue, Color.Orange, Color.Pink, Color.SpringGreen];
      for (var i = 0; i < into.Length; ++i)
        into[i] = primaries[i % primaries.Length];
      return;
    }

    ColorMath.ColorToHsv(theme.Accent, out var hue, out var saturation, out var value);
    saturation = Math.Clamp(saturation, 0.45, 0.8);
    value = Math.Clamp(value, 0.6, 0.88);
    for (var i = 0; i < into.Length; ++i) {
      var h = (hue + i * 137.508) % 360;
      into[i] = ColorMath.HsvToColor(h, saturation, value);
    }
  }
}
