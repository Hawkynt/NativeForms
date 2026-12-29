# Chart

> An owner-drawn chart in its own package: series of points drawn as lines, splines, steps, areas, stacked areas, columns, bars, stacked and 100 % stacked columns and bars, pies, donuts, scatters, bubbles, candlesticks and OHLC bars, in one or more chart areas with their axes, keyed by legends and headed by titles. The model follows the WinForms DataVisualization chart, so imported charts keep working. For dashboards, reports and any data that reads better as a picture.

`Hawkynt.NativeForms.Charting.Chart` · package: `Hawkynt.NativeForms.Charting` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
using Hawkynt.NativeForms.Charting;

var chart = new Chart { Dock = DockStyle.Fill, ChartType = ChartType.Column, Title = "Revenue" };
var north = chart.Series.Add("North");
north.Points.AddXY("Q1", 12);
north.Points.AddXY("Q2", 17);
north.Points.AddXY("Q3", 9);
chart.Series.Add("South").Points.DataBindY(new[] { 8d, 11d, 15d });
chart.YAxis.Title = "kEUR";

var trend = chart.Series.Add("Trend");
trend.ChartType = ChartType.Spline;            // series of different types share an area
trend.Points.DataBind(orders, o => o.Quarter, o => o.Average);

chart.DataPointClicked += (_, e) => Console.WriteLine($"{e.Series.Name}: {e.DataPoint.YValues[0]}");
```

`Chart` lives in a package of its own so the core stays small: `dotnet add package Hawkynt.NativeForms.Charting`.
The designer lists it in the toolbox under *Data & visualization* and shows the areas, series and points its designer code
builds, see [Charts on the surface](../designer.md#charts-on-the-surface).

## Model

| Type | What it is |
|---|---|
| `ChartSeries` | `Name`, `Points`, `ChartType` (`null` takes the chart's), `Color`, `BorderColor`, `LineWidth`, `LineStyle`, `ShowMarkers`, `MarkerStyle`, `MarkerSize`, `MarkerColor`, `ChartArea`, `Legend`, `LegendText`, `IsVisibleInLegend`, `Palette` (colours for its points, one after another), `ToolTip`, `LabelToolTip`, `LegendToolTip`, `IsValueShownAsLabel`, `LabelFormat`, `XAxisType`, `YAxisType` (primary or secondary value axis), `IsXValueIndexed`, `Visible`, `EmptyPointStyle` (its `Color` draws the line over empty points, its `MarkerStyle` the points; a gap unless set), `SmartLabelStyle`, the look below and `Options` for what only some types know. |
| `ChartPoint` | `XValue`, `YValues` (one value; high, low, open, close for financial types; value and size for bubbles), `AxisLabel`, `Label`, `LegendText`, `ToolTip`, `LabelToolTip`, `LegendToolTip`, `IsVisibleInLegend` (pies), `Color`, `MarkerStyle`, `IsValueShownAsLabel`, `IsEmpty`, and the look below where it differs from its series. |
| `ChartPointCollection` | `AddXY(x, y…)` (a string or date X becomes a category or date), `AddY(y…)`, `DataBindXY(xs, ys…)`, `DataBindY(ys…)`, typed `DataBind(items, x, y)` / `DataBindY(items, y)`; `FindByValue`, `FindAllByValue`, `FindMaxByValue`, `FindMinByValue` by `"X"`, `"Y"`, `"Y2"`…. |
| `ChartArea` | `Name`, `XAxis`, `YAxis`, `Y2Axis`, `X2Axis` (at the opposite side, with the range of the series on it (`XAxisType`), or the categories once more when enabled without any), `BackColor`, `BorderColor`, `BorderWidth`, `Position` and `InnerPlotPosition` (percent; automatic until set, and then tell where the area lies), `Visible`, `CursorX`, `CursorY`, `Area3DStyle` ([3-D areas](#3-d-areas)) and the surface settings below. Empty `ChartAreas` uses one implicit area; `chart.XAxis`/`YAxis` are its axes. |
| `ChartAxis` | `Minimum`/`Maximum` (`NaN` follows the data), `Interval` with `IntervalType` (a number or years to milliseconds) and `IntervalOffset`, `Enabled` (`Auto`, `True`, `False`), `ScaleType` (`Linear`, `Logarithmic`, `DateTime`), `Inverted`, `LineDashStyle`, `TitleAlignment` of a level axis, `ToolTip`, `IsStartedFromZero`, `IsMarginVisible`, `Title`, `TitleFont`, `TitleColor`, `LabelStyle` (`Enabled`, `Format`, `Font`, `ForeColor`, `Angle`, `IsStaggered`), `IsLabelAutoFit`, `LabelAutoFitStyle`, `LabelAutoFitMinFontSize`/`MaxFontSize`, `MajorGrid`/`MinorGrid` (`Enabled`, `LineColor`, `LineWidth`, `LineDashStyle`, `Interval`), `StripLines`, `CustomLabels`, `ScaleView`, `ScrollBar`, `Categories`, `Visible`. |
| `ChartSmartLabelStyle` | `ChartSeries.SmartLabelStyle`: value labels that would cover another label or a marker move around their point (`MovingDirection`), up to `MaxMovingDistance` pixels away and with a line back to it (`CalloutStyle`, `CalloutLineColor`…), and are left out where nothing is free (`IsOverlappedHidden`). `Enabled` is on. Texts at an anchor (`ChartAnnotation.SmartLabelStyle`) do the same. |
| `ChartScaleView` | The part of an axis that is shown: `Position`, `Size` (`NaN` shows all) and their units, `Zoom`, `ZoomReset`, `Scroll`, `ViewMinimum`, `ViewMaximum`, `SmallScrollSize`, `MinSize`, `Zoomable`. |
| `ChartScrollBar` | Moves the view, beside the plot while the axis is zoomed: `Enabled`, `Size`, `ButtonStyle` (scroll buttons and one that takes the last zoom back), `IsPositionedInside`, `BackColor`, `ButtonColor`, `LineColor`. |
| `ChartCursor` | A line at a value and a range beside it: `Position`, `SelectionStart`, `SelectionEnd`, `Interval` they are rounded to, `IsUserEnabled` (a click sets it), `IsUserSelectionEnabled` (a drag selects, and zooms where the view is `Zoomable`), `AutoScroll`, colours and line style. |
| `ChartCustomLabel` | A label between two values of an axis: `FromPosition`, `ToPosition`, `Text`, `RowIndex` (0 replaces the automatic labels, further rows lie beyond), `LabelMark` (`SideMark`, `Box`, `LineSideMark`), `GridTicks`, `ForeColor`, `MarkColor`, `ToolTip`. |
| `ChartScaleBreakStyle` | `ChartAxis.ScaleBreakStyle`: `Enabled` leaves out the ranges the data skips, up to `MaxNumberOfBreaks`, once they take `CollapsibleSpaceThreshold` percent of the axis; `BreakLineStyle` (`Ragged`, `Wave`, `Straight`, `None`), `Spacing`, `StartFromZero`, `LineColor`, `LineWidth`, `LineDashStyle`. |
| `ChartStripLine` | A band or line at a value of an axis: `IntervalOffset`, `StripWidth` (0 is a line), `Interval` to repeat it, `Text` with `TextAlignment` (or its column `Alignment` and row `LineAlignment`) and `TextOrientation`, `BackColor`, `BorderColor`, `BorderWidth`, `BorderDashStyle`. |
| `ChartLegend` | `Name`, `Position` (`ChartDocking`), `Alignment` (`Near`, `Center`, `Far`), `LegendStyle` and `TableStyle` (or `Orientation`), `TextColor`, `BackgroundColor`, `BorderColor`, `BorderWidth`, `Font`, `IsTextAutoFit`, `AutoFitMinFontSize`, `LegendItemOrder` (`Auto` turns stacks round, so that the items lie like the parts), `Title` with its font, colours, alignment and `TitleSeparator`, `InterlacedRows`, `Visible`. Empty `Legends` shows one implicit legend on the right while `ShowLegend` is on. |
| `LegendItem` | An entry of the application's own in `CustomItems`, after those of the series: `Text`, `Color`, `SymbolType` (`Rectangle`, `Circle`, `Line`, `Marker`), marker, border and shadow settings, `ToolTip`, `Enabled`. With `Cells` it is a row of `LegendCell`s (`CellType`, `Text`, `CellSpan`, `Alignment`, colours, `Font`, `ToolTip`). |
| `LegendCellColumn` | What a legend shows of every series, in `CellColumns`: a symbol or a `Text` with `#LEGENDTEXT`, `#SERIESNAME`, `#TOTAL`, `#AVG`, `#MIN`, `#MAX`, `#FIRST`, `#LAST` and an optional `{format}`, under a `HeaderText`. |
| `ImageAnnotation` | An image over the chart: `Image`, `ImageWrapMode`, `ImageTransparentColor`; as large as the image unless sized. |
| `ChartTitle` | `Text`, `Font`, `ForeColor`, `BackColor`, `Docking`, `DockingOffset`, `Alignment`, `TextOrientation` (turned at the sides unless set), `ToolTip`, `Visible`; `chart.Title` and `chart.Subtitle` are the quick way to one heading. |
| `ChartBorderSkin` | The frame around the chart, `chart.BorderSkin`: `SkinStyle` (`Emboss`, `Raised`, `Sunken`, `FrameThin1`–`6`, `FrameTitle1`–`8`), `PageColor`, `BackColor`, `BackGradientStyle`, `BackSecondaryColor`, `BorderColor`, `BorderWidth`. The chart moves inside; the `FrameTitle` skins show its first top title in the frame. |

