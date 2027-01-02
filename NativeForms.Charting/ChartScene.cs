using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The space a 3-D chart area shows (<see cref="ChartArea3DStyle.Enable3D"/>): turns a place of the flat plot and a depth into
/// pixels and back, and holds the rows of series behind each other. A depth of 0 is the back wall. The projection is that of
/// Matrix3D, the depths are those of ChartArea3D of winforms-datavisualization (MIT, see
/// THIRD-PARTY-NOTICE.DataVisualization.txt), but in pixels instead of percent of the chart, so that nothing is distorted.
/// </summary>
internal sealed class ChartScene {
  /// <summary>One series, or several that share a place in the depth.</summary>
  internal sealed class Row {
    /// <summary>The renderer's group in the area.</summary>
    public int Group;

    /// <summary>The series drawn here.</summary>
    public readonly List<ChartSeries> Series = [];

    /// <summary>Where the row begins, counted from the back wall.</summary>
    public double Back;

    /// <summary>Where the row ends.</summary>
    public double Front;

    /// <summary>Whether its values are written on the front of solids rather than at the middle of lines and markers.</summary>
    public bool LabelsInFront;
  }

  private readonly List<Row> _rows = [];

  /// <summary>How many rows the last layout used.</summary>
  public int RowCount { get; private set; }

  // Rows of the matrix: where x, y, z and 1 go. Perspective divides by a term that grows with the distance.
  private double _xx, _xy, _xz, _x1, _yx, _yy, _yz, _y1, _zx, _zy, _zz, _z1;
  private double _near, _shrink, _scale = 1;
  private Rectangle _plot;

  /// <summary>The surface that gives the shapes of flat renderers their depth.</summary>
  public ChartSceneGraphics Graphics { get; }

  public ChartScene() => this.Graphics = new(this);

  /// <summary>The depth of the whole scene in pixels.</summary>
  public double Depth { get; private set; }

  /// <summary>Whether the scene is seen from behind: left and right, and back and front, are swapped.</summary>
  public bool FromBehind { get; private set; }

  /// <summary>Whether a pie lies here, seen from above or below, instead of a plot that stands.</summary>
  public bool IsLying { get; private set; }

  /// <summary>How much longer a lying plot is down the picture than it shows.</summary>
  public static double Stretch(ChartArea3DStyle style) => Math.Min(4, 1 / Math.Max(0.01, Math.Cos(Math.Abs(style.Inclination) * Math.PI / 180)));

  /// <summary>How the sides are shaded.</summary>
  public ChartLightStyle Light { get; private set; }

  /// <summary>The thickness of the walls in pixels.</summary>
  public double Wall { get; private set; }

  /// <summary>The flat plot.</summary>
  public Rectangle Plot => _plot;

  /// <summary>Whether the bottom of the plot has a floor, seen from above.</summary>
  public bool HasFloor { get; private set; }

  /// <summary>Whether the side wall is at the plot's left in the flat chart.</summary>
  public bool WallAtLeft { get; private set; }

  public Row this[int index] => _rows[index];

  /// <summary>Forgets the rows, for the next layout.</summary>
  public void Clear() => this.RowCount = 0;

  /// <summary>Adds a row behind which the ones before stand.</summary>
  public Row Add(int group) {
    if (this.RowCount == _rows.Count)
      _rows.Add(new());
    var row = _rows[this.RowCount++];
    row.Series.Clear();
    row.LabelsInFront = false;
    row.Group = group;
    return row;
  }

  /// <summary>Gives every row its depth, with a gap around it, and turns the plot as the style says.</summary>
  public void Stand(Rectangle plot, ChartArea3DStyle style, double depth, double gap, double wall) {
    _plot = plot;
    this.IsLying = false;
    this.Light = style.LightStyle;
    this.Wall = wall;
    for (var i = 0; i < this.RowCount; ++i)
      (_rows[i].Back, _rows[i].Front) = (gap / 2 + i * (depth + gap), gap / 2 + i * (depth + gap) + depth);
    this.Depth = Math.Max(1, (depth + gap) * this.RowCount);
    double turn = style.Rotation;
    this.FromBehind = Math.Abs(turn) > 90;
    if (this.FromBehind)
      turn -= Math.Sign(turn) * 180;
    this.HasFloor = style.Inclination >= 0;
    this.WallAtLeft = turn > 0 != this.FromBehind;
    this.Turn(style.Inclination, turn, style.Perspective, style.IsRightAngleAxes);
  }

