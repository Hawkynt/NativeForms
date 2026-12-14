using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

public partial class GraphView {
  /// <summary>The minimap's size and margin in logical pixels.</summary>
  private const int _MinimapWidth = 180;
  private const int _MinimapHeight = 120;
  private const int _MinimapMargin = 8;

  /// <summary>Text smaller than this many points is not drawn: at that zoom it is noise.</summary>
  private const float _MinTextPoints = 4.5f;

  /// <summary>Scratch for edge polylines, grown on demand and reused across frames.</summary>
  private Point[] _pathBuffer = new Point[16];

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var client = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(this.BackColor, client);

    this.EnsureGeometry();
    var s = this.DeviceScale;
    var visible = this.VisibleGraphBounds;
    var fonts = this.ScaledFonts();

    this.PaintGroupFrames(g, theme, s, visible, fonts);

    foreach (var edge in this.Edges)
      this.PaintEdge(g, theme, edge, s, client, fonts.Regular, fonts.ShowText);

    foreach (var node in this.Nodes)
      if (node.IsVisible && node.Bounds.IntersectsWith(visible))
        this.PaintNode(g, theme, node, s, fonts);

    this.PaintCollapsedGroups(g, theme, s, visible, fonts);
    this.PaintInteraction(g, theme, s);

    if (this.ShowMinimap)
      this.PaintMinimap(g, theme);

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width - 1, this.Height - 1));
  }

  /// <summary>The fonts for this zoom: the control font scaled and rounded to half points so a backend's
  /// font cache sees a bounded set of sizes.</summary>
  private (Font Regular, Font Bold, bool ShowText) ScaledFonts() {
    var font = this.Font;
    var size = (float)(Math.Round(font.SizeInPoints * _zoom * 2) / 2);
    var regular = new Font(font.Family, Math.Max(1, size), font.Style);
    return (regular, regular.WithStyle(FontStyle.Bold), size >= _MinTextPoints);
  }

  private static Color Fade(Color color, bool dim) => dim ? Color.FromArgb(Math.Max(24, color.A / 4), color) : color;

  private static Color Blend(Color top, Color bottom, double amount) {
    var inverse = 1 - amount;
    return Color.FromArgb(
        255,
        (int)Math.Round((top.R * amount) + (bottom.R * inverse)),
        (int)Math.Round((top.G * amount) + (bottom.G * inverse)),
        (int)Math.Round((top.B * amount) + (bottom.B * inverse)));
  }

  private bool IsDimmed(GraphNode node) => _highlightActive && !node.IsHighlighted;

  // ---- nodes ----

  private void PaintNode(IGraphics g, ITheme theme, GraphNode node, double s, (Font Regular, Font Bold, bool ShowText) fonts) {
    var rect = this.ToDevice(node.Bounds, s);
    var dim = this.IsDimmed(node);
    var accent = node.Accent.IsEmpty ? theme.Accent : node.Accent;
    var radius = Math.Max(1, (int)Math.Round(6 * s));

    // Far out a card is a few pixels: a tinted block says where it is without the cost of its parts.
    if (rect.Height < 10) {
      g.FillRectangle(Fade(node.IsSelectedFlag ? theme.Accent : Blend(accent, theme.FieldBackground, 0.5), dim), rect);
      return;
    }

    var field = theme.FieldBackground;
    g.FillRoundedRectangle(Fade(field, dim), rect, radius);

    var header = new Rectangle(rect.X, rect.Y, rect.Width, Math.Max(1, (int)Math.Round(HeaderHeight * s)));
    var headerFill = theme.IsHighContrast ? field : Blend(accent, field, 0.22);
    g.FillRoundedRectangle(Fade(headerFill, dim), header, radius);
    g.FillRectangle(Fade(headerFill, dim), new Rectangle(header.X, header.Y + (header.Height / 2), header.Width, header.Height - (header.Height / 2)));
    g.FillRectangle(Fade(accent, dim), new Rectangle(header.X + radius, header.Y, Math.Max(1, header.Width - (2 * radius)), Math.Max(2, (int)Math.Round(3 * s))));

    var text = Fade(theme.ControlText, dim);
    if (fonts.ShowText) {
      var pad = (int)Math.Round(6 * s);
      var titleLeft = header.X + pad;
      if (node.Icon is { } icon) {
        var side = (int)Math.Round(16 * s);
        // An icon: pixel for pixel, or enlarged by whole factors as the zoom allows, never smeared.
        IconPlacement.Draw(g, icon, new Rectangle(titleLeft, header.Y + ((header.Height - side) / 2), side, side));
        titleLeft += side + pad;
      }

      g.DrawText(node.Title, fonts.Bold, text, new Rectangle(titleLeft, header.Y, Math.Max(0, header.Right - pad - titleLeft), header.Height), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
    }

    this.PaintPorts(g, theme, node, s, fonts, dim);

    if (fonts.ShowText && node.BodyText is { } body) {
      var rows = Math.Max(node.Ports.InputCount, node.Ports.OutputCount);
      var top = rect.Y + (int)Math.Round((HeaderHeight + (rows * PortRowHeight)) * s);
      var pad = (int)Math.Round(6 * s);
      var line = (int)Math.Round(BodyLineHeight * s);
      var height = Math.Max(0, Math.Min(node.BodyLines * line, rect.Bottom - top));
      g.DrawText(body, fonts.Regular, Fade(theme.DisabledText, dim), new Rectangle(rect.X + pad, top, Math.Max(0, rect.Width - (2 * pad)), height), ContentAlignment.TopLeft);
    }

    var focused = ReferenceEquals(node, this.FocusedNode) && this.Focused;
    var outline = node.IsSelectedFlag || node.IsHighlighted ? theme.Accent : theme.Border;
    var thickness = node.IsSelectedFlag ? Math.Max(2, (int)Math.Round(2 * s)) : node.IsHighlighted ? 2 : 1;
    g.DrawRoundedRectangle(Fade(outline, dim), rect, radius, thickness);
    if (focused)
      g.DrawRoundedRectangle(theme.ControlText, Rectangle.Inflate(rect, 3, 3), radius + 3, 1);
  }

  private void PaintPorts(IGraphics g, ITheme theme, GraphNode node, double s, (Font Regular, Font Bold, bool ShowText) fonts, bool dim) {
    if (node.Ports.Count == 0)
      return;

    var radius = Math.Max(2, (int)Math.Round(PortRadius * s));
    var pad = (int)Math.Round(10 * s);
    var row = (int)Math.Round(PortRowHeight * s);
    var halfWidth = (int)Math.Round(node.EffectiveSize.Width * s / 2);
    foreach (var port in node.Ports) {
      var center = this.ToDevice(node.GetPortLocation(port), s);
      var dot = new Rectangle(center.X - radius, center.Y - radius, 2 * radius, 2 * radius);
      var connected = port.EdgeCount > 0;
      var hot = ReferenceEquals(port, _hotPort) || ReferenceEquals(port, _connectFrom);
      var ring = ReferenceEquals(port, _connectTarget)
          ? (_connectTargetAccepted ? theme.Accent : theme.DisabledText)
          : hot ? theme.Accent : theme.Border;
      g.FillEllipse(Fade(connected ? theme.Accent : theme.FieldBackground, dim), dot);
      g.DrawEllipse(Fade(ring, dim), dot, hot || ReferenceEquals(port, _connectTarget) ? 2 : 1);
      if (ReferenceEquals(port, _connectTarget) && _connectTargetAccepted)
        g.DrawEllipse(theme.Accent, Rectangle.Inflate(dot, 3, 3), 2);

      if (!fonts.ShowText)
        continue;

      var label = port.Direction == GraphPortDirection.Input
          ? new Rectangle(center.X + pad, center.Y - (row / 2), Math.Max(0, halfWidth - pad), row)
          : new Rectangle(center.X - halfWidth, center.Y - (row / 2), Math.Max(0, halfWidth - pad), row);
      g.DrawText(port.Name, fonts.Regular, Fade(theme.ControlText, dim), label,
          port.Direction == GraphPortDirection.Input ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleRight, TextTrimming.Ellipsis);
    }
  }

  // ---- groups ----

  private void PaintGroupFrames(IGraphics g, ITheme theme, double s, RectangleF visible, (Font Regular, Font Bold, bool ShowText) fonts) {
    // Outermost first, so nested frames are drawn over their parents.
    for (var i = _groupsByDepth.Length - 1; i >= 0; --i) {
      var group = _groupsByDepth[i];
      var frame = group.CachedBounds;
      if (frame.IsEmpty || group.IsCollapsed || group.CollapsedAncestor() is not null || !frame.IntersectsWith(visible))
        continue;

      var rect = this.ToDevice(frame, s);
      var tint = group.Color.IsEmpty ? theme.Accent : group.Color;
      var dim = _highlightActive;
      var radius = Math.Max(1, (int)Math.Round(8 * s));
      if (!theme.IsHighContrast)
        g.FillRoundedRectangle(Color.FromArgb(dim ? 10 : 22, tint), rect, radius);

      g.DrawRoundedRectangle(Color.FromArgb(dim ? 60 : 140, tint), rect, radius);
      if (!fonts.ShowText)
        continue;

      var header = new Rectangle(rect.X, rect.Y, rect.Width, (int)Math.Round(GroupHeaderHeight * s));
      this.PaintChevron(g, Fade(theme.ControlText, dim), header, s, expanded: true);
      var left = header.X + (int)Math.Round(20 * s);
      g.DrawText(group.Title, fonts.Bold, Fade(theme.ControlText, dim), new Rectangle(left, header.Y, Math.Max(0, header.Right - left - 4), header.Height), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
    }
  }

  private void PaintCollapsedGroups(IGraphics g, ITheme theme, double s, RectangleF visible, (Font Regular, Font Bold, bool ShowText) fonts) {
    foreach (var group in this.Groups) {
      if (!group.IsCollapsed || !ReferenceEquals(group.CollapsedAncestor(), group))
        continue;

      var frame = group.CachedBounds;
      if (frame.IsEmpty || !frame.IntersectsWith(visible))
        continue;

      var rect = this.ToDevice(frame, s);
      var tint = group.Color.IsEmpty ? theme.Accent : group.Color;
      var radius = Math.Max(1, (int)Math.Round(6 * s));
      var dim = _highlightActive;
      g.FillRoundedRectangle(Fade(theme.IsHighContrast ? theme.FieldBackground : Blend(tint, theme.FieldBackground, 0.18), dim), rect, radius);
      g.DrawRoundedRectangle(Fade(tint, dim), rect, radius, 2);
      if (!fonts.ShowText)
        continue;

      var header = new Rectangle(rect.X, rect.Y, rect.Width, (int)Math.Round(GroupHeaderHeight * s));
      this.PaintChevron(g, Fade(theme.ControlText, dim), header, s, expanded: false);
      var left = header.X + (int)Math.Round(20 * s);
      g.DrawText(group.Title, fonts.Bold, Fade(theme.ControlText, dim), new Rectangle(left, header.Y, Math.Max(0, header.Right - left - 4), header.Height), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
    }
  }

  /// <summary>The collapse toggle at the left of a group header: pointing down when expanded, right when collapsed.</summary>
  private void PaintChevron(IGraphics g, Color color, Rectangle header, double s, bool expanded) {
    var size = Math.Max(3, (int)Math.Round(4 * s));
    var cx = header.X + (int)Math.Round(10 * s);
    var cy = header.Y + (header.Height / 2);
    Span<Point> triangle = stackalloc Point[3];
    if (expanded) {
      triangle[0] = new(cx - size, cy - (size / 2));
      triangle[1] = new(cx + size, cy - (size / 2));
      triangle[2] = new(cx, cy + (size / 2) + 1);
    } else {
      triangle[0] = new(cx - (size / 2), cy - size);
      triangle[1] = new(cx + (size / 2) + 1, cy);
      triangle[2] = new(cx - (size / 2), cy + size);
    }

    g.FillPolygon(color, triangle);
  }

  // ---- edges ----

  /// <summary>The geometry of one edge in graph units: its two ends and the tangents it leaves and enters along.</summary>
  private readonly record struct EdgeEnds(PointF Start, PointF StartDirection, PointF End, PointF EndDirection, bool Hidden);

  private EdgeEnds ResolveEnds(GraphEdge edge) {
    var sourceHidden = edge.Source.Group?.CollapsedAncestor();
    var targetHidden = edge.Target.Group?.CollapsedAncestor();
    if (sourceHidden is not null && ReferenceEquals(sourceHidden, targetHidden))
      return new EdgeEnds(default, default, default, default, Hidden: true);

    var sourceBox = sourceHidden?.CachedBounds ?? edge.Source.Bounds;
    var targetBox = targetHidden?.CachedBounds ?? edge.Target.Bounds;
    var route = edge.Route;
    var hasRoute = route is { Length: > 0 } && sourceHidden is null && targetHidden is null;

    PointF start, startDirection, end, endDirection;
    if (edge.SourcePort is { } sp && sourceHidden is null) {
      start = edge.Source.GetPortLocation(sp);
      startDirection = new PointF(1, 0);
    } else {
      var toward = hasRoute ? route![0] : Center(targetBox);
      (start, startDirection) = SideAnchor(sourceBox, toward);
    }

    if (edge.TargetPort is { } tp && targetHidden is null) {
      end = edge.Target.GetPortLocation(tp);
      endDirection = new PointF(-1, 0);
    } else {
      var toward = hasRoute ? route![^1] : Center(sourceBox);
      (end, endDirection) = SideAnchor(targetBox, toward);
    }

    return new EdgeEnds(start, startDirection, end, endDirection, Hidden: false);
  }

  private static PointF Center(RectangleF r) => new(r.X + (r.Width / 2), r.Y + (r.Height / 2));

  /// <summary>The middle of the side of <paramref name="box"/> that faces <paramref name="toward"/>, and that side's outward normal.</summary>
  private static (PointF Point, PointF Normal) SideAnchor(RectangleF box, PointF toward) {
    var center = Center(box);
    var dx = toward.X - center.X;
    var dy = toward.Y - center.Y;

    // Compare against the box's aspect so a wide node is left through its bottom unless the target is clearly beside it.
    if (Math.Abs(dx) * box.Height >= Math.Abs(dy) * box.Width)
      return dx >= 0 ? (new PointF(box.Right, center.Y), new PointF(1, 0)) : (new PointF(box.Left, center.Y), new PointF(-1, 0));

    return dy >= 0 ? (new PointF(center.X, box.Bottom), new PointF(0, 1)) : (new PointF(center.X, box.Top), new PointF(0, -1));
  }

  /// <summary>Writes the device-space path of an edge into <see cref="_pathBuffer"/> and returns the point count.
  /// A spline is written as Bezier quadruples (start, c1, c2, end, c1, c2, end, …), anything else as a polyline.</summary>
  private int BuildPath(GraphEdge edge, in EdgeEnds ends, double s, out bool bezier) {
    var route = edge.Route;
    var hasRoute = route is { Length: > 0 } && edge.Source.Group?.CollapsedAncestor() is null && edge.Target.Group?.CollapsedAncestor() is null;
    var routing = this.EdgeRouting;
    bezier = routing == GraphEdgeRouting.Spline;

    if (!hasRoute) {
      var start = ends.Start;
      var end = ends.End;
      switch (routing) {
        case GraphEdgeRouting.Straight:
          this.EnsurePath(2);
          _pathBuffer[0] = this.ToDevice(start, s);
          _pathBuffer[1] = this.ToDevice(end, s);
          return 2;
        case GraphEdgeRouting.Orthogonal: {
          this.EnsurePath(4);
          _pathBuffer[0] = this.ToDevice(start, s);
          if (ends.StartDirection.X != 0) {
            var midX = (start.X + end.X) / 2;
            _pathBuffer[1] = this.ToDevice(new PointF(midX, start.Y), s);
            _pathBuffer[2] = this.ToDevice(new PointF(midX, end.Y), s);
          } else {
            var midY = (start.Y + end.Y) / 2;
            _pathBuffer[1] = this.ToDevice(new PointF(start.X, midY), s);
            _pathBuffer[2] = this.ToDevice(new PointF(end.X, midY), s);
          }

          _pathBuffer[3] = this.ToDevice(end, s);
          return 4;
        }
        default: {
          var dx = end.X - start.X;
          var dy = end.Y - start.Y;
          var reach = Math.Max(30f, (float)Math.Sqrt((dx * dx) + (dy * dy)) / 2.5f);
          this.EnsurePath(4);
          _pathBuffer[0] = this.ToDevice(start, s);
          _pathBuffer[1] = this.ToDevice(new PointF(start.X + (ends.StartDirection.X * reach), start.Y + (ends.StartDirection.Y * reach)), s);
          _pathBuffer[2] = this.ToDevice(new PointF(end.X + (ends.EndDirection.X * reach), end.Y + (ends.EndDirection.Y * reach)), s);
          _pathBuffer[3] = this.ToDevice(end, s);
          return 4;
        }
      }
    }

    var count = route!.Length + 2;
    if (!bezier) {
      this.EnsurePath(count * 2);
      var at = 0;
      var previous = ends.Start;
      _pathBuffer[at++] = this.ToDevice(previous, s);
      for (var i = 0; i <= route.Length; ++i) {
        var next = i < route.Length ? route[i] : ends.End;
        if (routing == GraphEdgeRouting.Orthogonal && previous.X != next.X && previous.Y != next.Y)
          _pathBuffer[at++] = this.ToDevice(new PointF(previous.X, next.Y), s);

        _pathBuffer[at++] = this.ToDevice(next, s);
        previous = next;
      }

      return at;
    }

    // Catmull-Rom through start, bends and end, written as cubic Bezier segments (tension 1/6).
    this.EnsurePath(1 + (3 * (count - 1)));
    _pathBuffer[0] = this.ToDevice(ends.Start, s);
    var written = 1;
    for (var i = 0; i < count - 1; ++i) {
      var p0 = PathPoint(ends, route, count, i - 1);
      var p1 = PathPoint(ends, route, count, i);
      var p2 = PathPoint(ends, route, count, i + 1);
      var p3 = PathPoint(ends, route, count, i + 2);
      _pathBuffer[written++] = this.ToDevice(new PointF(p1.X + ((p2.X - p0.X) / 6), p1.Y + ((p2.Y - p0.Y) / 6)), s);
      _pathBuffer[written++] = this.ToDevice(new PointF(p2.X - ((p3.X - p1.X) / 6), p2.Y - ((p3.Y - p1.Y) / 6)), s);
      _pathBuffer[written++] = this.ToDevice(p2, s);
    }

    return written;
  }

  /// <summary>Point <paramref name="index"/> of start, bends, end; one step before the start or past the end
  /// extends along the port tangent, so a spline leaves and enters its ports sideways.</summary>
  private static PointF PathPoint(in EdgeEnds ends, PointF[] route, int count, int index) {
    if (index <= 0)
      return index == 0 ? ends.Start : new PointF(ends.Start.X - (ends.StartDirection.X * 40), ends.Start.Y - (ends.StartDirection.Y * 40));

    if (index >= count - 1)
      return index == count - 1 ? ends.End : new PointF(ends.End.X - (ends.EndDirection.X * 40), ends.End.Y - (ends.EndDirection.Y * 40));

    return route[index - 1];
  }

  private void EnsurePath(int count) {
    if (_pathBuffer.Length < count)
      _pathBuffer = new Point[Math.Max(count, _pathBuffer.Length * 2)];
  }

  private static Rectangle PathBounds(ReadOnlySpan<Point> points) {
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    foreach (var p in points) {
      left = Math.Min(left, p.X);
      top = Math.Min(top, p.Y);
      right = Math.Max(right, p.X);
      bottom = Math.Max(bottom, p.Y);
    }

    return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
  }

  private void PaintEdge(IGraphics g, ITheme theme, GraphEdge edge, double s, Rectangle client, Font font, bool showText) {
    var ends = this.ResolveEnds(edge);
    if (ends.Hidden)
      return;

    var count = this.BuildPath(edge, ends, s, out var bezier);
    var path = _pathBuffer.AsSpan(0, count);
    var bounds = PathBounds(path);
    bounds.Inflate(12, 12);
    if (!bounds.IntersectsWith(client))
      return;

    var dim = _highlightActive && !edge.IsHighlighted;
    var baseColor = edge.Color.IsEmpty ? Color.FromArgb(theme.IsHighContrast ? 255 : 170, theme.ControlText) : edge.Color;
    var color = edge.IsSelectedFlag || edge.IsHighlighted ? theme.Accent : baseColor;
    color = Fade(color, dim);
    var thickness = edge.IsSelectedFlag || edge.IsHighlighted ? Math.Max(2, (int)Math.Round(2 * s)) : Math.Max(1, (int)Math.Round(1.25 * s));

    if (bezier) {
      for (var i = 0; i + 3 < count; i += 3)
        g.DrawBezier(color, path[i], path[i + 1], path[i + 2], path[i + 3], thickness, edge.LineStyle);
    } else
      g.DrawPolyline(color, path, thickness, edge.LineStyle);

    var arrow = Math.Clamp((int)Math.Round(9 * s), 5, 18);
    if ((edge.Arrowheads & GraphArrowheads.Target) != 0)
      PaintArrowhead(g, color, path[count - 1], path[count - 2], arrow);
    if ((edge.Arrowheads & GraphArrowheads.Source) != 0)
      PaintArrowhead(g, color, path[0], path[1], arrow);

    if (showText && !string.IsNullOrEmpty(edge.Label)) {
      var middle = PathMiddle(path, bezier);
      var size = g.MeasureText(edge.Label, font);
      var box = new Rectangle(middle.X - (size.Width / 2) - 3, middle.Y - (size.Height / 2) - 1, size.Width + 6, size.Height + 2);
      g.FillRectangle(Fade(theme.FieldBackground, dim), box);
      g.DrawText(edge.Label, font, Fade(theme.ControlText, dim), box, ContentAlignment.MiddleCenter);
    }
  }

  /// <summary>A filled triangle with its tip at <paramref name="tip"/>, pointing away from <paramref name="from"/>.</summary>
  private static void PaintArrowhead(IGraphics g, Color color, Point tip, Point from, int length) {
    double dx = tip.X - from.X, dy = tip.Y - from.Y;
    var norm = Math.Sqrt((dx * dx) + (dy * dy));
    if (norm < 0.5)
      return;

    dx /= norm;
    dy /= norm;
    var width = length * 0.45;
    var baseX = tip.X - (dx * length);
    var baseY = tip.Y - (dy * length);
    Span<Point> triangle = stackalloc Point[3];
    triangle[0] = tip;
    triangle[1] = new((int)Math.Round(baseX - (dy * width)), (int)Math.Round(baseY + (dx * width)));
    triangle[2] = new((int)Math.Round(baseX + (dy * width)), (int)Math.Round(baseY - (dx * width)));
    g.FillPolygon(color, triangle);
  }

  /// <summary>The point half-way along a path: the middle segment's middle, or the middle Bezier's t = ½.</summary>
  private static Point PathMiddle(ReadOnlySpan<Point> path, bool bezier) {
    if (bezier) {
      var segments = (path.Length - 1) / 3;
      var i = (segments / 2) * 3;
      var p0 = path[i];
      var c1 = path[i + 1];
      var c2 = path[i + 2];
      var p3 = path[i + 3];
      return new Point(
          (int)Math.Round((p0.X + (3 * c1.X) + (3 * c2.X) + p3.X) / 8.0),
          (int)Math.Round((p0.Y + (3 * c1.Y) + (3 * c2.Y) + p3.Y) / 8.0));
    }

    var mid = (path.Length - 1) / 2;
    return new Point((path[mid].X + path[mid + 1].X) / 2, (path[mid].Y + path[mid + 1].Y) / 2);
  }

  // ---- interaction overlays ----

  private void PaintInteraction(IGraphics g, ITheme theme, double s) {
    if (_drag == DragKind.Connect && _connectFrom?.Node is { } node) {
      var start = this.ToDevice(node.GetPortLocation(_connectFrom), s);
      var end = _pointer;
      var reach = Math.Max(30, Math.Abs(end.X - start.X) / 2);
      var outward = _connectFrom.Direction == GraphPortDirection.Output ? 1 : -1;
      var color = _connectTarget is not null && !_connectTargetAccepted ? theme.DisabledText : theme.Accent;
      g.DrawBezier(color, start, new Point(start.X + (outward * reach), start.Y), new Point(end.X - (outward * reach), end.Y), end, 2, DashStyle.Dash);
    }

    if (_drag == DragKind.Band) {
      var band = Rectangle.FromLTRB(Math.Min(_pressPoint.X, _pointer.X), Math.Min(_pressPoint.Y, _pointer.Y), Math.Max(_pressPoint.X, _pointer.X), Math.Max(_pressPoint.Y, _pointer.Y));
      if (!theme.IsHighContrast)
        g.FillRectangle(Color.FromArgb(40, theme.SelectionBackground), band);

      g.DrawRectangle(theme.SelectionBackground, band);
    }
  }

  // ---- minimap ----

  /// <summary>The minimap's client rectangle.</summary>
  private Rectangle MinimapRect {
    get {
      var width = this.LogicalToDevice(_MinimapWidth);
      var height = this.LogicalToDevice(_MinimapHeight);
      var margin = this.LogicalToDevice(_MinimapMargin);
      return new Rectangle(this.Width - width - margin, this.Height - height - margin, width, height);
    }
  }

  /// <summary>The graph-to-minimap mapping: the union of the content and the visible region, scaled to fit and centred.</summary>
  private (RectangleF World, double Scale, PointF Origin) MinimapMapping(Rectangle mini) {
    var world = this.ContentBounds;
    var visible = this.VisibleGraphBounds;
    world = world.IsEmpty ? visible : RectangleF.Union(world, visible);
    if (world.Width <= 0 || world.Height <= 0)
      return (world, 1, PointF.Empty);

    var inner = Rectangle.Inflate(mini, -4, -4);
    var scale = Math.Min(inner.Width / world.Width, inner.Height / world.Height);
    var originX = inner.X + ((inner.Width - (world.Width * scale)) / 2) - (world.X * scale);
    var originY = inner.Y + ((inner.Height - (world.Height * scale)) / 2) - (world.Y * scale);
    return (world, scale, new PointF((float)originX, (float)originY));
  }

  private static Rectangle MiniRect(RectangleF graph, double scale, PointF origin) {
    var x = (int)Math.Round(origin.X + (graph.X * scale));
    var y = (int)Math.Round(origin.Y + (graph.Y * scale));
    return new Rectangle(x, y, Math.Max(1, (int)Math.Round(graph.Width * scale)), Math.Max(1, (int)Math.Round(graph.Height * scale)));
  }

  private void PaintMinimap(IGraphics g, ITheme theme) {
    var mini = this.MinimapRect;
    if (mini.Width < 20 || mini.Height < 20 || mini.X < 0 || mini.Y < 0)
      return;

    g.FillRectangle(Color.FromArgb(theme.IsHighContrast ? 255 : 235, theme.FieldBackground), mini);
    g.DrawRectangle(theme.Border, mini);
    var (_, scale, origin) = this.MinimapMapping(mini);
    g.PushClip(mini);
    foreach (var group in this.Groups)
      if (!group.CachedBounds.IsEmpty && group.IsCollapsed && ReferenceEquals(group.CollapsedAncestor(), group))
        g.FillRectangle(theme.Border, MiniRect(group.CachedBounds, scale, origin));

    foreach (var node in this.Nodes)
      if (node.IsVisible)
        g.FillRectangle(node.IsSelectedFlag ? theme.Accent : theme.Border, MiniRect(node.Bounds, scale, origin));

    g.DrawRectangle(theme.Accent, MiniRect(this.VisibleGraphBounds, scale, origin), 2);
    g.PopClip();
  }
}
