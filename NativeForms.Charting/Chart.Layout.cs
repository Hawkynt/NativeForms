using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

public partial class Chart {
  private bool _layoutValid;
  private bool _inLayout;
  private Size _layoutSize;
  private ITheme? _layoutTheme;
  private Color _layoutBackColor;
  private IGraphics? _measuring;
  private Rectangle _titleBounds;
  private Rectangle _subtitleBounds;
  private double[]? _categoryBuffer;

  /// <summary>Lays the chart out if the data, size or theme changed since the last pass.</summary>
  internal void EnsureLayout(IGraphics? graphics) {
    var size = new Size(this.Width, this.Height);
    if (_layoutValid && size == _layoutSize && ReferenceEquals(_layoutTheme, this.Theme) && _layoutBackColor == this.BackColor)
      return;

    _inLayout = true;
    _measuring = graphics;
    try {
      this.Customize?.Invoke(this, EventArgs.Empty);
      this.ComputeLayout(size);
    } finally {
      _measuring = null;
      _inLayout = false;
    }

    _layoutValid = true;
    _layoutSize = size;
    _layoutTheme = this.Theme;
    _layoutBackColor = this.BackColor;
  }

  /// <summary>Measures text with the surface at hand: the paint's graphics, the backend, or an estimate while unrealized.</summary>
  internal Size Measure(string text, Font font) {
    if (text.Length == 0)
      return Size.Empty;

    if (_measuring is { } graphics)
      return graphics.MeasureText(text, font);

    if (this.Backend is { } backend)
      return backend.MeasureText(text, font);

    var em = (int)Math.Ceiling(font.SizeInPoints * 96 / 72);
    return new(text.Length * Math.Max(1, em * 3 / 5), em + 4);
  }

  /// <summary>The corner radius of a border skin in pixels at 96 dpi.</summary>
  private const float SkinRadius = 15;

  private double DpiScale => this.Backend?.GetDpiScale() ?? 1;

  private int Scale(int logical) => logical <= 0 ? logical : Math.Max(1, (int)Math.Round(logical * this.DpiScale));

  /// <summary>The font of <see cref="Title"/>: the chart's, larger and bold.</summary>
  internal Font TitleFont => new(this.Font.Family, this.Font.SizeInPoints * 1.4f, FontStyle.Bold);

  private void ComputeLayout(Size size) {
    var font = this.Font;
    var bounds = new Rectangle(Point.Empty, size);
    var titleBand = Rectangle.Empty;
    if (_look?.Skin is { SkinStyle: not ChartBorderSkinStyle.None and var skin }) {
      var radius = SkinRadius * (float)this.DpiScale;
      titleBand = BorderSkinPainter.TitleBand(skin, bounds, radius);
      bounds = BorderSkinPainter.Inside(skin, bounds, radius);
    }

    bounds.Inflate(-this.Scale(this.ChartPadding), -this.Scale(this.ChartPadding));

    var color = 0;
    if (_series is { } all)
      foreach (var series in all.Items) {
        series.EffectiveColor = series.Color.IsEmpty ? this.PaletteColor(color) : series.Color;
        ++color;
        series.Indexed = series.IsXValueIndexed || AllAtZero(series);
        series.Renderer = ChartRenderers.Get(series.EffectiveType(this));
        series.Geometry.Reset();
        series.Geometry.LabelFont = series.Font ?? font;
      }

    this.LayoutTitles(ref bounds, font, titleBand);
    this.LayoutLegends(ref bounds, font);
    this.LayoutAreas(bounds, font);
  }

  private static bool AllAtZero(ChartSeries series) {
    foreach (var point in series.Points.Items)
      if (point.XValue != 0)
        return false;

    return true;
  }

  #region Titles

  private void LayoutTitles(ref Rectangle bounds, Font font, Rectangle band) {
    var gap = this.Scale(4);
    _titleBounds = _subtitleBounds = Rectangle.Empty;
    if (this.Title.Length > 0) {
      var height = this.Measure(this.Title, this.TitleFont).Height;
      if (band.IsEmpty) {
        _titleBounds = new(bounds.X, bounds.Y, bounds.Width, height);
        bounds = Shrink(bounds, top: height + gap);
      } else {
        _titleBounds = band;
        band = Rectangle.Empty;
      }
    }

    if (this.Subtitle.Length > 0) {
      var height = this.Measure(this.Subtitle, font).Height;
      _subtitleBounds = new(bounds.X, bounds.Y, bounds.Width, height);
      bounds = Shrink(bounds, top: height + gap);
    }

    if (_titles is null)
      return;

    foreach (var title in _titles.Items) {
      title.ResolvedFont = title.Font ?? font;
      title.Bounds = Rectangle.Empty;
      if (!title.Visible || title.Text.Length == 0)
        continue;

      if (!band.IsEmpty && title.Docking == ChartDocking.Top) {
        title.Bounds = band;
        band = Rectangle.Empty;
        continue;
      }

      var measured = this.Measure(title.Text, title.ResolvedFont);
      switch (title.Docking) {
        case ChartDocking.Bottom:
          title.Bounds = new(bounds.X, bounds.Bottom - measured.Height, bounds.Width, measured.Height);
          bounds = Shrink(bounds, bottom: measured.Height + gap);
          break;
        case ChartDocking.Left:
          title.Bounds = new(bounds.X, bounds.Y, measured.Width, bounds.Height);
          bounds = Shrink(bounds, left: measured.Width + gap);
          break;
        case ChartDocking.Right:
          title.Bounds = new(bounds.Right - measured.Width, bounds.Y, measured.Width, bounds.Height);
          bounds = Shrink(bounds, right: measured.Width + gap);
          break;
        default:
          title.Bounds = new(bounds.X, bounds.Y, bounds.Width, measured.Height);
          bounds = Shrink(bounds, top: measured.Height + gap);
          break;
      }
    }
  }

