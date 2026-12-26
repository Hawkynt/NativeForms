namespace Hawkynt.NativeForms;

/// <summary>
/// A cell of a <see cref="DataGridView"/>: a view over one column of one row item, as the row's
/// <see cref="DataGridViewRow.Cells"/> and <see cref="DataGridView.SelectedCells"/> hand it out. The grid keeps no
/// cell objects, so two views of the same cell are equal rather than the same object. A cell of a column whose
/// <see cref="DataGridViewColumn.Kind"/> WinForms has a cell class for is that class
/// (<see cref="DataGridViewTextBoxCell"/>, <see cref="DataGridViewCheckBoxCell"/>, <see cref="DataGridViewComboBoxCell"/>,
/// <see cref="DataGridViewButtonCell"/>, <see cref="DataGridViewLinkCell"/>, <see cref="DataGridViewImageCell"/>), so
/// <c>grid[0, row] as DataGridViewComboBoxCell</c> works as it does there.
/// </summary>
public class DataGridViewCell : IEquatable<DataGridViewCell> {
  internal DataGridViewCell(DataGridView grid, int columnIndex, int rowIndex) {
    this.DataGridView = grid;
    this.ColumnIndex = columnIndex;
    this.RowIndex = rowIndex;
  }

  /// <summary>The view of a cell, of the cell class its column's kind has.</summary>
  internal static DataGridViewCell For(DataGridView grid, int columnIndex, int rowIndex)
      => grid.Columns[columnIndex].Kind switch {
        DataGridViewColumnKind.Text or DataGridViewColumnKind.MaskedText => new DataGridViewTextBoxCell(grid, columnIndex, rowIndex),
        DataGridViewColumnKind.Check => new DataGridViewCheckBoxCell(grid, columnIndex, rowIndex),
        DataGridViewColumnKind.ComboBox => new DataGridViewComboBoxCell(grid, columnIndex, rowIndex),
        DataGridViewColumnKind.Button => new DataGridViewButtonCell(grid, columnIndex, rowIndex),
        DataGridViewColumnKind.Link => new DataGridViewLinkCell(grid, columnIndex, rowIndex),
        DataGridViewColumnKind.Image => new DataGridViewImageCell(grid, columnIndex, rowIndex),
        _ => new DataGridViewCell(grid, columnIndex, rowIndex),
      };

  /// <summary>The grid the cell belongs to.</summary>
  public DataGridView DataGridView { get; }

  /// <summary>The cell's column index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; }

  /// <summary>The cell's row index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; }

  /// <summary>The column the cell is in.</summary>
  public DataGridViewColumn OwningColumn => this.DataGridView.Columns[this.ColumnIndex];

  /// <summary>The row the cell is in.</summary>
  public DataGridViewRow OwningRow => new(this.DataGridView, this.RowIndex);

