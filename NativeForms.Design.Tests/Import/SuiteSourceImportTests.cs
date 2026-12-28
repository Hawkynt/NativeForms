namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// A suite a mapping file describes, imported as source (#1018): the project that declares its types and the projects
/// that reference that project keep them; the mapping applies where the types come from the package.
/// </summary>
[TestFixture]
internal sealed class SuiteSourceImportTests : ImportFixture {
  private const string PanelSource = """
    using System.Windows.Forms;
    namespace WeifenLuo.WinFormsUI.Docking {
      public enum DockState { Unknown, Float, DockLeftAutoHide, Document, DockLeft, Hidden }
      public class DockContent : Form {
        public DockState DockState { get; set; }
        public string TabText { get; set; }
        public DockPanel Pane { get; set; }
        public void Show(DockPanel panel, DockState state) { this.Pane = panel; this.DockState = state; }
      }
      public class DockPanel : Panel {
        public DockState Next(DockState state) => state == DockState.DockLeft ? DockState.DockLeftAutoHide : DockState.Float;
        public bool AllowEndUserDocking { get; set; }
        public double DockLeftPortion { get; set; }
        public interface IIndicator { DockPanel Owner { get; } }
        public struct Spot { public int X; public Spot(int x) { this.X = x; } }
      }
      public class LightTheme : System.ComponentModel.Component { public string Skin { get; set; } }
    }
    """;

  // Another file of the suite: it reaches the types through its own namespace, a using and a full name.
  private const string StripSource = """
    using System.Collections.Generic;
    using System.Windows.Forms;
    using WeifenLuo.WinFormsUI.Docking;
    namespace WeifenLuo.WinFormsUI.ThemeLight {
      public class Strip : Control {
        private readonly Dictionary<DockState, DockContent> _contents = new Dictionary<DockState, DockContent>();
        public WeifenLuo.WinFormsUI.Docking.DockState State { get; set; }
        private static readonly DockPanel.Spot[] _spots = new[] { new DockPanel.Spot(1) };
        private class Indicator : Control, DockPanel.IIndicator { public DockPanel Owner { get; set; } }
        public DockPanel.IIndicator Create(List<DockPanel.Spot> spots) => new Indicator();
        public bool Hides(DockPanel panel) {
          switch (panel.Next(this.State)) {
            case DockState.DockLeft:
            case DockState.DockLeftAutoHide:
              return this._contents[DockState.DockLeft].TabText.Length > 0;
            default:
              return false;
          }
        }
      }
    }
    """;

  private const string MainDesigner = """
    namespace Studio {
      partial class Main {
        private void InitializeComponent() {
          this.dockPanel = new WeifenLuo.WinFormsUI.Docking.DockPanel();
          this.theme = new WeifenLuo.WinFormsUI.Docking.LightTheme();
          this.SuspendLayout();
          this.dockPanel.AllowEndUserDocking = false;
          this.dockPanel.DockLeftPortion = 0.3D;
          this.dockPanel.Dock = System.Windows.Forms.DockStyle.Fill;
          this.dockPanel.Name = "dockPanel";
          this.theme.Skin = "light";
          this.ClientSize = new System.Drawing.Size(500, 400);
          this.Controls.Add(this.dockPanel);
          this.Name = "Main";
          this.ResumeLayout(false);
        }

        private WeifenLuo.WinFormsUI.Docking.DockPanel dockPanel;
        private WeifenLuo.WinFormsUI.Docking.LightTheme theme;
      }
    }
    """;

  private const string MainCode = """
    using System.Windows.Forms;
    using WeifenLuo.WinFormsUI.Docking;
    namespace Studio {
      public partial class Main : Form {
        public Main() { InitializeComponent(); }
        public void Open(Page page) {
          page.TabText = "Untitled";
          page.Show(this.dockPanel, DockState.DockLeft);
          this.Text = page.DockState == DockState.DockLeftAutoHide ? page.Pane.Name : page.TabText;
        }
      }
      public class Page : DockContent { }
    }
    """;

