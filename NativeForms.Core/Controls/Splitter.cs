using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A bar docked to an edge of its parent, right beside a sibling docked to the same edge: dragging the bar
/// resizes that sibling (its <em>target</em>), and the dock layout moves the bar and whatever fills the rest
/// along with it. <see cref="MinSize"/> keeps the target from shrinking further, <see cref="MinExtra"/> keeps
/// room for the rest of the parent. The drag is live, with a <see cref="SplitterMoving"/> before every step and
/// one <see cref="SplitterMoved"/> on release; Escape cancels it. A click focuses the bar, and the arrow keys
/// across it then move it by 8 px.
/// </summary>
/// <example>
/// <code>
/// // Added in the designer's order: what fills first, the docked target last, so the target docks outermost.
/// form.Controls.AddRange(new TreeView { Dock = DockStyle.Fill }, new Splitter(), new Panel { Dock = DockStyle.Left, Width = 160 });
/// </code>
/// </example>
[DesignerCategory("Containers and layout")]
public class Splitter : OwnerDrawnControl {
  private const int _DefaultThickness = 3;
  private const int _DefaultMinimum = 25;
  private const int _KeyboardStep = 8;

  private bool _dragging;
  private bool _sizingCursor;

  /// <summary>Whether the last real dock was <see cref="DockStyle.Top"/> or <see cref="DockStyle.Bottom"/>; tells
  /// which side carries the bar's thickness when the dock changes.</summary>
  private bool _horizontal;

  /// <summary>The bar's extent across the split axis, as last sized for <see cref="_horizontal"/>.</summary>
  private int _thickness = _DefaultThickness;

  /// <summary>The pointer's split-axis coordinate in the parent when the drag started.</summary>
  private int _dragAnchor;

  /// <summary>The target's size when the drag started, restored by Escape.</summary>
  private int _dragStartSize;

  /// <summary>Creates a 3 px bar docked to the left.</summary>
  public Splitter() {
    this.Size = new(_DefaultThickness, _DefaultThickness);
    this.Dock = DockStyle.Left;
  }

  /// <summary>The border drawn around the bar.</summary>
  public BorderStyle BorderStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = BorderStyle.None;

  /// <summary>The smallest size the target may be dragged to, in pixels along the split axis. At least 0.</summary>
  public int MinSize {
    get => field;
    set => field = Math.Max(0, value);
  } = _DefaultMinimum;

  /// <summary>
  /// The room, in pixels along the split axis, that dragging must leave for the rest of the parent — the part
  /// no control docked to the bar's edge or the opposite one takes. At least 0.
  /// </summary>
  public int MinExtra {
    get => field;
    set => field = Math.Max(0, value);
  } = _DefaultMinimum;

  /// <summary>
  /// The target's size along the split axis, or -1 while the bar has no target (no parent, no visible sibling
  /// docked to the same edge right beside it). Setting it resizes the target within <see cref="MinSize"/> and
  /// <see cref="MinExtra"/> and raises <see cref="SplitterMoved"/>; it does nothing without a target. The
  /// designer does not offer it: the target's own size is what a form stores.
  /// </summary>
  [DesignerBrowsable(false)]
  public int SplitPosition {
    get => this.FindTarget() is { } target ? this.SizeOf(target) : -1;
    set {
      if (this.FindTarget() is not { } target)
        return;

      var size = this.Clamp(target, value);
      if (size == this.SizeOf(target))
        return;

      this.ResizeTarget(target, size);
      this.RaiseSplitterMoved(this.Width / 2, this.Height / 2);
    }
  }

  /// <summary>
  /// Raised before each step of a drag or keyboard move with the pointer and where the bar's upper-left corner
  /// is about to go, in the parent's client coordinates; a handler may change
  /// <see cref="SplitterEventArgs.SplitX"/>/<see cref="SplitterEventArgs.SplitY"/> to move it elsewhere.
  /// </summary>
  public event EventHandler<SplitterEventArgs>? SplitterMoving;

  /// <summary>Raised when a move is committed — on release after a drag, after a keyboard move, or when
  /// <see cref="SplitPosition"/> is set — with the bar's new upper-left corner in the parent.</summary>
  public event EventHandler<SplitterEventArgs>? SplitterMoved;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>It is not typed into: a plain letter goes to the mnemonics.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <summary>The bar takes focus from a click, not from Tab, as in WinForms.</summary>
  private protected override bool DefaultTabStop => false;

