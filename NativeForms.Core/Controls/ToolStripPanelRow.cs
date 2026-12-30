using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A row of a <see cref="ToolStripPanel"/> (a column of a vertical one), as Windows Forms' <c>ToolStripPanelRow</c>:
/// the strips in it stand side by side, each at the offset along the row it asked for unless the one before it
/// reaches further, and the row is as thick as its thickest strip. The panel makes, arranges and removes its rows;
/// a row that loses its last strip goes.
/// </summary>
public class ToolStripPanelRow : Component {
  /// <summary>A strip in the row: the offset it asked for along the row, and the bounds the last arrangement gave it.</summary>
  private sealed class Cell(ToolStripBase strip, int requested) {
    public readonly ToolStripBase Strip = strip;
    public int Requested = requested;
    public Rectangle Placed;
  }

  private static readonly LayoutEventArgs _rowsLaidOut = new(null, "Rows");

  /// <summary>The smallest length a strip shrinks to when its row is too short: its grip and the overflow button.</summary>
  private const int _MinimumLength = 30;

  private readonly List<Cell> _cells = [];
  private Rectangle _bounds;
  private Padding? _margin;
  private Padding? _padding;

  /// <summary>Creates an empty row of <paramref name="parent"/>; the panel takes it when it is added to its rows.</summary>
  public ToolStripPanelRow(ToolStripPanel parent) {
    ArgumentNullException.ThrowIfNull(parent);
    this.ToolStripPanel = parent;
  }

  /// <summary>The panel the row belongs to.</summary>
  public ToolStripPanel ToolStripPanel { get; }

  /// <summary>Where the row is, in its panel's client coordinates, without its <see cref="Margin"/>.</summary>
  public Rectangle Bounds => _bounds;

  /// <summary>The area the strips share: <see cref="Bounds"/> less the <see cref="Padding"/>.</summary>
  public Rectangle DisplayRectangle {
    get {
      var padding = this.Padding;
      return new(_bounds.X + padding.Left, _bounds.Y + padding.Top, Math.Max(0, _bounds.Width - padding.Horizontal), Math.Max(0, _bounds.Height - padding.Vertical));
    }
  }

  /// <summary>The strips of the row, first along it first, as a copy.</summary>
  public Control[] Controls {
    get {
      var controls = new Control[_cells.Count];
      for (var i = 0; i < controls.Length; ++i)
        controls[i] = _cells[i].Strip;

      return controls;
    }
  }

  /// <summary>Which way the row runs: its panel's <see cref="NativeForms.ToolStripPanel.Orientation"/>.</summary>
  public Orientation Orientation => this.ToolStripPanel.Orientation;

  /// <summary>
  /// The space around the row until <see cref="Margin"/> is set: the panel's <see cref="NativeForms.ToolStripPanel.RowMargin"/>,
  /// without its ends along the row while the first strip stretches across it.
  /// </summary>
  protected virtual Padding DefaultMargin {
    get {
      var margin = this.ToolStripPanel.RowMargin;
      if (this.FirstVisible() is not { Strip.Stretch: true })
        return margin;

      return this.Orientation == Orientation.Horizontal ? new(0, margin.Top, 0, margin.Bottom) : new(margin.Left, 0, margin.Right, 0);
    }
  }

  /// <summary>No padding, as in Windows Forms.</summary>
  protected virtual Padding DefaultPadding => Padding.Empty;

  /// <summary>The space around the row; <see cref="DefaultMargin"/> until set.</summary>
  public Padding Margin {
    get => _margin ?? this.DefaultMargin;
    set {
      _margin = value;
      this.ToolStripPanel.PerformLayout();
    }
  }

  /// <summary>The space inside the row around its strips; none until set.</summary>
  public Padding Padding {
    get => _padding ?? this.DefaultPadding;
    set {
      _padding = value;
      this.ToolStripPanel.PerformLayout();
    }
  }

  /// <summary>The engine that lays the row out: its panel's rafting, which places every row.</summary>
  public LayoutEngine LayoutEngine => RowLayout.Instance;

  /// <summary>Whether <paramref name="toolStripToDrag"/> may be moved into or along this row: not while the panel is <see cref="NativeForms.ToolStripPanel.Locked"/>.</summary>
  public bool CanMove(ToolStripBase toolStripToDrag) {
    ArgumentNullException.ThrowIfNull(toolStripToDrag);
    return !this.ToolStripPanel.Locked;
  }

  /// <summary>Called after the arrangement moved or resized the row; the base does nothing.</summary>
  protected virtual void OnBoundsChanged(Rectangle oldBounds, Rectangle newBounds) { }

