using System.Drawing;
using System.Globalization;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// Lays text out as GDI+ does for <see cref="GraphicsPath.AddString(string, FontFamily, int, float, RectangleF, StringFormat?)"/>:
/// in whole units of an em of 2048, whatever the font's own is, away from any pixel grid, so the outlines come out the same at every size.
/// </summary>
/// <remarks>
/// <para>What was read off GDI+'s own paths: a format other than <see cref="StringFormat.GenericTypographic"/> keeps a
/// sixth of an em free on both sides and an eighth below, and sets the glyphs 3 % wider apart.</para>
/// <para>The font asked for draws every character: a character it lacks is its box. Arabic letters keep their
/// isolated form.</para>
/// </remarks>
internal sealed class TextLayout {
  /// <summary>The units an em has while text is laid out.</summary>
  private const int Em = 2048;

  private const float Tracking = 1.03f;
  private const char Ellipsis = '\u2026';
  private const char SoftHyphen = '\u00AD';

  private enum CellKind { Glyph, Space, Tab, Break }

  /// <summary>One character on the line.</summary>
  private struct Cell {
    internal int Glyph;
    internal int Advance;
    internal int Character;
    internal CellKind Kind;
    internal bool IsHotkey;
    internal bool IsRightToLeft;
  }

  private readonly OpenTypeFace _face;
  private readonly StringFormat _format;
  private readonly bool _typographic;
  private readonly bool _bold;
  private readonly bool _slanted;
  private readonly FontStyle _style;
  private readonly float _scale;
  private readonly float _design;
  private readonly int _ascent;
  private readonly int _descent;
  private readonly int _spacing;

  private TextLayout(OpenTypeFace face, FontStyle style, float emSize, StringFormat? format) {
    _face = face;
    _style = style;
    _format = format ?? new();
    _typographic = _format.IsTypographic;
    _bold = (style & FontStyle.Bold) != 0 && !face.IsHeavy;
    _slanted = (style & FontStyle.Italic) != 0 && !face.IsItalic;
    _scale = emSize / Em;
    _design = (float)Em / face.UnitsPerEm;
    _ascent = this.Design(face.WinAscent);
    _descent = this.Design(face.WinDescent);
    _spacing = this.Design(face.LineSpacing);
  }

  /// <summary>A length in the font's units as whole ones of the layout, a half rounded up.</summary>
  private int Design(int length) => (int)MathF.Floor(length * _design + 0.5f);

  /// <summary>Appends the outlines of <paramref name="text"/> to <paramref name="path"/>.</summary>
  internal static void Append(GraphicsPath path, string text, OpenTypeFace face, FontStyle style, float emSize, RectangleF box, StringFormat? format) {
    if (text.Length > 0 && emSize != 0 && box is { Width: >= 0, Height: >= 0 })
      new TextLayout(face, style, emSize, format).Append(path, text, box);
  }

