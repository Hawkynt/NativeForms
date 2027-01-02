using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#473: third-party controls through mapping files, and the report for those without one.</summary>
[TestFixture]
internal sealed class WinFormsThirdPartyTests : ImportFixture {
  internal const string GridMapping = """
    {
      "format": 1,
      "name": "Vendor",
      "version": 1,
      "namespaces": ["Vendor"],
      "packages": { "remove": ["Vendor.Controls"], "add": [{ "id": "Vendor.NativeForms", "version": "2.0.0" }] },
      "types": [
        {
          "source": "Vendor.Grid",
          "base": "System.Windows.Forms.Control",
          "target": "DataGridView",
          "properties": [
            "ReadOnly",
            { "source": "AllowEdit", "kind": "translate", "rule": { "set": "{target}.ReadOnly = !{value};", "get": "!{target}.ReadOnly" } },
            { "source": "Caption", "kind": "rename", "target": "Text" },
            { "source": "Values.Text", "kind": "rename", "target": "Text" },
            { "source": "Lines", "kind": "rename", "target": "CellBorderStyle", "conversion": "enum" },
            { "source": "Skin", "kind": "drop", "note": "The vendor's skins; NativeForms draws the platform theme." },
            { "source": "LookAndFeel", "kind": "drop", "note": "The vendor's skins; NativeForms draws the platform theme." },
            { "source": "DataMember", "kind": "unsupported", "fallback": "conditionalCode", "note": "No currency manager." },
          ],
          "events": [
            { "source": "RowClick", "kind": "rename", "target": "CellClick", "conversion": "eventArgs", "args": "DataGridViewCellEventArgs", "note": "The row is e.RowIndex." },
          ],
          "methods": [
            { "source": "ClearRows", "kind": "translate", "rule": { "call": "{target}.Items.Clear();" } },
            { "source": "BeginUpdate", "kind": "drop", "note": "The toolkit's grid repaints once per change batch on its own." },
            { "source": "EndUpdate", "kind": "drop", "note": "The toolkit's grid repaints once per change batch on its own." },
          ],
        },
        { "source": "Vendor.RowEventArgs", "target": "DataGridViewCellEventArgs", "note": "Its row is the cell's row." },
      ],
      "enums": [
        { "source": "Vendor.GridLines", "target": "Hawkynt.NativeForms.DataGridViewCellBorderStyle", "members": { "None": "None", "Both": "Single", "Dotted": null } },
      ],
    }
    """;

  private const string GridDesigner = """
    namespace Store;
    partial class Home {
      private System.ComponentModel.IContainer components = null;
      private void InitializeComponent() {
        this.orders = new Vendor.Grid();
        ((System.ComponentModel.ISupportInitialize)(this.orders)).BeginInit();
        this.SuspendLayout();
        this.orders.Dock = System.Windows.Forms.DockStyle.Fill;
        this.orders.Name = "orders";
        this.orders.ReadOnly = true;
        this.orders.Caption = "Orders";
        this.orders.Values.Text = "Open orders";
        this.orders.Lines = Vendor.GridLines.Both;
        this.orders.Skin = Vendor.Skins.Office2019;
        this.orders.LookAndFeel.UseDefaultLookAndFeel = false;
        this.orders.DataMember = "Orders";
        this.orders.RowClick += new System.EventHandler<Vendor.RowEventArgs>(this.OnRow);
        this.ClientSize = new System.Drawing.Size(400, 300);
        this.Controls.Add(this.orders);
        this.Name = "Home";
        ((System.ComponentModel.ISupportInitialize)(this.orders)).EndInit();
        this.ResumeLayout(false);
      }

      private Vendor.Grid orders;
    }
    """;

  private const string GridCode = """
    using System.Windows.Forms;
    using Vendor;
    namespace Store;
    partial class Home : Form {
      public Home() { InitializeComponent(); }

      void OnRow(object sender, RowEventArgs e) { }

      void Reload(Grid grid) {
        grid.BeginUpdate();
        grid.ClearRows();
        orders.AllowEdit = false;
        var editable = orders.AllowEdit;
        orders.Lines = GridLines.None;
        grid.EndUpdate();
      }
    }
    """;

  private static WinFormsMapping Mapping(string json = GridMapping)
    => WinFormsMappingFile.Merge(WinFormsMapping.Default, [WinFormsMappingFile.Parse(json, "vendor.json")]);

