using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A hierarchy one level after the other, each node over the extent of its children: rings from the middle
/// out (<see cref="ChartType.Sunburst"/>) or rows from the top down (<see cref="ChartType.Icicle"/>).
/// </summary>
public sealed class PartitionRenderer : TreeRenderer {
  /// <summary>Rings.</summary>
  public static PartitionRenderer Sunburst { get; } = new(ChartType.Sunburst);

  /// <summary>Rows.</summary>
  public static PartitionRenderer Icicle { get; } = new(ChartType.Icicle);

  private PartitionRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var tree = new ChartTree(context, NameOf);
    if (tree.Levels == 0)
      return;

    if (this.ChartType == ChartType.Icicle) {
      Rows(tree.Root, context.Bounds.X, context.Bounds.Width);
      return;
    }

    var (center, radius) = Disc(context, context.Scale(4));
    var hole = context.Series[0].OptionsOrDefault.HoleRatio;
    var inner = radius * (double.IsNaN(hole) ? tree.Levels > 1 ? 0.2 : 0 : hole);
    var ring = (radius - inner) / tree.Levels;
    Rings(tree.Root, 0, 360);

    void Rings(ChartTree.Node node, double start, double sweep) {
      foreach (var child in node.Children) {
        var part = sweep * child.Value / node.Value;
        double from = inner + (child.Depth - 1) * ring, to = from + ring;
        shapes.Sector(child.Series, child.Point, center, from, to, start, part, child.Color, context.Chart!.BackColor, context.Scale(1));
        TextInSector(context, TextOf(context, child), context.Series[child.Series].Geometry.LabelFont, child.Color, center, from, to, start, part, context.Series[child.Series].LabelForeColor);
        Rings(child, start, part);
        start += part;
      }
    }

    void Rows(ChartTree.Node node, double x, double width) {
      var bounds = context.Bounds;
      foreach (var child in node.Children) {
        var part = width * child.Value / node.Value;
        int left = (int)Math.Round(x), top = bounds.Y + (child.Depth - 1) * bounds.Height / tree.Levels;
        var box = new Rectangle(left, top, (int)Math.Round(x + part) - left, bounds.Y + child.Depth * bounds.Height / tree.Levels - top);
        if (box.Width > 0)
          shapes.Rectangle(child.Series, child.Point, box, child.Color, context.Chart!.BackColor);
        TextInside(context, TextOf(context, child), context.Series[child.Series].Geometry.LabelFont, child.Color, box, context.Series[child.Series].LabelForeColor);
        Rows(child, x, part);
        x += part;
      }
    }
  }
}