Labels (`LabelStyle`), grids, tick marks (`MajorTickMark`, `MinorTickMark`: `Enabled`, `TickMarkStyle`, `Size`, `LineColor`,
`LineWidth`, `LineDashStyle`) and strip lines have an `Interval`, `IntervalType` and `IntervalOffset` of their own; left alone they
follow the axis. Dates added to a series give the axis steps of the calendar; `XValueType` and `YValueType` say so for numbers
that stand for dates.

`Crossing` is the value of an axis at which the axis across it runs (`YAxis.Crossing = 0` puts the categories at zero);
`IsMarksNextToAxis = false` leaves marks and labels at the edge. `ArrowStyle` ends an axis in an arrow, `IsInterlaced` shades
every second step, `LogarithmBase` sets the factor between two steps of a logarithmic axis, and `IntervalAutoMode` says whether
an axis takes about five steps or as many as it has room for.

An area with `AlignWithChartArea` lines up with the area of that name: `AlignmentOrientation` picks the edges, `AlignmentStyle`
whether outer edges, plots, views and cursors go together.

A title or a legend sits at its side of the chart. `Position` of a title and `ElementPosition` of a legend put it at a place in
percent of the chart instead, where it takes no room; `DockedToChartArea` names the area it belongs to, on its plot or, with
`IsDockedInsideChartArea` off, beside its axes.

Areas, legends and titles share the settings of a surface: `BackGradientStyle` (`LeftRight`, `TopBottom`, `Center`,
`DiagonalLeft`, `DiagonalRight`, `HorizontalCenter`, `VerticalCenter`) runs from the back colour to `BackSecondaryColor`,
`ShadowOffset` and `ShadowColor` cast a shadow, `BorderDashStyle` breaks the line around it. `BackHatchStyle` draws a pattern instead of a gradient. The
chart, its strips and its skin have these settings of the fill too. A title without a back colour casts the shadow of its
letters.

Every one of them can show an image: `BackImage` is a name in `chart.Images` or the path of a file, `BackImageWrapMode`
repeats it (`Tile`, `TileFlipX`, `TileFlipY`, `TileFlipXY`), stretches it (`Scaled`) or lays it down once (`Unscaled`, at
`BackImageAlignment`), and `BackImageTransparentColor` is left out of it. Series and points have the same settings, and a
`MarkerImage`; a `LegendItem` has `Image` and `MarkerImage`, a `LegendCell` an `Image` with its `ImageSize`. A file is read
once.