  /// <summary>Called after <paramref name="control"/> joined the row at <paramref name="index"/>; the base does nothing.</summary>
  protected internal virtual void OnControlAdded(Control control, int index) { }

  /// <summary>Called after <paramref name="control"/> left the row from <paramref name="index"/>; the base does nothing.</summary>
  protected internal virtual void OnControlRemoved(Control control, int index) { }

  /// <summary>Called after the panel placed the row's strips; the base does nothing.</summary>
  protected virtual void OnLayout(LayoutEventArgs e) { }

  /// <summary>Called after the panel turned (<see cref="NativeForms.ToolStripPanel.Orientation"/>); the base does nothing, the panel re-arranges the row.</summary>
  protected internal virtual void OnOrientationChanged() { }

  /// <summary>Takes the row out of its panel; its strips join rows again at their locations.</summary>
  protected override void Dispose(bool disposing) {
    if (disposing)
      this.ToolStripPanel.RowsInternal.Remove(this);

    base.Dispose(disposing);
  }

  // --- The panel's side -------------------------------------------------------------------------------------------

  /// <summary>How many strips the row holds.</summary>
  internal int CellCount => _cells.Count;

  /// <summary>Where <paramref name="strip"/> is in the row, or -1.</summary>
  internal int IndexOf(ToolStripBase strip) {
    for (var i = 0; i < _cells.Count; ++i)
      if (ReferenceEquals(_cells[i].Strip, strip))
        return i;

    return -1;
  }

  /// <summary>The bounds the last arrangement gave <paramref name="strip"/>, or <see langword="null"/> when it is not in the row.</summary>
  internal Rectangle? PlacedBounds(ToolStripBase strip) => this.IndexOf(strip) is var i and >= 0 ? _cells[i].Placed : null;

  /// <summary>The offset along the row just past its strips other than <paramref name="strip"/>.</summary>
  internal int EndOffset(ToolStripBase strip) {
    var horizontal = this.Orientation == Orientation.Horizontal;
    var start = horizontal ? this.DisplayRectangle.X : this.DisplayRectangle.Y;
    var end = 0;
    foreach (var cell in _cells)
      if (!ReferenceEquals(cell.Strip, strip) && cell.Strip.IsVisibleLocal)
        end = Math.Max(end, Math.Max(cell.Requested, (horizontal ? cell.Placed.Right : cell.Placed.Bottom) - start));

    return end;
  }

  /// <summary>Puts <paramref name="strip"/> into the row at <paramref name="along"/>, before the strips that asked for more; a strip of the row moves.</summary>
  internal void JoinRow(ToolStripBase strip, int along) {
    var index = this.IndexOf(strip);
    if (index >= 0)
      _cells.RemoveAt(index);

    // A newcomer goes by the offsets asked for; a strip moving within the row passes a neighbour once it is past the
    // middle of where that one asked to be, so dragging it into the next strip pushes that one along, then they swap.
    var at = 0;
    if (index < 0)
      while (at < _cells.Count && _cells[at].Requested < along)
        ++at;
    else {
      var horizontal = this.Orientation == Orientation.Horizontal;
      while (at < _cells.Count && _cells[at].Requested + (horizontal ? _cells[at].Placed.Width : _cells[at].Placed.Height) / 2 <= along)
        ++at;
    }

    _cells.Insert(at, new(strip, along));
    if (index < 0)
      this.OnControlAdded(strip, at);
  }

  /// <summary>Takes <paramref name="strip"/> out of the row; a row left empty leaves its panel.</summary>
  internal void LeaveRow(ToolStripBase strip) {
    var index = this.IndexOf(strip);
    if (index < 0)
      return;

    _cells.RemoveAt(index);
    this.OnControlRemoved(strip, index);
    this.ToolStripPanel.DropEmptyRow(this);
  }

  /// <summary>Lets every strip go, which then joins a row again at its location.</summary>
  internal void Release() {
    for (var i = _cells.Count - 1; i >= 0; --i) {
      var strip = _cells[i].Strip;
      _cells.RemoveAt(i);
      this.OnControlRemoved(strip, i);
    }
  }

  /// <summary>Whether a strip of the row is shown, so the row takes room.</summary>
  internal bool HasVisibleStrip => this.FirstVisible() is not null;

  private Cell? FirstVisible() {
    foreach (var cell in _cells)
      if (cell.Strip.IsVisibleLocal)
        return cell;

    return null;
  }

