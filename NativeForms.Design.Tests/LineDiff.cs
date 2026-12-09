namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>A longest-common-subsequence line diff: which lines a write removed and which it added.</summary>
internal sealed record LineDiff(IReadOnlyList<string> Removed, IReadOnlyList<string> Added) {
  public static LineDiff Of(string before, string after) {
    var a = before.Split('\n');
    var b = after.Split('\n');
    var lcs = new int[a.Length + 1, b.Length + 1];
    for (var i = a.Length - 1; i >= 0; --i)
      for (var j = b.Length - 1; j >= 0; --j)
        lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

    List<string> removed = [], added = [];
    int x = 0, y = 0;
    while (x < a.Length && y < b.Length)
      if (a[x] == b[y]) {
        ++x;
        ++y;
      } else if (lcs[x + 1, y] >= lcs[x, y + 1])
        removed.Add(a[x++].TrimEnd('\r'));
      else
        added.Add(b[y++].TrimEnd('\r'));

    while (x < a.Length)
      removed.Add(a[x++].TrimEnd('\r'));
    while (y < b.Length)
      added.Add(b[y++].TrimEnd('\r'));

    return new(removed, added);
  }
}
