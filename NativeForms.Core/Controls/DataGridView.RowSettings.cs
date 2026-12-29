namespace Hawkynt.NativeForms;

/// <summary>
/// A row's own settings (#449), as its <see cref="DataGridViewRow"/> view reads and writes them: kept per row item in
/// the row state, so they follow the item through sorting and go with it when it is removed, and made only for a
/// row that is given one. The grid keeps no row objects.
/// </summary>
public partial class DataGridView {
  private const string _NoRowItemMessage = "The row has no item to keep its settings with: a virtual row the source did not supply.";

  /// <summary>One row's own settings.</summary>
  private sealed class RowExtras {
    public int Height = -1; // -1: none of its own
    public int MinimumHeight = -1; // -1: the grid's smallest height
    public bool Hidden;
    public bool ReadOnly;
    public DataGridViewTriState Resizable;
    public string? ErrorText;
    public object? Tag;
    public DataGridViewCellStyle Style;
    public ContextMenuStrip? ContextMenuStrip;
    public Dictionary<DataGridViewColumn, CellExtras>? Cells;
    public object? HeaderValue;
    public string? HeaderText;
    public string? HeaderToolTipText;
    public object? HeaderTag;
    public ContextMenuStrip? HeaderContextMenuStrip;
    public DataGridViewCellStyle HeaderStyle;
  }

  /// <summary>A row item's own settings, if it has any.</summary>
  private bool TryGetRowExtras(object? item, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out RowExtras? extras) {
    extras = null;
    return item is not null && _rowState?.Extras is { } table && table.TryGetValue(item, out extras);
  }

  /// <summary>A row item's own settings, made on first use.</summary>
  private RowExtras RowExtrasFor(object item) => (this.RowSettings.Extras ??= new()).GetValue(item, static _ => new());

  /// <summary>The settings of the row at a row index, made on first use: the new row keeps its own until it becomes a
  /// row, as WinForms' does (<c>foreach (DataGridViewRow row in grid.Rows)</c> visits it too); throws for a virtual row
  /// without an item.</summary>
  private RowExtras RowExtrasAt(int rowIndex)
    => this.RowItemOrNull(rowIndex) is { } item ? this.RowExtrasFor(item)
        : this.IsNewRow(rowIndex) ? this.RowSettings.NewRowExtras ??= new()
        : throw new InvalidOperationException(_NoRowItemMessage);

  /// <summary>The settings of the row at a row index, if it has any.</summary>
  private RowExtras? RowExtrasOrNull(int rowIndex)
    => this.RowItemOrNull(rowIndex) is { } item ? this.TryGetRowExtras(item, out var extras) ? extras : null
        : this.IsNewRow(rowIndex) ? _rowState?.NewRowExtras : null;

  /// <summary>The new row became the row of <paramref name="item"/>: the settings it was given go with it.</summary>
  private void HandNewRowSettingsTo(object item) {
    if (_rowState is not { NewRowExtras: { } extras } state)
      return;

    state.NewRowExtras = null;
    (state.Extras ??= new()).AddOrUpdate(item, extras);
  }

  /// <summary>The rows' heights, visibility or own error glyphs changed: lay out and paint again.</summary>
  private protected void OnRowLayoutChanged() {
    this.ClampScroll();
    this.Invalidate();
    this.SyncEditorToScroll();
  }

  private bool IsRowHiddenByItsSetting(object? item)
      => (_rowState?.AnyHidden ?? false) && this.TryGetRowExtras(item, out var extras) && extras.Hidden;

  private bool IsRowReadOnly(object? item)
      => (_rowState?.AnyReadOnly ?? false) && this.TryGetRowExtras(item, out var extras) && extras.ReadOnly;

  private string? OwnRowErrorText(object? item)
      => (_rowState?.AnyErrorText ?? false) && this.TryGetRowExtras(item, out var extras) && !string.IsNullOrEmpty(extras.ErrorText) ? extras.ErrorText : null;

  /// <summary>Whether the user may drag the row's edge: its own <see cref="DataGridViewRow.Resizable"/>, else
  /// <see cref="AllowUserToResizeRows"/>.</summary>
  private bool IsRowResizable(object? item)
      => this.TryGetRowExtras(item, out var extras) && extras.Resizable != DataGridViewTriState.NotSet
          ? extras.Resizable == DataGridViewTriState.True
          : this.AllowUserToResizeRows;

  internal int GetRowViewHeight(int rowIndex)
      => this.RowItemOrNull(rowIndex) is { } item ? this.CellsHeightFor(item, rowIndex) : this.RowHeight;

  internal void SetRowViewHeight(int rowIndex, int height) {
    var minimum = this.GetRowViewMinimumHeight(rowIndex);
    height = Math.Max(minimum, height);
    if (height == this.GetRowViewHeight(rowIndex) && this.RowExtrasOrNull(rowIndex) is { Height: >= 0 })
      return;

    if (this.PushRowHeight(rowIndex, height, minimum)) {
      this.OnRowLayoutChanged();
      this.ReportRowHeightChanged(rowIndex);
      return;
    }

    var extras = this.RowExtrasAt(rowIndex);
    if (extras.Height == height)
      return;

    extras.Height = height;
    this.OnRowLayoutChanged();
    this.ReportRowHeightChanged(rowIndex);
  }

  internal bool GetRowViewVisible(int rowIndex) => !(this.RowExtrasOrNull(rowIndex)?.Hidden ?? false);

