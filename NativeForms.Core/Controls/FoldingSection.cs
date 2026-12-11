using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

/// <summary>
/// A foldable range of a <see cref="CodeTextBox"/>'s text — a block, a region, a comment — that follows
/// edits. While <see cref="IsFolded"/>, the lines after its start line up to its end line are hidden and
/// the folded text shows as a boxed <see cref="CollapsedText"/>. Sections come from the editor's
/// folding provider (or its built-in fallback); <see cref="CodeTextBox.Foldings"/> lists them.
/// </summary>
public sealed class FoldingSection : TextSegment {
  internal CodeTextBox? _box;

  internal FoldingSection(int startOffset, int length, string collapsedText, bool isDefinition) : base(startOffset, length) {
    this.CollapsedText = collapsedText;
    this.IsDefinition = isDefinition;
  }

  /// <summary>Whether the section is collapsed. Setting it repaints the editor.</summary>
  public bool IsFolded {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _box?.OnFoldingChanged(this);
    }
  }

  /// <summary>The placeholder drawn while folded, such as <c>{...}</c>.</summary>
  public string CollapsedText { get; internal set; }

  /// <summary>Whether the section is a definition (a method or a type body) — what
  /// <see cref="CodeTextBox.CollapseToDefinitions"/> folds.</summary>
  public bool IsDefinition { get; internal set; }

  /// <summary>The editor the section belongs to, or <see langword="null"/> once it was removed.</summary>
  public CodeTextBox? Owner => _box;

  /// <summary>Any value the application wants to keep with the section.</summary>
  public object? Tag { get; set; }
}

/// <summary>A foldable range as a folding provider reports it.</summary>
/// <param name="StartOffset">Where the fold starts — usually at the opening brace or the end of the header line.</param>
/// <param name="EndOffset">Where the fold ends — just past the closing brace or the last line of the block.</param>
/// <param name="CollapsedText">The placeholder drawn while folded; <see langword="null"/> draws <c>...</c>.</param>
/// <param name="IsCollapsedByDefault">Whether the section starts folded when a document is loaded.</param>
/// <param name="IsDefinition">Whether the section is a definition body, folded by <see cref="CodeTextBox.CollapseToDefinitions"/>.</param>
public readonly record struct FoldingRange(int StartOffset, int EndOffset, string? CollapsedText = null, bool IsCollapsedByDefault = false, bool IsDefinition = false);

/// <summary>What an asynchronous <see cref="CodeTextBox.FoldingRangesSource"/> is asked: the foldable ranges of a snapshot.</summary>
public sealed class FoldingRangesRequest {
  internal FoldingRangesRequest(TextSnapshot snapshot) => this.Snapshot = snapshot;

  /// <summary>The text when the request was made; safe to read from any thread.</summary>
  public TextSnapshot Snapshot { get; }
}

/// <summary>How a <see cref="CodeTextBox"/> finds foldable ranges when no provider is set.</summary>
public enum CodeFoldingStrategy {
  /// <summary>Every <c>{ … }</c> block spanning lines, outside strings and comments (by the tokenizer's kinds).</summary>
  Braces,

  /// <summary>Every run of lines indented deeper than the line before it.</summary>
  Indentation,

  /// <summary>No folding unless a provider is set.</summary>
  None,
}
