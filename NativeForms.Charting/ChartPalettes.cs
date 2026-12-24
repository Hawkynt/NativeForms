using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The colour tables of <see cref="ChartColorPalette"/>. Soft to Material come from FrameworkExtensions'
/// AdvancedChart (its Pastel and Bright, renamed so Windows Forms' palettes keep their names);
/// BrightPastel to SeaGreen are Windows Forms charting's tables, copied exactly
/// (THIRD-PARTY-NOTICE.DataVisualization.txt). The theme palette is derived from the
/// accent colour.
/// </summary>
internal static class ChartPalettes {
  private static readonly Color[] _soft = [
    Color.FromArgb(174, 198, 207), Color.FromArgb(255, 179, 186), Color.FromArgb(255, 223, 186),
    Color.FromArgb(255, 255, 186), Color.FromArgb(186, 255, 201), Color.FromArgb(186, 225, 255),
  ];

  private static readonly Color[] _vivid = [Color.Red, Color.Orange, Color.Yellow, Color.Green, Color.Blue, Color.Purple];

  private static readonly Color[] _bright = [
    Color.Green, Color.Blue, Color.Purple, Color.Lime, Color.Fuchsia, Color.Teal, Color.Yellow, Color.Gray,
    Color.Aqua, Color.Navy, Color.Maroon, Color.Red, Color.Olive, Color.Silver, Color.Tomato, Color.Moccasin,
  ];

  private static readonly Color[] _pastel = [
    Color.SkyBlue, Color.LimeGreen, Color.MediumOrchid, Color.LightCoral, Color.SteelBlue, Color.YellowGreen, Color.Turquoise, Color.HotPink,
    Color.Khaki, Color.Tan, Color.DarkSeaGreen, Color.CornflowerBlue, Color.Plum, Color.CadetBlue, Color.PeachPuff, Color.LightSalmon,
  ];

  private static readonly Color[] _dark = [Color.DarkRed, Color.DarkOrange, Color.DarkGoldenrod, Color.DarkGreen, Color.DarkBlue, Color.DarkViolet];

  private static readonly Color[] _monochrome = [
    Color.FromArgb(50, 50, 50), Color.FromArgb(100, 100, 100), Color.FromArgb(150, 150, 150), Color.FromArgb(200, 200, 200),
  ];

  private static readonly Color[] _category10 = [
    Color.FromArgb(31, 119, 180), Color.FromArgb(255, 127, 14), Color.FromArgb(44, 160, 44), Color.FromArgb(214, 39, 40),
    Color.FromArgb(148, 103, 189), Color.FromArgb(140, 86, 75), Color.FromArgb(227, 119, 194), Color.FromArgb(127, 127, 127),
    Color.FromArgb(188, 189, 34), Color.FromArgb(23, 190, 207),
  ];

  private static readonly Color[] _tableau10 = [
    Color.FromArgb(78, 121, 167), Color.FromArgb(242, 142, 44), Color.FromArgb(225, 87, 89), Color.FromArgb(118, 183, 178),
    Color.FromArgb(89, 161, 79), Color.FromArgb(237, 201, 73), Color.FromArgb(175, 122, 161), Color.FromArgb(255, 157, 167),
    Color.FromArgb(156, 117, 95), Color.FromArgb(186, 176, 171),
  ];

  private static readonly Color[] _material = [
    Color.FromArgb(244, 67, 54), Color.FromArgb(233, 30, 99), Color.FromArgb(156, 39, 176), Color.FromArgb(103, 58, 183),
    Color.FromArgb(63, 81, 181), Color.FromArgb(33, 150, 243), Color.FromArgb(0, 188, 212), Color.FromArgb(0, 150, 136),
    Color.FromArgb(76, 175, 80), Color.FromArgb(255, 193, 7),
  ];

  private static readonly Color[] _brightPastel = [
    Color.FromArgb(65, 140, 240), Color.FromArgb(252, 180, 65), Color.FromArgb(224, 64, 10), Color.FromArgb(5, 100, 146),
    Color.FromArgb(191, 191, 191), Color.FromArgb(26, 59, 105), Color.FromArgb(255, 227, 130), Color.FromArgb(18, 156, 221),
    Color.FromArgb(202, 107, 75), Color.FromArgb(0, 92, 219), Color.FromArgb(243, 210, 136), Color.FromArgb(80, 99, 129),
    Color.FromArgb(241, 185, 168), Color.FromArgb(224, 131, 10), Color.FromArgb(120, 147, 190),
  ];

  private static readonly Color[] _grayscale = Grays();

  private static readonly Color[] _excel = [
    Color.FromArgb(153, 153, 255), Color.FromArgb(153, 51, 102), Color.FromArgb(255, 255, 204), Color.FromArgb(204, 255, 255),
    Color.FromArgb(102, 0, 102), Color.FromArgb(255, 128, 128), Color.FromArgb(0, 102, 204), Color.FromArgb(204, 204, 255),
    Color.FromArgb(0, 0, 128), Color.FromArgb(255, 0, 255), Color.FromArgb(255, 255, 0), Color.FromArgb(0, 255, 255),
    Color.FromArgb(128, 0, 128), Color.FromArgb(128, 0, 0), Color.FromArgb(0, 128, 128), Color.FromArgb(0, 0, 255),
  ];

