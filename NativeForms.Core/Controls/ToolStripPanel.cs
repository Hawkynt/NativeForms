using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A panel that holds tool strips in rows (<see cref="ToolStripPanelRow"/>), as Windows Forms' <c>ToolStripPanel</c>:
/// each strip sits in a row at the offset it asks for, strips of one row stand side by side and push each other
/// along, rows stack across the panel, and an auto-sized panel is exactly as thick as its rows (nothing while it
/// holds no strip). A horizontal panel lays its rows out top to bottom and its strips left to right; a vertical
/// one, which docking left or right makes it, columns left to right and strips top to bottom, and a tool strip in
/// it turns vertical. A strip joins through <see cref="Join(ToolStripBase, Point)"/> or by being added to
/// <see cref="Control.Controls"/> at a <see cref="Control.Location"/>; moving it later moves it between rows.
/// </summary>
/// <remarks>
/// <para>The rafting follows Windows Forms' <c>ToolStripPanel</c> and its row managers (dotnet/winforms, MIT) as
/// behaviour; the layout is this toolkit's own: every strip keeps the offset it asked for, so a strip pushed along by
/// a neighbour springs back when the neighbour leaves, and when a row is too short its strips close their gaps from
/// the end and then the last ones shrink, sending their items to the overflow.</para>
/// <para>The background is painted by <see cref="Renderer"/> (<see cref="ToolStripRenderer.DrawToolStripPanelBackground"/>);
/// when the renderer does not handle it the panel paints its own.</para>
/// </remarks>
[DesignerCategory("Menus and navigation")]
public partial class ToolStripPanel : Panel {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin => Padding.Empty;

  private static readonly object _rendererChangedEvent = new();

  /// <summary>The flow of a row along its panel: <see cref="Rectangle.X"/> and <see cref="Rectangle.Width"/> for a horizontal panel.</summary>
  private Orientation _orientation = Orientation.Horizontal;
  private Padding _rowMargin = new(3, 0, 0, 0);
  private ToolStripPanelRowCollection? _rows;
  private ToolStripRendererSwitch _renderers;

  /// <summary>How many <see cref="BeginInit"/> are open; strips added meanwhile join at <see cref="EndInit"/>.</summary>
  private int _initializing;

  /// <summary>Set while the panel itself places a strip, so the strip's bounds change is not taken as a move.</summary>
  private bool _arranging;

  /// <summary>Set while a joining strip becomes a child, so the layout that adding starts does not join it a second time.</summary>
  private bool _adopting;

  /// <summary>The panel's thickness across its rows after the last arrangement; a change re-lays its parent out.</summary>
  private int _extent = -1;

  /// <summary>The arguments the background is painted with, made on the first paint and refilled after.</summary>
  private ToolStripPanelRenderEventArgs? _paintArgs;

  /// <summary>Creates an empty horizontal panel; it sizes itself to its rows.</summary>
  public ToolStripPanel() {
    this.AutoSize = true;
    this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
  }

  /// <summary>No padding, as in Windows Forms.</summary>
  protected override Padding DefaultPadding => Padding.Empty;

  /// <summary>No margin, as in Windows Forms.</summary>
  protected override Padding DefaultMargin => Padding.Empty;

  /// <summary>
  /// The way the rows run: <see cref="Orientation.Horizontal"/> stacks rows top to bottom with the strips side by side,
  /// <see cref="Orientation.Vertical"/> stacks columns left to right with the strips one under another. Docking the
  /// panel sets it (left and right are vertical, every other dock horizontal). A change flips <see cref="RowMargin"/>
  /// and turns the tool strips in the panel.
  /// </summary>
  public Orientation Orientation {
    get => _orientation;
    set {
      if (value is not (Orientation.Horizontal or Orientation.Vertical))
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not an Orientation value.");
      if (_orientation == value)
        return;

      _orientation = value;
      _rowMargin = new(_rowMargin.Top, _rowMargin.Left, _rowMargin.Bottom, _rowMargin.Right);
      if (_rows is { } rows)
        for (var i = 0; i < rows.Count; ++i)
          rows[i].OnOrientationChanged();

      foreach (var strip in this.Strips())
        strip.OnPanelOrientationChanged();

      this.PerformLayout();
      this.Invalidate();
    }
  }

  /// <summary>The space around each row; 3 pixels before the strips of a horizontal panel by default, as in Windows Forms.</summary>
  public Padding RowMargin {
    get => _rowMargin;
    set {
      if (_rowMargin == value)
        return;

      _rowMargin = value;
      this.PerformLayout();
    }
  }

