using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

/// <summary>What a <see cref="CodeAction"/> does; the menu groups actions by it, in this order, and draws its glyph.</summary>
public enum CodeActionKind {
  /// <summary>Fixes a problem, typically one a marker reports.</summary>
  QuickFix,

  /// <summary>Restructures code without changing what it does.</summary>
  Refactor,

  /// <summary>Anything else, such as generating code.</summary>
  Other,
}

/// <summary>What an asynchronous <see cref="CodeTextBox.CodeActionsSource"/> is asked: the actions for a span.</summary>
public sealed class CodeActionsRequest {
  internal CodeActionsRequest(TextSnapshot snapshot, int start, int length) {
    this.Snapshot = snapshot;
    this.Start = start;
    this.Length = length;
  }

  /// <summary>The text when the request was made; safe to read from any thread.</summary>
  public TextSnapshot Snapshot { get; }

  /// <summary>The offset of the selection, or of the caret when nothing is selected.</summary>
  public int Start { get; }

  /// <summary>The selection's length; 0 for a bare caret.</summary>
  public int Length { get; }
}

/// <summary>
/// One entry of the code-action menu: a quick fix or refactoring with a title, a kind, and either the
/// edits it makes (<see cref="GetEdits"/>, asked when the entry is previewed or applied) or nested
/// actions (<see cref="Children"/>, opened as a submenu).
/// </summary>
/// <param name="Title">The text shown in the menu.</param>
/// <param name="Kind">The group the action is listed in and its glyph.</param>
public sealed record CodeAction(string Title, CodeActionKind Kind = CodeActionKind.QuickFix) {
  /// <summary>
  /// Computes the action's edits, with offsets in the text the actions were asked for; applied together
  /// as one undo step. Asked on the UI thread; the result may arrive later. When the text changed
  /// meanwhile, the result is discarded and the actions are asked for again.
  /// </summary>
  public Func<CancellationToken, ValueTask<IReadOnlyList<TextEdit>?>>? GetEdits { get; init; }

  /// <summary>Nested actions, shown as a submenu (Right or Enter opens it, Left goes back).</summary>
  public IReadOnlyList<CodeAction> Children { get; init; } = [];

  /// <summary>
  /// A preview shown beside the menu while the entry is selected: one line per line, a leading <c>-</c>
  /// marks a removed line, <c>+</c> an added one, a space an unchanged one. Without it the preview is computed from <see cref="GetEdits"/>.
  /// </summary>
  public string? Preview { get; init; }
}
