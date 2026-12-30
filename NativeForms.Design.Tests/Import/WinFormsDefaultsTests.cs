using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#546: where the toolkit starts with another default than WinForms, the import writes WinForms' default out.</summary>
[TestFixture]
internal sealed class WinFormsDefaultsTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.menu = new System.Windows.Forms.MenuStrip();
        this.bar = new System.Windows.Forms.ToolStrip();
        this.status = new System.Windows.Forms.StatusStrip();
        this.list = new System.Windows.Forms.ListView();
        this.tree = new System.Windows.Forms.TreeView();
        this.grid = new System.Windows.Forms.DataGridView();
        this.combo = new System.Windows.Forms.ComboBox();
        this.fixedCombo = new System.Windows.Forms.ComboBox();
        this.text = new System.Windows.Forms.TextBox();
        this.tabs = new System.Windows.Forms.TabControl();
        this.ok = new System.Windows.Forms.Button();
        this.cancel = new System.Windows.Forms.Button();
        this.check = new System.Windows.Forms.CheckBox();
        this.properties = new System.Windows.Forms.PropertyGrid();
        this.plainProperties = new System.Windows.Forms.PropertyGrid();
        this.volume = new System.Windows.Forms.TrackBar();
        this.fixedVolume = new System.Windows.Forms.TrackBar();
        this.first = new System.Windows.Forms.RadioButton();
        this.second = new System.Windows.Forms.RadioButton();
        this.images = new System.Windows.Forms.ImageList();
        ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
        this.SuspendLayout();
        //
        // menu
        //
        this.menu.Location = new System.Drawing.Point(0, 0);
        this.menu.Name = "menu";
        //
        // bar
        //
        this.bar.Dock = System.Windows.Forms.DockStyle.Left;
        this.bar.Name = "bar";
        this.status.Name = "status";
        this.list.Name = "list";
        this.tree.FullRowSelect = true;
        this.tree.Name = "tree";
        this.grid.Name = "grid";
        this.combo.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.Suggest;
        this.combo.Name = "combo";
        this.fixedCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.fixedCombo.Name = "fixedCombo";
        this.text.Name = "text";
        this.tabs.Name = "tabs";
        this.ok.Image = Logo;
        this.ok.Name = "ok";
        this.cancel.Name = "cancel";
        this.check.Image = Logo;
        this.check.Name = "check";
        this.Controls.Add(this.check);
        this.Controls.Add(this.cancel);
        this.Controls.Add(this.ok);
        this.Controls.Add(this.tabs);
        this.Controls.Add(this.text);
        this.Controls.Add(this.fixedCombo);
        this.Controls.Add(this.combo);
        this.properties.Name = "properties";
        this.plainProperties.Name = "plainProperties";
        this.plainProperties.PropertySort = System.Windows.Forms.PropertySort.NoSort;
        this.plainProperties.ToolbarVisible = false;
        this.volume.Name = "volume";
        this.fixedVolume.AutoSize = false;
        this.fixedVolume.Name = "fixedVolume";
        this.first.Name = "first";
        this.second.Name = "second";
        this.images.ImageSize = new System.Drawing.Size(16, 16);
        this.Controls.Add(this.properties);
        this.Controls.Add(this.plainProperties);
        this.Controls.Add(this.volume);
        this.Controls.Add(this.fixedVolume);
        this.Controls.Add(this.first);
        this.Controls.Add(this.second);
        this.Controls.Add(this.grid);
        this.Controls.Add(this.tree);
        this.Controls.Add(this.list);
        this.Controls.Add(this.status);
        this.Controls.Add(this.bar);
        this.Controls.Add(this.menu);
        ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.MenuStrip menu;
      private System.Windows.Forms.ToolStrip bar;
      private System.Windows.Forms.StatusStrip status;
      private System.Windows.Forms.ListView list;
      private System.Windows.Forms.TreeView tree;
      private System.Windows.Forms.DataGridView grid;
      private System.Windows.Forms.ComboBox combo;
      private System.Windows.Forms.ComboBox fixedCombo;
      private System.Windows.Forms.TextBox text;
      private System.Windows.Forms.TabControl tabs;
      private System.Windows.Forms.Button ok;
      private System.Windows.Forms.Button cancel;
      private System.Windows.Forms.CheckBox check;
      private System.Windows.Forms.PropertyGrid properties;
      private System.Windows.Forms.PropertyGrid plainProperties;
      private System.Windows.Forms.TrackBar volume;
      private System.Windows.Forms.TrackBar fixedVolume;
      private System.Windows.Forms.RadioButton first;
      private System.Windows.Forms.RadioButton second;
      private System.Windows.Forms.ImageList images;
    }
    """;

  private const string Code = """
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public Shop() { InitializeComponent(); }
      private static System.Drawing.Image Logo => null;
    }
    """;

  private static WinFormsConversionResult Convert()
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);

  [TestCase("menu", "Dock", "this.menu.Dock = global::Hawkynt.NativeForms.DockStyle.Top;")]
  [TestCase("status", "Dock", "this.status.Dock = global::Hawkynt.NativeForms.DockStyle.Bottom;")]
  [TestCase("list", "View", "this.list.View = global::Hawkynt.NativeForms.ListViewView.LargeIcon;")]
  [TestCase("list", "FullRowSelect", "this.list.FullRowSelect = false;")]
  [TestCase("list", "HideSelection", "this.list.HideSelection = false;")]
  [TestCase("tree", "FullRowSelect", "this.tree.FullRowSelect = true;")]
  [TestCase("grid", "MultiSelect", "this.grid.MultiSelect = true;")]
  [TestCase("combo", "DropDownStyle", "this.combo.DropDownStyle = global::Hawkynt.NativeForms.ComboBoxStyle.DropDown;")]
  [TestCase("combo", "AutoCompleteSource", "this.combo.AutoCompleteSource = global::Hawkynt.NativeForms.AutoCompleteSource.None;")]
  [TestCase("fixedCombo", "AutoCompleteSource", null)]
  [TestCase("text", "MaxLength", "this.text.MaxLength = 32767;")]
  [TestCase("tabs", "ItemPadding", "this.tabs.ItemPadding = new System.Drawing.Point(6, 3);")]
  [TestCase("ok", "TextImageRelation", "this.ok.TextImageRelation = global::Hawkynt.NativeForms.Drawing.TextImageRelation.Overlay;")]
  [TestCase("cancel", "TextImageRelation", null)]
  [TestCase("check", "TextImageRelation", "this.check.TextImageRelation = global::Hawkynt.NativeForms.Drawing.TextImageRelation.Overlay;")]
  [TestCase("properties", "ToolbarVisible", "this.properties.ToolbarVisible = true;")]
  [TestCase("properties", "PropertySort", "this.properties.PropertySort = global::Hawkynt.NativeForms.PropertySort.CategorizedAlphabetical;")]
  [TestCase("plainProperties", "ToolbarVisible", "this.plainProperties.ToolbarVisible = false;")]
  [TestCase("plainProperties", "PropertySort", "this.plainProperties.PropertySort = global::Hawkynt.NativeForms.PropertySort.NoSort;")]
  [TestCase("volume", "AutoSize", "this.volume.AutoSize = true;")]
  [TestCase("fixedVolume", "AutoSize", "this.fixedVolume.AutoSize = false;")]
  [TestCase("first", "TabStop", null)]
  [TestCase("images", "TransparentColor", null)]
  public void Given_AControl_Then_EachMemberItLeavesUnsetGetsWinFormsDefault(string field, string member, string? expected) {
    var designer = Convert().Files["Shop.Designer.cs"];
    var written = designer.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith($"this.{field}.{member} = ", StringComparison.Ordinal)).ToList();

    Assert.That(written, expected is null ? Is.Empty : Is.EqualTo(new[] { expected }), designer);
  }

  [Test]
  public void Given_AnInstanceThatAssignsTheMember_Then_ItsOwnValueStaysAlone() {
    var designer = Convert().Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.bar.Dock = global::Hawkynt.NativeForms.DockStyle.Left;"));
      Assert.That(designer, Does.Not.Contain("this.bar.Dock = global::Hawkynt.NativeForms.DockStyle.Top;"));
      Assert.That(designer, Does.Contain("this.fixedCombo.DropDownStyle = global::Hawkynt.NativeForms.ComboBoxStyle.DropDownList;"));
      Assert.That(designer, Does.Not.Contain("this.fixedCombo.DropDownStyle = global::Hawkynt.NativeForms.ComboBoxStyle.DropDown;"));
    });
  }

  [Test]
  public void Given_AWrittenOutDefault_Then_ItOpensTheControlsBlockAndIsReported() {
    var result = Convert();
    var lines = result.Files["Shop.Designer.cs"].Split('\n');
    var dock = Array.FindIndex(lines, l => l.Contains("this.menu.Dock =", StringComparison.Ordinal));

    Assert.Multiple(() => {
      Assert.That(lines[dock - 2].Trim(), Is.EqualTo("//"), "the block's comment header stays above it");
      Assert.That(lines[dock - 1].Trim(), Does.StartWith("this.menu.Padding ="));
      Assert.That(lines[dock + 1].Trim(), Does.StartWith("this.menu.Location ="));
      Assert.That(lines[dock], Does.StartWith("    this.menu.Dock"), "the block's indentation");
      Assert.That(result.Report.Items.Where(i => i.Item == "this.menu.Dock").Select(i => (i.File, i.Outcome)),
        Has.Some.EqualTo(("Shop.Designer.cs", MigrationOutcome.Adjusted)), result.Report.ToMarkdown());
    });
  }

  [Test]
  public void Given_TheConvertedForm_Then_TheDesignerReopensItWithTheDefaultsAsSetValues() {
    var designer = Convert().Files["Shop.Designer.cs"];
    var document = DesignDocument.Parse(designer);
    var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);
    var menu = (MenuStrip)scene.Find("menu")!;
    var info = ToolkitCatalog.Catalog.Find("MenuStrip")!;

    Assert.Multiple(() => {
      Assert.That(document.Diagnostics, Is.Empty, designer);
      Assert.That(document.FindComponent("menu")!.Properties.Select(p => p.Name), Does.Contain("Dock"));
      Assert.That(menu.Dock, Is.EqualTo(DockStyle.Top));
      Assert.That(info.ShouldSerialize(menu, info.FindProperty("Dock")!), Is.True, "the designer writes it back");
      Assert.That(DesignDocument.Parse(document.Write()).FindComponent("menu")!.Properties.Select(p => p.Name), Does.Contain("Dock"), "and it survives a save");
    });
  }

  [Test]
  public void Given_TheConvertedForm_Then_ItCompilesAndBehavesAsInWinForms() {
    var shop = WinFormsTierTests.Run(Convert().Files);

    Assert.Multiple(() => {
      Assert.That(WinFormsTierTests.Field<MenuStrip>(shop, "menu").Dock, Is.EqualTo(DockStyle.Top));
      Assert.That(WinFormsTierTests.Field<ToolStrip>(shop, "bar").Dock, Is.EqualTo(DockStyle.Left));
      Assert.That(WinFormsTierTests.Field<StatusStrip>(shop, "status").Dock, Is.EqualTo(DockStyle.Bottom));
      Assert.That(WinFormsTierTests.Field<ListView>(shop, "list").View, Is.EqualTo(ListViewView.LargeIcon));
      Assert.That(WinFormsTierTests.Field<ListView>(shop, "list").FullRowSelect, Is.False);
      Assert.That(WinFormsTierTests.Field<ListView>(shop, "list").HideSelection, Is.False);
      Assert.That(WinFormsTierTests.Field<CheckBox>(shop, "check").TextImageRelation, Is.EqualTo(TextImageRelation.Overlay));
      Assert.That(WinFormsTierTests.Field<TreeView>(shop, "tree").FullRowSelect, Is.True);
      Assert.That(WinFormsTierTests.Field<DataGridView>(shop, "grid").MultiSelect, Is.True);
      Assert.That(WinFormsTierTests.Field<ComboBox>(shop, "combo").DropDownStyle, Is.EqualTo(ComboBoxStyle.DropDown));
      Assert.That(WinFormsTierTests.Field<ComboBox>(shop, "combo").AutoCompleteSource, Is.EqualTo(AutoCompleteSource.None));
      Assert.That(WinFormsTierTests.Field<ComboBox>(shop, "fixedCombo").DropDownStyle, Is.EqualTo(ComboBoxStyle.DropDownList));
      Assert.That(WinFormsTierTests.Field<TextBox>(shop, "text").MaxLength, Is.EqualTo(32767));
      Assert.That(WinFormsTierTests.Field<TabControl>(shop, "tabs").ItemPadding, Is.EqualTo(new System.Drawing.Point(6, 3)));
      Assert.That(WinFormsTierTests.Field<Button>(shop, "ok").TextImageRelation, Is.EqualTo(TextImageRelation.Overlay));
      Assert.That(WinFormsTierTests.Field<Button>(shop, "cancel").TextImageRelation, Is.EqualTo(new Button().TextImageRelation));
      Assert.That(WinFormsTierTests.Field<PropertyGrid>(shop, "properties").ToolbarVisible, Is.True);
      Assert.That(WinFormsTierTests.Field<PropertyGrid>(shop, "properties").PropertySort, Is.EqualTo(PropertySort.CategorizedAlphabetical));
      Assert.That(WinFormsTierTests.Field<TrackBar>(shop, "volume").AutoSize, Is.True);
      Assert.That(WinFormsTierTests.Field<ImageList>(shop, "images").TransparentColor, Is.EqualTo(System.Drawing.Color.Transparent), "what a new WinForms image list has too; only its designer's reset is LightGray");
    });
  }

  [Test]
  public void Given_AnImportedRadioButtonWithoutTabStop_Then_ItStaysOutOfTheTabOrderUntilChecked() {
    var shop = WinFormsTierTests.Run(Convert().Files);
    var first = WinFormsTierTests.Field<RadioButton>(shop, "first");
    var second = WinFormsTierTests.Field<RadioButton>(shop, "second");

    Assert.That((first.TabStop, second.TabStop), Is.EqualTo((false, false)));
    second.Checked = true;
    Assert.That((first.TabStop, second.TabStop), Is.EqualTo((false, true)));
  }

  [Test]
  public void Given_NoReferencePack_Then_TheDefaultsAreStillWrittenOut() {
    var designer = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: Path.Combine(TestContext.CurrentContext.WorkDirectory, "no-pack")).Files["Shop.Designer.cs"];

    Assert.That(designer, Does.Contain("this.menu.Dock = global::Hawkynt.NativeForms.DockStyle.Top;"), designer);
  }

  [Test]
  public void Given_ALocalizableForm_Then_TheDefaultComesBeforeTheResourcesSoTheirValueWins() {
    const string localized = """
      namespace Store;
      partial class Shop {
        private void InitializeComponent() {
          System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Shop));
          this.menu = new System.Windows.Forms.MenuStrip();
          this.SuspendLayout();
          resources.ApplyResources(this.menu, "menu");
          this.menu.Name = "menu";
        }
        private System.Windows.Forms.MenuStrip menu;
      }
      """;

    var report = new MigrationReport();
    var lines = WinFormsDefaults.Apply("Shop.Designer.cs", localized, WinFormsMapping.Default, report).Split('\n').Select(l => l.Trim()).ToList();
    var dock = lines.IndexOf("this.menu.Dock = System.Windows.Forms.DockStyle.Top;");

    Assert.Multiple(() => {
      Assert.That(dock, Is.GreaterThan(0).And.EqualTo(lines.IndexOf("resources.ApplyResources(this.menu, \"menu\");") - 1));
      Assert.That(report.Items.Select(i => (i.Line, i.Item)), Is.EqualTo(new[] { (dock, "this.menu.Padding"), (dock + 1, "this.menu.Dock") }), "the report points at the written statement");
    });
  }

  [Test]
  public void Given_ADesignerThatIsNotWinForms_Then_NothingIsAdded() {
    const string mine = """
      namespace Store;
      partial class Shop {
        private void InitializeComponent() {
          this.menu = new MenuStrip();
          this.menu.Name = "menu";
        }
        private MenuStrip menu;
      }
      class MenuStrip { public string Name; }
      """;

    Assert.That(WinFormsDefaults.Apply("Shop.Designer.cs", mine, WinFormsMapping.Default, new()), Is.EqualTo(mine));
  }

  [Test]
  public void Given_TheTable_Then_EveryWrittenOutDefaultIsMappedAndMatchesWinForms() {
    var problems = WinFormsMappingValidator.Validate(WinFormsMapping.Default, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
      Assert.That(WinFormsMapping.Default.DefaultsThatDiffer("MenuStrip").Select(p => p.Source), Does.Contain("Dock"), "inherited from ToolStrip");
      Assert.That(WinFormsMapping.Default.DefaultsThatDiffer("StatusStrip").Single(p => p.Source == "Dock").WinFormsDefault, Does.EndWith("DockStyle.Bottom"), "its own entry wins");
      Assert.That(WinFormsMapping.Default.DefaultsThatDiffer("ContextMenuStrip"), Is.Empty, "a drop-down does not inherit the strip's members");
    });
  }

  [Test]
  public void Given_AWrongWinFormsDefault_Then_TheCheckNamesIt() {
    var mapping = WinFormsMapping.Default;
    var list = mapping.FindType("ListView")!;
    var bogus = new WinFormsMapping(1, [
      .. mapping.Types.Where(t => t != list),
      list with { Properties = [.. list.Properties.Select(p => p.Source switch {
        "View" => p.DefaultDiffers("System.Windows.Forms.View.Details"),
        "FullRowSelect" => p.DefaultDiffers("\"no\""),
        "LabelEdit" => p.DefaultDiffers("true", "NoSuchMember"),
        _ => p,
      })] },
    ], mapping.Enums);

    var problems = WinFormsMappingValidator.Validate(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(problems, Has.Some.StartsWith("ListView.View: WinForms' default is LargeIcon"));
      Assert.That(problems, Has.Some.StartsWith("ListView.FullRowSelect (WinForms default):"));
      Assert.That(problems, Has.Some.StartsWith("ListView.LabelEdit: the condition NoSuchMember"));
    });
  }

  private const string ShopFormDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.ok = new System.Windows.Forms.Button();
        this.SuspendLayout();
        this.ok.Name = "ok";
        //
        // Shop
        //
        this.ClientSize = new System.Drawing.Size(300, 200);
        this.Controls.Add(this.ok);
        this.Name = "Shop";
        this.Text = "Shop";
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.Button ok;
    }
    """;

  private static Dictionary<string, string> ShopFiles(string designer, string baseType = "Form") => new() {
    ["Shop.Designer.cs"] = designer,
    ["Shop.cs"] = $$"""
      using System.Windows.Forms;
      namespace Store;
      public class Station : Form { }
      public partial class Shop : {{baseType}} {
        public Shop() { InitializeComponent(); }
      }
      """,
  };

  [Test]
  public void Given_AFormThatLeavesItsStartPositionUnset_Then_WinFormsDefaultLocationOpensItsBlock() {
    var result = WinFormsConverter.Convert(ShopFiles(ShopFormDesigner), referenceDirectory: WinFormsReference.Instance.Folder);
    var lines = result.Files["Shop.Designer.cs"].Split('\n').Select(static l => l.Trim()).ToList();
    var start = lines.IndexOf("this.StartPosition = global::Hawkynt.NativeForms.FormStartPosition.WindowsDefaultLocation;");

    Assert.Multiple(() => {
      Assert.That(start, Is.GreaterThan(0), string.Join('\n', lines));
      Assert.That(lines[start + 1], Does.StartWith("this.ClientSize ="));
      Assert.That(result.Report.Items.Where(static i => i.Item == "this.StartPosition").Select(static i => i.Outcome),
        Has.Some.EqualTo(MigrationOutcome.Adjusted), result.Report.ToMarkdown());
      Assert.That(WinFormsTierTests.Run(result.Files).StartPosition, Is.EqualTo(FormStartPosition.WindowsDefaultLocation));
    });
  }

  [Test]
  public void Given_AFormThatSetsItsStartPosition_Then_ItsOwnValueStaysAlone() {
    var designer = ShopFormDesigner.Replace("this.Text = \"Shop\";", "this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;\n    this.Text = \"Shop\";", StringComparison.Ordinal);

    var converted = WinFormsConverter.Convert(ShopFiles(designer), referenceDirectory: WinFormsReference.Instance.Folder).Files["Shop.Designer.cs"];

    Assert.That(converted, Does.Not.Contain("WindowsDefaultLocation"), converted);
  }

  [Test]
  public void Given_AFormOfAnotherBaseClass_Then_ItsStartPositionIsTheBaseClasssToSet() {
    var converted = WinFormsConverter.Convert(ShopFiles(ShopFormDesigner, "Station"), referenceDirectory: WinFormsReference.Instance.Folder).Files["Shop.Designer.cs"];

    Assert.That(converted, Does.Not.Contain("WindowsDefaultLocation"), converted);
  }
}
