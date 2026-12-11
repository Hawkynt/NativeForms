namespace Hawkynt.NativeForms;

/// <summary>
/// One caret of a <see cref="CodeTextBox"/> with its selection: the <see cref="Anchor"/> where the
/// selection started and the <see cref="Caret"/> where it ends, both document offsets. In a rectangular
/// (column) selection a line shorter than the rectangle has its anchor or caret in <i>virtual space</i>:
/// at the line's end plus <see cref="AnchorVirtual"/> / <see cref="CaretVirtual"/> columns; typing there
/// pads the line with spaces first.
/// </summary>
/// <param name="Anchor">The offset where the selection started.</param>
/// <param name="Caret">The offset of the caret.</param>
/// <param name="AnchorVirtual">Columns past the end of the anchor's line.</param>
/// <param name="CaretVirtual">Columns past the end of the caret's line.</param>
public readonly record struct CaretSelection(int Anchor, int Caret, int AnchorVirtual = 0, int CaretVirtual = 0) {
  /// <summary>A caret at <paramref name="offset"/> with nothing selected.</summary>
  public CaretSelection(int offset) : this(offset, offset) { }

  /// <summary>The lower end of the selection.</summary>
  public int Start => Math.Min(this.Anchor, this.Caret);

  /// <summary>The upper end of the selection.</summary>
  public int End => Math.Max(this.Anchor, this.Caret);

  /// <summary>The number of selected characters.</summary>
  public int Length => this.End - this.Start;

  /// <summary>Whether nothing is selected (virtual space aside).</summary>
  public bool IsEmpty => this.Anchor == this.Caret;
}

/// <summary>One replacement for <see cref="CodeTextBox.ApplyEdits"/>: <paramref name="Length"/> characters
/// at <paramref name="Offset"/> (in the text before any of the batch is applied) become <paramref name="NewText"/>.</summary>
/// <param name="Offset">Where the replaced text starts.</param>
/// <param name="Length">How many characters are replaced; 0 inserts.</param>
/// <param name="NewText">The replacement; empty deletes.</param>
public readonly record struct TextEdit(int Offset, int Length, string NewText);
