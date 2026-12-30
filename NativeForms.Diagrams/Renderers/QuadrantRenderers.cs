using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>The four quarters matrix and SWOT diagrams share: upper left, upper right, lower left, lower right.</summary>
internal static class Quarters {
  public static DiagramQuadrant? Of(DiagramLayoutContext context) => context.Diagram.Quadrants.Count > 0 ? context.Diagram.Quadrants[0] : null;

  public static string? Label(DiagramQuadrant? quadrant, int index) => index switch {
    0 => quadrant?.TopLeftLabel,
    1 => quadrant?.TopRightLabel,
    2 => quadrant?.BottomLeftLabel,
    _ => quadrant?.BottomRightLabel,
  };

  public static Color? ColorOf(DiagramQuadrant? quadrant, int index) => index switch {
    0 => quadrant?.TopLeftColor,
    1 => quadrant?.TopRightColor,
    2 => quadrant?.BottomLeftColor,
    _ => quadrant?.BottomRightColor,
  };
}

/// <summary>Draws items by two measures at once, in four quarters with a heading each. It fills the plot.</summary>
public sealed class MatrixRenderer : DiagramRenderer {
  internal static readonly MatrixRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Matrix;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var quadrant = Quarters.Of(context);
    var scene = context.Scene;
    var line = context.Measure("0", context.Font).Height;
    float above = string.IsNullOrEmpty(quadrant?.YAxisLabel) ? 4 : line + 6, below = string.IsNullOrEmpty(quadrant?.XAxisLabel) ? 4 : line + 6;
    var plot = new RectangleF(0, 0, Math.Max(160, context.Viewport.Width - 8), Math.Max(120, context.Viewport.Height - above - below));
    SizeF half = new(plot.Width / 2, plot.Height / 2);
    for (var i = 0; i < 4; ++i) {
      var quarter = new RectangleF(i % 2 * half.Width, i / 2 * half.Height, half.Width, half.Height);
      scene.Rectangle(quarter, Quarters.ColorOf(quadrant, i) is { } own ? context.Tint(own, 0.22) : context.Tint(context.Ink, i is 0 or 3 ? 0.03 : 0.07));
      if (Quarters.Label(quadrant, i) is not { Length: > 0 } label)
        continue;

      var lines = context.Wrap(label, context.BoldFont, half.Width - 16);
      var size = context.Measure(lines, context.BoldFont);
      var head = new RectangleF(quarter.X + (quarter.Width - size.Width) / 2, quarter.Y + 8, size.Width, size.Height);
      context.Write(lines, context.BoldFont, context.Muted, head);
      context.Occupy(head);
    }

    scene.Line(new(half.Width, 0), new(half.Width, plot.Height), context.FaintColor);
    scene.Line(new(0, half.Height), new(plot.Width, half.Height), context.FaintColor);
    // What grows in which direction: the arrows of the axes say so.
    scene.Line([new(0, plot.Height), new(0, 0)], context.LineColor, 1.5f, end: DiagramArrow.Open);
    scene.Line([new(0, plot.Height), new(plot.Width, plot.Height)], context.LineColor, 1.5f, end: DiagramArrow.Open);
    if (quadrant?.YAxisLabel is { Length: > 0 } y)
      scene.Text(y, context.Font, context.Muted, new(0, -line - 5, plot.Width, line), ContentAlignment.MiddleLeft);
    if (quadrant?.XAxisLabel is { Length: > 0 } x)
      scene.Text(x, context.Font, context.Muted, new(0, plot.Height + 5, plot.Width, line), ContentAlignment.MiddleRight);

    var items = new List<DiagramMatrixItem>(context.Diagram.MatrixItems);
    var marks = new RectangleF[items.Count];
    var largest = Math.Min(half.Width, half.Height);
    for (var i = 0; i < marks.Length; ++i) {
      var diameter = (float)Math.Clamp(10 + 10 * items[i].Size, 6, largest);
      marks[i] = new((float)(Math.Clamp(items[i].X, 0, 100) / 100 * plot.Width) - diameter / 2, (float)(plot.Height - Math.Clamp(items[i].Y, 0, 100) / 100 * plot.Height) - diameter / 2, diameter, diameter);
      context.Occupy(marks[i]);
    }

