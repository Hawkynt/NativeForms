using System.Collections.ObjectModel;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The unit a <see cref="Ruler"/> labels its scale in.</summary>
public enum RulerUnit {
  /// <summary>Surface pixels, one label unit per pixel of the surface the ruler measures.</summary>
  Pixel,

  /// <summary>Logical pixels: surface pixels divided by the surface's own scale
  /// (<see cref="Ruler.PixelsPerInch"/> / 96), so a 192-ppi surface counts every second pixel.</summary>
  LogicalPixel,

  /// <summary>Millimetres, from <see cref="Ruler.PixelsPerInch"/>.</summary>
  Millimeter,

  /// <summary>Centimetres, from <see cref="Ruler.PixelsPerInch"/>.</summary>
  Centimeter,

  /// <summary>Inches, from <see cref="Ruler.PixelsPerInch"/>.</summary>
  Inch,

  /// <summary>Typographic points (1/72 inch), from <see cref="Ruler.PixelsPerInch"/>.</summary>
  Point,
}

/// <summary>Arguments for the guide drag events of a <see cref="Ruler"/>.</summary>
/// <param name="position">The pointer's position along the ruler, in surface coordinates.</param>
/// <param name="location">The pointer in the ruler's client coordinates; it may lie outside the ruler.</param>
/// <param name="markerIndex">The index in <see cref="Ruler.Markers"/> of the marker being dragged, or
/// <c>-1</c> when the drag pulls a new guide out of the ruler.</param>
public sealed class RulerGuideEventArgs(double position, Point location, int markerIndex) : EventArgs {
  /// <summary>The pointer's position along the ruler, in surface coordinates (the unit-independent
  /// coordinate <see cref="Ruler.Origin"/> and <see cref="Ruler.Zoom"/> map).</summary>
  public double Position { get; } = position;

  /// <summary>The pointer in the ruler's client coordinates. During a drag it may lie outside the ruler,
  /// which is how a host tells that a guide was pulled onto its surface.</summary>
  public Point Location { get; } = location;

  /// <summary>The index in <see cref="Ruler.Markers"/> of the marker being dragged, or <c>-1</c> for a new
  /// guide pulled out of the ruler.</summary>
  public int MarkerIndex { get; } = markerIndex;
}

/// <summary>The guide positions a <see cref="Ruler"/> marks, in surface coordinates; every change
/// repaints the ruler.</summary>
public sealed class RulerMarkerCollection : Collection<double> {
  private readonly Ruler _owner;

  internal RulerMarkerCollection(Ruler owner) => _owner = owner;

  /// <inheritdoc/>
  protected override void InsertItem(int index, double item) {
    base.InsertItem(index, item);
    _owner.Invalidate();
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, double item) {
    base.SetItem(index, item);
    _owner.Invalidate();
  }

  /// <inheritdoc/>
  protected override void RemoveItem(int index) {
    base.RemoveItem(index);
    _owner.Invalidate();
  }

  /// <inheritdoc/>
  protected override void ClearItems() {
    base.ClearItems();
    _owner.Invalidate();
  }
}

/// <summary>
/// A horizontal or vertical measuring ruler to place beside a scrollable, zoomable surface — a design
/// surface, an image or a page. It labels the surface's coordinates in a chosen <see cref="Units"/> at
/// the surface's <see cref="Zoom"/> and scroll <see cref="Origin"/>, picks a <see cref="MajorStep"/> so
/// that labels never overlap, marks the pointer's <see cref="Position"/> with a hairline, shades a
/// selection's extent (<see cref="HighlightStart"/>, <see cref="HighlightLength"/>), shows guide
/// <see cref="Markers"/>, and raises <see cref="GuideDragStarted"/>, <see cref="GuideDragged"/> and
/// <see cref="GuideDropped"/> when a guide is pulled out of it. Owner-drawn in the theme's header
/// colours and font; a horizontal ruler mirrors under right-to-left layout.
/// </summary>
/// <remarks>
/// The mapping is <c>ruler position = (surface coordinate − Origin) × Zoom</c>, in device pixels from
/// the ruler's leading edge. Surface coordinates are the surface's own pixels; <see cref="Units"/> only
/// changes how they are labelled.
/// </remarks>
[DesignerCategory("Data and visualization")]
public class Ruler : OwnerDrawnControl {
  private const int _DefaultThickness = 22;   // logical pixels across the ruler
  private const int _TargetSpacing = 50;      // logical pixels between labelled ticks, at least
  private const int _LabelGap = 6;            // logical pixels kept free after a label
  private const int _MajorTick = 8;
  private const int _MinorTick = 4;
  private const int _MinorSpacing = 5;        // the closest minor ticks may come, in logical pixels
  private const int _MarkerSize = 4;
  private const int _MarkerHit = 4;
  private const int _LabelCacheSize = 64;

