using System.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>Independent magnetic targets for the design surface.</summary>
[Flags]
public enum SnapFeatures {
  /// <summary>No edge, guide or smart targets. Baselines and margins have separate switches.</summary>
  None = 0,
  /// <summary>Parent edges.</summary>
  ContainerEdges = 1,
  /// <summary>Sibling edges.</summary>
  ControlEdges = 2,
  /// <summary>Ruler guides.</summary>
  Guides = 4,
  /// <summary>Horizontal and vertical sibling centres.</summary>
  Centers = 8,
  /// <summary>Sibling widths and heights while resizing.</summary>
  Dimensions = 16,
  /// <summary>Actual gaps in the same row or column.</summary>
  EqualGaps = 32,
  /// <summary>Edge and ruler targets.</summary>
  Basic = ContainerEdges | ControlEdges | Guides,
  /// <summary>All magnetic targets.</summary>
  All = Basic | Centers | Dimensions | EqualGaps,
}

public static partial class SnapEngine {
  // A measurement runs along the movement axis. An alignment line runs across it.
  internal static bool MatchesAxis(this SnapLine line, bool horizontal)
    => line.Kind is SnapLineKind.Margin or SnapLineKind.Dimension ? line.Vertical != horizontal : line.Vertical == horizontal;

  private readonly record struct Match(SnapEdges Edge, int Delta, SnapLine Line = default, SnapLine? Pair = null, List<SnapLine>? Chain = null);

  private static void AddSmartLines(List<SnapLine> lines, Rectangle moving, IReadOnlyList<SnapTarget> targets, SnapEdges edges, SnapFeatures features) {
    if ((features & ~SnapFeatures.Basic) == 0)
      return;

    foreach (var horizontal in (ReadOnlySpan<bool>)[true, false]) {
      var active = edges & (horizontal ? SnapEdges.Left | SnapEdges.Right : SnapEdges.Top | SnapEdges.Bottom);
      if (active == SnapEdges.None)
        continue;
      var aligned = lines.Any(line => line.Vertical == horizontal && line.Kind is SnapLineKind.Edge or SnapLineKind.Baseline);
      foreach (var match in SmartMatches(moving, targets, active, horizontal, features)) {
        if (match.Delta != 0 || (aligned && match.Line.Kind == SnapLineKind.Center))
          continue;
        if (!lines.Contains(match.Line))
          lines.Add(match.Line);
        if (match.Pair is { } pair && !lines.Contains(pair))
          lines.Add(pair);
        if (match.Chain is { } chain)
          foreach (var link in chain)
            if (!lines.Contains(link))
              lines.Add(link);
      }
    }
  }

  private static IEnumerable<Match> SmartMatches(Rectangle moving, IReadOnlyList<SnapTarget> targets, SnapEdges active, bool horizontal, SnapFeatures features) {
    var leading = horizontal ? SnapEdges.Left : SnapEdges.Top;
    var trailing = horizontal ? SnapEdges.Right : SnapEdges.Bottom;
    var move = active == (leading | trailing);
    int Low(Rectangle r) => horizontal ? r.Left : r.Top;
    int High(Rectangle r) => horizontal ? r.Right : r.Bottom;
    int Length(Rectangle r) => horizontal ? r.Width : r.Height;
    int Across(Rectangle r) => horizontal ? r.Top : r.Left;
    int End(Rectangle r) => horizontal ? r.Bottom : r.Right;
    int Middle(Rectangle r) => Low(r) + Length(r) / 2;
    var gaps = move && (features & SnapFeatures.EqualGaps) != 0;
    Rectangle? before = null, after = null;
    // The siblings in the moving control's row (or column), for the gaps it can repeat.
    List<Rectangle>? row = gaps ? [] : null;
    foreach (var target in targets) {
      if (target.Role != SnapTargetRole.Sibling)
        continue;
      var sibling = target.Bounds;
      if (move && (features & SnapFeatures.Centers) != 0) {
        var delta = Middle(sibling) - Middle(moving);
        yield return new(leading, delta, new(horizontal, Middle(sibling), Math.Min(Across(sibling), Across(moving)), Math.Max(End(sibling), End(moving)), SnapLineKind.Center));
      }

      if (!move && (features & SnapFeatures.Dimensions) != 0 && Length(sibling) > 0) {
        var delta = (Length(sibling) - Length(moving)) * (active == leading ? -1 : 1);
        yield return delta == 0 ? new(active, 0, Dimension(moving), Dimension(sibling)) : new(active, delta);
      }

      if (!gaps || !Overlaps(moving, sibling, horizontal))
        continue;
      row!.Add(sibling);
      if (High(sibling) <= Low(moving)) {
        if (before is null || High(sibling) > High(before.Value))
          before = sibling;
      } else if (Low(sibling) >= High(moving) && (after is null || Low(sibling) < Low(after.Value)))
        after = sibling;
    }

    if (!gaps)
      yield break;

    // Ordered along the axis: the chain of equal gaps walks it from one end.
    row!.Sort((x, y) => Low(x).CompareTo(Low(y)));
    if (before is { } left && after is { } right) {
      var free = Low(right) - High(left) - Length(moving);
      if (free > 0)
        yield return GapMatch(High(left) + free / 2 - Low(moving), free / 2);
    }

    // Every gap between neighbours of the row is one the moving control can repeat beside its own
    // nearest neighbour, as presentation tools offer it: not only the pair next to it.
    for (var i = 1; i < row.Count; ++i) {
      if (!Neighbours(row[i - 1], row[i]))
        continue;
      var gap = Low(row[i]) - High(row[i - 1]);
      if (before is { } b)
        yield return GapMatch(High(b) + gap - Low(moving), gap);
      if (after is { } a)
        yield return GapMatch(Low(a) - gap - High(moving), gap);
    }

    SnapLine Dimension(Rectangle r) => new(!horizontal, End(r) + 3, Low(r), High(r), SnapLineKind.Dimension,
      Length(r).ToString(System.Globalization.CultureInfo.InvariantCulture));

    SnapLine Gap(Rectangle a, Rectangle b)
      => Spacing(!horizontal, (Math.Max(Across(a), Across(b)) + Math.Min(End(a), End(b))) / 2, High(a), Low(b));

    // Apart along the axis and side by side across it.
    bool Neighbours(Rectangle a, Rectangle b) => Low(b) > High(a) && Overlaps(a, b, horizontal);

    // Only a match that holds already draws: then every neighbouring pair of the row, the moving
    // control included, that keeps the same gap gets its arrow.
    Match GapMatch(int delta, int gap) {
      if (delta != 0)
        return new(leading, delta);

      var chain = new List<SnapLine>();
      var previous = (Rectangle?)null;
      var placed = false;
      foreach (var current in row!) {
        if (!placed && Low(moving) <= Low(current)) {
          Link(moving);
          placed = true;
        }

        Link(current);
      }

      if (!placed)
        Link(moving);
      return chain.Count == 0 ? new(leading, delta) : new(leading, 0, chain[0], Chain: chain);

      void Link(Rectangle next) {
        if (previous is { } last && Neighbours(last, next) && Low(next) - High(last) == gap)
          chain.Add(Gap(last, next));
        previous = next;
      }
    }
  }
}
