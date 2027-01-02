using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

// The part of an axis that is shown, its scroll bar, and the cursors that pick a value or a range.
public partial class Chart {
  /// <summary>What a chart has only while someone listens to its views and cursors, or a drag is under way.</summary>
  private sealed class ViewState {
    public EventHandler<ChartViewEventArgs>? ViewChanging, ViewChanged;
    public EventHandler<ChartCursorEventArgs>? PositionChanging, PositionChanged, RangeChanging, RangeChanged;
    public EventHandler<ChartScrollBarEventArgs>? BarClicked;

    /// <summary>The bar whose thumb is dragged, from which position of the view and from where.</summary>
    public ChartScrollBar? Bar;
    public double From;
    public Point Grabbed;

    /// <summary>The area a range is drawn in, and whether the pointer moved since it was pressed.</summary>
    public ChartArea? Drawn;
    public double StartX, StartY;
  }

  private ViewState? _view;

  private ViewState View => _view ??= new();

  /// <summary>Raised before the user scrolls or zooms an axis; the arguments can be changed.</summary>
  public event EventHandler<ChartViewEventArgs>? AxisViewChanging {
    add => this.View.ViewChanging += value;
    remove => this.View.ViewChanging -= value;
  }

  /// <summary>Raised when the user scrolled or zoomed an axis.</summary>
  public event EventHandler<ChartViewEventArgs>? AxisViewChanged {
    add => this.View.ViewChanged += value;
    remove => this.View.ViewChanged -= value;
  }

  /// <summary>Raised when a part of an axis' scroll bar is pressed.</summary>
  public event EventHandler<ChartScrollBarEventArgs>? AxisScrollBarClicked {
    add => this.View.BarClicked += value;
    remove => this.View.BarClicked -= value;
  }

  /// <summary>Raised before the user moves the line of a cursor; the arguments can be changed.</summary>
  public event EventHandler<ChartCursorEventArgs>? CursorPositionChanging {
    add => this.View.PositionChanging += value;
    remove => this.View.PositionChanging -= value;
  }

  /// <summary>Raised when the user moved the line of a cursor and let the button go.</summary>
  public event EventHandler<ChartCursorEventArgs>? CursorPositionChanged {
    add => this.View.PositionChanged += value;
    remove => this.View.PositionChanged -= value;
  }

  /// <summary>Raised before the range the user draws changes; the arguments can be changed.</summary>
  public event EventHandler<ChartCursorEventArgs>? SelectionRangeChanging {
    add => this.View.RangeChanging += value;
    remove => this.View.RangeChanging -= value;
  }

  /// <summary>Raised when the user has drawn a range.</summary>
  public event EventHandler<ChartCursorEventArgs>? SelectionRangeChanged {
    add => this.View.RangeChanged += value;
    remove => this.View.RangeChanged -= value;
  }

  /// <summary>The layout of an axis, brought up to date.</summary>
  internal AxisLayout Laid(ChartAxis axis) {
    if (!_inLayout)
      this.EnsureLayout(null);
    return axis.Layout;
  }

  #region Layout

  /// <summary>Limits the ranges of the axes to what their views show.</summary>
  private static void ApplyViews(ChartRenderContext context) {
    var area = context.Area!;
    context.Turn(false);
    (context.XMin, context.XMax) = ApplyView(context, area.XAxis, context.XMin, context.XMax);
    if (context.SplitsX) {
      context.Turn(true);
      (context.XMin, context.XMax) = ApplyView(context, area.X2Axis, context.XMin, context.XMax);
    }

    (context.YMin, context.YMax) = ApplyView(context, area.YAxis, context.YMin, context.YMax);
    (context.Y2Min, context.Y2Max) = ApplyView(context, area.Y2Axis, context.Y2Min, context.Y2Max);
    context.IsZoomed = area.XAxis.Layout.Zoomed || area.YAxis.Layout.Zoomed || area.Y2Axis.Layout.Zoomed || area.SecondX is { Layout.Zoomed: true };
  }

