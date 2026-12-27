using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.Invalidated"/> and <see cref="Control.OnInvalidated"/>: raised after every
/// <see cref="Control.Invalidate()"/>, with the part to repaint, on owner-drawn and native controls alike.
/// </summary>
[TestFixture]
internal sealed class ControlInvalidatedTests {
  private sealed class Counting : Panel {
    public int Calls;

    protected override void OnInvalidated(InvalidateEventArgs e) {
      ++this.Calls;
      base.OnInvalidated(e);
    }
  }

  [Test]
  public void Given_an_owner_drawn_control_When_part_of_it_is_invalidated_Then_Invalidated_names_that_part() {
    var box = new CheckBox { Bounds = new(0, 0, 100, 20) };
    var rects = new List<Rectangle>();
    box.Invalidated += (_, e) => rects.Add(e.InvalidRect);

    box.Invalidate(new Rectangle(2, 3, 4, 5));
    box.Invalidate();

    Assert.That(rects, Is.EqualTo(new[] { new Rectangle(2, 3, 4, 5), new Rectangle(0, 0, 100, 20) }));
  }

  [Test]
  public void Given_a_native_control_When_invalidated_Then_Invalidated_is_raised_with_the_client_rectangle() {
    var button = new Button { Bounds = new(0, 0, 80, 24) };
    Rectangle? rect = null;
    button.Invalidated += (_, e) => rect = e.InvalidRect;

    button.Refresh();

    Assert.That(rect, Is.EqualTo(new Rectangle(0, 0, 80, 24)));
  }

  [Test]
  public void Given_an_OnInvalidated_override_When_invalidated_Then_it_runs_without_a_subscriber() {
    var panel = new Counting();

    panel.Invalidate();
    panel.Invalidate(new Rectangle(0, 0, 1, 1));

    Assert.That(panel.Calls, Is.EqualTo(2));
  }

  [Test]
  public void Given_a_handler_that_invalidates_another_control_Then_each_sees_its_own_rectangle() {
    var outer = new CheckBox { Bounds = new(0, 0, 50, 20) };
    var inner = new CheckBox { Bounds = new(0, 0, 10, 10) };
    Rectangle seenAfter = default;
    outer.Invalidated += (_, e) => {
      inner.Invalidate(new Rectangle(1, 1, 1, 1));
      seenAfter = e.InvalidRect;
    };

    outer.Invalidate(new Rectangle(5, 5, 5, 5));

    Assert.That(seenAfter, Is.EqualTo(new Rectangle(5, 5, 5, 5)));
  }

  [Test]
  public void Given_a_realized_owner_drawn_control_When_a_subscriber_listens_Then_an_invalidation_allocates_nothing() {
    var backend = new HeadlessBackend();
    var box = new CheckBox { Bounds = new(0, 0, 100, 20) };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    var total = 0;
    box.Invalidated += (_, e) => total += e.InvalidRect.Width;
    box.Invalidate(new Rectangle(0, 0, 1, 1));
    // The recording canvas keeps every region; grow its list up front so only the control's own work is measured.
    backend.Created.OfType<HeadlessCanvasPeer>().Single().InvalidatedRegions.Capacity = 1024;

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 100; ++i)
      box.Invalidate(new Rectangle(0, 0, 2, 2));
    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(allocated, Is.Zero, $"{allocated} bytes; total {total}");
  }
}
