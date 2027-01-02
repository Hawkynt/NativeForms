using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #117: assigning <see cref="ScrollBar.SmallChange"/> its current value must not push the range to a
/// promoted bar — every push redraws the native widget, so an app that mirrors its scroll state each
/// frame made the bar flicker.
/// </summary>
[TestFixture]
internal sealed class ScrollBarSmallChangeTests {
  private static (VScrollBar Bar, HeadlessScrollBarPeer Peer) Realized(int smallChange) {
    var backend = new HeadlessBackend { OfferNativeScrollBar = true };
    var bar = new VScrollBar { Bounds = new(0, 0, 16, 200), Maximum = 1000, LargeChange = 100, SmallChange = smallChange };
    var form = new Form();
    form.Controls.Add(bar);
    Application.Run(form, backend);
    return (bar, backend.LastScrollBar!);
  }

  [Test]
  public void Given_an_unchanged_value_when_assigned_then_the_range_is_not_pushed() {
    var (bar, peer) = Realized(72);
    var before = peer.RangePushes;

    bar.SmallChange = 72;

    Assert.That(peer.RangePushes, Is.EqualTo(before));
  }

  [TestCase(0)]
  [TestCase(-5)]
  [TestCase(1)]
  public void Given_the_minimum_when_a_value_normalizing_to_it_is_assigned_then_nothing_is_pushed(int value) {
    var (bar, peer) = Realized(1);
    var before = peer.RangePushes;

    bar.SmallChange = value;

    Assert.Multiple(() => {
      Assert.That(bar.SmallChange, Is.EqualTo(1));
      Assert.That(peer.RangePushes, Is.EqualTo(before));
    });
  }

  [Test]
  public void Given_a_new_value_when_assigned_then_the_range_is_pushed_once_with_it() {
    var (bar, peer) = Realized(72);
    var before = peer.RangePushes;

    bar.SmallChange = 73;

    Assert.Multiple(() => {
      Assert.That(peer.RangePushes, Is.EqualTo(before + 1));
      Assert.That(peer.SmallChange, Is.EqualTo(73));
    });
  }
}
