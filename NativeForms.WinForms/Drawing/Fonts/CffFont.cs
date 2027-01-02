using System.Buffers.Binary;
using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>The glyph programs of a font with PostScript outlines, its <c>CFF</c> table.</summary>
/// <remarks>Written after Adobe's Technical Notes 5176 (Compact Font Format) and 5177 (Type 2 charstrings).</remarks>
internal sealed class CffFont {
  private const int MaxDepth = 10;

  private readonly byte[] _data;
  private readonly Index _programs;
  private readonly Index _global;
  private readonly Index[] _local;
  private readonly int _select;

  private CffFont(byte[] data) {
    _data = data;
    var names = this.ReadIndex(data[2]);
    var tops = this.ReadIndex(names.End);
    var strings = this.ReadIndex(tops.End);
    _global = this.ReadIndex(strings.End);

    var top = this.Entry(tops, 0);
    _programs = this.ReadIndex((int)Operand(top, 17, 0));
    var fonts = (int)Operand(top, 0x0C24, 0);
    if (fonts == 0) {
      _local = [this.LocalSubroutines(top)];
      return;
    }

    _select = (int)Operand(top, 0x0C25, 0);
    var parts = this.ReadIndex(fonts);
    _local = new Index[parts.Count];
    for (var i = 0; i < parts.Count; ++i)
      _local[i] = this.LocalSubroutines(this.Entry(parts, i));
  }

  internal static CffFont Read(byte[] data) => new(data);

  internal GlyphOutline Outline(int glyph) {
    if ((uint)glyph >= (uint)_programs.Count)
      return GlyphOutline.Empty;

    var part = this.Part(glyph);
    var program = new Program(this, part < _local.Length ? _local[part] : default);
    program.Run(this.Entry(_programs, glyph), 0);
    return program.Path.Build();
  }

  /// <summary>Which of the font's parts, each with its own subroutines, the glyph belongs to.</summary>
  private int Part(int glyph) {
    if (_select == 0)
      return 0;
    if (_data[_select] == 0)
      return _data[_select + 1 + glyph];

    // Runs of glyphs: the first of each and its part, in rising order.
    var part = 0;
    for (int i = 0, at = _select + 3; i < U16(_data, _select + 1) && U16(_data, at) <= glyph; ++i, at += 3)
      part = _data[at + 2];
    return part;
  }

  private Index LocalSubroutines(ReadOnlySpan<byte> dictionary) {
    var (size, at) = ((int)Operand(dictionary, 18, 0), (int)Operand(dictionary, 18, 1));
    if (size <= 0)
      return default;

    var offset = (int)Operand(_data.AsSpan(at, size), 19, 0);
    return offset == 0 ? default : this.ReadIndex(at + offset);
  }

  // ---- structure -----------------------------------------------------------------------------------

  /// <summary>A numbered list of byte strings.</summary>
  private readonly record struct Index(int Count, int OffsetSize, int Offsets, int Data, int End);

  private Index ReadIndex(int at) {
    int count = U16(_data, at);
    if (count == 0)
      return new(0, 0, 0, 0, at + 2);

    var size = _data[at + 2];
    var index = new Index(count, size, at + 3, at + 2 + (count + 1) * size, 0);
    return index with { End = index.Data + this.Offset(index, count) };
  }

  private int Offset(in Index index, int entry) {
    var value = 0;
    foreach (var part in _data.AsSpan(index.Offsets + entry * index.OffsetSize, index.OffsetSize))
      value = value << 8 | part;
    return value;
  }

  private ReadOnlySpan<byte> Entry(in Index index, int entry) {
    if ((uint)entry >= (uint)index.Count)
      return default;

    var from = this.Offset(index, entry);
    return _data.AsSpan(index.Data + from, this.Offset(index, entry + 1) - from);
  }

