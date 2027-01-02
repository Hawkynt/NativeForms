namespace Hawkynt.NativeForms.Design;

/// <summary>A way of seeing a rendered form, for <see cref="VisionSimulation"/>.</summary>
public enum VisionMode {
  /// <summary>As rendered.</summary>
  Normal,

  /// <summary>No long-wavelength (red) cones: Viénot, Brettel and Mollon (1999).</summary>
  Protanopia,

  /// <summary>Shifted long-wavelength cones, by severity: Machado, Oliveira and Fernandes (2009).</summary>
  Protanomaly,

  /// <summary>No medium-wavelength (green) cones: Viénot, Brettel and Mollon (1999).</summary>
  Deuteranopia,

  /// <summary>Shifted medium-wavelength cones, by severity: Machado, Oliveira and Fernandes (2009).</summary>
  Deuteranomaly,

  /// <summary>No short-wavelength (blue) cones: Brettel, Viénot and Mollon (1997).</summary>
  Tritanopia,

  /// <summary>Weak short-wavelength cones: Brettel, Viénot and Mollon (1997), blended with the original by severity.</summary>
  Tritanomaly,

  /// <summary>No colour at all: every pixel a grey of the same relative luminance.</summary>
  Achromatopsia,

  /// <summary>Low visual acuity: a Gaussian blur in linear light whose sigma grows with severity.</summary>
  LowAcuity,

  /// <summary>Reduced contrast sensitivity: every colour pulled towards mid-grey in linear light by severity.</summary>
  ReducedContrast,
}

/// <summary>
/// Simulates colour-vision deficiencies and low vision on rendered pixels, in linear sRGB. Protanopia and
/// deuteranopia use Viénot, Brettel and Mollon (1999), their anomalous forms the matrices of Machado,
/// Oliveira and Fernandes (2009) interpolated between the published 0.1 severity steps, and both tritan
/// forms Brettel, Viénot and Mollon (1997) with two half-planes. These are the choices and the
/// precomputed sRGB constants of libDaltonLens (public domain).
/// </summary>
/// <example>
/// <code>
/// var picture = DesignRenderer.Render(surface.Scene, 1, (w, h, back) => new SoftwareBitmapSurface(w, h, back));
/// var seen = VisionSimulation.Apply(picture, VisionMode.Deuteranopia);
/// File.WriteAllBytes("deuteranopia.png", seen.Png);
/// </code>
/// </example>
public static class VisionSimulation {
  /// <summary>The severity a mode with one starts at.</summary>
  public const double DefaultSeverity = 0.6;

  /// <summary>The blur's sigma in pixels at severity 1 (<see cref="VisionMode.LowAcuity"/>).</summary>
  public const double MaxBlurSigma = 8;

  /// <summary>How much contrast is left at severity 1 (<see cref="VisionMode.ReducedContrast"/>).</summary>
  public const double MinContrast = 0.1;

  private static readonly double[] _linear = BuildLinear();

  // Machado et al. 2009, severity 0.0 to 1.0 in 0.1 steps, row-major 3x3 on linear RGB.
  private static readonly double[][] _machadoProtan = [
    [1.000000, 0.000000, -0.000000, 0.000000, 1.000000, 0.000000, -0.000000, -0.000000, 1.000000],
    [0.856167, 0.182038, -0.038205, 0.029342, 0.955115, 0.015544, -0.002880, -0.001563, 1.004443],
    [0.734766, 0.334872, -0.069637, 0.051840, 0.919198, 0.028963, -0.004928, -0.004209, 1.009137],
    [0.630323, 0.465641, -0.095964, 0.069181, 0.890046, 0.040773, -0.006308, -0.007724, 1.014032],
    [0.539009, 0.579343, -0.118352, 0.082546, 0.866121, 0.051332, -0.007136, -0.011959, 1.019095],
    [0.458064, 0.679578, -0.137642, 0.092785, 0.846313, 0.060902, -0.007494, -0.016807, 1.024301],
    [0.385450, 0.769005, -0.154455, 0.100526, 0.829802, 0.069673, -0.007442, -0.022190, 1.029632],
    [0.319627, 0.849633, -0.169261, 0.106241, 0.815969, 0.077790, -0.007025, -0.028051, 1.035076],
    [0.259411, 0.923008, -0.182420, 0.110296, 0.804340, 0.085364, -0.006276, -0.034346, 1.040622],
    [0.203876, 0.990338, -0.194214, 0.112975, 0.794542, 0.092483, -0.005222, -0.041043, 1.046265],
    [0.152286, 1.052583, -0.204868, 0.114503, 0.786281, 0.099216, -0.003882, -0.048116, 1.051998],
  ];

