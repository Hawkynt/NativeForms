namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s halftoning (#768): its fixed palettes and the four ways it turns pixels into palette indices. Written from the
/// behaviour of GDI+ 10.0.26100, whose thresholds and system colours are copied as they are.
/// </summary>
internal static class Halftone {
  private const int Opaque = unchecked((int)0xFF000000);

  /// <summary>The system colours a halftone palette ends with, in GDI+'s order.</summary>
  private static ReadOnlySpan<int> SystemColors => [
    Opaque, -1, Opaque | 0xC0C0C0, Opaque | 0x808080, Opaque | 0x800000, Opaque | 0xFF0000, Opaque | 0x008000, Opaque | 0x00FF00,
    Opaque | 0x000080, Opaque | 0x0000FF, Opaque | 0x808000, Opaque | 0xFFFF00, Opaque | 0x800080, Opaque | 0xFF00FF, Opaque | 0x008080, Opaque | 0x00FFFF,
  ];

  /// <summary>The colours a 4-bit bitmap starts with, and an 8-bit one before its own halftones.</summary>
  private static ReadOnlySpan<int> BitmapColors => [
    Opaque, Opaque | 0x800000, Opaque | 0x008000, Opaque | 0x808000, Opaque | 0x000080, Opaque | 0x800080, Opaque | 0x008080, Opaque | 0x808080,
    Opaque | 0xC0C0C0, Opaque | 0xFF0000, Opaque | 0x00FF00, Opaque | 0xFFFF00, Opaque | 0x0000FF, Opaque | 0xFF00FF, Opaque | 0x00FFFF, -1,
  ];

  /// <summary>How many levels of red, green and blue the palette has.</summary>
  private static (int R, int G, int B) Levels(PaletteType type) => type switch {
    PaletteType.FixedHalftone252 => (6, 7, 6),
    PaletteType.FixedHalftone256 => (8, 8, 4),
    >= PaletteType.FixedHalftone8 => ((int)type - 1, (int)type - 1, (int)type - 1),
    _ => (0, 0, 0),
  };

  /// <summary>The entries of a fixed palette: its levels, red slowest, then the system colours it lacks.</summary>
  public static int[] FixedPalette(PaletteType type) {
    if (type == PaletteType.FixedBlackAndWhite)
      return [Opaque, -1];

    var (reds, greens, blues) = Levels(type);
    var result = new List<int>(256);
    for (var r = 0; r < reds; ++r)
      for (var g = 0; g < greens; ++g)
        for (var b = 0; b < blues; ++b)
          result.Add(Opaque | (Level(r, reds) << 16) | (Level(g, greens) << 8) | Level(b, blues));
    if (type < PaletteType.FixedHalftone252)
      foreach (var color in SystemColors)
        if (!result.Contains(color))
          result.Add(color);
    return [.. result];

    static int Level(int index, int levels) => (int)((FloorSingle)255f / (levels - 1) * index).Value;
  }

  /// <summary>The palette a new bitmap of an indexed format has.</summary>
  public static ColorPalette DefaultPalette(PixelFormat format) {
    switch (format) {
      case PixelFormat.Format1bppIndexed:
        return new((int)PaletteFlags.GrayScale, [Opaque, -1]);
      case PixelFormat.Format4bppIndexed:
        return new(0, BitmapColors.ToArray());
      default:
        var entries = new int[256];
        BitmapColors.CopyTo(entries);
        for (var i = 0; i < 216; ++i)
          entries[40 + i] = Opaque | (i / 36 * 0x33 << 16) | (i / 6 % 6 * 0x33 << 8) | (i % 6 * 0x33);
        return new((int)PaletteFlags.Halftone, entries);
    }
  }

  /// <summary>The entry nearest to the colour over all four channels; the first of equal ones.</summary>
  public static byte Nearest(ReadOnlySpan<int> palette, int argb) {
    var best = 0;
    var least = int.MaxValue;
    for (var i = 0; i < palette.Length; ++i) {
      var entry = palette[i];
      var a = (int)((uint)argb >> 24) - (int)((uint)entry >> 24);
      var r = ((argb >> 16) & 0xFF) - ((entry >> 16) & 0xFF);
      var g = ((argb >> 8) & 0xFF) - ((entry >> 8) & 0xFF);
      var b = (argb & 0xFF) - (entry & 0xFF);
      var distance = (a * a) + (r * r) + (g * g) + (b * b);
      if (distance >= least)
        continue;
      (best, least) = (i, distance);
      if (distance == 0)
        break;
    }

    return (byte)best;
  }

  /// <summary>
  /// The palette index of every pixel. A pixel of less alpha than <paramref name="threshold"/> gets the entry nearest to
  /// transparent black.
  /// </summary>
  /// <exception cref="ArgumentException">GDI+ refuses the pair of palette and dither: a pattern needs a halftone palette.</exception>
  public static byte[] Quantize(ReadOnlySpan<int> pixels, int width, PaletteType type, DitherType dither, int[] palette, byte threshold) {
    if (dither is < DitherType.None or > DitherType.ErrorDiffusion || type == PaletteType.Custom && dither is not (DitherType.Solid or DitherType.ErrorDiffusion)
        || type == PaletteType.FixedBlackAndWhite && dither is not (DitherType.Solid or DitherType.ErrorDiffusion))
      throw new ArgumentException("Parameter is not valid.", nameof(dither));

    var result = new byte[pixels.Length];
    var clear = Nearest(palette, 0);
    switch (dither) {
      case DitherType.None or DitherType.Solid:
        var near = NearestTable(palette);
        for (var i = 0; i < result.Length; ++i)
          result[i] = Alpha(pixels[i]) < threshold ? clear : near[Cell((pixels[i] >> 16) & 0xFF, (pixels[i] >> 8) & 0xFF, pixels[i] & 0xFF)];
        break;
      case DitherType.ErrorDiffusion:
        Diffuse(pixels, width, palette, threshold, clear, result);
        break;
      default:
        Pattern(pixels, width, type, dither, palette, threshold, clear, result);
        break;
    }

    return result;
  }

  private static uint Alpha(int argb) => (uint)argb >> 24;

  /// <summary>The nearest entry of 16 levels per channel, which is as fine as GDI+ looks.</summary>
  private static byte[] NearestTable(int[] palette) {
    var result = new byte[4096];
    for (var i = 0; i < result.Length; ++i)
      result[i] = Nearest(palette, Opaque | ((i >> 8) * 0x11 << 16) | (((i >> 4) & 15) * 0x11 << 8) | ((i & 15) * 0x11));
    return result;
  }

  private static int Cell(int r, int g, int b) => ((r & 0xF0) << 4) | (g & 0xF0) | (b >> 4);

  /// <summary>
  /// Floyd and Steinberg's error diffusion in sixteenths, the even rows from right to left and the odd ones from left
  /// to right; the error is that of the colour cut to 0 to 255.
  /// </summary>
  private static void Diffuse(ReadOnlySpan<int> pixels, int width, int[] palette, byte threshold, byte clear, Span<byte> result) {
    var near = NearestTable(palette);
    var row = new int[(width + 2) * 3];
    var next = new int[(width + 2) * 3];
    for (var y = 0; y * width < pixels.Length; ++y) {
      (row, next) = (next, row);
      Array.Clear(next);
      var forward = (y & 1) != 0;
      var step = forward ? 3 : -3;
      for (var i = 0; i < width; ++i) {
        var x = forward ? i : width - 1 - i;
        var pixel = pixels[(y * width) + x];
        var at = (x + 1) * 3;
        var r = Math.Clamp((row[at] + (((pixel >> 16) & 0xFF) << 4)) >> 4, 0, 255);
        var g = Math.Clamp((row[at + 1] + (((pixel >> 8) & 0xFF) << 4)) >> 4, 0, 255);
        var b = Math.Clamp((row[at + 2] + ((pixel & 0xFF) << 4)) >> 4, 0, 255);
        var index = near[Cell(r, g, b)];
        var entry = palette[index];
        result[(y * width) + x] = Alpha(pixel) < threshold ? clear : index;
        Spread(at, r - ((entry >> 16) & 0xFF));
        Spread(at + 1, g - ((entry >> 8) & 0xFF));
        Spread(at + 2, b - (entry & 0xFF));
      }

      void Spread(int at, int error) {
        row[at + step] += error * 7;
        next[at - step] += error * 3;
        next[at] += error * 5;
        next[at + step] += error;
      }
    }
  }

  /// <summary>
  /// A pattern's dots: each channel takes the level below its value, or the one above where what is left over reaches
  /// the pattern's threshold there; the halftone colour then goes to the palette's nearest.
  /// </summary>
  private static void Pattern(ReadOnlySpan<int> pixels, int width, PaletteType type, DitherType dither, int[] palette, byte threshold, byte clear, Span<byte> result) {
    var (reds, greens, blues) = Levels(type);
    var halftones = FixedPalette(type);
    var map = new byte[halftones.Length];
    for (var i = 0; i < map.Length; ++i)
      map[i] = Nearest(palette, halftones[i]);

    var (thresholds, side, steps) = Thresholds(dither);
    var large = side == 16;
    var (red, green, blue) = (Channel(reds, blues, steps, large), Channel(greens, greens, steps, large), Channel(blues, reds, steps, large));
    for (var i = 0; i < pixels.Length; ++i) {
      var pixel = pixels[i];
      if (Alpha(pixel) < threshold) {
        result[i] = clear;
        continue;
      }

      var limit = thresholds[(i / width % side * side) + (i % width % side)];
      var r = Take(red, (pixel >> 16) & 0xFF);
      var g = Take(green, (pixel >> 8) & 0xFF);
      var b = Take(blue, pixel & 0xFF);
      result[i] = map[(byte)((((r * greens) + g) * blues) + b)];

      int Take((int[] Level, float[] Left) channel, int value)
        => channel.Level[value] + (large ? channel.Left[value] > limit ? 1 : 0 : limit <= channel.Left[value] ? 1 : 0);
    }
  }

  /// <summary>
  /// For every value of a channel, the level below it and what is left over in the pattern's steps. The 16 × 16 pattern
  /// scales red by blue's levels and the other way round, cut to a byte, which shows where a palette has not the same of both.
  /// </summary>
  private static (int[] Level, float[] Left) Channel(int levels, int other, int steps, bool large) {
    var (level, rest) = (new int[256], new float[256]);
    var size = (FloorSingle)255f / (levels - 1);
    for (var value = 0; value < 256; ++value) {
      level[value] = (int)MathF.Floor(((FloorSingle)value / size).Value);
      var error = value - (int)MathF.Floor((((FloorSingle)level[value] * size) + 0.001f).Value);
      // Two levels leave GDI+'s patterns one step more, so that the full value is solid.
      rest[value] = large ? (byte)((other - 1) * error) : (error * ((FloorSingle)(levels == 2 ? steps + 1 : steps) / size)).Value;
    }

    return (level, rest);
  }

  private static (byte[] Thresholds, int Side, int Steps) Thresholds(DitherType dither) => dither switch {
    DitherType.Ordered4x4 => ([1, 9, 3, 11, 13, 5, 15, 7, 4, 12, 2, 10, 16, 8, 14, 6], 4, 16),
    DitherType.Ordered8x8 => ([
      1, 33, 9, 41, 3, 35, 11, 43, 49, 17, 57, 25, 51, 19, 59, 27, 13, 45, 5, 37, 15, 47, 7, 39, 61, 29, 53, 21, 63, 31, 55, 23,
      4, 36, 12, 44, 2, 34, 10, 42, 52, 20, 60, 28, 50, 18, 58, 26, 16, 48, 8, 40, 14, 46, 6, 38, 64, 32, 56, 24, 62, 30, 54, 22], 8, 64),
    DitherType.Ordered16x16 => (Ordered16(), 16, 255),
    DitherType.Spiral4x4 => ([16, 5, 9, 13, 12, 1, 2, 6, 8, 4, 3, 10, 15, 11, 7, 14], 4, 16),
    DitherType.Spiral8x8 => ([
      62, 58, 46, 34, 29, 41, 53, 61, 54, 50, 28, 21, 17, 25, 49, 57, 42, 38, 16, 5, 9, 13, 37, 45, 32, 20, 12, 1, 2, 6, 22, 33,
      35, 24, 8, 4, 3, 10, 18, 30, 47, 39, 15, 11, 7, 14, 40, 44, 59, 51, 27, 19, 23, 26, 52, 56, 63, 55, 43, 31, 36, 48, 60, 64], 8, 64),
    DitherType.DualSpiral4x4 => ([1, 2, 6, 7, 4, 3, 5, 8, 6, 7, 1, 2, 5, 8, 4, 3], 4, 8),
    _ => ([
      16, 5, 9, 13, 20, 24, 28, 17, 12, 1, 2, 6, 27, 32, 29, 21, 8, 4, 3, 10, 23, 31, 30, 25, 15, 11, 7, 14, 19, 29, 22, 18,
      20, 24, 28, 17, 16, 5, 9, 13, 27, 32, 29, 21, 12, 1, 2, 6, 23, 31, 30, 25, 8, 4, 3, 10, 19, 29, 22, 18, 15, 11, 7, 14], 8, 32),
  };

  /// <summary>The 16 × 16 pattern: the 4 × 4 one within the 4 × 4 one, 256 cut to 255.</summary>
  private static byte[] Ordered16() {
    ReadOnlySpan<byte> inner = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
    var result = new byte[256];
    for (var y = 0; y < 16; ++y)
      for (var x = 0; x < 16; ++x)
        result[(y * 16) + x] = (byte)Math.Min(255, (inner[(y % 4 * 4) + (x % 4)] * 16) + inner[(y / 4 * 4) + (x / 4)] + 1);
    return result;
  }
}
