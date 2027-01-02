using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

/// <summary>Why a completion list was asked for.</summary>
public enum CompletionTriggerKind {
  /// <summary>Explicitly: Ctrl+Space or <see cref="CodeTextBox.ShowCompletion()"/>.</summary>
  Invoked,

  /// <summary>An identifier character was typed.</summary>
  Typing,

  /// <summary>One of <see cref="CodeTextBox.CompletionTriggerCharacters"/> was typed — a member access, say.</summary>
  TriggerCharacter,
}

/// <summary>What an asynchronous <see cref="CodeTextBox.CompletionSource"/> is asked.</summary>
public sealed class CompletionRequest {
  internal CompletionRequest(TextSnapshot snapshot, int caretOffset, int wordStart, CompletionTriggerKind triggerKind, char triggerCharacter) {
    this.Snapshot = snapshot;
    this.CaretOffset = caretOffset;
    this.WordStart = wordStart;
    this.TriggerKind = triggerKind;
    this.TriggerCharacter = triggerCharacter;
  }

  /// <summary>The text when the request was made; safe to read from any thread.</summary>
  public TextSnapshot Snapshot { get; }

  /// <summary>The caret offset in <see cref="Snapshot"/>.</summary>
  public int CaretOffset { get; }

  /// <summary>Where the identifier before the caret starts — what an accepted item replaces.</summary>
  public int WordStart { get; }

  /// <summary>The identifier prefix before the caret.</summary>
  public string Prefix => this.Snapshot.GetText(this.WordStart, this.CaretOffset - this.WordStart);

  /// <summary>Why the list was asked for.</summary>
  public CompletionTriggerKind TriggerKind { get; }

  /// <summary>The character typed for <see cref="CompletionTriggerKind.Typing"/> and
  /// <see cref="CompletionTriggerKind.TriggerCharacter"/>, else '\0'.</summary>
  public char TriggerCharacter { get; }
}

/// <summary>What a <see cref="CodeTextBox.CompletionSource"/> answers: the items to list, at most eight shown.</summary>
/// <param name="items">The candidates; <see langword="null"/> entries are skipped, an empty list closes the drop-down.</param>
public sealed class CompletionResult(IReadOnlyList<CodeCompletionItem?> items) {
  /// <summary>No candidates — closes the drop-down.</summary>
  public static CompletionResult Empty { get; } = new([]);

  /// <summary>The candidates.</summary>
  public IReadOnlyList<CodeCompletionItem?> Items { get; } = items ?? [];
}

/// <summary>What an asynchronous <see cref="CodeTextBox.SemanticRangesSource"/> is asked: colour the
/// given range of the snapshot.</summary>
public sealed class SemanticRangesRequest {
  internal SemanticRangesRequest(TextSnapshot snapshot, int startOffset, int length) {
    this.Snapshot = snapshot;
    this.StartOffset = startOffset;
    this.Length = length;
  }

  /// <summary>The text when the request was made; safe to read from any thread.</summary>
  public TextSnapshot Snapshot { get; }

  /// <summary>The start of the range to colour — the visible lines and a page around them.</summary>
  public int StartOffset { get; }

  /// <summary>The length of the range to colour.</summary>
  public int Length { get; }
}

/// <summary>What an asynchronous <see cref="CodeTextBox.HoverSource"/> is asked: the content for the
/// character the pointer rests on.</summary>
public sealed class HoverRequest {
  internal HoverRequest(TextSnapshot snapshot, int offset) {
    this.Snapshot = snapshot;
    this.Offset = offset;
  }

  /// <summary>The text when the pointer came to rest.</summary>
  public TextSnapshot Snapshot { get; }

  /// <summary>The offset of the character under the pointer.</summary>
  public int Offset { get; }
}

/// <summary>What a <see cref="CodeCompletionItem.GetChange"/> is asked when its item is accepted.</summary>
public sealed class CodeCompletionCommitRequest {
  internal CodeCompletionCommitRequest(TextSnapshot snapshot, int wordStart, int caretOffset, char commitCharacter) {
    this.Snapshot = snapshot;
    this.WordStart = wordStart;
    this.CaretOffset = caretOffset;
    this.CommitCharacter = commitCharacter;
  }

  /// <summary>The text when the item was accepted; safe to read from any thread.</summary>
  public TextSnapshot Snapshot { get; }

  /// <summary>Where the identifier the item replaces starts.</summary>
  public int WordStart { get; }

  /// <summary>The caret offset in <see cref="Snapshot"/>, the end of that identifier.</summary>
  public int CaretOffset { get; }

  /// <summary>The commit character typed to accept the item, or <c>'\0'</c> for Enter, Tab or a click.</summary>
  public char CommitCharacter { get; }
}

/// <summary>What accepting a completion item changes: an answer of <see cref="CodeCompletionItem.GetChange"/>.</summary>
/// <param name="edits">Replacements in the text the item was accepted in; they must not overlap.</param>
/// <param name="caretOffset">Where the caret goes, as an offset in the text after the edits; <see langword="null"/> puts it after the last edit.</param>
/// <param name="includesCommitCharacter">Whether the edits already contain the commit character, so it is not typed after them.</param>
public sealed class CodeCompletionChange(IReadOnlyList<TextEdit> edits, int? caretOffset = null, bool includesCommitCharacter = false) {
  /// <summary>Replacements in the text the item was accepted in.</summary>
  public IReadOnlyList<TextEdit> Edits { get; } = edits ?? [];

  /// <summary>Where the caret goes, as an offset in the text after the edits, or <see langword="null"/> for after the last edit.</summary>
  public int? CaretOffset { get; } = caretOffset;

  /// <summary>Whether the edits already contain the commit character.</summary>
  public bool IncludesCommitCharacter { get; } = includesCommitCharacter;
}
