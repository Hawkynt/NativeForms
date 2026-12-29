namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The kind of chart a series is drawn as. Each value has its <see cref="ChartRenderer"/>
/// (<see cref="ChartRenderers"/>); a series without a type of its own uses <see cref="Chart.ChartType"/>.
/// </summary>
public enum ChartType {
  /// <summary>Points joined by straight lines.</summary>
  Line,

  /// <summary>Points joined by a smooth cardinal spline.</summary>
  Spline,

  /// <summary>Points joined by horizontal-then-vertical steps.</summary>
  Step,

  /// <summary>A line with the area down to the axis filled.</summary>
  Area,

  /// <summary>Areas stacked on each other: each series starts where the one before ended.</summary>
  StackedArea,

  /// <summary>Stacked areas scaled so every category adds up to 100 %.</summary>
  StackedArea100,

  /// <summary>A step line with the area down to the axis filled.</summary>
  StepArea,

  /// <summary>Horizontal bars, one per category; series side by side.</summary>
  Bar,

  /// <summary>Vertical columns, one per category; series side by side.</summary>
  Column,

  /// <summary>Horizontal bars stacked per category.</summary>
  StackedBar,

  /// <summary>Vertical columns stacked per category.</summary>
  StackedColumn,

  /// <summary>Horizontal bars stacked per category and scaled to 100 %.</summary>
  StackedBar100,

  /// <summary>Vertical columns stacked per category and scaled to 100 %.</summary>
  StackedColumn100,

  /// <summary>A circle cut into slices in proportion to the points' values.</summary>
  Pie,

  /// <summary>A pie with a hole in the middle.</summary>
  Donut,

  /// <summary>Markers only, at the points' X and Y.</summary>
  Scatter,

  /// <summary>Circles at the points' X and Y whose area follows a second value (<c>YValues[1]</c>).</summary>
  Bubble,

  /// <summary>Financial candles from high, low, open and close (<c>YValues[0..3]</c>).</summary>
  Candlestick,

  /// <summary>Financial bars from high, low, open and close (<c>YValues[0..3]</c>) with open and close ticks.</summary>
  OHLC,

  /// <summary>Horizontal bars stacked away from a centre line: negative values to the left, positive ones to the right, on a symmetric axis (survey answers).</summary>
  DivergingStackedBar,

  /// <summary>A dot at each value on a thin stem from zero.</summary>
  Lollipop,

  /// <summary>A dot per value on a horizontal guide line per category.</summary>
  DotPlot,

  /// <summary>The dots of two or more series on one row per category, joined by a line: the gap is the message.</summary>
  Dumbbell,

  /// <summary>A bar for a value over bands of ranges, with a mark at its target (<c>YValues</c>: value, target, then the end of each range).</summary>
  Bullet,

  /// <summary>Each series a polygon over spokes, one spoke per category.</summary>
  Radar,

  /// <summary>Slices of equal angle whose radius follows the value.</summary>
  PolarArea,

  /// <summary>Slices of equal angle whose area follows the value (Florence Nightingale's rose).</summary>
  Nightingale,

  /// <summary>A capped line from a low to a high value per point, with a dot at an optional middle (<c>YValues</c>: low, high, middle).</summary>
  RangePlot,

  /// <summary>A small line chart per series in a grid, all on the same scales.</summary>
  SmallMultiples,

  /// <summary>Smooth bands stacked around a middle line, the width of a band its value: how a whole and its parts move over time.</summary>
  StreamGraph,

  /// <summary>A bare line per series without axes, a dot at its end, for a table cell or a line of text.</summary>
  Sparkline,

  /// <summary>The band between a low and a high value per point, with a line at an optional middle (<c>YValues</c>: low, high, middle).</summary>
  RangeArea,

  /// <summary>A smooth band per series at its rank over time, rank 1 on top; an optional second value sets the band's width.</summary>
  BumpArea,

  /// <summary>A stripe across the plot at each X value, the stronger the higher the value.</summary>
  Barcode,

  /// <summary>A donut bent into a half circle, from left to right.</summary>
  SemiCircleDonut,

