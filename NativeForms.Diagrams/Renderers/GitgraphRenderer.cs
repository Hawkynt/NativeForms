using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws commits from left to right, each branch in a row and a colour of its own, and what they follow and join.</summary>
public sealed class GitgraphRenderer : DiagramRenderer {
  internal static readonly GitgraphRenderer Default = new();

  private const float _Dot = 8, _Row = 66, _LeastStep = 46, _WidestText = 110;

  private struct Lane {
    public string Name;
    public DiagramElement? Element;
    public Color Color;
    public int First, Last;
  }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Gitgraph;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var commits = context.Diagram.GitCommits;
    if (commits.Count + context.Diagram.GitBranches.Count == 0)
      return;

    var lanes = new List<Lane>();
    var rows = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var branch in ActivityDiagramRenderer.InOrder(context.Diagram.GitBranches, static branch => branch.Order))
      if (rows.TryAdd(branch.Name, lanes.Count))
        lanes.Add(new() { Name = branch.Name, Element = branch, Color = branch.Color ?? context.Palette(lanes.Count), First = -1 });

    var index = new Dictionary<string, int>(commits.Count, StringComparer.Ordinal);
    var rowOf = new int[commits.Count];
    var step = _LeastStep;
    for (var i = 0; i < rowOf.Length; ++i) {
      var commit = commits[i];
      index.TryAdd(commit.Id, i);
      step = Math.Max(step, Math.Min(_WidestText, Math.Max(context.Measure(commit.Id, context.SmallFont).Width, TagOf(commit) is { } tag ? context.Measure(tag, context.SmallFont).Width + 12 : 0)) + 10);
      var name = string.IsNullOrEmpty(commit.Branch) ? lanes.Count > 0 ? lanes[0].Name : "main" : commit.Branch;
      if (!rows.TryGetValue(name, out rowOf[i])) {
        rows.Add(name, rowOf[i] = lanes.Count);
        lanes.Add(new() { Name = name, Color = context.Palette(lanes.Count), First = -1 });
      }

      var lane = lanes[rowOf[i]];
      if (lane.First < 0)
        lane.First = i;
      lane.Last = i;
      lanes[rowOf[i]] = lane;
    }

    var scene = context.Scene;
    float names = 0, line = context.Measure("X", context.SmallFont).Height;
    foreach (var lane in lanes)
      names = Math.Max(names, context.Measure(lane.Name).Width + 20);
    PointF At(int commit) => new(names + 26 + commit * step, rowOf[commit] * _Row);

    for (var i = 0; i < lanes.Count; ++i) {
      var lane = lanes[i];
      var y = i * _Row;
      var badge = new RectangleF(0, y - line / 2 - 6, names, line + 12);
      if (commits.Count > 0)
        scene.Line(new(names, y), new(At(commits.Count - 1).X + _Dot * 2, y), context.FaintColor, 1, DashStyle.Dot);
      context.Inks(null, lane.Color, out var fill, out var stroke, out var ink);
      scene.Element = lane.Element;
      scene.Rounded(badge, badge.Height / 2, fill, stroke, 1.5f);
      scene.Text(lane.Name, context.Font, ink, badge);
      scene.Element = null;
    }

    for (var i = 0; i < commits.Count; ++i)
      for (var parent = 0; parent < commits[i].ParentIds.Count; ++parent) {
        if (!index.TryGetValue(commits[i].ParentIds[parent], out var from) || from == i)
          continue;

        PointF start = At(from), end = At(i);
        // A branch leaves its parent at once and runs in its own row; a merge runs in the row it comes from and bends at the end.
        var leaves = parent == 0 && lanes[rowOf[i]].First == i;
        var color = context.Visible(lanes[rowOf[leaves ? i : from]].Color);
        if (start.Y == end.Y) {
          scene.Line(start, end, color, 3);
          continue;
        }

        var bend = Math.Min(step, Math.Abs(end.X - start.X)) * Math.Sign(end.X - start.X);
        PointF first = leaves ? start : new(end.X - bend, start.Y), last = leaves ? new(start.X + bend, end.Y) : end;
        scene.Vertex(start);
        scene.Curve(first, new((first.X + last.X) / 2, first.Y), new((first.X + last.X) / 2, last.Y), last);
        scene.Vertex(end);
        scene.EndLine(color, 3);
      }

    for (var i = 0; i < commits.Count; ++i) {
      var commit = commits[i];
      var at = At(i);
      var color = lanes[rowOf[i]].Color;
      var stroke = context.Visible(color);
      var id = context.Measure(commit.Id, context.SmallFont);
      id.Width = Math.Min(id.Width, step - 6);
      var below = new RectangleF(at.X - id.Width / 2 - 1, at.Y + _Dot + 4, id.Width + 2, id.Height);
      scene.Element = null;
      if (id.Width > 0)
        scene.Rectangle(below, context.Background);

      scene.Element = commit;
      scene.Text(commit.Id, context.SmallFont, context.Ink, below);
      switch (commit.Type) {
        case DiagramGitCommitType.Merge:
          scene.Circle(at, _Dot, context.Background, stroke, 3);
          break;
        case DiagramGitCommitType.CherryPick:
          scene.Circle(at, _Dot, context.Background, stroke, 2);
          scene.Circle(at, _Dot * 0.4f, stroke);
          break;
        case DiagramGitCommitType.Revert:
          scene.Circle(at, _Dot, context.Background, stroke, 2);
          DiagramShapes.Cross(scene, at, _Dot * 0.6f, stroke, 2);
          break;
        default:
          scene.Circle(at, _Dot, color, stroke, 2);
          break;
      }

      if (TagOf(commit) is not { } tag)
        continue;

      var width = Math.Min(context.Measure(tag, context.SmallFont).Width + 12, step - 4);
      var box = new RectangleF(at.X - width / 2, at.Y - _Dot - 8 - line, width, line + 4);
      scene.Rounded(box, 4, context.Background, context.LineColor);
      scene.Text(tag, context.SmallFont, context.Ink, box);
    }

    scene.Element = null;
  }

  private static string? TagOf(DiagramGitCommit commit)
    => !string.IsNullOrEmpty(commit.TagName) ? commit.TagName : commit.Type == DiagramGitCommitType.Tag ? commit.Id : null;

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}
