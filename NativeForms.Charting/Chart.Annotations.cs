using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

// Annotations: placed after everything else, drawn over it, and selected, moved, resized and placed with the mouse.
public partial class Chart {
  /// <summary>What of an annotation the pointer drags; the grips come first, clockwise from the upper left corner.</summary>
  private enum AnnotationGrip : sbyte { None = -1, TopLeft, Top, TopRight, Right, BottomRight, Bottom, BottomLeft, Left, Anchor, Moving, PathPoint }

  /// <summary>What a chart has only once its annotations are used.</summary>
  private sealed class AnnotationState(Chart owner) {
    public readonly ChartNamedElementCollection<ChartAnnotation> Items = new(owner, static () => new TextAnnotation());
    public EventHandler<ChartAnnotationPositionChangingEventArgs>? Changing;
    public EventHandler? Changed, SelectionChanged, Placed;

    /// <summary>The annotation being placed, and where the button went down.</summary>
    public ChartAnnotation? Placing;
    public Point? PlacedFrom;
    public bool IsDrawing;

    /// <summary>The annotation being dragged, by what, from where, and what it was then.</summary>
    public ChartAnnotation? Dragged;
    public AnnotationGrip Grip;
    public int PathIndex;
    public Point Grabbed;
    public RectangleF StartPlace;
    public PointF StartAnchor;
    public bool Moved;

    public bool IsStale;
  }

  private AnnotationState? _notes;

  private AnnotationState Notes => _notes ??= new(this);

  /// <summary>Texts, callouts, lines, arrows and shapes drawn over the chart; the later ones cover the earlier ones.</summary>
  public ChartNamedElementCollection<ChartAnnotation> Annotations => this.Notes.Items;

  /// <summary>Raised while the user drags an annotation, before it takes the new place; the arguments can be changed. The sender is the annotation.</summary>
  public event EventHandler<ChartAnnotationPositionChangingEventArgs>? AnnotationPositionChanging {
    add => this.Notes.Changing += value;
    remove => this.Notes.Changing -= value;
  }

  /// <summary>Raised when the user let go of an annotation at another place. The sender is the annotation.</summary>
  public event EventHandler? AnnotationPositionChanged {
    add => this.Notes.Changed += value;
    remove => this.Notes.Changed -= value;
  }

  /// <summary>Raised when the user selected an annotation or gave it up. The sender is the annotation.</summary>
  public event EventHandler? AnnotationSelectionChanged {
    add => this.Notes.SelectionChanged += value;
    remove => this.Notes.SelectionChanged -= value;
  }

  /// <summary>Raised when the placement of an annotation ended (<see cref="ChartAnnotation.BeginPlacement"/>). The sender is the annotation.</summary>
  public event EventHandler? AnnotationPlaced {
    add => this.Notes.Placed += value;
    remove => this.Notes.Placed -= value;
  }

  internal int Scaled(int logical) => this.Scale(logical);

  internal int ScaledOffset(int logical) => this.ScaleOffset(logical);

  /// <summary>The corner radius of a border skin in pixels.</summary>
  internal float SkinCorner => SkinRadius * (float)this.DpiScale;

  /// <summary>An annotation changed: only the annotations are laid out again.</summary>
  internal void AnnotationsChanged() {
    if (_notes is not { } notes)
      return;

    notes.IsStale = true;
    if (!_inLayout)
      this.Invalidate();
  }

  #region Layout

  private void LayoutAnnotations() {
    if (_notes is not { } notes)
      return;

    notes.IsStale = false;
    LabelObstacles? taken = null;
    foreach (var annotation in notes.Items.Items) {
      this.LayoutAnnotation(annotation, null, ref taken);
      if (taken is not null && annotation.IsPlaced && annotation.MovesBy is not null)
        taken.Add(annotation.Box);
    }
  }

