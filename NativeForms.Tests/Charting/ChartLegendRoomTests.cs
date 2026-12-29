using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>A legend never takes the plot away: it gives way in steps, and is left out where nothing helps (#1098).</summary>
[TestFixture]
internal sealed class ChartLegendRoomTests {
  private static readonly string[] _questions = ["Easy to learn", "Fast enough", "Good value", "Would recommend"];

  private static HeadlessBackend _backend = null!;

  /// <summary>The boxes of the texts painted within the plot.</summary>
  private static Rectangle[] TextBounds(Chart chart) {
    var plot = Plot(chart);
    return [.. _backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint().TextRects.Select(static t => t.Bounds).Where(plot.IntersectsWith)];
  }

  /// <summary>A chart measured with text that grows with its font: 7 by 16 pixels a character at 9 points.</summary>
  private static Chart Realize(ChartType type, Size size, ChartDocking side, string[] series, string[] categories) {
    var chart = new Chart { Bounds = new(Point.Empty, size), ChartType = type, Title = "Survey", Font = new("Sans", 9) };
    chart.Legends.Add(new ChartLegend("Key") { Position = side });
    foreach (var name in series) {
      var added = chart.Series.Add(name);
      for (var i = 0; i < categories.Length; ++i)
        added.Points.AddXY(categories[i], 20 + i * 7);
    }

    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    _backend = new HeadlessBackend { FontScaleBase = 9 };
    Application.Run(form, _backend);
    chart.EnsureLayout(null);
    return chart;
  }

  private static Rectangle Plot(Chart chart) => chart.DefaultArea.Context.PlotArea;

  [Test]
  public void Given_a_small_chart_and_long_texts_Then_the_plot_keeps_a_third_and_its_bars(
    [Values(ChartDocking.Left, ChartDocking.Right, ChartDocking.Top, ChartDocking.Bottom)] ChartDocking side,
    [Values(ChartType.Bar, ChartType.Column, ChartType.DivergingStackedBar)] ChartType type) {
    var chart = Realize(type, new(272, 171), side, ["Disagree", "Strongly disagree", "Agree", "Strongly agree"], _questions);
    var plot = Plot(chart);
    var bars = chart.Series[0].Points.Count;
    Assert.Multiple(() => {
      Assert.That(plot.Width, Is.GreaterThanOrEqualTo((272 - 20) / 3), $"{plot}");
      Assert.That(plot.Height, Is.GreaterThanOrEqualTo(40), $"{plot}");
      Assert.That(plot.IntersectsWith(chart.Legends[0].Bounds), Is.False, $"{plot} {chart.Legends[0].Bounds}");
      for (var i = 0; i < bars; ++i)
        Assert.That(HasShape(chart, i), $"bar {i}");
    });
  }

  /// <summary>Whether hit testing finds the point somewhere in the plot.</summary>
  private static bool HasShape(Chart chart, int point) {
    var plot = Plot(chart);
    for (var y = plot.Top; y < plot.Bottom; ++y)
      for (var x = plot.Left; x < plot.Right; x += 2)
        if (chart.HitTest(x, y) is { ElementType: ChartHitTestElement.DataPoint } hit && hit.PointIndex == point)
          return true;

    return false;
  }

  [Test]
  public void Given_room_enough_Then_the_legend_stays_at_its_side_in_its_font([Values(ChartDocking.Left, ChartDocking.Right, ChartDocking.Top, ChartDocking.Bottom)] ChartDocking side) {
    var chart = Realize(ChartType.Column, new(600, 400), side, ["Median", "95th percentile"], ["Search", "Login"]);
    var (legend, plot) = (chart.Legends[0], Plot(chart));
    Assert.Multiple(() => {
      Assert.That(legend.ResolvedFont.SizeInPoints, Is.EqualTo(9));
      Assert.That(side switch {
        ChartDocking.Left => legend.Bounds.Right <= plot.Left,
        ChartDocking.Right => legend.Bounds.Left >= plot.Right,
        ChartDocking.Top => legend.Bounds.Bottom <= plot.Top,
        _ => legend.Bounds.Top >= plot.Bottom,
      }, $"{legend.Bounds} {plot}");
    });
  }

  [Test]
  public void Given_no_room_at_the_side_Then_the_legend_goes_below_with_every_item() {
    var chart = Realize(ChartType.Bar, new(280, 200), ChartDocking.Right, ["Median", "95th percentile"], ["Search", "Checkout"]);
    var legend = chart.Legends[0];
    Assert.Multiple(() => {
      Assert.That(legend.Bounds.Top, Is.GreaterThan(Plot(chart).Bottom));
      Assert.That(legend.Items, Has.Count.EqualTo(2).And.All.Matches<LegendItem>(static i => !i.Bounds.IsEmpty));
      Assert.That(legend.Position, Is.EqualTo(ChartDocking.Right), "the setting stays");
    });
  }

  [Test]
  public void Given_a_radar_Then_the_square_of_its_web_does_not_move_the_legend() {
    var chart = Realize(ChartType.Radar, new(272, 171), ChartDocking.Right, ["Tourer", "Racer"], ["Comfort", "Handling", "Brakes", "Weight", "Range", "Price"]);
    Assert.That(chart.Legends[0].Bounds.Left, Is.GreaterThan(Plot(chart).Right));
  }

  [Test]
  public void Given_a_chart_too_small_for_both_Then_the_legend_is_left_out() {
    var chart = Realize(ChartType.Column, new(110, 70), ChartDocking.Right, ["Strongly disagree", "Strongly agree", "Neither", "Agree"], ["A", "B"]);
    Assert.Multiple(() => {
      Assert.That(chart.Legends[0].Bounds, Is.EqualTo(Rectangle.Empty));
      Assert.That(Plot(chart).Width, Is.GreaterThan(30));
    });
  }

  [Test]
  public void Given_long_names_beside_the_plot_Then_they_leave_it_half_of_the_area() {
    var chart = Realize(ChartType.Bar, new(300, 200), ChartDocking.None, ["Sales"], ["Bundesausbildungsförderungsgesetz", "Tax"]);
    var labels = chart.XAxis.Layout;
    Assert.Multiple(() => {
      Assert.That(Plot(chart).Width, Is.GreaterThanOrEqualTo(120));
      Assert.That(labels.LabelBounds[0].Left, Is.GreaterThanOrEqualTo(0));
      Assert.That(labels.Cut);
    });
  }

  [Test]
  public void Given_a_short_plot_Then_its_axis_still_has_steps_that_fit_the_values() {
    var chart = Realize(ChartType.RangePlot, new(272, 150), ChartDocking.None, ["Temperature"], ["Jan"]);
    chart.Series[0].Points.Clear();
    chart.Series[0].Points.AddXY("Jan", -2, 4);
    chart.Series[0].Points.AddXY("Jul", 14, 26);
    chart.EnsureLayout(null);
    Assert.That((chart.DefaultArea.Context.YMin, chart.DefaultArea.Context.YMax), Is.EqualTo((-20d, 40d)));
  }

  [Test]
  public void Given_tight_rows_Then_the_labels_of_a_dumbbell_do_not_touch() {
    var chart = Realize(ChartType.Dumbbell, new(272, 130), ChartDocking.None, ["2015"], ["Wind", "Solar", "Biomass", "Hydro"]);
    chart.Series[0].Points.Clear();
    var later = chart.Series.Add("2024");
    foreach (var (name, low, high) in new[] { ("Wind", 12.3, 26.9), ("Solar", 6.0, 14.4), ("Biomass", 6.9, 7.2), ("Hydro", 2.9, 4.1) }) {
      chart.Series[0].Points.AddXY(name, low);
      later.Points.AddXY(name, high);
    }

    chart.ShowDataLabels = true;
    chart.EnsureLayout(null);
    var labels = TextBounds(chart);
    Assert.Multiple(() => {
      Assert.That(labels, Has.Length.GreaterThanOrEqualTo(4));
      for (var i = 0; i < labels.Length; ++i)
        for (var j = i + 1; j < labels.Length; ++j)
          Assert.That(labels[i].IntersectsWith(labels[j]), Is.False, $"{labels[i]} {labels[j]}");
    });
  }
}
