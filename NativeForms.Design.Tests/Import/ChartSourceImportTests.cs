using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// A solution that builds the DataVisualization chart from source (#1097): the copy is left out and its users convert to
/// the charting package, or it is converted like the solution's own code.
/// </summary>
[TestFixture]
internal sealed class ChartSourceImportTests : ImportFixture {
  // A few members of the original with their real signatures.
  private const string Chart = """
    using System.ComponentModel;
    using System.Windows.Forms;
    namespace System.Windows.Forms.DataVisualization.Charting {
      public partial class Chart : Control, ISupportInitialize {
        public SeriesCollection Series { get { return this._series; } }
        internal SeriesCollection _series = new SeriesCollection();
        public ChartAreaCollection ChartAreas { get { return null; } }
        public void BeginInit() { }
        public void EndInit() { }
        /*added*/
      }
    }
    """;

  private const string Series = """
    using System.Drawing;
    namespace System.Windows.Forms.DataVisualization.Charting {
      public enum SeriesChartType { Point, FastPoint, Bubble, Line }
      public abstract class ChartNamedElement { public virtual string Name { get; set; } }
      public class ChartArea : ChartNamedElement { }
      public class ChartAreaCollection : System.Collections.ObjectModel.Collection<ChartArea> { public ChartArea Add(string name) { return null; } }
      public class DataPointCollection { public int AddXY(double xValue, double yValue) { return 0; } }
      public class Series : ChartNamedElement {
        public override string Name { get; set; }
        public SeriesChartType ChartType { get; set; }
        public DataPointCollection Points { get { return null; } }
      }
      public class SeriesCollection : System.Collections.ObjectModel.Collection<Series> { public Series Add(string name) { return null; } }
    }
    namespace System.Windows.Forms.DataVisualization.Charting.Utilities { internal static class Pens { public static Pen Black = new Pen(Color.Black); } }
    """;

  private const string Added = "public Color GlowColor { get; set; } public void ZoomSteps(int steps) { }";

  private static string Project(string items = "", string type = "Library") => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <TargetFramework>net8.0-windows</TargetFramework>
        <UseWindowsForms>true</UseWindowsForms>
        <OutputType>{type}</OutputType>
      </PropertyGroup>
      {items}
    </Project>
    """;

  private const string Solution = """
    Microsoft Visual Studio Solution File, Format Version 12.00
    # Visual Studio Version 17
    Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Shop", "Shop\Shop.csproj", "{11111111-1111-1111-1111-111111111111}"
    EndProject
    Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Charting", "Charting\Charting.csproj", "{22222222-2222-2222-2222-222222222222}"
    EndProject
    Global
    	GlobalSection(SolutionConfigurationPlatforms) = preSolution
    		Debug|Any CPU = Debug|Any CPU
    	EndGlobalSection
    	GlobalSection(ProjectConfigurationPlatforms) = postSolution
    		{11111111-1111-1111-1111-111111111111}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
    		{11111111-1111-1111-1111-111111111111}.Debug|Any CPU.Build.0 = Debug|Any CPU
    		{22222222-2222-2222-2222-222222222222}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
    		{22222222-2222-2222-2222-222222222222}.Debug|Any CPU.Build.0 = Debug|Any CPU
    	EndGlobalSection
    EndGlobal