  /// <summary>Moves a text that stands at an anchor off the labels and the texts before it, or out of sight, as DataVisualization does.</summary>
  private void MakeRoom(ChartAnnotation annotation, ChartSmartLabelStyle style, ref LabelObstacles? taken) {
    taken ??= new();
    var anchor = Point.Round(annotation.AnchorAt);
    var area = annotation.AnchorDataPoint?.Parent is ChartSeries series ? this.AreaOf(series) : (annotation.AxisX ?? annotation.AxisY)?.Parent as ChartArea;
    var plot = area?.Context.PlotArea;
    var box = annotation.Box;
    if (!LabelArranger.Collides(this, plot, style, box, false, area?.Context.Labels, taken))
      return;

    var offset = new SizeF((float)(annotation.AnchorOffsetX * this.Extent.Width / 100), (float)(annotation.AnchorOffsetY * this.Extent.Height / 100));
    if (LabelArranger.Move(this, plot, style, ref box, anchor, offset, Math.Max(0, Math.Max(offset.Width, offset.Height)), area?.Context.Labels, taken, out _, out _))
      annotation.Place = box;
    else if (style.IsOverlappedHidden)
      annotation.Place = new(float.NaN, float.NaN, annotation.Place.Width, annotation.Place.Height);
  }

  private void LayoutAnnotation(ChartAnnotation annotation, ChartAnnotation? group, ref LabelObstacles? taken) {
    annotation.Place = this.PlaceOf(annotation, group, out annotation.AnchorAt);
    annotation.CompletePlace();
    if (group is null && annotation.Visible && annotation.IsPlaced && annotation.MovesBy is { } style)
      this.MakeRoom(annotation, style, ref taken);
    if (!annotation.Visible || !annotation.IsPlaced)
      return;

    annotation.Shape(this);
    if (annotation is ChartAnnotationGroup inner)
      foreach (var child in inner.Annotations.Items)
        this.LayoutAnnotation(child, inner, ref taken);
  }

  /// <summary>
  /// Where an annotation goes in pixels, as DataVisualization's Annotation.GetRelativePosition finds it
  /// (THIRD-PARTY-NOTICE.DataVisualization.txt): everything becomes percent of the chart first.
  /// </summary>
  private RectangleF PlaceOf(ChartAnnotation annotation, ChartAnnotation? group, out PointF anchorAt) {
    var (across, down) = AxesOf(annotation);
    double scaleX = 1, scaleY = 1, groupX = 0, groupY = 0;
    if (group is not null) {
      // Places in a group are percent of it.
      (across, down) = (null, null);
      (groupX, groupY) = (group.Place.X * 100.0 / this.Extent.Width, group.Place.Y * 100.0 / this.Extent.Height);
      (scaleX, scaleY) = (group.Place.Width / (double)this.Extent.Width, group.Place.Height / (double)this.Extent.Height);
    }

    double anchorX = annotation.AnchorX, anchorY = annotation.AnchorY;
    if (across is not null)
      anchorX = this.PercentOf(across, anchorX);
    if (down is not null)
      anchorY = this.PercentOf(down, anchorY);
    var at = group is null && annotation.AnchorDataPoint is { } point ? this.PlaceOf(point) : null;
    if (at is { } drawn) {
      if (double.IsNaN(anchorX))
        anchorX = drawn.X * 100.0 / this.Extent.Width;
      if (double.IsNaN(anchorY))
        anchorY = drawn.Y * 100.0 / this.Extent.Height;
    }

    var fixedSize = annotation.IsSizeAlwaysRelative;
    double width = annotation.Width * scaleX, height = annotation.Height * scaleY;
    if (at is { } from && annotation.SecondPoint is { } second && this.PlaceOf(second) is { } to)
      (width, height, fixedSize) = ((to.X - from.X) * 100.0 / this.Extent.Width, (to.Y - from.Y) * 100.0 / this.Extent.Height, true);
    else if (double.IsNaN(width) || double.IsNaN(height)) {
      var content = annotation.ContentSize(this);
      if (double.IsNaN(width))
        (width, across) = (content.Width, fixedSize ? across : null);
      if (double.IsNaN(height))
        (height, down) = (content.Height, fixedSize ? down : null);
    }

    var (axisX, axisY) = group is null ? AxesOf(annotation) : default;
    double x = annotation.X, y = annotation.Y;
    x = double.IsNaN(x)
      ? Beside(axisX, anchorX, annotation.AnchorOffsetX, 2 - TextAnnotation.Horizontal(annotation.AnchorAlignment), ref width, fixedSize || across is null) * scaleX + groupX
      : At(axisX, x, ref width, fixedSize || across is null, scaleX, groupX);
    y = double.IsNaN(y)
      ? Beside(axisY, anchorY, annotation.AnchorOffsetY, 2 - TextAnnotation.Vertical(annotation.AnchorAlignment), ref height, fixedSize || down is null) * scaleY + groupY
      : At(axisY, y, ref height, fixedSize || down is null, scaleY, groupY);

    anchorAt = new((float)((anchorX * scaleX + groupX) * this.Extent.Width / 100), (float)((anchorY * scaleY + groupY) * this.Extent.Height / 100));
    return new((float)(x * this.Extent.Width / 100), (float)(y * this.Extent.Height / 100), (float)(width * this.Extent.Width / 100), (float)(height * this.Extent.Height / 100));

    double At(ChartAxis? axis, double value, ref double size, bool percent, double scale, double offset) {
      if (axis is null)
        return value * scale + offset;

      var start = this.PercentOf(axis, value);
      if (!percent)
        size = this.PercentOf(axis, value + size) - start;
      return start;
    }

    // 0 ends at the anchor, 1 has its middle there, 2 starts there.
    double Beside(ChartAxis? axis, double anchor, double offset, int side, ref double size, bool percent) {
      var start = side == 0 ? anchor - offset : anchor + offset;
      if (!percent && axis is not null)
        size = this.PercentOf(axis, this.ValueOf(axis, start) + size) - start;
      return double.IsNaN(size) || side == 2 ? start : start - (side == 0 ? size : size / 2);
    }
  }

