namespace Hawkynt.NativeForms;

/// <summary>
/// A row of a <see cref="DataGridView"/> as <see cref="DataGridView.Rows"/> and <see cref="DataGridView.SelectedRows"/>
/// hand it out: a view over the row item at <see cref="Index"/>, made when it is read. The grid keeps no row objects,
/// so two views of the same row are equal rather than the same object; the row's own settings (<see cref="Height"/>,
/// <see cref="Visible"/>, <see cref="Tag"/>, …) are kept with its item and need one (the new row has none).
/// </summary>
public sealed partial class DataGridViewRow : IEquatable<DataGridViewRow> {
  private DataGridViewCellCollection? _cells;

  internal DataGridViewRow(DataGridView grid, int index) {
    this.DataGridView = grid;
    this.Index = index;
  }

  /// <summary>The grid the row belongs to.</summary>
  public DataGridView DataGridView { get; }

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int Index { get; }

  /// <summary>The row item, or <see langword="null"/> once the row is gone.</summary>
  public object? DataBoundItem => this.DataGridView.RowItemOrNull(this.Index);

  /// <summary>The row's cells, one per column in <see cref="DataGridView.Columns"/> order.</summary>
  public DataGridViewCellCollection Cells => _cells ??= new(this);

  /// <summary>Whether this is the new row below the last item.</summary>
  public bool IsNewRow => this.Index == this.DataGridView.NewRowIndex;

  /// <summary>
  /// Whether the row is selected as a whole. Setting it selects or deselects the row in
  /// <see cref="DataGridViewSelectionMode.FullRowSelect"/> and <see cref="DataGridViewSelectionMode.RowHeaderSelect"/>
  /// (alongside the others only with <see cref="DataGridView.MultiSelect"/>); selecting it in the other modes
  /// throws <see cref="InvalidOperationException"/>, as in WinForms.
  /// </summary>
  public bool Selected {
    get => this.DataGridView.IsRowSelectedAsWhole(this.Index);
    set => this.DataGridView.SetRowSelected(this.Index, value);
  }

  /// <summary>The row's height in pixels: its own (set here or dragged by the user), else the one the grid gives it
  /// (<see cref="DataGridView.RowHeightSelector"/>, the auto-size mode, <see cref="DataGridView.RowHeight"/>). Setting it
  /// gives the row its own height, at least 4 pixels.</summary>
  public int Height {
    get => this.DataGridView.GetRowViewHeight(this.Index);
    set => this.DataGridView.SetRowViewHeight(this.Index, value);
  }

  /// <summary>Whether the row shows. A hidden row takes no space; <see cref="DataGridView.RowHiddenSelector"/> and the
  /// column filters hide rows as well.</summary>
  public bool Visible {
    get => this.DataGridView.GetRowViewVisible(this.Index);
    set => this.DataGridView.SetRowViewVisible(this.Index, value);
  }

  /// <summary>Whether the row stays under the column headers while the others scroll. Freezing a row freezes every row
  /// above it and thawing it thaws every row below it, as in WinForms; frozen rows are counted in display order.</summary>
  public bool Frozen {
    get => this.DataGridView.GetRowViewFrozen(this.Index);
    set => this.DataGridView.SetRowViewFrozen(this.Index, value);
  }

  /// <summary>Whether the row's cells refuse edits; reads <see langword="true"/> on a <see cref="DataGridView.ReadOnly"/>
  /// grid, as in WinForms.</summary>
  public bool ReadOnly {
    get => this.DataGridView.GetRowViewReadOnly(this.Index);
    set => this.DataGridView.SetRowViewReadOnly(this.Index, value);
  }

  /// <summary>Whether the user may drag the row's edge in the row headers: the row's own setting, else
  /// <see cref="DataGridView.AllowUserToResizeRows"/>.</summary>
  public DataGridViewTriState Resizable {
    get => this.DataGridView.GetRowViewResizable(this.Index);
    set => this.DataGridView.SetRowViewResizable(this.Index, value);
  }

  /// <summary>The row's error text, shown as the error glyph in its row header while
  /// <see cref="DataGridView.ShowRowErrors"/> is on; it comes before <see cref="DataGridView.RowErrorTextSelector"/>.</summary>
  public string ErrorText {
    get => this.DataGridView.GetRowViewErrorText(this.Index);
    set => this.DataGridView.SetRowViewErrorText(this.Index, value);
  }

  /// <summary>The row's smallest height, at least 2: <see cref="Height"/> never goes below it, and raising it above the
  /// height raises the height. Kept with the row item; the grid's smallest height, 4 pixels, while unset.</summary>
  public int MinimumHeight {
    get => this.DataGridView.GetRowViewMinimumHeight(this.Index);
    set => this.DataGridView.SetRowViewMinimumHeight(this.Index, value);
  }

