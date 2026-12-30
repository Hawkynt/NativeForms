namespace Hawkynt.NativeForms;

// The node mouse events and the pointer's place over the rows: NodeMouseClick, NodeMouseDoubleClick,
// NodeMouseHover and the hot node HotTracking draws.
public partial class TreeView {
  /// <summary>How long the pointer must rest on a node before <see cref="NodeMouseHover"/>, in milliseconds
  /// (the platforms' default hover time).</summary>
  private const int _HoverDelay = 400;

  /// <summary>
  /// Raised when a node's row is clicked with any button, after the release over the same node: the glyph,
  /// check box, icon and label all count. A right click does not select the node, as in WinForms; a press
  /// that becomes a drag raises <see cref="ItemDrag"/> instead.
  /// </summary>
  public event EventHandler<TreeNodeMouseClickEventArgs>? NodeMouseClick {
    add => this.Opt.NodeMouseClick += value;
    remove {
      if (_options is { } options)
        options.NodeMouseClick -= value;
    }
  }

  /// <summary>Raised on the second press of a left double click on a node's row, before the node toggles.</summary>
  public event EventHandler<TreeNodeMouseClickEventArgs>? NodeMouseDoubleClick {
    add => this.Opt.NodeMouseDoubleClick += value;
    remove {
      if (_options is { } options)
        options.NodeMouseDoubleClick -= value;
    }
  }

  /// <summary>Raised once the pointer has rested on a node for the hover time; again only after it moved to
  /// another node.</summary>
  public event EventHandler<TreeNodeMouseHoverEventArgs>? NodeMouseHover {
    add => this.Opt.NodeMouseHover += value;
    remove {
      if (_options is { } options)
        options.NodeMouseHover -= value;
    }
  }

  /// <summary>Raises <see cref="NodeMouseClick"/>.</summary>
  protected virtual void OnNodeMouseClick(TreeNodeMouseClickEventArgs e) => _options?.NodeMouseClick?.Invoke(this, e);

  /// <summary>Raises <see cref="NodeMouseDoubleClick"/>.</summary>
  protected virtual void OnNodeMouseDoubleClick(TreeNodeMouseClickEventArgs e) => _options?.NodeMouseDoubleClick?.Invoke(this, e);

  /// <summary>Raises <see cref="NodeMouseHover"/>.</summary>
  protected virtual void OnNodeMouseHover(TreeNodeMouseHoverEventArgs e) => _options?.NodeMouseHover?.Invoke(this, e);

  /// <summary>The node under the pointer while it is tracked, or <see langword="null"/>.</summary>
  private TreeNode? HotNode => _options?.HotNode;

  /// <summary>Follows the pointer over the rows while hot tracking or a hover handler wants it.</summary>
  private void TrackHotNode(MouseEventArgs e) {
    if (_options is not { } options || (!options.HotTracking && options.NodeMouseHover is null))
      return;

    var node = _pressedNode is null && _dragNode is null ? this.GetNodeAt(e.X, e.Y) : null;
    if (ReferenceEquals(node, options.HotNode))
      return;

    options.HotNode = node;
    if (options.HotTracking)
      this.Invalidate();

    this.ArmHover(node);
  }

  /// <summary>Starts the rest timer for the node just entered, or stops it off the nodes.</summary>
  private void ArmHover(TreeNode? node) {
    var options = this.Opt;
    if (node is null || options.NodeMouseHover is null || this.Backend is not { } backend) {
      options.HoverTimer?.Stop();
      return;
    }

    var timer = options.HoverTimer;
    if (timer is null) {
      options.HoverTimer = timer = new Timer(backend) { Interval = _HoverDelay };
      timer.Tick += this.OnHoverTick;
    }

    timer.Stop();
    timer.Start();
  }

  /// <summary>The pointer rested: raises <see cref="NodeMouseHover"/> for the node under it.</summary>
  private void OnHoverTick(object? sender, EventArgs e) {
    if (_options is not { } options)
      return;

    options.HoverTimer?.Stop();
    if (options.HotNode is { } node && ReferenceEquals(node.Host, this))
      this.OnNodeMouseHover(new TreeNodeMouseHoverEventArgs(node));
  }

  /// <summary>The pointer left the tree: nothing is hot and no hover is pending.</summary>
  private void EndHover() {
    if (_options is not { } options)
      return;

    options.HoverTimer?.Stop();
    if (options.HotNode is null)
      return;

    options.HotNode = null;
    if (options.HotTracking)
      this.Invalidate();
  }

  /// <summary>Releases the hover timer with the backend it belongs to.</summary>
  private void DisposeHover() {
    if (_options is not { } options)
      return;

    options.HoverTimer?.Dispose();
    options.HoverTimer = null;
    options.HotNode = null;
  }
}
