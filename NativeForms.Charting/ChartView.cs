using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How far a view of an axis is scrolled.</summary>
public enum ChartScrollType : byte {
  /// <summary>A step back.</summary>
  SmallDecrement,

  /// <summary>A step forward.</summary>
  SmallIncrement,

  /// <summary>A view back.</summary>
  LargeDecrement,

  /// <summary>A view forward.</summary>
  LargeIncrement,

  /// <summary>To the start of the axis.</summary>
  First,

  /// <summary>To the end of the axis.</summary>
  Last,
}

/// <summary>The buttons of an axis' scroll bar.</summary>
[Flags]
public enum ChartScrollBarButtons : byte {
  /// <summary>None: the thumb alone.</summary>
  None = 0,

  /// <summary>The arrows at its ends.</summary>
  SmallScroll = 1,

  /// <summary>The one that leaves the last zoom.</summary>
  ResetZoom = 2,

  /// <summary>All of them.</summary>
  All = SmallScroll | ResetZoom,
}

/// <summary>A part of an axis' scroll bar.</summary>
public enum ChartScrollBarPart : byte {
  /// <summary>The thumb.</summary>
  ThumbTracker,

  /// <summary>The arrow a step back.</summary>
  SmallDecrement,

  /// <summary>The arrow a step forward.</summary>
  SmallIncrement,

  /// <summary>The track before the thumb.</summary>
  LargeDecrement,

  /// <summary>The track behind the thumb.</summary>
  LargeIncrement,

  /// <summary>The button that leaves the last zoom.</summary>
  ZoomReset,
}

/// <summary>
/// The part of an axis that is shown (<see cref="ChartAxis.ScaleView"/>): from <see cref="Position"/> on, <see cref="Size"/>
/// long. The user zooms by drawing a range with a <see cref="ChartCursor"/> and moves the view with the axis' scroll bar.
/// Categories and indexed points count from 1.
/// </summary>
public sealed class ChartScaleView : ChartElement {
  private readonly ChartAxis _axis;
  private List<(double Position, double Size, ChartIntervalType Type)>? _before;