  /// <summary>The axes whose values the level and the upright coordinates of an annotation are: its own, else those of its point.</summary>
  private static (ChartAxis? Across, ChartAxis? Down) AxesOf(ChartAnnotation annotation) {
    ChartAxis? across = null, down = null;
    Take(annotation.AxisX);
    Take(annotation.AxisY);
    if ((across is null || down is null) && annotation.AnchorDataPoint?.Parent is ChartSeries { Chart: { } chart } series && chart.AreaOf(series) is { Context.UsesAxes: true } area) {
      Take(area.XAxis);
      Take(series.YAxisType == ChartAxisType.Secondary ? area.Y2Axis : area.YAxis);
    }

    return (across, down);

    void Take(ChartAxis? axis) {
      if (axis?.Parent is not ChartArea { Context: { UsesAxes: true } context })
        return;

      if (axis.IsXAxis != context.IsHorizontal)
        across ??= axis;
      else
        down ??= axis;
    }
  }

  /// <summary>Where a value of an axis is, in percent of the chart.</summary>
  private double PercentOf(ChartAxis axis, double value) {
    if (double.IsNaN(value))
      return value;

    var context = ((ChartArea)axis.Parent!).Context;
    return PixelOf(context, axis, PlaceOf(context, axis, value)) * 100.0 / (axis.IsXAxis != context.IsHorizontal ? this.Extent.Width : this.Extent.Height);
  }

  /// <summary>The value of an axis at a place in percent of the chart.</summary>
  private double ValueOf(ChartAxis axis, double percent) {
    var context = ((ChartArea)axis.Parent!).Context;
    return axis.ValueAt(context, percent * (axis.IsXAxis != context.IsHorizontal ? this.Extent.Width : this.Extent.Height) / 100);
  }

