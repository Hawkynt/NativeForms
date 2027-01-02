namespace Hawkynt.NativeForms.Designer;

/// <summary>A place where both sides changed the same lines of the common base differently.</summary>
/// <param name="OursLine">The first conflicting line in our text, 1-based.</param>
/// <param name="Ours">Our lines there (may be empty: we deleted them).</param>
/// <param name="BaseLine">The first line of the base they both changed, 1-based.</param>
/// <param name="Base">The base's lines there.</param>
/// <param name="TheirsLine">The first conflicting line in their text, 1-based.</param>
/// <param name="Theirs">Their lines there.</param>
internal sealed record MergeConflict(int OursLine, IReadOnlyList<string> Ours, int BaseLine, IReadOnlyList<string> Base, int TheirsLine, IReadOnlyList<string> Theirs) {
  /// <summary>Where the conflict is, for a message: <c>lines 12-13 here, line 12 on disk</c>.</summary>
  public string Describe() => $"{Lines(this.OursLine, this.Ours.Count)} here, {Lines(this.TheirsLine, this.Theirs.Count)} on disk";

  private static string Lines(int first, int count) => count switch {
    0 => $"deleted before line {first}",
    1 => $"line {first}",
    _ => $"lines {first}-{first + count - 1}",
  };
}

/// <summary>The outcome of <see cref="ThreeWayMerge.Merge"/>.</summary>
/// <param name="Text">The merged text, or <see langword="null"/> when there are conflicts.</param>
/// <param name="Conflicts">The conflicts; empty for a clean merge.</param>
internal sealed record MergeResult(string? Text, IReadOnlyList<MergeConflict> Conflicts) {
  /// <summary>Whether both sides' changes combined without a conflict.</summary>
  public bool IsClean => this.Conflicts.Count == 0;
}

/// <summary>
/// A line-based three-way merge (diff3): two texts derived independently from a common base are combined,
/// taking every change that only one side made; lines both sides changed differently are conflicts.
/// Lines keep their own line endings, so the merged text has exactly the bytes of the sides it came from.
/// </summary>
/// <remarks>
/// Converted from node-diff3 (MIT; Bryan Housel, from Synchrotron by Tony Garnock-Jones and LShift), see
/// THIRD-PARTY-NOTICE.node-diff3.txt: the Hunt–McIlroy longest common subsequence, its mismatch indices,
/// and the merge regions of Khanna, Kunal and Pierce, "A Formal Investigation of Diff3" (FSTTCS 2007).
/// A change both sides made identically is no conflict.
/// </remarks>
internal static class ThreeWayMerge {
  /// <summary>Merges <paramref name="ours"/> and <paramref name="theirs"/>, both derived from <paramref name="base"/>.</summary>
  public static MergeResult Merge(string @base, string ours, string theirs) {
    ArgumentNullException.ThrowIfNull(@base);
    ArgumentNullException.ThrowIfNull(ours);
    ArgumentNullException.ThrowIfNull(theirs);
    if (ours == theirs || theirs == @base)
      return new(ours, []);
    if (ours == @base)
      return new(theirs, []);

    var o = SplitLines(@base);
    var a = SplitLines(ours);
    var b = SplitLines(theirs);
    var merged = new System.Text.StringBuilder(Math.Max(ours.Length, theirs.Length));
    List<MergeConflict> conflicts = [];
    foreach (var region in MergeRegions(a, o, b)) {
      if (region.Stable) {
        var source = region.Buffer switch { 'a' => a, 'b' => b, _ => o };
        for (var i = 0; i < region.Length; ++i)
          merged.Append(source[region.Start + i]);
        continue;
      }

      var oursPart = a.GetRange(region.AStart, region.ALength);
      var theirsPart = b.GetRange(region.BStart, region.BLength);
      if (oursPart.SequenceEqual(theirsPart, StringComparer.Ordinal)) {
        foreach (var line in oursPart)
          merged.Append(line);
        continue;
      }

      conflicts.Add(new(
        region.AStart + 1, [.. oursPart.Select(TrimEnd)],
        region.OStart + 1, [.. o.GetRange(region.OStart, region.OLength).Select(TrimEnd)],
        region.BStart + 1, [.. theirsPart.Select(TrimEnd)]));
    }

    return conflicts.Count == 0 ? new(merged.ToString(), []) : new(null, conflicts);
  }

  /// <summary>Splits a text into lines that keep their terminators; the last one may have none.</summary>
  internal static List<string> SplitLines(string text) {
    List<string> lines = [];
    var start = 0;
    while (start < text.Length) {
      var lf = text.IndexOf('\n', start);
      var end = lf < 0 ? text.Length : lf + 1;
      lines.Add(text[start..end]);
      start = end;
    }

    return lines;
  }

  private static string TrimEnd(string line) => line.TrimEnd('\r', '\n');

  /// <summary>One link of a common subsequence: matching indices in both buffers and the link before it.</summary>
  private sealed record Candidate(int Index1, int Index2, Candidate? Chain);

