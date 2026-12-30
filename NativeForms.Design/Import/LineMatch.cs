namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Which line of one version of a file each line of another version is (#620): the shortest edit script of
/// E. W. Myers, "An O(ND) Difference Algorithm and Its Variations" (Algorithmica 1, 1986), over whole lines.
/// A line both versions keep maps to itself; a changed line maps to the line it replaced, or to the nearest kept
/// line before it. Cost grows with the number of changed lines, not with the square of the file.
/// </summary>
internal static class LineMatch {
  /// <summary>For each line of <paramref name="after"/>, the 0-based line of <paramref name="before"/> it is, and the other way round.</summary>
  internal static (int[] AfterToBefore, int[] BeforeToAfter) Map(IReadOnlyList<string> before, IReadOnlyList<string> after) {
    var toBefore = new int[after.Count];
    var toAfter = new int[before.Count];
    // The common head and tail need no search.
    var head = 0;
    while (head < before.Count && head < after.Count && before[head] == after[head])
      ++head;
    var tail = 0;
    while (tail < before.Count - head && tail < after.Count - head && before[before.Count - 1 - tail] == after[after.Count - 1 - tail])
      ++tail;
    for (var i = 0; i < head; ++i)
      toBefore[i] = toAfter[i] = i;
    for (var i = 1; i <= tail; ++i) {
      toBefore[after.Count - i] = before.Count - i;
      toAfter[before.Count - i] = after.Count - i;
    }

    var n = before.Count - head - tail;
    var m = after.Count - head - tail;
    if (Script(before, after, head, n, m) is not { } script) {
      // Too different to search: spread the middle evenly.
      for (var i = 0; i < m; ++i)
        toBefore[head + i] = head + (n == 0 ? -1 : (int)((long)i * n / m));
      for (var i = 0; i < n; ++i)
        toAfter[head + i] = head + (m == 0 ? -1 : (int)((long)i * m / n));
      for (var i = head; i < head + Math.Max(n, m); ++i) {
        if (i < toBefore.Length)
          toBefore[i] = Math.Max(0, toBefore[i]);
        if (i < toAfter.Length)
          toAfter[i] = Math.Max(0, toAfter[i]);
      }
      return (toBefore, toAfter);
    }
    var x = 0;
    var y = 0;
    foreach (var (kept, removed, added) in script) {
      for (var k = 0; k < removed; ++k)
        toAfter[head + x + k] = Math.Clamp(head + y + Math.Min(k, Math.Max(added - 1, 0)) - (added == 0 ? 1 : 0), 0, Math.Max(after.Count - 1, 0));
      for (var k = 0; k < added; ++k)
        toBefore[head + y + k] = Math.Clamp(head + x + Math.Min(k, Math.Max(removed - 1, 0)) - (removed == 0 ? 1 : 0), 0, Math.Max(before.Count - 1, 0));
      x += removed;
      y += added;
      for (var k = 0; k < kept; ++k) {
        toBefore[head + y + k] = head + x + k;
        toAfter[head + x + k] = head + y + k;
      }
      x += kept;
      y += kept;
    }
    return (toBefore, toAfter);
  }

  /// <summary>The most changed lines searched for; past it, the search would cost more than the result is worth.</summary>
  private const int MostEdits = 2000;

  /// <summary>
  /// The edit script of the middle part as runs: lines removed, lines added, then lines kept. Myers' greedy forward
  /// search, keeping each round's furthest reaching paths to walk the script back.
  /// </summary>
  /// <returns>The runs, or <see langword="null"/> when more than <see cref="MostEdits"/> lines changed.</returns>
  private static List<(int Kept, int Removed, int Added)>? Script(IReadOnlyList<string> a, IReadOnlyList<string> b, int offset, int n, int m) {
    var max = n + m;
    var v = new int[2 * max + 2];
    var trace = new List<int[]>();
    var done = max == 0;
    for (var d = 0; d <= max && !done; ++d) {
      if (d > MostEdits)
        return null;
      // Round d reads only the diagonals -d to d of the round before: keep just those.
      trace.Add(v[(max - d)..(max + d + 1)]);
      for (var k = -d; k <= d; k += 2) {
        var x = k == -d || k != d && v[max + k - 1] < v[max + k + 1] ? v[max + k + 1] : v[max + k - 1] + 1;
        var y = x - k;
        while (x < n && y < m && a[offset + x] == b[offset + y]) {
          ++x;
          ++y;
        }
        v[max + k] = x;
        if (x >= n && y >= m) {
          done = true;
          break;
        }
      }
    }

    // Walk back from the end: each round is one removal or addition after a run of kept lines.
    var steps = new List<(int Kept, bool Removal)>();
    int cx = n, cy = m;
    for (var d = trace.Count - 1; d > 0; --d) {
      var round = trace[d];
      var k = cx - cy;
      var previous = k == -d || k != d && round[d + k - 1] < round[d + k + 1] ? k + 1 : k - 1;
      var px = round[d + previous];
      var py = px - previous;
      var startX = previous == k + 1 ? px : px + 1;
      steps.Add((cx - startX, previous == k - 1));
      cx = px;
      cy = py;
    }

    var runs = new List<(int Kept, int Removed, int Added)>();
    if (cx > 0)
      runs.Add((cx, 0, 0));
    for (var i = steps.Count - 1; i >= 0; --i) {
      var (kept, removal) = steps[i];
      if (runs.Count > 0 && runs[^1].Kept == 0)
        runs[^1] = (0, runs[^1].Removed + (removal ? 1 : 0), runs[^1].Added + (removal ? 0 : 1));
      else
        runs.Add((0, removal ? 1 : 0, removal ? 0 : 1));
      if (kept > 0)
        runs[^1] = (kept, runs[^1].Removed, runs[^1].Added);
    }
    return runs;
  }
}
