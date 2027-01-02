using System.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>The edges of a rectangle that take part in snapping.</summary>
[Flags]
public enum SnapEdges {
  /// <summary>No edge.</summary>
  None = 0,

  /// <summary>The left edge.</summary>
  Left = 1,

  /// <summary>The top edge.</summary>
  Top = 2,

  /// <summary>The right edge.</summary>
  Right = 4,

  /// <summary>The bottom edge.</summary>
  Bottom = 8,

  /// <summary>All four, as when moving.</summary>
  All = Left | Top | Right | Bottom,
}

/// <summary>What a <see cref="SnapLine"/> aligns.</summary>
public enum SnapLineKind {
  /// <summary>An edge with another edge: a sibling's or the container's.</summary>
  Edge,

  /// <summary>Two text baselines.</summary>
  Baseline,

  /// <summary>The recommended spacing: the moving control's margin plus a sibling's margin or the container's padding.</summary>
  Margin,

  /// <summary>An edge with a guide pulled out of a ruler.</summary>
  Guide,

  /// <summary>Two controls sharing a centre line.</summary>
  Center,

  /// <summary>An equal width or height during a resize.</summary>
  Dimension,
}

/// <summary>A snap line the surface shows while an edge is aligned with another.</summary>
/// <param name="Vertical">Whether the line is vertical (aligned left/right edges) rather than horizontal.</param>
/// <param name="Position">Its x (vertical) or y (horizontal) coordinate.</param>
/// <param name="Start">Where it starts along its own axis.</param>
/// <param name="End">Where it ends along its own axis.</param>
/// <param name="Kind">What it aligns.</param>
/// <param name="Label">The distance it spans, shown beside a <see cref="SnapLineKind.Margin"/> line; otherwise <see langword="null"/>.</param>
public readonly record struct SnapLine(bool Vertical, int Position, int Start, int End, SnapLineKind Kind = SnapLineKind.Edge, string? Label = null);

/// <summary>The result of snapping: the adjusted bounds and the lines to show.</summary>
/// <param name="Bounds">The bounds after snapping.</param>
/// <param name="Lines">The alignment lines of the snapped edges; empty when nothing aligns.</param>
public readonly record struct SnapResult(Rectangle Bounds, IReadOnlyList<SnapLine> Lines);

/// <summary>What a <see cref="SnapTarget"/> is to the moving rectangle.</summary>
public enum SnapTargetRole {
  /// <summary>A sibling: its edges, its text baseline and the spacing next to it attract.</summary>
  Sibling,

  /// <summary>The container's client area: its edges and the spacing inside its padding attract.</summary>
  Container,

  /// <summary>A ruler guide: a rectangle of zero width (a vertical guide) or zero height (a horizontal one).</summary>
  Guide,
}

/// <summary>Something a moving rectangle may snap to.</summary>
/// <param name="Bounds">Its bounds, in the moving rectangle's coordinates.</param>
/// <param name="Role">What it is.</param>
public readonly record struct SnapTarget(Rectangle Bounds, SnapTargetRole Role = SnapTargetRole.Sibling) {
  internal bool IgnoreEdges { get; init; }

  /// <summary>The y of a sibling's text baseline, or <see langword="null"/> when it shows no text.</summary>
  public int? Baseline { get; init; }

  /// <summary>A sibling's <see cref="Control.Margin"/>, or the container's <see cref="Control.Padding"/>.</summary>
  public Padding Spacing { get; init; }

  /// <summary>A vertical guide at x, spanning <paramref name="top"/> to <paramref name="bottom"/>.</summary>
  public static SnapTarget VerticalGuide(int x, int top, int bottom) => new(new(x, top, 0, Math.Max(0, bottom - top)), SnapTargetRole.Guide);

  /// <summary>A horizontal guide at y, spanning <paramref name="left"/> to <paramref name="right"/>.</summary>
  public static SnapTarget HorizontalGuide(int y, int left, int right) => new(new(left, y, Math.Max(0, right - left), 0), SnapTargetRole.Guide);

  internal bool IsVerticalGuide => this.Role == SnapTargetRole.Guide && this.Bounds.Width == 0;

  internal bool IsHorizontalGuide => this.Role == SnapTargetRole.Guide && this.Bounds.Width != 0 && this.Bounds.Height == 0;
}

/// <summary>
/// Snap lines: pulls the moving edges of a rectangle onto the edges of other rectangles (siblings and
/// the parent's client area), onto ruler guides, onto sibling text baselines and onto the recommended
/// spacing (margins and the container's padding) when they come within a threshold, and reports the
/// lines to draw.
/// </summary>
public static partial class SnapEngine {
  /// <summary>The default pull distance in pixels: an edge snaps when it is this close or closer.</summary>
  public const int DefaultThreshold = 4;

