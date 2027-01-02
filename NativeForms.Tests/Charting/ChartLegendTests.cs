using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Where legends and titles are, and what a legend consists of, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartLegendTests {
  private static Chart Sales(out ChartLegend legend) {
    var chart = new Chart { Bounds = new(0, 0, 800, 600), ChartType = ChartType.Column };
    chart.ChartAreas.Add(new ChartArea("Main"));
    chart.Legends.Add(legend = new ChartLegend("Key"));
    foreach (var (name, values) in new[] { ("North", new[] { 1.0, 2, 6 }), ("South", [4, 4, 1]) }) {
      var series = new ChartSeries(name);
      foreach (var value in values)
        series.Points.AddY(value);
      chart.Series.Add(series);
    }

    return chart;
  }

  private static HeadlessCanvasPeer Realize(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static Rectangle Plot(Chart chart) => chart.ChartAreas[0].Context.PlotArea;

  [TestCase(ChartAlignment.Near)]
  [TestCase(ChartAlignment.Center)]
  [TestCase(ChartAlignment.Far)]
  public void Given_an_alignment_Then_the_legend_sits_there_on_its_side(ChartAlignment alignment) {
    var chart = Sales(out var legend);
    legend.Alignment = alignment;
    Realize(chart).RaisePaint();
    var middle = legend.Bounds.Y + legend.Bounds.Height / 2;
    Assert.That(middle, alignment switch {
      ChartAlignment.Near => Is.LessThan(100),
      ChartAlignment.Far => Is.GreaterThan(500),
      _ => Is.InRange(290, 310),
    });
    Assert.That(Plot(chart).Right, Is.LessThanOrEqualTo(legend.Bounds.X));
  }

  [Test]
  public void When_a_legend_or_a_title_has_a_position_Then_it_is_there_and_takes_no_room() {
    var chart = Sales(out var legend);
    legend.Visible = false;
    Realize(chart).RaisePaint();
    var alone = Plot(chart);
    legend.Visible = true;
    legend.ElementPosition.FromRectangleF(new(5, 85, 40, 5));
    var title = new ChartTitle("Sales");
    title.Position.FromRectangleF(new(10, 4, 80, 9));
    chart.Titles.Add(title);
    chart.HitTest(0, 0);
    Assert.Multiple(() => {
      Assert.That(legend.Bounds, Is.EqualTo(new Rectangle(40, 510, 320, 30)));
      Assert.That(legend.Items, Has.All.Matches<LegendItem>(i => legend.Bounds.Contains(i.Bounds)), "a flat place is used up to its edges");
      Assert.That(title.Bounds, Is.EqualTo(new Rectangle(80, 24, 640, 54)));
      Assert.That(Plot(chart), Is.EqualTo(alone));
    });
  }

  [TestCase(true)]
  [TestCase(false)]
  public void When_a_legend_is_docked_to_an_area_Then_it_lies_on_its_plot_or_beside_its_axes(bool inside) {
    var chart = Sales(out var legend);
    var second = new ChartArea("Second");
    chart.ChartAreas.Add(second);
    legend.DockedToChartArea = "Second";
    legend.IsDockedInsideChartArea = inside;
    legend.Alignment = ChartAlignment.Near;
    chart.Titles.Add(new ChartTitle("Below") { DockedToChartArea = "Second", IsDockedInsideChartArea = inside });
    Realize(chart).RaisePaint();
    var plot = second.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(plot.Contains(legend.Bounds), Is.EqualTo(inside));
      Assert.That(plot.Contains(chart.Titles[0].Bounds), Is.EqualTo(inside));
      Assert.That(legend.Bounds.Y, Is.GreaterThan(290), "in the second area");
      if (!inside)
        Assert.That(plot.Right, Is.LessThanOrEqualTo(legend.Bounds.X));
      Assert.That(Plot(chart).Right, Is.GreaterThan(780), "the other area keeps its room");
    });
  }

  [Test]
  public void When_a_title_stands_at_a_side_Then_its_text_is_turned() {
    var chart = Sales(out _);
    var title = new ChartTitle("Units sold") { Docking = ChartDocking.Left };
    chart.Titles.Add(title);
    var canvas = Realize(chart);
    canvas.RaisePaint();
    Assert.That(title.Bounds.Width, Is.LessThan(40));
    title.TextOrientation = ChartTextOrientation.Horizontal;
    canvas.RaisePaint();
    Assert.That(title.Bounds.Width, Is.GreaterThan(40));
    title.TextOrientation = ChartTextOrientation.Stacked;
    canvas.RaisePaint();
    Assert.That(title.Bounds.Width, Is.LessThan(40));
    Assert.That(title.Lines, Has.Length.EqualTo(10));
  }

  [TestCase("Sales\nof 2025")]
  [TestCase("Sales\\nof 2025")]
  public void When_a_title_has_a_line_break_Then_it_has_two_lines(string text) {
    var chart = Sales(out _);
    var title = new ChartTitle(text);
    chart.Titles.Add(title);
    var g = Realize(chart).RaisePaint();
    Assert.That(g.Operations, Has.Some.Contains("\"Sales\"").And.Some.Contains("\"of 2025\""));
    Assert.That(title.Bounds.Height, Is.EqualTo(title.LineHeight * 2));
  }

  [Test]
  public void Given_a_docking_offset_Then_the_title_is_moved_by_percents_of_the_chart() {
    var chart = Sales(out _);
    var title = new ChartTitle("Sales");
    chart.Titles.Add(title);
    Realize(chart).RaisePaint();
    var before = title.Bounds;
    title.DockingOffset = 10;
    chart.HitTest(0, 0);
    Assert.That(title.Bounds, Is.EqualTo(before with { Y = before.Y + 60 }));
  }

  [Test]
  public void Given_items_of_the_application_Then_they_follow_those_of_the_series() {
    var chart = Sales(out var legend);
    var item = new LegendItem("Goal", Color.Red, LegendSymbolType.Line) { BorderWidth = 3, ToolTip = "agreed" };
    legend.CustomItems.Add(item);
    legend.CustomItems.Add(new LegendItem("Hidden", Color.Red) { Enabled = false });
    legend.CustomItems.Add(new LegendItem("Star", Color.Blue, LegendSymbolType.Marker) { MarkerStyle = ChartMarkerStyle.Square, MarkerColor = Color.Green, MarkerSize = 6 });
    var g = Realize(chart).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(legend.Items.Select(static i => i.Text), Is.EqualTo(new[] { "North", "South", "Goal", "Star" }));
      Assert.That(g.Operations, Has.Some.Match("^line #FFFF0000 "));
      Assert.That(g.Operations, Has.Some.StartsWith("fill #FF008000 "));
      Assert.That(chart.HitTest(item.Bounds.Location).Object, Is.SameAs(item));
    });

    item.Text = "Target";
    Assert.That(chart.HitTest(0, 0), Is.Not.Null);
    Assert.That(item.TextBounds.Width, Is.GreaterThan(0));
  }

  [Test]
  public void Given_columns_Then_a_series_shows_its_figures_under_their_headers() {
    var chart = Sales(out var legend);
    legend.CellColumns.Add(new LegendCellColumn("Colour", LegendCellColumnType.SeriesSymbol, ""));
    legend.CellColumns.Add(new LegendCellColumn("Name", LegendCellColumnType.Text, "#LEGENDTEXT", ContentAlignment.MiddleLeft));
    legend.CellColumns.Add(new LegendCellColumn("Sum", LegendCellColumnType.Text, "#TOTAL{N1}"));
    legend.CellColumns.Add(new LegendCellColumn { Name = "Range", Text = "#MIN-#MAX/#AVG", MinimumWidth = 2000 });
    legend.HeaderSeparator = LegendSeparatorStyle.DoubleLine;
    legend.Title = "Regions";
    var g = Realize(chart).RaisePaint();
    var north = legend.Items[0].ShownCells!;
    var south = legend.Items[1].ShownCells!;
    Assert.Multiple(() => {
      Assert.That(north.Select(static c => c.ShownText), Is.EqualTo(new[] { "", "North", 9.0.ToString("N1"), "1-6/3" }));
      Assert.That(south.Select(static c => c.Bounds.X), Is.EqualTo(north.Select(static c => c.Bounds.X)), "columns line up");
      Assert.That(legend.CellColumns["Range"].HeaderBounds, Is.EqualTo(Rectangle.Empty));
      Assert.That(legend.CellColumns[2].HeaderBounds.X, Is.EqualTo(north[2].Bounds.X));
      Assert.That(legend.CellColumns[2].HeaderBounds.Bottom, Is.LessThan(north[2].Bounds.Y));
      Assert.That(north[3].Bounds.Width, Is.GreaterThan(100));
      foreach (var text in new[] { "Regions", "Colour", "Name", "Sum" })
        Assert.That(g.Operations, Has.Some.Contains($"\"{text}\""));
      Assert.That(legend.Bounds.Contains(legend.Items[1].Bounds));
    });
  }

  [Test]
  public void Given_items_with_cells_Then_a_wide_cell_spans_columns_and_the_cells_have_their_own_looks() {
    var chart = Sales(out var legend);
    chart.Series[0].IsVisibleInLegend = chart.Series[1].IsVisibleInLegend = false;
    var first = legend.CustomItems.Add(Color.Red, "one");
    first.Cells.Add(LegendCellType.SeriesSymbol, "", ContentAlignment.MiddleCenter);
    first.Cells.Add(new LegendCell("left") { ForeColor = Color.Lime, BackColor = Color.Navy, ToolTip = "cell tip", Name = "L" });
    first.Cells.Add(new LegendCell("right"));
    var second = legend.CustomItems.Add(Color.Red, "two");
    second.Cells.Add(new LegendCell("a text over all three of the columns there are") { CellSpan = 3 });
    var g = Realize(chart).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(second.Cells[0].Bounds, Is.EqualTo(second.Bounds));
      Assert.That(second.Bounds.Width, Is.EqualTo(first.Bounds.Width));
      Assert.That(first.Cells["L"].Bounds.Left, Is.EqualTo(first.Cells[0].Bounds.Right));
      Assert.That(g.Operations, Has.Some.StartsWith("fill #FF000080 "));
      Assert.That(g.Operations, Has.Some.Match("text \"left\".*#FF00FF00"));
      Assert.That(first.TipAt(first.Cells[1].Bounds.Location), Is.EqualTo("cell tip"));
      Assert.That(first.SymbolBounds.IsEmpty, Is.False);
    });
  }

  [Test]
  public void Given_a_wide_table_Then_items_stand_side_by_side_with_lines_between_them() {
    var chart = Sales(out var legend);
    legend.Position = ChartDocking.Bottom;
    legend.CellColumns.Add(new LegendCellColumn());
    legend.ItemColumnSeparator = LegendSeparatorStyle.Line;
    legend.ItemColumnSeparatorColor = Color.Red;
    var canvas = Realize(chart);
    var g = canvas.RaisePaint();
    Assert.That(legend.Items[1].Bounds.Y, Is.EqualTo(legend.Items[0].Bounds.Y));
    Assert.That(g.Operations, Has.Some.StartsWith("fill #FFFF0000 "));
    legend.LegendStyle = LegendStyle.Column;
    legend.InterlacedRows = true;
    legend.InterlacedRowsColor = Color.Yellow;
    g = canvas.RaisePaint();
    Assert.That(legend.Items[1].Bounds.Y, Is.GreaterThan(legend.Items[0].Bounds.Y));
    Assert.That(g.Operations.Count(static o => o.StartsWith("fill #FFFFFF00 ")), Is.EqualTo(1));
  }

  [Test]
  public void The_orientation_and_the_legend_style_are_one_setting() {
    var legend = new ChartLegend { LegendStyle = LegendStyle.Row };
    Assert.That(legend.Orientation, Is.EqualTo(ChartOrientation.Horizontal));
    legend.Orientation = null;
    Assert.That(legend.LegendStyle, Is.EqualTo(LegendStyle.Table));
  }

  [Test]
  public void A_plain_legend_holds_nothing_of_all_this() {
    var chart = Sales(out var legend);
    Realize(chart).RaisePaint();
    Assert.That(legend.Details, Is.Null);
    Assert.That(legend.Place, Is.Null);
    Assert.That(legend.Title, Is.Empty);
    Assert.That(legend.Details, Is.Null, "reading asks for nothing");
  }
}
