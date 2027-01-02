using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="RichTextBox.CanRedo"/>, <see cref="RichTextBox.Redo"/>, <see cref="RichTextBox.UndoActionName"/> and
/// <see cref="RichTextBox.RedoActionName"/> (#766): the Rich Edit history where the widget keeps one (Win32), the
/// core's one-level buffer elsewhere.
/// </summary>
[TestFixture]
internal sealed class RichTextBoxRedoTests {
  private static (RichTextBox Box, HeadlessRichTextBoxPeer Peer) Realized(string text) {
    var box = new RichTextBox { Text = text };
    var form = new Form();
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return (box, backend.Created.OfType<HeadlessRichTextBoxPeer>().Single());
  }

  [Test]
  public void A_fresh_box_has_nothing_to_redo_and_no_action_names() {
    var (box, _) = Realized("text");

    Assert.Multiple(() => {
      Assert.That(box.CanRedo, Is.False);
      Assert.That(box.UndoActionName, Is.Empty);
      Assert.That(box.RedoActionName, Is.Empty);
    });
  }

  [Test]
  public void A_paste_is_undone_as_Paste_and_then_redone() {
    var (box, _) = Realized("ab");
    box.Select(1, 0);
    box.Paste("X");

    Assert.That(box.UndoActionName, Is.EqualTo("Paste"));
    box.Undo();
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("ab"));
      Assert.That(box.CanRedo, Is.True);
      Assert.That(box.RedoActionName, Is.EqualTo("Paste"));
    });

    box.Redo();
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("aXb"));
      Assert.That(box.CanRedo, Is.False);
      Assert.That(box.RedoActionName, Is.Empty);
      Assert.That(box.UndoActionName, Is.EqualTo("Paste"));
    });
  }

  [Test]
  public void A_cut_is_named_Cut() {
    var (box, _) = Realized("abc");
    box.Select(0, 1);
    box.Cut();

    Assert.That(box.UndoActionName, Is.EqualTo("Cut"));
  }

  [Test]
  public void Typing_is_named_Typing_and_removing_text_Delete() {
    var (box, peer) = Realized("abc");
    box.Select(3, 0);
    peer.SimulateTyping("de");
    Assert.That(box.UndoActionName, Is.EqualTo("Typing"));

    box.ClearUndo();
    peer.SimulateUserInput("ab", 2);
    Assert.That(box.UndoActionName, Is.EqualTo("Delete"));
  }

  [Test]
  public void Redo_without_an_undone_edit_does_nothing() {
    var (box, _) = Realized("ab");
    box.Select(2, 0);
    box.Paste("c");

    box.Redo();

    Assert.That(box.Text, Is.EqualTo("abc"));
  }

  [Test]
  public void A_new_edit_after_an_undo_forgets_the_redo() {
    var (box, _) = Realized("ab");
    box.Select(2, 0);
    box.Paste("c");
    box.Undo();

    box.Select(0, 0);
    box.Paste("z");

    Assert.That(box.CanRedo, Is.False);
  }

  [Test]
  public void Assigning_Text_forgets_the_history() {
    var (box, _) = Realized("ab");
    box.Select(2, 0);
    box.Paste("c");
    box.Undo();

    box.Text = "new";

    Assert.Multiple(() => {
      Assert.That(box.CanRedo, Is.False);
      Assert.That(box.UndoActionName, Is.Empty);
    });
  }

  [Test]
  public void A_widget_with_its_own_history_answers_for_itself() {
    var (box, peer) = Realized("ab");
    peer.NativeEditing = true;
    peer.NativeRedo = true;
    peer.NativeUndoAction = 5;
    peer.NativeRedoAction = 2;

    Assert.Multiple(() => {
      Assert.That(box.CanRedo, Is.True);
      Assert.That(box.RedoActionName, Is.EqualTo("Delete"));
    });

    box.Redo();
    Assert.That(peer.Calls, Does.Contain("redo"));
  }

  [Test]
  public void Rich_Edit_action_ids_name_as_in_WinForms() {
    Assert.Multiple(() => {
      Assert.That(RichTextBox.ActionName(0), Is.EqualTo("Unknown"));
      Assert.That(RichTextBox.ActionName(1), Is.EqualTo("Typing"));
      Assert.That(RichTextBox.ActionName(2), Is.EqualTo("Delete"));
      Assert.That(RichTextBox.ActionName(3), Is.EqualTo("Drag and Drop"));
      Assert.That(RichTextBox.ActionName(4), Is.EqualTo("Cut"));
      Assert.That(RichTextBox.ActionName(5), Is.EqualTo("Paste"));
      Assert.That(RichTextBox.ActionName(6), Is.EqualTo("Unknown"));
    });
  }
}
