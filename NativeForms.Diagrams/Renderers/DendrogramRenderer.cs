using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws a hierarchy with right-angled branches that end in one column of leaves, as clusterings are shown.</summary>
public sealed class DendrogramRenderer : DiagramRenderer {
  internal static readonly DendrogramRenderer Default = new();

  private const float _Dot = 5;
  private const float _WidestText = 200;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Dendrogram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var tree = new HierarchyTree(context.Diagram);
    foreach (var item in tree.Items) {
      var text = context.Measure(item.Data.Text);
      text.Width = Math.Min(_WidestText, text.Width);
      // The name of a branch stands over its line, so it needs the room in front of the dot.
      item.Size = item.Children.Count == 0 ? new(2 * _Dot + 6 + text.Width, text.Height + 2) : new(text.Width + 2 * _Dot + 8, 2 * text.Height + 4);
    }

    tree.Arrange(TreeOrientation.LeftRight, 24, 4, alignLeaves: true);
    foreach (var item in tree.Items) {
      var middle = item.Box.Y + item.Box.Height / 2;
      var dot = Dot(item);
      if (item.Parent is { } parent) {
        var from = Dot(parent);
        scene.Line([from, new(from.X, middle), new(dot.X, middle)], context.LineColor, 1.5f);
      } else if (item.Children.Count > 0)
        scene.Line(new(item.Box.X, middle), dot, context.LineColor, 1.5f);
    }

    foreach (var item in tree.Items) {
      var leaf = item.Children.Count == 0;
      var dot = Dot(item);
      var color = item.Data.Color ?? context.Visible(context.Palette(0));
      var height = context.Measure(item.Data.Text).Height;
      scene.Element = item.Data;
      scene.Circle(dot, leaf ? _Dot : _Dot - 1.5f, leaf ? color : context.Background, leaf ? context.Outline(color) : color, 1.5f);
      if (leaf)
        scene.Text(item.Data.Text, context.Font, context.Ink, new(dot.X + _Dot + 6, dot.Y - height / 2, item.Box.Right - dot.X - _Dot - 6, height), ContentAlignment.MiddleLeft);
      else
        scene.Text(item.Data.Text, context.SmallFont, context.Muted, new(item.Box.X, dot.Y - height - 1, dot.X - item.Box.X - 6, height), ContentAlignment.MiddleRight);
    }

    scene.Element = null;
  }

  /// <summary>Where an item's dot stands: in front of a leaf's name, at the end of a branch.</summary>
  private static PointF Dot(HierarchyTree.Item item)
    => new(item.Children.Count == 0 ? item.Box.X + _Dot : item.Box.Right - _Dot, item.Box.Y + item.Box.Height / 2);

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}