  /// <summary>Snaps the given edges of <paramref name="moving"/> to the edges of <paramref name="targets"/>.</summary>
  /// <param name="moving">The rectangle being moved or resized.</param>
  /// <param name="targets">The rectangles it may align with, in the same coordinates.</param>
  /// <param name="edges">The edges that move: <see cref="SnapEdges.All"/> to move, a grip's edges to resize.</param>
  /// <param name="threshold">The pull distance; 0 or less only reports exact alignments.</param>
  public static SnapResult Snap(Rectangle moving, IReadOnlyList<Rectangle> targets, SnapEdges edges, int threshold = DefaultThreshold) {
    ArgumentNullException.ThrowIfNull(targets);
    var wrapped = new SnapTarget[targets.Count];
    for (var i = 0; i < wrapped.Length; ++i)
      wrapped[i] = new(targets[i]);

    return SnapTo(moving, wrapped, edges, threshold);
  }

  /// <summary>Snaps the given edges of <paramref name="moving"/> to edges, guides, baselines and spacing of <paramref name="targets"/>.</summary>
  /// <param name="moving">The rectangle being moved or resized.</param>
  /// <param name="targets">What it may align with, in the same coordinates.</param>
  /// <param name="edges">The edges that move: <see cref="SnapEdges.All"/> to move, a grip's edges to resize.</param>
  /// <param name="threshold">The pull distance; 0 or less only reports exact alignments.</param>
  /// <param name="baseline">The moving control's baseline as an offset from its top, or <see langword="null"/>; only a move snaps it.</param>
  /// <param name="margin">The moving control's <see cref="Control.Margin"/>, added to a sibling's margin or the container's padding for the spacing lines.</param>
  public static SnapResult SnapTo(Rectangle moving, IReadOnlyList<SnapTarget> targets, SnapEdges edges, int threshold = DefaultThreshold, int? baseline = null, Padding margin = default)
    => SnapTo(moving, targets, edges, threshold, baseline, margin, SnapFeatures.Basic, null);

  internal static SnapResult SnapTo(Rectangle moving, IReadOnlyList<SnapTarget> targets, SnapEdges edges, int threshold, int? baseline, Padding margin,
      SnapFeatures features, SnapResult? previous) {
    ArgumentNullException.ThrowIfNull(targets);
    var resize = edges != SnapEdges.All;
    var movingBaseline = resize ? null : baseline;
    var dx = Best(moving, edges & (SnapEdges.Left | SnapEdges.Right), targets, true, threshold, null, margin, features, previous);
    var dy = Best(moving, edges & (SnapEdges.Top | SnapEdges.Bottom), targets, false, threshold, movingBaseline, margin, features, previous);

    int left = moving.Left, top = moving.Top, right = moving.Right, bottom = moving.Bottom;
    if (dx is var (xEdge, xDelta)) {
      if (!resize) {
        left += xDelta;
        right += xDelta;
      } else if (xEdge == SnapEdges.Left)
        left += xDelta;
      else
        right += xDelta;
    }

    if (dy is var (yEdge, yDelta)) {
      if (!resize) {
        top += yDelta;
        bottom += yDelta;
      } else if (yEdge == SnapEdges.Top)
        top += yDelta;
      else
        bottom += yDelta;
    }

    var snapped = Rectangle.FromLTRB(left, top, right, bottom);
    var lines = Lines(snapped, targets, edges, movingBaseline, margin);
    AddSmartLines(lines, snapped, targets, edges, features);
    return new(snapped, lines);
  }