  /// <summary>A ring per series, one inside the other, a point's colour the same in every ring.</summary>
  NestedDonut,

  /// <summary>Rectangles as large as their values, nested by the parents of <see cref="ChartNode"/>s.</summary>
  Treemap,

  /// <summary>Circles as large as their values, packed inside the circle of their parent.</summary>
  CircularTreemap,

  /// <summary>Straight-edged cells as large as their values inside a round outline, nested by parents.</summary>
  ConvexTreemap,

  /// <summary>A hierarchy as rings, the top level inside, each node over the angle of its children.</summary>
  Sunburst,

  /// <summary>A hundred squares shared out by percent.</summary>
  Waffle,

  /// <summary>A hierarchy as rows of rectangles, the top level first, each node as wide as its children.</summary>
  Icicle,

  /// <summary>Columns, one per series, as wide as their totals and divided by the shares of their points.</summary>
  Mosaic,

  /// <summary>A <see cref="Mosaic"/>, by its other name.</summary>
  Marimekko,

  /// <summary>Seats in a half circle of rows, each party a wedge from left to right.</summary>
  Parliament,

  /// <summary>A dot for every unit (or every ten, hundred …) of the values.</summary>
  Unit,

  /// <summary>Bars without gaps over ranges of values, as high as the number of values in each (<see cref="ChartStatistics.Histogram"/>).</summary>
  Histogram,

  /// <summary>A histogram bent around a circle, for hours, months or directions.</summary>
  RadialHistogram,

  /// <summary>A box from the lower to the upper quartile, whiskers, median, mean and outliers per point (<see cref="SampledPoint"/>).</summary>
  BoxPlot,

  /// <summary>A shape as wide as the values are dense, mirrored, with the quartiles and median inside (<see cref="SampledPoint"/>).</summary>
  Violin,

  /// <summary>A smooth curve filled down to the axis (<see cref="ChartStatistics.Density"/>).</summary>
  Density,

  /// <summary>Every value of a series a dot in its column, moved aside just enough not to cover another.</summary>
  Beeswarm,

  /// <summary>Every value of a series a translucent dot on one line.</summary>
  StripPlot,

  /// <summary>Every value of a series a translucent dot, scattered across its column.</summary>
  JitterPlot,

  /// <summary>The density curves of the series in rows that overlap a little.</summary>
  Ridgeline,

  /// <summary>A row per series: an area folded into bands of ever stronger colour, negative values in a second colour.</summary>
  Horizon,

  /// <summary>The running share of the total in steps from 0 to 100 %.</summary>
  Cumulative,

  /// <summary>Lying bars back to back: the first series to the left, the second to the right.</summary>
  PopulationPyramid,

  /// <summary>One row of cells per series, the stronger the colour the higher the value.</summary>
  OneDimensionalHeatmap,

  /// <summary>Markers over categories instead of a number axis.</summary>
  CategoricalScatter,

  /// <summary>Markers joined in the order of the points, arrows showing the way.</summary>
  ConnectedScatter,

  /// <summary>A scatter chart cut into four named quarters.</summary>
  QuadrantChart,

  /// <summary>A grid of cells (<see cref="ChartCell"/>, or a row per series), the stronger the colour the higher the value.</summary>
  Heatmap,

  /// <summary>A heatmap that writes the value into every cell.</summary>
  MatrixChart,

  /// <summary>How closely every two series go together: a grid of correlation coefficients from -1 to 1.</summary>
  Correlogram,

  /// <summary>A grid of small scatter charts, every series against every other.</summary>
  ScatterMatrix,

  /// <summary>Hexagons over a scatter of many points, the stronger the colour the more points in them.</summary>
  Hexbin,

  /// <summary>The heights of a grid of values (<see cref="ChartCell"/>) as shaded steps with lines between them.</summary>
  Contour,

  /// <summary>Lying bars, the largest on top whatever the order of the points.</summary>
  OrderedBar,

  /// <summary>A line per series from its first to its last value, named at both ends.</summary>
  Slope,

  /// <summary>The rank of each series among the others over time, the highest value on top.</summary>
  Bump,

  /// <summary>A line per series across upright axes, one per category, each with a scale of its own.</summary>
  ParallelCoordinates,