  /// <summary>Where a data point is drawn: the end of its bar, the middle of its marker or slice.</summary>
  private Point? PlaceOf(ChartPoint point) {
    if (point.Parent is not ChartSeries series || this.AreaOf(series) is not { Visible: true, Context: { } context })
      return null;

    var index = series.Points.IndexOf(point);
    var geometry = series.Geometry;
    var box = Rectangle.Empty;
    for (var i = 0; i < geometry.HitCount && box.IsEmpty; ++i)
      if (geometry.HitPoints[i] == index)
        box = geometry.Hits[i];
    if (!context.UsesAxes)
      return box.IsEmpty ? null : OnScreen(context, series, new(box.X + box.Width / 2, box.Y + box.Height / 2));

    var value = context.YToPixel(point.Y, series.YAxisType);
    if (box.IsEmpty)
      return OnScreen(context, series, context.ToPixel(context.PlotX(series, index), point.Y, series.YAxisType));

    // A stacked bar does not end at its value, but at its far edge.
    return OnScreen(context, series, context.IsHorizontal
      ? new(value >= box.Left && value <= box.Right ? value : point.Y < 0 ? box.Left : box.Right, box.Y + box.Height / 2)
      : new(box.X + box.Width / 2, value >= box.Top && value <= box.Bottom ? value : point.Y < 0 ? box.Bottom : box.Top));
  }

  #endregion

  #region Painting

  private void PaintAnnotations(IGraphics g) {
    if (_notes is { } notes)
      foreach (var annotation in notes.Items.Items)
        this.PaintAnnotation(g, annotation);
  }

  internal void PaintAnnotation(IGraphics g, ChartAnnotation annotation) {
    if (!annotation.Visible || !annotation.IsPlaced)
      return;

    var clip = annotation.ClipToChartArea.Length > 0 ? this.AreaNamed(annotation.ClipToChartArea) : null;
    if (clip is not null)
      g.PushClip(clip.Context.PlotArea);
    annotation.Paint(g, this);
    if (clip is not null)
      g.PopClip();
    if (!annotation.IsSelected)
      return;

    for (var grip = AnnotationGrip.TopLeft; grip < AnnotationGrip.Anchor; ++grip)
      if (this.GripAt(annotation, grip) is { IsEmpty: false } box) {
        g.FillRectangle(Color.White, box);
        g.DrawRectangle(Color.DarkGray, box);
      }

    if (this.GripAt(annotation, AnnotationGrip.Anchor) is { IsEmpty: false } anchor) {
      g.FillEllipse(Color.White, anchor);
      g.DrawEllipse(Color.DarkGray, anchor);
    }

    if (annotation is PolylineAnnotation { AllowPathEditing: true } path)
      for (var i = 0; i < path.PathPoints.Count; ++i) {
        var box = this.PathGrip(path, i);
        g.FillRectangle(Color.White, box);
        g.DrawRectangle(Color.DarkGray, box);
      }
  }

  /// <summary>The square of a grip, or an empty one where the annotation has none.</summary>
  private Rectangle GripAt(ChartAnnotation annotation, AnnotationGrip grip) {
    var place = annotation.Place;
    if (grip == AnnotationGrip.Anchor)
      return annotation.HasAnchor && annotation.AllowAnchorMoving ? Around(annotation.AnchorAt) : Rectangle.Empty;
    if (annotation.IsLine)
      return grip switch {
        AnnotationGrip.TopLeft => Around(place.Location),
        AnnotationGrip.BottomRight => Around(new(place.Right, place.Bottom)),
        _ => Rectangle.Empty,
      };

    return Around(new(
      grip is AnnotationGrip.TopLeft or AnnotationGrip.Left or AnnotationGrip.BottomLeft ? place.X : grip is AnnotationGrip.Top or AnnotationGrip.Bottom ? place.X + place.Width / 2 : place.Right,
      grip is AnnotationGrip.TopLeft or AnnotationGrip.Top or AnnotationGrip.TopRight ? place.Y : grip is AnnotationGrip.Left or AnnotationGrip.Right ? place.Y + place.Height / 2 : place.Bottom));
  }

  private Rectangle Around(PointF at) {
    var size = this.Scale(6);
    return new((int)MathF.Round(at.X) - size / 2, (int)MathF.Round(at.Y) - size / 2, size, size);
  }

