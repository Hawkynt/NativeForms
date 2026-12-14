namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The xBRZ pixel-art scaler (Zenju's algorithm, release 1.9 behaviour) at 2× to 6×: an icon enlarged
/// by a whole factor keeps hard edges where its art has them and smooths the stair-steps of diagonals
/// and curves, where nearest-neighbour would only make the steps bigger and a bilinear filter would
/// blur everything.
/// </summary>
/// <remarks>
/// <para>
/// Converted from <c>Xbrz19</c> in Hawkynt's C# Framework Extensions
/// (<c>System.Drawing.Extensions/ColorProcessing/Resizing/Rescalers/Xbrz.cs</c>), with the
/// configuration that library's fast path uses: exact colour equality, the squared CompuPhase colour
/// distance and integer blends rounded to nearest, out-of-range neighbours clamped to the edge. That
/// library is generic over colour spaces; this is the one instance of it an icon needs, over 32-bit
/// pixels. See <c>THIRD-PARTY-NOTICE.Xbrz.txt</c>.
/// </para>
/// <para>
/// The pixels are taken as they come and every channel, alpha included, is blended alike. Feed it
/// premultiplied pixels — as <see cref="ScaleIcon"/> does — so a blend towards a transparent
/// neighbour fades the colour out instead of darkening it.
/// </para>
/// </remarks>
internal static class Xbrz {

  internal const int MinScale = 2;
  internal const int MaxScale = 6;

  private enum Blend : byte { None = 0, Normal = 1, Dominant = 2 }

  // (row, column) of each output cell after 0–3 quarter turns clockwise, per scale.
  private static readonly (int Row, int Column)[,,,] Rotated = BuildRotations();

  // Index into a 3×3 kernel (row-major a..i) of each position after 0–3 quarter turns.
  private static readonly int[][] Rot3x3 = [
    [0, 1, 2, 3, 4, 5, 6, 7, 8],
    [6, 3, 0, 7, 4, 1, 8, 5, 2],
    [8, 7, 6, 5, 4, 3, 2, 1, 0],
    [2, 5, 8, 1, 4, 7, 0, 3, 6],
  ];

  private static (int, int)[,,,] BuildRotations() {
    var table = new (int, int)[MaxScale + 1, 4, MaxScale, MaxScale];
    for (var scale = MinScale; scale <= MaxScale; ++scale)
      for (var i = 0; i < scale; ++i)
        for (var j = 0; j < scale; ++j) {
          var (row, column) = (i, j);
          for (var rotation = 0; rotation < 4; ++rotation) {
            table[scale, rotation, i, j] = (row, column);
            (row, column) = (scale - 1 - column, row);
          }
        }

    return table;
  }

  /// <summary>
  /// Enlarges straight-alpha ARGB pixels by <paramref name="scale"/>: premultiplied for the scaler and
  /// straightened again afterwards.
  /// </summary>
  internal static int[] ScaleIcon(ReadOnlySpan<int> argb, int width, int height, int scale) {
    var premultiplied = new uint[argb.Length];
    for (var i = 0; i < argb.Length; ++i)
      premultiplied[i] = Premultiply((uint)argb[i]);

    var scaled = Scale(premultiplied, width, height, scale);
    var result = new int[scaled.Length];
    for (var i = 0; i < scaled.Length; ++i)
      result[i] = (int)Straighten(scaled[i]);

    return result;
  }

  private static uint Premultiply(uint pixel) {
    var a = pixel >> 24;
    if (a == 0xFF)
      return pixel;
    if (a == 0)
      return 0;

    var r = (((pixel >> 16) & 0xFF) * a + 127) / 255;
    var g = (((pixel >> 8) & 0xFF) * a + 127) / 255;
    var b = ((pixel & 0xFF) * a + 127) / 255;
    return (a << 24) | (r << 16) | (g << 8) | b;
  }

  private static uint Straighten(uint pixel) {
    var a = pixel >> 24;
    if (a is 0xFF or 0)
      return a == 0 ? 0 : pixel;

    var r = Math.Min(255, (((pixel >> 16) & 0xFF) * 255 + (a / 2)) / a);
    var g = Math.Min(255, (((pixel >> 8) & 0xFF) * 255 + (a / 2)) / a);
    var b = Math.Min(255, ((pixel & 0xFF) * 255 + (a / 2)) / a);
    return (a << 24) | (r << 16) | (g << 8) | b;
  }

  /// <summary>Scales 0xAARRGGBB pixels, row-major, by <paramref name="scale"/> (2–6).</summary>
  /// <exception cref="ArgumentOutOfRangeException">The scale is outside 2–6 or a size is not positive.</exception>
  /// <exception cref="ArgumentException">The pixel count is not <c>width * height</c>.</exception>
  internal static uint[] Scale(ReadOnlySpan<uint> source, int width, int height, int scale) {
    ArgumentOutOfRangeException.ThrowIfLessThan(scale, MinScale);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(scale, MaxScale);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    if (source.Length != width * height)
      throw new ArgumentException($"Expected {width * height} pixels ({width}×{height}), got {source.Length}.", nameof(source));

    var stride = width * scale;
    var target = new uint[stride * height * scale];
    Span<uint> window = stackalloc uint[25];
    Span<uint> kernel = stackalloc uint[9];
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x) {
        for (var dy = -2; dy <= 2; ++dy) {
          var row = Math.Clamp(y + dy, 0, height - 1) * width;
          for (var dx = -2; dx <= 2; ++dx)
            window[((dy + 2) * 5) + dx + 2] = source[row + Math.Clamp(x + dx, 0, width - 1)];
        }

        var origin = (y * scale * stride) + (x * scale);
        var center = window[12];
        for (var i = 0; i < scale; ++i)
          target.AsSpan(origin + (i * stride), scale).Fill(center);

        var blend = BlendInfo(window);
        if (blend == 0)
          continue;

        for (var i = 0; i < 3; ++i)
          for (var j = 0; j < 3; ++j)
            kernel[(i * 3) + j] = window[((i + 1) * 5) + j + 1];

        var cell = new Cell(target, origin, stride, scale);
        for (var rotation = 0; rotation < 4; ++rotation)
          ScalePixel(kernel, blend, rotation, ref cell);
      }

    return target;
  }

  // The 5×5 neighbourhood around the pixel, row-major; (row, column) relative to the centre.
  private static uint At(ReadOnlySpan<uint> window, int row, int column) => window[((row + 2) * 5) + column + 2];

  /// <summary>The blend types of the pixel's four corners, two bits each: top-left, top-right, bottom-right, bottom-left.</summary>
  private static byte BlendInfo(ReadOnlySpan<uint> w) {
    // Each corner is the pre-pass of the 4×4 kernel whose F sits at the given offset, keeping the
    // corner of that kernel that touches this pixel.
    var topLeft = PreProcessCorners(w, -1, -1).K;
    var topRight = PreProcessCorners(w, -1, 0).J;
    var bottomLeft = PreProcessCorners(w, 0, -1).G;
    var bottomRight = PreProcessCorners(w, 0, 0).F;
    return (byte)((byte)topLeft | ((byte)topRight << 2) | ((byte)bottomRight << 4) | ((byte)bottomLeft << 6));
  }

  /// <summary>
  /// The blend direction of the corner between F, G, J and K of the 4×4 kernel
  /// <c>A B C D / E F G H / I J K L / M N O P</c> whose F is at (<paramref name="row"/>, <paramref name="column"/>).
  /// </summary>
  private static (Blend F, Blend G, Blend J, Blend K) PreProcessCorners(ReadOnlySpan<uint> w, int row, int column) {
    var b = At(w, row - 1, column);
    var c = At(w, row - 1, column + 1);
    var e = At(w, row, column - 1);
    var f = At(w, row, column);
    var g = At(w, row, column + 1);
    var h = At(w, row, column + 2);
    var i = At(w, row + 1, column - 1);
    var j = At(w, row + 1, column);
    var k = At(w, row + 1, column + 1);
    var l = At(w, row + 1, column + 2);
    var n = At(w, row + 2, column);
    var o = At(w, row + 2, column + 1);

    (Blend F, Blend G, Blend J, Blend K) result = default;
    var equalFG = f == g;
    var equalJK = j == k;
    var equalFJ = f == j;
    var equalGK = g == k;
    if ((equalFG && equalJK) || (equalFJ && equalGK))
      return result;

    const uint weight = 4;
    var jg = (ulong)Distance(i, f) + Distance(f, c) + Distance(n, k) + Distance(k, h) + (weight * Distance(j, g));
    var fk = (ulong)Distance(e, j) + Distance(j, o) + Distance(b, g) + Distance(g, l) + (weight * Distance(f, k));

    if (jg < fk) {
      var dominant = jg * 36 < fk * 10; // dominant direction threshold 3.6
      if (!equalFG || !equalFJ)
        result.F = dominant ? Blend.Dominant : Blend.Normal;
      if (!equalJK || !equalGK)
        result.K = dominant ? Blend.Dominant : Blend.Normal;
    } else if (fk < jg) {
      var dominant = fk * 36 < jg * 10;
      if (!equalFJ || !equalJK)
        result.J = dominant ? Blend.Dominant : Blend.Normal;
      if (!equalFG || !equalGK)
        result.G = dominant ? Blend.Dominant : Blend.Normal;
    }

    return result;
  }

  /// <summary>
  /// The squared CompuPhase ("redmean") distance of the colour channels, normalised to 0–1 and held as
  /// a 32-bit fraction. Alpha does not take part. Computed in single precision exactly as the reference.
  /// </summary>
  private static uint Distance(uint x, uint y) {
    const float byteToFloat = 1f / 255f;
    int r1 = (int)((x >> 16) & 0xFF), g1 = (int)((x >> 8) & 0xFF), b1 = (int)(x & 0xFF);
    int r2 = (int)((y >> 16) & 0xFF), g2 = (int)((y >> 8) & 0xFF), b2 = (int)(y & 0xFF);
    var rMean = 0.5f * (r1 + r2) * byteToFloat;
    var dR = (r1 - r2) * byteToFloat;
    var dG = (g1 - g2) * byteToFloat;
    var dB = (b1 - b2) * byteToFloat;
    var value = (((2f + rMean) * dR * dR) + (4f * dG * dG) + ((3f - rMean) * dB * dB)) / 9f;
    return value switch {
      <= 0f => 0,
      >= 1f => uint.MaxValue,
      _ => (uint)(value * (double)uint.MaxValue),
    };
  }

  /// <summary>(front × <paramref name="w1"/> + back × <paramref name="w2"/>) / (w1 + w2) per channel, rounded to nearest.</summary>
  private static uint Mix(uint front, uint back, int w1, int w2) {
    var total = w1 + w2;
    var half = total >> 1;
    uint result = 0;
    for (var shift = 0; shift < 32; shift += 8) {
      var channel = (((int)((front >> shift) & 0xFF) * w1) + ((int)((back >> shift) & 0xFF) * w2) + half) / total;
      result |= (uint)channel << shift;
    }

    return result;
  }

  /// <summary>The 50/50 blend, rounded to nearest.</summary>
  private static uint Mix(uint front, uint back) {
    uint result = 0;
    for (var shift = 0; shift < 32; shift += 8)
      result |= ((((front >> shift) & 0xFF) + ((back >> shift) & 0xFF) + 1) >> 1) << shift;

    return result;
  }

  /// <summary>The <c>scale</c> × <c>scale</c> output block of one source pixel, addressed through a rotation.</summary>
  private struct Cell(uint[] target, int origin, int stride, int scale) {
    private readonly uint[] _target = target;
    private readonly int _origin = origin;
    private readonly int _stride = stride;
    public readonly int Scale = scale;
    public int Rotation;

    public readonly void Set(int row, int column, uint color) {
      var (r, c) = Rotated[this.Scale, this.Rotation, row, column];
      _target[_origin + (r * _stride) + c] = color;
    }
  }

  private static Blend Corner(byte blend, int shift) => (Blend)((blend >> shift) & 0x3);

  private static void ScalePixel(ReadOnlySpan<uint> kernel, byte blendInfo, int rotation, ref Cell cell) {
    var l = rotation << 1;
    var blend = (byte)((blendInfo << l) | (blendInfo >> (8 - l)));
    if (Corner(blend, 4) == Blend.None) // bottom-right
      return;

    var turn = Rot3x3[rotation];
    var b = kernel[turn[1]];
    var c = kernel[turn[2]];
    var d = kernel[turn[3]];
    var e = kernel[turn[4]];
    var f = kernel[turn[5]];
    var g = kernel[turn[6]];
    var h = kernel[turn[7]];
    var i = kernel[turn[8]];

    bool doLineBlend;
    if (Corner(blend, 4) >= Blend.Dominant)
      doLineBlend = true;
    else if (Corner(blend, 2) != Blend.None && e != g) // top-right
      doLineBlend = false;
    else if (Corner(blend, 6) != Blend.None && e != c) // bottom-left
      doLineBlend = false;
    else if (g == h && h == i && i == f && f == c && e != i)
      doLineBlend = false;
    else
      doLineBlend = true;

    var px = Distance(e, f) <= Distance(e, h) ? f : h;
    cell.Rotation = rotation;
    var n = cell.Scale;

    if (!doLineBlend) {
      BlendCorner(ref cell, e, px);
      return;
    }

    var fg = Distance(f, g);
    var hc = Distance(h, c);
    const ulong steep = 24; // steep direction threshold 2.4, against a denominator of 10
    var shallowLine = (ulong)fg * steep <= (ulong)hc * 10 && e != g && d != g;
    var steepLine = (ulong)hc * steep <= (ulong)fg * 10 && e != c && b != c;

    switch (n) {
      case 2:
        Lines2(ref cell, e, px, shallowLine, steepLine);
        break;
      case 3:
        Lines3(ref cell, e, px, shallowLine, steepLine);
        break;
      case 4:
        Lines4(ref cell, e, px, shallowLine, steepLine);
        break;
      case 5:
        Lines5(ref cell, e, px, shallowLine, steepLine);
        break;
      default:
        Lines6(ref cell, e, px, shallowLine, steepLine);
        break;
    }
  }

  private static void BlendCorner(ref Cell cell, uint e, uint px) {
    switch (cell.Scale) {
      case 2:
        cell.Set(1, 1, Mix(e, px, 79, 21));
        break;
      case 3:
        cell.Set(2, 2, Mix(e, px, 11, 9));
        break;
      case 4:
        cell.Set(3, 3, Mix(e, px, 8, 17));
        cell.Set(3, 2, Mix(e, px, 91, 9));
        cell.Set(2, 3, Mix(e, px, 91, 9));
        break;
      case 5:
        cell.Set(4, 4, Mix(e, px, 7, 43));
        cell.Set(4, 3, Mix(e, px, 77, 23));
        cell.Set(3, 4, Mix(e, px, 77, 23));
        break;
      default:
        cell.Set(5, 5, Mix(e, px, 3, 97));
        cell.Set(5, 4, Mix(e, px, 29, 21));
        cell.Set(4, 5, Mix(e, px, 29, 21));
        cell.Set(5, 3, Mix(e, px, 47, 3));
        cell.Set(3, 5, Mix(e, px, 47, 3));
        break;
    }
  }

  private static void Lines2(ref Cell cell, uint e, uint px, bool shallow, bool steep) {
    if (shallow && steep) {
      cell.Set(1, 0, Mix(e, px, 3, 1));
      cell.Set(0, 1, Mix(e, px, 3, 1));
      cell.Set(1, 1, Mix(e, px, 1, 5));
    } else if (shallow) {
      cell.Set(1, 0, Mix(e, px, 3, 1));
      cell.Set(1, 1, Mix(e, px, 1, 3));
    } else if (steep) {
      cell.Set(0, 1, Mix(e, px, 3, 1));
      cell.Set(1, 1, Mix(e, px, 1, 3));
    } else
      cell.Set(1, 1, Mix(e, px));
  }

  private static void Lines3(ref Cell cell, uint e, uint px, bool shallow, bool steep) {
    if (shallow && steep) {
      cell.Set(2, 0, Mix(e, px, 3, 1));
      cell.Set(0, 2, Mix(e, px, 3, 1));
      cell.Set(2, 1, Mix(e, px, 1, 3));
      cell.Set(1, 2, Mix(e, px, 1, 3));
      cell.Set(2, 2, px);
    } else if (shallow) {
      cell.Set(2, 0, Mix(e, px, 3, 1));
      cell.Set(1, 2, Mix(e, px, 3, 1));
      cell.Set(2, 1, Mix(e, px, 1, 3));
      cell.Set(2, 2, px);
    } else if (steep) {
      cell.Set(0, 2, Mix(e, px, 3, 1));
      cell.Set(2, 1, Mix(e, px, 3, 1));
      cell.Set(1, 2, Mix(e, px, 1, 3));
      cell.Set(2, 2, px);
    } else {
      cell.Set(1, 2, Mix(e, px, 7, 1));
      cell.Set(2, 1, Mix(e, px, 7, 1));
      cell.Set(2, 2, Mix(e, px, 1, 7));
    }
  }

  private static void Lines4(ref Cell cell, uint e, uint px, bool shallow, bool steep) {
    if (shallow && steep) {
      cell.Set(3, 1, Mix(e, px, 1, 3));
      cell.Set(1, 3, Mix(e, px, 1, 3));
      cell.Set(3, 0, Mix(e, px, 3, 1));
      cell.Set(0, 3, Mix(e, px, 3, 1));
      cell.Set(2, 2, Mix(e, px, 2, 1));
      cell.Set(3, 3, px);
      cell.Set(3, 2, px);
      cell.Set(2, 3, px);
    } else if (shallow) {
      cell.Set(3, 0, Mix(e, px, 3, 1));
      cell.Set(2, 2, Mix(e, px, 3, 1));
      cell.Set(3, 1, Mix(e, px, 1, 3));
      cell.Set(2, 3, Mix(e, px, 1, 3));
      cell.Set(3, 2, px);
      cell.Set(3, 3, px);
    } else if (steep) {
      cell.Set(0, 3, Mix(e, px, 3, 1));
      cell.Set(2, 2, Mix(e, px, 3, 1));
      cell.Set(1, 3, Mix(e, px, 1, 3));
      cell.Set(3, 2, Mix(e, px, 1, 3));
      cell.Set(2, 3, px);
      cell.Set(3, 3, px);
    } else {
      cell.Set(3, 2, Mix(e, px));
      cell.Set(2, 3, Mix(e, px));
      cell.Set(3, 3, px);
    }
  }

  private static void Lines5(ref Cell cell, uint e, uint px, bool shallow, bool steep) {
    if (shallow && steep) {
      cell.Set(0, 4, Mix(e, px, 3, 1));
      cell.Set(2, 4, Mix(e, px, 3, 1));
      cell.Set(1, 4, Mix(e, px, 1, 3));
      cell.Set(4, 0, Mix(e, px, 3, 1));
      cell.Set(4, 2, Mix(e, px, 3, 1));
      cell.Set(4, 1, Mix(e, px, 1, 3));
      cell.Set(2, 4, px);
      cell.Set(3, 4, px);
      cell.Set(4, 3, px);
      cell.Set(4, 4, px);
      cell.Set(3, 3, Mix(e, px, 1, 2));
    } else if (shallow) {
      cell.Set(4, 0, Mix(e, px, 3, 1));
      cell.Set(3, 2, Mix(e, px, 3, 1));
      cell.Set(2, 4, Mix(e, px, 3, 1));
      cell.Set(4, 1, Mix(e, px, 1, 3));
      cell.Set(3, 3, Mix(e, px, 1, 3));
      cell.Set(4, 2, px);
      cell.Set(4, 3, px);
      cell.Set(4, 4, px);
      cell.Set(3, 4, px);
    } else if (steep) {
      cell.Set(0, 4, Mix(e, px, 3, 1));
      cell.Set(2, 3, Mix(e, px, 3, 1));
      cell.Set(4, 2, Mix(e, px, 3, 1));
      cell.Set(1, 4, Mix(e, px, 1, 3));
      cell.Set(3, 3, Mix(e, px, 1, 3));
      cell.Set(2, 4, px);
      cell.Set(3, 4, px);
      cell.Set(4, 4, px);
      cell.Set(4, 3, px);
    } else {
      cell.Set(4, 2, Mix(e, px, 7, 1));
      cell.Set(3, 3, Mix(e, px, 7, 1));
      cell.Set(2, 4, Mix(e, px, 7, 1));
      cell.Set(4, 3, Mix(e, px, 1, 7));
      cell.Set(3, 4, Mix(e, px, 1, 7));
      cell.Set(4, 4, px);
    }
  }

  private static void Lines6(ref Cell cell, uint e, uint px, bool shallow, bool steep) {
    if (shallow && steep) {
      cell.Set(0, 5, Mix(e, px, 3, 1));
      cell.Set(2, 4, Mix(e, px, 3, 1));
      cell.Set(1, 5, Mix(e, px, 1, 3));
      cell.Set(3, 4, Mix(e, px, 1, 3));
      cell.Set(5, 0, Mix(e, px, 3, 1));
      cell.Set(4, 2, Mix(e, px, 3, 1));
      cell.Set(5, 1, Mix(e, px, 1, 3));
      cell.Set(4, 3, Mix(e, px, 1, 3));
      cell.Set(2, 5, px);
      cell.Set(3, 5, px);
      cell.Set(4, 5, px);
      cell.Set(5, 5, px);
      cell.Set(4, 4, px);
      cell.Set(5, 4, px);
      cell.Set(5, 2, px);
      cell.Set(5, 3, px);
    } else if (shallow) {
      cell.Set(5, 0, Mix(e, px, 3, 1));
      cell.Set(4, 2, Mix(e, px, 3, 1));
      cell.Set(3, 4, Mix(e, px, 3, 1));
      cell.Set(5, 1, Mix(e, px, 1, 3));
      cell.Set(4, 3, Mix(e, px, 1, 3));
      cell.Set(3, 5, Mix(e, px, 1, 3));
      cell.Set(5, 2, px);
      cell.Set(5, 3, px);
      cell.Set(5, 4, px);
      cell.Set(5, 5, px);
      cell.Set(4, 4, px);
      cell.Set(4, 5, px);
    } else if (steep) {
      cell.Set(0, 5, Mix(e, px, 3, 1));
      cell.Set(2, 4, Mix(e, px, 3, 1));
      cell.Set(4, 3, Mix(e, px, 3, 1));
      cell.Set(1, 5, Mix(e, px, 1, 3));
      cell.Set(3, 4, Mix(e, px, 1, 3));
      cell.Set(5, 3, Mix(e, px, 1, 3));
      cell.Set(2, 5, px);
      cell.Set(3, 5, px);
      cell.Set(4, 5, px);
      cell.Set(5, 5, px);
      cell.Set(4, 4, px);
      cell.Set(5, 4, px);
    } else {
      cell.Set(5, 3, Mix(e, px));
      cell.Set(4, 4, Mix(e, px));
      cell.Set(3, 5, Mix(e, px));
      cell.Set(4, 5, px);
      cell.Set(5, 5, px);
      cell.Set(5, 4, px);
    }
  }
}
