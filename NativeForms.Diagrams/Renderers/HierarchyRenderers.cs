using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws who leads whom: boxes of one size level by level, joined at right angles.</summary>
public sealed class OrgChartRenderer : DiagramRenderer {
  internal static readonly OrgChartRenderer Default = new();

  private const float _WidestText = 130;

  /// <summary>The direction the chart grows in.</summary>
  public TreeOrientation Orientation { get; init; }

  /// <summary>The least width of a box; all are as wide as the widest needs.</summary>
  public float NodeWidth { get; set; } = 100;

  /// <summary>The least height of a box; all are as high as the highest needs.</summary>
  public float NodeHeight { get; set; } = 40;

  /// <summary>The gap between two levels.</summary>
  public float LevelGap { get; set; } = 44;

  /// <summary>The gap between two boxes side by side.</summary>
  public float SiblingGap { get; set; } = 18;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.OrgChart;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tree = new HierarchyTree(context.Diagram);
    var texts = new List<string>[tree.Items.Count];
    SizeF size = new(this.NodeWidth, this.NodeHeight);
    for (var i = 0; i < texts.Length; ++i) {
      var font = FontOf(tree.Items[i]);
      texts[i] = context.Wrap(tree.Items[i].Data.Text, font, _WidestText);
      var text = context.Measure(texts[i], font);
      size = new(Math.Max(size.Width, text.Width + 20), Math.Max(size.Height, text.Height + 16));
    }

    foreach (var item in tree.Items)
      item.Size = size;
    tree.Arrange(this.Orientation, this.LevelGap, this.SiblingGap);

    foreach (var item in tree.Items)
      if (item.Parent is { } parent)
        HierarchyTree.Join(context, parent, item, this.Orientation);

    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      context.Inks(item.Data.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      context.Scene.Element = item.Data;
      context.Scene.Rounded(item.Box, 4, fill, stroke, item.Parent is null ? 2.5f : 1.5f);
      context.Write(texts[i], FontOf(item), ink, item.Box);
    }

    context.Scene.Element = null;

    Font FontOf(HierarchyTree.Item item) => item.Parent is null ? context.BoldFont : context.Font;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>
/// Draws a subject in the middle with its thoughts to the right and left, about as much on either side, or on rings
/// (<see cref="RingRadius"/>). All that belongs to one of the first thoughts has its colour.
/// </summary>
public sealed class MindMapRenderer : DiagramRenderer {
  internal static readonly MindMapRenderer Default = new();

  private const float _WidestText = 150, _Across = 44, _Between = 10, _Apart = 40;

  /// <summary>
  /// How far the first thoughts stand from the middle of the subject, all around it; 0 sets them to the right and left.
  /// Thoughts below them stand on rings around the one they belong to, each in its share of the angle. The radius holds
  /// however long the texts are.
  /// </summary>
  public float RingRadius { get; set; }

  /// <summary>How much further each level stands from the thought it belongs to than the level before.</summary>
  public float RingGap { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.MindMap;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tree = new HierarchyTree(context.Diagram);
    var texts = new List<string>[tree.Items.Count];
    var index = new Dictionary<HierarchyTree.Item, int>(texts.Length);
    var colors = new Color[texts.Length];
    var branches = 0;
    var isRing = this.RingRadius > 0;
    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      index.Add(item, i);
      texts[i] = context.Wrap(item.Data.Text, FontOf(item), _WidestText);
      var text = context.Measure(texts[i], FontOf(item));
      item.Size = item.Depth switch {
        0 => new(text.Width + 36, text.Height + 24),
        _ when item.Depth == 1 || isRing => new(text.Width + 20, text.Height + 10),
        _ => new(text.Width + 8, text.Height + 5),
      };
      colors[i] = item.Data.Color ?? (item.Depth <= 1 ? context.Palette(item.Depth == 0 ? 0 : branches++) : colors[index[item.Parent!]]);
    }

