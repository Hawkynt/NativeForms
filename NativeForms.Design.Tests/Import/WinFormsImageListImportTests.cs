using System.Reflection;
using System.Xml.Linq;
using Hawkynt.NativeForms.WinForms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// An image list exactly as the Windows Forms designer writes it (<c>new ImageList(this.components)</c>,
/// <c>ImageStream</c> from the .resx, key names, colour depth and transparent colour) converts with nothing
/// left for manual work, compiles, and every control that uses it gets its images.
/// </summary>
[TestFixture]
internal sealed class WinFormsImageListImportTests : ImportFixture {
  private const string Code = """
    using System.Windows.Forms;
    namespace Store;
    public partial class Home : Form {
      public Home() { InitializeComponent(); }
    }
    """;

  [Test]
  public async Task Given_a_designer_image_list_used_by_five_controls_Then_it_converts_compiles_and_the_controls_get_its_images() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.cs", Code);
    this.Write("Home.Designer.cs", """
      namespace Store;
      partial class Home {
        private System.ComponentModel.IContainer components = null;
        private void InitializeComponent() {
          this.components = new System.ComponentModel.Container();
          System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Home));
          this.imageList1 = new System.Windows.Forms.ImageList(this.components);
          this.listView1 = new System.Windows.Forms.ListView();
          this.treeView1 = new System.Windows.Forms.TreeView();
          this.button1 = new System.Windows.Forms.Button();
          this.tabControl1 = new System.Windows.Forms.TabControl();
          this.tabPage1 = new System.Windows.Forms.TabPage();
          this.toolStrip1 = new System.Windows.Forms.ToolStrip();
          this.toolStripButton1 = new System.Windows.Forms.ToolStripButton();
          this.tabControl1.SuspendLayout();
          this.toolStrip1.SuspendLayout();
          this.SuspendLayout();
          //
          // imageList1
          //
          this.imageList1.ColorDepth = System.Windows.Forms.ColorDepth.Depth32Bit;
          this.imageList1.ImageStream = ((System.Windows.Forms.ImageListStreamer)(resources.GetObject("imageList1.ImageStream")));
          this.imageList1.TransparentColor = System.Drawing.Color.Magenta;
          this.imageList1.Images.SetKeyName(0, "SmallA.bmp");
          this.imageList1.Images.SetKeyName(1, "SmallABlue.bmp");
          //
          // listView1
          //
          this.listView1.LargeImageList = this.imageList1;
          this.listView1.Name = "listView1";
          this.listView1.SmallImageList = this.imageList1;
          //
          // treeView1
          //
          this.treeView1.ImageIndex = 1;
          this.treeView1.ImageList = this.imageList1;
          this.treeView1.Name = "treeView1";
          //
          // button1
          //
          this.button1.ImageKey = "SmallABlue.bmp";
          this.button1.ImageList = this.imageList1;
          this.button1.Name = "button1";
          this.button1.Text = "Go";
          //
          // tabControl1
          //
          this.tabControl1.Controls.Add(this.tabPage1);
          this.tabControl1.ImageList = this.imageList1;
          this.tabControl1.Name = "tabControl1";
          //
          // tabPage1
          //
          this.tabPage1.ImageIndex = 0;
          this.tabPage1.Name = "tabPage1";
          this.tabPage1.Text = "First";
          //
          // toolStrip1
          //
          this.toolStrip1.ImageList = this.imageList1;
          this.toolStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
          this.toolStripButton1});
          this.toolStrip1.Name = "toolStrip1";
          //
          // toolStripButton1
          //
          this.toolStripButton1.ImageIndex = 1;
          this.toolStripButton1.Text = "Open";
          //
          // Home
          //
          this.Controls.Add(this.tabControl1);
          this.Controls.Add(this.button1);
          this.Controls.Add(this.treeView1);
          this.Controls.Add(this.listView1);
          this.Controls.Add(this.toolStrip1);
          this.Name = "Home";
          this.tabControl1.ResumeLayout(false);
          this.toolStrip1.ResumeLayout(false);
          this.toolStrip1.PerformLayout();
          this.ResumeLayout(false);
          this.PerformLayout();
        }
        private System.Windows.Forms.ImageList imageList1;
        private System.Windows.Forms.ListView listView1;
        private System.Windows.Forms.TreeView treeView1;
        private System.Windows.Forms.Button button1;
        private System.Windows.Forms.TabControl tabControl1;
        private System.Windows.Forms.TabPage tabPage1;
        private System.Windows.Forms.ToolStrip toolStrip1;
        private System.Windows.Forms.ToolStripButton toolStripButton1;
      }
      """);
    this.Write("Home.resx", $"""
      <root>
        <data name="imageList1.ImageStream" mimetype="application/x-microsoft.net.object.binary.base64">
          <value>{LegacyImageTests.Stream}</value>
        </data>
      </root>
      """);

