using System.Diagnostics;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class SettingsImportTests : ImportFixture {
  [Test]
  public async Task User_settings_save_reload_and_recover_from_bad_json_without_reflection() {
    this.Write("Store.csproj", WinFormsProject);
    var original = this.Write("Properties/Settings.Designer.cs", """
      namespace Store.Properties;
      internal sealed partial class Settings : global::System.Configuration.ApplicationSettingsBase {}
      """);
    this.Write("Properties/Settings.settings", """
      <SettingsFile xmlns="http://schemas.microsoft.com/VisualStudio/2004/01/settings" CurrentProfile="(Default)">
        <Settings>
          <Setting Name="LastPath" Type="System.String" Scope="User"><Value Profile="(Default)">First</Value></Setting>
          <Setting Name="MaxItems" Type="System.Int32" Scope="User"><Value Profile="(Default)">42</Value></Setting>
          <Setting Name="AutoSave" Type="System.Boolean" Scope="User"><Value Profile="(Default)">True</Value></Setting>
          <Setting Name="Region" Type="System.String" Scope="Application"><Value Profile="(Default)">EU</Value></Setting>
          <Setting Name="Remote" Type="Vendor.Custom" Scope="User" Provider="ThirdParty"><Value Profile="(Default)">Raw</Value></Setting>
        </Settings>
      </SettingsFile>
      """);
    this.Write("App.config", """
      <configuration>
        <applicationSettings><Store.Properties.Settings>
          <setting name="Region" serializeAs="String"><value>DE</value></setting>
        </Store.Properties.Settings></applicationSettings>
      </configuration>
      """);
    var result = await this.Import();
    var code = this.Read("Properties/Settings.NativeForms.cs");
    var xml = XDocument.Load(result.EntryPoint);
    Assert.Multiple(() => {
      Assert.That(this.Read("Properties/Settings.Designer.cs"), Is.EqualTo(File.ReadAllText(original)));
      Assert.That(xml.Descendants("Compile").Any(c => (string?)c.Attribute("Remove") == Path.Combine("Properties", "Settings.Designer.cs")), Is.True);
      Assert.That(result.Report.Items.Any(i => i.Item == "Remote" && i.Outcome == MigrationOutcome.NeedsAttention), Is.True);
      Assert.That(code, Does.Not.Contain("System.Reflection").And.Not.Contain("JsonSerializer").And.Not.Contain("ApplicationSettingsBase"));
    });
    await this.RunSettings(code, """
      using Store.Properties;
      var s = Settings.Default;
      if (s.LastPath != "First" || s.MaxItems != 42 || !s.AutoSave || s.Region != "DE") return 11;
      s.LastPath = "C:\\Müller\\\"a\"";
      s.MaxItems = 12;
      s.AutoSave = false;
      s.Save();
      s.LastPath = "";
      s.Reload();
      if (s.LastPath != "C:\\Müller\\\"a\"" || s.MaxItems != 12 || s.AutoSave) return 12;
      var json = System.IO.Directory.GetFiles(System.Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"), "*.json", System.IO.SearchOption.AllDirectories);
      if (json.Length != 1 || System.IO.File.ReadAllText(json[0]).Contains("Region")) return 13;
      System.IO.File.WriteAllText(json[0], "{");
      s.Reload();
      if (s.LastPath != "First" || !s.AutoSave) return 14;
      return 0;
      """);
  }

  [Test]
  public async Task Invalid_defaults_do_not_break_startup_and_the_report_identifies_the_key() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Properties/Settings.settings", """
      <SettingsFile><Settings>
        <Setting Name="Count" Type="System.Int32" Scope="User"><Value>bad</Value></Setting>
        <Setting Name="Factor" Type="System.Double" Scope="Application"><Value>3.5</Value></Setting>
      </Settings></SettingsFile>
      """);
    var result = await this.Import();
    Assert.That(result.Report.Items.Any(i => i.Item == "Count" && i.Outcome == MigrationOutcome.NeedsAttention), Is.True);
    await this.RunSettings(this.Read("Properties/Settings.NativeForms.cs"), """
      using Store.Properties;
      return Settings.Default.Count == 0 && Settings.Default.Factor == 3.5 ? 0 : 1;
      """);
  }

  [Test]
  public async Task Legacy_explicit_file_list_and_config_only_settings_compile() {
    this.Write("Store.csproj", """
      <Project>
        <ItemGroup>
          <Reference Include="System.Windows.Forms" />
          <Compile Include="Home.cs" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Home.cs", "class Home { public string Endpoint => Store.Properties.Settings.Default.Endpoint; }");
    this.Write("app.config", """<configuration><appSettings><add key="Endpoint" value="https://example.test/"/></appSettings></configuration>""");
    var result = await this.Import();
    var include = XDocument.Load(result.EntryPoint).Descendants("Compile")
      .Select(c => (string?)c.Attribute("Include")).Single(c => c?.EndsWith("Settings.NativeForms.cs", StringComparison.Ordinal) == true);
    WinFormsConversionTests.Compile(new Dictionary<string, string> {
      ["Home.cs"] = this.Read("Home.cs"),
      [include!] = this.Read(include!),
    });
  }

  [Test]
  public async Task A_preexisting_source_at_the_generated_destination_is_never_overwritten() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Properties/Settings.settings", "<SettingsFile><Settings /></SettingsFile>");
    this.Write("Properties/Settings.NativeForms.cs", "// original");
    // The project stays as it was, with the collision in the report.
    var result = await this.Import();
    Assert.That(this.Read("Properties/Settings.NativeForms.cs"), Is.EqualTo("// original"));
    Assert.That(this.Read("Store.csproj"), Is.EqualTo(WinFormsProject));
    Assert.That(result.Report.Items.Single(i => i.Item == nameof(IOException)).Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
  }

  private async Task RunSettings(string code, string program) {
    // Use only our controlled fixture, with the configuration root isolated from the account.
    var original = "global::System.Environment.GetFolderPath(global::System.Environment.SpecialFolder.ApplicationData)";
    Assert.That(code, Does.Contain(original));
    code = code.Replace(original, "global::System.Environment.GetEnvironmentVariable(\"XDG_CONFIG_HOME\")!");
    var compilation = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(CSharpSyntaxTree.ParseText(code), CSharpSyntaxTree.ParseText(program))
      .WithOptions(new CSharpCompilationOptions(OutputKind.ConsoleApplication));
    var file = Path.Combine(this.Output, "SettingsTest.dll");
    var emit = compilation.Emit(file);
    Assert.That(emit.Success, Is.True, string.Join("\n", emit.Diagnostics));
    File.WriteAllText(Path.ChangeExtension(file, ".runtimeconfig.json"), """
      {"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}
      """);
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, ArgumentList = { file } };
    start.Environment["XDG_CONFIG_HOME"] = Path.Combine(this.Output, "Config");
    using var process = Process.Start(start)!;
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    await process.WaitForExitAsync(timeout.Token);
    Assert.That(process.ExitCode, Is.Zero);
  }
}