  private void Append(GraphicsPath path, string text, RectangleF box) {
    var flags = _format.FormatFlags;
    var vertical = (flags & StringFormatFlags.DirectionVertical) != 0;
    var rightToLeft = (flags & StringFormatFlags.DirectionRightToLeft) != 0;
    var (along, across) = (this.Units(box.Width), this.Units(box.Height));
    if (vertical)
      (along, across) = (across, along);

    var margin = _typographic ? 0 : Em / 6;
    var lines = this.Lines(text, along == 0 ? int.MaxValue : Math.Max(1, along - 2 * margin), (vertical ? box.Width : box.Height) / (double)_scale);
    var spacing = _spacing;
    var height = lines.Count * spacing + (_typographic ? 0 : Em / 8);
    var top = _format.LineAlignment switch {
      StringAlignment.Center => (across - height) / 2,
      StringAlignment.Far => across - height,
      _ => 0,
    };

    // Text that runs down starts its lines on the left, so they stack against the direction the glyphs stand in.
    var upwards = vertical && !rightToLeft;
    var alignment = _format.Alignment;
    if (rightToLeft && !vertical && alignment != StringAlignment.Center)
      alignment = alignment == StringAlignment.Near ? StringAlignment.Far : StringAlignment.Near;

    var clips = across > 0 && (flags & StringFormatFlags.NoClip) == 0;
    for (var i = 0; i < lines.Count; ++i) {
      if (clips && (top + i * spacing > across || top + (i + 1) * spacing < 0))
        continue;

      var line = lines[i];
      line.RemoveRange(this.VisibleEnd(line), line.Count - this.VisibleEnd(line));
      var width = this.Width(line);
      var left = alignment switch {
        StringAlignment.Center => (along - width) / 2,
        StringAlignment.Far => along - margin - width,
        _ => margin,
      };

      PointF origin;
      if (vertical) {
        // The top of the glyphs points right.
        var baseline = upwards
            ? top + height - lines.Count * spacing + _descent + i * spacing
            : across - top - _ascent - i * spacing;
        origin = new(baseline, left);
      } else
        origin = new(left, top + _ascent + i * spacing);

      this.Draw(new(path, box.Location, origin, _scale, vertical), line, width);
    }
  }

  /// <summary>A length of the box in units of the layout, a half rounded down.</summary>
  private int Units(float length) => (int)Math.Clamp(Math.Ceiling(length / (double)_scale - 0.5), 0, int.MaxValue / 4);

  // ---- characters ----------------------------------------------------------------------------------

  private List<Cell> Cells(ReadOnlySpan<char> text) {
    var cells = new List<Cell>(text.Length);
    var mode = _format.HotkeyPrefix;
    var hotkey = false;
    for (var i = 0; i < text.Length;) {
      if (Rune.DecodeFromUtf16(text[i..], out var rune, out var length) != System.Buffers.OperationStatus.Done)
        rune = Rune.ReplacementChar;
      i += length;

      if (rune.Value == '&' && mode != HotkeyPrefix.None && !hotkey) {
        hotkey = true;
        continue;
      }

      // An accent joins the letter before it where the font has the two as one.
      if (cells.Count > 0 && Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark && this.Compose(cells[^1].Character, rune) is { } whole) {
        cells[^1] = this.MakeCell(whole) with { IsHotkey = cells[^1].IsHotkey };
        continue;
      }

      cells.Add(this.MakeCell(rune) with { IsHotkey = hotkey && mode == HotkeyPrefix.Show && rune.Value != '&' });
      hotkey = false;
    }

    return cells;
  }

  private Rune? Compose(int letter, Rune mark)
    => Accents.Compose(letter, mark.Value) is not 0 and var whole && _face.Glyph(new(whole)) != 0 ? new Rune(whole) : null;

  private Cell MakeCell(Rune rune) {
    var cell = new Cell { Character = rune.Value, IsRightToLeft = IsRightToLeft(rune.Value) };
    switch (rune.Value) {
      case '\t':
        cell.Kind = CellKind.Tab;
        return cell;
      case SoftHyphen or '\u200B':
        cell.Kind = CellKind.Break;
        return cell;
      case < ' ' or (>= 0x7F and < 0xA0):
      case >= 0x200C and <= 0x200F when (_format.FormatFlags & StringFormatFlags.DisplayFormatControl) == 0:
      case >= 0x202A and <= 0x202E when (_format.FormatFlags & StringFormatFlags.DisplayFormatControl) == 0:
        cell.Kind = CellKind.Break;
        return cell;
    }

    cell.Glyph = _face.Glyph(rune);
    cell.Advance = this.Design(_face.Advance(cell.Glyph)) + (_bold ? _face.EmboldenedAdvance : 0);
    cell.Kind = rune.Value is ' ' or 0x3000 || (Rune.IsWhiteSpace(rune) && rune.Value is not (0xA0 or 0x202F)) ? CellKind.Space : CellKind.Glyph;
    return cell;
  }

