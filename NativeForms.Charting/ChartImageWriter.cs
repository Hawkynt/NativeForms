using System.Buffers.Binary;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>The format of a picture <see cref="Chart.SaveImage(string, ChartImageFormat)"/> writes.</summary>
public enum ChartImageFormat {
  /// <summary>JPEG.</summary>
  Jpeg,

  /// <summary>PNG.</summary>
  Png,

  /// <summary>A Windows bitmap.</summary>
  Bmp,

  /// <summary>TIFF, compressed without loss.</summary>
  Tiff,

  /// <summary>GIF. A chart of more than 256 colours is reduced to the 256 that suit it best.</summary>
  Gif,

  /// <summary>An enhanced metafile: lines, areas and texts that stay sharp at any size.</summary>
  Emf,
}

/// <summary>Encodes an opaque picture. TIFF and GIF are written from the TIFF 6.0 and GIF 89a specifications.</summary>
internal static class ChartImageWriter {
  public static byte[] Encode(int width, int height, ReadOnlySpan<int> argb, ChartImageFormat format) => format switch {
    ChartImageFormat.Jpeg => ImageEncoder.EncodeJpeg(width, height, argb),
    ChartImageFormat.Png => ImageEncoder.EncodePng(width, height, argb, false),
    ChartImageFormat.Bmp => ImageEncoder.EncodeBmp(width, height, argb),
    ChartImageFormat.Tiff => Tiff(width, height, argb),
    ChartImageFormat.Gif => Gif(width, height, argb),
    _ => throw new ArgumentOutOfRangeException(nameof(format)),
  };

  /// <summary>One strip of 8-bit RGB under LZW, at 96 dpi.</summary>
  private static byte[] Tiff(int width, int height, ReadOnlySpan<int> argb) {
    var rgb = new byte[checked(width * height * 3)];
    for (var i = 0; i < width * height; ++i)
      (rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]) = ((byte)(argb[i] >> 16), (byte)(argb[i] >> 8), (byte)argb[i]);
    var strip = Lzw.EncodeTiff(rgb);