  /// <summary>The row's header cell, a view over the row: its <see cref="DataGridViewRowHeaderCell.Value"/> paints in
  /// the row header. Assigning a header cell made on its own takes its settings.</summary>
  public DataGridViewRowHeaderCell HeaderCell {
    get => this.DataGridView.GetRowViewHeaderCell(this.Index);
    set => this.DataGridView.SetRowViewHeaderCell(this.Index, value);
  }

  /// <summary>The menu a right-click on the row opens when its cell gives none: <see cref="DataGridView.RowContextMenuStripNeeded"/>
  /// starts from it, and without one the column's and the grid's menu follow. Kept with the row item.</summary>
  public ContextMenuStrip? ContextMenuStrip {
    get => this.DataGridView.GetRowViewContextMenuStrip(this.Index);
    set => this.DataGridView.SetRowViewContextMenuStrip(this.Index, value);
  }

  /// <summary>Any object the application keeps with the row.</summary>
  public object? Tag {
    get => this.DataGridView.GetRowViewTag(this.Index);
    set => this.DataGridView.SetRowViewTag(this.Index, value);
  }

  /// <summary>The row's own style: the row level of the style chain, over <see cref="DataGridView.RowStyleSelector"/>.
  /// A value: assign a changed copy (<c>row.DefaultCellStyle = row.DefaultCellStyle with { BackColor = c }</c>).</summary>
  public DataGridViewCellStyle DefaultCellStyle {
    get => this.DataGridView.GetRowViewStyle(this.Index);
    set => this.DataGridView.SetRowViewStyle(this.Index, value);
  }

  /// <summary>The style the row's cells start from: its <see cref="DefaultCellStyle"/> over the grid's
  /// <see cref="DataGridView.RowStyleSelector"/>, on an alternating row <see cref="DataGridView.AlternatingRowsDefaultCellStyle"/>,
  /// <see cref="DataGridView.RowsDefaultCellStyle"/> and the grid's <see cref="DataGridView.DefaultCellStyle"/>, as WinForms
  /// resolves it. A member no level sets stays empty: the theme supplies it.</summary>
  public DataGridViewCellStyle InheritedStyle => this.DataGridView.GetRowViewInheritedStyle(this.Index);

  /// <summary>Whether the row shows on screen.</summary>
  public bool Displayed => (this.State & DataGridViewElementStates.Displayed) != 0;

  /// <summary>The row's states: displayed, frozen, read only, resizable, selected, visible.</summary>
  public DataGridViewElementStates State => this.DataGridView.RowStatesOf(this.Index);

  /// <summary>The states of the row at <paramref name="rowIndex"/>.</summary>
  public DataGridViewElementStates GetState(int rowIndex) => this.DataGridView.Rows.GetRowState(rowIndex);

  /// <summary>Whether the row has a style of its own.</summary>
  public bool HasDefaultCellStyle => !this.DefaultCellStyle.IsEmpty;

  /// <summary>The error text the row at <paramref name="rowIndex"/> shows.</summary>
  public string GetErrorText(int rowIndex) => this.DataGridView.Rows[rowIndex].ErrorText;

  /// <summary>The menu a right-click on the row at <paramref name="rowIndex"/> opens without a handler: its own, else the grid's.</summary>
  public ContextMenuStrip? GetContextMenuStrip(int rowIndex) => this.DataGridView.Rows[rowIndex].ContextMenuStrip ?? this.DataGridView.ContextMenuStrip;

  /// <summary>The height the row at <paramref name="rowIndex"/> wants: one line for its header, the tallest wrapped cell
  /// for the cell modes.</summary>
  public int GetPreferredHeight(int rowIndex, DataGridViewAutoSizeRowMode autoSizeRowMode, bool fixedWidth) {
    if (autoSizeRowMode == DataGridViewAutoSizeRowMode.RowHeader)
      return this.DataGridView.RowHeight;

    var height = this.DataGridView.RowHeight;
    for (var i = 0; i < this.DataGridView.Columns.Count; ++i)
      height = Math.Max(height, this.DataGridView.PreferredCellSize(i, rowIndex).Height);
    return height;
  }

  /// <summary>Sets the row's cell values, one per column in order; <see langword="false"/> when there are more values
  /// than columns (the extra ones are left out).</summary>
  public bool SetValues(params object?[] values) {
    ArgumentNullException.ThrowIfNull(values);
    var cells = this.Cells;
    var count = Math.Min(values.Length, cells.Count);
    for (var i = 0; i < count; ++i)
      cells[i].Value = values[i];
    return values.Length <= cells.Count;
  }

  /// <inheritdoc/>
  public bool Equals(DataGridViewRow? other) => other is not null && ReferenceEquals(other.DataGridView, this.DataGridView) && other.Index == this.Index;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is DataGridViewRow other && this.Equals(other);

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(this.DataGridView, this.Index);

  /// <inheritdoc/>
  public override string ToString() => "DataGridViewRow { Index=" + this.Index + " }";
}