  #endregion

  #region Legends

  private void LayoutLegends(ref Rectangle bounds, Font font) {
    if (_legends is { Count: > 0 } legends) {
      foreach (var legend in legends.Items)
        this.LayoutLegend(legend, ref bounds, font);
      if (_implicitLegend is { } unused)
        unused.Items.Clear();
    } else if (this.ShowLegend)
      this.LayoutLegend(this.ImplicitLegend, ref bounds, font);
    else if (_implicitLegend is { } hidden) {
      hidden.Items.Clear();
      hidden.Bounds = Rectangle.Empty;
    }
  }

  /// <summary>The largest font, from the legend's own down, in which every item of a column is shown whole; the own font when none is.</summary>
  private Font FitLegend(ChartLegend legend, int width, int height, int symbolHeight, int spacing) {
    var own = legend.ResolvedFont;
    for (var font = own;; font = new(own.Family, Math.Max(legend.AutoFitMinFontSize, font.SizeInPoints - 1), own.Style)) {
      int widest = 0, total = -spacing;
      foreach (var item in legend.Items) {
        var text = this.Measure(item.Text, font);
        widest = Math.Max(widest, text.Width);
        total += Math.Max(symbolHeight, text.Height) + spacing;
      }

      if (widest <= width && total <= height)
        return font;
      if (font.SizeInPoints <= legend.AutoFitMinFontSize)
        return total <= height ? font : own;
    }
  }

  private void LayoutLegend(ChartLegend legend, ref Rectangle bounds, Font font) {
    legend.Items.Clear();
    legend.Bounds = Rectangle.Empty;
    legend.ResolvedFont = legend.Font ?? font;
    if (!legend.Visible || legend.Position == ChartDocking.None || _series is null)
      return;

    foreach (var series in _series.Items)
      if (series.IsVisibleInLegend && ReferenceEquals(this.LegendOf(series), legend))
        (series.Renderer ?? ChartRenderers.Get(series.EffectiveType(this))).GetLegendItems(series, legend.Items);

    if (legend.Items.Count == 0)
      return;

    var padding = this.Scale(legend.Padding);
    var spacing = this.Scale(legend.ItemSpacing);
    var symbol = new Size(this.Scale(legend.SymbolWidth), this.Scale(legend.SymbolHeight));
    var position = legend.Position;
    var sideways = position is ChartDocking.Left or ChartDocking.Right or ChartDocking.Floating;
    var vertical = legend.Orientation is { } orientation ? orientation == ChartOrientation.Vertical : sideways;
    var gap = this.Scale(8);

    // Item sizes first, then the legend's extent: a column, or rows wrapped to the room there is.
    var maxWidth = vertical ? Math.Max(1, bounds.Width / 2) : Math.Max(1, bounds.Width - padding * 2);
    if (vertical && legend.IsTextAutoFit)
      legend.ResolvedFont = this.FitLegend(legend, maxWidth - symbol.Width - spacing, bounds.Height - padding * 2, symbol.Height, spacing);
    int width = 0, height = 0, rowWidth = 0, rowHeight = 0;
    foreach (var item in legend.Items) {
      var text = this.Measure(item.Text, legend.ResolvedFont);
      var itemSize = new Size(Math.Min(maxWidth, symbol.Width + spacing + text.Width), Math.Max(symbol.Height, text.Height));
      item.Bounds = new(Point.Empty, itemSize);
      if (vertical) {
        width = Math.Max(width, itemSize.Width);
        height += (height > 0 ? spacing : 0) + itemSize.Height;
        continue;
      }

      if (rowWidth > 0 && rowWidth + spacing * 2 + itemSize.Width > maxWidth) {
        width = Math.Max(width, rowWidth);
        height += (height > 0 ? spacing : 0) + rowHeight;
        rowWidth = rowHeight = 0;
      }

      rowWidth += (rowWidth > 0 ? spacing * 2 : 0) + itemSize.Width;
      rowHeight = Math.Max(rowHeight, itemSize.Height);
    }

    if (!vertical) {
      width = Math.Max(width, rowWidth);
      height += (height > 0 ? spacing : 0) + rowHeight;
    }

    var extent = new Size(width + padding * 2, Math.Min(height + padding * 2, Math.Max(0, bounds.Height)));
    Rectangle box;
    switch (position) {
      case ChartDocking.Left:
        box = new(bounds.X, bounds.Y + (bounds.Height - extent.Height) / 2, extent.Width, extent.Height);
        bounds = Shrink(bounds, left: extent.Width + gap);
        break;
      case ChartDocking.Top:
        box = new(bounds.X + (bounds.Width - extent.Width) / 2, bounds.Y, extent.Width, extent.Height);
        bounds = Shrink(bounds, top: extent.Height + gap);
        break;
      case ChartDocking.Bottom:
        box = new(bounds.X + (bounds.Width - extent.Width) / 2, bounds.Bottom - extent.Height, extent.Width, extent.Height);
        bounds = Shrink(bounds, bottom: extent.Height + gap);
        break;
      case ChartDocking.TopLeft:
        box = new(bounds.X, bounds.Y, extent.Width, extent.Height);
        break;
      case ChartDocking.TopRight:
        box = new(bounds.Right - extent.Width, bounds.Y, extent.Width, extent.Height);
        break;
      case ChartDocking.BottomLeft:
        box = new(bounds.X, bounds.Bottom - extent.Height, extent.Width, extent.Height);
        break;
      case ChartDocking.BottomRight:
        box = new(bounds.Right - extent.Width, bounds.Bottom - extent.Height, extent.Width, extent.Height);
        break;
      case ChartDocking.Floating:
        box = new(legend.FloatingPosition, extent);
        break;
      default:
        box = new(bounds.Right - extent.Width, bounds.Y + (bounds.Height - extent.Height) / 2, extent.Width, extent.Height);
        bounds = Shrink(bounds, right: extent.Width + gap);
        break;
    }

    legend.Bounds = box;

    // Place the items; those that no longer fit the box keep empty bounds and are not drawn.
    int x = box.X + padding, y = box.Y + padding;
    rowHeight = 0;
    foreach (var item in legend.Items) {
      var itemSize = item.Bounds.Size;
      if (!vertical && x > box.X + padding && x + itemSize.Width > box.Right - padding) {
        x = box.X + padding;
        y += rowHeight + spacing;
        rowHeight = 0;
      }

      if (y + itemSize.Height > box.Bottom - padding + 1) {
        item.Bounds = item.SymbolBounds = item.TextBounds = Rectangle.Empty;
        continue;
      }

      item.Bounds = new(x, y, itemSize.Width, itemSize.Height);
      item.SymbolBounds = new(x, y + (itemSize.Height - symbol.Height) / 2, symbol.Width, symbol.Height);
      item.TextBounds = new(x + symbol.Width + spacing, y, Math.Max(0, itemSize.Width - symbol.Width - spacing), itemSize.Height);
      if (vertical)
        y += itemSize.Height + spacing;
      else {
        x += itemSize.Width + spacing * 2;
        rowHeight = Math.Max(rowHeight, itemSize.Height);
      }
    }
  }

