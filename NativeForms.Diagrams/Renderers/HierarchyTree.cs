using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// The hierarchy behind <see cref="DiagramControl.HierarchyNodes"/>: parents before their children, whichever way they
/// were named. Of several nodes with one id children go to the first; a node whose parent is missing is a root, and
/// one of a circle becomes one.
/// </summary>
internal sealed class HierarchyTree {
  internal sealed class Item(DiagramHierarchyNode data) {
    public readonly DiagramHierarchyNode Data = data;
    public readonly List<Item> Children = [];
    public Item? Parent;
    public int Depth;
    public SizeF Size;
    public RectangleF Box;

    /// <summary>The room the item and all below it take across the direction the tree grows in.</summary>
    public float Span;
    public bool Reached;
  }

  /// <summary>All items, each after its parent.</summary>
  public readonly List<Item> Items = [];

  /// <summary>The items without a parent.</summary>
  public readonly List<Item> Roots = [];

  /// <summary>How many levels there are.</summary>
  public int Levels;

  public HierarchyTree(DiagramControl diagram) {
    var all = new List<Item>();
    var byId = new Dictionary<string, Item>(StringComparer.Ordinal);
    var seen = new HashSet<DiagramHierarchyNode>();
    var waiting = new Queue<(DiagramHierarchyNode Node, Item? Parent)>();
    foreach (var node in diagram.HierarchyNodes)
      waiting.Enqueue((node, null));

    while (waiting.TryDequeue(out var next)) {
      if (!seen.Add(next.Node))
        continue;

      var item = new Item(next.Node) { Parent = next.Parent };
      all.Add(item);
      byId.TryAdd(next.Node.Id, item);
      foreach (var child in next.Node.Children)
        waiting.Enqueue((child, item));
    }

    foreach (var item in all)
      if (item.Parent is null && item.Data.ParentId is { Length: > 0 } id && byId.TryGetValue(id, out var parent) && !ReferenceEquals(parent, item))
        item.Parent = parent;

    foreach (var item in all)
      item.Parent?.Children.Add(item);

    foreach (var item in all)
      if (item.Parent is null)
        this.Walk(item);

    // What was not reached hangs in a circle, which is cut above the first of its nodes.
    foreach (var item in all)
      if (!item.Reached) {
        item.Parent?.Children.Remove(item);
        item.Parent = null;
        this.Walk(item);
      }
  }

  private void Walk(Item root) {
    this.Roots.Add(root);
    var waiting = new Stack<Item>();
    waiting.Push(root);
    root.Reached = true;
    while (waiting.TryPop(out var item)) {
      item.Depth = item.Parent is { } parent ? parent.Depth + 1 : 0;
      this.Levels = Math.Max(this.Levels, item.Depth + 1);
      this.Items.Add(item);
      for (var i = item.Children.Count - 1; i >= 0; --i) {
        item.Children[i].Reached = true;
        waiting.Push(item.Children[i]);
      }
    }
  }

