using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A <see cref="Panel"/> that slices its client area into a <see cref="ColumnCount"/> ×
/// <see cref="RowCount"/> grid and fills each child into its cell minus the child's
/// <see cref="Control.Margin"/>. Tracks are sized by <see cref="ColumnStyles"/>/<see cref="RowStyles"/>
/// (absolute pixels, auto-sized to the largest child, or a percent share of what is left); unstyled
/// tracks share the remaining space equally. Children without an explicit
/// <see cref="SetCellPosition(Control, int, int)"/> auto-place row-major into free cells, spans stretch across
/// neighboring tracks, and <see cref="CellBorderStyle"/> paints the themed grid. When more children
/// come than the grid has cells, <see cref="GrowStyle"/> adds rows or columns, or refuses the child;
/// <see cref="CellPaint"/> lets a caller paint each cell. Layout runs in logical space, so
/// <see cref="Panel.AutoScroll"/> scrolls an overflowing grid.
/// </summary>
/// <remarks>
/// Layout is a single deterministic pass over reused buffers: resolve placements, measure the
/// auto-sized tracks from each child's last externally set size, distribute the rest, position.
/// Children that no free cell can hold keep their bounds untouched.
/// </remarks>
[DesignerCategory("Containers and layout")]
public partial class TableLayoutPanel : Panel, ITableLayoutHost {
  /// <summary>Weight marker for an auto-sized track while measuring.</summary>
  private const float _AutoSizeWeight = -1f;

  /// <summary>Per-child grid assignment: explicit cell (or -1/-1 for auto), spans, measured size.</summary>
  private partial struct Slot {
    public int Column;
    public int Row;
    public int ColumnSpan;
    public int RowSpan;
    public Size Preferred;

    /// <summary>The size the last layout gave the child (<see cref="TableLayoutPanelCellLayout.WindowsForms"/> only).</summary>
    public Size Arranged;
  }

  private readonly Dictionary<Control, Slot> _slots = [];
  private Slot[] _placements = [];
  private int[] _columnWidths = [];
  private int[] _columnOffsets = [];
  private float[] _columnWeights = [];
  private int[] _rowHeights = [];
  private int[] _rowOffsets = [];
  private float[] _rowWeights = [];
  private bool[] _occupied = [];
  private bool _layingOut;

  /// <summary>The tracks the last layout used: <see cref="ColumnCount"/>/<see cref="RowCount"/> plus what
  /// <see cref="GrowStyle"/> added.</summary>
  private int _layoutColumns = 1;
  private int _layoutRows = 1;

  /// <summary>The one <see cref="CellPaint"/> argument instance, rebound per cell; created on the first paint
  /// with a subscriber.</summary>
  private TableLayoutCellPaintEventArgs? _cellPaintArgs;

  /// <summary>Creates a 1×1 grid.</summary>
  public TableLayoutPanel() {
    this.ColumnStyles = new(this);
    this.RowStyles = new(this);
    this.CellLayout = this.DefaultCellLayout;
    this.PerformLayout();
  }

