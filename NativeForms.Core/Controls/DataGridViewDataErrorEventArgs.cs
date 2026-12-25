namespace Hawkynt.NativeForms;

/// <summary>
/// A column's setter threw while an edit was stored (<see cref="DataGridView.DataError"/>). With
/// <see cref="Cancel"/> left on the cell stays in edit mode, so the user can correct the value; clearing it
/// ends the edit without storing anything. <see cref="ThrowException"/> rethrows <see cref="Exception"/>
/// instead. Without any handler the exception propagates. Row indices refer to <see cref="DataGridView.Items"/>.
/// </summary>
public sealed class DataGridViewDataErrorEventArgs(Exception? exception, int columnIndex, int rowIndex, DataGridViewDataErrorContexts context) : EventArgs {
  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>What the setter threw.</summary>
  public Exception? Exception { get; } = exception;

  /// <summary>Where it happened.</summary>
  public DataGridViewDataErrorContexts Context { get; } = context;

  /// <summary>Whether the cell stays in edit mode; on by default.</summary>
  public bool Cancel { get; set; } = true;

  /// <summary>Whether the grid rethrows <see cref="Exception"/> after the handlers ran.</summary>
  public bool ThrowException {
    get;
    set {
      if (value && this.Exception is null)
        throw new ArgumentException("There is no exception to throw.", nameof(value));

      field = value;
    }
  }
}