  private int Advance(List<Cell> cells, int index, int end, int position) {
    var cell = cells[index];
    if (cell.Kind == CellKind.Tab)
      return this.NextTab(position) - position;
    if (cell.Character == Ellipsis && index > 0 && index + 1 == cells.Count)
      return cell.Advance;

    var advance = cell.Advance;
    if (index + 1 < end && cell is { Glyph: not 0, IsRightToLeft: false })
      advance += this.Design(_face.Kerning(cell.Glyph, cells[index + 1].Glyph, cell.Character));
    return this.Tracked(advance);
  }

  private int Tracked(int advance) => _typographic ? advance : (int)MathF.Round(advance * Tracking);

  /// <summary>The first tab stop after a position; without any a tab is one unit wide.</summary>
  private int NextTab(int position) => _format.TabStops.IsEmpty ? position + 1 : (int)Math.Round(_format.NextTab(position * (double)_scale) / _scale);

  /// <summary>The width of a line, the blanks at its end left out.</summary>
  private int Width(List<Cell> line) => this.Width(line, this.VisibleEnd(line));

  private int Width(List<Cell> line, int end) {
    var width = 0;
    for (var i = 0; i < end; ++i)
      width += this.Advance(line, i, end, width);
    return width;
  }

  private int VisibleEnd(List<Cell> line) {
    var end = line.Count;
    if ((_format.FormatFlags & StringFormatFlags.MeasureTrailingSpaces) == 0)
      while (end > 0 && line[end - 1].Kind is CellKind.Space)
        --end;
    return end;
  }

  // ---- lines ---------------------------------------------------------------------------------------

  private List<List<Cell>> Lines(string text, int width, double height) {
    var lines = new List<List<Cell>>();
    var flags = _format.FormatFlags;
    var wrap = (flags & StringFormatFlags.NoWrap) == 0;
    var spacing = _spacing;
    var trimming = _format.Trimming;

    // Which lines a height has room for: whole ones only with LineLimit, else a quarter of the last one. Text that is
    // not trimmed goes on, unseen: where it stands depends on all of its lines.
    bool HasRoom(int index) => height == 0 || ((flags & StringFormatFlags.LineLimit) != 0
        ? (index + 1) * spacing <= height
        : trimming == StringTrimming.None || index * spacing + spacing / 4.0 <= height);

    var rest = text.AsSpan();
    if (rest.EndsWith("\n"))
      rest = rest[..^1];
    while (true) {
      var end = rest.IndexOf('\n');
      var cells = this.Cells(end < 0 ? rest : rest[..end]);
      for (var start = 0; ;) {
        if (!HasRoom(lines.Count))
          return lines;

        var last = !HasRoom(lines.Count + 1);
        if (trimming != StringTrimming.None && (last || !wrap)) {
          lines.Add(this.Trimmed(cells[start..], width, goesOn: last && end >= 0));
          break;
        }

        var stop = wrap ? this.Fit(cells, start, width, words: true) : cells.Count;
        var line = cells[start..stop];
        if (stop < cells.Count && line is [.., { Character: SoftHyphen }])
          line[^1] = this.MakeCell(new('-'));
        lines.Add(line);
        start = stop;
        if (start >= cells.Count)
          break;
      }

      if (end < 0)
        return lines;
      rest = rest[(end + 1)..];
    }
  }

  /// <summary>
  /// Where a line of cells from <paramref name="start"/> on ends. Blanks hang over its end, and a word wider than the
  /// line is cut.
  /// </summary>
  private int Fit(List<Cell> cells, int start, int width, bool words) {
    var position = 0;
    var chance = start;
    for (var i = start; i < cells.Count; ++i) {
      if (cells[i].Kind != CellKind.Space && i > start && position + this.Advance(cells, i, i + 1, position) > width)
        return words && chance > start ? chance : i;

      position += this.Advance(cells, i, cells.Count, position);
      if (i + 1 < cells.Count && CanBreak(cells[i], cells[i + 1])
          && (cells[i].Character != SoftHyphen || position + this.Tracked(this.MakeCell(new('-')).Advance) <= width))
        chance = i + 1;
    }

    return cells.Count;
  }

