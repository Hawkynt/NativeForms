using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

public partial class TextBox {
  /// <summary>
  /// Whether <see cref="CanUndo"/> and <see cref="Undo"/> can ever take an edit back. A masked box answers no, as
  /// in WinForms: its text is a mask rendering, and the mask, not an undo buffer, decides what it may hold.
  /// </summary>
  private protected virtual bool SupportsUndo => true;

  /// <summary>Whether the widget keeps the undo buffer itself (Win32), rather than the core.</summary>
  private bool NativeUndo => _peer is { HasUndo: true };

  /// <summary>The backend whose clipboard the box uses: its own once realized, else the running application's.</summary>
  private protected IPlatformBackend? ClipboardBackend => this.Backend ?? Application.Current;

  /// <summary>Whether the box masks its text, which a password box does not let anybody copy out.</summary>
  private protected bool IsPasswordMasked => this.UseSystemPasswordChar || this.PasswordChar != '\0';

  /// <summary>
  /// Whether <see cref="Undo"/> has an edit to take back: the last user edit, paste, cut or undo since
  /// <see cref="Text"/> was assigned or <see cref="ClearUndo"/> ran. Always <see langword="false"/> on a
  /// <see cref="MaskedTextBox"/>.
  /// </summary>
  public bool CanUndo {
    get {
      if (!this.SupportsUndo)
        return false;

      return _peer is { HasUndo: true } peer ? peer.CanUndo : this.ExtrasOrNull?.UndoText is not null;
    }
  }

  /// <summary>
  /// Puts the selected text on the clipboard. Does nothing while nothing is selected or the box masks its text
  /// (<see cref="PasswordChar"/>, <see cref="UseSystemPasswordChar"/>); a <see cref="MaskedTextBox"/> copies
  /// in its <see cref="MaskedTextBox.CutCopyMaskFormat"/>.
  /// </summary>
  /// <example>
  /// <code>
  /// box.SelectAll();
  /// box.Copy();   // Clipboard.GetText() == box.Text
  /// </code>
  /// </example>
  public virtual void Copy() {
    if (this.IsPasswordMasked)
      return;

    var selected = this.SelectedText;
    if (selected.Length != 0)
      this.ClipboardBackend?.SetClipboardText(selected);
  }

  /// <summary>
  /// Puts the selected text on the clipboard and removes it from the box, as an undoable edit that sets
  /// <see cref="Modified"/> and raises <see cref="Control.TextChanged"/>. A <see cref="ReadOnly"/> box only
  /// copies; a password box does nothing.
  /// </summary>
  public virtual void Cut() {
    if (this.IsPasswordMasked || this.SelectedText.Length == 0)
      return;

    this.Copy();
    if (!this.ReadOnly)
      this.ReplaceSelection(string.Empty, UndoActions.Cut);
  }

  /// <summary>
  /// Replaces the selection with the clipboard's text, the way the user's Ctrl+V does: as an undoable edit that
  /// sets <see cref="Modified"/> and raises <see cref="Control.TextChanged"/>. The text is cased by
  /// <see cref="CharacterCasing"/>, cut to what <see cref="MaxLength"/> leaves room for and, in a single-line box,
  /// to its first line; a <see cref="MaskedTextBox"/> pushes it through the mask. Does nothing in a
  /// <see cref="ReadOnly"/> box or while the clipboard holds no text.
  /// </summary>
  public void Paste() {
    if (this.ReadOnly || this.ClipboardBackend?.GetClipboardText() is not { Length: > 0 } text)
      return;

    this.ReplaceSelection(text);
  }

  /// <summary>
  /// Replaces the selection with <paramref name="text"/> as an undoable edit — the same edit
  /// <see cref="Paste()"/> makes, minus the clipboard. Like WinForms' <c>Paste(string)</c> it is the program's
  /// own write, so it also works in a <see cref="ReadOnly"/> box. An empty or null text deletes the selection.
  /// </summary>
  /// <example>
  /// <code>
  /// box.Select(box.Text.Length, 0);
  /// box.Paste(" (copy)");   // appended; box.Undo() takes it back
  /// </code>
  /// </example>
  public void Paste(string? text) => this.ReplaceSelection(text ?? string.Empty);