    // Header, the directory of 12 entries, then what does not fit into an entry, then the strip.
    const int Bits = 8 + 2 + 12 * 12 + 4, Resolution = Bits + 6, Start = Resolution + 8;
    var file = new byte[Start + strip.Length];
    "II*\0"u8.CopyTo(file);
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), 8);
    BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(8), 12);
    const short Short = 3, Long = 4, Rational = 5;
    ReadOnlySpan<(short Tag, short Type, int Count, int Value)> entries = [
      (256, Long, 1, width), (257, Long, 1, height), (258, Short, 3, Bits), (259, Short, 1, 5), (262, Short, 1, 2), (273, Long, 1, Start),
      (277, Short, 1, 3), (278, Long, 1, height), (279, Long, 1, strip.Length), (282, Rational, 1, Resolution), (283, Rational, 1, Resolution), (296, Short, 1, 2),
    ];
    for (var i = 0; i < entries.Length; ++i) {
      var entry = file.AsSpan(10 + i * 12);
      BinaryPrimitives.WriteInt16LittleEndian(entry, entries[i].Tag);
      BinaryPrimitives.WriteInt16LittleEndian(entry[2..], entries[i].Type);
      BinaryPrimitives.WriteInt32LittleEndian(entry[4..], entries[i].Count);
      BinaryPrimitives.WriteInt32LittleEndian(entry[8..], entries[i].Value);
    }

    for (var i = 0; i < 3; ++i)
      file[Bits + i * 2] = 8;
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(Resolution), 96);
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(Resolution + 4), 1);
    strip.CopyTo(file.AsSpan(Start));
    return file;
  }

  private static byte[] Gif(int width, int height, ReadOnlySpan<int> argb) {
    ArgumentOutOfRangeException.ThrowIfGreaterThan(width, ushort.MaxValue);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(height, ushort.MaxValue);
    var palette = new byte[256 * 3];
    var indices = new byte[width * height];
    Reduce(argb[..indices.Length], palette, indices);

    var file = new List<byte>(palette.Length + indices.Length / 4);
    file.AddRange("GIF89a"u8);
    Size();
    file.AddRange([0xF7, 0, 0]); // a palette of 256 colours of 8 bits a channel for the whole file
    file.AddRange(palette);
    file.AddRange([0x2C, 0, 0, 0, 0]);
    Size();
    file.AddRange([0, 8]);
    var codes = Lzw.EncodeGif(indices, 8);
    for (var at = 0; at < codes.Length; at += 255) {
      var count = Math.Min(255, codes.Length - at);
      file.Add((byte)count);
      file.AddRange(codes.AsSpan(at, count));
    }

    file.AddRange([0, 0x3B]);
    return [.. file];

    void Size() => file.AddRange([(byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8)]);
  }

  /// <summary>
  /// Gives each pixel one of at most 256 colours: the picture's own where they suffice, otherwise the means of the
  /// groups a median cut makes of them (Heckbert 1982), each cut halving the pixels of the most spread group.
  /// </summary>
  private static void Reduce(ReadOnlySpan<int> argb, byte[] palette, byte[] indices) {
    var counts = new Dictionary<int, int>();
    foreach (var pixel in argb)
#if NET6_0_OR_GREATER
      System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(counts, pixel & 0xFFFFFF, out _)++;
#else
      counts[pixel & 0xFFFFFF] = counts.TryGetValue(pixel & 0xFFFFFF, out var seen) ? seen + 1 : 1;
#endif
    var colors = new int[counts.Count];
    counts.Keys.CopyTo(colors, 0);

    var groups = new List<Group>(256) { Measure(colors, counts, 0, colors.Length) };
    while (groups.Count < 256) {
      var widest = 0;
      for (var i = 1; i < groups.Count; ++i)
        if (groups[i].Weight > groups[widest].Weight)
          widest = i;
      if (groups[widest] is not { Weight: > 0 } group)
        break;

      Array.Sort(colors, group.Start, group.Length, Comparer<int>.Create((a, b) => (a >> group.Shift & 255) - (b >> group.Shift & 255)));
      var (half, seen, cut) = (group.Pixels / 2, 0L, 0);
      while (cut < group.Length - 1 && (seen += counts[colors[group.Start + cut]]) <= half)
        ++cut;
      cut = Math.Max(1, cut);
      groups[widest] = Measure(colors, counts, group.Start, cut);
      groups.Add(Measure(colors, counts, group.Start + cut, group.Length - cut));
    }

    for (var i = 0; i < groups.Count; ++i) {
      long red = 0, green = 0, blue = 0, pixels = groups[i].Pixels;
      foreach (var color in colors.AsSpan(groups[i].Start, groups[i].Length)) {
        long count = counts[color];
        (red, green, blue) = (red + (color >> 16) * count, green + (color >> 8 & 255) * count, blue + (color & 255) * count);
        counts[color] = i; // from here on the group a colour belongs to
      }

      Put(palette, i, (int)((red + pixels / 2) / pixels), (int)((green + pixels / 2) / pixels), (int)((blue + pixels / 2) / pixels));
    }

    for (var i = 0; i < argb.Length; ++i)
      indices[i] = (byte)counts[argb[i] & 0xFFFFFF];
  }

  /// <summary>A run of colours: its pixels, the channel it spreads over most, and how much a cut is worth.</summary>
  private readonly record struct Group(int Start, int Length, long Pixels, int Shift, long Weight);

  private static Group Measure(int[] colors, Dictionary<int, int> counts, int start, int length) {
    var pixels = 0L;
    int low = 0xFFFFFF, high = 0;
    foreach (var color in colors.AsSpan(start, length)) {
      pixels += counts[color];
      low = Math.Min(low & 0xFF0000, color & 0xFF0000) | Math.Min(low & 0xFF00, color & 0xFF00) | Math.Min(low & 0xFF, color & 0xFF);
      high = Math.Max(high & 0xFF0000, color & 0xFF0000) | Math.Max(high & 0xFF00, color & 0xFF00) | Math.Max(high & 0xFF, color & 0xFF);
    }

    var spread = high - low; // no channel borrows, as each is at least its lowest
    int red = spread >> 16, green = spread >> 8 & 255, blue = spread & 255;
    var most = Math.Max(red, Math.Max(green, blue));
    return new(start, length, pixels, most == green ? 8 : most == red ? 16 : 0, most * pixels);
  }

  private static void Put(byte[] palette, int index, int red, int green, int blue)
    => (palette[index * 3], palette[index * 3 + 1], palette[index * 3 + 2]) = ((byte)red, (byte)green, (byte)blue);
}
