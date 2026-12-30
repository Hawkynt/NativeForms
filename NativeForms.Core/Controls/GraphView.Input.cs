using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

[DesignerCategory("Data and visualization")]
public partial class GraphView {
  /// <summary>The gesture the pointer is in.</summary>
  private enum DragKind : byte {
    None,
    Pan,
    PendingEmpty,
    PendingMove,
    Move,
    Connect,
    Band,
    Minimap,
  }

  /// <summary>How far, in device pixels, a point may be from an edge's stroke and still hit it.</summary>
  private const int _EdgeSlop = 5;

  private DragKind _drag;
  private Point _pressPoint;
  private Point _pointer;
  private MouseButtons _dragButton;
  private GraphPort? _connectFrom;
  private GraphPort? _connectTarget;
  private bool _connectTargetAccepted;
  private GraphPort? _hotPort;
  private GraphNode? _pressNode;
  private bool _pressReducesSelection;
  private GraphNode[]? _moving;
  private PointF[]? _movingStart;
  private bool[]? _bandBaseline;
  private MarqueeCombine _bandCombine;
  private (double Scale, PointF Origin) _minimapDrag;
  private object? _hovered;
  private HoverTip? _tip;
  private object? _lastClickItem;
  private long _lastClickTicks;

  // ---- hit testing ----

  /// <summary>What is under a client (device) point: the minimap, a port, a node, a group header or box, an edge, or nothing.</summary>
  public GraphHitTestInfo HitTest(Point client) {
    if (this.ShowMinimap && this.MinimapRect.Contains(client))
      return new GraphHitTestInfo(GraphHitArea.Minimap, null, null, null, null);

    this.EnsureGeometry();
    var s = this.DeviceScale;
    var graph = this.ClientToGraph(client);
    var portReach = Math.Max(6.0, (PortRadius + 2) * s);

    // Topmost first: nodes are painted in collection order.
    for (var i = this.Nodes.Count - 1; i >= 0; --i) {
      var node = this.Nodes[i];
      if (!node.IsVisible)
        continue;

      var bounds = node.Bounds;
      var reach = (float)(portReach / s);
      if (!RectangleF.Inflate(bounds, reach, 0).Contains(graph))
        continue;

      foreach (var port in node.Ports) {
        var center = this.ToDevice(node.GetPortLocation(port), s);
        double dx = client.X - center.X, dy = client.Y - center.Y;
        if ((dx * dx) + (dy * dy) <= portReach * portReach)
          return new GraphHitTestInfo(GraphHitArea.Port, node, port, null, null);
      }

      if (bounds.Contains(graph))
        return new GraphHitTestInfo(GraphHitArea.Node, node, null, null, null);
    }

    foreach (var group in this.Groups) {
      if (!group.IsCollapsed || !ReferenceEquals(group.CollapsedAncestor(), group))
        continue;

      if (group.CachedBounds.Contains(graph))
        return new GraphHitTestInfo(GraphHitArea.Group, null, null, null, group);
    }

    for (var i = this.Edges.Count - 1; i >= 0; --i) {
      var edge = this.Edges[i];
      var ends = this.ResolveEnds(edge);
      if (ends.Hidden)
        continue;

      var count = this.BuildPath(edge, ends, s, out var bezier);
      if (DistanceToPath(_pathBuffer.AsSpan(0, count), bezier, client) <= _EdgeSlop)
        return new GraphHitTestInfo(GraphHitArea.Edge, null, null, edge, null);
    }

    // Innermost expanded group whose header band is under the point.
    GraphGroup? header = null;
    foreach (var group in this.Groups) {
      var frame = group.CachedBounds;
      if (frame.IsEmpty || group.IsCollapsed || group.CollapsedAncestor() is not null)
        continue;

      var band = new RectangleF(frame.X, frame.Y, frame.Width, GroupHeaderHeight);
      if (band.Contains(graph) && (header is null || group.Depth > header.Depth))
        header = group;
    }

    return header is null ? GraphHitTestInfo.Nowhere : new GraphHitTestInfo(GraphHitArea.Group, null, null, null, header);
  }

