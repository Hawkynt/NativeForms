using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// GTK reports the character of a Ctrl/Alt chord too (Ctrl+S also types 's'). Once the chord was handled
/// (a menu shortcut, a KeyDown handler) that character is no text for an owner-drawn editor.
/// </summary>
[TestFixture]
internal sealed class HandledChordCharacterTests {
  private static (Form Form, CodeTextBox Box, HeadlessCanvasPeer Canvas) Create() {
    var form = new Form();
    var box = new CodeTextBox { Bounds = new(0, 30, 400, 200), Text = "" };
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    box.Focus();
    return (form, box, (HeadlessCanvasPeer)box.Peer!);
  }

  [Test]
  public void A_menu_shortcut_does_not_also_type_its_letter() {
    var form = new Form();
    var strip = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    var file = new ToolStripMenuItem("&File");
    var save = new ToolStripMenuItem("Save") { ShortcutKeys = Keys.Control | Keys.S };
    var saves = 0;
    save.Click += (_, _) => ++saves;
    file.DropDownItems.Add(save);
    strip.Items.Add(file);
    var box = new CodeTextBox { Bounds = new(0, 30, 400, 200) };
    form.Controls.Add(strip);
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    box.Focus();
    var canvas = (HeadlessCanvasPeer)box.Peer!;

    canvas.RaiseKeyDown(Keys.S, KeyModifiers.Control);
    canvas.RaiseKeyPress('s');
    canvas.RaiseKeyDown(Keys.A);
    canvas.RaiseKeyPress('a');
    Assert.Multiple(() => {
      Assert.That(saves, Is.EqualTo(1));
      Assert.That(box.Text, Is.EqualTo("a"), "only the plain key typed");
    });
  }

  [Test]
  public void A_chord_a_KeyDown_handler_claimed_does_not_type_and_an_unclaimed_letter_still_does() {
    var (_, box, canvas) = Create();
    box.KeyDown += (_, e) => e.Handled = e.Control && e.KeyCode == Keys.Q;

    canvas.RaiseKeyDown(Keys.Q, KeyModifiers.Control);
    canvas.RaiseKeyPress('q');
    Assert.That(box.Text, Is.Empty);

    canvas.RaiseKeyDown(Keys.Q);
    canvas.RaiseKeyPress('q');
    Assert.That(box.Text, Is.EqualTo("q"));
  }

  [Test]
  public void AltGr_characters_stay_text() {
    var (_, box, canvas) = Create();
    box.KeyDown += (_, e) => e.Handled = e.KeyCode == Keys.Q;

    canvas.RaiseKeyDown(Keys.Q, KeyModifiers.Control | KeyModifiers.Alt);
    canvas.RaiseKeyPress('@');
    Assert.That(box.Text, Is.EqualTo("@"));
  }
}
