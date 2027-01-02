using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #138: overlapping child windows — an auto-hide fly-out over the docked panes, a stock group frame
/// under its radios — must not paint over the sibling above them, or the one the user sees on top is
/// not the one the clicks go to.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32SiblingClippingTests {
  private Win32PopupPeer _surface = null!;
  private Win32Backend _backend = null!;

  [SetUp]
  public void Show() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Creates real Win32 child windows.");

    _backend = new Win32Backend();
    _surface = new Win32PopupPeer(0) { LightDismiss = false };
    _surface.ShowAt(new Point(100, 100), new Size(200, 100));
  }

  [TearDown]
  public void Close() => _surface?.Dispose();

  private static uint StyleOf(nint handle) => (uint)NativeMethods.GetWindowLongPtrW(handle, NativeMethods.GWL_STYLE);

  private static IEnumerable<TestCaseData> Peers() {
    yield return new TestCaseData(new Func<Win32Backend, object?>(b => b.CreateLabel())).SetName("a native label");
    yield return new TestCaseData(new Func<Win32Backend, object?>(b => b.CreateTextBox())).SetName("a native editor");
    yield return new TestCaseData(new Func<Win32Backend, object?>(b => b.CreateCheckBox())).SetName("a native check box");
    yield return new TestCaseData(new Func<Win32Backend, object?>(b => b.CreateCanvas())).SetName("a painted surface");
  }

  [TestCaseSource(nameof(Peers))]
  public void Every_hosted_child_window_clips_its_siblings(Func<Win32Backend, object?> create) {
    var peer = (Win32ChildPeer)create(_backend)!;
    _surface.AddChild(peer);

    Assert.That(StyleOf(peer.Handle) & NativeMethods.WS_CLIPSIBLINGS, Is.Not.Zero);
  }

  [Test]
  public void A_child_rebuilt_for_a_style_change_keeps_clipping_its_siblings() {
    var label = (LabelPeer)_backend.CreateLabel();
    _surface.AddChild(label);

    label.SetBorderStyle(BorderStyle.FixedSingle); // a creation-time style bit: the window is rebuilt

    Assert.That(StyleOf(label.Handle) & NativeMethods.WS_CLIPSIBLINGS, Is.Not.Zero);
  }

  [Test]
  public void The_stock_frame_of_a_promoted_group_box_does_not_paint_over_the_children_above_it() {
    var group = (GroupBoxPeer)_backend.CreateGroupBox()!;
    _surface.AddChild(group);

    Assert.That(StyleOf(group.FrameHandle) & NativeMethods.WS_CLIPSIBLINGS, Is.Not.Zero);
  }
}