Series have a gradient, a shadow and a pattern (`BackHatchStyle`, the colour over `BackSecondaryColor`) too, markers a line
around them (`MarkerBorderColor`, `MarkerBorderWidth`) and a `MarkerStep`, value labels a ground, a frame and a `LabelAngle`.
A point has the same settings, with `BorderColor`, `BorderWidth`, `BorderDashStyle`, `MarkerSize`, `MarkerColor`,
`LabelForeColor`, `LabelFormat` and `Font`; those it does not set are its series'.

Shapes and labels follow `ChartSeries.Options`:

| Options | What they do |
|---|---|
| `PointWidth`, `PixelPointWidth`, `MinPixelPointWidth`, `MaxPixelPointWidth`, `DrawSideBySide`, `StackedGroupName`, `DrawingStyle` | Width and shading (`Cylinder`, `Emboss`, `LightToDark`, `Wedge`) of bars; bars behind each other; stacks beside each other. |
| `LabelPlacement` | Where value labels stand: around a point, inside a lying bar. |
| `SolidFill` | Areas, ranges, radars and bubbles in the full colour of the series instead of a translucent one. |
| `LineTension`, `ShowMarkerLines` | How far a spline swings; lines from the points of an area down to its base. |
| `PieStartAngle`, `PieDrawingStyle`, `PieLabelStyle`, `PieLineColor`, `LabelsRadialLineSize`, `LabelsHorizontalLineSize`, `Exploded`, `HoleRatio` | Turn, shading, labels beside the pie, slices pulled out, the hole of a donut. |
| `CollectedThreshold`, `CollectedLabel`, `CollectedLegendText`, `CollectedColor`, `CollectedToolTip`, `CollectedSliceExploded` | Small slices drawn as one. |
| `BubbleMaxSize`, `BubbleMinSize`, `BubbleScaleMin`, `BubbleScaleMax`, `BubbleUseSizeForLabel` | How large bubbles are. |
| `RadarDrawingStyle`, `RoundWeb`, `CircularLabelsStyle` | The series of a radar as area, line or markers, of a polar chart as line or markers; round or straight rings; names level, along the circle or along the spokes. |
| `BoxPlotSeries`, `BoxPlotPercentile`, `BoxPlotWhiskerPercentile`, `ShowAverage`, `ShowMedian`, `ShowUnusualValues` | Boxes worked out from other series, and what they show. |
| `ErrorBarSeries`, `ErrorBarType`, `ErrorBarAmount`, `ErrorBarStyle`, `ErrorBarCenterMarkerStyle`, `ErrorBarCenterLine` | Whose values error bars stand on, how long they are (`FixedValue`, `Percentage`, `StandardDeviation`, `StandardError`), which half shows, and what marks the value. |

A point has `DrawingStyle`, `LabelPlacement`, `PieLabelStyle` and `Exploded` of its own.

As in WinForms the options can be set as text: `series["PointWidth"] = "0.5"`, `point["Exploded"] = "true"` or
`series.CustomProperties = "DrawingStyle=Cylinder, PointWidth=0.6"`. Names the chart does not know are kept with the element.

