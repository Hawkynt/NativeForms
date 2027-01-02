using System.Drawing;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Linked editing: several ranges edited as one (an inline rename), outlined, with Enter committing and
// Escape restoring them; and snippet sessions, whose numbered placeholders are linked groups visited
// with Tab / Shift+Tab before the caret lands on the final position. Every keystroke in the primary
// range is replayed into its group through ApplyEdits, so each is one undo step across all ranges.
public partial class CodeTextBox {
  /// <summary>One linked range: where it is now, its group, and its text when the session began.</summary>
  private sealed class LinkedSlot(int index, int group, int start, int length, string original) {
    public int Index { get; } = index;
    public int Group { get; } = group;
    public int Start = start, Length = length;
    public string Original { get; } = original;
    public bool Invalid;
    public int End => this.Start + this.Length;
  }

  private sealed class LinkedState {
    public readonly List<LinkedSlot> Slots = [];
    public int Groups = 1, Group;
    public LinkedSlot Primary = null!;
    public LinkedSlot? Final;                   // a snippet's $0
    public bool Snippet, Applying;
  }

  private LinkedState? _linkedState;

  /// <summary>Raised after each change of a linked edit's text; the handler can mark ranges that conflict.</summary>
  public event EventHandler<LinkedEditChangedEventArgs>? LinkedEditChanged;

  /// <summary>Raised when Enter (or <see cref="CommitLinkedEdit"/>) ends a linked edit started by <see cref="BeginLinkedEdit"/>.</summary>
  public event EventHandler<LinkedEditCommittedEventArgs>? LinkedEditCommitted;

  /// <summary>Whether a linked edit or a snippet session is running.</summary>
  public bool LinkedEditActive => _linkedState is not null;

  /// <summary>The current group's ranges with their conflict marks — for headless tests.</summary>
  internal IReadOnlyList<(int Offset, int Length, bool Invalid)> LinkedRangesForTest
      => _linkedState is { } state ? [.. state.Slots.Where(s => s.Group == state.Group).Select(s => (s.Start, s.Length, s.Invalid))] : [];

  /// <summary>
  /// Starts editing <paramref name="ranges"/> together: the primary one is selected, and whatever is typed,
  /// deleted or pasted inside it is written into every range. The ranges are outlined with a hint at the
  /// primary's line end. Enter commits (raising <see cref="LinkedEditCommitted"/>), Escape restores every
  /// range's original text; moving the caret out of the ranges commits, an edit elsewhere ends the session.
  /// </summary>
  /// <param name="ranges">The ranges, at least one; they must lie in the text and not overlap.</param>
  /// <param name="primary">The index of the range the caret starts in.</param>
  /// <exception cref="ArgumentException">No ranges, or ranges outside the text or overlapping.</exception>
  public void BeginLinkedEdit(IReadOnlyList<LinkedRange> ranges, int primary = 0) {
    ArgumentNullException.ThrowIfNull(ranges);
    if (ranges.Count == 0)
      throw new ArgumentException("A linked edit needs at least one range.", nameof(ranges));

    var total = this.TextLength;
    var sorted = ranges.OrderBy(r => r.Offset).ToList();
    for (var i = 0; i < sorted.Count; ++i) {
      if (sorted[i].Offset < 0 || sorted[i].Length < 0 || sorted[i].Offset + sorted[i].Length > total)
        throw new ArgumentException("A range lies outside the text.", nameof(ranges));

      if (i > 0 && sorted[i - 1].Offset + sorted[i - 1].Length > sorted[i].Offset)
        throw new ArgumentException("Ranges overlap.", nameof(ranges));
    }

    this.EndLinkedEdit();
    var snapshot = this.CurrentSnapshot;
    var state = new LinkedState();
    for (var i = 0; i < ranges.Count; ++i)
      state.Slots.Add(new(i, 0, ranges[i].Offset, ranges[i].Length, snapshot.GetText(ranges[i].Offset, ranges[i].Length)));

    state.Primary = state.Slots[Math.Clamp(primary, 0, ranges.Count - 1)];
    _linkedState = state;
    this.Select(state.Primary.Start, state.Primary.Length);
  }

  /// <summary>Ends a linked edit keeping its text, raising <see cref="LinkedEditCommitted"/>; ends a snippet session.</summary>
  public void CommitLinkedEdit() {
    if (_linkedState is not { } state)
      return;

    this.EndLinkedEdit();
    if (state.Snippet)
      return;

    var text = this.CurrentSnapshot.GetText(state.Primary.Start, state.Primary.Length);
    var ranges = state.Slots.ConvertAll(s => new LinkedRange(s.Start, s.Length));
    this.LinkedEditCommitted?.Invoke(this, new(state.Primary.Original, text, ranges, state.Slots.Exists(s => s.Invalid)));
  }