  /// <summary>The smallest pull (edge, delta) within the threshold, the first candidate winning a tie.</summary>
  private static (SnapEdges Edge, int Delta)? Best(Rectangle moving, SnapEdges active, IReadOnlyList<SnapTarget> targets, bool vertical, int threshold, int? baseline,
      Padding margin, SnapFeatures features, SnapResult? previous) {
    if (active == SnapEdges.None)
      return null;

    (SnapEdges Edge, int Delta)? best = null;
    var held = false;
    var last = previous is { } p && p.Lines.Any(line => line.MatchesAxis(vertical)) ? p.Bounds : (Rectangle?)null;
    var lowEdge = vertical ? SnapEdges.Left : SnapEdges.Top;
    var highEdge = vertical ? SnapEdges.Right : SnapEdges.Bottom;
    var low = vertical ? moving.Left : moving.Top;
    var high = vertical ? moving.Right : moving.Bottom;
    var lowActive = (active & lowEdge) != 0;
    var highActive = (active & highEdge) != 0;
    foreach (var target in targets) {
      var t = target.Bounds;
      if (target.Role == SnapTargetRole.Guide) {
        if (vertical ? !target.IsVerticalGuide : !target.IsHorizontalGuide)
          continue;

        var at = vertical ? t.Left : t.Top;
        if (lowActive)
          Consider(lowEdge, at - low);
        if (highActive)
          Consider(highEdge, at - high);
        continue;
      }

      var a = vertical ? t.Left : t.Top;
      var b = vertical ? t.Right : t.Bottom;
      if (lowActive && !target.IgnoreEdges) {
        Consider(lowEdge, a - low);
        Consider(lowEdge, b - low);
      }

      if (highActive && !target.IgnoreEdges) {
        Consider(highEdge, a - high);
        Consider(highEdge, b - high);
      }

      if (target.Role == SnapTargetRole.Sibling) {
        if (!vertical && baseline is { } offset && target.Baseline is { } other && lowActive && highActive)
          Consider(lowEdge, other - (low + offset));

        if (Overlaps(moving, t, vertical)) {
          var before = Gap(margin, target.Spacing, vertical, movingFirst: true);
          var after = Gap(margin, target.Spacing, vertical, movingFirst: false);
          if (highActive && before > 0)
            Consider(highEdge, a - before - high);
          if (lowActive && after > 0)
            Consider(lowEdge, b + after - low);
        }
      } else {
        var (leading, trailing) = Inset(margin, target.Spacing, vertical);
        if (lowActive && leading > 0)
          Consider(lowEdge, a + leading - low);
        if (highActive && trailing > 0)
          Consider(highEdge, b - trailing - high);
      }
    }

    if ((features & ~SnapFeatures.Basic) != 0)
      foreach (var match in SmartMatches(moving, targets, active, vertical, features))
        Consider(match.Edge, match.Delta);

    return best;

    void Consider(SnapEdges edge, int delta) {
      // Keep the previous alignment for half a tolerance beyond its acquisition radius.
      // Recheck the target each time so hidden guides and changed rows cannot hold a drag.
      if (held)
        return;
      if (last is { } old && Math.Abs(delta) <= threshold + threshold / 2) {
        var oldEdge = edge == lowEdge ? (vertical ? old.Left : old.Top) : (vertical ? old.Right : old.Bottom);
        if (oldEdge == (edge == lowEdge ? low : high) + delta) {
          best = (edge, delta);
          held = true;
          return;
        }
      }

      if (Math.Abs(delta) > Math.Max(0, threshold))
        return;
      if (best is not { } current || Math.Abs(delta) < Math.Abs(current.Delta))
        best = (edge, delta);
    }
  }

  /// <summary>Whether two rectangles share some extent across the snapping axis, so they sit side by side.</summary>
  private static bool Overlaps(Rectangle a, Rectangle b, bool vertical)
    => vertical ? a.Top < b.Bottom && b.Top < a.Bottom : a.Left < b.Right && b.Left < a.Right;

  /// <summary>The recommended gap between the moving control and a sibling: the two margins that face each other.</summary>
  private static int Gap(Padding moving, Padding sibling, bool vertical, bool movingFirst) => vertical
    ? movingFirst ? moving.Right + sibling.Left : moving.Left + sibling.Right
    : movingFirst ? moving.Bottom + sibling.Top : moving.Top + sibling.Bottom;

  /// <summary>The recommended insets from the container's client edges: its padding plus the moving control's margin.</summary>
  private static (int Leading, int Trailing) Inset(Padding moving, Padding container, bool vertical) => vertical
    ? (container.Left + moving.Left, container.Right + moving.Right)
    : (container.Top + moving.Top, container.Bottom + moving.Bottom);

  /// <summary>The lines of every alignment the snapped rectangle has.</summary>
  private static List<SnapLine> Lines(Rectangle moving, IReadOnlyList<SnapTarget> targets, SnapEdges edges, int? baseline, Padding margin) {
    List<SnapLine> lines = [];
    if ((edges & SnapEdges.Left) != 0)
      AddLines(lines, moving.Left, moving, targets, vertical: true);
    if ((edges & SnapEdges.Right) != 0)
      AddLines(lines, moving.Right, moving, targets, vertical: true);
    if ((edges & SnapEdges.Top) != 0)
      AddLines(lines, moving.Top, moving, targets, vertical: false);
    if ((edges & SnapEdges.Bottom) != 0)
      AddLines(lines, moving.Bottom, moving, targets, vertical: false);

    foreach (var target in targets)
      if (target.IsVerticalGuide && ((edges & SnapEdges.Left) != 0 && target.Bounds.Left == moving.Left || (edges & SnapEdges.Right) != 0 && target.Bounds.Left == moving.Right))
        lines.Add(new(true, target.Bounds.Left, Math.Min(target.Bounds.Top, moving.Top), Math.Max(target.Bounds.Bottom, moving.Bottom), SnapLineKind.Guide));
      else if (target.IsHorizontalGuide && ((edges & SnapEdges.Top) != 0 && target.Bounds.Top == moving.Top || (edges & SnapEdges.Bottom) != 0 && target.Bounds.Top == moving.Bottom))
        lines.Add(new(false, target.Bounds.Top, Math.Min(target.Bounds.Left, moving.Left), Math.Max(target.Bounds.Right, moving.Right), SnapLineKind.Guide));

    if (baseline is { } offset)
      AddBaseline(lines, moving.Top + offset, moving, targets);

    AddSpacing(lines, moving, targets, edges, margin);
    return lines;
  }

