using System.Drawing;
using System.Globalization;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Data that appears in motion: once, on time, without allocating, and not where motion is unwanted.</summary>
[TestFixture]
internal sealed class ChartAnimationTests {
  private long _now;

  [SetUp]
  public void Zero() => _now = 0;

  private HeadlessCanvasPeer Realize(Chart chart, out HeadlessBackend backend, bool? motion = true) {
    backend = new HeadlessBackend { ClientAreaAnimation = motion };
    chart.Clock = () => _now;
    chart.Bounds = new(0, 0, 400, 300);
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static Chart Columns(ChartAnimationStyle style = ChartAnimationStyle.Grow) {
    var chart = new Chart { ChartType = ChartType.Column, ShowLegend = false, EnableAnimation = true, AnimationStyle = style, AnimationDuration = 400 };
    var series = chart.Series.Add("A");
    series.Points.AddY(4);
    series.Points.AddY(8);
    return chart;
  }

  private static Rectangle[] Bars(Chart chart, RecordingGraphics g) {
    var color = ChartTypeTests.Hex(chart.Series[0].EffectiveColor)[3..];
    return [.. g.Operations.Where(o => o.StartsWith("fill", StringComparison.Ordinal) && o.Contains(color)).Select(static o => {
      var n = o.Split(' ')[2].Split(',').Select(static v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
      return new Rectangle(n[0], n[1], n[2], n[3]);
    })];
  }

  private void Tick(HeadlessBackend backend, long at) {
    _now = at;
    foreach (var timer in backend.Timers.Where(static t => t.IsRunning).ToArray())
      timer.FireTick();
  }

  [Test]
  public void Columns_grow_out_of_the_zero_line_and_the_axes_stand_still() {
    var chart = Columns();
    var canvas = this.Realize(chart, out var backend);
    var first = canvas.RaisePaint();
    this.Tick(backend, 100);
    var middle = canvas.RaisePaint();
    this.Tick(backend, 400);
    var last = canvas.RaisePaint();

    var zero = chart.DefaultArea.Context.Baseline();
    Assert.Multiple(() => {
      Assert.That(Bars(chart, first).All(static b => b.Height == 0), Is.True);
      Assert.That(Bars(chart, middle).Select(static b => b.Height), Is.All.GreaterThan(0));
      Assert.That(Bars(chart, middle).Select(static b => b.Bottom), Is.All.EqualTo(zero));
      Assert.That(Bars(chart, middle)[1].Height, Is.LessThan(Bars(chart, last)[1].Height));
      Assert.That(Bars(chart, middle)[1].Width, Is.EqualTo(Bars(chart, last)[1].Width));
      Assert.That(chart.IsAnimating, Is.False);
      Assert.That(backend.Timers.Any(static t => t.IsRunning), Is.False, "nothing ticks once it is done");
      Assert.That(middle.Operations.Where(static o => o.StartsWith("text")), Is.EqualTo(last.Operations.Where(static o => o.StartsWith("text"))));
    });
  }

  [Test]
  public void Values_show_when_their_columns_are_almost_there() {
    var chart = Columns();
    chart.ShowDataLabels = true;
    var canvas = this.Realize(chart, out var backend);
    canvas.RaisePaint();
    Assert.Multiple(() => {
      foreach (var (at, alpha) in new[] { (200, 0), (320, 127), (400, 255) }) {
        this.Tick(backend, at);
        Assert.That(canvas.RaisePaint().Operations, Has.Some.Matches<string>(o => o.StartsWith($"text \"8\" #{alpha:X2}", StringComparison.Ordinal)), $"{at} ms");
      }
    });
  }

  [Test]
  public void The_last_frame_is_the_chart_without_animation() {
    foreach (var style in Enum.GetValues<ChartAnimationStyle>())
      foreach (var type in new[] { ChartType.Line, ChartType.Pie, ChartType.StackedBar, ChartType.Treemap }) {
        _now = 0;
        var still = Columns(style);
        still.ChartType = type;
        still.EnableAnimation = false;
        var moved = Columns(style);
        moved.ChartType = type;
        var canvas = this.Realize(moved, out var backend);
        var first = canvas.RaisePaint().Operations.ToArray();
        this.Tick(backend, 9999);
        var expected = this.Realize(still, out _).RaisePaint().Operations.ToArray();
        Assert.That(canvas.RaisePaint().Operations.ToArray(), Is.EqualTo(expected), $"{style} {type}");
        if (style != ChartAnimationStyle.None)
          Assert.That(first, Is.Not.EqualTo(expected), $"{style} {type}");
      }
  }

  [Test]
  public void A_round_shape_without_an_extent_is_left_out() {
    var chart = Columns();
    chart.ChartType = ChartType.Radar;
    var g = this.Realize(chart, out _).RaisePaint();
    Assert.That(g.Operations, Has.None.Matches<string>(static o => o.Contains("ellipse") && o.EndsWith(",0,0", StringComparison.Ordinal)));
  }

  [Test]
  public void It_plays_once_waits_for_data_and_again_on_request() {
    var chart = Columns();
    chart.Series[0].Points.Clear();
    var canvas = this.Realize(chart, out var backend);
    canvas.RaisePaint();
    Assert.That(chart.IsAnimating, Is.False, "there is nothing to show yet");

    chart.Series[0].Points.AddY(3);
    canvas.RaisePaint();
    Assert.That(chart.IsAnimating, Is.True);
    this.Tick(backend, 500);
    canvas.RaisePaint();
    chart.Series[0].Points.AddY(4);
    canvas.RaisePaint();
    Assert.That(chart.IsAnimating, Is.False, "a change of data is shown at once");

    chart.Animate();
    canvas.RaisePaint();
    Assert.That(chart.IsAnimating, Is.True);
    chart.EnableAnimation = false;
    Assert.That(chart.IsAnimating, Is.False);
    chart.Animate();
    canvas.RaisePaint();
    Assert.That(chart.IsAnimating, Is.False);
  }

  [Test]
  public void Nothing_moves_where_motion_is_unwanted() {
    var chart = Columns();
    this.Realize(chart, out var backend, motion: false).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(chart.IsAnimating, Is.False);
      Assert.That(backend.Timers.Any(static t => t.IsRunning), Is.False);
    });
  }