Areas, legends and titles are found by name (`chart.Series["Revenue"]`, `series.ChartArea = "Prices"`).

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `ChartType` | `ChartType` | `Line` | The type of every series that does not set its own. |
| `ColorPalette` | `ChartColorPalette` | `Theme` | The colours series take in turn: `Theme` derives them from the accent (pure colours in high contrast); the WinForms palettes (`BrightPastel`, `Bright`, `Pastel`, `Excel`, `Berry`, …) and `Custom` with `CustomColors`. |
| `ShowLegend` | `bool` | `true` | Whether the implicit legend shows while `Legends` is empty. |
| `BarsAtXValues` | `bool` | `false` | Columns, bars, stacks, range bars and box plots stand at their X values, numbers or dates, as wide as the smallest distance allows, instead of one slot each: weekends and other gaps show, `Interval` counts in values. Points without X values and logarithmic axes keep their slots. |
| `StepsFromMinimum` | `bool` | `false` | With a `Minimum` and an `Interval` a value axis counts from the minimum (3, 8, 13) instead of from zero (5, 10, 15). |
| `ShowEmptyAxes` | `bool` | `true` | Whether an area without a point to show keeps its axes, grid and strip lines; an axis that is `ChartAxisEnabled.True` always stays. |
| `ShowDataLabels` / `DataLabelPosition` | `bool` / `ChartDataLabelPosition` | `false` / `Top` | Value labels on every point (a series' `IsValueShownAsLabel` does it for one). |
| `DataLabelsShowNames` | `bool` | `false` | Value labels show a point's `AxisLabel` where it has one. |
| `TitleFont` / `TitleColor`, `SubtitleFont` / `SubtitleColor` | `Font?` / `Color` | `null` / `Empty` | Look of the two headings; unset, the title is the chart's font larger and bold in the theme's text colour, the subtitle the chart's font in the muted one. |
| `EnableTooltips` | `bool` | `true` | Hover tips: the point's `ToolTip`, or series, X and value; `ToolTip` of legend items, axes, titles and annotations, `LabelToolTip` on value labels. |
| `SelectionMode` | `ChartSelectionMode` | `None` | `Single`, `Multiple` or `Series`: clicking selects points. |
| `EnableCrosshair` | `bool` | `false` | A crosshair follows the pointer over the plot. |
| `BorderlineColor` / `BorderlineWidth` / `BorderlineDashStyle` | | `Empty` / `0` / `Solid` | A frame around the whole chart. |
| `EnableAnimation` | `bool` | `false` | Whether the data appears in motion when it is first shown; not where the desktop asks for reduced motion. |
| `AnimationStyle` / `AnimationDuration` | `ChartAnimationStyle` / `int` | `Grow` / `500` | `Fade`, `Grow`, `Slide`, `Bounce` or `None`, and the milliseconds it takes. |
| `ChartPadding` | `int` | `8` | The room around the content. |

### Methods and events

| Name | Description |
|---|---|
| `HitTest(x, y)` | What is under a point: `ChartHitTestResult` with `ElementType` (`DataPoint`, `DataPointLabel`, `Legend`, `LegendItem`, `LegendTitle`, `LegendHeader`, `Axis`, `AxisLabel`, `AxisTitle`, `TickMarks`, `Gridlines`, `StripLines`, `Title`, the parts of a scroll bar such as `ScrollBarThumbTracker`, `PlotArea`, `None`), the `Object` that was hit, the series and point index. |
| `Serializer` | Saves the chart to XML, loads it and resets it, whole or in part: see [Files and templates](#files-and-templates). |
| `DataManipulator` | Sorts, fills, filters and groups points: see [Sorting, filtering and grouping points](#sorting-filtering-and-grouping-points). |
| `LoadTemplate(file)` | Gives the chart the look of a template and leaves its data. |
| `Animate()` | Shows the data in motion again, as after new data. |
| `DataPointClicked` / `DataPointHovered` | A point was clicked or came under the pointer. |
| `LegendItemClicked` | A legend item was clicked; unless handled, it hides or shows its series (or its slice). |
| `SelectionChanged` | The selected points changed; `e.SelectedPoints` are those selected now. |
| `Customize` | Before each layout pass: adjust series, axes or labels from the data. |
| `AxisViewChanging` / `AxisViewChanged` | The user zooms or scrolls; the first can change the position and size. |
| `AxisScrollBarClicked` | A part of a scroll bar was clicked; `IsHandled` keeps the chart from acting on it. |
| `CursorPositionChanging` / `CursorPositionChanged`, `SelectionRangeChanging` / `SelectionRangeChanged` | The user moves a cursor or selects a range. |
| `PrePaint` / `PostPaint` | Before and after the chart and each of its titles, areas, series, legends and legend cells: `ChartElement` is the part, `Position` its place in percent. Draw with `Graphics`, or with `ChartGraphics`, which turns percent and axis values into pixels. |
| `GetToolTipText` | Asks for the tip of what the pointer is on, with every move: `HitTestResult`, `X`, `Y`; `Text` starts with the tip of the chart's own, an empty one shows none. |

### Chart types

Each type is drawn by a `ChartRenderer`; `ChartRenderers.Register` replaces one or adds your own for a
type, statically and without reflection. The basic types are `Line`, `Spline`, `Step`, `Area`, `SplineArea`, `StepArea`,
`StackedArea`, `StackedArea100`, `Column`, `Bar`, `StackedColumn`, `StackedBar`, `StackedColumn100`,
`StackedBar100`, `Pie`, `Donut`, `Scatter`, `Bubble`, `Candlestick` and `OHLC`. A renderer computes its
geometry in `Layout` (once per change of data, size or theme) into reusable buffers, and `Render` only
draws it, so a repaint allocates nothing.

Further types, by what they are for. `YValues` lists what a point holds when it is more than one value;
categories come from `AxisLabel` or `XValue` as for columns.

| Type | What it shows | `YValues` |
|---|---|---|
| **Comparison** | | |
| `DivergingStackedBar` | Lying bars stacked away from a centre line, negative values left, positive right, on one symmetric scale. | |
| `Lollipop`, `DotPlot` | A dot per value: upright on a stem from zero, or lying on a guide line. | |
| `Dumbbell` | One row per category, the dots of all series joined from lowest to highest. | |
| `Bullet` | A bar against a target over bands of ranges; without ranges no bands. | value, target, end of each range… |
| `Radar` | A polygon per series over one spoke per category. | |
| `Polar` | Points by angle (X, clockwise from the top) and distance, joined by an open line. The range of the category axis is the whole circle, 0 to 360 by default, its `Crossing` the direction of 0, its `Interval` the step of the spokes. | |
| `PolarArea`, `Nightingale` | Slices of equal angle: the radius or the area follows the value. | |
| `RangePlot` | A capped line per point with a dot at an optional middle. | low, high, middle |
| `RangeColumn`, `RangeBar` | Bars from one value to another, upright or lying; several points may share a category. | from, to |
| `SmallMultiples` | A panel with a line per series, all on one scale, headed by the series' name. | |
| **Trend** | | |
| `StreamGraph` | Smooth bands stacked around a middle line; the band's width is the value, so the value axis is hidden. | |
| `Sparkline` | A bare line per series, each in its own row and scale, with a dot (and on request the value) at its end. | |
| `RangeArea`, `SplineRange` | The band between two values, with a line at an optional middle; `SplineRange` in curves. | low, high, middle |
| `BumpArea` | A band per series at its rank, rank 1 on top. | rank, optional width |
| `Barcode` | A stripe at each X value, the stronger the higher the value; a row per series. | |
| **Part to whole** | | |
| `SemiCircleDonut`, `NestedDonut` | A donut bent into a half circle; a ring per series with the same colours in each. | |
| `Treemap`, `ConvexTreemap`, `CircularTreemap` | A hierarchy as nested rectangles, straight-edged cells or packed circles, as large as their values. | |
| `Sunburst`, `Icicle` | A hierarchy as rings or rows, each node as wide as its children. | |
| `Waffle` | A hundred squares shared out by percent. | |
| `Unit`, `Parliament` | A dot per unit of the values, in a block or as seats in a half circle. | |
| `Mosaic`, `Marimekko` | A column per series, as wide as its total, divided by the shares of its points. | |
| **Distribution** | | |
| `Histogram`, `RadialHistogram` | Bars without gaps from `XValue` to the upper bound, or bent around a circle. | count, upper bound |
| `BoxPlot` | Box, whiskers, median, mean (a diamond) and outliers per point. | low, high, lower quartile, upper quartile, mean, median, outliers… |
| `Violin` | The density of a `SampledPoint`'s values, mirrored; a point with only the summary shows how dense each quarter is. | as `BoxPlot` |
| `Density`, `Ridgeline` | Smooth curves filled to the axis, over each other or a row per series. | |
| `Beeswarm`, `StripPlot`, `JitterPlot` | Every value of a series a dot in its column: moved aside, on one line, or scattered (the same way every time). | |
| `Horizon` | A row per series folded into `Options.Bands` bands, negative values in `Options.LowColor`. | |
| `Cumulative` | The running share of the total in steps, 0 to 100 %. | |
| `PopulationPyramid` | Two series back to back, amounts without a sign. | |
| `OneDimensionalHeatmap` | A row of shaded cells per series with a key. | |
| `ErrorBar` | How far each value may be off: a line with caps between two bounds. `Options.ErrorBarSeries` takes values, places and axes from another series, `ErrorBarType` works out the bounds. | value, lower, upper |
| **Correlation** | | |
| `CategoricalScatter`, `ConnectedScatter` | Markers over categories, or joined in point order with arrows. | |
| `QuadrantChart` | A scatter chart in quarters named by `Options.QuadrantNames`, meeting at `Options.CenterX`/`CenterY`. | |
| `Heatmap`, `MatrixChart` | A grid of shaded cells with a key; the matrix writes the values. | |
| `Contour` | The same grid as `Options.Levels` steps of height with lines between. | |
| `Correlogram`, `ScatterMatrix` | Every series against every other: the correlation coefficient, or a small scatter. | |
| `Hexbin` | Hexagons shaded by how many points they hold. | |
| **Ranking** | | |
| `OrderedBar` | Lying bars, the largest on top. | |
| `Slope`, `Bump` | A line per series named at its ends: from first to last value, or its rank at every category. | |
| `ParallelCoordinates` | An upright axis with its own scale per category, a line across them per series. | |
| `RadialBar` | A ring per point over three quarters of a circle, names in the gap. | |
| `TableChart`, `TableHeatmap` | The numbers: a column per series in its `LabelFormat`, a row per category; shaded on a scale per column. | |
| **Maps** | | |
| `Choropleth` | `MapRegion`s shaded by value, with a key. | |
| `BubbleMap`, `DotMap` | A circle or dot per place. | y, size |
| `GeographicHeatmap` | A glow where weighted places lie close together. | y, weight |
| `ConnectionMap` | Places and the `ChartLink`s between them, the wider the higher the value. | y, size |
| `TileMap` | Equal tiles: `ChartCell`s named by `AxisLabel`, or filled in row by row (`Options.Columns`). | |
| **Time** | | |
| `Timeline` | `new TimelineEvent(date, title, description)`: cards on both sides of a line of dates. | |
| `Gantt` | `new GanttTask(id, name, start, end, dependencies…)`: bars with their `Progress`, a diamond for a milestone, arrows from what they wait for. | end |
| `CalendarHeatmap` | A cell per day; more than a year stands year under year. | |
| `Seasonal` | The values of each month, quarter, week or day (`Options.Period`) over each other and their mean. X is a date with `XAxis.ScaleType = DateTime`, else a running number. | |
| `Spiral` | Shaded pieces along a spiral of `Options.Turns` turns. | |
| **Prices** | | |
| `Waterfall` | Changes, each from where the last one ended; a `new ChartTotal(name)` stands from zero to the sum so far. | |
| `Kagi`, `Renko`, `PointFigure` | The moves of a price without its time, in steps of `Options.BoxSize`, turning after `Options.ReversalAmount`. | price, or high, low, open, close |
| `ThreeLineBreak` | A line for every new high or low, without the time; it turns once the price breaks the last `Options.LinesInBreak` lines, 3 by default. | price, or high, low, open, close |
| **Special forms** | | |
| `Funnel`, `Pyramid` | Stages as wide, or as high, as their values. | |
| `Gauge`, `CircularGauge` | A dial per point from the `Minimum` to the `Maximum` of the value axis, 0 to 100 by default; the axis' `StripLines` are its zones. | |
| `WordCloud` | The names of the points between `Options.MinFontSize` and `MaxFontSize`; words that do not fit make all smaller. | |
| `Pictogram`, `IconArray` | Figures for `Options.UnitValue` each, or a hundred shared out; another `MarkerStyle` than the circle replaces the figure. | |
| `Venn`, `EulerDiagram` | Sets as points, or as series by their first point, and `new SetOverlap(value, names…)`. An Euler diagram makes areas follow the values. | |

Maps run from 0 to 100 to the right and upwards, or over the `Minimum` and `Maximum` of the axes, so projected
coordinates fit as they are; no map data is included. The regions of a map that is not a choropleth are drawn as
its land.

A grid is a row per series, or one series of `new ChartCell(row, column, value)`. Where the values lie on both
sides of zero the lower ones take `Options.LowColor`.

`ChartStatistics` turns raw values into points: `Histogram(values, bins)`, `Density(values)` and
`BoxPlot(values)`; `new SampledPoint("7a", values)` keeps the values for a violin.

Hierarchies are `ChartNode` points in one series; each has an `Id` and names its parent with `ParentId`:

```csharp
series.Points.Add(new ChartNode("media", "Media", 0));
series.Points.Add(new ChartNode("photos", "Photos", 74, parentId: "media"));
```

Settings only some types know are on `ChartSeries.Options`: `HoleRatio`, `Columns`, `UnitValue`,
`TreemapLayout`, `Bands`, `LowColor`, `CenterX`, `CenterY`,
`QuadrantNames`, `Levels`, `Period`, `Turns`, `ShowToday`,
`BoxSize`, `ReversalAmount`, `LinesInBreak`, `UsedYValue` (which value is the price), `MinFontSize`, `MaxFontSize`, and for the look of single types:

| Option | Types | Meaning |
|---|---|---|
| `RisingColor`, `FallingColor` | `Candlestick`, `OHLC`, `Waterfall`, `Kagi`, `Renko`, `PointFigure`, `ThreeLineBreak` | The colours of the ways up and down; without them those of `FinancialRenderer`, for all charts. With a `RisingColor` alone, falling prices take the `Color` of the series. |
| `NeckWidth`, `NeckHeight` | `Funnel` | A neck as a share of the plot; the stages narrow to it instead of to the next stage. |
| `StageLayout`, `StageGap`, `MinStageHeight` | `Funnel`, `Pyramid` | `Height`: stages as high as their values in a funnel that narrows evenly to its neck, or a pyramid from its base up; `Width`: a funnel as wide as its values at the ends of the stages; the space between and the least height, in percent. |
| `WeighsBySurface` | `Pyramid` | Layers weighed by the surface, with `StageLayout.Height`. |
| `StageBase`, `StageTilt` | `Funnel`, `Pyramid` | In a 3-D area: a round or a square base (a funnel is round, a pyramid square by default), and the tilt from -10 to 10 degrees that shows the upper or the lower end. |
| `StageLabelStyle`, `StageLabelsLeft`, `StageLabelAlignment` | `Funnel`, `Pyramid` | With a `StageLayout`: labels in the stages (top, middle, bottom), beside them, or in a column joined by lines (`PieLineColor`), right or left. |
| `OpenCloseStyle`, `OpenCloseMarks` | `OHLC` | Lines, triangles or a candle's body for the opening price, the closing one or both. |
| `LabelPrice` | `OHLC`, `Candlestick` | The price labels show; the highest by default. |
| `UsedHighValue`, `UsedLowValue`, `ProportionalSymbols` | `PointFigure` | The values rising and falling columns follow; whether symbols are as wide as high. |
| `MinPieSize` | `Pie`, `Donut` | The least size beside long labels, in percent. |
| `StartAngle`, `SweepAngle`, `ArcThickness` | `Gauge` | Where the scale begins, clockwise from the top, how far it goes round, and its thickness as a share of the radius. |
| `CellGap` | `Heatmap`, `MatrixChart`, `Treemap` | The gap between the cells. |
| `SymbolCount` | `IconArray` | How many figures are shared out, a hundred by default. |
| `CompletedColor`, `RemainingColor`, `ShowDependencies` | `Gantt` | The colours of what is done and what is left of all tasks, and whether arrows are drawn. |
| `LineColor`, `AlternateSides` | `Timeline` | The colour of the line, and whether events stand on both sides of it or all above. |

A renderer of your own derives from `ShapeRenderer`: override `LayoutShapes` and add rectangles, ellipses,
polygons, lines and texts to the `ChartShapes` it is given, each with the index of its series and point.
Painting, hover, selection and hit testing follow from that list.

### 3-D areas

`ChartArea.Area3DStyle.Enable3D` draws an area with depth. It works for every type with axes and for pies and donuts, which
face the viewer at an inclination of 0 and are seen from the edge at 90; round markers become balls and square ones cubes. Funnels and pyramids are bodies with a round or a square base (`StageBase`), tilted by `StageTilt`.
Radar and polar charts stay flat, as in the original, and so do the types it does not know (gauges, maps, treemaps).

```csharp
var style = chart.ChartAreas[0].Area3DStyle;
style.Enable3D = true;
style.Inclination = 20;   // around the horizontal axis, -90 to 90
style.Rotation = -30;     // around the vertical axis, -180 to 180; more than 90 shows the area from behind
style.Perspective = 10;   // the far end smaller; ends IsRightAngleAxes
```

| Setting | Effect |
|---|---|
| `IsRightAngleAxes` | The front stays as it is in a flat chart, the depth goes aside and up |
| `IsClustered` | Bars of several series stand side by side instead of behind each other; stacks share a place anyway |
| `PointDepth`, `PointGapDepth` | Depth of a series and the gap behind it, in percent of a bar's width (or of the least distance between points) |
| `ChartSeries.Options.PixelPointDepth`, `PixelPointGapDepth` | The same in pixels; the first series that has one counts |
| `WallWidth` | Thickness of the back wall, the side wall and the floor, which take the area's `BackColor` and border |
| `LightStyle` | `None`, `Simplistic` (each side in a fixed shade), `Realistic` (by the angle to the light) |

Series stand behind each other with the first at the back. Types that lay out all their series together, such as box plots, share one row. Lines and splines are ribbons, `DrawingStyle=Cylinder` makes round
bars, markers and texts keep their size and face the viewer. A point is found where it is seen: a bar in front covers the ones
behind it. Annotations at a point go where the point shows. Cursors, scroll bars, shadows and zooming with the mouse are for flat
areas; a view (`ScaleView`) set in code cuts the solids off at its ends. Gradients and patterns of a bar become one colour.

A handler of `PostPaint` that draws on a 3-D area moves its places with `ChartArea.TransformPoints(ChartPoint3D[])`, using
`GetSeriesZPosition` (the middle of the series, in percent of the depth) and `GetSeriesDepth`.

## Notes

- Axes pick round ranges and intervals (1, 2 or 5 × 10ⁿ); labels that would overlap are thinned out,
  and the secondary value axis appears once a series uses it.
- Axis labels that would touch each other take a smaller font, then two rows, line breaks, or a turn by 30, 60 or
  90 degrees (`LabelAutoFitStyle`). When nothing helps they keep their look, and those in the way of another are
  left out; numbered points are then labelled in even steps. An `Angle` or `IsStaggered` of the style is used as set.
- A legend in a column takes a smaller font, down to `AutoFitMinFontSize`, before it cuts texts or leaves items out.
- A legend at a side takes half of the chart at most and leaves every plot a third of it. Where it does not, it takes a
  smaller font, then goes below the plot (beside it, when it is docked above or below), then cuts its texts, and is left
  out when nothing fits. `Position` keeps its value; a larger chart shows the legend at its side again.
- Axis labels beside the plot leave it half of the area; longer ones end in an ellipsis.
- Labels and markers stay inside the chart; the plot clips lines to a margin around it.
- Text, grid and axis colours come from the theme; series colours from the palette unless set.
- Binding by member name (`DataSource`, `XValueMember`, `YValueMembers`) is not supported: it needs
  reflection. Use the typed `DataBind` overloads.

## Saving and printing

`SaveImage` writes the chart as it shows, without the pointer's highlight and with all data in place, to a file or a
stream as PNG, JPEG, BMP, TIFF, GIF or enhanced metafile (`Emf`, whose lines and texts stay sharp at any size).
`CreateImage` returns the picture itself.
In a metafile, translucent dashes, curves, outlines and texts take the colour they have over the chart's background.
LibreOffice shows light translucent areas too dark and does not clip a picture scaled into a pie slice; GDI and GDI+ draw both as they are.

```csharp
chart.SaveImage("sales.png", ChartImageFormat.Png);
chart.Printing.PrintPreview();
chart.Printing.Print(showPrintDialog: true);

// Anywhere on a page of your own, laid out for that place:
document.PrintPage += (_, e) => chart.Printing.PrintPaint(e.Graphics, new(100, 100, 400, 250));
```

`Printing.PrintDocument` prints the chart as large as the margins allow, in its proportions. A document set there
instead prints what its own handlers draw.

## Sorting, filtering and grouping points

```csharp
chart.Series["Sales"].Sort(ChartPointSortOrder.Descending);

var data = chart.DataManipulator;
data.Sort(ChartPointSortOrder.Ascending, "X", "Sales, Costs");               // Costs follows Sales
data.InsertEmptyPoints(1, ChartIntervalType.Days, "Sales");                  // an empty point for each missing day
data.Filter(ChartDateRange.DayOfWeek, "0,6", "Sales");                       // no weekends
data.Group("AVE, X:CENTER", 1, ChartIntervalType.Weeks, "Sales", "Weekly");  // into a series of its own
double mean = data.Statistics.Mean("Sales");
```

Each method takes a series, or names with commas between them (`*` for all). Several series are changed alike and need the
same X values. A result goes into the series itself, or into another, which is made if no series has its name.

- Values are `X`, `Y`, `Y2` and so on; sorting also knows `AxisLabel`. Equal points keep their order.
- `Filter` compares a value, a part of the date, or asks an `IChartPointFilter`; `FilterTopN` keeps the largest or smallest.
  `FilterMatchedPoints` turns a filter around, and `FilterSetEmptyPoints` leaves empty points for those that go.
- `Group` and `GroupByAxisLabel` know `MIN`, `MAX`, `AVE`, `SUM`, `FIRST`, `LAST`, `COUNT`, `DISTINCTCOUNT`, `VARIANCE`,
  `DEVIATION`, `HILO` and `HILOOPCL`, per value as `Y2:MAX`. Empty points don't count, unless `IsEmptyPointIgnored` is off.
- `Statistics` has `Mean`, `Median`, `Variance`, `Covariance` and `Correlation`.

## Files and templates

```csharp
chart.Serializer.Save("sales.xml");
chart.Serializer.Load("sales.xml");              // everything the chart had before is gone

chart.Serializer.Content = ChartSerializationContents.Appearance;
chart.Serializer.Reset();                        // plain again, the data stay

chart.Serializer.SerializableContent = "Chart.Series, Series.*Color, *.Font";
chart.LoadTemplate("SkyBlue.xml");
```

The files are those of `System.Windows.Forms.DataVisualization`, with its names, values and defaults, so either side reads
what both know. What only NativeForms has (`ShowLegend`, `Options` of a series, points of their own kind such as
`GanttTask`) is written under its own name; Windows Forms needs `IsUnknownAttributeIgnored` for it, or a file saved
without. `Save` and `Load` take a file name, a stream, a text writer or reader, or an XML one.

- `SerializableContent` and `NonSerializableContent` list `Class.Property`, each with a `*` at its start or end if need be;
  the more exact entry wins. `Content` fills them for the data or the look.
- `IsResetWhenLoading` (the default) first resets what is about to be loaded. Without it, elements of the same name keep
  what the file does not say.
- `IsTemplateMode` writes and reads templates: elements count by their order, or for all.
- A name or a value the charts do not know throws an `InvalidOperationException`, unless `IsUnknownAttributeIgnored`.
- The defaults, also of `Reset`, are those of Windows Forms: a column chart in `BrightPastel` without a legend.

## Differences from WinForms

| WinForms (`System.Windows.Forms.DataVisualization.Charting`) | NativeForms |
|---|---|
| `Series`, `DataPoint`, `Legend`, `Title`, `Axis`, `Grid`, `LabelStyle`, `HitTestResult` | `ChartSeries`, `ChartPoint`, `ChartLegend`, `ChartTitle`, `ChartAxis`, `ChartGrid`, `ChartLabelStyle`, `ChartHitTestResult` |
| `ChartArea.AxisX` / `AxisY` / `AxisY2` | `XAxis` / `YAxis` / `Y2Axis` |
| `Chart.Palette`, `PaletteCustomColors` | `ColorPalette`, `CustomColors` |
| `Series.BorderWidth`, `BorderDashStyle`, `Enabled` | `LineWidth`, `LineStyle`, `Visible` |
| `Axis.IsLogarithmic`, `IsReversed`, `TitleForeColor` | `ScaleType = Logarithmic`, `Inverted`, `TitleColor` |
| `Legend.Docking`, `ForeColor`, `BackColor`, `Enabled` | `Position`, `TextColor`, `BackgroundColor`, `Visible` |
| `SeriesChartType.Point`, `StepLine`, `Doughnut`, `Stock` | `Scatter`, `Step`, `Donut`, `OHLC` |
| Defaults: column series, `BrightPastel`, no legend unless added, thin lines without markers | `Line`, `Theme`, an implicit legend, 2 px lines with markers (the importer restores the WinForms defaults) |
| `AxisScaleView`, `AxisScrollBar`, `Cursor` | `ChartScaleView`, `ChartScrollBar`, `ChartCursor` |
| `StripLine` | `ChartStripLine`; without a colour of its own it takes one of the theme instead of staying invisible |
| `SeriesChartType.Range`, `PointAndFigure` | `RangeArea`, `PointFigure` |
| `Enum.Parse(typeof(SeriesChartType), "Point")` | `ChartNames.Parse<ChartType>("Point")`, which knows the names of both |
| Areas, ranges, radars and bubbles in the full colour of the series | Translucent by default, so that the grid and the series behind show; `Options.SolidFill` fills them, and the importer sets it |
| `Axis.LabelAutoFitStyle` starts with the largest font allowed (`IncreaseFont`) | The default starts with the labels' own font; set `IncreaseFont` for the other. Labels that fit in no way are left out instead of overlapping |
| 3-D areas | Drawn with `ChartArea.Area3DStyle`; cursors and scroll bars are for flat areas |
| `ForeColor` and `LineColor` of an axis, title or legend read black before they are set; `Series.Color` in a paint handler is the palette's | Empty, for the theme's; `Series.EffectiveColor` is the palette's. The importer writes both where drawing code reads them |
| Columns, bars and box plots with X values stand at them, numbers or dates; `Interval` counts in values | One slot for each value, so nothing is left free between them; `Chart.BarsAtXValues` places them, and the importer sets it |
| An area without points to show, as when all its series are disabled, has no axes, grid or strip lines | It keeps them, as an empty chart does, until `Chart.ShowEmptyAxes` is off, which the importer writes |
| The steps of an interval start at the minimum set | At zero; at the minimum with `Chart.StepsFromMinimum`, which the importer sets |
| `Titles.Add("Sales")` | Names the title; `Titles.Add(new ChartTitle("Sales"))` gives the text, which the importer writes |
| A slice in the legend is named by `LegendText`, `Label`, `AxisLabel`, its X value, "Point 1" | By `LegendText`, `AxisLabel`, `Label`, its X value, its number |
| `LegendItemOrder.SameAsSeriesOrder` turns the items round, `ReversedSeriesOrder` does not | As the names say; the importer swaps the two |
| `TickMark.Size` is 1 percent | 0, which takes `MajorTickLength` in pixels |
| `BorderDashStyle.NotSet` hides a line, whatever its width | A line shows when its `BorderWidth` is not 0; the importer sets 1 where a dash style was set without a width |
| `BorderSkin.BorderDashStyle` | Not available: the line around a skin is solid |
| `BackImage`, `MarkerImage`, `LegendCell.Image` from a web address | A name in `Images` or a file; what cannot be read is left out instead of an exception |
| `FunnelStyle`, `Funnel`/`PyramidPointGap`, `…MinPointHeight`, `…LabelStyle`, `…OutsideLabelPlacement`, `…InsideLabelAlignment`, `PyramidValueType`, `CalloutLineColor` | `Options.StageLayout`, `StageGap`, `MinStageHeight`, `StageLabelStyle`, `StageLabelsLeft`, `StageLabelAlignment`, `WeighsBySurface`, `PieLineColor`. A series created as funnel or pyramid gets `StageLayout.Height`; one that becomes it later in code has to set it |
| `OpenCloseStyle`, `ShowOpenClose`, `LabelValueType`, `UsedYValueHigh`, `UsedYValueLow` | `Options.OpenCloseStyle`, `OpenCloseMarks`, `LabelPrice`, `UsedHighValue`, `UsedLowValue` |
| `DoughnutRadius`, `AreaDrawingStyle=Circle`, `PolarDrawingStyle` | `Options.HoleRatio`, `Options.RoundWeb` (a radar without it has a straight web, there a round one), `Options.RadarDrawingStyle` |
| `PriceUpColor`, `PriceDownColor`, `NumberOfLinesInBreak` | `Options.RisingColor`, `Options.FallingColor`, `Options.LinesInBreak` |
| `ErrorBarType=StandardError(2)` | `Options.ErrorBarType` and `ErrorBarAmount`. The standard error is worked out as there, from the squares of the values and not of their distances from the mean |
| `PrintingManager` | `ChartPrinting` |
| `ChartSerializer.Format` | Left out: files are always XML |
| Areas, bubbles, funnels, pyramids and price charts loaded from a file | Every type loads, in the look of this toolkit: what the importer writes per type (`SolidFill`, `StageLayout`, `LabelPrice`, `UsedHighValue`, `UsedLowValue`) is in no file of DataVisualization; set it after loading |
| `SaveImage(stream, ImageFormat)` | `SaveImage(stream, (picture, stream) => …)` with an encoder of the caller's |
| `ChartImageFormat.EmfPlus`, `EmfDual` | `Emf`, which every reader of metafiles knows |
| `AllowTextEditing` of annotations | Not available yet |
| `DataManipulator.FinancialFormula`, `ExportSeriesValues`, the tests and distributions of `Statistics` | Not available yet |

The [WinForms importer](../winforms-import.md) converts DataVisualization charts in designer files and
code and swaps the DataVisualization package for `Hawkynt.NativeForms.Charting`.

## Differences from FrameworkExtensions

The importer converts `SimpleChart` and `AdvancedChart` of `FrameworkExtensions.System.Windows.Forms` to this control and
swaps the package. Every public member compiles after the import:

| FrameworkExtensions | NativeForms |
|---|---|
| `SimpleChart`, `AdvancedChart` | `Chart`, with the original's size, grid and labels written out |
| `AdvancedChartType`, `ChartDataSeries`, `ChartDataPoint`, `AdvancedMarkerStyle`, `ChartLegendPosition` | `ChartType`, `ChartSeries`, `ChartPoint`, `ChartMarkerStyle`, `ChartDocking` |
| `ChartPoint.Label` | `AxisLabel` |
| `AddSeries(name, type)`, `Clear()`, `Refresh()` | `AddTypedSeries(name, type)`, `Series.Clear()`, `Redraw()` |
| `GanttTasks`, `OHLCData`, `HierarchicalData` and the other collections of the control | the same names, extension members of `Hawkynt.NativeForms.Charting.WinForms`; new code adds the points (`GanttTask`, …) to a series |
| `ChartRenderer`, `ChartRenderContext` of an own renderer | `GraphicsChartRenderer`, `GraphicsChartRenderContext`: the same members over a GDI+ `Graphics` |
| `ToImage`, `SaveAsImage` | extension members of `Hawkynt.NativeForms.WinForms` for every owner-drawn control |
| `NeckWidth`, `BullishColor` and the other settings of a built-in renderer | the same names on the renderers of `Hawkynt.NativeForms.Charting.WinForms`; new code sets `ChartSeries.Options` |
| `new ChartSeriesCollection(chart)`, `new ChartPointCollection(chart)` and classes that derive from them | `ChartSeriesList`, `ChartPointList` of `Hawkynt.NativeForms.Charting.WinForms`: as in the original lists of their own that repaint the chart and are not shown |

Names go by the type they are bound to: a `LegendItem` of DataVisualization or a `ChartSeries` of the project stays its own.
