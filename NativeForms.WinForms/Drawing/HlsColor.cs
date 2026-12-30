using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// A colour in WinForms' integer hue-luminosity-saturation space (0–240 per channel), with the shading rules
/// <see cref="ControlPaint"/> uses for <c>Light</c>, <c>Dark</c> and their extremes, so imported code gets the
/// same shades as WinForms.
/// </summary>
/// <remarks>
/// Converted from <c>ControlPaint.HLSColor</c> of dotnet/winforms (MIT); see THIRD-PARTY-NOTICE.winforms.txt.
/// WinForms' special case for <c>SystemColors.Control</c>, which answers with the system's own light and
/// dark control colours, is left out: here those colours are shades of the theme's control colour.
/// </remarks>
internal readonly struct HlsColor {
  private const int _ShadowAdjustment = -333;
  private const int _HighlightAdjustment = 500;
  private const int _Max = 240;
  private const int _RgbMax = 255;
  private const int _Undefined = _Max * 2 / 3;

  private readonly int _hue;
  private readonly int _saturation;
  private readonly int _luminosity;

  public HlsColor(Color color) {
    int r = color.R, g = color.G, b = color.B;
    var max = Math.Max(Math.Max(r, g), b);
    var min = Math.Min(Math.Min(r, g), b);
    var sum = max + min;
    _luminosity = ((sum * _Max) + _RgbMax) / (2 * _RgbMax);

    var spread = max - min;
    if (spread == 0) {
      _saturation = 0;
      _hue = _Undefined;
      return;
    }

    _saturation = _luminosity <= _Max / 2
      ? ((spread * _Max) + (sum / 2)) / sum
      : ((spread * _Max) + (((2 * _RgbMax) - sum) / 2)) / ((2 * _RgbMax) - sum);

    var rDelta = (((max - r) * (_Max / 6)) + (spread / 2)) / spread;
    var gDelta = (((max - g) * (_Max / 6)) + (spread / 2)) / spread;
    var bDelta = (((max - b) * (_Max / 6)) + (spread / 2)) / spread;
    _hue = r == max ? bDelta - gDelta
      : g == max ? (_Max / 3) + rDelta - bDelta
      : (2 * _Max / 3) + gDelta - rDelta;
    if (_hue < 0)
      _hue += _Max;
    if (_hue > _Max)
      _hue -= _Max;
  }

  public Color Lighter(float percentLighter) {
    var zero = _luminosity;
    var one = NewLuminosity(_luminosity, _HighlightAdjustment);
    return FromHls(_hue, zero + (int)((one - zero) * percentLighter), _saturation);
  }

  public Color Darker(float percentDarker) {
    var zero = NewLuminosity(_luminosity, _ShadowAdjustment);
    return FromHls(_hue, zero - (int)(zero * percentDarker), _saturation);
  }

  /// <summary>The luminosity scaled towards white (positive <paramref name="n"/>) or black, in thousandths.</summary>
  private static int NewLuminosity(int luminosity, int n) => n > 0
    ? (int)(((luminosity * (1000L - n)) + ((_Max + 1L) * n)) / 1000)
    : luminosity * (n + 1000) / 1000;

  private static Color FromHls(int hue, int luminosity, int saturation) {
    if (saturation == 0) {
      var grey = (byte)(luminosity * _RgbMax / _Max);
      return Color.FromArgb(grey, grey, grey);
    }

    var magic2 = luminosity <= _Max / 2
      ? ((luminosity * (_Max + saturation)) + (_Max / 2)) / _Max
      : luminosity + saturation - (((luminosity * saturation) + (_Max / 2)) / _Max);
    var magic1 = (2 * luminosity) - magic2;
    return Color.FromArgb(
      (byte)(((HueToRgb(magic1, magic2, hue + (_Max / 3)) * _RgbMax) + (_Max / 2)) / _Max),
      (byte)(((HueToRgb(magic1, magic2, hue) * _RgbMax) + (_Max / 2)) / _Max),
      (byte)(((HueToRgb(magic1, magic2, hue - (_Max / 3)) * _RgbMax) + (_Max / 2)) / _Max));
  }

  private static int HueToRgb(int n1, int n2, int hue) {
    if (hue < 0)
      hue += _Max;
    if (hue > _Max)
      hue -= _Max;

    if (hue < _Max / 6)
      return n1 + ((((n2 - n1) * hue) + (_Max / 12)) / (_Max / 6));
    if (hue < _Max / 2)
      return n2;
    if (hue < _Max * 2 / 3)
      return n1 + ((((n2 - n1) * ((_Max * 2 / 3) - hue)) + (_Max / 12)) / (_Max / 6));
    return n1;
  }
}
