using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Header cells (#715): DataGridViewColumnHeaderCell and DataGridViewRowHeaderCell are views over a column and a row.
// A row header's value and tip are kept with the row item, made only for a row that is given one; its value is
// formatted once when set, so painting it allocates nothing.
public partial class DataGridView {
  private static readonly object _columnHeaderCellChangedEvent = new();
  private static readonly object _rowHeaderCellChangedEvent = new();

  /// <summary>A column took the settings of another header cell assigned to its <see cref="DataGridViewColumn.HeaderCell"/>.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnHeaderCellChanged {
    add => this.AddHandler(_columnHeaderCellChangedEvent, value);
    remove => this.RemoveHandler(_columnHeaderCellChangedEvent, value);
  }

  /// <summary>A row took the settings of another header cell assigned to its <see cref="DataGridViewRow.HeaderCell"/>.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? RowHeaderCellChanged {
    add => this.AddHandler(_rowHeaderCellChangedEvent, value);
    remove => this.RemoveHandler(_rowHeaderCellChangedEvent, value);
  }

  internal void OnColumnHeaderCellChanged(DataGridViewColumn column) {
    this.Invalidate();
    if (this.GetHandler(_columnHeaderCellChangedEvent) is EventHandler<DataGridViewColumnEventArgs> handler)
      handler(this, new(column));
  }

  /// <summary>The text a row header shows, or <see langword="null"/>; one flag test for a grid whose rows show none.</summary>
  internal string? RowHeaderText(object? item)
      => (_rowState?.AnyHeaderValue ?? false) && this.TryGetRowExtras(item, out var extras) ? extras.HeaderText : null;

  internal object? GetRowHeaderValue(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.HeaderValue;

  internal void SetRowHeaderValue(int rowIndex, object? value) {
    if (Equals(value, this.GetRowHeaderValue(rowIndex)))
      return;

    var extras = this.RowExtrasAt(rowIndex);
    extras.HeaderValue = value;
    extras.HeaderText = value as string ?? value?.ToString();
    this.RowSettings.AnyHeaderValue = true;
    this.Invalidate();
  }

  internal string GetRowHeaderToolTipText(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.HeaderToolTipText ?? string.Empty;

  internal void SetRowHeaderToolTipText(int rowIndex, string? text) {
    text ??= string.Empty;
    if (text == this.GetRowHeaderToolTipText(rowIndex))
      return;

    this.RowExtrasAt(rowIndex).HeaderToolTipText = text;
  }

  internal object? GetRowHeaderTag(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.HeaderTag;

  internal void SetRowHeaderTag(int rowIndex, object? tag) {
    if (tag is null && this.RowExtrasOrNull(rowIndex) is null)
      return;

    this.RowExtrasAt(rowIndex).HeaderTag = tag;
  }

  internal ContextMenuStrip? GetRowHeaderContextMenuStrip(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.HeaderContextMenuStrip;

  internal void SetRowHeaderContextMenuStrip(int rowIndex, ContextMenuStrip? menu) {
    if (ReferenceEquals(menu, this.GetRowHeaderContextMenuStrip(rowIndex)))
      return;

    this.RowExtrasAt(rowIndex).HeaderContextMenuStrip = menu;
  }

  internal DataGridViewCellStyle GetRowHeaderStyle(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.HeaderStyle ?? default;

  internal void SetRowHeaderStyle(int rowIndex, DataGridViewCellStyle style) {
    if (style == this.GetRowHeaderStyle(rowIndex))
      return;

    this.RowExtrasAt(rowIndex).HeaderStyle = style;
    this.RowSettings.AnyHeaderValue = true;
    this.Invalidate();
  }

  /// <summary>A row header's style: its own over <see cref="RowHeaderDefaultCellStyle"/>.</summary>
  private DataGridViewCellStyle RowHeaderStyleOf(object? item)
      => (_rowState?.AnyHeaderValue ?? false) && this.TryGetRowExtras(item, out var extras) && !extras.HeaderStyle.IsEmpty
          ? extras.HeaderStyle.InheritFrom(this.RowHeaderDefaultCellStyle)
          : this.RowHeaderDefaultCellStyle;

  internal DataGridViewRowHeaderCell GetRowViewHeaderCell(int rowIndex) => new(this, rowIndex);

  internal void SetRowViewHeaderCell(int rowIndex, DataGridViewRowHeaderCell cell) {
    ArgumentNullException.ThrowIfNull(cell);
    if (ReferenceEquals(cell.DataGridView, this) && cell.RowIndex == rowIndex)
      return;

    this.SetRowHeaderValue(rowIndex, cell.Value);
    this.SetRowHeaderToolTipText(rowIndex, cell.ToolTipText);
    this.SetRowHeaderTag(rowIndex, cell.Tag);
    this.SetRowHeaderContextMenuStrip(rowIndex, cell.ContextMenuStrip);
    this.SetRowHeaderStyle(rowIndex, cell.Style);
    this.SetRowViewErrorText(rowIndex, cell.ErrorText);
    this.RaiseRowEvent(_rowHeaderCellChangedEvent, rowIndex);
  }

  /// <summary>The tip a row header shows: the row's error text while <see cref="ShowRowErrors"/> is on, else its header's.</summary>
  private string? RowHeaderTooltip(int rowIndex) {
    var item = this.RowItemOrNull(rowIndex);
    if (this.ShowRowErrors && this.MayHaveRowErrors && this.RowErrorText(item, rowIndex) is { Length: > 0 } error)
      return error;

    return this.ToolTipThroughEvent(-1, rowIndex, this.GetRowHeaderToolTipText(rowIndex) is { Length: > 0 } tip ? tip : null);
  }

  /// <summary>Paints a row header's value after its marker zone, in the row header style's font and colour.</summary>
  private void PaintRowHeaderText(IGraphics g, ITheme theme, string text, Rectangle cell, in DataGridViewCellStyle style) {
    var left = cell.Width >= _MarkerLeft + 12 ? _MarkerLeft + 4 + _CellPadding : _CellPadding;
    var bounds = new Rectangle(cell.X + left, cell.Y, cell.Width - left - _CellPadding, cell.Height);
    if (bounds.Width <= 0)
      return;

    var color = this.EnableHeadersVisualStyles || style.ForeColor.IsEmpty ? theme.HeaderText : style.ForeColor;
    g.DrawText(text, style.Font ?? this.Font, color, bounds, style.Alignment ?? ContentAlignment.MiddleLeft);
  }
}
