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

  private readonly record struct Match(SnapEdges Edge, int Delta, SnapLine Line = default, SnapLine? Pair = null);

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
    Rectangle? before = null, after = null, secondBefore = null, secondAfter = null;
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

      // Keep only the nearest two neighbors on each side. No quadratic scan of sibling pairs.
      if (!gaps || !Overlaps(moving, sibling, horizontal))
        continue;
      if (High(sibling) <= Low(moving)) {
        if (before is null || High(sibling) > High(before.Value))
          (secondBefore, before) = (before, sibling);
        else if (secondBefore is null || High(sibling) > High(secondBefore.Value))
          secondBefore = sibling;
      } else if (Low(sibling) >= High(moving)) {
        if (after is null || Low(sibling) < Low(after.Value))
          (secondAfter, after) = (after, sibling);
        else if (secondAfter is null || Low(sibling) < Low(secondAfter.Value))
          secondAfter = sibling;
      }
    }

    if (before is { } left && after is { } right) {
      var free = Low(right) - High(left) - Length(moving);
      if (free > 0)
        yield return GapMatch(High(left) + free / 2 - Low(moving), left, moving, right);
    }
    if (before is { } b && secondBefore is { } bb && Low(b) > High(bb) && Overlaps(b, bb, horizontal))
      yield return GapMatch(High(b) + Low(b) - High(bb) - Low(moving), bb, b, moving);
    if (after is { } a && secondAfter is { } aa && Low(aa) > High(a) && Overlaps(a, aa, horizontal))
      yield return GapMatch(Low(a) - (Low(aa) - High(a)) - High(moving), moving, a, aa);

    SnapLine Dimension(Rectangle r) => new(!horizontal, End(r) + 3, Low(r), High(r), SnapLineKind.Dimension,
      Length(r).ToString(System.Globalization.CultureInfo.InvariantCulture));

    SnapLine Gap(Rectangle a, Rectangle b)
      => Spacing(!horizontal, (Math.Max(Across(a), Across(b)) + Math.Min(End(a), End(b))) / 2, High(a), Low(b));

    Match GapMatch(int delta, Rectangle first, Rectangle middle, Rectangle last)
      => delta == 0 ? new(leading, 0, Gap(first, middle), Gap(middle, last)) : new(leading, delta);
  }
}