  /// <summary>Bars bent around a centre, a ring per point.</summary>
  RadialBar,

  /// <summary>A table of the values, a column per series, each column shaded on its own scale.</summary>
  TableHeatmap,

  /// <summary>A table of the values, a column per series and a row per category.</summary>
  TableChart,

  /// <summary>Regions (<see cref="MapRegion"/>), the stronger the colour the higher the value.</summary>
  Choropleth,

  /// <summary>How dense weighted places lie on a map, as a glow.</summary>
  GeographicHeatmap,

  /// <summary>A map of equal tiles (<see cref="ChartCell"/>), each named and shaded by its value.</summary>
  TileMap,

  /// <summary>A circle per place on a map, sized by its second value.</summary>
  BubbleMap,

  /// <summary>Places on a map and the links between them (<see cref="ChartLink"/>).</summary>
  ConnectionMap,

  /// <summary>A small dot per place on a map.</summary>
  DotMap,

  /// <summary>Events (<see cref="TimelineEvent"/>) on a line of dates, each on a card beside it.</summary>
  Timeline,

  /// <summary>Tasks (<see cref="GanttTask"/>) as bars from their start to their end, with progress, milestones and dependencies.</summary>
  Gantt,

  /// <summary>A cell per day, weeks side by side, the stronger the colour the higher the value.</summary>
  CalendarHeatmap,

  /// <summary>The values of the same month, quarter, week or day of all years over each other, and their mean as a line.</summary>
  Seasonal,

  /// <summary>The points along a spiral, the stronger the colour the higher the value.</summary>
  Spiral,

  /// <summary>Bars that each start where the last one ended: what adds to a sum and what takes from it (<see cref="ChartTotal"/> for the sums).</summary>
  Waterfall,

  /// <summary>One price line that turns only when the price does by enough, thick above its last high and thin below its last low.</summary>
  Kagi,

  /// <summary>Bricks of equal height, a new one each time the price has moved by one.</summary>
  Renko,

  /// <summary>Columns of crosses while the price rises and circles while it falls, one per box of price.</summary>
  PointFigure,

  /// <summary>Stages as wide as their values, each narrowing to the next.</summary>
  Funnel,

  /// <summary>A triangle in layers as high as their values.</summary>
  Pyramid,

  /// <summary>A needle on a round scale (<see cref="ChartAxis.StripLines"/> of the value axis for its zones).</summary>
  Gauge,

  /// <summary>A ring filled as far as the value goes, around the number.</summary>
  CircularGauge,

  /// <summary>Words, the larger the higher their value.</summary>
  WordCloud,

  /// <summary>Rows of figures that each stand for the same amount.</summary>
  Pictogram,

  /// <summary>A hundred figures shared out by value.</summary>
  IconArray,

  /// <summary>Two or three sets as equal circles with all their overlaps (<see cref="SetOverlap"/>).</summary>
  Venn,

  /// <summary>Sets as circles, areas and overlaps by value (<see cref="SetOverlap"/>).</summary>
  EulerDiagram,

  /// <summary>Upright bars from a low to a high value (<c>YValues</c>: from, to).</summary>
  RangeColumn,

  /// <summary>Lying bars from a low to a high value (<c>YValues</c>: from, to), as spans of time per task.</summary>
  RangeBar,

  /// <summary>A line for every new high or low of a price, turning once it breaks the last three.</summary>
  ThreeLineBreak,

  /// <summary>How far values may be off: a line with caps (<c>YValues</c>: value, lower, upper), or worked out from another series.</summary>
  ErrorBar,

  /// <summary>Points by angle (X, clockwise from the top) and distance (Y), joined by a line.</summary>
  Polar,

  /// <summary>An area under a smooth curve through the points.</summary>
  SplineArea,

  /// <summary>The band between smooth curves through the low and the high values (<c>YValues</c>: low, high, middle).</summary>
  SplineRange,
}

/// <summary>The shape drawn at a data point.</summary>
public enum ChartMarkerStyle {
  /// <summary>No marker.</summary>
  None,

  /// <summary>A filled circle.</summary>
  Circle,

  /// <summary>A filled square.</summary>
  Square,

