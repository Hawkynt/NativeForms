using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The parts of WinForms' default look that are behaviour as much as paint (#607): the new row at the
// bottom and the first cell made current when the grid appears.
public partial class DataGridView {
  /// <summary>Whether realizing the grid makes its first cell current, as WinForms does. On by default; the
  /// tests of behaviour that predates it (#607) switch it off to start without a current row.</summary>
  internal bool MakesFirstCellCurrent { get; set; } = true;

  /// <summary>
  /// Whether an empty row marked with a star follows the last row, as WinForms shows it while users may add
  /// rows. Defaults to <see langword="true"/>. It shows while the grid is unbound, bound to an
  /// <see cref="IBindingList"/> that allows new items or has a <see cref="NewItemFactory"/>, and never while <see cref="ReadOnly"/> or in
  /// <see cref="VirtualMode"/>.
  /// </summary>
  /// <remarks>The new row can be made current (by the pointer, the arrow keys or
  /// <see cref="SelectedRowIndex"/>) and has no item until an edit begins in it: that adds the item
  /// <see cref="NewItemFactory"/> makes (an unbound grid without one gets one cell value per column),
  /// raising <see cref="DefaultValuesNeeded"/> and <see cref="UserAddedRow"/>.</remarks>
  public bool AllowUserToAddRows {
    get => field;
    set {
      if (value == field)
        return;
      field = value;
      if (!this.ShowsNewRow && _selectedRowIndex >= this.RowSourceCount)
        _selectedRowIndex = this.RowSourceCount - 1;
      this.ClampScroll();
      this.Invalidate();
      this.RaiseChanged(_allowUserToAddRowsChangedEvent);
    }
  } = true;

  /// <summary>The row index of the new row — one past the last item — or -1 while no new row shows.</summary>
  public int NewRowIndex => this.ShowsNewRow ? this.RowSourceCount : -1;

  /// <summary>Whether the new row follows the rows.</summary>
  private bool ShowsNewRow
      => this.AllowUserToAddRows && !this.ReadOnly
          && (this.VirtualMode
              ? this.ShowsVirtualNewRow
              : this.NewItemFactory is not null || this.DataSource is null || this.DataSource is IBindingList { AllowNew: true });

  /// <summary>The rows the grid shows and scrolls through: the items plus the new row.</summary>
  private int DisplayRowCount => this.RowSourceCount + (this.ShowsNewRow ? 1 : 0);

  /// <summary>The theme <see cref="_defaultRowHeight"/> was measured for, so a theme change measures again.</summary>
  private ITheme? _defaultRowHeightTheme;

  /// <summary>The measured default row height, valid while the theme is <see cref="_defaultRowHeightTheme"/>.</summary>
  private int _defaultRowHeight;

  /// <summary>
  /// WinForms' default row height: a line of the default font plus 9 pixels (<c>DataGridViewRow</c> uses
  /// <c>Control.DefaultFont.Height + 9</c>), measured once per theme; the theme row height while the grid
  /// has no backend to measure with. Read on the paint path, so the measurement is cached.
  /// </summary>
  private int DefaultRowHeight {
    get {
      var theme = this.Theme;
      if (this.Backend is not { } backend)
        return theme.RowHeight;

      if (!ReferenceEquals(theme, _defaultRowHeightTheme)) {
        _defaultRowHeight = Math.Max(1, backend.MeasureText("Ag", theme.DefaultFont).Height + 9);
        _defaultRowHeightTheme = theme;
      }

      return _defaultRowHeight;
    }
  }

