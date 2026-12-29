using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The paint events of WinForms' DataGridView (#450): CellPainting for every painted cell, the header cells included,
// RowPrePaint ahead of each row and RowPostPaint once it is painted. Each raise reuses one argument instance kept in the
// editing pipeline's part, so a paint allocates nothing per cell or row; a grid nobody listens to skips all of it.
public partial class DataGridView {
  private static readonly object _cellPaintingEvent = new();
  private static readonly object _rowPrePaintEvent = new();
  private static readonly object _rowPostPaintEvent = new();

  /// <summary>The part a cell or row paints its content for: text, glyphs and images are all foreground here.</summary>
  private const DataGridViewPaintParts _ContentParts = DataGridViewPaintParts.ContentForeground;

  /// <summary>A row as a paint handler may have it painted again: its item, place, selection and row-level style.</summary>
  internal readonly record struct RowPaint(object? Item, int ModelIndex, Rectangle Bounds, bool Selected, DataGridViewCellStyle RowLevel, Color RowFill);

  /// <summary>A cell is about to be painted — a data cell, a column header cell (row -1) or a row header cell (column -1);
  /// a handler may paint it itself and set <see cref="DataGridViewCellPaintingEventArgs.Handled"/>.</summary>
  public event EventHandler<DataGridViewCellPaintingEventArgs>? CellPainting {
    add => this.AddHandler(_cellPaintingEvent, value);
    remove => this.RemoveHandler(_cellPaintingEvent, value);
  }

  /// <summary>A row is about to be painted; a handler may leave parts of it out or paint all of it itself.</summary>
  public event EventHandler<DataGridViewRowPrePaintEventArgs>? RowPrePaint {
    add => this.AddHandler(_rowPrePaintEvent, value);
    remove => this.RemoveHandler(_rowPrePaintEvent, value);
  }

  /// <summary>A row was painted, its cells and its header done; a handler may draw over it.</summary>
  public event EventHandler<DataGridViewRowPostPaintEventArgs>? RowPostPaint {
    add => this.AddHandler(_rowPostPaintEvent, value);
    remove => this.RemoveHandler(_rowPostPaintEvent, value);
  }

