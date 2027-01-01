using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>Behavioral tests for the <see cref="Popup"/> component (#1196).</summary>
[TestFixture]
internal sealed class PopupComponentTests {
  private Form _form = null!;
  private TextBox _target = null!;
  private HeadlessBackend _backend = null!;

  [SetUp]
  public void ShowForm() {
    _target = new() { Bounds = new(100, 100, 120, 24) };
    _form = new() { ClientSize = new(500, 400) };
    _form.Controls.Add(_target);
    _backend = new() {
      Screens = [new ScreenInfo(new(0, 0, 800, 600), new(0, 0, 800, 600), true, "DISPLAY1")],
    };
    Application.Run(_form, _backend);
    ((HeadlessPeer)_target.Peer!).ScreenOrigin = new(100, 100);
  }

  [TearDown]
  public void CloseForm() => _form.Close();

  private HeadlessPopupPeer PopupPeer(int index = 0) => _backend.Created.OfType<HeadlessPopupPeer>().ElementAt(index);

  [Test]
  public void Given_APopupBelowATextBoxWithRoom_When_IsOpenBecomesTrue_Then_OpensOnHostedPeerAtTargetBottomPlusOffsetsAndRaisesOpened() {
    var button = new Button { Bounds = new(8, 8, 70, 24), Text = "Apply" };
    var content = new Panel { Size = new(160, 80) };
    content.Controls.Add(button);

    using var popup = new Popup {
      Child = content,
      PlacementTarget = _target,
      Placement = PopupPlacement.Bottom,
      HorizontalOffset = 6,
      VerticalOffset = 4,
    };

    var opened = 0;
    popup.Opened += (_, _) => ++opened;

    popup.IsOpen = true;

    var peer = this.PopupPeer();
    using (Assert.EnterMultipleScope()) {
      Assert.That(popup.IsOpen, Is.True);
      Assert.That(opened, Is.EqualTo(1));
      Assert.That(peer.HostsControls, Is.True);
      Assert.That(peer.OwnerWindow, Is.SameAs(_form.WindowPeer));
      Assert.That(peer.IsShown, Is.True);
      Assert.That(peer.ShowCalls.Single(), Is.EqualTo((new Point(106, 128), new Size(160, 80))));
      Assert.That(peer.Children, Is.EqualTo(new[] { content.Peer }));
      Assert.That(((HeadlessPeer)content.Peer!).Visible, Is.True);
      Assert.That(((HeadlessPeer)button.Peer!).Visible, Is.True);
    }
  }

  [Test]
  public void Given_APopupBelowATextBoxAtBottomEdge_When_ItOpens_Then_TurnsAboveTarget() {
    ((HeadlessPeer)_target.Peer!).ScreenOrigin = new(100, 560);
    var content = new Panel { Size = new(150, 100) };

    using var popup = new Popup {
      Child = content,
      PlacementTarget = _target,
      Placement = PopupPlacement.Bottom,
    };

    popup.Show();

    var show = this.PopupPeer().ShowCalls.Single();
    Assert.That(show.Location, Is.EqualTo(new Point(100, 460)));
    Assert.That(show.Size, Is.EqualTo(new Size(150, 100)));
  }

  [Test]
  public void Given_APopupAtTopLeftOrRightEdge_When_ItOpens_Then_TurnsToOppositeSideAndClampsPerpendicularAxis() {
    // Top edge: Top flips to Bottom, and X clamps into working area.
    ((HeadlessPeer)_target.Peer!).ScreenOrigin = new(700, 20);
    using (var topPopup = new Popup {
      Child = new Panel { Size = new(150, 80) },
      PlacementTarget = _target,
      Placement = PopupPlacement.Top,
    }) {
      topPopup.Show();
      Assert.That(this.PopupPeer(0).ShowCalls.Single().Location, Is.EqualTo(new Point(650, 44)));
    }

    // Right edge: Right flips to Left.
    ((HeadlessPeer)_target.Peer!).ScreenOrigin = new(670, 200);
    using (var rightPopup = new Popup {
      Child = new Panel { Size = new(100, 60) },
      PlacementTarget = _target,
      Placement = PopupPlacement.Right,
    }) {
      rightPopup.Show();
      Assert.That(this.PopupPeer(1).ShowCalls.Single().Location, Is.EqualTo(new Point(570, 200)));
    }

    // Left edge: Left flips to Right.
    ((HeadlessPeer)_target.Peer!).ScreenOrigin = new(20, 200);
    using (var leftPopup = new Popup {
      Child = new Panel { Size = new(100, 60) },
      PlacementTarget = _target,
      Placement = PopupPlacement.Left,
    }) {
      leftPopup.Show();
      Assert.That(this.PopupPeer(2).ShowCalls.Single().Location, Is.EqualTo(new Point(140, 200)));
    }
  }

  [Test]
  public void Given_APopupWithCenterRelativeAndAbsolutePlacement_When_ItOpens_Then_PositionsAccordingly() {
    using (var centered = new Popup {
      Child = new Panel { Size = new(80, 40) },
      PlacementTarget = _target,
      Placement = PopupPlacement.Center,
    }) {
      centered.Show();
      // Target is (100, 100, 120, 24) => center (160, 112) => top-left (120, 92).
      Assert.That(this.PopupPeer(0).ShowCalls.Single().Location, Is.EqualTo(new Point(120, 92)));
    }

    using (var relative = new Popup {
      Child = new Panel { Size = new(80, 40) },
      PlacementTarget = _target,
      Placement = PopupPlacement.Relative,
      HorizontalOffset = 5,
      VerticalOffset = -3,
    }) {
      relative.Show();
      Assert.That(this.PopupPeer(1).ShowCalls.Single().Location, Is.EqualTo(new Point(105, 97)));
    }

    using (var absolute = new Popup {
      Child = new Panel { Size = new(80, 40) },
      Placement = PopupPlacement.Absolute,
      HorizontalOffset = 300,
      VerticalOffset = 220,
    }) {
      absolute.Show();
      Assert.That(this.PopupPeer(2).ShowCalls.Single().Location, Is.EqualTo(new Point(300, 220)));
    }
  }

  [TestCase(PopupPlacement.Mouse)]
  [TestCase(PopupPlacement.MousePoint)]
  public void Given_APopupWithMousePlacement_When_ItOpens_Then_OpensAtCursorPositionClampedToWorkingArea(PopupPlacement mode) {
    _backend.CursorPosition = new(740, 570);
    using var popup = new Popup {
      Child = new Panel { Size = new(120, 60) },
      Placement = mode,
      HorizontalOffset = 10,
      VerticalOffset = 5,
    };

    popup.Show();

    var location = this.PopupPeer().ShowCalls.Single().Location;
    using (Assert.EnterMultipleScope()) {
      Assert.That(location.X + 120, Is.LessThanOrEqualTo(800));
      Assert.That(location.Y + 60, Is.LessThanOrEqualTo(600));
      Assert.That(location.X, Is.GreaterThanOrEqualTo(0));
      Assert.That(location.Y, Is.GreaterThanOrEqualTo(0));
    }
  }

  [Test]
  public void Given_APopupWithMousePointInsideScreen_When_ItOpens_Then_PlacesExactlyAtCursorPlusOffsets() {
    _backend.CursorPosition = new(240, 180);
    using var popup = new Popup {
      Child = new Panel { Size = new(100, 50) },
      Placement = PopupPlacement.MousePoint,
      HorizontalOffset = 12,
      VerticalOffset = -8,
    };

    popup.Show();

    Assert.That(this.PopupPeer().ShowCalls.Single().Location, Is.EqualTo(new Point(252, 172)));
  }

  [Test]
  public void Given_AnOpenPopupWithStaysOpenFalse_When_OutsideClickOrEscapeOccurs_Then_ClosesWhileInsideInteractionKeepsItOpen() {
    var button = new Button { Bounds = new(10, 10, 80, 24), Text = "OK" };
    var clicked = 0;
    button.Click += (_, _) => ++clicked;
    var input = new TextBox { Bounds = new(10, 40, 100, 24) };
    var panel = new Panel { Size = new(130, 80) };
    panel.Controls.Add(button);
    panel.Controls.Add(input);

    using var popup = new Popup {
      Child = panel,
      PlacementTarget = _target,
      StaysOpen = false,
    };
    var closed = 0;
    popup.Closed += (_, _) => ++closed;

    popup.Show();
    var peer = this.PopupPeer();
    Assert.That(peer.LightDismiss, Is.True);

    // Clicking inside the hosted button does NOT close the popup.
    button.PerformClick();
    using (Assert.EnterMultipleScope()) {
      Assert.That(clicked, Is.EqualTo(1));
      Assert.That(popup.IsOpen, Is.True);
      Assert.That(closed, Is.EqualTo(0));
    }

    // Outside press light-dismisses the popup.
    peer.FireOutsidePress(new(0, 0));
    using (Assert.EnterMultipleScope()) {
      Assert.That(popup.IsOpen, Is.False);
      Assert.That(closed, Is.EqualTo(1));
    }

    // Reopen and press Escape while a hosted control has focus.
    popup.Show();
    input.Focus();
    SendKeys.DeliverToFocus(SendKeys.Parse("{ESC}"));
    using (Assert.EnterMultipleScope()) {
      Assert.That(popup.IsOpen, Is.False);
      Assert.That(closed, Is.EqualTo(2));
    }
  }

  [Test]
  public void Given_AnOpenPopupWithStaysOpenTrue_When_OutsideClickHappens_Then_LightDismissIsFalseAndStaysOpenUntilClosed() {
    var input = new TextBox { Size = new(120, 24) };
    using var popup = new Popup {
      Child = input,
      PlacementTarget = _target,
    };
    var closed = 0;
    popup.Closed += (_, _) => ++closed;

    Assert.That(popup.StaysOpen, Is.True);
    popup.Show();

    var peer = this.PopupPeer();
    Assert.That(peer.LightDismiss, Is.False);

    // Escape does not close when StaysOpen is true.
    input.Focus();
    SendKeys.DeliverToFocus(SendKeys.Parse("{ESC}"));
    Assert.That(popup.IsOpen, Is.True);
    Assert.That(closed, Is.EqualTo(0));

    popup.Close();
    using (Assert.EnterMultipleScope()) {
      Assert.That(popup.IsOpen, Is.False);
      Assert.That(peer.IsShown, Is.False);
      Assert.That(closed, Is.EqualTo(1));
    }
  }

  [Test]
  public void Given_IsOpenSetTrueBeforeTargetRealization_When_FormIsShown_Then_PopupOpensDeferredAndRaisesOpened() {
    var backend = new HeadlessBackend {
      Screens = [new ScreenInfo(new(0, 0, 800, 600), new(0, 0, 800, 600), true, "DISPLAY1")],
    };
    var form = new Form { ClientSize = new(400, 300) };
    var box = new TextBox { Bounds = new(20, 30, 120, 24) };
    form.Controls.Add(box);
    var label = new Label { Text = "Hint", Size = new(100, 24) };

    using var popup = new Popup {
      Child = label,
      PlacementTarget = box,
      Placement = PopupPlacement.Bottom,
      IsOpen = true,
    };
    var opened = 0;
    popup.Opened += (_, _) => ++opened;

    Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty);

    try {
      Application.Run(form, backend);
      var peer = backend.Created.OfType<HeadlessPopupPeer>().Single();
      using (Assert.EnterMultipleScope()) {
        Assert.That(popup.IsOpen, Is.True);
        Assert.That(opened, Is.EqualTo(1));
        Assert.That(peer.IsShown, Is.True);
        Assert.That(peer.OwnerWindow, Is.SameAs(form.WindowPeer));
      }
    } finally {
      form.Close();
    }
  }

  [Test]
  public void Given_APopupOpenedAndClosed_When_Reopened_Then_ChildReRealizesWithManagedStatePreserved() {
    var box = new TextBox { Size = new(120, 24), Text = "initial" };
    using var popup = new Popup {
      Child = box,
      PlacementTarget = _target,
    };

    popup.Show();
    box.Text = "edited";
    popup.Close();

    Assert.That(box.IsHandleCreated, Is.False);
    Assert.That(box.Text, Is.EqualTo("edited"));

    popup.Show();
    using (Assert.EnterMultipleScope()) {
      Assert.That(popup.IsOpen, Is.True);
      Assert.That(box.IsHandleCreated, Is.True);
      Assert.That(box.Text, Is.EqualTo("edited"));
      Assert.That(((HeadlessPeer)box.Peer!).Visible, Is.True);
    }
  }

  [Test]
  public void Given_APopupHostingControls_When_TabIsPressed_Then_FocusMovesWithinPopupWithoutChangingFormActiveControl() {
    var first = new TextBox { Bounds = new(4, 4, 100, 24) };
    var second = new TextBox { Bounds = new(4, 34, 100, 24) };
    var panel = new Panel { Size = new(120, 70) };
    panel.Controls.Add(first);
    panel.Controls.Add(second);

    _target.Focus();
    using var popup = new Popup {
      Child = panel,
      PlacementTarget = _target,
    };

    popup.Show();
    first.Focus();
    SendKeys.DeliverToFocus(SendKeys.Parse("{TAB}"));

    using (Assert.EnterMultipleScope()) {
      Assert.That(first.Focused, Is.False);
      Assert.That(second.Focused, Is.True);
      Assert.That(_form.ActiveControl, Is.SameAs(_target));
    }
  }

  [Test]
  public void Given_APopupInIContainer_When_ContainerDisposes_Then_PopupClosesAndDisposes() {
    var container = new Container();
    var popup = new Popup(container) {
      Child = new Panel { Size = new(80, 40) },
      PlacementTarget = _target,
    };
    popup.Show();
    var peer = this.PopupPeer();

    container.Dispose();

    using (Assert.EnterMultipleScope()) {
      Assert.That(popup.IsOpen, Is.False);
      Assert.That(peer.IsShown, Is.False);
    }
  }

  [Test]
  public void Given_IsOpenSetBeforePlacementTargetAndChild_When_FormIsShown_Then_DeferredOpenAppliesAllProperties() {
    var backend = new HeadlessBackend {
      Screens = [new ScreenInfo(new(0, 0, 800, 600), new(0, 0, 800, 600), true, "DISPLAY1")],
    };
    var form = new Form { ClientSize = new(400, 300) };
    var box = new TextBox { Bounds = new(20, 30, 120, 24) };
    form.Controls.Add(box);

    // Matches designer's alphabetical property order: IsOpen set before PlacementTarget and StaysOpen.
    using var popup = new Popup {
      Child = new Label { Text = "Tip", Size = new(90, 24) },
      HorizontalOffset = 5,
      IsOpen = true,
      Placement = PopupPlacement.Bottom,
      PlacementTarget = box,
      StaysOpen = false,
      VerticalOffset = 3,
    };

    try {
      Application.Run(form, backend);
      var peer = backend.Created.OfType<HeadlessPopupPeer>().Single();
      using (Assert.EnterMultipleScope()) {
        Assert.That(popup.IsOpen, Is.True);
        Assert.That(peer.IsShown, Is.True);
        Assert.That(peer.LightDismiss, Is.True);
        Assert.That(peer.ShowCalls.Single().Location, Is.EqualTo(new Point(5, 27)));
      }
    } finally {
      form.Close();
    }
  }

  [Test]
  public void Given_AnOpenPopup_When_PlacementTargetDisposes_Then_PopupCloses() {
    var localTarget = new TextBox { Bounds = new(10, 10, 80, 24) };
    _form.Controls.Add(localTarget);
    using var popup = new Popup {
      Child = new Panel { Size = new(80, 40) },
      PlacementTarget = localTarget,
    };
    var closed = 0;
    popup.Closed += (_, _) => ++closed;

    popup.Show();
    var peer = this.PopupPeer();
    localTarget.Dispose();

    using (Assert.EnterMultipleScope()) {
      Assert.That(popup.IsOpen, Is.False);
      Assert.That(peer.IsShown, Is.False);
      Assert.That(closed, Is.EqualTo(1));
    }
  }
}
