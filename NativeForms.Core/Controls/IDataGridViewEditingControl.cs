namespace Hawkynt.NativeForms;

/// <summary>A control a <see cref="DataGridView"/> hosts while one of its cells edits, as WinForms' interface of that
/// name: <see cref="DataGridView.EditingControl"/> and <see cref="DataGridViewEditingControlShowingEventArgs.Control"/>
/// hand it out.</summary>
public interface IDataGridViewEditingControl {
  /// <summary>The grid whose cell the control edits.</summary>
  DataGridView? EditingControlDataGridView { get; set; }

  /// <summary>The edited value as the control shows it.</summary>
  object? EditingControlFormattedValue { get; set; }

  /// <summary>The model index of the edited cell's row.</summary>
  int EditingControlRowIndex { get; set; }

  /// <summary>Whether the value changed since the edit began.</summary>
  bool EditingControlValueChanged { get; set; }

  /// <summary>The edited value as the control shows it, for the given purpose.</summary>
  /// <param name="context">Why the value is asked for.</param>
  object? GetEditingControlFormattedValue(DataGridViewDataErrorContexts context);

  /// <summary>Readies the control for the edit: selects all its text, or puts the caret at its end.</summary>
  /// <param name="selectAll">Whether to select all.</param>
  void PrepareEditingControlForEdit(bool selectAll);
}