  #endregion

  #region Areas

  private void LayoutAreas(Rectangle bounds, Font font) {
    var count = 0;
    if (_areas is { Count: > 0 } areas) {
      foreach (var area in areas.Items)
        if (area.Visible && area.OuterPlace is not { Auto: false })
          ++count;
    } else
      count = 1;

    var gap = this.Scale(8);
    var height = count == 0 ? 0 : Math.Max(1, (bounds.Height - gap * (count - 1)) / count);
    var index = 0;
    if (_areas is { Count: > 0 } explicitAreas) {
      foreach (var area in explicitAreas.Items)
        if (area.Visible)
          this.LayoutArea(area, area.OuterPlace is { Auto: false } place
            ? place.Within(new(0, 0, this.Width, this.Height))
            : new(bounds.X, bounds.Y + index++ * (height + gap), bounds.Width, height), font);
    } else
      this.LayoutArea(this.ImplicitArea, bounds, font);
  }

  private void LayoutArea(ChartArea area, Rectangle bounds, Font font) {
    var context = area.Context;
    context.Chart = this;
    context.Area = area;
    context.Theme = this.Theme;
    context.DpiScale = this.DpiScale;
    context.Bounds = bounds;
    context.PlotArea = bounds;
    context.IsHorizontal = context.IsCategorical = context.FirstCategoryOnTop = context.InvertsValues = false;
    this.GroupSeries(area, context);

    // An area with a pie draws that one renderer's series alone, filling the area, without axes.
    context.UsesAxes = true;
    for (var g = 0; g < context.GroupCount; ++g)
      if (!context.Groups[g].Renderer.UsesAxes) {
        context.UsesAxes = false;
        (context.Groups[0], context.Groups[g]) = (context.Groups[g], context.Groups[0]);
        context.GroupCount = 1;
        break;
      }

    area.XAxis.Layout.Reset();
    area.YAxis.Layout.Reset();
    area.Y2Axis.Layout.Reset();
    area.SecondX?.Layout.Reset();
    var allIndexed = true;
    var maxCount = 0;
    if (!context.UsesAxes) {
      var alone = context.Use(0);
      foreach (var series in context.Series) {
        allIndexed &= series.Indexed;
        maxCount = Math.Max(maxCount, series.Points.Count);
      }

      // The slots of a radar's spokes or a matrix' columns, without an axis to show them.
      context.AllIndexed = allIndexed;
      context.IsCategorical = alone.IsCategorical;
      if (alone.IsCategorical)
        this.ComputeXRange(context, allIndexed, maxCount);
      if (area.InnerPlace is { Auto: false } inner)
        context.PlotArea = context.Bounds = inner.Within(bounds);
      context.Use(0).Layout(context);
      return;
    }

    var usesSecondary = false;
    var showsValues = context.GroupCount == 0;
    for (var g = 0; g < context.GroupCount; ++g) {
      var renderer = context.Groups[g].Renderer;
      context.IsHorizontal |= renderer.DefaultOrientation == ChartOrientation.Horizontal;
      context.IsCategorical |= renderer.IsCategorical;
      context.FirstCategoryOnTop |= renderer.FirstCategoryOnTop;
      context.InvertsValues |= renderer.InvertsValues;
      showsValues |= renderer.ShowsValueAxis;
      foreach (var series in context.Groups[g].Series) {
        allIndexed &= series.Indexed;
        maxCount = Math.Max(maxCount, series.Points.Count);
        usesSecondary |= series.YAxisType == ChartAxisType.Secondary;
      }
    }

    context.AllIndexed = allIndexed;
    this.ComputeXRange(context, allIndexed, maxCount);
    ComputeYRange(context, ChartAxisType.Primary, bounds);
    if (usesSecondary || area.Y2Axis.Visible)
      ComputeYRange(context, ChartAxisType.Secondary, bounds);
    else {
      context.Y2Min = context.YMin;
      context.Y2Max = context.YMax;
    }

    this.LayoutAxes(context, font, allIndexed, showsValues, usesSecondary || area.Y2Axis.Visible);
    for (var g = 0; g < context.GroupCount; ++g)
      context.Use(g).Layout(context);
  }