  /// <summary>How thick the row is: its thickest shown strip, and its padding.</summary>
  internal int Thickness {
    get {
      var horizontal = this.Orientation == Orientation.Horizontal;
      var thickness = 0;
      foreach (var cell in _cells)
        if (cell.Strip.IsVisibleLocal)
          thickness = Math.Max(thickness, PanelSizeOf(cell.Strip, horizontal).Height);

      var padding = this.Padding;
      return thickness + (horizontal ? padding.Vertical : padding.Horizontal);
    }
  }

  /// <summary>How long the row's shown strips are together, with its padding.</summary>
  internal int NaturalLength {
    get {
      var horizontal = this.Orientation == Orientation.Horizontal;
      var length = 0;
      foreach (var cell in _cells)
        if (cell.Strip.IsVisibleLocal)
          length += PanelSizeOf(cell.Strip, horizontal).Width;

      var padding = this.Padding;
      return length + (horizontal ? padding.Horizontal : padding.Vertical);
    }
  }

  /// <summary>
  /// The size a strip takes in a row, as (length along the row, thickness across it): a tool strip its items' run;
  /// the menu and status strips, which stretch, their present size.
  /// </summary>
  internal static Size PanelSizeOf(ToolStripBase strip, bool horizontal) {
    if (strip is ToolStrip tool)
      return tool.PanelSize();

    return horizontal ? strip.Size : new(strip.Height, strip.Width);
  }

  /// <summary>
  /// Gives the row <paramref name="bounds"/> and places its strips: each at the offset it asked for unless the one
  /// before it reaches further; when they run past the end, the gaps close from the end, and then the strips that
  /// still do not fit shrink. A stretching strip takes what the others leave.
  /// </summary>
  internal void Place(Rectangle bounds) {
    var old = _bounds;
    _bounds = bounds;
    var horizontal = this.Orientation == Orientation.Horizontal;
    var display = this.DisplayRectangle;
    var start = horizontal ? display.X : display.Y;
    var across = horizontal ? display.Y : display.X;
    var length = horizontal ? display.Width : display.Height;
    var count = _cells.Count;
    Span<int> lefts = count <= 32 ? stackalloc int[count] : new int[count];
    Span<int> lengths = count <= 32 ? stackalloc int[count] : new int[count];
    var others = 0;
    for (var i = 0; i < count; ++i)
      if (_cells[i].Strip is { IsVisibleLocal: true, Stretch: false } fixedStrip)
        others += PanelSizeOf(fixedStrip, horizontal).Width;

    var position = 0;
    for (var i = 0; i < count; ++i) {
      var cell = _cells[i];
      if (!cell.Strip.IsVisibleLocal)
        continue;

      var natural = PanelSizeOf(cell.Strip, horizontal).Width;
      lengths[i] = cell.Strip.Stretch ? Math.Max(natural, length - others) : natural;
      lefts[i] = Math.Max(cell.Requested, position);
      position = lefts[i] + lengths[i];
    }

    if (position > length) {
      var limit = length;
      for (var i = count - 1; i >= 0; --i) {
        if (!_cells[i].Strip.IsVisibleLocal)
          continue;

        lefts[i] = Math.Min(lefts[i], limit - lengths[i]);
        limit = lefts[i];
      }

      position = 0;
      for (var i = 0; i < count; ++i) {
        if (!_cells[i].Strip.IsVisibleLocal)
          continue;

        lefts[i] = Math.Max(lefts[i], position);
        if (lefts[i] + lengths[i] > length)
          lengths[i] = Math.Max(Math.Min(lengths[i], length - lefts[i]), _MinimumLength);
        position = lefts[i] + lengths[i];
      }
    }

    for (var i = 0; i < count; ++i) {
      var cell = _cells[i];
      if (!cell.Strip.IsVisibleLocal)
        continue;

      var thickness = PanelSizeOf(cell.Strip, horizontal).Height;
      var placed = horizontal
          ? new Rectangle(start + lefts[i], across, lengths[i], thickness)
          : new Rectangle(across, start + lefts[i], thickness, lengths[i]);
      cell.Placed = placed;
      cell.Strip.Bounds = placed;
    }

    if (old != bounds)
      this.OnBoundsChanged(old, bounds);
    this.OnLayout(_rowsLaidOut);
  }

  /// <summary>A row's engine: the panel places every row, so laying one out lays out its panel.</summary>
  private sealed class RowLayout : LayoutEngine {
    public static readonly RowLayout Instance = new();

    public override bool Layout(object container, LayoutEventArgs layoutEventArgs) {
      ArgumentNullException.ThrowIfNull(container);
      (container as ToolStripPanelRow)?.ToolStripPanel.PerformLayout();
      return false;
    }
  }
}
