namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>The channels a <see cref="ColorCurveEffect"/> adjusts, with GDI+'s values.</summary>
public enum CurveChannel {
  /// <summary>Red, green and blue alike.</summary>
  All = 0,

  /// <summary>Red.</summary>
  Red = 1,

  /// <summary>Green.</summary>
  Green = 2,

  /// <summary>Blue.</summary>
  Blue = 3,
}

/// <summary>The base of GDI+'s curve effects: one adjustment of the tone curve of one or all channels.</summary>
public abstract class ColorCurveEffect : TableEffect {
  private protected ColorCurveEffect(CurveAdjustment adjustment, CurveChannel channel, int adjustValue, int low, int high) {
    Require(Within(adjustValue, low, high));
    this.Channel = channel;
    this.AdjustValue = adjustValue;
    var table = EffectTables.Curve(adjustment, adjustValue);
    // GDI+ takes a channel it does not know for all of them.
    var all = channel is not (CurveChannel.Red or CurveChannel.Green or CurveChannel.Blue);
    this.Red = all || channel == CurveChannel.Red ? table : null;
    this.Green = all || channel == CurveChannel.Green ? table : null;
    this.Blue = all || channel == CurveChannel.Blue ? table : null;
  }

  /// <summary>The channel adjusted.</summary>
  public CurveChannel Channel { get; }

  private protected int AdjustValue { get; }
}

/// <summary>GDI+'s exposure: the curve shifted along the input, -256 (darker) to 256 (lighter).</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="exposure">-256 to 256; 0 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="exposure"/> is out of its range.</exception>
public class ExposureCurveEffect(CurveChannel channel, int exposure) : ColorCurveEffect(CurveAdjustment.Exposure, channel, exposure, -256, 256) {
  /// <summary>The exposure.</summary>
  public int Exposure => this.AdjustValue;
}

/// <summary>GDI+'s density: the curve shifted along the output, -256 (darker) to 256 (lighter).</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="density">-256 to 256; 0 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="density"/> is out of its range.</exception>
public class DensityCurveEffect(CurveChannel channel, int density) : ColorCurveEffect(CurveAdjustment.Density, channel, density, -256, 256) {
  /// <summary>The density.</summary>
  public int Density => this.AdjustValue;
}

/// <summary>GDI+'s contrast curve: the dark and the light halves bent apart or together.</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="contrast">-100 to 100; 0 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="contrast"/> is out of its range.</exception>
public class ContrastCurveEffect(CurveChannel channel, int contrast) : ColorCurveEffect(CurveAdjustment.Contrast, channel, contrast, -100, 100) {
  /// <summary>The contrast.</summary>
  public int Contrast => this.AdjustValue;
}

/// <summary>GDI+'s highlights: the light half of the curve bent.</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="highlight">-100 (darker) to 100 (lighter); 0 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="highlight"/> is out of its range.</exception>
public class HighlightCurveEffect(CurveChannel channel, int highlight) : ColorCurveEffect(CurveAdjustment.Highlight, channel, highlight, -100, 100) {
  /// <summary>The highlight adjustment.</summary>
  public int Highlight => this.AdjustValue;
}

/// <summary>GDI+'s shadows: the dark half of the curve bent.</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="shadow">-100 (darker) to 100 (lighter); 0 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="shadow"/> is out of its range.</exception>
public class ShadowCurveEffect(CurveChannel channel, int shadow) : ColorCurveEffect(CurveAdjustment.Shadow, channel, shadow, -100, 100) {
  /// <summary>The shadow adjustment.</summary>
  public int Shadow => this.AdjustValue;
}

/// <summary>GDI+'s midtones: a gamma curve.</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="midtone">-100 (darker) to 100 (lighter); 0 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="midtone"/> is out of its range.</exception>
public class MidtoneCurveEffect(CurveChannel channel, int midtone) : ColorCurveEffect(CurveAdjustment.Midtone, channel, midtone, -100, 100) {
  /// <summary>The midtone adjustment.</summary>
  public int Midtone => this.AdjustValue;
}

/// <summary>GDI+'s white saturation: the value that becomes white, everything below stretched.</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="whiteSaturation">1 to 255; 255 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="whiteSaturation"/> is out of its range.</exception>
public class WhiteSaturationCurveEffect(CurveChannel channel, int whiteSaturation) : ColorCurveEffect(CurveAdjustment.WhiteSaturation, channel, whiteSaturation, 1, 255) {
  /// <summary>The value that becomes white.</summary>
  public int WhiteSaturation => this.AdjustValue;
}

/// <summary>GDI+'s black saturation: the value that becomes black, everything above stretched.</summary>
/// <param name="channel">The channel to adjust.</param>
/// <param name="blackSaturation">0 to 254; 0 changes nothing.</param>
/// <exception cref="ArgumentException"><paramref name="blackSaturation"/> is out of its range.</exception>
public class BlackSaturationCurveEffect(CurveChannel channel, int blackSaturation) : ColorCurveEffect(CurveAdjustment.BlackSaturation, channel, blackSaturation, 0, 254) {
  /// <summary>The value that becomes black.</summary>
  public int BlackSaturation => this.AdjustValue;
}
