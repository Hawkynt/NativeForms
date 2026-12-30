namespace Hawkynt.NativeForms;

/// <summary>
/// A double click on the divider right of a <see cref="DataGridView"/> column header
/// (<see cref="DataGridView.ColumnDividerDoubleClick"/>). Unless a handler sets <see cref="Handled"/>, the column
/// then sizes itself to its contents, as in WinForms.
/// </summary>
public sealed class DataGridViewColumnDividerDoubleClickEventArgs(int columnIndex, MouseButtons button, KeyModifiers modifiers) : EventArgs {
  /// <summary>The column whose right divider was double-clicked.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The button that was pressed.</summary>
  public MouseButtons Button { get; } = button;

  /// <summary>The keyboard modifiers held during the press.</summary>
  public KeyModifiers Modifiers { get; } = modifiers;

  /// <summary>Whether a handler dealt with the double click, so the column keeps its width.</summary>
  public bool Handled { get; set; }
}
