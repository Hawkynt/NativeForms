using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class WinFormsCoverage {
  /// <summary>
  /// The coverage ratchet (#467): the summary counts, plus every type that is not fully mapped and every member
  /// that is unsupported or not mapped yet, by name. A row that is absent is mapped (or dropped with a reason).
  /// </summary>
  internal sealed record Baseline(IReadOnlyDictionary<string, int> Counts, IReadOnlyDictionary<string, string> Rows);

  /// <summary>What changed against a committed baseline: rows that got worse, rows that got better, counts that moved.</summary>
  internal sealed record Comparison(IReadOnlyList<string> Worse, IReadOnlyList<string> Better, IReadOnlyList<string> Counts) {
    public bool IsUnchanged => this.Worse.Count == 0 && this.Better.Count == 0 && this.Counts.Count == 0;
  }

  internal const string NotMapped = "not mapped";
  private const string Unsupported = "unsupported";
  internal const string Partial = "partial";

  /// <summary>Measures the table: the types placed on a form, and the own members of every type, bases included.</summary>
  public static Baseline Measure(WinFormsMapping mapping, WinFormsReference reference) {
    var all = mapping.Types.Select(t => Of(t, reference)).ToList();
    var placed = all.Where(c => !c.Type.IsBase).ToList();
    var members = all.SelectMany(c => c.Properties.Concat(c.Events).Select(m => (Type: c.Type.Name, Member: m))).ToList();
    var counts = new SortedDictionary<string, int>(StringComparer.Ordinal) {
      ["types mapped"] = placed.Count(c => c.Status == Status.Mapped),
      ["types partial"] = placed.Count(c => c.Status == Status.Partial),
      ["types unsupported"] = placed.Count(c => c.Status == Status.Unsupported),
      ["members mapped"] = members.Count(m => m.Member.Map?.IsMapped == true),
      ["members dropped"] = members.Count(m => m.Member.Map?.Kind == WinFormsMemberKind.Drop),
      ["members unsupported"] = members.Count(m => m.Member.Map?.Kind == WinFormsMemberKind.Unsupported),
      ["members not mapped"] = members.Count(m => m.Member.Map is null),
    };
    var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var c in placed.Where(c => c.Status != Status.Mapped))
      rows[$"type {c.Type.Name}"] = c.Status == Status.Partial ? Partial : Unsupported;
    foreach (var (type, member) in members)
      if (member.Map is null)
        rows[$"member {type}.{member.Name}"] = NotMapped;
      else if (member.Map.Kind == WinFormsMemberKind.Unsupported)
        rows[$"member {type}.{member.Name}"] = Unsupported;

    return new(counts, rows);
  }

  /// <summary>Compares the table's coverage with the committed baseline, row by row.</summary>
  public static Comparison Compare(Baseline committed, Baseline current) {
    List<string> worse = [], better = [], counts = [];
    foreach (var key in committed.Rows.Keys.Union(current.Rows.Keys).Order(StringComparer.Ordinal)) {
      var was = committed.Rows.GetValueOrDefault(key);
      var now = current.Rows.GetValueOrDefault(key);
      var (from, to) = (Rank(was), Rank(now));
      if (to < from)
        worse.Add($"{key}: {was ?? "mapped"} → {now}");
      else if (to > from)
        better.Add($"{key}: {was} → {now ?? "mapped"}");
    }

    foreach (var key in committed.Counts.Keys.Union(current.Counts.Keys).Order(StringComparer.Ordinal))
      if (committed.Counts.GetValueOrDefault(key) != current.Counts.GetValueOrDefault(key))
        counts.Add($"{key}: {committed.Counts.GetValueOrDefault(key)} → {current.Counts.GetValueOrDefault(key)}");

    return new(worse, better, counts);
  }

  /// <summary>Higher is better: not mapped, then unsupported, then partial, then mapped (no row).</summary>
  private static int Rank(string? state) => state switch {
    NotMapped => 0,
    Unsupported => 1,
    Partial => 2,
    null => 3,
    _ => throw new FormatException($"Unknown coverage state '{state}'."),
  };

  public static string Write(Baseline baseline) => Write(baseline, """
      # The WinForms import coverage ratchet (#467), checked by WinFormsMappingTests.
      # A row that gets worse fails the test; one that gets better asks for this file to be rewritten with
      # NATIVEFORMS_REGENERATE_DOCS=1, which never writes a regression. Rows not listed are mapped.

      """);

  /// <summary>Writes a baseline below <paramref name="header"/>.</summary>
  public static string Write(Baseline baseline, string header) {
    var text = new StringBuilder(header);
    foreach (var (key, value) in baseline.Counts)
      text.Append(CultureInfo.InvariantCulture, $"{key}: {value}\n");
    text.Append('\n');
    foreach (var (key, value) in baseline.Rows)
      text.Append(CultureInfo.InvariantCulture, $"{key}: {value}\n");
    return text.ToString();
  }

  public static Baseline Read(string text) {
    var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
    var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var raw in text.ReplaceLineEndings("\n").Split('\n')) {
      var line = raw.Trim();
      if (line.Length == 0 || line.StartsWith('#'))
        continue;

      var colon = line.LastIndexOf(": ", StringComparison.Ordinal);
      if (colon < 0)
        throw new FormatException($"Not a baseline line: '{line}'.");

      var (key, value) = (line[..colon], line[(colon + 2)..]);
      if (key.StartsWith("type ", StringComparison.Ordinal) || key.StartsWith("member ", StringComparison.Ordinal)) {
        _ = Rank(value);
        rows[key] = value;
      } else
        counts[key] = int.Parse(value, CultureInfo.InvariantCulture);
    }

    return new(counts, rows);
  }
}
