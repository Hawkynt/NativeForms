namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#473: the external mapping-file format, its errors and the precedence of the places files come from.</summary>
[TestFixture]
internal sealed class WinFormsMappingFileTests {
  private static readonly WinFormsMapping Empty = new(1, [], []);

  internal const string VendorGrid = """
    {
      // A third-party grid that the toolkit's grid covers.
      "format": 1,
      "name": "Vendor",
      "version": 3,
      "namespaces": ["Vendor"],
      "packages": { "remove": ["Vendor.Controls"], "add": [{ "id": "Vendor.Shim", "version": "1.0.0" }] },
      "types": [
        {
          "source": "Vendor.Grid",
          "base": "System.Windows.Forms.Control",
          "target": "DataGridView",
          "note": "The vendor's grid.",
          "properties": [
            "ReadOnly",
            { "source": "AllowEdit", "kind": "translate", "rule": { "set": "{target}.ReadOnly = !{value};", "get": "!{target}.ReadOnly" } },
            { "source": "Caption", "kind": "rename", "target": "Text" },
            { "source": "Lines", "kind": "convert", "conversion": "enum" },
            { "source": "Skin", "kind": "drop", "note": "The vendor's skins; NativeForms draws the platform theme." },
            { "source": "Values.Text", "kind": "rename", "target": "Text" },
            { "source": "DataMember", "kind": "unsupported", "fallback": "conditionalCode", "note": "No currency manager." },
            { "source": "UseWaitCursor", "kind": "compat" },
          ],
          "events": [
            "Click",
            { "source": "RowClick", "kind": "rename", "target": "CellClick", "conversion": "eventArgs", "args": "DataGridViewCellEventArgs", "note": "The row is e.RowIndex." },
            { "source": "Pressed", "kind": "translate", "rule": { "event": "Click", "args": "{e}" } },
          ],
          "methods": [
            { "source": "ClearRows", "kind": "translate", "rule": { "call": "{target}.Rows.Clear();" } },
          ],
        },
        { "source": "Vendor.Ribbon", "base": "System.Windows.Forms.Control", "fallback": "placeholder", "note": "No such ribbon yet." },
      ],
      "enums": [
        { "source": "Vendor.GridLines", "target": "Hawkynt.NativeForms.DataGridViewCellBorderStyle", "members": { "None": "None", "Both": "Single", "Dotted": null } },
      ],
    }
    """;

  [Test]
  public void Given_AFileListingAGetterOnlyMember_Then_ItMapsAndValidatesWithoutACatalogEntry() {
    // A member WinForms only reads is a plain name in a file, as any other; no catalog entry is asked for.
    var builtIn = WinFormsMapping.Default;
    var grid = builtIn.FindType("DataGridView")!;
    var without = new WinFormsMapping(builtIn.Version, [
      .. builtIn.Types.Where(t => t.Name != "DataGridView"),
      grid with { Properties = [.. grid.Properties.Where(p => p.Source != "SelectedCells")] },
    ], builtIn.Enums);
    var file = WinFormsMappingFile.Parse("""
      { "format": 1, "name": "Reads", "version": 1, "types": [ { "source": "System.Windows.Forms.DataGridView", "properties": [ "SelectedCells" ] } ] }
      """, "reads.json");

    var mapping = WinFormsMappingFile.Merge(without, [file]);
    var problems = WinFormsMappingValidator.Validate(mapping, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(mapping.FindProperty("DataGridView", "SelectedCells")?.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    });
  }