  private void GroupSeries(ChartArea area, ChartRenderContext context) {
    context.GroupCount = 0;
    if (_series is null)
      return;

    foreach (var series in _series.Items) {
      if (!series.Visible || !ReferenceEquals(this.AreaOf(series), area))
        continue;

      var renderer = series.Renderer!;
      RendererGroup? group = null;
      for (var g = 0; g < context.GroupCount; ++g)
        if (ReferenceEquals(context.Groups[g].Renderer, renderer)) {
          group = context.Groups[g];
          break;
        }

      if (group is null) {
        if (context.GroupCount == context.Groups.Count)
          context.Groups.Add(new());
        group = context.Groups[context.GroupCount++];
        group.Renderer = renderer;
        group.Series.Clear();
      }

      group.Series.Add(series);
    }
  }

  private void ComputeXRange(ChartRenderContext context, bool allIndexed, int maxCount) {
    var axis = context.XAxis;
    axis.Layout.ValueType = DatesOf(context, axis);
    if (context.IsCategorical) {
      var buffer = _categoryBuffer ?? [];
      var count = 0;
      if (allIndexed) {
        count = maxCount;
        if (buffer.Length < count)
          Array.Resize(ref buffer, count);
        for (var i = 0; i < count; ++i)
          buffer[i] = i + 1;
      } else {
        for (var g = 0; g < context.GroupCount; ++g)
          foreach (var series in context.Groups[g].Series) {
            if (series.Indexed)
              continue;

            foreach (var point in series.Points.Items) {
              if (count == buffer.Length)
                Array.Resize(ref buffer, Math.Max(16, buffer.Length * 2));
              buffer[count++] = point.XValue;
            }
          }

        Array.Sort(buffer, 0, count);
        var distinct = 0;
        for (var i = 0; i < count; ++i)
          if (distinct == 0 || buffer[i] != buffer[distinct - 1])
            buffer[distinct++] = buffer[i];
        count = distinct;
      }

      // Slots a renderer defines itself are numbered; more of them than X values widen the axis.
      for (var g = 0; g < context.GroupCount; ++g) {
        var slots = context.Use(g).GetCategoryCount(context);
        if (slots <= count && (slots == 0 || context.GroupCount > 1))
          continue;

        count = slots;
        if (buffer.Length < count)
          Array.Resize(ref buffer, count);
        for (var i = 0; i < count; ++i)
          buffer[i] = i + 1;
      }

      if (count == 0) {
        if (buffer.Length == 0)
          buffer = new double[1];
        buffer[0] = 1;
        count = 1;
      }

      _categoryBuffer = buffer;
      context.SetCategories(buffer, count);
      context.XMin = -0.5;
      context.XMax = context.CategoryCount - 0.5;
      axis.Layout.Slots = context.CategoryCount;
      axis.Layout.Interval = Math.Max(1, axis.Interval is double.NaN ? 1 : Math.Round(axis.Interval));
      return;
    }

    context.SetCategories(_categoryBuffer ?? [], 0);
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    for (var g = 0; g < context.GroupCount; ++g)
      context.Use(g).MeasureX(context, ref min, ref max);

    if (min > max)
      (min, max) = (0, 1);

    double interval;
    var unit = ChartIntervalType.Number;
    var dates = !allIndexed && axis.ScaleType != ChartScaleType.Logarithmic && ChartIntervals.IsDate(axis.Layout.ValueType);
    if (dates)
      (min, max, interval, unit) = DateBounds(axis, min, max);
    else if (allIndexed) {
      var margin = axis.IsMarginVisible ? 0.5 : 0;
      (min, max) = (1 - margin, Math.Max(1, maxCount) + margin);
      interval = 1;
    } else if (axis.ScaleType == ChartScaleType.Logarithmic)
      (min, max, interval) = LogBounds(min, max);
    else if (min == max)
      (min, max, interval) = (min - 1, max + 1, 1);
    else
      (min, max, interval) = ChartAxis.CalculateNiceBounds(min, max);

    if (!axis.AutoMinimum)
      min = axis.Minimum;
    if (!axis.AutoMaximum)
      max = axis.Maximum;
    if (axis.Interval > 0 && !dates)
      interval = axis.Interval;

    axis.Layout.IntervalType = unit;
    context.XMin = min;
    context.XMax = max <= min ? min + 1 : max;
    axis.Layout.Interval = interval;
  }

