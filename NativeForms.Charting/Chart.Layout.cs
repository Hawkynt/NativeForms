using System.Drawing;
using System.Globalization;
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

  /// <summary>Lays the chart out if the data, size or theme changed since the last pass.</summary>
  internal void EnsureLayout(IGraphics? graphics) {
    var size = this.Extent;
    if (_layoutValid && this.Companion is not { IsOutdated: true } && size == _layoutSize && ReferenceEquals(_layoutTheme, this.Theme) && _layoutBackColor == this.BackColor) {
      if (_notes is { IsStale: true })
        this.LayoutAnnotations();
      return;
    }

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
  internal const float SkinRadius = 15;

  private double DpiScale => _output is { OnPaper: true } ? 1 : this.Backend?.GetDpiScale() ?? 1;

  private int Scale(int logical) => logical <= 0 ? logical : Math.Max(1, (int)Math.Round(logical * this.DpiScale));

  /// <summary>The font of <see cref="Title"/>: the chart's, larger and bold.</summary>
  private Font EffectiveTitleFont => this.TitleFont ?? new(this.Font.Family, this.Font.SizeInPoints * 1.4f, FontStyle.Bold);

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
    _drawn = this.Companion?.SeriesFor(this.ChartType) ?? _series;
    if (_drawn is { } all)
      foreach (var series in all.Items) {
        series.EffectiveColor = series.Color.IsEmpty ? this.PaletteColor(color) : series.Color;
        ++color;
        series.Indexed = series.IsXValueIndexed || AllAtZero(series);
        series.Renderer = this.RendererOf(series.EffectiveType(this));
        series.Renderer.Prepare(series);
      }

    this.LayoutTitles(ref bounds, font, titleBand);

    // As a rule the first try is the only one: legends give way step by step only where they leave a plot too little.
    foreach (var room in _legendRooms) {
      _legendPass = new() { Room = room };
      if (_drawn is { } drawn)
        foreach (var series in drawn.Items) {
          series.Geometry.Reset();
          series.Geometry.LabelFont = series.Font ?? font;
        }

      var rest = bounds;
      this.LayoutLegends(ref rest, font);
      this.LayoutAreas(rest, font);
      if (!(room.Whole && _legendPass.Cut) && this.LeavesPlots(bounds.Size))
        break;
    }

    this.LayoutAnnotations();
  }

  internal static bool AllAtZero(ChartSeries series) {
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
      var height = this.Measure(this.Title, this.EffectiveTitleFont).Height;
      if (band.IsEmpty) {
        _titleBounds = new(bounds.X, bounds.Y, bounds.Width, height);
        bounds = Shrink(bounds, top: height + gap);
      } else {
        _titleBounds = band;
        band = Rectangle.Empty;
      }
    }

    if (this.Subtitle.Length > 0) {
      var height = this.Measure(this.Subtitle, this.SubtitleFont ?? font).Height;
      _subtitleBounds = new(bounds.X, bounds.Y, bounds.Width, height);
      bounds = Shrink(bounds, top: height + gap);
    }

    if (_titles is null)
      return;

    foreach (var title in _titles.Items) {
      title.ResolvedFont = title.Font ?? font;
      title.Lines = title.TextOrientation == ChartTextOrientation.Stacked ? StackedLines(title.Text)
        : title.Text.Contains('\n', StringComparison.Ordinal) || title.Text.Contains("\\n", StringComparison.Ordinal) ? title.Text.ReplaceLineEndings("\n").Replace("\\n", "\n", StringComparison.Ordinal).Split('\n')
        : [title.Text];
      title.Bounds = Rectangle.Empty;
      var placed = title.Place is { Auto: false };
      if (!placed && this.AreaNamed(title.DockedToChartArea) is not null)
        continue;

      if (!band.IsEmpty && title.Docking == ChartDocking.Top && !placed && title is { Visible: true, Text.Length: > 0 }) {
        title.Bounds = band;
        band = Rectangle.Empty;
        continue;
      }

      this.LayoutTitle(title, ref bounds);
    }
  }

  /// <summary>Every character of a stacked title on a line of its own; half a surrogate pair shows as the replacement character.</summary>
  private static string[] StackedLines(string text) {
#if NETCOREAPP3_0_OR_GREATER
    return [.. text.EnumerateRunes().Select(static r => r.ToString())];
#else
    var lines = new List<string>(text.Length);
    for (var i = 0; i < text.Length; ++i)
      if (char.IsSurrogatePair(text, i))
        lines.Add(text.Substring(i++, 2));
      else
        lines.Add(char.IsSurrogate(text[i]) ? "\uFFFD" : text[i].ToString());

    return [.. lines];
#endif
  }

  private void LayoutTitle(ChartTitle title, ref Rectangle bounds) {
    if (!title.Visible || title.Text.Length == 0)
      return;

    var chart = new Rectangle(Point.Empty, this.Extent);
    var measured = Size.Empty;
    foreach (var line in title.Lines) {
      var size = this.Measure(line.Length == 0 ? " " : line, title.ResolvedFont);
      measured = new(Math.Max(measured.Width, size.Width), Math.Max(measured.Height, size.Height));
    }

    title.LineHeight = measured.Height;
    measured.Height *= title.Lines.Length;
    if (title.ResolvedOrientation is ChartTextOrientation.Rotated90 or ChartTextOrientation.Rotated270)
      measured = new(measured.Height, measured.Width);
    if (title.Place is { Auto: false } place) {
      title.Bounds = place.HasSize ? place.Within(chart) : new(place.Within(chart).Location, measured);
      return;
    }

    var sideways = title.Docking is ChartDocking.Left or ChartDocking.Right;
    var side = sideways || title.Docking == ChartDocking.Bottom ? title.Docking : ChartDocking.Top;
    title.Bounds = AtSide(ref bounds, side, ChartAlignment.Near, sideways ? measured with { Height = bounds.Height } : measured with { Width = bounds.Width }, this.Scale(4));
    if (title.DockingOffset != 0)
      title.Bounds = title.Bounds with {
        X = title.Bounds.X + (sideways ? chart.Width * title.DockingOffset / 100 : 0),
        Y = title.Bounds.Y + (sideways ? 0 : chart.Height * title.DockingOffset / 100),
      };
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
            ? place.Within(new(Point.Empty, this.Extent))
            : new(bounds.X, bounds.Y + index++ * (height + gap), bounds.Width, height), font);
    } else
      this.LayoutArea(this.ImplicitArea, bounds, font);
    this.AlignAreas(font);
  }

  private void LayoutArea(ChartArea area, Rectangle bounds, Font font) {
    this.LayoutDocked(area, ref bounds, font, false);
    this.LayoutInside(area, bounds, font);
  }

  private void LayoutInside(ChartArea area, Rectangle bounds, Font font) {
    this.LayoutPlot(area, bounds, font);
    // A pie is a circle in the middle of its area, whose sides are free.
    var plot = Rectangle.Inflate(area.Context.UsesAxes ? area.Context.PlotArea : area.Context.Bounds, -this.Scale(4), -this.Scale(4));
    this.LayoutDocked(area, ref plot, font, true);
  }

  private void LayoutPlot(ChartArea area, Rectangle bounds, Font font) {
    var context = area.Context;
    context.Chart = this;
    context.Area = area;
    context.Theme = this.Theme;
    context.DpiScale = this.DpiScale;
    context.Bounds = bounds;
    context.PlotArea = bounds;
    context.Flatten();
    context.SplitX(false);
    context.BarStep = 0;
    context.IsHorizontal = context.IsCategorical = context.FirstCategoryOnTop = context.InvertsValues = context.IsZoomed = false;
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
      if (alone.LiesDown && area.Style3D is { Enable3D: true })
        context.Deepen();
      context.Use(0).Layout(context);
      return;
    }

    var usesSecondary = false;
    var showsValues = context.GroupCount == 0;
    var split = false;
    for (var g = 0; g < context.GroupCount; ++g)
      split |= context.Groups[g].OnSecondX;
    context.SplitX(split);
    for (var g = 0; g < context.GroupCount; ++g) {
      var renderer = context.Groups[g].Renderer;
      context.IsHorizontal |= renderer.AxisOrientation == ChartOrientation.Horizontal;
      context.FirstCategoryOnTop |= renderer.FirstCategoryOnTop;
      context.InvertsValues |= renderer.InvertsValues;
      showsValues |= renderer.ShowsValueAxis;
      foreach (var series in context.Groups[g].Series)
        usesSecondary |= series.YAxisType == ChartAxisType.Secondary;
    }

    if (split)
      this.PrepareX(context, true);
    this.PrepareX(context, false);

    ComputeYRange(context, ChartAxisType.Primary, bounds);
    if (usesSecondary || area.Y2Axis.Visible)
      ComputeYRange(context, ChartAxisType.Secondary, bounds);
    else {
      context.Y2Min = context.YMin;
      context.Y2Max = context.YMax;
    }

    if (context.GroupCount == 1)
      context.Use(0).AdjustRanges(context);
    this.Companion?.AdjustRanges(context);
    ApplyViews(context);
    this.LayoutAxes(context, font, showsValues, usesSecondary || area.Y2Axis.Visible);
    if (area.IsSameFontSizeForAllAxes && SmallestLabels(area) is > 0 and var smallest) {
      _labelSize = smallest;
      this.LayoutAxes(context, font, showsValues, usesSecondary || area.Y2Axis.Visible);
      _labelSize = float.MaxValue;
    }

    if (area.Style3D is { Enable3D: true } style && context.GroupCount > 0)
      this.Deepen(context, style);
    for (var g = 0; g < context.GroupCount; ++g)
      context.Use(g).Layout(context);
    context.Labels = LabelArranger.Arrange(this, context);
  }

  /// <summary>What the points along one of the category axes are.</summary>
  private void PrepareX(ChartRenderContext context, bool second) {
    context.Turn(second);
    var (categorical, atValues, allIndexed, maxCount) = (false, this.BarsAtXValues && context.XAxis.ScaleType != ChartScaleType.Logarithmic, true, 0);
    for (var g = 0; g < context.GroupCount; ++g)
      if (context.Groups[g] is var group && group.OnSecondX == second) {
        if (group.Renderer.IsCategorical)
          (categorical, atValues) = (true, atValues && group.Renderer.StandsAtXValues);
        foreach (var series in group.Series) {
          allIndexed &= series.Indexed;
          maxCount = Math.Max(maxCount, series.Points.Count);
        }
      }

    atValues &= categorical && !allIndexed;
    (context.IsCategorical, context.AllIndexed) = (categorical && !atValues, allIndexed);
    context.BarStep = atValues ? StepOf(context) : 0;
    this.ComputeXRange(context, allIndexed, maxCount);
  }

  /// <summary>The smallest distance of two neighbours among the X values of the bars along an axis, 1 when there are no two.</summary>
  private static double StepOf(ChartRenderContext context) {
    var (buffer, count, step) = (context.Categories, 0, double.PositiveInfinity);
    for (var g = 0; g < context.GroupCount; ++g)
      if (context.Groups[g] is { Renderer.IsCategorical: true } group && group.OnSecondX == context.OnSecondX)
        foreach (var series in group.Series)
          for (var i = 0; i < series.Points.Count; ++i) {
            if (count == buffer.Length)
              Array.Resize(ref buffer, Math.Max(16, buffer.Length * 2));
            buffer[count++] = context.PlotX(series, i);
          }

    Array.Sort(buffer, 0, count);
    for (var i = 1; i < count; ++i)
      if (buffer[i] - buffer[i - 1] is > 0 and var way)
        step = Math.Min(step, way);
    context.SetCategories(buffer, 0);
    return double.IsFinite(step) ? step : 1;
  }

  private void GroupSeries(ChartArea area, ChartRenderContext context) {
    context.GroupCount = 0;
    foreach (var series in _drawn?.Items ?? []) {
      if (!series.Visible || !ReferenceEquals(this.AreaOf(series), area))
        continue;

      AddGroup(series.Renderer!, series.XAxisType == ChartAxisType.Secondary).Series.Add(series);
    }

    if (context.GroupCount == 0 && ReferenceEquals(area, this.DefaultArea) && this.RendererOf(this.ChartType) is { DrawsWithoutSeries: true } alone)
      AddGroup(alone, false);

    RendererGroup AddGroup(ChartRenderer renderer, bool second) {
      second &= renderer.UsesAxes;
      RendererGroup? group = null;
      for (var g = 0; g < context.GroupCount; ++g)
        if (ReferenceEquals(context.Groups[g].Renderer, renderer) && context.Groups[g].OnSecondX == second) {
          group = context.Groups[g];
          break;
        }

      if (group is null) {
        if (context.GroupCount == context.Groups.Count)
          context.Groups.Add(new());
        group = context.Groups[context.GroupCount++];
        group.Renderer = renderer;
        group.OnSecondX = second;
        group.Series.Clear();
      }

      return group;
    }
  }

  private void ComputeXRange(ChartRenderContext context, bool allIndexed, int maxCount) {
    var axis = context.XAxis;
    axis.Layout.ValueType = DatesOf(context, axis);
    if (context.IsCategorical) {
      var buffer = context.Categories;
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
            if (series.Indexed || context.Groups[g].OnSecondX != context.OnSecondX)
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
        if (context.Groups[g].OnSecondX != context.OnSecondX)
          continue;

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

      context.SetCategories(buffer, count);
      context.XMin = -0.5;
      context.XMax = context.CategoryCount - 0.5;
      axis.Layout.Slots = context.CategoryCount;
      axis.Layout.Interval = Math.Max(1, axis.Interval is double.NaN ? 1 : Math.Round(axis.Interval));
      return;
    }

    context.SetCategories(context.Categories, 0);
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    for (var g = 0; g < context.GroupCount; ++g)
      if (context.Groups[g].OnSecondX == context.OnSecondX)
        context.Use(g).MeasureX(context, ref min, ref max);

    if (min > max)
      (min, max) = (0, 1);

    // Bars have room at both ends: as far as to a neighbour, or their own width without a margin.
    if (context.BarStep is > 0 and var step) {
      var room = axis.IsMarginVisible || min == max ? step : step * Renderers.BarRenderer.PointWidth / 2;
      (min, max) = (min - room, max + room);
    }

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
      (min, max, interval) = LogBounds(min, max, axis.LogarithmBase);
    else if (context.BarStep > 0)
      interval = (max - min) / context.BarStep <= 20 ? context.BarStep // as in DataVisualization
        : ChartAxis.CalculateNiceBounds(min, max, axis.StepsFor(context.IsHorizontal ? context.Bounds.Height : context.Bounds.Width, 80)).Interval;
    else if (min == max)
      (min, max, interval) = (min - 1, max + 1, 1);
    else
      (min, max, interval) = ChartAxis.CalculateNiceBounds(min, max, axis.StepsFor(context.IsHorizontal ? context.Bounds.Height : context.Bounds.Width, 80));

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
    var ticks = axis.StepsFor(length, 50);
    double interval;
    var unit = ChartIntervalType.Number;
    if (dates)
      (min, max, interval, unit) = DateBounds(axis, min, max);
    else if (logarithmic)
      (min, max, interval) = LogBounds(min, max, axis.LogarithmBase);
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
    if (fixedRange is null && !dates && !context.InvertsValues && ScaleBreaks.Find(context, axis, min, max, ticks) is { } parts) {
      axis.Layout.Segments = parts;
      (min, max, interval) = (parts[0].Min, parts[^1].Max, parts[0].Interval);
    }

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
        if (axis.IsXAxis && context.Groups[g].OnSecondX != context.OnSecondX)
          continue;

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

  /// <summary>Whole powers of the base around a positive range; the interval counts them.</summary>
  private static (double Min, double Max, double Interval) LogBounds(double min, double max, double @base) {
    if (max <= 0)
      return (1, @base, 1);

    if (min <= 0)
      min = max / 1000;

    var low = Math.Pow(@base, Math.Floor(Math.Log(min, @base) + 1e-9));
    var high = Math.Pow(@base, Math.Ceiling(Math.Log(max, @base) - 1e-9));
    return (low, high <= low ? low * @base : high, 1);
  }

  private void LayoutAxes(ChartRenderContext context, Font font, bool showValues, bool showSecondary) {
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
    x.Layout.Shown = x.Visible && (!context.SplitsX || x.Enabled == ChartAxisEnabled.True || UsesFirstX(context));
    y.Layout.Shown = y.Visible && showValues;
    y2.Layout.Shown = showSecondary;
    if (context.SplitsX && x2 is not null)
      x2.Layout.Shown = x2.Enabled != ChartAxisEnabled.False;
    if (!this.ShowEmptyAxes && IsEmpty(context))
      foreach (var axis in (ReadOnlySpan<ChartAxis?>)[x, y, y2, x2])
        if (axis is not null && axis.Enabled != ChartAxisEnabled.True)
          (axis.Layout.Shown, axis.Layout.Off) = (false, true);
    showSecondary = y2.Layout.Shown;
    bounds = this.WithoutBars(bounds, area);
    context.Turn(false);
    x.Layout.Min = context.XMin;
    x.Layout.Max = context.XMax;
    y.Layout.Min = context.YMin;
    y.Layout.Max = context.YMax;
    y2.Layout.Min = context.Y2Min;
    y2.Layout.Max = context.Y2Max;

    if (x2 is not null) {
      x2.Layout.Edge = horizontal ? AxisEdge.Right : AxisEdge.Top;
      if (context.SplitsX) {
        context.Turn(true);
        (x2.Layout.Min, x2.Layout.Max) = (context.XMin, context.XMax);
      } else
        MirrorX(x2, x);
      x2.Layout.Shown &= !x2.Layout.Off;
    }

    this.TickLabels(context, x);
    ValueTicks(context, y);
    if (showSecondary)
      ValueTicks(context, y2);
    if (x2 is { Layout.Shown: true })
      this.TickLabels(context, x2);

    // The room each edge needs: labels, ticks and, below and above, titles.
    int left = gap, right = gap, top = 0, bottom = gap;
    var textHeight = this.Measure("0", font).Height;
    var titleAbove = 0;
    // The labels at the sides leave the plot half of the area, or a third between two of them.
    var beside = bounds.Width / ((horizontal ? x.Layout.Shown && x2 is { Layout.Shown: true } : y.Layout.Shown && showSecondary) ? 3 : 2) - gap * 2;
    // The upright axes first: what they take is what the level ones have to share.
    foreach (var axis in horizontal ? (ReadOnlySpan<ChartAxis?>)[x, x2, y, y2] : [y, y2, x, x2]) {
      if (axis is null || !axis.Layout.Shown)
        continue;

      context.For(axis);
      var layout = axis.Layout;
      var tick = this.TickRoom(axis) + this.BarRoom(axis, true);
      var level = layout.Edge is AxisEdge.Bottom or AxisEdge.Top;
      // Half of the last label stands beyond the plot, which leaves the labels less room to share.
      var beyond = level && layout.Count > 0 && !context.IsCategorical ? Math.Max(right, this.Measure(layout.Labels[layout.Count - 1], axis.LabelStyle.Font ?? font).Width / 2 + gap) : right;
      context.PlotArea = new(bounds.X + left, bounds.Y, Math.Max(1, bounds.Width - left - beyond), Math.Max(1, bounds.Height - (level ? 0 : textHeight * 3 / 2 + tick + gap * 2)));
      this.FitLabels(context, axis, font, level ? bounds.Height / 2 : beside - tick);
      if (!level)
        CutLabels(layout, beside - tick);
      int widest = LabelRoom(layout) + this.CustomRoom(axis, font), tallest = widest;
      var crossing = CrossingRoom(context, axis, bounds);
      if (level && layout.Angle != 0) {
        var (before, after) = Overhang(layout, context.PlotArea);
        left += before;
        right += after;
      }

      var title = axis.Title.Length > 0 ? this.Measure(axis.Title, axis.TitleFont ?? font).Height + gap : 0;
      switch (layout.Edge) {
        case AxisEdge.Left:
          left = Math.Max(left, widest + tick + gap * 2 - crossing);
          titleAbove = Math.Max(titleAbove, title);
          break;
        case AxisEdge.Right:
          right = Math.Max(right, widest + tick + gap * 2 - crossing);
          titleAbove = Math.Max(titleAbove, title);
          break;
        case AxisEdge.Bottom:
          bottom = Math.Max(bottom, Math.Max(0, tallest + tick + gap - crossing) + title);
          if (layout.Count > 0 && !showSecondary && layout.Angle == 0)
            right = Math.Max(right, layout.LabelBounds[layout.Count - 1].Width / 2 + gap);
          if (layout.Count > 0 && !y.Layout.Shown && !context.IsCategorical && layout.Angle == 0)
            left = Math.Max(left, layout.LabelBounds[0].Width / 2);
          break;
        case AxisEdge.Top:
          top = Math.Max(top, Math.Max(0, tallest + tick + gap - crossing) + title);
          break;
      }
    }

    top = Math.Max(top + titleAbove, textHeight / 2 + titleAbove);
    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[x, x2, y, y2])
      if (axis is { Layout.Shown: true, ArrowStyle: not ChartAxisArrowStyle.None }) {
        ref var room = ref top;
        if (IsLevel(axis))
          room = ref axis.Inverted ? ref left : ref right;
        else if (axis.Inverted)
          room = ref bottom;
        room = Math.Max(room, this.ArrowRoom(axis) + gap / 2 + (IsLevel(axis) || axis.Inverted ? 0 : titleAbove));
      }

    var plot = new Rectangle(bounds.X + left, bounds.Y + top, Math.Max(1, bounds.Width - left - right), Math.Max(1, bounds.Height - top - bottom));
    if (area.InnerPlace is { Auto: false } inner)
      plot = inner.Within(bounds);
    if (area.PlotAcross is var (from, to))
      plot = plot with { X = from, Width = to - from };
    if (area.PlotDown is var (upper, lower))
      plot = plot with { Y = upper, Height = lower - upper };
    context.PlotArea = plot;

    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[x, y, y2, x2]) {
      if (axis is null || !axis.Layout.Shown)
        continue;

      context.For(axis);
      var layout = axis.Layout;
      var tick = this.TickRoom(axis) + this.BarRoom(axis, true);
      var union = Rectangle.Empty;
      for (var i = 0; i < layout.Count; ++i)
        layout.Pixels[i] = axis.IsXAxis ? context.XToPixel(layout.Values[i]) : context.YToPixel(layout.Values[i], axis.AxisType);
      if (layout.Segments is null)
        this.ThinNumbers(layout);
      PlaceLine(context, axis);

      int last = -1, lastButOne = -1;
      for (var i = 0; i < layout.Count; ++i) {
        var pixel = layout.Pixels[i];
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
          AxisEdge.Left => new(layout.Marks - away, pixel),
          AxisEdge.Right => new(layout.Marks + away, pixel),
          AxisEdge.Top => new(pixel, layout.Marks - away),
          _ => new(pixel, layout.Marks + away),
        }, size);
        outer = layout.Staggered && !outer;
        layout.LabelBounds[i] = box;
        union = union.IsEmpty ? box : Rectangle.Union(union, box);
      }

      var custom = this.LayoutCustomRows(context, axis, font, tick + gap + LabelRoomOf(layout, tick + gap));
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
        AxisEdge.Left => new Rectangle(layout.Marks - tick, plot.Top, tick, plot.Height),
        AxisEdge.Right => new Rectangle(layout.Marks, plot.Top, tick, plot.Height),
        AxisEdge.Top => new Rectangle(plot.Left, layout.Marks - tick, plot.Width, tick),
        _ => new Rectangle(plot.Left, layout.Marks, plot.Width, tick),
      };
      layout.Bounds = union.IsEmpty ? line : Rectangle.Union(union, line);
    }

    this.PlaceBars(context);
  }

  /// <summary>How far the placed labels reach beyond <paramref name="away"/> pixels from where the marks start.</summary>
  private static int LabelRoomOf(AxisLayout layout, int away) {
    var room = 0;
    for (var i = 0; i < layout.Count; ++i)
      if (layout.LabelBounds[i] is { IsEmpty: false } box)
        room = Math.Max(room, layout.Edge switch {
          AxisEdge.Left => layout.Marks - box.Left,
          AxisEdge.Right => box.Right - layout.Marks,
          AxisEdge.Top => layout.Marks - box.Top,
          _ => box.Bottom - layout.Marks,
        } - away);
    return room;
  }

  /// <summary>The second category axis shows the range of the first, in steps of its own when it asks for them.</summary>
  private static void MirrorX(ChartAxis second, ChartAxis first) {
    AxisLayout from = first.Layout, to = second.Layout;
    to.Shown = second.Enabled == ChartAxisEnabled.True;
    (to.Min, to.Max, to.Slots, to.ValueType) = (from.Min, from.Max, from.Slots, from.ValueType);
    (to.Interval, to.IntervalType) = second.Interval > 0
      ? (second.Interval, ChartIntervals.IsDate(second.IntervalType) ? second.IntervalType : ChartIntervalType.Number)
      : (from.Interval, from.IntervalType);
  }

  /// <summary>Whether no series of an area has a point.</summary>
  private static bool IsEmpty(ChartRenderContext context) {
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series)
        if (series.Points.Count > 0)
          return false;
    return true;
  }

  /// <summary>Whether a series runs along the first category axis.</summary>
  private static bool UsesFirstX(ChartRenderContext context) {
    for (var g = 0; g < context.GroupCount; ++g)
      if (!context.Groups[g].OnSecondX)
        return true;
    return false;
  }

  /// <summary>How far an axis' marks reach out of the plot.</summary>
  private int TickRoom(ChartAxis axis) => Math.Max(this.TickLength(axis, axis.MajorMark, true).Outside, this.TickLength(axis, axis.MinorMark, false).Outside);

  /// <summary>How long an axis' marks are on each side of it.</summary>
  private (int Outside, int Inside) TickLength(ChartAxis axis, ChartTickMark? mark, bool major) {
    if (mark is null ? !major : !mark.Enabled)
      return default;

    var length = mark is { Size: > 0 and var size }
      ? Math.Max(1, (int)Math.Round(size * (axis.Layout.Edge is AxisEdge.Top or AxisEdge.Bottom ? this.Extent.Height : this.Extent.Width) / 100))
      : this.Scale(major ? axis.MajorTickLength : (axis.MajorTickLength + 1) / 2);
    return (mark?.TickMarkStyle ?? ChartTickMarkStyle.OutsideArea) switch {
      ChartTickMarkStyle.OutsideArea => (length, 0),
      ChartTickMarkStyle.InsideArea => (0, length),
      ChartTickMarkStyle.AcrossAxis => ((length + 1) / 2, length / 2),
      _ => default,
    };
  }

  /// <summary>
  /// Whether a label is one <see cref="ChartLabelStyle.IsEndLabelVisible"/> hides. The labels of numbers have ends only
  /// where the first stands at the start of the axis: otherwise it sets <paramref name="hidden"/> to <see langword="false"/>.
  /// </summary>
  private static bool IsEndLabel(ChartAxis axis, double value, double distance, ref bool hidden) {
    var layout = axis.Layout;
    if (hidden && layout.Count == 0 && value - layout.Min is var way && way > distance * 1e-9 && way < distance && !(axis.ScaleType == ChartScaleType.DateTime || ChartIntervals.IsDate(layout.ValueType)))
      hidden = false;
    return hidden && (value - layout.Min <= distance / 2 || layout.Max - value <= distance / 2);
  }

  /// <summary>The ticks of the category axis: one per slot, or every interval of the range.</summary>
  private void TickLabels(ChartRenderContext context, ChartAxis axis) {
    context.For(axis);
    var allIndexed = context.AllIndexed;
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
    var hidden = !axis.LabelStyle.IsEndLabelVisible && layout.Slots == 0;
    for (var walk = ChartIntervals.Walk(axis, axis.LabelStyle); layout.Count < 500 && walk.MoveNext();) {
      var value = walk.Current;
      if (IsEndLabel(axis, value, walk.Distance, ref hidden))
        continue;

      layout.Add(value, context.IsCategorical ? this.CategoryLabel(context, (int)value, allIndexed)
        : allIndexed ? this.IndexLabel(context, (int)Math.Round(value) - 1) ?? axis.FormatValue(value) : ValueLabel(context, value) ?? axis.FormatValue(value));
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

    if (layout.Segments is { } segments) {
      layout.OwnLabels = false;
      foreach (var part in segments)
        for (var value = Math.Ceiling(part.Min / part.Interval - 1e-9) * part.Interval + 0d; value <= part.Max + part.Interval * 1e-9 && layout.Count < 100; value += part.Interval)
          layout.Add(value, axis.FormatValue(value));
      return;
    }

    var interval = layout.Interval;
    if (!(interval > 0))
      return;

    // A renderer's own texts (names of rows, dates) give way to a format the axis sets.
    var renderer = context.GroupCount == 1 && string.IsNullOrEmpty(axis.LabelStyle.Format) && axis.ScaleType == ChartScaleType.Linear ? context.Use(0) : null;
    layout.OwnLabels = axis.LabelStyle.HasOwnInterval || !axis.LabelStyle.IsEndLabelVisible;
    var hidden = !axis.LabelStyle.IsEndLabelVisible && layout.Slots == 0;
    for (var walk = ChartIntervals.Walk(axis, axis.LabelStyle); layout.Count < 500 && walk.MoveNext();)
      if (!IsEndLabel(axis, walk.Current, walk.Distance, ref hidden))
        layout.Add(walk.Current, renderer?.FormatAxisValue(context, walk.Current) ?? axis.FormatValue(walk.Current));
  }

  private static void LogTicks(ChartAxis axis) {
    var layout = axis.Layout;
    if (layout.Min <= 0)
      return;

    var step = Math.Max(1, (int)Math.Round(layout.Interval));
    for (var exponent = Math.Ceiling(Math.Log(layout.Min, axis.LogarithmBase) - 1e-9); exponent <= Math.Log(layout.Max, axis.LogarithmBase) + 1e-9 && layout.Count < 100; exponent += step) {
      var value = Math.Pow(axis.LogarithmBase, exponent);
      layout.Add(value, axis.FormatValue(value));
    }
  }

  /// <summary>The label of a category slot: the axis' category, a point's axis label, or the slot's X value.</summary>
  internal string CategoryLabel(ChartRenderContext context, int slot, bool allIndexed) {
    var axis = context.XAxis;
    for (var g = 0; g < context.GroupCount; ++g) {
      if (context.Groups[g].OnSecondX != context.OnSecondX)
        continue;

      var at = context.GroupIndex;
      var own = context.Use(g).GetCategoryLabel(context, slot);
      context.Use(at);
      context.For(axis);
      if (own is not null)
        return own;
    }

    if (axis.Categories is { } categories && slot < categories.Length)
      return categories[slot];

    if (allIndexed)
      return this.IndexLabel(context, slot) ?? axis.FormatValue(slot + 1);

    var x = context.Categories[slot];
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].OnSecondX == context.OnSecondX ? context.Groups[g].Series : [])
        foreach (var point in series.Points.Items)
          if (point.XValue == x && !string.IsNullOrEmpty(point.ShownAxisLabel))
            return point.ShownAxisLabel;

    return axis.FormatValue(x);
  }

  /// <summary>
  /// The axis label of a point at an X value where bars stand at theirs. Other values have none where a series is labelled
  /// from its first to its last point.
  /// </summary>
  private static string? ValueLabel(ChartRenderContext context, double value) {
    if (!(context.BarStep > 0))
      return null;

    var labelled = false;
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].OnSecondX == context.OnSecondX ? context.Groups[g].Series : []) {
        var points = series.Points.Items;
        labelled |= points is [{ ShownAxisLabel.Length: > 0 }, ..] and [.., { ShownAxisLabel.Length: > 0 }];
        foreach (var point in points)
          if (Math.Abs(point.XValue - value) < context.BarStep * 1e-6 && point.ShownAxisLabel is { Length: > 0 } label)
            return label;
      }

    return labelled ? string.Empty : null;
  }

  /// <summary>The axis label of the <paramref name="index"/>th point of the first series that has one.</summary>
  private string? IndexLabel(ChartRenderContext context, int index) {
    if (index < 0)
      return null;

    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].OnSecondX == context.OnSecondX ? context.Groups[g].Series : [])
        if (index < series.Points.Count && series.Points.Items[index].ShownAxisLabel is { Length: > 0 } label)
          return label;

    // Points without X values of a series of dates count the days, as in DataVisualization, once there is a format for them.
    if (context.XAxis.LabelStyle.Format is { Length: > 0 } format)
      for (var g = 0; g < context.GroupCount; ++g)
        foreach (var series in context.Groups[g].OnSecondX == context.OnSecondX ? context.Groups[g].Series : [])
          if (ChartIntervals.IsDate(series.XValueType) && AllAtZero(series))
            return DateTime.FromOADate(index + 1).ToString(format, CultureInfo.CurrentCulture);

    return null;
  }

  #endregion

  private static Rectangle Shrink(Rectangle bounds, int left = 0, int top = 0, int right = 0, int bottom = 0)
    => new(bounds.X + left, bounds.Y + top, Math.Max(0, bounds.Width - left - right), Math.Max(0, bounds.Height - top - bottom));
}
