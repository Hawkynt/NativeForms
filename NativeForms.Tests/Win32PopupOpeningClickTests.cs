using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A menu opened on a mouse press used to close on the release of that same click: the popup held
/// the capture, the release arrived there, the canvas released the capture and losing it dismissed
/// the popup. A shown light-dismiss popup now keeps its capture across button releases.
/// </summary>
[TestFixture]
public sealed class Win32PopupOpeningClickTests {
  private const int _Width = 120;
  private const int _Height = 80;

  private Win32PopupPeer _popup = null!;
  private int _dismissed;
  private readonly List<Point> _mouseUps = [];

  [SetUp]
  public void ShowPopup() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Creates a real Win32 popup window.");

    _dismissed = 0;
    _mouseUps.Clear();
    _popup = new Win32PopupPeer(0);
    _popup.Dismissed += (_, _) => ++_dismissed;
    _popup.MouseUp += (_, e) => _mouseUps.Add(e.Location);
    _popup.ShowAt(new Point(200, 200), new Size(_Width, _Height));
  }

  [TearDown]
  public void DisposePopup() => _popup?.Dispose();

  private static nint Point(int x, int y) => (nint)((y << 16) | (x & 0xFFFF));

  private void Send(uint message, int x, int y) => NativeMethods.SendMessageW(_popup.Handle, message, 0, Point(x, y));

  [Test]
  public void Given_a_shown_menu_when_the_opening_click_is_released_outside_it_then_it_stays_open() {
    this.Send(NativeMethods.WM_LBUTTONUP, -30, -10); // over the button that opened it

    Assert.Multiple(() => {
      Assert.That(_dismissed, Is.Zero);
      Assert.That(NativeMethods.GetCapture(), Is.EqualTo(_popup.Handle), "light dismiss stays armed");
      Assert.That(_mouseUps, Is.Empty, "the release that belongs to the opener is swallowed");
    });
  }

  [Test]
  public void A_right_button_release_outside_keeps_a_context_menu_open() {
    this.Send(NativeMethods.WM_RBUTTONUP, -5, -5);

    Assert.That(_dismissed, Is.Zero);
  }

  [Test]
  public void A_release_inside_reaches_the_menu_and_keeps_it_open() {
    this.Send(NativeMethods.WM_LBUTTONUP, 10, 10);

    Assert.Multiple(() => {
      Assert.That(_mouseUps, Is.EqualTo(new[] { new Point(10, 10) }));
      Assert.That(_dismissed, Is.Zero);
      Assert.That(NativeMethods.GetCapture(), Is.EqualTo(_popup.Handle));
    });
  }

  [Test]
  public void A_press_outside_still_dismisses() {
    this.Send(NativeMethods.WM_LBUTTONDOWN, -30, -10);

    Assert.That(_dismissed, Is.EqualTo(1));
  }

  [Test]
  public void Another_window_taking_the_capture_still_dismisses() {
    NativeMethods.ReleaseCapture();

    Assert.That(_dismissed, Is.EqualTo(1));
  }

  [Test]
  public void A_passive_popup_takes_no_capture_and_is_left_to_its_owner() {
    _popup.Hide();
    _popup.LightDismiss = false;
    _popup.ShowAt(new Point(200, 200), new Size(_Width, _Height));

    this.Send(NativeMethods.WM_LBUTTONUP, 10, 10);

    Assert.Multiple(() => {
      Assert.That(NativeMethods.GetCapture(), Is.Not.EqualTo(_popup.Handle));
      Assert.That(_mouseUps, Has.Count.EqualTo(1));
    });
  }
}
