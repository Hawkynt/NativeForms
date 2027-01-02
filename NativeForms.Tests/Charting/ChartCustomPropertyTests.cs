using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>What DataVisualization sets by name: kept as text, applied to the typed options, drawn (#1098).</summary>
[TestFixture]
internal sealed class ChartCustomPropertyTests {
  private static Chart Make(ChartType type, params double[][] series) {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ShowLegend = false, ChartType = type };
    foreach (var values in series.Length == 0 ? [[3, 6, 2]] : series)
      chart.Series.Add($"S{chart.Series.Count}").Points.DataBindY(values);
    return chart;
  }

  private static RecordingGraphics Draw(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();
  }

  private static Rectangle Bar(Chart chart, int series, int point) => chart.Series[series].Geometry.Rects[point];

  [Test]
  public void Given_a_known_name_Then_the_typed_option_follows_and_the_text_stays() {
    var series = new ChartSeries("A") { ["pointwidth"] = "0.5" };
    Assert.Multiple(() => {
      Assert.That(series.Options.PointWidth, Is.EqualTo(0.5));
      Assert.That((series["PointWidth"], series.IsCustomPropertySet("PointWidth"), series.CustomProperties), Is.EqualTo(("0.5", true, "pointwidth=0.5")));
    });
    series.DeleteCustomProperty("PointWidth");
    Assert.That((series.Options.PointWidth, series["PointWidth"], series.IsCustomPropertySet("PointWidth")), Is.EqualTo((0.8, "", false)));
  }

  [Test]
  public void Given_an_unknown_name_Then_it_is_only_kept() {
    var point = new ChartPoint(1, 2) { ["OriginalPointIndex"] = "5" };
    Assert.That((point["OriginalPointIndex"], point.GetCustomProperty("Nothing")), Is.EqualTo(("5", "")));
  }

  [Test]
  public void When_all_are_set_as_one_text_Then_they_replace_the_ones_before() {
    var series = new ChartSeries("A") { ["LineTension"] = "1", CustomProperties = @"DrawingStyle=Cylinder, CollectedLabel=A\, B, PriceUpColor=Black" };
    Assert.Multiple(() => {
      Assert.That((series.Options.DrawingStyle, series.Options.CollectedLabel, series.Options.LineTension), Is.EqualTo((ChartBarDrawingStyle.Cylinder, "A, B", 0.5)));
      Assert.That(series.CustomProperties, Is.EqualTo(@"DrawingStyle=Cylinder, CollectedLabel=A\, B, PriceUpColor=Black"));
    });
  }

  [TestCase("SkyBlue", 0xFF87CEEBu)]
  [TestCase("0, 128, 255", 0xFF0080FFu)]
  [TestCase("64, 0, 128, 255", 0x400080FFu)]
  [TestCase("#102030", 0xFF102030u)]
  [TestCase("no colour", 0u)]
  public void Given_a_colour_as_text_Then_it_is_read(string text, uint argb)
    => Assert.That((uint)new ChartSeries("A") { ["PieLineColor"] = text }.Options.PieLineColor.ToArgb(), Is.EqualTo(argb));

  [Test]
  public void When_the_point_width_is_set_Then_the_bars_take_that_share_or_those_pixels() {
    var chart = Make(ChartType.Column);
    Draw(chart);
    var plain = Bar(chart, 0, 0).Width;
    chart = Make(ChartType.Column);
    chart.Series[0]["PointWidth"] = "0.4";
    Draw(chart);
    Assert.That(Bar(chart, 0, 0).Width, Is.EqualTo(plain / 2).Within(1));
    chart = Make(ChartType.Column);
    chart.Series[0]["PixelPointWidth"] = "20";
    Draw(chart);
    Assert.That(Bar(chart, 0, 0).Width, Is.EqualTo(20).Within(1));
    chart = Make(ChartType.Column);
    chart.Series[0]["MaxPixelPointWidth"] = "10";
    Draw(chart);
    Assert.That(Bar(chart, 0, 0).Width, Is.EqualTo(10).Within(1));
  }

  [Test]
  public void When_series_are_not_side_by_side_Then_their_bars_share_their_place() {
    var chart = Make(ChartType.Column, [3, 6], [2, 4]);
    chart.Series[1]["DrawSideBySide"] = "false";
    Draw(chart);
    Assert.That((Bar(chart, 0, 0).X, Bar(chart, 0, 0).Width), Is.EqualTo((Bar(chart, 1, 0).X, Bar(chart, 1, 0).Width)));
  }

  [Test]
  public void When_stacked_series_are_in_groups_Then_each_group_is_a_stack_beside_the_other() {
    var chart = Make(ChartType.StackedColumn, [1, 1], [2, 2], [4, 4], [8, 8]);
    chart.Series[0]["StackedGroupName"] = chart.Series[2]["StackedGroupName"] = "One";
    chart.Series[1]["StackedGroupName"] = chart.Series[3]["StackedGroupName"] = "Two";
    Draw(chart);
    Assert.Multiple(() => {
      Assert.That(Bar(chart, 2, 0).X, Is.EqualTo(Bar(chart, 0, 0).X));
      Assert.That(Bar(chart, 1, 0).X, Is.EqualTo(Bar(chart, 0, 0).Right));
      Assert.That(Bar(chart, 2, 0).Bottom, Is.EqualTo(Bar(chart, 0, 0).Y), "on the first of its group");
      Assert.That(Bar(chart, 3, 0).Bottom, Is.EqualTo(Bar(chart, 1, 0).Y));
      Assert.That(chart.YAxis.Layout.Max, Is.EqualTo(10), "the taller stack, not the sum of both");
    });
  }

  [TestCase("Cylinder")]
  [TestCase("Emboss")]
  [TestCase("LightToDark")]
  [TestCase("Wedge")]
  public void When_bars_have_a_drawing_style_Then_they_are_shaded_over_their_fill(string style) {
    var plain = Draw(Make(ChartType.Column)).Operations.Count;
    var chart = Make(ChartType.Column);
    chart.Series[0].Points[1]["DrawingStyle"] = style;
    var one = Draw(chart).Operations.Count;
    chart = Make(ChartType.Column);
    chart.Series[0]["DrawingStyle"] = style;
    var all = Draw(chart).Operations.Count;
    Assert.Multiple(() => {
      Assert.That(one, Is.GreaterThan(plain));
      Assert.That(all, Is.GreaterThan(one));
    });
  }

  [Test]
  public void When_the_label_style_says_where_Then_the_label_stands_there() {
    Rectangle Label(string style) {
      var chart = Make(ChartType.Line);
      chart.Series[0].Points[1].IsValueShownAsLabel = true;
      chart.Series[0].Points[1]["LabelStyle"] = style;
      Draw(chart);
      var at = chart.Series[0].Geometry.Markers[1];
      var box = chart.Series[0].Geometry.LabelBounds[0];
      return box with { X = box.X - at.X, Y = box.Y - at.Y };
    }

    Assert.Multiple(() => {
      Assert.That(Label("Bottom").Y, Is.GreaterThan(0));
      Assert.That(Label("Right").X, Is.GreaterThan(0));
      Assert.That(Label("BottomLeft").Right, Is.LessThan(0));
      Assert.That(Label("Center"), Has.Property("X").LessThan(0).And.Property("Right").GreaterThan(0));
    });
  }

  [Test]
  public void When_a_pie_starts_elsewhere_Then_the_slice_under_a_point_is_another() {
    Assert.Multiple(() => {
      Assert.That(Index(null), Is.EqualTo(1), "from the top");
      Assert.That(Index("0"), Is.EqualTo(0), "from the right, as in DataVisualization");
      Assert.That(Index("90"), Is.EqualTo(3));
    });

    int Index(string? angle) {
      var chart = Make(ChartType.Pie, [1, 1, 1, 1]);
      if (angle is not null)
        chart.Series[0]["PieStartAngle"] = angle;
      Draw(chart);
      return chart.HitTest(chart.Width / 2 + 60, chart.Height / 2 + 20).PointIndex;
    }
  }

  [Test]
  public void When_a_slice_is_exploded_Then_it_lies_away_from_the_centre_and_the_pie_makes_room() {
    var chart = Make(ChartType.Pie, [1, 1]);
    Draw(chart);
    var radius = chart.Series[0].Geometry.Values[2];
    chart = Make(ChartType.Pie, [1, 1]);
    chart.Series[0].Points[0]["Exploded"] = "true";
    Draw(chart);
    var values = chart.Series[0].Geometry.Values;
    Assert.Multiple(() => {
      Assert.That(values[2], Is.LessThan(radius));
      Assert.That(values[8], Is.GreaterThan(values[0]), "the right half moved to the right");
      Assert.That(values[10], Is.EqualTo(values[0]), "the other one stayed");
    });
  }

  [Test]
  public void When_the_labels_stand_outside_Then_none_covers_the_pie_or_another() {
    var chart = Make(ChartType.Pie, [40, 1, 1, 1, 1, 1, 30, 1, 1, 1, 1, 1, 1]);
    chart.Series[0]["PieLabelStyle"] = "Outside";
    chart.Series[0].IsValueShownAsLabel = true;
    Draw(chart);
    var geometry = chart.Series[0].Geometry;
    var labels = geometry.LabelBounds.Take(geometry.LabelCount).ToArray();
    Assert.Multiple(() => {
      Assert.That(labels, Has.Length.EqualTo(13));
      for (var i = 0; i < labels.Length; ++i) {
        Assert.That(chart.ClientRectangle.Contains(labels[i]), $"{labels[i]}");
        Assert.That(labels.Skip(i + 1).Any(l => l.IntersectsWith(labels[i])), Is.False, $"{i}");
      }

      Assert.That(geometry.SegmentCount, Is.EqualTo(52), "two pieces of line each");
    });
  }

  [Test]
  public void When_labels_are_disabled_Then_there_are_none() {
    var chart = Make(ChartType.Pie);
    chart.Series[0]["PieLabelStyle"] = "Disabled";
    chart.Series[0].IsValueShownAsLabel = true;
    Draw(chart);
    Assert.That(chart.Series[0].Geometry.LabelCount, Is.Zero);
  }

  [Test]
  public void When_small_slices_are_collected_Then_they_are_one_slice_and_one_legend_item() {
    var chart = Make(ChartType.Pie, [50, 45, 2, 1, 2]);
    chart.ShowLegend = true;
    chart.Series[0]["CollectedThreshold"] = "5";
    chart.Series[0]["CollectedLegendText"] = "Rest";
    chart.Series[0]["CollectedColor"] = "Green";
    var graphics = Draw(chart);
    var geometry = chart.Series[0].Geometry;
    Assert.Multiple(() => {
      Assert.That(geometry.FillRunCount, Is.EqualTo(3));
      Assert.That(geometry.Values[5 + 2 * 2], Is.EqualTo(18).Within(0.01), "5 of 100");
      Assert.That(geometry.Colors[2].ToArgb(), Is.EqualTo(Color.Green.ToArgb()));
      Assert.That(graphics.Operations, Has.Some.Contains("Rest"));
      Assert.That(chart.ToolTipText(chart.Series[0], 2), Is.EqualTo("Rest"));
    });
  }

  [Test]
  public void When_only_one_slice_is_small_Then_it_stays_itself() {
    var chart = Make(ChartType.Pie, [50, 45, 2]);
    chart.Series[0]["CollectedThreshold"] = "5";
    Draw(chart);
    Assert.That(chart.Series[0].Geometry.CollectedPoint, Is.EqualTo(-1));
  }

  [Test]
  public void When_a_donut_has_a_radius_Then_its_ring_is_that_wide() {
    var chart = Make(ChartType.Donut);
    chart.Series[0]["DoughnutRadius"] = "25";
    Draw(chart);
    var values = chart.Series[0].Geometry.Values;
    Assert.That(values[3], Is.EqualTo(values[2] * 0.75).Within(0.001));
  }

  [TestCase("SoftEdge")]
  [TestCase("Concave")]
  public void When_a_pie_is_shaded_Then_every_slice_is(string style) {
    var chart = Make(ChartType.Pie);
    chart.Series[0]["PieDrawingStyle"] = style;
    Assert.That(Draw(chart).FilledPatterns, Has.Count.EqualTo(3));
  }

  [Test]
  public void When_bubbles_have_a_scale_Then_the_largest_is_the_size_asked_for() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ShowLegend = false, ChartType = ChartType.Bubble };
    var series = chart.Series.Add("A");
    series.Points.AddXY(1, 5, 100);
    series.Points.AddXY(2, 5, 25);
    series["BubbleMaxSize"] = "20";
    series["BubbleScaleMax"] = "400";
    series["BubbleUseSizeForLabel"] = "true";
    series.IsValueShownAsLabel = true;
    Draw(chart);
    var full = Math.Min(chart.XAxis.Layout.Bounds.Width, chart.YAxis.Layout.Bounds.Height) * 0.2;
    Assert.Multiple(() => {
      Assert.That(series.Geometry.Rects[0].Width, Is.EqualTo(full / 2).Within(full / 5), "a quarter of the scale is half the diameter");
      Assert.That(series.Geometry.Labels.Take(2), Is.EqualTo((string[])["100", "25"]));
    });
  }

  [Test]
  public void When_an_area_shows_marker_lines_Then_each_point_has_one_to_the_base() {
    var chart = Make(ChartType.Area);
    var before = Draw(chart).Operations.Count(static o => o.StartsWith("line", StringComparison.Ordinal));
    chart = Make(ChartType.Area);
    chart.Series[0]["ShowMarkerLines"] = "True";
    Assert.That(Draw(chart).Operations.Count(static o => o.StartsWith("line", StringComparison.Ordinal)), Is.EqualTo(before + 3));
  }

  [Test]
  public void When_a_box_plot_names_a_series_Then_its_box_sums_that_series_up() {
    var chart = Make(ChartType.BoxPlot, [], [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 100]);
    chart.Series[1].ChartType = ChartType.Scatter;
    chart.Series[0]["BoxPlotSeries"] = "S1";
    chart.Series[0]["BoxPlotShowUnusualValues"] = "false";
    Draw(chart);
    var values = chart.Series[0].Points[0].YValues;
    Assert.That(values, Is.EqualTo((double[])[2, 10, 3.5, 8.5, 155 / 11.0, 6]).Within(1e-9));
  }

  [Test]
  public void When_a_radar_shows_lines_Then_it_is_not_filled() {
    int Fills(string style) {
      var chart = Make(ChartType.Radar, [3, 6, 2, 5]);
      chart.Series[0]["RadarDrawingStyle"] = style;
      return Draw(chart).Operations.Count(static o => o.StartsWith("fillpoly", StringComparison.Ordinal));
    }

    Assert.That(Fills("Area") - Fills("Line"), Is.EqualTo(1));
  }
}