  /// <summary>Raises <see cref="SplitterMoving"/>.</summary>
  protected virtual void OnSplitterMoving(SplitterEventArgs e) => this.SplitterMoving?.Invoke(this, e);

  /// <summary>Raises <see cref="SplitterMoved"/>.</summary>
  protected virtual void OnSplitterMoved(SplitterEventArgs e) => this.SplitterMoved?.Invoke(this, e);

  /// <summary>Whether the bar splits along x (docked left or right) rather than along y.</summary>
  private bool SplitsAlongX => this.Dock is DockStyle.Left or DockStyle.Right;

  /// <summary>Whether the bar sits on an edge it can split from.</summary>
  private bool IsDockedToAnEdge => this.Dock is DockStyle.Left or DockStyle.Right or DockStyle.Top or DockStyle.Bottom;

  /// <summary>Keeps the thickness when the bar moves between a vertical and a horizontal edge: the side that
  /// carried it is the side that carries it after.</summary>
  protected override void OnDockChanged(EventArgs e) {
    if (this.IsDockedToAnEdge && !this.SplitsAlongX != _horizontal) {
      _horizontal = !_horizontal;
      this.Size = _horizontal ? new(this.Width, _thickness) : new(_thickness, this.Height);
    }

    this.UpdateSizingCursor(false);
    base.OnDockChanged(e);
  }

  /// <summary>Remembers the thickness while the dock and the side carrying it agree; the relayout a dock
  /// change triggers runs before <see cref="OnDockChanged"/> and has stretched that side already.</summary>
  private protected override void OnBoundsChanged() {
    if (this.IsDockedToAnEdge && this.SplitsAlongX != _horizontal)
      _thickness = _horizontal ? this.Height : this.Width;

    base.OnBoundsChanged();
  }

  /// <summary>
  /// The visible sibling docked to the same edge whose inner side touches the bar — the control the dock
  /// layout placed right before it. <see langword="null"/> without a parent or such a sibling.
  /// </summary>
  private Control? FindTarget() {
    if (this.Parent is not { } parent || !this.IsDockedToAnEdge)
      return null;

    var dock = this.Dock;
    var bounds = this.Bounds;
    var siblings = parent.Controls;
    for (var i = 0; i < siblings.Count; ++i) {
      var sibling = siblings[i];
      if (ReferenceEquals(sibling, this) || sibling.Dock != dock || !sibling.IsVisibleLocal)
        continue;

      var touches = dock switch {
        DockStyle.Left => sibling.Bounds.Right == bounds.Left,
        DockStyle.Right => sibling.Left == bounds.Right,
        DockStyle.Top => sibling.Bounds.Bottom == bounds.Top,
        _ => sibling.Top == bounds.Bottom,
      };
      if (touches)
        return sibling;
    }

    return null;
  }

  private int SizeOf(Control target) => this.SplitsAlongX ? target.Width : target.Height;

  /// <summary>
  /// Clamps a target size to <see cref="MinSize"/> and to what leaves <see cref="MinExtra"/> for the rest:
  /// the parent's extent along the axis less everything docked to either end of it is the room left over,
  /// and the target may grow into all of it but <see cref="MinExtra"/>.
  /// </summary>
  private int Clamp(Control target, int size) {
    var parent = this.Parent!;
    var alongX = this.SplitsAlongX;
    var display = parent.DisplayRectangle;
    var free = alongX ? display.Width : display.Height;
    var siblings = parent.Controls;
    for (var i = 0; i < siblings.Count; ++i) {
      var sibling = siblings[i];
      if (!sibling.IsVisibleLocal)
        continue;

      if (alongX ? sibling.Dock is DockStyle.Left or DockStyle.Right : sibling.Dock is DockStyle.Top or DockStyle.Bottom)
        free -= alongX ? sibling.Width : sibling.Height;
    }

    var maximum = Math.Max(this.MinSize, this.SizeOf(target) + free - this.MinExtra);
    return Math.Clamp(size, this.MinSize, maximum);
  }

  private void ResizeTarget(Control target, int size) {
    if (this.SplitsAlongX)
      target.Width = size;
    else
      target.Height = size;
  }

  /// <summary>Where the bar's upper-left corner lands, in the parent, when the target takes <paramref name="size"/>.</summary>
  private Point SplitPointFor(Control target, int size) => this.Dock switch {
    DockStyle.Left => new(target.Left + size, this.Top),
    DockStyle.Right => new(target.Bounds.Right - size - this.Width, this.Top),
    DockStyle.Top => new(this.Left, target.Top + size),
    _ => new(this.Left, target.Bounds.Bottom - size - this.Height),
  };

