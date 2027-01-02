using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>What a command would change in one file: both texts and their unified diff.</summary>
/// <param name="File">The file's name (<c>MyForm.Designer.cs</c>).</param>
/// <param name="Before">The text now; <see langword="null"/> when the file does not exist yet.</param>
/// <param name="After">The text afterwards; <see langword="null"/> when the file will not exist.</param>
/// <param name="Diff">The unified diff (<c>--- a/…</c>, <c>+++ b/…</c>, <c>@@ … @@</c> hunks with three lines of context).</param>
/// <param name="RemovedLines">How many lines go.</param>
/// <param name="AddedLines">How many lines come.</param>
public sealed record DesignerFileDiff(string File, string? Before, string? After, string Diff, int RemovedLines, int AddedLines);

/// <summary>A line diff (longest common subsequence) written as a unified diff, for command previews.</summary>
public static class TextDiff {
  /// <summary>How many unchanged lines frame each hunk.</summary>
  public const int Context = 3;

  /// <summary>Compares two versions of a file.</summary>
  /// <param name="file">The file name for the diff header.</param>
  /// <param name="before">The text now, or <see langword="null"/> when the file does not exist.</param>
  /// <param name="after">The text afterwards, or <see langword="null"/> when it will not exist.</param>
  /// <returns>The diff; its <see cref="DesignerFileDiff.Diff"/> is empty when the texts are equal.</returns>
  public static DesignerFileDiff Compare(string file, string? before, string? after) {
    ArgumentNullException.ThrowIfNull(file);
    if (string.Equals(before, after, StringComparison.Ordinal))
      return new(file, before, after, string.Empty, 0, 0);

    var a = Lines(before);
    var b = Lines(after);
    var ops = Script(a, b);
    var removed = ops.Count(o => o.Kind == '-');
    var added = ops.Count(o => o.Kind == '+');

    var text = new StringBuilder();
    text.Append("--- ").Append(before is null ? "/dev/null" : "a/" + file).Append('\n');
    text.Append("+++ ").Append(after is null ? "/dev/null" : "b/" + file).Append('\n');
    for (var i = 0; i < ops.Count;) {
      if (ops[i].Kind == ' ') {
        ++i;
        continue;
      }

      // A hunk runs from Context lines before the first change to Context lines after the last change
      // that is no more than 2 * Context unchanged lines away from the next one.
      var start = Math.Max(0, i - Context);
      var end = i;
      while (true) {
        while (end < ops.Count && ops[end].Kind != ' ')
          ++end;

        var next = end;
        while (next < ops.Count && ops[next].Kind == ' ')
          ++next;

        if (next < ops.Count && next - end <= 2 * Context) {
          end = next;
          continue;
        }

        end = Math.Min(ops.Count, end + Context);
        break;
      }

      var oldStart = ops[start].OldLine;
      var newStart = ops[start].NewLine;
      var oldCount = 0;
      var newCount = 0;
      for (var k = start; k < end; ++k) {
        if (ops[k].Kind != '+')
          ++oldCount;
        if (ops[k].Kind != '-')
          ++newCount;
      }

      text.Append("@@ -").Append(Range(oldStart, oldCount)).Append(" +").Append(Range(newStart, newCount)).Append(" @@\n");
      for (var k = start; k < end; ++k)
        text.Append(ops[k].Kind).Append(ops[k].Text).Append('\n');

      i = end;
    }

    return new(file, before, after, text.ToString(), removed, added);
  }

  private static string Range(int start, int count) {
    // Unified diff numbers lines from 1; an empty range names the line before it.
    var first = count == 0 ? start : start + 1;
    return count == 1 ? first.ToString(CultureInfo.InvariantCulture) : $"{first.ToString(CultureInfo.InvariantCulture)},{count.ToString(CultureInfo.InvariantCulture)}";
  }

  private static string[] Lines(string? text) {
    if (string.IsNullOrEmpty(text))
      return [];

    var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    return text.EndsWith('\n') ? lines[..^1] : lines;
  }

  private readonly record struct Op(char Kind, string Text, int OldLine, int NewLine);

  private static List<Op> Script(string[] a, string[] b) {
    // Common head and tail are trimmed first, so a one-line edit in a long file costs no quadratic table.
    var head = 0;
    while (head < a.Length && head < b.Length && a[head] == b[head])
      ++head;

    var tail = 0;
    while (tail < a.Length - head && tail < b.Length - head && a[^(tail + 1)] == b[^(tail + 1)])
      ++tail;

    var n = a.Length - head - tail;
    var m = b.Length - head - tail;
    var lcs = new int[n + 1, m + 1];
    for (var i = n - 1; i >= 0; --i)
      for (var j = m - 1; j >= 0; --j)
        lcs[i, j] = a[head + i] == b[head + j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

    List<Op> ops = [];
    for (var k = 0; k < head; ++k)
      ops.Add(new(' ', a[k], k, k));

    int x = 0, y = 0;
    while (x < n || y < m)
      if (x < n && y < m && a[head + x] == b[head + y]) {
        ops.Add(new(' ', a[head + x], head + x, head + y));
        ++x;
        ++y;
      } else if (y >= m || x < n && lcs[x + 1, y] >= lcs[x, y + 1]) {
        ops.Add(new('-', a[head + x], head + x, head + y));
        ++x;
      } else {
        ops.Add(new('+', b[head + y], head + x, head + y));
        ++y;
      }

    for (var k = 0; k < tail; ++k)
      ops.Add(new(' ', a[a.Length - tail + k], a.Length - tail + k, b.Length - tail + k));

    return ops;
  }
}
