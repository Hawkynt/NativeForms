namespace Hawkynt.NativeForms;

/// <summary>
/// The text of an edit about to be stored (<see cref="DataGridView.CellParsing"/>). <see cref="Value"/> starts
/// as the edited text; a handler may convert it and set <see cref="ParsingApplied"/>, and the converted value is
/// then stored as it is, through the column's <see cref="DataGridViewColumn.ValueSetter"/> (or its text through
/// <see cref="DataGridViewColumn.TextSetter"/> when the column has none). Without
/// <see cref="ParsingApplied"/> the default conversion runs on whatever <see cref="Value"/> holds. Row indices
/// refer to <see cref="DataGridView.Items"/> (the model order).
/// </summary>
public sealed class DataGridViewCellParsingEventArgs(int rowIndex, int columnIndex, object? value, Type desiredType, DataGridViewCellStyle inheritedCellStyle) : EventArgs {
  private DataGridViewCellStyle _inheritedCellStyle = inheritedCellStyle;

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The value to store: the edited text until a handler converts it.</summary>
  public object? Value { get; set; } = value;

  /// <summary>The type the default conversion produces: the column's setter type.</summary>
  public Type DesiredType { get; } = desiredType;

  /// <summary>The style the cell inherited, whose <see cref="DataGridViewCellStyle.FormatProvider"/> a parser may use.</summary>
  public ref DataGridViewCellStyle InheritedCellStyle => ref _inheritedCellStyle;

  /// <summary>Whether <see cref="Value"/> is already the value to store, so the default conversion does not run.</summary>
  public bool ParsingApplied { get; set; }
}
