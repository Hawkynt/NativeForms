using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Renders <c>docs/import-corpus-coverage.md</c>: which rows of the WinForms mapping the pinned import corpus
/// (tests/import-corpus) exercises, read from its committed baselines, so mapped rows no real form uses stay
/// visible.
/// </summary>
internal static class ImportCorpusCoverage {
  /// <summary>What the corpus does with one mapped type.</summary>
  /// <param name="Type">The type's mapping.</param>
  /// <param name="Forms">The corpus forms whose original designer code creates the type.</param>
  /// <param name="Used">Its own mapped members some corpus form sets or subscribes.</param>
  /// <param name="Unused">Its own mapped members no corpus form sets or subscribes.</param>
  internal sealed record TypeUse(WinFormsTypeMap Type, IReadOnlySet<string> Forms, IReadOnlyList<string> Used, IReadOnlyList<string> Unused);

  /// <summary>
  /// The use of every mapped type in the baselines. A row <c>form | source | Button | n</c> says the original
  /// form creates a <c>Button</c>; a row <c>form | Label.Font | Convert | n</c> says a converted form sets a
  /// member the mapping lists, counted for the type that declares it.
  /// </summary>
  public static IReadOnlyList<TypeUse> Analyze(WinFormsMapping mapping, IEnumerable<string> rows) {
    var forms = new Dictionary<WinFormsTypeMap, HashSet<string>>();
    var members = new Dictionary<WinFormsTypeMap, HashSet<string>>();
    foreach (var row in rows) {
      var fields = row.Split(" | ");
      if (fields.Length != 4)
        continue;

      if (fields[1] == "source") {
        if (mapping.FindType(fields[2]) is { } type)
          Add(forms, type, fields[0]);
        continue;
      }

      var dot = fields[1].IndexOf('.', StringComparison.Ordinal);
      if (dot <= 0 || fields[1].StartsWith("this.", StringComparison.Ordinal) || !Enum.TryParse<WinFormsMemberKind>(fields[2], out _))
        continue;

      var name = fields[1][(dot + 1)..];
      foreach (var declaring in mapping.Lineage(fields[1][..dot]))
        if (declaring.Properties.Concat(declaring.Events).Any(m => m.Source == name)) {
          Add(members, declaring, name);
          break;
        }
    }

    var result = new List<TypeUse>();
    foreach (var type in mapping.Types.Where(t => t.IsSupported)) {
      var own = type.Properties.Concat(type.Events).Where(m => m.IsMapped).Select(m => m.Source).Distinct().Order(StringComparer.Ordinal).ToList();
      var used = members.GetValueOrDefault(type) ?? [];
      result.Add(new(type, forms.GetValueOrDefault(type) ?? [], [.. own.Where(used.Contains)], [.. own.Where(m => !used.Contains(m))]));
    }

    return result;

    static void Add(Dictionary<WinFormsTypeMap, HashSet<string>> map, WinFormsTypeMap type, string value) {
      if (!map.TryGetValue(type, out var set))
        map[type] = set = new(StringComparer.Ordinal);
      set.Add(value);
    }
  }

