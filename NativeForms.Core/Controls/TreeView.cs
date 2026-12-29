using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn tree view painted in the native theme: hierarchical <see cref="TreeNode"/>s with
/// expand/collapse glyphs, optional connector lines, per-node icons from an <see cref="ImageList"/>,
/// optional check boxes, single selection and wheel/keyboard scrolling. The expanded part of the tree
/// is flattened into a list of visible rows and painting is virtualized to the rows intersecting the
/// client area, so it stays cheap for very large trees.
/// </summary>
/// <remarks>
/// Connector lines are drawn solid in the theme's disabled-text color because <see cref="IGraphics"/>
/// has no dashed strokes. Label editing (<c>LabelEdit</c>/<c>BeginEdit</c>, F2) overlays a hosted text box,
/// multi-selection, and a virtual-mode node API.
/// </remarks>
public partial class TreeView : OwnerDrawnControl, ITreeNodeHost {
  /// <summary>The Windows Forms default of 121×97.</summary>
  protected override Size DefaultSize => new(121, 97);

  /// <summary>
  /// Whether the control mirrors its layout when <see cref="Control.RightToLeft"/> resolves to
  /// <see cref="NativeForms.RightToLeft.Yes"/>: nodes indent from the right, with their glyphs and icons to the right of the text. Painting, mouse coordinates and hosted children
  /// are mirrored together, so the control's own coordinates run from the right. Off by default, as in
  /// Windows Forms; without it only the text direction changes.
  /// </summary>
  public bool RightToLeftLayout {
    get => this.RightToLeftLayoutValue;
    set => this.SetRightToLeftLayout(value);
  }

  /// <summary>Raised after <see cref="RightToLeftLayout"/> changed.</summary>
  public event EventHandler? RightToLeftLayoutChanged {
    add => this.AddHandler(RightToLeftLayoutChangedEvent, value);
    remove => this.RemoveHandler(RightToLeftLayoutChangedEvent, value);
  }

  /// <summary>Raises <see cref="RightToLeftLayoutChanged"/>.</summary>
  protected virtual void OnRightToLeftLayoutChanged(EventArgs e) => this.RaiseEvent(RightToLeftLayoutChangedEvent, e);

  /// <inheritdoc/>
  private protected override bool SupportsRightToLeftLayout => true;

  /// <inheritdoc/>
  private protected override void RaiseRightToLeftLayoutChanged() => this.OnRightToLeftLayoutChanged(EventArgs.Empty);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Tree;

  private int CheckCellWidth => this.Theme.CheckBoxSize + 4;
  private const int _IconGap = 4;
  private const int _TextPad = 2;

  private const int _DragThreshold = 4;   // pixels the pointer must travel before a press becomes a drag

  private readonly TreeRowList _rows;
  private TreeNode? _selectedNode;
  private bool _selectionRemoved; // the last structural change took the selected node out
  private int? _itemHeight;
  private TreeNode? _lastClickNode;
  private long _lastClickTicks;
  private TextBox? _labelEditor;
  private TreeNode? _editNode;

  // Drag-and-drop state. All null/zero until a press on a node with AllowDrop on.
  private TreeNode? _pressedNode;   // node under the last left or right press — a drag candidate
  private MouseButtons _pressButton; // the button of that press, for ItemDrag
  private int _pressX, _pressY;
  private TreeNode? _clickNode;     // node under the last press, until its release raises NodeMouseClick
  private TreeNode? _dragNode;      // the node being dragged (non-null iff a drag is in flight)
  private TreeNode? _tipNode;       // the node whose tip is armed or showing
  private HoverTip? _tip;
  private TreeNode? _dropTarget;    // node the pointer is over this frame
  private int _dropRow;             // its flattened row index, for placing the marker
  private TreeViewDropLocation _dropLocation;
  private bool _dropValid;          // whether the current target accepts the drop (drawn + droppable)
  private Point _dragPoint;         // the pointer, for the translucent drag image
  private Timer? _autoExpandTimer;

  /// <summary>Creates a tree view.</summary>
  public TreeView() {
    this.Nodes = new(this);
    _rows = new(this.Nodes, () => this.VisibleRowCount);
  }

  /// <summary>An unset <see cref="Control.BackColor"/> resolves to the theme's field background.</summary>
  private protected override Color FallbackBackColor => this.Theme.FieldBackground;

  /// <summary>The root nodes. Mutating any level of the hierarchy re-flattens and repaints.</summary>
  public TreeNodeCollection Nodes { get; }

  /// <summary>The selected node, or <see langword="null"/>. Setting it scrolls the node into view. With
  /// <see cref="ControlBehavior.WindowsForms"/> a node selected before the tree is shown raises <see cref="BeforeSelect"/> and
  /// <see cref="AfterSelect"/> when it is.</summary>
  /// <exception cref="ArgumentException">The node belongs to a different tree.</exception>
  public TreeNode? SelectedNode {
    get => _selectedNode;
    set {
      if (ReferenceEquals(_selectedNode, value))
        return;

      if (value is not null && !ReferenceEquals(value.Host, this))
        throw new ArgumentException("The node is not attached to this tree.", nameof(value));

      var told = this.TellsOfChanges;
      if (value is not null && told) {
        var pending = new TreeViewCancelEventArgs(value, false, TreeGesture.Current);
        this.OnBeforeSelect(pending);
        if (pending.Cancel)
          return;
      }

      _selectedNode = value;
      if (value is not null)
        this.ScrollNodeIntoView(value);

      this.Invalidate();
      if (value is not null) {
        this.NotifyAccessibleNode(value, AccessibleEvent.Selection);
        if (this.Focused)
          this.NotifyAccessibleNode(value, AccessibleEvent.Focus);

        if (told)
          this.OnAfterSelect(new TreeViewEventArgs(value, TreeGesture.Current));
        else
          this.TellBindings(nameof(this.SelectedNode));
      }
    }
  }

  /// <inheritdoc/>
  /// <remarks>With <see cref="ControlBehavior.WindowsForms"/> tells of the nodes that were expanded and selected before.</remarks>
  protected override void OnCreateControl() {
    if (Application.FollowsWindowsForms)
      this.TellOfState();

    base.OnCreateControl();
  }