  /// <summary>
  /// Takes back the last edit — what the user typed, pasted or cut, or a previous <see cref="Undo"/>, so a second
  /// call redoes it: one level, as the Win32 edit control keeps. Typing in one run counts as one edit. Raises
  /// <see cref="Control.TextChanged"/> and sets <see cref="Modified"/>. Does nothing while <see cref="CanUndo"/>
  /// is <see langword="false"/>.
  /// </summary>
  public void Undo() {
    if (!this.SupportsUndo)
      return;

    if (_peer is { HasUndo: true } peer) {
      peer.Undo();
      return;
    }

    if (this.ExtrasOrNull is not { UndoText: { } restored } extras)
      return;

    var (start, length) = this.ClampedSelection();
    var (restoredStart, restoredLength) = (extras.UndoStart, extras.UndoLength);
    extras.UndoText = _text;
    extras.UndoStart = start;
    extras.UndoLength = length;
    extras.UndoTypingEnd = -1;
    extras.UndoRedoes = !extras.UndoRedoes;
    this.ApplyEdit(restored, restoredStart, restoredLength);
  }

  /// <summary>Forgets the edit <see cref="Undo"/> would take back, so <see cref="CanUndo"/> turns
  /// <see langword="false"/>. Assigning <see cref="Text"/> does the same.</summary>
  public void ClearUndo() {
    if (_peer is { HasUndo: true } peer)
      peer.ClearUndo();

    this.ForgetUndo();
  }

  /// <summary>Scrolls a multiline box so the caret is in view; a single-line box always keeps it there.</summary>
  public void ScrollToCaret() => _peer?.ScrollToCaret();

  /// <summary>Collapses the selection to the caret at its start, leaving the text alone.</summary>
  public void DeselectAll() => this.SelectionLength = 0;

  /// <summary>Drops the core's undo snapshot.</summary>
  private protected void ForgetUndo() {
    if (this.ExtrasOrNull is not { } extras)
      return;

    extras.UndoText = null;
    extras.UndoTypingEnd = -1;
    extras.UndoRedoes = false;
  }

  /// <summary>The selection, clamped into the text.</summary>
  private (int Start, int Length) ClampedSelection() {
    var text = _text;
    var start = Math.Clamp(this.SelectionStart, 0, text.Length);
    return (start, Math.Clamp(this.SelectionLength, 0, text.Length - start));
  }

  /// <summary>
  /// The edit <see cref="Paste(string)"/> and <see cref="Cut"/> make: the selection gives way to
  /// <paramref name="text"/>, normalized the way a user edit is. The widget makes the edit itself where it can, so
  /// its undo buffer and a rich editor's formatting stay intact; otherwise the core replaces the text and keeps the
  /// undo snapshot.
  /// </summary>
  private protected void ReplaceSelection(string text, byte action = UndoActions.Paste) {
    if (!this.Multiline && text.AsSpan().IndexOfAny('\r', '\n') is var lineBreak and >= 0)
      text = text[..lineBreak];

    text = ApplyCasing(this.CharacterCasing, text);
    var current = _text;
    var (start, length) = this.ClampedSelection();
    if (this.MaxLength > 0) {
      var room = Math.Max(0, this.MaxLength - (current.Length - length));
      if (text.Length > room)
        text = text[..room];
    }

    if (text.Length == 0 && length == 0)
      return;

    if (this.SupportsUndo && _peer is { } peer) {
      var extras = this.Extras;
      extras.Replacing = true;
      bool replaced;
      try {
        replaced = peer.ReplaceSelection(text);
      } finally {
        extras.Replacing = false;
      }

      if (replaced) {
        if (!peer.HasUndo && _text != current)
          this.RememberUndo(current, start, length, action);

        return;
      }
    }

    var value = this.NormalizeUserEdit(string.Concat(current.AsSpan(0, start), text, current.AsSpan(start + length)), start, out var caret);
    if (value == current)
      return;

    if (this.SupportsUndo)
      this.RememberUndo(current, start, length, action);

    this.ApplyEdit(value, caret >= 0 ? caret : start + text.Length, 0);
  }

