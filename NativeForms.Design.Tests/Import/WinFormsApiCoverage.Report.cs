using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class WinFormsApiCoverage {
  /// <summary>How often the corpus uses one key, and in which samples.</summary>
  internal sealed record Use(int Count, IReadOnlyCollection<string> Samples) {
    public static readonly Use None = new(0, []);
  }

  /// <summary>
  /// The corpus uses in the baselines (one file per sample): every <c>Entry | api | Key | count</c> row, summed over the
  /// samples.
  /// </summary>
  internal static IReadOnlyDictionary<string, Use> Uses(IReadOnlyDictionary<string, string[]> baselines) {
    var counts = new Dictionary<string, (int Count, SortedSet<string> Samples)>(StringComparer.Ordinal);
    foreach (var (sample, rows) in baselines)
      foreach (var row in rows) {
        var fields = row.Split(" | ");
        if (fields is not [_, "api", var key, var count] || !int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
          continue;

        Add(counts, key, n, [sample]);
      }

    return Freeze(counts);
  }

  /// <summary>The key under which <see cref="Weigh"/> sums the uses of missing members that are mapped through a derived type.</summary>
  internal const string ThroughDerived = "(through a derived type)";

  /// <summary>The key under which <see cref="Weigh"/> sums the uses of properties that are rewritten with the method called on them.</summary>
  internal const string ThroughCall = "(through a rewritten call)";

  /// <summary>
  /// The uses of each row. An assignment is a use of the member as well (counted under its name) and also a use of the
  /// member's assignment row, where NativeForms has the member read-only; where it has no such row, the member's own
  /// count holds it already. A use of a missing member through a derived type whose counterpart has it
  /// (<see cref="Row.On"/>) is mapped: it moves to <see cref="ThroughDerived"/>; one of a property a mapping row rewrites
  /// with the method called on it (<see cref="Row.Then"/>) moves to <see cref="ThroughCall"/>. Uses of keys without a row are under
  /// <see cref="string.Empty"/>.
  /// </summary>
  internal static IReadOnlyDictionary<string, Use> Weigh(IEnumerable<Row> rows, IReadOnlyDictionary<string, Use> uses) {
    var byKey = rows.ToDictionary(static r => r.Key, StringComparer.Ordinal);
    var counts = new Dictionary<string, (int Count, SortedSet<string> Samples)>(StringComparer.Ordinal);
    var through = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var (key, use) in uses) {
      var on = key.IndexOf(WinFormsApiUses.OnInfix, StringComparison.Ordinal);
      var then = key.IndexOf(WinFormsApiUses.ThenInfix, StringComparison.Ordinal);
      if (on >= 0) {
        if (byKey.TryGetValue(key[..on], out var row) && row.On?.Contains(key[(on + WinFormsApiUses.OnInfix.Length)..]) == true) {
          through[row.Key] = through.GetValueOrDefault(row.Key) + use.Count;
          Add(counts, ThroughDerived, use.Count, use.Samples);
        }
      } else if (then >= 0) {
        if (byKey.TryGetValue(key[..then], out var row) && row.Then?.Contains(key[(then + WinFormsApiUses.ThenInfix.Length)..]) == true) {
          through[row.Key] = through.GetValueOrDefault(row.Key) + use.Count;
          Add(counts, ThroughCall, use.Count, use.Samples);
        }
      } else if (byKey.ContainsKey(key))
        Add(counts, key, use.Count, use.Samples);
      else if (!key.EndsWith(WinFormsApiUses.SetSuffix, StringComparison.Ordinal) || !byKey.ContainsKey(key[..^WinFormsApiUses.SetSuffix.Length]))
        Add(counts, string.Empty, use.Count, use.Samples);
    }

    foreach (var (key, count) in through)
      if (counts.TryGetValue(key, out var entry))
        counts[key] = (Math.Max(0, entry.Count - count), entry.Samples);

    return Freeze(counts);
  }

  private static void Add(Dictionary<string, (int Count, SortedSet<string> Samples)> counts, string key, int n, IEnumerable<string> samples) {
    if (!counts.TryGetValue(key, out var entry))
      entry = (0, new(StringComparer.Ordinal));
    entry.Samples.UnionWith(samples);
    counts[key] = (entry.Count + n, entry.Samples);
  }

  private static Dictionary<string, Use> Freeze(Dictionary<string, (int Count, SortedSet<string> Samples)> counts)
    => counts.ToDictionary(static c => c.Key, static c => new Use(c.Value.Count, c.Value.Samples), StringComparer.Ordinal);

  /// <summary>
  /// The ratchet (#435): the counts per status, plus every type and member that is missing or out of scope, by key.
  /// A row that is absent is mapped or rewritten. Corpus uses stay out of it: they move with the wide baselines.
  /// </summary>
  internal sealed record Baseline(IReadOnlyDictionary<string, int> Counts, IReadOnlyDictionary<string, string> Rows);

  /// <summary>What changed against a committed baseline: rows that got worse, rows that got better, counts that moved.</summary>
  internal sealed record Comparison(IReadOnlyList<string> Worse, IReadOnlyList<string> Better, IReadOnlyList<string> Counts) {
    public bool IsUnchanged => this.Worse.Count == 0 && this.Better.Count == 0 && this.Counts.Count == 0;
  }

  private const string Handled = "mapped or rewritten";

  /// <summary>Measures a classification.</summary>
  public static Baseline Measure(IReadOnlyList<TypeRows> types) {
    var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
    foreach (var status in Enum.GetValues<Status>()) {
      counts[$"types {Name(status)}"] = types.Count(t => t.Self.Status == status);
      counts[$"members {Name(status)}"] = types.Sum(t => t.Members.Count(m => m.Status == status));
    }

    var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var type in types) {
      if (type.Self.Status is Status.Missing or Status.OutOfScope)
        rows[$"type {type.Type}"] = Name(type.Self.Status);
      foreach (var member in type.Members.Where(static m => m.Status is Status.Missing or Status.OutOfScope))
        rows[$"member {member.Key}"] = Name(member.Status);
    }

    return new(counts, rows);
  }

  /// <summary>Compares a classification with the committed baseline, row by row.</summary>
  public static Comparison Compare(Baseline committed, Baseline current) {
    List<string> worse = [], better = [], counts = [];
    foreach (var key in committed.Rows.Keys.Union(current.Rows.Keys).Order(StringComparer.Ordinal)) {
      var was = committed.Rows.GetValueOrDefault(key);
      var now = current.Rows.GetValueOrDefault(key);
      var (from, to) = (Rank(was), Rank(now));
      if (to < from)
        worse.Add($"{key}: {was ?? Handled} → {now}");
      else if (to > from)
        better.Add($"{key}: {was} → {now ?? Handled}");
    }

    foreach (var key in committed.Counts.Keys.Union(current.Counts.Keys).Order(StringComparer.Ordinal))
      if (committed.Counts.GetValueOrDefault(key) != current.Counts.GetValueOrDefault(key))
        counts.Add($"{key}: {committed.Counts.GetValueOrDefault(key)} → {current.Counts.GetValueOrDefault(key)}");

    return new(worse, better, counts);
  }

  /// <summary>Higher is better: missing, then out of scope, then mapped or rewritten (no row).</summary>
  private static int Rank(string? state) => state switch {
    "missing" => 0,
    "out of scope" => 1,
    null => 2,
    _ => throw new FormatException($"Unknown API coverage state '{state}'."),
  };

  public static string Write(Baseline baseline) {
    var text = new StringBuilder("""
      # The WinForms runtime API coverage ratchet (#435), checked by WinFormsMappingTests.
      # A row that gets worse fails the test; one that gets better asks for this file to be rewritten with
      # NATIVEFORMS_REGENERATE_DOCS=1, which never writes a regression. Rows not listed are mapped or rewritten.

      """);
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

  /// <summary>How many of the most used missing members the report ranks.</summary>
  private const int BuildFirst = 50;

  /// <summary>Renders <c>docs/winforms-api-coverage.md</c>.</summary>
  public static string Render(IReadOnlyList<TypeRows> types, WinFormsReference reference, IReadOnlyDictionary<string, string[]> baselines) {
    var all = types.SelectMany(static t => t.Members.Prepend(t.Self)).ToList();
    var weights = Weigh(all, Uses(baselines));
    Use Of(Row row) => weights.GetValueOrDefault(row.Key) ?? Use.None;
    int Sum(IEnumerable<Row> rows) => rows.Sum(r => Of(r).Count);
    string Weight(Row row) => Of(row).Count == 0 ? "" : $" ({Count(Of(row).Count)})";
    var counted = baselines.Count(static b => b.Value.Any(static r => r.Contains(" | api | ", StringComparison.Ordinal)));

    var text = new StringBuilder();
    text.Append(CultureInfo.InvariantCulture, $"""
      # WinForms runtime API coverage

      <!-- Generated from the WinForms reference assemblies, WinFormsMapping, GdiPlusMapping and the import corpus
           baselines by WinFormsMappingTests; do not edit. Regenerate with NATIVEFORMS_REGENERATE_DOCS=1. -->

      What becomes of every public and protected member of `System.Windows.Forms` and of the `System.Drawing` types
      WinForms code uses (#435), beyond what the designer sets ([the mapping](winforms-import.md)). The members are read
      from `Microsoft.WindowsDesktop.App.Ref` {reference.Version} (`System.Windows.Forms`, `System.Windows.Forms.Primitives`,
      `System.Drawing.Common`, `System.Drawing.Primitives`); an override counts for the member it overrides.

      - **mapped**: converted code uses the member as it is, renamed or with a converted value, on the NativeForms
        counterpart of its type, from the compatibility package `Hawkynt.NativeForms.WinForms` or on its GDI+ shim. The
        counterpart has a member of the same kind and staticness and a fitting number of parameters; a property WinForms
        sets needs a setter, so a read-only one has a second row for its assignments;
      - **rewritten**: the importer writes other code for it: a translation rule, a rewritten call, an override that
        runs from the event, or nothing where nothing is lost;
      - **out of scope**: deliberately not carried over, for the reason given;
      - **missing**: not carried over yet; converted code keeps it under `#if WINFORMS_ORIGINAL`. Each missing member
        belongs to a group, and each group to the issue that closes it.

      *Uses* are call sites in the import corpus (`tests/import-corpus`): every name, constructor, indexer, operator,
      override and interface implementation in a converted sample's sources that binds to the member, counted per sample
      in its baseline ({counted} samples counted). A test keeps the statuses from getting worse
      (`WinFormsApiCoverage.baseline`).

      ## Summary

      | Status | Types | Members | Uses |
      | --- | ---: | ---: | ---: |

      """);
    var derivedUses = weights.GetValueOrDefault(ThroughDerived)?.Count ?? 0;
    var callUses = weights.GetValueOrDefault(ThroughCall)?.Count ?? 0;
    foreach (var status in Enum.GetValues<Status>()) {
      var rows = all.Where(r => r.Status == status).ToList();
      var uses = Sum(rows) + status switch { Status.Mapped => derivedUses, Status.Rewritten => callUses, _ => 0 };
      text.Append(CultureInfo.InvariantCulture, $"| {Name(status)} | {Count(rows.Count(static r => r.Id == TypeId))} | {Count(rows.Count(static r => r.Id != TypeId))} | {Count(uses)} |\n");
    }
    text.Append(CultureInfo.InvariantCulture, $"| **all** | {Count(types.Count)} | {Count(all.Count(static r => r.Id != TypeId))} | {Count(Sum(all) + derivedUses + callUses)} |\n");
    if (derivedUses > 0)
      text.Append(CultureInfo.InvariantCulture, $"\nThe mapped uses include {Count(derivedUses)} of members missing on their declaring type's counterpart, used through a derived type whose counterpart has them (`Control.ClientSize` on a `UserControl`).\n");
    if (callUses > 0)
      text.Append(CultureInfo.InvariantCulture, $"\nThe rewritten uses include {Count(callUses)} of properties that are not mapped, read to call a method a mapping row rewrites (`DataGrid.TableStyles.Add`).\n");
    if (weights.TryGetValue(string.Empty, out var unlisted))
      text.Append(CultureInfo.InvariantCulture, $"\n{Count(unlisted.Count)} uses bind to members this report does not list.\n");

    var missing = all.Where(static r => r.Status == Status.Missing).ToList();
    text.Append(CultureInfo.InvariantCulture, $"""

      ## Build first

      Up to {BuildFirst} missing members (or types), the ones the corpus uses most first.

      | Member | Uses | Samples | Group | Why |
      | --- | ---: | ---: | --- | --- |

      """);
    foreach (var row in missing.Where(r => Of(r).Count > 0).OrderByDescending(r => Of(r).Count).ThenBy(static r => r.Key, StringComparer.Ordinal).Take(BuildFirst)) {
      var group = GroupOf(row);
      text.Append(CultureInfo.InvariantCulture, $"| `{Display(row)}` | {Count(Of(row).Count)} | {Of(row).Samples.Count} | {group.Name} (#{group.Issue}) | {Cell(row.Detail)} |\n");
    }

    text.Append("""

      ## Missing groups

      | Group | Issue | Types | Members | Uses |
      | --- | --- | ---: | ---: | ---: |

      """);
    foreach (var group in missing.GroupBy(static r => GroupOf(r)).OrderByDescending(g => Sum(g)).ThenBy(static g => g.Key.Name, StringComparer.Ordinal))
      text.Append(CultureInfo.InvariantCulture, $"| {group.Key.Name} | #{group.Key.Issue} | {Count(group.Select(static r => r.Type).Distinct(StringComparer.Ordinal).Count())} | {Count(group.Count(static r => r.Id != TypeId))} | {Count(Sum(group))} |\n");

    text.Append("""

      ## Out of scope

      | Reason | Types | Members | Uses |
      | --- | ---: | ---: | ---: |

      """);
    foreach (var reason in all.Where(static r => r.Status == Status.OutOfScope).GroupBy(static r => r.Detail ?? "").OrderByDescending(static g => g.Count()).ThenBy(static g => g.Key, StringComparer.Ordinal))
      text.Append(CultureInfo.InvariantCulture, $"| {Cell(reason.Key)} | {Count(reason.Count(static r => r.Id == TypeId))} | {Count(reason.Count(static r => r.Id != TypeId))} | {Count(Sum(reason))} |\n");

    text.Append("""

      ## By type

      Each type with its status and counterpart; under it the members that are not mapped, grouped by what becomes of
      them, then the mapped ones. A number in parentheses is the uses; where every member shares one status, only the
      used ones are named.

      """);
    foreach (var ns in types.GroupBy(static t => t.Namespace).OrderBy(static g => g.Key, StringComparer.Ordinal)) {
      text.Append(CultureInfo.InvariantCulture, $"\n### {ns.Key}\n");
      foreach (var type in ns.OrderBy(static t => t.Type, StringComparer.Ordinal)) {
        var self = type.Self;
        text.Append(CultureInfo.InvariantCulture, $"\n#### `{type.Type[(ns.Key.Length + 1)..]}`{Weight(self)}\n\n{Name(self.Status)}");
        if (self.Detail is not null)
          text.Append(CultureInfo.InvariantCulture, $": {self.Detail}");
        if (self.Status == Status.Missing || type.Members.Any(static m => m.Status == Status.Missing)) {
          var groups = type.Members.Prepend(self).Where(static r => r.Status == Status.Missing).Select(GroupOf).Distinct().Select(static g => $"{g.Name} (#{g.Issue})");
          text.Append(CultureInfo.InvariantCulture, $"; missing ones: {string.Join("; ", groups)}");
        }
        text.Append('\n');
        // A type NativeForms lacks lacks its members too: they are counted, and only those the corpus uses are named.
        if (self.Status == Status.Missing && type.Members.Count > 0 && type.Members.All(static m => m is { Status: Status.Missing, Detail: null })) {
          var used = type.Members.Where(r => Of(r).Count > 0).ToList();
          text.Append(CultureInfo.InvariantCulture, $"\nMissing ({type.Members.Count}): every member{(used.Count == 0 ? "" : "; used: " + string.Join(", ", used.Select(r => $"`{r.Id}`{Weight(r)}")))}\n");
          continue;
        }

        foreach (var status in (Status[])[Status.Missing, Status.OutOfScope, Status.Rewritten]) {
          var rows = type.Members.Where(r => r.Status == status).ToList();
          if (rows.Count == 0)
            continue;

          var label = Name(status);
          text.Append(CultureInfo.InvariantCulture, $"\n{char.ToUpperInvariant(label[0])}{label[1..]} ({rows.Count}):\n\n");
          // Rows that share a reason are listed together: their names, then the reason once.
          foreach (var same in rows.GroupBy(static r => r.Detail ?? "").OrderBy(static g => g.Key, StringComparer.Ordinal))
            text.Append(CultureInfo.InvariantCulture, $"- {string.Join(", ", same.Select(r => $"`{r.Id}`{Weight(r)}"))}{(same.Key.Length == 0 ? "" : ": " + same.Key)}\n");
        }

        var mapped = type.Members.Where(static r => r.Status == Status.Mapped).ToList();
        if (mapped.Count > 0 && mapped.Count == type.Members.Count) {
          var used = mapped.Where(r => Of(r).Count > 0).ToList();
          text.Append(CultureInfo.InvariantCulture, $"\nMapped ({mapped.Count}): every member{(used.Count == 0 ? "" : "; used: " + string.Join(", ", used.Select(r => $"`{r.Id}`{Weight(r)}")))}\n");
        } else if (mapped.Count > 0)
          text.Append(CultureInfo.InvariantCulture, $"\nMapped ({mapped.Count}): {string.Join(", ", mapped.Select(r => $"`{r.Id}`{Weight(r)}"))}\n");
      }
    }

    return text.ToString();
  }

  private static string Display(Row row) => (row.Id == TypeId ? row.Type : $"{row.Type}.{row.Id}")
    .Replace("System.Windows.Forms.", "", StringComparison.Ordinal).Replace("System.Drawing.", "", StringComparison.Ordinal);

  private static string Cell(string? text) => text is null ? "" : text.Replace("|", "\\|", StringComparison.Ordinal);

  private static string Name(Status status) => status switch {
    Status.Mapped => "mapped",
    Status.Rewritten => "rewritten",
    Status.OutOfScope => "out of scope",
    _ => "missing",
  };

  private static string Count(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