    if (isRing)
      this.PlaceOnRings(tree, index);
    else
      for (var i = texts.Length - 1; i >= 0; --i) {
        var item = tree.Items[i];
        item.Span = Math.Max(SpanOf(item.Children, 0, item.Children.Count), item.Size.Height + _Between);
      }

    var top = 0f;
    foreach (var root in isRing ? [] : tree.Roots) {
      // The first thoughts go to the right until that is half of all, the others to the left.
      var half = SpanOf(root.Children, 0, root.Children.Count) / 2;
      var right = 0;
      for (var used = 0f; right < root.Children.Count && (right == 0 || used + root.Children[right].Span / 2 <= half); ++right)
        used += root.Children[right].Span;

      float rightSpan = SpanOf(root.Children, 0, right), leftSpan = SpanOf(root.Children, right, root.Children.Count);
      var height = Math.Max(root.Size.Height, Math.Max(rightSpan, leftSpan));
      var middle = top + height / 2;
      root.Box = new(-root.Size.Width / 2, middle - root.Size.Height / 2, root.Size.Width, root.Size.Height);
      Place(root, 0, right, middle - rightSpan / 2, 1);
      Place(root, right, root.Children.Count, middle - leftSpan / 2, -1);
      top += height + _Apart;
    }

    var scene = context.Scene;
    foreach (var item in tree.Items) {
      if (item.Parent is not { } parent)
        continue;

      if (isRing) {
        // As far as the boxes cover it the line does not show.
        PointF inner = DiagramShapes.Center(parent.Box), outer = DiagramShapes.Center(item.Box);
        var middle = (inner.X + outer.X) / 2;
        var off = Math.Min(30, Math.Abs(outer.X - inner.X) * 0.3f);
        scene.Bezier(inner, new(middle, inner.Y + off), new(middle, outer.Y - off), outer, context.Visible(colors[index[item]]), item.Depth == 1 ? 2.5f : 1.5f);
        continue;
      }

      var isRight = item.Box.X > parent.Box.X;
      var from = parent.Depth == 0 ? DiagramShapes.Center(parent.Box) : new PointF(isRight ? parent.Box.Right : parent.Box.X, Line(parent));
      var to = new PointF(isRight ? item.Box.X : item.Box.Right, Line(item));
      var edge = isRight ? parent.Box.Right : parent.Box.X;
      var bend = (edge + to.X) / 2;
      scene.Bezier(from, new(bend, from.Y), new(bend, to.Y), to, context.Visible(colors[index[item]]), item.Depth == 1 ? 2.5f : 1.5f);
    }

    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      context.Inks(item.Data.Color, colors[i], out var fill, out var stroke, out var ink);
      scene.Element = item.Data;
      switch (item.Depth) {
        case 0:
          scene.Rectangle(item.Box, context.Background);
          scene.Rounded(item.Box, item.Box.Height / 2, fill, stroke, 2.5f);
          break;
        case var depth when depth == 1 || isRing:
          if (isRing)
            scene.Rectangle(item.Box, context.Background);
          scene.Rounded(item.Box, 6, fill, stroke, 1.5f);
          break;
        default:
          if (item.Data.Color is null)
            scene.HitArea(item.Box);
          else
            scene.Rectangle(item.Box, fill);
          scene.Line(new(item.Box.X, item.Box.Bottom), new(item.Box.Right, item.Box.Bottom), stroke, 1.5f);
          break;
      }

      context.Write(texts[i], FontOf(item), ink, item.Box);
    }

    scene.Element = null;

    Font FontOf(HierarchyTree.Item item) => item.Depth == 0 ? context.BoldFont : context.Font;

    // Deeper thoughts stand on their line, the others have it at their middle.
    static float Line(HierarchyTree.Item item) => item.Depth > 1 ? item.Box.Bottom : item.Box.Y + item.Box.Height / 2;

    static float SpanOf(List<HierarchyTree.Item> items, int from, int to) {
      var span = 0f;
      for (var i = from; i < to; ++i)
        span += items[i].Span;
      return span;
    }

