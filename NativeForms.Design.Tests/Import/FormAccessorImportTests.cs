namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #1030: a form written in one file whose own <c>.resx</c> also generates a resource class, in a
/// <c>Form1.designer.cs</c> of its own (FastColoredTextBox's PowerfulCSharpEditor).
/// </summary>
[TestFixture]
internal sealed class FormAccessorImportTests : ImportFixture {
  [Test]
  public async Task Given_ASingleFileFormWithAResourceClassOfItsResx_Then_TheFormGetsItsDesignerFileAndImages() {
    this.Write("Demo.csproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <UseWindowsForms>true</UseWindowsForms>
          <TargetFramework>net8.0-windows</TargetFramework>
          <EnableDefaultItems>false</EnableDefaultItems>
        </PropertyGroup>
        <ItemGroup>
          <Compile Include="Form1.designer.cs"><DependentUpon>Form1.cs</DependentUpon></Compile>
          <Compile Include="Form1.cs" />
          <EmbeddedResource Include="Form1.resx"><DependentUpon>Form1.cs</DependentUpon></EmbeddedResource>
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.designer.cs", """
      namespace Demo {
        public partial class Form1 {
          private static System.Resources.ResourceManager resourceMan;
          public static System.Resources.ResourceManager ResourceManager => resourceMan ??= new System.Resources.ResourceManager("Form1", typeof(Form1).Assembly);
        }
      }
      """);
    this.Write("Form1.cs", """
      namespace Demo {
        public partial class Form1 : System.Windows.Forms.Form {
          private System.Windows.Forms.NotifyIcon tray;
          private System.ComponentModel.IContainer components;
          public Form1() {
            InitializeComponent();
          }
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            System.Resources.ResourceManager resources = new System.Resources.ResourceManager(typeof(Form1));
            this.tray = new System.Windows.Forms.NotifyIcon(this.components);
            this.tray.Icon = ((System.Drawing.Icon)(resources.GetObject("tray.Icon")));
            this.Name = "Form1";
          }
        }
      }
      """);
    File.WriteAllBytes(Path.Combine(this.Input, "Mark.png"), PngWriter.EncodeRgba(1, 1, [0x55555555]));
    this.Write("Form1.resx", """
      <root>
        <data name="tray.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
      </root>
      """);

    var result = await this.Import("Demo.csproj");

    using (Assert.EnterMultipleScope()) {
      Assert.That(this.Read("Form1.Designer.cs"), Does.Contain("this.tray.Icon = global::Hawkynt.NativeForms.Drawing.AnimatedImage.Decode("));
      Assert.That(this.Read("Demo.csproj"), Does.Contain("Form1.Designer.cs").And.Not.Contain("Form1.designer.cs"));
      Assert.That(result.Report.Items.Any(i => i.Item == "Form1.designer.cs" && i.Outcome == MigrationOutcome.Adjusted), Is.True);
    }
  }
}