  /// <summary>A filled diamond.</summary>
  Diamond,

  /// <summary>A filled triangle pointing up.</summary>
  Triangle,

  /// <summary>A filled triangle pointing down.</summary>
  InvertedTriangle,

  /// <summary>An upright cross (×).</summary>
  Cross,

  /// <summary>A plus sign.</summary>
  Plus,

  /// <summary>A five-pointed star.</summary>
  Star,

  /// <summary>A regular pentagon.</summary>
  Pentagon,

  /// <summary>A regular hexagon.</summary>
  Hexagon,
}

/// <summary>The dash pattern of a line.</summary>
public enum ChartLineStyle {
  /// <summary>A continuous line.</summary>
  Solid,

  /// <summary>Dashes.</summary>
  Dash,

  /// <summary>Dots.</summary>
  Dot,

  /// <summary>Dash, dot.</summary>
  DashDot,

  /// <summary>Dash, dot, dot.</summary>
  DashDotDot,
}

/// <summary>Where a legend or a title sits in the chart.</summary>
public enum ChartDocking {
  /// <summary>Not shown.</summary>
  None,

  /// <summary>Above the chart areas.</summary>
  Top,

  /// <summary>Below the chart areas.</summary>
  Bottom,

  /// <summary>Left of the chart areas.</summary>
  Left,

  /// <summary>Right of the chart areas.</summary>
  Right,

  /// <summary>Over the top left corner of the chart areas.</summary>
  TopLeft,

  /// <summary>Over the top right corner of the chart areas.</summary>
  TopRight,

  /// <summary>Over the bottom left corner of the chart areas.</summary>
  BottomLeft,

  /// <summary>Over the bottom right corner of the chart areas.</summary>
  BottomRight,

  /// <summary>At <see cref="ChartLegend.FloatingPosition"/>, over the chart.</summary>
  Floating,
}

/// <summary>The direction a renderer lays its categories out in.</summary>
public enum ChartOrientation {
  /// <summary>Categories run down the left edge, values to the right (bar charts).</summary>
  Horizontal,

  /// <summary>Categories run along the bottom, values up (column and line charts).</summary>
  Vertical,
}

/// <summary>Which value axis a series is plotted against.</summary>
public enum ChartAxisType {
  /// <summary>The left value axis.</summary>
  Primary,

  /// <summary>The right value axis.</summary>
  Secondary,
}

/// <summary>How an axis maps values to positions.</summary>
public enum ChartScaleType {
  /// <summary>Evenly spaced values.</summary>
  Linear,

  /// <summary>Evenly spaced powers of ten.</summary>
  Logarithmic,

  /// <summary>Values are OLE automation dates (<see cref="DateTime.ToOADate"/>), labelled as dates.</summary>
  DateTime,

  /// <summary>Values are indexes into <see cref="ChartAxis.Categories"/>.</summary>
  Category,
}

/// <summary>Where a data label is drawn relative to its point.</summary>
public enum ChartDataLabelPosition {
  /// <summary>No label.</summary>
  None,

  /// <summary>Centred on the point (inside a bar or slice).</summary>
  Center,

  /// <summary>Above the point (outside the end of a bar).</summary>
  Top,

  /// <summary>Below the point.</summary>
  Bottom,

  /// <summary>Left of the point.</summary>
  Left,

  /// <summary>Right of the point.</summary>
  Right,
}

/// <summary>What a click selects.</summary>
public enum ChartSelectionMode {
  /// <summary>Nothing.</summary>
  None,

  /// <summary>One point; a click elsewhere clears it.</summary>
  Single,

  /// <summary>Several points; Ctrl+click toggles one.</summary>
  Multiple,

  /// <summary>Every point of the clicked series.</summary>
  Series,
}

/// <summary>The symbol a legend item shows in front of its text.</summary>
public enum LegendSymbolType {
  /// <summary>A filled rectangle.</summary>
  Rectangle,

  /// <summary>A filled circle.</summary>
  Circle,

  /// <summary>A short line, with the series' marker when it has one.</summary>
  Line,

  /// <summary>A translucent rectangle with a solid top edge.</summary>
  Area,

