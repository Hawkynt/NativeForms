using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#114: a project's own controls, read with Roslyn from its sources and replayed onto the toolkit.</summary>
[TestFixture]
internal sealed class ProjectCatalogTests {
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-catalog-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void DeleteFolder() {
    try {
      Directory.Delete(_folder, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  private string Write(string relative, string text) {
    var path = Path.Combine(_folder, relative.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, text);
    return path;
  }

  private string Project(string relative, string body = "") => this.Write(relative, $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
      {body}
    </Project>
    """);

  private const string Gauge = """
    using Hawkynt.NativeForms;
    using Hawkynt.NativeForms.ComponentModel;

    namespace Acme;

    public enum Mood { Calm, Angry }

    /// <summary>A round gauge.</summary>
    [DesignerCategory("Gauges")]
    [DesignerIcon("Progress")]
    [DesignerDefaultEvent("Overflow")]
    public class Gauge : Panel {
      /// <summary>The largest value the <see cref="Gauge"/> shows.</summary>
      public int Maximum { get; set; } = 100;
      public string? Caption { get; set; }
      [DesignerDefault(Mood.Angry)] public Mood Mood { get; set; }
      public List<int> Data { get; set; } = [];
      [DesignerBrowsable(false)] public int Hidden { get; set; }
      public int ReadOnly { get; } = 3;
      public static int Shared { get; set; }
      public event EventHandler? Overflow;
      public event EventHandler<MouseEventArgs>? Pressed;
    }

    public class BigGauge : Gauge;
    """;

  [Test]
  public void Given_AControlOfTheProject_When_Loaded_Then_ItStandsInAsItsToolkitBaseWithItsOwnPropertiesFirst() {
    var project = this.Project("App/App.csproj");
    this.Write("App/Gauge.cs", Gauge);

    var catalog = ProjectCatalog.Load(project);
    var gauge = catalog.Find("Acme.Gauge")!;

    Assert.That(gauge, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(gauge.Name, Is.EqualTo("Gauge"));
      Assert.That(gauge.Category, Is.EqualTo("Gauges"));
      Assert.That(gauge.IconKey, Is.EqualTo("Progress"), "[DesignerIcon] is read from source");
      Assert.That(gauge.IsToolboxItem, Is.True);
      Assert.That(gauge.Type, Is.EqualTo(typeof(Panel)));
      Assert.That(gauge.CreateInstance(), Is.TypeOf<Panel>());
      Assert.That(gauge.Properties.Take(4).Select(p => p.Name), Is.EqualTo(new[] { "Maximum", "Caption", "Mood", "Data" }));
      Assert.That(gauge.FindProperty("Hidden"), Is.Null);
      Assert.That(gauge.FindProperty("ReadOnly"), Is.Null);
      Assert.That(gauge.FindProperty("Shared"), Is.Null);
      Assert.That(gauge.FindProperty("BackColor"), Is.Not.Null, "the toolkit base's properties follow");
      Assert.That(gauge.FindProperty("Data")!.PropertyType, Is.EqualTo(typeof(object)));
      Assert.That(gauge.FindProperty("Maximum")!.Description, Is.EqualTo("The largest value the Gauge shows."));
      Assert.That(catalog.EnumTypes, Does.Contain("Acme.Mood"));
    });
  }

  [Test]
  public void Given_OwnProperties_When_Read_Then_TheirDefaultsComeFromAttributeInitializerOrZeroAndEachInstanceKeepsItsValues() {
    var project = this.Project("App/App.csproj");
    this.Write("App/Gauge.cs", Gauge);
    var gauge = ProjectCatalog.Load(project).Find("Acme.Gauge")!;
    var maximum = gauge.FindProperty("Maximum")!;
    var first = gauge.CreateInstance();
    var second = gauge.CreateInstance();

    maximum.SetValue(first, 7);

    Assert.Multiple(() => {
      Assert.That(maximum.PropertyType, Is.EqualTo(typeof(int)));
      Assert.That(maximum.DefaultValue, Is.EqualTo(100));
      Assert.That(gauge.FindProperty("Mood")!.DefaultValue, Is.EqualTo(1), "[DesignerDefault(Mood.Angry)]");
      Assert.That(gauge.FindProperty("Caption")!.DefaultValue, Is.Null);
      Assert.That(maximum.GetValue(first), Is.EqualTo(7));
      Assert.That(maximum.GetValue(second), Is.EqualTo(100));
      Assert.That(gauge.ShouldSerialize(first, maximum), Is.True);
      Assert.That(gauge.ShouldSerialize(second, maximum), Is.False);
    });
  }

  [Test]
  public void Given_OwnEvents_When_Loaded_Then_TheyComeFirstWithAToolkitHandlerTypeWhereOneMatches() {
    var project = this.Project("App/App.csproj");
    this.Write("App/Gauge.cs", Gauge);
    var gauge = ProjectCatalog.Load(project).Find("Acme.Gauge")!;

    Assert.Multiple(() => {
      Assert.That(gauge.Events.Take(2).Select(e => e.Name), Is.EqualTo(new[] { "Overflow", "Pressed" }));
      Assert.That(gauge.FindEvent("Overflow")!.HandlerType, Is.EqualTo(typeof(EventHandler)));
      Assert.That(gauge.FindEvent("Overflow")!.ArgumentsTypeName, Is.EqualTo("System.EventArgs"));
      Assert.That(gauge.FindEvent("Pressed")!.ArgumentsTypeName, Is.EqualTo("Hawkynt.NativeForms.MouseEventArgs"));
      Assert.That(gauge.FindEvent("Click"), Is.Not.Null, "the toolkit base's events follow");
      Assert.That(gauge.DefaultEvent, Is.EqualTo("Overflow"), "[DesignerDefaultEvent] is read from source");
      Assert.That(ProjectCatalog.Load(project).Find("Acme.BigGauge")!.DefaultEvent, Is.EqualTo("Overflow"), "and inherited");
    });
  }

  [Test]
  public void Given_TypesThatCannotBeDesigned_When_Loaded_Then_OnlyTheDesignableOnesAreListed() {
    var project = this.Project("App/App.csproj");
    this.Write("App/Types.cs", """
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;

      namespace Acme;

      public class Ok : Button { }
      public abstract class Abstract : Button { }
      public class Generic<T> : Button { }
      internal class Internal : Button { }
      public class NeedsArgument(int x) : Button { }
      [Obsolete] public class Old : Button { }
      public class Plain { }
      public class Outer { public class Inner : Button { } private class Hidden : Button { } }
      [DesignerBrowsable(false)] public class Unlisted : Button { }
      """);

    var catalog = ProjectCatalog.Load(project);

    Assert.Multiple(() => {
      Assert.That(catalog.Types.Select(t => t.FullName), Is.EquivalentTo(new[] { "Acme.Ok", "Acme.Outer.Inner", "Acme.Unlisted" }));
      Assert.That(catalog.Toolbox.Select(t => t.FullName), Is.EquivalentTo(new[] { "Acme.Ok", "Acme.Outer.Inner" }));
      Assert.That(catalog.Find("Ok")!.Category, Is.EqualTo("App"), "without [DesignerCategory] the group is the assembly");
    });
  }

  /// <summary>#1135: an imported project that keeps its DataGrid opens before its packages are restored; the toolbox offers only DataGridView.</summary>
  [Test]
  public void Given_AProjectWithTheCompatibilityPackage_When_Loaded_Then_ItsDataGridIsKnownButNotInTheToolbox() {
    var project = this.Project("App/App.csproj", "<ItemGroup><PackageReference Include=\"Hawkynt.NativeForms.WinForms\" Version=\"1.0.0\" /></ItemGroup>");
    var catalog = ProjectCatalog.Load(project);
    Assert.Multiple(() => {
      Assert.That(catalog.Find("Hawkynt.NativeForms.WinForms.DataGrid")?.Type, Is.EqualTo(typeof(DataGridView)));
      Assert.That(catalog.Toolbox, Is.Empty);
    });
  }

  [Test]
  public void Given_BasesTheToolkitCannotCreate_When_Loaded_Then_AControlStandsInAsAPanelAndAComponentAsAPlainOne() {
    var project = this.Project("App/App.csproj", "<PropertyGroup><AssemblyName>Acme.App</AssemblyName></PropertyGroup>");
    this.Write("App/Types.cs", """
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;

      namespace Acme;

      public class Dial : OwnerDrawnControl {
        public int Angle { get; set; }
      }

      public class Fancy : Label { }

      public class Worker : Component {
        public int Retries { get; set; } = 3;
      }
      """);

    var catalog = ProjectCatalog.Load(project);
    var dial = catalog.Find("Acme.Dial")!;
    var worker = catalog.Find("Acme.Worker")!;

    Assert.Multiple(() => {
      Assert.That(dial.Type, Is.EqualTo(typeof(Panel)));
      Assert.That(dial.FindProperty("Angle"), Is.Not.Null);
      Assert.That(dial.FindProperty("BackColor"), Is.Not.Null);
      Assert.That(dial.Properties.Select(p => p.Name).Except(["Angle"]), Is.SubsetOf(ToolkitCatalog.Catalog.Find("Panel")!.Properties.Select(p => p.Name)));
      Assert.That(catalog.Find("Acme.Fancy")!.Type, Is.EqualTo(typeof(Label)));
      Assert.That(worker.CreateInstance(), Is.InstanceOf<Component>().And.Not.InstanceOf<Control>());
      Assert.That(worker.FindProperty("Retries")!.DefaultValue, Is.EqualTo(3));
      Assert.That(worker.Category, Is.EqualTo("Acme.App"));
    });
  }

  [Test]
  public void Given_AProjectReference_When_Loaded_Then_TheReferencedProjectsControlsAreListedUnderItsName() {
    this.Project("Lib/Lib.csproj");
    this.Write("Lib/Knob.cs", "namespace Acme.Lib; public class Knob : Hawkynt.NativeForms.Button { public int Turns { get; set; } }");
    var project = this.Project("App/App.csproj", """<ItemGroup><ProjectReference Include="..\Lib\Lib.csproj" /></ItemGroup>""");
    this.Write("App/Panel2.cs", "namespace Acme; public class Panel2 : Acme.Lib.Knob { public int Extra { get; set; } }");

    var catalog = ProjectCatalog.Load(project);

    Assert.Multiple(() => {
      Assert.That(catalog.Find("Acme.Lib.Knob")!.Category, Is.EqualTo("Lib"));
      Assert.That(catalog.Find("Acme.Panel2")!.Category, Is.EqualTo("App"));
      Assert.That(catalog.Find("Acme.Panel2")!.Properties.Take(2).Select(p => p.Name), Is.EqualTo(new[] { "Extra", "Turns" }), "properties down to the toolkit base");
      Assert.That(catalog.Find("Acme.Panel2")!.Type, Is.EqualTo(typeof(Button)));
    });
  }

  [Test]
  public void Given_FoldersOfBuildOutputAndOtherProjects_When_TheSourcesAreListed_Then_TheyAreSkipped() {
    var project = this.Project("App/App.csproj");
    var own = this.Write("App/Ui/A.cs", "");
    this.Write("App/obj/B.cs", "");
    this.Write("App/bin/C.cs", "");
    this.Project("App/Tests/Tests.csproj");
    this.Write("App/Tests/D.cs", "");

    Assert.That(ProjectCatalog.Sources(project), Is.EqualTo(new[] { own }));
  }

  [Test]
  public void Given_NoProject_When_Loaded_Then_ItSaysSo()
    => Assert.Throws<FileNotFoundException>(() => ProjectCatalog.Load(Path.Combine(_folder, "Missing.csproj")));

  [Test]
  public void Given_TheToolkitAndAProjectTypeWithOneName_When_Combined_Then_TheSimpleNameStaysTheToolkits() {
    var project = this.Project("App/App.csproj");
    this.Write("App/Button.cs", "namespace Acme; public class Button : Hawkynt.NativeForms.Button { }");

    var combined = DesignerCatalog.Combine(ToolkitCatalog.Catalog, ProjectCatalog.Load(project));

    Assert.Multiple(() => {
      Assert.That(combined.Find("Hawkynt.NativeForms.Button")!.FullName, Is.EqualTo("Hawkynt.NativeForms.Button"));
      Assert.That(combined.Find("Acme.Button")!.FullName, Is.EqualTo("Acme.Button"));
    });
  }
}