  /// <summary>Shows a disc of this height: facing the viewer without an inclination, from its edge at 90 degrees.</summary>
  public void Lay(Rectangle disc, ChartArea3DStyle style, double height) {
    _plot = disc;
    this.IsLying = true;
    this.FromBehind = false;
    this.Light = style.LightStyle;
    this.Depth = height;
    this.Wall = 0;
    var angle = Math.Abs(style.Inclination) * Math.PI / 180;
    var up = style.Inclination < 0 ? 1 : -1;
    double cx = disc.X + disc.Width / 2.0, cy = disc.Y + disc.Height / 2.0;
    (_xx, _xy, _xz, _x1) = (1, 0, 0, -cx);
    (_yx, _yy, _yz, _y1) = (0, Math.Cos(angle), up * Math.Sin(angle), -cy * Math.Cos(angle) - up * Math.Sin(angle) * height / 2);
    (_zx, _zy, _zz, _z1) = (0, 0, 1, 0);
    (_near, _shrink, _scale) = (0, 0, 1);
  }

  private void Turn(double inclination, double rotation, double perspective, bool rightAngles) {
    double cx = _plot.X + _plot.Width / 2.0, cy = _plot.Y + _plot.Height / 2.0, cz = this.Depth / 2;
    double a = inclination * Math.PI / 180, b = rotation * Math.PI / 180;
    var quarter = 0;
    if (rightAngles) {
      // The front stays as it is, unless the side is more to the front than it.
      quarter = rotation >= 45 ? 1 : rotation <= -45 ? -1 : 0;
      (a, b) = (0, quarter * Math.PI / 2);
    }

    double ca = Math.Cos(a), sa = Math.Sin(a), cb = Math.Cos(b), sb = Math.Sin(b);
    if (quarter != 0)
      cb = 0;
    // Around the vertical axis first, then around the horizontal one.
    (_xx, _xy, _xz) = (cb, 0, -sb);
    (_yx, _yy, _yz) = (sa * sb, ca, sa * cb);
    (_zx, _zy, _zz) = (ca * sb, -sa, ca * cb);
    if (this.FromBehind)
      (_xx, _yx, _zx, _xz, _yz, _zz) = (-_xx, -_yx, -_zx, -_xz, -_yz, -_zz);

    _x1 = -(_xx * cx + _xy * cy + _xz * cz);
    _y1 = -(_yx * cx + _yy * cy + _yz * cz);
    _z1 = -(_zx * cx + _zy * cy + _zz * cz);
    (_near, _shrink, _scale) = (0, 0, 1);

    _near = double.NegativeInfinity;
    for (var corner = 0; corner < 8; ++corner) {
      var (x, y, z) = this.Corner(corner);
      _near = Math.Max(_near, _zx * x + _zy * y + _zz * z + _z1);
    }

    if (rightAngles) {
      // What lies further back is moved aside and up instead of turned.
      double aside = (quarter == 0 ? rotation : rotation - quarter * 90) / 45, up = inclination / 45;
      (_xx, _xy, _xz, _x1) = (_xx - _zx * aside, _xy - _zy * aside, _xz - _zz * aside, _x1 + (_near - _z1) * aside);
      (_yx, _yy, _yz, _y1) = (_yx + _zx * up, _yy + _zy * up, _yz + _zz * up, _y1 - (_near - _z1) * up);
    } else
      _shrink = perspective / 2000 * 100 / Math.Max(1, _plot.Width);

    // In the middle of the plot, and as large as it can be there.
    double left = double.PositiveInfinity, top = left, right = double.NegativeInfinity, bottom = right;
    for (var corner = 0; corner < 8; ++corner) {
      var (x, y, z) = this.Corner(corner);
      var (px, py) = this.Raw(x, y, z);
      (left, right, top, bottom) = (Math.Min(left, px), Math.Max(right, px), Math.Min(top, py), Math.Max(bottom, py));
    }

    if (rightAngles) {
      _x1 -= (left + right) / 2;
      _y1 -= (top + bottom) / 2;
      (left, right, top, bottom) = ((left - right) / 2, (right - left) / 2, (top - bottom) / 2, (bottom - top) / 2);
    }

    _scale = Math.Max(Math.Max(Math.Abs(left), Math.Abs(right)) * 2 / Math.Max(1, _plot.Width), Math.Max(Math.Abs(top), Math.Abs(bottom)) * 2 / Math.Max(1, _plot.Height));
    if (!(_scale > 0))
      _scale = 1;
  }