  private static WinFormsMapping Mapping => WinFormsShippedMappingTests.With("dockpanelsuite.json");

  private static void AssertKept(WinFormsConversionResult result) {
    var text = string.Join("\n----\n", result.Files.Values) + "\n" + string.Join("\n", result.Report.Items);
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Files.Values, Has.None.Contains("NativeForms.DockState").And.None.Contains("NativeForms.DockPanel").And.None.Contains("NativeForms.DockContent"), text);
      Assert.That(result.UsesSuites, Is.Empty);
      Assert.That(result.Report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback), Is.Empty);
    });
  }

  [Test]
  public void Given_TheSuitesOwnProject_When_Converted_Then_ItKeepsItsTypes() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Panel.cs"] = PanelSource, ["Strip.cs"] = StripSource },
      referenceDirectory: WinFormsReference.Instance.Folder, mapping: Mapping);

    AssertKept(result);
    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Strip.cs"], Does.Contain("DockState.DockLeftAutoHide").And.Contain("global::WeifenLuo.WinFormsUI.Docking.DockPanel.IIndicator Create("), "the outer type of a nested one is qualified");
  }

  [Test]
  public void Given_AProjectWithTheSuitesSourcesInItself_When_Converted_Then_ItsFormsUseThem() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Panel.cs"] = PanelSource, ["Main.Designer.cs"] = MainDesigner, ["Main.cs"] = MainCode },
      referenceDirectory: WinFormsReference.Instance.Folder, mapping: Mapping);

    AssertKept(result);
    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Main.Designer.cs"], Does.Contain("this.dockPanel.DockLeftPortion = 0.3D;").And.Contain("new WeifenLuo.WinFormsUI.Docking.LightTheme()"));
  }

  [Test]
  public async Task Given_ASolutionWithTheSuiteAndTwoApplications_When_Imported_Then_OnlyThePackageUserIsMapped() {
    static string Project(string items) => $"""
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup><TargetFramework>net48</TargetFramework><UseWindowsForms>true</UseWindowsForms></PropertyGroup>
        <ItemGroup>{items}</ItemGroup>
      </Project>
      """;
    // The applications come first: the conversion order must not matter.
    this.Write("Suite.slnx", """<Solution><Project Path="ByPackage/ByPackage.csproj" /><Project Path="BySource/BySource.csproj" /><Project Path="Docking/Docking.csproj" /></Solution>""");
    this.Write("Docking/Docking.csproj", Project(""));
    this.Write("Docking/Panel.cs", PanelSource);
    this.Write("Docking/Strip.cs", StripSource);
    this.Write("BySource/BySource.csproj", Project("""<ProjectReference Include="../Docking/Docking.csproj" />"""));
    this.Write("BySource/Main.Designer.cs", MainDesigner);
    this.Write("BySource/Main.cs", MainCode);
    this.Write("ByPackage/ByPackage.csproj", Project("""<PackageReference Include="DockPanelSuite" Version="3.1.0" />"""));
    this.Write("ByPackage/Tool.cs", """
      using WeifenLuo.WinFormsUI.Docking;
      namespace Client {
        public class Tool : DockContent {
          public void Park() { this.TabText = "Tool"; this.DockState = DockState.DockLeftAutoHide; }
        }
      }
      """);

    var result = await this.Import("Suite.slnx");

    var byPackage = this.Read("ByPackage/Tool.cs");
    var items = string.Join("\n", result.Report.Items);
    Assert.Multiple(() => {
      Assert.That(this.Read("Docking/Panel.cs") + this.Read("Docking/Strip.cs") + this.Read("BySource/Main.cs") + this.Read("BySource/Main.Designer.cs"),
        Does.Not.Contain("NativeForms.DockState").And.Not.Contain("NativeForms.DockPanel").And.Not.Contain("NativeForms.DockContent").And.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && !i.File.StartsWith("ByPackage", StringComparison.Ordinal)), Is.Empty, items);
      Assert.That(byPackage, Does.Contain("this.Title = \"Tool\";").And.Contain("NativeForms.DockState.AutoHide").And.Not.Contain("WeifenLuo"), byPackage);
      Assert.That(result.Report.Items.Where(i => i.Item == "DockPanelSuite").Select(i => (i.File, i.Outcome)), Is.EquivalentTo(new[] {
        (Path.Combine("Docking", "Docking.csproj"), MigrationOutcome.Adjusted), (Path.Combine("BySource", "BySource.csproj"), MigrationOutcome.Adjusted),
        (Path.Combine("ByPackage", "ByPackage.csproj"), MigrationOutcome.NeedsAttention),
      }), items);
    });
  }

  /// <summary>Every shipped mapping: a stand-in for each listed type, in the project itself or in one it references.</summary>
  [Test]
  public void Given_AnySuiteAsSource_When_Converted_Then_NoneOfItsTypesIsMapped(
      [ValueSource(nameof(Suites))] string name, [Values] bool referenced) {
    var file = WinFormsMappingFile.Load(Path.Combine(WinFormsShippedMappingTests.Shipped, name));
    var sources = file.Types.Select(t => t.Source).Concat(file.Enums.Select(e => e.Source)).ToHashSet(StringComparer.Ordinal);
    // A nested type (Outer.Inner) is declared in the type the file lists, or in one of that name.
    var top = sources.Where(s => !sources.Contains(Parent(s)) && file.Suite.Namespaces.Contains(Parent(s))).ToList();
    var suite = string.Join("\n", top.Select(s => $"namespace {Parent(s)} {{ public class {s[(s.LastIndexOf('.') + 1)..]} : System.Windows.Forms.Control {{ public string Marker; }} }}"));
    var app = string.Join("\n", file.Suite.Namespaces.Select(n => $"using {n};").Where(u => top.Exists(t => u == $"using {Parent(t)};"))) + "\nclass App {\n"
      + string.Join("\n", top.Select((s, i) => $"  {s} a{i} = new {s}(); string M{i}({s[(s.LastIndexOf('.') + 1)..]} x) => x.Marker + a{i}.Marker;")) + "\n}";
    var own = new Dictionary<string, string> { ["App.cs"] = app };
    if (!referenced)
      own["Suite.cs"] = suite;

    var result = WinFormsConverter.Convert(own, referenced ? [suite] : [], [],
      referenceDirectory: WinFormsReference.Instance.Folder, mapping: WinFormsShippedMappingTests.With(name));

    Assert.Multiple(() => {
      Assert.That(top, Is.Not.Empty);
      Assert.That(result.UsesSuites, Is.Empty);
      foreach (var type in top)
        Assert.That(result.Files["App.cs"], Does.Contain($"new {type}()"));
      Assert.That(result.Files["App.cs"].Split('\n').Where(l => l.StartsWith("using ", StringComparison.Ordinal)), Is.SupersetOf(app.Split('\n').Where(l => l.StartsWith("using ", StringComparison.Ordinal))));
    });

    static string Parent(string type) => type[..type.LastIndexOf('.')];
  }

  private static IEnumerable<string?> Suites() => WinFormsShippedMappingTests.Files().Where(f => WinFormsMappingFile.Load(f).Suite.Port is null).Select(Path.GetFileName);

  [Test]
  public void Given_APackageUserWithATypeOfItsOwnInTheSuitesNamespace_When_Converted_Then_ThePackagesTypesAreStillMapped() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Extra.cs"] = """
        namespace WeifenLuo.WinFormsUI.Docking { public class Settings { public string Name; } }
        """,
      ["Tool.cs"] = """
        using WeifenLuo.WinFormsUI.Docking;
        namespace Client {
          public class Tool : DockContent {
            public void Load(Settings settings) { this.TabText = settings.Name; }
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder, mapping: Mapping);

    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Tool.cs"], Does.Contain("this.Title = settings.Name;").And.Contain("using WeifenLuo.WinFormsUI.Docking;"));
  }
}