  private static readonly string[] _SingleChars = BuildSingleChars();

  private double _zoom = 1.0;
  private double _origin;
  private double _position = double.NaN;
  private double _highlightStart;
  private double _highlightLength;
  private double _pixelsPerInch = 96.0;
  private RulerMarkerCollection? _markers;

  // The guide drag in flight: -2 = none, -1 = a new guide, otherwise the marker index.
  private int _dragMarker = -2;

  // Labels are formatted once and reused, so a repaint allocates nothing once the visible labels are cached.
  private long[]? _labelKeys;
  private string?[]? _labelTexts;
  private int _labelNext;

  // ZoomPanel paints its two rulers through this class and must look exactly as it did before (#182):
  // a fixed 16-px band without DPI scaling, a 50-px label target, a 40-px label box, no minor ticks, no
  // border and stacked vertical labels as they were. These knobs exist for that and nothing else.
  private bool _legacy;

  /// <summary>The axis the ruler measures. Defaults to <see cref="Orientation.Horizontal"/>.</summary>
  public Orientation Orientation {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  }

  /// <summary>The unit the labels count in. Defaults to <see cref="RulerUnit.Pixel"/>.</summary>
  public RulerUnit Units {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  }

  /// <summary>The scale of the measured surface: device pixels per surface pixel. Defaults to 1;
  /// values at or below zero are refused.</summary>
  public double Zoom {
    get => _zoom;
    set {
      if (!(value > 0) || double.IsInfinity(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, "The zoom must be a positive, finite number.");

      if (_zoom == value)
        return;

      _zoom = value;
      this.Invalidate();
    }
  }

  /// <summary>The surface coordinate shown at the ruler's leading edge — the surface's scroll offset.
  /// With <c>Origin = 100</c> the label <c>100</c> sits at position 0.</summary>
  public double Origin {
    get => _origin;
    set { if (_origin != value) { _origin = value; this.Invalidate(); } }
  }

  /// <summary>The surface's resolution, used to convert to physical <see cref="Units"/> and to
  /// <see cref="RulerUnit.LogicalPixel"/>. Defaults to 96.</summary>
  public double PixelsPerInch {
    get => _pixelsPerInch;
    set {
      if (!(value > 0) || double.IsInfinity(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, "The resolution must be a positive, finite number.");

      if (_pixelsPerInch != value) {
        _pixelsPerInch = value;
        this.Invalidate();
      }
    }
  }

  /// <summary>The pointer's position on the measured surface, in surface coordinates, drawn as a hairline;
  /// <see cref="double.NaN"/> (the default) draws none. A host sets it from its surface's mouse moves.</summary>
  public double Position {
    get => _position;
    set {
      if (_position.Equals(value))
        return;

      _position = value;
      this.Invalidate();
    }
  }

  /// <summary>Where the shaded selection band starts, in surface coordinates.</summary>
  public double HighlightStart {
    get => _highlightStart;
    set { if (_highlightStart != value) { _highlightStart = value; this.Invalidate(); } }
  }

  /// <summary>The length of the shaded selection band, in surface coordinates; 0 (the default) shades
  /// nothing. The designer shows the selected control's span with it.</summary>
  public double HighlightLength {
    get => _highlightLength;
    set { if (_highlightLength != value) { _highlightLength = value; this.Invalidate(); } }
  }

  /// <summary>The guide positions the ruler marks, in surface coordinates.</summary>
  public RulerMarkerCollection Markers => _markers ??= new RulerMarkerCollection(this);

  /// <summary>The distance between two labelled ticks, in <see cref="Units"/>: the smallest 1, 2 or
  /// 5 × 10ⁿ that keeps labelled ticks at least 50 logical pixels apart and leaves room for the widest
  /// visible label, so labels never overlap at any zoom.</summary>
  public double MajorStep => this.ComputeMajorStep(null);

  /// <summary>Raised when a drag starts on the ruler: a new guide (<see cref="RulerGuideEventArgs.MarkerIndex"/>
  /// −1) or an existing marker.</summary>
  public event EventHandler<RulerGuideEventArgs>? GuideDragStarted;

  /// <summary>Raised on every pointer move of a guide drag. Dragging an existing marker moves it.</summary>
  public event EventHandler<RulerGuideEventArgs>? GuideDragged;

  /// <summary>Raised when the guide drag ends. The ruler does not add a new guide itself; the host decides
  /// (from <see cref="RulerGuideEventArgs.Location"/>) whether it landed on the surface and adds it to
  /// <see cref="Markers"/>.</summary>
  public event EventHandler<RulerGuideEventArgs>? GuideDropped;

  /// <summary>Raises <see cref="GuideDragStarted"/>.</summary>
  protected virtual void OnGuideDragStarted(RulerGuideEventArgs e) => this.GuideDragStarted?.Invoke(this, e);

  /// <summary>Raises <see cref="GuideDragged"/>.</summary>
  protected virtual void OnGuideDragged(RulerGuideEventArgs e) => this.GuideDragged?.Invoke(this, e);

  /// <summary>Raises <see cref="GuideDropped"/>.</summary>
  protected virtual void OnGuideDropped(RulerGuideEventArgs e) => this.GuideDropped?.Invoke(this, e);

  /// <inheritdoc/>
  private protected override Color FallbackBackColor => this.Theme.HeaderBackground;

  /// <summary>The ruler's natural thickness across its axis, in device pixels (22 logical pixels).</summary>
  public int Thickness => this.LogicalToDevice(_DefaultThickness);

  /// <summary>Maps a surface coordinate to the ruler's client position along its axis (device pixels from
  /// the left or top edge; from the right edge of a mirrored horizontal ruler).</summary>
  public double SurfaceToRuler(double surface) {
    var p = (surface - _origin) * _zoom;
    return this.IsScaleMirrored ? this.Width - p : p;
  }

  /// <summary>Maps a client position along the ruler's axis back to a surface coordinate.</summary>
  public double RulerToSurface(double client) {
    var p = this.IsScaleMirrored ? this.Width - client : client;
    return (p / _zoom) + _origin;
  }

  private bool IsScaleMirrored => this.Orientation == Orientation.Horizontal && this.IsRightToLeft && !_legacy;

  // ---- Painting -------------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var band = new Rectangle(0, 0, this.Width, this.Height);
    this.PaintBackground(g, theme, band);
    this.PaintScale(g, theme, this.Font, band, 0, -_origin * _zoom);
  }

  // Shared with ZoomPanel: the band fill and the shaded selection.
  internal void PaintBackground(IGraphics g, ITheme theme, Rectangle band) {
    g.FillRectangle(_legacy ? theme.HeaderBackground : this.BackColor, band);
    if (_legacy || !(_highlightLength > 0))
      return;

    var a = (int)Math.Round(this.SurfaceToRuler(_highlightStart));
    var b = (int)Math.Round(this.SurfaceToRuler(_highlightStart + _highlightLength));
    if (a > b)
      (a, b) = (b, a);

    var shade = theme.IsHighContrast ? theme.SelectionBackground : Blend(this.BackColor, theme.SelectionBackground, 0.3);
    g.FillRectangle(shade, this.Orientation == Orientation.Horizontal
        ? new Rectangle(band.X + a, band.Y, b - a, band.Height)
        : new Rectangle(band.X, band.Y + a, band.Width, b - a));
  }

  /// <summary>Paints the ticks, labels, markers and pointer hairline into <paramref name="band"/>.</summary>
  /// <param name="g">The surface.</param>
  /// <param name="theme">The theme.</param>
  /// <param name="font">The label font.</param>
  /// <param name="band">The ruler's band in the surface's coordinates.</param>
  /// <param name="skipBefore">Ticks before this offset along the axis (from the band's leading edge) are
  /// not drawn — where another ruler covers the corner.</param>
  /// <param name="originPx">Where surface coordinate 0 falls along the axis, in device pixels from the
  /// band's leading edge.</param>
  internal void PaintScale(IGraphics g, ITheme theme, Font font, Rectangle band, int skipBefore, double originPx) {
    var horizontal = this.Orientation == Orientation.Horizontal;
    var thickness = horizontal ? band.Height : band.Width;
    var length = horizontal ? band.Width : band.Height;
    var tick = theme.Border;
    var label = theme.HeaderText;
    var lineHeight = horizontal ? 0 : Math.Max(1, g.MeasureText("0", font).Height);
    var mirrored = this.IsScaleMirrored;

    var unit = this.PixelsPerUnit;
    var step = this.ComputeMajorStep(g, font, originPx, length, lineHeight);
    var stepPx = step * unit * _zoom;
    var decimals = Decimals(step);
    var majorLength = _legacy ? 5 : this.LogicalToDevice(_MajorTick);

    if (!_legacy) {
      this.PaintMinorTicks(g, tick, band, horizontal, mirrored, thickness, length, skipBefore, originPx, step, unit);
      if (horizontal)
        g.DrawLine(tick, band.X, band.Bottom - 1, band.Right, band.Bottom - 1);
      else
        g.DrawLine(tick, band.Right - 1, band.Y, band.Right - 1, band.Bottom);
    }

    var labelBox = _legacy ? 40 : Math.Max(1, (int)Math.Floor(stepPx) - this.LogicalToDevice(2));
    // One early: the subtraction can round a hair past a tick, and a tick before skipBefore is skipped anyway.
    var first = (long)Math.Floor(((skipBefore - originPx) / (unit * _zoom)) / step) - 1;
    for (var k = first; ; ++k) {
      var value = k * step;
      var offset = (int)Math.Round(originPx + (value * unit * _zoom));
      if (offset > length)
        break;
      if (offset < skipBefore)
        continue;

      var text = this.LabelText(value, decimals);
      if (horizontal) {
        var x = mirrored ? band.Right - offset : band.X + offset;
        g.DrawLine(tick, x, band.Y + thickness - majorLength, x, band.Y + thickness);
        var box = mirrored
            ? new Rectangle(x - 1 - labelBox, band.Y, labelBox, thickness - 4)
            : new Rectangle(x + 1, band.Y, labelBox, thickness - 4);
        g.DrawText(text, font, label, box, mirrored ? ContentAlignment.TopRight : ContentAlignment.TopLeft);
      } else {
        var y = band.Y + offset;
        g.DrawLine(tick, band.X + thickness - majorLength, y, band.X + thickness, y);
        // There is no rotated text, so a vertical ruler stacks its digits one per line.
        var columnWidth = _legacy ? thickness : thickness - majorLength;
        for (var d = 0; d < text.Length; ++d)
          g.DrawText(SingleChar(text[d]), font, label, new Rectangle(band.X + 1, y + 1 + (d * lineHeight), columnWidth, lineHeight), ContentAlignment.TopCenter);
      }
    }

    if (_legacy)
      return;

    if (_markers is { Count: > 0 } markers)
      for (var i = 0; i < markers.Count; ++i)
        this.PaintMarker(g, theme.Accent, band, horizontal, mirrored, thickness, originPx + (markers[i] * _zoom));

    if (!double.IsNaN(_position)) {
      var p = (int)Math.Round(originPx + (_position * _zoom));
      if (p >= 0 && p <= length) {
        var hairline = theme.ControlText;
        if (horizontal) {
          var x = mirrored ? band.Right - p : band.X + p;
          g.DrawLine(hairline, x, band.Y, x, band.Bottom);
        } else
          g.DrawLine(hairline, band.X, band.Y + p, band.Right, band.Y + p);
      }
    }
  }

  private void PaintMinorTicks(IGraphics g, Color tick, Rectangle band, bool horizontal, bool mirrored, int thickness, int length, int skipBefore, double originPx, double step, double unit) {
    // A step of 1/2/5 × 10ⁿ divides evenly into 10, 5 or 2 parts; take the finest that stays legible.
    var mantissa = step / Math.Pow(10, Math.Floor(Math.Log10(step)));
    var minSpacing = this.LogicalToDevice(_MinorSpacing);
    var divisions = 0;
    foreach (var candidate in Math.Round(mantissa) == 2 ? (ReadOnlySpan<byte>)[4, 2] : [10, 5, 2]) {
      var minor = step / candidate;
      if (IsIntegral(this.Units) && minor < 1)
        continue;
      if (minor * unit * _zoom >= minSpacing) {
        divisions = candidate;
        break;
      }
    }

    if (divisions == 0)
      return;

    var minorStep = step / divisions;
    var tickLength = this.LogicalToDevice(_MinorTick);
    var first = (long)Math.Floor(((skipBefore - originPx) / (unit * _zoom)) / minorStep) - 1;
    for (var k = first; ; ++k) {
      if (k % divisions == 0)
        continue;

      var offset = (int)Math.Round(originPx + (k * minorStep * unit * _zoom));
      if (offset > length)
        break;
      if (offset < skipBefore)
        continue;

      if (horizontal) {
        var x = mirrored ? band.Right - offset : band.X + offset;
        g.DrawLine(tick, x, band.Y + thickness - tickLength, x, band.Y + thickness);
      } else
        g.DrawLine(tick, band.X + thickness - tickLength, band.Y + offset, band.X + thickness, band.Y + offset);
    }
  }

  private void PaintMarker(IGraphics g, Color color, Rectangle band, bool horizontal, bool mirrored, int thickness, double offset) {
    var p = (int)Math.Round(offset);
    var size = this.LogicalToDevice(_MarkerSize);
    Span<Point> triangle = stackalloc Point[3];
    if (horizontal) {
      var x = mirrored ? band.Right - p : band.X + p;
      var y = band.Y + thickness;
      triangle[0] = new Point(x - size, y - size - 1);
      triangle[1] = new Point(x + size, y - size - 1);
      triangle[2] = new Point(x, y - 1);
    } else {
      var x = band.X + thickness;
      var y = band.Y + p;
      triangle[0] = new Point(x - size - 1, y - size);
      triangle[1] = new Point(x - size - 1, y + size);
      triangle[2] = new Point(x - 1, y);
    }

    g.FillPolygon(color, triangle);
  }

  // ---- Step selection --------------------------------------------------------------------------------

  private double PixelsPerUnit => this.Units switch {
    RulerUnit.LogicalPixel => _pixelsPerInch / 96.0,
    RulerUnit.Millimeter => _pixelsPerInch / 25.4,
    RulerUnit.Centimeter => _pixelsPerInch / 2.54,
    RulerUnit.Inch => _pixelsPerInch,
    RulerUnit.Point => _pixelsPerInch / 72.0,
    _ => 1.0,
  };

  private static bool IsIntegral(RulerUnit unit) => unit is RulerUnit.Pixel or RulerUnit.LogicalPixel;

  private double ComputeMajorStep(IGraphics? g) {
    var horizontal = this.Orientation == Orientation.Horizontal;
    var length = horizontal ? this.Width : this.Height;
    var font = this.Font;
    var lineHeight = horizontal ? 0 : this.Measure(g, "0", font).Height;
    return this.ComputeMajorStep(g, font, -_origin * _zoom, length, Math.Max(1, lineHeight));
  }

  private double ComputeMajorStep(IGraphics? g, Font font, double originPx, int length, int lineHeight) {
    var unit = this.PixelsPerUnit;
    var scale = unit * _zoom;
    var target = _legacy ? 50 : this.LogicalToDevice(_TargetSpacing);
    var step = NiceStep(target / scale, IsIntegral(this.Units));
    if (_legacy)
      return step;

    // Grow the step until the widest label visible at it fits between two ticks.
    var gap = this.LogicalToDevice(_LabelGap);
    for (var attempt = 0; attempt < 8; ++attempt) {
      var decimals = Decimals(step);
      var low = Math.Floor((-originPx / scale) / step) * step;
      var high = Math.Ceiling(((length - originPx) / scale) / step) * step;
      var extent = Math.Max(this.LabelExtent(g, font, low, decimals, lineHeight), this.LabelExtent(g, font, high, decimals, lineHeight));
      if (step * scale >= extent + gap)
        break;

      step = NextNiceStep(step);
    }

    return step;
  }

  private int LabelExtent(IGraphics? g, Font font, double value, int decimals, int lineHeight) {
    var text = this.LabelText(value, decimals);
    return this.Orientation == Orientation.Horizontal
        ? this.Measure(g, text, font).Width
        : text.Length * lineHeight;
  }

  private Size Measure(IGraphics? g, string text, Font font) {
    if (g is not null)
      return g.MeasureText(text, font);
    if (this.Backend is { } backend)
      return backend.MeasureText(text, font);

    // Unrealized: a plain estimate, good enough to answer MajorStep before the first paint.
    var em = (int)Math.Ceiling(font.SizeInPoints * 96 / 72);
    return new Size(text.Length * Math.Max(1, em * 3 / 5), em + 4);
  }

  // Rounds a raw spacing up to a 1/2/5 × 10ⁿ step; whole units only where the unit is a pixel.
  internal static double NiceStep(double raw, bool integral) {
    if (integral && raw <= 1)
      return 1;
    if (!(raw > 0) || double.IsInfinity(raw))
      return 1;

    var pow = Math.Pow(10, Math.Floor(Math.Log10(raw)));
    var frac = raw / pow;
    var nice = frac <= 1 ? 1 : frac <= 2 ? 2 : frac <= 5 ? 5 : 10;
    return nice * pow;
  }

  private static double NextNiceStep(double step) {
    var pow = Math.Pow(10, Math.Floor(Math.Log10(step)));
    var mantissa = Math.Round(step / pow);
    return mantissa < 2 ? 2 * pow : mantissa < 5 ? 5 * pow : 10 * pow;
  }

  private static int Decimals(double step) => step >= 1 ? 0 : Math.Min(6, (int)Math.Ceiling(-Math.Log10(step) - 1e-9));

  // ---- Label cache -----------------------------------------------------------------------------------

  private string LabelText(double value, int decimals) {
    var scaled = Math.Round(value * Math.Pow(10, decimals));
    if (scaled == 0)
      scaled = 0; // fold -0 into 0, so the label never reads "-0"

    var key = ((long)scaled << 3) | (uint)decimals;
    _labelKeys ??= new long[_LabelCacheSize];
    _labelTexts ??= new string?[_LabelCacheSize];
    for (var i = 0; i < _LabelCacheSize; ++i)
      if (_labelKeys[i] == key && _labelTexts[i] is { } cached)
        return cached;

    var text = decimals == 0
        ? ((long)scaled).ToString(CultureInfo.CurrentCulture)
        : (scaled / Math.Pow(10, decimals)).ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture);
    _labelKeys[_labelNext] = key;
    _labelTexts[_labelNext] = text;
    _labelNext = (_labelNext + 1) % _LabelCacheSize;
    return text;
  }