  /// <summary>Whether a row index is the new row's.</summary>
  private bool IsNewRow(int rowIndex) => rowIndex >= 0 && rowIndex == this.NewRowIndex;

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    this.MakeFirstCellCurrent();
  }

  /// <summary>
  /// Makes the first displayed cell current when no row is, as WinForms does once the grid has a window —
  /// the first item's row, or the new row of an empty grid.
  /// </summary>
  private void MakeFirstCellCurrent() {
    if (!this.MakesFirstCellCurrent || _selectedRowIndex >= 0 || _columns.Count == 0)
      return;

    this.EnsureSortMap();
    this.EnsureDisplayMap();
    var count = this.RowSourceCount;
    for (var display = 0; display < count; ++display) {
      var modelIndex = this.ToModelIndex(display);
      if (!this.IsRowNavigable(modelIndex))
        continue;

      _currentColumnIndex = _displayMap![0];
      this.SelectedRowIndex = modelIndex;
      return;
    }

    if (this.ShowsNewRow) {
      _currentColumnIndex = _displayMap![0];
      this.SelectedRowIndex = this.NewRowIndex;
    }
  }

  /// <summary>Paints the new row at <paramref name="y"/>: empty cells across the columns, highlighted like
  /// any current row, and its bottom line — those of the <paramref name="parts"/> a row paint handler left in.</summary>
  private int PaintNewRow(IGraphics g, ITheme theme, int y, in DataGridViewCellStyle gridDefault, Color fieldBack, DataGridViewPaintParts parts = DataGridViewPaintParts.All) {
    var rowHeight = this.RowHeight;
    var current = _selectedRowIndex >= 0 && _selectedRowIndex == this.NewRowIndex;
    var map = _displayMap!;
    var x = this.ContentLeft;
    var passedFrozen = false;
    var frozenEdge = x + this.FrozenWidth;
    var selection = gridDefault.SelectionBackColor.IsEmpty ? theme.SelectionBackground : gridDefault.SelectionBackColor;
    for (var d = 0; d < map.Length; ++d) {
      var column = _columns[map[d]];
      var left = x;
      if (!passedFrozen && !column.Frozen) {
        passedFrozen = true;
        x -= this.HorizontalOffset;
        left = x;
      }

      var cell = new Rectangle(left, y, column.Width, rowHeight);
      if (!column.Frozen && cell.Left < frozenEdge)
        cell = Rectangle.FromLTRB(frozenEdge, cell.Top, cell.Right, cell.Bottom);
      if (cell.Width > 0 && (parts & DataGridViewPaintParts.Background) != 0) {
        var highlighted = current && (this.SelectionMode == DataGridViewSelectionMode.FullRowSelect || map[d] == Math.Min(_currentColumnIndex, _columns.Count - 1));
        g.FillRectangle(highlighted ? selection : fieldBack, cell);
      }

      x += column.Width;
    }

    if (this.HasHorizontalLines && (parts & DataGridViewPaintParts.Border) != 0)
      this.DrawCellEdge(g, theme, this.ContentLeft, y + rowHeight - 1, this.RowsRight - 1, y + rowHeight - 1, vertical: false, this.CellRelief);
    return rowHeight;
  }

  /// <summary>Paints the new row's header cell: the star, after the current-row marker while the new row is current.</summary>
  private void PaintNewRowHeader(IGraphics g, ITheme theme, Rectangle cell) {
    var visual = this.EnableHeadersVisualStyles;
    var style = this.RowHeaderDefaultCellStyle;
    var marker = visual || style.ForeColor.IsEmpty ? theme.HeaderText : style.ForeColor;
    if (this.IsNewRow(_selectedRowIndex))
      GlyphRenderer.DrawRowMarker(g, marker, MarkerZone(cell));
    GlyphRenderer.DrawNewRowMarker(g, marker, cell with { X = cell.X + _MarkerLeft + 5, Width = 5 });

    this.DrawRowHeaderEdge(g, theme, cell, visual ? DataGridViewHeaderBorderStyle.Single : this.RowHeaderBorderStyle);
  }

  /// <summary>The new row at <paramref name="y"/> as a row paint handler sees it: no item, the grid's own style.</summary>
  private RowPaint NewRowPaint(int y, in DataGridViewCellStyle gridDefault, Color fieldBack)
      => new(null, this.NewRowIndex, new Rectangle(0, y, this.RowsRight, this.RowHeight), this.IsNewRow(_selectedRowIndex), gridDefault, fieldBack);

  /// <summary>Whether a y-coordinate falls in the new row, below the last row.</summary>
  private bool HitTestNewRow(int y) {
    if (!this.ShowsNewRow)
      return false;

    var newRow = this.GetCellBounds(this.NewRowIndex, _displayMap is { Length: > 0 } map ? map[0] : 0);
    return !newRow.IsEmpty && y >= newRow.Top && y < newRow.Bottom;
  }

  /// <summary>The bounds of the current cell on screen, or empty while there is none or it is scrolled away.</summary>
  private Rectangle CurrentCellBounds()
      => _selectedRowIndex < 0 || _columns.Count == 0 ? Rectangle.Empty
          : this.GetCellBounds(_selectedRowIndex, Math.Min(_currentColumnIndex, _columns.Count - 1));

  /// <summary>Where the columns end on screen — the right edge of the cells, before the background.</summary>
  private int RowsRight => Math.Min(this.Width, this.ContentLeft + this.TotalColumnWidth - this.HorizontalOffset);
}