  private static readonly Color[] _light = [
    Color.Lavender, Color.LavenderBlush, Color.PeachPuff, Color.LemonChiffon, Color.MistyRose,
    Color.Honeydew, Color.AliceBlue, Color.WhiteSmoke, Color.AntiqueWhite, Color.LightCyan,
  ];

  private static readonly Color[] _earth = [
    Color.FromArgb(255, 128, 0), Color.DarkGoldenrod, Color.FromArgb(192, 64, 0), Color.OliveDrab, Color.Peru,
    Color.FromArgb(192, 192, 0), Color.ForestGreen, Color.Chocolate, Color.Olive, Color.LightSeaGreen, Color.SandyBrown,
    Color.FromArgb(0, 192, 0), Color.DarkSeaGreen, Color.Firebrick, Color.SaddleBrown, Color.FromArgb(192, 0, 0),
  ];

  private static readonly Color[] _semiTransparent = [
    Color.FromArgb(150, 255, 0, 0), Color.FromArgb(150, 0, 255, 0), Color.FromArgb(150, 0, 0, 255), Color.FromArgb(150, 255, 255, 0),
    Color.FromArgb(150, 0, 255, 255), Color.FromArgb(150, 255, 0, 255), Color.FromArgb(150, 170, 120, 20), Color.FromArgb(80, 255, 0, 0),
    Color.FromArgb(80, 0, 255, 0), Color.FromArgb(80, 0, 0, 255), Color.FromArgb(80, 255, 255, 0), Color.FromArgb(80, 0, 255, 255),
    Color.FromArgb(80, 255, 0, 255), Color.FromArgb(80, 170, 120, 20), Color.FromArgb(150, 100, 120, 50), Color.FromArgb(150, 40, 90, 150),
  ];

  private static readonly Color[] _berry = [
    Color.BlueViolet, Color.MediumOrchid, Color.RoyalBlue, Color.MediumVioletRed, Color.Blue, Color.BlueViolet,
    Color.Orchid, Color.MediumSlateBlue, Color.FromArgb(192, 0, 192), Color.MediumBlue, Color.Purple,
  ];

  private static readonly Color[] _chocolate = [
    Color.Sienna, Color.Chocolate, Color.DarkRed, Color.Peru, Color.Brown, Color.SandyBrown, Color.SaddleBrown,
    Color.FromArgb(192, 64, 0), Color.Firebrick, Color.FromArgb(182, 92, 58),
  ];

  private static readonly Color[] _fire = [
    Color.Gold, Color.Red, Color.DeepPink, Color.Crimson, Color.DarkOrange, Color.Magenta, Color.Yellow,
    Color.OrangeRed, Color.MediumVioletRed, Color.FromArgb(221, 226, 33),
  ];

  private static readonly Color[] _seaGreen = [
    Color.SeaGreen, Color.MediumAquamarine, Color.SteelBlue, Color.DarkCyan, Color.CadetBlue, Color.MediumSeaGreen,
    Color.MediumTurquoise, Color.LightSteelBlue, Color.DarkSeaGreen, Color.SkyBlue,
  ];

  /// <summary>How many colours the theme palette has before it repeats.</summary>
  internal const int ThemeColors = 10;

  // Windows Forms' InitializeGrayScaleColors: 200 - i * (180 / 16) in integer arithmetic.
  private static Color[] Grays() {
    var grays = new Color[16];
    for (var i = 0; i < grays.Length; ++i) {
      var value = 200 - i * (180 / 16);
      grays[i] = Color.FromArgb(value, value, value);
    }

    return grays;
  }

  /// <summary>The fixed table of a palette, or <see langword="null"/> for <see cref="ChartColorPalette.Theme"/> and <see cref="ChartColorPalette.Custom"/>.</summary>
  internal static Color[]? Table(ChartColorPalette palette) => palette switch {
    ChartColorPalette.Soft => _soft,
    ChartColorPalette.Vivid => _vivid,
    ChartColorPalette.Bright => _bright,
    ChartColorPalette.Pastel => _pastel,
    ChartColorPalette.Dark => _dark,
    ChartColorPalette.Monochrome => _monochrome,
    ChartColorPalette.Category10 => _category10,
    ChartColorPalette.Tableau10 => _tableau10,
    ChartColorPalette.Material => _material,
    ChartColorPalette.BrightPastel => _brightPastel,
    ChartColorPalette.Grayscale => _grayscale,
    ChartColorPalette.Excel => _excel,
    ChartColorPalette.Light => _light,
    ChartColorPalette.EarthTones => _earth,
    ChartColorPalette.SemiTransparent => _semiTransparent,
    ChartColorPalette.Berry => _berry,
    ChartColorPalette.Chocolate => _chocolate,
    ChartColorPalette.Fire => _fire,
    ChartColorPalette.SeaGreen => _seaGreen,
    _ => null,
  };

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