  /// <summary>The operand before an operator of a dictionary, 0 when it is not there; two-byte operators are 0x0Cnn.</summary>
  private static double Operand(ReadOnlySpan<byte> dictionary, int wanted, int number) {
    Span<double> operands = stackalloc double[48];
    var count = 0;
    for (var i = 0; i < dictionary.Length;) {
      int lead = dictionary[i++];
      if (lead <= 21) {
        if (lead == 12)
          lead = 0x0C00 | dictionary[i++];
        if (lead == wanted)
          return number < count ? operands[number] : 0;

        count = 0;
        continue;
      }

      double value;
      switch (lead) {
        case 28:
          value = BinaryPrimitives.ReadInt16BigEndian(dictionary[i..]);
          i += 2;
          break;
        case 29:
          value = BinaryPrimitives.ReadInt32BigEndian(dictionary[i..]);
          i += 4;
          break;
        case 30: // a decimal number, which no operator read here takes
          while ((dictionary[i++] & 0x0F) != 0x0F) { }
          value = 0;
          break;
        case >= 32 and <= 246:
          value = lead - 139;
          break;
        case >= 247 and <= 250:
          value = (lead - 247) * 256 + dictionary[i++] + 108;
          break;
        default:
          value = -(lead - 251) * 256 - dictionary[i++] - 108;
          break;
      }

      if (count < operands.Length)
        operands[count++] = value;
    }

    return 0;
  }

