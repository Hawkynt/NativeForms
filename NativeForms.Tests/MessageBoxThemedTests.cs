using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #151: the standard-button overloads can show the themed owner-drawn box instead of the platform's —
/// on request, or by themselves under a dark theme the platform box would ignore — with captions
/// the application can localise.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class MessageBoxThemedTests {
  private static readonly StubTheme Dark = new() {
    WindowBackground = Color.FromArgb(255, 30, 30, 30),
    ControlBackground = Color.FromArgb(255, 45, 45, 45),
    ControlText = Color.FromArgb(255, 230, 230, 230),
  };

  [TearDown]
  public void Reset() {
    MessageBox.UseOwnerDrawn = null;
    MessageBox.ButtonCaptions = null;
    MessageBox.ConfiguredForTest = null;
  }

  /// <summary>Shows a YesNoCancel box, clicking the button at <paramref name="click"/> if it is owner-drawn.</summary>
  private static (DialogResult Result, MessageBoxForm? Form) Show(HeadlessBackend backend, int click = 0) {
    MessageBoxForm? shown = null;
    MessageBox.ConfiguredForTest = form => {
      shown = form;
      backend.ModalAction = _ => form.Buttons[click].PerformClick();
    };
    var result = MessageBox.Show(backend, "Save changes?", "Editor", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
    return (result, shown);
  }

  [Test]
  public void By_default_with_a_light_theme_the_platform_box_is_used() {
    var backend = new HeadlessBackend { MessageBoxResult = DialogResult.No };

    var (result, form) = Show(backend);

    Assert.Multiple(() => {
      Assert.That(form, Is.Null);
      Assert.That(backend.MessageBoxes, Has.Count.EqualTo(1));
      Assert.That(result, Is.EqualTo(DialogResult.No));
    });
  }

  [Test]
  public void By_default_with_a_dark_theme_the_owner_drawn_box_is_used() {
    var backend = new HeadlessBackend { Theme = Dark };

    var (result, form) = Show(backend, click: 1);

    Assert.Multiple(() => {
      Assert.That(form, Is.Not.Null);
      Assert.That(backend.MessageBoxes, Is.Empty, "the platform box is not shown");
      Assert.That(result, Is.EqualTo(DialogResult.No));
    });
  }

  [Test]
  public void Opting_in_uses_the_owner_drawn_box_even_with_a_light_theme() {
    MessageBox.UseOwnerDrawn = true;
    var backend = new HeadlessBackend();

    var (result, form) = Show(backend, click: 2);

    Assert.Multiple(() => {
      Assert.That(form, Is.Not.Null);
      Assert.That(backend.MessageBoxes, Is.Empty);
      Assert.That(result, Is.EqualTo(DialogResult.Cancel));
    });
  }

  [Test]
  public void Opting_out_uses_the_platform_box_even_with_a_dark_theme() {
    MessageBox.UseOwnerDrawn = false;
    var backend = new HeadlessBackend { Theme = Dark };

    var (_, form) = Show(backend);

    Assert.Multiple(() => {
      Assert.That(form, Is.Null);
      Assert.That(backend.MessageBoxes, Has.Count.EqualTo(1));
    });
  }

  [Test]
  public void ButtonCaptions_localises_the_standard_buttons() {
    MessageBox.UseOwnerDrawn = true;
    MessageBox.ButtonCaptions = result => result switch {
      DialogResult.Yes => "&Ja",
      DialogResult.No => "&Nein",
      DialogResult.Cancel => "Abbrechen",
      _ => result.ToString(),
    };
    var backend = new HeadlessBackend();

    var (_, form) = Show(backend);

    Assert.That(form!.Buttons.Select(b => b.Text), Is.EqualTo(new[] { "&Ja", "&Nein", "Abbrechen" }));
  }

  [Test]
  public void Without_a_caption_hook_the_buttons_keep_their_english_captions() {
    MessageBox.UseOwnerDrawn = true;
    var backend = new HeadlessBackend();

    var (_, form) = Show(backend);

    Assert.That(form!.Buttons.Select(b => b.Text), Is.EqualTo(new[] { "Yes", "No", "Cancel" }));
  }

  [Test]
  public void A_caption_hook_returning_null_or_empty_falls_back_to_the_english_caption() {
    MessageBox.UseOwnerDrawn = true;
    MessageBox.ButtonCaptions = result => result == DialogResult.Yes ? null! : string.Empty;
    var backend = new HeadlessBackend();

    var (_, form) = Show(backend);

    Assert.That(form!.Buttons.Select(b => b.Text), Is.EqualTo(new[] { "Yes", "No", "Cancel" }));
  }

  [Test]
  public void The_owner_drawn_box_keeps_the_platform_default_and_cancel_buttons() {
    MessageBox.UseOwnerDrawn = true;
    var backend = new HeadlessBackend();

    var (_, form) = Show(backend);

    Assert.Multiple(() => {
      Assert.That(form!.AcceptButton, Is.SameAs(form.Buttons[0]), "Yes is the default");
      Assert.That(form.CancelButton, Is.SameAs(form.Buttons[2]), "Cancel answers Escape");
    });
  }

  [Test]
  public void Closing_the_owner_drawn_box_without_a_button_reports_cancel() {
    MessageBox.UseOwnerDrawn = true;
    var backend = new HeadlessBackend();
    MessageBox.ConfiguredForTest = form => backend.ModalAction = _ => form.Close();

    var result = MessageBox.Show(backend, "Hello", "Title", MessageBoxButtons.OKCancel, MessageBoxIcon.None);

    Assert.That(result, Is.EqualTo(DialogResult.Cancel));
  }
}