  [Test]
  public void Given_AFileWithEveryTier_Then_ItReadsIntoTheTableVocabulary() {
    var file = WinFormsMappingFile.Parse(VendorGrid, "vendor.json");
    var mapping = WinFormsMappingFile.Merge(WinFormsMapping.Default, [file]);
    var grid = mapping.FindType("Vendor.Grid")!;

    Assert.Multiple(() => {
      Assert.That(file.Suite, Is.EqualTo(file.Suite with { Name = "Vendor", Version = 3 }));
      Assert.That(file.Suite.Namespaces, Is.EqualTo(new[] { "Vendor" }));
      Assert.That(file.Suite.RemovePackages, Is.EqualTo(new[] { "Vendor.Controls" }));
      Assert.That(file.Suite.AddPackages, Is.EqualTo(new[] { new WinFormsPackage("Vendor.Shim", "1.0.0") }));
      Assert.That(grid.Target, Is.EqualTo("DataGridView"));
      Assert.That(grid.FullTarget, Is.EqualTo("Hawkynt.NativeForms.DataGridView"));
      Assert.That(grid.Origin, Is.EqualTo("vendor.json(9)"));
      Assert.That(grid.IsThirdParty, Is.True);
      Assert.That(mapping.FindProperty("Vendor.Grid", "ReadOnly"), Is.EqualTo(new WinFormsMemberMap("ReadOnly", WinFormsMemberKind.Same, "ReadOnly")));
      Assert.That(mapping.FindProperty("Vendor.Grid", "AllowEdit")!.Translation, Is.EqualTo(new WinFormsTranslation { Set = "{target}.ReadOnly = !{value};", Get = "!{target}.ReadOnly" }));
      Assert.That(mapping.FindProperty("Vendor.Grid", "Caption")!.Target, Is.EqualTo("Text"));
      Assert.That(mapping.FindProperty("Vendor.Grid", "Lines"), Is.EqualTo(new WinFormsMemberMap("Lines", WinFormsMemberKind.Convert, "Lines", WinFormsConversion.Enum)));
      Assert.That(mapping.FindProperty("Vendor.Grid", "Skin")!.Tier, Is.EqualTo(WinFormsTier.Drop));
      Assert.That(mapping.FindProperty("Vendor.Grid", "DataMember")!.Fallback, Is.EqualTo(WinFormsFallback.ConditionalCode));
      Assert.That(mapping.FindProperty("Vendor.Grid", "UseWaitCursor")!.Tier, Is.EqualTo(WinFormsTier.Compat));
      Assert.That(mapping.FindPath("Vendor.Grid", "Values.Text")!.Target, Is.EqualTo("Text"));
      Assert.That(mapping.FindPath("Vendor.Grid", "Skin.Back.Color1")!.Kind, Is.EqualTo(WinFormsMemberKind.Drop), "a nested member falls to its leading part");
      Assert.That(mapping.FindProperty("Vendor.Grid", "Dock")!.Target, Is.EqualTo("Dock"), "inherited from the built-in Control entry");
      Assert.That(mapping.FindEvent("Vendor.Grid", "RowClick"), Is.EqualTo(new WinFormsMemberMap("RowClick", WinFormsMemberKind.Rename, "CellClick", WinFormsConversion.EventArgs, "The row is e.RowIndex.", Args: "DataGridViewCellEventArgs")));
      Assert.That(mapping.FindEvent("Vendor.Grid", "Pressed")!.Translation!.Event, Is.EqualTo("Click"));
      Assert.That(mapping.FindMethod("Vendor.Grid", "ClearRows")!.Translation!.Call, Is.EqualTo("{target}.Rows.Clear();"));
      Assert.That(mapping.FindType("Vendor.Ribbon")!.Fallback, Is.EqualTo(WinFormsFallback.Placeholder));
      Assert.That(mapping.FindEnum("Vendor.GridLines")!.Map("Both"), Is.EqualTo("Single"));
      Assert.That(mapping.FindEnum("Vendor.GridLines")!.Map("Dotted"), Is.Null);
      Assert.That(mapping.FindType("Grid"), Is.Not.SameAs(grid), "a third-party type is not found by its simple name alone");
      Assert.That(mapping.Resolve("Grid", ["System", "Vendor"]), Is.EqualTo("Vendor.Grid"));
      Assert.That(mapping.FindSuite("Vendor.Grid")!.Name, Is.EqualTo("Vendor"));
      Assert.That(mapping.FindSuite("VendorX.Grid"), Is.Null);
      Assert.That(mapping.FindType("Button")!.Source, Is.EqualTo("System.Windows.Forms.Button"), "the built-in table stays underneath");
    });
  }