  private static void ComputeYRange(ChartRenderContext context, ChartAxisType type, Rectangle bounds) {
    var axis = type == ChartAxisType.Secondary ? context.Y2Axis : context.YAxis;
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    var fromZero = false;
    (double Min, double Max, double Interval)? fixedRange = null;
    for (var g = 0; g < context.GroupCount; ++g) {
      var renderer = context.Use(g);
      renderer.MeasureValues(context, type, ref min, ref max);
      fromZero |= renderer.StartsFromZero;
      if (context.GroupCount == 1)
        fixedRange = renderer.GetValueRange(context);
    }

    if (min > max && type == ChartAxisType.Secondary) {
      // An axis without series shows the range of the other one.
      var first = context.YAxis.Layout;
      context.Y2Min = axis.AutoMinimum ? context.YMin : axis.Minimum;
      context.Y2Max = axis.AutoMaximum ? context.YMax : Math.Max(context.Y2Min + 1e-9, axis.Maximum);
      (axis.Layout.Interval, axis.Layout.IntervalType, axis.Layout.ValueType) = (axis.Interval > 0 ? axis.Interval : first.Interval, first.IntervalType, first.ValueType);
      return;
    }

    if (min > max)
      (min, max) = (0, 1);

    var logarithmic = axis.ScaleType == ChartScaleType.Logarithmic;
    axis.Layout.ValueType = DatesOf(context, axis);
    var dates = !logarithmic && fixedRange is null && ChartIntervals.IsDate(axis.Layout.ValueType);
    if (axis.IsStartedFromZero && fromZero && !logarithmic && !dates) {
      min = Math.Min(min, 0);
      max = Math.Max(max, 0);
    }

    var length = context.IsHorizontal ? bounds.Width : bounds.Height;
    var ticks = Math.Clamp(length / 50, 2, 10);
    double interval;
    var unit = ChartIntervalType.Number;
    if (dates)
      (min, max, interval, unit) = DateBounds(axis, min, max);
    else if (logarithmic)
      (min, max, interval) = LogBounds(min, max);
    else if (fixedRange is { } range)
      (min, max, interval) = range;
    else
      (min, max, interval) = ChartAxis.CalculateNiceBounds(min, max, ticks);

    if (!axis.AutoMinimum)
      min = axis.Minimum;
    if (!axis.AutoMaximum)
      max = axis.Maximum;
    if (axis.Interval > 0 && !dates)
      interval = axis.Interval;
    if (max <= min)
      max = min + 1;
    axis.Layout.IntervalType = unit;

    if (type == ChartAxisType.Secondary) {
      context.Y2Min = min;
      context.Y2Max = max;
    } else {
      context.YMin = min;
      context.YMax = max;
    }

    axis.Layout.Interval = interval;
  }

  /// <summary>What the values along an axis are, when a series or its scale says they are dates.</summary>
  private static ChartValueType DatesOf(ChartRenderContext context, ChartAxis axis) {
    if (axis.ScaleType == ChartScaleType.DateTime)
      return ChartValueType.DateTime;
    if (axis.ScaleType != ChartScaleType.Linear)
      return ChartValueType.Auto;

    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series) {
        var type = axis.IsXAxis ? series.XValueType : series.YAxisType == axis.AxisType ? series.YValueType : ChartValueType.Auto;
        if (ChartIntervals.IsDate(type) && !(axis.IsXAxis && series.Indexed))
          return type;
      }

