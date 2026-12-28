using System.Buffers.Binary;
using System.Drawing;
using System.Text;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// One glyph's outline in font units with the y axis up: the points and <see cref="PathPointType"/>s of a path, a
/// TrueType curve raised to a cubic.
/// </summary>
internal sealed class GlyphOutline(PointF[] points, byte[] types) {
  internal static readonly GlyphOutline Empty = new([], []);

  internal PointF[] Points { get; } = points;

  internal byte[] Types { get; } = types;
}

/// <summary>
/// The parts of an OpenType font a path of text needs, read from the tables the backend hands out
/// (<see cref="IPlatformBackend.GetFontTable"/>): the design metrics, the characters' glyphs, their advances and
/// their outlines, TrueType (<c>glyf</c>) or PostScript (<c>CFF</c>).
/// </summary>
/// <remarks>Written after the OpenType specification 1.9.1; a variable font gives its default instance.</remarks>
internal sealed class OpenTypeFace {
  /// <summary>How deep glyphs may be made of glyphs before the font is taken for broken.</summary>
  private const int MaxDepth = 8;

  private static readonly Dictionary<(string Family, FontStyle Style), OpenTypeFace?> _faces = [];
  private static IPlatformBackend? _facesOf;

  private readonly byte[] _glyphs;
  private readonly byte[] _locations;
  private readonly byte[] _advances;
  private readonly byte[] _characters;
  private readonly PairKerning? _pairs;
  private readonly CffFont? _postScript;
  private readonly Dictionary<(int Glyph, bool Bold), GlyphOutline> _outlines = [];
  private readonly bool _longLocations;
  private readonly int _glyphCount;
  private readonly int _advanceCount;
  private readonly int _map;
  private readonly bool _symbols;

