namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#473: the mapping files shipped with the designer, checked against the toolkit like the built-in table.</summary>
[TestFixture]
internal sealed class WinFormsShippedMappingTests {
  internal static string Shipped => Path.Combine(AppContext.BaseDirectory, "mappings");

  internal static IEnumerable<string> Files() => Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "mappings"), "*.json").Order(StringComparer.Ordinal);

  /// <summary>The built-in table with one shipped file over it.</summary>
  internal static WinFormsMapping With(string name)
    => WinFormsMappingFile.Merge(WinFormsMapping.Default, [WinFormsMappingFile.Load(Path.Combine(Shipped, name))]);

  [Test]
  public void Given_TheDesignersOutput_Then_EverySourceMappingFileShipsNextToIt() {
    var source = Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "NativeForms.Design", "Import", "Mappings"), "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal);

    Assert.That(Files().Select(Path.GetFileName), Is.EqualTo(source).And.Not.Empty);
    Assert.That(new WinFormsMappingSources().ShippedDirectory, Is.EqualTo(Shipped));
  }

  [TestCaseSource(nameof(Names))]
  public void Given_AShippedFile_Then_EveryToolkitNameAndRuleChecksOut(string name) {
    var file = WinFormsMappingFile.Load(Path.Combine(Shipped, name));
    var mapping = WinFormsMappingFile.Merge(WinFormsMapping.Default, [file]);

    var problems = WinFormsMappingValidator.Validate(mapping, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
      Assert.That(file.Types.Count > 0, Is.EqualTo(file.Suite.Port is null), "a ported suite keeps its types, any other lists them");
      Assert.That(file.Suite.Namespaces, Is.Not.Empty);
      Assert.That(file.Types.Select(t => t.Source).Concat(file.Enums.Select(e => e.Source)), Has.All.Matches<string>(s => file.Suite.Contains(s)),
        "every type lies in the suite's namespaces");
    });
  }

  [Test]
  public void Given_AllShippedFiles_Then_TheyLoadTogether() {
    var mapping = new WinFormsMappingSources { ShippedDirectory = Shipped, ProfileDirectory = null, ReadProjectFolder = false }.Load([], out var files);

    Assert.That(files.Select(f => f.File.Suite.Name), Is.Unique);
    Assert.That(mapping.Suites, Has.Count.EqualTo(files.Count));
  }

  [Test]
  public void Given_TheTwoKryptonFiles_Then_TheyMapTheSameTypesInTheirNamespaces() {
    var current = WinFormsMappingFile.Load(Path.Combine(Shipped, "krypton.json"));
    var legacy = WinFormsMappingFile.Load(Path.Combine(Shipped, "krypton-componentfactory.json"));
    static string Written(WinFormsMappingFile file, string from) {
      var text = File.ReadAllText(file.Path);
      var types = text.IndexOf("\"types\"", StringComparison.Ordinal);
      return System.Text.RegularExpressions.Regex.Replace(text[types..].Replace(from + ".", "NS.", StringComparison.Ordinal), @"\s+", " ");
    }

    Assert.That(Written(legacy, "ComponentFactory.Krypton.Toolkit"), Is.EqualTo(Written(current, "Krypton.Toolkit")),
      "a change to one Krypton file goes into the other");
  }

  [Test]
  public void Given_TheSchemaForEditors_Then_ItListsTheSettingsTheReaderTakes() {
    using var schema = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "schemas", "winforms-mapping.schema.json")));
    var root = schema.RootElement;
    var defs = root.GetProperty("$defs");
    static string[] Keys(System.Text.Json.JsonElement e) => [.. e.GetProperty("properties").EnumerateObject().Select(p => p.Name)];
    var member = defs.GetProperty("member").GetProperty("oneOf")[1];

    Assert.Multiple(() => {
      Assert.That(Keys(root), Is.EquivalentTo(WinFormsMappingFile.FileKeys));
      Assert.That(Keys(root.GetProperty("properties").GetProperty("packages")), Is.EquivalentTo(WinFormsMappingFile.PackagesKeys));
      Assert.That(Keys(root.GetProperty("properties").GetProperty("packages").GetProperty("properties").GetProperty("add").GetProperty("items")), Is.EquivalentTo(WinFormsMappingFile.PackageKeys));
      Assert.That(Keys(defs.GetProperty("type")), Is.EquivalentTo(WinFormsMappingFile.TypeKeys));
      Assert.That(Keys(member), Is.EquivalentTo(WinFormsMappingFile.MemberKeys));
      Assert.That(Keys(member.GetProperty("properties").GetProperty("rule")), Is.EquivalentTo(WinFormsMappingFile.RuleKeys));
      Assert.That(member.GetProperty("properties").GetProperty("conversion").GetProperty("enum").EnumerateArray().Select(e => e.GetString()),
        Is.EqualTo(WinFormsMappingFile.Conversions.Select(c => c.Name)));
      Assert.That(Keys(defs.GetProperty("enum")), Is.EquivalentTo(WinFormsMappingFile.EnumKeys));
      Assert.That(root.GetProperty("properties").GetProperty("format").GetProperty("const").GetInt32(), Is.EqualTo(WinFormsMappingFile.FormatVersion));
    });
  }

  [Test]
  public void Given_AShippedFile_Then_ItsSchemaLinkLeadsToTheSchema() {
    foreach (var source in Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "NativeForms.Design", "Import", "Mappings"), "*.json")) {
      using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(source));
      var link = json.RootElement.GetProperty("$schema").GetString()!;
      Assert.That(File.Exists(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, link))), Is.True, source);
    }
  }

  private static IEnumerable<string> Names() => Files().Select(f => Path.GetFileName(f)!);

  internal static string RepositoryRoot() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    return root?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
  }
}