  internal ChartScaleView(ChartAxis axis) => this.Parent = _axis = axis;

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
    (_axis.Parent as ChartArea)?.ShareView(_axis);
  }

  /// <summary>Where the view starts; <see cref="double.NaN"/> (the default) at the start of the axis.</summary>
  public double Position {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>How long the view is, in <see cref="SizeType"/>; <see cref="double.NaN"/> (the default) shows the whole axis.</summary>
  public double Size {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The unit of <see cref="Size"/>.</summary>
  public ChartIntervalType SizeType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The shortest view; <see cref="double.NaN"/> (the default) for none.</summary>
  public double MinSize {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The unit of <see cref="MinSize"/>.</summary>
  public ChartIntervalType MinSizeType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How far a click on an arrow moves the view; <see cref="double.NaN"/> (the default) by the distance of the axis' labels.</summary>
  public double SmallScrollSize { get; set; } = double.NaN;

  /// <summary>The unit of <see cref="SmallScrollSize"/>.</summary>
  public ChartIntervalType SmallScrollSizeType { get; set; }

  /// <summary>The least a click on an arrow moves the view while <see cref="SmallScrollSize"/> is automatic; <see cref="double.NaN"/> for none.</summary>
  public double SmallScrollMinSize { get; set; } = double.NaN;

  /// <summary>The unit of <see cref="SmallScrollMinSize"/>.</summary>
  public ChartIntervalType SmallScrollMinSizeType { get; set; }

  /// <summary>Whether a range drawn by the user zooms the axis.</summary>
  public bool Zoomable { get; set; } = true;

  /// <summary>Whether only a part of the axis is to be shown.</summary>
  public bool IsZoomed => this.Size > 0;

  /// <summary>The lowest value shown.</summary>
  public double ViewMinimum => _axis.Laid is { } layout ? layout.ViewStart : double.NaN;

  /// <summary>The highest value shown.</summary>
  public double ViewMaximum => _axis.Laid is { } layout ? layout.ViewEnd : double.NaN;

  /// <summary>Shows the part between two values.</summary>
  public void Zoom(double viewStart, double viewEnd) => this.Zoom(Math.Min(viewStart, viewEnd), Math.Abs(viewEnd - viewStart), ChartIntervalType.Number, false);

  /// <summary>Shows a part of a length; with <paramref name="saveState"/> <see cref="ZoomReset(int)"/> comes back to the present one.</summary>
  public void Zoom(double position, double size, ChartIntervalType sizeType, bool saveState = false) {
    if (saveState)
      (_before ??= []).Add((this.Position, this.Size, this.SizeType));
    (this.Position, this.Size, this.SizeType) = (position, size, sizeType);
  }

  /// <summary>Leaves the last zoom.</summary>
  public void ZoomReset() => this.ZoomReset(1);

  /// <summary>Leaves the last <paramref name="numberOfViews"/> zooms; 0 shows the whole axis.</summary>
  public void ZoomReset(int numberOfViews) {
    var view = (Position: double.NaN, Size: double.NaN, Type: ChartIntervalType.Auto);
    if (numberOfViews > 0 && _before is { Count: > 0 } saved) {
      var at = Math.Max(0, saved.Count - numberOfViews);
      if (numberOfViews <= saved.Count)
        view = saved[at];
      saved.RemoveRange(at, saved.Count - at);
    } else
      _before?.Clear();

    (this.Position, this.Size, this.SizeType) = view;
  }

  /// <summary>Moves the view to a value, as far as the axis goes.</summary>
  public void Scroll(double newPosition) => this.Position = this.Limited(newPosition);

  /// <summary>Moves the view by a step, by its own length or to an end of the axis.</summary>
  public void Scroll(ChartScrollType scrollType) => this.Position = this.Target(scrollType);

  /// <summary>Where a scroll leads.</summary>
  internal double Target(ChartScrollType scrollType) {
    if (_axis.Laid is not { } layout)
      return this.Position;

    var start = layout.ViewStart;
    return this.Limited(scrollType switch {
      ChartScrollType.SmallDecrement => start - this.Step(layout, start),
      ChartScrollType.SmallIncrement => start + this.Step(layout, start),
      ChartScrollType.LargeDecrement => start - (layout.ViewEnd - start),
      ChartScrollType.LargeIncrement => layout.ViewEnd,
      ChartScrollType.First => layout.First,
      _ => layout.Last,
    });
  }

  private double Step(AxisLayout layout, double at) {
    if (this.SmallScrollSize > 0)
      return ChartIntervals.Step(at, this.SmallScrollSize, this.SmallScrollSizeType);

    var step = Math.Abs(ChartIntervals.Step(at, layout.Interval, layout.IntervalType));
    return this.SmallScrollMinSize > 0 ? Math.Max(step, ChartIntervals.Step(at, this.SmallScrollMinSize, this.SmallScrollMinSizeType)) : step;
  }

  internal double Limited(double position)
    => _axis.Laid is { } layout && !double.IsNaN(position) ? Math.Max(layout.First, Math.Min(position, layout.Last - (layout.ViewEnd - layout.ViewStart))) : position;
}

/// <summary>The scroll bar an axis has while it shows only a part of itself (<see cref="ChartAxis.ScrollBar"/>).</summary>
public sealed class ChartScrollBar : ChartElement {
  internal ChartScrollBar(ChartAxis axis) => this.Parent = this.Axis = axis;

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>The axis it scrolls.</summary>
  public ChartAxis Axis { get; }

  /// <summary>The area of the axis.</summary>
  public ChartArea? ChartArea => this.Axis.Parent as ChartArea;

  /// <summary>Whether it is shown while the axis is zoomed.</summary>
  public bool Enabled {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Whether it is shown now.</summary>
  public bool IsVisible => this.Axis.Laid is not null && !this.Bounds.IsEmpty;

  /// <summary>Whether it lies between the plot and the labels, or beyond the labels at the edge of the area.</summary>
  public bool IsPositionedInside {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>How thick it is, 5 to 20 pixels at 96 dpi.</summary>
  public double Size {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Clamp(value, 5, 20) : 14);
  } = 14;

  /// <summary>Its buttons.</summary>
  public ChartScrollBarButtons ButtonStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartScrollBarButtons.All;

  /// <summary>The colour of the track; <see cref="Color.Empty"/> takes the theme's.</summary>
  public Color BackColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the buttons and the thumb; <see cref="Color.Empty"/> takes the theme's.</summary>
  public Color ButtonColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of its lines and arrows; <see cref="Color.Empty"/> takes the theme's.</summary>
  public Color LineColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where the last layout pass put it.</summary>
  internal Rectangle Bounds { get; set; }

  /// <summary>Whether low values are at the right or the bottom end.</summary>
  internal bool LowAtEnd { get; set; }

  internal bool IsLevel => this.Axis.Layout.Edge is AxisEdge.Bottom or AxisEdge.Top;

  private int Length => this.IsLevel ? this.Bounds.Width : this.Bounds.Height;

  private int Button => Math.Min(this.IsLevel ? this.Bounds.Height : this.Bounds.Width, this.Length / 4);

  private int ButtonsBefore => ((this.ButtonStyle & ChartScrollBarButtons.ResetZoom) != 0 ? this.Button : 0) + this.ButtonsBehind;

  private int ButtonsBehind => (this.ButtonStyle & ChartScrollBarButtons.SmallScroll) != 0 ? this.Button : 0;

  private int Track => Math.Max(1, this.Length - this.ButtonsBefore - this.ButtonsBehind);

  private double Range => this.Axis.Layout.Last - this.Axis.Layout.First;

  private double Shown => this.Axis.Layout.ViewEnd - this.Axis.Layout.ViewStart;

  private int Thumb => Math.Clamp((int)Math.Round(this.Track * this.Shown / this.Range), Math.Min(this.Button, this.Track), this.Track);

  private int ThumbAt => this.Range > this.Shown ? (int)Math.Round((this.Track - this.Thumb) * (this.Axis.Layout.ViewStart - this.Axis.Layout.First) / (this.Range - this.Shown)) : 0;

  /// <summary>The place of a part; empty when it has none.</summary>
  internal Rectangle Part(ChartScrollBarPart part) {
    int before = this.ButtonsBefore, behind = this.ButtonsBehind, thumb = this.Thumb, at = this.ThumbAt;
    return part switch {
      ChartScrollBarPart.ZoomReset => Along(0, before - behind),
      ChartScrollBarPart.SmallDecrement => Along(before - behind, behind),
      ChartScrollBarPart.LargeDecrement => Along(before, at),
      ChartScrollBarPart.ThumbTracker => Along(before + at, thumb),
      ChartScrollBarPart.LargeIncrement => Along(before + at + thumb, this.Track - at - thumb),
      _ => Along(this.Length - behind, behind),
    };

    // From the end with the low values.
    Rectangle Along(int start, int length) {
      if (length <= 0)
        return Rectangle.Empty;

      if (this.LowAtEnd)
        start = this.Length - start - length;
      return this.IsLevel ? new(this.Bounds.X + start, this.Bounds.Y, length, this.Bounds.Height) : new(this.Bounds.X, this.Bounds.Y + start, this.Bounds.Width, length);
    }
  }

  /// <summary>The part at a point of the bar.</summary>
  internal ChartScrollBarPart PartAt(Point point) {
    for (var part = ChartScrollBarPart.ThumbTracker; part < ChartScrollBarPart.ZoomReset; ++part)
      if (this.Part(part).Contains(point))
        return part;
    return ChartScrollBarPart.ZoomReset;
  }

  /// <summary>The position of the view when the thumb is dragged by some pixels from where it was.</summary>
  internal double Dragged(double from, int pixels)
    => this.Track > this.Thumb ? from + (this.LowAtEnd ? -pixels : pixels) * (this.Range - this.Shown) / (this.Track - this.Thumb) : from;
}

/// <summary>
/// A line across the plot at a value the user picks, and a range the user draws (<see cref="ChartArea.CursorX"/>,
/// <see cref="ChartArea.CursorY"/>). The range zooms the axis when its <see cref="ChartScaleView.Zoomable"/> says so.
/// </summary>
public sealed class ChartCursor : ChartElement {
  private readonly ChartArea _area;

  internal ChartCursor(ChartArea area, bool isX) => (this.Parent, _area, this.IsX) = (area, area, isX);

  internal bool IsX { get; }

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Repaint();
    _area.ShareCursor(this);
  }

  /// <summary>Which of the area's axes the cursor belongs to.</summary>
  public ChartAxisType AxisType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The axis the cursor belongs to.</summary>
  internal ChartAxis Axis => this.IsX ? this.AxisType == ChartAxisType.Secondary && _area.SecondX is { Layout.Shown: true } second ? second : _area.XAxis : this.AxisType == ChartAxisType.Secondary && _area.Y2Axis.Layout.Shown ? _area.Y2Axis : _area.YAxis;

  /// <summary>Whether a click moves the line.</summary>
  public bool IsUserEnabled { get; set; }

  /// <summary>Whether dragging draws a range.</summary>
  public bool IsUserSelectionEnabled { get; set; }

  /// <summary>Whether a view scrolls while a range is drawn beyond it.</summary>
  public bool AutoScroll { get; set; } = true;

  /// <summary>Where the line is; <see cref="double.NaN"/> (the default) shows none.</summary>
  public double Position {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>Where the range starts; <see cref="double.NaN"/> (the default) shows none.</summary>
  public double SelectionStart {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>Where the range ends.</summary>
  public double SelectionEnd {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The colour of the line.</summary>
  public Color LineColor {
    get => field;
    set => this.Set(ref field, value);
  } = Color.Red;

  /// <summary>The width of the line in pixels at 96 dpi.</summary>
  public int LineWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  } = 1;

  /// <summary>How the line is broken.</summary>
  public ChartLineStyle LineDashStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the range; one without transparency is drawn half transparent.</summary>
  public Color SelectionColor {
    get => field;
    set => this.Set(ref field, value);
  } = Color.LightGray;

  /// <summary>The distance of the values the user can pick; 0 for any.</summary>
  public double Interval { get; set; } = 1;

  /// <summary>The unit of <see cref="Interval"/>.</summary>
  public ChartIntervalType IntervalType { get; set; }

  /// <summary>How far the values the user can pick are moved.</summary>
  public double IntervalOffset { get; set; }

  /// <summary>The unit of <see cref="IntervalOffset"/>.</summary>
  public ChartIntervalType IntervalOffsetType { get; set; }

  /// <summary>Moves the line to the nearest value that can be picked.</summary>
  public void SetCursorPosition(double newPosition) => this.Position = this.Rounded(newPosition);

  /// <summary>Marks the range between the nearest values that can be picked.</summary>
  public void SetSelectionPosition(double newStart, double newEnd) => (this.SelectionStart, this.SelectionEnd) = (this.Rounded(newStart), this.Rounded(newEnd));

  /// <summary>Moves the line to a point of the chart; one beyond the plot is taken only with <paramref name="roundToBoundary"/>, as its edge.</summary>
  public void SetCursorPixelPosition(PointF point, bool roundToBoundary) {
    if (this.ValueAt(point, roundToBoundary) is { } value)
      this.SetCursorPosition(value);
  }

  /// <summary>Marks the range between two points of the chart; those beyond the plot are taken only with <paramref name="roundToBoundary"/>, as its edges.</summary>
  public void SetSelectionPixelPosition(PointF startPoint, PointF endPoint, bool roundToBoundary) {
    if (this.ValueAt(startPoint, roundToBoundary) is { } start && this.ValueAt(endPoint, roundToBoundary) is { } end)
      this.SetSelectionPosition(start, end);
  }

  internal double? ValueAt(PointF point, bool roundToBoundary) {
    if (this.Axis.Laid is not { Shown: true } layout)
      return null;

    var plot = _area.Context.PlotArea;
    var level = layout.Edge is AxisEdge.Bottom or AxisEdge.Top;
    float at = level ? point.X : point.Y, low = level ? plot.Left : plot.Top, high = level ? plot.Right : plot.Bottom;
    if (at < low || at > high) {
      if (!roundToBoundary)
        return null;
      at = Math.Clamp(at, low, high);
    }

    return Math.Clamp(this.Axis.ValueAt(_area.Context, at), layout.ViewStart, layout.ViewEnd);
  }

  /// <summary>The nearest value that can be picked.</summary>
  internal double Rounded(double value) {
    if (!(this.Interval > 0) || double.IsNaN(value))
      return value;

    var offset = double.IsFinite(this.IntervalOffset) ? this.IntervalOffset : 0;
    if (!ChartIntervals.IsDate(this.IntervalType) || !ChartIntervals.Holds(value))
      return Math.Round((value - offset) / this.Interval) * this.Interval + offset;

    var start = ChartIntervals.Align(value, this.Interval, this.IntervalType);
    start += ChartIntervals.Step(start, offset, ChartIntervals.IsDate(this.IntervalOffsetType) ? this.IntervalOffsetType : this.IntervalType);
    if (start > value)
      start -= ChartIntervals.Step(start, this.Interval, this.IntervalType);
    var next = start + ChartIntervals.Step(start, this.Interval, this.IntervalType);
    return next - value < value - start ? next : start;
  }
}

/// <summary>A view of an axis the user changes or has changed.</summary>
public sealed class ChartViewEventArgs(ChartAxis axis, double newPosition, double newSize, ChartIntervalType newSizeType) : EventArgs {
  /// <summary>The axis.</summary>
  public ChartAxis Axis { get; } = axis;

  /// <summary>The area of the axis.</summary>
  public ChartArea? ChartArea => this.Axis.Parent as ChartArea;

  /// <summary>Where the view starts; it can be changed before the view does, <see cref="double.NaN"/> keeps the present one.</summary>
  public double NewPosition { get; set; } = newPosition;

  /// <summary>How long the view is; it can be changed before the view does.</summary>
  public double NewSize { get; set; } = newSize;

  /// <summary>The unit of <see cref="NewSize"/>.</summary>
  public ChartIntervalType NewSizeType { get; set; } = newSizeType;
}

/// <summary>A cursor or a range the user moves or has moved.</summary>
public sealed class ChartCursorEventArgs(ChartArea chartArea, ChartAxis axis, double newPosition, double newSelectionStart, double newSelectionEnd) : EventArgs {
  /// <summary>The area.</summary>
  public ChartArea ChartArea { get; } = chartArea;

  /// <summary>The axis of the cursor.</summary>
  public ChartAxis Axis { get; } = axis;

  /// <summary>Where the line is; it can be changed before the line moves.</summary>
  public double NewPosition { get; set; } = newPosition;

  /// <summary>Where the range starts; it can be changed before the range does.</summary>
  public double NewSelectionStart { get; set; } = newSelectionStart;

  /// <summary>Where the range ends; it can be changed before the range does.</summary>
  public double NewSelectionEnd { get; set; } = newSelectionEnd;
}

/// <summary>A part of an axis' scroll bar the user pressed.</summary>
public sealed class ChartScrollBarEventArgs(ChartAxis axis, int mousePositionX, int mousePositionY, ChartScrollBarPart buttonType) : EventArgs {
  /// <summary>The axis.</summary>
  public ChartAxis Axis { get; } = axis;

  /// <summary>The area of the axis.</summary>
  public ChartArea? ChartArea => this.Axis.Parent as ChartArea;

  /// <summary>The pointer's place in the chart.</summary>
  public int MousePositionX { get; } = mousePositionX;

  /// <summary>The pointer's place in the chart.</summary>
  public int MousePositionY { get; } = mousePositionY;

  /// <summary>The part.</summary>
  public ChartScrollBarPart ButtonType { get; } = buttonType;

  /// <summary>Set to keep the bar from doing what it does.</summary>
  public bool IsHandled { get; set; }
}