  private OpenTypeFace(Func<string, byte[]?> table, byte[] head, byte[] horizontal) {
    this.UnitsPerEm = U16(head, 18);
    this.IsItalic = (U16(head, 44) & 2) != 0;
    _longLocations = I16(head, 50) != 0;
    this.Ascender = I16(horizontal, 4);
    this.Descender = -I16(horizontal, 6);
    this.LineGap = I16(horizontal, 8);
    _advanceCount = U16(horizontal, 34);
    _glyphCount = table("maxp") is { Length: >= 6 } profile ? U16(profile, 4) : 0;
    _advances = table("hmtx") ?? [];
    _locations = table("loca") ?? [];
    _glyphs = _locations.Length > 0 ? table("glyf") ?? [] : [];
    _characters = table("cmap") ?? [];
    (_map, _symbols) = PickMap(_characters);
    if (table("GPOS") is { Length: >= 10 } positions)
      _pairs = new(positions);
    if (table("OS/2") is { Length: >= 78 } windows) {
      this.IsHeavy = U16(windows, 4) >= 600;
      this.WinAscent = U16(windows, 74);
      this.WinDescent = U16(windows, 76);
      this.StrikeoutSize = I16(windows, 26);
      this.StrikeoutPosition = I16(windows, 28);
      if ((U16(windows, 62) & 0x80) != 0) {
        // The font asks for its typographic metrics to be used.
        (this.WinAscent, this.WinDescent) = (I16(windows, 68), -I16(windows, 70));
        (this.Ascender, this.Descender, this.LineGap) = (this.WinAscent, this.WinDescent, I16(windows, 72));
      }
    } else {
      this.IsHeavy = (U16(head, 44) & 1) != 0;
      this.WinAscent = this.Ascender;
      this.WinDescent = this.Descender;
    }

    if (table("post") is { Length: >= 12 } postScript) {
      this.UnderlinePosition = I16(postScript, 8);
      this.UnderlineThickness = I16(postScript, 10);
    }

    if (_glyphs.Length == 0 && table("CFF ") is { } compact)
      try {
        _postScript = CffFont.Read(compact);
      } catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException) {
        // Its metrics are still good; its glyphs are empty, as a damaged TrueType one is.
      }
  }

  internal int UnitsPerEm { get; }

  /// <summary>Whether the face is bold enough (600 or more) not to be made bold.</summary>
  internal bool IsHeavy { get; }

  internal bool IsItalic { get; }

  /// <summary>The ascent of the <c>hhea</c> table; <see cref="WinAscent"/> is the cell GDI+ uses.</summary>
  internal int Ascender { get; }

  internal int Descender { get; }

  internal int LineGap { get; }

  internal int WinAscent { get; }

  internal int WinDescent { get; }

  internal int UnderlinePosition { get; }

  internal int UnderlineThickness { get; }

  internal int StrikeoutPosition { get; }

  internal int StrikeoutSize { get; }

  /// <summary>
  /// The distance between two baselines, which GDI works out from both of the font's sets of metrics: the cell plus
  /// what the <c>hhea</c> line has over it.
  /// </summary>
  internal int LineSpacing {
    get {
      var cell = this.WinAscent + this.WinDescent;
      return cell + Math.Max(0, this.LineGap - (cell - (this.Ascender + this.Descender)));
    }
  }

  /// <summary>
  /// The face the running backend draws <paramref name="family"/> with, or <see langword="null"/> when there is no
  /// backend or it gives no font tables.
  /// </summary>
  internal static OpenTypeFace? Of(string family, FontStyle style) {
    if (FontCompat.Backend() is not { } backend)
      return null;

    style &= FontStyle.Bold | FontStyle.Italic;
    lock (_faces) {
      if (!ReferenceEquals(_facesOf, backend)) {
        _faces.Clear();
        _facesOf = backend;
      }

      if (_faces.TryGetValue((family, style), out var known))
        return known;

      var font = new Font(family, 12f, style);
      return _faces[(family, style)] = Read(tag => backend.GetFontTable(font, tag));
    }
  }

  /// <summary>Drops the faces read so far: a name may stand for another one once a font is added.</summary>
  internal static void Forget() {
    lock (_faces)
      _faces.Clear();
  }

  /// <summary>Reads the tables, or gives <see langword="null"/> when they are no font.</summary>
  internal static OpenTypeFace? Read(Func<string, byte[]?> table) {
    if (table("head") is not { Length: >= 54 } head || table("hhea") is not { Length: >= 36 } horizontal || U16(head, 18) == 0)
      return null;

    try {
      return new(table, head, horizontal);
    } catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException) {
      return null;
    }
  }

  /// <summary>The glyph of a character; 0, the font's box for a missing one, when it has none.</summary>
  internal int Glyph(Rune character) {
    if (_map == 0)
      return 0;

    try {
      var glyph = this.Lookup(character.Value);
      return glyph == 0 && _symbols && character.Value < 0x100 ? this.Lookup(0xF000 + character.Value) : glyph;
    } catch (ArgumentException) {
      return 0;
    }
  }

  /// <summary>How far the pen moves over the glyph, in font units.</summary>
  internal int Advance(int glyph) {
    var at = Math.Min(glyph, _advanceCount - 1) * 4;
    return at >= 0 && at + 2 <= _advances.Length ? U16(_advances, at) : 0;
  }

  /// <summary>
  /// How much closer (negative) or wider the font sets a pair of glyphs: by its <c>GPOS</c> table for the script of
  /// <paramref name="character"/>, the first of them. A <c>kern</c> table does not count, as GDI+ passes it over.
  /// </summary>
  internal int Kerning(int left, int right, int character) {
    try {
      return _pairs?.Between(left, right, character) ?? 0;
    } catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException) {
      return 0;
    }
  }

  /// <summary>How much higher an emboldened glyph is: a fiftieth of the em. It gets one unit more in width.</summary>
  private int Emboldening => (this.UnitsPerEm * 20 - 1) / 1000;

  /// <summary>How much further an emboldened glyph moves the pen, in units of the layout's em of 2048 whatever the font's own is.</summary>
  internal int EmboldenedAdvance => this.UnitsPerEm == 2048 ? this.Emboldening + 1 : this.Emboldening;

  /// <summary>The glyph's outline, or the bold one GDI makes of it; a damaged one is empty.</summary>
  internal GlyphOutline Outline(int glyph, bool bold = false) {
    lock (_outlines) {
      if (_outlines.TryGetValue((glyph, bold), out var known))
        return known;

      GlyphOutline outline;
      try {
        outline = _postScript is { } font ? font.Outline(glyph) : this.TrueTypeOutline(glyph, bold);
      } catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException) {
        outline = GlyphOutline.Empty;
      }

      return _outlines[(glyph, bold)] = outline;
    }
  }

  // ---- characters ----------------------------------------------------------------------------------

  /// <summary>The table's best character map: all of Unicode, then its first plane, then a symbol or a Macintosh one.</summary>
  private static (int Offset, bool Symbols) PickMap(byte[] table) {
    if (table.Length < 4)
      return default;

    var best = (Rank: 0, Offset: 0, Symbols: false);
    for (var i = 0; i < U16(table, 2) && 12 + i * 8 <= table.Length; ++i) {
      var (platform, encoding, offset) = (U16(table, 4 + i * 8), U16(table, 6 + i * 8), (int)U32(table, 8 + i * 8));
      if (offset <= 0 || offset + 8 > table.Length)
        continue;

      var rank = (U16(table, offset), platform, encoding) switch {
        (12, 3, 10) => 6,
        (12, 0, _) => 5,
        (4, 3, 1) => 4,
        (4 or 6, 0, _) => 3,
        (4 or 6, 3, 0) => 2,
        (0 or 4 or 6, 1, 0) => 1,
        _ => 0,
      };
      if (rank > best.Rank)
        best = (rank, offset, platform == 3 && encoding == 0);
    }

    return (best.Offset, best.Symbols);
  }

  private int Lookup(int character) {
    ReadOnlySpan<byte> map = _characters.AsSpan(_map);
    switch (U16(map, 0)) {
      case 0:
        return character < 256 ? map[6 + character] : 0;
      case 6: {
        var index = character - U16(map, 6);
        return index >= 0 && index < U16(map, 8) ? U16(map, 10 + index * 2) : 0;
      }
      case 4: {
        if (character > 0xFFFF)
          return 0;

        var size = U16(map, 6); // twice the number of segments
        var (low, high) = (0, size / 2 - 1);
        while (low < high) {
          var middle = (low + high) / 2;
          if (U16(map, 14 + middle * 2) < character)
            low = middle + 1;
          else
            high = middle;
        }

        var start = U16(map, 16 + size + low * 2);
        if (character < start || character > U16(map, 14 + low * 2))
          return 0;

        var delta = U16(map, 16 + size * 2 + low * 2);
        var at = 16 + size * 3 + low * 2;
        var range = U16(map, at);
        if (range == 0)
          return character + delta & 0xFFFF;

        var glyph = U16(map, at + range + (character - start) * 2);
        return glyph == 0 ? 0 : glyph + delta & 0xFFFF;
      }
      case 12: {
        var (low, high) = (0, (int)U32(map, 12) - 1);
        while (low <= high) {
          var middle = (low + high) / 2;
          var group = 16 + middle * 12;
          if (character > U32(map, group + 4))
            low = middle + 1;
          else if (character < U32(map, group))
            high = middle - 1;
          else
            return (int)(U32(map, group + 8) + character - U32(map, group));
        }

        return 0;
      }
      default:
        return 0;
    }
  }

  // ---- TrueType outlines ---------------------------------------------------------------------------

  /// <summary>One point of a TrueType contour, on the curve or steering it.</summary>
  private struct ContourPoint {
    internal float X;
    internal float Y;
    internal bool OnCurve;
    internal bool Last;
  }

  private GlyphOutline TrueTypeOutline(int glyph, bool bold) {
    var points = new List<ContourPoint>();
    var metrics = glyph;
    this.AddContours(glyph, points, ref metrics, 0);
    if (points.Count == 0)
      return GlyphOutline.Empty;

    // The outline begins at the side bearing the metrics give, wherever the points were drawn; a glyph made of others
    // may stand as one of them does.
    var data = this.GlyphData(metrics);
    var shift = data.IsEmpty ? 0 : this.SideBearing(metrics) - I16(data, 2);
    var path = new OutlineBuilder();
    var inwards = bold && TurnsLeft(points);
    for (int i = 0, first = 0; i < points.Count; ++i) {
      if (!points[i].Last)
        continue;

      var contour = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points)[first..(i + 1)];
      if (bold)
        Embolden(contour, this.Emboldening + 1, this.Emboldening, inwards);
      AddContour(path, contour, shift);
      first = i + 1;
    }

    return path.Build();
  }

  private ReadOnlySpan<byte> GlyphData(int glyph) {
    if ((uint)glyph >= (uint)_glyphCount)
      return default;

    var (from, to) = _longLocations
        ? ((int)U32(_locations, glyph * 4), (int)U32(_locations, glyph * 4 + 4))
        : (U16(_locations, glyph * 2) * 2, U16(_locations, glyph * 2 + 2) * 2);
    return to - from < 10 ? default : _glyphs.AsSpan(from, to - from);
  }

  private int SideBearing(int glyph) {
    var at = glyph < _advanceCount ? glyph * 4 + 2 : _advanceCount * 4 + (glyph - _advanceCount) * 2;
    return at + 2 <= _advances.Length ? I16(_advances, at) : 0;
  }

  private void AddContours(int glyph, List<ContourPoint> points, ref int metrics, int depth) {
    var data = this.GlyphData(glyph);
    if (data.IsEmpty)
      return;

    int contours = I16(data, 0);
    if (contours < 0) {
      if (depth < MaxDepth)
        this.AddComponents(data[10..], points, ref metrics, depth);
      return;
    }

    if (contours == 0)
      return;

    var count = U16(data, 10 + contours * 2 - 2) + 1;
    var at = 10 + contours * 2;
    at += 2 + U16(data, at);

    var flags = new byte[count];
    for (var i = 0; i < count;) {
      var flag = data[at++];
      flags[i++] = flag;
      if ((flag & 8) == 0)
        continue;

      for (var repeat = data[at++]; repeat > 0 && i < count; --repeat)
        flags[i++] = flag;
    }

    var start = points.Count;
    var value = 0;
    foreach (var flag in flags) {
      value += (flag & 2) != 0 ? (flag & 16) != 0 ? data[at++] : -data[at++] : (flag & 16) != 0 ? 0 : I16(data, (at += 2) - 2);
      points.Add(new() { X = value, OnCurve = (flag & 1) != 0 });
    }

    value = 0;
    var span = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points)[start..];
    for (var i = 0; i < count; ++i) {
      value += (flags[i] & 4) != 0 ? (flags[i] & 32) != 0 ? data[at++] : -data[at++] : (flags[i] & 32) != 0 ? 0 : I16(data, (at += 2) - 2);
      span[i].Y = value;
    }

    for (var i = 0; i < contours; ++i)
      span[U16(data, 10 + i * 2)].Last = true;
  }

  private void AddComponents(ReadOnlySpan<byte> data, List<ContourPoint> points, ref int metrics, int depth) {
    var whole = points.Count;
    int flags;
    var at = 0;
    do {
      flags = U16(data, at);
      var glyph = U16(data, at + 2);
      at += 4;
      int first, second;
      if ((flags & 1) != 0) {
        (first, second) = (flags & 2) != 0 ? ((int)I16(data, at), (int)I16(data, at + 2)) : (U16(data, at), U16(data, at + 2));
        at += 4;
      } else {
        (first, second) = (flags & 2) != 0 ? ((int)(sbyte)data[at], (int)(sbyte)data[at + 1]) : (data[at], data[at + 1]);
        at += 2;
      }

      var (xx, xy, yx, yy) = (1f, 0f, 0f, 1f);
      if ((flags & 8) != 0) {
        xx = yy = Fraction(data, at);
        at += 2;
      } else if ((flags & 0x40) != 0) {
        (xx, yy) = (Fraction(data, at), Fraction(data, at + 2));
        at += 4;
      } else if ((flags & 0x80) != 0) {
        (xx, xy, yx, yy) = (Fraction(data, at), Fraction(data, at + 2), Fraction(data, at + 4), Fraction(data, at + 6));
        at += 8;
      }

      var start = points.Count;
      int own = glyph;
      this.AddContours(glyph, points, ref own, depth + 1);
      if ((flags & 0x200) != 0)
        metrics = own;
      var part = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points)[start..];
      foreach (ref var point in part)
        (point.X, point.Y) = (point.X * xx + point.Y * yx, point.X * xy + point.Y * yy);

      float dx, dy;
      if ((flags & 2) != 0) {
        (dx, dy) = (first, second);
        if ((flags & 0x1800) == 0x0800) // the offset is scaled with the component
          (dx, dy) = (dx * MathF.Sqrt(xx * xx + xy * xy), dy * MathF.Sqrt(yx * yx + yy * yy));
      } else if (whole + first < start && second < part.Length) {
        // Two points of the parts are laid onto each other.
        (dx, dy) = (points[whole + first].X - part[second].X, points[whole + first].Y - part[second].Y);
      } else
        continue;

      foreach (ref var point in part)
        (point.X, point.Y) = (point.X + dx, point.Y + dy);
    } while ((flags & 0x20) != 0);
  }

  /// <summary>
  /// Whether the glyph's contours run the other way round than TrueType's, as PostScript's do: told by the area they
  /// enclose.
  /// </summary>
  private static bool TurnsLeft(List<ContourPoint> points) {
    var area = 0.0;
    for (int i = 0, first = 0; i < points.Count; ++i) {
      var next = points[i].Last ? first : i + 1;
      if (next < points.Count)
        area += (double)points[i].X * points[next].Y - (double)points[next].X * points[i].Y;
      if (points[i].Last)
        first = i + 1;
    }

    return area > 0;
  }

  /// <summary>
  /// Moves a contour's edges outwards by half of the given amounts and all of it by the other half: the left and lower
  /// edges stay where they are, the right and upper ones move by all of it. No corner moves further than that, however
  /// sharp it is.
  /// </summary>
  /// <param name="points">The contour.</param>
  /// <param name="width">How much wider the glyph gets.</param>
  /// <param name="height">How much higher it gets.</param>
  /// <param name="turnsLeft">Whether the glyph's outer contours run counter-clockwise.</param>
  private static void Embolden(Span<ContourPoint> points, float width, float height, bool turnsLeft) {
    var source = points.ToArray();
    var outwards = turnsLeft ? -1f : 1f;
    for (var i = 0; i < source.Length; ++i) {
      var (inX, inY, inLength) = Edge(source, i, -1);
      var (outX, outY, _) = Edge(source, i, 1);
      (outX, outY) = (-outX, -outY);
      var (x, y) = (width / 2, height / 2);
      var straight = 1 + inX * outX + inY * outY;
      if (inLength > 0 && straight >= 0.0625f) { // else turned back on itself
        // The edges, moved along their normals, meet on the bisector.
        x -= outwards * (inY + outY) * width / 2 / straight;
        y += outwards * (inX + outX) * height / 2 / straight;
      }

      points[i].X += Math.Clamp(x, 0, width);
      points[i].Y += Math.Clamp(y, 0, width);
    }

    // The direction and length to the nearest other point; reversed for the edge that arrives.
    static (float X, float Y, float Length) Edge(ContourPoint[] points, int from, int step) {
      for (var i = (from + step + points.Length) % points.Length; i != from; i = (i + step + points.Length) % points.Length) {
        var (x, y) = (points[from].X - points[i].X, points[from].Y - points[i].Y);
        var length = MathF.Sqrt(x * x + y * y);
        if (length > 0)
          return (x / length, y / length, length);
      }

      return default;
    }
  }

  private static void AddContour(OutlineBuilder path, ReadOnlySpan<ContourPoint> points, float shift) {
    // A contour of one point is an anchor for other glyphs, not a shape.
    if (points.Length < 2)
      return;

    PointF At(in ContourPoint point) => new(point.X + shift, point.Y);
    static PointF Middle(PointF a, PointF b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);

    var (from, to) = (0, points.Length);
    PointF start;
    if (points[0].OnCurve)
      start = At(points[from++]);
    else if (points[^1].OnCurve)
      start = At(points[--to]);
    else
      start = Middle(At(points[0]), At(points[^1]));

    path.MoveTo(start);
    PointF? steer = null;
    for (var i = from; i < to; ++i) {
      var point = At(points[i]);
      if (points[i].OnCurve) {
        if (steer is { } control)
          path.QuadraticTo(control, point);
        else
          path.LineTo(point);
        steer = null;
      } else {
        if (steer is { } control)
          path.QuadraticTo(control, Middle(control, point));
        steer = point;
      }
    }

    if (steer is { } last)
      path.QuadraticTo(last, start);
    path.Close();
  }

  // ---- big-endian numbers --------------------------------------------------------------------------

  internal static ushort U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data[at..]);

  internal static short I16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadInt16BigEndian(data[at..]);

  internal static uint U32(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32BigEndian(data[at..]);

  /// <summary>A signed number with 14 bits of fraction.</summary>
  private static float Fraction(ReadOnlySpan<byte> data, int at) => I16(data, at) / 16384f;
}

