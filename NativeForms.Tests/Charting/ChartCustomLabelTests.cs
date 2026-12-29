using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Labels of the application's own on an axis, in rows, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartCustomLabelTests {
  private static Chart Months() {
    var chart = new Chart { Bounds = new(0, 0, 900, 400), ShowLegend = false, ChartType = ChartType.Column };
    var series = new ChartSeries("Sales");
    for (var i = 1; i <= 6; ++i)
      series.Points.AddY(i);
    chart.Series.Add(series);
    return chart;
  }

  private static HeadlessCanvasPeer Realize(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static string[] Labels(ChartAxis axis) => axis.Layout.Labels[..axis.Layout.Count];

  [Test]
  public void Given_an_axis_nobody_labelled_Then_it_holds_no_custom_labels() => Assert.That(Months().XAxis.Custom, Is.Null);

  [Test]
  public void When_the_first_row_has_labels_Then_they_replace_the_automatic_ones_in_the_order_of_the_axis() {
    var chart = Months();
    chart.XAxis.CustomLabels.Add(1.5, 2.5, "Feb");
    chart.XAxis.CustomLabels.Add(0.5, 1.5, "Jan");
    chart.XAxis.CustomLabels.Add(7.5, 9.5, "beyond");
    Realize(chart).RaisePaint();
    var layout = chart.XAxis.Layout;
    Assert.Multiple(() => {
      Assert.That(Labels(chart.XAxis), Is.EqualTo(new[] { "Jan", "Feb" }));
      Assert.That(layout.Values[..2], Is.EqualTo(new[] { 0d, 1d }), "over the first two columns");
    });
  }

  [Test]
  public void When_labels_stand_on_the_value_axis_Then_they_are_centred_in_their_range() {
    var chart = Months();
    (chart.YAxis.Minimum, chart.YAxis.Maximum) = (0, 100);
    chart.YAxis.CustomLabels.Add(0, 30, "Low");
    chart.YAxis.CustomLabels.Add(30, 70, "Medium");
    Realize(chart).RaisePaint();
    Assert.That(chart.YAxis.Layout.Values[..2], Is.EqualTo(new[] { 15d, 50d }));
  }

  [Test]
  public void When_further_rows_have_labels_Then_the_automatic_ones_stay_and_the_rows_lie_beyond() {
    var chart = Months();
    Realize(chart).RaisePaint();
    var before = chart.ImplicitPlot().Bottom;
    var quarter = chart.XAxis.CustomLabels.Add(0.5, 3.5, "Q1", 1, ChartLabelMarkStyle.LineSideMark);
    var year = chart.XAxis.CustomLabels.Add(0.5, 6.5, "2025", 2, ChartLabelMarkStyle.Box);
    var graphics = Realize(chart).RaisePaint();
    var plot = chart.ImplicitPlot();
    Assert.Multiple(() => {
      Assert.That(Labels(chart.XAxis), Has.Length.EqualTo(6));
      Assert.That(quarter.Bounds.Top, Is.GreaterThanOrEqualTo(chart.XAxis.Layout.LabelBounds[0].Bottom));
      Assert.That(year.Bounds.Top, Is.GreaterThanOrEqualTo(quarter.Bounds.Bottom));
      Assert.That(year.Bounds.Bottom, Is.LessThanOrEqualTo(400));
      Assert.That((quarter.Bounds.Left, year.Bounds.Right), Is.EqualTo((plot.Left, plot.Right)));
      Assert.That(plot.Bottom, Is.LessThan(before), "the plot makes room");
      Assert.That(graphics.TextDraws.Select(static t => t.Text), Has.Some.EqualTo("Q1").And.Some.EqualTo("2025"));
      Assert.That(graphics.OutOfBoundsOperations, Is.Empty);
    });
  }

  [Test]
  public void When_rows_lie_beside_an_upright_axis_Then_their_text_is_turned_and_stays_in_the_chart() {
    foreach (var type in new[] { ChartType.Column, ChartType.Bar }) {
      var chart = Months();
      chart.ChartType = type;
      var axis = type == ChartType.Bar ? chart.XAxis : chart.YAxis;
      var label = axis.CustomLabels.Add(1, 5, "Range", 1, ChartLabelMarkStyle.SideMark);
      Realize(chart).RaisePaint();
      Assert.That(label.Bounds, Is.Not.EqualTo(Rectangle.Empty), $"{type}");
      Assert.That(label.Bounds.Left, Is.GreaterThanOrEqualTo(0), $"{type}");
      Assert.That(label.Bounds.Right, Is.LessThanOrEqualTo(axis.Layout.LabelBounds[0].Left), $"{type}");
    }
  }

  [Test]
  public void When_labels_ask_for_marks_or_lines_Then_the_axis_has_them_only_there() {
    var chart = Months();
    chart.XAxis.MajorGrid.Enabled = true;
    chart.XAxis.MajorGrid.LineColor = Color.FromArgb(255, 1, 2, 3);
    chart.XAxis.MajorTickMark.LineColor = Color.FromArgb(255, 4, 5, 6);
    chart.XAxis.CustomLabels.Add(0.5, 1.5, "Jan", 0, ChartLabelMarkStyle.None, ChartGridTickTypes.Gridline);
    chart.XAxis.CustomLabels.Add(1.5, 2.5, "Feb", 0, ChartLabelMarkStyle.None, ChartGridTickTypes.All);
    var operations = Realize(chart).RaisePaint().Operations;
    Assert.Multiple(() => {
      Assert.That(operations.Count(static o => o.StartsWith("line #FF010203", StringComparison.Ordinal)), Is.EqualTo(2));
      Assert.That(operations.Count(static o => o.StartsWith("line #FF040506", StringComparison.Ordinal)), Is.EqualTo(1));
    });
  }

  [Test]
  public void When_the_pointer_is_on_a_custom_label_Then_the_hit_names_it_and_its_colour_is_its_own() {
    var chart = Months();
    var january = chart.XAxis.CustomLabels.Add(0.5, 1.5, "Jan");
    january.ForeColor = Color.FromArgb(255, 1, 2, 3);
    var first = chart.XAxis.CustomLabels.Add(0.5, 6.5, "2025", 1);
    var graphics = Realize(chart).RaisePaint();
    var at = chart.XAxis.Layout.LabelBounds[0].Location;
    Assert.Multiple(() => {
      Assert.That(chart.HitTest(at.X + 1, at.Y + 1).Object, Is.SameAs(january));
      Assert.That(chart.HitTest(first.Bounds.X + 1, first.Bounds.Y + 1).Object, Is.SameAs(first));
      Assert.That(chart.HitTest(first.Bounds.X + 1, first.Bounds.Y + 1).ElementType, Is.EqualTo(ChartHitTestElement.AxisLabel));
      Assert.That(graphics.Operations, Has.Some.Contains("#FF010203").And.Some.Contains("Jan"));
    });
  }

  [Test]
  public void When_the_labels_are_off_Then_no_row_is_shown() {
    var chart = Months();
    var label = chart.XAxis.CustomLabels.Add(0.5, 6.5, "2025", 1);
    chart.XAxis.LabelStyle.Enabled = false;
    Realize(chart).RaisePaint();
    Assert.That(label.Bounds, Is.EqualTo(Rectangle.Empty));
  }
}

internal static class ChartTestExtensions {
  /// <summary>The plot of a chart without areas of its own.</summary>
  public static Rectangle ImplicitPlot(this Chart chart) => chart.XAxis.Parent is ChartArea area ? area.Context.PlotArea : default;
}
