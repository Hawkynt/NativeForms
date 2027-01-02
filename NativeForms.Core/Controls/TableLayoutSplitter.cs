using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A bar in a cell of a <see cref="TableLayoutPanel"/> that resizes the columns or rows beside it: percent tracks share what
/// they have anew, any other track changes by the distance and becomes a fixed one. The drag is live, Escape takes it back,
/// and the arrow keys move the bar while it has the focus.
/// </summary>
/// <remarks>
/// It fills its cell unless <see cref="Control.Dock"/> or <see cref="Control.Anchor"/> put it at an edge, where it can share
/// the cell with other controls. Its place also says what it resizes while <see cref="ResizeDirection"/> and
/// <see cref="ResizeBehavior"/> leave that open.
/// </remarks>
/// <example>
/// <code>
/// table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
/// table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 5));
/// table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
/// table.Controls.Add(new TableLayoutSplitter(), 1, 0);
/// </code>
/// </example>
[DesignerCategory("Containers and layout")]
public class TableLayoutSplitter : OwnerDrawnControl {
  private const int _DefaultThickness = 5;

  /// <summary>A drag under way.</summary>
  /// <param name="Columns">Whether it goes along the columns.</param>
  /// <param name="Anchor">Where the pointer went down, in the table.</param>
  /// <param name="Lengths">The lengths of the tracks then.</param>
  private sealed record Drag(bool Columns, int Anchor, TableLayoutPanel.TrackLength[] Lengths) {
    /// <summary>How far the tracks have gone.</summary>
    internal int Moved { get; set; }
  }

  private Drag? _drag;
  private bool _sizingCursor;

  /// <summary>Creates a bar that fills its cell.</summary>
  public TableLayoutSplitter() {
    this.Size = new(_DefaultThickness, _DefaultThickness);
    this.Dock = DockStyle.Fill;
  }