  /// <summary>
  /// How the children get their cells and the tracks their sizes. <see cref="TableLayoutPanelCellLayout.FillCells"/>, the
  /// default, fills a cell with a child that has no <see cref="Control.Anchor"/> or <see cref="Control.Dock"/> of its own,
  /// keeps the cell of a hidden child and shares the space among the tracks without a style.
  /// <see cref="TableLayoutPanelCellLayout.WindowsForms"/> does all of it as Windows Forms does; converted forms use it.
  /// </summary>
  public TableLayoutPanelCellLayout CellLayout {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
    }
  }

  /// <summary>The <see cref="CellLayout"/> a new table of this class starts with. Read by the constructor.</summary>
  protected virtual TableLayoutPanelCellLayout DefaultCellLayout => TableLayoutPanelCellLayout.FillCells;

  /// <summary>
  /// The number of columns; at least one. With <see cref="TableLayoutPanelCellLayout.WindowsForms"/> it starts at zero,
  /// which lets the pinned children say how many there are.
  /// </summary>
  public int ColumnCount {
    get => Counted(_columnCount);
    set => this.SetCount(ref _columnCount, value);
  }

  /// <summary>The number of rows; at least one, or zero with <see cref="TableLayoutPanelCellLayout.WindowsForms"/>, where it starts.</summary>
  public int RowCount {
    get => Counted(_rowCount);
    set => this.SetCount(ref _rowCount, value);
  }

  private int _columnCount;
  private int _rowCount;

  private int Counted(int count) => this.IsWindowsForms ? count : Math.Max(1, count);

  private void SetCount(ref int count, int value) {
    if (this.IsWindowsForms)
      ArgumentOutOfRangeException.ThrowIfNegative(value);
    value = Math.Max(0, value);
    if (count == value)
      return;

    var was = this.Counted(count);
    count = value;
    if (this.Counted(value) != was)
      this.PerformLayout();
  }

  /// <summary>The sizing rules per column, in track order.</summary>
  public TableLayoutStyleCollection<ColumnStyle> ColumnStyles { get; }

  /// <summary>The sizing rules per row, in track order.</summary>
  public TableLayoutStyleCollection<RowStyle> RowStyles { get; }

  /// <summary>
  /// The grid settings as Windows Forms hands them out: a view of this table's counts, styles and cell positions,
  /// created on each read (the settings keep nothing of their own). Assigning another table's settings copies its
  /// grid here: the counts, <see cref="GrowStyle"/>, <see cref="CellBorderStyle"/> and copies of its styles (the
  /// controls stay where they are).
  /// </summary>
  /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
  [DesignerBrowsable(false)]
  public TableLayoutSettings LayoutSettings {
    get => new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (ReferenceEquals(value.Owner, this))
        return;

      this.SuspendLayout();
      try {
        this.CellBorderStyle = value.CellBorderStyle;
        this.GrowStyle = value.GrowStyle;
        this.ColumnCount = value.ColumnCount;
        this.RowCount = value.RowCount;
        this.ColumnStyles.Clear();
        foreach (var style in value.ColumnStyles)
          this.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width) {
            MinimumSize = style.MinimumSize,
            MaximumSize = style.MaximumSize,
            SharedSizeGroup = style.SharedSizeGroup,
          });
        this.RowStyles.Clear();
        foreach (var style in value.RowStyles)
          this.RowStyles.Add(new RowStyle(style.SizeType, style.Height) {
            MinimumSize = style.MinimumSize,
            MaximumSize = style.MaximumSize,
            SharedSizeGroup = style.SharedSizeGroup,
          });
      } finally {
        this.ResumeLayout();
      }
    }
  }

  /// <summary>The grid lines painted between cells; <see cref="TableLayoutPanelCellBorderStyle.Single"/> insets every cell by one pixel per line.</summary>
  public TableLayoutPanelCellBorderStyle CellBorderStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
    }
  } = TableLayoutPanelCellBorderStyle.None;

  /// <summary>
  /// What the table does with a child that no free cell can hold: <see cref="TableLayoutPanelGrowStyle.AddRows"/>
  /// (the default) and <see cref="TableLayoutPanelGrowStyle.AddColumns"/> lay out extra tracks, while
  /// <see cref="ColumnCount"/>/<see cref="RowCount"/> keep the values set, as in WinForms;
  /// <see cref="TableLayoutPanelGrowStyle.FixedSize"/> makes laying out a table too small for its controls throw.
  /// </summary>
  public TableLayoutPanelGrowStyle GrowStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
    }
  } = TableLayoutPanelGrowStyle.AddRows;

  /// <summary>
  /// Raised for every cell while the table paints, after its background and before the grid lines, with the
  /// cell's bounds and coordinates and the paint's graphics. One argument instance is reused for every cell.
  /// </summary>
  public event EventHandler<TableLayoutCellPaintEventArgs>? CellPaint;

  /// <summary>Raises <see cref="CellPaint"/>.</summary>
  protected virtual void OnCellPaint(TableLayoutCellPaintEventArgs e) => this.CellPaint?.Invoke(this, e);

  /// <summary>The child controls, with the Windows Forms <c>Add(control, column, row)</c> overload.</summary>
  public new TableLayoutControlCollection Controls => (TableLayoutControlCollection)base.Controls;

  private protected override ControlCollection CreateControlsInstance() => new TableLayoutControlCollection(this);

  /// <summary>Pins a control to the given cell; auto-placement flows the other children around it.</summary>
  public void SetCellPosition(Control control, int column, int row) {
    ArgumentNullException.ThrowIfNull(control);
    var slot = this.GetSlot(control);
    slot.Column = column;
    slot.Row = row;
    _slots[control] = slot;
    this.PerformLayout();
  }

  /// <summary>Pins a control to the given cell, as <see cref="SetCellPosition(Control, int, int)"/> does.</summary>
  public void SetCellPosition(Control control, TableLayoutPanelCellPosition position) => this.SetCellPosition(control, position.Column, position.Row);

  /// <summary>Pins a control to a column; with no row of its own it takes the first free cell of that column.
  /// -1 lets it auto-place along that axis again.</summary>
  public void SetColumn(Control control, int column) {
    ArgumentNullException.ThrowIfNull(control);
    var slot = this.GetSlot(control);
    slot.Column = Math.Max(-1, column);
    _slots[control] = slot;
    this.PerformLayout();
  }

  /// <summary>Pins a control to a row; with no column of its own it takes the first free cell of that row.
  /// -1 lets it auto-place along that axis again.</summary>
  public void SetRow(Control control, int row) {
    ArgumentNullException.ThrowIfNull(control);
    var slot = this.GetSlot(control);
    slot.Row = Math.Max(-1, row);
    _slots[control] = slot;
    this.PerformLayout();
  }

  /// <summary>The column a control was pinned to, or -1.</summary>
  public int GetColumn(Control control) => this.GetCellPosition(control).Column;

  /// <summary>The row a control was pinned to, or -1.</summary>
  public int GetRow(Control control) => this.GetCellPosition(control).Row;

  /// <summary>The cell a child is laid out in, pinned or auto-placed, or (-1, -1) for a control the table does not place.</summary>
  public TableLayoutPanelCellPosition GetPositionFromControl(Control? control) {
    var children = this.Controls;
    var index = children.Count - 1;
    while (index >= 0 && !ReferenceEquals(children[index], control))
      --index;
    if (index < 0)
      return new(-1, -1);

    this.PlaceChildren(children.Count, out _, out _);
    var placement = _placements[index];
    return placement.Column < 0 ? new(-1, -1) : new(placement.Column, placement.Row);
  }

  /// <summary>The child laid out in the cell at <paramref name="column"/>, <paramref name="row"/> (its span
  /// included), or <see langword="null"/>.</summary>
  public Control? GetControlFromPosition(int column, int row) {
    var children = this.Controls.Count;
    this.PlaceChildren(children, out _, out _);
    for (var i = 0; i < children; ++i) {
      var placement = _placements[i];
      if (placement.Column >= 0 && column >= placement.Column && column < placement.Column + placement.ColumnSpan
          && row >= placement.Row && row < placement.Row + placement.RowSpan)
        return this.Controls[i];
    }

    return null;
  }

  /// <summary>The widths of the columns the last layout used, in pixels.</summary>
  public int[] GetColumnWidths() => this.Tracks(_columnWidths, _layoutColumns);

  /// <summary>The heights of the rows the last layout used, in pixels.</summary>
  public int[] GetRowHeights() => this.Tracks(_rowHeights, _layoutRows);

  // Windows Forms counts the grid line beside a track to it.
  private int[] Tracks(int[] sizes, int count) {
    var tracks = new int[count];
    Array.Copy(sizes, tracks, Math.Min(count, sizes.Length));
    if (this.IsWindowsForms && this.CellBorder is > 0 and var line)
      foreach (ref var track in tracks.AsSpan())
        track += line;
    return tracks;
  }

  /// <summary>The cell a control was pinned to, or (-1, -1) while it auto-places.</summary>
  public TableLayoutPanelCellPosition GetCellPosition(Control control)
      => _slots.TryGetValue(control, out var slot) ? new(slot.Column, slot.Row) : new(-1, -1);

  /// <summary>Stretches a control across the given number of columns.</summary>
  public void SetColumnSpan(Control control, int value) {
    ArgumentNullException.ThrowIfNull(control);
    var slot = this.GetSlot(control);
    slot.ColumnSpan = Math.Max(1, value);
    _slots[control] = slot;
    this.PerformLayout();
  }

  /// <summary>The number of columns the control spans; 1 by default.</summary>
  public int GetColumnSpan(Control control)
      => _slots.TryGetValue(control, out var slot) ? slot.ColumnSpan : 1;

  /// <summary>Stretches a control across the given number of rows.</summary>
  public void SetRowSpan(Control control, int value) {
    ArgumentNullException.ThrowIfNull(control);
    var slot = this.GetSlot(control);
    slot.RowSpan = Math.Max(1, value);
    _slots[control] = slot;
    this.PerformLayout();
  }

  /// <summary>The number of rows the control spans; 1 by default.</summary>
  public int GetRowSpan(Control control)
      => _slots.TryGetValue(control, out var slot) ? slot.RowSpan : 1;

  TableLayoutPanelCellPosition ITableLayoutHost.GetCellPosition(object child) => this.GetCellPosition(FlowLayoutSettings.ControlOf(child));

  void ITableLayoutHost.SetCellPosition(object child, TableLayoutPanelCellPosition cellPosition) => this.SetCellPosition(FlowLayoutSettings.ControlOf(child), cellPosition);

  int ITableLayoutHost.GetColumn(object child) => this.GetColumn(FlowLayoutSettings.ControlOf(child));

  void ITableLayoutHost.SetColumn(object child, int column) => this.SetColumn(FlowLayoutSettings.ControlOf(child), column);

  int ITableLayoutHost.GetRow(object child) => this.GetRow(FlowLayoutSettings.ControlOf(child));

  void ITableLayoutHost.SetRow(object child, int row) => this.SetRow(FlowLayoutSettings.ControlOf(child), row);

  int ITableLayoutHost.GetColumnSpan(object child) => this.GetColumnSpan(FlowLayoutSettings.ControlOf(child));

  void ITableLayoutHost.SetColumnSpan(object child, int value) => this.SetColumnSpan(FlowLayoutSettings.ControlOf(child), value);

  int ITableLayoutHost.GetRowSpan(object child) => this.GetRowSpan(FlowLayoutSettings.ControlOf(child));

  void ITableLayoutHost.SetRowSpan(object child, int value) => this.SetRowSpan(FlowLayoutSettings.ControlOf(child), value);

  /// <summary>
  /// Refuses to lay out a <see cref="TableLayoutPanelGrowStyle.FixedSize"/> table whose visible children take more
  /// cells (spans included) than the grid has, or that holds one pinned beyond it — the check WinForms makes at the
  /// start of the layout pass, so code that adds the controls before it sets the counts works while suspended.
  /// </summary>
  /// <exception cref="ArgumentException">The table is too small for its children and may not grow.</exception>
  private void ThrowIfFull(int columns, int rows, int children) {
    long cells = 0;
    for (var i = 0; i < children; ++i) {
      var child = this.Controls[i];
      if (child.IsLayoutExempt || !child.IsVisibleLocal)
        continue;

      var slot = this.GetSlot(child);
      if (!this.SharesItsCell(i, children))
        cells += (long)slot.ColumnSpan * slot.RowSpan;
      if (slot.Column >= 0 && slot.Row >= 0 && ((long)slot.Column + slot.ColumnSpan > columns || (long)slot.Row + slot.RowSpan > rows))
        throw new ArgumentException($"A control lies outside the table: its GrowStyle is FixedSize and it has {columns} × {rows} cells.");
    }

    if (cells > (long)columns * rows)
      throw new ArgumentException($"The table has no room for its controls: its GrowStyle is FixedSize and they take {cells} cells of {columns} × {rows}.");
  }

  /// <inheritdoc/>
  private protected override void OnChildAdded(Control child) {
    this.RecordPreferredSize(child);
    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildRemoved(Control child) {
    _slots.Remove(child);
    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildLayoutChanged(Control child) {
    if (_layingOut)
      return;

    this.RecordPreferredSize(child);
    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildVisibilityChanged(Control child) {
    base.OnChildVisibilityChanged(child);
    if (this.IsWindowsForms)
      this.PerformLayout();
  }

  /// <summary>The child's slot, or a fresh auto-placed single-span one.</summary>
  private Slot GetSlot(Control control)
      => _slots.TryGetValue(control, out var slot)
          ? slot
          : new() { Column = -1, Row = -1, ColumnSpan = 1, RowSpan = 1, Preferred = control.Size };

  /// <summary>
  /// Captures the child's externally set size — the measurement auto-sized tracks use. The layout
  /// pass itself resizes children to their cells, so measuring their live bounds would be circular.
  /// </summary>
  private void RecordPreferredSize(Control child) {
    var slot = this.GetSlot(child);
    var size = child.Size;
    // An axis still as the layout left it says nothing about the child's own size.
    if (this.IsWindowsForms)
      size = new(size.Width == slot.Arranged.Width ? slot.Preferred.Width : size.Width, size.Height == slot.Arranged.Height ? slot.Preferred.Height : size.Height);
    slot.Preferred = size;
    _slots[child] = slot;
  }

  /// <summary>
  /// Recomputes the grid and repositions every child. Runs automatically whenever the panel
  /// resizes, a child joins, leaves or resizes, or the grid structure changes. Children are
  /// arranged inside their cells by <see cref="ArrangeInCell"/>, which honors an explicitly
  /// assigned <see cref="Control.Dock"/>/<see cref="Control.Anchor"/> cell-relatively.
  /// </summary>
  private protected override void OnLayout() {
    var children = this.Controls.Count;
    if (this.IsWindowsForms) {
      var offset = this.AutoScrollPosition;
      var area = this.DisplayRectangle;
      area.Offset(-offset.X, -offset.Y);
      _layingOut = true;
      try {
        this.LayoutWindowsForms(children, area, offset);
      } finally {
        _layingOut = false;
      }

      if (this.HasSharedSizeGroups())
        this.SyncSharedSizePeers();

      this.RefreshAutoScroll();
      this.Invalidate();
      return;
    }

    this.PlaceChildren(children, out var columns, out var rows);
    _layoutColumns = columns;
    _layoutRows = rows;

    var border = this.CellBorderStyle == TableLayoutPanelCellBorderStyle.Single ? 1 : 0;
    // DisplayRectangle, not Width/Height: it deflates Padding and — through Panel's override — the
    // band a visible AutoScroll scrollbar occupies, so tracks never lay out under the bar.
    // The tracks are kept in content coordinates, which a scroll leaves alone; only the children are placed scrolled.
    var scroll = this.AutoScrollPosition;
    var display = this.DisplayRectangle;
    display.Offset(-scroll.X, -scroll.Y);
    this.SizeAxis(horizontal: true, columns, children, border, display);
    this.SizeAxis(horizontal: false, rows, children, border, display);

    _layingOut = true;
    try {
      for (var i = 0; i < children; ++i) {
        var placement = _placements[i];
        if (placement.Column < 0)
          continue;

        var child = this.Controls[i];
        var margin = child.Margin;
        var width = SpanExtent(_columnWidths, placement.Column, placement.ColumnSpan, border);
        var height = SpanExtent(_rowHeights, placement.Row, placement.RowSpan, border);
        var cell = new Rectangle(
            _columnOffsets[placement.Column] + scroll.X + margin.Left,
            _rowOffsets[placement.Row] + scroll.Y + margin.Top,
            Math.Max(0, width - margin.Horizontal),
            Math.Max(0, height - margin.Vertical));
        child.Bounds = ArrangeInCell(child, cell, placement.Preferred);
      }
    } finally {
      _layingOut = false;
    }

    if (this.HasSharedSizeGroups())
      this.SyncSharedSizePeers();

    this.RefreshAutoScroll();
    this.Invalidate();
  }

  /// <summary>
  /// Assigns every child a cell and returns the grid that holds them, following <see cref="GrowStyle"/> the way
  /// WinForms' table layout does: <see cref="TableLayoutPanelGrowStyle.AddRows"/> keeps the columns and adds
  /// rows until every child fits; <see cref="TableLayoutPanelGrowStyle.AddColumns"/> keeps the rows, starts
  /// from as many columns as the children's cells need (at least the widest span or pinned column) and adds
  /// one until every child fits, then lays out at least <see cref="ColumnCount"/> columns;
  /// <see cref="TableLayoutPanelGrowStyle.FixedSize"/> keeps the grid and throws when it is too small.
  /// </summary>
  private void PlaceChildren(int children, out int columns, out int rows) {
    if (this.IsWindowsForms) {
      this.PlaceWindowsForms(children, out columns, out rows);
      return;
    }

    columns = this.ColumnCount;
    rows = this.RowCount;
    var growStyle = this.GrowStyle;
    if (growStyle == TableLayoutPanelGrowStyle.FixedSize)
      this.ThrowIfFull(columns, rows, children);

    var placeColumns = columns;
    if (growStyle == TableLayoutPanelGrowStyle.AddColumns && children > 0) {
      var cells = 0;
      var widest = 1;
      for (var i = 0; i < children; ++i) {
        if (this.Controls[i].IsLayoutExempt)
          continue;

        var slot = this.GetSlot(this.Controls[i]);
        if (!this.SharesItsCell(i, children))
          cells += slot.ColumnSpan * Math.Min(slot.RowSpan, rows);
        widest = Math.Max(widest, slot.Column >= 0 && slot.Row >= 0 ? slot.Column + slot.ColumnSpan : slot.ColumnSpan);
      }

      placeColumns = Math.Max(widest, (cells + rows - 1) / rows);
    }

    this.EnsureCapacity(Math.Max(columns, placeColumns), rows, children);
    var unplaced = this.ResolvePlacements(placeColumns, rows, children);
    for (var guard = 0; unplaced > 0 && growStyle != TableLayoutPanelGrowStyle.FixedSize && guard < 4096; ++guard) {
      if (growStyle == TableLayoutPanelGrowStyle.AddRows)
        rows += Math.Max(1, (unplaced + placeColumns - 1) / placeColumns);
      else
        ++placeColumns;

      this.EnsureCapacity(Math.Max(columns, placeColumns), rows, children);
      unplaced = this.ResolvePlacements(placeColumns, rows, children);
    }

    columns = Math.Max(columns, placeColumns);
  }

  /// <summary>The table places every child itself, so each one counts towards the scrolled extent with its margin.</summary>
  private protected override bool UsesDefaultLayout => false;

  /// <summary>Grows the reused layout buffers to the current grid and child counts.</summary>
  private void EnsureCapacity(int columns, int rows, int children) {
    if (_columnWidths.Length < columns) {
      _columnWidths = new int[columns];
      _columnOffsets = new int[columns];
      _columnWeights = new float[columns];
    }

    if (_rowHeights.Length < rows) {
      _rowHeights = new int[rows];
      _rowOffsets = new int[rows];
      _rowWeights = new float[rows];
    }

    if (_occupied.Length < columns * rows)
      _occupied = new bool[columns * rows];

    if (_placements.Length < children)
      _placements = new Slot[children];
  }

  /// <summary>
  /// Turns each child's slot into a concrete cell: explicit assignments are clamped into the grid
  /// and marked first, then auto-placed children scan row-major for the next run of free cells
  /// their spans fit into. A child nothing can hold keeps <c>Column == -1</c> and is skipped; the
  /// return value is the number of cells those children would have taken.
  /// </summary>
  private int ResolvePlacements(int columns, int rows, int children) {
    var cells = columns * rows;
    Array.Clear(_occupied, 0, cells);

    for (var i = 0; i < children; ++i) {
      var placement = this.GetSlot(this.Controls[i]);
      if (IsAutoSizedByParent(this.Controls[i]))
        placement.Preferred = AutoSizedSizeOf(this.Controls[i], placement.Preferred);

      if (this.Controls[i].IsLayoutExempt) {
        // Placed beside another child by its owner; it takes no cell.
        placement.Column = -1;
        placement.Row = -1;
      } else if (placement.Column >= 0 && placement.Row >= 0) {
        placement.Column = Math.Min(placement.Column, columns - 1);
        placement.Row = Math.Min(placement.Row, rows - 1);
        placement.ColumnSpan = Math.Min(placement.ColumnSpan, columns - placement.Column);
        placement.RowSpan = Math.Min(placement.RowSpan, rows - placement.Row);
        this.Occupy(placement, columns);
      } else {
        placement.Column = -1;
        placement.Row = -1;
        placement.ColumnSpan = Math.Min(placement.ColumnSpan, columns);
        placement.RowSpan = Math.Min(placement.RowSpan, rows);
      }

      _placements[i] = placement;
    }

    var cursor = 0;
    var unplaced = 0;
    for (var i = 0; i < children; ++i) {
      var placement = _placements[i];
      if (placement.Column >= 0 || this.Controls[i].IsLayoutExempt)
        continue;

      var placed = false;

      // Pinned along one axis only: the first free cell of that column or row, in flow order.
      var pinned = this.GetSlot(this.Controls[i]);
      if (pinned.Column >= 0 || pinned.Row >= 0) {
        var pinnedColumn = pinned.Column < 0 ? -1 : Math.Min(pinned.Column, columns - 1);
        var pinnedRow = pinned.Row < 0 ? -1 : Math.Min(pinned.Row, rows - 1);
        for (var cell = 0; cell < cells && !placed; ++cell) {
          var column = cell % columns;
          var row = cell / columns;
          if ((pinnedColumn < 0 || column == pinnedColumn) && (pinnedRow < 0 || row == pinnedRow)
              && column + placement.ColumnSpan <= columns && row + placement.RowSpan <= rows
              && this.IsFree(column, row, placement.ColumnSpan, placement.RowSpan, columns)) {
            placement.Column = column;
            placement.Row = row;
            this.Occupy(placement, columns);
            _placements[i] = placement;
            placed = true;
          }
        }

        if (!placed)
          unplaced += placement.ColumnSpan * placement.RowSpan;
        continue;
      }

      while (cursor < cells) {
        var column = cursor % columns;
        var row = cursor / columns;
        if (column + placement.ColumnSpan <= columns
            && row + placement.RowSpan <= rows
            && this.IsFree(column, row, placement.ColumnSpan, placement.RowSpan, columns)) {
          placement.Column = column;
          placement.Row = row;
          this.Occupy(placement, columns);
          _placements[i] = placement;
          placed = true;
          break;
        }

        ++cursor;
      }

      if (!placed)
        unplaced += placement.ColumnSpan * placement.RowSpan;
    }

    return unplaced;
  }

  private void Occupy(in Slot placement, int columns) {
    for (var row = 0; row < placement.RowSpan; ++row)
      for (var column = 0; column < placement.ColumnSpan; ++column)
        _occupied[((placement.Row + row) * columns) + placement.Column + column] = true;
  }

  private bool IsFree(int column, int row, int columnSpan, int rowSpan, int columns) {
    for (var r = 0; r < rowSpan; ++r)
      for (var c = 0; c < columnSpan; ++c)
        if (_occupied[((row + r) * columns) + column + c])
          return false;

    return true;
  }

  /// <summary>
  /// Sizes one axis into the reused width/offset buffers: absolute tracks take their pixels,
  /// auto-sized tracks the largest single-span child (measured size plus margin), and percent
  /// tracks split what is left by weight — the last one absorbing the rounding remainder.
  /// Unstyled tracks act as equal percent shares. Track bounds (<see cref="TableLayoutStyle.MinimumSize"/>,
  /// <see cref="TableLayoutStyle.MaximumSize"/>) and <see cref="TableLayoutStyle.SharedSizeGroup"/>
  /// are applied when any style on the axis uses them.
  /// </summary>
  private void SizeAxis(bool horizontal, int tracks, int children, int border, Rectangle display) {
    var sizes = horizontal ? _columnWidths : _rowHeights;
    var weights = horizontal ? _columnWeights : _rowWeights;
    var styled = horizontal ? this.ColumnStyles.Count : this.RowStyles.Count;
    var available = (horizontal ? display.Width : display.Height) - ((tracks + 1) * border);
    var hasBounds = false;
    var hasShared = false;

    for (var i = 0; i < tracks; ++i) {
      TableLayoutStyle? style = i >= styled ? null : horizontal ? this.ColumnStyles[i] : this.RowStyles[i];
      if (style is not null) {
        if (style.HasBounds)
          hasBounds = true;
        if (style.SizeType == SizeType.AutoSize && style.SharedSizeGroup is not null)
          hasShared = true;
      }

      switch (style?.SizeType ?? SizeType.Percent) {
        case SizeType.Absolute:
          sizes[i] = style!.HasBounds ? style.Clamp((int)style.Size) : (int)style.Size;
          weights[i] = 0;
          break;
        case SizeType.AutoSize:
          sizes[i] = 0;
          weights[i] = _AutoSizeWeight;
          break;
        case SizeType.Percent:
        default:
          sizes[i] = 0;
          weights[i] = style?.Size ?? 100f;
          break;
      }
    }

    for (var i = 0; i < children; ++i) {
      var placement = _placements[i];
      var track = horizontal ? placement.Column : placement.Row;
      var span = horizontal ? placement.ColumnSpan : placement.RowSpan;
      if (track < 0 || span != 1 || weights[track] != _AutoSizeWeight)
        continue;

      var margin = this.Controls[i].Margin;
      var wanted = horizontal ? placement.Preferred.Width + margin.Horizontal : placement.Preferred.Height + margin.Vertical;
      sizes[track] = Math.Max(sizes[track], wanted);
    }

    if (hasBounds) {
      for (var i = 0; i < tracks; ++i)
        if (weights[i] == _AutoSizeWeight && i < styled)
          sizes[i] = this.StyleAt(horizontal, i)!.Clamp(sizes[i]);
    }

    if (hasShared) {
      this.RecordNaturalSharedSizes(horizontal, tracks, sizes.AsSpan(0, tracks));
      for (var i = 0; i < tracks; ++i)
        if (weights[i] == _AutoSizeWeight && i < styled && this.StyleAt(horizontal, i) is { SharedSizeGroup: { } group } style) {
          var shared = style.Clamp(this.SharedGroupMax(group, sizes[i]));
          sizes[i] = shared;
          this.RecordAppliedSharedSize(horizontal, tracks, i, shared);
        }
    }

    var fixedSum = 0;
    var totalWeight = 0f;
    var lastPercent = -1;
    for (var i = 0; i < tracks; ++i)
      if (weights[i] > 0) {
        totalWeight += weights[i];
        lastPercent = i;
      } else
        fixedSum += sizes[i];

    var remaining = Math.Max(0, available - fixedSum);
    if (!hasBounds) {
      var assigned = 0;
      for (var i = 0; i < tracks; ++i) {
        if (weights[i] <= 0)
          continue;

        sizes[i] = i == lastPercent ? remaining - assigned : (int)(remaining * weights[i] / totalWeight);
        assigned += sizes[i];
      }
    } else if (totalWeight > 0) {
      Span<int> mins = tracks <= 64 ? stackalloc int[tracks] : new int[tracks];
      Span<int> maxs = tracks <= 64 ? stackalloc int[tracks] : new int[tracks];
      for (var i = 0; i < tracks; ++i) {
        var style = this.StyleAt(horizontal, i);
        mins[i] = style?.MinimumSize ?? 0;
        maxs[i] = style?.EffectiveMaximum ?? int.MaxValue;
      }

      DistributePercentConstrained(sizes.AsSpan(0, tracks), weights.AsSpan(0, tracks), mins, maxs, remaining);
    }

    var offsets = horizontal ? _columnOffsets : _rowOffsets;
    var position = (horizontal ? display.X : display.Y) + border;
    for (var i = 0; i < tracks; ++i) {
      offsets[i] = position;
      position += sizes[i] + border;
    }
  }

  /// <summary>
  /// The bounds a child takes inside its (margin-deflated) cell. A child without an explicit
  /// <see cref="Control.Dock"/> or <see cref="Control.Anchor"/> fills the cell — the panel's
  /// historical default. An explicit dock claims the matching cell edge at the child's measured
  /// size (<see cref="DockStyle.Fill"/> keeps the whole cell); an explicit anchor pins the
  /// measured size to the anchored cell edges, stretching between opposing anchors and centering
  /// on an axis with neither — the Windows Forms in-cell contract.
  /// </summary>
  private static Rectangle ArrangeInCell(Control child, Rectangle cell, Size preferred) {
    switch (child.Dock) {
      case DockStyle.Fill:
        return cell;
      case DockStyle.Top:
        return new(cell.X, cell.Y, cell.Width, Math.Min(cell.Height, preferred.Height));
      case DockStyle.Bottom: {
          var docked = Math.Min(cell.Height, preferred.Height);
          return new(cell.X, cell.Bottom - docked, cell.Width, docked);
        }

      case DockStyle.Left:
        return new(cell.X, cell.Y, Math.Min(cell.Width, preferred.Width), cell.Height);
      case DockStyle.Right: {
          var docked = Math.Min(cell.Width, preferred.Width);
          return new(cell.Right - docked, cell.Y, docked, cell.Height);
        }

      case DockStyle.None:
      default:
        break;
    }

    if (!child.IsAnchorAssigned)
      return cell;

    var anchor = child.Anchor;
    int x, width;
    if ((anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right)) {
      x = cell.X;
      width = cell.Width;
    } else {
      width = Math.Min(cell.Width, preferred.Width);
      x = (anchor & AnchorStyles.Right) != 0 ? cell.Right - width
          : (anchor & AnchorStyles.Left) != 0 ? cell.X
          : cell.X + ((cell.Width - width) / 2);
    }

    int y, height;
    if ((anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == (AnchorStyles.Top | AnchorStyles.Bottom)) {
      y = cell.Y;
      height = cell.Height;
    } else {
      height = Math.Min(cell.Height, preferred.Height);
      y = (anchor & AnchorStyles.Bottom) != 0 ? cell.Bottom - height
          : (anchor & AnchorStyles.Top) != 0 ? cell.Y
          : cell.Y + ((cell.Height - height) / 2);
    }

    return new(x, y, width, height);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The grid's natural extent plus the padding: an absolute track counts its size, an auto-sized or
  /// percent track the largest single-span child in it (its preferred size when it is auto-sized, plus
  /// its margin), and the grid lines between them.
  /// </remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize) {
    if (this.IsWindowsForms) {
      var frame = this.ChromeSize;
      return this.MeasureWindowsForms(new(Math.Max(0, proposedSize.Width - frame.Width), Math.Max(0, proposedSize.Height - frame.Height))) + frame;
    }

    var columns = this.ColumnCount;
    var rows = this.RowCount;
    var children = this.Controls.Count;
    this.EnsureCapacity(columns, rows, children);
    this.ResolvePlacements(columns, rows, children);

    var border = this.CellBorderStyle == TableLayoutPanelCellBorderStyle.Single ? 1 : 0;
    var chrome = this.ChromeSize;
    return new(
        this.MeasureAxis(horizontal: true, columns, children, border) + chrome.Width,
        this.MeasureAxis(horizontal: false, rows, children, border) + chrome.Height);
  }

  /// <summary>The natural extent of one axis for <see cref="GetPreferredSizeCore"/>; it leaves the
  /// laid-out track buffers alone, which the paint still reads.</summary>
  private int MeasureAxis(bool horizontal, int tracks, int children, int border) {
    var styled = horizontal ? this.ColumnStyles.Count : this.RowStyles.Count;
    Span<int> sizes = tracks <= 64 ? stackalloc int[tracks] : new int[tracks];
    for (var i = 0; i < tracks; ++i)
      if (i < styled && (horizontal ? (TableLayoutStyle)this.ColumnStyles[i] : this.RowStyles[i]) is { SizeType: SizeType.Absolute } style)
        sizes[i] = -1 - (style.HasBounds ? style.Clamp((int)style.Size) : (int)style.Size);

    for (var i = 0; i < children; ++i) {
      var placement = _placements[i];
      var track = horizontal ? placement.Column : placement.Row;
      var span = horizontal ? placement.ColumnSpan : placement.RowSpan;
      if (track < 0 || span != 1 || sizes[track] < 0)
        continue;

      var margin = this.Controls[i].Margin;
      sizes[track] = Math.Max(sizes[track], horizontal ? placement.Preferred.Width + margin.Horizontal : placement.Preferred.Height + margin.Vertical);
    }

    var total = (tracks + 1) * border;
    for (var i = 0; i < tracks; ++i) {
      var size = sizes[i] < 0 ? -1 - sizes[i] : sizes[i];
      if (sizes[i] >= 0 && i < styled) {
        var style = this.StyleAt(horizontal, i)!;
        if (style.HasBounds)
          size = style.Clamp(size);
        if (style.SizeType == SizeType.AutoSize && style.SharedSizeGroup is { } group)
          size = style.Clamp(this.SharedGroupMax(group, size));
      }

      total += size;
    }

    return total;
  }

  /// <summary>The pixel extent of a span: the covered tracks plus the grid lines between them.</summary>
  private static int SpanExtent(int[] sizes, int start, int span, int border) {
    var total = (span - 1) * border;
    for (var i = 0; i < span; ++i)
      total += sizes[start + i];

    return total;
  }

  /// <summary>
  /// Offers every laid-out cell to <see cref="CellPaint"/>, row by row, clipped to the area the grid lies in so
  /// a handler cannot paint over the panel's scrollbars. One argument instance serves every cell and frame.
  /// </summary>
  private void PaintCells(PaintEventArgs e, int columns, int rows, Point scroll) {
    var g = e.Graphics;
    var args = _cellPaintArgs ??= new();
    var display = this.DisplayRectangle; // stops short of a visible scrollbar
    g.PushClip(new Rectangle(0, 0, display.Right - scroll.X, display.Bottom - scroll.Y));
    try {
      for (var row = 0; row < rows; ++row)
        for (var column = 0; column < columns; ++column) {
          var cell = new Rectangle(_columnOffsets[column] + scroll.X, _rowOffsets[row] + scroll.Y, _columnWidths[column], _rowHeights[row]);
          args.Rebind(g, e.ClipRectangle, cell, column, row);
          this.OnCellPaint(args);
        }
    } finally {
      g.PopClip();
    }
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    base.OnPaint(e);
    var g = e.Graphics;
    var columns = _layoutColumns;
    var rows = _layoutRows;
    var scroll = this.AutoScrollPosition; // negative offsets shift the grid with the content
    if (this.CellPaint is not null)
      this.PaintCells(e, columns, rows, scroll);

    if (this.CellBorderStyle != TableLayoutPanelCellBorderStyle.Single)
      return;

    var borderColor = this.Theme.Border;
    var origin = this.DisplayRectangle.Location; // Padding insets the grid and scrolling moves it

    var totalWidth = columns + 1;
    for (var i = 0; i < columns; ++i)
      totalWidth += _columnWidths[i];

    var totalHeight = rows + 1;
    for (var i = 0; i < rows; ++i)
      totalHeight += _rowHeights[i];

    var left = origin.X;
    var top = origin.Y;
    var x = left;
    for (var i = 0; i <= columns; ++i) {
      g.DrawLine(borderColor, x, top, x, top + totalHeight - 1);
      if (i < columns)
        x += _columnWidths[i] + 1;
    }

    var y = top;
    for (var i = 0; i <= rows; ++i) {
      g.DrawLine(borderColor, left, y, left + totalWidth - 1, y);
      if (i < rows)
        y += _rowHeights[i] + 1;
    }
  }
}

/// <summary>How a <see cref="TableLayoutPanel"/> places its children and sizes its tracks (<see cref="TableLayoutPanel.CellLayout"/>).</summary>
public enum TableLayoutPanelCellLayout {
  /// <summary>
  /// A child without an assigned anchor or dock fills its cell, a hidden child keeps its cell, and tracks without a style
  /// share the space that is left. The default.
  /// </summary>
  FillCells = 0,

  /// <summary>
  /// As Windows Forms: a child keeps its size at the cell's top left unless anchored or docked, a hidden child takes no
  /// cell, a track without a style is auto-sized, a spanning child widens the tracks under it, the last track takes the
  /// space that is left, and the counts may be zero.
  /// </summary>
  WindowsForms = 1,
}

/// <summary>What <see cref="TableLayoutPanel.GrowStyle"/> does with a child no free cell can hold, matching
/// <c>System.Windows.Forms.TableLayoutPanelGrowStyle</c>.</summary>
public enum TableLayoutPanelGrowStyle {
  /// <summary>The grid keeps its size: adding a control to a full table throws <see cref="ArgumentException"/>.</summary>
  FixedSize = 0,

  /// <summary>Rows are added below the last one. The default.</summary>
  AddRows = 1,

  /// <summary>Columns are added right of the last one.</summary>
  AddColumns = 2,
}

/// <summary>Grid coordinates inside a <see cref="TableLayoutPanel"/>; (-1, -1) marks auto-placement.</summary>
/// <param name="Column">The zero-based column index.</param>
/// <param name="Row">The zero-based row index.</param>
public readonly record struct TableLayoutPanelCellPosition(int Column, int Row);
