using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Zoomed axes, their scroll bars, cursors and drawn ranges, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartViewTests {
  private static Chart Points(int count, ChartType type = ChartType.Column) {
    var chart = new Chart { Bounds = new(0, 0, 900, 400), ShowLegend = false, ChartType = type };
    chart.ChartAreas.Add("Main");
    var series = chart.Series.Add("Sales");
    for (var i = 1; i <= count; ++i)
      if (type == ChartType.Column)
        series.Points.AddY(i);
      else
        series.Points.AddXY(i, i);
    return chart;
  }

  private static HeadlessCanvasPeer Realize(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.RaisePaint();
    return canvas;
  }

  private static string[] Labels(ChartAxis axis) => axis.Layout.Labels[..axis.Layout.Count];

  private static ChartRenderContext Context(Chart chart) => chart.ChartAreas[0].Context;

  [Test]
  public void When_a_view_is_set_Then_only_its_categories_are_shown_over_the_whole_plot() {
    var chart = Points(20);
    chart.XAxis.ScaleView.Position = 5;
    chart.XAxis.ScaleView.Size = 3;
    Realize(chart);
    var context = Context(chart);
    Assert.Multiple(() => {
      Assert.That(Labels(chart.XAxis), Is.EqualTo(new[] { "5", "6", "7", "8" }));
      Assert.That(context.XToPixel(3.5), Is.EqualTo(context.PlotArea.Left), "half a slot before the first");
      Assert.That(context.SlotSize, Is.EqualTo(context.PlotArea.Width / 4.0).Within(0.01));
      Assert.That((chart.XAxis.ScaleView.ViewMinimum, chart.XAxis.ScaleView.ViewMaximum), Is.EqualTo((5.0, 8.0)));
      Assert.That(chart.XAxis.ScaleView.IsZoomed);
      Assert.That(chart.XAxis.ScrollBar.IsVisible);
    });
  }

  [Test]
  public void When_values_are_zoomed_Then_the_labels_get_finer_steps() {
    var chart = Points(100, ChartType.Line);
    Realize(chart);
    var whole = chart.XAxis.Layout.Interval;
    chart.XAxis.ScaleView.Zoom(40, 50);
    chart.HitTest(0, 0);
    Assert.Multiple(() => {
      Assert.That(chart.XAxis.Layout.Interval, Is.LessThan(whole));
      Assert.That((chart.XAxis.Layout.Min, chart.XAxis.Layout.Max), Is.EqualTo((40.0, 50.0)));
      Assert.That(chart.XAxis.PixelPositionToValue(chart.XAxis.ValueToPixelPosition(43)), Is.EqualTo(43).Within(0.02));
    });
  }

  [Test]
  public void When_dates_are_zoomed_by_a_unit_Then_the_view_is_as_long_as_the_calendar_says() {
    var chart = Points(0, ChartType.Line);
    for (var month = 0; month < 24; ++month)
      chart.Series[0].Points.AddXY(new DateTime(2024, 1, 1).AddMonths(month), month);
    chart.XAxis.ScaleView.Zoom(new DateTime(2024, 2, 1).ToOADate(), 1, ChartIntervalType.Months);
    Realize(chart);
    Assert.That(DateTime.FromOADate(chart.XAxis.ScaleView.ViewMaximum), Is.EqualTo(new DateTime(2024, 3, 1)));
  }

  [Test]
  public void Given_labels_of_points_beyond_the_view_Then_they_are_left_out() {
    var chart = Points(20);
    chart.ShowDataLabels = true;
    chart.XAxis.ScaleView.Zoom(5, 8);
    Realize(chart);
    Assert.That(chart.Series[0].Geometry.Labels[..chart.Series[0].Geometry.LabelCount], Is.EqualTo(new[] { "5", "6", "7", "8" }));
  }

  [Test]
  public void When_the_scroll_bar_is_used_Then_the_view_moves_and_the_events_tell() {
    var chart = Points(20);
    chart.XAxis.ScaleView.Zoom(5, 9);
    var changed = new List<double>();
    var parts = new List<ChartScrollBarPart>();
    chart.AxisViewChanged += (_, e) => changed.Add(e.NewPosition);
    chart.AxisScrollBarClicked += (_, e) => parts.Add(e.ButtonType);
    var canvas = Realize(chart);
    var bar = chart.XAxis.ScrollBar;
    Assert.That(bar.Bounds.Y, Is.EqualTo(Context(chart).PlotArea.Bottom), "between the plot and the labels");
    Press(ChartScrollBarPart.SmallIncrement);
    Press(ChartScrollBarPart.LargeIncrement);
    Press(ChartScrollBarPart.LargeDecrement);
    Press(ChartScrollBarPart.SmallDecrement);
    Assert.That(changed, Is.EqualTo(new[] { 6.0, 10, 6, 5 }));

    var thumb = Middle(bar.Part(ChartScrollBarPart.ThumbTracker));
    canvas.RaiseMouseDown(thumb.X, thumb.Y);
    canvas.RaiseMouseMove(thumb.X + 5000, thumb.Y);
    canvas.RaiseMouseUp(thumb.X + 5000, thumb.Y);
    Assert.That(chart.XAxis.ScaleView.ViewMaximum, Is.EqualTo(20), "to the end");
    canvas.RaiseMouseMove(thumb.X, thumb.Y);
    Assert.That(chart.XAxis.ScaleView.ViewMaximum, Is.EqualTo(20), "let go");

    Press(ChartScrollBarPart.ZoomReset);
    Assert.That(chart.XAxis.ScaleView.IsZoomed, Is.False);
    Assert.That(bar.IsVisible, Is.False);
    Assert.That(parts, Has.Count.EqualTo(6));

    void Press(ChartScrollBarPart part) {
      var at = Middle(bar.Part(part));
      Assert.That(chart.HitTest(at).Object, Is.SameAs(bar));
      canvas.RaiseMouseDown(at.X, at.Y);
      canvas.RaiseMouseUp(at.X, at.Y);
    }
  }

  [Test]
  public void When_a_scroll_bar_lies_outside_Then_it_is_at_the_edge_of_the_area() {
    var chart = Points(20);
    chart.YAxis.ScaleView.Zoom(5, 9);
    chart.YAxis.ScrollBar.IsPositionedInside = false;
    chart.YAxis.ScrollBar.ButtonStyle = ChartScrollBarButtons.None;
    Realize(chart);
    var bar = chart.YAxis.ScrollBar;
    Assert.Multiple(() => {
      Assert.That(bar.Bounds.X, Is.EqualTo(Context(chart).Bounds.X));
      Assert.That(bar.Bounds.Right, Is.LessThan(chart.YAxis.Layout.LabelBounds[0].X));
      Assert.That(bar.Part(ChartScrollBarPart.ZoomReset).IsEmpty);
      Assert.That(bar.Part(ChartScrollBarPart.LargeDecrement).Y, Is.GreaterThan(bar.Part(ChartScrollBarPart.LargeIncrement).Y), "low values are below");
    });
    bar.Enabled = false;
    chart.HitTest(0, 0);
    Assert.That(bar.IsVisible, Is.False);
  }

  [Test]
  public void When_the_user_draws_a_range_Then_the_axis_zooms_and_the_reset_goes_back_one_step() {
    var chart = Points(20);
    var cursor = chart.ChartAreas[0].CursorX;
    cursor.IsUserEnabled = cursor.IsUserSelectionEnabled = true;
    var positions = new List<double>();
    chart.CursorPositionChanged += (_, e) => positions.Add(e.NewPosition);
    var canvas = Realize(chart);
    Drag(4.2, 10.4);
    Assert.Multiple(() => {
      Assert.That((chart.XAxis.ScaleView.ViewMinimum, chart.XAxis.ScaleView.ViewMaximum), Is.EqualTo((4.0, 10.0)));
      Assert.That(cursor.SelectionStart, Is.NaN, "the range has become the view");
      Assert.That(cursor.Position, Is.EqualTo(10));
      Assert.That(positions, Is.EqualTo(new[] { 10.0 }));
    });

    canvas.RaisePaint();
    Drag(8, 6);
    Assert.That((chart.XAxis.ScaleView.ViewMinimum, chart.XAxis.ScaleView.ViewMaximum), Is.EqualTo((6.0, 8.0)));
    chart.XAxis.ScaleView.ZoomReset();
    Assert.That(chart.XAxis.ScaleView.ViewMinimum, Is.EqualTo(4));
    chart.XAxis.ScaleView.ZoomReset(0);
    Assert.That(chart.XAxis.ScaleView.ViewMinimum, Is.EqualTo(1));

    void Drag(double from, double to) {
      int a = (int)chart.XAxis.ValueToPixelPosition(from), b = (int)chart.XAxis.ValueToPixelPosition(to), y = Context(chart).PlotArea.Y + 5;
      canvas.RaiseMouseDown(a, y);
      canvas.RaiseMouseMove((a + b) / 2, y);
      canvas.RaiseMouseMove(b, y);
      canvas.RaiseMouseUp(b, y);
    }
  }

  [Test]
  public void When_an_axis_is_not_zoomable_Then_the_range_stays_and_is_painted_behind_the_line() {
    var chart = Points(20);
    chart.XAxis.ScaleView.Zoomable = false;
    var cursor = chart.ChartAreas[0].CursorX;
    cursor.IsUserSelectionEnabled = true;
    (double Start, double End) range = default;
    chart.SelectionRangeChanged += (_, e) => range = (e.NewSelectionStart, e.NewSelectionEnd);
    var canvas = Realize(chart);
    int a = (int)chart.XAxis.ValueToPixelPosition(3), b = (int)chart.XAxis.ValueToPixelPosition(6), y = Context(chart).PlotArea.Y + 5;
    canvas.RaiseMouseDown(a, y);
    canvas.RaiseMouseMove(b, y);
    canvas.RaiseMouseUp(b, y);
    cursor.SetCursorPosition(4.6);
    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(range, Is.EqualTo((3.0, 6.0)));
      Assert.That(chart.XAxis.ScaleView.IsZoomed, Is.False);
      Assert.That(cursor.Position, Is.EqualTo(5));
      Assert.That(g.Operations, Has.Some.StartsWith($"fill #78D3D3D3 {a},"));
      Assert.That(g.Operations, Has.Some.StartsWith($"line #FFFF0000 {(int)chart.XAxis.ValueToPixelPosition(5)},"));
    });
  }

  [Test]
  public void When_a_handler_changes_the_view_Then_the_changed_one_is_shown() {
    var chart = Points(20);
    chart.XAxis.ScaleView.Zoom(5, 9);
    chart.AxisViewChanging += static (_, e) => e.NewPosition = Math.Min(e.NewPosition, 5.5);
    var canvas = Realize(chart);
    var at = Middle(chart.XAxis.ScrollBar.Part(ChartScrollBarPart.LargeIncrement));
    canvas.RaiseMouseDown(at.X, at.Y);
    Assert.That(chart.XAxis.ScaleView.ViewMinimum, Is.EqualTo(5.5));
  }

  [Test]
  public void Given_calendar_steps_Then_a_cursor_takes_the_nearest() {
    var chart = Points(3);
    var cursor = chart.ChartAreas[0].CursorX;
    cursor.IntervalType = ChartIntervalType.Months;
    cursor.SetCursorPosition(new DateTime(2025, 2, 20).ToOADate());
    Assert.That(DateTime.FromOADate(cursor.Position), Is.EqualTo(new DateTime(2025, 3, 1)));
  }

  [Test]
  public void A_chart_that_is_not_zoomed_holds_nothing_of_all_this() {
    var chart = Points(5);
    Realize(chart);
    Assert.That((chart.XAxis.View, chart.XAxis.Bar, chart.ChartAreas[0].X), Is.EqualTo(((ChartScaleView?)null, (ChartScrollBar?)null, (ChartCursor?)null)));
  }

  private static Point Middle(Rectangle box) {
    Assert.That(box.IsEmpty, Is.False);
    return new(box.X + box.Width / 2, box.Y + box.Height / 2);
  }
}