  /// <summary>Keeps <paramref name="text"/> and its selection as the state <see cref="Undo"/> goes back to.</summary>
  private void RememberUndo(string text, int start, int length, byte action) {
    var extras = this.Extras;
    extras.UndoAction = action;
    extras.UndoRedoes = false;
    extras.UndoText = text;
    extras.UndoStart = start;
    extras.UndoLength = length;
    extras.UndoTypingEnd = -1;
  }

  /// <summary>
  /// Notes a user edit the widget reported for the core's undo buffer: the text before it becomes the snapshot,
  /// unless the edit continues the run of typing the snapshot already stands for — the caret moved on by at most
  /// one place since — so a typed word goes back in one step.
  /// </summary>
  private void NoteUserEdit(string previous, int editStart, string value) {
    if (!this.SupportsUndo || this.NativeUndo)
      return;

    var extras = this.Extras;
    if (extras.Replacing)
      return;

    if (extras.UndoText is null || extras.UndoTypingEnd < 0 || Math.Abs(editStart - extras.UndoTypingEnd) > 1) {
      extras.UndoText = previous;
      extras.UndoStart = editStart;
      extras.UndoLength = 0;
      extras.UndoAction = value.Length < previous.Length ? UndoActions.Delete : UndoActions.Typing;
    }

    extras.UndoRedoes = false;

    extras.UndoTypingEnd = Math.Max(0, editStart + value.Length - previous.Length);
  }

  /// <summary>Applies an edit the core made: the text, the selection, <see cref="Modified"/> and one
  /// <see cref="Control.TextChanged"/>.</summary>
  private void ApplyEdit(string value, int start, int length) {
    var changed = _text != value;
    _text = value;
    if (changed)
      this.PushText(value);

    this.Select(Math.Min(start, value.Length), Math.Clamp(length, 0, value.Length - Math.Min(start, value.Length)));
    if (!changed)
      return;

    this.Modified = true;
    this.OnTextChanged(EventArgs.Empty);
  }

  /// <summary>The kinds of edit the core's undo buffer tells apart, numbered as Rich Edit's <c>UNDONAMEID</c>.</summary>
  private protected static class UndoActions {
    public const byte Unknown = 0;
    public const byte Typing = 1;
    public const byte Delete = 2;
    public const byte Cut = 4;
    public const byte Paste = 5;
  }

  /// <summary>
  /// The core buffer's answer for a rich edit's history: whether it holds an edit to redo, what the edit
  /// <see cref="Undo"/> takes back or <see cref="CoreRedo"/> repeats was, as an <see cref="UndoActions"/> id.
  /// </summary>
  private protected (bool CanRedo, byte Action) CoreHistory
      => this.ExtrasOrNull is { UndoText: not null } extras ? (extras.UndoRedoes, extras.UndoAction) : (false, UndoActions.Unknown);

  /// <summary>Redoes the edit the core's last <see cref="Undo"/> took back; nothing while there is none.</summary>
  private protected void CoreRedo() {
    if (this.CoreHistory.CanRedo)
      this.Undo();
  }

  /// <summary>Whether <paramref name="keyData"/> is the undo shortcut the core answers itself, because the widget
  /// keeps no undo buffer (GTK 3, Cocoa).</summary>
  private bool IsCoreUndoKey(Keys keyData)
      => keyData == (Keys.Control | Keys.Z) && this.SupportsUndo && !this.ReadOnly && !this.NativeUndo;
}