    static void Place(HierarchyTree.Item parent, int from, int to, float y, int side) {
      var waiting = new Stack<(HierarchyTree.Item Item, float Top)>();
      Push(parent, from, to, y);
      while (waiting.TryPop(out var next)) {
        var (item, top) = next;
        var above = item.Parent!.Box;
        item.Box = new(side > 0 ? above.Right + _Across : above.X - _Across - item.Size.Width, top + (item.Span - item.Size.Height) / 2, item.Size.Width, item.Size.Height);
        Push(item, 0, item.Children.Count, top + (item.Span - SpanOf(item.Children, 0, item.Children.Count)) / 2);
      }

      void Push(HierarchyTree.Item of, int first, int end, float at) {
        for (var i = first; i < end; ++i) {
          waiting.Push((of.Children[i], at));
          at += of.Children[i].Span;
        }
      }
    }
  }

  /// <summary>Sets every thought on a ring around the one it belongs to, and subjects below each other.</summary>
  private void PlaceOnRings(HierarchyTree tree, Dictionary<HierarchyTree.Item, int> index) {
    // Where the angle an item shares out among its own goes on, and how much each of them gets.
    var shares = new (double Next, double Each)[tree.Items.Count];
    float bottom = -_Apart;
    for (int i = 0, first = 0; i < shares.Length; ++i) {
      var item = tree.Items[i];
      var middle = PointF.Empty;
      double from = 0, sweep = 2 * Math.PI;
      if (item.Parent is { } parent) {
        ref var share = ref shares[index[parent]];
        (from, sweep) = (share.Next, share.Each);
        share.Next += sweep;
        var radius = this.RingRadius + (item.Depth > 1 ? this.RingGap * (item.Depth - 1) : 0);
        var (sin, cos) = Math.SinCos(from + sweep / 2);
        middle = DiagramShapes.Center(parent.Box);
        middle = new(middle.X + (float)(cos * radius), middle.Y + (float)(sin * radius));
      }

      shares[i] = (from, sweep / Math.Max(1, item.Children.Count));
      item.Box = new(middle.X - item.Size.Width / 2, middle.Y - item.Size.Height / 2, item.Size.Width, item.Size.Height);
      if (i + 1 < shares.Length && tree.Items[i + 1].Parent is not null)
        continue;

      // The last of a subject: all it has goes below the one before.
      var top = float.MaxValue;
      for (var j = first; j <= i; ++j)
        top = Math.Min(top, tree.Items[j].Box.Y);
      var down = bottom + _Apart - top;
      for (; first <= i; ++first) {
        var box = tree.Items[first].Box;
        tree.Items[first].Box = box with { Y = box.Y + down };
        bottom = Math.Max(bottom, box.Bottom + down);
      }
    }
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>Draws the parts of a project with their numbers: the first level side by side, all below in a column under each.</summary>
public sealed class WBSRenderer : DiagramRenderer {
  internal static readonly WBSRenderer Default = new();

  private const float _WidestText = 130, _Indent = 20, _Gap = 10;

  /// <summary>The least width of a box; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; } = 90;

  /// <summary>The least height of a box; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <summary>The gap between a project and its parts.</summary>
  public float LevelGap { get; set; } = 40;

  /// <summary>The gap between two parts side by side.</summary>
  public float PartGap { get; set; } = 24;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.WBS;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tree = new HierarchyTree(context.Diagram);
    var texts = new List<string>[tree.Items.Count];
    var numbers = new string[texts.Length];
    var index = new Dictionary<HierarchyTree.Item, int>(texts.Length);
    var line = context.Measure("0", context.SmallFont).Height;
    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      index.Add(item, i);
      var number = (item.Parent is { } parent ? parent.Children.IndexOf(item) : tree.Roots.IndexOf(item)) + 1;
      numbers[i] = item.Parent is null ? number.ToString(CultureInfo.CurrentCulture) : $"{numbers[index[item.Parent]]}.{number.ToString(CultureInfo.CurrentCulture)}";
      var font = item.Depth == 0 ? context.BoldFont : context.Font;
      texts[i] = context.Wrap(item.Data.Text, font, _WidestText);
      var size = context.Measure(texts[i], font);
      item.Size = DiagramShapes.AtLeast(DiagramNodeShape.Rectangle, new(Math.Max(size.Width, context.Measure(numbers[i], context.SmallFont).Width) + 18, size.Height + line + 10), this.NodeWidth, this.NodeHeight);
    }

    var x = 0f;
    foreach (var root in tree.Roots) {
      var start = x;
      var top = root.Size.Height + this.LevelGap;
      foreach (var part in root.Children) {
        // All below a part in the order of their numbers, each level a step to the right.
        var y = top;
        var right = x;
        var waiting = new Stack<HierarchyTree.Item>();
        waiting.Push(part);
        while (waiting.TryPop(out var item)) {
          item.Box = new(x + (item.Depth - 1) * _Indent, y, item.Size.Width, item.Size.Height);
          y = item.Box.Bottom + _Gap;
          right = Math.Max(right, item.Box.Right);
          for (var i = item.Children.Count - 1; i >= 0; --i)
            waiting.Push(item.Children[i]);
        }

        x = right + this.PartGap;
      }

      x = Math.Max(x, start + root.Size.Width + this.PartGap);
      // The project stands over the middle of its parts, never left of the first.
      var middle = root.Children.Count == 0
        ? start + root.Size.Width / 2
        : (DiagramShapes.Center(root.Children[0].Box).X + DiagramShapes.Center(root.Children[^1].Box).X) / 2;
      root.Box = new(Math.Max(start, middle - root.Size.Width / 2), 0, root.Size.Width, root.Size.Height);
      x += this.PartGap;
    }

    var scene = context.Scene;
    foreach (var item in tree.Items) {
      if (item.Parent is not { } parent)
        continue;

      if (item.Depth == 1)
        HierarchyTree.Join(context, parent, item, TreeOrientation.TopDown);
      else {
        var down = parent.Box.X + _Indent / 2;
        var across = item.Box.Y + item.Box.Height / 2;
        scene.Line([new(down, parent.Box.Bottom), new(down, across), new(item.Box.X, across)], context.LineColor, 1.5f);
      }
    }

    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      context.Inks(item.Data.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      if (item.Data.Color is null && item.Depth > 0)
        fill = context.Tint(context.Palette(0), item.Depth == 1 ? 0.12 : 0.04);
      scene.Element = item.Data;
      scene.Rectangle(item.Box, fill, stroke, item.Depth == 0 ? 2.5f : 1.5f);
      scene.Text(numbers[i], context.SmallFont, item.Data.Color is null ? context.Muted : ink, new(item.Box.X, item.Box.Y + 4, item.Box.Width, line));
      context.Write(texts[i], item.Depth == 0 ? context.BoldFont : context.Font, ink, RectangleF.FromLTRB(item.Box.X, item.Box.Y + 3 + line, item.Box.Right, item.Box.Bottom - 3));
    }

    scene.Element = null;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>Draws decisions as diamonds and what comes of them as boxes, with the probability of each way on it.</summary>
public sealed class DecisionTreeRenderer : DiagramRenderer {
  internal static readonly DecisionTreeRenderer Default = new();

  private const float _WidestText = 110, _LevelGap = 52;

  /// <summary>The direction the tree grows in.</summary>
  public TreeOrientation Orientation { get; init; }

  /// <summary>The least width and height of a decision.</summary>
  public float DecisionSize { get; set; }

  /// <summary>The least width of a outcome; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; }

  /// <summary>The least height of a outcome; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.DecisionTree;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tree = new HierarchyTree(context.Diagram);
    var texts = new List<string>[tree.Items.Count];
    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      texts[i] = context.Wrap(item.Data.Text, context.Font, _WidestText);
      var shape = ShapeOf(item);
      var size = DiagramShapes.Around(shape, context.Measure(texts[i], context.Font));
      item.Size = shape == DiagramNodeShape.Decision ? DiagramShapes.AtLeast(shape, size, this.DecisionSize, this.DecisionSize) : DiagramShapes.AtLeast(shape, size, this.NodeWidth, this.NodeHeight);
    }

    tree.Arrange(this.Orientation, _LevelGap, 18);
    var routes = new PointF[texts.Length][];
    for (var i = 0; i < texts.Length; ++i)
      if (tree.Items[i].Parent is { } parent)
        routes[i] = HierarchyTree.Join(context, parent, tree.Items[i], this.Orientation);

    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      var shape = ShapeOf(item);
      context.Inks(item.Data.Color, shape == DiagramNodeShape.Decision ? context.Palette(0) : context.LineColor, out var fill, out var stroke, out var ink);
      context.Scene.Element = item.Data;
      DiagramShapes.Draw(context.Scene, shape, item.Box, fill, stroke);
      context.Write(texts[i], context.Font, ink, DiagramShapes.TextBox(shape, item.Box));
      context.Occupy(item.Box);
    }

    context.Scene.Element = null;
    for (var i = 0; i < texts.Length; ++i)
      if (routes[i] is { } route && tree.Items[i].Data.Value > 0) {
        // On the part of the way that leads to this node alone.
        var end = route[^1];
        var start = route[^2];
        context.LabelEdge(null, tree.Items[i].Data.Value.ToString("P0", CultureInfo.CurrentCulture), [start, end]);
      }

    static DiagramNodeShape ShapeOf(HierarchyTree.Item item) => item.Children.Count > 0 ? DiagramNodeShape.Decision : DiagramNodeShape.RoundedRectangle;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>
