using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Gradients, patterns, shadows, frames and labels of series and points, as in DataVisualization (#1096, #1098).</summary>
[TestFixture]
internal sealed class ChartPointLookTests {
  private static readonly Color Ink = Color.FromArgb(255, 16, 32, 48);
  private static readonly Color Ground = Color.FromArgb(255, 160, 176, 192);

  private static Chart Make(ChartType type = ChartType.Column) {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ShowLegend = false, ChartType = type };
    var series = chart.Series.Add("Sales");
    series.Color = Ink;
    foreach (var value in (int[])[3, 6, 2])
      series.Points.AddY(value);
    return chart;
  }

  private static RecordingGraphics Draw(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();
  }

  private static string[] Paint(Chart chart) => [.. Draw(chart).Operations.Skip(1).Select(static o => o.Replace("#FF", "#", StringComparison.Ordinal))];

  private static Rectangle Bar(Chart chart, int point) => chart.Series[0].Geometry.Rects[point];

  [Test]
  public void Given_plain_points_Then_neither_they_nor_their_series_hold_a_look() {
    var chart = Make();
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(chart.Series[0].Look, Is.Null);
      Assert.That(chart.Series[0].Points.Select(static p => p.Look), Is.All.Null);
      Assert.That(chart.Series[0].Points[0].MarkerSize, Is.EqualTo(chart.Series[0].MarkerSize));
    });
  }

  [Test]
  public void Given_a_value_of_the_point_Then_it_wins_over_the_series() {
    var chart = Make();
    var series = chart.Series[0];
    series.BorderColor = Color.Red;
    series.BackGradientStyle = ChartGradientStyle.TopBottom;
    var point = series.Points[1];
    point.BorderColor = Color.Blue;
    point.BorderWidth = 1;
    Assert.Multiple(() => {
      Assert.That((point.BorderColor, point.BorderWidth, point.BackGradientStyle), Is.EqualTo((Color.Blue, 1, ChartGradientStyle.TopBottom)));
      Assert.That((series.Points[0].BorderColor, series.Points[0].BorderWidth), Is.EqualTo((Color.Red, series.LineWidth)));
    });
  }

  [Test]
  public void Given_a_value_set_before_the_point_joins_Then_it_stays_the_points() {
    var point = new ChartPoint(0, 1) { BorderWidth = 1 };
    var series = new ChartSeries("Sales") { LineWidth = 4 };
    series.Points.Add(point);
    Assert.That(point.BorderWidth, Is.EqualTo(1));
  }

  [Test]
  public void When_the_series_has_a_gradient_Then_every_bar_runs_to_the_secondary_colour() {
    var chart = Make();
    chart.Series[0].BackGradientStyle = ChartGradientStyle.LeftRight;
    chart.Series[0].BackSecondaryColor = Ground;
    var operations = Paint(chart);
    var bar = Bar(chart, 1);
    Assert.Multiple(() => {
      Assert.That(operations, Has.Some.EqualTo($"fill #102030 {bar.X},{bar.Y},1,{bar.Height}"));
      Assert.That(operations, Has.Some.EqualTo($"fill #A0B0C0 {bar.Right - 1},{bar.Y},1,{bar.Height}"));
    });
  }

  [Test]
  public void When_one_point_has_a_pattern_Then_only_its_bar_shows_both_colours() {
    var chart = Make();
    var point = chart.Series[0].Points[0];
    point.BackHatchStyle = ChartHatchStyle.Horizontal;
    point.BackSecondaryColor = Ground;
    var graphics = Draw(chart);
    var (tile, width, height, _, _) = graphics.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That((width, height), Is.EqualTo((8, 8)));
      Assert.That(tile.Count(static p => p == Ink.ToArgb()), Is.EqualTo(8), "one line of the colour");
      Assert.That(tile.Count(static p => p == Ground.ToArgb()), Is.EqualTo(56), "on the secondary one");
      Assert.That(graphics.Operations, Has.Some.EqualTo($"fill #FF102030 {Text(Bar(chart, 1))}"), "the plain neighbour");
    });
  }

  [Test]
  public void When_the_series_casts_a_shadow_Then_it_falls_before_each_bar() {
    var chart = Make();
    chart.Series[0].ShadowOffset = 4;
    chart.Series[0].ShadowColor = Color.FromArgb(128, 1, 2, 3);
    var operations = Paint(chart);
    var bar = Array.FindIndex(operations, o => o == $"fill #102030 {Text(Bar(chart, 0))}");
    Assert.That(operations[..bar].Any(static o => o.Contains("010203", StringComparison.Ordinal)), string.Join("\n", operations));
  }

  [TestCase(ChartType.Area)]
  [TestCase(ChartType.Pie)]
  public void When_a_polygon_has_a_gradient_Then_it_ends_in_the_secondary_colour(ChartType type) {
    var chart = Make(type);
    chart.Series[0].Color = Ink;
    chart.Series[0].BackGradientStyle = ChartGradientStyle.TopBottom;
    chart.Series[0].BackSecondaryColor = Color.FromArgb(255, 255, 0, 255);
    var ramps = Draw(chart).FilledPatterns;
    Assert.Multiple(() => {
      Assert.That(ramps, Has.Count.EqualTo(type == ChartType.Pie ? 3 : 1));
      Assert.That(Color.FromArgb(ramps[0].Item1[^1]), Is.EqualTo(Color.FromArgb(255, 255, 0, 255)));
      Assert.That(ramps[0].Item1[0], Is.Not.EqualTo(ramps[0].Item1[^1]));
    });
  }

  [Test]
  public void When_markers_have_a_step_Then_only_every_second_point_has_one() {
    var chart = Make(ChartType.Line);
    chart.Series[0].MarkerBorderColor = Color.FromArgb(255, 1, 2, 3);
    var all = Paint(chart).Count(static o => o.Contains("010203", StringComparison.Ordinal));
    chart = Make(ChartType.Line);
    chart.Series[0].MarkerBorderColor = Color.FromArgb(255, 1, 2, 3);
    chart.Series[0].MarkerStep = 2;
    var some = Paint(chart).Count(static o => o.Contains("010203", StringComparison.Ordinal));
    Assert.That((all, some), Is.EqualTo((3, 2)));
  }

  [Test]
  public void When_a_label_has_a_ground_and_a_frame_Then_both_lie_under_its_text() {
    var chart = Make();
    var point = chart.Series[0].Points[1];
    point.Label = "Best";
    point.LabelBackColor = Ground;
    point.LabelBorderColor = Color.FromArgb(255, 1, 2, 3);
    point.LabelForeColor = Color.FromArgb(255, 9, 8, 7);
    var operations = Paint(chart);
    var ground = Array.FindIndex(operations, static o => o.StartsWith("fill #A0B0C0", StringComparison.Ordinal));
    var text = Array.FindIndex(operations, static o => o.Contains("Best", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(ground, Is.InRange(0, text - 1));
      Assert.That(operations[text], Does.Contain("090807"));
      Assert.That(operations[ground..text].Any(static o => o.Contains("010203", StringComparison.Ordinal)));
    });
  }

  [Test]
  public void When_a_legend_lists_a_series_with_a_pattern_Then_its_symbol_shows_it() {
    var chart = Make();
    chart.ShowLegend = true;
    chart.Series[0].BackHatchStyle = ChartHatchStyle.Vertical;
    chart.Series[0].BackSecondaryColor = Ground;
    Assert.That(Draw(chart).FilledPatterns, Has.Count.EqualTo(4), "three bars and the symbol");
  }

  private static string Text(Rectangle r) => $"{r.X},{r.Y},{r.Width},{r.Height}";
}
