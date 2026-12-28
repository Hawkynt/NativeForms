using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Font = Hawkynt.NativeForms.Drawing.Font;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.Graphics</c> on top of the toolkit's <see cref="IGraphics"/>, so the painting code of
/// an imported WinForms project (<c>Paint</c>, <c>DrawItem</c>, <c>OnPaint</c>) keeps its shape. The importer
/// wraps the handler's surface once per call (<c>using var g = new Graphics(e.Graphics);</c>).
/// </summary>
/// <remarks>
/// <para>Coordinates are floats as in GDI+ and are rounded to device pixels. <see cref="DrawRectangle(Pen, RectangleF)"/>
/// covers <c>Width + 1</c> by <c>Height + 1</c> pixels, as a GDI+ outline does.</para>
/// <para>The world transform is applied here: under translation and scale rectangles, ellipses, text and images
/// stay what they are; under rotation or shear shapes become polygons, and text and images are handed to the
/// surface with the transform (<see cref="IGraphics.DrawText(string, Font, Color, Rectangle, ContentAlignment, TextTrimming, System.Numerics.Matrix3x2)"/>,
/// <see cref="IGraphics.DrawImage(IImage, Rectangle, ImageScaling, System.Numerics.Matrix3x2)"/>), which rotates and shears them.</para>
/// <para>The clip is a rectangle (a <see cref="Region"/>'s bounds less the gaps between its rectangles) less the rectangles cut out of it
/// (<see cref="ExcludeClip(Rectangle)"/>, <see cref="CombineMode.Exclude"/>), pushed on the surface's clip stack
/// (as a path with holes once something is cut out) and popped again by <see cref="Dispose"/>,
/// <see cref="ResetClip"/> and <see cref="Restore"/>.</para>
/// </remarks>
public sealed partial class Graphics : IDisposable {
  private readonly IGraphics _surface;
  private Affine _transform = Affine.Identity;
  private RectangleF? _clip;
  private List<Rectangle>? _holes;
  private bool _pushed;
  private Point[] _buffer = [];
  private List<PointF>? _scratch;
  private IDisposable? _owned;

  /// <summary>Wraps <paramref name="surface"/>.</summary>
  public Graphics(IGraphics surface) => _surface = surface ?? throw new ArgumentNullException(nameof(surface));

  /// <summary>
  /// Draws onto an off-screen bitmap: one made by <see cref="Bitmaps.Create(int, int)"/> or
  /// <c>IPlatformBackend.CreateBitmapSurface</c> (an imported <c>new Bitmap(width, height)</c> becomes the former).
  /// Disposing the graphics leaves the bitmap alone, as in GDI+.
  /// </summary>
  /// <exception cref="ArgumentException"><paramref name="image"/> is a loaded picture, which cannot be drawn on, or indexed, as in GDI+.</exception>
  public static Graphics FromImage(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    if (PixelCodec.IsIndexed(image.PixelFormat))
      throw new ArgumentException("A Graphics object cannot be created from an image that has an indexed pixel format.", nameof(image));

    return image is IBitmapSurface bitmap
      ? new(bitmap.Graphics)
      : throw new ArgumentException("Only an off-screen bitmap (Bitmaps.Create, IPlatformBackend.CreateBitmapSurface) can be drawn on.", nameof(image));
  }

  /// <summary>
  /// GDI+'s <c>Graphics.FromHwnd</c>: the surface of the realized control whose native handle is <paramref name="hwnd"/>
  /// (its <see cref="Control.CreateGraphics"/>). Any other handle, as the desktop's <c>IntPtr.Zero</c> that code passes
  /// to measure text, gets an off-screen surface of the running backend: it measures as a control would, and what is
  /// drawn on it is shown nowhere. Dispose it when done; that releases the control's surface or the off-screen one.
  /// </summary>
  /// <exception cref="PlatformNotSupportedException">No control owns the handle and no backend is registered.</exception>
  public static Graphics FromHwnd(nint hwnd) {
    if (Control.FromHandle(hwnd) is { } control)
      return new(control.CreateGraphics());
    var measuring = Bitmaps.Create(1, 1);
    return new(measuring.Graphics) { _owned = measuring };
  }

  /// <summary>The toolkit surface drawn on.</summary>
  public IGraphics Surface => _surface;

  /// <summary>Kept for imported code; every backend anti-aliases curves.</summary>
  public SmoothingMode SmoothingMode { get; set; }

  /// <summary>Kept for imported code; text is drawn by the platform's own renderer.</summary>
  public TextRenderingHint TextRenderingHint { get; set; }

  /// <summary><see cref="InterpolationMode.NearestNeighbor"/> draws enlarged images crisp (<see cref="ImageScaling.Crisp"/>); every other mode smooth.</summary>
  public InterpolationMode InterpolationMode { get; set; }

  /// <summary>Kept for imported code.</summary>
  public CompositingQuality CompositingQuality { get; set; }

  /// <summary>Kept for imported code; drawing always blends.</summary>
  public CompositingMode CompositingMode { get; set; }

  /// <summary>Kept for imported code.</summary>
  public PixelOffsetMode PixelOffsetMode { get; set; }

  /// <summary>Kept for imported code.</summary>
  public int TextContrast { get; set; } = 4;

  /// <summary>Kept for imported code; drawing is in pixels.</summary>
  public GraphicsUnit PageUnit { get; set; } = GraphicsUnit.Display;

  /// <summary>Kept for imported code; drawing is in pixels, so a page point is a device point.</summary>
  public float PageScale { get; set; } = 1;

  /// <summary>Where, in device pixels, the 8 × 8 tile of a <see cref="HatchBrush"/> starts.</summary>
  public Point RenderingOrigin { get; set; }

  /// <summary>The world transform, for the brushes that place a picture by it.</summary>
  internal Affine WorldTransform => _transform;

  /// <summary>Horizontal resolution: 96 dots per inch times the surface's <see cref="IGraphics.DeviceScale"/>.</summary>
  public float DpiX => (float)(96 * _surface.DeviceScale);

  /// <summary>Vertical resolution: 96 dots per inch times the surface's <see cref="IGraphics.DeviceScale"/>.</summary>
  public float DpiY => (float)(96 * _surface.DeviceScale);

  // ---- transform ----------------------------------------------------------------------------------

  /// <summary>A copy of the world transform; setting it copies the matrix in.</summary>
  public Matrix Transform {
    get => new(_transform);
    set => _transform = (value ?? throw new ArgumentNullException(nameof(value))).Value;
  }

  /// <summary>The world transform's elements; setting them sets the transform.</summary>
  public System.Numerics.Matrix3x2 TransformElements {
    get => _transform.ToMatrix();
    set => _transform = new(value.M11, value.M12, value.M21, value.M22, value.M31, value.M32);
  }