/// Draws what leads to an effect: the effect at the head of a spine, a bone for each kind of cause, the causes along it,
/// and what is behind a cause below it.
/// </summary>
public sealed class FishboneRenderer : DiagramRenderer {
  internal static readonly FishboneRenderer Default = new();

  private const float _WidestText = 150, _Indent = 12, _Gap = 26;

  /// <summary>The angle between the spine and the bones, in degrees from 30 to 90.</summary>
  public float BoneAngle { get; set; } = 60;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Fishbone;

  private readonly record struct Row(DiagramHierarchyNode Node, string Text, Font Font, SizeF Size, int Depth);

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tree = new HierarchyTree(context.Diagram);
    var angle = Math.Clamp(this.BoneAngle, 30, 90) * Math.PI / 180;
    var lean = (float)(Math.Cos(angle) / Math.Sin(angle));
    var top = 0f;
    foreach (var root in tree.Roots)
      top = Draw(context, root, lean, top) + 40;
  }

  /// <summary>Draws one fish below a height and says where it ends.</summary>
  private static float Draw(DiagramLayoutContext context, HierarchyTree.Item root, float lean, float top) {
    var scene = context.Scene;
    var step = context.Measure("X").Height + 8;
    var bones = root.Children;
    var rows = new List<Row>[bones.Count];
    var heads = new (List<string> Lines, SizeF Size)[bones.Count];
    float above = 24, below = 24;
    for (var i = 0; i < rows.Length; ++i) {
      rows[i] = [];
      var waiting = new Stack<HierarchyTree.Item>();
      for (var child = bones[i].Children.Count - 1; child >= 0; --child)
        waiting.Push(bones[i].Children[child]);
      while (waiting.TryPop(out var item)) {
        var depth = item.Depth - 2;
        var font = depth == 0 ? context.Font : context.SmallFont;
        rows[i].Add(new(item.Data, item.Data.Text, font, context.Measure(item.Data.Text, font), depth));
        for (var child = item.Children.Count - 1; child >= 0; --child)
          waiting.Push(item.Children[child]);
      }

      heads[i].Lines = context.Wrap(bones[i].Data.Text, context.BoldFont, _WidestText);
      heads[i].Size = context.Measure(heads[i].Lines, context.BoldFont) + new SizeF(16, 8);
      ref var side = ref i % 2 == 0 ? ref above : ref below;
      side = Math.Max(side, BoneOf(i) + heads[i].Size.Height);
    }

    var spine = top + above;
    var x = 0f;
    var feet = new float[rows.Length];
    for (var i = 0; i < rows.Length; ++i) {
      // Two bones share a foot, one above and one below; it stands clear of all that the bones before it reach.
      if (i % 2 == 0) {
        var reach = Reach(i);
        if (i + 1 < rows.Length)
          reach = Math.Max(reach, Reach(i + 1));
        x += reach + _Gap;
      }

      feet[i] = x;
    }

    var effect = context.Wrap(root.Data.Text, context.BoldFont, _WidestText);
    var size = context.Measure(effect, context.BoldFont) + new SizeF(28, 24);
    var head = new RectangleF(x + 36, spine - size.Height / 2, size.Width, size.Height);
    scene.Line([new(0, spine), new(head.X, spine)], context.LineColor, 3.5f, end: DiagramArrow.Filled);
    for (var i = 0; i < rows.Length; ++i) {
      var up = i % 2 == 0 ? -1 : 1;
      var bone = BoneOf(i);
      context.Inks(bones[i].Data.Color, context.Palette(i), out var fill, out var stroke, out var ink);
      PointF foot = new(feet[i], spine), end = new(feet[i] - bone * lean, spine + up * bone);
      scene.Element = bones[i].Data;
      scene.Line([end, foot], stroke, 2, end: DiagramArrow.Filled);
      var box = new RectangleF(end.X - heads[i].Size.Width / 2, up < 0 ? end.Y - heads[i].Size.Height : end.Y, heads[i].Size.Width, heads[i].Size.Height);
      scene.Rounded(box, 5, fill, stroke, 1.5f);
      context.Write(heads[i].Lines, context.BoldFont, ink, box);

      // Rows run from the top down on both sides.
      for (var row = 0; row < rows[i].Count; ++row) {
        var (node, text, font, extent, depth) = rows[i][row];
        var away = up < 0 ? (rows[i].Count - row) * step : (row + 1) * step + 4;
        var at = new PointF(feet[i] - away * lean - depth * _Indent, spine + up * away);
        scene.Element = node;
        var place = new RectangleF(at.X - extent.Width - 10, at.Y - extent.Height - 1, extent.Width, extent.Height);
        scene.HitArea(place);
        scene.Text(text, font, depth == 0 ? context.Ink : context.Muted, place);
        scene.Line(new(place.X, at.Y), new(feet[i] - away * lean, at.Y), depth == 0 ? context.LineColor : context.FaintColor);
      }
    }

    context.Inks(root.Data.Color, context.Palette(0), out var body, out var outline, out var name);
    scene.Element = root.Data;
    scene.Rounded(head, 8, body, outline, 2.5f);
    context.Write(effect, context.BoldFont, name, head);
    scene.Element = null;
    return Math.Max(spine + below, head.Bottom);

    float BoneOf(int bone) => (rows[bone].Count + 1) * step + 10;

    // How far left of its foot a bone and what hangs on it go.
    float Reach(int bone) {
      var reach = BoneOf(bone) * lean + heads[bone].Size.Width / 2;
      for (var row = 0; row < rows[bone].Count; ++row) {
        var away = (bone % 2 == 0 ? rows[bone].Count - row : row + 1) * step + 4;
        reach = Math.Max(reach, away * lean + rows[bone][row].Depth * _Indent + rows[bone][row].Size.Width + 10);
      }

      return reach;
    }
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>
/// Draws a hierarchy as circles in circles. A leaf is as large as its value, and each top group has a colour, which the
/// legend names. The packing is that of the charts' circular treemap.
/// </summary>
public sealed class CirclePackingRenderer : DiagramRenderer {
  internal static readonly CirclePackingRenderer Default = new();

  private const double _Padding = 1.05;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.CirclePacking;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tree = new HierarchyTree(context.Diagram);
    if (tree.Items.Count == 0)
      return;

    var items = tree.Items;
    var index = new Dictionary<HierarchyTree.Item, int>(items.Count);
    var circles = new CirclePacking.Circle[items.Count];
    var valued = false;
    for (var i = 0; i < circles.Length; ++i) {
      index.Add(items[i], i);
      circles[i] = new();
      valued |= items[i].Children.Count == 0 && items[i].Data.Value > 0;
    }

    for (var i = circles.Length - 1; i >= 0; --i)
      circles[i].Radius = items[i].Children.Count == 0
        ? valued ? Math.Sqrt(Math.Max(0, items[i].Data.Value)) : 1
        : Pack(items[i].Children) * _Padding;

    var whole = Pack(tree.Roots);
    if (!(whole > 0) || !double.IsFinite(whole))
      return;

    var scale = Math.Max(60, Math.Min(context.Viewport.Width, context.Viewport.Height) / 2) / whole;
    var tops = Tops(tree);
    var groups = new int[circles.Length];
    var next = 0;
    var scene = context.Scene;
    for (var i = 0; i < circles.Length; ++i) {
      var item = items[i];
      var circle = circles[i];
      if (item.Parent is { } parent) {
        circle.X += circles[index[parent]].X;
        circle.Y += circles[index[parent]].Y;
      }

      // A top group has its place among them, what is in it the same, and what is around them none.
      var group = groups[i] = item.Depth == tops[0].Depth ? next++ : item.Parent is { } above ? groups[index[above]] : -1;
      var radius = (float)(circle.Radius * scale);
      if (radius < 0.5f)
        continue;

      var isLeaf = item.Children.Count == 0;
      context.Inks(item.Data.Color, group < 0 ? context.LineColor : context.Palette(group), out var fill, out var stroke, out var ink);
      if (item.Data.Color is null)
        fill = context.Tint(group < 0 ? context.LineColor : context.Palette(group), isLeaf ? 0.4 : 0.12);
      var center = new PointF((float)(circle.X * scale), (float)(circle.Y * scale));
      scene.Element = item.Data;
      scene.Circle(center, radius, fill, stroke, isLeaf ? 1.5f : 1);
      if (!isLeaf)
        continue;

      // A name stands where it fits; the tip has the others.
      var width = radius * 1.8f;
      var lines = context.Wrap(item.Data.Text, context.Font, width);
      var size = context.Measure(lines, context.Font);
      if (Math.Sqrt(size.Width * size.Width + size.Height * size.Height) / 2 <= radius && !IsBroken(context, item.Data.Text, width))
        context.Write(lines, context.Font, ink, new(center.X - size.Width / 2, center.Y - size.Height / 2, size.Width, size.Height));
    }

    scene.Element = null;

    double Pack(List<HierarchyTree.Item> children) {
      var packed = new CirclePacking.Circle[children.Count];
      for (var i = 0; i < packed.Length; ++i)
        packed[i] = circles[index[children[i]]];
      // The largest first, so the small ones fill what is left around them.
      Array.Sort(packed, static (a, b) => b.Radius.CompareTo(a.Radius));
      return CirclePacking.Pack(packed);
    }
  }

  /// <summary>Whether a word of a text is wider than a width, so it would be broken.</summary>
  private static bool IsBroken(DiagramLayoutContext context, string text, float width) {
    foreach (var word in text.Split(' '))
      if (context.Measure(word, context.Font).Width > width)
        return true;
    return false;
  }

  /// <summary>The nodes that have a colour each: the roots, or what is below a single one.</summary>
  private static List<HierarchyTree.Item> Tops(HierarchyTree tree) => tree.Roots is [{ Children.Count: > 0 } only] ? only.Children : tree.Roots;

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(items);
    var tops = Tops(new(context.Diagram));
    for (var i = 0; i < tops.Count; ++i)
      if (tops[i].Children.Count > 0)
        items.Add(new(tops[i].Data.Text, tops[i].Data.Color ?? context.Palette(i)));
  }
}
