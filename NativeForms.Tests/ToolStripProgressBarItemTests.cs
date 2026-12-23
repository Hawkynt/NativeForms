using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The progress item's marquee style, step and speed, on status and tool strips (#461).</summary>
[TestFixture]
internal sealed class ToolStripProgressBarItemTests {
  private static StatusStrip CreateStatusStrip(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, params ToolStripItem[] items) {
    var strip = new StatusStrip { Bounds = new(0, 0, 300, 24), SizingGrip = false };
    strip.Items.AddRange(items);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return strip;
  }

  [Test]
  public void PerformStep_and_Increment_advance_the_value_within_the_range() {
    var gauge = new ToolStripProgressBarItem { Step = 30 };

    gauge.PerformStep();
    gauge.Increment(25);
    var middle = gauge.Value;
    gauge.PerformStep();
    gauge.PerformStep();

    Assert.Multiple(() => {
      Assert.That(middle, Is.EqualTo(55));
      Assert.That(gauge.Value, Is.EqualTo(100));
      Assert.That(gauge.Step, Is.EqualTo(30));
    });
  }

  [Test]
  public void A_strip_without_a_marquee_runs_no_clock() {
    CreateStatusStrip(out _, out var backend, new ToolStripProgressBarItem { Value = 40 });

    Assert.That(backend.Timers, Is.Empty);
  }

  [Test]
  public void A_marquee_sweeps_its_segment_at_the_animation_speed() {
    var gauge = new ToolStripProgressBarItem { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 50 };
    CreateStatusStrip(out var canvas, out var backend, gauge);
    var timer = backend.Timers.Single();

    var before = canvas.RaisePaint();
    for (var i = 0; i < 20; ++i)
      timer.FireTick();
    var after = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(timer.IsRunning, Is.True);
      Assert.That(timer.StartedIntervals.Last(), Is.EqualTo(50));
      // The gauge is inset to (2, 3, 96, 18): a 94 px track, a 23 px segment, 2 px per step. It starts
      // just before the track, so nothing shows; 20 steps later it spans 17..40 of the track.
      Assert.That(before.Operations, Has.None.StartsWith("fill #FF0078D4"));
      Assert.That(after.Operations, Does.Contain("fill #FF0078D4 20,4,23,16"));
    });
  }

  [Test]
  public void Leaving_the_marquee_style_stops_the_clock_and_paints_the_value() {
    var gauge = new ToolStripProgressBarItem { Style = ProgressBarStyle.Marquee, Value = 50 };
    CreateStatusStrip(out var canvas, out var backend, gauge);

    gauge.Style = ProgressBarStyle.Blocks;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(backend.Timers.Single().IsRunning, Is.False);
      Assert.That(g.Operations, Does.Contain("fill #FF0078D4 3,4,47,16"), "half of the 94 px track");
    });
  }

  [Test]
  public void A_tool_strip_measures_and_paints_a_progress_item() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 28) };
    strip.Items.Add(new ToolStripProgressBarItem { Width = 80, Value = 100 });
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(strip.MeasureItemWidth(0), Is.EqualTo(80));
      Assert.That(g.Operations, Does.Contain("fill #FF0078D4 3,5,74,18"), "inset 2 by 4, full");
    });
  }
}