    var result = await this.Import();
    var designer = this.Read("Home.Designer.cs");
    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(designer, Does.Contain("new global::Hawkynt.NativeForms.ImageList(this.components)").Or.Contain("new ImageList(this.components)"), designer);
      Assert.That(designer, Does.Not.Contain("ImageListStreamer"), "the stream's cast goes with the ImageStream assignment");
      // The importer's own check runs the resource generators, so it sees the generated HomeAssets accessor (#577).
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, designer);
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var home = this.Run(result);
    var images = Field<ImageList>(home, "imageList1");
    Assert.Multiple(() => {
      Assert.That(images.Count, Is.EqualTo(2));
      Assert.That((images.IndexOfKey("SmallA.bmp"), images.IndexOfKey("SmallABlue.bmp")), Is.EqualTo((0, 1)));
      Assert.That((images.ImageSize, images.TransparentColor, images.ColorDepth), Is.EqualTo((new System.Drawing.Size(16, 16), System.Drawing.Color.Magenta, ColorDepth.Depth32Bit)));
      Assert.That(images.Container, Is.SameAs(Field<ComponentModel.IContainer>(home, "components")), "the form's components own the list and dispose it");
      Assert.That(Field<ListView>(home, "listView1").SmallImageList, Is.SameAs(images));
      Assert.That(Field<ListView>(home, "listView1").LargeImageList, Is.SameAs(images));
      Assert.That(Field<TreeView>(home, "treeView1").ImageList, Is.SameAs(images));
      Assert.That(Field<Button>(home, "button1").ImageList, Is.SameAs(images));
      Assert.That(Field<TabControl>(home, "tabControl1").ImageList, Is.SameAs(images));
      Assert.That(Field<ToolStripButton>(home, "toolStripButton1").ImageList, Is.SameAs(images), "a tool strip item draws from its strip's list");
      Assert.That(Field<TabPage>(home, "tabPage1").ImageIndex, Is.EqualTo(0));
    });
  }

  [Test]
  public async Task Given_an_empty_designer_image_list_with_a_size_Then_it_keeps_its_container_and_its_size() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.cs", Code);
    this.Write("Home.Designer.cs", """
      namespace Store;
      partial class Home {
        private System.ComponentModel.IContainer components = null;
        private void InitializeComponent() {
          this.components = new System.ComponentModel.Container();
          this.imageList1 = new System.Windows.Forms.ImageList(this.components);
          this.imageList1.ColorDepth = System.Windows.Forms.ColorDepth.Depth8Bit;
          this.imageList1.ImageSize = new System.Drawing.Size(32, 24);
          this.imageList1.TransparentColor = System.Drawing.Color.Transparent;
          this.Name = "Home";
        }
        private System.Windows.Forms.ImageList imageList1;
      }
      """);

    var result = await this.Import();
    var designer = this.Read("Home.Designer.cs");
    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, designer);
    });

    var home = this.Run(result);
    var images = Field<ImageList>(home, "imageList1");
    Assert.Multiple(() => {
      Assert.That((images.ImageSize, images.ColorDepth), Is.EqualTo((new System.Drawing.Size(32, 24), ColorDepth.Depth8Bit)));
      Assert.That(images.Container, Is.SameAs(Field<ComponentModel.IContainer>(home, "components")));
    });
  }

  [Test]
  public async Task Given_an_image_stream_of_another_size_than_the_list_Then_the_stream_brings_its_size() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.cs", Code);
    this.Write("Home.Designer.cs", """
      namespace Store;
      partial class Home {
        private System.ComponentModel.IContainer components = null;
        private void InitializeComponent() {
          this.components = new System.ComponentModel.Container();
          System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Home));
          this.imageList1 = new System.Windows.Forms.ImageList(this.components);
          this.imageList1.ImageSize = new System.Drawing.Size(32, 32);
          this.imageList1.ImageStream = ((System.Windows.Forms.ImageListStreamer)(resources.GetObject("imageList1.ImageStream")));
          this.Name = "Home";
        }
        private System.Windows.Forms.ImageList imageList1;
      }
      """);
    this.Write("Home.resx", $"""
      <root><data name="imageList1.ImageStream" mimetype="application/x-microsoft.net.object.binary.base64"><value>{LegacyImageTests.Stream}</value></data></root>
      """);

    var result = await this.Import();
    var designer = this.Read("Home.Designer.cs");
    Assert.That(designer, Does.Contain("this.imageList1.ImageSize = new global::System.Drawing.Size(16, 16);"), designer);

    var images = Field<ImageList>(this.Run(result), "imageList1");
    Assert.That((images.ImageSize, images.Count), Is.EqualTo((new System.Drawing.Size(16, 16), 2)), "setting ImageStream sizes the list, as in WinForms");
  }

  [Test]
  public void Given_code_behind_that_creates_image_lists_Then_it_converts_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Home.Designer.cs"] = """
        namespace Store;
        partial class Home {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.Name = "Home";
          }
        }
        """,
      ["Home.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        namespace Store;
        public partial class Home : Form {
          public Home() { InitializeComponent(); }
          public ImageList Plain() => new ImageList();
          public ImageList Owned() => new ImageList(this.components) { ImageSize = new Size(24, 24), ColorDepth = ColorDepth.Depth24Bit };
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Files.Values, Has.None.Contains("WINFORMS_ORIGINAL"), string.Join("\n", result.Files.Values));
    WinFormsConversionTests.Compile(result.Files);
  }

  /// <summary>Compiles the converted project with the resource generators and creates the form.</summary>
  private Form Run(ProjectImportResult result) {
    var project = XDocument.Load(result.EntryPoint);
    var removed = project.Descendants("Compile").Select(c => (string?)c.Attribute("Remove")).Where(f => f != null).ToHashSet();
    var trees = Directory.GetFiles(this.Output, "*.cs", SearchOption.AllDirectories)
      .Where(file => !removed.Contains(Path.GetRelativePath(this.Output, file))).Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file));
    var input = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(trees)
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    var files = project.Descendants("AdditionalFiles").Select(e => (AdditionalText)new FileText(Path.Combine(this.Output, e.Attribute("Include")!.Value)));
    var driver = CSharpGeneratorDriver.Create([new ResxAccessorGenerator().AsSourceGenerator(), new FormResourceGenerator().AsSourceGenerator()],
      additionalTexts: files, optionsProvider: new OptionsProvider(this.Output));
    driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
    using var image = new MemoryStream();
    var emitted = output.Emit(image);
    var errors = diagnostics.Concat(emitted.Diagnostics).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    Assert.That(errors, Is.Empty, string.Join("\n", errors) + "\n" + this.Read("Home.Designer.cs"));
    _ = typeof(ControlCompat);
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Home")!)!;
  }

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;

  private sealed class FileText(string path) : AdditionalText {
    public override string Path => path;
    public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(File.ReadAllText(path));
  }

  private sealed class Options(string folder) : AnalyzerConfigOptions {
    public override bool TryGetValue(string key, out string value) {
      value = key switch {
        "build_property.RootNamespace" => "Store", "build_property.ProjectDir" => folder + System.IO.Path.DirectorySeparatorChar, _ => "",
      };
      return value.Length > 0;
    }
  }

  private sealed class OptionsProvider(string folder) : AnalyzerConfigOptionsProvider {
    public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(folder);
    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => this.GlobalOptions;
    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => this.GlobalOptions;
  }
}