  /// <summary>The marker alone.</summary>
  Marker,
}

/// <summary>Where something is along a side, or how a text is aligned.</summary>
public enum ChartAlignment : byte {
  /// <summary>At the left or top.</summary>
  Near,

  /// <summary>In the middle.</summary>
  Center,

  /// <summary>At the right or bottom.</summary>
  Far,
}

/// <summary>An axis of an area.</summary>
public enum ChartAxisName : byte {
  /// <summary>The categories.</summary>
  X,

  /// <summary>The values.</summary>
  Y,

  /// <summary>The second axis of the categories.</summary>
  X2,

  /// <summary>The second axis of the values.</summary>
  Y2,
}

/// <summary>How the text of a title runs.</summary>
public enum ChartTextOrientation : byte {
  /// <summary>Upwards at the left, downwards at the right, else from left to right.</summary>
  Auto,

  /// <summary>From left to right.</summary>
  Horizontal,

  /// <summary>Downwards.</summary>
  Rotated90,

  /// <summary>Upwards.</summary>
  Rotated270,

  /// <summary>Upright letters under each other.</summary>
  Stacked,
}

/// <summary>How the items of a legend are arranged.</summary>
public enum LegendStyle : byte {
  /// <summary>As <see cref="ChartLegend.TableStyle"/> says.</summary>
  Table,

  /// <summary>Under each other.</summary>
  Column,

  /// <summary>Side by side, in as many rows as they need.</summary>
  Row,
}

/// <summary>In which order a legend lists the series.</summary>
public enum LegendItemOrder : byte {
  /// <summary>As they were added; the last one first where a stacked area or column or a pyramid is among them.</summary>
  Auto,

  /// <summary>As they were added.</summary>
  SameAsSeriesOrder,

  /// <summary>The last one first.</summary>
  ReversedSeriesOrder,
}

/// <summary>The shape of a legend that is a table.</summary>
public enum LegendTableStyle : byte {
  /// <summary>Tall at the left and right, wide at the top and bottom.</summary>
  Auto,

  /// <summary>Items side by side.</summary>
  Wide,

  /// <summary>Items under each other.</summary>
  Tall,
}

/// <summary>A line in a legend.</summary>
public enum LegendSeparatorStyle : byte {
  /// <summary>None.</summary>
  None,

  /// <summary>A line.</summary>
  Line,

  /// <summary>A line of twice the width.</summary>
  ThickLine,

  /// <summary>Two lines.</summary>
  DoubleLine,

  /// <summary>A dashed line.</summary>
  DashLine,

  /// <summary>A dotted line.</summary>
  DotLine,

  /// <summary>A line that fades towards its ends.</summary>
  GradientLine,

  /// <summary>A line of twice the width that fades towards its ends.</summary>
  ThickGradientLine,
}

/// <summary>What a cell of a legend item shows.</summary>
public enum LegendCellType : byte {
  /// <summary>Its text.</summary>
  Text,

  /// <summary>The item's symbol.</summary>
  SeriesSymbol,

  /// <summary>Its image.</summary>
  Image,
}

/// <summary>What a column of a legend shows of each series.</summary>
public enum LegendCellColumnType : byte {
  /// <summary>A text.</summary>
  Text,

  /// <summary>The series' symbol.</summary>
  SeriesSymbol,
}

/// <summary>What a <see cref="Chart.HitTest(int, int)"/> found.</summary>
public enum ChartHitTestElement {
  /// <summary>Nothing of the chart (outside it).</summary>
  None,

  /// <summary>A data point (a marker, bar, slice or candle).</summary>
  DataPoint,

  /// <summary>A data point's label.</summary>
  DataPointLabel,

  /// <summary>An axis line or its labels.</summary>
  Axis,

  /// <summary>An axis title.</summary>
  AxisTitle,

  /// <summary>A label of an axis; the object of the result is the <see cref="ChartCustomLabel"/> when it is one.</summary>
  AxisLabel,

  /// <summary>A legend, outside its items.</summary>
  Legend,

  /// <summary>A legend item.</summary>
  LegendItem,

  /// <summary>A title.</summary>
  Title,