  /// <summary>Whether the user can no longer move the strips of this panel by their grips, nor drag strips into it.</summary>
  public bool Locked { get; set; }

  /// <summary>The rows, first (top or leftmost) first, as a copy.</summary>
  public ToolStripPanelRow[] Rows {
    get {
      this.EnsureArranged();
      var rows = new ToolStripPanelRow[this.RowsInternal.Count];
      this.RowsInternal.CopyTo(rows, 0);
      return rows;
    }
  }

  /// <summary>The rows themselves.</summary>
  internal ToolStripPanelRowCollection RowsInternal => _rows ??= new(this);

  /// <summary>
  /// Which renderer paints the background: <see cref="ToolStripRenderMode.ManagerRenderMode"/> (the default) uses
  /// <see cref="ToolStripManager.Renderer"/>, <see cref="ToolStripRenderMode.System"/> and
  /// <see cref="ToolStripRenderMode.Professional"/> the stock renderers; assigning <see cref="Renderer"/> switches to
  /// <see cref="ToolStripRenderMode.Custom"/>, which cannot be chosen directly.
  /// </summary>
  /// <exception cref="NotSupportedException">The value is <see cref="ToolStripRenderMode.Custom"/>.</exception>
  public ToolStripRenderMode RenderMode {
    get => _renderers.RenderMode;
    set {
      if (_renderers.SetRenderMode(value))
        this.OnRendererChanged(EventArgs.Empty);
    }
  }