  /// <summary>Hunt and McIlroy's longest common subsequence; the result is a chain from its last match back to a sentinel.</summary>
  private static Candidate LongestCommonSubsequence(List<string> buffer1, List<string> buffer2) {
    var classes = new Dictionary<string, List<int>>(StringComparer.Ordinal);
    for (var j = 0; j < buffer2.Count; ++j)
      if (classes.TryGetValue(buffer2[j], out var indices))
        indices.Add(j);
      else
        classes[buffer2[j]] = [j];

    List<Candidate> candidates = [new(-1, -1, null)];
    for (var i = 0; i < buffer1.Count; ++i) {
      if (!classes.TryGetValue(buffer1[i], out var indices))
        continue;

      var r = 0;
      var c = candidates[0];
      foreach (var j in indices) {
        int s;
        for (s = r; s < candidates.Count; ++s)
          if (candidates[s].Index2 < j && (s == candidates.Count - 1 || candidates[s + 1].Index2 > j))
            break;

        if (s >= candidates.Count)
          continue;

        var next = new Candidate(i, j, candidates[s]);
        if (r == candidates.Count)
          candidates.Add(c);
        else
          candidates[r] = c;

        r = s + 1;
        c = next;
        if (r == candidates.Count)
          break;
      }

      if (r == candidates.Count)
        candidates.Add(c);
      else
        candidates[r] = c;
    }

    return candidates[^1];
  }

  /// <summary>A run of <paramref name="Length1"/> lines at <paramref name="Start1"/> replaced by <paramref name="Length2"/> lines at <paramref name="Start2"/>.</summary>
  private readonly record struct Mismatch(int Start1, int Length1, int Start2, int Length2);

  /// <summary>The runs where the buffers differ, in order.</summary>
  private static List<Mismatch> DiffIndices(List<string> buffer1, List<string> buffer2) {
    List<Mismatch> result = [];
    var tail1 = buffer1.Count;
    var tail2 = buffer2.Count;
    for (var candidate = LongestCommonSubsequence(buffer1, buffer2); candidate is not null; candidate = candidate.Chain) {
      var length1 = tail1 - candidate.Index1 - 1;
      var length2 = tail2 - candidate.Index2 - 1;
      tail1 = candidate.Index1;
      tail2 = candidate.Index2;
      if (length1 != 0 || length2 != 0)
        result.Add(new(tail1 + 1, length1, tail2 + 1, length2));
    }

    result.Reverse();
    return result;
  }

  /// <summary>A stable run taken from one buffer (<c>o</c>, <c>a</c> or <c>b</c>), or an unstable region where both sides changed the base.</summary>
  private readonly record struct Region(bool Stable, char Buffer, int Start, int Length, int AStart, int ALength, int OStart, int OLength, int BStart, int BLength);

  private readonly record struct Hunk(char Side, int OStart, int OLength, int SideStart, int SideLength);

  private static List<Region> MergeRegions(List<string> a, List<string> o, List<string> b) {
    List<Hunk> hunks = [
      .. DiffIndices(o, a).Select(m => new Hunk('a', m.Start1, m.Length1, m.Start2, m.Length2)),
      .. DiffIndices(o, b).Select(m => new Hunk('b', m.Start1, m.Length1, m.Start2, m.Length2)),
    ];
    // Stable, so at one base position a's hunk comes before b's, as with the original's sort.
    hunks = [.. hunks.OrderBy(h => h.OStart)];

    List<Region> results = [];
    var current = 0;
    void AdvanceTo(int end) {
      if (end <= current)
        return;

      results.Add(new(true, 'o', current, end - current, 0, 0, 0, 0, 0, 0));
      current = end;
    }

    var index = 0;
    while (index < hunks.Count) {
      var first = hunks[index++];
      var regionStart = first.OStart;
      var regionEnd = first.OStart + first.OLength;
      List<Hunk> region = [first];
      AdvanceTo(regionStart);

      while (index < hunks.Count && hunks[index].OStart <= regionEnd) {
        var next = hunks[index++];
        regionEnd = Math.Max(regionEnd, next.OStart + next.OLength);
        region.Add(next);
      }

      if (region.Count == 1) {
        // Only one side touched this stretch of the base: take its lines.
        if (first.SideLength > 0)
          results.Add(new(true, first.Side, first.SideStart, first.SideLength, 0, 0, 0, 0, 0, 0));
      } else {
        // Both sides changed it: widen each side's span to the whole region of the base.
        int[] boundsA = [a.Count, -1, o.Count, -1];
        int[] boundsB = [b.Count, -1, o.Count, -1];
        foreach (var h in region) {
          var bounds = h.Side == 'a' ? boundsA : boundsB;
          bounds[0] = Math.Min(h.SideStart, bounds[0]);
          bounds[1] = Math.Max(h.SideStart + h.SideLength, bounds[1]);
          bounds[2] = Math.Min(h.OStart, bounds[2]);
          bounds[3] = Math.Max(h.OStart + h.OLength, bounds[3]);
        }

        var aStart = boundsA[0] + (regionStart - boundsA[2]);
        var aEnd = boundsA[1] + (regionEnd - boundsA[3]);
        var bStart = boundsB[0] + (regionStart - boundsB[2]);
        var bEnd = boundsB[1] + (regionEnd - boundsB[3]);
        results.Add(new(false, ' ', 0, 0, aStart, aEnd - aStart, regionStart, regionEnd - regionStart, bStart, bEnd - bStart));
      }

      current = regionEnd;
    }

    AdvanceTo(o.Count);
    return results;
  }
}