  private static void AddLines(List<SnapLine> lines, int position, Rectangle moving, IReadOnlyList<SnapTarget> targets, bool vertical) {
    var start = vertical ? moving.Top : moving.Left;
    var end = vertical ? moving.Bottom : moving.Right;
    var aligned = false;
    foreach (var target in targets) {
      if (target.Role == SnapTargetRole.Guide || target.IgnoreEdges)
        continue;

      var t = target.Bounds;
      if (vertical ? t.Left == position || t.Right == position : t.Top == position || t.Bottom == position) {
        aligned = true;
        start = Math.Min(start, vertical ? t.Top : t.Left);
        end = Math.Max(end, vertical ? t.Bottom : t.Right);
      }
    }

    if (aligned)
      lines.Add(new(vertical, position, start, end));
  }

  private static void AddBaseline(List<SnapLine> lines, int y, Rectangle moving, IReadOnlyList<SnapTarget> targets) {
    int start = moving.Left, end = moving.Right;
    var aligned = false;
    foreach (var target in targets)
      if (target.Role == SnapTargetRole.Sibling && target.Baseline == y) {
        aligned = true;
        start = Math.Min(start, target.Bounds.Left);
        end = Math.Max(end, target.Bounds.Right);
      }

    if (aligned)
      lines.Add(new(false, y, start, end, SnapLineKind.Baseline));
  }

  /// <summary>A labelled line across each gap that matches the recommended spacing.</summary>
  private static void AddSpacing(List<SnapLine> lines, Rectangle moving, IReadOnlyList<SnapTarget> targets, SnapEdges edges, Padding margin) {
    var left = (edges & SnapEdges.Left) != 0;
    var right = (edges & SnapEdges.Right) != 0;
    var top = (edges & SnapEdges.Top) != 0;
    var bottom = (edges & SnapEdges.Bottom) != 0;
    var midY = moving.Top + moving.Height / 2;
    var midX = moving.Left + moving.Width / 2;
    foreach (var target in targets) {
      var t = target.Bounds;
      switch (target.Role) {
        case SnapTargetRole.Sibling:
          if (Overlaps(moving, t, vertical: true)) {
            var y = (Math.Max(moving.Top, t.Top) + Math.Min(moving.Bottom, t.Bottom)) / 2;
            if (right && Gap(margin, target.Spacing, true, true) is var g1 and > 0 && t.Left - moving.Right == g1)
              lines.Add(Spacing(false, y, moving.Right, t.Left));
            if (left && Gap(margin, target.Spacing, true, false) is var g2 and > 0 && moving.Left - t.Right == g2)
              lines.Add(Spacing(false, y, t.Right, moving.Left));
          }

          if (Overlaps(moving, t, vertical: false)) {
            var x = (Math.Max(moving.Left, t.Left) + Math.Min(moving.Right, t.Right)) / 2;
            if (bottom && Gap(margin, target.Spacing, false, true) is var g3 and > 0 && t.Top - moving.Bottom == g3)
              lines.Add(Spacing(true, x, moving.Bottom, t.Top));
            if (top && Gap(margin, target.Spacing, false, false) is var g4 and > 0 && moving.Top - t.Bottom == g4)
              lines.Add(Spacing(true, x, t.Bottom, moving.Top));
          }

          break;
        case SnapTargetRole.Container:
          var (l, r) = Inset(margin, target.Spacing, vertical: true);
          var (tp, bt) = Inset(margin, target.Spacing, vertical: false);
          if (left && l > 0 && moving.Left - t.Left == l)
            lines.Add(Spacing(false, midY, t.Left, moving.Left));
          if (right && r > 0 && t.Right - moving.Right == r)
            lines.Add(Spacing(false, midY, moving.Right, t.Right));
          if (top && tp > 0 && moving.Top - t.Top == tp)
            lines.Add(Spacing(true, midX, t.Top, moving.Top));
          if (bottom && bt > 0 && t.Bottom - moving.Bottom == bt)
            lines.Add(Spacing(true, midX, moving.Bottom, t.Bottom));
          break;
      }
    }
  }

  private static SnapLine Spacing(bool vertical, int position, int start, int end)
    => new(vertical, position, start, end, SnapLineKind.Margin, (end - start).ToString(System.Globalization.CultureInfo.InvariantCulture));
}