  [Test]
  public void Given_TheBuiltInTable_Then_TheFormatExpressesAllOfIt() {
    var text = WinFormsMappingFile.Write(WinFormsMapping.Default, "System.Windows.Forms", WinFormsMapping.CurrentVersion);
    var file = WinFormsMappingFile.Parse(text, "builtin.json");
    var read = WinFormsMappingFile.Merge(Empty, [file]);

    Assert.That(read.Types, Has.Count.EqualTo(WinFormsMapping.Default.Types.Count));
    Assert.Multiple(() => {
      foreach (var (original, copy) in WinFormsMapping.Default.Types.Zip(read.Types)) {
        Assert.That(copy with { Properties = [], Events = [], Methods = [], Origin = null }, Is.EqualTo(original with { Properties = [], Events = [], Methods = [] }), original.Source);
        Assert.That(copy.Properties, Is.EqualTo(original.Properties), original.Source + " properties");
        Assert.That(copy.Events, Is.EqualTo(original.Events), original.Source + " events");
        Assert.That(copy.Methods, Is.EqualTo(original.Methods), original.Source + " methods");
      }

      Assert.That(read.Enums.Select(e => (e.Source, e.Target)), Is.EqualTo(WinFormsMapping.Default.Enums.Select(e => (e.Source, e.Target))));
      foreach (var (original, copy) in WinFormsMapping.Default.Enums.Zip(read.Enums))
        Assert.That(copy.Members, Is.EqualTo(original.Members), original.Source);
      Assert.That(WinFormsMappingFile.Write(read, "System.Windows.Forms", WinFormsMapping.CurrentVersion), Is.EqualTo(text), "written again, the same text");
    });
  }

  private const string Head = """
    {
      "format": 1,
      "name": "Vendor",
      "version": 1,
      "types": [

    """;

