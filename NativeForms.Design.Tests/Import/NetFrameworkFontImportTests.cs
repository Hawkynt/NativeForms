namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #605: a form designed on .NET Framework ran in Microsoft Sans Serif 8.25 pt, the default font there.
/// The import keeps that font, so <c>AutoScaleMode.Font</c> measures what the designer measured and the
/// form keeps its size; a .NET project already ran in the newer default and stays as it is.
/// </summary>
[TestFixture]
internal sealed class NetFrameworkFontImportTests : ImportFixture {
  private const string FrameworkFont = "Font(\"Microsoft Sans Serif\",8.25F,";

  private const string LegacyProject = """
    <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
      <PropertyGroup>
        <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
        <OutputType>WinExe</OutputType>
      </PropertyGroup>
      <ItemGroup>
        <Reference Include="System.Windows.Forms" />
        <Compile Include="Home.cs" />
        <Compile Include="Home.Designer.cs"><DependentUpon>Home.cs</DependentUpon></Compile>
      </ItemGroup>
    </Project>
    """;

  private static string SdkProject(string frameworks) => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <UseWindowsForms>true</UseWindowsForms>
        <{(frameworks.Contains(';') ? "TargetFrameworks" : "TargetFramework")}>{frameworks}</{(frameworks.Contains(';') ? "TargetFrameworks" : "TargetFramework")}>
      </PropertyGroup>
    </Project>
    """;

  private static string Designer(string type = "Home", string extra = "") => $$"""
    namespace Store {
      partial class {{type}} {
        private System.Windows.Forms.Label label1;
        private void InitializeComponent() {
          this.label1 = new System.Windows.Forms.Label();
          this.SuspendLayout();
          this.label1.Location = new System.Drawing.Point(12, 9);
          this.label1.Size = new System.Drawing.Size(35, 13);
          this.label1.Text = "label1";
          this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
          this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
          this.ClientSize = new System.Drawing.Size(800, 450);
    {{extra}}
          this.Controls.Add(this.label1);
          this.ResumeLayout(false);
        }
      }
    }
    """;

  private static string Code(string type = "Home", string baseType = "System.Windows.Forms.Form") => $$"""
    namespace Store {
      public partial class {{type}} : {{baseType}} {
        public {{type}}() { InitializeComponent(); }
      }
    }
    """;

  private void WriteForm(string type = "Home", string baseType = "System.Windows.Forms.Form", string extra = "") {
    this.Write(type + ".Designer.cs", Designer(type, extra));
    this.Write(type + ".cs", Code(type, baseType));
  }

  [Test]
  public async Task Given_a_legacy_NET_Framework_project_then_its_form_keeps_Microsoft_Sans_Serif() {
    this.Write("Store.csproj", LegacyProject);
    this.WriteForm();

    var result = await this.Import();

    var converted = this.Read("Home.Designer.cs");
    Assert.Multiple(() => {
      Assert.That(converted, Does.Contain(FrameworkFont).And.Contain("this.Font = new "), converted);
      Assert.That(converted, Does.Contain("this.label1.Location = new System.Drawing.Point(12, 9);"), "the designed bounds stay as they are");
      Assert.That(result.Report.Items.Any(i => i.File.EndsWith("Home.Designer.cs", StringComparison.Ordinal) && i.Item == "Font"
        && i.Outcome == MigrationOutcome.Adjusted && i.Detail.Contains(".NET Framework", StringComparison.Ordinal)), Is.True);
    });
    var doc = DesignDocument.Parse(converted);
    Assert.That(doc.Diagnostics, Is.Empty, converted);
    var form = DesignScene.Build(doc, ToolkitCatalog.Catalog).Root;
    Assert.That(form.Font, Is.EqualTo(new Drawing.Font("Microsoft Sans Serif", 8.25f)));
  }

  [TestCase("net48")]
  [TestCase("net472")]
  [TestCase("net20")]
  [TestCase("net48;net8.0-windows")]
  public async Task Given_an_SDK_project_targeting_NET_Framework_first_then_its_form_keeps_Microsoft_Sans_Serif(string frameworks) {
    this.Write("Store.csproj", SdkProject(frameworks));
    this.WriteForm();

    await this.Import();

    Assert.That(this.Read("Home.Designer.cs"), Does.Contain(FrameworkFont).And.Contain("this.Font = new "));
  }

  [TestCase("net8.0-windows")]
  [TestCase("netcoreapp3.1")]
  [TestCase("net8.0-windows;net48")]
  public async Task Given_a_NET_project_then_no_default_font_is_added(string frameworks) {
    this.Write("Store.csproj", SdkProject(frameworks));
    this.WriteForm();

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Read("Home.Designer.cs"), Does.Not.Contain("Microsoft Sans Serif"));
      Assert.That(result.Report.Items.Any(i => i.Item == "Font" && i.Outcome == MigrationOutcome.Adjusted), Is.False);
    });
  }

  [TestCase("this.Font = new System.Drawing.Font(\"Tahoma\", 9F);")]
  [TestCase("this.Font = new System.Drawing.Font(\"Tahoma\", this.label1.Font.Size);")]
  public void Given_a_form_that_sets_its_own_font_then_that_font_stays(string assignment) {
    this.Write("Store.csproj", LegacyProject);
    this.WriteForm(extra: "      " + assignment);

    Assert.That(async () => await this.Import(), Throws.Nothing);

    var converted = this.Read("Home.Designer.cs");
    Assert.Multiple(() => {
      Assert.That(converted, Does.Contain("\"Tahoma\""));
      Assert.That(converted, Does.Not.Contain("Microsoft Sans Serif"));
    });
  }

  [Test]
  public async Task Given_a_form_on_a_third_party_base_then_it_keeps_Microsoft_Sans_Serif_too() {
    this.Write("Store.csproj", LegacyProject);
    this.Write("Metro.cs", "namespace MetroFramework.Forms { public class MetroForm : System.Windows.Forms.Form { } }");
    this.WriteForm(baseType: "MetroFramework.Forms.MetroForm");

    await this.Import();

    Assert.That(this.Read("Home.Designer.cs"), Does.Contain(FrameworkFont));
  }

  [Test]
  public async Task User_controls_and_derived_forms_inherit_the_font_instead_of_setting_it() {
    this.Write("Store.csproj", LegacyProject.Replace("""<Compile Include="Home.cs" />""", """
      <Compile Include="Home.cs" />
      <Compile Include="Child.cs" /><Compile Include="Child.Designer.cs"><DependentUpon>Child.cs</DependentUpon></Compile>
      <Compile Include="Card.cs" /><Compile Include="Card.Designer.cs"><DependentUpon>Card.cs</DependentUpon></Compile>
      """));
    this.WriteForm();
    this.WriteForm("Child", "Home");
    this.WriteForm("Card", "System.Windows.Forms.UserControl");

    await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Read("Home.Designer.cs"), Does.Contain("Microsoft Sans Serif"));
      Assert.That(this.Read("Child.Designer.cs"), Does.Not.Contain("Microsoft Sans Serif"), "inherits it from Home");
      Assert.That(this.Read("Card.Designer.cs"), Does.Not.Contain("Microsoft Sans Serif"), "inherits it from the form it is placed on");
    });
  }
}
