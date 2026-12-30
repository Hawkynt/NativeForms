using System.Text;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class SourceEncodingTests : ImportFixture {
  private static readonly Encoding Strict = new UTF8Encoding(false, true);

  private static readonly string Code = """
    using System.Windows.Forms;
    namespace Store;
    // Preis:NBSPab 5NBSP€ – für Müller
    public partial class Home : Form {
      public Home() { InitializeComponent(); this.Text = "Grüße"; }
    }
    """.Replace("NBSP", "\u00A0");

  private const string Designer = """
    namespace Store;
    partial class Home {
      private System.Windows.Forms.Button ok;
      void InitializeComponent() {
        this.ok = new System.Windows.Forms.Button();
        this.ok.Text = "Schließen";
        this.Controls.Add(this.ok);
      }
    }
    """;

  static SourceEncodingTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

  private void WriteBytes(string path, string text, Encoding encoding, bool bom = false) {
    var file = Path.Combine(this.Input, path);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    var preamble = bom ? encoding.GetPreamble() : [];
    File.WriteAllBytes(file, [.. preamble, .. encoding.GetBytes(text)]);
  }

  private byte[] Bytes(string path) => File.ReadAllBytes(Path.Combine(this.Output, path));

  private static string Utf8(byte[] bytes, out bool bom) {
    bom = bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]);
    return Strict.GetString(bom ? bytes[3..] : bytes);
  }

  private static MigrationItem Reencoded(ProjectImportResult result, string file)
    => result.Report.Items.Single(i => i.File == file && i.Item == "Encoding");

  [Test]
  public async Task Windows_1252_source_converts_to_UTF8_and_the_report_names_the_file_and_encoding() {
    this.Write("Store.csproj", WinFormsProject);
    this.WriteBytes("Home.cs", Code, Encoding.GetEncoding(1252));
    this.WriteBytes("Home.Designer.cs", Designer, Encoding.GetEncoding(1252));

    var result = await this.Import();

    var code = Utf8(this.Bytes("Home.cs"), out var bom);
    var designer = Utf8(this.Bytes("Home.Designer.cs"), out _);
    var item = Reencoded(result, "Home.cs");
    Assert.Multiple(() => {
      Assert.That(bom, Is.False);
      Assert.That(code, Does.Contain("Preis:\u00A0ab 5\u00A0€ – für Müller").And.Contain("\"Grüße\""));
      Assert.That(designer, Does.Contain("\"Schließen\""));
      Assert.That(item.Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
      Assert.That(item.Detail, Does.Contain("windows-1252").And.Contain("UTF-8"));
      Assert.That(result.Forms, Has.Count.EqualTo(1));
    });
  }

  [Test]
  public async Task UTF16_with_byte_order_mark_becomes_UTF8_with_byte_order_mark() {
    this.Write("Store.csproj", WinFormsProject);
    this.WriteBytes("Home.cs", Code, Encoding.Unicode, bom: true);
    this.WriteBytes("Home.Designer.cs", Designer, Encoding.BigEndianUnicode, bom: true);

    var result = await this.Import();

    var code = Utf8(this.Bytes("Home.cs"), out var codeBom);
    var designer = Utf8(this.Bytes("Home.Designer.cs"), out var designerBom);
    Assert.Multiple(() => {
      Assert.That(codeBom && designerBom, Is.True);
      Assert.That(code, Does.Contain("für Müller"));
      Assert.That(designer, Does.Contain("Schließen"));
      Assert.That(Reencoded(result, "Home.cs").Detail, Does.Contain("utf-16"));
      Assert.That(Reencoded(result, "Home.Designer.cs").Detail, Does.Contain("utf-16BE"));
    });
  }

  [Test]
  public async Task UTF16_without_byte_order_mark_is_recognised() {
    this.Write("Store.csproj", WinFormsProject);
    this.WriteBytes("Home.cs", Code, Encoding.Unicode);
    this.Write("Home.Designer.cs", Designer);

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(Utf8(this.Bytes("Home.cs"), out var bom), Does.Contain("für Müller"));
      Assert.That(bom, Is.False);
      Assert.That(Reencoded(result, "Home.cs").Detail, Does.Contain("utf-16"));
      Assert.That(result.Report.Items.Any(i => i.File == "Home.Designer.cs" && i.Item == "Encoding"), Is.False);
    });
  }

  [Test]
  public async Task UTF8_sources_keep_their_byte_order_mark_and_are_not_reported() {
    this.Write("Store.csproj", WinFormsProject);
    this.WriteBytes("Home.cs", Code, Encoding.UTF8, bom: true);
    this.WriteBytes("Home.Designer.cs", Designer, Encoding.UTF8);

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(Utf8(this.Bytes("Home.cs"), out var bom), Does.Contain("für Müller"));
      Assert.That(bom, Is.True);
      Assert.That(result.Report.Items.Any(i => i.Item == "Encoding"), Is.False);
    });
  }

  [Test]
  public async Task Legacy_project_and_resource_files_in_the_ANSI_code_page_are_read() {
    this.WriteBytes("Store.csproj", """
      <?xml version="1.0" encoding="utf-8"?>
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <Company>Müller & Söhne</Company>
        </PropertyGroup>
        <ItemGroup>
          <Reference Include="System.Windows.Forms" />
          <Compile Include="Home.cs" />
          <Compile Include="Home.Designer.cs"><DependentUpon>Home.cs</DependentUpon></Compile>
          <EmbeddedResource Include="Home.resx"><DependentUpon>Home.cs</DependentUpon></EmbeddedResource>
        </ItemGroup>
      </Project>
      """.Replace("& ", "&amp; "), Encoding.GetEncoding(1252));
    this.WriteBytes("Home.cs", Code, Encoding.GetEncoding(1252));
    this.Write("Home.Designer.cs", Designer);
    this.WriteBytes("Home.resx", """
      <?xml version="1.0" encoding="utf-8"?>
      <root>
        <data name="Greeting" xml:space="preserve"><value>Grüß Gott</value></data>
      </root>
      """, Encoding.GetEncoding(1252));

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(XElement.Parse(Utf8(this.Bytes("Store.csproj"), out _)).Descendants("Company").Single().Value, Is.EqualTo("Müller & Söhne"));
      Assert.That(ResxDocument.Load(Path.Combine(this.Output, "Home.resx")).Entries.Single(e => e.Name == "Greeting").Value, Is.EqualTo("Grüß Gott"));
      Assert.That(Reencoded(result, "Store.csproj").Detail, Does.Contain("windows-1252"));
      Assert.That(Reencoded(result, "Home.resx").Detail, Does.Contain("windows-1252"));
    });
  }

  [Test]
  public async Task The_project_code_page_overrides_the_default() {
    this.Write("Store.csproj", WinFormsProject.Replace("</PropertyGroup>", "<CodePage>1251</CodePage></PropertyGroup>"));
    this.WriteBytes("Home.cs", Code.Replace("für Müller", "для Мюллера"), Encoding.GetEncoding(1251));
    this.Write("Home.Designer.cs", Designer);

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(Utf8(this.Bytes("Home.cs"), out _), Does.Contain("для Мюллера"));
      Assert.That(Reencoded(result, "Home.cs").Detail, Does.Contain("windows-1251"));
    });
  }

  [Test]
  public async Task The_legacy_code_page_is_configurable() {
    this.Write("Store.csproj", WinFormsProject);
    this.WriteBytes("Home.cs", Code.Replace("für Müller", "για τον Μίλερ").Replace("€", "E"), Encoding.GetEncoding(1253));
    this.Write("Home.Designer.cs", Designer);

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Store.csproj"),
      new() { OutputDirectory = this.Output, LegacyCodePage = 1253 });

    Assert.That(Utf8(this.Bytes("Home.cs"), out _), Does.Contain("για τον Μίλερ"));
  }

  [Test]
  public async Task A_file_no_encoding_decodes_is_reported_and_the_import_continues() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.cs", Code);
    this.Write("Home.Designer.cs", Designer);
    // Not UTF-8, and in Shift-JIS a lead byte without a valid trail byte.
    File.WriteAllBytes(Path.Combine(this.Input, "Broken.cs"), [.. "class Broken {} // "u8, 0x81, 0x20, 0x0A]);
    var broken = File.ReadAllBytes(Path.Combine(this.Input, "Broken.cs"));

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Store.csproj"),
      new() { OutputDirectory = this.Output, LegacyCodePage = 932 });

    var item = result.Report.Items.Single(i => i.File == "Broken.cs" && i.Item == "Encoding");
    Assert.Multiple(() => {
      Assert.That(item.Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(item.Detail, Does.Contain("shift_jis"));
      Assert.That(this.Bytes("Broken.cs"), Is.EqualTo(broken));
      Assert.That(result.Forms, Has.Count.EqualTo(1));
    });
  }

  [Test]
  public async Task In_place_import_keeps_the_original_bytes_in_the_backup() {
    this.Write("Store.csproj", WinFormsProject);
    this.WriteBytes("Home.cs", Code, Encoding.GetEncoding(1252));
    this.Write("Home.Designer.cs", Designer);
    var original = File.ReadAllBytes(Path.Combine(this.Input, "Home.cs"));

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Store.csproj"), new() { InPlace = true });

    Assert.Multiple(() => {
      Assert.That(File.ReadAllBytes(Path.Combine(result.BackupDirectory!, "Home.cs")), Is.EqualTo(original));
      Assert.That(Utf8(File.ReadAllBytes(Path.Combine(this.Input, "Home.cs")), out _), Does.Contain("für Müller"));
      Assert.That(result.Report.Items.Count(i => i.Item == "Encoding"), Is.EqualTo(1));
    });
    Directory.Delete(result.BackupDirectory!, recursive: true);
  }
}