  /// <summary>Ends a linked edit restoring every range's original text (one undo step); ends a snippet session as it is.</summary>
  public void CancelLinkedEdit() {
    if (_linkedState is not { } state)
      return;

    if (!state.Snippet) {
      var primary = state.Primary;
      var offset = primary.Start;
      foreach (var slot in state.Slots)
        if (slot.End <= primary.Start && slot != primary)
          offset += slot.Original.Length - slot.Length;

      this.ApplyLinked(state.Slots.ConvertAll(s => new TextEdit(s.Start, s.Length, s.Original)));
      this.EndLinkedEdit();
      this.Select(offset, primary.Original.Length);
    } else
      this.EndLinkedEdit();

    this.Invalidate();
  }

  /// <summary>
  /// Inserts a snippet at the caret (replacing the selection) as one undo step and starts a session on
  /// its placeholders: <c>$1</c>, <c>${1}</c> or <c>${1:default}</c> are tab stops, the same number twice
  /// makes linked mirrors, <c>$0</c> is where the caret ends; <c>\$</c>, <c>\}</c> and <c>\\</c> escape.
  /// Lines after the first take the caret line's indent. Tab / Shift+Tab move between the placeholders,
  /// Tab after the last (or Enter) goes to <c>$0</c> and ends the session, Escape ends it where it is.
  /// </summary>
  public void InsertSnippet(string snippet) {
    ArgumentNullException.ThrowIfNull(snippet);
    this.EndLinkedEdit();
    var indent = LeadingWhitespace(_lines[_caretLine]);
    var (text, stops) = ParseSnippet(Normalize(snippet).Replace("\n", "\n" + indent));
    var start = this.SelectionStart;
    var state = new LinkedState { Snippet = true, Applying = true };
    _linkedState = state;
    try {
      this.ApplyEdits([new TextEdit(start, this.SelectionLength, text)]);
    } finally {
      state.Applying = false;
    }

    var numbers = stops.Select(s => s.Number).Where(n => n > 0).Distinct().Order().ToList();
    foreach (var stop in stops)
      if (stop.Number == 0)
        state.Final ??= new(-1, -1, start + stop.Offset, 0, string.Empty);
      else
        state.Slots.Add(new(state.Slots.Count, numbers.IndexOf(stop.Number), start + stop.Offset, stop.Length, text.Substring(stop.Offset, stop.Length)));

    if (numbers.Count == 0) {
      _linkedState = null;
      this.Select(state.Final?.Start ?? start + text.Length, 0);
      return;
    }

    state.Groups = numbers.Count;
    state.Final ??= new(-1, -1, start + text.Length, 0, string.Empty);
    this.EnterLinkedGroup(0);
  }

  /// <summary>Makes group <paramref name="group"/> current and selects its first range's text.</summary>
  private void EnterLinkedGroup(int group) {
    var state = _linkedState!;
    state.Group = group;
    state.Primary = state.Slots.First(s => s.Group == group);
    this.Select(state.Primary.Start, state.Primary.Length);
    this.EnsureCaretVisible();
    this.Invalidate();
  }

  /// <summary>Ends a snippet session on <c>$0</c>.</summary>
  private void FinishSnippet() {
    var final = _linkedState?.Final;
    this.EndLinkedEdit();
    if (final is not null)
      this.Select(final.Start, 0);

    this.EnsureCaretVisible();
    this.Invalidate();
  }

  private void EndLinkedEdit() {
    if (_linkedState is null)
      return;

    _linkedState = null;
    this.Invalidate();
  }

  // --- Editing -------------------------------------------------------------------------------

  /// <summary>The current group's range holding the selection, or <see langword="null"/>.</summary>
  private LinkedSlot? LinkedSlotAtSelection() {
    if (_linkedState is not { } state)
      return null;

    int start = this.SelectionStart, end = start + this.SelectionLength;
    if (state.Primary.Start <= start && end <= state.Primary.End)
      return state.Primary;

    foreach (var slot in state.Slots)
      if (slot.Group == state.Group && slot.Start <= start && end <= slot.End)
        return slot;

    return null;
  }

  /// <summary>Replaces the selection inside the primary range with <paramref name="text"/> in every range of its group.</summary>
  private bool LinkedReplaceSelection(string text) {
    if (this.LinkedSlotAtSelection() is not { } slot)
      return false;

    var state = _linkedState!;
    state.Primary = slot;
    var start = this.SelectionStart - slot.Start;
    this.LinkedReplace(start, start + this.SelectionLength, text);
    return true;
  }

