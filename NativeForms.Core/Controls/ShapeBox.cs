using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A rectangle, an ellipse or a path, filled with a colour or a gradient and outlined with a pen. Shapes of one container can
/// overlap: each draws those that lie under it.
/// </summary>
/// <remarks>
/// Plain rectangles and ellipses are the platform's; the others are drawn smoothly at the resolution of the surface.
/// </remarks>
/// <example>
/// <code>
/// form.Controls.Add(new ShapeBox { Kind = ShapeKind.Ellipse, Size = new(40, 40), FillColor = Color.Red, StrokeColor = Color.Black });
/// </code>
/// </example>
[DesignerCategory("Common controls")]
public partial class ShapeBox : OwnerDrawnControl {
  private PathGeometry? _path;
  private Control? _container;
  private float[] _dashes = [];

  /// <summary>The size a picture box has too.</summary>
  protected override Size DefaultSize => new(100, 50);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Graphic;

  /// <summary>What it shows.</summary>
  public ShapeKind Kind { get; set => this.Change(ref field, value); }

  /// <summary>
  /// The path of <see cref="ShapeKind.Path"/> in the mini-language of WPF and SVG, such as <c>M 0,0 L 10,10 H 0 Z</c>. It fills
  /// even-odd, or nonzero with <c>F1</c> before it.
  /// </summary>
  /// <exception cref="ArgumentException">The text is no path.</exception>
  public string Data {
    get;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (field == value)
        return;

      _path = PathGeometry.Parse(value) ?? throw new ArgumentException($"\"{value}\" is no path.", nameof(value));
      field = value;
      this.Redraw();
    }
  } = "";

  /// <summary>The colour inside; empty or transparent for none.</summary>
  public Color FillColor { get; set => this.Change(ref field, value); }

  /// <summary>A gradient inside, which goes before <see cref="FillColor"/>.</summary>
  public GradientFill? Fill { get; set => this.Change(ref field, value); }

  /// <summary>The colour of the outline; empty or transparent for none.</summary>
  public Color StrokeColor { get; set => this.Change(ref field, value); }

  /// <summary>The thickness of the outline in pixels.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is below 0 or not finite.</exception>
  public float StrokeThickness { get; set => this.Change(ref field, Length(value)); } = 1;

  /// <summary>The ends of open lines.</summary>
  public StrokeCap StrokeCap { get; set => this.Change(ref field, value); }

  /// <summary>The corners of the outline.</summary>
  public StrokeJoin StrokeJoin { get; set => this.Change(ref field, value); }

  /// <summary>The lengths of dashes and gaps in turn, in multiples of <see cref="StrokeThickness"/>; empty for a solid line.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A length is below 0 or not finite.</exception>
  public float[] DashPattern {
    get => _dashes.Length == 0 ? _dashes : (float[])_dashes.Clone();
    set {
      ArgumentNullException.ThrowIfNull(value);
      foreach (var length in value)
        Length(length);
      _dashes = value.Length == 0 ? [] : (float[])value.Clone();
      this.Redraw();
    }
  }

  /// <summary>The horizontal radius of a rectangle's corners; they are sharp while one of the two is 0.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is below 0 or not finite.</exception>
  public float CornerRadiusX { get; set => this.Change(ref field, Length(value)); }

  /// <summary>The vertical radius of a rectangle's corners.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is below 0 or not finite.</exception>
  public float CornerRadiusY { get; set => this.Change(ref field, Length(value)); }

  /// <summary>
  /// How a path fills the control. A rectangle or ellipse fills it anyway, and is a square or a circle with
  /// <see cref="Stretch.Uniform"/> and <see cref="Stretch.UniformToFill"/>.
  /// </summary>
  public Stretch Stretch { get; set => this.Change(ref field, value); }

  /// <summary>The point of the path at the upper-left corner of the control, while <see cref="Stretch"/> is <see cref="Stretch.None"/>.</summary>
  public PointF Origin { get; set => this.Change(ref field, value); }

  private static float Length(float value)
    => value >= 0 && !float.IsInfinity(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A length is a number from 0 on.");

  private void Change<T>(ref T field, T value) {
    if (EqualityComparer<T>.Default.Equals(field, value))
      return;

    field = value;
    this.Redraw();
  }

  private void Redraw() {
    this.Invalidate();
    this.RedrawOthers(this.Parent);
  }

  /// <summary>Repaints the shapes of a container: each shows those under it.</summary>
  private void RedrawOthers(Control? container) {
    if (container?.Backend is null || container.ChildrenOrNull is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      if (children[i] is ShapeBox other && other != this)
        other.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    this.Redraw();
  }

  /// <inheritdoc/>
  protected override void OnLocationChanged(EventArgs e) {
    base.OnLocationChanged(e);
    this.Redraw();
  }

  /// <inheritdoc/>
  protected override void OnVisibleChanged(EventArgs e) {
    base.OnVisibleChanged(e);
    this.RedrawOthers(this.Parent);
  }

  /// <inheritdoc/>
  protected override void OnParentChanged(EventArgs e) {
    base.OnParentChanged(e);
    this.RedrawOthers(_container);
    _container = this.Parent;
    this.RedrawOthers(_container);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    this.OnPaintBackground(e);
    if (this.Parent is { ChildrenOrNull: { } children } parent && ShowsParent(this, parent))
      this.PaintBelow(e.Graphics, parent, children);
    this.PaintShape(e.Graphics);
    base.OnPaint(e);
  }

  private static bool ShowsParent(ShapeBox shape, Control parent) => shape.BackColor is var back && (back.A == 0 || back == parent.BackColor);

  /// <summary>Paints the shapes of the container that lie under this one, from the lowest up.</summary>
  private void PaintBelow(IGraphics g, Control parent, ControlCollection children) {
    for (var i = 0; i < children.Count; ++i) {
      var child = children[parent.FirstChildOnTop ? children.Count - 1 - i : i];
      if (child == this)
        return;
      if (child is not ShapeBox below || !below.IsVisibleInParent || !below.Bounds.IntersectsWith(this.Bounds))
        continue;

      var moved = ShapePainter.Current.Moved(g, below.Left - this.Left, below.Top - this.Top);
      if (!ShowsParent(below, parent))
        moved.FillRectangle(below.BackColor, new(0, 0, below.Width, below.Height));
      below.PaintShape(moved);
    }
  }

  private float Thickness => this.StrokeColor.A == 0 ? 0 : this.StrokeThickness;

  private void PaintShape(IGraphics g) {
    var size = new Size(this.Width, this.Height);
    if (size.Width <= 0 || size.Height <= 0 || this.Fill is null && this.FillColor.A == 0 && this.Thickness <= 0)
      return;

    if (!this.PaintPlain(g, size))
      ShapePainter.Current.Paint(g, this, size);
  }

  /// <summary>Paints what the platform draws by itself; false for the rest.</summary>
  private bool PaintPlain(IGraphics g, Size size) {
    var thickness = this.Thickness;
    if (this.Kind == ShapeKind.Path || this.Fill is not null || thickness != (int)thickness || thickness > 0 && (this.StrokeColor.A < 255 || _dashes.Length > 0))
      return false;

    var isRound = this.Kind == ShapeKind.Rectangle && this.CornerRadiusX > 0 && this.CornerRadiusY > 0;
    if (isRound && (this.CornerRadiusX != this.CornerRadiusY || this.CornerRadiusX + (thickness / 2) is var outer && outer != (int)outer))
      return false;

    var bounds = Rectangle.Round(this.Frame(size, 0));
    if (thickness * 2 > Math.Min(bounds.Width, bounds.Height))
      return false;

    var (radius, line) = (Math.Min((int)(this.CornerRadiusX + (thickness / 2)), Math.Min(bounds.Width, bounds.Height) / 2), (int)thickness);
    if (this.FillColor.A != 0) {
      if (this.Kind == ShapeKind.Ellipse)
        g.FillEllipse(this.FillColor, bounds);
      else if (isRound)
        g.FillRoundedRectangle(this.FillColor, bounds, radius);
      else
        g.FillRectangle(this.FillColor, bounds);
    }

    if (line > 0) {
      if (this.Kind == ShapeKind.Ellipse)
        g.DrawEllipse(this.StrokeColor, bounds, line);
      else if (isRound)
        g.DrawRoundedRectangle(this.StrokeColor, bounds, radius, line);
      else
        g.DrawRectangle(this.StrokeColor, bounds, line);
    }

    return true;
  }

  /// <summary>Where a rectangle or ellipse is: in the control, half an outline from its edges; WPF keeps a square at the upper left.</summary>
  private RectangleF Frame(Size size, float thickness) {
    float width = Math.Max(0, size.Width - thickness), height = Math.Max(0, size.Height - thickness);
    if (this.Stretch == Stretch.Uniform)
      width = height = Math.Min(width, height);
    else if (this.Stretch == Stretch.UniformToFill)
      width = height = Math.Max(width, height);
    return new(thickness / 2, thickness / 2, width, height);
  }

  /// <summary>Gives the lines of the shape in a control of a size.</summary>
  /// <param name="lines">Takes them.</param>
  /// <param name="size">The control's size.</param>
  /// <param name="scale">The pixels of the surface in one of the control.</param>
  /// <returns>Whether everything they wind around is inside.</returns>
  internal bool WriteLines(Contours lines, Size size, double scale) {
    lines.Clear();
    var thickness = this.Thickness;
    switch (this.Kind) {
      case ShapeKind.Rectangle:
        lines.AddRectangle(this.Frame(size, thickness), this.CornerRadiusX, this.CornerRadiusY, scale);
        return true;
      case ShapeKind.Ellipse:
        lines.AddEllipse(this.Frame(size, thickness), scale);
        return true;
    }

    if (_path is not { } path)
      return true;

    lines.AddPath(path, scale);
    if (this.Stretch == Stretch.None) {
      if (!this.Origin.IsEmpty)
        lines.Map(1, 1, -this.Origin.X, -this.Origin.Y);
      return path.NonZero;
    }

    // Shape.GetStretchMetrics: a line along an axis has nothing to keep in proportion.
    var bounds = lines.Bounds;
    double width = Math.Max(0, size.Width - thickness), height = Math.Max(0, size.Height - thickness);
    double scaleX = bounds.Width > 0 ? width / bounds.Width : 1, scaleY = bounds.Height > 0 ? height / bounds.Height : 1;
    if (this.Stretch != Stretch.Fill && bounds is { Width: > 0, Height: > 0 })
      scaleX = scaleY = this.Stretch == Stretch.Uniform ? Math.Min(scaleX, scaleY) : Math.Max(scaleX, scaleY);

    // Curves get their chords for the size they have in the end.
    if (Math.Max(scaleX, scaleY) is > 1 and var larger) {
      lines.Clear();
      lines.AddPath(path, scale * larger);
    }

    // What is smaller than the control is in its middle, where WPF arranges it.
    lines.Map(scaleX, scaleY, (thickness / 2) - (bounds.X * scaleX) + (Math.Max(0, width - (bounds.Width * scaleX)) / 2),
      (thickness / 2) - (bounds.Y * scaleY) + (Math.Max(0, height - (bounds.Height * scaleY)) / 2));
    return path.NonZero;
  }

  /// <summary>Where the path is with its outline, as it is written.</summary>
  internal RectangleF MeasurePath() {
    var (lines, outline) = (new Contours(), new Contours());
    if (_path is { } path)
      lines.AddPath(path, 1);
    if (this.Thickness > 0)
      outline.AddOutline(lines, this.Thickness, this.StrokeCap, this.StrokeJoin, [], outline, 1);
    return outline.Count == 0 ? lines.Bounds : RectangleF.Union(lines.Bounds, outline.Bounds);
  }

  internal void WriteOutline(Contours lines, Contours into, Contours pieces, double scale) {
    into.Clear();
    if (this.Thickness > 0)
      into.AddOutline(lines, this.Thickness, this.StrokeCap, this.StrokeJoin, _dashes, pieces, scale);
  }
}
