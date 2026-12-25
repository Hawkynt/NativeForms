namespace Hawkynt.NativeForms;

/// <summary>Whether Ctrl+C copies the <see cref="DataGridView"/> selection, and when the column header texts
/// come with it.</summary>
public enum DataGridViewClipboardCopyMode {
  /// <summary>Nothing is copied; <see cref="DataGridView.GetClipboardContent"/> throws.</summary>
  Disable,

  /// <summary>The header texts come with the cells when the selection takes in whole columns: in
  /// <see cref="DataGridViewSelectionMode.FullColumnSelect"/>, in
  /// <see cref="DataGridViewSelectionMode.ColumnHeaderSelect"/> with a column selected, and in
  /// <see cref="DataGridViewSelectionMode.FullRowSelect"/> with every row selected. The default.</summary>
  EnableWithAutoHeaderText,

  /// <summary>Only the cell texts are copied.</summary>
  EnableWithoutHeaderText,

  /// <summary>The column header texts always lead the copied cells.</summary>
  EnableAlwaysIncludeHeaderText,
}
