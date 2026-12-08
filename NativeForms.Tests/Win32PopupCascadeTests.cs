using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #136: a cascading menu is a stack of light-dismiss popups where the deepest one holds the mouse
/// capture. Showing a child takes the capture from its parent; that handoff must not hide the parent,
/// and closing the child must give the capture back.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32PopupCascadeTests {
  private Win32PopupPeer _parent = null!;
  private Win32PopupPeer _child = null!;
  private int _parentDismissals;

  [SetUp]
  public void Open() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts real Win32 popups and the real mouse capture.");

    _parentDismissals = 0;
    _parent = new Win32PopupPeer(0);
    _parent.Dismissed += (_, _) => ++_parentDismissals;
    _child = new Win32PopupPeer(0);
    _parent.ShowAt(new Point(100, 100), new Size(120, 80));
  }

  [TearDown]
  public void Close() {
    _child?.Dispose();
    _parent?.Dispose();
  }

  [Test]
  public void Given_an_expected_handoff_when_a_child_opens_then_the_parent_stays_open_and_the_child_holds_the_capture() {
    _parent.ExpectGrabHandoff();

    _child.ShowAt(new Point(220, 100), new Size(120, 80));

    Assert.Multiple(() => {
      Assert.That(NativeMethods.IsWindowVisible(_parent.Handle), Is.True, "the parent level stays on screen");
      Assert.That(_parentDismissals, Is.Zero);
      Assert.That(NativeMethods.GetCapture(), Is.EqualTo(_child.Handle));
    });
  }

  [Test]
  public void Given_a_closed_child_when_the_parent_regrabs_then_it_holds_the_capture_again() {
    _parent.ExpectGrabHandoff();
    _child.ShowAt(new Point(220, 100), new Size(120, 80));
    _child.Hide();

    _parent.Regrab();

    Assert.Multiple(() => {
      Assert.That(NativeMethods.GetCapture(), Is.EqualTo(_parent.Handle));
      Assert.That(NativeMethods.IsWindowVisible(_parent.Handle), Is.True);
      Assert.That(_parentDismissals, Is.Zero);
    });
  }

  [Test]
  public void Given_no_expected_handoff_when_another_window_takes_the_capture_then_the_popup_dismisses() {
    _child.ShowAt(new Point(220, 100), new Size(120, 80));

    Assert.Multiple(() => {
      Assert.That(_parentDismissals, Is.EqualTo(1));
      Assert.That(NativeMethods.IsWindowVisible(_parent.Handle), Is.False);
    });
  }

  [Test]
  public void The_handoff_expectation_is_spent_by_one_handoff() {
    _parent.ExpectGrabHandoff();
    _child.ShowAt(new Point(220, 100), new Size(120, 80));
    _child.Hide();
    _parent.Regrab();

    using var other = new Win32PopupPeer(0);
    other.ShowAt(new Point(400, 100), new Size(50, 50));

    Assert.That(_parentDismissals, Is.EqualTo(1), "a second, unannounced capture loss is a real dismissal");
  }

  [Test]
  public void A_hidden_popup_does_not_regrab() {
    _parent.Hide();

    _parent.Regrab();

    Assert.That(NativeMethods.GetCapture(), Is.Not.EqualTo(_parent.Handle));
  }

  [Test]
  public void A_passive_popup_does_not_regrab() {
    using var tip = new Win32PopupPeer(0) { LightDismiss = false };
    tip.ShowAt(new Point(400, 100), new Size(50, 50));

    tip.Regrab();

    Assert.That(NativeMethods.GetCapture(), Is.Not.EqualTo(tip.Handle));
  }
}
