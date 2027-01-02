using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws lifelines side by side and their messages from top to bottom. The lifelines stand as far apart as what is
/// written between them needs.
/// </summary>
public sealed class SequenceDiagramRenderer : DiagramRenderer {
  internal static readonly SequenceDiagramRenderer Default = new();

  private const float _Bar = 5, _Loop = 26, _LoopHeight = 16, _Dot = 5, _Figure = 40;

  private sealed class Line {
    public required DiagramElement Element;
    public required Compartments Text;
    public required SizeF Size;
    public Color? Color;
    public bool IsActor;

    /// <summary>Where the line stands, begins and ends.</summary>
    public float X, Top, Bottom = float.NaN;

    /// <summary>The middle of its head where a message creates it, else NaN.</summary>
    public float CreatedAt = float.NaN;
  }

  private struct Step {
    public DiagramMessage Message;

    /// <summary>The lifelines; -1 is outside.</summary>
    public int From, To;
    public string? Label;
    public SizeF Size;
    public float Y;
    public readonly bool IsLoop => this.From == this.To;
  }

  /// <summary>The least height of the head of a lifeline.</summary>
  public float HeaderHeight { get; set; }

  /// <summary>The least distance between two lifelines; longer texts move them further apart.</summary>
  public float LifelineSpacing { get; set; }

  /// <summary>The least distance between two messages.</summary>
  public float MessageSpacing { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.SequenceDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var lines = new List<Line>();
    var index = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var lifeline in ActivityDiagramRenderer.InOrder(context.Diagram.Lifelines, static line => line.Order))
      Add(lifeline, lifeline.Id, lifeline.Text, lifeline.Stereotype, lifeline.Color);

    var steps = new List<Step>();
    foreach (var message in ActivityDiagramRenderer.InOrder(context.Diagram.Messages, static message => message.SequenceNumber)) {
      int from = message.MessageType == DiagramMessageType.Found ? -1 : Find(message.From), to = message.MessageType == DiagramMessageType.Lost ? -1 : Find(message.To);
      if (message.MessageType == DiagramMessageType.SelfCall)
        from = to = Math.Max(from, to);
      if (from < 0 && to < 0)
        continue;

      var label = message.MessageType == DiagramMessageType.Create ? string.IsNullOrEmpty(message.Label) ? "«create»" : $"«create» {message.Label}" : message.Label;
      steps.Add(new() { Message = message, From = from, To = to, Label = label, Size = context.Measure(label, context.SmallFont) });
    }

    if (lines.Count == 0)
      return;

    SpreadLines(lines, steps, this.LifelineSpacing);
    var head = 0f;
    foreach (var line in lines)
      head = Math.Max(head, line.Size.Height);
    foreach (var line in lines)
      line.Top = head;

    var y = head + 14;
    var plain = context.Measure("X", context.SmallFont).Height;
    for (var i = 0; i < steps.Count; ++i) {
      var step = steps[i];
      y += Math.Max(plain, step.Size.Height) + 6;
      if (i > 0 && steps[i - 1].Y + this.MessageSpacing > y)
        y = steps[i - 1].Y + this.MessageSpacing;
      if (step.Message.MessageType == DiagramMessageType.Create && !step.IsLoop && float.IsNaN(lines[step.To].CreatedAt)) {
        var line = lines[step.To];
        y = Math.Max(y, head + 14 + line.Size.Height / 2);
        line.CreatedAt = y;
        line.Top = y + line.Size.Height / 2;
      }

      step.Y = y;
      steps[i] = step;
      if (step.IsLoop)
        y += _LoopHeight;
      if (step.Message.MessageType == DiagramMessageType.Destroy && step.To >= 0)
        lines[step.To].Bottom = y;
      y += step.Message.MessageType == DiagramMessageType.Create ? lines[Math.Max(0, step.To)].Size.Height / 2 : 8;
    }

    y += 18;
    foreach (var line in lines)
      if (float.IsNaN(line.Bottom))
        line.Bottom = Math.Max(y, line.Top + 20);

