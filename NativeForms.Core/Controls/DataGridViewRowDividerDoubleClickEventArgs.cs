namespace Hawkynt.NativeForms;

/// <summary>
/// A double click on the divider below a <see cref="DataGridView"/> row header
/// (<see cref="DataGridView.RowDividerDoubleClick"/>). Unless a handler sets <see cref="Handled"/>, the row then
/// sizes itself to its contents, as in WinForms.
/// </summary>
public sealed class DataGridViewRowDividerDoubleClickEventArgs(int rowIndex, MouseButtons button, KeyModifiers modifiers) : EventArgs {
  /// <summary>The row whose bottom divider was double-clicked.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The button that was pressed.</summary>
  public MouseButtons Button { get; } = button;

  /// <summary>The keyboard modifiers held during the press.</summary>
  public KeyModifiers Modifiers { get; } = modifiers;

  /// <summary>Whether a handler dealt with the double click, so the row keeps its height.</summary>
  public bool Handled { get; set; }
}