  [Test]
  public void Removing_a_chart_stops_its_timer() {
    var chart = Columns();
    this.Realize(chart, out var backend).RaisePaint();
    chart.Parent!.Controls.Remove(chart);
    Assert.That(backend.Timers.Any(static t => t.IsRunning), Is.False);
  }

  [TestCase(ChartType.Line)]
  [TestCase(ChartType.Column)]
  [TestCase(ChartType.Pie)]
  [TestCase(ChartType.Treemap)]
  [TestCase(ChartType.Pictogram)]
  public void A_frame_allocates_nothing(ChartType type) {
    foreach (var style in new[] { ChartAnimationStyle.Fade, ChartAnimationStyle.Grow, ChartAnimationStyle.Slide, ChartAnimationStyle.Bounce }) {
      _now = 0;
      var chart = Columns(style);
      chart.ChartType = type;
      chart.ShowDataLabels = true;
      var canvas = this.Realize(chart, out var backend);
      canvas.RaisePaint();
      var g = new NullGraphics();
      for (var i = 1; i < 20; ++i) {
        this.Tick(backend, i);
        canvas.RaisePaint(g);
      }

      var timer = backend.Timers.Last(static t => t.IsRunning);
      var before = GC.GetAllocatedBytesForCurrentThread();
      for (var i = 20; i < 220; ++i) {
        _now = i;
        timer.FireTick();
        canvas.RaisePaint(g);
      }

      Assert.That((GC.GetAllocatedBytesForCurrentThread() - before) / 200, Is.Zero, $"{type} {style}");
    }
  }
}