  private void TellOfState() {
    for (var i = this.Nodes.Count - 1; i >= 0; --i)
      if (i < this.Nodes.Count) // a handler may take nodes out
        this.Nodes[i].TellExpanded();

    if (_selectedNode is { } node) {
      _selectedNode = null;
      this.SelectedNode = node;
    }
  }

  /// <summary>Whether every node shows a themed check box. Defaults to <see langword="false"/>.</summary>
  public bool CheckBoxes {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The icon store for <see cref="TreeNode.ImageIndex"/>, or <see langword="null"/> for no icons.</summary>
  public ImageList? ImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.BindImageListAnimation(field, value);
      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The pixel height of a row (also the indent per level while <see cref="Indent"/> is unset).
  /// Defaults to the theme row height.</summary>
  public int ItemHeight {
    get => _itemHeight ?? this.Theme.RowHeight;
    set {
      _itemHeight = Math.Max(1, value);
      this.Invalidate();
    }
  }

  /// <summary>Whether connector lines are drawn between nodes. Defaults to <see langword="true"/>.</summary>
  public bool ShowLines {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = true;

  /// <summary>Whether expand/collapse glyphs are drawn for parent nodes. Defaults to <see langword="true"/>.</summary>
  public bool ShowPlusMinus {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = true;

  /// <summary>
  /// Whether root nodes get their own glyph/line cell. When <see langword="false"/>, everything
  /// shifts one indent level left and roots lose their glyphs. Defaults to <see langword="true"/>.
  /// </summary>
  public bool ShowRootLines {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = true;

  /// <summary>
  /// Whether nodes can be dragged within the tree to reorder or reparent them, with a live insertion
  /// marker. Off by default. While on, pressing a node and dragging past a few pixels starts a drag
  /// (<see cref="ItemDrag"/>); the pointer's position within the target row picks above / onto / below;
  /// <see cref="NodeDragOver"/> can reject a target and <see cref="NodeDrop"/> can veto the release. A
  /// node is never droppable into its own subtree. This is intra-tree node movement, distinct from the
  /// cross-control <see cref="Control.AllowDrop"/> data drag.
  /// </summary>
  public bool AllowReorder {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (!value)
        this.CancelDrag();
    }
  }

  /// <summary>
  /// How long the pointer must dwell on a collapsed node while dragging before it auto-expands, in
  /// milliseconds. Defaults to 700; set to 0 to disable hover-expansion. Only active during a drag.
  /// </summary>
  public int AutoExpandDelay {
    get => field;
    set => field = Math.Max(0, value);
  } = 700;

  /// <summary>
  /// Whether a drag carries a translucent image of the dragged node (its icon and label) under the
  /// pointer, MWTreeView-style. On by default; set to <see langword="false"/> for a marker-only drag.
  /// </summary>
  public bool ShowDragImage { get; set; } = true;

  /// <summary>Whether a node's <see cref="TreeNode.ToolTipText"/> pops up while the pointer rests on
  /// it, with the <see cref="ToolTip"/> component's delays. Off by default, as in Windows Forms.</summary>
  public bool ShowNodeToolTips {
    get => field;
    set {
      field = value;
      if (!value)
        this.HideNodeTip();
    }
  }

  /// <summary>
  /// Raised when a node starts being dragged: a left or right press on it travelled past the drag threshold.
  /// <see cref="ItemDragEventArgs.Item"/> is the <see cref="TreeNode"/>, <see cref="ItemDragEventArgs.Button"/>
  /// the button held. The usual handler calls <see cref="Control.DoDragDrop(object, DragDropEffects)"/>; with
  /// <see cref="AllowReorder"/> on, a left drag then moves the node within the tree.
  /// </summary>
  public event EventHandler<ItemDragEventArgs>? ItemDrag;

  /// <summary>Raised continuously as the drop target changes during a drag; set
  /// <see cref="TreeNodeDragEventArgs.Cancel"/> to reject the current target (no marker, no drop).</summary>
  public event EventHandler<TreeNodeDragEventArgs>? NodeDragOver;

  /// <summary>Raised when a dragged node is released over a valid target; set
  /// <see cref="TreeNodeDragEventArgs.Cancel"/> to abort the move.</summary>
  public event EventHandler<TreeNodeDragEventArgs>? NodeDrop;

  /// <summary>The index of the first visible row in the flattened tree (scroll position).</summary>
  public int TopIndex => _rows.TopIndex;

  /// <summary>The number of rows the expanded part of the tree currently occupies.</summary>
  public int VisibleNodeCount => _rows.Count;

  /// <summary>
  /// The node whose row contains the given client coordinates, or <see langword="null"/> below the
  /// last row or outside the client area. The whole row width counts, indent and glyph cell included —
  /// the same row a press there would act on. A drop target converts
  /// <see cref="DragEventArgs.X"/>/<see cref="DragEventArgs.Y"/> (screen space) to client space first.
  /// </summary>
  public TreeNode? GetNodeAt(int x, int y) {
    // Checked explicitly: integer division truncates toward zero, so y = -1 would land on the top row.
    if (x < 0 || y < 0 || x >= this.Width || y >= this.Height)
      return null;

    var row = _rows.TopIndex + (y / this.ItemHeight);
    return row < _rows.Count ? _rows[row] : null;
  }

  /// <summary>The node whose row contains the given client point; see <see cref="GetNodeAt(int, int)"/>.</summary>
  public TreeNode? GetNodeAt(Point pt) => this.GetNodeAt(pt.X, pt.Y);

  /// <summary>A right-click on a node's row opens the node's <see cref="TreeNode.ContextMenuStrip"/>, if it has one.</summary>
  private protected override ContextMenuStrip? ContextMenuAt(Point location)
      => this.GetNodeAt(location.X, location.Y)?.ContextMenuStrip ?? base.ContextMenuAt(location);

  /// <summary>Raised before <see cref="SelectedNode"/> changes to a node — on every selection path,
  /// mouse, keyboard and assignment alike; set <see cref="TreeViewCancelEventArgs.Cancel"/> to keep
  /// the current selection.</summary>
  public event EventHandler<TreeViewCancelEventArgs>? BeforeSelect;

  /// <summary>Raised after <see cref="SelectedNode"/> changes to a node.</summary>
  public event EventHandler<TreeViewEventArgs>? AfterSelect;

  /// <summary>Raised before a node expands; set <see cref="TreeViewCancelEventArgs.Cancel"/> to veto.</summary>
  public event EventHandler<TreeViewCancelEventArgs>? BeforeExpand;

  /// <summary>Raised after a node expanded.</summary>
  public event EventHandler<TreeViewEventArgs>? AfterExpand;

  /// <summary>Raised before a node collapses; set <see cref="TreeViewCancelEventArgs.Cancel"/> to veto.</summary>
  public event EventHandler<TreeViewCancelEventArgs>? BeforeCollapse;

  /// <summary>Raised after a node collapsed.</summary>
  public event EventHandler<TreeViewEventArgs>? AfterCollapse;

  /// <summary>Raised before a node's <see cref="TreeNode.Checked"/> state changes; set
  /// <see cref="TreeViewCancelEventArgs.Cancel"/> to keep the current state.</summary>
  public event EventHandler<TreeViewCancelEventArgs>? BeforeCheck;

  /// <summary>Raised after a node's <see cref="TreeNode.Checked"/> state changed.</summary>
  public event EventHandler<TreeViewEventArgs>? AfterCheck;

  /// <summary>Expands every node of the tree.</summary>
  public void ExpandAll() {
    for (var i = 0; i < this.Nodes.Count; ++i)
      this.Nodes[i].ExpandAll();
  }

  /// <summary>Collapses every node of the tree, descendants included.</summary>
  public void CollapseAll() {
    for (var i = 0; i < this.Nodes.Count; ++i)
      this.Nodes[i].Collapse(ignoreChildren: false);
  }

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>Enter toggles the selected node, so it stays out of the form's AcceptButton routing.</summary>
  protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter;

  /// <summary>The number of fully visible rows in the client area.</summary>
  protected int VisibleRowCount => Math.Max(1, this.Height / this.ItemHeight);

  /// <summary>Raises <see cref="BeforeSelect"/>.</summary>
  protected virtual void OnBeforeSelect(TreeViewCancelEventArgs e) => this.BeforeSelect?.Invoke(this, e);

  /// <summary>Raises <see cref="AfterSelect"/>.</summary>
  protected virtual void OnAfterSelect(TreeViewEventArgs e) => this.AfterSelect?.Invoke(this, e);

  /// <summary>Raises <see cref="BeforeExpand"/>.</summary>
  protected virtual void OnBeforeExpand(TreeViewCancelEventArgs e) => this.BeforeExpand?.Invoke(this, e);

  /// <summary>Raises <see cref="AfterExpand"/>.</summary>
  protected virtual void OnAfterExpand(TreeViewEventArgs e) => this.AfterExpand?.Invoke(this, e);

  /// <summary>Raises <see cref="BeforeCollapse"/>.</summary>
  protected virtual void OnBeforeCollapse(TreeViewCancelEventArgs e) => this.BeforeCollapse?.Invoke(this, e);

  /// <summary>Raises <see cref="AfterCollapse"/>.</summary>
  protected virtual void OnAfterCollapse(TreeViewEventArgs e) => this.AfterCollapse?.Invoke(this, e);

  /// <summary>Raises <see cref="BeforeCheck"/>.</summary>
  protected virtual void OnBeforeCheck(TreeViewCancelEventArgs e) => this.BeforeCheck?.Invoke(this, e);

  /// <summary>Raises <see cref="AfterCheck"/>.</summary>
  protected virtual void OnAfterCheck(TreeViewEventArgs e) => this.AfterCheck?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemDrag"/>.</summary>
  protected virtual void OnItemDrag(ItemDragEventArgs e) => this.ItemDrag?.Invoke(this, e);

  /// <summary>Raises <see cref="NodeDragOver"/>.</summary>
  protected virtual void OnNodeDragOver(TreeNodeDragEventArgs e) => this.NodeDragOver?.Invoke(this, e);

  /// <summary>Raises <see cref="NodeDrop"/>.</summary>
  protected virtual void OnNodeDrop(TreeNodeDragEventArgs e) => this.NodeDrop?.Invoke(this, e);

  void ITreeNodeHost.OnBeforeCheck(TreeViewCancelEventArgs e) => this.OnBeforeCheck(e);
  void ITreeNodeHost.OnBeforeExpand(TreeViewCancelEventArgs e) {
    if (this.TellsOfChanges) // else OnCreateControl tells of it
      this.OnBeforeExpand(e);
  }

  void ITreeNodeHost.OnAfterExpand(TreeViewEventArgs e) {
    this.NotifyAccessibleNode(e.Node, AccessibleEvent.StateChange);
    if (this.TellsOfChanges)
      this.OnAfterExpand(e);
  }

  void ITreeNodeHost.OnBeforeCollapse(TreeViewCancelEventArgs e) {
    if (this.TellsOfChanges)
      this.OnBeforeCollapse(e);
  }

  void ITreeNodeHost.OnAfterCollapse(TreeViewEventArgs e) {
    this.NotifyAccessibleNode(e.Node, AccessibleEvent.StateChange);
    if (this.TellsOfChanges)
      this.OnAfterCollapse(e);
  }

  /// <summary>Windows Forms raises no select event for it.</summary>
  void ITreeNodeHost.SelectCollapsed(TreeNode node) {
    if (!Application.FollowsWindowsForms) {
      this.SelectedNode = node;
      return;
    }

    _selectedNode = node;
    this.ScrollNodeIntoView(node);
    this.NotifyAccessibleNode(node, AccessibleEvent.Selection);
    this.Invalidate();
    this.TellBindings(nameof(this.SelectedNode));
  }

  /// <summary>The selected node was taken out: as Windows Forms has it, in a shown tree its next sibling takes over, else the parent, and of the roots the previous one.</summary>
  void ITreeNodeHost.OnNodeRemoved(TreeNodeCollection siblings, int index, TreeNode? parent) {
    if (!_selectionRemoved)
      return;

    _selectionRemoved = false;
    if (this.IsRealized && _selectedNode is null && Application.FollowsWindowsForms)
      this.SelectedNode = index < siblings.Count ? siblings[index] : parent ?? (index > 0 ? siblings[index - 1] : null);
  }

  void ITreeNodeHost.OnStructureChanged() => this.OnStructureChanged();
  void ITreeNodeHost.OnNodeChecked(TreeNode node) => this.OnNodeChecked(node);
  void ITreeNodeHost.ScrollNodeIntoView(TreeNode node) => this.ScrollNodeIntoView(node);

  /// <summary>Called by nodes/collections after any structural change: re-flatten lazily and repaint.</summary>
  internal void OnStructureChanged() {
    _rows.MarkDirty();
    this.NotifyAccessible(AccessibleEvent.Reorder);
    _selectionRemoved = _selectedNode is not null && !ReferenceEquals(_selectedNode.Host, this);
    if (_selectionRemoved)
      _selectedNode = null;

    this.Invalidate();
  }

  /// <summary>Called by a node after its check state changed.</summary>
  internal void OnNodeChecked(TreeNode node) {
    this.Invalidate();
    this.NotifyAccessibleNode(node, AccessibleEvent.StateChange);
    this.OnAfterCheck(new TreeViewEventArgs(node, TreeGesture.Current));
  }

  /// <summary>Scrolls so the given (visible) node's row is inside the client area.</summary>
  internal void ScrollNodeIntoView(TreeNode node) {
    if (this.Scrollable && _rows.ScrollIntoView(node))
      this.Invalidate();
  }

  /// <summary>The left edge of a node's glyph/line cell; negative when that cell is suppressed.</summary>
  private int GlyphCellLeft(TreeNode node)
      => (this.ShowRootLines ? node.Level : node.Level - 1) * this.Indent;

  /// <summary>Where the parts of a node's row start, left to right: the glyph cell, the check box or state image,
  /// the icon and the label. A part the node does not show has a left of -1.</summary>
  private readonly record struct RowLayout(int GlyphLeft, int ContentLeft, int CheckLeft, int StateLeft, int StateIndex, int IconLeft, int IconIndex, int TextLeft) {
    /// <summary>The right edge of the check cell (a check box or the state image standing in for it).</summary>
    public int CheckRight => this.IconLeft >= 0 ? this.IconLeft : this.TextLeft;
  }

  /// <summary>Lays out a node's row the way <see cref="PaintRow"/> draws it and the mouse hit-tests it.</summary>
  private RowLayout LayoutRow(TreeNode node, bool selected, int rowHeight) {
    var glyphLeft = this.GlyphCellLeft(node);
    var x = glyphLeft + this.Indent;
    var contentLeft = x;
    var iconCell = (rowHeight - 4) + _IconGap;
    var backend = this.Backend;

    int checkLeft = -1, stateLeft = -1, stateIndex = -1;
    var states = this.StateImageList;
    if (this.CheckBoxes) {
      if (states is not null && backend is not null && states.Count > 0) {
        stateLeft = x;
        stateIndex = node.Checked && states.Count > 1 ? 1 : 0;
        x += iconCell;
      } else {
        checkLeft = x;
        x += CheckCellWidth;
      }
    } else if (states is not null && backend is not null) {
      var index = ImageList.ResolveIndex(states, node.StateImageIndex, node.StateImageKey);
      if (index >= 0 && index < states.Count) {
        stateLeft = x;
        stateIndex = index;
        x += iconCell;
      }
    }

    int iconLeft = -1, iconIndex = -1;
    var images = this.ImageList;
    if (images is not null && backend is not null) {
      var index = node.ResolveIconIndex(images, selected, this.ImageDefaults);
      if (index >= 0 && index < images.Count) {
        iconLeft = x;
        iconIndex = index;
        x += iconCell;
      }
    }

    return new(glyphLeft, contentLeft, checkLeft, stateLeft, stateIndex, iconLeft, iconIndex, x);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    using var gesture = TreeGesture.Begin(TreeViewAction.ByMouse);
    _tip?.Hide();
    this.EndEdit(cancel: false); // a click elsewhere commits a pending rename
    this.Focus();
    var count = _rows.Count;
    var row = _rows.TopIndex + (e.Y / this.ItemHeight);
    if (e.Y < 0 || row >= count) {
      _lastClickNode = null;
      _clickNode = null;
      return;
    }

    var node = _rows[row];
    _clickNode = node;
    if (e.Button != MouseButtons.Left) {
      // A right press neither selects nor toggles, as in WinForms; it may still start a drag.
      if (e.Button == MouseButtons.Right)
        this.ArmPress(node, e);

      return;
    }

    var layout = this.LayoutRow(node, ReferenceEquals(node, _selectedNode), this.ItemHeight);
    if (this.ShowPlusMinus && node.HasChildren && layout.GlyphLeft >= 0 && e.X >= layout.GlyphLeft && e.X < layout.ContentLeft) {
      _lastClickNode = null;
      node.Toggle();
      return;
    }

    if (this.CheckBoxes && e.X >= layout.ContentLeft && e.X < layout.CheckRight) {
      _lastClickNode = null;
      node.Checked = !node.Checked;
      return;
    }

    this.SelectedNode = node;
    this.ArmPress(node, e);

    var now = Environment.TickCount64;
    if (ReferenceEquals(node, _lastClickNode) && now - _lastClickTicks <= this.Theme.DoubleClickTime) {
      _lastClickNode = null;
      _clickNode = null; // the second press of a double click raises no NodeMouseClick of its own
      this.OnNodeMouseDoubleClick(new TreeNodeMouseClickEventArgs(node, MouseButtons.Left, 2, e.X, e.Y));
      node.Toggle();
      return;
    }

    _lastClickNode = node;
    _lastClickTicks = now;
  }

  /// <summary>Remembers a press on a node as a drag candidate: it becomes <see cref="ItemDrag"/> once it travels.</summary>
  private void ArmPress(TreeNode node, MouseEventArgs e) {
    _pressedNode = node;
    _pressButton = e.Button;
    _pressX = e.X;
    _pressY = e.Y;
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    this.TrackTipNode(e);
    this.TrackHotNode(e);
    if (_dragNode is not null) {
      _dragPoint = new Point(e.X, e.Y);
      this.UpdateDropTarget(e.Y);
      return;
    }

    // The press flag, not the move's button field, is the "button is down" signal — platform
    // motion events don't reliably carry it, so tracking it from the down/up pair is portable.
    if (_pressedNode is null)
      return;

    if (Math.Abs(e.X - _pressX) < _DragThreshold && Math.Abs(e.Y - _pressY) < _DragThreshold)
      return;

    var node = _pressedNode;
    var button = _pressButton;
    _pressedNode = null; // one ItemDrag per press
    _clickNode = null;   // and no click on its release
    this.HideNodeTip();
    this.EndHover();
    this.OnItemDrag(new ItemDragEventArgs(button, node));
    if (!this.AllowReorder || button != MouseButtons.Left || !ReferenceEquals(node.Host, this))
      return;

    _dragNode = node;
    _dragPoint = new Point(e.X, e.Y);
    this.UpdateDropTarget(e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    using var gesture = TreeGesture.Begin(TreeViewAction.ByMouse); // a drop selects the moved node
    _pressedNode = null;
    var clicked = _clickNode;
    _clickNode = null;
    var dragged = _dragNode;
    if (dragged is null) {
      if (clicked is not null && ReferenceEquals(this.GetNodeAt(e.X, e.Y), clicked))
        this.OnNodeMouseClick(new TreeNodeMouseClickEventArgs(clicked, e.Button, 1, e.X, e.Y));

      return;
    }

    var target = _dropTarget;
    var location = _dropLocation;
    var valid = _dropValid;
    this.CancelDrag();

    if (!valid)
      return;

    var e2 = new TreeNodeDragEventArgs(dragged, target, location);
    this.OnNodeDrop(e2);
    if (e2.Cancel)
      return;

    this.PerformDrop(dragged, target, location);
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    this.HideNodeTip();
    this.EndHover();
    if (_dragNode is null) {
      _pressedNode = null;
      _clickNode = null;
    }
  }

  // --- Node tooltips -----------------------------------------------------------------------------

  /// <summary>Follows the pointer for <see cref="ShowNodeToolTips"/>: entering another node arms its
  /// tip; a press or a drag in flight keeps tips away.</summary>
  private void TrackTipNode(MouseEventArgs e) {
    if (!this.ShowNodeToolTips || this.Backend is null)
      return;

    var node = _pressedNode is null && _dragNode is null ? this.GetNodeAt(e.X, e.Y) : null;
    (_tip ??= new(this, this.HoveredNodeTip)).Location = e.Location;
    if (ReferenceEquals(node, _tipNode))
      return;

    _tipNode = node;
    _tip.Arm();
  }

  /// <summary>The hovered node's tip text, or <see langword="null"/> when there is nothing to show.</summary>
  private string? HoveredNodeTip()
      => this.ShowNodeToolTips && _tipNode?.ToolTipText is { Length: > 0 } text ? text : null;

  private void HideNodeTip() {
    _tipNode = null;
    _tip?.Hide();
  }

  /// <summary>Recomputes the drop target/location from a client y, validates it, and repaints.</summary>
  private void UpdateDropTarget(int y) {
    this.ComputeDrop(y, out var target, out var row, out var location);
    var changed = !ReferenceEquals(target, _dropTarget) || location != _dropLocation;
    _dropTarget = target;
    _dropRow = row;
    _dropLocation = location;

    var valid = IsDroppable(_dragNode!, target, location);
    if (valid) {
      var e = new TreeNodeDragEventArgs(_dragNode!, target, location);
      this.OnNodeDragOver(e);
      valid = !e.Cancel;
    }

    _dropValid = valid;
    if (changed)
      this.RestartAutoExpand();

    this.Invalidate();
  }

  /// <summary>Maps a client y to the row under it and which third of that row the pointer is in.</summary>
  private void ComputeDrop(int y, out TreeNode? target, out int row, out TreeViewDropLocation location) {
    var count = _rows.Count;
    if (count == 0) {
      target = null;
      row = 0;
      location = TreeViewDropLocation.Below;
      return;
    }

    if (y < 0)
      y = 0;

    var rowHeight = this.ItemHeight;
    row = _rows.TopIndex + (y / rowHeight);
    if (row >= count) {
      // Past the last visible row: land after the last node.
      row = count - 1;
      target = _rows[row];
      location = TreeViewDropLocation.Below;
      return;
    }

    target = _rows[row];
    var offset = y - ((row - _rows.TopIndex) * rowHeight);
    var band = rowHeight / 4;
    location = offset < band ? TreeViewDropLocation.Above
        : offset >= rowHeight - band ? TreeViewDropLocation.Below
        : TreeViewDropLocation.Onto;
  }

  /// <summary>Whether <paramref name="dragged"/> may land on <paramref name="target"/>: never onto
  /// itself and never into its own subtree.</summary>
  private static bool IsDroppable(TreeNode dragged, TreeNode? target, TreeViewDropLocation location) {
    if (target is null)
      return location == TreeViewDropLocation.Below; // append to the root's end

    if (ReferenceEquals(target, dragged))
      return false;

    for (var ancestor = target.Parent; ancestor is not null; ancestor = ancestor.Parent)
      if (ReferenceEquals(ancestor, dragged))
        return false;

    return true;
  }

  /// <summary>Reparents/reorders the dragged node at the resolved target and selects it.</summary>
  private void PerformDrop(TreeNode dragged, TreeNode? target, TreeViewDropLocation location) {
    dragged.OwnerCollection?.Remove(dragged);

    if (target is null)
      this.Nodes.Add(dragged);
    else if (location == TreeViewDropLocation.Onto) {
      target.Nodes.Add(dragged);
      target.Expand();
    } else {
      // The collection reindexes on the removal above, so the target's index is already current.
      var siblings = target.OwnerCollection ?? this.Nodes;
      var index = target.SiblingIndex + (location == TreeViewDropLocation.Below ? 1 : 0);
      siblings.Insert(index, dragged);
    }

    this.SelectedNode = dragged;
    dragged.EnsureVisible();
  }

  private Timer EnsureAutoExpandTimer() {
    if (_autoExpandTimer is not null)
      return _autoExpandTimer;

    _autoExpandTimer = new Timer();
    _autoExpandTimer.Tick += (_, _) => this.AutoExpandTick();
    return _autoExpandTimer;
  }

  /// <summary>Restarts the hover-expand dwell for a fresh target; only a collapsed parent under an
  /// "onto" drop arms it.</summary>
  private void RestartAutoExpand() {
    var timer = _autoExpandTimer;
    if (timer is not null)
      timer.Enabled = false;

    if (this.AutoExpandDelay <= 0 || _dropLocation != TreeViewDropLocation.Onto)
      return;

    if (_dropTarget is not { IsExpanded: false, HasChildren: true })
      return;

    timer = this.EnsureAutoExpandTimer();
    timer.Interval = this.AutoExpandDelay;
    timer.Enabled = true;
  }

  /// <summary>Expands the hovered collapsed target once its dwell elapses. Internal so a headless
  /// test can drive it without the platform timer ticking.</summary>
  internal void AutoExpandTick() {
    _autoExpandTimer?.Stop();
    if (_dragNode is null || _dropLocation != TreeViewDropLocation.Onto)
      return;

    if (_dropTarget is { IsExpanded: false, HasChildren: true } target) {
      target.Expand();
      this.UpdateDropTarget((this._dropRow - _rows.TopIndex) * this.ItemHeight + (this.ItemHeight / 2));
    }
  }

  /// <summary>Ends any in-flight drag and clears the preview.</summary>
  private void CancelDrag() {
    _autoExpandTimer?.Stop();
    var wasDragging = _dragNode is not null;
    _dragNode = null;
    _dropTarget = null;
    _dropValid = false;
    if (wasDragging)
      this.Invalidate();
  }

  /// <summary>The current drop preview, exposed for headless drag tests.</summary>
  internal (bool Dragging, TreeNode? Target, TreeViewDropLocation Location, bool Valid) DropPreview
      => (_dragNode is not null, _dropTarget, _dropLocation, _dropValid);

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    if (!this.Scrollable || !_rows.Overflows) {
      base.OnMouseWheel(e); // nothing to scroll here: the container's turn
      return;
    }

    this.HideNodeTip(); // the rows move out from under the pointer
    this.EndHover();
    _rows.ScrollBy(-Math.Sign(e.Delta) * 3);
    this.Invalidate();
  }

  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _tipNode = null;
    _tip?.Dispose(); // its timer and popup belong to the backend that just went away
    _tip = null;
    this.DisposeHover();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.KeyCode == Keys.F2 && this.LabelEdit && _selectedNode is { } node) {
      this.BeginEdit(node);
      e.Handled = true;
      return;
    }

    e.Handled = TreeNavigation.HandleKey(this, _rows, this.VisibleRowCount, this.CheckBoxes, e);
  }

  /// <inheritdoc/>
  /// <remarks>Typed letters select the next visible node starting with them.</remarks>
  protected override void OnKeyPress(KeyPressEventArgs e) {
    if (!this.IsEditing && TreeNavigation.HandleCharacter(this, this, _rows, e.KeyChar))
      e.Handled = true;
  }

  /// <inheritdoc/>
  /// <summary>Whether a node label can be renamed in place (F2 or <see cref="BeginEdit"/>).</summary>
  public bool LabelEdit { get; set; }

  /// <summary>Whether a label edit is currently open.</summary>
  public bool IsEditing => _editNode is not null;

  /// <summary>The node being renamed, or <see langword="null"/>.</summary>
  internal TreeNode? EditNode => _editNode;

  /// <summary>Raised before a label edit starts; a <see cref="NodeLabelEditEventArgs.CancelEdit"/> vetoes it.</summary>
  public event EventHandler<NodeLabelEditEventArgs>? BeforeLabelEdit;

  /// <summary>Raised after a label edit finished; a handler may still veto the commit.</summary>
  public event EventHandler<NodeLabelEditEventArgs>? AfterLabelEdit;

  /// <summary>Raises <see cref="BeforeLabelEdit"/>.</summary>
  protected virtual void OnBeforeLabelEdit(NodeLabelEditEventArgs e) => this.BeforeLabelEdit?.Invoke(this, e);

  /// <summary>Raises <see cref="AfterLabelEdit"/>.</summary>
  protected virtual void OnAfterLabelEdit(NodeLabelEditEventArgs e) => this.AfterLabelEdit?.Invoke(this, e);

  /// <summary>Opens an inline editor over <paramref name="node"/>'s label, pre-filled and selected.</summary>
  /// <exception cref="InvalidOperationException"><see cref="LabelEdit"/> is disabled.</exception>
  public void BeginEdit(TreeNode node) {
    if (!this.LabelEdit)
      throw new InvalidOperationException("LabelEdit must be enabled to edit node labels.");

    ArgumentNullException.ThrowIfNull(node);
    this.EndEdit(cancel: false);

    var pending = new NodeLabelEditEventArgs(node, node.Text);
    this.OnBeforeLabelEdit(pending);
    if (pending.CancelEdit)
      return;

    var bounds = this.GetNodeLabelBounds(node);
    if (bounds.IsEmpty)
      return; // node is scrolled out of view

    var editor = _labelEditor;
    if (editor is null) {
      _labelEditor = editor = new() { Visible = false, TabStop = false };
      editor.HostKeyDown += this.OnLabelEditorKeyDown;
      this.Controls.Add(editor);
    }

    _editNode = node;
    editor.Bounds = bounds;
    editor.Text = node.Text;
    editor.SelectionStart = 0;
    editor.SelectionLength = node.Text.Length;
    editor.Visible = true;
    editor.Focus();
    this.Invalidate();
  }

  /// <summary>Ends a pending label edit, committing the text unless <paramref name="cancel"/>. A no-op while idle.</summary>
  public void EndEdit(bool cancel) {
    var node = _editNode;
    if (node is null)
      return;

    _editNode = null;
    var editor = _labelEditor!;
    var text = editor.Text;
    editor.Visible = false;

    var args = new NodeLabelEditEventArgs(node, cancel ? null : text);
    this.OnAfterLabelEdit(args);
    if (!cancel && !args.CancelEdit)
      node.Text = text;

    this.Focus();
    this.Invalidate();
  }

  private void OnLabelEditorKeyDown(object? sender, KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.Enter:
        this.EndEdit(cancel: false);
        e.Handled = true;
        break;
      case Keys.Escape:
        this.EndEdit(cancel: true);
        e.Handled = true;
        break;
    }
  }