  /// <summary>The renderer that paints the background; assigning one sets <see cref="RenderMode"/> to <see cref="ToolStripRenderMode.Custom"/>.</summary>
  public ToolStripRenderer Renderer {
    get => _renderers.Renderer;
    set {
      if (_renderers.SetRenderer(value))
        this.OnRendererChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="Renderer"/> or <see cref="RenderMode"/> changed.</summary>
  public event EventHandler? RendererChanged {
    add => this.AddHandler(_rendererChangedEvent, value);
    remove => this.RemoveHandler(_rendererChangedEvent, value);
  }

  /// <summary>Raises <see cref="RendererChanged"/>; the new renderer first gets the panel through <see cref="ToolStripRenderer.InitializePanel"/>.</summary>
  protected virtual void OnRendererChanged(EventArgs e) {
    this.Renderer.InitializePanel(this);
    this.Invalidate();
    this.RaiseEvent(_rendererChangedEvent, e);
  }

  /// <summary>Holds the joining of strips back until <see cref="EndInit"/>, as a designer file does while it sets them up.</summary>
  public void BeginInit() => ++_initializing;

  /// <summary>Ends a <see cref="BeginInit"/>: strips added meanwhile join their rows at their locations.</summary>
  public void EndInit() {
    if (_initializing == 0)
      return;

    if (--_initializing == 0)
      this.PerformLayout();
  }

  /// <summary>Joins <paramref name="toolStripToDrag"/> to the first row, at its start.</summary>
  public void Join(ToolStripBase toolStripToDrag) => this.Join(toolStripToDrag, Point.Empty);

  /// <summary>Joins <paramref name="toolStripToDrag"/> to the end of row <paramref name="row"/>, or to a new last row when there is no such row.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="row"/> is negative.</exception>
  public void Join(ToolStripBase toolStripToDrag, int row) {
    ArgumentNullException.ThrowIfNull(toolStripToDrag);
    ArgumentOutOfRangeException.ThrowIfNegative(row);
    this.EnsureArranged();
    var rows = this.RowsInternal;
    if (row >= rows.Count)
      this.JoinRow(toolStripToDrag, null, rows.Count, int.MaxValue);
    else
      this.JoinRow(toolStripToDrag, rows[row], row, int.MaxValue);

    this.PerformLayout();
  }

  /// <summary>Joins <paramref name="toolStripToDrag"/> at (<paramref name="x"/>, <paramref name="y"/>); see <see cref="Join(ToolStripBase, Point)"/>.</summary>
  public void Join(ToolStripBase toolStripToDrag, int x, int y) => this.Join(toolStripToDrag, new Point(x, y));

  /// <summary>
  /// Joins <paramref name="toolStripToDrag"/> at <paramref name="location"/>, in the panel's client coordinates: into
  /// the row there (<see cref="PointToRow"/>) at that offset along it, or into a new row before the first or after the
  /// last when no row is there. A strip of another panel or container moves here.
  /// </summary>
  public void Join(ToolStripBase toolStripToDrag, Point location) {
    ArgumentNullException.ThrowIfNull(toolStripToDrag);
    if (_initializing > 0) {
      this.Adopt(toolStripToDrag);
      toolStripToDrag.Location = location;
      return;
    }

    this.EnsureArranged();
    this.JoinAt(toolStripToDrag, location);
    this.PerformLayout();
  }

  /// <summary>How far around a panel a dragged strip still drops into it (Windows Forms' drag margin), so an empty,
  /// zero-thick panel can take one.</summary>
  internal const int DragMargin = 10;

  /// <summary>
  /// Moves <paramref name="strip"/>, dragged by its grip, to the pointer at client point <paramref name="pointer"/>:
  /// into the row under it (a new row before or after the others when none is), held
  /// <paramref name="grabAlong"/> behind the pointer along the row. A strip of another panel moves here.
  /// </summary>
  internal void RaftTo(ToolStripBase strip, Point pointer, int grabAlong) {
    var location = _orientation == Orientation.Horizontal ? new Point(pointer.X - grabAlong, pointer.Y) : new Point(pointer.X, pointer.Y - grabAlong);
    this.EnsureArranged();
    this.JoinAt(strip, location);
    this.PerformLayout();
  }

  /// <summary>The row at <paramref name="clientLocation"/>, its margin included, or <see langword="null"/>.</summary>
  public ToolStripPanelRow? PointToRow(Point clientLocation) {
    this.EnsureArranged();
    return this.RowAt(clientLocation);
  }

  private ToolStripPanelRow? RowAt(Point clientLocation) {
    if (_rows is not { } rows)
      return null;

    for (var i = 0; i < rows.Count; ++i) {
      var row = rows[i];
      var margin = row.Margin;
      var bounds = row.Bounds;
      var outer = Rectangle.FromLTRB(bounds.Left - margin.Left, bounds.Top - margin.Top, bounds.Right + margin.Right, bounds.Bottom + margin.Bottom);
      if (outer.Contains(clientLocation))
        return row;
    }

    return null;
  }

  /// <summary>The row <paramref name="strip"/> sits in, or <see langword="null"/>.</summary>
  internal ToolStripPanelRow? RowOf(ToolStripBase strip) {
    if (_rows is not { } rows)
      return null;

    for (var i = 0; i < rows.Count; ++i)
      if (rows[i].IndexOf(strip) >= 0)
        return rows[i];

    return null;
  }

  /// <summary>The tool strips among the children.</summary>
  private IEnumerable<ToolStrip> Strips() {
    for (var i = 0; i < this.Controls.Count; ++i)
      if (this.Controls[i] is ToolStrip strip)
        yield return strip;
  }

  // --- Joining -------------------------------------------------------------------------------------------------

  /// <summary>Makes <paramref name="strip"/> a child without taking its location as a request to move.</summary>
  private void Adopt(ToolStripBase strip) {
    if (ReferenceEquals(strip.Parent, this))
      return;

    var (arranging, adopting) = (_arranging, _adopting);
    (_arranging, _adopting) = (true, true);
    try {
      this.Controls.Add(strip);
    } finally {
      (_arranging, _adopting) = (arranging, adopting);
    }
  }

  /// <summary>Joins <paramref name="strip"/> at <paramref name="location"/>, with the rows arranged.</summary>
  private void JoinAt(ToolStripBase strip, Point location) {
    var horizontal = _orientation == Orientation.Horizontal;
    var row = this.RowAt(location);
    var index = row is null ? this.NewRowIndex(horizontal ? location.Y : location.X) : this.RowsInternal.IndexOf(row);
    var along = horizontal ? location.X : location.Y;
    if (row is not null) {
      var display = row.Bounds;
      along -= horizontal ? display.X : display.Y;
    } else {
      var display = this.DisplayRectangle;
      along -= (horizontal ? display.X + _rowMargin.Left : display.Y + _rowMargin.Top);
    }

    this.JoinRow(strip, row, index, Math.Max(0, along));
  }

  /// <summary>Where a new row goes for a point <paramref name="across"/> the panel: before the first row whose start is beyond it.</summary>
  private int NewRowIndex(int across) {
    var rows = this.RowsInternal;
    var horizontal = _orientation == Orientation.Horizontal;
    for (var i = 0; i < rows.Count; ++i) {
      var bounds = rows[i].Bounds;
      if (across < (horizontal ? bounds.Top : bounds.Left))
        return i;
    }

    return rows.Count;
  }

  /// <summary>
  /// Puts <paramref name="strip"/> into <paramref name="row"/> (a new row at <paramref name="index"/> when
  /// <see langword="null"/>) at <paramref name="along"/> from the row's start; <see cref="int.MaxValue"/> asks for
  /// the row's end. It leaves the row it was in, which goes when that leaves it empty.
  /// </summary>
  private void JoinRow(ToolStripBase strip, ToolStripPanelRow? row, int index, int along) {
    var previous = ToolStripPanel.PanelOf(strip) is { } owner ? owner.RowOf(strip) : null;
    if (row is null && previous is { CellCount: 1 } single && ReferenceEquals(single.ToolStripPanel, this)) {
      var at = this.RowsInternal.IndexOf(single);
      if (at == index || at == index - 1)
        row = single; // a strip alone in its row that asks for a new row next to it just moves along
    }

    if (row is null) {
      row = new ToolStripPanelRow(this);
      this.RowsInternal.InsertRow(Math.Min(index, this.RowsInternal.Count), row);
    }

    if (along == int.MaxValue)
      along = row.EndOffset(strip);

    if (!ReferenceEquals(previous, row))
      previous?.LeaveRow(strip);

    this.Adopt(strip);
    row.JoinRow(strip, along);
  }

  /// <summary>The panel <paramref name="strip"/> belongs to, or <see langword="null"/>.</summary>
  internal static ToolStripPanel? PanelOf(ToolStripBase strip) => strip.Parent as ToolStripPanel;

  /// <summary>Gives every child strip that sits in no row yet a row, at its location, nearest the top (or left) first.</summary>
  private void JoinPending() {
    List<ToolStripBase>? pending = null;
    for (var i = 0; i < this.Controls.Count; ++i)
      if (this.Controls[i] is ToolStripBase strip && this.RowOf(strip) is null)
        (pending ??= []).Add(strip);

    if (pending is null)
      return;

    var horizontal = _orientation == Orientation.Horizontal;
    pending.Sort((a, b) => horizontal
        ? a.Location.Y != b.Location.Y ? a.Location.Y.CompareTo(b.Location.Y) : a.Location.X.CompareTo(b.Location.X)
        : a.Location.X != b.Location.X ? a.Location.X.CompareTo(b.Location.X) : a.Location.Y.CompareTo(b.Location.Y));
    foreach (var strip in pending) {
      this.JoinAt(strip, strip.Location);
      this.Arrange(); // the next strip finds its row by the bounds this one gave the rows
    }
  }

  // --- Children --------------------------------------------------------------------------------------------------

  /// <summary>Only strips go into a tool strip panel, as in Windows Forms.</summary>
  /// <exception cref="NotSupportedException"><paramref name="child"/> is no strip.</exception>
  private protected override void OnChildAdding(Control child) {
    if (child is not ToolStripBase)
      throw new NotSupportedException($"A {nameof(ToolStripPanel)} holds tool strips only, not a {child.GetType().Name}.");

    base.OnChildAdding(child);
  }

  /// <inheritdoc/>
  private protected override void OnChildAdded(Control child) {
    base.OnChildAdded(child);
    if (child is ToolStrip strip)
      strip.OnPanelOrientationChanged();

    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildRemoved(Control child) {
    if (child is ToolStripBase strip && this.RowOf(strip) is { } row)
      row.LeaveRow(strip);
    if (child is ToolStrip tool)
      tool.OnPanelOrientationChanged();

    base.OnChildRemoved(child);
  }

  /// <summary>A strip that code moved joins the row at its new location; one that grew or shrank re-lays its row out.</summary>
  private protected override void OnChildLayoutChanged(Control child) {
    if (!_arranging && _initializing == 0 && child is ToolStripBase strip && this.RowOf(strip) is { } row && row.PlacedBounds(strip) is { } placed
        && placed.Location != strip.Location && !this.IsLayingOut) {
      var location = strip.Location;
      this.JoinAt(strip, location);
    }

    base.OnChildLayoutChanged(child);
  }

  /// <inheritdoc/>
  private protected override void OnChildVisibilityChanged(Control child) {
    base.OnChildVisibilityChanged(child);
    this.PerformLayout();
  }

  /// <summary>Docking left or right makes the panel vertical; any other dock horizontal.</summary>
  protected override void OnDockChanged(EventArgs e) {
    this.Orientation = this.Dock is DockStyle.Left or DockStyle.Right ? Orientation.Vertical : Orientation.Horizontal;
    base.OnDockChanged(e);
  }

  // --- Layout ----------------------------------------------------------------------------------------------------

  /// <summary>The panel places every strip itself.</summary>
  private protected override bool UsesDefaultLayout => false;

  /// <inheritdoc/>
  private protected override void OnLayout() {
    if (_initializing > 0)
      return;

    this.EnsureArranged();
    this.RefreshAutoScroll();
    this.Invalidate();
  }

  /// <summary>Joins the pending strips and arranges the rows; an auto-sized panel whose thickness changed has its parent lay out again.</summary>
  private void EnsureArranged() {
    if (_initializing > 0 || _adopting)
      return;

    this.JoinPending();
    this.Arrange();
    var extent = this.MeasureRows().Thickness;
    if (extent == _extent)
      return;

    _extent = extent;
    if (this.AutoSize)
      this.Parent?.PerformLayout(this, nameof(this.Size));
  }

  /// <summary>The rows' extent along the panel (the longest row) and across it (all rows), with their margins and the padding.</summary>
  private (int Length, int Thickness) MeasureRows() {
    var padding = this.Padding;
    var horizontal = _orientation == Orientation.Horizontal;
    var length = 0;
    var thickness = 0;
    if (_rows is { } rows)
      for (var i = 0; i < rows.Count; ++i) {
        var row = rows[i];
        if (!row.HasVisibleStrip)
          continue;

        var margin = row.Margin;
        thickness += row.Thickness + (horizontal ? margin.Vertical : margin.Horizontal);
        length = Math.Max(length, row.NaturalLength + (horizontal ? margin.Horizontal : margin.Vertical));
      }

    return thickness == 0
        ? (0, 0)
        : (length + (horizontal ? padding.Horizontal : padding.Vertical), thickness + (horizontal ? padding.Vertical : padding.Horizontal));
  }

  /// <inheritdoc/>
  /// <remarks>Its rows: as thick as they are together, as long as the longest; nothing while the panel holds no strip.</remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize) {
    if (_initializing == 0 && !_adopting) {
      this.JoinPending();
      this.Arrange();
    }

    var (length, thickness) = this.MeasureRows();
    return _orientation == Orientation.Horizontal ? new(length, thickness) : new(thickness, length);
  }

  /// <summary>Places the rows across the panel and the strips along each row.</summary>
  private void Arrange() {
    if (_rows is not { } rows)
      return;

    var arranging = _arranging;
    _arranging = true;
    try {
      var horizontal = _orientation == Orientation.Horizontal;
      var display = this.DisplayRectangle;
      var across = horizontal ? display.Top : display.Left;
      for (var i = 0; i < rows.Count; ++i) {
        var row = rows[i];
        var margin = row.Margin;
        var (before, after, start, end) = horizontal
            ? (margin.Top, margin.Bottom, display.Left + margin.Left, display.Right - margin.Right)
            : (margin.Left, margin.Right, display.Top + margin.Top, display.Bottom - margin.Bottom);
        if (!row.HasVisibleStrip) {
          row.Place(horizontal ? new(start, across, Math.Max(0, end - start), 0) : new(across, start, 0, Math.Max(0, end - start)));
          continue;
        }

        across += before;
        var thickness = row.Thickness;
        row.Place(horizontal ? new(start, across, Math.Max(0, end - start), thickness) : new(across, start, thickness, Math.Max(0, end - start)));
        across += thickness + after;
      }
    } finally {
      _arranging = arranging;
    }
  }

  /// <summary>Removes <paramref name="row"/> once its last strip left it.</summary>
  internal void DropEmptyRow(ToolStripPanelRow row) {
    if (row.CellCount == 0)
      _rows?.RemoveRow(row);
  }

  // --- Painting --------------------------------------------------------------------------------------------------

  /// <summary>The renderer paints the background (<see cref="ToolStripRenderer.DrawToolStripPanelBackground"/>); when it leaves it, the panel paints its own.</summary>
  protected override void OnPaintBackground(PaintEventArgs e) {
    var args = _paintArgs ??= new();
    args.Reset(e.Graphics, this);
    this.Renderer.DrawToolStripPanelBackground(args);
    if (!args.Handled)
      base.OnPaintBackground(e);
  }
}
