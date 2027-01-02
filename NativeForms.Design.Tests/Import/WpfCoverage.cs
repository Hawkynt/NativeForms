using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>How much of WPF the import converts (#480): the numbers of the ratchet and <c>docs/wpf-import.md</c>.</summary>
internal sealed class WpfCoverage(WpfMapping mapping, WpfReference reference) {
  /// <summary>What the import does with a type or member.</summary>
  internal enum State { Mapped, Partial, OutOfScope, Missing }

  private readonly WpfTypeMap[] _converted = [.. mapping.Types.Where(static t => t.Kind != WpfElementKind.Text)];

  /// <summary>A member: converted, for some of its elements or values, left out, or open.</summary>
  internal State Of(WpfReference.Type owner, string member) {
    var maps = mapping.Find(owner.Name, member).ToArray();
    if (maps.Length == 0)
      return mapping.Reason(owner.Name, member) is null && mapping.Reason(owner.Bases) is null ? State.Missing : State.OutOfScope;

    // It counts as converted where every control made of an element that has it takes it.
    var isAttached = owner.Members.First(m => m.Name == member).Form == WpfMemberForm.Attached;
    var on = _converted.Where(t => reference.Find(t.Name)!.Is(owner.Name) && !(isAttached && maps[0].On is null));
    return maps.Any(static m => m.IsPartial) || on.Any(t => t.Kind == WpfElementKind.Control && !maps.Any(m => m.IsOn(t))) ? State.Partial : State.Mapped;
  }

  /// <summary>A type: converted when each member it declares itself is, or stays out.</summary>
  internal State Of(WpfReference.Type type) => mapping.Find(type.Name) is null ? mapping.Reason(type.Bases) is null ? State.Missing : State.OutOfScope
    : type.Members.All(m => this.Of(type, m.Name) is State.Mapped or State.OutOfScope) ? State.Mapped : State.Partial;

  private static string KindOf(WpfReference.Type type) => type.IsExtension ? "markup extensions" : type.IsConverter ? "value converters" : "elements";

  internal WinFormsCoverage.Baseline Measure() {
    var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
    var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var type in reference.All) {
      if (type.IsElement)
        Count(KindOf(type), $"type {type.Name}", this.Of(type));
      foreach (var (name, _) in type.Members)
        Count("members", $"member {type.Name}.{name}", this.Of(type, name));
    }

    return new(counts, rows);

    void Count(string kind, string row, State state) {
      var key = kind + " " + state switch { State.Mapped => "mapped", State.Partial => "partial", State.OutOfScope => "out of scope", _ => "not mapped" };
      counts[key] = counts.GetValueOrDefault(key) + 1;
      if (state is State.Partial or State.Missing)
        rows[row] = state == State.Partial ? WinFormsCoverage.Partial : WinFormsCoverage.NotMapped;
    }
  }

  internal const string Header = """
    # The WPF import coverage ratchet (#480), checked by WpfMappingTests.
    # A row that gets worse fails the test; one that gets better asks for this file to be rewritten with
    # NATIVEFORMS_REGENERATE_DOCS=1, which never writes a regression. Rows not listed are mapped or out of scope.

    """;

  /// <summary>Writes the document.</summary>
  /// <param name="samples">What the sample projects use.</param>
  /// <param name="converts">Whether the import makes a control of an element of a dialect.</param>
  internal string Render(WpfSamples samples, Func<string, string, bool> converts) {
    var text = new StringBuilder();
    var counts = this.Measure().Counts;
    text.Append("""
      # Importing WPF: the coverage

      <!-- Generated from WpfMapping (NativeForms.Design/Import) by WpfMappingTests; do not edit.
           Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing the table. -->

      What the XAML import (#434) does with every type a WPF file can name without a prefix, and with every member such a type
      declares (#480). The WPF side is read from `Microsoft.WindowsDesktop.App.Ref` (PresentationFramework, PresentationCore,
      WindowsBase); the import reads the same table, and a test compares both with what it really converts.

      - **mapped**: converted. A type counts as mapped when all members it declares itself are, or stay out.
      - **partial**: converted for some elements or values, or a type with open members.
      - **out of scope**: left out for good, with a reason, which the import's report repeats.
      - **not mapped**: open, with the issue that has it.

      Nothing gets lost silently: an element that is not converted becomes a placeholder panel with its children in it, and
      each member that is not converted an entry of the report with file and line. The original XAML stays in the project.


      """.ReplaceLineEndings("\n"));

    text.Append("## Summary\n\n| | mapped | partial | out of scope | not mapped |\n|---|---:|---:|---:|---:|\n");
    foreach (var kind in (string[])["elements", "markup extensions", "value converters", "members"])
      text.Append(CultureInfo.InvariantCulture, $"| {kind} | {counts.GetValueOrDefault(kind + " mapped")} | {counts.GetValueOrDefault(kind + " partial")} | {counts.GetValueOrDefault(kind + " out of scope")} | {counts.GetValueOrDefault(kind + " not mapped")} |\n");
    text.Append("\nMembers are properties, attached properties and events, each counted where it is declared.\n\n");

    this.Ranking(text, samples, converts);
    this.Converted(text);
    this.Open(text);
    this.Out(text);
    return text.ToString();
  }

  private void Ranking(StringBuilder text, WpfSamples samples, Func<string, string, bool> converts) {
    text.Append("## What is used most\n\nCounted in the XAML of Microsoft's own samples, ordered by the number of files. The common gaps come first.\n\n| repository | commit | XAML files |\n|---|---|---:|\n");
    foreach (var source in samples.Sources)
      text.Append(CultureInfo.InvariantCulture, $"| `{source.Repository}` | {source.Commit[..10]} | {source.Files} |\n");

    text.Append("\n### WPF elements that are not mapped\n\n| | element | files | uses | issue |\n|---:|---|---:|---:|---|\n");
    this.Table(text, samples.Rows.Where(static r => r is { Dialect: "WPF", Kind: "element" }), 60, r => reference.Find(r.Name) is { } type && this.Of(type) == State.Missing ? mapping.AreaOf(type.Bases) : null);
    text.Append("\n### WPF markup extensions that are not mapped\n\n| | extension | files | uses | issue |\n|---:|---|---:|---:|---|\n");
    this.Table(text, samples.Rows.Where(static r => r is { Dialect: "WPF", Kind: "extension" }), 60, r => reference.Find(r.Name) is { } type && this.Of(type) == State.Missing ? mapping.AreaOf(type.Bases) : null);
    text.Append("\n### WPF members that are not mapped, or only partly\n\nAn attribute with a binding or resource counts for the member. designer.md says which bindings are converted (#484).\n\n| | member | files | uses | issue |\n|---:|---|---:|---:|---|\n");
    this.Table(text, samples.Rows.Where(static r => r is { Dialect: "WPF", Kind: "member" }).Select(r => r with { Name = this.IsPartial(r.Name) ? r.Name + " (partly)" : r.Name }), 100, r => {
      var (owner, name) = this.Member(r.Name.Split(' ')[0]);
      return this.Of(owner, name) is State.Missing or State.Partial ? mapping.AreaOf(owner.Bases, name) : null;
    });

    foreach (var (dialect, title) in (ReadOnlySpan<(string, string)>)[("WinUI", "WinUI and UWP"), ("MAUI", "MAUI and Xamarin.Forms")]) {
      text.Append(CultureInfo.InvariantCulture, $"\n### {title} elements that are not mapped\n\n| | element | files | uses |\n|---:|---|---:|---:|\n");
      var at = 0;
      foreach (var row in samples.Rows.Where(r => r.Dialect == dialect && r.Kind == "element" && !r.Name.StartsWith("x:", StringComparison.Ordinal) && !converts(dialect, r.Name)).Take(40))
        text.Append(CultureInfo.InvariantCulture, $"| {++at} | `{row.Name}` | {row.Files} | {row.Uses} |\n");
    }

    text.Append('\n');
  }

  private (WpfReference.Type Owner, string Name) Member(string name) => (reference.Find(name[..name.IndexOf('.')])!, name[(name.IndexOf('.') + 1)..]);

  private bool IsPartial(string name) => this.Member(name) is var (owner, member) && this.Of(owner, member) == State.Partial;

  private void Table(StringBuilder text, IEnumerable<WpfSamples.Row> rows, int most, Func<WpfSamples.Row, WpfArea?> areaOf) {
    var at = 0;
    foreach (var (row, area) in rows.Select(r => (r, Area: areaOf(r))).Where(static r => r.Area is not null).Take(most))
      text.Append(CultureInfo.InvariantCulture, $"| {++at} | `{row.Name.Split(' ')[0]}`{(row.Name.EndsWith(')') ? " (partly)" : "")} | {row.Files} | {row.Uses} | #{area!.Issue} |\n");
  }

  private void Converted(StringBuilder text) {
    text.Append("## Converted types\n\n| WPF | becomes | | what differs |\n|---|---|---|---|\n");
    foreach (var map in mapping.Types.OrderBy(static t => t.Name, StringComparer.Ordinal))
      text.Append(CultureInfo.InvariantCulture, $"| `{map.Name}` | {(map.Kind is WpfElementKind.Control or WpfElementKind.Root ? $"`{map.Target}`" : map.Target)} | {(this.Of(reference.Find(map.Name)!) == State.Mapped ? "mapped" : "partial")} | {map.Note} |\n");
    text.Append("\n## Converted members\n\nThe last column has the elements where it is not every converted one.\n\n| WPF | sets | | on | what differs |\n|---|---|---|---|---|\n");
    foreach (var map in mapping.Members.OrderBy(static m => m.Owner, StringComparer.Ordinal).ThenBy(static m => m.Name, StringComparer.Ordinal))
      text.Append(CultureInfo.InvariantCulture, $"| `{map.Owner}.{map.Name}` | {map.Target} | {(this.Of(reference.Find(map.Owner)!, map.Name) == State.Mapped ? "mapped" : "partial")} | {(map.On is null ? "" : string.Join(", ", map.On))} | {map.Note} |\n");
    text.Append('\n');
  }

  private void Open(StringBuilder text) {
    var types = reference.All.Where(t => t.IsElement && this.Of(t) == State.Missing).ToLookup(t => mapping.AreaOf(t.Bases).Issue);
    var members = reference.All.SelectMany(t => t.Members.Select(m => (Type: t, m.Name))).Where(m => this.Of(m.Type, m.Name) == State.Missing).ToLookup(m => mapping.AreaOf(m.Type.Bases, m.Name).Issue);
    text.Append("## Open, by issue\n\nA type appears once, its own members under the issue that has them.\n");
    foreach (var area in mapping.Areas.OrderBy(static a => a.Issue)) {
      text.Append(CultureInfo.InvariantCulture, $"\n### {area.Title} (#{area.Issue})\n\n");
      if (types[area.Issue].Any())
        text.Append(CultureInfo.InvariantCulture, $"Types ({types[area.Issue].Count()}): {string.Join(", ", types[area.Issue].Select(static t => $"`{t.Name}`"))}\n\n");
      var own = members[area.Issue].GroupBy(static m => m.Type.Name).ToArray();
      if (own.Length == 0)
        continue;

      text.Append(CultureInfo.InvariantCulture, $"| members ({members[area.Issue].Count()}) of | |\n|---|---|\n");
      foreach (var group in own)
        text.Append(CultureInfo.InvariantCulture, $"| `{group.Key}` | {string.Join(", ", group.Select(static m => m.Name).Order(StringComparer.Ordinal))} |\n");
    }

    text.Append('\n');
  }

  private void Out(StringBuilder text) {
    text.Append("## Out of scope\n\n| reason | types and members |\n|---|---|\n");
    foreach (var group in mapping.OutOfScope.GroupBy(static o => o.Reason))
      text.Append(CultureInfo.InvariantCulture, $"| {group.Key} | {string.Join(", ", group.Select(static o => $"`{o.Name}`{(o.Derived ? " and what derives from it" : "")}"))} |\n");
  }
}
