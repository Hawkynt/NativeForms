using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>What a <see cref="CodeCompletionItem"/> names; <see cref="CodeTextBox"/> draws a small glyph per kind
/// in front of the item.</summary>
public enum CodeCompletionKind {
  /// <summary>Plain text, a word with no further meaning. A list made only of text items shows no glyph column.</summary>
  Text,

  /// <summary>A language keyword.</summary>
  Keyword,

  /// <summary>A code template that expands to more than its name.</summary>
  Snippet,

  /// <summary>A local variable or parameter.</summary>
  Variable,

  /// <summary>A field, or a column of a table.</summary>
  Field,

  /// <summary>A property.</summary>
  Property,

  /// <summary>A method of a type.</summary>
  Method,

  /// <summary>A free function or a stored procedure.</summary>
  Function,

  /// <summary>A constructor.</summary>
  Constructor,

  /// <summary>An event.</summary>
  Event,

  /// <summary>A class, or a table.</summary>
  Class,

  /// <summary>A struct or another value type.</summary>
  Struct,

  /// <summary>An interface.</summary>
  Interface,

  /// <summary>An enumeration type.</summary>
  Enum,

  /// <summary>A member of an enumeration.</summary>
  EnumMember,

  /// <summary>A constant.</summary>
  Constant,

  /// <summary>A namespace, module, schema or package.</summary>
  Namespace,
}

/// <summary>
/// One entry of a <see cref="CodeTextBox"/> completion list: the <see cref="Text"/> shown and filtered on, a
/// <see cref="Kind"/> drawn as a glyph (or an own <see cref="Image"/>), a right-aligned <see cref="Detail"/>
/// (a signature or type), <see cref="Documentation"/> shown under the list while the item is selected, and an
/// optional <see cref="InsertText"/> committed in place of <see cref="Text"/>. A string converts to a
/// <see cref="CodeCompletionKind.Text"/> item with nothing else set.
/// </summary>
public sealed class CodeCompletionItem {
  /// <summary>An item of kind <see cref="CodeCompletionKind.Text"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
  public CodeCompletionItem(string text) : this(text, CodeCompletionKind.Text) { }

  /// <summary>An item of the given kind.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
  public CodeCompletionItem(string text, CodeCompletionKind kind) {
    ArgumentNullException.ThrowIfNull(text);
    this.Text = text;
    this.Kind = kind;
  }

  /// <summary>The label shown in the list, and what is inserted when <see cref="InsertText"/> is not set.</summary>
  public string Text { get; }

  /// <summary>What the item names; selects the glyph drawn in front of it.</summary>
  public CodeCompletionKind Kind { get; }

  /// <summary>A short annotation drawn right-aligned in the item's row (a signature, a type, a column type), or
  /// <see langword="null"/>.</summary>
  public string? Detail { get; init; }

  /// <summary>Longer help text, word-wrapped into a strip under the list while the item is selected, or
  /// <see langword="null"/>. Line breaks are kept.</summary>
  public string? Documentation { get; init; }

  /// <summary>The text committed when the item is accepted, replacing the identifier before the caret; may span
  /// lines. <see langword="null"/> commits <see cref="Text"/>.</summary>
  public string? InsertText { get; init; }

  /// <summary>An image drawn instead of the kind's built-in glyph, scaled to the glyph cell, or
  /// <see langword="null"/> for the glyph.</summary>
  public IImage? Image { get; init; }

  /// <summary>
  /// Characters that accept the item when typed while it is selected, and are then typed themselves — <c>.</c>,
  /// <c>(</c> or <c>;</c> after a member name, say — or <see langword="null"/> for none: typing then only refilters.
  /// </summary>
  public string? CommitCharacters { get; init; }

  /// <summary>
  /// Computes what accepting the item changes, or <see langword="null"/> to replace the identifier before the
  /// caret with <see cref="InsertText"/>. The change may edit outside the word (add a <c>using</c>, expand a
  /// signature) and place the caret; it is applied as one undo step if the text is still the one it was asked
  /// for. A provider that fails or answers <see langword="null"/> falls back to <see cref="InsertText"/>.
  /// </summary>
  public Func<CodeCompletionCommitRequest, CancellationToken, ValueTask<CodeCompletionChange?>>? GetChange { get; init; }

  /// <summary>A plain <see cref="CodeCompletionKind.Text"/> item, so a string list works where items are expected.</summary>
  public static implicit operator CodeCompletionItem(string text) => new(text);

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}