  /// <summary>Whether a line may end between two characters.</summary>
  private static bool CanBreak(in Cell before, in Cell after) {
    if (after.Kind == CellKind.Tab)
      return true;
    if (after.Kind == CellKind.Space || before.Kind == CellKind.Tab)
      return false;
    if (before.Kind == CellKind.Space)
      return true;
    if (IsClosing(after.Character))
      return false;
    if (before.Character is '-' or '%' or '!' or '?' or ')' or ']' or '}' or SoftHyphen or '\u200B' or (>= '\u2010' and <= '\u2014') or Ellipsis)
      return true;
    return after.Character is '(' or '[' or '{' && before.Kind == CellKind.Glyph || (IsIdeograph(before.Character) || IsIdeograph(after.Character)) && !IsOpening(before.Character);
  }

  private static bool IsOpening(int character) => character is '(' or '[' or '{' or '\u3008' or '\u300A' or '\u300C' or '\u300E' or '\u3010' or '\uFF08';

  private static bool IsClosing(int character) => character is ')' or ']' or '}' or '!' or '?' or ',' or '.' or ':' or ';' or '%' or '-' or '\u3001' or '\u3002' or '\u3009' or '\u300B' or '\u300D' or '\u300F' or '\u3011' or '\uFF09' or '\uFF0C';

  private static bool IsIdeograph(int character) => character is (>= 0x2E80 and <= 0x9FFF) or (>= 0xAC00 and <= 0xD7AF) or (>= 0xF900 and <= 0xFAFF) or (>= 0x20000 and <= 0x3FFFF);

  /// <summary>
  /// The line cut to the width as the format's trimming says; <paramref name="goesOn"/> tells that lines below it are
  /// left out, which an ellipsis at the end shows too.
  /// </summary>
  private List<Cell> Trimmed(List<Cell> cells, int width, bool goesOn) {
    var trimming = _format.Trimming;
    var atEnd = trimming is StringTrimming.EllipsisCharacter or StringTrimming.EllipsisWord;
    if (this.Width(cells) <= width && !(goesOn && atEnd))
      return cells;

    var words = trimming is StringTrimming.Word or StringTrimming.EllipsisWord;
    var dots = this.MakeCell(new(Ellipsis));
    var room = width - dots.Advance;
    if (trimming == StringTrimming.EllipsisPath)
      return room < 0 ? cells : this.WithoutMiddle(cells, dots, room);

    // An ellipsis that leaves no room for a letter is left out.
    if (!atEnd || cells.Count == 0 || this.Advance(cells, 0, 1, 0) > room)
      return cells[..this.Fit(cells, 0, width, words)];

    var line = cells[..this.Fit(cells, 0, room, words)];
    line.RemoveRange(this.VisibleEnd(line), line.Count - this.VisibleEnd(line));
    line.Add(dots);
    return line;
  }

  /// <summary>
  /// A path with an ellipsis in it: its last part from the backslash on is kept when it fits, else as much of the end
  /// as of the start.
  /// </summary>
  private List<Cell> WithoutMiddle(List<Cell> cells, in Cell dots, int room) {
    var tail = cells.FindLastIndex(static cell => cell.Character == '\\');
    var left = tail < 0 ? -1 : room - this.Width(cells[tail..], cells.Count - tail);
    if (left < 0) {
      left = room / 2;
      tail = cells.Count;
      for (var used = 0; tail > 0 && (used += this.Advance(cells, tail - 1, cells.Count, used)) <= left;)
        --tail;
    }

    var head = 0;
    for (var used = 0; head < tail && (used += this.Advance(cells, head, cells.Count, used)) <= left;)
      ++head;
    return [.. cells[..head], dots, .. cells[tail..]];
  }

