namespace Hawkynt.NativeForms;

/// <summary>
/// The hosted editor of a cell edit, set up and about to take input (<see cref="DataGridView.EditingControlShowing"/>):
/// a handler may subscribe to its events or adjust it before the user types.
/// </summary>
public sealed class DataGridViewEditingControlShowingEventArgs : EventArgs {
  private DataGridViewCellStyle _cellStyle;

  /// <summary>The editor and no style of its own.</summary>
  public DataGridViewEditingControlShowingEventArgs(Control control) : this(control, default) { }

  /// <summary>The editor and the style it takes once the handlers return.</summary>
  public DataGridViewEditingControlShowingEventArgs(Control control, DataGridViewCellStyle cellStyle) {
    this.Control = control;
    _cellStyle = cellStyle;
  }

  /// <summary>The editor: a <see cref="TextBox"/>, <see cref="MaskedTextBox"/>, <see cref="NumericUpDown"/>,
  /// <see cref="DomainUpDown"/> or <see cref="TimePicker"/>, by the column's kind.</summary>
  public Control Control { get; }

  /// <summary>The style the cell inherits. Its set font, colours and alignment reach the editor after the handlers
  /// return, so a handler changes the editor's look by changing this style, as in WinForms.</summary>
  public ref DataGridViewCellStyle CellStyle => ref _cellStyle;
}
