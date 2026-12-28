using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws a hierarchy level by level, each node over the middle of its children.</summary>
public sealed class TreeRenderer : DiagramRenderer {
  internal static readonly TreeRenderer Default = new();

  private const float _WidestText = 160;

  /// <summary>The direction the tree grows in. Set it on a renderer of your own and give that to <see cref="DiagramControl.CustomRenderer"/>.</summary>
  public TreeOrientation Orientation { get; init; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Tree;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tree = new HierarchyTree(context.Diagram);
    var texts = new List<string>[tree.Items.Count];
    for (var i = 0; i < texts.Length; ++i) {
      texts[i] = context.Wrap(tree.Items[i].Data.Text, context.Font, _WidestText);
      var size = context.Measure(texts[i], context.Font);
      tree.Items[i].Size = new(Math.Max(36, size.Width + 20), size.Height + 12);
    }

    var sideways = this.Orientation is TreeOrientation.LeftRight or TreeOrientation.RightLeft;
    tree.Arrange(this.Orientation, 40, sideways ? 10 : 16);
    foreach (var item in tree.Items) {
      if (item.Parent is not { } parent)
        continue;

      var from = HierarchyTree.Port(parent.Box, this.Orientation, toChildren: true);
      var to = HierarchyTree.Port(item.Box, this.Orientation, toChildren: false);
      if (sideways)
        context.Scene.Bezier(from, new((from.X + to.X) / 2, from.Y), new((from.X + to.X) / 2, to.Y), to, context.LineColor, 1.5f);
      else
        context.Scene.Bezier(from, new(from.X, (from.Y + to.Y) / 2), new(to.X, (from.Y + to.Y) / 2), to, context.LineColor, 1.5f);
    }

    for (var i = 0; i < texts.Length; ++i) {
      var item = tree.Items[i];
      context.Inks(item.Data.Color, context.Palette(0), out var fill, out var stroke, out var text);
      context.Scene.Element = item.Data;
      context.Scene.Rounded(item.Box, 6, fill, stroke, 1.5f);
      context.Write(texts[i], context.Font, text, item.Box);
    }

    context.Scene.Element = null;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}