  private static readonly double[][] _machadoDeutan = [
    [1.000000, 0.000000, -0.000000, 0.000000, 1.000000, 0.000000, -0.000000, -0.000000, 1.000000],
    [0.866435, 0.177704, -0.044139, 0.049567, 0.939063, 0.011370, -0.003453, 0.007233, 0.996220],
    [0.760729, 0.319078, -0.079807, 0.090568, 0.889315, 0.020117, -0.006027, 0.013325, 0.992702],
    [0.675425, 0.433850, -0.109275, 0.125303, 0.847755, 0.026942, -0.007950, 0.018572, 0.989378],
    [0.605511, 0.528560, -0.134071, 0.155318, 0.812366, 0.032316, -0.009376, 0.023176, 0.986200],
    [0.547494, 0.607765, -0.155259, 0.181692, 0.781742, 0.036566, -0.010410, 0.027275, 0.983136],
    [0.498864, 0.674741, -0.173604, 0.205199, 0.754872, 0.039929, -0.011131, 0.030969, 0.980162],
    [0.457771, 0.731899, -0.189670, 0.226409, 0.731012, 0.042579, -0.011595, 0.034333, 0.977261],
    [0.422823, 0.781057, -0.203881, 0.245752, 0.709602, 0.044646, -0.011843, 0.037423, 0.974421],
    [0.392952, 0.823610, -0.216562, 0.263559, 0.690210, 0.046232, -0.011910, 0.040281, 0.971630],
    [0.367322, 0.860646, -0.227968, 0.280085, 0.672501, 0.047413, -0.011820, 0.042940, 0.968881],
  ];

  // Viénot et al. 1999 on linear sRGB with the Smith and Pokorny 1975 cone fundamentals.
  private static readonly double[] _vienotProtan = [0.11238, 0.88762, 0.00000, 0.11238, 0.88762, -0.00000, 0.00401, -0.00401, 1.00000];
  private static readonly double[] _vienotDeutan = [0.29275, 0.70725, 0.00000, 0.29275, 0.70725, -0.00000, -0.02234, 0.02234, 1.00000];

  // Brettel et al. 1997, tritan: the two half-plane projections and the normal of the plane between them, in linear RGB.
  private static readonly double[] _brettelTritan1 = [1.01277, 0.13548, -0.14826, -0.01243, 0.86812, 0.14431, 0.07589, 0.80500, 0.11911];
  private static readonly double[] _brettelTritan2 = [0.93678, 0.18979, -0.12657, 0.06154, 0.81526, 0.12320, -0.37562, 1.12767, 0.24796];
  private static readonly double[] _brettelTritanNormal = [0.03901, -0.02788, -0.01113];

  /// <summary>Whether a mode takes a severity (the anomalies, blur and reduced contrast).</summary>
  public static bool HasSeverity(VisionMode mode)
    => mode is VisionMode.Protanomaly or VisionMode.Deuteranomaly or VisionMode.Tritanomaly or VisionMode.LowAcuity or VisionMode.ReducedContrast;

  /// <summary>The name a mode is shown with.</summary>
  public static string DisplayName(VisionMode mode) => mode switch {
    VisionMode.Normal => "Normal vision",
    VisionMode.Protanopia => "Protanopia (no red)",
    VisionMode.Protanomaly => "Protanomaly (weak red)",
    VisionMode.Deuteranopia => "Deuteranopia (no green)",
    VisionMode.Deuteranomaly => "Deuteranomaly (weak green)",
    VisionMode.Tritanopia => "Tritanopia (no blue)",
    VisionMode.Tritanomaly => "Tritanomaly (weak blue)",
    VisionMode.Achromatopsia => "Achromatopsia (no colour)",
    VisionMode.LowAcuity => "Blurred vision (low acuity)",
    VisionMode.ReducedContrast => "Reduced contrast",
    _ => throw new ArgumentOutOfRangeException(nameof(mode)),
  };

  /// <summary>A mode's name in commands (<c>form.render</c>'s <c>vision</c>) and file names: <c>deuteranopia</c>, <c>lowAcuity</c>.</summary>
  public static string CommandName(VisionMode mode) {
    var name = mode.ToString();
    return char.ToLowerInvariant(name[0]) + name[1..];
  }

