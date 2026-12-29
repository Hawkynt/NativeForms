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
  private static readonly Color[] _bright = [
    Color.Green, Color.Blue, Color.Purple, Color.Lime, Color.Fuchsia, Color.Teal, Color.Yellow, Color.Gray,
    Color.Aqua, Color.Navy, Color.Maroon, Color.Red, Color.Olive, Color.Silver, Color.Tomato, Color.Moccasin,
  ];

  private static readonly Color[] _pastel = [
    Color.SkyBlue, Color.LimeGreen, Color.MediumOrchid, Color.LightCoral, Color.SteelBlue, Color.YellowGreen, Color.Turquoise, Color.HotPink,
    Color.Khaki, Color.Tan, Color.DarkSeaGreen, Color.CornflowerBlue, Color.Plum, Color.CadetBlue, Color.PeachPuff, Color.LightSalmon,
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
  internal const int ThemeColors = CommonPalettes.ThemeColors;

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
    ChartColorPalette.Soft => CommonPalettes.Soft,
    ChartColorPalette.Vivid => CommonPalettes.Vivid,
    ChartColorPalette.Bright => _bright,
    ChartColorPalette.Pastel => _pastel,
    ChartColorPalette.Dark => CommonPalettes.Dark,
    ChartColorPalette.Monochrome => CommonPalettes.Monochrome,
    ChartColorPalette.Category10 => CommonPalettes.Category10,
    ChartColorPalette.Tableau10 => CommonPalettes.Tableau10,
    ChartColorPalette.Material => CommonPalettes.Material,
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

  /// <inheritdoc cref="CommonPalettes.FillTheme"/>
  internal static void FillTheme(ITheme theme, Span<Color> into) => CommonPalettes.FillTheme(theme, into);
}
