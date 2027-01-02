using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1185: a converted project references the toolkit packages released with the importer.</summary>
[TestFixture]
internal sealed class ToolkitPackagesTests : ImportFixture {
  private static readonly string[] _ids = [.. Released.Built.Keys];

  private static readonly Dictionary<string, string> _lastReleased = new() {
    ["Hawkynt.NativeForms"] = "1.0.0.336", ["Hawkynt.NativeForms.Backends.Windows"] = "1.0.0.90",
    ["Hawkynt.NativeForms.Backends.Gtk"] = "1.0.0.102", ["Hawkynt.NativeForms.Backends.MacOS"] = "1.0.0.111",
  };

  /// <summary>A build from a checkout, at a time when four of the packages were released.</summary>
  private static ToolkitPackages Unstamped() => new(_unstamped, _lastReleased);

  private static readonly string _unstamped = string.Join(' ', _ids.Select(static id => id + "=1.0.0"));

  private Task<ProjectImportResult> Import(ToolkitPackages toolkit, string? version = null)
    => ProjectImporter.ImportAsync(Path.Combine(this.Input, "Store.csproj"), new() { OutputDirectory = this.Output, Toolkit = toolkit, PackageVersion = version });

  private static Dictionary<string, string?> Expected(ToolkitPackages toolkit, params ReadOnlySpan<string> ids) {
    var result = new Dictionary<string, string?>();
    foreach (var id in ids)
      result.Add(id, toolkit.Find(id).Version);
    return result;
  }

  private void WriteWinForms() {
    this.Write("Store.csproj", WinFormsProject.Replace("</Project>", """
        <ItemGroup><PackageReference Include="FCTB" Version="2.16.24" /></ItemGroup>
      </Project>
      """, StringComparison.Ordinal).Replace("</PropertyGroup>", "<OutputType>WinExe</OutputType></PropertyGroup>", StringComparison.Ordinal));
    this.Write("Shop.cs", """
      using System.Windows.Forms;
      using System.Windows.Forms.DataVisualization.Charting;
      public class Shop : Form {
        private readonly Chart _chart = new Chart();
        private readonly FastColoredTextBoxNS.FastColoredTextBox _editor = new FastColoredTextBoxNS.FastColoredTextBox();
        public void Busy(bool on) { Application.UseWaitCursor = on; }
      }
      """);
  }

  private void WriteWpf() {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", """<Window xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Class="Store.MainWindow"><Grid /></Window>""");
  }

  private static readonly string[] _winForms = [.. _ids.Where(static id => !id.Contains(".Diagrams", StringComparison.Ordinal) && !id.EndsWith(".Charting.WinForms", StringComparison.Ordinal))];

  [Test]
  public async Task The_stamped_versions_reach_a_WinForms_project() {
    var toolkit = Released;
    this.WriteWinForms();

    var result = await this.Import(toolkit);

    Assert.Multiple(() => {
      Assert.That(this.Packages(), Is.EquivalentTo(Expected(toolkit, _winForms)));
      Assert.That(result.Report.Items.Where(static i => i.Detail.Contains("nuget.org", StringComparison.Ordinal)), Is.Empty);
    });
  }

  [Test]
  public async Task The_stamped_versions_reach_a_markup_project() {
    var toolkit = Released;
    this.WriteWpf();

    await this.Import(toolkit);

    Assert.That(this.Packages(), Is.EquivalentTo(Expected(toolkit, _ids[..4])));
  }

  [Test]
  public async Task Without_stamped_versions_a_project_references_the_last_released_set_and_the_report_names_what_was_never_released() {
    this.WriteWinForms();

    var result = await this.Import(Unstamped());

    var packages = this.Packages();
    Assert.Multiple(() => {
      foreach (var (id, version) in _lastReleased)
        Assert.That(packages[id], Is.EqualTo(version), id);
      Assert.That(result.Report.Items.Where(static i => i.Detail.Contains("not on nuget.org yet", StringComparison.Ordinal)).Select(static i => i.Item),
        Is.EquivalentTo(new[] { "Hawkynt.NativeForms.WinForms", "Hawkynt.NativeForms.Charting", "Hawkynt.NativeForms.FastColoredTextBox" }));
    });
  }

  [Test]
  public async Task Without_stamped_versions_a_markup_project_references_the_last_released_set() {
    this.WriteWpf();

    await this.Import(Unstamped());

    Assert.That(this.Packages(), Is.EquivalentTo(Expected(Unstamped(), _ids[..4])));
  }

  [Test]
  public async Task A_build_from_a_checkout_references_released_versions_of_every_package_a_WinForms_project_needs() {
    this.WriteWinForms();

    var result = await this.Import(new(_unstamped));

    Assert.Multiple(() => {
      Assert.That(this.Packages(), Is.EquivalentTo(_winForms.ToDictionary(static id => id, static id => (string?)ToolkitPackages.LastReleased[id])));
      Assert.That(result.Report.Items.Where(static i => i.Detail.Contains("nuget.org", StringComparison.Ordinal)), Is.Empty);
    });
  }

  [Test]
  [Category("NuGet")]
  [Explicit("Asks nuget.org; run with --filter TestCategory=NuGet, and after every release.")]
  public async Task The_last_released_set_is_the_newest_one_on_nuget_org() {
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    var newest = new Dictionary<string, string>();
    foreach (var id in _ids) {
      using var response = await client.GetAsync($"https://api.nuget.org/v3-flatcontainer/{id.ToLowerInvariant()}/index.json");
      if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        continue;
      response.EnsureSuccessStatusCode();
      using var index = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
      newest.Add(id, index.RootElement.GetProperty("versions").EnumerateArray().Select(static v => v.GetString()!).Where(static v => !v.Contains('-')).MaxBy(Version.Parse)!);
    }

    Assert.That(ToolkitPackages.LastReleased, Is.EquivalentTo(newest));
  }

  [Test]
  public async Task A_version_asked_for_wins_over_the_stamped_ones() {
    this.WriteWinForms();

    var result = await this.Import(Unstamped(), "0.0.0-local");

    Assert.Multiple(() => {
      Assert.That(this.Packages(), Is.EquivalentTo(_winForms.ToDictionary(static id => id, static _ => (string?)"0.0.0-local")));
      Assert.That(result.Report.Items.Where(static i => i.Detail.Contains("nuget.org", StringComparison.Ordinal)), Is.Empty);
    });
  }

  [Test]
  public void The_build_compiles_in_the_versions_the_project_files_declare() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (!File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent!;

    var declared = new Dictionary<string, string>();
    foreach (var id in _ids) {
      var name = id == "Hawkynt.NativeForms" ? "NativeForms.Core" : id["Hawkynt.".Length..];
      declared.Add(id, Regex.Match(File.ReadAllText(Path.Combine(root.FullName, name, name + ".csproj")), "<Version>(.+?)</Version>").Groups[1].Value);
    }

    Assert.That(ToolkitPackages.Current.Built, Is.EquivalentTo(declared));
  }
}
