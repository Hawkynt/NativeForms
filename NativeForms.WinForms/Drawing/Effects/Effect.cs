using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The base of GDI+'s image effects (<c>System.Drawing.Imaging.Effects</c>, #768), which <c>image.ApplyEffect(effect)</c>
/// and <c>image.WithEffect(effect)</c> of <see cref="ImageEffectsCompat"/> run over an image's pixels. They run in managed
/// code on every platform and give the pixels GDI+ gives.
/// </summary>
/// <remarks>The members and the four fixed matrices follow <c>System.Drawing.Common</c> of dotnet/winforms, MIT licence, © .NET Foundation and Contributors.</remarks>
public abstract class Effect : IDisposable {
  private protected Effect() { }

  /// <summary>Whether the effect was disposed; it can then no longer be applied.</summary>
  internal bool IsDisposed { get; private set; }

  /// <summary>Runs the effect over <paramref name="area"/> of 0xAARRGGBB pixels, <paramref name="width"/> to a row.</summary>
  internal abstract void Apply(Span<int> pixels, int width, Rectangle area);

  /// <summary>Ends the effect's use.</summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>Ends the effect's use; it holds no native object.</summary>
  protected virtual void Dispose(bool disposing) => this.IsDisposed = true;

  /// <summary>What GDI+ throws for a parameter out of its range.</summary>
  private protected static void Require(bool valid) {
    if (!valid)
      throw new ArgumentException("Parameter is not valid.");
  }

  private protected static bool Within(int value, int low, int high) => value >= low && value <= high;
}

/// <summary>An effect that looks each channel up in a table of its own.</summary>
public abstract class TableEffect : Effect {
  private protected TableEffect() { }

  private protected byte[]? Red { get; init; }
  private protected byte[]? Green { get; init; }
  private protected byte[]? Blue { get; init; }
  private protected byte[]? Alpha { get; init; }

  internal override void Apply(Span<int> pixels, int width, Rectangle area) {
    var (red, green, blue, alpha) = (this.Red, this.Green, this.Blue, this.Alpha);
    for (var y = area.Top; y < area.Bottom; ++y)
      foreach (ref var pixel in pixels.Slice((y * width) + area.Left, area.Width)) {
        var c = (uint)pixel;
        uint a = c >> 24, r = (c >> 16) & 0xFF, g = (c >> 8) & 0xFF, b = c & 0xFF;
        if (red is not null)
          r = red[r];
        if (green is not null)
          g = green[g];
        if (blue is not null)
          b = blue[b];
        if (alpha is not null)
          a = alpha[a];
        pixel = (int)((a << 24) | (r << 16) | (g << 8) | b);
      }
  }
}

/// <summary>GDI+'s brightness and contrast.</summary>
public class BrightnessContrastEffect : TableEffect {
  /// <summary>Makes the effect; 0 changes nothing.</summary>
  /// <param name="brightnessLevel">-255 (black) to 255 (white).</param>
  /// <param name="contrastLevel">-100 (one grey) to 100 (black and white).</param>
  /// <exception cref="ArgumentException">A level is out of its range.</exception>
  public BrightnessContrastEffect(int brightnessLevel, int contrastLevel) {
    Require(Within(brightnessLevel, -255, 255) && Within(contrastLevel, -100, 100));
    this.BrightnessLevel = brightnessLevel;
    this.ContrastLevel = contrastLevel;
    if (brightnessLevel != 0 || contrastLevel != 0)
      this.Red = this.Green = this.Blue = EffectTables.BrightnessContrast(brightnessLevel, contrastLevel);
  }

  /// <summary>The brightness, -255 to 255.</summary>
  public int BrightnessLevel { get; }

  /// <summary>The contrast, -100 to 100.</summary>
  public int ContrastLevel { get; }
}

/// <summary>GDI+'s colour balance: each channel made weaker or stronger.</summary>
public class ColorBalanceEffect : TableEffect {
  /// <summary>Makes the effect; each amount is -100 (toward the first colour) to 100 (toward the second), 0 changes nothing.</summary>
  /// <exception cref="ArgumentException">An amount is out of its range.</exception>
  public ColorBalanceEffect(int cyanRed, int magentaGreen, int yellowBlue) {
    Require(Within(cyanRed, -100, 100) && Within(magentaGreen, -100, 100) && Within(yellowBlue, -100, 100));
    this.CyanRed = cyanRed;
    this.MagentaGreen = magentaGreen;
    this.YellowBlue = yellowBlue;
    this.Red = EffectTables.Balance(cyanRed);
    this.Green = EffectTables.Balance(magentaGreen);
    this.Blue = EffectTables.Balance(yellowBlue);
  }

