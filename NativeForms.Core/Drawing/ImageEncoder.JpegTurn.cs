namespace Hawkynt.NativeForms.Drawing;

public static partial class ImageEncoder {
  /// <summary>
  /// A JPEG turned or mirrored without decoding its pixels, or only written anew with other metadata: the coefficients
  /// of its blocks move and change their signs, so no quality is lost. The result is a baseline file with the source's
  /// quantization tables, sampling, colour profile and comments.
  /// </summary>
  /// <param name="data">The JPEG.</param>
  /// <param name="transpose">Whether rows become columns first.</param>
  /// <param name="mirrorX">Whether the result is then mirrored left to right.</param>
  /// <param name="mirrorY">Whether the result is then mirrored top to bottom.</param>
  /// <param name="segment">A segment (its marker and length included) to put behind the JFIF header in place of the source's Exif.</param>
  /// <returns>The JPEG, or <see langword="null"/> where a side to be mirrored does not fill its last block: its partial blocks cannot move to the front.</returns>
  /// <exception cref="FormatException">The data is no JPEG that is read here.</exception>
  internal static byte[]? TurnJpeg(ReadOnlySpan<byte> data, bool transpose, bool mirrorX, bool mirrorY, ReadOnlySpan<byte> segment) {
    var (width, height, components, tables, _) = ImageDecoder.ReadJpeg(data);
    var single = components.Length == 1;
    var (maxH, maxV) = (1, 1);
    if (!single)
      foreach (var component in components)
        (maxH, maxV) = (Math.Max(maxH, component.H), Math.Max(maxV, component.V));
    if (transpose)
      (width, height, maxH, maxV) = (height, width, maxV, maxH);
    if (mirrorX && width % (maxH * 8) != 0 || mirrorY && height % (maxV * 8) != 0)
      return null;

    using var jpeg = new MemoryStream();
    jpeg.Write([0xFF, 0xD8]);
    CopySegments(data, jpeg, segment);

    Span<byte> moved = stackalloc byte[64]; // where in the source each coefficient comes from, both in zig-zag order
    Span<int> signs = stackalloc int[64];
    Span<int> places = stackalloc int[64];
    for (var k = 0; k < 64; ++k)
      places[_ZigZag[k]] = k;
    for (var k = 0; k < 64; ++k) {
      var (row, column) = (_ZigZag[k] >> 3, _ZigZag[k] & 7);
      moved[k] = (byte)places[transpose ? (column * 8) + row : (row * 8) + column];
      signs[k] = (mirrorX && (column & 1) != 0) ^ (mirrorY && (row & 1) != 0) ? -1 : 1;
    }

    for (var id = 0; id < tables.Length; ++id) {
      if (tables[id] is not { } table || !Array.Exists(components, c => c.QuantizationTable == id))
        continue;
      var wide = Array.Exists(table, static v => v > 255);
      jpeg.Write([0xFF, 0xDB, 0, (byte)(wide ? 131 : 67), (byte)((wide ? 0x10 : 0) | id)]);
      for (var k = 0; k < 64; ++k) {
        if (wide)
          jpeg.WriteByte((byte)(table[moved[k]] >> 8));
        jpeg.WriteByte((byte)table[moved[k]]);
      }
    }

    jpeg.Write([0xFF, 0xC0, 0, (byte)(8 + (components.Length * 3)), 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, (byte)components.Length]);
    foreach (var component in components)
      jpeg.Write([component.Id, single ? (byte)0x11 : (byte)(transpose ? (component.V << 4) | component.H : (component.H << 4) | component.V), (byte)component.QuantizationTable]);
    HuffmanSegment(jpeg, 0x00, _DcLuminanceBits, _DcValues);
    HuffmanSegment(jpeg, 0x10, _AcLuminanceBits, _AcLuminanceValues);
    if (!single) {
      HuffmanSegment(jpeg, 0x01, _DcChrominanceBits, _DcValues);
      HuffmanSegment(jpeg, 0x11, _AcChrominanceBits, _AcChrominanceValues);
    }

    jpeg.Write([0xFF, 0xDA, 0, (byte)(6 + (components.Length * 2)), (byte)components.Length]);
    for (var i = 0; i < components.Length; ++i)
      jpeg.Write([components[i].Id, i == 0 ? (byte)0x00 : (byte)0x11]);
    jpeg.Write([0, 63, 0]);

    var (dc, ac) = (new[] { Codes(_DcLuminanceBits, _DcValues), Codes(_DcChrominanceBits, _DcValues) }, new[] { Codes(_AcLuminanceBits, _AcLuminanceValues), Codes(_AcChrominanceBits, _AcChrominanceValues) });
    var bits = new BitWriter(jpeg);
    var previous = new int[components.Length];
    Span<int> block = stackalloc int[64];
    var (columns, rows) = ((width + (maxH * 8) - 1) / (maxH * 8), (height + (maxV * 8) - 1) / (maxV * 8));
    for (var my = 0; my < rows; ++my)
      for (var mx = 0; mx < columns; ++mx)
        for (var i = 0; i < components.Length; ++i) {
          var component = components[i];
          var (across, down) = single ? (1, 1) : transpose ? (component.V, component.H) : (component.H, component.V);
          for (var by = 0; by < down; ++by)
            for (var bx = 0; bx < across; ++bx) {
              var (x, y) = ((mx * across) + bx, (my * down) + by);
              if (mirrorX)
                x = (columns * across) - 1 - x;
              if (mirrorY)
                y = (rows * down) - 1 - y;
              if (transpose)
                (x, y) = (y, x);
              var from = component.Coefficients.AsSpan(((y * component.BlocksWide) + x) * 64, 64);
              for (var k = 0; k < 64; ++k)
                block[k] = from[moved[k]] * signs[k];
              var table = i == 0 ? 0 : 1;
              previous[i] = Entropy(bits, block, previous[i], dc[table], ac[table]);
            }
        }

    bits.Flush();
    jpeg.Write([0xFF, 0xD9]);
    return jpeg.ToArray();
  }

  /// <summary>The source's application segments and comments, with <paramref name="segment"/> behind the JFIF header and without the source's Exif.</summary>
  private static void CopySegments(ReadOnlySpan<byte> data, Stream jpeg, ReadOnlySpan<byte> segment) {
    var written = false;
    for (var at = 2; at + 4 <= data.Length && data[at] == 0xFF;) {
      var marker = data[at + 1];
      if (marker == 0xFF) {
        ++at;
        continue;
      }

      var length = 2 + ((data[at + 2] << 8) | data[at + 3]);
      if (marker == 0xDA || at + length > data.Length)
        break;
      if (marker != 0xE0 && !written) {
        jpeg.Write(segment);
        written = true;
      }

      if (marker is >= 0xE0 and <= 0xEF or 0xFE && !(marker == 0xE1 && data[(at + 4)..].StartsWith("Exif\0\0"u8)))
        jpeg.Write(data.Slice(at, length));
      at += length;
    }
  }
}