  /// <summary>Converts <paramref name="pts"/> in place from <paramref name="srcSpace"/> to <paramref name="destSpace"/>; page and device are the same, as drawing is in pixels.</summary>
  /// <exception cref="ArgumentException">The world transform cannot be inverted for a conversion into the world.</exception>
  public void TransformPoints(CoordinateSpace destSpace, CoordinateSpace srcSpace, params PointF[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    if (this.SpaceTransform(destSpace, srcSpace) is not { } map)
      return;
    for (var i = 0; i < pts.Length; ++i)
      pts[i] = map.Apply(pts[i].X, pts[i].Y);
  }

  /// <summary>Converts <paramref name="pts"/> in place from <paramref name="srcSpace"/> to <paramref name="destSpace"/>, rounded to whole pixels.</summary>
  /// <exception cref="ArgumentException">The world transform cannot be inverted for a conversion into the world.</exception>
  public void TransformPoints(CoordinateSpace destSpace, CoordinateSpace srcSpace, params Point[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    if (this.SpaceTransform(destSpace, srcSpace) is not { } map)
      return;
    for (var i = 0; i < pts.Length; ++i) {
      var p = map.Apply(pts[i].X, pts[i].Y);
      pts[i] = new((int)MathF.Round(p.X), (int)MathF.Round(p.Y));
    }
  }

  /// <summary>The map from one space to another; <see langword="null"/> where they are the same.</summary>
  private Affine? SpaceTransform(CoordinateSpace destSpace, CoordinateSpace srcSpace) {
    var fromWorld = srcSpace == CoordinateSpace.World;
    if (fromWorld == (destSpace == CoordinateSpace.World))
      return null;
    if (fromWorld)
      return _transform;
    return _transform.Inverse() ?? throw new ArgumentException("The world transform cannot be inverted.");
  }

  /// <summary>Adds a translation to the world transform.</summary>
  public void TranslateTransform(float dx, float dy, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Translation(dx, dy), order);

  /// <summary>Adds a scale to the world transform.</summary>
  public void ScaleTransform(float sx, float sy, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Scaling(sx, sy), order);

  /// <summary>Adds a clockwise rotation to the world transform.</summary>
  public void RotateTransform(float angle, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Rotation(angle), order);

  /// <summary>Combines the world transform with <paramref name="matrix"/>.</summary>
  public void MultiplyTransform(Matrix matrix, MatrixOrder order = MatrixOrder.Prepend) {
    ArgumentNullException.ThrowIfNull(matrix);
    _transform = _transform.Combine(matrix.Value, order);
  }

  /// <summary>Resets the world transform to the identity.</summary>
  public void ResetTransform() => _transform = Affine.Identity;

  // ---- state --------------------------------------------------------------------------------------

  /// <summary>Everything <see cref="Save"/> keeps.</summary>
  internal readonly record struct State(Affine Transform, RectangleF? Clip, Rectangle[] Holes, SmoothingMode Smoothing, TextRenderingHint Hint,
    InterpolationMode Interpolation, CompositingQuality Quality, CompositingMode Compositing, PixelOffsetMode Offset);

  private State Current => new(_transform, _clip, _holes is { Count: > 0 } holes ? [.. holes] : [], this.SmoothingMode,
    this.TextRenderingHint, this.InterpolationMode, this.CompositingQuality, this.CompositingMode, this.PixelOffsetMode);

  private void Apply(State state) {
    _transform = state.Transform;
    this.SmoothingMode = state.Smoothing;
    this.TextRenderingHint = state.Hint;
    this.InterpolationMode = state.Interpolation;
    this.CompositingQuality = state.Quality;
    this.CompositingMode = state.Compositing;
    this.PixelOffsetMode = state.Offset;
    _clip = state.Clip;
    _holes?.Clear();
    if (state.Holes.Length > 0)
      (_holes ??= []).AddRange(state.Holes);
    this.ApplyClip();
  }

  /// <summary>Saves the transform, clip and quality settings.</summary>
  public GraphicsState Save() => new(this.Current);

  /// <summary>Restores what <see cref="Save"/> saved.</summary>
  public void Restore(GraphicsState gstate) => this.Apply((gstate ?? throw new ArgumentNullException(nameof(gstate))).Saved);

  /// <summary>Saves the state, as <see cref="Save"/>.</summary>
  public GraphicsContainer BeginContainer() => new(this.Current);

  /// <summary>Restores what <see cref="BeginContainer()"/> saved.</summary>
  public void EndContainer(GraphicsContainer container) => this.Apply((container ?? throw new ArgumentNullException(nameof(container))).Saved);

  // ---- clip ---------------------------------------------------------------------------------------

  /// <summary>The clip, in world coordinates; infinite when none is set.</summary>
  public Region Clip {
    get {
      var region = _clip is { } clip ? new Region(this.World(clip)) : new Region();
      if (_holes is { Count: > 0 } holes)
        foreach (var hole in holes)
          region.Exclude(this.World(hole));
      return region;
    }
    set => this.SetClip(value ?? throw new ArgumentNullException(nameof(value)), CombineMode.Replace);
  }

  /// <summary>The clip's bounds in world coordinates.</summary>
  public RectangleF ClipBounds => this.Clip.GetBounds(this);

  /// <summary>The clip's bounds in world coordinates.</summary>
  public RectangleF VisibleClipBounds => this.ClipBounds;

  /// <summary>Whether the clip is empty: no area, or all of it cut out.</summary>
  public bool IsClipEmpty {
    get {
      if (_clip is not { } clip)
        return false;
      if (clip.Width <= 0 || clip.Height <= 0)
        return true;
      if (_holes is not { Count: > 0 } holes)
        return false;

      // The holes are disjoint and inside the clip, so they cover it exactly when their areas add up to it.
      var box = Device(clip);
      long area = 0;
      foreach (var hole in holes)
        area += (long)hole.Width * hole.Height;
      return area >= (long)box.Width * box.Height;
    }
  }

  /// <summary>Whether the clip is empty.</summary>
  public bool IsVisibleClipEmpty => this.IsClipEmpty;

  /// <summary>Clips to <paramref name="rect"/>, combined with the current clip by <paramref name="combineMode"/>.</summary>
  public void SetClip(RectangleF rect, CombineMode combineMode = CombineMode.Replace) => this.Combine(_transform.Bounds(rect), combineMode);

  /// <summary>Clips to <paramref name="rect"/>, combined with the current clip by <paramref name="combineMode"/>.</summary>
  public void SetClip(Rectangle rect, CombineMode combineMode = CombineMode.Replace) => this.SetClip((RectangleF)rect, combineMode);

  /// <summary>
  /// Clips to <paramref name="region"/>: its bounds less the gaps between its rectangles where it replaces or narrows
  /// the clip, each of its rectangles where it is cut out, its bounds where it widens the clip.
  /// </summary>
  public void SetClip(Region region, CombineMode combineMode) {
    ArgumentNullException.ThrowIfNull(region);
    if (!region.Infinite && combineMode == CombineMode.Exclude) {
      foreach (var part in region.Parts)
        this.Cut(Device(_transform.Bounds(part)));
      this.ApplyClip();
    } else if (!region.Infinite) {
      var box = region.Box;
      this.SetClip(box, combineMode);
      if (combineMode is not (CombineMode.Replace or CombineMode.Intersect) || !_transform.IsAxisAligned || region.Parts.Count <= 1)
        return;

      using var gaps = new Region(box);
      gaps.Exclude(region);
      foreach (var gap in gaps.Parts)
        this.Cut(Device(_transform.Bounds(gap)));
      this.ApplyClip();
    } else if (combineMode is CombineMode.Replace or CombineMode.Union)
      this.ResetClip();
    else if (combineMode == CombineMode.Exclude) {
      _holes?.Clear();
      _clip = RectangleF.Empty;
      this.ApplyClip();
    }
  }

  /// <summary>Clips to the box around <paramref name="path"/>.</summary>
  public void SetClip(GraphicsPath path, CombineMode combineMode = CombineMode.Replace) {
    ArgumentNullException.ThrowIfNull(path);
    this.SetClip(path.GetBounds(), combineMode);
  }

  /// <summary>Takes over the clip of <paramref name="g"/>.</summary>
  public void SetClip(Graphics g, CombineMode combineMode = CombineMode.Replace) {
    ArgumentNullException.ThrowIfNull(g);
    if (combineMode == CombineMode.Replace) {
      _clip = g._clip;
      _holes?.Clear();
      if (g._holes is { Count: > 0 } holes)
        (_holes ??= []).AddRange(holes);
      this.ApplyClip();
    } else if (g._clip is { } clip)
      this.Combine(clip, combineMode);
    else if (combineMode == CombineMode.Union)
      this.ResetClip();
  }

  /// <summary>Narrows the clip to <paramref name="rect"/>.</summary>
  public void IntersectClip(RectangleF rect) => this.SetClip(rect, CombineMode.Intersect);

  /// <summary>Narrows the clip to <paramref name="rect"/>.</summary>
  public void IntersectClip(Rectangle rect) => this.SetClip(rect, CombineMode.Intersect);

  /// <summary>Narrows the clip to the bounds of <paramref name="region"/>.</summary>
  public void IntersectClip(Region region) => this.SetClip(region, CombineMode.Intersect);

  /// <summary>Cuts <paramref name="rect"/> (its box, under a rotation) out of the clip.</summary>
  public void ExcludeClip(Rectangle rect) => this.SetClip(rect, CombineMode.Exclude);

  /// <summary>Cuts the bounds of <paramref name="region"/> out of the clip; an infinite region leaves nothing.</summary>
  public void ExcludeClip(Region region) => this.SetClip(region ?? throw new ArgumentNullException(nameof(region)), CombineMode.Exclude);

  /// <summary>Moves the clip.</summary>
  public void TranslateClip(float dx, float dy) {
    var offset = _transform.ApplyVector(dx, dy);
    if (_holes is { Count: > 0 } holes) {
      var shift = new Point(Round(offset.X), Round(offset.Y));
      for (var i = 0; i < holes.Count; ++i) {
        var hole = holes[i];
        hole.Offset(shift);
        holes[i] = hole;
      }
    }

    if (_clip is { } clip) {
      clip.Offset(offset.X, offset.Y);
      _clip = clip;
    }

    this.ApplyClip();
  }

  /// <summary>Moves the clip.</summary>
  public void TranslateClip(int dx, int dy) => this.TranslateClip((float)dx, dy);

  /// <summary>Removes the clip.</summary>
  public void ResetClip() {
    _clip = null;
    _holes?.Clear();
    this.ApplyClip();
  }

  /// <summary>Whether the point lies inside the clip.</summary>
  public bool IsVisible(PointF point) {
    var device = _transform.Apply(point.X, point.Y);
    if (_clip is { } clip && !clip.Contains(device))
      return false;
    if (_holes is { Count: > 0 } holes)
      foreach (var hole in holes)
        if (((RectangleF)hole).Contains(device))
          return false;
    return true;
  }

  /// <summary>Whether the point lies inside the clip.</summary>
  public bool IsVisible(Point point) => this.IsVisible((PointF)point);

  /// <summary>Whether the point lies inside the clip.</summary>
  public bool IsVisible(float x, float y) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether the point lies inside the clip.</summary>
  public bool IsVisible(int x, int y) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether any part of the rectangle lies inside the clip (not inside one cut-out alone).</summary>
  public bool IsVisible(RectangleF rect) {
    var device = _transform.Bounds(rect);
    if (_clip is { } clip && !clip.IntersectsWith(device))
      return false;
    if (_holes is { Count: > 0 } holes) {
      if (_clip is { } box)
        device.Intersect(box);
      foreach (var hole in holes)
        if (((RectangleF)hole).Contains(device))
          return false;
    }

    return true;
  }

  /// <summary>Whether any part of the rectangle lies inside the clip.</summary>
  public bool IsVisible(Rectangle rect) => this.IsVisible((RectangleF)rect);

  private void Combine(RectangleF device, CombineMode mode) {
    switch (mode) {
      case CombineMode.Exclude:
        this.Cut(Device(device));
        break;
      case CombineMode.Replace or CombineMode.Complement:
        _holes?.Clear();
        _clip = device;
        break;
      case CombineMode.Intersect:
        _clip = _clip is { } clip ? RectangleF.Intersect(clip, device) : device;
        this.KeepHolesIn(Device(_clip.Value));
        break;
      case CombineMode.Union or CombineMode.Xor:
        // The bounding box of both; what the new rectangle covers is no longer cut out.
        _clip = _clip is { } old ? RectangleF.Union(old, device) : null;
        if (_clip is null)
          _holes?.Clear();
        else
          this.Uncut(Device(device));
        break;
    }

    this.ApplyClip();
  }

  /// <summary>Cuts a device rectangle out of the clip, keeping the cut-outs disjoint and inside the clip.</summary>
  private void Cut(Rectangle hole) {
    if (_clip is { } clip)
      hole.Intersect(Device(clip));
    if (hole.Width <= 0 || hole.Height <= 0)
      return;

    this.Uncut(hole);
    (_holes ??= []).Add(hole);
  }

  /// <summary>Takes a device rectangle out of every cut-out, splitting those it overlaps.</summary>
  private void Uncut(Rectangle area) {
    if (_holes is not { Count: > 0 } holes)
      return;

    for (var i = holes.Count - 1; i >= 0; --i) {
      var hole = holes[i];
      if (!hole.IntersectsWith(area))
        continue;

      holes.RemoveAt(i);
      var middle = Rectangle.Intersect(hole, area);
      if (middle.Top > hole.Top)
        holes.Add(Rectangle.FromLTRB(hole.Left, hole.Top, hole.Right, middle.Top));
      if (middle.Bottom < hole.Bottom)
        holes.Add(Rectangle.FromLTRB(hole.Left, middle.Bottom, hole.Right, hole.Bottom));
      if (middle.Left > hole.Left)
        holes.Add(Rectangle.FromLTRB(hole.Left, middle.Top, middle.Left, middle.Bottom));
      if (middle.Right < hole.Right)
        holes.Add(Rectangle.FromLTRB(middle.Right, middle.Top, hole.Right, middle.Bottom));
    }
  }

  /// <summary>Narrows every cut-out to <paramref name="box"/>, dropping those left empty.</summary>
  private void KeepHolesIn(Rectangle box) {
    if (_holes is not { Count: > 0 } holes)
      return;

    for (var i = holes.Count - 1; i >= 0; --i) {
      var hole = Rectangle.Intersect(holes[i], box);
      if (hole.Width <= 0 || hole.Height <= 0)
        holes.RemoveAt(i);
      else
        holes[i] = hole;
    }
  }

  /// <summary>How far out, in device pixels, an unclipped surface is taken to reach when something is cut out of it.</summary>
  private const int _Far = 1 << 22;

  private void ApplyClip() {
    if (_pushed) {
      _surface.PopClip();
      _pushed = false;
    }

    if (_holes is { Count: > 0 } holes) {
      // The clip with its cut-outs as one even-odd path: the outer rectangle, then each disjoint hole inside it.
      var outer = _clip is { } box ? Device(box) : Rectangle.FromLTRB(-_Far, -_Far, _Far, _Far);
      var figures = holes.Count + 1;
      var points = this.Buffer(figures * 4);
      Span<int> lengths = figures <= 64 ? stackalloc int[figures] : new int[figures];
      Corners(outer, points);
      for (var i = 0; i < holes.Count; ++i)
        Corners(holes[i], points[((i + 1) * 4)..]);
      lengths.Fill(4);
      _surface.PushClip(points, lengths, Hawkynt.NativeForms.Drawing.FillMode.Alternate);
      _pushed = true;
    } else if (_clip is { } clip) {
      _surface.PushClip(Device(clip));
      _pushed = true;
    }
  }

  private static void Corners(Rectangle r, Span<Point> into) {
    into[0] = new(r.Left, r.Top);
    into[1] = new(r.Right, r.Top);
    into[2] = new(r.Right, r.Bottom);
    into[3] = new(r.Left, r.Bottom);
  }

  private RectangleF World(RectangleF device) => _transform.Inverse() is { } inverse ? inverse.Bounds(device) : device;

  /// <summary>Pops the clip this pushed onto the surface, and disposes a control's <see cref="ControlGraphics"/> it wraps (an imported <c>CreateGraphics()</c>) or the off-screen surface <see cref="FromHwnd"/> made.</summary>
  public void Dispose() {
    if (_pushed) {
      _surface.PopClip();
      _pushed = false;
    }

    if (_surface is ControlGraphics created)
      created.Dispose();
    _owned?.Dispose();
    _owned = null;
  }

  /// <summary>Does nothing: every call draws at once.</summary>
  public void Flush() { }

  /// <summary>Does nothing: every call draws at once.</summary>
  public void Flush(FlushIntention intention) { }

  /// <summary>The colour itself: every surface draws in true colour.</summary>
  public Color GetNearestColor(Color color) => color;

  // ---- rectangles ---------------------------------------------------------------------------------

  /// <summary>Fills the clip — or, without one, the whole surface — with <paramref name="color"/>.</summary>
  public void Clear(Color color) => _surface.FillRectangle(color, _clip is { } clip ? Device(clip) : new(0, 0, short.MaxValue, short.MaxValue));

  /// <summary>Fills a rectangle; a <see cref="LinearGradientBrush"/> fills it with a gradient.</summary>
  public void FillRectangle(Brush brush, RectangleF rect) {
    ArgumentNullException.ThrowIfNull(brush);
    if (rect.Width <= 0 || rect.Height <= 0)
      return;

    if (!_transform.IsAxisAligned || brush.IsPattern) {
      this.FillFigure(brush, this.Corners(rect), FillMode.Winding);
      return;
    }

    var device = this.DeviceRect(rect);
    if (brush is not LinearGradientBrush gradient) {
      _surface.FillRectangle(brush.Solid, device);
      return;
    }

    var (direction, start, end) = gradient.Along(rect);
    var flipped = direction == GradientDirection.Horizontal ? _transform.M11 < 0 : _transform.M22 < 0;
    _surface.FillGradient(flipped ? end : start, flipped ? start : end, device, direction);
  }

  /// <summary>Fills a rectangle.</summary>
  public void FillRectangle(Brush brush, Rectangle rect) => this.FillRectangle(brush, (RectangleF)rect);

  /// <summary>Fills a rectangle.</summary>
  public void FillRectangle(Brush brush, float x, float y, float width, float height) => this.FillRectangle(brush, new RectangleF(x, y, width, height));

  /// <summary>Fills a rectangle.</summary>
  public void FillRectangle(Brush brush, int x, int y, int width, int height) => this.FillRectangle(brush, new RectangleF(x, y, width, height));

  /// <summary>Fills each rectangle.</summary>
  public void FillRectangles(Brush brush, params RectangleF[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    foreach (var rect in rects)
      this.FillRectangle(brush, rect);
  }

  /// <summary>Fills each rectangle.</summary>
  public void FillRectangles(Brush brush, params Rectangle[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    foreach (var rect in rects)
      this.FillRectangle(brush, rect);
  }

  /// <summary>Strokes a rectangle's outline, covering <c>Width + 1</c> by <c>Height + 1</c> pixels as GDI+ does.</summary>
  public void DrawRectangle(Pen pen, RectangleF rect) {
    ArgumentNullException.ThrowIfNull(pen);
    if (!_transform.IsAxisAligned || pen.DashStyle != DashStyle.Solid || pen.IsCompound) {
      this.StrokeLines(pen, this.Corners(rect), this.Stroke(pen), closed: true);
      return;
    }

    var device = this.DeviceRect(rect);
    _surface.DrawRectangle(pen.Ink, new(device.X, device.Y, device.Width + 1, device.Height + 1), this.Stroke(pen));
  }

  /// <summary>Strokes a rectangle's outline.</summary>
  public void DrawRectangle(Pen pen, Rectangle rect) => this.DrawRectangle(pen, (RectangleF)rect);

  /// <summary>Strokes a rectangle's outline.</summary>
  public void DrawRectangle(Pen pen, float x, float y, float width, float height) => this.DrawRectangle(pen, new RectangleF(x, y, width, height));

  /// <summary>Strokes a rectangle's outline.</summary>
  public void DrawRectangle(Pen pen, int x, int y, int width, int height) => this.DrawRectangle(pen, new RectangleF(x, y, width, height));

  /// <summary>Strokes each rectangle's outline.</summary>
  public void DrawRectangles(Pen pen, params RectangleF[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    foreach (var rect in rects)
      this.DrawRectangle(pen, rect);
  }

  /// <summary>Strokes each rectangle's outline.</summary>
  public void DrawRectangles(Pen pen, params Rectangle[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    foreach (var rect in rects)
      this.DrawRectangle(pen, rect);
  }

  // ---- lines --------------------------------------------------------------------------------------

  /// <summary>Draws a line.</summary>
  public void DrawLine(Pen pen, float x1, float y1, float x2, float y2) {
    ArgumentNullException.ThrowIfNull(pen);
    var a = this.DevicePoint(x1, y1);
    var b = this.DevicePoint(x2, y2);
    if (pen.CustomPattern.IsEmpty && !pen.IsShaped)
      _surface.DrawLine(pen.Ink, a.X, a.Y, b.X, b.Y, this.Stroke(pen), pen.DashStyle);
    else
      this.StrokeLines(pen, [a, b], this.Stroke(pen), closed: false);
  }

  /// <summary>Draws a line.</summary>
  public void DrawLine(Pen pen, int x1, int y1, int x2, int y2) => this.DrawLine(pen, (float)x1, y1, x2, y2);

  /// <summary>Draws a line.</summary>
  public void DrawLine(Pen pen, PointF pt1, PointF pt2) => this.DrawLine(pen, pt1.X, pt1.Y, pt2.X, pt2.Y);

  /// <summary>Draws a line.</summary>
  public void DrawLine(Pen pen, Point pt1, Point pt2) => this.DrawLine(pen, (float)pt1.X, pt1.Y, pt2.X, pt2.Y);

  /// <summary>Draws connected lines through the points.</summary>
  public void DrawLines(Pen pen, params PointF[] points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: false);
  }

  /// <summary>Draws connected lines through the points.</summary>
  public void DrawLines(Pen pen, params Point[] points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: false);
  }

  /// <summary>Strokes the closed polygon through the points.</summary>
  public void DrawPolygon(Pen pen, params PointF[] points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: true);
  }

  /// <summary>Strokes the closed polygon through the points.</summary>
  public void DrawPolygon(Pen pen, params Point[] points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: true);
  }

  /// <summary>Fills the polygon through the points by the alternate rule, as GDI+ does by default.</summary>
  public void FillPolygon(Brush brush, PointF[] points) => this.FillPolygon(brush, points, FillMode.Alternate);

  /// <summary>Fills the polygon through the points by <paramref name="fillMode"/>.</summary>
  public void FillPolygon(Brush brush, PointF[] points, FillMode fillMode) {
    ArgumentNullException.ThrowIfNull(brush);
    this.FillFigure(brush, this.DevicePoints(points), fillMode);
  }

  /// <summary>Fills the polygon through the points by the alternate rule, as GDI+ does by default.</summary>
  public void FillPolygon(Brush brush, Point[] points) => this.FillPolygon(brush, points, FillMode.Alternate);

  /// <summary>Fills the polygon through the points by <paramref name="fillMode"/>.</summary>
  public void FillPolygon(Brush brush, Point[] points, FillMode fillMode) {
    ArgumentNullException.ThrowIfNull(brush);
    this.FillFigure(brush, this.DevicePoints(points), fillMode);
  }

  // ---- ellipses, arcs, pies -----------------------------------------------------------------------

  /// <summary>Fills the ellipse inscribed in the rectangle.</summary>
  public void FillEllipse(Brush brush, RectangleF rect) {
    ArgumentNullException.ThrowIfNull(brush);
    if (_transform.IsAxisAligned && !brush.IsPattern) {
      _surface.FillEllipse(brush.Solid, this.DeviceRect(rect));
      return;
    }

    var points = this.Scratch();
    Geometry.AppendEllipse(points, rect);
    this.FillFigure(brush, this.DevicePoints(points), FillMode.Winding);
  }

  /// <summary>Fills the ellipse inscribed in the rectangle.</summary>
  public void FillEllipse(Brush brush, Rectangle rect) => this.FillEllipse(brush, (RectangleF)rect);

  /// <summary>Fills the ellipse inscribed in the rectangle.</summary>
  public void FillEllipse(Brush brush, float x, float y, float width, float height) => this.FillEllipse(brush, new RectangleF(x, y, width, height));

  /// <summary>Fills the ellipse inscribed in the rectangle.</summary>
  public void FillEllipse(Brush brush, int x, int y, int width, int height) => this.FillEllipse(brush, new RectangleF(x, y, width, height));

  /// <summary>Strokes the ellipse inscribed in the rectangle, covering <c>Width + 1</c> by <c>Height + 1</c> pixels as GDI+ does.</summary>
  public void DrawEllipse(Pen pen, RectangleF rect) {
    ArgumentNullException.ThrowIfNull(pen);
    if (_transform.IsAxisAligned && pen.DashStyle == DashStyle.Solid && !pen.IsCompound) {
      var device = this.DeviceRect(rect);
      _surface.DrawEllipse(pen.Ink, new(device.X, device.Y, device.Width + 1, device.Height + 1), this.Stroke(pen));
      return;
    }

    var points = this.Scratch();
    Geometry.AppendEllipse(points, rect);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: true);
  }

  /// <summary>Strokes the ellipse inscribed in the rectangle.</summary>
  public void DrawEllipse(Pen pen, Rectangle rect) => this.DrawEllipse(pen, (RectangleF)rect);

  /// <summary>Strokes the ellipse inscribed in the rectangle.</summary>
  public void DrawEllipse(Pen pen, float x, float y, float width, float height) => this.DrawEllipse(pen, new RectangleF(x, y, width, height));

  /// <summary>Strokes the ellipse inscribed in the rectangle.</summary>
  public void DrawEllipse(Pen pen, int x, int y, int width, int height) => this.DrawEllipse(pen, new RectangleF(x, y, width, height));

  /// <summary>Strokes an arc of the ellipse inscribed in the rectangle, from <paramref name="startAngle"/> through <paramref name="sweepAngle"/> degrees clockwise.</summary>
  public void DrawArc(Pen pen, RectangleF rect, float startAngle, float sweepAngle) {
    ArgumentNullException.ThrowIfNull(pen);
    var points = this.Scratch();
    Geometry.AppendArc(points, rect, startAngle, sweepAngle);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: false);
  }

