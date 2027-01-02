using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.CreatePopup"/> hands application code a floating surface owned by the
/// control's top-level window — the same kind the toolkit's own drop-downs use — so a completion list
/// or a fly-out panel follows its form instead of floating unowned.
/// </summary>
[TestFixture]
internal sealed class ControlCreatePopupTests {
  [Test]
  public void Given_a_control_on_a_shown_form_then_the_popup_is_owned_by_that_forms_window() {
    var box = new TextBox();
    var form = new Form();
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);

    using var popup = box.CreatePopup();

    Assert.Multiple(() => {
      Assert.That(popup, Is.InstanceOf<HeadlessPopupPeer>());
      Assert.That(((HeadlessPopupPeer)popup).OwnerWindow, Is.SameAs(form.WindowPeer));
      Assert.That(popup.LightDismiss, Is.True, "light dismiss is on, like every toolkit drop-down");
    });
  }

  [Test]
  public void A_form_creates_popups_owned_by_its_own_window() {
    var form = new Form();
    Application.Run(form, new HeadlessBackend());

    using var popup = form.CreatePopup();

    Assert.That(((HeadlessPopupPeer)popup).OwnerWindow, Is.SameAs(form.WindowPeer));
  }

  [Test]
  public void A_child_whose_own_peer_is_not_realized_yet_still_gets_an_owned_popup() {
    var hidden = new Panel { Visible = false };
    var form = new Form();
    form.Controls.Add(hidden);
    Application.Run(form, new HeadlessBackend());

    using var popup = hidden.CreatePopup();

    Assert.That(((HeadlessPopupPeer)popup).OwnerWindow, Is.SameAs(form.WindowPeer));
  }

  [Test]
  public void A_control_that_is_on_no_form_throws()
      => Assert.Throws<InvalidOperationException>(() => new Button().CreatePopup());

  [Test]
  public void A_control_on_a_form_that_was_never_shown_throws() {
    var button = new Button();
    new Form().Controls.Add(button);

    Assert.Throws<InvalidOperationException>(() => button.CreatePopup());
  }
}
