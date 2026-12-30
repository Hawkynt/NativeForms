using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1030: the pre- and post-build events of a WinForms project, which are Windows commands and read properties an SDK project knows only inside a target.</summary>
[TestFixture]
internal sealed class BuildEventImportTests : ImportFixture {
  private async Task<(XElement Project, ProjectImportResult Result)> Convert(string content) {
    this.Write("Demo.csproj", $"""
      <Project ToolsVersion="4.0" DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup><OutputType>WinExe</OutputType><TargetFrameworkVersion>v4.0</TargetFrameworkVersion></PropertyGroup>
        <ItemGroup><Reference Include="System.Windows.Forms" /><Compile Include="Main.cs" /></ItemGroup>
        <Import Project="$(MSBuildToolsPath)\Microsoft.CSharp.targets" />
        {content}
      </Project>
      """);
    this.Write("Main.cs", "class Main : System.Windows.Forms.Form { static void Run() { } }");
    var result = await this.Import("Demo.csproj");
    return (XElement.Parse(this.Read("Demo.csproj")), result);
  }

  [Test]
  public async Task Given_APostBuildEvent_Then_ATargetRunsItsCommandsOnWindows() {
    var (project, result) = await this.Convert("<PropertyGroup><PostBuildEvent>copy \"$(TargetDir)A.exe\" \"$(SolutionDir)B\"\ncopy \"$(TargetDir)*.dll\" \"$(SolutionDir)B\"\n</PostBuildEvent></PropertyGroup>");

    var target = project.Elements("Target").Single();
    using (Assert.EnterMultipleScope()) {
      Assert.That(project.Descendants("PostBuildEvent"), Is.Empty);
      Assert.That((string?)target.Attribute("AfterTargets"), Is.EqualTo("PostBuildEvent"));
      Assert.That((string?)target.Attribute("Condition"), Is.EqualTo("'$(OS)' == 'Windows_NT'"));
      Assert.That((string?)target.Element("Exec")!.Attribute("Command"), Is.EqualTo("copy \"$(TargetDir)A.exe\" \"$(SolutionDir)B\"\ncopy \"$(TargetDir)*.dll\" \"$(SolutionDir)B\""));
      Assert.That(result.Report.Items.Single(i => i.Item == "PostBuildEvent").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
    }
  }

  [Test]
  public async Task Given_EventsPerConfiguration_Then_EachKeepsItsConditionAndGetsATargetOfItsOwn() {
    var (project, _) = await this.Convert("""
      <PropertyGroup Condition="'$(Configuration)' == 'Debug'"><PreBuildEvent>call a.bat</PreBuildEvent></PropertyGroup>
      <PropertyGroup><PreBuildEvent Condition="'$(X)' == ''">call b.bat</PreBuildEvent></PropertyGroup>
      """);

    var targets = project.Elements("Target").ToList();
    using (Assert.EnterMultipleScope()) {
      Assert.That(targets.Select(t => (string?)t.Attribute("BeforeTargets")), Is.EqualTo(new[] { "PreBuildEvent", "PreBuildEvent" }));
      Assert.That(targets.Select(t => (string?)t.Attribute("Name")), Is.Unique);
      Assert.That(targets.Select(t => (string?)t.Attribute("Condition")), Is.EqualTo(new[] {
        "'$(OS)' == 'Windows_NT' And ('$(Configuration)' == 'Debug')", "'$(OS)' == 'Windows_NT' And ('$(X)' == '')" }));
    }
  }

  [Test]
  public async Task Given_AnEmptyEvent_Then_NothingIsAdded() {
    var (project, result) = await this.Convert("<PropertyGroup><PostBuildEvent></PostBuildEvent></PropertyGroup>");

    using (Assert.EnterMultipleScope()) {
      Assert.That(project.Elements("Target"), Is.Empty);
      Assert.That(result.Report.Items.Where(i => i.Item == "PostBuildEvent"), Is.Empty);
    }
  }
}
