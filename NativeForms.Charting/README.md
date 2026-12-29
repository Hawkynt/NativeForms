# Hawkynt.NativeForms.Charting

[![NuGet](https://img.shields.io/nuget/v/Hawkynt.NativeForms.Charting)](https://www.nuget.org/packages/Hawkynt.NativeForms.Charting/)
[![NuGet downloads](https://img.shields.io/nuget/dt/Hawkynt.NativeForms.Charting)](https://www.nuget.org/packages/Hawkynt.NativeForms.Charting/)
[![License](https://img.shields.io/badge/license-LGPL--3.0--or--later-blue)](https://www.gnu.org/licenses/lgpl-3.0.html)
[![CI](https://img.shields.io/github/actions/workflow/status/Hawkynt/NativeForms/ci.yml?branch=main&label=CI)](https://github.com/Hawkynt/NativeForms/actions/workflows/ci.yml)

> An owner-drawn `Chart` for NativeForms: line, spline, step, area, stacked, column, bar, pie, donut, scatter, bubble, candlestick, OHLC, radar, bullet, dumbbell and further series with axes, legends, titles, hit testing, tooltips and selection, drawn in the platform's theme.

## 📦 Installation

```bash
dotnet add package Hawkynt.NativeForms.Charting
```

A separate package so the core stays small: install it where charts are wanted. The [NativeForms designer](https://www.nuget.org/packages/Hawkynt.NativeForms.Designer/) adds it when it imports a WinForms project that uses `System.Windows.Forms.DataVisualization.Charting`.

## ✨ Features

- The model of WinForms charts: `Series` of `ChartPoint`s with `XValue`/`YValues`, `Points.AddXY`/`AddY`/`DataBindXY`/`DataBindY`, `ChartAreas`, `Legends` and `Titles` found by name, `IsValueShownAsLabel`, `LabelFormat` and the label keywords `#VALY`, `#VALX`, `#PERCENT`, `#TOTAL`, `#AXISLABEL`, `#SERIESNAME` with `{format}`.
- 104 chart types, each drawn by a `ChartRenderer`: `Line`, `Spline`, `Step`, `Area`, `StepArea`, `StackedArea`, `StackedArea100`, `Column`, `Bar`, `StackedColumn`, `StackedBar`, `StackedColumn100`, `StackedBar100`, `Pie`, `Donut`, `Scatter`, `Bubble`, `Candlestick`, `OHLC`, and for comparisons `DivergingStackedBar`, `Lollipop`, `DotPlot`, `Dumbbell`, `Bullet`, `Radar`, `Polar`, `PolarArea`, `Nightingale`, `RangePlot`, `RangeColumn`, `RangeBar`, `SmallMultiples`; for trends `StreamGraph`, `Sparkline`, `RangeArea`, `BumpArea`, `Barcode`; for parts of a whole `SemiCircleDonut`, `NestedDonut`, `Treemap`, `CircularTreemap`, `ConvexTreemap`, `Sunburst`, `Icicle`, `Waffle`, `Mosaic`, `Marimekko`, `Parliament`, `Unit`; for distributions `Histogram`, `RadialHistogram`, `BoxPlot`, `Violin`, `Density`, `Ridgeline`, `Beeswarm`, `StripPlot`, `JitterPlot`, `Horizon`, `Cumulative`, `PopulationPyramid`, `OneDimensionalHeatmap`, `ErrorBar`; for correlation `CategoricalScatter`, `ConnectedScatter`, `QuadrantChart`, `Heatmap`, `MatrixChart`, `Correlogram`, `ScatterMatrix`, `Hexbin`, `Contour`; for ranking `OrderedBar`, `Slope`, `Bump`, `ParallelCoordinates`, `RadialBar`, `TableChart`, `TableHeatmap`; for maps `Choropleth`, `GeographicHeatmap`, `TileMap`, `BubbleMap`, `ConnectionMap`, `DotMap`; for time `Timeline`, `Gantt`, `CalendarHeatmap`, `Seasonal`, `Spiral`; for prices `Waterfall`, `Kagi`, `Renko`, `PointFigure`, `ThreeLineBreak`; and `Funnel`, `Pyramid`, `Gauge`, `CircularGauge`, `WordCloud`, `Pictogram`, `IconArray`, `Venn`, `EulerDiagram`. Series of different types share an area.
- Axes with automatic round ranges, `Minimum`/`Maximum`/`Interval`, logarithmic and date scales, inverted axes, major and minor grids, a secondary value axis, and labels thinned out where they would overlap.
- A palette derived from the theme's accent (pure colours in high contrast), or one of the WinForms and FrameworkExtensions palettes, or your own.
- `HitTest(x, y)` names the point, label, legend item, axis, title or plot under a point; hover tips, single/multiple/series selection, a crosshair, and legend items that hide and show their series or slice.
- Pictures and paper: `SaveImage` as PNG, JPEG, BMP, TIFF, GIF or enhanced metafile, `Printing` with preview, dialogs and `PrintPaint` anywhere on a page.
- Annotations over the chart: texts, callouts, rectangles, ellipses, lines, arrows, polygons and groups of them, placed in percent, by axis values or beside a data point, and moved, resized, selected or drawn by the user where allowed.
- `Customize`, `PrePaint` and `PostPaint` for each part of the chart, `GetToolTipText`, `DataPointClicked`, `DataPointHovered`, `LegendItemClicked`, `SelectionChanged`.
- Laid out once per change of data, size or theme; a repaint draws the stored geometry and allocates nothing. No reflection: trim- and NativeAOT-safe.

## 🚀 Quick start

```csharp
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Charting;

var chart = new Chart { Dock = DockStyle.Fill, ChartType = ChartType.Column, Title = "Revenue" };
var north = chart.Series.Add("North");
north.Points.AddXY("Q1", 12);
north.Points.AddXY("Q2", 17);
north.Points.AddXY("Q3", 9);
chart.Series.Add("South").Points.DataBindY(new[] { 8d, 11d, 15d });
chart.YAxis.Title = "kEUR";
chart.DataPointClicked += (_, e) => MessageBox.Show($"{e.Series.Name}: {e.DataPoint.Y}");
form.Controls.Add(chart);
```

### More chart types

A chart type is a `ChartRenderer`: lay the series out into their `SeriesGeometry` in `Layout`, draw it in `Render`, and register an instance with `ChartRenderers.Register`. The chart, its axes, legends and hit testing take it up without any other change.

## 📚 API reference

<!-- API:BEGIN generated by Hawkynt/RepositoryTemplate/package-readme — edit the XML docs in source, not here -->

Every public and protected member of all 209 types, generated from the built assembly and its XML documentation, is in [REFERENCE.md](https://github.com/Hawkynt/NativeForms/blob/main/NativeForms.Charting/REFERENCE.md).

<!-- API:END -->

## 🔌 Dependencies

| Package | Why |
| --- | --- |
| [`Hawkynt.NativeForms`](https://www.nuget.org/packages/Hawkynt.NativeForms/) | The owner-drawn control, graphics and theme the chart draws with. |

## ⚠️ Limitations

- Binding by member name (`DataSource`, `XValueMember`, `YValueMembers`) is not there yet; bind with `DataBindXY`, `DataBindY` or the selector overloads `DataBind(items, x, y)`.
- 3-D areas are drawn flat, and the WinForms chart types polar, range bar, range column, three line break and error bar are not drawn.
- The user cannot type into an annotation, and annotations show no images.

## ❤️ Support

If this project saves you time or money, consider supporting its development:

[![GitHub Sponsors](https://img.shields.io/badge/GitHub-Sponsor-EA4AAA?logo=githubsponsors)](https://github.com/sponsors/Hawkynt)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-00457C?logo=paypal)](https://www.paypal.me/hawkynt)

## 📜 License

The code is licensed under LGPL-3.0-or-later — see the repository [LICENSE](https://github.com/Hawkynt/NativeForms/blob/main/LICENSE). The palettes copied from Windows Forms charts are MIT — see [THIRD-PARTY-NOTICE.DataVisualization.txt](https://github.com/Hawkynt/NativeForms/blob/main/NativeForms.Charting/THIRD-PARTY-NOTICE.DataVisualization.txt).