  private (double X, double Y, double Z) Corner(int index)
    => ((index & 1) == 0 ? _plot.Left : _plot.Right, (index & 2) == 0 ? _plot.Top : _plot.Bottom, (index & 4) == 0 ? 0 : this.Depth);

  private (double X, double Y) Raw(double x, double y, double z) {
    var far = 1 + (_near - (_zx * x + _zy * y + _zz * z + _z1)) * _shrink;
    return ((_xx * x + _xy * y + _xz * z + _x1) / far, (_yx * x + _yy * y + _yz * z + _y1) / far);
  }

  /// <summary>How many flat pixels the plot, made to fit its place, has per pixel on the screen.</summary>
  public double FlatPerPixel => _scale;

  /// <summary>The pixel of a place of the flat plot at a depth.</summary>
  public PointF Project(double x, double y, double z) {
    var (px, py) = this.Raw(x, y, z);
    return new((float)(_plot.X + _plot.Width / 2.0 + px / _scale), (float)(_plot.Y + _plot.Height / 2.0 + py / _scale));
  }

  /// <summary>The same for what stands beside the plot: it keeps its distance to the edge it belongs to.</summary>
  public PointF ProjectBeside(double x, double y, double z) {
    double ex = Math.Clamp(x, _plot.Left, _plot.Right), ey = Math.Clamp(y, _plot.Top, _plot.Bottom);
    var edge = this.Project(ex, ey, z);
    // Beyond the wall, where there is one.
    double dx = x - ex, dy = y - ey;
    if (dx < 0 && this.WallAtLeft)
      dx -= this.Wall;
    else if (dx > 0 && !this.WallAtLeft)
      dx += this.Wall;
    if (dy > 0 && this.HasFloor)
      dy += this.Wall;
    return new((float)(edge.X + (this.FromBehind ? -dx : dx)), (float)(edge.Y + dy));
  }

  /// <summary>The depth at which the values of a row stand.</summary>
  public double LabelDepth(Row row) => this.IsLying ? this.Depth : !row.LabelsInFront ? (row.Back + row.Front) / 2 : this.FromBehind ? row.Back : row.Front;

  /// <summary>A box that faces the viewer, with its middle at a depth.</summary>
  public Rectangle Move(Rectangle box, double z) {
    int x = box.X + box.Width / 2, y = box.Y + box.Height / 2;
    var at = this.Project(x, y, z);
    return new(box.X + (int)Math.Round(at.X) - x, box.Y + (int)Math.Round(at.Y) - y, box.Width, box.Height);
  }

  /// <summary>Where a flat place of a series shows.</summary>
  public Point Show(ChartSeries series, Point flat) {
    var depth = this.Depth;
    for (var i = 0; !this.IsLying && i < this.RowCount; ++i)
      if (_rows[i].Series.Contains(series))
        depth = this.LabelDepth(_rows[i]);
    var at = this.Project(flat.X, flat.Y, depth);
    return new((int)Math.Round(at.X), (int)Math.Round(at.Y));
  }

