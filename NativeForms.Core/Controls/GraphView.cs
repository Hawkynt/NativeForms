using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A node/port/edge diagram: cards with input and output ports, directed edges drawn as splines,
/// orthogonal or straight lines with arrowheads and labels, and collapsible groups. The user selects by
/// click or rubber band, drags nodes, draws an edge by dragging from a port to a compatible port
/// (<see cref="CanConnect"/>), deletes with the Delete key, zooms with the wheel, pans by dragging empty
/// space or with the middle button, and finds the way with an optional <see cref="ShowMinimap">minimap</see>.
/// Placement is pluggable through <see cref="GraphLayout"/>; without one, nodes stay where they are put.
/// </summary>
/// <remarks>
/// Owner-drawn through <see cref="IGraphics"/> and <see cref="ITheme"/>, so one implementation serves every
/// backend. Painting is virtualized: only nodes, edges and groups that touch the visible region are drawn,
/// and a repaint (a pan frame included) allocates nothing.
/// </remarks>
public partial class GraphView : OwnerDrawnControl {
  /// <summary>The height of a node's header in graph units.</summary>
  internal const float HeaderHeight = 24;

  /// <summary>The height of one port row in graph units.</summary>
  internal const float PortRowHeight = 20;

  /// <summary>The height of one body text line in graph units.</summary>
  internal const float BodyLineHeight = 18;

  /// <summary>The space below a node's last row in graph units.</summary>
  internal const float NodePadding = 6;

  /// <summary>The default for <see cref="DefaultNodeWidth"/>.</summary>
  internal const float DefaultNodeWidthValue = 160;

  /// <summary>The radius of a port dot in graph units.</summary>
  internal const float PortRadius = 5;

  /// <summary>The space between a group's frame and its members in graph units.</summary>
  internal const float GroupPadding = 12;

  /// <summary>The height of a group's header band in graph units.</summary>
  internal const float GroupHeaderHeight = 22;

  /// <summary>How far, in device pixels, the pointer must travel before a press becomes a drag.</summary>
  private const int _DragThreshold = 3;

  /// <summary>One wheel notch multiplies the zoom by this.</summary>
  private const double _WheelStep = 1.15;

  private double _zoom = 1.0;
  private double _offX, _offY; // device position of graph point (0, 0)
  private bool _geometryDirty = true;
  private bool _highlightActive;
  private GraphGroup[] _groupsByDepth = [];

  /// <summary>Creates an empty diagram.</summary>
  public GraphView() {
    this.Nodes = new GraphNodeCollection(this);
    this.Edges = new GraphEdgeCollection(this);
    this.Groups = new GraphGroupCollection(this);
  }

  /// <summary>The nodes, in paint order.</summary>
  public GraphNodeCollection Nodes { get; }

  /// <summary>The edges.</summary>
  public GraphEdgeCollection Edges { get; }

  /// <summary>The groups.</summary>
  public GraphGroupCollection Groups { get; }

  /// <summary>
  /// Decides whether an output port may be wired to an input port; consulted while the user drags and
  /// by <see cref="ConnectPorts"/>. <see langword="null"/> (the default) uses <see cref="DefaultCanConnect"/>.
  /// The first argument is always the output, the second the input.
  /// </summary>
  public Func<GraphPort, GraphPort, bool>? CanConnect { get; set; }

  /// <summary>The placement algorithm <see cref="ApplyGraphLayout"/> runs, or <see langword="null"/> to keep
  /// positions as they are.</summary>
  public IGraphLayout? GraphLayout { get; set; }

