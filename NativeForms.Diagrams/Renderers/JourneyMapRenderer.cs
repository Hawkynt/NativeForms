using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws what someone goes through, stage after stage: what is done with a mark for how it feels, and below it the
/// curve of the average of each stage.
/// </summary>
public sealed class JourneyMapRenderer : DiagramRenderer {
  internal static readonly JourneyMapRenderer Default = new();

  private const float _Width = 176, _Gap = 8, _Curve = 84;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.JourneyMap;

  /// <summary>The colour of a feeling; its number always stands beside it.</summary>
  private static Color Feeling(double score) => score switch {
    >= 1.5 => Color.FromArgb(76, 175, 80),
    > 0 => Color.FromArgb(139, 195, 74),
    0 => Color.FromArgb(158, 158, 158),
    > -1.5 => Color.FromArgb(255, 152, 0),
    _ => Color.FromArgb(244, 67, 54),
  };

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var stages = ActivityDiagramRenderer.InOrder(context.Diagram.JourneyStages, static stage => stage.Order);
    if (stages.Count == 0)
      return;

    var scene = context.Scene;
    var names = new List<string>[stages.Count];
    var header = 0f;
    for (var i = 0; i < names.Length; ++i) {
      names[i] = context.Wrap(stages[i].Text, context.BoldFont, _Width - 40);
      header = Math.Max(header, context.Measure(names[i], context.BoldFont).Height + 16);
    }

    var chip = context.Measure("+0", context.SmallFont) + new SizeF(8, 4);
    var averages = new double[stages.Count];
    var bottom = header;
    double most = 2;
    for (var i = 0; i < names.Length; ++i) {
      var x = i * (_Width + _Gap);
      scene.Element = stages[i];
      // Each points to the next.
      scene.Polygon([new(x, 0), new(x + _Width - 8, 0), new(x + _Width + 4, header / 2), new(x + _Width - 8, header), new(x, header), new(x + 12, header / 2)], context.Tint(context.Palette(0)), context.Visible(context.Palette(0)));
      context.Write(names[i], context.BoldFont, context.Ink, new(x + 14, 0, _Width - 24, header));

      var y = header + 12;
      double sum = 0;
      foreach (var action in stages[i].Actions) {
        var lines = context.Wrap(action.Text, context.Font, _Width - 24 - chip.Width);
        var size = context.Measure(lines, context.Font);
        var card = new RectangleF(x, y, _Width - 4, Math.Max(size.Height, chip.Height) + 12);
        var color = Feeling(action.Score);
        scene.Element = action;
        scene.Rectangle(card, context.Tint(color, 0.1), context.FaintColor);
        scene.Rectangle(card with { Width = 4 }, context.Visible(color));
        context.Write(lines, context.Font, context.Ink, new(card.X + 11, card.Y, card.Width - 24 - chip.Width, card.Height), ContentAlignment.MiddleLeft);
        var mark = new RectangleF(card.Right - chip.Width - 6, card.Y + (card.Height - chip.Height) / 2, chip.Width, chip.Height);
        scene.Rounded(mark, chip.Height / 2, context.Tint(color, 0.45), context.Visible(color));
        scene.Text(action.Rating, context.SmallFont, context.Ink, mark);
        sum += action.Score;
        y = card.Bottom + 6;
      }

      averages[i] = stages[i].Actions.Count == 0 ? double.NaN : sum / stages[i].Actions.Count;
      if (!double.IsNaN(averages[i]))
        most = Math.Max(most, Math.Abs(averages[i]));
      bottom = Math.Max(bottom, y);
    }

    scene.Element = null;
    var right = stages.Count * (_Width + _Gap) - _Gap;
    var middle = bottom + 24 + _Curve / 2;
    var points = new List<PointF>(stages.Count);
    for (var i = 0; i < averages.Length; ++i)
      if (!double.IsNaN(averages[i]))
        points.Add(new(i * (_Width + _Gap) + _Width / 2, middle - (float)(averages[i] / most * _Curve / 2)));
    if (points.Count == 0)
      return;

    scene.Line(new(0, middle), new(right, middle), context.FaintColor, dash: DashStyle.Dash);
    if (points.Count > 1)
      scene.Line(points.ToArray(), context.LineColor, 2);
    for (int i = 0, at = 0; i < averages.Length; ++i) {
      if (double.IsNaN(averages[i]))
        continue;

      var point = points[at++];
      var color = Feeling(averages[i]);
      scene.Element = stages[i];
      scene.Circle(point, 5.5f, color, context.Outline(color), 1.5f);
      var text = averages[i].ToString("+0.#;-0.#;0", CultureInfo.CurrentCulture);
      var size = context.Measure(text, context.SmallFont);
      // Away from the line in the middle.
      var isAbove = averages[i] >= 0;
      scene.Text(text, context.SmallFont, context.Ink, new(point.X - size.Width / 2, isAbove ? point.Y - 9 - size.Height : point.Y + 9, size.Width, size.Height));
    }

    scene.Element = null;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}