  private static double DistanceToPath(ReadOnlySpan<Point> path, bool bezier, Point p) {
    var best = double.MaxValue;
    if (!bezier) {
      for (var i = 0; i + 1 < path.Length; ++i)
        best = Math.Min(best, DistanceToSegment(p, path[i], path[i + 1]));

      return best;
    }

    for (var i = 0; i + 3 < path.Length; i += 3) {
      var previous = path[i];
      const int steps = 24;
      for (var k = 1; k <= steps; ++k) {
        var t = (double)k / steps;
        var u = 1 - t;
        double a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
        var next = new Point(
            (int)Math.Round((a * path[i].X) + (b * path[i + 1].X) + (c * path[i + 2].X) + (d * path[i + 3].X)),
            (int)Math.Round((a * path[i].Y) + (b * path[i + 1].Y) + (c * path[i + 2].Y) + (d * path[i + 3].Y)));
        best = Math.Min(best, DistanceToSegment(p, previous, next));
        previous = next;
      }
    }

    return best;
  }

  private static double DistanceToSegment(Point p, Point a, Point b) {
    double dx = b.X - a.X, dy = b.Y - a.Y;
    var lengthSquared = (dx * dx) + (dy * dy);
    var t = lengthSquared == 0 ? 0 : Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / lengthSquared, 0, 1);
    double x = a.X + (t * dx) - p.X, y = a.Y + (t * dy) - p.Y;
    return Math.Sqrt((x * x) + (y * y));
  }

  /// <summary>Whether the point is on the collapse toggle at the left of a group header.</summary>
  private bool IsOnChevron(GraphGroup group, Point client) {
    var s = this.DeviceScale;
    var frame = this.ToDevice(group.CachedBounds, s);
    return client.X - frame.X <= (int)Math.Round(20 * s) && client.Y - frame.Y <= (int)Math.Round(GroupHeaderHeight * s);
  }

  // ---- mouse ----

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    _tip?.Hide();

    // GTK's summary of a double click that already arrived as two presses.
    if (e.Clicks >= 2)
      return;

    _pressPoint = _pointer = e.Location;
    _dragButton = e.Button;

    if (e.Button == MouseButtons.Middle) {
      _drag = DragKind.Pan;
      return;
    }

    var hit = this.HitTest(e.Location);
    if (e.Button == MouseButtons.Right) {
      // The context menu acts on what was clicked: select it first unless it is already part of the selection.
      if (hit.Node is { } rightNode && !rightNode.IsSelectedFlag)
        this.SelectOnly(rightNode, null);
      else if (hit.Edge is { } rightEdge && !rightEdge.IsSelectedFlag)
        this.SelectOnly(null, rightEdge);

      if (hit.Node is not null)
        this.FocusedNode = hit.Node;

      return;
    }

    if (e.Button != MouseButtons.Left)
      return;

    var isDouble = this.TrackClick(hit.Node ?? hit.Edge ?? (object?)hit.Group);
    switch (hit.Area) {
      case GraphHitArea.Minimap:
        _drag = DragKind.Minimap;
        var (_, scale, origin) = this.MinimapMapping(this.MinimapRect);
        _minimapDrag = (scale, origin);
        this.CenterOnMinimapPoint(e.Location);
        return;

      case GraphHitArea.Port when !this.ReadOnly:
        _drag = DragKind.Connect;
        _connectFrom = hit.Port;
        _connectTarget = null;
        this.Invalidate();
        return;

      case GraphHitArea.Port or GraphHitArea.Node:
        this.PressNode(hit.Node!, e, isDouble);
        return;

      case GraphHitArea.Edge:
        if (e.Control)
          this.SetSelected(hit.Edge!, !hit.Edge!.IsSelectedFlag);
        else if (e.Shift)
          this.SetSelected(hit.Edge!, true);
        else
          this.SelectOnly(null, hit.Edge);

        if (isDouble)
          this.EdgeActivated?.Invoke(this, new GraphEdgeEventArgs(hit.Edge!));

        return;

      case GraphHitArea.Group:
        var group = hit.Group!;
        if (this.IsOnChevron(group, e.Location) || isDouble) {
          group.IsCollapsed = !group.IsCollapsed;
          _lastClickItem = null;
          return;
        }

        this.BeginMove(GroupMembers(group));
        return;

      default:
        var band = this.EmptySpaceDrag == GraphEmptySpaceDrag.Select || e.Shift || e.Control;
        if (band) {
          this.BeginBand(e.Control ? MarqueeCombine.Toggle : e.Shift ? MarqueeCombine.Add : MarqueeCombine.Replace);
          return;
        }

        _drag = DragKind.PendingEmpty;
        return;
    }
  }

  private GraphNode[] GroupMembers(GraphGroup group) {
    var members = new List<GraphNode>();
    foreach (var node in this.Nodes)
      if (node.Group is { } own && own.IsWithin(group))
        members.Add(node);

    return [.. members];
  }

  /// <summary>Records a left press and answers whether it completes a double click on the same item.</summary>
  private bool TrackClick(object? item) {
    var now = Environment.TickCount64;
    if (item is not null && ReferenceEquals(item, _lastClickItem) && now - _lastClickTicks <= this.Theme.DoubleClickTime) {
      _lastClickItem = null;
      return true;
    }

    _lastClickItem = item;
    _lastClickTicks = now;
    return false;
  }

  private void PressNode(GraphNode node, MouseEventArgs e, bool isDouble) {
    this.FocusedNode = node;
    _pressReducesSelection = false;
    if (e.Control)
      this.SetSelected(node, !node.IsSelectedFlag);
    else if (e.Shift)
      this.SetSelected(node, true);
    else if (!node.IsSelectedFlag)
      this.SelectOnly(node, null);
    else
      _pressReducesSelection = true; // a plain click on one of several selected nodes keeps them for a drag, else narrows on release

    if (isDouble) {
      _pressReducesSelection = false;
      this.NodeActivated?.Invoke(this, new GraphNodeEventArgs(node));
      return;
    }

    _pressNode = node;
    _drag = DragKind.PendingMove;
    if (node.IsSelectedFlag)
      this.BeginMove([.. this.SelectedNodes]);
  }

  private void BeginMove(GraphNode[] nodes) {
    if (!this.AllowNodeDrag || nodes.Length == 0)
      return;

    _moving = nodes;
    _movingStart = new PointF[nodes.Length];
    for (var i = 0; i < nodes.Length; ++i)
      _movingStart[i] = nodes[i].Position;

    _drag = DragKind.PendingMove;
  }

  private void BeginBand(MarqueeCombine combine) {
    _bandCombine = combine;
    if (combine == MarqueeCombine.Replace)
      this.ClearSelectionSilently();

    _bandBaseline = new bool[this.Nodes.Count];
    for (var i = 0; i < _bandBaseline.Length; ++i)
      _bandBaseline[i] = this.Nodes[i].IsSelectedFlag;

    _drag = DragKind.Band;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    var previous = _pointer;
    _pointer = e.Location;
    switch (_drag) {
      case DragKind.None:
        this.TrackHover(e.Location);
        return;

      case DragKind.Pan:
        this.PanBy(e.X - previous.X, e.Y - previous.Y);
        return;

      case DragKind.PendingEmpty:
        if (!this.BeyondThreshold(e.Location))
          return;

        _drag = DragKind.Pan;
        this.PanBy(e.X - _pressPoint.X, e.Y - _pressPoint.Y);
        return;

      case DragKind.Minimap:
        this.CenterOnMinimapPoint(e.Location);
        return;

      case DragKind.PendingMove:
        if (!this.BeyondThreshold(e.Location))
          return;

        _drag = DragKind.Move;
        _pressReducesSelection = false;
        this.ClearRoutesOfMovingNodes();
        goto case DragKind.Move;

      case DragKind.Move:
        this.MoveNodesTo(e.Location);
        return;

      case DragKind.Connect:
        this.TrackConnectTarget(e.Location);
        this.Invalidate();
        return;

      case DragKind.Band:
        this.UpdateBand();
        this.Invalidate();
        return;
    }
  }

  private bool BeyondThreshold(Point point)
      => Math.Abs(point.X - _pressPoint.X) > _DragThreshold || Math.Abs(point.Y - _pressPoint.Y) > _DragThreshold;

  private void PanBy(int dx, int dy) {
    if (dx == 0 && dy == 0)
      return;

    _offX += dx;
    _offY += dy;
    this.Invalidate();
    this.ViewportChanged?.Invoke(this, EventArgs.Empty);
  }

  private void CenterOnMinimapPoint(Point client) {
    var (scale, origin) = _minimapDrag;
    if (scale <= 0)
      return;

    this.CenterOn(new PointF((float)((client.X - origin.X) / scale), (float)((client.Y - origin.Y) / scale)));
  }

  private void ClearRoutesOfMovingNodes() {
    if (_moving is null)
      return;

    foreach (var edge in this.Edges) {
      if (edge.Route is null)
        continue;

      foreach (var node in _moving)
        if (edge.Touches(node)) {
          edge.Route = null;
          break;
        }
    }
  }

  private void MoveNodesTo(Point client) {
    if (_moving is null || _movingStart is null)
      return;

    var s = this.DeviceScale;
    var dx = (float)((client.X - _pressPoint.X) / s);
    var dy = (float)((client.Y - _pressPoint.Y) / s);
    for (var i = 0; i < _moving.Length; ++i)
      _moving[i].Position = new PointF(_movingStart[i].X + dx, _movingStart[i].Y + dy);
  }

  private void TrackConnectTarget(Point client) {
    var hit = this.HitTest(client);
    var candidate = hit.Port is { } port && !ReferenceEquals(port, _connectFrom) ? port : null;
    _connectTarget = candidate;
    _connectTargetAccepted = candidate is not null && this.CanConnectPorts(_connectFrom!, candidate);
  }

  private void UpdateBand() {
    if (_bandBaseline is null)
      return;

    var a = this.ClientToGraph(_pressPoint);
    var b = this.ClientToGraph(_pointer);
    var band = RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    var count = Math.Min(_bandBaseline.Length, this.Nodes.Count);
    for (var i = 0; i < count; ++i) {
      var node = this.Nodes[i];
      var inside = node.IsVisible && band.IntersectsWith(node.Bounds);
      node.IsSelectedFlag = _bandCombine switch {
        MarqueeCombine.Add => _bandBaseline[i] || inside,
        MarqueeCombine.Toggle => _bandBaseline[i] ^ inside,
        _ => inside,
      };
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    var drag = _drag;
    _drag = DragKind.None;
    _pointer = e.Location;
    switch (drag) {
      case DragKind.PendingEmpty:
        _lastClickItem = null;
        this.ClearSelection();
        break;

      case DragKind.PendingMove:
        if (_pressReducesSelection && _pressNode is not null)
          this.SelectOnly(_pressNode, null);
        break;

      case DragKind.Move when _moving is { Length: > 0 } moving && _movingStart is not null:
        var offset = new SizeF(moving[0].Position.X - _movingStart[0].X, moving[0].Position.Y - _movingStart[0].Y);
        _lastClickItem = null;
        this.NodesMoved?.Invoke(this, new GraphNodesMovedEventArgs(moving, offset));
        break;

      case DragKind.Connect:
        this.TrackConnectTarget(e.Location);
        if (_connectFrom is { } from && _connectTarget is { } to && _connectTargetAccepted)
          this.ConnectPorts(from, to);

        _lastClickItem = null;
        break;

      case DragKind.Band:
        this.UpdateBand();
        this.RaiseSelectionChanged();
        break;
    }

    _pressReducesSelection = false;
    _connectFrom = null;
    _connectTarget = null;
    _connectTargetAccepted = false;
    _moving = null;
    _movingStart = null;
    _bandBaseline = null;
    _pressNode = null;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    var factor = e.Delta > 0 ? _WheelStep : 1.0 / _WheelStep;
    this.ZoomAt(_zoom * factor, e.Location);
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    _tip?.Hide();
    _hovered = null;
    if (_hotPort is not null) {
      _hotPort = null;
      this.Invalidate();
    }
  }

  private void TrackHover(Point client) {
    var hit = this.HitTest(client);
    object? hovered = hit.Port ?? hit.Node ?? (object?)hit.Edge;
    if (!ReferenceEquals(_hotPort, hit.Port)) {
      _hotPort = hit.Port;
      this.Invalidate();
    }

    if (ReferenceEquals(hovered, _hovered))
      return;

    _hovered = hovered;
    var tip = _tip ??= new HoverTip(this, this.HoveredTipText);
    tip.Location = client;
    tip.Arm();
  }

  /// <summary>The hover tip of whatever the pointer rests on: a port's own tip or "name: type", a node's or an edge's tip.</summary>
  private string? HoveredTipText() => _hovered switch {
    GraphPort port => !string.IsNullOrEmpty(port.ToolTipText) ? port.ToolTipText
        : port.TypeTag is null ? port.Name : $"{port.Name}: {port.TypeTag}",
    GraphNode node => string.IsNullOrEmpty(node.ToolTipText) ? null : node.ToolTipText,
    GraphEdge edge => string.IsNullOrEmpty(edge.ToolTipText) ? null : edge.ToolTipText,
    _ => null,
  };

  /// <summary>The tip text for whatever the pointer rests on, for tests and accessibility.</summary>
  internal string? CurrentToolTipText => this.HoveredTipText();

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _tip?.Dispose();
    _tip = null;
  }

  // ---- keyboard ----

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) switch {
    Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Enter => true,
    Keys.Escape => _drag != DragKind.None || _highlightActive,
    _ => base.IsInputKey(keyData),
  };

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    var control = (e.Modifiers & KeyModifiers.Control) != 0;
    switch (e.KeyCode) {
      case Keys.Left:
        e.Handled = this.MoveFocusAlongEdges(-1, 0);
        break;
      case Keys.Right:
        e.Handled = this.MoveFocusAlongEdges(1, 0);
        break;
      case Keys.Up:
        e.Handled = this.MoveFocusAlongEdges(0, -1);
        break;
      case Keys.Down:
        e.Handled = this.MoveFocusAlongEdges(0, 1);
        break;
      case Keys.Enter:
        if (this.FocusedNode is { } focused) {
          this.NodeActivated?.Invoke(this, new GraphNodeEventArgs(focused));
          e.Handled = true;
        }

        break;
      case Keys.Delete when !this.ReadOnly:
        e.Handled = this.DeleteSelection();
        break;
      case Keys.D0 or Keys.NumPad0 when control:
        this.FitToContent();
        e.Handled = true;
        break;
      case Keys.A when control:
        this.SelectAll();
        e.Handled = true;
        break;
      case Keys.Add or Keys.Oemplus:
        this.ZoomAt(_zoom * _WheelStep, new Point(this.Width / 2, this.Height / 2));
        e.Handled = true;
        break;
      case Keys.Subtract or Keys.OemMinus:
        this.ZoomAt(_zoom / _WheelStep, new Point(this.Width / 2, this.Height / 2));
        e.Handled = true;
        break;
      case Keys.Escape:
        if (_drag != DragKind.None) {
          if (_drag is DragKind.Move or DragKind.PendingMove && _moving is not null && _movingStart is not null)
            for (var i = 0; i < _moving.Length; ++i)
              _moving[i].Position = _movingStart[i];

          _drag = DragKind.None;
          _connectFrom = _connectTarget = null;
          _moving = null;
          _movingStart = null;
          _bandBaseline = null;
          this.Invalidate();
        } else
          this.ClearHighlight();

        e.Handled = true;
        break;
    }
  }

  /// <summary>
  /// Moves <see cref="FocusedNode"/> to the neighbour (along an edge, either way) that lies best in the
  /// direction (<paramref name="dx"/>, <paramref name="dy"/>), selects it and scrolls it into view. Without
  /// a focused node the first visible node takes the focus.
  /// </summary>
  private bool MoveFocusAlongEdges(int dx, int dy) {
    var current = this.FocusedNode;
    if (current is null) {
      foreach (var node in this.Nodes)
        if (node.IsVisible) {
          this.FocusNode(node);
          return true;
        }

      return false;
    }

    var from = Center(this.RepresentativeBounds(current));
    GraphNode? best = null;
    var bestScore = double.MaxValue;
    foreach (var edge in this.Edges) {
      var other = ReferenceEquals(edge.Source, current) ? edge.Target : ReferenceEquals(edge.Target, current) ? edge.Source : null;
      if (other is null || ReferenceEquals(other, current) || !other.IsVisible)
        continue;

      var to = Center(other.Bounds);
      var along = ((to.X - from.X) * dx) + ((to.Y - from.Y) * dy);
      if (along <= 0)
        continue;

      var across = Math.Abs(((to.X - from.X) * dy) - ((to.Y - from.Y) * dx));
      var score = along + (2 * across);
      if (score < bestScore) {
        bestScore = score;
        best = other;
      }
    }

    if (best is null)
      return false;

    this.FocusNode(best);
    return true;
  }

  private void FocusNode(GraphNode node) {
    this.FocusedNode = node;
    this.SelectOnly(node, null);
    this.EnsureVisible(node);
  }
}