  /// <summary>Rewrites every range of the current group to the primary's text with characters
  /// <paramref name="from"/>..<paramref name="to"/> (relative to it) replaced by <paramref name="text"/>.</summary>
  private void LinkedReplace(int from, int to, string text) {
    var state = _linkedState!;
    var primary = state.Primary;
    var current = this.CurrentSnapshot.GetText(primary.Start, primary.Length);
    var updated = string.Concat(current.AsSpan(0, from), text, current.AsSpan(to));
    this.ApplyLinked([.. state.Slots.Where(s => s.Group == state.Group).Select(s => new TextEdit(s.Start, s.Length, updated))]);
    this.Select(primary.Start + from + text.Length, 0);
    this.RaiseLinkedEditChanged(updated);
    this.EnsureCaretVisible();
    this.Invalidate();
  }

  /// <summary>Applies edits of whole ranges as one undo step and moves every tracked range past them.</summary>
  private void ApplyLinked(List<TextEdit> edits) {
    var state = _linkedState!;
    edits.Sort(static (a, b) => a.Offset.CompareTo(b.Offset));
    state.Applying = true;
    try {
      this.ApplyEdits(edits);
    } finally {
      state.Applying = false;
    }

    var all = state.Final is { } final ? [.. state.Slots, final] : state.Slots;
    foreach (var slot in all) {
      var shift = 0;
      var replaced = -1;
      foreach (var edit in edits) {
        if (edit.Offset == slot.Start && edit.Length == slot.Length && replaced < 0 && slot.Group == state.Group && slot.Index >= 0) {
          replaced = edit.NewText.Length;
          break;
        }

        if (edit.Offset + edit.Length <= slot.Start)
          shift += edit.NewText.Length - edit.Length;
      }

      slot.Start += shift;
      if (replaced >= 0)
        slot.Length = replaced;
    }
  }

  private void RaiseLinkedEditChanged(string text) {
    var state = _linkedState!;
    var group = state.Slots.Where(s => s.Group == state.Group).ToList();
    foreach (var slot in group)
      slot.Invalid = false;

    if (this.LinkedEditChanged is not { } handler)
      return;

    var args = new LinkedEditChangedEventArgs(text, group.ConvertAll(s => new LinkedRange(s.Start, s.Length)));
    handler(this, args);
    for (var i = 0; i < group.Count; ++i)
      group[i].Invalid = args.IsInvalid(i);
  }

  /// <summary>A character typed into the primary range goes into every range; <see langword="true"/> when it did.</summary>
  private bool HandleLinkedChar(char c) => _linkedState is not null && this.LinkedReplaceSelection(c.ToString());

  /// <summary>The session's keys: Enter, Escape, Tab, and deletions and pastes inside the primary range.</summary>
  private bool HandleLinkedKeys(KeyEventArgs e) {
    if (_linkedState is not { } state)
      return false;

    switch (e.KeyCode) {
      case Keys.Enter when !e.Control && !e.Alt && !e.Shift:
        if (state.Snippet)
          this.FinishSnippet();
        else
          this.CommitLinkedEdit();
        return true;
      case Keys.Escape:
        this.CancelLinkedEdit();
        return true;
      case Keys.Tab when !e.Control && !e.Alt:
        if (!state.Snippet)
          return true; // a tab has no place in a linked name

        if (e.Shift)
          this.EnterLinkedGroup(Math.Max(0, state.Group - 1));
        else if (state.Group + 1 < state.Groups)
          this.EnterLinkedGroup(state.Group + 1);
        else
          this.FinishSnippet();
        return true;
      case Keys.Back or Keys.Delete when !e.Control && !e.Alt: {
        if (this.LinkedSlotAtSelection() is not { } slot)
          return false;

        state.Primary = slot;
        var start = this.SelectionStart - slot.Start;
        var end = start + this.SelectionLength;
        if (start == end) {
          if (e.KeyCode == Keys.Back ? start == 0 : end == slot.Length)
            return true; // the range's edge: deleting past it would cut into the text around it

          if (e.KeyCode == Keys.Back)
            --start;
          else
            ++end;
        }

        this.LinkedReplace(start, end, string.Empty);
        return true;
      }
      case Keys.V when e.Control && !e.Alt && !e.Shift:
        return this.Backend?.GetClipboardText() is { Length: > 0 } text && this.LinkedReplaceSelection(Normalize(text).Replace("\n", " "));
      case Keys.Z or Keys.Y when e.Control:
        this.EndLinkedEdit(); // undo leaves the session; the undone text is the user's call
        return false;
    }

    return false;
  }

  /// <summary>After the caret moved: inside another range of the group it becomes the primary; outside
  /// all of them a linked edit commits and a snippet session ends.</summary>
  private void CheckLinkedCaret() {
    if (_linkedState is not { } state)
      return;

    if (this.LinkedSlotAtSelection() is { } slot) {
      state.Primary = slot;
      return;
    }

    if (state.Snippet)
      this.EndLinkedEdit();
    else
      this.CommitLinkedEdit();
  }

