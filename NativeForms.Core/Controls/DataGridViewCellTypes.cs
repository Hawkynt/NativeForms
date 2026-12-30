using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// WinForms' cell classes (#715), as views: the grid hands out the class its column's Kind stands for, so code that casts
// a cell (grid[0, row] as DataGridViewComboBoxCell) or tests its type works. A cell's kind settings are its column's;
// each class reads them from there. Only a combo box cell's Items is the cell's own, as WinForms lets each cell list its
// choices.

/// <summary>A cell of a <see cref="DataGridViewColumnKind.Text"/> or <see cref="DataGridViewColumnKind.MaskedText"/> column.</summary>
public sealed partial class DataGridViewTextBoxCell : DataGridViewCell {
  internal DataGridViewTextBoxCell(DataGridView grid, int columnIndex, int rowIndex) : base(grid, columnIndex, rowIndex) { }

  /// <summary>The most characters the cell's editor takes: the column's <see cref="DataGridViewColumn.MaxInputLength"/>.</summary>
  public int MaxInputLength => this.OwningColumn.MaxInputLength;
}

/// <summary>A cell of a <see cref="DataGridViewColumnKind.Check"/> column.</summary>
public sealed partial class DataGridViewCheckBoxCell : DataGridViewCell {
  internal DataGridViewCheckBoxCell(DataGridView grid, int columnIndex, int rowIndex) : base(grid, columnIndex, rowIndex) { }

  /// <summary>Whether the cell has an indeterminate state: the column's <see cref="DataGridViewColumn.ThreeState"/>.</summary>
  public bool ThreeState => this.OwningColumn.ThreeState;

  /// <summary>The value that stands for checked: the column's <see cref="DataGridViewColumn.TrueValue"/>.</summary>
  public object? TrueValue => this.OwningColumn.TrueValue;

  /// <summary>The value that stands for unchecked: the column's <see cref="DataGridViewColumn.FalseValue"/>.</summary>
  public object? FalseValue => this.OwningColumn.FalseValue;

  /// <summary>The value that stands for indeterminate: the column's <see cref="DataGridViewColumn.IndeterminateValue"/>.</summary>
  public object? IndeterminateValue => this.OwningColumn.IndeterminateValue;
}

/// <summary>A cell of a <see cref="DataGridViewColumnKind.ComboBox"/> column, which can list choices of its own.</summary>
public sealed partial class DataGridViewComboBoxCell : DataGridViewCell {
  internal DataGridViewComboBoxCell(DataGridView grid, int columnIndex, int rowIndex) : base(grid, columnIndex, rowIndex) { }

  /// <summary>
  /// The cell's own choices, empty until code adds to it; while it holds any, the cell offers them instead of the
  /// column's <see cref="DataGridViewColumn.Items"/> or <see cref="DataGridViewColumn.DataSource"/>. Kept with the row
  /// item, so it follows the item through sorting.
  /// </summary>
  /// <exception cref="InvalidOperationException">The cell is the new row's, which has no row item yet.</exception>
  public ObservableList<object?> Items => this.DataGridView.GetCellViewItems(this.ColumnIndex, this.RowIndex);

  /// <summary>The column's <see cref="DataGridViewColumn.DataSource"/>.</summary>
  public object? DataSource => this.OwningColumn.DataSource;

  /// <summary>The column's <see cref="DataGridViewColumn.DisplayMember"/>.</summary>
  public string DisplayMember => this.OwningColumn.DisplayMember;

  /// <summary>The column's <see cref="DataGridViewColumn.ValueMember"/>.</summary>
  public string ValueMember => this.OwningColumn.ValueMember;

  /// <summary>The column's <see cref="DataGridViewColumn.AutoComplete"/>.</summary>
  public bool AutoComplete => this.OwningColumn.AutoComplete;

  /// <summary>The column's <see cref="DataGridViewColumn.DisplayStyle"/>.</summary>
  public DataGridViewComboBoxDisplayStyle DisplayStyle => this.OwningColumn.DisplayStyle;

  /// <summary>The column's <see cref="DataGridViewColumn.DisplayStyleForCurrentCellOnly"/>.</summary>
  public bool DisplayStyleForCurrentCellOnly => this.OwningColumn.DisplayStyleForCurrentCellOnly;

  /// <summary>The column's <see cref="DataGridViewColumn.DropDownWidth"/>.</summary>
  public int DropDownWidth => this.OwningColumn.DropDownWidth;

  /// <summary>The column's <see cref="DataGridViewColumn.MaxDropDownItems"/>.</summary>
  public int MaxDropDownItems => this.OwningColumn.MaxDropDownItems;

  /// <summary>The column's <see cref="DataGridViewColumn.Sorted"/>.</summary>
  public bool Sorted => this.OwningColumn.Sorted;
}

/// <summary>A cell of a <see cref="DataGridViewColumnKind.Button"/> column.</summary>
public sealed partial class DataGridViewButtonCell : DataGridViewCell {
  internal DataGridViewButtonCell(DataGridView grid, int columnIndex, int rowIndex) : base(grid, columnIndex, rowIndex) { }

  /// <summary>Whether the button shows the column's text: the column's <see cref="DataGridViewColumn.UseColumnTextForValue"/>.</summary>
  public bool UseColumnTextForButtonValue => this.OwningColumn.UseColumnTextForValue;
}

/// <summary>A cell of a <see cref="DataGridViewColumnKind.Link"/> column.</summary>
public sealed partial class DataGridViewLinkCell : DataGridViewCell {
  internal DataGridViewLinkCell(DataGridView grid, int columnIndex, int rowIndex) : base(grid, columnIndex, rowIndex) { }

  /// <summary>Whether the link shows the column's text: the column's <see cref="DataGridViewColumn.UseColumnTextForValue"/>.</summary>
  public bool UseColumnTextForLinkValue => this.OwningColumn.UseColumnTextForValue;
}

/// <summary>A cell of an <see cref="DataGridViewColumnKind.Image"/> column.</summary>
public sealed partial class DataGridViewImageCell : DataGridViewCell {
  internal DataGridViewImageCell(DataGridView grid, int columnIndex, int rowIndex) : base(grid, columnIndex, rowIndex) { }

  /// <summary>How the image is laid out: the column's <see cref="DataGridViewColumn.ImageLayout"/>.</summary>
  public DataGridViewImageCellLayout ImageLayout => this.OwningColumn.ImageLayout;

  /// <summary>What the image shows, in words: the column's <see cref="DataGridViewColumn.Description"/>.</summary>
  public string Description => this.OwningColumn.Description;
}