  // Each case: the lines after Head (the type list's items; line 6 is the first), and the error expected.
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView" """, "bad.json(7,", "Not valid JSON")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "colour": "red" }""", "bad.json(6,", "'colour' is not a setting here")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Text", "kind": "same-ish" }] }""", "bad.json(6,", "'same-ish' is no kind")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Caption", "kind": "rename" }] }""", "bad.json(6,", "Caption: a rename needs a target.")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Skin", "kind": "drop" }] }""", "Skin: a drop mapping needs a note why.")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Mdi", "kind": "unsupported", "note": "No MDI." }] }""", "Mdi: an unsupported mapping needs a fallback")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Edit", "kind": "translate", "rule": { "set": "{target}.ReadOnly = !{valu};" } }] }""", "set: {valu} is no placeholder here")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Edit", "kind": "translate", "rule": { "set": "{target}.ReadOnly = " } }] }""", "set: not C# statements")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Edit", "kind": "translate", "rule": { "call": "{target}.Clear();" } }] }""", "A property rule has only set and get, not call.")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "events": [{ "source": "Row", "kind": "convert", "conversion": "eventArgs" }] }""", "Row: an eventArgs conversion needs args")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": ["Text", "Text"] }""", "bad.json(6,", "Vendor.Grid.Text is listed twice under properties")]
  [TestCase("""{ "source": "Grid", "target": "DataGridView" }""", "'Grid' is not a full type name")]
  [TestCase("""{ "source": "Vendor.Ribbon" }""", "Vendor.Ribbon has no target, so it needs a fallback")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView" },""" + "\n" + """    { "source": "Vendor.Grid", "target": "ListView" }""", "bad.json(7,", "Vendor.Grid is listed twice in this file (first on line 6)")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "isBase": "yes" }""", "isBase must be true or false")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Hotkey", "kind": "convert", "conversion": "chord" }] }""", "'chord' is no conversion; use enum, font, image, cursor, uri, eventArgs or shortcut.")]
  [TestCase("""{ "source": "Vendor.Grid", "target": "DataGridView", "properties": [{ "source": "Edit", "kind": "translate", "rule": { "structure": "Rewrites the form." } }] }""",
    "Vendor.Grid.Edit: structure refers to the built-in conversion of the controls .NET removed; Vendor.Grid is none of them")]
  [TestCase("""{ "source": "System.Windows.Forms.ToolBar", "properties": [{ "source": "Wrappable", "kind": "translate", "rule": { "structure": "Mine.", "set": "{target}.Text = null;" } }] }""",
    "A structure rule has no template; the built-in conversion writes the code, not set.")]
  public void Given_AMalformedFile_Then_TheErrorNamesFileLineAndProblem(string items, params string[] expected) {
    var json = Head + "    " + items + "\n  ],\n}\n";

    var error = Assert.Throws<WinFormsMappingException>(() => WinFormsMappingFile.Merge(WinFormsMapping.Default, [WinFormsMappingFile.Parse(json, "bad.json")]))!;

    Assert.That(error.Errors.Select(e => e.ToString()), Has.Some.Matches<string>(s => expected.All(x => s.Contains(x, StringComparison.Ordinal))),
      string.Join(Environment.NewLine, error.Errors));
    Assert.That(error.Message, Does.Contain("bad.json("));
  }

  [Test]
  public void Given_AShortcutConversionAndAStructureRule_Then_TheyReadAsTheBuiltInConversionsTheyName() {
    var file = WinFormsMappingFile.Parse(Head + """
          { "source": "Vendor.MenuItem", "base": "System.Windows.Forms.MenuItem", "target": "ToolStripMenuItem", "properties": [
            { "source": "Hotkey", "kind": "convert", "target": "ShortcutKeys", "conversion": "shortcut" } ] },
          { "source": "System.Windows.Forms.ToolBar", "properties": [
            { "source": "Wrappable", "kind": "translate", "rule": { "structure": "Our own words." } } ] }
        ],
      }
      """, "builtins.json");

    var mapping = WinFormsMappingFile.Merge(WinFormsMapping.Default, [file]);

    Assert.Multiple(() => {
      Assert.That(mapping.FindProperty("Vendor.MenuItem", "Hotkey"), Is.EqualTo(new WinFormsMemberMap("Hotkey", WinFormsMemberKind.Convert, "ShortcutKeys", WinFormsConversion.Shortcut)));
      Assert.That(mapping.FindProperty("System.Windows.Forms.ToolBar", "Wrappable")!.Translation, Is.EqualTo(new WinFormsTranslation { Structure = "Our own words." }));
    });
  }

  [Test]
  public void Given_AWrongFormatOrMissingHeader_Then_TheFileIsRejected() {
    var future = Assert.Throws<WinFormsMappingException>(() => WinFormsMappingFile.Parse("""{ "format": 2, "name": "V", "version": 1 }""", "v.json"))!;
    var bare = Assert.Throws<WinFormsMappingException>(() => WinFormsMappingFile.Parse("""{ "types": [] }""", "v.json"))!;
    var empty = Assert.Throws<WinFormsMappingException>(() => WinFormsMappingFile.Parse("", "v.json"))!;

    Assert.Multiple(() => {
      Assert.That(future.Errors.Single().ToString(), Is.EqualTo("v.json(1,13): format 2 is not supported; this reader understands format 1."));
      Assert.That(bare.Errors.Select(e => e.Message), Has.Some.StartsWith("format is required").And.Some.EqualTo("name is required.").And.Some.StartsWith("version is required"));
      Assert.That(empty.Errors, Is.Not.Empty);
    });
  }

  [Test]
  public void Given_ABaseNoTableLists_Then_TheMergeNamesTheTypesLine() {
    var file = WinFormsMappingFile.Parse(Head + """
          { "source": "Vendor.Grid", "base": "Vendor.GridBase", "target": "DataGridView" }
        ],
      }
      """, "base.json");

    var error = Assert.Throws<WinFormsMappingException>(() => WinFormsMappingFile.Merge(WinFormsMapping.Default, [file]))!;

    Assert.That(error.Errors.Single().ToString(), Is.EqualTo("base.json(6,1): Vendor.Grid: the base Vendor.GridBase has no entry, neither built in nor in a mapping file."));
  }

  [Test]
  public void Given_FilesInEveryPlace_Then_LaterPlacesTakePrecedence() {
    var root = Directory.CreateTempSubdirectory("nf-mapping-");
    try {
      string Folder(string name) => Directory.CreateDirectory(Path.Combine(root.FullName, name)).FullName;
      var shipped = Folder("shipped");
      var profile = Folder("profile");
      var project = Folder("project");
      var mappings = Directory.CreateDirectory(Path.Combine(project, WinFormsMappingSources.ProjectFolder)).FullName;
      var cli = Folder("cli");
      static string Grid(string version, string target, string members) => $$"""
        { "format": 1, "name": "Vendor", "version": {{version}}, "types": [ { "source": "Vendor.Grid", "base": "System.Windows.Forms.Control", "target": "{{target}}", "properties": [ {{members}} ] } ] }
        """;
      File.WriteAllText(Path.Combine(shipped, "vendor.json"), Grid("1", "ListView", """ "ReadOnly", { "source": "Caption", "kind": "rename", "target": "Text" } """));
      File.WriteAllText(Path.Combine(profile, "vendor.json"), Grid("2", "ListView", """ { "source": "Caption", "kind": "drop", "note": "Mine." } """));
      File.WriteAllText(Path.Combine(mappings, "vendor.json"), Grid("3", "DataGridView", """ { "source": "Skin", "kind": "drop", "note": "Ours." } """));
      File.WriteAllText(Path.Combine(cli, "a.json"), """
        { "format": 1, "name": "Vendor", "version": 4, "types": [ { "source": "Vendor.Grid", "note": "From the command line." } ] }
        """);
      var sources = new WinFormsMappingSources { ShippedDirectory = shipped, ProfileDirectory = profile, Files = [cli] };

      var mapping = sources.Load([project], out var files);
      var grid = mapping.FindType("Vendor.Grid")!;

      Assert.Multiple(() => {
        Assert.That(files.Select(f => (f.Source, f.File.Suite.Version)), Is.EqualTo(new[] {
          (WinFormsMappingSource.Shipped, 1), (WinFormsMappingSource.Profile, 2), (WinFormsMappingSource.Project, 3), (WinFormsMappingSource.Explicit, 4) }));
        Assert.That(grid.Target, Is.EqualTo("DataGridView"), "the project folder overrides the target");
        Assert.That(grid.Note, Is.EqualTo("From the command line."), "the named file overrides the note, keeping the rest");
        Assert.That(grid.Base, Is.EqualTo("System.Windows.Forms.Control"));
        Assert.That(mapping.FindProperty("Vendor.Grid", "ReadOnly")!.Kind, Is.EqualTo(WinFormsMemberKind.Same), "kept from the shipped file");
        Assert.That(mapping.FindProperty("Vendor.Grid", "Caption")!.Note, Is.EqualTo("Mine."), "the profile replaces the shipped member");
        Assert.That(mapping.FindProperty("Vendor.Grid", "Skin")!.Note, Is.EqualTo("Ours."));
        Assert.That(grid.Origin, Does.StartWith(Path.Combine(cli, "a.json")));
        Assert.That(WinFormsMappingSources.None.Load([project]), Is.SameAs(WinFormsMapping.Default), "no folder, no file: the built-in table");
        Assert.That(new WinFormsMappingSources { ShippedDirectory = shipped, ProfileDirectory = null, ReadProjectFolder = false }.Load([project]).FindType("Vendor.Grid")!.Target,
          Is.EqualTo("ListView"));
      });

      var missing = Assert.Throws<WinFormsMappingException>(() => (WinFormsMappingSources.None with { Files = [Path.Combine(cli, "nope.json")] }).Load())!;
      Assert.That(missing.Errors.Single().Message, Is.EqualTo("The mapping file does not exist."));

      File.WriteAllText(Path.Combine(mappings, "broken.json"), "{ \"format\": 1,\n  \"name\": \"Broken\", \"version\": 1, \"types\": [ { } ] }");
      var broken = Assert.Throws<WinFormsMappingException>(() => sources.Load([project]))!;
      Assert.That(broken.Errors.Select(e => e.ToString()), Has.Some.StartsWith(Path.Combine(mappings, "broken.json") + "(2,"));
    } finally {
      root.Delete(true);
    }
  }
}