  private Rectangle PathGrip(PolylineAnnotation path, int index) {
    var point = path.PathPoints[index];
    return this.Around(new(path.Place.X + point.X * path.Place.Width / 100, path.Place.Y + point.Y * path.Place.Height / 100));
  }

  #endregion

  #region Mouse

  /// <summary>The annotation at a place, the uppermost first; a group stands for what is in it.</summary>
  private ChartAnnotation? AnnotationAt(Point location) {
    if (_notes?.Items.Items is { } items)
      for (var i = items.Count - 1; i >= 0; --i)
        if (items[i] is { Visible: true, IsPlaced: true } annotation && annotation.Covers(location)
            && (annotation.ClipToChartArea.Length == 0 || this.AreaNamed(annotation.ClipToChartArea) is not { } area || area.Context.PlotArea.Contains(location)))
          return annotation;
    return null;
  }

  internal void BeginAnnotationPlacement(ChartAnnotation annotation) => (this.Notes.Placing, this.Notes.PlacedFrom) = (annotation, null);

  internal void EndAnnotationPlacement(ChartAnnotation annotation) {
    if (_notes is not { } notes || notes.Placing != annotation)
      return;

    (notes.Placing, notes.PlacedFrom) = (null, null);
    notes.Placed?.Invoke(annotation, EventArgs.Empty);
  }

  /// <summary>A press on an annotation or a grip of one, or while one is placed; <see langword="true"/> when nothing else is to come of it.</summary>
  private bool PressAnnotation(Point location, MouseButtons button, KeyModifiers modifiers) {
    if (_notes is not { } notes)
      return false;

    this.EnsureLayout(null);
    if (notes.Placing is { } placing) {
      if (button == MouseButtons.Right)
        placing.EndPlacement();
      else if (button == MouseButtons.Left)
        this.StartPlacement(notes, placing, location);
      return true;
    }

    if (button != MouseButtons.Left)
      return false;

    var grip = AnnotationGrip.None;
    var annotation = this.GrippedAt(notes, location, ref grip) ?? this.AnnotationAt(location);
    var adds = (modifiers & (KeyModifiers.Control | KeyModifiers.Shift)) != 0;
    if (annotation is not { IsSelected: true } && !adds)
      foreach (var other in notes.Items.Items)
        if (other.IsSelected && other != annotation)
          this.SelectAnnotation(other, false);
    if (annotation is null)
      return false;

    if (!annotation.IsSelected && annotation.AllowSelecting)
      this.SelectAnnotation(annotation, true);
    else if (adds && annotation.IsSelected)
      this.SelectAnnotation(annotation, false);
    if (grip == AnnotationGrip.None && annotation.AllowMoving)
      grip = AnnotationGrip.Moving;
    if (grip != AnnotationGrip.None)
      (notes.Dragged, notes.Grip, notes.Grabbed, notes.StartPlace, notes.StartAnchor, notes.Moved) = (annotation, grip, location, annotation.Place, annotation.AnchorAt, false);

    // One the user can do nothing with lets the chart below it have the press.
    return annotation.AllowSelecting || grip != AnnotationGrip.None;
  }

  private void SelectAnnotation(ChartAnnotation annotation, bool selected) {
    annotation.IsSelected = selected;
    _notes!.SelectionChanged?.Invoke(annotation, EventArgs.Empty);
  }

  /// <summary>The selected annotation with a grip in use at a place.</summary>
  private ChartAnnotation? GrippedAt(AnnotationState notes, Point location, ref AnnotationGrip grip) {
    foreach (var annotation in notes.Items.Items) {
      if (!annotation.IsSelected || !annotation.Visible || !annotation.IsPlaced)
        continue;

      if (annotation is PolylineAnnotation { AllowPathEditing: true } path)
        for (var i = 0; i < path.PathPoints.Count; ++i)
          if (this.PathGrip(path, i).Contains(location)) {
            (grip, notes.PathIndex) = (AnnotationGrip.PathPoint, i);
            return annotation;
          }

      for (var at = annotation.AllowResizing ? AnnotationGrip.TopLeft : AnnotationGrip.Anchor; at <= AnnotationGrip.Anchor; ++at)
        if (this.GripAt(annotation, at).Contains(location)) {
          grip = at;
          return annotation;
        }
    }

    return null;
  }

