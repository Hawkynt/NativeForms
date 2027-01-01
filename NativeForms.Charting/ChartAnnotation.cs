using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How the text of an annotation is set off from what is behind it.</summary>
public enum ChartTextStyle : byte {
  /// <summary>Plain.</summary>
  Default,

  /// <summary>With a shadow.</summary>
  Shadow,

  /// <summary>Raised.</summary>
  Emboss,

  /// <summary>Sunken.</summary>
  Embed,

  /// <summary>With a line around the letters, which are left in the colour behind them.</summary>
  Frame,
}

/// <summary>What stands at an end of a line.</summary>
public enum ChartLineCapStyle : byte {
  /// <summary>Nothing.</summary>
  None,

  /// <summary>An arrow head.</summary>
  Arrow,

  /// <summary>A diamond.</summary>
  Diamond,

  /// <summary>A square.</summary>
  Square,

  /// <summary>A disc.</summary>
  Round,
}

/// <summary>
/// Something drawn over a chart: a text, a callout, a line, an arrow, a shape (<see cref="Chart.Annotations"/>). It
/// stands at <see cref="X"/> and <see cref="Y"/>, or beside its anchor - a data point (<see cref="AnchorDataPoint"/>) or a
/// place (<see cref="AnchorX"/>, <see cref="AnchorY"/>). Coordinates are percent of the chart, or values of
/// <see cref="AxisX"/> and <see cref="AxisY"/> once an axis or a data point is set.
/// </summary>
public abstract class ChartAnnotation : ChartSurfaceElement {
  private protected ChartAnnotation() { }

  #region Place

