using System.Windows.Forms;

namespace RuntimeApi {
  // Undo and redo menu items that name what they would do, as WordPad's Edit menu does.
  public static class RtfHistory {
    public static void Refresh(RichTextBox box, ToolStripMenuItem undo, ToolStripMenuItem redo) {
      undo.Enabled = box.CanUndo;
      undo.Text = box.CanUndo ? "&Undo " + box.UndoActionName : "&Undo";
      redo.Enabled = box.CanRedo;
      redo.Text = box.CanRedo ? "&Redo " + box.RedoActionName : "&Redo";
    }

    public static void RedoAll(RichTextBox box) {
      while (box.CanRedo)
        box.Redo();
    }
  }
}