  // ---- directions ----------------------------------------------------------------------------------

  private static bool IsRightToLeft(int character) => character is (>= 0x0590 and <= 0x08FF and not (>= 0x0660 and <= 0x0669)) or 0x200F or (>= 0xFB1D and <= 0xFDFF) or (>= 0xFE70 and <= 0xFEFE) or (>= 0x10800 and <= 0x10FFF) or (>= 0x1E800 and <= 0x1EFFF);

  /// <summary>
  /// Where each character of a line begins, in units of the layout from the line's left: from left to right, but runs of
  /// right-to-left letters turned round, numbers in them not (the Unicode bidirectional algorithm without its explicit
  /// embeddings).
  /// </summary>
  private void Place(List<Cell> line, Span<int> left) {
    var rightToLeft = (_format.FormatFlags & (StringFormatFlags.DirectionRightToLeft | StringFormatFlags.DirectionVertical)) == StringFormatFlags.DirectionRightToLeft;
    var position = 0;
    var plain = !rightToLeft;
    for (var i = 0; i < line.Count; ++i) {
      left[i] = position;
      position += this.Advance(line, i, line.Count, position);
      plain &= !line[i].IsRightToLeft;
    }

    if (plain)
      return;

    var width = position;
    Span<byte> levels = line.Count <= 256 ? stackalloc byte[line.Count] : new byte[line.Count];
    Levels(line, rightToLeft, levels);
    var order = new int[line.Count];
    var advances = new int[line.Count];
    for (var i = 0; i < line.Count; ++i)
      (order[i], advances[i]) = (i, (i + 1 < line.Count ? left[i + 1] : width) - left[i]);

    for (byte level = 2; level > 0; --level)
      for (var i = 0; i < line.Count; ++i) {
        var start = i;
        while (i < line.Count && levels[i] >= level)
          ++i;
        order.AsSpan(start, i - start).Reverse();
      }

    position = 0;
    foreach (var index in order) {
      left[index] = position;
      position += advances[index];
      if (levels[index] == 1 && Mirrored(line[index].Character) is not 0 and var mirrored)
        line[index] = line[index] with { Glyph = _face.Glyph(new(mirrored)) };
    }
  }

  /// <summary>The level of each character: odd ones run to the left.</summary>
  private static void Levels(List<Cell> line, bool rightToLeft, Span<byte> levels) {
    const byte neutral = byte.MaxValue;
    var ground = (byte)(rightToLeft ? 1 : 0);
    var strong = ground;
    for (var i = 0; i < line.Count; ++i) {
      var character = line[i].Character;
      if (line[i].IsRightToLeft)
        levels[i] = strong = 1;
      else if (IsDigit(character) || (i > 0 && i + 1 < line.Count && character is '.' or ',' or ':' or '/' && IsDigit(line[i - 1].Character) && IsDigit(line[i + 1].Character)))
        levels[i] = strong == 1 ? (byte)2 : LeftToRight();
      else if (Rune.IsValid(character) && Rune.IsLetter(new(character)))
        levels[i] = strong = LeftToRight();
      else
        levels[i] = neutral;
    }

    // What has no direction takes the one on both of its sides, or the line's.
    for (var i = 0; i < line.Count;) {
      if (levels[i] != neutral) {
        ++i;
        continue;
      }

      var end = i;
      while (end < line.Count && levels[end] == neutral)
        ++end;
      var before = i == 0 ? ground == 1 : TurnsLeft(line, levels, i - 1);
      var after = end == line.Count ? ground == 1 : TurnsLeft(line, levels, end);
      levels[i..end].Fill(before == after ? before ? (byte)1 : LeftToRight() : ground);
      i = end;
    }

    byte LeftToRight() => rightToLeft ? (byte)2 : (byte)0;

    static bool TurnsLeft(List<Cell> line, ReadOnlySpan<byte> levels, int index) => levels[index] == 1 || (levels[index] == 2 && IsDigit(line[index].Character));

    static bool IsDigit(int character) => character is (>= '0' and <= '9') or (>= 0x0660 and <= 0x0669);
  }