  /// <summary>A channel (0 to 255) of an sRGB colour in linear light (0 to 1).</summary>
  public static double ToLinear(int channel) => _linear[channel & 0xFF];

  /// <summary>A linear-light value as an sRGB channel, clamped to 0 to 255 and rounded.</summary>
  public static int ToSrgb(double linear) {
    if (!(linear > 0))
      return 0;
    if (linear >= 1)
      return 255;

    var encoded = linear < 0.0031308 ? linear * 12.92 : (1.055 * Math.Pow(linear, 1 / 2.4)) - 0.055;
    return (int)Math.Round(encoded * 255);
  }

  /// <summary>The relative luminance of a 0xAARRGGBB colour: 0.2126 R + 0.7152 G + 0.0722 B in linear light.</summary>
  public static double RelativeLuminance(int argb)
    => (0.2126 * ToLinear(argb >> 16)) + (0.7152 * ToLinear(argb >> 8)) + (0.0722 * ToLinear(argb));

  /// <summary>One 0xAARRGGBB colour as seen in a colour mode; the alpha stays. Blur and reduced contrast work on whole pictures only.</summary>
  /// <param name="argb">The colour.</param>
  /// <param name="mode">The mode; not <see cref="VisionMode.LowAcuity"/>.</param>
  /// <param name="severity">0 to 1, for the modes that take one.</param>
  public static int Apply(int argb, VisionMode mode, double severity = DefaultSeverity) {
    if (mode == VisionMode.LowAcuity)
      throw new ArgumentException("a blur works on a whole picture", nameof(mode));

    severity = Math.Clamp(severity, 0, 1);
    var r = ToLinear(argb >> 16);
    var g = ToLinear(argb >> 8);
    var b = ToLinear(argb);
    double[]? matrix = null;
    var blend = 1.0;
    switch (mode) {
      case VisionMode.Normal:
        return argb;
      case VisionMode.Protanopia:
        matrix = _vienotProtan;
        break;
      case VisionMode.Deuteranopia:
        matrix = _vienotDeutan;
        break;
      case VisionMode.Protanomaly:
        matrix = Machado(_machadoProtan, severity);
        break;
      case VisionMode.Deuteranomaly:
        matrix = Machado(_machadoDeutan, severity);
        break;
      case VisionMode.Tritanopia:
      case VisionMode.Tritanomaly:
        var side = (r * _brettelTritanNormal[0]) + (g * _brettelTritanNormal[1]) + (b * _brettelTritanNormal[2]);
        matrix = side >= 0 ? _brettelTritan1 : _brettelTritan2;
        if (mode == VisionMode.Tritanomaly)
          blend = severity;
        break;
      case VisionMode.Achromatopsia:
        var y = (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
        return Pack(argb, y, y, y);
      case VisionMode.ReducedContrast:
        var grey = ToLinear(128);
        var keep = 1 - ((1 - MinContrast) * severity);
        return Pack(argb, grey + ((r - grey) * keep), grey + ((g - grey) * keep), grey + ((b - grey) * keep));
      default:
        throw new ArgumentOutOfRangeException(nameof(mode));
    }

    var cr = (matrix[0] * r) + (matrix[1] * g) + (matrix[2] * b);
    var cg = (matrix[3] * r) + (matrix[4] * g) + (matrix[5] * b);
    var cb = (matrix[6] * r) + (matrix[7] * g) + (matrix[8] * b);
    return Pack(argb, r + ((cr - r) * blend), g + ((cg - g) * blend), b + ((cb - b) * blend));
  }

  /// <summary>Row-major 0xAARRGGBB pixels as seen in a mode, as a new array.</summary>
  /// <param name="argb">The pixels.</param>
  /// <param name="width">The picture's width.</param>
  /// <param name="height">The picture's height.</param>
  /// <param name="mode">The mode.</param>
  /// <param name="severity">0 to 1, for the modes that take one.</param>
  public static int[] Apply(ReadOnlySpan<int> argb, int width, int height, VisionMode mode, double severity = DefaultSeverity) {
    ArgumentOutOfRangeException.ThrowIfNegative(width);
    ArgumentOutOfRangeException.ThrowIfNegative(height);
    if (argb.Length < width * height)
      throw new ArgumentException("fewer pixels than width times height", nameof(argb));

    if (mode == VisionMode.LowAcuity)
      return Blur(argb, width, height, MaxBlurSigma * Math.Clamp(severity, 0, 1));

    var result = new int[width * height];
    Dictionary<int, int> seen = [];
    for (var i = 0; i < result.Length; ++i) {
      // A form has few distinct colours; most pixels are a lookup.
      var pixel = argb[i];
      if (!seen.TryGetValue(pixel, out var shown)) {
        shown = Apply(pixel, mode, severity);
        seen[pixel] = shown;
      }

      result[i] = shown;
    }

    return result;
  }

  /// <summary>A rendering as seen in a mode, with its PNG encoded again.</summary>
  public static DesignRendering Apply(DesignRendering picture, VisionMode mode, double severity = DefaultSeverity) {
    ArgumentNullException.ThrowIfNull(picture);
    if (mode == VisionMode.Normal)
      return picture;

    var pixels = Apply(picture.Argb, picture.Width, picture.Height, mode, severity);
    return new(picture.Width, picture.Height, pixels, PngWriter.Encode(picture.Width, picture.Height, pixels));
  }

  /// <summary>Two pictures next to each other with a gap, on a background: a side-by-side comparison.</summary>
  public static DesignRendering SideBySide(DesignRendering left, DesignRendering right, int gap = 8, int background = unchecked((int)0xFFFFFFFF)) {
    ArgumentNullException.ThrowIfNull(left);
    ArgumentNullException.ThrowIfNull(right);
    ArgumentOutOfRangeException.ThrowIfNegative(gap);
    var width = left.Width + gap + right.Width;
    var height = Math.Max(left.Height, right.Height);
    var pixels = new int[width * height];
    Array.Fill(pixels, background);
    Copy(left, 0);
    Copy(right, left.Width + gap);
    return new(width, height, pixels, PngWriter.Encode(width, height, pixels));

    void Copy(DesignRendering picture, int x) {
      for (var row = 0; row < picture.Height; ++row)
        Array.Copy(picture.Argb, row * picture.Width, pixels, (row * width) + x, picture.Width);
    }
  }

  private static double[] Machado(double[][] table, double severity) {
    var lower = Math.Min(9, (int)Math.Floor(severity * 10));
    var t = (severity * 10) - lower;
    var a = table[lower];
    var b = table[lower + 1];
    var m = new double[9];
    for (var i = 0; i < 9; ++i)
      m[i] = a[i] + ((b[i] - a[i]) * t);

    return m;
  }

  private static int[] Blur(ReadOnlySpan<int> argb, int width, int height, double sigma) {
    var count = width * height;
    var result = new int[count];
    if (sigma < 0.3) {
      argb[..count].CopyTo(result);
      return result;
    }

    var radius = (int)Math.Ceiling(3 * sigma);
    var kernel = new double[(2 * radius) + 1];
    var sum = 0.0;
    for (var i = -radius; i <= radius; ++i)
      sum += kernel[i + radius] = Math.Exp(-(i * i) / (2 * sigma * sigma));
    for (var i = 0; i < kernel.Length; ++i)
      kernel[i] /= sum;

    // Linear light per channel, blurred along rows, then along columns, edges clamped.
    var channels = new double[3][];
    for (var c = 0; c < 3; ++c) {
      var shift = 16 - (8 * c);
      var plane = new double[count];
      for (var i = 0; i < count; ++i)
        plane[i] = ToLinear(argb[i] >> shift);

      var pass = new double[count];
      for (var y = 0; y < height; ++y)
        for (var x = 0; x < width; ++x) {
          var v = 0.0;
          for (var k = -radius; k <= radius; ++k)
            v += kernel[k + radius] * plane[(y * width) + Math.Clamp(x + k, 0, width - 1)];
          pass[(y * width) + x] = v;
        }

      for (var y = 0; y < height; ++y)
        for (var x = 0; x < width; ++x) {
          var v = 0.0;
          for (var k = -radius; k <= radius; ++k)
            v += kernel[k + radius] * pass[(Math.Clamp(y + k, 0, height - 1) * width) + x];
          plane[(y * width) + x] = v;
        }

      channels[c] = plane;
    }

    for (var i = 0; i < count; ++i)
      result[i] = Pack(argb[i], channels[0][i], channels[1][i], channels[2][i]);

    return result;
  }

  private static int Pack(int alphaFrom, double r, double g, double b)
    => (int)((uint)alphaFrom & 0xFF000000) | (ToSrgb(r) << 16) | (ToSrgb(g) << 8) | ToSrgb(b);

  private static double[] BuildLinear() {
    var table = new double[256];
    for (var i = 0; i < 256; ++i) {
      var v = i / 255.0;
      table[i] = v < 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    return table;
  }
}