  internal void SetRowViewVisible(int rowIndex, bool visible) {
    if (visible == this.GetRowViewVisible(rowIndex))
      return;

    this.RowExtrasAt(rowIndex).Hidden = !visible;
    if (!visible)
      this.RowSettings.AnyHidden = true;
    this.OnRowLayoutChanged();
    this.ReportRowStateChanged(rowIndex, DataGridViewElementStates.Visible);
  }

  /// <summary>How many leading display rows are frozen: they stay under the column headers while the others scroll.</summary>
  private int FrozenRowCount => _rowState is { FrozenRows: > 0 and var frozen } ? Math.Min(frozen, this.RowSourceCount) : 0;

  /// <summary>The height the frozen rows take below the column headers.</summary>
  private int FrozenRowsHeight {
    get {
      var height = 0;
      for (int display = 0, frozen = this.FrozenRowCount; display < frozen; ++display) {
        var modelIndex = this.ToModelIndex(display);
        if (!this.TryGetRowItem(modelIndex, out var item))
          break;
        if (!this.IsRowHidden(item))
          height += this.GetRowHeightFor(item, modelIndex);
      }

      return height;
    }
  }

  internal bool GetRowViewFrozen(int rowIndex) => this.ToDisplayIndex(rowIndex) is var display and >= 0 && display < this.FrozenRowCount;

  /// <summary>Freezes the row and every row above it, or thaws it and every row below it, as in WinForms.</summary>
  internal void SetRowViewFrozen(int rowIndex, bool frozen) {
    if (frozen == this.GetRowViewFrozen(rowIndex) || this.ToDisplayIndex(rowIndex) is not (>= 0 and var display))
      return;

    var before = this.FrozenRowCount;
    this.RowSettings.FrozenRows = frozen ? display + 1 : display;
    this.ClampScroll();
    this.Invalidate();
    this.SyncEditorToScroll();
    this.ReportFrozenRowsChanged(before, this.FrozenRowCount);
  }

  internal bool GetRowViewReadOnly(int rowIndex) => this.ReadOnly || (this.RowExtrasOrNull(rowIndex)?.ReadOnly ?? false);

  internal void SetRowViewReadOnly(int rowIndex, bool readOnly) {
    if (readOnly == (this.RowExtrasOrNull(rowIndex)?.ReadOnly ?? false))
      return;

    this.RowExtrasAt(rowIndex).ReadOnly = readOnly;
    if (readOnly)
      this.RowSettings.AnyReadOnly = true;
    this.Invalidate();
    this.ReportRowStateChanged(rowIndex, DataGridViewElementStates.ReadOnly);
  }

  internal DataGridViewTriState GetRowViewResizable(int rowIndex)
      => this.RowExtrasOrNull(rowIndex)?.Resizable is { } own and not DataGridViewTriState.NotSet ? own
          : this.AllowUserToResizeRows ? DataGridViewTriState.True : DataGridViewTriState.False;

  internal void SetRowViewResizable(int rowIndex, DataGridViewTriState resizable) {
    var extras = this.RowExtrasAt(rowIndex);
    if (extras.Resizable == resizable)
      return;

    extras.Resizable = resizable;
    if (resizable == DataGridViewTriState.True)
      this.RowSettings.AnyResizable = true;
    this.ReportRowStateChanged(rowIndex, DataGridViewElementStates.Resizable);
  }

  internal string GetRowViewErrorText(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.ErrorText ?? string.Empty;

  internal void SetRowViewErrorText(int rowIndex, string? text) {
    text ??= string.Empty;
    if (text == this.GetRowViewErrorText(rowIndex))
      return;

    this.RowExtrasAt(rowIndex).ErrorText = text;
    if (text.Length > 0)
      this.RowSettings.AnyErrorText = true;
    this.Invalidate();
    this.ReportRowErrorTextChanged(rowIndex);
  }

  internal object? GetRowViewTag(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.Tag;

  internal void SetRowViewTag(int rowIndex, object? tag) {
    if (tag is null && this.RowExtrasOrNull(rowIndex) is null)
      return;

    this.RowExtrasAt(rowIndex).Tag = tag;
  }

  /// <summary>A row's style through the chain WinForms' <c>InheritedStyle</c> walks: the row levels, then the grid's style.</summary>
  internal DataGridViewCellStyle GetRowViewInheritedStyle(int rowIndex) => this.InheritedRowLevel(rowIndex).InheritFrom(this.DefaultCellStyle);

  /// <summary>The row level of a row by index, the new row's own style included.</summary>
  private DataGridViewCellStyle InheritedRowLevel(int rowIndex) {
    var item = this.RowItemOrNull(rowIndex);
    var row = this.RowLevelStyle(item, this.IsAlternateModelRow(rowIndex));
    return item is null && this.RowExtrasOrNull(rowIndex) is { Style.IsEmpty: false } own ? own.Style.InheritFrom(row) : row;
  }

  internal DataGridViewCellStyle GetRowViewStyle(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.Style ?? default;

  internal void SetRowViewStyle(int rowIndex, DataGridViewCellStyle style) {
    if (style.Equals(this.GetRowViewStyle(rowIndex)))
      return;

    this.RowExtrasAt(rowIndex).Style = style;
    if (!style.IsEmpty)
      this.RowSettings.AnyStyle = true;
    this.InvalidateDisplayText(rowIndex);
    this.Invalidate();
    this.ReportRowDefaultCellStyleChanged(rowIndex);
  }
}
