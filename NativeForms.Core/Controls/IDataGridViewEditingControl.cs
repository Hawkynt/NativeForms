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

  /// <summary>Takes the cell's style: its font, colours and, for text, its alignment.</summary>
  /// <param name="dataGridViewCellStyle">The style the cell edits with.</param>
  void ApplyCellStyleToEditingControl(DataGridViewCellStyle dataGridViewCellStyle);

  /// <summary>Whether the control handles <paramref name="keyData"/> itself rather than the grid.</summary>
  /// <param name="keyData">The key with its modifiers.</param>
  /// <param name="dataGridViewWantsInputKey">Whether the grid would handle it.</param>
  bool EditingControlWantsInputKey(Keys keyData, bool dataGridViewWantsInputKey);

  /// <summary>The cursor over the area around the control within the cell.</summary>
  Cursor EditingPanelCursor { get; }

  /// <summary>Whether a changed value moves the control within its cell: never, since the grid keeps it at the cell's bounds.</summary>
  bool RepositionEditingControlOnValueChange { get; }
}
