using System.Buffers.Binary;
using System.Drawing;
using System.Numerics;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// Draws into an enhanced metafile: every call becomes GDI records, so the picture stays sharp at any size and its
/// texts stay texts. Written from the [MS-EMF] specification; names of records and fields are the specification's.
/// </summary>
/// <remarks>
/// Units are sixteenths of a pixel at 96 dpi, which keeps curves, thin lines and turned texts exact. GDI has no
/// translucent brushes and pens: a translucent area or solid line becomes one blended pixel stretched behind a clip
/// path; translucent dashes, curves, outlines and texts take the colour they have over the background.
/// </remarks>
internal sealed partial class MetafileGraphics : IGraphics {
  private const int U = 16;
  private const uint NullBrush = 0x80000005, NullPen = 0x80000008;

  // Record types, [MS-EMF] 2.1.1.
  private const int Header = 1, PolyBezier = 2, Polygon = 3, Polyline = 4, PolyPolygon = 8, SetWindowExt = 9, SetWindowOrg = 10, SetViewportExt = 11,
    SetViewportOrg = 12, EndOfFile = 14, SetMapMode = 17, SetBackgroundMode = 18, SetPolyFillMode = 19, SetStretchMode = 21, SetTextAlign = 22, SetTextColor = 24,
    IntersectClip = 30, SaveContext = 33, RestoreContext = 34, SetWorldTransform = 35, SelectObject = 37, CreateBrush = 39, Ellipse = 42, RoundRectangle = 44,
    BeginPath = 59, EndPath = 60, SelectClipPath = 67, CreateFont = 82, TextOut = 84, CreatePen = 95, Blend = 114;

  private readonly MemoryStream _file = new();
  private readonly Func<string, Font, Size> _measure;
  private readonly Color _back;
  private readonly Dictionary<(int Kind, int Color, int Width, int Style), uint> _objects = [];
  private readonly Dictionary<(Font Font, int Height, int Angle), uint> _fonts = [];
  private readonly Stack<State> _states = [];
  private State _state;
  private int _records;

  private struct State {
    public uint Brush, Pen, Font;
    public int TextColor, FillMode;
  }

  /// <param name="size">The size of the picture in pixels.</param>
  /// <param name="back">What lies behind translucent lines and texts.</param>
  /// <param name="measure">Measures text as the chart was laid out with.</param>
  public MetafileGraphics(Size size, Color back, Func<string, Font, Size> measure) {
    (_measure, _back) = (measure, Color.FromArgb(255, back));

    // The reference device: 3840 × 2400 pixels at 96 dpi are 1016 × 635 millimetres.
    const int DeviceWidth = 3840, DeviceHeight = 2400, WidthInMillimetres = 1016, HeightInMillimetres = 635;
    this.Begin(Header);
    this.Box(0, 0, size.Width - 1, size.Height - 1);
    this.Box(0, 0, Hundredths(size.Width), Hundredths(size.Height));
    this.Int(0x464D4520); // " EMF"
    this.Int(0x10000);
    this.Ints(0, 0, 0, 0, 0, 0); // bytes, records and handles follow at the end; no description, no palette
    this.Ints(DeviceWidth, DeviceHeight, WidthInMillimetres, HeightInMillimetres);
    this.Ints(0, 0, 0);
    this.Ints(WidthInMillimetres * 1000, HeightInMillimetres * 1000);
    this.End();

    this.Record(SetMapMode, 8); // anisotropic
    this.Record(SetWindowOrg, 0, 0);
    this.Record(SetWindowExt, size.Width * U, size.Height * U);
    this.Record(SetViewportOrg, 0, 0);
    this.Record(SetViewportExt, size.Width, size.Height);
    this.Record(SetBackgroundMode, 1); // transparent
    this.Record(SetPolyFillMode, 1); // alternate
    this.Record(SetStretchMode, 4); // halftone
    this.Record(SetTextAlign, 0);
    this.Record(SetTextColor, 0);
    _state.FillMode = 1;
    this.Pick(NullPen, ref _state.Pen);
    this.Pick(NullBrush, ref _state.Brush);

    static int Hundredths(int pixels) => (int)Math.Round(pixels * 2540 / 96.0);
  }