  /// <summary>Strokes an arc.</summary>
  public void DrawArc(Pen pen, Rectangle rect, float startAngle, float sweepAngle) => this.DrawArc(pen, (RectangleF)rect, startAngle, sweepAngle);

  /// <summary>Strokes an arc.</summary>
  public void DrawArc(Pen pen, float x, float y, float width, float height, float startAngle, float sweepAngle) => this.DrawArc(pen, new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Strokes an arc.</summary>
  public void DrawArc(Pen pen, int x, int y, int width, int height, int startAngle, int sweepAngle) => this.DrawArc(pen, new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Strokes a rectangle with rounded corners; <paramref name="radius"/> is each corner's ellipse radius.</summary>
  public void DrawRoundedRectangle(Pen pen, RectangleF rect, SizeF radius) {
    ArgumentNullException.ThrowIfNull(pen);
    var points = this.Scratch();
    Geometry.AppendRoundedRectangle(points, new(rect.X, rect.Y, rect.Width + 1, rect.Height + 1), radius);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: true);
  }

  /// <summary>Strokes a rectangle with rounded corners.</summary>
  public void DrawRoundedRectangle(Pen pen, Rectangle rect, Size radius) => this.DrawRoundedRectangle(pen, (RectangleF)rect, (SizeF)radius);

  /// <summary>Fills a rectangle with rounded corners.</summary>
  public void FillRoundedRectangle(Brush brush, RectangleF rect, SizeF radius) {
    ArgumentNullException.ThrowIfNull(brush);
    var points = this.Scratch();
    Geometry.AppendRoundedRectangle(points, rect, radius);
    this.FillFigure(brush, this.DevicePoints(points), FillMode.Winding);
  }

  /// <summary>Fills a rectangle with rounded corners.</summary>
  public void FillRoundedRectangle(Brush brush, Rectangle rect, Size radius) => this.FillRoundedRectangle(brush, (RectangleF)rect, (SizeF)radius);

  /// <summary>Strokes a pie slice: the arc and the two radii.</summary>
  public void DrawPie(Pen pen, RectangleF rect, float startAngle, float sweepAngle) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(this.Pie(rect, startAngle, sweepAngle)), this.Stroke(pen), closed: true);
  }

  /// <summary>Strokes a pie slice.</summary>
  public void DrawPie(Pen pen, Rectangle rect, float startAngle, float sweepAngle) => this.DrawPie(pen, (RectangleF)rect, startAngle, sweepAngle);

  /// <summary>Strokes a pie slice.</summary>
  public void DrawPie(Pen pen, float x, float y, float width, float height, float startAngle, float sweepAngle) => this.DrawPie(pen, new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Strokes a pie slice.</summary>
  public void DrawPie(Pen pen, int x, int y, int width, int height, int startAngle, int sweepAngle) => this.DrawPie(pen, new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Fills a pie slice.</summary>
  public void FillPie(Brush brush, RectangleF rect, float startAngle, float sweepAngle) {
    ArgumentNullException.ThrowIfNull(brush);
    this.FillFigure(brush, this.DevicePoints(this.Pie(rect, startAngle, sweepAngle)), FillMode.Winding);
  }

  /// <summary>Fills a pie slice.</summary>
  public void FillPie(Brush brush, Rectangle rect, float startAngle, float sweepAngle) => this.FillPie(brush, (RectangleF)rect, startAngle, sweepAngle);

  /// <summary>Fills a pie slice.</summary>
  public void FillPie(Brush brush, float x, float y, float width, float height, float startAngle, float sweepAngle) => this.FillPie(brush, new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Fills a pie slice.</summary>
  public void FillPie(Brush brush, int x, int y, int width, int height, int startAngle, int sweepAngle) => this.FillPie(brush, new RectangleF(x, y, width, height), startAngle, sweepAngle);

  private List<PointF> Pie(RectangleF rect, float startAngle, float sweepAngle) {
    var points = this.Scratch();
    points.Add(new(rect.X + (rect.Width / 2), rect.Y + (rect.Height / 2)));
    Geometry.AppendArc(points, rect, startAngle, sweepAngle);
    return points;
  }

  // ---- curves and paths ---------------------------------------------------------------------------

  /// <summary>Draws a cubic Bezier curve.</summary>
  public void DrawBezier(Pen pen, PointF pt1, PointF pt2, PointF pt3, PointF pt4) {
    ArgumentNullException.ThrowIfNull(pen);
    if (!pen.CustomPattern.IsEmpty || pen.IsShaped) {
      var flat = this.Scratch();
      flat.Add(pt1);
      Geometry.AppendBezier(flat, pt1, pt2, pt3, pt4);
      this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: false);
      return;
    }
    _surface.DrawBezier(pen.Ink, this.DevicePoint(pt1.X, pt1.Y), this.DevicePoint(pt2.X, pt2.Y), this.DevicePoint(pt3.X, pt3.Y),
      this.DevicePoint(pt4.X, pt4.Y), this.Stroke(pen), pen.DashStyle);
  }

  /// <summary>Draws a cubic Bezier curve.</summary>
  public void DrawBezier(Pen pen, Point pt1, Point pt2, Point pt3, Point pt4) => this.DrawBezier(pen, (PointF)pt1, pt2, pt3, pt4);

  /// <summary>Draws a cubic Bezier curve.</summary>
  public void DrawBezier(Pen pen, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
    => this.DrawBezier(pen, new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3), new PointF(x4, y4));

  /// <summary>Draws connected Bezier curves: a start point, then three points per curve.</summary>
  public void DrawBeziers(Pen pen, params PointF[] points) {
    ArgumentNullException.ThrowIfNull(pen);
    ArgumentNullException.ThrowIfNull(points);
    var flat = this.Scratch();
    if (points.Length > 0)
      flat.Add(points[0]);
    for (var i = 1; i + 2 < points.Length; i += 3)
      Geometry.AppendBezier(flat, points[i - 1], points[i], points[i + 1], points[i + 2]);
    this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: false);
  }

  /// <summary>Draws connected Bezier curves: a start point, then three points per curve.</summary>
  public void DrawBeziers(Pen pen, params Point[] points) => this.DrawBeziers(pen, Floats(points));

  /// <summary>Draws a cardinal spline through the points.</summary>
  public void DrawCurve(Pen pen, PointF[] points, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(pen);
    var flat = this.Scratch();
    Geometry.AppendCardinal(flat, points, tension, closed: false);
    this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: false);
  }

  /// <summary>Draws a cardinal spline through the points.</summary>
  public void DrawCurve(Pen pen, Point[] points, float tension = 0.5f) => this.DrawCurve(pen, Floats(points), tension);

  /// <summary>Draws a closed cardinal spline through the points.</summary>
  public void DrawClosedCurve(Pen pen, PointF[] points) {
    ArgumentNullException.ThrowIfNull(pen);
    var flat = this.Scratch();
    Geometry.AppendCardinal(flat, points, 0.5f, closed: true);
    this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: true);
  }

  /// <summary>Draws a closed cardinal spline through the points.</summary>
  public void DrawClosedCurve(Pen pen, Point[] points) => this.DrawClosedCurve(pen, Floats(points));

  /// <summary>Fills a closed cardinal spline through the points.</summary>
  public void FillClosedCurve(Brush brush, PointF[] points, FillMode fillmode = FillMode.Alternate, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(brush);
    var flat = this.Scratch();
    Geometry.AppendCardinal(flat, points, tension, closed: true);
    this.FillFigure(brush, this.DevicePoints(flat), fillmode);
  }

  /// <summary>Fills a closed cardinal spline through the points.</summary>
  public void FillClosedCurve(Brush brush, Point[] points, FillMode fillmode = FillMode.Alternate, float tension = 0.5f) => this.FillClosedCurve(brush, Floats(points), fillmode, tension);

  /// <summary>Strokes every figure of the path: a closed figure as a polygon, an open one as a polyline.</summary>
  public void DrawPath(Pen pen, GraphicsPath path) {
    ArgumentNullException.ThrowIfNull(pen);
    ArgumentNullException.ThrowIfNull(path);
    var width = this.Stroke(pen);
    var flat = path.Flat(_transform.LineScale);
    for (var f = 0; f < flat.FigureCount; ++f) {
      var (start, count, closed) = flat.Figure(f);
      this.StrokeLines(pen, this.DevicePoints(flat.Points.Slice(start, count)), width, closed);
    }
  }

  /// <summary>Fills every figure of the path as one shape, by the path's <see cref="GraphicsPath.FillMode"/>.</summary>
  public void FillPath(Brush brush, GraphicsPath path) {
    ArgumentNullException.ThrowIfNull(brush);
    ArgumentNullException.ThrowIfNull(path);
    var flat = path.Flat(_transform.LineScale);
    var all = this.DevicePoints(flat.Points);
    Span<int> lengths = flat.FigureCount <= 32 ? stackalloc int[flat.FigureCount] : new int[flat.FigureCount];
    for (var f = 0; f < flat.FigureCount; ++f)
      lengths[f] = flat.Figure(f).Count;
    if (brush.IsPattern)
      brush.FillPattern(this, all, lengths, path.FillMode);
    else
      _surface.FillPath(brush.Solid, all, lengths, path.FillMode);
  }

  /// <summary>Fills each rectangle of the region.</summary>
  public void FillRegion(Brush brush, Region region) {
    ArgumentNullException.ThrowIfNull(region);
    foreach (var part in region.Parts)
      this.FillRectangle(brush, part);
  }

  // ---- text ---------------------------------------------------------------------------------------

  /// <summary>Draws text inside <paramref name="layoutRectangle"/>, wrapped at its width and aligned as <paramref name="format"/> says.</summary>
  public void DrawString(string? s, Font font, Brush brush, RectangleF layoutRectangle, StringFormat? format = null) {
    ArgumentNullException.ThrowIfNull(brush);
    if (string.IsNullOrEmpty(s))
      return;

    var text = Prefix(s, format?.HotkeyPrefix ?? HotkeyPrefix.None);
    if (HasTabStops(text, format)) {
      this.Tabbed(text, font, format!, layoutRectangle, brush);
      return;
    }

    if (layoutRectangle.Width <= 0 && layoutRectangle.Height <= 0) {
      this.DrawString(text, font, brush, layoutRectangle.Location, format);
      return;
    }

    var wraps = format is null || (format.FormatFlags & StringFormatFlags.NoWrap) == 0;
    if (!_transform.KeepsLetterShapes) {
      var world = Device(layoutRectangle);
      if (layoutRectangle.Width <= 0)
        world.Width = short.MaxValue;
      if (layoutRectangle.Height <= 0)
        world.Height = short.MaxValue;
      this.DrawBlock(text, font, brush.Solid, world, Horizontal(format), (int)(format?.LineAlignment ?? StringAlignment.Near),
        wraps, Trimming(format?.Trimming ?? StringTrimming.None), _transform.ToMatrix());
      return;
    }

    var scaled = this.Scaled(font);
    var device = this.DeviceRect(layoutRectangle);
    if (layoutRectangle.Width <= 0)
      device.Width = short.MaxValue;
    if (layoutRectangle.Height <= 0)
      device.Height = short.MaxValue;
    var wrap = format is null || (format.FormatFlags & StringFormatFlags.NoWrap) == 0;
    this.DrawBlock(text, scaled, brush.Solid, device, Horizontal(format), (int)(format?.LineAlignment ?? StringAlignment.Near),
      wrap, Trimming(format?.Trimming ?? StringTrimming.None));
  }

  /// <summary>Draws text at <paramref name="point"/>: its top left, or, as <paramref name="format"/> aligns it, its centre or far edge.</summary>
  public void DrawString(string? s, Font font, Brush brush, PointF point, StringFormat? format = null) {
    ArgumentNullException.ThrowIfNull(brush);
    if (string.IsNullOrEmpty(s))
      return;

    var text = Prefix(s, format?.HotkeyPrefix ?? HotkeyPrefix.None);
    if (HasTabStops(text, format)) {
      this.Tabbed(text, font, format!, new(point.X, point.Y, 0, 0), brush);
      return;
    }

    var h = Horizontal(format);
    var v = (int)(format?.LineAlignment ?? StringAlignment.Near);
    if (!_transform.KeepsLetterShapes) {
      var unscaled = this.Measure(text, font, int.MaxValue);
      var at = new Point(Round(point.X), Round(point.Y));
      var world = new Rectangle(at.X - (h * unscaled.Width / 2), at.Y - (v * unscaled.Height / 2), unscaled.Width, unscaled.Height);
      this.DrawBlock(text, font, brush.Solid, world, h, v, wrap: false, TextTrimming.None, _transform.ToMatrix());
      return;
    }

    var scaled = this.Scaled(font);
    var size = this.Measure(text, scaled, int.MaxValue);
    var origin = this.DevicePoint(point.X, point.Y);
    var box = new Rectangle(origin.X - (h * size.Width / 2), origin.Y - (v * size.Height / 2), size.Width, size.Height);
    this.DrawBlock(text, scaled, brush.Solid, box, h, v, wrap: false, TextTrimming.None);
  }

  /// <summary>Draws text with its top left at (<paramref name="x"/>, <paramref name="y"/>).</summary>
  public void DrawString(string? s, Font font, Brush brush, float x, float y, StringFormat? format = null) => this.DrawString(s, font, brush, new PointF(x, y), format);

  private static bool HasTabStops(string text, StringFormat? format) => format is not null && !format.TabStops.IsEmpty && text.Contains('\t', StringComparison.Ordinal);

  /// <summary>
  /// Draws text with tabs to the stops of <paramref name="format"/>, or only measures it without a
  /// <paramref name="brush"/>: a line per hard break, each piece between two tabs by itself.
  /// </summary>
  private SizeF Tabbed(string text, Font font, StringFormat format, RectangleF box, Brush? brush) {
    var lines = text.ReplaceLineEndings("\n").Split('\n');
    var height = this.Measure("Ag", font, int.MaxValue).Height;
    var (h, v) = (Horizontal(format), (int)format.LineAlignment);
    var widest = 0.0;
    for (var i = 0; i < lines.Length; ++i) {
      var pieces = lines[i].Split('\t');
      var width = 0.0;
      for (var k = 0; k < pieces.Length; ++k)
        width = (k == 0 ? 0 : format.NextTab(width)) + this.Width(pieces[k], font);
      widest = Math.Max(widest, width);
      if (brush is null)
        continue;

      var left = box.X + (h * (box.Width - width) / 2);
      var top = box.Y + (v * (box.Height - (lines.Length * height)) / 2) + (i * height);
      width = 0;
      for (var k = 0; k < pieces.Length; ++k) {
        if (k > 0)
          width = format.NextTab(width);
        this.DrawString(pieces[k], font, brush, new PointF((float)(left + width), top));
        width += this.Width(pieces[k], font);
      }
    }

    return new((float)widest, lines.Length * height);
  }

  private int Width(string text, Font font) => text.Length == 0 ? 0 : this.Measure(text, font, int.MaxValue).Width;

  /// <summary>The size the text takes on one line per hard break.</summary>
  public SizeF MeasureString(string? text, Font font) => this.MeasureString(text, font, 0, null);

  /// <summary>The size the text takes when wrapped at <paramref name="width"/> pixels (0 for no wrapping).</summary>
  public SizeF MeasureString(string? text, Font font, int width) => this.MeasureString(text, font, width, null);

  /// <summary>The size the text takes when wrapped at <paramref name="width"/> pixels (0 for no wrapping).</summary>
  public SizeF MeasureString(string? text, Font font, int width, StringFormat? format) {
    if (string.IsNullOrEmpty(text))
      return SizeF.Empty;

    if (HasTabStops(text, format))
      return this.Tabbed(Prefix(text, format!.HotkeyPrefix), font, format, default, null);

    var wrap = width > 0 && (format is null || (format.FormatFlags & StringFormatFlags.NoWrap) == 0);
    return this.Measure(Prefix(text, format?.HotkeyPrefix ?? HotkeyPrefix.None), font, wrap ? width : int.MaxValue);
  }

  /// <summary>The size the text takes when wrapped at the layout's width.</summary>
  public SizeF MeasureString(string? text, Font font, SizeF layoutArea) => this.MeasureString(text, font, (int)layoutArea.Width, null);

  /// <summary>The size the text takes when wrapped at the layout's width.</summary>
  public SizeF MeasureString(string? text, Font font, SizeF layoutArea, StringFormat? stringFormat) => this.MeasureString(text, font, (int)layoutArea.Width, stringFormat);

  /// <summary>The size the text takes on one line per hard break.</summary>
  public SizeF MeasureString(string? text, Font font, PointF origin, StringFormat? stringFormat) => this.MeasureString(text, font, 0, stringFormat);

  /// <summary>
  /// Where each of <paramref name="stringFormat"/>'s measurable ranges of <paramref name="text"/> lands when it is
  /// drawn in <paramref name="layoutRect"/>, in world coordinates: the text is laid out as
  /// <see cref="DrawString(string, Font, Brush, RectangleF, StringFormat)"/> lays it out, and a range runs from the
  /// width of the line up to its first character to the width up to its last.
  /// </summary>
  /// <remarks>A range over several lines gives the box around its parts.</remarks>
  /// <exception cref="ArgumentException">A range reaches outside the text.</exception>
  public Region[] MeasureCharacterRanges(string? text, Font font, RectangleF layoutRect, StringFormat? stringFormat) {
    var ranges = stringFormat is null ? [] : stringFormat.Ranges;
    var regions = new Region[ranges.Length];
    text ??= "";
    foreach (var range in ranges)
      if (range.First < 0 || range.Length < 0 || range.First + range.Length > text.Length)
        throw new ArgumentException("A character range reaches outside the text.", nameof(stringFormat));

    // The drawn text, without its hotkey ampersands, and where each character of the original went.
    var prefix = stringFormat?.HotkeyPrefix ?? HotkeyPrefix.None;
    var drawn = Prefix(text, prefix);
    var at = new int[text.Length + 1];
    var j = 0;
    for (var i = 0; i < text.Length; ++i) {
      at[i] = j;
      if (ReferenceEquals(drawn, text))
        ++j;
      else if (text[i] == '&' && i + 1 < text.Length) {
        at[++i] = j++;
      } else if (text[i] != '&')
        ++j;
    }

    at[text.Length] = j;

    var wraps = (stringFormat is null || (stringFormat.FormatFlags & StringFormatFlags.NoWrap) == 0) && layoutRect.Width > 0;
    var segments = this.Segments(drawn, font, wraps ? (int)layoutRect.Width : int.MaxValue);
    var height = _surface.MeasureText("Ag", font).Height;
    var h = (int)(stringFormat?.Alignment ?? StringAlignment.Near);
    var v = (int)(stringFormat?.LineAlignment ?? StringAlignment.Near);
    var total = segments.Count * height;
    var top = layoutRect.Y + (layoutRect.Height > 0 ? v * (layoutRect.Height - total) / 2 : 0);

    for (var r = 0; r < ranges.Length; ++r) {
      int first = at[ranges[r].First], last = at[ranges[r].First + ranges[r].Length];
      RectangleF? box = null;
      for (var i = 0; i < segments.Count; ++i) {
        var (start, length) = segments[i];
        int from = Math.Max(first, start), to = Math.Min(last, start + length);
        if (to <= from)
          continue;

        var line = drawn.AsSpan(start, length);
        var width = _surface.MeasureText(line.ToString(), font).Width;
        var left = layoutRect.X + (layoutRect.Width > 0 ? h * (layoutRect.Width - width) / 2f : 0);
        var x0 = from == start ? 0 : _surface.MeasureText(line[..(from - start)].ToString(), font).Width;
        var x1 = _surface.MeasureText(line[..(to - start)].ToString(), font).Width;
        var part = new RectangleF(left + x0, top + (i * height), x1 - x0, height);
        box = box is { } so ? RectangleF.Union(so, part) : part;
      }

      regions[r] = new(box ?? RectangleF.Empty);
    }

    return regions;
  }

  /// <summary>
  /// The lines <see cref="Lines"/> breaks the text into, as start and length in it: one per hard break (<c>\r\n</c>,
  /// <c>\n</c> or <c>\r</c>), each broken between words where it is wider than <paramref name="width"/>.
  /// </summary>
  private List<(int Start, int Length)> Segments(string text, Font font, int width) {
    var segments = new List<(int Start, int Length)>();
    var start = 0;
    while (true) {
      var end = text.AsSpan(start).IndexOfAny('\r', '\n');
      end = end < 0 ? text.Length : start + end;
      this.Wrap(text, start, end, font, width, segments);
      if (end == text.Length)
        return segments;

      start = end + (text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2 : 1);
    }
  }

  private void Wrap(string text, int start, int end, Font font, int width, List<(int Start, int Length)> segments) {
    if (width == int.MaxValue || _surface.MeasureText(text[start..end], font).Width <= width) {
      segments.Add((start, end - start));
      return;
    }

    int lineStart = start, lineEnd = start, word = start;
    while (word <= end) {
      var space = text.AsSpan(word, end - word).IndexOf(' ');
      var wordEnd = space < 0 ? end : word + space;
      if (lineEnd == lineStart)
        (lineStart, lineEnd) = (word, wordEnd);
      else if (_surface.MeasureText(text[lineStart..wordEnd], font).Width > width) {
        segments.Add((lineStart, lineEnd - lineStart));
        (lineStart, lineEnd) = (word, wordEnd);
      } else
        lineEnd = wordEnd;
      word = wordEnd + 1;
    }

    segments.Add((lineStart, lineEnd - lineStart));
  }

  /// <summary>
  /// Draws <paramref name="text"/> in <paramref name="box"/> (device pixels): one call when it fits on one line,
  /// otherwise a call per line, wrapped between words at the box's width when <paramref name="wrap"/> is set.
  /// <paramref name="h"/> and <paramref name="v"/> are 0 near, 1 centre, 2 far.
  /// </summary>
  /// <remarks>With a <paramref name="transform"/> the box is in world coordinates and the surface maps each line through it.</remarks>
  internal void DrawBlock(string text, Font font, Color color, Rectangle box, int h, int v, bool wrap, TextTrimming trimming, System.Numerics.Matrix3x2? transform = null) {
    if (!text.Contains('\n', StringComparison.Ordinal) && (!wrap || _surface.MeasureText(text, font).Width <= box.Width)) {
      this.Line(text, font, color, box, Alignment(h, v), trimming, transform);
      return;
    }

    var lines = this.Lines(text, font, wrap ? box.Width : int.MaxValue);
    var height = _surface.MeasureText("Ag", font).Height;
    var total = lines.Count * height;
    var top = box.Y + (v * (box.Height - total) / 2);
    for (var i = 0; i < lines.Count; ++i)
      this.Line(lines[i], font, color, new(box.X, top + (i * height), box.Width, height), Alignment(h, 0), trimming, transform);
  }

  private void Line(string text, Font font, Color color, Rectangle box, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2? transform) {
    if (transform is { } m)
      _surface.DrawText(text, font, color, box, alignment, trimming, m);
    else
      _surface.DrawText(text, font, color, box, alignment, trimming);
  }

  internal Size Measure(string text, Font font, int width) {
    if (!text.Contains('\n', StringComparison.Ordinal)) {
      var single = _surface.MeasureText(text, font);
      if (single.Width <= width)
        return single;
    }

    var lines = this.Lines(text, font, width);
    var widest = 0;
    foreach (var line in lines)
      widest = Math.Max(widest, _surface.MeasureText(line, font).Width);
    return new(widest, lines.Count * _surface.MeasureText("Ag", font).Height);
  }

  /// <summary>The lines of the text: one per hard break, each broken between words where it is wider than <paramref name="width"/>.</summary>
  private List<string> Lines(string text, Font font, int width) {
    var lines = new List<string>();
    foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n')) {
      if (width == int.MaxValue || _surface.MeasureText(paragraph, font).Width <= width) {
        lines.Add(paragraph);
        continue;
      }

      var line = "";
      foreach (var word in paragraph.Split(' ')) {
        var candidate = line.Length == 0 ? word : line + " " + word;
        if (line.Length > 0 && _surface.MeasureText(candidate, font).Width > width) {
          lines.Add(line);
          line = word;
        } else
          line = candidate;
      }

      lines.Add(line);
    }

    return lines;
  }

  internal static ContentAlignment Alignment(int h, int v) => (ContentAlignment)((3 * Math.Clamp(v, 0, 2)) + Math.Clamp(h, 0, 2));

  /// <summary>0 left, 1 centre, 2 right: <see cref="StringFormatFlags.DirectionRightToLeft"/> starts the text at the right, so near and far swap.</summary>
  private static int Horizontal(StringFormat? format) {
    var alignment = (int)(format?.Alignment ?? StringAlignment.Near);
    return format is not null && (format.FormatFlags & StringFormatFlags.DirectionRightToLeft) != 0 ? 2 - alignment : alignment;
  }

  private static TextTrimming Trimming(StringTrimming trimming) => trimming is StringTrimming.EllipsisCharacter or StringTrimming.EllipsisWord or StringTrimming.EllipsisPath
    ? TextTrimming.Ellipsis : TextTrimming.None;

  /// <summary>The text without its hotkey ampersands where <paramref name="prefix"/> hides or shows them; <c>&amp;&amp;</c> stays one ampersand.</summary>
  internal static string Prefix(string text, HotkeyPrefix prefix) {
    if (prefix == HotkeyPrefix.None || !text.Contains('&', StringComparison.Ordinal))
      return text;

    var result = new System.Text.StringBuilder(text.Length);
    for (var i = 0; i < text.Length; ++i) {
      if (text[i] == '&' && i + 1 < text.Length) {
        ++i;
        result.Append(text[i]);
        continue;
      }

      if (text[i] != '&')
        result.Append(text[i]);
    }

    return result.ToString();
  }

  internal Font Scaled(Font font) {
    var scale = MathF.Sqrt(MathF.Abs(_transform.Determinant));
    return MathF.Abs(scale - 1) < 0.001f ? font : new(font.Family, font.SizeInPoints * scale, font.Style);
  }

  // ---- images -------------------------------------------------------------------------------------

  /// <summary>
  /// What the surface can paint of an image: the frame <c>SelectActiveFrame</c> chose or the one an <see cref="AnimatedImage"/> shows now, as the running
  /// backend's bitmap (kept by the image). Every picture a converted project reads from its resources is one.
  /// </summary>
  internal static IImage Frame(IImage image)
    => image is AnimatedImage animated && FontCompat.Backend() is { } backend
      ? animated.FrameImage(backend, animated.HeldFrame < 0 && ImageFile.Of(image) is { Selected: >= 0 and var selected } ? selected : animated.FrameIndex)
      : image;

  /// <summary>Draws the image scaled into the rectangle.</summary>
  /// <remarks>Under a rotation or shear the surface draws it through the world transform.</remarks>
  public void DrawImage(IImage image, RectangleF rect) {
    ArgumentNullException.ThrowIfNull(image);
    image = Frame(image);
    var scaling = this.InterpolationMode == InterpolationMode.NearestNeighbor ? ImageScaling.Crisp : ImageScaling.Smooth;
    if (_transform.IsAxisAligned) {
      _surface.DrawImage(image, this.DeviceRect(rect), scaling);
      return;
    }

    var box = new Rectangle(0, 0, Math.Max(1, Round(rect.Width)), Math.Max(1, Round(rect.Height)));
    var place = System.Numerics.Matrix3x2.CreateScale(rect.Width / box.Width, rect.Height / box.Height)
      * System.Numerics.Matrix3x2.CreateTranslation(rect.X, rect.Y) * _transform.ToMatrix();
    _surface.DrawImage(image, box, scaling, place);
  }

  /// <summary>Draws the image scaled into the rectangle.</summary>
  public void DrawImage(IImage image, Rectangle rect) => this.DrawImage(image, (RectangleF)rect);

  /// <summary>Draws the image scaled into the rectangle.</summary>
  public void DrawImage(IImage image, float x, float y, float width, float height) => this.DrawImage(image, new RectangleF(x, y, width, height));

  /// <summary>Draws the image scaled into the rectangle.</summary>
  public void DrawImage(IImage image, int x, int y, int width, int height) => this.DrawImage(image, new RectangleF(x, y, width, height));

  /// <summary>Draws the image at its own size with its top left at the point.</summary>
  public void DrawImage(IImage image, float x, float y) {
    ArgumentNullException.ThrowIfNull(image);
    this.DrawImage(image, new RectangleF(x, y, image.Width, image.Height));
  }

  /// <summary>Draws the image at its own size with its top left at the point.</summary>
  public void DrawImage(IImage image, int x, int y) => this.DrawImage(image, (float)x, y);

  /// <summary>Draws the image at its own size with its top left at the point.</summary>
  public void DrawImage(IImage image, PointF point) => this.DrawImage(image, point.X, point.Y);

  /// <summary>Draws the image at its own size with its top left at the point.</summary>
  public void DrawImage(IImage image, Point point) => this.DrawImage(image, (float)point.X, point.Y);

  /// <summary>
  /// Draws the part <paramref name="srcRect"/> of the image (in its pixels) scaled into <paramref name="destRect"/>:
  /// the whole image is scaled to match and clipped to the destination.
  /// </summary>
  public void DrawImage(IImage image, RectangleF destRect, RectangleF srcRect, GraphicsUnit srcUnit) {
    ArgumentNullException.ThrowIfNull(image);
    if (srcRect.Width <= 0 || srcRect.Height <= 0)
      return;

    var sx = destRect.Width / srcRect.Width;
    var sy = destRect.Height / srcRect.Height;
    var whole = new RectangleF(destRect.X - (srcRect.X * sx), destRect.Y - (srcRect.Y * sy), image.Width * sx, image.Height * sy);
    _surface.PushClip(this.DeviceRect(destRect));
    this.DrawImage(image, whole);
    _surface.PopClip();
  }

  /// <summary>Draws part of the image scaled into the destination.</summary>
  public void DrawImage(IImage image, Rectangle destRect, Rectangle srcRect, GraphicsUnit srcUnit) => this.DrawImage(image, (RectangleF)destRect, (RectangleF)srcRect, srcUnit);

  /// <summary>Draws part of the image scaled into the destination.</summary>
  public void DrawImage(IImage image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight, GraphicsUnit srcUnit)
    => this.DrawImage(image, destRect, new RectangleF(srcX, srcY, srcWidth, srcHeight), srcUnit);

  /// <summary>Draws part of the image scaled into the destination.</summary>
  public void DrawImage(IImage image, Rectangle destRect, float srcX, float srcY, float srcWidth, float srcHeight, GraphicsUnit srcUnit)
    => this.DrawImage(image, destRect, new RectangleF(srcX, srcY, srcWidth, srcHeight), srcUnit);

  /// <summary>
  /// Draws part of the image scaled into the destination, recoloured by <paramref name="imageAttr"/>'s
  /// <see cref="ColorAdjustType.Bitmap"/> (else default) settings; without attributes it is drawn as it is.
  /// </summary>
  public void DrawImage(IImage image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight, GraphicsUnit srcUnit, ImageAttributes? imageAttr) {
    ArgumentNullException.ThrowIfNull(image);
    this.DrawImage(imageAttr?.Apply(image) ?? image, destRect, new RectangleF(srcX, srcY, srcWidth, srcHeight), srcUnit);
  }

  /// <summary>
  /// Draws part of the image scaled into the destination, recoloured by <paramref name="imageAttrs"/>'s
  /// <see cref="ColorAdjustType.Bitmap"/> (else default) settings; without attributes it is drawn as it is.
  /// </summary>
  public void DrawImage(IImage image, Rectangle destRect, float srcX, float srcY, float srcWidth, float srcHeight, GraphicsUnit srcUnit, ImageAttributes? imageAttrs) {
    ArgumentNullException.ThrowIfNull(image);
    this.DrawImage(imageAttrs?.Apply(image) ?? image, destRect, new RectangleF(srcX, srcY, srcWidth, srcHeight), srcUnit);
  }

  /// <summary>Draws the image at its own size with its top left at the point.</summary>
  public void DrawImageUnscaled(IImage image, Point point) => this.DrawImage(image, point);

  /// <summary>Draws the image at its own size with its top left at the point.</summary>
  public void DrawImageUnscaled(IImage image, int x, int y) => this.DrawImage(image, x, y);

  /// <summary>Draws the image at its own size with its top left at the rectangle's.</summary>
  public void DrawImageUnscaled(IImage image, Rectangle rect) => this.DrawImage(image, rect.Location);

  /// <summary>Draws the image at its own size at the rectangle's top left, clipped to the rectangle.</summary>
  public void DrawImageUnscaledAndClipped(IImage image, Rectangle rect) {
    ArgumentNullException.ThrowIfNull(image);
    _surface.PushClip(this.DeviceRect(rect));
    this.DrawImage(image, rect.Location);
    _surface.PopClip();
  }

  /// <summary>Draws the icon scaled into the rectangle.</summary>
  public void DrawIcon(IImage icon, Rectangle targetRect) => this.DrawImage(icon, targetRect);

  /// <summary>Draws the icon at its own size with its top left at the point.</summary>
  public void DrawIcon(IImage icon, int x, int y) => this.DrawImage(icon, x, y);

  /// <summary>Draws the icon at its own size at the rectangle's top left, clipped to the rectangle.</summary>
  public void DrawIconUnstretched(IImage icon, Rectangle targetRect) => this.DrawImageUnscaledAndClipped(icon, targetRect);

  // ---- for ControlPaint and TextRenderer, without a pen or brush ---------------------------------

  internal void Line(Color color, float x1, float y1, float x2, float y2, DashStyle dash = DashStyle.Solid) {
    var a = this.DevicePoint(x1, y1);
    var b = this.DevicePoint(x2, y2);
    _surface.DrawLine(color, a.X, a.Y, b.X, b.Y, Math.Max(1, Round(_transform.LineScale)), dash);
  }

  internal void Fill(Color color, RectangleF rect) {
    if (_transform.IsAxisAligned)
      _surface.FillRectangle(color, this.DeviceRect(rect));
    else
      this.FillFigure(color, this.Corners(rect), FillMode.Winding);
  }

  // ---- device space -------------------------------------------------------------------------------

  private static int Round(float value) => (int)MathF.Floor(value + 0.5f);

  private static Rectangle Device(RectangleF box) => Rectangle.FromLTRB(Round(box.Left), Round(box.Top), Round(box.Right), Round(box.Bottom));

  internal Rectangle DeviceRect(RectangleF rect) => Device(_transform.IsIdentity ? rect : _transform.Bounds(rect));

  internal Point DevicePoint(float x, float y) {
    var p = _transform.Apply(x, y);
    return new(Round(p.X), Round(p.Y));
  }

  private int Stroke(Pen pen) => Math.Max(1, Round(pen.StrokeWidth * _transform.LineScale));

  /// <summary>
  /// Strokes the device points as connected lines (closed back to the first): through the surface in the pen's
  /// style, or, for a custom pattern, cut here into solid dashes whose phase runs on across the corners.
  /// </summary>
  private void StrokeLines(Pen pen, ReadOnlySpan<Point> points, int width, bool closed) {
    if (pen.IsCompound || (!closed && pen.IsShaped))
      this.StrokeShaped(pen, points, width, closed);
    else
      this.StrokePlain(pen, points, width, closed);
  }

  private void StrokePlain(Pen pen, ReadOnlySpan<Point> points, int width, bool closed) {
    var pattern = pen.CustomPattern;
    if (pattern.IsEmpty) {
      if (closed)
        _surface.DrawPolygon(pen.Ink, points, width, pen.DashStyle);
      else
        _surface.DrawPolyline(pen.Ink, points, width, pen.DashStyle);
      return;
    }
    if (points.Length < 2)
      return;

    // GDI+ measures the pattern in widths of at least one pixel and starts it DashOffset widths in.
    var unit = Math.Max(1f, width);
    var total = 0f;
    foreach (var length in pattern)
      total += length;
    var index = 0;
    var into = ((pen.DashOffset % total) + total) % total;
    while (into >= pattern[index]) {
      into -= pattern[index];
      index = (index + 1) % pattern.Length;
    }
    var left = (double)(pattern[index] - into) * unit;

    var segments = closed ? points.Length : points.Length - 1;
    for (var i = 0; i < segments; ++i) {
      var a = points[i];
      var b = points[(i + 1) % points.Length];
      double dx = b.X - a.X, dy = b.Y - a.Y;
      var length = Math.Sqrt((dx * dx) + (dy * dy));
      if (length <= 0)
        continue;

      dx /= length;
      dy /= length;
      for (var position = 0.0; position < length;) {
        var step = Math.Min(left, length - position);
        if ((index & 1) == 0)
          _surface.DrawLine(pen.Ink, (int)Math.Round(a.X + (dx * position)), (int)Math.Round(a.Y + (dy * position)),
            (int)Math.Round(a.X + (dx * (position + step))), (int)Math.Round(a.Y + (dy * (position + step))), width);
        position += step;
        left -= step;
        if (left > 1e-9)
          continue;

        index = (index + 1) % pattern.Length;
        left = (double)pattern[index] * unit;
      }
    }
  }

  private Span<Point> Buffer(int count) {
    if (_buffer.Length < count)
      _buffer = new Point[Math.Max(count, _buffer.Length * 2)];
    return _buffer.AsSpan(0, count);
  }

  private ReadOnlySpan<Point> DevicePoints(ReadOnlySpan<PointF> points) {
    var device = this.Buffer(points.Length);
    for (var i = 0; i < points.Length; ++i)
      device[i] = this.DevicePoint(points[i].X, points[i].Y);
    return device;
  }

  private ReadOnlySpan<Point> DevicePoints(List<PointF> points) => this.DevicePoints(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points));

  private ReadOnlySpan<Point> DevicePoints(PointF[] points) => this.DevicePoints((ReadOnlySpan<PointF>)(points ?? throw new ArgumentNullException(nameof(points))));

  private ReadOnlySpan<Point> DevicePoints(Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    var device = this.Buffer(points.Length);
    for (var i = 0; i < points.Length; ++i)
      device[i] = this.DevicePoint(points[i].X, points[i].Y);
    return device;
  }

  private ReadOnlySpan<Point> Corners(RectangleF rect) {
    var device = this.Buffer(4);
    device[0] = this.DevicePoint(rect.Left, rect.Top);
    device[1] = this.DevicePoint(rect.Right, rect.Top);
    device[2] = this.DevicePoint(rect.Right, rect.Bottom);
    device[3] = this.DevicePoint(rect.Left, rect.Bottom);
    return device;
  }

  private void FillFigure(Brush brush, ReadOnlySpan<Point> points, FillMode mode) {
    if (!brush.IsPattern) {
      this.FillFigure(brush.Solid, points, mode);
      return;
    }

    ReadOnlySpan<int> one = [points.Length];
    brush.FillPattern(this, points, one, mode);
  }

  private void FillFigure(Color color, ReadOnlySpan<Point> points, FillMode mode) {
    if (mode == FillMode.Winding) {
      _surface.FillPolygon(color, points);
      return;
    }

    ReadOnlySpan<int> one = [points.Length];
    _surface.FillPath(color, points, one, mode);
  }

  private List<PointF> Scratch() {
    var scratch = _scratch ??= [];
    scratch.Clear();
    return scratch;
  }

  private static PointF[] Floats(Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    var floats = new PointF[points.Length];
    for (var i = 0; i < points.Length; ++i)
      floats[i] = points[i];
    return floats;
  }
}