  /// <summary>From cyan (-100) to red (100).</summary>
  public int CyanRed { get; }

  /// <summary>From magenta (-100) to green (100).</summary>
  public int MagentaGreen { get; }

  /// <summary>From yellow (-100) to blue (100).</summary>
  public int YellowBlue { get; }
}

/// <summary>GDI+'s levels: what becomes black, what becomes white and the gamma between.</summary>
public class LevelsEffect : TableEffect {
  /// <summary>Makes the effect; 100, 0, 0 changes nothing.</summary>
  /// <param name="highlight">0 to 100: values above this percentage become white.</param>
  /// <param name="midtone">-100 (darker) to 100 (lighter).</param>
  /// <param name="shadow">0 to 100: values below this percentage become black.</param>
  /// <exception cref="ArgumentException">A value is out of its range.</exception>
  public LevelsEffect(int highlight, int midtone, int shadow) {
    Require(Within(highlight, 0, 100) && Within(midtone, -100, 100) && Within(shadow, 0, 100));
    this.Highlight = highlight;
    this.Midtone = midtone;
    this.Shadow = shadow;
    this.Red = this.Green = this.Blue = EffectTables.Levels(highlight, midtone, shadow);
  }

  /// <summary>The percentage above which values become white.</summary>
  public int Highlight { get; }

  /// <summary>The midtone adjustment, -100 to 100.</summary>
  public int Midtone { get; }

  /// <summary>The percentage below which values become black.</summary>
  public int Shadow { get; }
}

/// <summary>GDI+'s lookup tables, one for each channel.</summary>
public class ColorLookupTableEffect : TableEffect {
  /// <summary>Makes the effect from tables of up to 256 entries; missing entries are 0.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A table has more than 256 entries.</exception>
  public ColorLookupTableEffect(byte[] redLookupTable, byte[] greenLookupTable, byte[] blueLookupTable, byte[] alphaLookupTable)
    : this(redLookupTable.AsSpan(), greenLookupTable, blueLookupTable, alphaLookupTable) { }

  /// <summary>Makes the effect from tables of up to 256 entries; missing entries are 0.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A table has more than 256 entries.</exception>
  public ColorLookupTableEffect(ReadOnlySpan<byte> redLookupTable, ReadOnlySpan<byte> greenLookupTable, ReadOnlySpan<byte> blueLookupTable, ReadOnlySpan<byte> alphaLookupTable) {
    this.Red = Copy(redLookupTable, nameof(redLookupTable));
    this.Green = Copy(greenLookupTable, nameof(greenLookupTable));
    this.Blue = Copy(blueLookupTable, nameof(blueLookupTable));
    this.Alpha = Copy(alphaLookupTable, nameof(alphaLookupTable));
  }

  /// <summary>The red table, 256 entries.</summary>
  public ReadOnlyMemory<byte> RedLookupTable => this.Red;

  /// <summary>The green table, 256 entries.</summary>
  public ReadOnlyMemory<byte> GreenLookupTable => this.Green;

  /// <summary>The blue table, 256 entries.</summary>
  public ReadOnlyMemory<byte> BlueLookupTable => this.Blue;

  /// <summary>The alpha table, 256 entries.</summary>
  public ReadOnlyMemory<byte> AlphaLookupTable => this.Alpha;

  private static byte[] Copy(ReadOnlySpan<byte> table, string name) {
    ArgumentOutOfRangeException.ThrowIfGreaterThan(table.Length, 256, name);
    var copy = new byte[256];
    table.CopyTo(copy);
    return copy;
  }
}

/// <summary>GDI+'s tint: a hue made stronger or weaker, the luminance kept.</summary>
public class TintEffect : Effect {
  private readonly int _amount;
  private readonly (byte R, byte G, byte B) _tint;

  /// <summary>Makes the effect from a colour's hue; an empty colour and white tint nothing.</summary>
  /// <exception cref="ArgumentException"><paramref name="amount"/> is not in -100 to 100.</exception>
  public TintEffect(Color color, int amount) : this((int)color.GetHue(), color.IsEmpty || color == Color.White ? 0 : amount) { }

