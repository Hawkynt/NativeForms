namespace Hawkynt.NativeForms;

/// <summary>
/// The hosted editor of a cell edit, set up and about to take input (<see cref="DataGridView.EditingControlShowing"/>):
/// a handler may subscribe to its events or adjust it before the user types.
/// </summary>
public sealed class DataGridViewEditingControlShowingEventArgs(Control control) : EventArgs {
  /// <summary>The editor: a <see cref="TextBox"/>, <see cref="MaskedTextBox"/>, <see cref="NumericUpDown"/>,
  /// <see cref="DomainUpDown"/> or <see cref="TimePicker"/>, by the column's kind.</summary>
  public Control Control { get; } = control;
}
