using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>
/// The <see cref="Chart"/> lays out axes, legend and the geometry of every series once per change and
/// paints only what it stored: lines through their points, slices in proportion, bars side by side or
/// stacked, bubbles by size, candles from high, low, open and close; hit testing finds what was drawn.
/// </summary>
[TestFixture]
internal sealed class ChartTests {
  private static HeadlessCanvasPeer Realize(Chart chart, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static Chart Line(params double[] values) {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ShowLegend = false };
    var series = new ChartSeries("Sales");
    foreach (var value in values)
      series.Points.AddY(value);
    chart.Series.Add(series);
    return chart;
  }

  private static List<Point> Vertices(string operation)
    => operation.Split(' ').Skip(2).Where(static p => p.Contains(',') && !p.StartsWith('t')).Select(static p => {
      var xy = p.Split(',');
      return new Point(int.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
    }).ToList();

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  // ---- line ----

  [Test]
  public void A_line_series_draws_one_polyline_through_every_point() {
    var chart = Line(3, 7, 2, 9, 5);
    var canvas = Realize(chart, out _);

    var g = canvas.RaisePaint();

    var color = Hex(chart.Series[0].EffectiveColor);
    var line = g.Operations.Single(o => o.StartsWith($"polyline {color}"));
    var points = Vertices(line);
    Assert.Multiple(() => {
      Assert.That(points, Has.Count.EqualTo(5));
      Assert.That(points.Select(static p => p.X), Is.Ordered.Ascending, "left to right by index");
      Assert.That(points[3].Y, Is.LessThan(points[1].Y), "9 is drawn above 7");
      Assert.That(points[2].Y, Is.GreaterThan(points[0].Y), "2 is drawn below 3");
      var plot = chart.DefaultArea.Context.PlotArea;
      Assert.That(points.All(p => plot.Contains(p) || p.Y == plot.Bottom), Is.True, "inside the plot");
    });
  }

  [Test]
  public void Values_map_linearly_onto_the_value_axis() {
    var chart = Line(0, 10, 20);
    Realize(chart, out _).RaisePaint();

    var context = chart.DefaultArea.Context;
    var markers = chart.Series[0].Geometry.Markers;
    Assert.Multiple(() => {
      Assert.That(context.YMin, Is.EqualTo(0));
      Assert.That(context.YMax, Is.EqualTo(20));
      Assert.That(markers[0].Y, Is.EqualTo(context.PlotArea.Bottom));
      Assert.That(markers[2].Y, Is.EqualTo(context.PlotArea.Top));
      Assert.That(markers[1].Y, Is.EqualTo((context.PlotArea.Top + context.PlotArea.Bottom) / 2).Within(1));
    });
  }

  [Test]
  public void The_value_axis_gets_round_bounds_and_labels() {
    var chart = Line(3, 47, 12);
    var g = Realize(chart, out _).RaisePaint();

    var layout = chart.YAxis.Layout;
    Assert.Multiple(() => {
      Assert.That(layout.Min, Is.EqualTo(0));
      Assert.That(layout.Max, Is.EqualTo(50));
      Assert.That(layout.Labels.Take(layout.Count), Does.Contain("0"));
      Assert.That(layout.Labels.Take(layout.Count), Does.Contain("50"));
      Assert.That(g.DrewText("50"), Is.True);
    });
  }

  [Test]
  public void Axis_minimum_maximum_and_interval_override_the_automatic_range() {
    var chart = Line(3, 47, 12);
    chart.YAxis.Minimum = -10;
    chart.YAxis.Maximum = 60;
    chart.YAxis.Interval = 35;
    Realize(chart, out _).RaisePaint();

    var layout = chart.YAxis.Layout;
    Assert.That(layout.Values.Take(layout.Count), Is.EqualTo(new double[] { 0, 35 }));
    Assert.That((layout.Min, layout.Max), Is.EqualTo((-10d, 60d)));
  }

  [Test]
  public void Axis_labels_of_indexed_points_are_their_axis_labels() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300) };
    var series = chart.Series.Add("Months");
    series.Points.AddXY("Jan", 4);
    series.Points.AddXY("Feb", 6);
    series.Points.AddXY("Mar", 5);

    var g = Realize(chart, out _).RaisePaint();

    Assert.That(g.DrewText("Jan") && g.DrewText("Feb") && g.DrewText("Mar"), Is.True);
  }

  [Test]
  public void An_empty_point_breaks_the_line() {
    var chart = Line(1, 2, 3, 4);
    chart.Series[0].Points[2].IsEmpty = true;
    var g = Realize(chart, out _).RaisePaint();

    var lines = g.Operations.Where(o => o.StartsWith("polyline " + Hex(chart.Series[0].EffectiveColor))).ToList();
    Assert.That(lines, Has.Count.EqualTo(1), "the run before the gap; the lone point after it has no line");
    Assert.That(Vertices(lines[0]), Has.Count.EqualTo(2));
  }

  [Test]
  public void A_step_line_turns_at_every_point() {
    var chart = Line(1, 3, 2);
    chart.ChartType = ChartType.Step;
    Realize(chart, out _).RaisePaint();

    var geometry = chart.Series[0].Geometry;
    Assert.That(geometry.PathCount, Is.EqualTo(5), "three points and two corners");
    Assert.That(geometry.Path[1].Y, Is.EqualTo(geometry.Path[0].Y), "level first");
    Assert.That(geometry.Path[1].X, Is.EqualTo(geometry.Path[2].X), "then up");
  }

  [Test]
  public void A_spline_draws_bezier_segments_between_the_points() {
    var chart = Line(1, 3, 2, 4);
    chart.ChartType = ChartType.Spline;
    var g = Realize(chart, out _).RaisePaint();

    Assert.That(g.Operations.Count(o => o.StartsWith("bezier " + Hex(chart.Series[0].EffectiveColor))), Is.EqualTo(3));
  }

  // ---- areas ----

  [Test]
  public void An_area_is_closed_along_the_baseline() {
    var chart = Line(2, 4, 3);
    chart.ChartType = ChartType.Area;
    Realize(chart, out _).RaisePaint();

    var context = chart.DefaultArea.Context;
    var polygon = chart.Series[0].Geometry.FillRun(0).ToArray();
    Assert.Multiple(() => {
      Assert.That(polygon, Has.Length.EqualTo(5));
      Assert.That(polygon[0].Y, Is.EqualTo(context.PlotArea.Bottom));
      Assert.That(polygon[^1].Y, Is.EqualTo(context.PlotArea.Bottom));
    });
  }

  [Test]
  public void Stacked_areas_start_where_the_series_below_ends() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.StackedArea };
    chart.Series.Add("A").Points.DataBindY(new[] { 1d, 2d, 3d });
    chart.Series.Add("B").Points.DataBindY(new[] { 2d, 2d, 2d });
    Realize(chart, out _).RaisePaint();

    var context = chart.DefaultArea.Context;
    var a = chart.Series[0].Geometry;
    var b = chart.Series[1].Geometry;
    Assert.Multiple(() => {
      Assert.That(context.YMax, Is.GreaterThanOrEqualTo(5), "the stack reaches 3 + 2");
      Assert.That(b.Path[2].Y, Is.EqualTo(context.YToPixel(5)));
      var bottomOfB = b.FillRun(0).ToArray()[^1];
      Assert.That(bottomOfB, Is.EqualTo(a.Path[0]), "B's lower edge runs along A's top");
    });
  }

  // ---- columns and bars ----

  [Test]
  public void Columns_of_two_series_stand_side_by_side_in_each_slot() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Column };
    chart.Series.Add("A").Points.DataBindY(new[] { 10d, 20d, 30d });
    chart.Series.Add("B").Points.DataBindY(new[] { 30d, 20d, 10d });
    Realize(chart, out _).RaisePaint();

    var a = chart.Series[0].Geometry;
    var b = chart.Series[1].Geometry;
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(a.MarkerCount, Is.EqualTo(3));
      for (var i = 0; i < 3; ++i) {
        Assert.That(a.Rects[i].Right, Is.LessThanOrEqualTo(b.Rects[i].Left + 1), $"slot {i}: A left of B");
        Assert.That(a.Rects[i].Bottom, Is.EqualTo(context.PlotArea.Bottom), "standing on zero");
        Assert.That(Math.Abs(a.Rects[i].Width - b.Rects[i].Width), Is.LessThanOrEqualTo(1), "equal widths");
      }

      Assert.That(a.Rects[2].Height, Is.EqualTo(a.Rects[0].Height * 3).Within(2), "30 is three times 10");
      Assert.That(a.Rects[1].Height, Is.EqualTo(b.Rects[1].Height));
    });
  }

  [Test]
  public void Columns_paint_one_fill_per_point_in_the_series_colour() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Column };
    chart.Series.Add("A").Points.DataBindY(new[] { 10d, 20d, 30d });
    var g = Realize(chart, out _).RaisePaint();

    var color = Hex(chart.Series[0].EffectiveColor);
    Assert.That(g.Operations.Count(o => o.StartsWith($"fill {color}")), Is.EqualTo(3 + 1), "three columns and the legend symbol");
  }

  [Test]
  public void Stacked_columns_sit_on_each_other() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.StackedColumn };
    chart.Series.Add("A").Points.DataBindY(new[] { 10d, 20d });
    chart.Series.Add("B").Points.DataBindY(new[] { 5d, 5d });
    Realize(chart, out _).RaisePaint();

    var a = chart.Series[0].Geometry.Rects;
    var b = chart.Series[1].Geometry.Rects;
    Assert.Multiple(() => {
      Assert.That(b[0].Bottom, Is.EqualTo(a[0].Top));
      Assert.That(b[0].X, Is.EqualTo(a[0].X));
      Assert.That(b[0].Width, Is.EqualTo(a[0].Width));
    });
  }

  [Test]
  public void Full_stacked_columns_all_reach_the_top() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.StackedColumn100 };
    chart.Series.Add("A").Points.DataBindY(new[] { 10d, 1d });
    chart.Series.Add("B").Points.DataBindY(new[] { 10d, 3d });
    Realize(chart, out _).RaisePaint();

    var top = chart.DefaultArea.Context.YToPixel(100);
    var b = chart.Series[1].Geometry.Rects;
    Assert.That(b[0].Top, Is.EqualTo(top));
    Assert.That(b[1].Top, Is.EqualTo(top));
    Assert.That(chart.DefaultArea.Context.YMax, Is.EqualTo(100));
  }

  [Test]
  public void Bars_lie_along_the_value_axis_from_a_common_baseline() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Bar };
    chart.Series.Add("A").Points.DataBindY(new[] { 10d, 40d });
    Realize(chart, out _).RaisePaint();

    var context = chart.DefaultArea.Context;
    var rects = chart.Series[0].Geometry.Rects;
    Assert.Multiple(() => {
      Assert.That(context.IsHorizontal, Is.True);
      Assert.That(rects[0].Left, Is.EqualTo(context.PlotArea.Left));
      Assert.That(rects[1].Left, Is.EqualTo(context.PlotArea.Left));
      Assert.That(rects[1].Width, Is.EqualTo(rects[0].Width * 4).Within(2));
      Assert.That(rects[1].Bottom, Is.LessThan(rects[0].Top), "the first category at the bottom");
    });
  }

  // ---- pie ----

  [Test]
  public void Pie_slices_are_in_proportion_to_the_values() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Pie };
    var series = chart.Series.Add("Share");
    series.Points.AddXY("A", 1);
    series.Points.AddXY("B", 1);
    series.Points.AddXY("C", 2);
    var g = Realize(chart, out _).RaisePaint();

    var values = series.Geometry.Values;
    Assert.Multiple(() => {
      Assert.That(series.Geometry.FillRunCount, Is.EqualTo(3));
      Assert.That(values[5], Is.EqualTo(90).Within(1e-9), "A");
      Assert.That(values[7], Is.EqualTo(90).Within(1e-9), "B");
      Assert.That(values[9], Is.EqualTo(180).Within(1e-9), "C");
      Assert.That(values[6], Is.EqualTo(90).Within(1e-9), "B starts where A ends");
      Assert.That(g.Operations.Count(o => o.StartsWith("fillpolygon")), Is.EqualTo(3));
    });
  }

  [Test]
  public void The_legend_of_a_pie_lists_its_slices_in_palette_colours() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Pie };
    var series = chart.Series.Add("Share");
    series.Points.AddXY("Apples", 3);
    series.Points.AddXY("Pears", 2);
    var g = Realize(chart, out _).RaisePaint();

    var items = chart.DefaultLegend.Items;
    Assert.Multiple(() => {
      Assert.That(items.Select(static i => i.Text), Is.EqualTo(new[] { "Apples", "Pears" }));
      Assert.That(items[0].Color, Is.EqualTo(chart.PaletteColor(0)));
      Assert.That(items[1].Color, Is.EqualTo(chart.PaletteColor(1)));
      Assert.That(g.DrewText("Apples") && g.DrewText("Pears"), Is.True);
    });
  }

  [Test]
  public void A_donut_leaves_its_middle_open() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Donut };
    chart.Series.Add("Share").Points.DataBindY(new[] { 1d, 1d });
    Realize(chart, out _).RaisePaint();

    var values = chart.Series[0].Geometry.Values;
    Assert.That(values[3], Is.EqualTo(values[2] * PieRenderer.DonutRatio));
    var center = new Point((int)values[0], (int)values[1]);
    Assert.That(chart.HitTest(center.X, center.Y).ElementType, Is.Not.EqualTo(ChartHitTestElement.DataPoint));
  }

  [Test]
  public void Pie_labels_fill_in_percent_keywords() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Pie, ShowLegend = false };
    var series = chart.Series.Add("Share");
    series.Points.AddY(1);
    series.Points.AddY(3);
    series.Points[1].Label = "#VALY{0.0} (#PERCENT{P0})";
    var g = Realize(chart, out _).RaisePaint();

    Assert.That(g.DrewText($"3.0 ({0.75.ToString("P0", System.Globalization.CultureInfo.CurrentCulture)})".Replace(".", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator)), Is.True);
  }

  [Test]
  public void Clicking_a_slice_in_the_legend_hides_it() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Pie };
    chart.Series.Add("Share").Points.DataBindY(new[] { 1d, 1d });
    var canvas = Realize(chart, out _);
    canvas.RaisePaint();

    var item = chart.DefaultLegend.Items[0];
    canvas.RaiseMouseDown(item.Bounds.X + 2, item.Bounds.Y + 2);
    canvas.RaisePaint();

    Assert.That(chart.Series[0].Geometry.FillRunCount, Is.EqualTo(1));
    Assert.That(chart.Series[0].Geometry.Values[5], Is.EqualTo(360));
  }

  // ---- scatter, bubble, financial ----

  [Test]
  public void A_scatter_draws_a_marker_per_point_and_no_line() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Scatter, ShowLegend = false };
    var series = chart.Series.Add("Samples");
    series.Points.AddXY(1.5, 2);
    series.Points.AddXY(3.25, 5);
    series.Points.AddXY(7, 1);
    var g = Realize(chart, out _).RaisePaint();

    var color = Hex(series.EffectiveColor);
    Assert.That(g.Operations.Count(o => o.StartsWith($"fillellipse {color}")), Is.EqualTo(3));
    Assert.That(g.Operations.Any(o => o.StartsWith($"polyline {color}")), Is.False);
    Assert.That(series.Geometry.Markers[1].X, Is.EqualTo(chart.DefaultArea.Context.XToPixel(3.25)));
  }

  [Test]
  public void Bubbles_grow_with_their_second_value() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Bubble };
    var series = chart.Series.Add("Cities");
    series.Points.AddXY(1, 1, 1);
    series.Points.AddXY(2, 2, 4);
    series.Points.AddXY(3, 3, 16);
    Realize(chart, out _).RaisePaint();

    var rects = series.Geometry.Rects;
    Assert.That(rects[0].Width, Is.LessThan(rects[1].Width));
    Assert.That(rects[1].Width, Is.LessThan(rects[2].Width));
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.That(rects[2].Width, Is.EqualTo((int)(Math.Min(plot.Width, plot.Height) * ScatterRenderer.BubbleMaxSize)).Within(2));
  }

  [Test]
  public void A_candle_spans_high_to_low_with_its_body_between_open_and_close() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Candlestick, ShowLegend = false };
    var series = chart.Series.Add("Stock");
    series.Points.AddXY(1, 20, 5, 8, 15);
    series.Points.AddXY(2, 18, 6, 14, 9);
    var g = Realize(chart, out _).RaisePaint();

    var context = chart.DefaultArea.Context;
    var geometry = series.Geometry;
    Assert.Multiple(() => {
      Assert.That(geometry.Segments[0].Y, Is.EqualTo(context.YToPixel(20)), "the wick from the high");
      Assert.That(geometry.Segments[1].Y, Is.EqualTo(context.YToPixel(5)), "to the low");
      Assert.That(geometry.Rects[0].Top, Is.EqualTo(context.YToPixel(15)), "the body up to the close");
      Assert.That(geometry.Rects[0].Bottom, Is.EqualTo(context.YToPixel(8)), "down to the open");
      Assert.That(geometry.Colors[0], Is.EqualTo(FinancialRenderer.RisingColor));
      Assert.That(geometry.Colors[1], Is.EqualTo(FinancialRenderer.FallingColor));
      Assert.That(g.Operations.Any(o => o.StartsWith($"fill {Hex(FinancialRenderer.FallingColor)}")), Is.True);
    });
  }

  [Test]
  public void An_ohlc_bar_ticks_open_left_and_close_right() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.OHLC };
    var series = chart.Series.Add("Stock");
    series.Points.AddXY(1, 20, 5, 8, 15);
    Realize(chart, out _).RaisePaint();

    var s = series.Geometry.Segments;
    Assert.That(series.Geometry.SegmentCount, Is.EqualTo(6));
    Assert.That(s[3].X, Is.LessThan(s[2].X), "open to the left");
    Assert.That(s[5].X, Is.GreaterThan(s[4].X), "close to the right");
  }

  // ---- palette ----

  [Test]
  public void Series_without_a_colour_take_the_theme_palette_starting_with_the_accent() {
    var chart = Line(1, 2);
    chart.Series.Add("Second").Points.AddY(3);
    Realize(chart, out _).RaisePaint();

    Assert.That(chart.Series[0].EffectiveColor.GetHue(), Is.EqualTo(DefaultTheme.Instance.Accent.GetHue()).Within(2));
    Assert.That(chart.Series[1].EffectiveColor, Is.Not.EqualTo(chart.Series[0].EffectiveColor));
  }

  [Test]
  public void High_contrast_uses_pure_colours() {
    var chart = Line(1, 2);
    var canvas = Realize(chart, out var backend);
    backend.Theme = HighContrastTheme.Instance;
    backend.FireThemeChanged();
    canvas.RaisePaint();

    Assert.That(chart.Series[0].EffectiveColor.ToArgb(), Is.EqualTo(Color.Yellow.ToArgb()));
  }

  [Test]
  public void A_fixed_palette_and_an_explicit_colour_are_honoured() {
    var chart = Line(1, 2);
    chart.Series.Add("Red").Color = Color.Red;
    chart.ColorPalette = ChartColorPalette.Excel;
    Realize(chart, out _).RaisePaint();

    Assert.That(chart.Series[0].EffectiveColor, Is.EqualTo(Color.FromArgb(153, 153, 255)));
    Assert.That(chart.Series[1].EffectiveColor, Is.EqualTo(Color.Red));
  }

  // ---- labels, legend, titles ----

  [Test]
  public void Values_shown_as_labels_are_drawn_above_their_points() {
    var chart = Line(4, 8);
    chart.Series[0].IsValueShownAsLabel = true;
    chart.Series[0].LabelFormat = "0.0";
    Realize(chart, out _).RaisePaint();

    var geometry = chart.Series[0].Geometry;
    Assert.That(geometry.LabelCount, Is.EqualTo(2));
    Assert.That(geometry.Labels[1], Is.EqualTo(8.0.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture)));
    Assert.That(geometry.LabelBounds[0].Bottom, Is.LessThan(geometry.Markers[0].Y));
  }

  [Test]
  public void The_legend_lists_every_series_and_takes_room_on_the_right() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300) };
    chart.Series.Add("North").Points.AddY(1);
    chart.Series.Add("South").Points.AddY(2);
    chart.Series.Add("Hidden").IsVisibleInLegend = false;
    var g = Realize(chart, out _).RaisePaint();

    var legend = chart.DefaultLegend;
    Assert.Multiple(() => {
      Assert.That(legend.Items.Select(static i => i.Text), Is.EqualTo(new[] { "North", "South" }));
      Assert.That(legend.Bounds.Left, Is.GreaterThan(chart.DefaultArea.Context.PlotArea.Right));
      Assert.That(g.DrewText("North"), Is.True);
    });
  }

  [Test]
  public void A_legend_docked_at_the_bottom_runs_its_items_in_a_row() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300) };
    chart.Legends.Add(new ChartLegend("Key") { Position = ChartDocking.Bottom });
    chart.Series.Add("North").Points.AddY(1);
    chart.Series.Add("South").Points.AddY(2);
    Realize(chart, out _).RaisePaint();

    var items = chart.Legends[0].Items;
    Assert.That(items[0].Bounds.Y, Is.EqualTo(items[1].Bounds.Y));
    Assert.That(chart.Legends[0].Bounds.Top, Is.GreaterThan(chart.DefaultArea.Context.PlotArea.Bottom));
  }

  [Test]
  public void Titles_dock_above_the_plot() {
    var chart = Line(1, 2);
    chart.Title = "Revenue";
    chart.Titles.Add(new ChartTitle("by quarter"));
    var g = Realize(chart, out _).RaisePaint();

    Assert.That(g.DrewText("Revenue") && g.DrewText("by quarter"), Is.True);
    Assert.That(chart.Titles[0].Bounds.Bottom, Is.LessThanOrEqualTo(chart.DefaultArea.Context.Bounds.Top));
  }

  [Test]
  public void Axis_titles_are_drawn() {
    var chart = Line(1, 2);
    chart.XAxis.Title = "Quarter";
    chart.YAxis.Title = "EUR";
    var g = Realize(chart, out _).RaisePaint();

    Assert.That(g.DrewText("Quarter") && g.DrewText("EUR"), Is.True);
  }

  // ---- areas ----

  [Test]
  public void Series_go_to_the_area_they_name() {
    var chart = new Chart { Bounds = new(0, 0, 400, 400) };
    chart.ChartAreas.Add("Top");
    chart.ChartAreas.Add("Bottom");
    chart.Series.Add("A").Points.AddY(1);
    var b = chart.Series.Add("B");
    b.ChartArea = "Bottom";
    b.Points.AddY(2);
    Realize(chart, out _).RaisePaint();

    var top = chart.ChartAreas[0].Context;
    var bottom = chart.ChartAreas[1].Context;
    Assert.That(top.Bounds.Bottom, Is.LessThanOrEqualTo(bottom.Bounds.Top));
    Assert.That(bottom.PlotArea.Contains(b.Geometry.Markers[0]) || b.Geometry.Markers[0].Y == bottom.PlotArea.Top, Is.True);
  }

  // ---- hit testing and input ----

  [Test]
  public void HitTest_finds_the_column_under_a_point() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Column };
    chart.Series.Add("A").Points.DataBindY(new[] { 10d, 20d, 30d });
    Realize(chart, out _).RaisePaint();

    var box = chart.Series[0].Geometry.Rects[1];
    var hit = chart.HitTest(box.X + box.Width / 2, box.Y + box.Height / 2);
    Assert.Multiple(() => {
      Assert.That(hit.ElementType, Is.EqualTo(ChartHitTestElement.DataPoint));
      Assert.That(hit.Series, Is.SameAs(chart.Series[0]));
      Assert.That(hit.PointIndex, Is.EqualTo(1));
      Assert.That(hit.DataPoint, Is.SameAs(chart.Series[0].Points[1]));
      Assert.That(hit.ChartArea, Is.SameAs(chart.DefaultArea));
    });
  }

  [Test]
  public void HitTest_tells_legend_items_plot_and_axes_apart() {
    var chart = Line(1, 5, 3);
    chart.ShowLegend = true;
    Realize(chart, out _).RaisePaint();

    var item = chart.DefaultLegend.Items[0];
    var plot = chart.DefaultArea.Context.PlotArea;
    var label = chart.YAxis.Layout.LabelBounds[0];
    Assert.Multiple(() => {
      Assert.That(chart.HitTest(item.Bounds.X + 1, item.Bounds.Y + 1).ElementType, Is.EqualTo(ChartHitTestElement.LegendItem));
      Assert.That(chart.HitTest(plot.X + 3, plot.Y + 3).ElementType, Is.EqualTo(ChartHitTestElement.PlotArea));
      Assert.That(chart.HitTest(label.X + 1, label.Y + 1).ElementType, Is.EqualTo(ChartHitTestElement.AxisLabel));
      Assert.That(chart.HitTest(1, 1).ElementType, Is.EqualTo(ChartHitTestElement.Chart));
    });
  }

  [Test]
  public void A_click_on_a_point_raises_DataPointClicked_and_selects_it() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = ChartType.Column, SelectionMode = ChartSelectionMode.Single };
    chart.Series.Add("A").Points.DataBindY(new[] { 10d, 20d });
    var canvas = Realize(chart, out _);
    canvas.RaisePaint();
    ChartPointEventArgs? clicked = null;
    chart.DataPointClicked += (_, e) => clicked = e;
    var selections = 0;
    chart.SelectionChanged += (_, _) => ++selections;

    var box = chart.Series[0].Geometry.Rects[0];
    canvas.RaiseMouseDown(box.X + 2, box.Bottom - 2);

    Assert.That(clicked?.PointIndex, Is.EqualTo(0));
    Assert.That(chart.SelectedPoints, Is.EquivalentTo(new[] { chart.Series[0].Points[0] }));
    Assert.That(selections, Is.EqualTo(1));
  }

  [Test]
  public void Clicking_a_series_in_the_legend_hides_and_shows_it() {
    var chart = Line(1, 2);
    chart.ShowLegend = true;
    var canvas = Realize(chart, out _);
    canvas.RaisePaint();

    var item = chart.DefaultLegend.Items[0];
    canvas.RaiseMouseDown(item.Bounds.X + 1, item.Bounds.Y + 1);
    Assert.That(chart.Series[0].Visible, Is.False);
    var g = canvas.RaisePaint();
    Assert.That(g.Operations.Any(o => o.StartsWith("polyline " + Hex(chart.Series[0].EffectiveColor))), Is.False);

    canvas.RaiseMouseDown(item.Bounds.X + 1, item.Bounds.Y + 1);
    Assert.That(chart.Series[0].Visible, Is.True);
  }

  [Test]
  public void Hovering_a_point_names_it_in_the_tip() {
    var chart = Line(4, 8);
    chart.Series[0].Points[1].AxisLabel = "Feb";
    var canvas = Realize(chart, out _);
    canvas.RaisePaint();

    var marker = chart.Series[0].Geometry.Markers[1];
    canvas.RaiseMouseMove(marker.X, marker.Y);

    Assert.That(chart.HoveredPoint, Is.EqualTo((chart.Series[0], 1)));
    Assert.That(chart.ToolTipText(chart.Series[0], 1), Is.EqualTo("Sales\nFeb: 8"));
  }

  // ---- events, binding, registry ----

  [Test]
  public void Customize_runs_once_per_layout_and_PostPaint_once_per_paint() {
    var chart = Line(1, 2);
    var customize = 0;
    var postPaint = 0;
    chart.Customize += (_, _) => ++customize;
    chart.PostPaint += (_, e) => {
      if (e.ChartElement == chart)
        ++postPaint;
      Assert.That(e.Chart, Is.SameAs(chart));
    };
    var canvas = Realize(chart, out _);

    canvas.RaisePaint();
    canvas.RaisePaint();
    Assert.That((customize, postPaint), Is.EqualTo((1, 2)));

    chart.Series[0].Points.AddY(3);
    canvas.RaisePaint();
    Assert.That(customize, Is.EqualTo(2));
  }

  [Test]
  public void DataBindXY_turns_text_into_axis_labels_and_numbers_into_values() {
    var chart = new Chart();
    var series = chart.Series.Add("A");
    series.Points.DataBindXY(new[] { "Q1", "Q2" }, new object[] { 3, 4.5m });

    Assert.That(series.Points.Select(static p => (p.AxisLabel, p.Y)), Is.EqualTo(new[] { ("Q1", 3d), ("Q2", 4.5d) }));
  }

  [Test]
  public void DataBind_with_selectors_reads_each_item() {
    var chart = new Chart();
    var series = chart.Series.Add("A");
    series.Points.DataBind(new[] { (Day: 1, Rain: 0.5), (Day: 2, Rain: 1.5) }, static r => r.Day, static r => r.Rain);

    Assert.That(series.Points.Select(static p => (p.XValue, p.Y)), Is.EqualTo(new[] { (1d, 0.5d), (2d, 1.5d) }));
  }

  [Test]
  public void A_registered_renderer_draws_its_type_and_unregistering_restores_the_built_in() {
    var custom = new CountingRenderer();
    ChartRenderers.Register(custom);
    try {
      var chart = Line(1, 2);
      chart.ChartType = ChartType.Line;
      Realize(chart, out _).RaisePaint();
      Assert.That(custom.Rendered, Is.EqualTo(1));
    } finally {
      ChartRenderers.Unregister(ChartType.Line);
    }

    Assert.That(ChartRenderers.Get(ChartType.Line), Is.SameAs(LineRenderer.Line));
  }

  [Test]
  public void Every_chart_type_has_a_built_in_renderer() {
    foreach (var type in Enum.GetValues<ChartType>())
      Assert.That(ChartRenderers.Get(type).ChartType, Is.EqualTo(type), type.ToString());
  }

  [Test]
  public void Every_chart_type_paints_inside_the_chart() {
    foreach (var type in Enum.GetValues<ChartType>()) {
      var chart = new Chart { Bounds = new(0, 0, 400, 300), ChartType = type, ShowDataLabels = true };
      chart.Series.Add("A").Points.DataBindY(new[] { 3d, 5d, 2d }, new[] { 6d, 7d, 4d }, new[] { 4d, 6d, 3d }, new[] { 5d, 6.5d, 2.5d });
      chart.Series.Add("B").Points.DataBindY(new[] { 1d, 2d, 3d }, new[] { 2d, 3d, 4d }, new[] { 1d, 2d, 3d }, new[] { 2d, 2d, 4d });
      var canvas = Realize(chart, out _);
      var g = new RecordingGraphics { Surface = new(0, 0, 400, 300) };
      canvas.RaisePaint(g);
      Assert.That(g.StayedInBounds, Is.True, $"{type}: {string.Join("; ", g.OutOfBoundsOperations.Take(3))}");
    }
  }

  private sealed class CountingRenderer : ChartRenderer {
    public int Rendered;

    public override ChartType ChartType => ChartType.Line;

    public override void Layout(ChartRenderContext context) { }

    public override void Render(ChartRenderContext context, IGraphics graphics) => ++this.Rendered;
  }

  // ---- strip lines ----

  [Test]
  public void A_strip_line_marks_a_range_of_an_axis_behind_the_data() {
    var chart = Line(0, 10, 20);
    chart.YAxis.StripLines.Add(new(5, 5, Color.Gold, "Goal"));
    var limit = new ChartStripLine { IntervalOffset = 15, BorderColor = Color.Red, BorderDashStyle = ChartLineStyle.Dash, Text = "Limit" };
    chart.YAxis.StripLines.Add(limit);
    var canvas = Realize(chart, out _);
    var operations = canvas.RaisePaint().Operations.ToList();

    var context = chart.DefaultArea.Context;
    var plot = context.PlotArea;
    var band = operations.FindIndex(o => o.StartsWith($"fill {Hex(Color.Gold)} {plot.X},{context.YToPixel(10)},{plot.Width},{context.YToPixel(5) - context.YToPixel(10)}"));
    Assert.Multiple(() => {
      Assert.That(band, Is.GreaterThan(0), string.Join('\n', operations.Where(static o => o.Contains("FFD700"))));
      Assert.That(band, Is.LessThan(operations.FindIndex(static o => o.StartsWith("polyline"))));
      Assert.That(operations, Has.Some.Matches<string>(o => o.StartsWith("line " + Hex(Color.Red)) && o.Contains($",{context.YToPixel(15)}")));
      Assert.That(operations, Has.Some.Contains("\"Goal\"").And.Some.Contains("\"Limit\""));
    });

    limit.IntervalOffset = 500;
    Assert.That(canvas.RaisePaint().Operations.Count(static o => o.Contains(Hex(Color.Red)) || o.Contains("Limit")), Is.LessThanOrEqualTo(1), "a value the axis does not reach shows nothing");
  }

  [Test]
  public void A_strip_line_with_an_interval_repeats_and_categories_count_from_one() {
    var chart = Line(1, 2, 3, 4, 5, 6);
    chart.ChartType = ChartType.Column;
    chart.XAxis.StripLines.Add(new ChartStripLine { Interval = 2, IntervalOffset = 0.5, StripWidth = 1, BackColor = Color.Gold });
    var g = Realize(chart, out _).RaisePaint();
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      for (var slot = 0; slot < 6; slot += 2)
        Assert.That(g.Operations, Has.Some.StartsWith($"fill {Hex(Color.Gold)} {context.XToPixel(slot - 0.5)},"), $"point {slot + 1}");
      Assert.That(g.Operations, Has.None.StartsWith($"fill {Hex(Color.Gold)} {context.XToPixel(0.5)},"));
    });
  }

  // ---- positions ----

  [Test]
  public void A_chart_area_sits_where_its_position_says_and_the_others_share_the_rest() {
    var chart = Line(1, 2, 3);
    chart.ChartAreas.Add(new ChartArea("Free"));
    var pinned = new ChartArea("Pinned");
    pinned.Position.X = 50;
    pinned.Position.Y = 25;
    pinned.Position.Width = 50;
    pinned.Position.Height = 50;
    pinned.InnerPlotPosition.FromRectangleF(new(10, 20, 80, 60));
    chart.ChartAreas.Add(pinned);
    chart.Series.Add("Other").ChartArea = "Pinned";
    chart.Series[1].Points.AddY(1);
    Realize(chart, out _).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(pinned.Position.Auto, Is.False);
      Assert.That(pinned.Context.Bounds, Is.EqualTo(new Rectangle(200, 75, 200, 150)));
      Assert.That(pinned.Context.PlotArea, Is.EqualTo(new Rectangle(220, 105, 160, 90)));
      Assert.That(chart.ChartAreas[0].Context.Bounds.Height, Is.GreaterThan(250), "nothing else shares its room");
    });

    pinned.Position.Auto = true;
    chart.UpdateLayout();
    Assert.That(pinned.Context.Bounds.Width, Is.GreaterThan(300));
  }
}