  /// <summary>The target size that puts the bar's upper-left corner at <paramref name="split"/>.</summary>
  private int SizeFor(Control target, Point split) => this.Dock switch {
    DockStyle.Left => split.X - target.Left,
    DockStyle.Right => target.Bounds.Right - split.X - this.Width,
    DockStyle.Top => split.Y - target.Top,
    _ => target.Bounds.Bottom - split.Y - this.Height,
  };

  /// <summary>
  /// Offers a target size to <see cref="SplitterMoving"/> and applies what the handlers leave, clamped again;
  /// returns whether the target changed.
  /// </summary>
  private bool Propose(Control target, int size, int pointerX, int pointerY) {
    size = this.Clamp(target, size);
    if (size == this.SizeOf(target))
      return false;

    var split = this.SplitPointFor(target, size);
    var e = new SplitterEventArgs(pointerX, pointerY, split.X, split.Y);
    this.OnSplitterMoving(e);
    size = this.Clamp(target, this.SizeFor(target, new(e.SplitX, e.SplitY)));
    if (size == this.SizeOf(target))
      return false;

    this.ResizeTarget(target, size);
    return true;
  }

  private void RaiseSplitterMoved(int pointerX, int pointerY) => this.OnSplitterMoved(new(pointerX, pointerY, this.Left, this.Top));

  /// <summary>The pointer's split-axis coordinate in the parent: the bar moves under the pointer while it is
  /// dragged, so its own client coordinates would drift.</summary>
  private int PointerInParent(MouseEventArgs e) => this.SplitsAlongX ? this.Left + e.X : this.Top + e.Y;

  /// <summary>Pushes (or releases) the sizing cursor; only transitions reach the peer.</summary>
  private void UpdateSizingCursor(bool show) {
    if (_sizingCursor == show)
      return;

    _sizingCursor = show;
    this.SetRegionCursor(show ? (this.SplitsAlongX ? Cursors.SizeWE : Cursors.SizeNS) : null);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left || this.FindTarget() is not { } target)
      return;

    _dragging = true;
    _dragAnchor = this.PointerInParent(e);
    _dragStartSize = this.SizeOf(target);
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (!_dragging) {
      this.UpdateSizingCursor(this.IsDockedToAnEdge);
      return;
    }

    if (this.FindTarget() is not { } target)
      return;

    var delta = this.PointerInParent(e) - _dragAnchor;
    var grows = this.Dock is DockStyle.Left or DockStyle.Top ? delta : -delta;
    this.Propose(target, _dragStartSize + grows, e.X, e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    if (!_dragging)
      return;

    _dragging = false;
    this.RaiseSplitterMoved(e.X, e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    if (!_dragging)
      this.UpdateSizingCursor(false);
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.KeyCode == Keys.Escape && _dragging) {
      _dragging = false;
      if (this.FindTarget() is { } dragged)
        this.ResizeTarget(dragged, _dragStartSize);

      e.Handled = true;
      return;
    }

    var direction = (this.Dock, e.KeyCode) switch {
      (DockStyle.Left, Keys.Right) or (DockStyle.Right, Keys.Left) or (DockStyle.Top, Keys.Down) or (DockStyle.Bottom, Keys.Up) => 1,
      (DockStyle.Left, Keys.Left) or (DockStyle.Right, Keys.Right) or (DockStyle.Top, Keys.Up) or (DockStyle.Bottom, Keys.Down) => -1,
      _ => 0,
    };
    if (direction == 0 || this.FindTarget() is not { } target)
      return;

    e.Handled = true;
    var centerX = this.Width / 2;
    var centerY = this.Height / 2;
    if (this.Propose(target, this.SizeOf(target) + (direction * _KeyboardStep), centerX, centerY))
      this.RaiseSplitterMoved(centerX, centerY);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    g.FillRectangle(this.BackColor, new Rectangle(0, 0, this.Width, this.Height));
    switch (this.BorderStyle) {
      case BorderStyle.FixedSingle:
        g.DrawRectangle(this.Theme.Border, new Rectangle(0, 0, this.Width - 1, this.Height - 1));
        break;
      case BorderStyle.Fixed3D:
        g.DrawLine(this.Theme.Border, 0, 0, this.Width - 1, 0);
        g.DrawLine(this.Theme.Border, 0, 0, 0, this.Height - 1);
        break;
      case BorderStyle.None:
      default:
        break;
    }
  }
}
