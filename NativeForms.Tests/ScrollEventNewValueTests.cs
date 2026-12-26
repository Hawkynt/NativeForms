using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A <see cref="ScrollBar.Scroll"/> handler can redirect the gesture by setting <see cref="ScrollEventArgs.NewValue"/>,
/// as in Windows Forms: the bar takes the value the handler left, clamped to its range, on the owner-drawn and the
/// native path alike.
/// </summary>
[TestFixture]
internal sealed class ScrollEventNewValueTests {
  private static VScrollBar Bar() => new() { Bounds = new(0, 0, 16, 132), Maximum = 99, SmallChange = 5, LargeChange = 20 };

  private static HeadlessBackend Realize(ScrollBar bar, HeadlessBackend backend) {
    var form = new Form();
    form.Controls.Add(bar);
    Application.Run(form, backend);
    return backend;
  }

  [TearDown]
  public void Restore() => Application.PreferNativeWidgets = true;

  [Test]
  public void Given_a_handler_that_snaps_the_value_When_the_user_steps_Then_the_bar_takes_the_snapped_value() {
    var bar = Bar();
    var canvas = Realize(bar, new HeadlessBackend()).Created.OfType<HeadlessCanvasPeer>().Single();
    var changes = 0;
    bar.Scroll += (_, e) => e.NewValue = 10;
    bar.ValueChanged += (_, _) => ++changes;

    canvas.RaiseMouseDown(8, 128); // increase arrow: 0 -> 5
    canvas.RaiseMouseUp(8, 128);

    Assert.Multiple(() => {
      Assert.That(bar.Value, Is.EqualTo(10));
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_handler_that_keeps_the_old_value_When_the_user_steps_Then_the_bar_stays() {
    var bar = Bar();
    bar.Value = 30;
    var canvas = Realize(bar, new HeadlessBackend()).Created.OfType<HeadlessCanvasPeer>().Single();
    var changes = 0;
    bar.Scroll += (_, e) => e.NewValue = e.OldValue;
    bar.ValueChanged += (_, _) => ++changes;

    canvas.RaiseMouseDown(8, 128);
    canvas.RaiseMouseUp(8, 128);

    Assert.Multiple(() => {
      Assert.That(bar.Value, Is.EqualTo(30));
      Assert.That(changes, Is.Zero);
    });
  }

  [Test]
  public void Given_a_handler_past_the_range_When_the_user_steps_Then_the_value_is_clamped() {
    var bar = Bar();
    var canvas = Realize(bar, new HeadlessBackend()).Created.OfType<HeadlessCanvasPeer>().Single();
    bar.Scroll += (_, e) => e.NewValue = 1000;

    canvas.RaiseMouseDown(8, 128);
    canvas.RaiseMouseUp(8, 128);

    Assert.That(bar.Value, Is.EqualTo(bar.Maximum - bar.LargeChange + 1));
  }

  [Test]
  public void Given_a_native_bar_and_a_snapping_handler_When_the_user_scrolls_Then_the_widget_takes_the_snapped_value() {
    var bar = new HScrollBar { Bounds = new(0, 0, 200, 16), Maximum = 100, LargeChange = 10 };
    var backend = Realize(bar, new HeadlessBackend { OfferNativeScrollBar = true });
    bar.Scroll += (_, e) => e.NewValue = e.NewValue / 10 * 10;

    backend.LastScrollBar!.RaiseUserScroll(37, ScrollEventType.ThumbTrack);

    Assert.Multiple(() => {
      Assert.That(bar.Value, Is.EqualTo(30));
      Assert.That(backend.LastScrollBar!.GetValue(), Is.EqualTo(30));
    });
  }

  [Test]
  public void Given_a_handler_on_the_end_of_a_drag_When_it_moves_the_value_Then_the_bar_takes_it() {
    var bar = new HScrollBar { Bounds = new(0, 0, 200, 16), Maximum = 100, LargeChange = 10 };
    var backend = Realize(bar, new HeadlessBackend { OfferNativeScrollBar = true });
    bar.Scroll += (_, e) => {
      if (e.Type == ScrollEventType.EndScroll)
        e.NewValue = 50;
    };

    backend.LastScrollBar!.RaiseEndScroll();

    Assert.That(bar.Value, Is.EqualTo(50));
  }
}
