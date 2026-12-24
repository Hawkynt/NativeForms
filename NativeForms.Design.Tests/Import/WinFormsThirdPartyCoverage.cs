using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #473: what the shipped mapping files cover, per suite and type, as docs/winforms-import-third-party.md.
/// Third-party assemblies are not referenced, so a type's members are the ones its file lists, its own and
/// those of the suite's base entries it inherits.
/// </summary>
internal static class WinFormsThirdPartyCoverage {
  private static readonly WinFormsTier[] Tiers = [WinFormsTier.Native, WinFormsTier.Translate, WinFormsTier.Compat, WinFormsTier.Drop, WinFormsTier.Unsupported];

  public static string Render(IReadOnlyList<WinFormsMappingFile> files) {
    var text = new StringBuilder();
    text.Append("# Importing WinForms: third-party suites\n\n");
    text.Append("<!-- Generated from the mapping files in NativeForms.Design/Import/Mappings by WinFormsThirdPartyCoverageTests; do not edit.\n");
    text.Append("     Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing a file. -->\n\n");
    text.Append("The mapping files the designer ships for third-party control suites (#473), and what each maps. The format,\n");
    text.Append("where files are read from and how to write one are in [the mapping-file reference](winforms-import-mapping-files.md);\n");
    text.Append("the WinForms controls themselves are in [the mapping](winforms-import.md).\n\n");
    text.Append("A type's members are the ones its file lists, including those it inherits from the suite's base entries\n");
    text.Append("(the WinForms members it inherits are in the mapping). Each member ends in a tier: **native** (the same,\n");
    text.Append("renamed or converted), **translate**, **compat**, **drop** or **unsupported**; a type without a target\n");
    text.Append("becomes a **placeholder** panel or is kept under **`#if WINFORMS_ORIGINAL`**.\n\n");

    text.Append("| Suite | File | Version | Namespaces | Types |\n| --- | --- | ---: | --- | ---: |\n");
    foreach (var file in files)
      text.Append($"| {file.Suite.Name} | `{Path.GetFileName(file.Path)}` | {file.Suite.Version} | {string.Join(", ", file.Suite.Namespaces.Select(n => $"`{n}`"))} | {Controls(file).Count()} |\n");

    foreach (var file in files) {
      var mapping = WinFormsMappingFile.Merge(WinFormsMapping.Default, [file]);
      text.Append($"\n## {file.Suite.Name}\n\n");
      if (file.Suite.RemovePackages.Count > 0)
        text.Append($"Packages a converted project drops: {string.Join(", ", file.Suite.RemovePackages.Select(p => $"`{p}`"))}.\n\n");

      text.Append("| Type | NativeForms | ").Append(string.Join(" | ", Tiers.Select(Name))).Append(" |\n| --- | --- |").Append(string.Concat(Tiers.Select(_ => " ---: |"))).Append('\n');
      foreach (var type in Controls(file)) {
        var members = Members(mapping, type);
        var target = type.Target is null ? Fallback(type.Fallback) : $"`{type.Target}`";
        text.Append($"| `{Simple(type.Source)}` | {target} | ");
        text.Append(string.Join(" | ", Tiers.Select(t => members.Count(m => m.Tier == t) is var n and > 0 ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : "–")));
        text.Append(" |\n");
      }

      foreach (var type in Controls(file)) {
        var members = Members(mapping, type);
        var unsupported = members.Where(m => m.Tier == WinFormsTier.Unsupported).ToList();
        if (type.Target is not null && unsupported.Count == 0)
          continue;

        text.Append($"\n- `{Simple(type.Source)}`");
        text.Append(type.Target is null ? $": {type.Note}\n" : "\n");
        foreach (var m in unsupported)
          text.Append($"  - `{m.Source}`: {m.Note}\n");
      }
    }

    return text.ToString();
  }

  /// <summary>The types a form can use: not only a base for other entries.</summary>
  private static IEnumerable<WinFormsTypeMap> Controls(WinFormsMappingFile file) => file.Types.Where(t => !t.IsBase);

  /// <summary>A type's members from its file: its own, then those of the third-party bases it inherits, each name once.</summary>
  private static List<WinFormsMemberMap> Members(WinFormsMapping mapping, WinFormsTypeMap type) {
    var seen = new HashSet<string>(StringComparer.Ordinal);
    var members = new List<WinFormsMemberMap>();
    for (var t = type; t is { IsThirdParty: true }; t = !t.InheritsMembers || t.Base is null ? null : mapping.FindType(t.Base))
      foreach (var (sort, list) in new[] { ("p", t.Properties), ("e", t.Events), ("m", t.Methods) })
        foreach (var m in list)
          if (seen.Add(sort + m.Source))
            members.Add(m);
    return members;
  }

  private static string Simple(string name) => name[(name.LastIndexOf('.') + 1)..];

  private static string Name(WinFormsTier tier) => tier.ToString().ToLowerInvariant();

  private static string Fallback(WinFormsFallback fallback) => fallback switch {
    WinFormsFallback.Placeholder => "placeholder",
    WinFormsFallback.Shim => "shim",
    _ => "`#if WINFORMS_ORIGINAL`",
  };
}

[TestFixture]
internal sealed class WinFormsThirdPartyCoverageTests {
  [Test]
  public void Given_TheShippedFiles_Then_TheCommittedThirdPartyDocumentIsCurrent() {
    var files = WinFormsShippedMappingTests.Files().Select(WinFormsMappingFile.Load).OrderBy(f => f.Suite.Name, StringComparer.Ordinal).ToList();
    var expected = WinFormsThirdPartyCoverage.Render(files).ReplaceLineEndings("\n");
    var path = Path.Combine(WinFormsShippedMappingTests.RepositoryRoot(), "docs", "winforms-import-third-party.md");
    if (Environment.GetEnvironmentVariable("NATIVEFORMS_REGENERATE_DOCS") == "1")
      File.WriteAllText(path, expected);

    Assert.That(File.Exists(path), Is.True, $"{path} is missing; regenerate with NATIVEFORMS_REGENERATE_DOCS=1.");
    Assert.That(File.ReadAllText(path).ReplaceLineEndings("\n"), Is.EqualTo(expected),
      "docs/winforms-import-third-party.md is stale; regenerate with NATIVEFORMS_REGENERATE_DOCS=1.");
  }
}