/// <summary>Collects a glyph's contours as the points and types of a path.</summary>
internal sealed class OutlineBuilder {
  private readonly List<PointF> _points = [];
  private readonly List<byte> _types = [];

  internal bool IsOpen { get; private set; }

  private void Add(PointF point, PathPointType type) {
    _points.Add(point);
    _types.Add((byte)type);
  }

  internal void MoveTo(PointF point) {
    this.Close();
    this.Add(point, PathPointType.Start);
    this.IsOpen = true;
  }

  internal void LineTo(PointF point) => this.Add(point, PathPointType.Line);

  internal void CubicTo(PointF first, PointF second, PointF end) {
    this.Add(first, PathPointType.Bezier);
    this.Add(second, PathPointType.Bezier);
    this.Add(end, PathPointType.Bezier);
  }

  /// <summary>A curve with one control point, raised to the cubic of the same shape.</summary>
  internal void QuadraticTo(PointF control, PointF end) {
    var start = _points[^1];
    this.CubicTo(
        new((start.X + 2 * control.X) / 3, (start.Y + 2 * control.Y) / 3),
        new((end.X + 2 * control.X) / 3, (end.Y + 2 * control.Y) / 3),
        end);
  }

  internal void Close() {
    if (!this.IsOpen)
      return;

    _types[^1] |= (byte)PathPointType.CloseSubpath;
    this.IsOpen = false;
  }

  internal GlyphOutline Build() {
    this.Close();
    return _points.Count == 0 ? GlyphOutline.Empty : new([.. _points], [.. _types]);
  }
}
