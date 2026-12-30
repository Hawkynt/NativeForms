using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// The edit history WinForms' rich text box exposes over Rich Edit's undo stack. Where the widget keeps the history
/// itself (Win32) it answers; elsewhere the core's one-level buffer does: an <see cref="TextBox.Undo"/> can be redone
/// once, and a new edit forgets it.
/// </summary>
public partial class RichTextBox {
  /// <summary>Whether <see cref="Redo"/> has an undone edit to repeat.</summary>
  public bool CanRedo => this.HistoryPeer is { } peer ? peer.CanRedo : this.CoreHistory.CanRedo;

  /// <summary>Repeats the edit the last <see cref="TextBox.Undo"/> took back; nothing while <see cref="CanRedo"/> is false.</summary>
  public void Redo() {
    if (this.HistoryPeer is { } peer)
      peer.Redo();
    else
      this.CoreRedo();
  }

  /// <summary>What <see cref="TextBox.Undo"/> would take back — "Typing", "Delete", "Drag and Drop", "Cut", "Paste" or
  /// "Unknown" — or empty while there is nothing to undo.</summary>
  public string UndoActionName {
    get {
      if (this.HistoryPeer is { } peer)
        return peer.CanUndo ? ActionName(peer.UndoActionId) : string.Empty;

      var (redoes, action) = this.CoreHistory;
      return this.CanUndo && !redoes ? ActionName(action) : string.Empty;
    }
  }

  /// <summary>What <see cref="Redo"/> would repeat, named as <see cref="UndoActionName"/>, or empty while there is
  /// nothing to redo.</summary>
  public string RedoActionName {
    get {
      if (this.HistoryPeer is { } peer)
        return peer.CanRedo ? ActionName(peer.RedoActionId) : string.Empty;

      var (redoes, action) = this.CoreHistory;
      return redoes ? ActionName(action) : string.Empty;
    }
  }

  /// <summary>The widget, while it keeps the history itself.</summary>
  private IRichTextBoxPeer? HistoryPeer => _peer is { HasUndo: true } peer ? peer : null;

  /// <summary>The name WinForms gives a Rich Edit <c>UNDONAMEID</c>; ids it does not name are "Unknown".</summary>
  internal static string ActionName(int id) => id switch {
    1 => "Typing",
    2 => "Delete",
    3 => "Drag and Drop",
    4 => "Cut",
    5 => "Paste",
    _ => "Unknown",
  };
}
