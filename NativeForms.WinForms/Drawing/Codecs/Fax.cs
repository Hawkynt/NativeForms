namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The fax codings of black and white rows, written anew from ITU-T T.4 (group 3, one- and two-dimensional) and T.6
/// (group 4). A row is one pixel per byte, 1 for black.
/// </summary>
internal static class Fax {
  // T.4 table 2 and 3: the codes of runs of 0 to 63 pixels, then of 64, 128, … 1728.
  private const string White =
    "00110101 000111 0111 1000 1011 1100 1110 1111 10011 10100 00111 01000 001000 000011 110100 110101 "
    + "101010 101011 0100111 0001100 0001000 0010111 0000011 0000100 0101000 0101011 0010011 0100100 0011000 00000010 00000011 00011010 "
    + "00011011 00010010 00010011 00010100 00010101 00010110 00010111 00101000 00101001 00101010 00101011 00101100 00101101 00000100 00000101 00001010 "
    + "00001011 01010010 01010011 01010100 01010101 00100100 00100101 01011000 01011001 01011010 01011011 01001010 01001011 00110010 00110011 00110100 "
    + "11011 10010 010111 0110111 00110110 00110111 01100100 01100101 01101000 01100111 011001100 011001101 011010010 011010011 011010100 "
    + "011010101 011010110 011010111 011011000 011011001 011011010 011011011 010011000 010011001 010011010 011000 010011011";

  private const string Black =
    "0000110111 010 11 10 011 0011 0010 00011 000101 000100 0000100 0000101 0000111 00000100 00000111 000011000 "
    + "0000010111 0000011000 0000001000 00001100111 00001101000 00001101100 00000110111 00000101000 00000010111 00000011000 000011001010 000011001011 000011001100 000011001101 000001101000 000001101001 "
    + "000001101010 000001101011 000011010010 000011010011 000011010100 000011010101 000011010110 000011010111 000001101100 000001101101 000011011010 000011011011 000001010100 000001010101 000001010110 000001010111 "
    + "000001100100 000001100101 000001010010 000001010011 000000100100 000000110111 000000111000 000000100111 000000101000 000001011000 000001011001 000000101011 000000101100 000001011010 000001100110 000001100111 "
    + "0000001111 000011001000 000011001001 000001011011 000000110011 000000110100 000000110101 0000001101100 0000001101101 0000001001010 0000001001011 0000001001100 0000001001101 0000001110010 0000001110011 "
    + "0000001110100 0000001110101 0000001110110 0000001110111 0000001010010 0000001010011 0000001010100 0000001010101 0000001011010 0000001011011 0000001100100 0000001100101";

  // T.4 table 4: runs of 1792, 1856, … 2560 of either colour.
  private const string Long = "00000001000 00000001100 00000001101 000000010010 000000010011 000000010100 000000010101 000000010110 000000010111 000000011100 000000011101 000000011110 000000011111";

  /// <summary>The end of a line: eleven zeros and a one.</summary>
  private const string EndOfLine = "000000000001";

  private static readonly string[] _white = Codes(White), _black = Codes(Black);

  /// <summary>The run each code stands for, by its bits with a one before them.</summary>
  private static readonly Dictionary<int, int> _whiteRuns = Runs(_white), _blackRuns = Runs(_black);

  private static string[] Codes(string colour) => $"{colour} {Long}".Split(' ');

  private static int Run(int index) => index < 64 ? index : (index - 63) * 64;

  private static Dictionary<int, int> Runs(string[] codes) {
    var runs = new Dictionary<int, int>(codes.Length);
    for (var i = 0; i < codes.Length; ++i)
      runs.Add(Convert.ToInt32("1" + codes[i], 2), Run(i));
    return runs;
  }

  /// <summary>The first pixel from <paramref name="from"/> on that is not <paramref name="colour"/>, or the row's end.</summary>
  private static int Change(ReadOnlySpan<byte> row, int from, int colour) {
    while (from < row.Length && row[from] == colour)
      ++from;
    return from;
  }

  /// <summary>b1 of T.6: the first change on the row above right of <paramref name="a0"/> to the colour opposite of <paramref name="colour"/>.</summary>
  private static int Above(ReadOnlySpan<byte> above, int a0, int colour) {
    var at = a0 + 1;
    var before = a0 < 0 ? 0 : above[a0];
    for (; at < above.Length; before = above[at++])
      if (above[at] != before && above[at] != colour)
        return at;
    return above.Length;
  }

