using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws quantities between the members of a circle: each member takes a part of the ring as large as what it exchanges.</summary>
public sealed class ChordRenderer : DiagramRenderer {
  internal static readonly ChordRenderer Default = new();

  /// <summary>The gap between two members, in degrees; smaller where they are many.</summary>
  public float GroupGap { get; set; } = 3;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Chord;

  private sealed class Member(DiagramNode data) {
    public readonly DiagramNode Data = data;
    public double Value, Start, Sweep, Used;
    public Color Color;
  }

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var members = new List<Member>();
    var known = new Dictionary<DiagramNode, Member>();
    var total = 0d;
    foreach (var link in context.Diagram.SankeyLinks) {
      if (!Counts(link))
        continue;

      Find(link.Source).Value += link.Value;
      Find(link.Target).Value += link.Value;
      total += 2 * link.Value;
    }

    if (members.Count == 0)
      return;

    var gap = members.Count == 1 ? 0 : Math.Min(this.GroupGap, 120d / members.Count);
    var angle = -90 + gap / 2;
    var widest = 0f;
    var line = context.Measure("X").Height;
    for (var i = 0; i < members.Count; ++i) {
      var member = members[i];
      member.Start = angle;
      member.Sweep = member.Value / total * (360 - gap * members.Count);
      member.Color = member.Data.Color ?? (member.Data.Group is { Length: > 0 } ? context.ColorOf(member.Data) : context.Palette(i));
      angle += member.Sweep + gap;
      widest = Math.Max(widest, context.Measure(member.Data.Text).Width);
    }

    var room = context.Viewport;
    widest = Math.Min(widest, room.Width / 4);
    var center = new PointF(room.Width / 2, room.Height / 2);
    var outer = Math.Max(20, Math.Min(room.Width / 2 - widest - 8, room.Height / 2 - line - 6));
    var inner = outer * 0.9f;
    foreach (var link in context.Diagram.SankeyLinks) {
      if (!Counts(link))
        continue;

      var source = known[context.Node(link.Source)];
      var target = known[context.Node(link.Target)];
      var from = Take(source, link.Value);
      var to = Take(target, link.Value);
      context.Band(link.Color ?? source.Color, out var fill, out var stroke);
      context.Scene.Element = link;
      context.Scene.Arc(center, inner, inner, from.Start, from.Sweep);
      Chord(context.Scene, center, At(center, inner, from.Start + from.Sweep), At(center, inner, to.Start));
      context.Scene.Arc(center, inner, inner, to.Start, to.Sweep);
      Chord(context.Scene, center, At(center, inner, to.Start + to.Sweep), At(center, inner, from.Start));
      context.Scene.EndPolygon(fill, stroke);
    }

    foreach (var member in members) {
      context.Scene.Element = member.Data;
      context.Scene.Arc(center, outer, outer, member.Start, member.Sweep);
      context.Scene.Arc(center, inner + 2, inner + 2, member.Start + member.Sweep, -member.Sweep);
      context.Scene.EndPolygon(member.Color, context.Outline(member.Color));
    }

    this.Label(context, members, center, outer, widest);
    context.Scene.Element = null;

    Member Find(string id) {
      var data = context.Node(id);
      if (!known.TryGetValue(data, out var member)) {
        known.Add(data, member = new(data));
        members.Add(member);
      }

      return member;
    }
  }

  /// <summary>Names each member outside its part of the ring; a name that would touch the one before it is left to the tip.</summary>
  private void Label(DiagramLayoutContext context, List<Member> members, PointF center, float outer, float widest) {
    var placed = new List<RectangleF>();
    // The largest first, so the small ones give way.
    var order = members.ToArray();
    Array.Sort(order, static (a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : a.Start.CompareTo(b.Start));
    foreach (var member in order) {
      var size = context.Measure(member.Data.Text);
      size.Width = Math.Min(size.Width, widest);
      var middle = member.Start + member.Sweep / 2;
      var (sin, cos) = Math.SinCos(middle * Math.PI / 180);
      RectangleF box;
      PointF near;
      // The corner of a box comes closer to the ring than the point it hangs on, so it moves out until it is clear.
      var away = outer + 4;
      do {
        var at = At(center, away, middle);
        box = new(at.X + (float)(cos - 1) / 2 * size.Width, at.Y + (float)(sin - 1) / 2 * size.Height, size.Width, size.Height);
        near = new(Math.Clamp(center.X, box.Left, box.Right), Math.Clamp(center.Y, box.Top, box.Bottom));
        away += 2;
      } while (DiagramScene.Distance(center, near) < outer + 4);

      var free = true;
      foreach (var other in placed)
        free &= !other.IntersectsWith(box);
      if (!free)
        continue;

      placed.Add(box);
      context.Scene.Element = member.Data;
      context.Scene.Text(member.Data.Text, context.Font, context.Ink, box);
    }
  }

  private static bool Counts(DiagramSankeyLink link) => link.Value > 0 && double.IsFinite(link.Value) && link.Source.Length > 0 && link.Target.Length > 0;

  private static (double Start, double Sweep) Take(Member member, double value) {
    var sweep = value / member.Value * member.Sweep;
    var start = member.Start + member.Used;
    member.Used += sweep;
    return (start, sweep);
  }

  /// <summary>A quadratic curve bent towards the middle.</summary>
  private static void Chord(DiagramScene scene, PointF center, PointF from, PointF to)
    => scene.Curve(from, DiagramLayoutContext.Along([from, center], 2 / 3f), DiagramLayoutContext.Along([to, center], 2 / 3f), to);

  private static PointF At(PointF center, float radius, double angle) {
    var (sin, cos) = Math.SinCos(angle * Math.PI / 180);
    return new(center.X + (float)(radius * cos), center.Y + (float)(radius * sin));
  }
}
