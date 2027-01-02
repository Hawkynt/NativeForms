namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// LZW with codes of 9 to 12 bits, written anew from the TIFF 6.0 specification (section 13: codes from the highest bit,
/// widened one code early) and the GIF 89a specification (appendix F: codes from the lowest bit).
/// </summary>
internal static class Lzw {
  /// <summary>The most codes a table holds.</summary>
  private const int Full = 4096;

  /// <summary>One strip of a TIFF.</summary>
  public static byte[] EncodeTiff(ReadOnlySpan<byte> data) => Encode(data, 8, tiff: true);

  /// <summary>The codes of a GIF frame's palette indices, not yet cut into blocks; <paramref name="bits"/> are those of an index, at least 2.</summary>
  public static byte[] EncodeGif(ReadOnlySpan<byte> indices, int bits) => Encode(indices, bits, tiff: false);

  private static byte[] Encode(ReadOnlySpan<byte> data, int bits, bool tiff) {
    var clear = 1 << bits;
    var output = new List<byte>(data.Length / 2);
    var table = new Dictionary<int, int>();
    var (pending, held) = (0, 0);
    var (width, next, early) = (bits + 1, clear + 2, tiff ? 1 : 0);
    var prefix = -1;
    Put(clear);
    foreach (var value in data) {
      if (prefix < 0) {
        prefix = value;
        continue;
      }

      var key = (prefix << 8) | value;
      if (table.TryGetValue(key, out var known)) {
        prefix = known;
        continue;
      }

      Put(prefix);
      prefix = value;
      // A decoder is one entry behind, so the width grows when the entry before the next no longer fits.
      table.Add(key, next++);
      if (next + early > (1 << width) && width < 12)
        ++width;
      if (next + early + (tiff ? 1 : 0) <= Full)
        continue;

      Put(clear);
      table.Clear();
      (width, next) = (bits + 1, clear + 2);
    }

    if (prefix >= 0) {
      Put(prefix);
      if (++next + early > (1 << width) && width < 12)
        ++width;
    }

    Put(clear + 1);
    if (held > 0)
      output.Add((byte)(tiff ? pending << (8 - held) : pending));
    return [.. output];

    void Put(int code) {
      if (tiff) {
        pending = (pending << width) | code;
        for (held += width; held >= 8; held -= 8)
          output.Add((byte)(pending >> (held - 8)));
        pending &= (1 << held) - 1;
      } else {
        pending |= code << held;
        for (held += width; held >= 8; held -= 8, pending >>= 8)
          output.Add((byte)pending);
      }
    }
  }

  /// <summary>One strip of a TIFF back into <paramref name="data"/>; what is missing or damaged stays zero.</summary>
  public static void DecodeTiff(ReadOnlySpan<byte> codes, Span<byte> data) {
    const int Clear = 256, End = 257;
    var prefix = new short[Full];
    var last = new byte[Full];
    var length = new int[Full];
    for (var i = 0; i < 256; ++i)
      (last[i], length[i]) = ((byte)i, 1);

    var (at, pending, held, width, next, previous, done) = (0, 0, 0, 9, 258, -1, 0);
    while (done < data.Length) {
      while (held < width && at < codes.Length) {
        pending = (pending << 8) | codes[at++];
        held += 8;
      }

      if (held < width)
        return;
      var code = (pending >> (held -= width)) & ((1 << width) - 1);
      if (code == End)
        return;
      if (code == Clear) {
        (width, next, previous) = (9, 258, -1);
        continue;
      }

      if (code > next || code == next && previous < 0)
        return;
      if (previous >= 0 && next < Full) {
        prefix[next] = (short)previous;
        length[next] = length[previous] + 1;
        last[next] = First(code == next ? previous : code);
        ++next;
      }

      var size = length[code];
      for (var (i, c) = (size - 1, code); i >= 0; --i, c = prefix[c])
        if (done + i < data.Length)
          data[done + i] = last[c];
      done += size;
      previous = code;
      if (next + 1 >= 1 << width && width < 12)
        ++width;
    }

    byte First(int code) {
      while (length[code] > 1)
        code = prefix[code];
      return last[code];
    }
  }
}