  private static (double Min, double Max) ApplyView(ChartRenderContext context, ChartAxis axis, double min, double max) {
    var layout = axis.Layout;
    layout.Zoomed = false;
    var categories = axis.IsXAxis && context.IsCategorical;
    // The values without the half category or point at each end.
    var margin = categories || axis.IsXAxis && context.AllIndexed && axis.IsMarginVisible && axis.AutoMinimum && axis.AutoMaximum && max - min > 1 ? 0.5 : 0;
    (layout.First, layout.Last) = categories ? (context.ValueOfSlot(0), context.ValueOfSlot(context.CategoryCount - 1)) : (min + margin, max - margin);
    (layout.ViewStart, layout.ViewEnd) = (layout.First, layout.Last);
    if (axis.View is not { IsZoomed: true } view || layout.Last <= layout.First)
      return (min, max);

    var start = double.IsNaN(view.Position) ? layout.First : Math.Clamp(view.Position, layout.First, layout.Last);
    var length = ChartIntervals.Step(start, view.Size, view.SizeType);
    if (view.MinSize > 0)
      length = Math.Max(length, ChartIntervals.Step(start, view.MinSize, view.MinSizeType));
    length = Math.Max(length, (layout.Last - layout.First) * 1e-6);
    if (start + length > layout.Last)
      start = Math.Max(layout.First, layout.Last - length);
    var end = Math.Min(layout.Last, start + length);
    if (start <= layout.First && end >= layout.Last)
      return (min, max);

    layout.Zoomed = true;
    (layout.ViewStart, layout.ViewEnd) = (start, end);
    if (!(axis.Interval > 0) && !categories && axis.ScaleType != ChartScaleType.Logarithmic) {
      if (!ChartIntervals.IsDate(layout.IntervalType))
        layout.Interval = ChartAxis.CalculateNiceBounds(start, end).Interval;
      else if (ChartIntervals.IsDate(axis.IntervalType))
        layout.Interval = ChartIntervals.SizeFor(start, end, axis.IntervalType);
      else
        (layout.Interval, layout.IntervalType) = ChartIntervals.Automatic(start, end, layout.ValueType == ChartValueType.Date);
    }

    return categories ? (context.SlotOfValue(start) - margin, context.SlotOfValue(end) + margin) : (start - margin, end + margin);
  }

  /// <summary>How thick the scroll bar of an axis is on one of its two sides of the labels.</summary>
  private int BarRoom(ChartAxis axis, bool inside)
    => axis.Parent is not ChartArea { Style3D.Enable3D: true } && axis.Layout is { Zoomed: true, Shown: true } && axis.ScrollBar is { Enabled: true } bar && bar.IsPositionedInside == inside ? this.Scale((int)Math.Round(bar.Size)) : 0;