  private static string SingleChar(char c) => c < _SingleChars.Length ? _SingleChars[c] : c.ToString();

  private static string[] BuildSingleChars() {
    var table = new string[128];
    for (var c = 0; c < table.Length; ++c)
      table[c] = ((char)c).ToString();

    return table;
  }

  private static Color Blend(Color a, Color b, double t)
      => Color.FromArgb(
          255,
          (int)Math.Round(a.R + ((b.R - a.R) * t)),
          (int)Math.Round(a.G + ((b.G - a.G) * t)),
          (int)Math.Round(a.B + ((b.B - a.B) * t)));

  // ---- ZoomPanel's use ---------------------------------------------------------------------------------

  /// <summary>Creates the painter ZoomPanel draws its rulers with: identical to its former private
  /// painter, so its look does not change.</summary>
  internal static Ruler CreateZoomPanelPainter(Orientation orientation) => new() { Orientation = orientation, _legacy = true };

  internal void SetZoomForPainter(double zoom) => _zoom = zoom;

  // ---- Input -----------------------------------------------------------------------------------------

  private double PointerAxis(int x, int y) => this.Orientation == Orientation.Horizontal ? x : y;

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    _dragMarker = this.MarkerAt(this.PointerAxis(e.X, e.Y));
    this.OnGuideDragStarted(new RulerGuideEventArgs(this.RulerToSurface(this.PointerAxis(e.X, e.Y)), new Point(e.X, e.Y), _dragMarker));
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (_dragMarker < -1)
      return;

    var position = this.RulerToSurface(this.PointerAxis(e.X, e.Y));
    if (_dragMarker >= 0 && _markers is { } markers && _dragMarker < markers.Count)
      markers[_dragMarker] = position;

    this.OnGuideDragged(new RulerGuideEventArgs(position, new Point(e.X, e.Y), _dragMarker));
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    if (_dragMarker < -1)
      return;

    var marker = _dragMarker;
    _dragMarker = -2;
    this.OnGuideDropped(new RulerGuideEventArgs(this.RulerToSurface(this.PointerAxis(e.X, e.Y)), new Point(e.X, e.Y), marker));
  }

  private int MarkerAt(double client) {
    if (_markers is not { Count: > 0 } markers)
      return -1;

    var best = -1;
    var bestDistance = (double)this.LogicalToDevice(_MarkerHit);
    for (var i = 0; i < markers.Count; ++i) {
      var distance = Math.Abs(this.SurfaceToRuler(markers[i]) - client);
      if (distance <= bestDistance) {
        best = i;
        bestDistance = distance;
      }
    }

    return best;
  }
}