  [Test]
  public void Given_AMappingFileForVendorGrid_Then_TheFormImportsWithTheGrid() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Home.Designer.cs"] = GridDesigner,
      ["Home.cs"] = GridCode,
    }, referenceDirectory: WinFormsReference.Instance.Folder, mapping: Mapping());
    var designer = result.Files["Home.Designer.cs"];
    var code = result.Files["Home.cs"];

    WinFormsConversionTests.Compile(result.Files);
    var doc = DesignDocument.Parse(designer);
    Assert.That(doc.Diagnostics, Is.Empty, designer);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    var grid = (DataGridView)scene.Find("orders")!;
    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("Vendor."), designer);
      Assert.That(code, Does.Not.Contain("using Vendor;").And.Not.Contain("Grid grid"), code);
      Assert.That(grid.ReadOnly, Is.True);
      Assert.That(grid.Text, Is.EqualTo("Open orders"), "Values.Text renamed to Text, after Caption");
      Assert.That(grid.CellBorderStyle, Is.EqualTo(DataGridViewCellBorderStyle.Single), "through the file's enum map");
      Assert.That(grid.Dock, Is.EqualTo(DockStyle.Fill), "Control's members come from the built-in table");
      Assert.That(designer, Does.Contain("this.orders.CellClick += this.OnRow;"));
      Assert.That(code, Does.Contain("DataGridViewCellEventArgs e"), "the handler takes the toolkit's arguments");
      Assert.That(code, Does.Contain("grid.Items.Clear();").And.Contain("orders.ReadOnly = !false;").And.Contain("!orders.ReadOnly"), code);
      Assert.That(code, Does.Contain("DataGridViewCellBorderStyle.None"));
      Assert.That(code, Does.Not.Contain("BeginUpdate").And.Not.Contain("EndUpdate").Or.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Item.Contains("Skin", StringComparison.Ordinal) || i.Item.Contains("LookAndFeel", StringComparison.Ordinal)).Select(i => i.Outcome),
        Is.EqualTo(new[] { MigrationOutcome.Adjusted, MigrationOutcome.Adjusted }), "both dropped, each with its line");
      Assert.That(result.Report.Items.Single(i => i.Item == "orders.DataMember").Outcome, Is.EqualTo(MigrationOutcome.Fallback));
      Assert.That(result.Report.Items.Any(i => i.Item == "Vendor.Grid" && i.Detail.Contains("vendor.json", StringComparison.Ordinal)), Is.True,
        "the report names the mapping file that mapped the type");
      Assert.That(result.UsesSuites.Select(s => s.Name), Is.EqualTo(new[] { "Vendor" }));
      Assert.That(DesignRenderer.Render(scene, 1, (w, h, color) => new SoftwareBitmapSurface(w, h, color)).Argb.Distinct().Count(), Is.GreaterThan(1));
    });
  }

  [Test]
  public void Given_NoMappingFile_Then_TheReportGroupsTheVendorsTypesAndCountsTheMembersUsed() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Home.Designer.cs"] = GridDesigner + """

        partial class Home {
          private Vendor.Charts.Pie pie;
          private Vendor.Grid totals;
          private Acme.Gauge gauge;
          private Store.Badge badge;
        }
        """,
      ["Home.cs"] = GridCode,
      ["Badge.cs"] = "namespace Store; class Badge : System.Windows.Forms.Label { }",
    }, referenceDirectory: WinFormsReference.Instance.Folder, mapping: WinFormsMapping.Default);

    var vendor = result.Report.Items.Where(i => i.Item.StartsWith("Vendor", StringComparison.Ordinal) && i.Line == 0).ToList();
    Assert.Multiple(() => {
      Assert.That(vendor, Has.Count.EqualTo(1), string.Join("\n", result.Report.Items));
      Assert.That(vendor[0].Item, Is.EqualTo("Vendor (third-party): 2 types without a mapping"));
      Assert.That(vendor[0].Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(vendor[0].Detail, Does.Contain("Vendor.Grid: 2 fields, 13 member uses (AllowEdit ×2, Lines ×2, Caption ×1").And.Contain("AllowEdit ×2").And.Contain("Lines ×2")
        .And.Contain("Vendor.Charts.Pie: 1 field, 0 member uses"), vendor[0].Detail);
      Assert.That(vendor[0].Detail, Does.Contain("docs/winforms-import-mapping-files.md"));
      Assert.That(result.Report.Items.Single(i => i.Item.StartsWith("Acme", StringComparison.Ordinal) && i.Line == 0).Item, Is.EqualTo("Acme (third-party): 1 type without a mapping"));
      Assert.That(result.Report.Items.Where(i => i.Line == 0).Select(i => i.Item), Has.None.Contains("Store"), "the project's own types are not third-party");
    });
  }

  [Test]
  public void Given_ASuiteNamespaceWithoutAMappingForTheType_Then_AControlBecomesAPlaceholderAndAComponentIsGuarded() {
    var mapping = Mapping();
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Home.Designer.cs"] = """
        namespace Store;
        partial class Home {
          private void InitializeComponent() {
            this.ribbon = new Vendor.Ribbon();
            this.skins = new Vendor.SkinManager();
            this.ribbon.Dock = System.Windows.Forms.DockStyle.Top;
            this.ribbon.Pages = 3;
            this.skins.Theme = "Dark";
            this.Controls.Add(this.ribbon);
          }

          private Vendor.Ribbon ribbon;
          private Vendor.SkinManager skins;
        }
        """,
      ["Home.cs"] = "namespace Store; partial class Home : System.Windows.Forms.Form { }",
    }, referenceDirectory: WinFormsReference.Instance.Folder, mapping: mapping);
    var designer = result.Files["Home.Designer.cs"];

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("[global::Hawkynt.NativeForms.ComponentModel.MigratedFrom(\"Vendor.Ribbon\")]"), designer);
      Assert.That(designer.ReplaceLineEndings("\n"), Does.Contain("#if WINFORMS_ORIGINAL\n  private Vendor.SkinManager skins;"), designer);
      Assert.That(result.Report.Items.Single(i => i.Item == "ribbon (Ribbon)").Outcome, Is.EqualTo(MigrationOutcome.Fallback));
      Assert.That(result.Report.Items.Single(i => i.Item == "ribbon (Ribbon)").Detail, Does.Contain("Vendor"));
      Assert.That(result.Report.Items.Single(i => i.Item == "skins (SkinManager)").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(result.Report.Items.Single(i => i.Item == "Vendor (third-party): 2 types without a mapping").Detail, Does.Contain("Vendor.Ribbon: 1 field, 2 member uses"));
    });
  }

  [Test]
  public async Task Given_AProjectWithItsOwnMappingFolder_Then_TheImportUsesItAndSwapsThePackages() {
    this.Write("Store.csproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <UseWindowsForms>true</UseWindowsForms>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
        </PropertyGroup>
        <ItemGroup>
          <PackageReference Include="Vendor.Controls" Version="23.1.4" />
          <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Home.Designer.cs", GridDesigner);
    this.Write("Home.cs", GridCode);
    this.Write(Path.Combine(".nativeforms", "mappings", "vendor.json"), GridMapping);

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Store.csproj"), new() {
      OutputDirectory = this.Output, Mappings = WinFormsMappingSources.None with { ReadProjectFolder = true },
    });

    var packages = this.Packages();
    Assert.Multiple(() => {
      Assert.That(this.Read("Home.Designer.cs"), Does.Contain("new global::Hawkynt.NativeForms.DataGridView()").Or.Contain("new DataGridView()"));
      Assert.That(packages.Keys, Does.Not.Contain("Vendor.Controls"));
      Assert.That(packages, Does.ContainKey("Newtonsoft.Json"));
      Assert.That(packages["Vendor.NativeForms"], Is.EqualTo("2.0.0"));
      Assert.That(result.Report.Items.Any(i => i.Item == "PackageReference" && i.Detail.Contains("Vendor", StringComparison.Ordinal)), Is.True);
      Assert.That(result.Report.Items.Any(i => i.Item == "vendor.json" && i.Detail.Contains("project", StringComparison.Ordinal)), Is.True,
        string.Join("\n", result.Report.Items));
    });
  }

  [Test]
  public async Task Given_AMalformedProjectMappingFile_Then_TheImportStopsWithItsLine() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.Designer.cs", GridDesigner);
    this.Write("Home.cs", GridCode);
    this.Write(Path.Combine(".nativeforms", "mappings", "vendor.json"), GridMapping.Replace("\"kind\": \"rename\", \"target\": \"Text\" }", "\"kind\": \"renamed\" }", StringComparison.Ordinal));

    var error = Assert.ThrowsAsync<WinFormsMappingException>(() => ProjectImporter.ImportAsync(Path.Combine(this.Input, "Store.csproj"), new() {
      OutputDirectory = this.Output, Mappings = WinFormsMappingSources.None with { ReadProjectFolder = true },
    }))!;

    Assert.That(error.Errors.Select(e => e.ToString()), Has.Some.Contains("vendor.json(15,").And.Some.Contains("'renamed' is no kind"));
    Assert.That(Directory.Exists(this.Output), Is.False, "nothing is published");
    await Task.CompletedTask;
  }
}
