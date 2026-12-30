using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The message box members WinForms code calls beyond the plain overloads (#769): the alias icons, the
/// Cancel / Try Again / Continue set and the overloads with a Help button.
/// </summary>
[TestFixture]
internal sealed class MessageBoxWinFormsTests {
  [TearDown]
  public void Reset() => MessageBox.ConfiguredForTest = null;

  [Test]
  public void The_alias_icons_carry_the_windows_forms_values() => Assert.Multiple(() => {
    Assert.That(MessageBoxIcon.Hand, Is.EqualTo(MessageBoxIcon.Error));
    Assert.That(MessageBoxIcon.Stop, Is.EqualTo(MessageBoxIcon.Error));
    Assert.That(MessageBoxIcon.Exclamation, Is.EqualTo(MessageBoxIcon.Warning));
    Assert.That(MessageBoxIcon.Asterisk, Is.EqualTo(MessageBoxIcon.Information));
    Assert.That((int)MessageBoxIcon.Exclamation, Is.EqualTo(0x30));
  });

  [Test]
  public void An_alias_icon_reaches_the_backend_as_its_glyph() {
    var backend = new HeadlessBackend();

    MessageBox.Show(backend, "Low on disk", "App", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);

    Assert.That(backend.MessageBoxes.Single().Icon, Is.EqualTo(MessageBoxIcon.Warning));
  }

  [Test]
  public void CancelTryContinue_and_its_results_carry_the_windows_forms_values() => Assert.Multiple(() => {
    Assert.That((int)MessageBoxButtons.CancelTryContinue, Is.EqualTo(6));
    Assert.That((int)DialogResult.TryAgain, Is.EqualTo(10));
    Assert.That((int)DialogResult.Continue, Is.EqualTo(11));
  });

  [Test]
  public void CancelTryContinue_is_forwarded_to_the_platform_box() {
    var backend = new HeadlessBackend { MessageBoxResult = DialogResult.TryAgain };

    var result = MessageBox.Show(backend, "Disk not ready", "Copy", MessageBoxButtons.CancelTryContinue, MessageBoxIcon.Warning);

    Assert.Multiple(() => {
      Assert.That(backend.MessageBoxes.Single().Buttons, Is.EqualTo(MessageBoxButtons.CancelTryContinue));
      Assert.That(result, Is.EqualTo(DialogResult.TryAgain));
    });
  }

  [Test]
  public void The_owner_drawn_box_offers_cancel_try_again_and_continue() {
    var backend = new HeadlessBackend();
    MessageBoxForm? shown = null;
    MessageBox.UseOwnerDrawn = true;
    try {
      MessageBox.ConfiguredForTest = form => {
        shown = form;
        backend.ModalAction = _ => form.Buttons[2].PerformClick();
      };

      var result = MessageBox.Show(backend, "Disk not ready", "Copy", MessageBoxButtons.CancelTryContinue, MessageBoxIcon.Warning);

      Assert.Multiple(() => {
        Assert.That(shown!.Buttons.Select(b => b.Text), Is.EqualTo(new[] { "Cancel", "Try Again", "Continue" }));
        Assert.That(result, Is.EqualTo(DialogResult.Continue));
      });
    } finally {
      MessageBox.UseOwnerDrawn = null;
    }
  }

  [Test]
  public void A_help_file_adds_a_help_button_that_opens_it_and_keeps_the_box_open() {
    var backend = new HeadlessBackend();
    MessageBoxForm? shown = null;
    var result = DialogResult.None;
    backend.RunAction = () => result = MessageBox.Show("Bad input", "App", MessageBoxButtons.OKCancel, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1,
      MessageBoxOptions.None, "https://example.org/help/", "input.html");
    MessageBox.ConfiguredForTest = box => {
      shown = box;
      backend.ModalAction = _ => {
        box.Buttons[^1].PerformClick();
        Assert.That(box.ClickedIndex, Is.EqualTo(-1), "Help leaves the box open");
        box.Buttons[0].PerformClick();
      };
    };

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(shown!.Buttons.Select(b => b.Text), Is.EqualTo(new[] { "OK", "Cancel", "Help" }));
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.OpenedUris, Is.EqualTo(new[] { "https://example.org/help/input.html" }));
    });
  }

  [Test]
  public void A_help_navigator_and_parameter_open_that_part_of_the_help() {
    var backend = new HeadlessBackend();
    var form = new Form();
    Application.Run(form, backend);
    MessageBox.ConfiguredForTest = box => backend.ModalAction = _ => {
      box.Buttons[^1].PerformClick();
      box.Buttons[0].PerformClick();
    };

    MessageBox.Show(form, "Bad input", "App", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1,
      MessageBoxOptions.None, "https://example.org/help/", HelpNavigator.Topic, "names.html");
    MessageBox.Show(form, "Bad input", "App", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1,
      MessageBoxOptions.None, "https://example.org/help/", HelpNavigator.Index);
    MessageBox.Show(form, "Bad input", "App", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1,
      MessageBoxOptions.None, "https://example.org/help/");

    Assert.That(backend.OpenedUris, Is.EqualTo(new[] {
      "https://example.org/help/names.html", "https://example.org/help/", "https://example.org/help/",
    }));
  }

  [Test]
  public void DisplayHelpButton_raises_HelpRequested_on_the_active_form() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var asked = 0;
    form.HelpRequested += (_, e) => {
      ++asked;
      e.Handled = true;
    };
    MessageBox.ConfiguredForTest = box => backend.ModalAction = _ => {
      box.Buttons[^1].PerformClick();
      box.Buttons[0].PerformClick();
    };

    HeadlessWindowPeer? window = null;
    backend.RunAction = () => {
      window = backend.Created.OfType<HeadlessWindowPeer>().Single();
      window.FireActivated();
      MessageBox.Show("Bad input", "App", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1, MessageBoxOptions.None, true);
    };

    Application.Run(form, backend);
    window!.FireDeactivated();

    Assert.That(asked, Is.EqualTo(1));
  }

  [Test]
  public void Without_a_help_button_the_box_stays_the_platforms() {
    var backend = new HeadlessBackend {
      RunAction = () => MessageBox.Show("Plain", "App", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1, MessageBoxOptions.None, false),
    };

    Application.Run(new Form(), backend);

    Assert.That(backend.MessageBoxes.Single().Text, Is.EqualTo("Plain"));
  }
}