  private static int Mirrored(int character) => character switch {
    '(' => ')',
    ')' => '(',
    '[' => ']',
    ']' => '[',
    '{' => '}',
    '}' => '{',
    '<' => '>',
    '>' => '<',
    '\u00AB' => '\u00BB',
    '\u00BB' => '\u00AB',
    _ => 0,
  };

  // ---- drawing -------------------------------------------------------------------------------------

  /// <summary>Takes points of the layout to the path.</summary>
  private readonly struct Pen(GraphicsPath path, PointF box, PointF origin, float scale, bool vertical) {
    internal GraphicsPath Path => path;

    internal PointF At(float x, float y) => vertical
        ? new(Geometry.Down(box.X + (origin.X + y) * (double)scale), Geometry.Down(box.Y + (origin.Y + x) * (double)scale))
        : new(Geometry.Down(box.X + (origin.X + x) * (double)scale), Geometry.Down(box.Y + (origin.Y - y) * (double)scale));
  }

  private void Draw(in Pen pen, List<Cell> line, int width) {
    pen.Path.SetMarkers();
    if (line.Count == 0)
      return;

    Span<int> left = line.Count <= 256 ? stackalloc int[line.Count] : new int[line.Count];
    this.Place(line, left);
    var marked = false;
    for (var i = 0; i < line.Count; ++i)
      if (line[i].Kind == CellKind.Glyph) {
        if (marked)
          pen.Path.SetMarkers();
        marked = this.DrawGlyph(pen, line[i].Glyph, left[i]) || marked;
      }

    // The bars under hotkeys count as part of the last letter.
    var position = 0;
    for (var i = 0; i < line.Count; ++i) {
      var advance = this.Advance(line, i, line.Count, position);
      if (line[i].IsHotkey)
        this.DrawRule(pen, left[i], advance, _face.UnderlinePosition, _face.UnderlineThickness);
      position += advance;
    }

    if (marked)
      pen.Path.SetMarkers();
    if (width == 0)
      return;
    if ((_style & FontStyle.Strikeout) != 0)
      this.DrawRule(pen, 0, width, _face.StrikeoutPosition, _face.StrikeoutSize);
    if ((_style & FontStyle.Underline) != 0)
      this.DrawRule(pen, 0, width, _face.UnderlinePosition, _face.UnderlineThickness);
  }

  private bool DrawGlyph(in Pen pen, int glyph, int position) {
    var outline = _face.Outline(glyph, _bold);
    if (outline.Points.Length == 0)
      return false;

    var points = new PointF[outline.Points.Length];
    for (var i = 0; i < points.Length; ++i) {
      var (x, y) = (outline.Points[i].X, outline.Points[i].Y);
      if (_slanted)
        x += MathF.Round(y * 0.33984375f * 64) / 64;
      points[i] = pen.At(position + x * _design, y * _design);
    }

    pen.Path.AddOutline(points, outline.Types);
    return true;
  }

  private void DrawRule(in Pen pen, int position, int width, int middle, int thickness) {
    (middle, thickness) = (this.Design(middle), this.Design(thickness));
    var top = middle + thickness / 2;
    pen.Path.AddOutline(
        [pen.At(position, top), pen.At(position + width, top), pen.At(position + width, top - thickness), pen.At(position, top - thickness)],
        [(byte)PathPointType.Start, (byte)PathPointType.Line, (byte)PathPointType.Line, (byte)(PathPointType.Line | PathPointType.CloseSubpath)]);
  }
}