    """;

  private void WriteSolution(string added = "", string use = "") {
    this.Write("Shop.sln", Solution);
    this.Write("Shop/Shop.csproj", Project("""<ItemGroup><ProjectReference Include="..\Charting\Charting.csproj" /></ItemGroup>""", "WinExe"));
    this.Write("Shop/Report.cs", WinFormsConversionTests.ChartCode.Replace("InitializeComponent();", "InitializeComponent();" + use));
    this.Write("Shop/Report.Designer.cs", WinFormsConversionTests.ChartDesigner);
    this.Write("Shop/Program.cs", "namespace Shop { static class Program { static void Main() { System.Windows.Forms.Application.Run(new Sales.Report()); } } }");
    this.Write("Charting/Charting.csproj", Project());
    this.Write("Charting/Chart.cs", Chart.Replace("/*added*/", added).Replace("using System.ComponentModel;", "using System.ComponentModel;\nusing System.Drawing;"));
    this.Write("Charting/Data/Series.cs", Series);
    this.Write("Charting/Common/SR.resx", "<root />");
    this.Write("Charting/Properties/AssemblyInfo.cs", "[assembly: System.Reflection.AssemblyTitle(\"Charting\")]");
  }

  private Task<ProjectImportResult> ImportWith(ChartSourceHandling handling, string entry = "Shop.sln")
    => ProjectImporter.ImportAsync(Path.Combine(this.Input, entry), new() { OutputDirectory = this.Output, ChartSource = handling, Toolkit = Released });

  private static string Open(MigrationReport report)
    => string.Join("\n", report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(i => $"{Path.GetFileName(i.File)}:{i.Line} {i.Item} {i.Detail}"));

  // The same code with the chart from the package: the copy must make no difference.
  private void AssertUsesPackage(ProjectImportResult result, string folder = "Shop", string project = "Shop.csproj") {
    var expected = WinFormsConverter.Convert(new Dictionary<string, string> { ["Report.Designer.cs"] = WinFormsConversionTests.ChartDesigner, ["Report.cs"] = WinFormsConversionTests.ChartCode });
    WinFormsConversionTests.Compile(new Dictionary<string, string> { ["Report.Designer.cs"] = this.Read(Path.Combine(folder, "Report.Designer.cs")), ["Report.cs"] = this.Read(Path.Combine(folder, "Report.cs")) });
    Assert.Multiple(() => {
      Assert.That(this.Packages(Path.Combine(folder, project)), Does.ContainKey("Hawkynt.NativeForms.Charting"));
      Assert.That(this.Read(Path.Combine(folder, "Report.cs")), Is.EqualTo(expected.Files["Report.cs"]));
      Assert.That(this.Read(Path.Combine(folder, "Report.Designer.cs")), Does.Not.Contain("DataVisualization"));
      Assert.That(Open(result.Report), Is.EqualTo(Open(expected.Report)));
    });
  }

  [Test]
  public async Task Given_AProjectWithTheChartSource_When_Imported_Then_ItIsLeftOutAndItsUsersTakeThePackage() {
    this.WriteSolution();

    var result = await this.Import("Shop.sln");

    this.AssertUsesPackage(result);
    Assert.Multiple(() => {
      Assert.That(Directory.Exists(Path.Combine(this.Output, "Charting")), Is.False);
      Assert.That(result.Projects.Select(p => Path.GetFileName(p)), Is.EqualTo(new[] { "Shop.csproj" }));
      Assert.That(this.Read("Shop.sln"), Does.Contain("Shop.csproj").And.Not.Contain("Charting").And.Not.Contain("22222222"));
      Assert.That(XElement.Parse(this.Read("Shop/Shop.csproj")).Descendants("ProjectReference"), Is.Empty);
      Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(i => i.File == Path.Combine("Charting", "Charting.csproj") && i.Item == "DataVisualization chart source"
        && i.Outcome == MigrationOutcome.Adjusted && i.Detail.Contains("left out") && i.Detail.Contains("adds nothing")));
    });
  }

  [Test]
  public async Task Given_AFolderWithTheChartSource_When_Imported_Then_OnlyThatFolderAndItsItemsGo() {
    this.Write("Shop.csproj", """
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputType>WinExe</OutputType><RootNamespace>Shop</RootNamespace></PropertyGroup>
        <ItemGroup>
          <Reference Include="System.Windows.Forms" />
          <Compile Include="Report.cs" />
          <Compile Include="Report.Designer.cs"><DependentUpon>Report.cs</DependentUpon></Compile>
          <Compile Include="ThirdParty\Chart\Chart.cs"><SubType>Component</SubType></Compile>
          <Compile Include="ThirdParty\Chart\Data\Series.cs" />
          <EmbeddedResource Include="ThirdParty\Chart\Common\SR.resx" />
        </ItemGroup>
        <Import Project="$(MSBuildToolsPath)\Microsoft.CSharp.targets" />
      </Project>
      """);
    this.Write("Report.cs", WinFormsConversionTests.ChartCode);
    this.Write("Report.Designer.cs", WinFormsConversionTests.ChartDesigner);
    this.Write("ThirdParty/Chart/Chart.cs", Chart);
    this.Write("ThirdParty/Chart/Data/Series.cs", Series);
    this.Write("ThirdParty/Chart/Common/SR.resx", "<root />");
    this.Write("ThirdParty/readme.txt", "kept");

    var result = await this.Import("Shop.csproj");

    this.AssertUsesPackage(result, "");
    Assert.Multiple(() => {
      Assert.That(Directory.Exists(Path.Combine(this.Output, "ThirdParty", "Chart")), Is.False);
      Assert.That(File.Exists(Path.Combine(this.Output, "ThirdParty", "readme.txt")), Is.True);
      Assert.That(this.Read("Shop.csproj"), Does.Contain("Report.cs").And.Not.Contain("ThirdParty"));
    });
  }

  [Test]
  public async Task Given_MembersTheSolutionAdded_When_NobodyUsesThem_Then_TheReportListsWhatIsLost() {
    this.WriteSolution(Added);

    var result = await this.Import("Shop.sln");

    var lost = result.Report.Items.Single(i => i.Detail.StartsWith("Added or changed", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(lost.Item, Is.EqualTo("Chart"));
      Assert.That(lost.File, Is.EqualTo(Path.Combine("Charting", "Chart.cs")));
      Assert.That(lost.Line, Is.GreaterThan(1));
      Assert.That(lost.Detail, Does.Contain("GlowColor: Color").And.Contain("ZoomSteps(int): void").And.Not.Contain("BeginInit"));
      Assert.That(Directory.Exists(Path.Combine(this.Output, "Charting")), Is.False);
    });
  }

  [Test]
  public async Task Given_AMemberTheSolutionAdded_When_ItsCodeUsesIt_Then_TheCopyIsConvertedAndStaysInUse() {
    this.WriteSolution(Added, "this.chart1.ZoomSteps(2);");

    var result = await this.Import("Shop.sln");

    var decision = result.Report.Items.Single(i => i.Item == "DataVisualization chart source");
    Assert.Multiple(() => {
      Assert.That(decision.Detail, Does.Contain("Chart.ZoomSteps(int), which the copy added").And.Contain(Path.Combine("Shop", "Report.cs") + "(7)"));
      Assert.That(result.Projects, Has.Count.EqualTo(2));
      Assert.That(this.Read("Charting/Chart.cs"), Does.Contain("namespace System.Windows.Forms.DataVisualization.Charting").And.Contain("using Hawkynt.NativeForms;"));
      Assert.That(this.Read("Shop/Report.cs"), Does.Contain("using System.Windows.Forms.DataVisualization.Charting;").And.Not.Contain("NativeForms.Charting").And.Contain("SeriesChartType.Funnel"));
      Assert.That(this.Read("Shop/Report.Designer.cs"), Does.Contain("new System.Windows.Forms.DataVisualization.Charting.Chart()"));
      Assert.That(this.Packages("Shop/Shop.csproj"), Does.Not.ContainKey("Hawkynt.NativeForms.Charting"));
      Assert.That(this.Read("Shop.sln"), Does.Contain("Charting.csproj"));
    });
  }

  [Test]
  public async Task Given_AnOverloadTheSolutionAdded_When_ItsCodeUsesIt_Then_TheCopyIsConverted() {
    this.WriteSolution("public void BeginInit(string reason) { }", "this.chart1.BeginInit(\"load\");");

    var result = await this.Import("Shop.sln");

    Assert.Multiple(() => {
      Assert.That(result.Report.Items.Single(i => i.Item == "DataVisualization chart source").Detail, Does.Contain("Chart.BeginInit(string), which the copy added"));
      Assert.That(result.Projects, Has.Count.EqualTo(2));
    });
  }

  [Test]
  public async Task Given_AnOverloadTheSolutionAdded_When_ItsCodeUsesAnotherOne_Then_TheCopyIsLeftOut() {
    this.WriteSolution("public void BeginInit(string reason) { } public void EndInit(string reason) { }", "this.chart1.BeginInit(); System.Func<string, int> EndInit = s => 1; EndInit(\"x\");");

    var result = await this.Import("Shop.sln");

    Assert.Multiple(() => {
      Assert.That(result.Projects, Has.Count.EqualTo(1));
      Assert.That(Open(result.Report), Does.Contain("BeginInit(string): void").And.Contain("EndInit(string): void"));
    });
  }

  // The project file of dotnet/winforms-datavisualization: the desktop SDK and no UseWindowsForms.
  [TestCase("Microsoft.NET.Sdk.WindowsDesktop", "")]
  [TestCase("Microsoft.NET.Sdk", """<ItemGroup><FrameworkReference Include="Microsoft.WindowsDesktop.App.WindowsForms" /></ItemGroup>""")]
  [TestCase("Microsoft.NET.Sdk", """<ItemGroup><FrameworkReference Include="Microsoft.WindowsDesktop.App" /></ItemGroup>""")]
  public async Task Given_ACopyWithoutUseWindowsForms_When_Converted_Then_ItIsAWinFormsProject(string sdk, string items) {
    this.WriteSolution();
    this.Write("Charting/Charting.csproj", $"""<Project Sdk="{sdk}"><PropertyGroup><TargetFramework>netcoreapp3.0</TargetFramework></PropertyGroup>{items}</Project>""");

    await this.ImportWith(ChartSourceHandling.Convert);

    Assert.Multiple(() => {
      Assert.That(this.Read("Charting/Chart.cs"), Does.Contain("using Hawkynt.NativeForms;"));
      Assert.That(this.Packages("Charting/Charting.csproj"), Does.ContainKey("Hawkynt.NativeForms"));
      Assert.That(this.Read("Charting/Charting.csproj"), Does.Not.Contain("WindowsDesktop"));
    });
  }

  [Test]
  public async Task Given_AnExplicitDecision_When_Imported_Then_ItWins() {
    this.WriteSolution(Added, "this.chart1.ZoomSteps(2);");

    var package = await this.ImportWith(ChartSourceHandling.Package);

    Assert.That(package.Projects, Has.Count.EqualTo(1));
    Directory.Delete(this.Output, true);
    this.WriteSolution();
    var convert = await this.ImportWith(ChartSourceHandling.Convert);
    Assert.Multiple(() => {
      Assert.That(convert.Projects, Has.Count.EqualTo(2));
      Assert.That(convert.Report.Items.Single(i => i.Item == "DataVisualization chart source").Detail, Does.Contain("as requested"));
    });
  }

  [Test]
  public async Task Given_AChartFileWithTypesOfTheSolution_When_Imported_Then_TheCopyIsConverted() {
    this.WriteSolution();
    this.Write("Charting/Data/Series.cs", Series + "\nnamespace Shop.Data { public class Row { } }");

    var result = await this.Import("Shop.sln");

    Assert.Multiple(() => {
      Assert.That(result.Projects, Has.Count.EqualTo(2));
      Assert.That(result.Report.Items.Single(i => i.Item == "DataVisualization chart source").Detail, Does.Contain("Series.cs declares types of another namespace too").And.Not.Contain("--chart-source"), "the option would not change it");
    });
  }

  [Test]
  public async Task Given_TheCopyItself_When_Selected_Then_ItIsConverted() {
    this.WriteSolution();

    var result = await this.Import("Charting/Charting.csproj");

    Assert.Multiple(() => {
      Assert.That(result.Projects, Has.Count.EqualTo(1));
      Assert.That(File.Exists(Path.Combine(this.Output, "Chart.cs")), Is.True);
    });
  }

  [Test]
  public async Task Given_AnInPlaceImport_When_TheCopyIsLeftOut_Then_ItsFilesGoAndTheBackupKeepsThem() {
    this.WriteSolution();

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Shop.sln"), new() { InPlace = true });
    try {
      Assert.Multiple(() => {
        Assert.That(Directory.Exists(Path.Combine(this.Input, "Charting")), Is.False);
        Assert.That(File.ReadAllText(Path.Combine(this.Input, "Shop.sln")), Does.Not.Contain("Charting"));
        Assert.That(File.Exists(Path.Combine(result.BackupDirectory!, "Charting", "Data", "Series.cs")), Is.True);
      });
    } finally {
      Directory.Delete(result.BackupDirectory!, true);
    }
  }

  [Test]
  public async Task Given_ATypeThatIsOnlyNamedChart_When_Imported_Then_ItIsNotTouched() {
    this.Write("Shop.csproj", Project());
    this.Write("Chart.cs", "using System.Windows.Forms; namespace Shop.Charting { public class Chart : Panel { public int Zoom { get; set; } } }");
    this.Write("Host.cs", "using System.Windows.Forms; using Shop.Charting; namespace Shop { public class Host : Panel { public Chart Chart = new Chart(); } }");

    var result = await this.Import("Shop.csproj");

    Assert.Multiple(() => {
      Assert.That(this.Read("Chart.cs"), Does.Contain("namespace Shop.Charting"));
      Assert.That(this.Read("Host.cs"), Does.Contain("Chart = new Chart()").Or.Contain("Shop.Charting.Chart"));
      Assert.That(this.Packages("Shop.csproj"), Does.Not.ContainKey("Hawkynt.NativeForms.Charting"));
      Assert.That(result.Report.Items.Select(i => i.Item), Has.None.EqualTo("DataVisualization chart source"));
    });
  }

  [Test]
  public void Given_AMember_Then_TheListingNamesItHoweverItIsQualified() {
    var listing = ChartSourceCopy.Listing(["""
      namespace System.Windows.Forms.DataVisualization.Charting {
        public class A { public System.Double X { get; private set; } protected internal void M(ref System.Drawing.Color c, params int[] n) { } internal int Hidden; private protected int No; public override string ToString() => ""; public event System.EventHandler Changed; }
        class B { public int Hidden; }
      }
      namespace Other { public class C { } }
      """]);

    Assert.That(listing, Is.EqualTo(new[] { "A.Changed: event EventHandler", "A.M(ref Color, int[]): void", "A.X: double", "class A" }));
  }
}