  /// <summary>Goes on with a drag or a placement; <see langword="true"/> while one is under way.</summary>
  private bool DragAnnotation(Point location) {
    if (_notes is not { } notes)
      return false;

    if (notes.Placing is { } placing) {
      if (notes.PlacedFrom is { } start)
        this.GoOnPlacing(notes, placing, start, location);
      return true;
    }

    if (notes.Dragged is not { } annotation)
      return false;

    float dx = location.X - notes.Grabbed.X, dy = location.Y - notes.Grabbed.Y;
    if (dx == 0 && dy == 0 && !notes.Moved)
      return true;

    notes.Moved = true;
    if (notes.Grip == AnnotationGrip.PathPoint) {
      var path = (PolylineAnnotation)annotation;
      if (path.Place is { Width: not 0, Height: not 0 } box && notes.PathIndex < path.PathPoints.Count) {
        var point = path.PathPoints[notes.PathIndex];
        (point.X, point.Y) = ((location.X - box.X) * 100 / box.Width, (location.Y - box.Y) * 100 / box.Height);
      }

      return true;
    }

    var place = notes.StartPlace;
    var anchor = notes.StartAnchor;
    switch (notes.Grip) {
      case AnnotationGrip.Moving:
        place.Offset(dx, dy);
        break;
      case AnnotationGrip.Anchor:
        anchor = new(anchor.X + dx, anchor.Y + dy);
        break;
      default:
        if (notes.Grip is AnnotationGrip.TopLeft or AnnotationGrip.Left or AnnotationGrip.BottomLeft)
          (place.X, place.Width) = (place.X + dx, place.Width - dx);
        if (notes.Grip is AnnotationGrip.TopRight or AnnotationGrip.Right or AnnotationGrip.BottomRight)
          place.Width += dx;
        if (notes.Grip is AnnotationGrip.TopLeft or AnnotationGrip.Top or AnnotationGrip.TopRight)
          (place.Y, place.Height) = (place.Y + dy, place.Height - dy);
        if (notes.Grip is AnnotationGrip.BottomLeft or AnnotationGrip.Bottom or AnnotationGrip.BottomRight)
          place.Height += dy;
        break;
    }

    // What the annotation leaves to its content and its anchor stays so.
    if (notes.Grip == AnnotationGrip.Moving) {
      if (double.IsNaN(annotation.Width))
        place.Width = float.NaN;
      if (double.IsNaN(annotation.Height))
        place.Height = float.NaN;
    }

    if (notes.Grip == AnnotationGrip.Anchor) {
      if (double.IsNaN(annotation.X))
        place.X = float.NaN;
      if (double.IsNaN(annotation.Y))
        place.Y = float.NaN;
      if (double.IsNaN(annotation.Width))
        place.Width = float.NaN;
      if (double.IsNaN(annotation.Height))
        place.Height = float.NaN;
    } else if (double.IsNaN(annotation.AnchorX) || double.IsNaN(annotation.AnchorY))
      anchor = new(float.NaN, float.NaN);
    this.Put(annotation, place, anchor, true);
    return true;
  }

  /// <summary>The end of a drag or a placement; <see langword="true"/> when there was one.</summary>
  private bool ReleaseAnnotation(Point location, MouseButtons button) {
    if (_notes is not { } notes || button != MouseButtons.Left)
      return false;

    notes.IsDrawing = false;
    if (notes.Placing is { } placing) {
      if (notes.PlacedFrom is { } start && placing is not PolylineAnnotation) {
        this.GoOnPlacing(notes, placing, start, location);
        placing.EndPlacement();
      }

      return true;
    }

    if (notes.Dragged is not { } annotation)
      return false;

    notes.Dragged = null;
    if (notes.Moved)
      notes.Changed?.Invoke(annotation, EventArgs.Empty);
    return true;
  }

