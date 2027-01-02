using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Crowded axis labels and legends find room as in DataVisualization instead of losing labels (#1098).</summary>
[TestFixture]
internal sealed class ChartLabelFitTests {
  private static Chart Columns(int count, string prefix, int width = 600, int height = 400) {
    var chart = new Chart { Bounds = new(0, 0, width, height), ShowLegend = false, ChartType = ChartType.Column };
    var series = new ChartSeries("Sales");
    for (var i = 0; i < count; ++i)
      series.Points.AddXY($"{prefix}{i}", i + 1);
    chart.Series.Add(series);
    return chart;
  }

  /// <summary>Paints the chart with text that grows with its font: 7 by 16 pixels a character at 9 points.</summary>
  private static HeadlessCanvasPeer Realize(Chart chart) {
    var backend = new HeadlessBackend { FontScaleBase = 9 };
    chart.Font = new Font("Sans", 9);
    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    chart.EnsureLayout(null); // measured by the backend, whose text grows with the font; a paint's does not
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static AxisLayout Layout(Chart chart) {
    Realize(chart).RaisePaint();
    return chart.XAxis.Layout;
  }

  private static int Shown(AxisLayout layout) => layout.LabelBounds.Take(layout.Count).Count(static b => !b.IsEmpty);

  [Test]
  public void Given_room_for_every_label_Then_they_keep_their_look() {
    var layout = Layout(Columns(5, "Item "));
    Assert.Multiple(() => {
      Assert.That((layout.Angle, layout.Staggered, layout.Lines), Is.EqualTo((0, false, (string[]?[]?)null)));
      Assert.That(layout.Font.SizeInPoints, Is.EqualTo(9));
      Assert.That(Shown(layout), Is.EqualTo(5));
    });
  }

  [Test]
  public void Given_labels_slightly_too_wide_Then_a_smaller_font_is_enough() {
    var layout = Layout(Columns(9, "Regions_"));
    Assert.Multiple(() => {
      Assert.That(Shown(layout), Is.EqualTo(9));
      Assert.That((layout.Angle, layout.Staggered), Is.EqualTo((0, false)));
      Assert.That(layout.Font.SizeInPoints, Is.InRange(8f, 8.5f));
    });
  }

  [Test]
  public void Given_labels_too_wide_for_one_row_Then_they_stand_in_two() {
    var layout = Layout(Columns(9, "Region_No_"));
    var rows = layout.LabelBounds.Take(9).Select(static b => b.Y).ToArray();
    Assert.Multiple(() => {
      Assert.That(layout.Staggered);
      Assert.That(Shown(layout), Is.EqualTo(9));
      Assert.That(rows.Distinct().Count(), Is.EqualTo(2));
      Assert.That(rows[0], Is.EqualTo(rows[2]).And.LessThan(rows[1]));
    });
  }

  [Test]
  public void Given_labels_of_several_words_Then_they_break_into_lines() {
    var chart = Columns(9, "Sales region north ");
    chart.XAxis.LabelAutoFitStyle = ChartLabelAutoFitStyles.WordWrap;
    var peer = Realize(chart);
    var graphics = peer.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(Shown(chart.XAxis.Layout), Is.EqualTo(9));
      Assert.That(graphics.Operations, Has.Some.Contains("text \"region\"").Or.Some.Contains("text \"Sales\""));
    });
  }

  [Test]
  public void Given_many_labels_Then_they_turn_and_none_is_lost() {
    var chart = Columns(20, "Department_");
    var peer = Realize(chart);
    var graphics = peer.RaisePaint();
    var layout = chart.XAxis.Layout;
    Assert.Multiple(() => {
      Assert.That(layout.Angle, Is.EqualTo(60).Or.EqualTo(-90).Or.EqualTo(30));
      Assert.That(Shown(layout), Is.EqualTo(20));
      Assert.That(layout.LabelBounds.Take(20), Has.All.Matches<Rectangle>(b => b.Bottom <= 400 && b.Right <= 600 && b.X >= 0));
      Assert.That(graphics.Operations.Count(static o => o.Contains("\"Department_")), Is.EqualTo(20));
    });
  }

  [Test]
  public void Given_labels_no_look_makes_fit_Then_they_keep_theirs_and_some_are_left_out() {
    var layout = Layout(Columns(200, "Department_"));
    Assert.Multiple(() => {
      Assert.That((layout.Angle, layout.Staggered), Is.EqualTo((0, false)));
      Assert.That(layout.Font.SizeInPoints, Is.EqualTo(9));
      Assert.That(Shown(layout), Is.InRange(2, 20));
    });
  }

  [Test]
  public void Given_auto_fit_is_off_Then_crowded_labels_are_left_out() {
    var chart = Columns(20, "Department_");
    chart.XAxis.IsLabelAutoFit = false;
    var layout = Layout(chart);
    Assert.Multiple(() => {
      Assert.That(layout.Angle, Is.Zero);
      Assert.That(Shown(layout), Is.LessThan(20));
    });
  }

  [TestCase(45)]
  [TestCase(-45)]
  [TestCase(90)]
  [TestCase(-90)]
  public void Given_an_angle_Then_the_labels_take_it(int angle) {
    var chart = Columns(6, "Item ");
    chart.XAxis.LabelStyle.Angle = angle;
    var graphics = Realize(chart).RaisePaint();
    var layout = chart.XAxis.Layout;
    Assert.Multiple(() => {
      Assert.That(layout.Angle, Is.EqualTo(angle));
      Assert.That(Shown(layout), Is.EqualTo(6));
      Assert.That(layout.LabelBounds[0].Height, Is.GreaterThan(16));
      Assert.That(graphics.Operations.Count(o => o.StartsWith(Math.Abs(angle) == 90 ? "vtext \"Item" : "text \"Item", StringComparison.Ordinal)), Is.EqualTo(6));
      // A label reading down ends right of its tick, one reading up left of it.
      var center = layout.LabelBounds[2].X + layout.LabelBounds[2].Width / 2 - layout.Pixels[2];
      Assert.That(Math.Sign(Math.Abs(center) <= 1 ? 0 : center), Is.EqualTo(Math.Abs(angle) == 90 ? 0 : Math.Sign(angle)));
    });
  }

  [Test]
  public void When_an_angle_is_set_Then_two_rows_end_and_the_other_way_round() {
    var style = new Chart().XAxis.LabelStyle;
    style.IsStaggered = true;
    style.Angle = 30;
    Assert.That((style.IsStaggered, style.Angle), Is.EqualTo((false, 30)));
    style.IsStaggered = true;
    Assert.That((style.IsStaggered, style.Angle), Is.EqualTo((true, 0)));
  }

  [Test]
  public void Given_a_bar_chart_with_long_names_Then_every_name_is_shown() {
    var chart = Columns(16, "Department ", height: 300);
    chart.ChartType = ChartType.Bar;
    var layout = Layout(chart);
    Assert.Multiple(() => {
      Assert.That(layout.Edge, Is.EqualTo(AxisEdge.Left));
      Assert.That(layout.Font.SizeInPoints, Is.LessThan(9));
      Assert.That(Shown(layout), Is.EqualTo(16));
    });
  }

  [Test]
  public void Given_a_long_legend_Then_its_font_shrinks_until_every_item_is_shown() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300) };
    for (var i = 0; i < 14; ++i) {
      var series = new ChartSeries($"Series {i}");
      series.Points.AddY(i);
      chart.Series.Add(series);
    }

    var legend = new ChartLegend("Default");
    chart.Legends.Add(legend);
    Realize(chart).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(legend.ResolvedFont.SizeInPoints, Is.InRange(7f, 8f));
      Assert.That(legend.Items, Has.All.Matches<LegendItem>(static i => !i.Bounds.IsEmpty));
    });

    legend.IsTextAutoFit = false;
    chart.EnsureLayout(null);
    Assert.That(legend.Items.Count(static i => i.Bounds.IsEmpty), Is.GreaterThan(0));
  }

  [Test]
  public void Given_more_numbered_points_than_labels_fit_Then_the_labels_count_in_even_steps() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ShowLegend = false };
    chart.Series.Add("Sales").Points.DataBindY(Enumerable.Range(1, 120));
    var layout = Layout(chart);
    var shown = Enumerable.Range(0, layout.Count).Where(i => !layout.LabelBounds[i].IsEmpty).Select(i => int.Parse(layout.Labels[i])).ToArray();
    Assert.Multiple(() => {
      Assert.That(shown.Zip(shown.Skip(1), static (a, b) => b - a).Distinct().Count(), Is.EqualTo(1), string.Join(' ', shown));
      Assert.That(shown, Has.Length.GreaterThan(5));
    });
  }
}