  /// <summary>Group 3 as GDI+ writes it: every row one-dimensional behind an end of line, three of which close the strip.</summary>
  public static byte[] EncodeGroup3(ReadOnlySpan<byte> pixels, int width) {
    var bits = new Bits();
    for (var at = 0; at < pixels.Length; at += width) {
      bits.Put(EndOfLine);
      OneDimensional(bits, pixels.Slice(at, width));
    }

    for (var i = 0; i < 3; ++i)
      bits.Put(EndOfLine);
    return bits.ToArray();
  }

  private static void OneDimensional(Bits bits, ReadOnlySpan<byte> row) {
    for (var (at, colour) = (0, 0); at < row.Length || colour == 0 && row.Length == 0; colour ^= 1) {
      var end = Change(row, at, colour);
      PutRun(bits, end - at, colour);
      at = end;
    }
  }

  private static void PutRun(Bits bits, int run, int colour) {
    var codes = colour == 0 ? _white : _black;
    for (; run >= 2560 + 64; run -= 2560)
      bits.Put(codes[^1]);
    if (run >= 64) {
      bits.Put(codes[63 + (run / 64)]);
      run %= 64;
    }

    bits.Put(codes[run]);
  }

  /// <summary>Group 4: every row against the one above, two ends of line at the end.</summary>
  public static byte[] EncodeGroup4(ReadOnlySpan<byte> pixels, int width) {
    var bits = new Bits();
    ReadOnlySpan<byte> above = new byte[width];
    for (var at = 0; at < pixels.Length; at += width) {
      var row = pixels.Slice(at, width);
      TwoDimensional(bits, row, above);
      above = row;
    }

    bits.Put(EndOfLine);
    bits.Put(EndOfLine);
    return bits.ToArray();
  }

  private static void TwoDimensional(Bits bits, ReadOnlySpan<byte> row, ReadOnlySpan<byte> above) {
    var (a0, colour) = (-1, 0);
    while (a0 < row.Length) {
      var a1 = Change(row, Math.Max(a0, 0), colour);
      var b1 = Above(above, a0, colour);
      var b2 = b1 < above.Length ? Change(above, b1, colour ^ 1) : b1;
      if (b2 < a1) {
        bits.Put("0001");
        a0 = b2;
        continue;
      }

      if (Math.Abs(a1 - b1) <= 3) {
        bits.Put((a1 - b1) switch { 0 => "1", 1 => "011", 2 => "000011", 3 => "0000011", -1 => "010", -2 => "000010", _ => "0000010" });
        (a0, colour) = (a1, colour ^ 1);
        continue;
      }

      var a2 = Change(row, a1, colour ^ 1);
      bits.Put("001");
      PutRun(bits, a1 - Math.Max(a0, 0), colour);
      PutRun(bits, a2 - a1, colour ^ 1);
      a0 = a2;
    }
  }

  /// <summary>How the rows of a strip are coded.</summary>
  public enum Coding {
    /// <summary>TIFF's compression 2: one-dimensional rows from whole bytes, without ends of line.</summary>
    Bytes,

    /// <summary>Group 3 with one-dimensional rows.</summary>
    Group3,

    /// <summary>Group 3, a bit behind each end of line saying whether the row is one-dimensional.</summary>
    Group3Mixed,

    /// <summary>Group 4.</summary>
    Group4,
  }

  /// <summary>The rows of a strip into one pixel per byte; from the first damaged row on they stay white, a damaged one as far as it goes.</summary>
  public static void Decode(ReadOnlySpan<byte> data, Span<byte> pixels, int width, Coding coding) {
    var reader = new Reader(data);
    ReadOnlySpan<byte> above = new byte[width];
    for (var at = 0; at < pixels.Length; at += width) {
      var row = pixels.Slice(at, width);
      var one = coding != Coding.Group4;
      switch (coding) {
        case Coding.Bytes:
          reader.Align();
          break;
        case Coding.Group3 or Coding.Group3Mixed:
          reader.SkipEndOfLine();
          if (coding == Coding.Group3Mixed)
            one = reader.Bit() != 0;
          break;
      }

      if (!(one ? Row(ref reader, row) : Row(ref reader, row, above)))
        return;
      above = row;
    }
  }