  /// <summary>Whether it resizes columns or rows.</summary>
  public TableResizeDirection ResizeDirection {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.UpdateSizingCursor(false);
    }
  } = TableResizeDirection.Auto;

  /// <summary>Which two tracks it resizes.</summary>
  public TableResizeBehavior ResizeBehavior { get; set; } = TableResizeBehavior.BasedOnAlignment;

  /// <summary>The steps a drag moves in, in pixels.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is below 1.</exception>
  public int DragIncrement {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
      field = value;
    }
  } = 1;

  /// <summary>How far an arrow key moves it, in pixels.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is below 1.</exception>
  public int KeyboardIncrement {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
      field = value;
    }
  } = 10;

  /// <summary>Raised when a drag that moved it ends, and after each move by a key, with its new upper-left corner in the table.</summary>
  public event EventHandler<SplitterEventArgs>? SplitterMoved;

  /// <summary>Raises <see cref="SplitterMoved"/>.</summary>
  protected virtual void OnSplitterMoved(SplitterEventArgs e) => this.SplitterMoved?.Invoke(this, e);

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Separator;

  /// <summary>It touches what it is between.</summary>
  private protected override Padding WindowsFormsMargin => Padding.Empty;

  /// <summary>It is not typed into: a plain letter goes to the mnemonics.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData) => this.StepOf(keyData) != 0 || base.IsInputKey(keyData);

  /// <summary>Where it sits along an axis of its cell: -1 at the near edge, 1 at the far one, 0 in the middle, <see langword="null"/> when it stretches.</summary>
  private int? PlaceAlong(bool horizontal) {
    var (near, far) = horizontal ? (AnchorStyles.Left, AnchorStyles.Right) : (AnchorStyles.Top, AnchorStyles.Bottom);
    var edges = (this.Dock, horizontal) switch {
      (DockStyle.Left, true) or (DockStyle.Top, false) => near,
      (DockStyle.Right, true) or (DockStyle.Bottom, false) => far,
      (DockStyle.None, _) when this.IsAnchorAssigned || this.Parent is TableLayoutPanel { CellLayout: TableLayoutPanelCellLayout.WindowsForms } => this.Anchor & (near | far),
      _ => near | far,
    };
    return edges == (near | far) ? null : edges == near ? -1 : edges == far ? 1 : 0;
  }

  private bool ResizesColumns => this.ResizeDirection switch {
    TableResizeDirection.Columns => true,
    TableResizeDirection.Rows => false,
    _ => this.PlaceAlong(horizontal: true) is not null || this.PlaceAlong(horizontal: false) is null && this.Width <= this.Height,
  };

  private bool TryGetSplit(bool columns, out TableLayoutPanel table, out TableLayoutPanel.SplitTracks split) {
    table = (this.Parent as TableLayoutPanel)!;
    split = default;
    var behavior = this.ResizeBehavior != TableResizeBehavior.BasedOnAlignment ? this.ResizeBehavior : this.PlaceAlong(columns) switch {
      -1 => TableResizeBehavior.PreviousAndCurrent,
      1 => TableResizeBehavior.CurrentAndNext,
      _ => TableResizeBehavior.PreviousAndNext,
    };
    return table is not null && table.TryGetSplit(this, columns, behavior, out split);
  }

  /// <summary>Whether the columns run from the right.</summary>
  private bool RunsFromTheRight => this.Parent is { IsMirrored: true };

  /// <summary>The pointer in the table: the bar moves under it, so its place in the bar would drift.</summary>
  private int PointerInTable(bool columns, MouseEventArgs e)
    => !columns ? this.Top + e.Y : this.Left + (this.RunsFromTheRight ? this.Width - 1 - e.X : e.X);

  /// <summary>The direction an arrow key moves it in, 0 for any other key.</summary>
  private int StepOf(Keys key) => (key, this.ResizesColumns) switch {
    (Keys.Right, true) => this.RunsFromTheRight ? -1 : 1,
    (Keys.Left, true) => this.RunsFromTheRight ? 1 : -1,
    (Keys.Down, false) => 1,
    (Keys.Up, false) => -1,
    _ => 0,
  };

  /// <summary>Pushes (or releases) the sizing cursor; only transitions reach the peer.</summary>
  private void UpdateSizingCursor(bool show) {
    if (_sizingCursor == show)
      return;

    _sizingCursor = show;
    this.SetRegionCursor(show ? this.ResizesColumns ? Cursors.SizeWE : Cursors.SizeNS : null);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    this.Focus();
    var columns = this.ResizesColumns;
    if (e.Button == MouseButtons.Left && this.TryGetSplit(columns, out var table, out _))
      _drag = new(columns, this.PointerInTable(columns, e), table.GetTrackLengths(columns));
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (_drag is not { } drag) {
      this.UpdateSizingCursor(this.Parent is TableLayoutPanel);
      return;
    }

    if (!this.TryGetSplit(drag.Columns, out var table, out var split))
      return;

    var steps = (int)Math.Round((this.PointerInTable(drag.Columns, e) - drag.Anchor) / (double)this.DragIncrement);
    var track = table.IsShare(drag.Columns, split.First) && !table.IsShare(drag.Columns, split.Second) ? split.Second : split.First;
    var before = table.TrackSize(drag.Columns, track);
    if (table.MoveSplit(split, steps * this.DragIncrement - drag.Moved))
      drag.Moved += (table.TrackSize(drag.Columns, track) - before) * (track == split.First ? 1 : -1);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    if (e.Button != MouseButtons.Left || _drag is not { } drag)
      return;

    _drag = null;
    if (drag.Moved != 0)
      this.OnSplitterMoved(new(e.X, e.Y, this.Left, this.Top));
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    if (_drag is null)
      this.UpdateSizingCursor(false);
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    base.OnKeyDown(e);
    if (e.Handled)
      return;

    if (_drag is { } drag) {
      if (e.KeyCode == Keys.Escape) {
        this.Cancel(drag);
        e.Handled = true;
      }

      return;
    }

    if (this.StepOf(e.KeyData) is not 0 and var step)
      e.Handled = this.MoveBy(step * this.KeyboardIncrement);
  }

  /// <summary>Ends a drag and gives the tracks back the lengths they had before it.</summary>
  private void Cancel(Drag drag) {
    _drag = null;
    (this.Parent as TableLayoutPanel)?.RestoreTrackLengths(drag.Columns, drag.Lengths);
  }

  /// <summary>Moves it as a key does.</summary>
  /// <returns>Whether there are tracks it can move.</returns>
  internal bool MoveBy(int distance) {
    if (!this.TryGetSplit(this.ResizesColumns, out var table, out var split))
      return false;

    if (table.MoveSplit(split, distance))
      this.OnSplitterMoved(new(this.Width / 2, this.Height / 2, this.Left, this.Top));
    return true;
  }

  /// <inheritdoc/>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    if (_drag is { } drag)
      this.Cancel(drag);
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var bounds = new Rectangle(0, 0, this.Width, this.Height);
    e.Graphics.FillRectangle(this.BackColor, bounds);
    if (this.Focused)
      GlyphRenderer.DrawFocusRing(e.Graphics, this.Theme, bounds);
  }
}