  /// <summary>The depth at which an axis stands: where the edge it runs along is farthest out, at the viewer's side when both ends are.</summary>
  public double EdgeOf(AxisEdge edge) {
    var (x, y) = edge switch {
      AxisEdge.Left => (_plot.Left, _plot.Bottom),
      AxisEdge.Right => (_plot.Right, _plot.Bottom),
      AxisEdge.Top => (_plot.Left + _plot.Width / 2, _plot.Top),
      _ => (_plot.Left + _plot.Width / 2, _plot.Bottom),
    };
    double near = this.FromBehind ? 0 : this.Depth, far = this.Depth - near;
    PointF a = this.Project(x, y, near), b = this.Project(x, y, far);
    var inward = edge switch { AxisEdge.Left => a.X - b.X, AxisEdge.Right => b.X - a.X, AxisEdge.Top => a.Y - b.Y, _ => b.Y - a.Y };
    if (this.FromBehind && edge is AxisEdge.Left or AxisEdge.Right)
      inward = -inward;
    return inward > 0.5 ? far : near;
  }

  /// <summary>The flat place of what <see cref="ProjectBeside"/> shows at a pixel.</summary>
  public bool TryFlatten(Point pixel, double z, out Point flat) {
    double x = pixel.X, y = pixel.Y;
    for (var step = 0; step < 32; ++step) {
      var at = this.ProjectBeside(x, y, z);
      double dx = pixel.X - at.X, dy = pixel.Y - at.Y;
      if (Math.Abs(dx) + Math.Abs(dy) < 0.5) {
        flat = new((int)Math.Round(x), (int)Math.Round(y));
        return true;
      }

      (x, y) = (x + (this.FromBehind ? -dx : dx), y + dy);
    }

    flat = default;
    return false;
  }

  /// <summary>The place of the flat plot a pixel shows at a depth; <see langword="false"/> where the plot is seen from its edge.</summary>
  public bool TryUnproject(Point pixel, double z, out double x, out double y) {
    double px = (pixel.X - _plot.X - _plot.Width / 2.0) * _scale, py = (pixel.Y - _plot.Y - _plot.Height / 2.0) * _scale;
    // px (1 + (near − Z) shrink) = X, and the same for y, are linear in x and y.
    double a = _xx + px * _shrink * _zx, b = _xy + px * _shrink * _zy, c = px * (1 + (_near - _zz * z - _z1) * _shrink) - _xz * z - _x1;
    double d = _yx + py * _shrink * _zx, e = _yy + py * _shrink * _zy, f = py * (1 + (_near - _zz * z - _z1) * _shrink) - _yz * z - _y1;
    var determinant = a * e - b * d;
    if (Math.Abs(determinant) < 1e-6) {
      x = y = double.NaN;
      return false;
    }

    (x, y) = ((c * e - b * f) / determinant, (a * f - c * d) / determinant);
    return true;
  }

  /// <summary>The depth of a row in percent of the scene.</summary>
  public (double Middle, double Depth) PlaceOf(ChartSeries series) {
    for (var i = 0; i < this.RowCount; ++i)
      if (_rows[i].Series.Contains(series))
        return ((_rows[i].Back + _rows[i].Front) / 2 / this.Depth * 100, (_rows[i].Front - _rows[i].Back) / this.Depth * 100);
    return default;
  }

  /// <summary>The colour of a side by the way its outer face looks in the flat plot: (1, 0) right, (0, 1) down, (0, 0) at the viewer.</summary>
  public Color Shade(Color color, double nx, double ny) {
    var aside = Math.Abs(nx) + Math.Abs(ny) > 0;
    switch (this.Light) {
      case ChartLightStyle.None:
        return color;
      case ChartLightStyle.Simplistic:
        return !aside ? color : ChartRenderer.Darken(color, Math.Abs(nx) > Math.Abs(ny) ? 0.25f : 0.15f);
      default: {
        // As far from the light, which stands where the viewer is, as the side is turned away.
        var length = Math.Sqrt(nx * nx + ny * ny);
        var facing = aside ? (_zx * nx + _zy * ny) / length : Math.Abs(_zz);
        return ChartRenderer.Darken(color, (float)(Math.Acos(Math.Clamp(facing, 0, 1)) / Math.PI));
      }
    }
  }
}