  /// <summary>Ends the picture and returns the file.</summary>
  public byte[] ToArray() {
    this.Begin(EndOfFile);
    this.Ints(0, 0, 20);
    this.End();
    var file = _file.ToArray();
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(48), file.Length);
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(52), _records);
    BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(56), checked((short)(_objects.Count + _fonts.Count + 1)));
    return file;
  }

  #region Records

  private long _start;

  private void Begin(int type) {
    _start = _file.Position;
    ++_records;
    this.Ints(type, 0);
  }

  private void End() {
    while (_file.Position % 4 != 0)
      _file.WriteByte(0);
    var end = _file.Position;
    _file.Position = _start + 4;
    this.Int((int)(end - _start));
    _file.Position = end;
  }

  private void Int(int value) {
    Span<byte> bytes = stackalloc byte[4];
    BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
    _file.Write(bytes);
  }

  private void Float(float value) => this.Int(BitConverter.SingleToInt32Bits(value));

  private void Ints(params ReadOnlySpan<int> values) {
    foreach (var value in values)
      this.Int(value);
  }

  private void Box(int left, int top, int right, int bottom) => this.Ints(left, top, right, bottom);

  /// <summary>The bounds of a record, which readers work out themselves when they are empty.</summary>
  private void NoBounds() => this.Box(0, 0, -1, -1);

  private void Record(int type, params ReadOnlySpan<int> values) {
    this.Begin(type);
    this.Ints(values);
    this.End();
  }

  private void Pick(uint handle, ref uint current) {
    if (handle == current)
      return;

    current = handle;
    this.Record(SelectObject, (int)handle);
  }

  private uint NextHandle => (uint)(_objects.Count + _fonts.Count + 1);

  /// <summary>A COLORREF: red in the lowest byte.</summary>
  private static int Reference(Color color) => color.R | color.G << 8 | color.B << 16;

  /// <summary>The colour a translucent one has over the background.</summary>
  private Color Opaque(Color color) => color.A == 255 ? color : SurfacePainter.Mix(_back, Color.FromArgb(255, color), color.A / 255.0);

  private void UseBrush(Color color) {
    this.Pick(NullPen, ref _state.Pen);
    var key = (0, Reference(color), 0, 0);
    if (!_objects.TryGetValue(key, out var handle)) {
      handle = this.NextHandle;
      this.Record(CreateBrush, (int)handle, 0, key.Item2, 0);
      _objects.Add(key, handle);
    }

    this.Pick(handle, ref _state.Brush);
  }

  /// <summary>A geometric pen: square ends that cover the end pixels, or flat ones between dashes.</summary>
  private void UsePen(Color color, int thickness, DashStyle style = DashStyle.Solid) {
    this.Pick(NullBrush, ref _state.Brush);
    var key = (1, Reference(this.Opaque(color)), thickness, (int)style);
    if (!_objects.TryGetValue(key, out var handle)) {
      handle = this.NextHandle;
      var pattern = Strokes.Pattern(style);
      this.Begin(CreatePen);
      this.Ints((int)handle, 0, 0, 0, 0);
      this.Ints(0x10000 | (pattern.IsEmpty ? 0x100 : 0x200 | 7), thickness * U, 0, key.Item2, 0, pattern.Length);
      foreach (var length in pattern)
        this.Int(length * thickness * U);
      this.End();
      _objects.Add(key, handle);
    }

    this.Pick(handle, ref _state.Pen);
  }

  private void UseFillMode(FillMode mode) {
    var value = mode == FillMode.Winding ? 2 : 1;
    if (value == _state.FillMode)
      return;

    _state.FillMode = value;
    this.Record(SetPolyFillMode, value);
  }

  /// <summary>Points as they are, for areas, or in the middle of their pixels, for lines.</summary>
  private void Points(int type, ReadOnlySpan<Point> points, int shift) {
    this.Begin(type);
    this.NoBounds();
    this.Int(points.Length);
    foreach (var p in points)
      this.Ints(p.X * U + shift, p.Y * U + shift);
    this.End();
  }

  private void Figures(ReadOnlySpan<Point> points, ReadOnlySpan<int> lengths) {
    int figures = 0, total = 0, offset = 0;
    foreach (var length in lengths) {
      var count = Math.Min(Math.Max(length, 0), points.Length - offset);
      offset += count;
      if (count >= 3)
        (figures, total) = (figures + 1, total + count);
    }

    this.Begin(PolyPolygon);
    this.NoBounds();
    this.Ints(figures, total);
    offset = 0;
    foreach (var length in lengths) {
      var count = Math.Min(Math.Max(length, 0), points.Length - offset);
      offset += count;
      if (count >= 3)
        this.Int(count);
    }

    offset = 0;
    foreach (var length in lengths) {
      var count = Math.Min(Math.Max(length, 0), points.Length - offset);
      if (count >= 3)
        foreach (var p in points.Slice(offset, count))
          this.Ints(p.X * U, p.Y * U);
      offset += count;
    }

    this.End();
  }

  #endregion

  #region Areas

  private void Save() {
    _states.Push(_state);
    this.Record(SaveContext);
  }

  private void Restore() {
    _state = _states.Pop();
    this.Record(RestoreContext, -1);
  }

  /// <summary>Draws a shape filled with a colour: as itself, or as the clip of one blended pixel when translucent.</summary>
  private void Fill(Color color, Rectangle bounds, Action shape) {
    if (color.A == 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (color.A == 255) {
      this.UseBrush(color);
      shape();
      return;
    }

    this.Save();
    this.ClipTo(shape);
    this.Pixels([color.ToArgb()], 1, 1, bounds.X * U, bounds.Y * U, bounds.Width * U, bounds.Height * U);
    this.Restore();
  }

  private void ClipTo(Action shape) {
    this.Record(BeginPath);
    shape();
    this.Record(EndPath);
    this.Record(SelectClipPath, 1); // and
  }

  /// <summary>
  /// Blends pixels, straight 0xAARRGGBB, stretched into a box of metafile units. They are written premultiplied, each
  /// with its own alpha: LibreOffice passes over a constant alpha and would draw shadows solid.
  /// </summary>
  private void Pixels(ReadOnlySpan<int> argb, int width, int height, int left, int top, int boxWidth, int boxHeight) {
    const int Fixed = 108, Info = 40;
    this.Begin(Blend);
    this.NoBounds();
    this.Ints(left, top, boxWidth, boxHeight, 0x01FF0000, 0, 0);
    this.Identity();
    this.Ints(0xFFFFFF, 0, Fixed, Info, Fixed + Info, width * height * 4, width, height);
    this.Ints(Info, width, height, 1 | 32 << 16, 0, width * height * 4, 0, 0, 0, 0);
    for (var y = height - 1; y >= 0; --y)
      foreach (var pixel in argb.Slice(y * width, width)) {
        var alpha = pixel >>> 24;
        this.Int(alpha << 24 | Times(pixel >> 16) << 16 | Times(pixel >> 8) << 8 | Times(pixel));
        int Times(int channel) => ((channel & 255) * alpha + 127) / 255;
      }

    this.End();
  }

  private void Identity() {
    this.Float(1);
    this.Ints(0, 0);
    this.Float(1);
    this.Ints(0, 0);
  }

  public void FillRectangle(Color color, Rectangle bounds) {
    if (color.A is > 0 and < 255 && bounds.Width > 0 && bounds.Height > 0) {
      this.Pixels([color.ToArgb()], 1, 1, bounds.X * U, bounds.Y * U, bounds.Width * U, bounds.Height * U);
      return;
    }

    this.Fill(color, bounds, () => this.Points(Polygon, Corners(bounds), 0));
  }

  private static Point[] Corners(Rectangle b) => [new(b.Left, b.Top), new(b.Right, b.Top), new(b.Right, b.Bottom), new(b.Left, b.Bottom)];

  public void FillEllipse(Color color, Rectangle bounds)
    => this.Fill(color, bounds, () => this.Record(Ellipse, bounds.Left * U, bounds.Top * U, bounds.Right * U, bounds.Bottom * U));

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius)
    => this.Fill(color, bounds, () => this.Rounded(bounds, radius, 0));

  private void Rounded(Rectangle bounds, int radius, int inset) {
    var round = Math.Max(0, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height))) * U - inset * 2;
    this.Record(RoundRectangle, bounds.Left * U + inset, bounds.Top * U + inset, bounds.Right * U - inset, bounds.Bottom * U - inset, Math.Max(0, round), Math.Max(0, round));
  }

  public void FillPolygon(Color color, ReadOnlySpan<Point> points) => this.FillPath(color, points, [points.Length], FillMode.Winding);

  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3 || color.A == 0)
      return;

    this.UseFillMode(fillMode);
    var (all, lengths) = (points.ToArray(), figureLengths.ToArray());
    this.Fill(color, Around(points), () => this.Figures(all, lengths));
  }

  /// <summary>The pixels of a pattern become one picture behind a clip path.</summary>
  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    var bounds = Around(points);
    if (points.Length < 3 || bounds.Width <= 0 || bounds.Height <= 0 || !Matrix3x2.Invert(pattern.Transform, out var inverse))
      return;

    var pixels = new int[checked(bounds.Width * bounds.Height)];
    for (var y = 0; y < bounds.Height; ++y)
      for (var x = 0; x < bounds.Width; ++x)
        pixels[y * bounds.Width + x] = Patterns.Sample(pattern, inverse, bounds.X + x, bounds.Y + y);
    if (points.SequenceEqual(Corners(bounds))) {
      this.Pixels(pixels, bounds.Width, bounds.Height, bounds.X * U, bounds.Y * U, bounds.Width * U, bounds.Height * U);
      return;
    }

    this.UseFillMode(fillMode);
    this.Save();
    var (all, lengths) = (points.ToArray(), figureLengths.ToArray());
    this.ClipTo(() => this.Figures(all, lengths));
    this.Pixels(pixels, bounds.Width, bounds.Height, bounds.X * U, bounds.Y * U, bounds.Width * U, bounds.Height * U);
    this.Restore();
  }

  private static Rectangle Around(ReadOnlySpan<Point> points) {
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    foreach (var p in points)
      (left, top, right, bottom) = (Math.Min(left, p.X), Math.Min(top, p.Y), Math.Max(right, p.X), Math.Max(bottom, p.Y));
    return points.IsEmpty ? default : Rectangle.FromLTRB(left, top, right, bottom);
  }

  #endregion

  #region Lines

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (thickness * 2 >= Math.Min(bounds.Width, bounds.Height)) {
      this.FillRectangle(color, bounds);
      return;
    }

    this.FillPath(color, [.. Corners(bounds), .. Corners(Rectangle.Inflate(bounds, -thickness, -thickness))], [4, 4]);
  }

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) {
    if (color.A == 0 || thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    this.UsePen(color, thickness);
    var inset = thickness * U / 2;
    this.Record(Ellipse, bounds.Left * U + inset, bounds.Top * U + inset, bounds.Right * U - inset, bounds.Bottom * U - inset);
  }

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) {
    if (color.A == 0 || thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    this.UsePen(color, thickness);
    this.Rounded(bounds, radius, thickness * U / 2);
  }

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.DrawPolyline(color, [new(x1, y1), new(x2, y2)], thickness);

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (color.A == 0 || thickness <= 0 || points.Length < 2)
      return;

    if (color.A < 255 && dashStyle == DashStyle.Solid) {
      this.Blended(color, points, thickness);
      return;
    }

    this.UsePen(color, thickness, dashStyle);
    this.Points(Polyline, points, Middle(thickness));
  }

  /// <summary>A translucent line as one area: a box around each of its parts, all turning the same way.</summary>
  private void Blended(Color color, ReadOnlySpan<Point> points, int thickness) {
    var parts = points.Length - 1;
    var boxes = new int[parts * 8];
    var (half, shift) = (thickness * U / 2f, Middle(thickness));
    for (var i = 0; i < parts; ++i) {
      var (from, to) = (new Vector2(points[i].X, points[i].Y) * U, new Vector2(points[i + 1].X, points[i + 1].Y) * U);
      var along = (from == to ? Vector2.UnitX : Vector2.Normalize(to - from)) * half;
      var across = new Vector2(-along.Y, along.X);
      ReadOnlySpan<Vector2> corners = [from - along - across, to + along - across, to + along + across, from - along + across];
      for (var c = 0; c < 4; ++c)
        (boxes[i * 8 + c * 2], boxes[i * 8 + c * 2 + 1]) = ((int)MathF.Round(corners[c].X) + shift, (int)MathF.Round(corners[c].Y) + shift);
    }

    this.UseFillMode(FillMode.Winding);
    this.Fill(color, Rectangle.Inflate(Around(points), thickness + 1, thickness + 1), () => {
      this.Begin(PolyPolygon);
      this.NoBounds();
      this.Ints(parts, parts * 4);
      for (var i = 0; i < parts; ++i)
        this.Int(4);
      this.Ints(boxes);
      this.End();
    });
  }

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (color.A == 0 || thickness <= 0 || points.Length < 2)
      return;

    this.UsePen(color, thickness, dashStyle);
    this.Points(Polygon, points, Middle(thickness));
  }

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (color.A == 0 || thickness <= 0)
      return;

    this.UsePen(color, thickness, dashStyle);
    this.Points(PolyBezier, [start, control1, control2, end], Middle(thickness));
  }

  /// <summary>A line an odd number of pixels wide runs through the middle of its pixels, one of an even number between them.</summary>
  private static int Middle(int thickness) => (thickness & 1) * U / 2;

  #endregion

  #region Texts and pictures

  public Size MeasureText(string text, Font font) => text.Length == 0 ? Size.Empty : _measure(text, font);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
    => this.DrawText(text, font, color, bounds, alignment, TextTrimming.None, Matrix3x2.Identity);

  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise) {
    var middle = new Vector2(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
    var level = new Rectangle((int)middle.X - bounds.Height / 2, (int)middle.Y - bounds.Width / 2, bounds.Height, bounds.Width);
    this.DrawText(text, font, color, level, ContentAlignment.MiddleCenter, TextTrimming.None, Matrix3x2.CreateRotation(clockwise ? MathF.PI / 2 : -MathF.PI / 2, middle));
  }

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform) {
    if (trimming == TextTrimming.Ellipsis)
      text = ((IGraphics)this).Ellipsize(text, font, bounds.Width);
    if (string.IsNullOrEmpty(text) || color.A == 0)
      return;

    var scale = MathF.Sqrt(transform.M11 * transform.M11 + transform.M12 * transform.M12);
    var angle = -(int)Math.Round(Math.Atan2(transform.M12, transform.M11) * 1800 / Math.PI);
    this.UseFont(font, (int)Math.Round(font.SizeInPoints * 96 / 72 * U * scale), angle);
    if (Reference(this.Opaque(color)) is var paint && paint != _state.TextColor) {
      _state.TextColor = paint;
      this.Record(SetTextColor, paint);
    }

    var size = this.MeasureText(text, font);
    var y = alignment switch {
      ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => bounds.Bottom - size.Height,
      ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => bounds.Y + (bounds.Height - size.Height) / 2f,
      _ => bounds.Y,
    };
    var lines = text.ReplaceLineEndings("\n").Split('\n');
    foreach (var line in lines) {
      var width = this.MeasureText(line, font).Width;
      var x = alignment switch {
        ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => bounds.X + (bounds.Width - width) / 2f,
        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => bounds.Right - width,
        _ => bounds.X,
      };
      if (line.Length > 0)
        this.Line(line, font, Vector2.Transform(new(x, y), transform), scale, width > bounds.Width && transform.IsIdentity ? bounds : default);
      y += size.Height / (float)lines.Length;
    }
  }

  private void Line(string line, Font font, Vector2 at, float scale, Rectangle clip) {
    const int Fixed = 76;
    var bytes = Encoding.Unicode.GetBytes(line);
    var padded = (bytes.Length + 3) & ~3;
    this.Begin(TextOut);
    this.NoBounds();
    this.Int(2); // the advanced graphics mode, which needs no scale
    this.Float(1);
    this.Float(1);
    this.Ints((int)Math.Round(at.X * U), (int)Math.Round(at.Y * U), line.Length, Fixed, clip.IsEmpty ? 0 : 4);
    this.Box(clip.Left * U, clip.Top * U, clip.Right * U, clip.Bottom * U);
    this.Int(Fixed + padded);
    _file.Write(bytes);
    if (padded > bytes.Length)
      _file.Write([0, 0]);

    // The advances the chart was laid out with, whatever font the reader finds.
    var before = 0;
    for (var i = 0; i < line.Length; ++i) {
      var until = char.IsHighSurrogate(line[i]) ? before : (int)Math.Round(this.MeasureText(line[..(i + 1)], font).Width * U * scale);
      this.Int(until - before);
      before = until;
    }

    this.End();
  }

  private void UseFont(Font font, int height, int angle) {
    if (!_fonts.TryGetValue((font, height, angle), out var handle)) {
      handle = this.NextHandle;
      this.Begin(CreateFont);
      this.Ints((int)handle, -Math.Max(1, height), 0, angle, angle, font.Style.HasFlag(FontStyle.Bold) ? 700 : 400);
      _file.Write([(byte)(font.Style.HasFlag(FontStyle.Italic) ? 1 : 0), (byte)(font.Style.HasFlag(FontStyle.Underline) ? 1 : 0), (byte)(font.Style.HasFlag(FontStyle.Strikeout) ? 1 : 0), 1, 0, 0, 0, 0]);
      Span<byte> panose = stackalloc byte[320 - 28];
      panose.Clear();
      Encoding.Unicode.GetBytes(font.Family[..Math.Min(31, font.Family.Length)]).CopyTo(panose);
      _file.Write(panose);
      this.End();
      _fonts.Add((font, height, angle), handle);
    }

    this.Pick(handle, ref _state.Font);
  }

  public void DrawImage(IImage image, Rectangle bounds) => this.DrawImage(image, bounds, default, Matrix3x2.Identity);

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => this.DrawImage(image, bounds, scaling, Matrix3x2.Identity);

  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling)
    => this.DrawImage(image, bounds, scaling, new(-1, 0, 0, 1, bounds.Left + bounds.Right, 0));

  /// <summary>An image without pixels to give leaves nothing.</summary>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, Matrix3x2 transform) {
    if (bounds.Width <= 0 || bounds.Height <= 0 || image.Width <= 0 || image.Height <= 0)
      return;

    var pixels = new int[checked(image.Width * image.Height)];
    if (!image.TryCopyPixels(pixels))
      return;

    if (transform.IsIdentity) {
      this.Pixels(pixels, image.Width, image.Height, bounds.X * U, bounds.Y * U, bounds.Width * U, bounds.Height * U);
      return;
    }

    this.Save();
    this.Begin(SetWorldTransform);
    this.Float(transform.M11);
    this.Float(transform.M12);
    this.Float(transform.M21);
    this.Float(transform.M22);
    this.Float(transform.M31 * U);
    this.Float(transform.M32 * U);
    this.End();
    this.Pixels(pixels, image.Width, image.Height, bounds.X * U, bounds.Y * U, bounds.Width * U, bounds.Height * U);
    this.Restore();
  }

  #endregion

  #region Clips

  public void PushClip(Rectangle bounds) {
    this.Save();
    this.Record(IntersectClip, bounds.Left * U, bounds.Top * U, Math.Max(bounds.Left, bounds.Right) * U, Math.Max(bounds.Top, bounds.Bottom) * U);
  }

  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3) {
      this.PushClip(Rectangle.Empty);
      return;
    }

    this.UseFillMode(fillMode);
    this.Save();
    var (all, lengths) = (points.ToArray(), figureLengths.ToArray());
    this.ClipTo(() => this.Figures(all, lengths));
  }

  public void PopClip() {
    if (_states.Count > 0)
      this.Restore();
  }

  #endregion
}