  /// <summary>
  /// Gives every item its box: levels as deep as their largest item, siblings side by side, parents over the middle of
  /// their children.
  /// </summary>
  /// <param name="orientation">The direction the tree grows in.</param>
  /// <param name="levelGap">The room between two levels.</param>
  /// <param name="siblingGap">The room between two neighbours.</param>
  /// <param name="alignLeaves">Whether items without children all stand in the last level.</param>
  public void Arrange(TreeOrientation orientation, float levelGap, float siblingGap, bool alignLeaves = false) {
    if (this.Items.Count == 0)
      return;

    var sideways = orientation is TreeOrientation.LeftRight or TreeOrientation.RightLeft;
    var levels = new float[this.Levels];
    foreach (var item in this.Items) {
      var level = alignLeaves && item.Children.Count == 0 ? this.Levels - 1 : item.Depth;
      levels[level] = Math.Max(levels[level], sideways ? item.Size.Width : item.Size.Height);
    }

    for (var i = this.Items.Count - 1; i >= 0; --i) {
      var item = this.Items[i];
      item.Span = Math.Max(ChildrenSpan(item), (sideways ? item.Size.Height : item.Size.Width) + siblingGap);
    }

    var starts = new float[this.Levels + 1];
    for (var i = 0; i < levels.Length; ++i)
      starts[i + 1] = starts[i] + levels[i] + levelGap;
    var depth = starts[^1] - levelGap;

    var at = 0f;
    var places = new Dictionary<Item, float>(this.Items.Count);
    foreach (var root in this.Roots) {
      places.Add(root, at);
      at += root.Span;
    }

    foreach (var item in this.Items) {
      var child = places[item] + (item.Span - ChildrenSpan(item)) / 2;
      foreach (var below in item.Children) {
        places.Add(below, child);
        child += below.Span;
      }
    }

    // Children first: a parent stands over the middle of where they ended up.
    var centers = new Dictionary<Item, float>(this.Items.Count);
    for (var i = this.Items.Count - 1; i >= 0; --i) {
      var item = this.Items[i];
      var half = ((sideways ? item.Size.Height : item.Size.Width) + siblingGap) / 2;
      var center = item.Children.Count == 0
        ? places[item] + item.Span / 2
        : (centers[item.Children[0]] + centers[item.Children[^1]]) / 2;
      center = Math.Clamp(center, places[item] + half, Math.Max(places[item] + half, places[item] + item.Span - half));
      centers.Add(item, center);

      var level = alignLeaves && item.Children.Count == 0 ? this.Levels - 1 : item.Depth;
      var along = starts[level];
      item.Box = orientation switch {
        TreeOrientation.LeftRight => new(along, center - item.Size.Height / 2, item.Size.Width, item.Size.Height),
        TreeOrientation.RightLeft => new(depth - along - item.Size.Width, center - item.Size.Height / 2, item.Size.Width, item.Size.Height),
        TreeOrientation.BottomUp => new(center - item.Size.Width / 2, depth - along - item.Size.Height, item.Size.Width, item.Size.Height),
        _ => new(center - item.Size.Width / 2, along, item.Size.Width, item.Size.Height),
      };
    }
  }

  private static float ChildrenSpan(Item item) {
    var span = 0f;
    foreach (var child in item.Children)
      span += child.Span;
    return span;
  }

  /// <summary>Joins an item to one below it at right angles, halfway between their levels, and returns the way.</summary>
  public static PointF[] Join(DiagramLayoutContext context, Item parent, Item child, TreeOrientation orientation) {
    PointF from = Port(parent.Box, orientation, toChildren: true), to = Port(child.Box, orientation, toChildren: false);
    PointF[] route;
    if (orientation is TreeOrientation.LeftRight or TreeOrientation.RightLeft) {
      // Boxes of a level may differ in size; the turn is near the children, where all of them begin in one line.
      var turn = to.X + Math.Sign(from.X - to.X) * Math.Min(Math.Abs(from.X - to.X) / 2, 22);
      route = [from, new(turn, from.Y), new(turn, to.Y), to];
    } else {
      var turn = to.Y + Math.Sign(from.Y - to.Y) * Math.Min(Math.Abs(from.Y - to.Y) / 2, 22);
      route = [from, new(from.X, turn), new(to.X, turn), to];
    }

    context.Scene.Line(route, context.LineColor, 1.5f);
    return route;
  }

  /// <summary>The middle of the side of a box that faces the children, or the parent.</summary>
  public static PointF Port(RectangleF box, TreeOrientation orientation, bool toChildren) => (orientation, toChildren) switch {
    (TreeOrientation.TopDown, true) or (TreeOrientation.BottomUp, false) => new(box.X + box.Width / 2, box.Bottom),
    (TreeOrientation.TopDown, false) or (TreeOrientation.BottomUp, true) => new(box.X + box.Width / 2, box.Y),
    (TreeOrientation.LeftRight, true) or (TreeOrientation.RightLeft, false) => new(box.Right, box.Y + box.Height / 2),
    _ => new(box.X, box.Y + box.Height / 2),
  };
}