  /// <summary>The left edge; <see cref="double.NaN"/> (the default) follows the anchor.</summary>
  public double X {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The upper edge; <see cref="double.NaN"/> (the default) follows the anchor.</summary>
  public double Y {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The width; <see cref="double.NaN"/> (the default) fits the content.</summary>
  public double Width {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The height; <see cref="double.NaN"/> (the default) fits the content.</summary>
  public double Height {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>Whether the size is in percent of the chart (the default) even where the place is in values of an axis.</summary>
  public bool IsSizeAlwaysRelative {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>The horizontal place of the anchor; <see cref="double.NaN"/> (the default) for none.</summary>
  public double AnchorX {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The vertical place of the anchor; <see cref="double.NaN"/> (the default) for none.</summary>
  public double AnchorY {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>How far from the anchor it stands to the side, in percent of the chart.</summary>
  public double AnchorOffsetX {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, -100, 100));
  }

  /// <summary>How far above or below the anchor it stands, in percent of the chart.</summary>
  public double AnchorOffsetY {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, -100, 100));
  }

  /// <summary>Which of its points stands at the anchor.</summary>
  public ContentAlignment AnchorAlignment {
    get => field;
    set => this.Set(ref field, value);
  } = ContentAlignment.BottomCenter;

  /// <summary>The point of a series it is attached to.</summary>
  public ChartPoint? AnchorDataPoint {
    get => _point ?? this.FindPoint();
    set {
      _pointName = string.Empty;
      this.SecondPoint = null;
      this.Set(ref _point, value);
    }
  }

  /// <summary>The same by name: the series, <c>\r</c> and the index of the point, such as <c>Sales\r2</c>.</summary>
  public string AnchorDataPointName {
    get => _pointName.Length > 0 ? _pointName
      : _point?.Parent is ChartSeries series ? series.Name + Separator + series.Points.IndexOf(_point).ToString(CultureInfo.InvariantCulture) : string.Empty;
    set {
      _point = null;
      this.Set(ref _pointName, value ?? string.Empty);
    }
  }

  /// <summary>The axis whose values <see cref="X"/>, <see cref="AnchorX"/> and, without <see cref="IsSizeAlwaysRelative"/>, <see cref="Width"/> are.</summary>
  public ChartAxis? AxisX {
    get => _axisX ?? this.FindAxis(_axisXName);
    set {
      _axisXName = string.Empty;
      this.Set(ref _axisX, value);
    }
  }

  /// <summary>The axis whose values <see cref="Y"/>, <see cref="AnchorY"/> and, without <see cref="IsSizeAlwaysRelative"/>, <see cref="Height"/> are.</summary>
  public ChartAxis? AxisY {
    get => _axisY ?? this.FindAxis(_axisYName);
    set {
      _axisYName = string.Empty;
      this.Set(ref _axisY, value);
    }
  }

  /// <summary><see cref="AxisX"/> by name: the area, <c>\r</c> and the axis, such as <c>Main\rX</c>.</summary>
  public string AxisXName {
    get => _axisXName.Length > 0 ? _axisXName : NameOf(_axisX);
    set {
      _axisX = null;
      this.Set(ref _axisXName, value ?? string.Empty);
    }
  }

  /// <summary><see cref="AxisY"/> by name: the area, <c>\r</c> and the axis, such as <c>Main\rY</c>.</summary>
  public string AxisYName {
    get => _axisYName.Length > 0 ? _axisYName : NameOf(_axisY);
    set {
      _axisY = null;
      this.Set(ref _axisYName, value ?? string.Empty);
    }
  }

  /// <summary>The area whose plot cuts it off; empty (the default) lets it cover the whole chart.</summary>
  public string ClipToChartArea {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>Attaches it to a point; <see cref="X"/>, <see cref="Y"/> and the place of the anchor are given up.</summary>
  public void SetAnchor(ChartPoint dataPoint) => this.SetAnchor(dataPoint, null);

  /// <summary>Attaches it to a point and, given a second one, stretches it from the first to that.</summary>
  public void SetAnchor(ChartPoint dataPoint1, ChartPoint? dataPoint2) {
    this.X = this.Y = this.AnchorX = this.AnchorY = double.NaN;
    this.AnchorDataPoint = dataPoint1;
    this.SecondPoint = dataPoint2;
    this.Changed();
  }

  /// <summary>Gives up its size for that of its content.</summary>
  public virtual void ResizeToContent() => this.Width = this.Height = double.NaN;

  /// <summary>Draws it over the others.</summary>
  public void BringToFront() => this.Reorder(true);

  /// <summary>Draws it below the others.</summary>
  public void SendToBack() => this.Reorder(false);

  private void Reorder(bool front) {
    var list = this.AnnotationGroup?.Annotations ?? this.Chart?.Annotations;
    if (list?.Remove(this) == true)
      list.Insert(front ? list.Count : 0, this);
  }

  #endregion

  #region Look

  /// <summary>The colour behind it; <see cref="Color.Empty"/> (the default) paints none.</summary>
  public Color BackColor {
    get => field;
    set => this.Look(ref field, value);
  }

  /// <summary>How a text at an anchor makes room for the labels and for other annotations; it does unless it is switched off or placed by <see cref="X"/> and <see cref="Y"/>.</summary>
  [DesignerBrowsable(false)]
  public ChartSmartLabelStyle SmartLabelStyle => _smartLabels ??= new() { Parent = this };

  private ChartSmartLabelStyle? _smartLabels;

  internal ChartSmartLabelStyle? OwnSmartLabels => _smartLabels;

  /// <summary>The settings for making room, or <see langword="null"/> when the annotation keeps its place.</summary>
  internal ChartSmartLabelStyle? MovesBy
    => this is TextAnnotation && this.HasAnchor && double.IsNaN(this.X) && double.IsNaN(this.Y) && (_smartLabels ?? ChartSmartLabelStyle.Default) is { Enabled: true } style ? style : null;

  /// <summary>The colour of its lines; <see cref="Color.Empty"/> (the default) takes the theme's text colour.</summary>
  public Color LineColor {
    get => field;
    set => this.Look(ref field, value);
  }

  /// <summary>The width of its lines in pixels at 96 dpi; 0 draws none.</summary>
  public int LineWidth {
    get => field;
    set => this.Look(ref field, Math.Max(0, value));
  } = 1;

  /// <summary>How its lines are broken.</summary>
  public ChartLineStyle LineDashStyle {
    get => this.BorderDashStyle;
    set => this.BorderDashStyle = value;
  }

  /// <summary>The colour of its text; <see cref="Color.Empty"/> (the default) takes the theme's.</summary>
  public Color ForeColor {
    get => field;
    set => this.Look(ref field, value);
  }

  /// <summary>The font of its text; <see langword="null"/> (the default) takes the chart's.</summary>
  public Font? Font {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where in it the text stands.</summary>
  public ContentAlignment Alignment {
    get => field;
    set => this.Set(ref field, value);
  } = ContentAlignment.MiddleCenter;

  /// <summary>How the text is set off.</summary>
  public ChartTextStyle TextStyle {
    get => field;
    set => this.Look(ref field, value);
  }

  /// <summary>Whether it is shown.</summary>
  public bool Visible {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>The text of the tip shown over it; empty for none.</summary>
  public string ToolTip { get; set => field = value ?? string.Empty; } = string.Empty;

  private protected void Look<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Repaint();
  }

  #endregion

  #region Use

  /// <summary>Whether a click selects it.</summary>
  public bool AllowSelecting { get; set; }

  /// <summary>Whether the user can drag it to another place.</summary>
  public bool AllowMoving { get; set; }

  /// <summary>Whether the user can drag its anchor, while it is selected.</summary>
  public bool AllowAnchorMoving { get; set; }

  /// <summary>Whether the user can drag its edges, while it is selected.</summary>
  public bool AllowResizing { get; set; }

  /// <summary>Whether it is selected and shows its grips.</summary>
  public bool IsSelected {
    get => field;
    set => this.Look(ref field, value);
  }

  /// <summary>The group it belongs to, or <see langword="null"/>.</summary>
  public ChartAnnotationGroup? AnnotationGroup => this.Parent as ChartAnnotationGroup;

  /// <summary>Lets the user place it with the mouse: where it is pressed the annotation starts, where it is let go it ends.</summary>
  /// <exception cref="InvalidOperationException">It is in no chart, or in a group.</exception>
  public void BeginPlacement() {
    if (this.Parent is not Chart chart)
      throw new InvalidOperationException("Only an annotation of a chart, outside a group, can be placed.");

    chart.BeginAnnotationPlacement(this);
  }

  /// <summary>Ends the placement; <see cref="Chart.AnnotationPlaced"/> follows.</summary>
  public virtual void EndPlacement() => this.Chart?.EndAnnotationPlacement(this);

  #endregion

  /// <inheritdoc/>
  private protected override void Changed() => this.Chart?.AnnotationsChanged();

  #region Layout

  /// <summary>The series and index, or the area and axis, of a name.</summary>
  private const string Separator = @"\r";

  private ChartPoint? _point;
  private string _pointName = string.Empty;
  private ChartAxis? _axisX, _axisY;
  private string _axisXName = string.Empty, _axisYName = string.Empty;

  /// <summary>The point it is stretched to.</summary>
  internal ChartPoint? SecondPoint { get; private set; }

  /// <summary>Where it stands in pixels; a line running to the left or up has a negative size. A place that cannot be told is <see cref="float.NaN"/>.</summary>
  internal RectangleF Place;

  /// <summary>Where the anchor is in pixels, or <see cref="float.NaN"/>.</summary>
  internal PointF AnchorAt;

  /// <summary>Whether the last layout found a place for it.</summary>
  internal bool IsPlaced => float.IsFinite(this.Place.X) && float.IsFinite(this.Place.Y) && float.IsFinite(this.Place.Right) && float.IsFinite(this.Place.Bottom);

  internal bool HasAnchor => float.IsFinite(this.AnchorAt.X) && float.IsFinite(this.AnchorAt.Y);

  /// <summary>The place with a positive size.</summary>
  internal Rectangle Box {
    get {
      var place = this.Place;
      return Rectangle.FromLTRB((int)MathF.Round(Math.Min(place.X, place.Right)), (int)MathF.Round(Math.Min(place.Y, place.Bottom)),
        (int)MathF.Round(Math.Max(place.X, place.Right)), (int)MathF.Round(Math.Max(place.Y, place.Bottom)));
    }
  }

  /// <summary>Whether only its two ends have grips.</summary>
  internal virtual bool IsLine => false;

  /// <summary>The size of the content in percent of the chart; <see cref="double.NaN"/> where it has none.</summary>
  internal virtual (double Width, double Height) ContentSize(Chart chart) => (double.NaN, double.NaN);

  /// <summary>Fills in what of <see cref="Place"/> the annotation can do without.</summary>
  internal virtual void CompletePlace() { }

  /// <summary>Lays out what it draws in <see cref="Place"/>.</summary>
  internal virtual void Shape(Chart chart) { }

  /// <summary>Draws it.</summary>
  internal abstract void Paint(IGraphics g, Chart chart);

  /// <summary>Whether it covers a pixel.</summary>
  internal virtual bool Covers(Point location) => this.Box.Contains(location);

  private ChartPoint? FindPoint() {
    var at = _pointName.IndexOf(Separator, StringComparison.Ordinal);
    return at > 0 && int.TryParse(_pointName.AsSpan(at + Separator.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
      && this.Chart?.Series.FindByName(_pointName[..at]) is { } series && index >= 0 && index < series.Points.Count ? series.Points[index] : null;
  }

  private ChartAxis? FindAxis(string name) {
    var at = name.IndexOf(Separator, StringComparison.Ordinal);
    if (at <= 0 || this.Chart?.ChartAreas.FindByName(name[..at]) is not { } area)
      return null;

    return name[(at + Separator.Length)..] switch {
      "X" => area.XAxis,
      "Y" => area.YAxis,
      "X2" => area.X2Axis,
      "Y2" => area.Y2Axis,
      _ => null,
    };
  }

  private static string NameOf(ChartAxis? axis) => axis?.Parent is ChartArea area ? area.Name + Separator + axis.AxisName : string.Empty;

  #endregion
}

/// <summary>The place an annotation is about to take while the user drags it; the handler may write another one.</summary>
public sealed class ChartAnnotationPositionChangingEventArgs(ChartAnnotation annotation) : EventArgs {
  /// <summary>The annotation.</summary>
  public ChartAnnotation Annotation { get; } = annotation;

  /// <summary>The new <see cref="ChartAnnotation.X"/>.</summary>
  public double NewLocationX { get; set; }

  /// <summary>The new <see cref="ChartAnnotation.Y"/>.</summary>
  public double NewLocationY { get; set; }

  /// <summary>The new <see cref="ChartAnnotation.Width"/>.</summary>
  public double NewSizeWidth { get; set; }

  /// <summary>The new <see cref="ChartAnnotation.Height"/>.</summary>
  public double NewSizeHeight { get; set; }

  /// <summary>The new <see cref="ChartAnnotation.AnchorX"/>.</summary>
  public double NewAnchorLocationX { get; set; }

  /// <summary>The new <see cref="ChartAnnotation.AnchorY"/>.</summary>
  public double NewAnchorLocationY { get; set; }

  /// <summary>The new place and size together.</summary>
  public RectangleF NewPosition {
    get => new((float)this.NewLocationX, (float)this.NewLocationY, (float)this.NewSizeWidth, (float)this.NewSizeHeight);
    set => (this.NewLocationX, this.NewLocationY, this.NewSizeWidth, this.NewSizeHeight) = (value.X, value.Y, value.Width, value.Height);
  }

  /// <summary>The new place of the anchor.</summary>
  public PointF NewAnchorLocation {
    get => new((float)this.NewAnchorLocationX, (float)this.NewAnchorLocationY);
    set => (this.NewAnchorLocationX, this.NewAnchorLocationY) = (value.X, value.Y);
  }
}