  /// <summary>
  /// The document for the baselines in <paramref name="baselines"/> (one file per sample) and the visual
  /// scores in <paramref name="visual"/> (<c>sample | form | score | matched/total</c>, tests/import-corpus/visual.txt).
  /// </summary>
  public static string Render(WinFormsMapping mapping, IReadOnlyDictionary<string, string[]> baselines, IReadOnlyList<string> visual) {
    var uses = Analyze(mapping, baselines.Values.SelectMany(rows => rows));
    // The importer's count per sample: "Entry.csproj | forms | 5 | 1".
    var forms = baselines.Values.SelectMany(rows => rows).Select(row => row.Split(" | "))
      .Where(f => f.Length == 4 && f[1] == "forms").Sum(f => int.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture));
    var designable = uses.Where(u => !u.Type.IsBase).ToList();
    var untested = designable.Where(u => u.Forms.Count == 0).ToList();
    var text = new StringBuilder();
    text.Append("""
      # Import corpus: mapping coverage

      <!-- Generated from tests/import-corpus/baselines and WinFormsMapping by WinFormsMappingTests; do not edit.
           Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing a baseline or the table. -->

      Which rows of the [WinForms mapping](winforms-import.md) the pinned
      [import corpus](designer.md#repeating-the-sample-conversions) exercises (#478). A type counts as
      tested when the original designer code of a corpus form creates it; a member counts when a converted
      corpus form sets or subscribes it. Each member is counted for the type that declares it, so `Font` set on
      a `Label` counts for `Control`. Members set only in code-behind are not counted.

      """);
    text.Append(FormattableString.Invariant($"""

      {baselines.Count} samples, {forms} converted forms and user controls; {designable.Count - untested.Count} of
      {designable.Count} mapped designable types are used, {untested.Count} are untested.

      ## Types

      | WinForms type | NativeForms type | Corpus forms | Mapped own members used |
      |---|---|---:|---|

      """));
    foreach (var use in uses.OrderBy(u => u.Type.Source, StringComparer.Ordinal)) {
      var total = use.Used.Count + use.Unused.Count;
      var members = total == 0 ? "–" : FormattableString.Invariant($"{use.Used.Count} of {total}");
      text.Append(FormattableString.Invariant($"| `{use.Type.Source}`{(use.Type.IsBase ? " (base)" : "")} | `{use.Type.Target}` | {use.Forms.Count} | {members} |\n"));
    }

    text.Append("\n## Untested types\n\nMapped designable types no corpus form creates.\n\n");
    foreach (var use in untested.OrderBy(u => u.Type.Source, StringComparer.Ordinal))
      text.Append("- `").Append(use.Type.Source).Append("`\n");
    if (untested.Count == 0)
      text.Append("None.\n");

    text.Append("\n## Untested members\n\nMapped own members no converted corpus form sets or subscribes, by declaring type.\n\n");
    foreach (var use in uses.Where(u => u.Unused.Count > 0).OrderBy(u => u.Type.Source, StringComparer.Ordinal))
      text.Append("- `").Append(use.Type.Name).Append("`: ").AppendJoin(", ", use.Unused.Select(m => "`" + m + "`")).Append('\n');

    Visual(text, visual);
    return text.ToString();
  }

  // The original WinForms build against the conversion on Windows (#477), worst first.
  private static void Visual(StringBuilder text, IReadOnlyList<string> rows) {
    text.Append("""

      ## Original against conversion

      Each converted WinForms form, running on the Win32 backend, against the same form of the original
      project's build (`import-corpus-wide.yml`, visual job; `designer.md` has the details). The score is
      the mean SSIM of the client areas, aligned at their top-left corner, times the share of the larger
      area both cover: 1 is identical. Controls in place are those within a pixel of their original
      bounds, out of the original's visible controls the conversion has. A form whose conversion does not
      build is compared through the designer's render; one whose original does not build or open scores
      0. The scores only ever tighten (`tests/import-corpus/visual.txt`).


      """);
    var forms = rows.Select(row => row.Split(" | ")).Where(f => f.Length == 4)
      .OrderBy(f => double.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture)).ThenBy(f => f[0], StringComparer.Ordinal).ThenBy(f => f[1], StringComparer.Ordinal).ToList();
    if (forms.Count == 0) {
      text.Append("No scores recorded yet.\n");
      return;
    }

    text.Append("| Sample | Form | Score | Controls in place |\n|---|---|---:|---:|\n");
    foreach (var f in forms)
      text.Append("| ").Append(f[0]).Append(" | `").Append(f[1]).Append("` | ").Append(f[2]).Append(" | ").Append(f[3]).Append(" |\n");
  }

  /// <summary>The committed visual scores, one row per form.</summary>
  public static IReadOnlyList<string> VisualScores(string root)
    => File.ReadAllLines(Path.Combine(root, "tests", "import-corpus", "visual.txt"));

  /// <summary>The committed baselines, by sample name.</summary>
  public static IReadOnlyDictionary<string, string[]> Baselines(string root) {
    var folder = Path.Combine(root, "tests", "import-corpus", "baselines");
    return Directory.EnumerateFiles(folder, "*.txt").Order(StringComparer.Ordinal)
      .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllLines, StringComparer.Ordinal);
  }
}