  /// <summary>The rectangle the label (and its hosted editor) occupies for a visible node, mirroring
  /// the row-paint geometry; empty when the node is not on a visible row.</summary>
  private Rectangle GetNodeLabelBounds(TreeNode node) {
    var row = -1;
    for (var i = 0; i < _rows.Count; ++i)
      if (ReferenceEquals(_rows[i], node)) {
        row = i;
        break;
      }

    var top = _rows.TopIndex;
    if (row < top || row >= top + this.VisibleRowCount + 1)
      return Rectangle.Empty;

    var rowHeight = this.ItemHeight;
    var y = (row - top) * rowHeight;
    var x = this.LayoutRow(node, ReferenceEquals(node, _selectedNode), rowHeight).TextLeft;
    return new Rectangle(x + _TextPad, y, Math.Max(24, this.Width - x - (2 * _TextPad)), rowHeight);
  }

  /// <summary>The rectangle of a shown node's text, as WinForms' <c>TreeNode.Bounds</c>; empty when it is not on a shown row.</summary>
  internal Rectangle GetNodeTextBounds(TreeNode node) {
    var label = this.GetNodeLabelBounds(node);
    if (label.IsEmpty)
      return label;

    var width = this.Backend?.MeasureText(node.Text, node.NodeFont ?? this.Font).Width ?? label.Width;
    return label with { Width = width };
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    g.FillRectangle(this.BackColor, new Rectangle(0, 0, this.Width, this.Height));

    var rowHeight = this.ItemHeight;
    var top = _rows.TopIndex;
    var last = Math.Min(_rows.Count, top + this.VisibleRowCount + 1);
    var drawMode = this.EffectiveDrawMode;
    for (var i = top; i < last; ++i)
      this.PaintRow(g, theme, _rows[i], (i - top) * rowHeight, rowHeight, drawMode);

    if (_dragNode is not null && _dropValid)
      this.PaintDropMarker(g, theme, rowHeight);

    if (_dragNode is not null && this.ShowDragImage)
      this.PaintDragImage(g, theme, rowHeight);

    if (this.BorderStyle != BorderStyle.None)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));
  }

  /// <summary>Paints a translucent image of the dragged node — its icon and label — under the
  /// pointer, so the drag reads like it is carrying the row.</summary>
  private void PaintDragImage(IGraphics g, ITheme theme, int rowHeight) {
    var node = _dragNode!;
    var font = node.NodeFont ?? this.Font;
    var iconSize = rowHeight - 4;

    var images = this.ImageList;
    var iconIndex = images is not null ? node.ResolveIconIndex(images, selected: false, this.ImageDefaults) : -1;
    var hasIcon = images is not null && this.Backend is not null && iconIndex >= 0 && iconIndex < images.Count;
    var iconWidth = hasIcon ? iconSize + _IconGap : 0;

    var width = _TextPad + iconWidth + g.MeasureText(node.Text, font).Width + (2 * _TextPad);
    var x = Math.Max(0, Math.Min(_dragPoint.X + 12, this.Width - width - 2));
    var y = Math.Max(0, Math.Min(_dragPoint.Y + 4, this.Height - rowHeight - 2));
    var rect = new Rectangle(x, y, width, rowHeight);

    // A half-alpha chip so the rows beneath still read through it, MWTreeView-style.
    g.FillRectangle(Color.FromArgb(128, theme.SelectionBackground), rect);
    g.DrawRectangle(Color.FromArgb(160, theme.Accent), rect);

    var contentX = x + _TextPad;
    if (hasIcon) {
      images!.Draw(g, this.Backend!, theme, iconIndex, new Rectangle(contentX, y + 2, iconSize, iconSize), ImageDrawState.Selected);
      contentX += iconSize + _IconGap;
    }

    g.DrawText(node.Text, font, Color.FromArgb(200, this.ForeColor), new Rectangle(contentX, y, Math.Max(0, rect.Right - _TextPad - contentX), rowHeight), ContentAlignment.MiddleLeft);
  }

  /// <summary>Paints the drag preview: an outline around an "onto" target, or an indented insertion
  /// line with end ticks between rows for a sibling drop.</summary>
  private void PaintDropMarker(IGraphics g, ITheme theme, int rowHeight) {
    var color = theme.Accent;
    var y = (_dropRow - _rows.TopIndex) * rowHeight;

    if (_dropLocation == TreeViewDropLocation.Onto) {
      g.DrawRectangle(color, new Rectangle(0, y, this.Width, rowHeight));
      return;
    }

    var left = Math.Max(0, this.GlyphCellLeft(_dropTarget!) + this.Indent);
    var markerY = _dropLocation == TreeViewDropLocation.Above ? y : y + rowHeight;
    markerY = Math.Clamp(markerY, 1, this.Height - 2);
    var right = this.Width - 2;
    g.DrawLine(color, left, markerY, right, markerY);
    g.DrawLine(color, left, markerY - 2, left, markerY + 2);
    g.DrawLine(color, right, markerY - 2, right, markerY + 2);
  }

  private void PaintRow(IGraphics g, ITheme theme, TreeNode node, int y, int rowHeight, TreeViewDrawMode drawMode) {
    var isSelected = ReferenceEquals(node, _selectedNode);
    if (drawMode == TreeViewDrawMode.OwnerDrawAll && this.OwnerDrawNode(g, node, new Rectangle(0, y, this.Width, rowHeight), isSelected))
      return;

    var selected = isSelected && this.SelectionShown;
    var fullRow = this.FullRowSelect;
    if (selected && fullRow)
      GlyphRenderer.FillSelection(g, theme, new Rectangle(0, y, this.Width, rowHeight));

    var indent = this.Indent;
    var layout = this.LayoutRow(node, isSelected, rowHeight);

    if (this.ShowLines)
      this.PaintLines(g, theme, node, y, rowHeight, indent, layout.GlyphLeft, layout.ContentLeft);

    if (this.ShowPlusMinus && node.HasChildren && layout.GlyphLeft >= 0)
      ExpandGlyph.Draw(g, theme, layout.GlyphLeft, y, indent, rowHeight, node.IsExpanded);

    if (layout.CheckLeft >= 0) {
      var boxTop = y + ((rowHeight - this.Theme.CheckBoxSize) / 2);
      GlyphRenderer.DrawCheckBox(g, theme, new(layout.CheckLeft + 2, boxTop, this.Theme.CheckBoxSize, this.Theme.CheckBoxSize), node.Checked);
    }

    var backend = this.Backend;
    var iconSize = rowHeight - 4;
    var imageState = !this.Enabled ? ImageDrawState.Disabled : selected ? ImageDrawState.Selected : ImageDrawState.Normal;
    if (layout.StateLeft >= 0)
      this.StateImageList!.Draw(g, backend!, theme, layout.StateIndex, new Rectangle(layout.StateLeft + _TextPad, y + 2, iconSize, iconSize), imageState);

    if (layout.IconLeft >= 0)
      this.ImageList!.Draw(g, backend!, theme, layout.IconIndex, new Rectangle(layout.IconLeft + _TextPad, y + 2, iconSize, iconSize), imageState);

    if (ReferenceEquals(node, _editNode))
      return; // the hosted editor covers the label while renaming

    var x = layout.TextLeft;
    var font = node.NodeFont ?? this.Font;
    var labelWidth = !fullRow || drawMode == TreeViewDrawMode.OwnerDrawText || (!selected && !node.BackColor.IsEmpty) || this.IsHot(node)
        ? g.MeasureText(node.Text, font).Width + (2 * _TextPad)
        : 0;
    var labelRect = new Rectangle(x, y, Math.Min(labelWidth, Math.Max(0, this.Width - x)), rowHeight);
    if (drawMode == TreeViewDrawMode.OwnerDrawText && this.OwnerDrawNode(g, node, labelRect, isSelected))
      return;

    if (selected && !fullRow)
      GlyphRenderer.FillSelection(g, theme, labelRect);
    else if (!selected && node.BackColor is { IsEmpty: false } back)
      g.FillRectangle(back, labelRect); // like the classic tree, the fill covers the label rather than the whole row

    var hot = this.IsHot(node);
    var textColor = selected ? theme.SelectionText
        : hot ? theme.Accent
        : node.ForeColor is { IsEmpty: false } fore ? fore : this.ForeColor;
    var textRect = new Rectangle(x + _TextPad, y, this.Width - x - (2 * _TextPad), rowHeight);
    g.DrawText(node.Text, font, textColor, textRect, ContentAlignment.MiddleLeft);
    if (hot && node.Text.Length > 0) {
      var size = g.MeasureText(node.Text, font);
      var underline = y + Math.Min(rowHeight - 1, (rowHeight + size.Height) / 2);
      g.DrawLine(textColor, textRect.X, underline, textRect.X + Math.Min(size.Width, textRect.Width), underline);
    }
  }

  /// <summary>Whether <paramref name="node"/> is drawn hot: under the pointer while <see cref="HotTracking"/> is on.</summary>
  private bool IsHot(TreeNode node) => _options is { HotTracking: true } options && ReferenceEquals(node, options.HotNode);

  private void PaintLines(IGraphics g, ITheme theme, TreeNode node, int y, int rowHeight, int indent, int glyphCellLeft, int contentLeft) {
    // Dotted faint connectors, the platform tree's look, in the disabled-text color unless LineColor says otherwise.
    var color = this.LineColor is { IsEmpty: false } line ? line : theme.DisabledText;
    var midY = y + (rowHeight / 2);
    if (glyphCellLeft >= 0) {
      var midX = glyphCellLeft + (indent / 2);
      DrawConnector(g, color, midX, midY, contentLeft, midY);
      if (node.HasPreviousSibling || node.Parent is not null)
        DrawConnector(g, color, midX, y, midX, midY);

      if (node.HasNextSibling)
        DrawConnector(g, color, midX, midY, midX, y + rowHeight);
    }

    for (var ancestor = node.Parent; ancestor is not null; ancestor = ancestor.Parent) {
      var cellLeft = this.GlyphCellLeft(ancestor);
      if (cellLeft >= 0 && ancestor.HasNextSibling) {
        var midX = cellLeft + (indent / 2);
        DrawConnector(g, color, midX, y, midX, y + rowHeight);
      }
    }
  }

  /// <summary>
  /// Draws one horizontal or vertical connector dotted on the pixels whose <c>x + y</c> is even. A dot
  /// pattern restarts at each line's first point, so without that anchor the segments of one rail
  /// (row by row, and the halves either side of a node) would meet two dots or two gaps apart; on the
  /// shared checkerboard every piece lines up, as the platform tree's dotted lines do.
  /// </summary>
  private static void DrawConnector(IGraphics g, Color color, int x1, int y1, int x2, int y2) {
    if (((x1 + y1) & 1) != 0) {
      if (y1 == y2)
        x1 += Math.Sign(x2 - x1);
      else
        y1 += Math.Sign(y2 - y1);
    }

    g.DrawLine(color, x1, y1, x2, y2, 1, DashStyle.Dot);
  }
}