    // Large circles first, so small ones on them can be seen and reached.
    var order = new int[marks.Length];
    for (var i = 0; i < order.Length; ++i)
      order[i] = i;
    Array.Sort(order, (a, b) => marks[b].Width != marks[a].Width ? marks[b].Width.CompareTo(marks[a].Width) : a.CompareTo(b));
    foreach (var i in order) {
      var color = items[i].Color ?? context.Palette(0);
      scene.Element = items[i];
      scene.Ellipse(marks[i], Color.FromArgb(215, color), context.Background, 2);
      scene.Ellipse(marks[i], Color.Empty, context.Outline(color));
    }

    for (var i = 0; i < marks.Length; ++i) {
      scene.Element = items[i];
      context.LabelBeside(items[i].Text, context.Font, context.Ink, marks[i], plot);
    }

    scene.Element = null;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>
/// Draws strengths, weaknesses, opportunities and threats as lists in four quarters. An item is in the quarter its
/// <see cref="DiagramMatrixItem.X"/> and <see cref="DiagramMatrixItem.Y"/> name; the quarters fill the plot and grow
/// where a list needs more.
/// </summary>
public sealed class SWOTRenderer : DiagramRenderer {
  internal static readonly SWOTRenderer Default = new();

  private const float _Gap = 6, _Bullet = 5, _Indent = 24;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.SWOT;

  private static string Name(int index) => index switch { 0 => "Strengths", 1 => "Weaknesses", 2 => "Opportunities", _ => "Threats" };

  private static Color ColorOf(int index) => index switch {
    0 => Color.FromArgb(76, 175, 80),
    1 => Color.FromArgb(244, 67, 54),
    2 => Color.FromArgb(33, 150, 243),
    _ => Color.FromArgb(255, 152, 0),
  };

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var quadrant = Quarters.Of(context);
    var scene = context.Scene;
    var width = (Math.Max(320, context.Viewport.Width) - _Gap) / 2;
    var header = context.Measure("X", context.BoldFont).Height + 12;
    var lists = new List<(DiagramMatrixItem Item, List<string> Lines, SizeF Size)>[4];
    Span<float> heights = stackalloc float[2];
    heights.Fill((context.Viewport.Height - _Gap) / 2);
    for (var i = 0; i < 4; ++i)
      lists[i] = [];
    foreach (var item in context.Diagram.MatrixItems) {
      var lines = context.Wrap(item.Text, context.Font, width - _Indent - 10);
      lists[(item.X < 50 ? 0 : 1) + (item.Y >= 50 ? 0 : 2)].Add((item, lines, context.Measure(lines, context.Font)));
    }

    for (var i = 0; i < 4; ++i) {
      var needed = header + 14;
      foreach (var (_, _, size) in lists[i])
        needed += size.Height + 5;
      heights[i / 2] = Math.Max(heights[i / 2], needed);
    }

    for (var i = 0; i < 4; ++i) {
      var box = new RectangleF(i % 2 * (width + _Gap), i / 2 * (heights[0] + _Gap), width, heights[i / 2]);
      var color = Quarters.ColorOf(quadrant, i) ?? ColorOf(i);
      scene.Rectangle(box, context.Tint(color, 0.1), context.Visible(color));
      scene.Rectangle(box with { Height = header }, context.Tint(color, 0.35), context.Visible(color));
      scene.Text(Quarters.Label(quadrant, i) is { Length: > 0 } own ? own : Name(i), context.BoldFont, context.Ink, new(box.X + 6, box.Y, box.Width - 12, header));

      var y = box.Y + header + 8;
      foreach (var (item, lines, size) in lists[i]) {
        var row = new RectangleF(box.X + _Indent, y, box.Width - _Indent - 10, size.Height);
        scene.Element = item;
        scene.HitArea(RectangleF.FromLTRB(box.X + 6, row.Y, row.Right, row.Bottom));
        scene.Circle(new(box.X + _Indent / 2 + 2, y + size.Height / lines.Count / 2), _Bullet / 2, item.Color ?? context.Visible(color));
        context.Write(lines, context.Font, context.Ink, row, ContentAlignment.MiddleLeft);
        y = row.Bottom + 5;
      }

      scene.Element = null;
    }
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}