  private void StartPlacement(AnnotationState notes, ChartAnnotation annotation, Point location) {
    if (annotation.ClipToChartArea.Length > 0 && this.AreaNamed(annotation.ClipToChartArea) is { } area && !area.Context.PlotArea.Contains(location))
      return;

    if (annotation is PolylineAnnotation path) {
      // Its points are taken in percent of the chart; the end of the placement fits the place to them.
      if (notes.PlacedFrom is null) {
        path.PathPoints.Clear();
        this.Put(path, new(Point.Empty, this.Extent), new(float.NaN, float.NaN), false);
      }

      this.AddPathPoint(path, location, notes.PlacedFrom is null);
    } else if (annotation.AllowAnchorMoving && !annotation.AllowMoving)
      this.Put(annotation, new(float.NaN, float.NaN, float.NaN, float.NaN), location, true);
    else
      this.Put(annotation, new(location.X, location.Y, float.NaN, float.NaN), new(float.NaN, float.NaN), true);
    (notes.PlacedFrom, notes.IsDrawing) = (location, true);
  }

  private void AddPathPoint(PolylineAnnotation path, Point location, bool first)
    => path.PathPoints.Add(new(location.X * 100f / this.Extent.Width, location.Y * 100f / this.Extent.Height, first ? (byte)0 : (byte)1));

  private void GoOnPlacing(AnnotationState notes, ChartAnnotation annotation, Point start, Point location) {
    if (annotation is PolylineAnnotation path) {
      if (path.IsFreeDrawPlacement && notes.IsDrawing && location != start) {
        this.AddPathPoint(path, location, false);
        notes.PlacedFrom = location;
      }

      return;
    }

    // Without AllowResizing the content keeps its size, unless the annotation would have none.
    if (location != start && (annotation.AllowResizing || annotation is not TextAnnotation && double.IsNaN(annotation.Width)))
      this.Put(annotation, new(start.X, start.Y, location.X - start.X, location.Y - start.Y), new(float.NaN, float.NaN), true);
  }

  /// <summary>Gives an annotation a place in pixels, in the units it has; <see cref="float.NaN"/> leaves a coordinate to the anchor or the content.</summary>
  internal void Put(ChartAnnotation annotation, RectangleF place, PointF anchor, bool byUser) {
    var (across, down) = AxesOf(annotation);
    double x = At(across, place.X, this.Extent.Width), y = At(down, place.Y, this.Extent.Height);
    double width = place.Width * 100.0 / this.Extent.Width, height = place.Height * 100.0 / this.Extent.Height;
    if (!annotation.IsSizeAlwaysRelative) {
      if (across is not null)
        width = float.IsNaN(place.Width) ? double.NaN : At(across, place.Right, this.Extent.Width) - x;
      if (down is not null)
        height = float.IsNaN(place.Height) ? double.NaN : At(down, place.Bottom, this.Extent.Height) - y;
    }

    double anchorX = At(across, anchor.X, this.Extent.Width), anchorY = At(down, anchor.Y, this.Extent.Height);
    if (byUser && _notes?.Changing is { } changing) {
      var args = new ChartAnnotationPositionChangingEventArgs(annotation) {
        NewLocationX = x, NewLocationY = y, NewSizeWidth = width, NewSizeHeight = height, NewAnchorLocationX = anchorX, NewAnchorLocationY = anchorY,
      };
      changing(annotation, args);
      (x, y, width, height, anchorX, anchorY) = (args.NewLocationX, args.NewLocationY, args.NewSizeWidth, args.NewSizeHeight, args.NewAnchorLocationX, args.NewAnchorLocationY);
    }

    (annotation.X, annotation.Y, annotation.Width, annotation.Height, annotation.AnchorX, annotation.AnchorY) = (x, y, width, height, anchorX, anchorY);

    double At(ChartAxis? axis, float pixel, int extent)
      => float.IsNaN(pixel) ? double.NaN : axis is null ? pixel * 100.0 / extent : axis.ValueAt(((ChartArea)axis.Parent!).Context, pixel);
  }

  #endregion
}