  /// <summary>Makes the effect; an amount of 0 changes nothing.</summary>
  /// <param name="hue">The hue in degrees, 0 to 360.</param>
  /// <param name="amount">-100 (the hue weakened) to 100 (strengthened).</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="hue"/> is not in 0 to 360.</exception>
  /// <exception cref="ArgumentException"><paramref name="amount"/> is not in -100 to 100.</exception>
  public TintEffect(int hue, int amount) {
    if (!Within(hue, 0, 360))
      throw new ArgumentOutOfRangeException(nameof(hue));
    Require(Within(amount, -100, 100));
    this.Hue = hue;
    this.Amount = amount;
    _amount = ((FloorSingle)amount * 2.55f).Round();
    // The hue on a circle of 256 steps; GDI+ counts it from -180.
    _tint = FullColour((byte)((FloorSingle)(hue > 180 ? hue - 360 : hue) * 255f / 360f).Round());
  }

  /// <summary>The hue in degrees, 0 to 360.</summary>
  public int Hue { get; }

  /// <summary>How much the hue is strengthened, -100 to 100.</summary>
  public int Amount { get; }

  internal override void Apply(Span<int> pixels, int width, Rectangle area) {
    var kept = 255 - _amount;
    for (var y = area.Top; y < area.Bottom; ++y)
      foreach (ref var pixel in pixels.Slice((y * width) + area.Left, area.Width)) {
        int r = (pixel >> 16) & 0xFF, g = (pixel >> 8) & 0xFF, b = pixel & 0xFF;
        var strength = Math.Max(r, Math.Max(g, b)) * _amount >> 8;
        var red = (r * kept) + (strength * _tint.R);
        var green = (g * kept) + (strength * _tint.G);
        var blue = (b * kept) + (strength * _tint.B);
        // The luminance the tint took or gave, handed back to every channel.
        var light = ((r - (red >> 8)) * 0x36) + ((g - (green >> 8)) * 0xB7) + ((b - (blue >> 8)) * 0x13);
        pixel = (pixel & unchecked((int)0xFF000000)) | (Byte(light + red) << 16) | (Byte(light + green) << 8) | Byte(light + blue);
      }

    static int Byte(int fixedPoint) => Math.Clamp(fixedPoint >> 8, 0, 255);
  }

  /// <summary>The fully saturated colour of a hue in 1/256 of the circle, at the lightness 127 GDI+ takes; whole-number arithmetic with 43 steps to a sixth.</summary>
  private static (byte R, byte G, byte B) FullColour(int hue) {
    const int high = 254;
    return hue switch {
      < 0x2C => (high, Part(hue), 0),
      < 0x56 => (Part(0x55 - hue), high, 0),
      < 0x81 => (0, high, Part(hue - 0x55)),
      < 0xAB => (0, Part(0xAA - hue), high),
      < 0xD6 => (Part(hue - 0xAA), 0, high),
      _ => (high, 0, Part(0xFF - hue)),
    };

    static byte Part(int steps) => (byte)(steps * high / 43);
  }
}

/// <summary>GDI+'s Gaussian blur.</summary>
/// <remarks>Below a radius of 20 GDI+ blurs along the rows only, on Windows 10 and 11; converted code looks the same here.</remarks>
public class BlurEffect : Effect {
  /// <summary>Makes the effect; a radius of 0 changes nothing.</summary>
  /// <param name="radius">The radius in pixels, 0 to 256.</param>
  /// <param name="expandEdge">Whether the edges fade out as if nothing lay beyond them; else the picture is mirrored there.</param>
  /// <exception cref="ArgumentException"><paramref name="radius"/> is out of its range.</exception>
  public BlurEffect(float radius, bool expandEdge) {
    Require(radius is >= 0 and <= 256);
    this.Radius = radius;
    this.ExpandEdge = expandEdge;
  }

  /// <summary>The radius in pixels.</summary>
  public float Radius { get; }

  /// <summary>Whether the edges fade out.</summary>
  public bool ExpandEdge { get; }

  internal override void Apply(Span<int> pixels, int width, Rectangle area) {
    if (this.Radius != 0)
      new Convolution(this.Radius).Run(pixels, pixels, width, area, this.ExpandEdge);
  }
}

/// <summary>GDI+'s sharpening: the picture less its blurred copy (an unsharp mask).</summary>
public class SharpenEffect : Effect {
  /// <summary>Makes the effect.</summary>
  /// <param name="radius">The radius in pixels, 0 to 256.</param>
  /// <param name="amount">How much to sharpen, 0 to 100.</param>
  /// <exception cref="ArgumentException">A value is out of its range.</exception>
  public SharpenEffect(float radius, float amount) {
    Require(radius is >= 0 and <= 256 && amount is >= 0 and <= 100);
    this.Radius = radius;
    this.Amount = amount;
  }

  /// <summary>The radius in pixels.</summary>
  public float Radius { get; }

  /// <summary>How much to sharpen, 0 to 100.</summary>
  public float Amount { get; }