  /// <summary>
  /// The cell's value: the column's <see cref="DataGridViewColumn.ValueSelector"/> over the row item. Setting it
  /// stores through the column's <see cref="DataGridViewColumn.ValueSetter"/>, else its
  /// <see cref="DataGridViewColumn.TextSetter"/> with the value's text, else into an unbound <c>object?[]</c> row at
  /// the column's index, and raises <see cref="DataGridView.CellValueChanged"/>; a column with none of them
  /// throws <see cref="NotSupportedException"/>.
  /// </summary>
  public object? Value {
    get => this.DataGridView.GetCellValue(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellValue(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>The text the cell shows (a <see cref="string"/>), through the column's display selectors and
  /// <see cref="DataGridView.CellFormatting"/>.</summary>
  public object? FormattedValue => this.DataGridView.GetCellFormattedValue(this.ColumnIndex, this.RowIndex);

  /// <summary>Whether the cell is selected, through its row, its column or itself.</summary>
  public bool Selected => this.DataGridView.IsCellSelected(this.ColumnIndex, this.RowIndex);

  /// <summary>The cell level of the style chain, kept with the row item: it comes over the column's
  /// <see cref="DataGridViewColumn.CellStyleSelector"/>, the row levels, the column's and the grid's style. Assign a
  /// whole style to change it.</summary>
  public DataGridViewCellStyle Style {
    get => this.DataGridView.GetCellViewStyle(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellViewStyle(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>The style the cell shows: its <see cref="Style"/> over the column's
  /// <see cref="DataGridViewColumn.CellStyleSelector"/>, the row's <see cref="DataGridViewRow.DefaultCellStyle"/>, on an
  /// alternating row <see cref="DataGridView.AlternatingRowsDefaultCellStyle"/>, <see cref="DataGridView.RowsDefaultCellStyle"/>,
  /// the column's and the grid's <see cref="DataGridView.DefaultCellStyle"/>, as WinForms resolves it. A member no level
  /// sets stays empty: the theme supplies it.</summary>
  public DataGridViewCellStyle InheritedStyle => this.DataGridView.GetCellViewInheritedStyle(this.ColumnIndex, this.RowIndex);

  /// <summary>Data of the caller's own, kept with the row item, so it follows the item through sorting.</summary>
  public object? Tag {
    get => this.DataGridView.GetCellViewTag(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellViewTag(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>The menu a right-click on the cell opens: <see cref="DataGridView.CellContextMenuStripNeeded"/> starts from
  /// it, and without one the row's, the column's and the grid's menu follow.</summary>
  public ContextMenuStrip? ContextMenuStrip {
    get => this.DataGridView.GetCellViewContextMenuStrip(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellViewContextMenuStrip(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>The cell's own error text, shown as the error glyph while <see cref="DataGridView.ShowCellErrors"/> is on;
  /// it comes before the column's <see cref="DataGridViewColumn.ErrorTextSelector"/>. Empty for none.</summary>
  public string ErrorText {
    get => this.DataGridView.GetCellViewErrorText(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellViewErrorText(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>The cell's own tip; it comes before the column's <see cref="DataGridViewColumn.TooltipSelector"/>. Empty for
  /// none.</summary>
  public string ToolTipText {
    get => this.DataGridView.GetCellViewToolTipText(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellViewToolTipText(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>Whether the cell refuses edits: its own setting, or a read-only grid, column or row, as in WinForms.
  /// Setting it sets the cell's own.</summary>
  public bool ReadOnly {
    get => this.DataGridView.GetCellViewReadOnly(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellViewReadOnly(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>The type of the control the cell edits in, as WinForms' <c>EditType</c>: the text box editing control for a
  /// text cell, the combo box editing control for a combo box cell, the up-down or time picker for those kinds;
  /// <see langword="null"/> for a cell that edits in a popup, a dialog or not at all.</summary>
  public Type? EditType => this.OwningColumn.Kind switch {
    DataGridViewColumnKind.Text => typeof(DataGridViewTextBoxEditingControl),
    DataGridViewColumnKind.MaskedText => typeof(MaskedTextBox),
    DataGridViewColumnKind.ComboBox => typeof(DataGridViewComboBoxEditingControl),
    DataGridViewColumnKind.NumericUpDown => typeof(NumericUpDown),
    DataGridViewColumnKind.DomainUpDown => typeof(DomainUpDown),
    DataGridViewColumnKind.TimePicker => typeof(TimePicker),
    _ => null,
  };

  /// <summary>Whether this cell edits now.</summary>
  public bool IsInEditMode => this.DataGridView.IsEditingCell(this.ColumnIndex, this.RowIndex);

  /// <inheritdoc/>
  public bool Equals(DataGridViewCell? other)
      => other is not null && ReferenceEquals(other.DataGridView, this.DataGridView) && other.ColumnIndex == this.ColumnIndex && other.RowIndex == this.RowIndex;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is DataGridViewCell other && this.Equals(other);

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(this.DataGridView, this.ColumnIndex, this.RowIndex);

  /// <inheritdoc/>
  public override string ToString() => this.GetType().Name + " { ColumnIndex=" + this.ColumnIndex + ", RowIndex=" + this.RowIndex + " }";
}