    return ChartValueType.Auto;
  }

  /// <summary>Whole units of the calendar around a range of dates.</summary>
  private static (double Min, double Max, double Interval, ChartIntervalType Unit) DateBounds(ChartAxis axis, double min, double max) {
    if (max <= min)
      (min, max) = (min - 1, min + 1);
    var (size, unit) = ChartIntervals.Automatic(axis.AutoMinimum ? min : axis.Minimum, axis.AutoMaximum ? max : axis.Maximum, axis.Layout.ValueType == ChartValueType.Date);
    if (axis.Interval > 0)
      (size, unit) = (axis.Interval, ChartIntervals.IsDate(axis.IntervalType) ? axis.IntervalType : ChartIntervalType.Number);
    else if (ChartIntervals.IsDate(axis.IntervalType) && axis.IntervalType != unit)
      (size, unit) = (ChartIntervals.SizeFor(min, max, axis.IntervalType), axis.IntervalType);

    var start = unit == ChartIntervalType.Number ? Math.Floor(min / size) * size : ChartIntervals.Align(min, size, unit);
    var end = start;
    if (max - start < ChartIntervals.Limit * ChartIntervals.Step(start, size, unit))
      while (end < max)
        end += ChartIntervals.Step(end, size, unit);
    else
      end = max;
    return (start, end, size, unit);
  }

  /// <summary>Whole decades around a positive range; the interval counts decades.</summary>
  private static (double Min, double Max, double Interval) LogBounds(double min, double max) {
    if (max <= 0)
      return (1, 10, 1);

    if (min <= 0)
      min = max / 1000;

    var low = Math.Pow(10, Math.Floor(Math.Log10(min)));
    var high = Math.Pow(10, Math.Ceiling(Math.Log10(max)));
    return (low, high <= low ? low * 10 : high, 1);
  }

  private void LayoutAxes(ChartRenderContext context, Font font, bool allIndexed, bool showValues, bool showSecondary) {
    var area = context.Area!;
    var bounds = context.Bounds;
    var gap = this.Scale(4);
    var horizontal = context.IsHorizontal;
    var x = area.XAxis;
    var y = area.YAxis;
    var y2 = area.Y2Axis;
    var x2 = area.SecondX;
    showSecondary &= y2.Enabled != ChartAxisEnabled.False;
    x.Layout.Edge = horizontal ? AxisEdge.Left : AxisEdge.Bottom;
    y.Layout.Edge = horizontal ? AxisEdge.Bottom : AxisEdge.Left;
    y2.Layout.Edge = horizontal ? AxisEdge.Top : AxisEdge.Right;
    x.Layout.Shown = x.Visible;
    y.Layout.Shown = y.Visible && showValues;
    y2.Layout.Shown = showSecondary;
    x.Layout.Min = context.XMin;
    x.Layout.Max = context.XMax;
    y.Layout.Min = context.YMin;
    y.Layout.Max = context.YMax;
    y2.Layout.Min = context.Y2Min;
    y2.Layout.Max = context.Y2Max;

    if (x2 is not null)
      MirrorX(x2, x);

    this.TickLabels(context, x, allIndexed);
    ValueTicks(context, y);
    if (showSecondary)
      ValueTicks(context, y2);
    if (x2 is { Layout.Shown: true })
      this.TickLabels(context, x2, allIndexed);

    // The room each edge needs: labels, ticks and, below and above, titles.
    int left = gap, right = gap, top = 0, bottom = gap;
    var textHeight = this.Measure("0", font).Height;
    var titleAbove = 0;
    // The upright axes first: what they take is what the level ones have to share.
    foreach (var axis in horizontal ? (ReadOnlySpan<ChartAxis?>)[x, x2, y, y2] : [y, y2, x, x2]) {
      if (axis is null || !axis.Layout.Shown)
        continue;

      var layout = axis.Layout;
      var tick = this.TickRoom(axis);
      var level = layout.Edge is AxisEdge.Bottom or AxisEdge.Top;
      // Half of the last label stands beyond the plot, which leaves the labels less room to share.
      var beyond = level && layout.Count > 0 && !context.IsCategorical ? Math.Max(right, this.Measure(layout.Labels[layout.Count - 1], axis.LabelStyle.Font ?? font).Width / 2 + gap) : right;
      context.PlotArea = new(bounds.X + left, bounds.Y, Math.Max(1, bounds.Width - left - beyond), Math.Max(1, bounds.Height - (level ? 0 : textHeight * 3 / 2 + tick + gap * 2)));
      this.FitLabels(context, axis, font, (level ? bounds.Height : bounds.Width) / 2);
      int widest = LabelRoom(layout) + this.CustomRoom(axis, font), tallest = widest;
      if (level && layout.Angle != 0) {
        var (before, after) = Overhang(layout, context.PlotArea);
        left += before;
        right += after;
      }

      var title = axis.Title.Length > 0 ? this.Measure(axis.Title, axis.TitleFont ?? font).Height + gap : 0;
      switch (layout.Edge) {
        case AxisEdge.Left:
          left = Math.Max(left, widest + tick + gap * 2);
          titleAbove = Math.Max(titleAbove, title);
          break;
        case AxisEdge.Right:
          right = Math.Max(right, widest + tick + gap * 2);
          titleAbove = Math.Max(titleAbove, title);
          break;
        case AxisEdge.Bottom:
          bottom = Math.Max(bottom, tallest + tick + gap + title);
          if (layout.Count > 0 && !showSecondary && layout.Angle == 0)
            right = Math.Max(right, layout.LabelBounds[layout.Count - 1].Width / 2 + gap);
          if (layout.Count > 0 && !y.Layout.Shown && !context.IsCategorical && layout.Angle == 0)
            left = Math.Max(left, layout.LabelBounds[0].Width / 2);
          break;
        case AxisEdge.Top:
          top = Math.Max(top, tallest + tick + gap + title);
          break;
      }
    }

    top = Math.Max(top + titleAbove, textHeight / 2 + titleAbove);
    var plot = new Rectangle(bounds.X + left, bounds.Y + top, Math.Max(1, bounds.Width - left - right), Math.Max(1, bounds.Height - top - bottom));
    if (area.InnerPlace is { Auto: false } inner)
      plot = inner.Within(bounds);
    context.PlotArea = plot;

    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[x, y, y2, x2]) {
      if (axis is null || !axis.Layout.Shown)
        continue;

      var layout = axis.Layout;
      var tick = this.TickRoom(axis);
      var union = Rectangle.Empty;
      int last = -1, lastButOne = -1;
      for (var i = 0; i < layout.Count; ++i) {
        var value = layout.Values[i];
        var pixel = axis.IsXAxis ? context.XToPixel(value) : context.YToPixel(value, axis.AxisType);
        layout.Pixels[i] = pixel;
        var size = layout.LabelBounds[i].Size;
        // Labels that would run into the previous one are left out, so an axis too dense for any fit stays legible. What
        // auto-fit chose was tried before the plot was final: ticks a pixel closer by rounding may use up the gap.
        var previous = layout.Staggered ? lastButOne : last;
        if (size.IsEmpty || previous >= 0 && !this.Apart(layout, i, previous, Math.Abs(pixel - layout.Pixels[previous]) + (layout.Fitted ? gap / 2 : 0))) {
          layout.LabelBounds[i] = Rectangle.Empty;
          continue;
        }

        (lastButOne, last) = (last, i);
      }

      // Every second label in the outer row; the sizes make way for the places only now, as the distances need them.
      var row = layout.Staggered ? LabelRoom(layout) / 2 : 0;
      var outer = false;
      for (var i = 0; i < layout.Count; ++i) {
        var size = layout.LabelBounds[i].Size;
        if (size.IsEmpty)
          continue;

        var away = tick + gap + (outer ? row : 0);
        var pixel = layout.Pixels[i];
        var box = LabelBox(layout, layout.Edge switch {
          AxisEdge.Left => new(plot.Left - away, pixel),
          AxisEdge.Right => new(plot.Right + away, pixel),
          AxisEdge.Top => new(pixel, plot.Top - away),
          _ => new(pixel, plot.Bottom + away),
        }, size);
        outer = layout.Staggered && !outer;
        layout.LabelBounds[i] = box;
        union = union.IsEmpty ? box : Rectangle.Union(union, box);
      }

      var custom = this.LayoutCustomRows(context, axis, font, tick + gap + LabelRoomOf(layout, plot, tick + gap));
      if (!custom.IsEmpty)
        union = union.IsEmpty ? custom : Rectangle.Union(union, custom);

      layout.TitleBounds = Rectangle.Empty;
      if (axis.Title.Length > 0) {
        var measured = this.Measure(axis.Title, axis.TitleFont ?? font);
        layout.TitleBounds = layout.Edge switch {
          AxisEdge.Left => new(bounds.X, bounds.Y, Math.Min(bounds.Width, measured.Width), measured.Height),
          AxisEdge.Right => new(bounds.Right - Math.Min(bounds.Width, measured.Width), bounds.Y, Math.Min(bounds.Width, measured.Width), measured.Height),
          AxisEdge.Top => new(plot.X, bounds.Y, plot.Width, measured.Height),
          _ => new(plot.X, bounds.Bottom - measured.Height, plot.Width, measured.Height),
        };
        union = union.IsEmpty ? layout.TitleBounds : Rectangle.Union(union, layout.TitleBounds);
      }

      var line = layout.Edge switch {
        AxisEdge.Left => new Rectangle(plot.Left - tick, plot.Top, tick, plot.Height),
        AxisEdge.Right => new Rectangle(plot.Right, plot.Top, tick, plot.Height),
        AxisEdge.Top => new Rectangle(plot.Left, plot.Top - tick, plot.Width, tick),
        _ => new Rectangle(plot.Left, plot.Bottom, plot.Width, tick),
      };
      layout.Bounds = union.IsEmpty ? line : Rectangle.Union(union, line);
    }
  }

  /// <summary>How far the placed labels reach beyond <paramref name="away"/> pixels from the plot.</summary>
  private static int LabelRoomOf(AxisLayout layout, Rectangle plot, int away) {
    var room = 0;
    for (var i = 0; i < layout.Count; ++i)
      if (layout.LabelBounds[i] is { IsEmpty: false } box)
        room = Math.Max(room, layout.Edge switch {
          AxisEdge.Left => plot.Left - box.Left,
          AxisEdge.Right => box.Right - plot.Right,
          AxisEdge.Top => plot.Top - box.Top,
          _ => box.Bottom - plot.Bottom,
        } - away);
    return room;
  }

  /// <summary>The second category axis shows the range of the first, in steps of its own when it asks for them.</summary>
  private static void MirrorX(ChartAxis second, ChartAxis first) {
    AxisLayout from = first.Layout, to = second.Layout;
    to.Edge = from.Edge == AxisEdge.Left ? AxisEdge.Right : AxisEdge.Top;
    to.Shown = second.Enabled == ChartAxisEnabled.True;
    (to.Min, to.Max, to.Slots, to.ValueType) = (from.Min, from.Max, from.Slots, from.ValueType);
    (to.Interval, to.IntervalType) = second.Interval > 0
      ? (second.Interval, ChartIntervals.IsDate(second.IntervalType) ? second.IntervalType : ChartIntervalType.Number)
      : (from.Interval, from.IntervalType);
  }

  /// <summary>How far an axis' marks reach out of the plot.</summary>
  private int TickRoom(ChartAxis axis) => Math.Max(this.TickLength(axis, axis.MajorMark, true).Outside, this.TickLength(axis, axis.MinorMark, false).Outside);

  /// <summary>How long an axis' marks are on each side of it.</summary>
  private (int Outside, int Inside) TickLength(ChartAxis axis, ChartTickMark? mark, bool major) {
    if (mark is null ? !major : !mark.Enabled)
      return default;

    var length = mark is { Size: > 0 and var size }
      ? Math.Max(1, (int)Math.Round(size * (axis.Layout.Edge is AxisEdge.Top or AxisEdge.Bottom ? this.Height : this.Width) / 100))
      : this.Scale(major ? axis.MajorTickLength : (axis.MajorTickLength + 1) / 2);
    return (mark?.TickMarkStyle ?? ChartTickMarkStyle.OutsideArea) switch {
      ChartTickMarkStyle.OutsideArea => (length, 0),
      ChartTickMarkStyle.InsideArea => (0, length),
      ChartTickMarkStyle.AcrossAxis => ((length + 1) / 2, length / 2),
      _ => default,
    };
  }

  /// <summary>Whether a label stands too near to an end of its axis for <see cref="ChartLabelStyle.IsEndLabelVisible"/>.</summary>
  private static bool IsEndLabel(ChartAxis axis, double value, double distance)
    => !axis.LabelStyle.IsEndLabelVisible && axis.Layout.Slots == 0 && (value - axis.Layout.Min <= distance / 2 || axis.Layout.Max - value <= distance / 2);

  /// <summary>The ticks of the category axis: one per slot, or every interval of the range.</summary>
  private void TickLabels(ChartRenderContext context, ChartAxis axis, bool allIndexed) {
    var layout = axis.Layout;
    layout.Count = 0;
    if (!layout.Shown)
      return;

    if (CustomTicks(context, axis))
      return;

    if (context.XAxis.ScaleType == ChartScaleType.Logarithmic && !context.IsCategorical) {
      LogTicks(axis);
      return;
    }

    layout.OwnLabels = axis.LabelStyle.HasOwnInterval || !axis.LabelStyle.IsEndLabelVisible;
    for (var walk = ChartIntervals.Walk(axis, axis.LabelStyle); layout.Count < 500 && walk.MoveNext();) {
      var value = walk.Current;
      if (IsEndLabel(axis, value, walk.Distance))
        continue;

      layout.Add(value, context.IsCategorical ? this.CategoryLabel(context, (int)value, allIndexed)
        : allIndexed ? this.IndexLabel(context, (int)Math.Round(value) - 1) ?? axis.FormatValue(value) : axis.FormatValue(value));
    }
  }

  private static void ValueTicks(ChartRenderContext context, ChartAxis axis) {
    var layout = axis.Layout;
    layout.Count = 0;
    if (!layout.Shown || CustomTicks(context, axis))
      return;

    if (axis.ScaleType == ChartScaleType.Logarithmic) {
      LogTicks(axis);
      return;
    }

    var interval = layout.Interval;
    if (!(interval > 0))
      return;

    // A renderer's own texts (names of rows, dates) give way to a format the axis sets.
    var renderer = context.GroupCount == 1 && string.IsNullOrEmpty(axis.LabelStyle.Format) && axis.ScaleType == ChartScaleType.Linear ? context.Use(0) : null;
    layout.OwnLabels = axis.LabelStyle.HasOwnInterval || !axis.LabelStyle.IsEndLabelVisible;
    for (var walk = ChartIntervals.Walk(axis, axis.LabelStyle); layout.Count < 500 && walk.MoveNext();)
      if (!IsEndLabel(axis, walk.Current, walk.Distance))
        layout.Add(walk.Current, renderer?.FormatAxisValue(context, walk.Current) ?? axis.FormatValue(walk.Current));
  }

  private static void LogTicks(ChartAxis axis) {
    var layout = axis.Layout;
    if (layout.Min <= 0)
      return;

    var step = Math.Max(1, (int)Math.Round(layout.Interval));
    for (var exponent = Math.Ceiling(Math.Log10(layout.Min) - 1e-9); exponent <= Math.Log10(layout.Max) + 1e-9 && layout.Count < 100; exponent += step) {
      var value = Math.Pow(10, exponent);
      layout.Add(value, axis.FormatValue(value));
    }
  }

  /// <summary>The label of a category slot: the axis' category, a point's axis label, or the slot's X value.</summary>
  internal string CategoryLabel(ChartRenderContext context, int slot, bool allIndexed) {
    var axis = context.XAxis;
    for (var g = 0; g < context.GroupCount; ++g) {
      var at = context.GroupIndex;
      var own = context.Use(g).GetCategoryLabel(context, slot);
      context.Use(at);
      if (own is not null)
        return own;
    }

    if (axis.Categories is { } categories && slot < categories.Length)
      return categories[slot];

    if (allIndexed)
      return this.IndexLabel(context, slot) ?? axis.FormatValue(slot + 1);

    var x = context.Categories[slot];
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series)
        foreach (var point in series.Points.Items)
          if (point.XValue == x && !string.IsNullOrEmpty(point.AxisLabel))
            return point.AxisLabel;

    return axis.FormatValue(x);
  }

  /// <summary>The axis label of the <paramref name="index"/>th point of the first series that has one.</summary>
  private string? IndexLabel(ChartRenderContext context, int index) {
    if (index < 0)
      return null;

    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series)
        if (index < series.Points.Count && series.Points.Items[index].AxisLabel is { Length: > 0 } label)
          return label;

    return null;
  }

  #endregion

  private static Rectangle Shrink(Rectangle bounds, int left = 0, int top = 0, int right = 0, int bottom = 0)
    => new(bounds.X + left, bounds.Y + top, Math.Max(0, bounds.Width - left - right), Math.Max(0, bounds.Height - top - bottom));
}
