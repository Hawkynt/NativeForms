using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A hierarchy as areas in proportion to the values: nested rectangles (<see cref="ChartType.Treemap"/>, divided as
/// <see cref="ChartSeriesOptions.TreemapLayout"/> says), packed circles (<see cref="ChartType.CircularTreemap"/>) or
/// straight-edged cells in a round outline (<see cref="ChartType.ConvexTreemap"/>).
/// </summary>
public sealed class TreemapRenderer : TreeRenderer {
  /// <summary>Rectangles.</summary>
  public static TreemapRenderer Treemap { get; } = new(ChartType.Treemap);

  /// <summary>Circles.</summary>
  public static TreemapRenderer CircularTreemap { get; } = new(ChartType.CircularTreemap);

  /// <summary>Straight-edged cells.</summary>
  public static TreemapRenderer ConvexTreemap { get; } = new(ChartType.ConvexTreemap);

  private TreemapRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var tree = new ChartTree(context, NameOf);
    if (tree.Root.Children.Count == 0)
      return;

    switch (this.ChartType) {
      case ChartType.Treemap: {
        var bounds = context.Bounds;
        Rectangles(context, shapes, tree.Root, bounds.X, bounds.Y, bounds.Width, bounds.Height, context.Series[0].OptionsOrDefault.TreemapLayout);
        break;
      }
      case ChartType.CircularTreemap: {
        var (center, radius) = Disc(context, context.Scale(2));
        var packed = new Dictionary<ChartTree.Node, CirclePacking.Circle>();
        var whole = Pack(tree.Root, packed);
        Circles(context, shapes, tree.Root, packed, center.X, center.Y, radius / whole);
        break;
      }
      default: {
        // An ellipse of 48 corners fills the area better than a circle and still has no straight side of its own.
        var bounds = Rectangle.Inflate(context.Bounds, -context.Scale(2), -context.Scale(2));
        var outline = new PointF[48];
        for (var i = 0; i < outline.Length; ++i) {
          var (sin, cos) = Math.SinCos(2 * Math.PI * i / outline.Length);
          outline[i] = new((float)(bounds.X + bounds.Width * (1 + cos) / 2), (float)(bounds.Y + bounds.Height * (1 + sin) / 2));
        }

        Cells(context, shapes, tree.Root, outline);
        break;
      }
    }
  }

  #region Rectangles

  private static void Rectangles(ChartRenderContext context, ChartShapes shapes, ChartTree.Node node, double x, double y, double width, double height, TreemapLayout layout) {
    var chart = context.Chart!;
    if (node.Parent is not null) {
      var box = Snap(x, y, width, height);
      var space = context.Series[0].OptionsOrDefault.CellGap;
      if (space > 0) {
        space = context.Scale(space);
        box = new(box.X + space / 2, box.Y + space / 2, box.Width - space, box.Height - space);
      }

      if (box.Width < 1 || box.Height < 1)
        return;

      var leaf = node.Children.Count == 0;
      var fill = leaf ? node.Color : Mix(chart.BackColor, node.Color, 0.35);
      shapes.Rectangle(node.Series, node.Point, box, fill, space < 0 ? chart.BackColor : default);
      var font = context.Series[node.Series].Geometry.LabelFont;
      var text = TextOf(context, node);
      var size = context.MeasureText(text, font);
      var gap = context.Scale(4);
      if (leaf) {
        if (size.Height + gap <= box.Height && box.Width > context.Scale(28))
          shapes.Text(text, font, InkOn(context, fill), new(box.X + gap, box.Y + gap / 2, box.Width - gap * 2, size.Height), ContentAlignment.MiddleLeft);
        return;
      }

      // A group keeps a line for its name when that leaves its children most of it.
      var header = size.Height + gap / 2;
      if (box.Height > header * 3 && box.Width > context.Scale(28)) {
        shapes.Text(text, font, InkOn(context, fill), new(box.X + gap, box.Y, box.Width - gap * 2, header), ContentAlignment.MiddleLeft);
        y += header;
        height -= header;
      }

      var inset = context.Scale(2);
      if (width > inset * 4 && height > inset * 4)
        (x, width, height) = (x + inset, width - inset * 2, height - inset);
    }

    var children = node.Children.ToArray();
    switch (layout) {
      case TreemapLayout.Slice:
      case TreemapLayout.SliceDice when node.Depth % 2 == 1:
        foreach (var child in children) {
          var part = height * child.Value / node.Value;
          Rectangles(context, shapes, child, x, y, width, part, layout);
          y += part;
        }

        break;
      case TreemapLayout.Dice:
      case TreemapLayout.SliceDice:
        foreach (var child in children) {
          var part = width * child.Value / node.Value;
          Rectangles(context, shapes, child, x, y, part, height, layout);
          x += part;
        }

        break;
      case TreemapLayout.Binary:
        Halves(context, shapes, children, x, y, width, height);
        break;
      default:
        Array.Sort(children, static (a, b) => b.Value.CompareTo(a.Value));
        Squarify(context, shapes, children, node.Value, x, y, width, height);
        break;
    }
  }

  private static void Halves(ChartRenderContext context, ChartShapes shapes, ReadOnlySpan<ChartTree.Node> children, double x, double y, double width, double height) {
    if (children.Length == 1) {
      Rectangles(context, shapes, children[0], x, y, width, height, TreemapLayout.Binary);
      return;
    }

    var (at, share) = Split(children);
    if (width >= height) {
      Halves(context, shapes, children[..at], x, y, width * share, height);
      Halves(context, shapes, children[at..], x + width * share, y, width * (1 - share), height);
    } else {
      Halves(context, shapes, children[..at], x, y, width, height * share);
      Halves(context, shapes, children[at..], x, y + height * share, width, height * (1 - share));
    }
  }

  /// <summary>Where a list of nodes parts into halves of nearly equal value, and the first half's share.</summary>
  private static (int At, double Share) Split(ReadOnlySpan<ChartTree.Node> nodes) {
    var total = 0d;
    foreach (var node in nodes)
      total += node.Value;

    double sum = nodes[0].Value;
    var at = 1;
    while (at < nodes.Length - 1 && Math.Abs(sum + nodes[at].Value - total / 2) < Math.Abs(sum - total / 2))
      sum += nodes[at++].Value;
    return (at, sum / total);
  }

  /// <summary>
  /// The squarified treemap of Bruls, Huizing and van Wijk (2000): fills the shorter side with a row of
  /// nodes as long as the worst aspect ratio in it improves, then goes on in what is left.
  /// </summary>
  private static void Squarify(ChartRenderContext context, ChartShapes shapes, ReadOnlySpan<ChartTree.Node> nodes, double total, double x, double y, double width, double height) {
    while (nodes.Length > 0) {
      var side = Math.Min(width, height);
      if (side <= 0 || total <= 0)
        return;

      var scale = width * height / total;
      double row = nodes[0].Value;
      var count = 1;
      while (count < nodes.Length && Worst(nodes[0].Value, nodes[count].Value, row + nodes[count].Value) <= Worst(nodes[0].Value, nodes[count - 1].Value, row))
        row += nodes[count++].Value;

      var depth = row * scale / side;
      var along = 0d;
      foreach (var node in nodes[..count]) {
        var length = side * node.Value / row;
        if (width >= height)
          Rectangles(context, shapes, node, x, y + along, depth, length, TreemapLayout.Squarify);
        else
          Rectangles(context, shapes, node, x + along, y, length, depth, TreemapLayout.Squarify);
        along += length;
      }

      if (width >= height)
        (x, width) = (x + depth, width - depth);
      else
        (y, height) = (y + depth, height - depth);
      total -= row;
      nodes = nodes[count..];

      double Worst(double largest, double smallest, double sum) {
        var area = sum * scale;
        return Math.Max(side * side * largest * scale / (area * area), area * area / (side * side * smallest * scale));
      }
    }
  }

  private static Rectangle Snap(double x, double y, double width, double height) {
    int left = (int)Math.Round(x), top = (int)Math.Round(y);
    return new(left, top, (int)Math.Round(x + width) - left, (int)Math.Round(y + height) - top);
  }

  #endregion

  #region Circles

  /// <summary>Packs the children of a node inside each other from the leaves up; returns the node's radius.</summary>
  private static double Pack(ChartTree.Node node, Dictionary<ChartTree.Node, CirclePacking.Circle> packed) {
    if (node.Children.Count == 0)
      return Math.Sqrt(node.Value);

    var children = node.Children.ToArray();
    Array.Sort(children, static (a, b) => b.Value.CompareTo(a.Value));
    var circles = new CirclePacking.Circle[children.Length];
    for (var i = 0; i < children.Length; ++i)
      packed[children[i]] = circles[i] = new() { Radius = Pack(children[i], packed) * 1.03 };
    return CirclePacking.Pack(circles) * (node.Parent is null ? 1 : 1.04);
  }

  private static void Circles(ChartRenderContext context, ChartShapes shapes, ChartTree.Node node, Dictionary<ChartTree.Node, CirclePacking.Circle> packed, double x, double y, double scale) {
    var chart = context.Chart!;
    foreach (var child in node.Children) {
      var circle = packed[child];
      double cx = x + circle.X * scale, cy = y + circle.Y * scale;
      var radius = Math.Max(1, (int)Math.Round(circle.Radius / 1.03 * scale));
      var center = new Point((int)Math.Round(cx), (int)Math.Round(cy));
      var leaf = child.Children.Count == 0;
      var fill = leaf ? child.Color : Mix(chart.BackColor, child.Color, 0.3);
      shapes.Circle(child.Series, child.Point, center, radius, fill, leaf ? default : child.Color);
      if (!leaf) {
        Circles(context, shapes, child, packed, cx, cy, scale);
        continue;
      }

      // The widest text a circle holds at its middle line.
      var font = context.Series[child.Series].Geometry.LabelFont;
      var text = TextOf(context, child);
      var size = context.MeasureText(text, font);
      if (size.Width * size.Width + size.Height * size.Height < 4L * radius * radius)
        shapes.Text(text, font, InkOn(context, fill), new(center.X - size.Width / 2, center.Y - size.Height / 2, size.Width, size.Height));
    }
  }

  #endregion

  #region Straight-edged cells

  private static void Cells(ChartRenderContext context, ChartShapes shapes, ChartTree.Node node, PointF[] cell) {
    var chart = context.Chart!;
    if (node.Children.Count == 0) {
      foreach (var corner in cell)
        shapes.Vertex(Point.Round(corner));
      shapes.EndPolygon(node.Series, node.Point, node.Color, chart.BackColor);
      var font = context.Series[node.Series].Geometry.LabelFont;
      var text = TextOf(context, node);
      var size = context.MeasureText(text, font);
      var middle = Centroid(cell);
      var box = new RectangleF(middle.X - size.Width / 2f, middle.Y - size.Height / 2f, size.Width, size.Height);
      if (Holds(cell, new(box.Left, box.Top)) && Holds(cell, new(box.Right, box.Top)) && Holds(cell, new(box.Left, box.Bottom)) && Holds(cell, new(box.Right, box.Bottom)))
        shapes.Text(text, font, InkOn(context, node.Color), Rectangle.Round(box));
      return;
    }

    var children = node.Children.ToArray();
    Array.Sort(children, static (a, b) => b.Value.CompareTo(a.Value));
    Divide(context, shapes, children, cell);

    // The cells of a group stay together behind a wider outline.
    if (node.Depth != 1 && node.Parent is null)
      return;

    foreach (var corner in cell)
      shapes.Vertex(Point.Round(corner));
    shapes.Vertex(Point.Round(cell[0]));
    shapes.EndLine(-1, -1, chart.BackColor, context.Scale(node.Depth == 1 ? 4 : 2));
  }

  /// <summary>Cuts a cell across its longest extent so both sides get the area of their nodes, until each node has its own.</summary>
  private static void Divide(ChartRenderContext context, ChartShapes shapes, ReadOnlySpan<ChartTree.Node> nodes, PointF[] cell) {
    if (cell.Length < 3)
      return;

    if (nodes.Length == 1) {
      Cells(context, shapes, nodes[0], cell);
      return;
    }

    var (at, share) = Split(nodes);
    float dx = 0, dy = 0;
    var longest = -1f;
    for (var i = 0; i < cell.Length; ++i)
      for (var j = i + 1; j < cell.Length; ++j) {
        float x = cell[j].X - cell[i].X, y = cell[j].Y - cell[i].Y, length = x * x + y * y;
        if (length > longest)
          (longest, dx, dy) = (length, x, y);
      }

    var whole = Area(cell);
    double low = double.PositiveInfinity, high = double.NegativeInfinity;
    foreach (var corner in cell) {
      var along = corner.X * (double)dx + corner.Y * (double)dy;
      low = Math.Min(low, along);
      high = Math.Max(high, along);
    }

    for (var i = 0; i < 40; ++i) {
      var middle = (low + high) / 2;
      if (Area(Cut(cell, dx, dy, middle, true)) < whole * share)
        low = middle;
      else
        high = middle;
    }

    Divide(context, shapes, nodes[..at], Cut(cell, dx, dy, low, true));
    Divide(context, shapes, nodes[at..], Cut(cell, dx, dy, low, false));
  }

  /// <summary>The part of a convex cell on one side of a line across the direction (dx, dy).</summary>
  private static PointF[] Cut(PointF[] cell, double dx, double dy, double at, bool below) {
    var part = new List<PointF>(cell.Length + 2);
    for (var i = 0; i < cell.Length; ++i) {
      PointF a = cell[i], b = cell[(i + 1) % cell.Length];
      double da = a.X * dx + a.Y * dy - at, db = b.X * dx + b.Y * dy - at;
      if (da <= 0 == below)
        part.Add(a);
      if (da <= 0 == db <= 0)
        continue;

      var t = (float)(da / (da - db));
      part.Add(new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
    }

    return [.. part];
  }

  private static double Area(PointF[] cell) {
    var sum = 0d;
    for (int i = 0, j = cell.Length - 1; i < cell.Length; j = i++)
      sum += (double)cell[j].X * cell[i].Y - (double)cell[i].X * cell[j].Y;
    return Math.Abs(sum) / 2;
  }

  private static PointF Centroid(PointF[] cell) {
    double x = 0, y = 0, sum = 0;
    for (int i = 0, j = cell.Length - 1; i < cell.Length; j = i++) {
      var cross = (double)cell[j].X * cell[i].Y - (double)cell[i].X * cell[j].Y;
      x += (cell[j].X + cell[i].X) * cross;
      y += (cell[j].Y + cell[i].Y) * cross;
      sum += cross * 3;
    }

    return sum == 0 ? cell[0] : new((float)(x / sum), (float)(y / sum));
  }

  private static bool Holds(PointF[] cell, PointF at) {
    var side = 0;
    for (var i = 0; i < cell.Length; ++i) {
      PointF a = cell[i], b = cell[(i + 1) % cell.Length];
      var cross = Math.Sign((b.X - a.X) * (at.Y - a.Y) - (b.Y - a.Y) * (at.X - a.X));
      if (cross == 0)
        continue;
      if (side != 0 && cross != side)
        return false;
      side = cross;
    }

    return true;
  }

  #endregion
}