  private static ushort U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data[at..]);

  // ---- glyph programs ------------------------------------------------------------------------------

  /// <summary>Runs one glyph's charstring: a stack of numbers and operators that move, draw, hint and call.</summary>
  private sealed class Program(CffFont font, Index local) {
    private readonly float[] _stack = new float[513];
    private int _count;
    private int _hints;
    private bool _started;
    private float _x;
    private float _y;

    internal OutlineBuilder Path { get; } = new();

    /// <summary>Whether the glyph goes on after these instructions.</summary>
    internal bool Run(ReadOnlySpan<byte> code, int depth) {
      for (var i = 0; i < code.Length;) {
        int lead = code[i++];
        if (lead is 28 or >= 32) {
          _stack[_count++] = lead switch {
            28 => BinaryPrimitives.ReadInt16BigEndian(code[((i += 2) - 2)..]),
            <= 246 => lead - 139,
            <= 250 => (lead - 247) * 256 + code[i++] + 108,
            <= 254 => -(lead - 251) * 256 - code[i++] - 108,
            _ => BinaryPrimitives.ReadInt32BigEndian(code[((i += 4) - 4)..]) / 65536f,
          };
          continue;
        }

        switch (lead) {
          case 1 or 3 or 18 or 23: // stems
            this.CountHints();
            break;
          case 19 or 20: // a mask of the stems, one bit each
            this.CountHints();
            i += (_hints + 7) / 8;
            break;
          case 21:
            this.Move(2);
            break;
          case 22 or 4:
            this.Move(lead == 22 ? 1 : 0);
            break;
          case 10 or 29: {
            var subroutines = lead == 10 ? local : font._global;
            var bias = subroutines.Count < 1240 ? 107 : subroutines.Count < 33900 ? 1131 : 32768;
            if (depth >= MaxDepth || _count == 0 || !this.Run(font.Entry(subroutines, (int)_stack[--_count] + bias), depth + 1))
              return false;
            break;
          }
          case 11:
            return true;
          case 14:
            return false;
          case 12:
            this.Flex(code[i++]);
            _count = 0;
            break;
          default:
            this.Draw(lead);
            _count = 0;
            break;
        }
      }

      return true;
    }

    private void CountHints() {
      // An odd number before the first stems is the glyph's width.
      _hints += _count / 2;
      _started = true;
      _count = 0;
    }

    /// <summary>Starts a contour; <paramref name="kind"/> is 0 for a vertical, 1 for a horizontal move and 2 for both.</summary>
    private void Move(int kind) {
      var needed = kind == 2 ? 2 : 1;
      var at = !_started && _count > needed ? 1 : 0; // the width comes first
      _started = true;
      if (kind == 0)
        _y += _stack[at];
      else
        _x += _stack[at];
      if (kind == 2)
        _y += _stack[at + 1];
      _count = 0;
      this.Path.MoveTo(new(_x, _y));
    }

    private void Line(float dx, float dy) => this.Path.LineTo(new(_x += dx, _y += dy));

    private void Curve(float dxa, float dya, float dxb, float dyb, float dxc, float dyc) {
      var first = new PointF(_x += dxa, _y += dya);
      var second = new PointF(_x += dxb, _y += dyb);
      this.Path.CubicTo(first, second, new(_x += dxc, _y += dyc));
    }

    private void Draw(int operation) {
      if (!this.Path.IsOpen)
        return;

      var s = _stack;
      var i = 0;
      switch (operation) {
        case 5: // rlineto
          for (; i + 2 <= _count; i += 2)
            this.Line(s[i], s[i + 1]);
          break;
        case 6 or 7: // hlineto, vlineto: the direction alternates
          for (var across = operation == 6; i < _count; ++i, across = !across)
            this.Line(across ? s[i] : 0, across ? 0 : s[i]);
          break;
        case 8 or 24: // rrcurveto, rcurveline
          for (; i + 6 <= _count; i += 6)
            this.Curve(s[i], s[i + 1], s[i + 2], s[i + 3], s[i + 4], s[i + 5]);
          if (operation == 24 && i + 2 <= _count)
            this.Line(s[i], s[i + 1]);
          break;
        case 25: // rlinecurve
          for (; i + 8 <= _count; i += 2)
            this.Line(s[i], s[i + 1]);
          if (i + 6 <= _count)
            this.Curve(s[i], s[i + 1], s[i + 2], s[i + 3], s[i + 4], s[i + 5]);
          break;
        case 26: { // vvcurveto
          var turn = (_count & 1) != 0 ? s[i++] : 0;
          for (; i + 4 <= _count; i += 4, turn = 0)
            this.Curve(turn, s[i], s[i + 1], s[i + 2], 0, s[i + 3]);
          break;
        }
        case 27: { // hhcurveto
          var turn = (_count & 1) != 0 ? s[i++] : 0;
          for (; i + 4 <= _count; i += 4, turn = 0)
            this.Curve(s[i], turn, s[i + 1], s[i + 2], s[i + 3], 0);
          break;
        }
        case 30 or 31: // vhcurveto, hvcurveto: each curve starts along the axis the last one ended across
          for (var across = operation == 31; i + 4 <= _count; i += 4, across = !across) {
            var last = _count - i == 5 ? s[i + 4] : 0;
            if (across)
              this.Curve(s[i], 0, s[i + 1], s[i + 2], last, s[i + 3]);
            else
              this.Curve(0, s[i], s[i + 1], s[i + 2], s[i + 3], last);
          }
          break;
      }
    }

    /// <summary>The operators of two shallow curves; the arithmetic ones, which fonts do not use, are passed over.</summary>
    private void Flex(int operation) {
      if (!this.Path.IsOpen)
        return;

      var s = _stack;
      switch (operation) {
        case 34 when _count >= 7: // hflex
          this.Curve(s[0], 0, s[1], s[2], s[3], 0);
          this.Curve(s[4], 0, s[5], -s[2], s[6], 0);
          break;
        case 35 when _count >= 12: // flex
          this.Curve(s[0], s[1], s[2], s[3], s[4], s[5]);
          this.Curve(s[6], s[7], s[8], s[9], s[10], s[11]);
          break;
        case 36 when _count >= 9: // hflex1
          this.Curve(s[0], s[1], s[2], s[3], s[4], 0);
          this.Curve(s[5], 0, s[6], s[7], s[8], -(s[1] + s[3] + s[7]));
          break;
        case 37 when _count >= 11: { // flex1
          var dx = s[0] + s[2] + s[4] + s[6] + s[8];
          var dy = s[1] + s[3] + s[5] + s[7] + s[9];
          this.Curve(s[0], s[1], s[2], s[3], s[4], s[5]);
          if (Math.Abs(dx) > Math.Abs(dy))
            this.Curve(s[6], s[7], s[8], s[9], s[10], -dy);
          else
            this.Curve(s[6], s[7], s[8], s[9], -dx, s[10]);
          break;
        }
      }
    }
  }
}