  /// <summary>The thumb of an axis' scroll bar; the object of the result is the <see cref="ChartScrollBar"/>, as for its other parts.</summary>
  ScrollBarThumbTracker,

  /// <summary>The arrow a step back of a scroll bar.</summary>
  ScrollBarSmallDecrement,

  /// <summary>The arrow a step forward of a scroll bar.</summary>
  ScrollBarSmallIncrement,

  /// <summary>The track before the thumb of a scroll bar.</summary>
  ScrollBarLargeDecrement,

  /// <summary>The track behind the thumb of a scroll bar.</summary>
  ScrollBarLargeIncrement,

  /// <summary>The button of a scroll bar that leaves the last zoom.</summary>
  ScrollBarZoomReset,

  /// <summary>A band or line of an axis (<see cref="ChartAxis.StripLines"/>); the object of the result is the <see cref="ChartStripLine"/>.</summary>
  StripLines,

  /// <summary>A grid line; the object of the result is the <see cref="ChartGrid"/>.</summary>
  Gridlines,

  /// <summary>A tick mark; the object of the result is the <see cref="ChartTickMark"/> when the axis has one of its own.</summary>
  TickMarks,

  /// <summary>The title of a legend.</summary>
  LegendTitle,

  /// <summary>The headings of a legend's columns.</summary>
  LegendHeader,

  /// <summary>An annotation (<see cref="Charting.Chart.Annotations"/>); the object of the result is the <see cref="ChartAnnotation"/>.</summary>
  Annotation,

  /// <summary>The plot area of a chart area, where nothing else is.</summary>
  PlotArea,

  /// <summary>The chart's background.</summary>
  Chart,
}

/// <summary>The colours series get when they have none of their own.</summary>
public enum ChartColorPalette {
  /// <summary>Derived from the theme's accent colour, so a chart fits the platform's look (the default).</summary>
  Theme,

  /// <summary>Six soft pastel tones.</summary>
  Soft,

  /// <summary>Six saturated rainbow colours.</summary>
  Vivid,

  /// <summary>Six dark tones.</summary>
  Dark,

  /// <summary>Four greys.</summary>
  Monochrome,

  /// <summary>The ten colours of d3's category10 scheme.</summary>
  Category10,

  /// <summary>The ten colours of Tableau 10.</summary>
  Tableau10,

  /// <summary>Ten Material Design colours.</summary>
  Material,

  /// <summary>Windows Forms charting's default palette.</summary>
  BrightPastel,

  /// <summary>Sixteen strong colours (Windows Forms charting's Bright).</summary>
  Bright,

  /// <summary>Sixteen pastel colours (Windows Forms charting's Pastel).</summary>
  Pastel,

  /// <summary>Sixteen greys, light to dark (Windows Forms charting's Grayscale).</summary>
  Grayscale,

  /// <summary>Windows Forms charting's Excel palette.</summary>
  Excel,

  /// <summary>Windows Forms charting's Light palette.</summary>
  Light,

  /// <summary>Windows Forms charting's EarthTones palette.</summary>
  EarthTones,

  /// <summary>Windows Forms charting's SemiTransparent palette.</summary>
  SemiTransparent,

  /// <summary>Windows Forms charting's Berry palette.</summary>
  Berry,

  /// <summary>Windows Forms charting's Chocolate palette.</summary>
  Chocolate,

  /// <summary>Windows Forms charting's Fire palette.</summary>
  Fire,

  /// <summary>Windows Forms charting's SeaGreen palette.</summary>
  SeaGreen,

  /// <summary><see cref="Chart.CustomColors"/>; the theme palette while those are empty.</summary>
  Custom,
}

/// <summary>How a chart's data appears (<see cref="Chart.AnimationStyle"/>).</summary>
public enum ChartAnimationStyle {
  /// <summary>At once.</summary>
  None,

  /// <summary>Fading in.</summary>
  Fade,

  /// <summary>Growing out of the zero line, or from the middle where there are no axes.</summary>
  Grow,

  /// <summary>Moving in from the left.</summary>
  Slide,

  /// <summary>Growing, and swinging back a few times before coming to rest.</summary>
  Bounce,
}