  /// <summary>How edges without a layout route are drawn. Defaults to <see cref="GraphEdgeRouting.Spline"/>.</summary>
  public GraphEdgeRouting EdgeRouting {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>What a left-drag on empty space does. Defaults to <see cref="GraphEmptySpaceDrag.Pan"/>.</summary>
  public GraphEmptySpaceDrag EmptySpaceDrag { get; set; }

  /// <summary>Whether the user may not draw or delete edges and nodes. Moving nodes is still allowed
  /// unless <see cref="AllowNodeDrag"/> is off.</summary>
  public bool ReadOnly { get; set; }

  /// <summary>Whether the user may drag nodes. Defaults to <see langword="true"/>.</summary>
  public bool AllowNodeDrag { get; set; } = true;

  /// <summary>The width, in graph units, of nodes whose <see cref="GraphNode.Size"/> is empty. Defaults to 160.</summary>
  public float DefaultNodeWidth {
    get => field;
    set {
      value = Math.Max(40, value);
      if (field == value)
        return;

      field = value;
      this.OnItemChanged(geometry: true);
    }
  } = DefaultNodeWidthValue;

  /// <summary>Whether the overview of the whole graph is drawn in the bottom-right corner. Defaults to <see langword="false"/>.</summary>
  public bool ShowMinimap {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The smallest zoom. Defaults to 0.05.</summary>
  public double MinZoom { get; set; } = 0.05;

  /// <summary>The largest zoom. Defaults to 4.</summary>
  public double MaxZoom { get; set; } = 4.0;

  /// <summary>The scale factor (1 = graph units are logical pixels). Setting it zooms about the centre.</summary>
  public double Zoom {
    get => _zoom;
    set => this.ZoomAt(value, new Point(this.Width / 2, this.Height / 2));
  }

  /// <summary>The client position of graph point (0, 0), in device pixels. Setting it pans.</summary>
  public PointF PanOffset {
    get => new((float)_offX, (float)_offY);
    set {
      if (_offX == value.X && _offY == value.Y)
        return;

      _offX = value.X;
      _offY = value.Y;
      this.Invalidate();
      this.ViewportChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>The node the keyboard works on: arrow keys move it along edges, Enter activates it.</summary>
  public GraphNode? FocusedNode {
    get => field;
    set {
      if (value is not null && !ReferenceEquals(value.View, this))
        throw new ArgumentException("The node is not in this view.", nameof(value));

      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether a <see cref="HighlightPath"/> emphasis is active.</summary>
  public bool IsHighlightActive => _highlightActive;

  /// <summary>The selected nodes, in paint order (a snapshot).</summary>
  public IReadOnlyList<GraphNode> SelectedNodes {
    get {
      var result = new List<GraphNode>();
      foreach (var node in this.Nodes)
        if (node.IsSelectedFlag)
          result.Add(node);

      return result;
    }
  }

  /// <summary>The selected edges (a snapshot).</summary>
  public IReadOnlyList<GraphEdge> SelectedEdges {
    get {
      var result = new List<GraphEdge>();
      foreach (var edge in this.Edges)
        if (edge.IsSelectedFlag)
          result.Add(edge);

      return result;
    }
  }

  /// <summary>Raised when nodes or edges become selected or unselected.</summary>
  public event EventHandler? SelectionChanged;

  /// <summary>Raised before an edge the user drew (or <see cref="ConnectPorts"/> asked for) is added; cancellable.</summary>
  public event EventHandler<GraphEdgeCreatingEventArgs>? EdgeCreating;

  /// <summary>Raised after such an edge was added.</summary>
  public event EventHandler<GraphEdgeEventArgs>? EdgeCreated;

  /// <summary>Raised when a node is double-clicked or Enter is pressed on the <see cref="FocusedNode"/>.</summary>
  public event EventHandler<GraphNodeEventArgs>? NodeActivated;

  /// <summary>Raised when an edge is double-clicked.</summary>
  public event EventHandler<GraphEdgeEventArgs>? EdgeActivated;

  /// <summary>Raised after the user dragged nodes.</summary>
  public event EventHandler<GraphNodesMovedEventArgs>? NodesMoved;

  /// <summary>Raised before the Delete key removes the selection; cancellable.</summary>
  public event EventHandler<GraphSelectionDeletingEventArgs>? SelectionDeleting;

  /// <summary>Raised whenever the zoom or the pan changes.</summary>
  public event EventHandler? ViewportChanged;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <inheritdoc/>
  private protected override Color FallbackBackColor => this.Theme.WindowBackground;

  /// <summary>The device pixels per graph unit: <see cref="Zoom"/> times the display scale.</summary>
  private double DeviceScale => _zoom * (this.Backend?.GetDpiScale() ?? 1.0);

  // ---- coordinates ----

  /// <summary>Maps a graph point to client (device) coordinates.</summary>
  public PointF GraphToClient(PointF graph) {
    var s = this.DeviceScale;
    return new PointF((float)((graph.X * s) + _offX), (float)((graph.Y * s) + _offY));
  }

  /// <summary>Maps a client (device) point to graph coordinates.</summary>
  public PointF ClientToGraph(PointF client) {
    var s = this.DeviceScale;
    return new PointF((float)((client.X - _offX) / s), (float)((client.Y - _offY) / s));
  }

  /// <summary>The part of the graph that is on screen, in graph units.</summary>
  public RectangleF VisibleGraphBounds {
    get {
      var s = this.DeviceScale;
      return new RectangleF((float)(-_offX / s), (float)(-_offY / s), (float)(this.Width / s), (float)(this.Height / s));
    }
  }

  private Point ToDevice(PointF graph, double s)
      => new((int)Math.Round((graph.X * s) + _offX), (int)Math.Round((graph.Y * s) + _offY));

  private Rectangle ToDevice(RectangleF graph, double s) {
    var left = (int)Math.Round((graph.X * s) + _offX);
    var top = (int)Math.Round((graph.Y * s) + _offY);
    var right = (int)Math.Round((graph.Right * s) + _offX);
    var bottom = (int)Math.Round((graph.Bottom * s) + _offY);
    return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
  }

  // ---- view ----

  /// <summary>Zooms to <paramref name="zoom"/> keeping the graph point under <paramref name="anchor"/> (client pixels) fixed.</summary>
  public void ZoomAt(double zoom, Point anchor) {
    zoom = Math.Clamp(zoom, this.MinZoom, Math.Max(this.MinZoom, this.MaxZoom));
    if (zoom == _zoom)
      return;

    var graph = this.ClientToGraph(anchor);
    _zoom = zoom;
    var s = this.DeviceScale;
    _offX = anchor.X - (graph.X * s);
    _offY = anchor.Y - (graph.Y * s);
    this.Invalidate();
    this.ViewportChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Pans so that the graph point is at the centre of the view.</summary>
  public void CenterOn(PointF graph) {
    var s = this.DeviceScale;
    this.PanOffset = new PointF((float)((this.Width / 2.0) - (graph.X * s)), (float)((this.Height / 2.0) - (graph.Y * s)));
  }

  /// <summary>The bounds of every visible node and group, in graph units; empty for an empty graph.</summary>
  public RectangleF ContentBounds {
    get {
      this.EnsureGeometry();
      var bounds = RectangleF.Empty;
      var any = false;
      foreach (var node in this.Nodes) {
        if (!node.IsVisible)
          continue;

        bounds = any ? RectangleF.Union(bounds, node.Bounds) : node.Bounds;
        any = true;
      }

      foreach (var group in this.Groups) {
        var frame = group.CachedBounds;
        if (frame.IsEmpty || (group.Parent?.CollapsedAncestor() is not null))
          continue;

        bounds = any ? RectangleF.Union(bounds, frame) : frame;
        any = true;
      }

      return bounds;
    }
  }

  /// <summary>Zooms and pans so the whole graph fits the view, never enlarging past 100 %. Ctrl+0 does this.</summary>
  public void FitToContent() {
    var content = this.ContentBounds;
    if (content.IsEmpty || this.Width <= 0 || this.Height <= 0)
      return;

    var dpi = this.Backend?.GetDpiScale() ?? 1.0;
    var margin = 16 * dpi;
    var fit = Math.Min((this.Width - (2 * margin)) / (content.Width * dpi), (this.Height - (2 * margin)) / (content.Height * dpi));
    var zoom = Math.Clamp(Math.Min(1.0, fit), this.MinZoom, Math.Max(this.MinZoom, this.MaxZoom));
    _zoom = zoom;
    this.CenterOn(new PointF(content.X + (content.Width / 2), content.Y + (content.Height / 2)));
    this.Invalidate();
    this.ViewportChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Pans the least distance that brings the node fully into view (as much as fits).</summary>
  public void EnsureVisible(GraphNode node) {
    ArgumentNullException.ThrowIfNull(node);
    var s = this.DeviceScale;
    var rect = this.ToDevice(this.RepresentativeBounds(node), s);
    double dx = 0, dy = 0;
    if (rect.Right > this.Width)
      dx = this.Width - rect.Right;
    if (rect.Left + dx < 0)
      dx = -rect.Left;
    if (rect.Bottom > this.Height)
      dy = this.Height - rect.Bottom;
    if (rect.Top + dy < 0)
      dy = -rect.Top;

    if (dx != 0 || dy != 0)
      this.PanOffset = new PointF((float)(_offX + dx), (float)(_offY + dy));
  }

  // ---- layout ----

  /// <summary>
  /// Runs <see cref="GraphLayout"/> over the graph and adopts its node positions and edge routes; group
  /// frames follow their members. Does nothing without a layout.
  /// </summary>
  public void ApplyGraphLayout() {
    if (this.GraphLayout is not { } layout)
      return;

    var nodes = new GraphLayoutNode[this.Nodes.Count];
    var nodeIndex = new Dictionary<GraphNode, int>(nodes.Length, ReferenceEqualityComparer.Instance);
    var groups = new GraphLayoutGroup[this.Groups.Count];
    var groupIndex = new Dictionary<GraphGroup, int>(groups.Length, ReferenceEqualityComparer.Instance);
    for (var i = 0; i < groups.Length; ++i)
      groupIndex[this.Groups[i]] = i;

    for (var i = 0; i < groups.Length; ++i) {
      var group = this.Groups[i];
      groups[i] = new GraphLayoutGroup {
        Key = group.Id,
        Parent = group.Parent is { } parent && groupIndex.TryGetValue(parent, out var p) ? p : -1,
      };
    }

    for (var i = 0; i < nodes.Length; ++i) {
      var node = this.Nodes[i];
      nodeIndex[node] = i;
      nodes[i] = new GraphLayoutNode {
        Key = node.Id,
        Size = node.EffectiveSize,
        Position = node.Position,
        Group = node.Group is { } group && groupIndex.TryGetValue(group, out var g) ? g : -1,
      };
    }

    var edges = new GraphLayoutEdge[this.Edges.Count];
    for (var i = 0; i < edges.Length; ++i) {
      var edge = this.Edges[i];
      var source = edge.Source;
      var target = edge.Target;
      edges[i] = new GraphLayoutEdge {
        Source = nodeIndex[source],
        Target = nodeIndex[target],
        HasSourcePort = edge.SourcePort is not null,
        SourceOffset = edge.SourcePort is { } sp ? Offset(source.GetPortLocation(sp), source.Position) : PointF.Empty,
        HasTargetPort = edge.TargetPort is not null,
        TargetOffset = edge.TargetPort is { } tp ? Offset(target.GetPortLocation(tp), target.Position) : PointF.Empty,
      };
    }

    var graph = new GraphLayoutGraph(nodes, edges, groups);
    layout.Arrange(graph);

    for (var i = 0; i < nodes.Length; ++i)
      this.Nodes[i].Position = graph.Nodes[i].Position;

    for (var i = 0; i < edges.Length; ++i)
      this.Edges[i].Route = graph.Edges[i].Route is { Length: > 0 } route ? route : null;

    this.OnItemChanged(geometry: true);

    static PointF Offset(PointF point, PointF origin) => new(point.X - origin.X, point.Y - origin.Y);
  }

  // ---- highlight ----

  /// <summary>
  /// Emphasizes the given nodes and edges and dims everything else, the way a traced data stream or call
  /// path is shown; replaces any earlier emphasis. Items of other views are ignored.
  /// </summary>
  public void HighlightPath(IEnumerable<GraphNode> nodes, IEnumerable<GraphEdge> edges) {
    ArgumentNullException.ThrowIfNull(nodes);
    ArgumentNullException.ThrowIfNull(edges);
    this.ResetHighlightFlags();
    foreach (var node in nodes)
      if (node is not null && ReferenceEquals(node.View, this))
        node.IsHighlighted = true;

    foreach (var edge in edges)
      if (edge is not null && ReferenceEquals(edge.View, this))
        edge.IsHighlighted = true;

    _highlightActive = true;
    this.Invalidate();
  }

  /// <summary>Ends a <see cref="HighlightPath"/> emphasis.</summary>
  public void ClearHighlight() {
    if (!_highlightActive)
      return;

    this.ResetHighlightFlags();
    _highlightActive = false;
    this.Invalidate();
  }

  private void ResetHighlightFlags() {
    foreach (var node in this.Nodes)
      node.IsHighlighted = false;

    foreach (var edge in this.Edges)
      edge.IsHighlighted = false;
  }

  // ---- selection ----

  /// <summary>Unselects every node and edge.</summary>
  public void ClearSelection() {
    if (this.ClearSelectionSilently())
      this.RaiseSelectionChanged();
  }

  /// <summary>Selects every visible node.</summary>
  public void SelectAll() {
    var changed = false;
    foreach (var node in this.Nodes)
      if (node.IsVisible && !node.IsSelectedFlag) {
        node.IsSelectedFlag = true;
        changed = true;
      }

    if (changed)
      this.RaiseSelectionChanged();
  }

  internal void SetSelected(GraphNode node, bool selected) {
    if (node.IsSelectedFlag == selected)
      return;

    node.IsSelectedFlag = selected;
    this.RaiseSelectionChanged();
  }

  internal void SetSelected(GraphEdge edge, bool selected) {
    if (edge.IsSelectedFlag == selected)
      return;

    edge.IsSelectedFlag = selected;
    this.RaiseSelectionChanged();
  }

  private bool ClearSelectionSilently() {
    var changed = false;
    foreach (var node in this.Nodes)
      if (node.IsSelectedFlag) {
        node.IsSelectedFlag = false;
        changed = true;
      }

    foreach (var edge in this.Edges)
      if (edge.IsSelectedFlag) {
        edge.IsSelectedFlag = false;
        changed = true;
      }

    return changed;
  }

  private void SelectOnly(GraphNode? node, GraphEdge? edge) {
    var changed = this.ClearSelectionSilently();
    if (node is not null) {
      node.IsSelectedFlag = true;
      changed = true;
    }

    if (edge is not null) {
      edge.IsSelectedFlag = true;
      changed = true;
    }

    if (changed)
      this.RaiseSelectionChanged();
  }

  private void RaiseSelectionChanged() {
    this.Invalidate();
    this.SelectionChanged?.Invoke(this, EventArgs.Empty);
  }

  internal void NoteSelectionLost() => this.RaiseSelectionChanged();

  /// <summary>
  /// Removes the selected nodes (with their edges) and edges after <see cref="SelectionDeleting"/>
  /// allowed it; the Delete key calls this unless <see cref="ReadOnly"/> is set. Returns whether
  /// anything was removed.
  /// </summary>
  public bool DeleteSelection() {
    var nodes = (GraphNode[])[.. this.SelectedNodes];
    var edges = (GraphEdge[])[.. this.SelectedEdges];
    if (nodes.Length == 0 && edges.Length == 0)
      return false;

    var args = new GraphSelectionDeletingEventArgs(nodes, edges);
    this.SelectionDeleting?.Invoke(this, args);
    if (args.Cancel)
      return false;

    foreach (var edge in edges)
      if (ReferenceEquals(edge.View, this)) {
        edge.IsSelectedFlag = false;
        this.Edges.Remove(edge);
      }

    foreach (var node in nodes) {
      node.IsSelectedFlag = false;
      this.Nodes.Remove(node);
    }

    this.RaiseSelectionChanged();
    return true;
  }

  // ---- connecting ----

  /// <summary>
  /// The connection rule used when <see cref="CanConnect"/> is not set: the type tags are equal (or one is
  /// <see langword="null"/>), the two ports are not joined yet, and neither end is a
  /// <see cref="GraphPortMultiplicity.Single"/> port that already has an edge.
  /// </summary>
  public bool DefaultCanConnect(GraphPort output, GraphPort input) {
    ArgumentNullException.ThrowIfNull(output);
    ArgumentNullException.ThrowIfNull(input);
    if (output.TypeTag is not null && input.TypeTag is not null && !string.Equals(output.TypeTag, input.TypeTag, StringComparison.Ordinal))
      return false;

    if (this.Edges.Contains(output, input))
      return false;

    if (input.Multiplicity == GraphPortMultiplicity.Single && this.Edges.CountAttachedTo(input) > 0)
      return false;

    return output.Multiplicity != GraphPortMultiplicity.Single || this.Edges.CountAttachedTo(output) == 0;
  }

  /// <summary>
  /// Whether the two ports, in either order, may be joined: one output and one input of two different
  /// nodes of this view, which <see cref="CanConnect"/> (or <see cref="DefaultCanConnect"/>) accepts.
  /// </summary>
  public bool CanConnectPorts(GraphPort a, GraphPort b) {
    if (!TryOrder(a, b, out var output, out var input))
      return false;

    if (output.Node?.View != this || input.Node?.View != this || ReferenceEquals(output.Node, input.Node))
      return false;

    return this.CanConnect is { } rule ? rule(output, input) : this.DefaultCanConnect(output, input);
  }

  /// <summary>
  /// Joins the two ports, in either order, exactly as a drag from one to the other does: when
  /// <see cref="CanConnectPorts"/> agrees and no <see cref="EdgeCreating"/> handler cancels, the edge is
  /// added, <see cref="EdgeCreated"/> is raised and the edge returned; otherwise <see langword="null"/>.
  /// </summary>
  public GraphEdge? ConnectPorts(GraphPort a, GraphPort b) {
    if (!this.CanConnectPorts(a, b) || !TryOrder(a, b, out var output, out var input))
      return null;

    var edge = new GraphEdge(output, input);
    var creating = new GraphEdgeCreatingEventArgs(edge);
    this.EdgeCreating?.Invoke(this, creating);
    if (creating.Cancel)
      return null;

    this.Edges.Add(edge);
    this.EdgeCreated?.Invoke(this, new GraphEdgeEventArgs(edge));
    return edge;
  }

  private static bool TryOrder(GraphPort? a, GraphPort? b, out GraphPort output, out GraphPort input) {
    output = input = null!;
    if (a is null || b is null || a.Direction == b.Direction)
      return false;

    (output, input) = a.Direction == GraphPortDirection.Output ? (a, b) : (b, a);
    return true;
  }

  // ---- model notifications ----

  internal void OnItemChanged(bool geometry) {
    _geometryDirty |= geometry;
    this.Invalidate();
  }

  internal void OnNodeRemoved(GraphNode node, bool wasSelected) {
    if (ReferenceEquals(this.FocusedNode, node))
      this.FocusedNode = null;

    _geometryDirty = true;
    if (wasSelected)
      this.RaiseSelectionChanged();
    else
      this.Invalidate();
  }

  internal void OnNodesCleared(bool hadSelection) {
    this.FocusedNode = null;
    _geometryDirty = true;
    if (hadSelection)
      this.RaiseSelectionChanged();
    else
      this.Invalidate();
  }

  internal void OnGroupCollapsedChanged(GraphGroup group) {
    _geometryDirty = true;
    if (this.FocusedNode is { } focused && !focused.IsVisible)
      this.FocusedNode = null;

    this.Invalidate();
  }

  internal RectangleF GroupBounds(GraphGroup group) {
    this.EnsureGeometry();
    return group.CachedBounds;
  }

  /// <summary>Recomputes every group's frame: members' bounds, then child frames, padded, innermost first.</summary>
  private void EnsureGeometry() {
    if (!_geometryDirty)
      return;

    _geometryDirty = false;
    var groups = this.Groups;
    if (_groupsByDepth.Length != groups.Count)
      _groupsByDepth = new GraphGroup[groups.Count];

    for (var i = 0; i < groups.Count; ++i) {
      _groupsByDepth[i] = groups[i];
      groups[i].CachedBounds = RectangleF.Empty;
    }

    if (groups.Count == 0)
      return;

    Array.Sort(_groupsByDepth, static (a, b) => b.Depth.CompareTo(a.Depth));

    foreach (var node in this.Nodes)
      if (node.Group is { } group && ReferenceEquals(group.View, this))
        group.CachedBounds = Union(group.CachedBounds, node.Bounds);

    foreach (var group in _groupsByDepth) {
      var members = group.CachedBounds;
      if (members.IsEmpty)
        continue;

      var frame = RectangleF.FromLTRB(
          members.Left - GroupPadding,
          members.Top - GroupPadding - GroupHeaderHeight,
          members.Right + GroupPadding,
          members.Bottom + GroupPadding);
      if (group.IsCollapsed)
        frame = new RectangleF(frame.X, frame.Y, Math.Min(frame.Width, this.DefaultNodeWidth), GroupHeaderHeight + NodePadding + PortRowHeight);

      group.CachedBounds = frame;
      if (group.Parent is { } parent && ReferenceEquals(parent.View, this))
        parent.CachedBounds = Union(parent.CachedBounds, frame);
    }

    static RectangleF Union(RectangleF a, RectangleF b) => a.IsEmpty ? b : RectangleF.Union(a, b);
  }

  /// <summary>Where a node is drawn: its own bounds, or the box of the outermost collapsed group hiding it.</summary>
  private RectangleF RepresentativeBounds(GraphNode node) {
    this.EnsureGeometry();
    return node.Group?.CollapsedAncestor() is { } hidden ? hidden.CachedBounds : node.Bounds;
  }

  /// <inheritdoc/>
  private protected override void OnBoundsChanged() {
    base.OnBoundsChanged();
    this.Invalidate();
  }
}