  /// <summary>Takes the room of the scroll bars beyond the labels from an area.</summary>
  private Rectangle WithoutBars(Rectangle bounds, ChartArea area) {
    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX])
      if (axis is not null && this.BarRoom(axis, false) is > 0 and var room)
        bounds = axis.Layout.Edge switch {
          AxisEdge.Left => Shrink(bounds, left: room),
          AxisEdge.Right => Shrink(bounds, right: room),
          AxisEdge.Top => Shrink(bounds, top: room),
          _ => Shrink(bounds, bottom: room),
        };
    return bounds;
  }

  private void PlaceBars(ChartRenderContext context) {
    var (plot, area) = (context.PlotArea, context.Area!);
    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX]) {
      if (axis is null)
        continue;

      int inside = this.BarRoom(axis, true), room = inside + this.BarRoom(axis, false);
      if (room == 0) {
        axis.Bar?.Bounds = Rectangle.Empty;
        continue;
      }

      var bar = axis.ScrollBar;
      var outer = inside > 0 ? plot : context.Bounds;
      bar.Bounds = axis.Layout.Edge switch {
        AxisEdge.Left => new(inside > 0 ? outer.Left - room : outer.Left, plot.Top, room, plot.Height),
        AxisEdge.Right => new(inside > 0 ? outer.Right : outer.Right - room, plot.Top, room, plot.Height),
        AxisEdge.Top => new(plot.Left, inside > 0 ? outer.Top - room : outer.Top, plot.Width, room),
        _ => new(plot.Left, inside > 0 ? outer.Bottom : outer.Bottom - room, plot.Width, room),
      };
      bar.LowAtEnd = PixelOf(context, axis, axis.Layout.Min) > PixelOf(context, axis, axis.Layout.Max);
    }
  }

  #endregion

  #region Painting

  private void PaintBars(IGraphics g, ITheme theme, ChartRenderContext context) {
    if (!context.IsZoomed)
      return;

    var area = context.Area!;
    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX])
      if (axis?.Bar is { Bounds.IsEmpty: false } bar && axis.Layout.Zoomed)
        PaintBar(g, theme, bar);
  }

  private static void PaintBar(IGraphics g, ITheme theme, ChartScrollBar bar) {
    var line = bar.LineColor.IsEmpty ? theme.ControlText : bar.LineColor;
    var button = bar.ButtonColor.IsEmpty ? theme.ControlBackground : bar.ButtonColor;
    var edge = bar.LineColor.IsEmpty ? theme.Border : bar.LineColor;
    g.FillRectangle(bar.BackColor.IsEmpty ? theme.FieldBackground : bar.BackColor, bar.Bounds);
    g.DrawRectangle(edge, bar.Bounds);
    foreach (var part in (ReadOnlySpan<ChartScrollBarPart>)[ChartScrollBarPart.ZoomReset, ChartScrollBarPart.SmallDecrement, ChartScrollBarPart.SmallIncrement, ChartScrollBarPart.ThumbTracker]) {
      var box = bar.Part(part);
      if (box.IsEmpty)
        continue;

      g.FillRectangle(button, box);
      g.DrawRectangle(edge, box);
      int x = box.X + box.Width / 2, y = box.Y + box.Height / 2, half = Math.Max(1, Math.Min(box.Width, box.Height) / 4);
      switch (part) {
        case ChartScrollBarPart.ZoomReset:
          g.DrawEllipse(line, new(x - half, y - half, half * 2, half * 2));
          g.DrawLine(line, x - half / 2, y, x + half / 2 + 1, y);
          break;
        case ChartScrollBarPart.SmallDecrement or ChartScrollBarPart.SmallIncrement: {
          var forward = part == ChartScrollBarPart.SmallIncrement != bar.LowAtEnd ? half : -half;
          g.FillPolygon(line, bar.IsLevel
            ? [new Point(x + forward / 2, y), new Point(x - forward / 2, y - half), new Point(x - forward / 2, y + half)]
            : [new Point(x, y + forward / 2), new Point(x - half, y - forward / 2), new Point(x + half, y - forward / 2)]);
          break;
        }
      }
    }
  }

  private void PaintCursors(IGraphics g, ChartRenderContext context) {
    var area = context.Area!;
    if (area.X is null && area.Y is null)
      return;

    g.PushClip(context.PlotArea);
    this.PaintRanges(g, context, area.X, area.Y);
    PaintCursor(g, context, area.X);
    PaintCursor(g, context, area.Y);
    g.PopClip();
  }

  /// <summary>The range of one cursor over the whole plot, or where those of both meet.</summary>
  private void PaintRanges(IGraphics g, ChartRenderContext context, ChartCursor? first, ChartCursor? second) {
    var band = context.PlotArea;
    var color = Color.Empty;
    foreach (var cursor in (ReadOnlySpan<ChartCursor?>)[second, first])
      if (cursor is not null && !double.IsNaN(cursor.SelectionStart) && !double.IsNaN(cursor.SelectionEnd) && cursor.SelectionStart != cursor.SelectionEnd) {
        var axis = cursor.Axis;
        int a = PixelOf(context, axis, PlaceOf(context, axis, cursor.SelectionStart)), b = PixelOf(context, axis, PlaceOf(context, axis, cursor.SelectionEnd));
        band = Rectangle.Intersect(band, IsLevel(axis) ? new(Math.Min(a, b), band.Y, Math.Abs(b - a), band.Height) : new(band.X, Math.Min(a, b), band.Width, Math.Abs(b - a)));
        color = cursor.SelectionColor;
      }

    if (!color.IsEmpty && band is { Width: > 0, Height: > 0 })
      g.FillRectangle(color.A == 255 ? Color.FromArgb(120, color) : color, band);
  }

  private void PaintCursor(IGraphics g, ChartRenderContext context, ChartCursor? cursor) {
    if (cursor is not { LineWidth: > 0 } || double.IsNaN(cursor.Position) || cursor.LineColor.IsEmpty)
      return;

    var axis = cursor.Axis;
    DrawGridLine(g, cursor.LineColor, this.Scale(cursor.LineWidth), ToDash(cursor.LineDashStyle), context.PlotArea, IsLevel(axis), PixelOf(context, axis, PlaceOf(context, axis, cursor.Position)));
  }

  private static bool IsLevel(ChartAxis axis) => axis.Layout.Edge is AxisEdge.Bottom or AxisEdge.Top;

  #endregion

  #region Input

  /// <summary>Shows another part of an axis on behalf of the user.</summary>
  private bool ChangeView(ChartAxis axis, double position, double size, ChartIntervalType type, bool save) {
    var view = axis.ScaleView;
    if (_view is { ViewChanging: { } changing }) {
      var args = new ChartViewEventArgs(axis, position, size, type);
      changing(this, args);
      if (double.IsNaN(args.NewPosition) && !double.IsNaN(position))
        return false;
      (position, size, type) = (args.NewPosition, args.NewSize, args.NewSizeType);
    }

    if (save)
      view.Zoom(position, size, type, true);
    else
      (view.Position, view.Size, view.SizeType) = (position, size, type);
    _view?.ViewChanged?.Invoke(this, new(axis, position, size, type));
    return true;
  }

  private void ScrollView(ChartAxis axis, double position) {
    var view = axis.ScaleView;
    if (position != this.Laid(axis).ViewStart)
      this.ChangeView(axis, position, view.Size, view.SizeType, false);
  }

  /// <summary>The bar at a point of the chart.</summary>
  private ChartScrollBar? BarAt(Point location) {
    foreach (var area in this.ShownAreas())
      if (area.Visible && area.Context is { UsesAxes: true, IsZoomed: true })
        foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX])
          if (axis?.Bar is { } bar && axis.Layout.Zoomed && bar.Bounds.Contains(location))
            return bar;
    return null;
  }

  /// <summary>A press on a scroll bar, or the start of a cursor or range; <see langword="true"/> when nothing else is to come of it.</summary>
  private bool PressView(Point location) {
    this.EnsureLayout(null);
    if (this.BarAt(location) is { } bar) {
      this.PressBar(bar, location);
      return true;
    }

    foreach (var area in this.ShownAreas()) {
      if (!area.Visible || area.X is null && area.Y is null || area.Context is not { UsesAxes: true, Scene: null } context || !context.PlotArea.Contains(location))
        continue;

      var state = this.View;
      state.Drawn = area;
      (state.StartX, state.StartY) = (this.StartRange(area.X, location), this.StartRange(area.Y, location));
      this.MoveCursor(area.X, location);
      this.MoveCursor(area.Y, location);
      break;
    }

    return false;
  }

  private double StartRange(ChartCursor? cursor, Point location) {
    if (cursor is not { IsUserSelectionEnabled: true } || cursor.ValueAt(location, true) is not { } value)
      return double.NaN;

    value = cursor.Rounded(value);
    this.SelectRange(cursor, value, value);
    return value;
  }

  private void PressBar(ChartScrollBar bar, Point location) {
    var part = bar.PartAt(location);
    if (_view?.BarClicked is { } clicked) {
      var args = new ChartScrollBarEventArgs(bar.Axis, location.X, location.Y, part);
      clicked(this, args);
      if (args.IsHandled)
        return;
    }

    var view = bar.Axis.ScaleView;
    switch (part) {
      case ChartScrollBarPart.ThumbTracker: {
        var state = this.View;
        (state.Bar, state.Grabbed, state.From) = (bar, location, this.Laid(bar.Axis).ViewStart);
        return;
      }
      case ChartScrollBarPart.ZoomReset: {
        if (_view?.ViewChanging is { } changing) {
          var args = new ChartViewEventArgs(bar.Axis, view.Position, view.Size, view.SizeType);
          changing(this, args);
          if (double.IsNaN(args.NewPosition))
            return;
        }

        view.ZoomReset(1);
        _view?.ViewChanged?.Invoke(this, new(bar.Axis, view.Position, view.Size, view.SizeType));
        return;
      }
      default:
        this.ScrollView(bar.Axis, view.Target(part switch {
          ChartScrollBarPart.SmallDecrement => ChartScrollType.SmallDecrement,
          ChartScrollBarPart.SmallIncrement => ChartScrollType.SmallIncrement,
          ChartScrollBarPart.LargeDecrement => ChartScrollType.LargeDecrement,
          _ => ChartScrollType.LargeIncrement,
        }));
        return;
    }
  }

  /// <summary>Goes on with a drag; <see langword="true"/> while the thumb of a bar follows the pointer.</summary>
  private bool DragView(Point location) {
    if (_view is not { } state)
      return false;

    if (state.Bar is { } bar) {
      var pixels = bar.IsLevel ? location.X - state.Grabbed.X : location.Y - state.Grabbed.Y;
      this.ScrollView(bar.Axis, bar.Axis.ScaleView.Limited(bar.Dragged(state.From, pixels)));
      return true;
    }

    if (state.Drawn is not { } area)
      return false;

    this.DrawRange(area.X, state.StartX, location);
    this.DrawRange(area.Y, state.StartY, location);
    this.MoveCursor(area.X, location);
    this.MoveCursor(area.Y, location);
    return false;
  }

  private void DrawRange(ChartCursor? cursor, double start, Point location) {
    if (cursor is null || double.IsNaN(start))
      return;

    var axis = cursor.Axis;
    if (cursor.AutoScroll && this.Laid(axis).Zoomed && cursor.ValueAt(location, false) is null) {
      var plot = ((ChartArea)axis.Parent!).Context.PlotArea;
      var before = IsLevel(axis) ? location.X < plot.Left : location.Y < plot.Top;
      var low = PixelOf(((ChartArea)axis.Parent!).Context, axis, axis.Layout.Min) < PixelOf(((ChartArea)axis.Parent!).Context, axis, axis.Layout.Max);
      this.ScrollView(axis, axis.ScaleView.Target(before == low ? ChartScrollType.SmallDecrement : ChartScrollType.SmallIncrement));
    }

    if (cursor.ValueAt(location, true) is { } value)
      this.SelectRange(cursor, start, cursor.Rounded(value));
  }

  private void SelectRange(ChartCursor cursor, double start, double end) {
    if (cursor.SelectionStart == start && cursor.SelectionEnd == end)
      return;

    if (_view?.RangeChanging is { } changing) {
      var args = new ChartCursorEventArgs((ChartArea)cursor.Parent!, cursor.Axis, double.NaN, start, end);
      changing(this, args);
      (start, end) = (args.NewSelectionStart, args.NewSelectionEnd);
    }

    (cursor.SelectionStart, cursor.SelectionEnd) = (start, end);
  }

  private void MoveCursor(ChartCursor? cursor, Point location) {
    if (cursor is not { IsUserEnabled: true } || cursor.ValueAt(location, true) is not { } value)
      return;

    value = cursor.Rounded(value);
    if (value == cursor.Position)
      return;

    if (_view?.PositionChanging is { } changing) {
      var args = new ChartCursorEventArgs((ChartArea)cursor.Parent!, cursor.Axis, value, double.NaN, double.NaN);
      changing(this, args);
      value = args.NewPosition;
    }

    cursor.Position = value;
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    base.OnMouseUp(e);
    if (this.ReleaseAnnotation(new(e.X, e.Y), e.Button) || _view is not { } state || e.Button != MouseButtons.Left)
      return;

    state.Bar = null;
    if (state.Drawn is not { } area)
      return;

    state.Drawn = null;
    this.EndDrag(area.X, state.StartX);
    this.EndDrag(area.Y, state.StartY);
  }

  private void EndDrag(ChartCursor? cursor, double start) {
    if (cursor is null)
      return;

    var area = (ChartArea)cursor.Parent!;
    if (!double.IsNaN(start)) {
      var (from, to) = (Math.Min(cursor.SelectionStart, cursor.SelectionEnd), Math.Max(cursor.SelectionStart, cursor.SelectionEnd));
      var axis = cursor.Axis;
      if (to > from && axis is { View: null or { Zoomable: true } } && this.ChangeView(axis, from, to - from, ChartIntervalType.Number, true))
        cursor.SelectionStart = cursor.SelectionEnd = double.NaN;
      _view?.RangeChanged?.Invoke(this, new(area, axis, double.NaN, cursor.SelectionStart, cursor.SelectionEnd));
    }

    if (cursor.IsUserEnabled)
      _view?.PositionChanged?.Invoke(this, new(area, cursor.Axis, cursor.Position, double.NaN, double.NaN));
  }

  #endregion
}
