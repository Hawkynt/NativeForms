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

/// <summary>A snap line the surface shows while an edge is aligned with another.</summary>
/// <param name="Vertical">Whether the line is vertical (aligned left/right edges) rather than horizontal.</param>
/// <param name="Position">Its x (vertical) or y (horizontal) coordinate.</param>
/// <param name="Start">Where it starts along its own axis.</param>
/// <param name="End">Where it ends along its own axis.</param>
public readonly record struct SnapLine(bool Vertical, int Position, int Start, int End);

/// <summary>The result of snapping: the adjusted bounds and the lines to show.</summary>
/// <param name="Bounds">The bounds after snapping.</param>
/// <param name="Lines">The alignment lines of the snapped edges; empty when nothing aligns.</param>
public readonly record struct SnapResult(Rectangle Bounds, IReadOnlyList<SnapLine> Lines);

/// <summary>
/// Snap lines: pulls the moving edges of a rectangle onto the edges of other rectangles (siblings and
/// the parent's client area) when they come within a threshold, and reports the lines to draw.
/// </summary>
public static class SnapEngine {
  /// <summary>The default pull distance in pixels: an edge snaps when it is this close or closer.</summary>
  public const int DefaultThreshold = 4;

  /// <summary>Snaps the given edges of <paramref name="moving"/> to the edges of <paramref name="targets"/>.</summary>
  /// <param name="moving">The rectangle being moved or resized.</param>
  /// <param name="targets">The rectangles it may align with, in the same coordinates.</param>
  /// <param name="edges">The edges that move: <see cref="SnapEdges.All"/> to move, a grip's edges to resize.</param>
  /// <param name="threshold">The pull distance; 0 or less only reports exact alignments.</param>
  public static SnapResult Snap(Rectangle moving, IReadOnlyList<Rectangle> targets, SnapEdges edges, int threshold = DefaultThreshold) {
    ArgumentNullException.ThrowIfNull(targets);
    var resize = edges != SnapEdges.All;
    var dx = Best(moving.Left, moving.Right, edges & (SnapEdges.Left | SnapEdges.Right), targets, vertical: true, threshold);
    var dy = Best(moving.Top, moving.Bottom, edges & (SnapEdges.Top | SnapEdges.Bottom), targets, vertical: false, threshold);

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
    return new(snapped, Lines(snapped, targets, edges));
  }

  /// <summary>The smallest pull (edge, delta) within the threshold, the left/top edge winning a tie.</summary>
  private static (SnapEdges Edge, int Delta)? Best(int low, int high, SnapEdges active, IReadOnlyList<Rectangle> targets, bool vertical, int threshold) {
    (SnapEdges Edge, int Delta)? best = null;
    var lowEdge = vertical ? SnapEdges.Left : SnapEdges.Top;
    var highEdge = vertical ? SnapEdges.Right : SnapEdges.Bottom;
    foreach (var target in targets) {
      var a = vertical ? target.Left : target.Top;
      var b = vertical ? target.Right : target.Bottom;
      if ((active & lowEdge) != 0) {
        Consider(lowEdge, a - low);
        Consider(lowEdge, b - low);
      }

      if ((active & highEdge) != 0) {
        Consider(highEdge, a - high);
        Consider(highEdge, b - high);
      }
    }

    return best;

    void Consider(SnapEdges edge, int delta) {
      if (Math.Abs(delta) > Math.Max(0, threshold))
        return;
      if (best is not { } current || Math.Abs(delta) < Math.Abs(current.Delta))
        best = (edge, delta);
    }
  }

  /// <summary>One line per aligned coordinate, spanning the moving rectangle and every target aligned there.</summary>
  private static List<SnapLine> Lines(Rectangle moving, IReadOnlyList<Rectangle> targets, SnapEdges edges) {
    List<SnapLine> lines = [];
    if ((edges & SnapEdges.Left) != 0)
      AddLines(lines, moving.Left, moving, targets, vertical: true);
    if ((edges & SnapEdges.Right) != 0)
      AddLines(lines, moving.Right, moving, targets, vertical: true);
    if ((edges & SnapEdges.Top) != 0)
      AddLines(lines, moving.Top, moving, targets, vertical: false);
    if ((edges & SnapEdges.Bottom) != 0)
      AddLines(lines, moving.Bottom, moving, targets, vertical: false);

    return lines;
  }

  private static void AddLines(List<SnapLine> lines, int position, Rectangle moving, IReadOnlyList<Rectangle> targets, bool vertical) {
    var start = vertical ? moving.Top : moving.Left;
    var end = vertical ? moving.Bottom : moving.Right;
    var aligned = false;
    foreach (var t in targets)
      if (vertical ? t.Left == position || t.Right == position : t.Top == position || t.Bottom == position) {
        aligned = true;
        start = Math.Min(start, vertical ? t.Top : t.Left);
        end = Math.Max(end, vertical ? t.Bottom : t.Right);
      }

    if (aligned)
      lines.Add(new(vertical, position, start, end));
  }
}