  private static bool Row(ref Reader reader, Span<byte> row) {
    for (var (at, colour) = (0, 0); at < row.Length; colour ^= 1) {
      var run = reader.Run(colour);
      if (run < 0)
        return false;
      Fill(row, at, run, colour);
      at += run;
    }

    return true;
  }

  private static bool Row(ref Reader reader, Span<byte> row, ReadOnlySpan<byte> above) {
    var (a0, colour) = (-1, 0);
    while (a0 < row.Length) {
      var from = Math.Max(a0, 0);
      var b1 = Above(above, a0, colour);
      var mode = reader.Mode();
      switch (mode) {
        case Reader.Pass:
          var b2 = b1 < above.Length ? Change(above, b1, colour ^ 1) : b1;
          Fill(row, from, b2 - from, colour);
          a0 = b2;
          break;
        case Reader.Horizontal:
          var first = reader.Run(colour);
          var second = first < 0 ? -1 : reader.Run(colour ^ 1);
          if (second < 0)
            return false;
          Fill(row, from, first, colour);
          Fill(row, from + first, second, colour ^ 1);
          a0 = from + first + second;
          break;
        case >= -3 and <= 3:
          var a1 = b1 + mode;
          if (a1 < from)
            return false;
          Fill(row, from, a1 - from, colour);
          (a0, colour) = (a1, colour ^ 1);
          break;
        default:
          return false;
      }
    }

    return true;
  }

  private static void Fill(Span<byte> row, int from, int count, int colour) {
    if (from < row.Length && count > 0)
      row.Slice(from, Math.Min(count, row.Length - from)).Fill((byte)colour);
  }

  private sealed class Bits {
    private readonly List<byte> _bytes = [];
    private int _pending, _held;

    public void Put(string code) {
      foreach (var bit in code) {
        _pending = (_pending << 1) | (bit - '0');
        if (++_held < 8)
          continue;
        _bytes.Add((byte)_pending);
        (_pending, _held) = (0, 0);
      }
    }

    public byte[] ToArray() {
      if (_held > 0)
        _bytes.Add((byte)(_pending << (8 - _held)));
      return [.. _bytes];
    }
  }

  private ref struct Reader(ReadOnlySpan<byte> data) {
    public const int Pass = 10, Horizontal = 11, Damaged = 12;

    private readonly ReadOnlySpan<byte> _data = data;
    private int _at;

    public int Bit() => _at >> 3 < _data.Length ? (_data[_at >> 3] >> (7 - (_at++ & 7))) & 1 : -1;

    public void Align() => _at = (_at + 7) & ~7;

    /// <summary>Goes behind the end of line that starts here, fill bits before it included; stays where there is none.</summary>
    public void SkipEndOfLine() {
      var (start, zeros) = (_at, 0);
      while (true)
        switch (this.Bit()) {
          case 0:
            ++zeros;
            break;
          case 1 when zeros >= 11:
            return;
          default:
            _at = start;
            return;
        }
    }

    /// <summary>A run of the colour, its make-up codes added, or -1 for no code of it.</summary>
    public int Run(int colour) {
      var runs = colour == 0 ? _whiteRuns : _blackRuns;
      for (var total = 0; ;) {
        var (code, run) = (1, -1);
        for (var i = 0; i < 13 && !runs.TryGetValue(code, out run); ++i) {
          run = -1;
          var bit = this.Bit();
          if (bit < 0)
            return -1;
          code = (code << 1) | bit;
        }

        if (run < 0 && !runs.TryGetValue(code, out run))
          return -1;
        total += run;
        if (run < 64)
          return total;
      }
    }

    /// <summary>The mode of T.6: the distance of a vertical one, <see cref="Pass"/>, <see cref="Horizontal"/> or <see cref="Damaged"/>.</summary>
    public int Mode() {
      var zeros = 0;
      int bit;
      while ((bit = this.Bit()) == 0 && zeros < 6)
        ++zeros;
      if (bit != 1)
        return Damaged;
      return zeros switch {
        0 => 0,
        1 => this.Bit() == 1 ? 1 : -1,
        2 => Horizontal,
        3 => Pass,
        4 => this.Bit() == 1 ? 2 : -2,
        5 => this.Bit() == 1 ? 3 : -3,
        _ => Damaged,
      };
    }
  }
}