  /// <summary>An edit the session did not make ends it, keeping the text.</summary>
  private void LinkedTextChanged() {
    if (_linkedState is { Applying: false })
      this.EndLinkedEdit();
  }

  // --- Snippets ------------------------------------------------------------------------------

  internal readonly record struct SnippetStop(int Number, int Offset, int Length);

  /// <summary>Reads a snippet's tab stops; a mirror without a default takes its number's first default.</summary>
  internal static (string Text, List<SnippetStop> Stops) ParseSnippet(string snippet) {
    var parts = new List<(string Text, int Number)>(); // Number < 0: literal text
    var literal = new StringBuilder();
    var defaults = new Dictionary<int, string>();
    for (var i = 0; i < snippet.Length; ++i) {
      var c = snippet[i];
      if (c == '\\' && i + 1 < snippet.Length && snippet[i + 1] is '$' or '}' or '\\') {
        literal.Append(snippet[++i]);
        continue;
      }

      if (c != '$' || i + 1 >= snippet.Length) {
        literal.Append(c);
        continue;
      }

      var j = i + 1;
      var braced = snippet[j] == '{';
      if (braced)
        ++j;

      var digits = j;
      while (j < snippet.Length && char.IsAsciiDigit(snippet[j]))
        ++j;

      if (j == digits || !int.TryParse(snippet.AsSpan(digits, j - digits), out var number)) {
        literal.Append(c);
        continue;
      }

      var value = string.Empty;
      if (braced) {
        if (j < snippet.Length && snippet[j] == ':') {
          var text = new StringBuilder();
          for (++j; j < snippet.Length && snippet[j] != '}'; ++j)
            if (snippet[j] == '\\' && j + 1 < snippet.Length && snippet[j + 1] is '$' or '}' or '\\')
              text.Append(snippet[++j]);
            else
              text.Append(snippet[j]);

          value = text.ToString();
        }

        if (j >= snippet.Length || snippet[j] != '}') {
          literal.Append(snippet, i, j - i); // unterminated: literal text
          i = j - 1;
          continue;
        }

        ++j;
      }

      if (literal.Length > 0) {
        parts.Add((literal.ToString(), -1));
        literal.Clear();
      }

      if (value.Length > 0)
        defaults.TryAdd(number, value);

      parts.Add((value, number));
      i = j - 1;
    }

    if (literal.Length > 0)
      parts.Add((literal.ToString(), -1));

    var result = new StringBuilder();
    var stops = new List<SnippetStop>();
    foreach (var (text, number) in parts) {
      if (number < 0) {
        result.Append(text);
        continue;
      }

      var value = number == 0 ? string.Empty : defaults.GetValueOrDefault(number, text) ?? text;
      stops.Add(new(number, result.Length, value.Length));
      result.Append(value);
    }

    return (result.ToString(), stops);
  }

  // --- Painting ------------------------------------------------------------------------------

  /// <summary>Whether the character at <paramref name="offset"/> is not hidden in folded text.</summary>
  private bool OffsetShown(int offset) => _foldState is not { Sections.Count: > 0 } || this.HidingSection(offset) is null;

  /// <summary>Outlines the current group's ranges (red where marked invalid) and, for a linked edit, draws the hint after the primary's line.</summary>
  private void PaintLinkedRanges(IGraphics g, ITheme theme, int lineHeight) {
    if (_linkedState is not { } state)
      return;

    var textLeft = this.TextLeft;
    foreach (var slot in state.Slots) {
      if (slot.Group != state.Group)
        continue;

      var (line, col) = this.PositionOf(slot.Start);
      var (endLine, endCol) = this.PositionOf(slot.End);
      if (!this.OffsetShown(slot.Start))
        continue;

      var left = this.PixelOf(line, col);
      var right = this.PixelOf(line, endLine == line ? endCol : _lines[line].Length);
      if (left.Y < 0 || left.Y >= this.Height || right.X < textLeft)
        continue;

      var color = slot.Invalid ? Color.FromArgb(0xE5, 0x14, 0x00) : theme.Accent;
      g.DrawRectangle(color, new Rectangle(Math.Max(textLeft, left.X - 1), left.Y, Math.Max(2, right.X - left.X + 1), lineHeight - 1));
    }

    if (state.Snippet)
      return;

    var (primaryLine, _) = this.PositionOf(state.Primary.Start);
    if (!this.OffsetShown(state.Primary.Start))
      return;

    var end = this.PixelOf(primaryLine, _lines[primaryLine].Length);
    var x = end.X + (2 * this.CharWidth);
    if (end.Y >= 0 && end.Y < this.Height && x < this.Width)
      g.DrawText(Strings.LinkedEditHint, this.TextFont, theme.DisabledText, new Rectangle(x, end.Y, this.Width - x, lineHeight), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
  }
}
