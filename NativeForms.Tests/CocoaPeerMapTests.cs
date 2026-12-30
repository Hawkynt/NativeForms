using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The one map from a view to its Cocoa peer (#1087), which every event of a macOS control goes through: an address
/// answers for the control that lives there now, and for nobody once that one is gone.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class CocoaPeerMapTests {
  // Odd and tiny, so no object of a running AppKit can have them.
  private const nint View = 0x11, Other = 0x13;

  private sealed class Peer : ICocoaFocusTarget {
    public int Got, Lost;

    public void RaiseGotFocus() => ++this.Got;

    public void RaiseLostFocus() => ++this.Lost;
  }

  [Test]
  public void Given_two_views_When_one_is_forgotten_Then_the_other_still_answers() {
    Peer first = new(), second = new();
    CocoaFocus.Watch(View, first);
    CocoaFocus.Watch(Other, second);

    CocoaFocus.Forget(View, first);
    var (gone, stays) = (CocoaFocus.PeerOf(View), CocoaFocus.PeerOf(Other));
    CocoaFocus.Forget(Other, second);

    Assert.Multiple(() => {
      Assert.That(gone, Is.Null);
      Assert.That(stays, Is.SameAs(second));
      Assert.That(CocoaFocus.PeerOf(Other), Is.Null);
    });
  }

  [Test]
  public void Given_a_disposed_control_When_its_address_is_reused_Then_only_the_new_one_answers() {
    Peer old = new(), next = new();
    CocoaFocus.Watch(View, old);
    CocoaFocus.Forget(View, old);
    CocoaFocus.Watch(View, next);

    var peer = CocoaFocus.PeerOf(View);
    CocoaFocus.Forget(View, next);

    Assert.That(peer, Is.SameAs(next));
  }

  [Test]
  public void Given_a_reused_address_When_the_old_control_is_let_go_late_Then_the_new_one_stays() {
    Peer old = new(), next = new();
    CocoaFocus.Watch(View, old);
    CocoaFocus.Watch(View, next);

    CocoaFocus.Forget(View, old);
    var peer = CocoaFocus.PeerOf(View);
    CocoaFocus.Forget(View, next);

    Assert.That(peer, Is.SameAs(next));
  }

  [Test]
  public void Given_a_reused_address_When_the_old_control_is_let_go_late_Then_the_new_one_keeps_its_cursor() {
    Peer old = new(), next = new();
    CocoaCursor.Set(View, Other, old);
    CocoaCursor.Set(View, Other, next);

    CocoaCursor.Forget(View, old);
    var (owner, cursor) = (CocoaCursor.OwnerOf(View), CocoaCursor.For(View));
    CocoaCursor.Set(View, 0, next);

    Assert.Multiple(() => {
      Assert.That(owner, Is.SameAs(next));
      Assert.That(cursor, Is.EqualTo(Other));
      Assert.That(CocoaCursor.For(View), Is.EqualTo((nint)0));
    });
  }

  [Test]
  public void No_view_has_no_peer() {
    CocoaFocus.Watch(0, new Peer());

    Assert.That(CocoaFocus.PeerOf(0), Is.Null);
  }
}