    DrawLines(context, lines);
    var bars = Bars(context, lines, steps, index);
    foreach (var step in steps)
      DrawStep(context, lines, bars, step);
    context.Scene.Element = null;

    int Find(string id) {
      if (id.Length == 0)
        return -1;
      if (index.TryGetValue(id, out var at))
        return at;

      var node = context.Node(id);
      return Add(node, id, node.Text, null, node.Color);
    }

    int Add(DiagramElement element, string id, string name, string? stereotype, Color? color) {
      var isActor = string.Equals(stereotype, "actor", StringComparison.OrdinalIgnoreCase);
      var text = new Compartments(context);
      text.AddHead(isActor ? null : stereotype, name, context.Font);
      var size = text.Size;
      lines.Add(new() { Element = element, Text = text, Color = color, IsActor = isActor, Size = isActor ? new(size.Width, size.Height + _Figure) : DiagramShapes.AtLeast(DiagramNodeShape.Rectangle, size + new SizeF(6, 6), 70, this.HeaderHeight) });
      index.TryAdd(id, lines.Count - 1);
      return lines.Count - 1;
    }
  }

  /// <summary>Gives every line the room its head and the texts between it and others need.</summary>
  private static void SpreadLines(List<Line> lines, List<Step> steps, float spacing) {
    lines[0].X = lines[0].Size.Width / 2;
    for (var i = 1; i < lines.Count; ++i) {
      var x = lines[i - 1].X + (lines[i - 1].Size.Width + lines[i].Size.Width) / 2 + 26;
      foreach (var step in steps) {
        // What ends at this line reaches back to where it comes from; what stands beside the line before needs its room there.
        int low = Math.Min(step.From, step.To), high = Math.Max(step.From, step.To);
        if (step.IsLoop || low < 0) {
          var outside = low < 0 && step.From >= 0 || step.IsLoop ? high : -1;
          if (outside == i - 1)
            x = Math.Max(x, lines[i - 1].X + (step.IsLoop ? _Loop + 8 : 24) + step.Size.Width + 16);
          else if (low < 0 && step.To == i)
            x = Math.Max(x, lines[i - 1].X + step.Size.Width + 40);
        } else if (high == i)
          x = Math.Max(x, lines[low].X + step.Size.Width + 2 * _Bar + 26);
      }

      lines[i].X = Math.Max(x, lines[i - 1].X + (spacing > 0 ? spacing : 0));
    }
  }

  private static void DrawLines(DiagramLayoutContext context, List<Line> lines) {
    var scene = context.Scene;
    foreach (var line in lines) {
      scene.Element = line.Element;
      scene.Line(new(line.X, line.Top), new(line.X, line.Bottom), context.LineColor, 1, DashStyle.Dash);
      var box = new RectangleF(line.X - line.Size.Width / 2, line.Top - line.Size.Height, line.Size.Width, line.Size.Height);
      context.Inks(line.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      if (line.IsActor) {
        scene.HitArea(box);
        DiagramShapes.Figure(scene, new(line.X, box.Y), _Figure - 2, fill, stroke, 1.5f);
        line.Text.Write(RectangleF.FromLTRB(box.X, box.Y + _Figure, box.Right, box.Bottom), context.Ink);
      } else {
        scene.Rectangle(box, fill, stroke, 1.5f);
        line.Text.Write(box, ink);
      }
    }
  }

  /// <summary>Draws the activations and says where they stand, so that messages end at them.</summary>
  private static List<(int Line, RectangleF Box)> Bars(DiagramLayoutContext context, List<Line> lines, List<Step> steps, Dictionary<string, int> index) {
    var bars = new List<(int Line, RectangleF Box)>();
    var numbered = false;
    foreach (var step in steps)
      numbered |= step.Message.SequenceNumber != 0;

    foreach (var activation in context.Diagram.Activations) {
      if (!index.TryGetValue(activation.LifelineId, out var at))
        continue;

      float top = float.NaN, bottom = float.NaN;
      for (var i = 0; i < steps.Count; ++i) {
        var number = numbered ? steps[i].Message.SequenceNumber : i + 1;
        if (number < activation.StartMessage || number > activation.EndMessage)
          continue;

        if (float.IsNaN(top))
          top = steps[i].Y;
        bottom = steps[i].Y + (steps[i].IsLoop ? _LoopHeight : 0);
      }

      if (float.IsNaN(top))
        continue;

      var line = lines[at];
      top = Math.Max(top, line.Top);
      bottom = Math.Max(bottom, top + 10);
      // A bar on a busy line stands a little to the right of the one it begins in.
      var depth = 0;
      foreach (var (other, taken) in bars)
        if (other == at && taken.Top < bottom && taken.Bottom > top)
          ++depth;

      var box = new RectangleF(line.X - _Bar + depth * _Bar, top - 3, 2 * _Bar, bottom - top + 6);
      context.Inks(line.Color, context.Palette(0), out _, out var stroke, out _);
      context.Scene.Element = activation;
      context.Scene.Rectangle(box, line.Color ?? context.Tint(context.Palette(0), 0.35), stroke);
      bars.Add((at, box));
    }

    return bars;
  }

  private static void DrawStep(DiagramLayoutContext context, List<Line> lines, List<(int Line, RectangleF Box)> bars, Step step) {
    var scene = context.Scene;
    var type = step.Message.MessageType;
    var color = type == DiagramMessageType.Return ? context.LineColor : context.Visible(DiagramLayoutContext.Blend(context.LineColor, context.Ink, 0.4));
    var head = type is DiagramMessageType.Async or DiagramMessageType.Return or DiagramMessageType.Create ? DiagramArrow.Open : DiagramArrow.Filled;
    var dash = type is DiagramMessageType.Return or DiagramMessageType.Create ? DashStyle.Dash : DashStyle.Solid;
    var y = step.Y;
    scene.Element = step.Message;
    if (step.IsLoop) {
      var x = Edge(step.From, y, right: true);
      var back = Edge(step.From, y + _LoopHeight, right: true);
      scene.Line([new(x, y), new(lines[step.From].X + _Loop, y), new(lines[step.From].X + _Loop, y + _LoopHeight), new(back, y + _LoopHeight)], color, 1.5f, dash, end: head);
      if (step.Size.Width > 0)
        Write(new(lines[step.From].X + _Loop + 6, y + (_LoopHeight - step.Size.Height) / 2, step.Size.Width, step.Size.Height));
      return;
    }

    float from, to;
    if (step.From < 0) {
      to = Edge(step.To, y, right: false);
      from = Math.Min(to - 40, to - step.Size.Width - 16);
      scene.Circle(new(from, y), _Dot, color);
    } else if (step.To < 0) {
      from = Edge(step.From, y, right: true);
      to = Math.Max(from + 40, from + step.Size.Width + 16);
      scene.Circle(new(to + _Dot, y), _Dot, color);
    } else {
      var right = lines[step.To].X > lines[step.From].X;
      from = Edge(step.From, y, right);
      to = lines[step.To].CreatedAt == y ? lines[step.To].X + (right ? -0.5f : 0.5f) * lines[step.To].Size.Width : Edge(step.To, y, !right);
    }

    scene.Line([new(from, y), new(to, y)], color, 1.5f, dash, end: head);
    if (type == DiagramMessageType.Destroy)
      DiagramShapes.Cross(scene, new(lines[step.To].X, y), 7, context.Visible(Color.FromArgb(200, 40, 40)), 2);
    if (step.Size.Width > 0)
      Write(new((from + to - step.Size.Width) / 2, y - step.Size.Height - 3, step.Size.Width, step.Size.Height));

    void Write(RectangleF box) {
      // Lines the text crosses on its way would run through its letters.
      scene.Element = null;
      scene.Rectangle(box, context.Background);
      scene.Element = step.Message;
      scene.Text(step.Label, context.SmallFont, context.Ink, box);
    }

    // Where the line or the outermost bar on it stands at a height.
    float Edge(int line, float y, bool right) {
      var x = lines[line].X;
      foreach (var (at, box) in bars)
        if (at == line && box.Top <= y && box.Bottom >= y)
          x = right ? Math.Max(x, box.Right) : Math.Min(x, box.Left);
      return x;
    }
  }
}