  internal override void Apply(Span<int> pixels, int width, Rectangle area) {
    var blurred = new int[pixels.Length];
    if (this.Radius == 0)
      pixels.CopyTo(blurred);
    else
      new Convolution(this.Radius).Run(pixels, blurred, width, area, false);

    double share = ((FloorSingle)0.4f - ((FloorSingle)this.Amount * 0.4f / 100f) + 0.6f).Value;
    var own = Fixed(share / (share + share - 1));
    var mask = Fixed((1 - share) / (share + share - 1));
    for (var y = area.Top; y < area.Bottom; ++y)
      for (var i = (y * width) + area.Left; i < (y * width) + area.Right; ++i) {
        var (p, q) = (pixels[i], blurred[i]);
        int r = Mix(p >> 16, q >> 16), g = Mix(p >> 8, q >> 8), b = Mix(p, q);
        // GDI+ keeps the alpha at least at the largest channel, as if the colour were premultiplied.
        var a = Math.Max(Mix(p >> 24, q >> 24), Math.Max(r, Math.Max(g, b)));
        pixels[i] = (a << 24) | (r << 16) | (g << 8) | b;
      }

    static int Fixed(double factor) => (int)((FloorSingle.Of(factor) * 262144f) + 2048f).Value >> 12;

    int Mix(int value, int soft) => Math.Clamp((((value & 0xFF) * own) - ((soft & 0xFF) * mask) + 32) >> 6, 0, 255);
  }
}

/// <summary>GDI+'s colour matrix as an effect: every pixel's channels times a 5 × 5 matrix.</summary>
public class ColorMatrixEffect : Effect {
  /// <summary>Makes the effect.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="matrix"/> is <see langword="null"/>.</exception>
  public ColorMatrixEffect(ColorMatrix matrix) {
    ArgumentNullException.ThrowIfNull(matrix);
    this.Matrix = matrix;
    for (var row = 0; row < 5; ++row)
      for (var column = 0; column < 4; ++column)
        _cells[(row * 4) + column] = row == 4 ? matrix[row, column] * (FloorSingle)255f : matrix[row, column];
  }

  // The matrix as it was when the effect was made, as GDI+ copies it; the offsets scaled to bytes.
  private readonly FloorSingle[] _cells = new FloorSingle[20];

  /// <summary>The matrix the effect was made from.</summary>
  public ColorMatrix Matrix { get; }

  internal override void Apply(Span<int> pixels, int width, Rectangle area) {
    for (var y = area.Top; y < area.Bottom; ++y)
      foreach (ref var pixel in pixels.Slice((y * width) + area.Left, area.Width)) {
        FloorSingle a = (pixel >> 24) & 0xFF, r = (pixel >> 16) & 0xFF, g = (pixel >> 8) & 0xFF, b = pixel & 0xFF;
        pixel = (Channel(3) << 24) | (Channel(0) << 16) | (Channel(1) << 8) | Channel(2);

        int Channel(int c) => ((r * _cells[c]) + (g * _cells[4 + c]) + (b * _cells[8 + c]) + (a * _cells[12 + c]) + _cells[16 + c]).ToByte();
      }
  }
}

/// <summary>GDI+'s sepia tone.</summary>
public sealed class SepiaEffect : ColorMatrixEffect {
  /// <summary>Makes the effect.</summary>
  public SepiaEffect() : base(new(0.393f, 0.349f, 0.272f, 0, 0, 0.769f, 0.686f, 0.534f, 0, 0, 0.189f, 0.168f, 0.131f, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1)) { }
}

/// <summary>GDI+'s grey tones.</summary>
public sealed class GrayScaleEffect : ColorMatrixEffect {
  /// <summary>Makes the effect.</summary>
  public GrayScaleEffect() : base(new(0.299f, 0.299f, 0.299f, 0, 0, 0.587f, 0.587f, 0.587f, 0, 0, 0.114f, 0.114f, 0.114f, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1)) { }
}

/// <summary>GDI+'s negative.</summary>
public sealed class InvertEffect : ColorMatrixEffect {
  /// <summary>Makes the effect.</summary>
  public InvertEffect() : base(new(-1, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 1, 1, 1, 1, 1)) { }
}

/// <summary>GDI+'s stronger colours.</summary>
public sealed class VividEffect : ColorMatrixEffect {
  /// <summary>Makes the effect.</summary>
  public VividEffect() : base(new(1.2f, -0.1f, -0.1f, 0, 0, -0.1f, 1.2f, -0.1f, 0, 0, -0.1f, -0.1f, 1.2f, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1)) { }
}