  /// <summary>Raises <see cref="CellPainting"/>.</summary>
  protected virtual void OnCellPainting(DataGridViewCellPaintingEventArgs e) => (this.GetHandler(_cellPaintingEvent) as EventHandler<DataGridViewCellPaintingEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="RowPrePaint"/>.</summary>
  protected virtual void OnRowPrePaint(DataGridViewRowPrePaintEventArgs e) => (this.GetHandler(_rowPrePaintEvent) as EventHandler<DataGridViewRowPrePaintEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="RowPostPaint"/>.</summary>
  protected virtual void OnRowPostPaint(DataGridViewRowPostPaintEventArgs e) => (this.GetHandler(_rowPostPaintEvent) as EventHandler<DataGridViewRowPostPaintEventArgs>)?.Invoke(this, e);

  /// <summary>The colour a row shows behind its cells, as <see cref="PaintRowBackground"/> fills it.</summary>
  private Color RowFillOf(ITheme theme, in DataGridViewCellStyle rowLevel, in DataGridViewCellStyle gridDefault, bool selected, Color fieldBack)
      => selected
          ? !rowLevel.SelectionBackColor.IsEmpty ? rowLevel.SelectionBackColor : !gridDefault.SelectionBackColor.IsEmpty ? gridDefault.SelectionBackColor : theme.SelectionBackground
          : rowLevel.BackColor.IsEmpty ? fieldBack : rowLevel.BackColor;

  /// <summary>The field colour rows show where neither they nor the grid's default style set one.</summary>
  private Color FieldBack => this.DefaultCellStyle.BackColor is { IsEmpty: false } back ? back : this.Theme.FieldBackground;

  private DataGridViewElementStates RowStates(bool selected, int modelIndex)
      => DataGridViewElementStates.Displayed | DataGridViewElementStates.Visible
         | (selected ? DataGridViewElementStates.Selected : 0)
         | (this.ToDisplayIndex(modelIndex) < this.FrozenRowCount ? DataGridViewElementStates.Frozen : 0);

  /// <summary>Raises <see cref="RowPrePaint"/> for a row and returns the parts the grid paints of it: none when handled.</summary>
  private DataGridViewPaintParts RaiseRowPrePaint(IGraphics g, in RowPaint row, int displayIndex, bool first, bool last) {
    var e = this.Pipeline.RowPrePaint ??= new(this);
    e.Reset(g, this.Pipeline.PaintClip, row, this.RowStates(row.Selected, row.ModelIndex), first, last);
    this.OnRowPrePaint(e);
    var parts = e.Handled ? DataGridViewPaintParts.None : e.PaintParts;
    e.Row = default;
    return parts;
  }

  /// <summary>Raises <see cref="RowPostPaint"/> for every painted row a <see cref="RowPrePaint"/> handler did not take over.</summary>
  private void RaiseRowPostPaints(IGraphics g, ITheme theme, int header, int height, int count, int rowsRight, in DataGridViewCellStyle gridDefault, Color fieldBack,
      List<DataGridViewPaintParts>? rowParts) {
    var e = this.Pipeline.RowPostPaint ??= new(this);
    var clip = this.Pipeline.PaintClip;
    var ordinal = 0;
    var y = header;
    var display = this.FirstWalkRow;
    while (y < height && display < count) {
      var modelIndex = this.ToModelIndex(display);
      if (!this.TryGetRowItem(modelIndex, out var item))
        break;
      var displayIndex = display;
      display = this.NextWalkRow(display);
      if (this.IsRowHidden(item))
        continue;

      var strip = this.RowStripHeight(item);
      var rowHeight = this.GetRowHeightFor(item, modelIndex) - strip;
      var parts = rowParts is not null && ordinal < rowParts.Count ? rowParts[ordinal] : DataGridViewPaintParts.All;
      if (parts != DataGridViewPaintParts.None) {
        var selected = this.IsRowSelected(modelIndex);
        var rowLevel = this.RowLevelStyle(item, IsAlternateDisplayRow(displayIndex));
        var row = new RowPaint(item, modelIndex, new Rectangle(0, y, rowsRight, rowHeight), selected, rowLevel, this.RowFillOf(theme, rowLevel, gridDefault, selected, fieldBack));
        e.Reset(g, clip, row, this.RowStates(selected, modelIndex), first: ordinal == 0, last: y + rowHeight + strip >= height || (display >= count && !this.ShowsNewRow), parts);
        this.OnRowPostPaint(e);
      }

      ++ordinal;
      y += rowHeight + strip;
    }

    // The new row comes last, as the paint pass put it.
    if (display >= count && this.ShowsNewRow && y < height) {
      var parts = rowParts is not null && ordinal < rowParts.Count ? rowParts[ordinal] : DataGridViewPaintParts.All;
      if (parts != DataGridViewPaintParts.None) {
        var row = this.NewRowPaint(y, gridDefault, fieldBack);
        e.Reset(g, clip, row, this.RowStates(row.Selected, row.ModelIndex), first: ordinal == 0, last: true, parts);
        this.OnRowPostPaint(e);
      }
    }

    e.Row = default;
  }

  /// <summary>Paints parts of a row again for a row paint handler: its background, its cells' content, its grid line.</summary>
  internal void PaintRowParts(IGraphics g, in RowPaint row, Rectangle clip, DataGridViewPaintParts parts) {
    var theme = this.Theme;
    var gridDefault = this.DefaultCellStyle;
    var bounds = row.Bounds;
    g.PushClip(clip);
    if (this.IsNewRow(row.ModelIndex)) {
      // The new row has no cells to paint content of: its background and its line are all there is.
      this.PaintNewRow(g, theme, bounds.Y, gridDefault, this.FieldBack, parts);
      g.PopClip();
      return;
    }

    var rowFill = row.RowFill;
    if ((parts & DataGridViewPaintParts.Background) != 0)
      rowFill = this.PaintRowBackground(g, theme, bounds, row.RowLevel, gridDefault, row.Selected && (parts & DataGridViewPaintParts.SelectionBackground) != 0, Color.Empty, this.FieldBack);

    if ((parts & _ContentParts) != 0) {
      var contentLeft = this.ContentLeft;
      if (this.MergedTextOf(row.Item) is { } mergedText)
        g.DrawText(mergedText, this.Font, theme.ControlText,
            new Rectangle(contentLeft + _CellPadding, bounds.Y, Math.Max(0, bounds.Right - contentLeft - _CellPadding), bounds.Height), ContentAlignment.MiddleLeft);
      else if (this.FrozenWidth is var frozenWidth and > 0) {
        var scrollEdge = contentLeft + frozenWidth;
        g.PushClip(new Rectangle(scrollEdge, bounds.Y, Math.Max(0, this.Width - scrollEdge), bounds.Height));
        this.PaintRowCells(g, theme, row.Item, row.ModelIndex, bounds.Y, bounds.Height, row.Selected, frozen: false, row.RowLevel, rowFill);
        g.PopClip();
        this.PaintRowCells(g, theme, row.Item, row.ModelIndex, bounds.Y, bounds.Height, row.Selected, frozen: true, row.RowLevel, rowFill);
      } else
        this.PaintRowCells(g, theme, row.Item, row.ModelIndex, bounds.Y, bounds.Height, row.Selected, frozen: false, row.RowLevel, rowFill);
    }

    if ((parts & DataGridViewPaintParts.Border) != 0 && this.HasHorizontalLines)
      this.DrawCellEdge(g, theme, 0, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1, vertical: false, this.CellRelief);

    g.PopClip();
  }

  /// <summary>Paints a row's header cell again for a row paint handler.</summary>
  internal void PaintRowHeaderPart(IGraphics g, in RowPaint row) {
    if (!this.ShowRowHeaders)
      return;

    var cell = new Rectangle(0, row.Bounds.Y, this.RowHeaderWidth, row.Bounds.Height);
    if (this.IsNewRow(row.ModelIndex))
      this.PaintNewRowHeader(g, this.Theme, cell);
    else
      this.PaintRowHeaderCell(g, this.Theme, row.Item, row.ModelIndex, cell);
  }

  /// <summary>Draws the focus ring for a row paint handler, when the focused grid's current cell is in the row.</summary>
  internal void PaintRowFocus(IGraphics g, in RowPaint row) {
    if (this.Focused && row.ModelIndex == _selectedRowIndex && this.CurrentCellBounds() is { IsEmpty: false } focusCell)
      GlyphRenderer.DrawFocusRing(g, this.Theme, Rectangle.Inflate(focusCell, -1, -1) with { Width = focusCell.Width - 3, Height = focusCell.Height - 3 });
  }

  /// <summary>Raises <see cref="CellPainting"/> for a data cell, then paints it unless the handler did.</summary>
  private void PaintDataCellThroughEvent(IGraphics g, DataGridViewColumn column, int columnIndex, object? item, int modelIndex, Rectangle bounds,
      bool rowSelected, bool cellSelected, in DataGridViewCellStyle rowLevel, Color rowFill) {
    var own = this.OwnCellStyle(column, item);
    var style = this.PaintStyleOf(column, item, modelIndex, own, rowLevel);
    var state = DataGridViewElementStates.Displayed | DataGridViewElementStates.Visible
                | (rowSelected || cellSelected ? DataGridViewElementStates.Selected : 0)
                | (column.Frozen || this.ToDisplayIndex(modelIndex) < this.FrozenRowCount ? DataGridViewElementStates.Frozen : 0)
                | (this.IsCellReadOnly(item, column) ? DataGridViewElementStates.ReadOnly : 0);
    var e = this.Pipeline.CellPainting ??= new(this);
    e.Reset(g, this.Pipeline.PaintClip, bounds, columnIndex, modelIndex, state, style);
    (e.Column, e.Item, e.OwnStyle, e.RowLevel, e.RowFill, e.CellSelected) = (column, item, own, rowLevel, rowFill, cellSelected);
    this.RaiseCellPainting(e);
  }

  /// <summary>Raises <see cref="CellPainting"/> for a column header cell, then paints it unless the handler did.</summary>
  private void PaintColumnHeaderThroughEvent(IGraphics g, DataGridViewColumn column, int columnIndex, Rectangle bounds, in DataGridViewCellStyle headerStyle) {
    var e = this.Pipeline.CellPainting ??= new(this);
    e.Reset(g, this.Pipeline.PaintClip, bounds, columnIndex, -1, DataGridViewElementStates.Displayed | DataGridViewElementStates.Visible | (column.Frozen ? DataGridViewElementStates.Frozen : 0), headerStyle);
    (e.Column, e.Item, e.CellSelected) = (column, null, false);
    this.RaiseCellPainting(e);
  }

  /// <summary>Raises <see cref="CellPainting"/> for a row header cell, then paints it unless the handler did.</summary>
  private void PaintRowHeaderThroughEvent(IGraphics g, object? item, int modelIndex, Rectangle bounds) {
    var e = this.Pipeline.CellPainting ??= new(this);
    e.Reset(g, this.Pipeline.PaintClip, bounds, -1, modelIndex, this.RowStates(this.IsRowSelected(modelIndex), modelIndex), this.RowHeaderStyleOf(item));
    (e.Column, e.Item, e.CellSelected) = (null, item, false);
    this.RaiseCellPainting(e);
  }

  private void RaiseCellPainting(DataGridViewCellPaintingEventArgs e) {
    this.OnCellPainting(e);
    if (!e.Handled)
      this.PaintCellParts(e, e.CellBounds, e.PaintParts, always: false);

    // Hold no row item past its paint.
    (e.Column, e.Item) = (null, null);
  }

  /// <summary>The value or the shown value of the cell a <see cref="CellPainting"/> handler asks about.</summary>
  internal object? PaintingValue(DataGridViewCellPaintingEventArgs e, bool formatted)
      => e.RowIndex < 0 ? e.Column?.HeaderText
          : e.Column is not { } column ? this.RowHeaderText(e.Item)
          : formatted ? this.GetDisplayText(column, e.Item, e.RowIndex)
          : this.CellValue(column, e.Item);

  /// <summary>
  /// Paints parts of the cell a <see cref="CellPainting"/> raise is about: a data cell's background and content apart,
  /// a header cell whole. <paramref name="always"/> fills the background even where the row's already shows, for a
  /// handler that drew before it asked.
  /// </summary>
  internal void PaintCellParts(DataGridViewCellPaintingEventArgs e, Rectangle clip, DataGridViewPaintParts parts, bool always) {
    if (parts == DataGridViewPaintParts.None)
      return;

    var g = e.Graphics;
    var theme = this.Theme;
    g.PushClip(clip);
    if (e.RowIndex < 0) {
      if (e.Column is { } header)
        this.PaintColumnHeader(g, theme, header, e.CellBounds, e.CellStyle, parts);
    } else if (e.Column is not { } column)
      this.PaintRowHeaderCell(g, theme, e.Item, e.RowIndex, e.CellBounds, parts, ownBackground: always);
    else {
      var background = (parts & (DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground)) != 0;
      var selected = (e.State & DataGridViewElementStates.Selected) != 0 && (!always || (parts & DataGridViewPaintParts.SelectionBackground) != 0);
      var rowFill = e.RowFill;
      var fill = !background ? CellFill.None : always ? CellFill.Always : CellFill.WhereItDiffers;
      if (background && selected && e.CellSelected) {
        // A cell selected on its own lays the selection down first, as PaintSelectedCell does.
        rowFill = this.PaintRowBackground(g, theme, e.CellBounds, e.RowLevel, this.DefaultCellStyle, selected: true, default, default);
        fill = CellFill.WhereItDiffers;
      }

      this.PaintCell(g, theme, column, e.Item, e.RowIndex, e.CellBounds, selected, e.OwnStyle, e.CellStyle, rowFill, fill, withContent: (parts & _ContentParts) != 0);
    }

    g.PopClip();
  }
}
