using System.Xml.Linq;
using Hawkynt.NativeForms.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class ResourceImportTests : ImportFixture {
  private const string Code = """
    using System.Windows.Forms;
    namespace Store;
    public partial class Home : Form {
      public Home() { InitializeComponent(); }
    }
    """;

  private void WriteForm(string fields, string statements) {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.cs", Code);
    this.Write("Home.Designer.cs", $$"""
      namespace Store;
      partial class Home {
        {{fields}}
        void InitializeComponent() {
          System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Home));
          {{statements}}
        }
      }
      """);
  }

  [Test]
  public async Task Image_list_entries_become_individual_named_PNGs_and_build_with_the_real_generator() {
    this.WriteForm("""
        private System.Windows.Forms.ImageList images;
        private System.ComponentModel.IContainer components;
        private System.Windows.Forms.TreeView tree;
        """, """
        this.components = new System.ComponentModel.Container();
        this.images = new System.Windows.Forms.ImageList(this.components);
        this.tree = new System.Windows.Forms.TreeView();
        this.images.ImageStream = ((System.Windows.Forms.ImageListStreamer)(resources.GetObject("images.ImageStream")));
        this.images.Images.SetKeyName(0, "SmallA.bmp");
        this.images.Images.SetKeyName(1, "SmallABlue.bmp");
        this.tree.ImageList = this.images;
        this.Controls.Add(this.tree);
        """);
    this.Write("Home.resx", $"""
      <root>
        <!-- translator comment -->
        <data name="images.ImageStream" mimetype="application/x-microsoft.net.object.binary.base64">
          <value>{LegacyImageTests.Stream}</value>
        </data>
      </root>
      """);
    var result = await this.Import();
    var designer = this.Read("Home.Designer.cs");
    var assets = ResxDocument.Load(Path.Combine(this.Output, "HomeAssets.resx"));
    Assert.Multiple(() => {
      Assert.That(assets.Entries, Has.Count.EqualTo(2));
      Assert.That(assets.Entries.All(e => ImageDecoder.Decode(e.GetBytes()!).Width == 16), Is.True);
      Assert.That(designer, Does.Contain("AddPng(\"SmallA.bmp\"").And.Contain("AddPng(\"SmallABlue.bmp\""));
      Assert.That(designer, Does.Contain("ImageList(this.components)").And.Not.Contain("ImageSize").And.Not.Contain("GetObject(").And.Not.Contain("ImageStream ="),
        "a 16 × 16 stream needs no size on the 16 × 16 list the designer's constructor makes");
      Assert.That(this.Read("Home.resx"), Does.Contain("translator comment").And.Not.Contain("binary.base64"));
      Assert.That(result.Report.Items.Any(i => i.Item == "images.ImageStream" && i.Outcome == MigrationOutcome.Adjusted), Is.True);
    });
    this.Compile(result);
  }

  [Test]
  public async Task Empty_image_lists_keep_their_declared_size_and_do_not_need_a_resource_manager() {
    this.WriteForm("private System.Windows.Forms.ImageList images;", """
      this.images = new System.Windows.Forms.ImageList();
      this.images.ImageSize = new System.Drawing.Size(32, 24);
      this.images.ColorDepth = System.Windows.Forms.ColorDepth.Depth16Bit;
      this.images.TransparentColor = System.Drawing.Color.Magenta;
      """);
    this.Write("Home.resx", "<root />");
    var result = await this.Import();
    Assert.That(this.Read("Home.Designer.cs"), Does.Contain("new global::Hawkynt.NativeForms.ImageList();").And.Contain("this.images.ImageSize = new System.Drawing.Size(32, 24);")
      .And.Contain("this.images.ColorDepth = global::Hawkynt.NativeForms.ColorDepth.Depth16Bit;")
      .And.Contain("this.images.TransparentColor = System.Drawing.Color.Magenta;"));
    this.Compile(result);
  }

  [Test]
  public async Task Unknown_stream_remains_in_the_resx_and_does_not_break_the_designer() {
    this.WriteForm("private System.Windows.Forms.ImageList images;", """
      this.images = new System.Windows.Forms.ImageList();
      this.images.ImageStream = ((System.Windows.Forms.ImageListStreamer)resources.GetObject("images.ImageStream"));
      this.images.Images.SetKeyName(0, "Original");
      """);
    this.Write("Home.resx", """
      <root><data name="images.ImageStream" mimetype="application/x-microsoft.net.object.binary.base64"><value>AQID</value></data></root>
      """);
    var result = await this.Import();
    Assert.That(result.Report.Items.Any(i => i.Item == "images.ImageStream" && i.Outcome == MigrationOutcome.NeedsAttention), Is.True);
    Assert.That(this.Read("Home.resx"), Does.Contain("AQID"));
    Assert.That(this.Read("Home.Designer.cs"), Does.Contain("#if WINFORMS_ORIGINAL").And.Contain("resources.GetObject"));
    Assert.That(DesignDocument.Parse(this.Read("Home.Designer.cs")).HasErrors, Is.False);
    this.Compile(result);
  }

  [Test]
  public void An_existing_asset_file_survives_a_conversion_collision() {
    this.WriteForm("private System.Windows.Forms.PictureBox pic;", """
      this.pic = new System.Windows.Forms.PictureBox();
      this.pic.Image = (System.Drawing.Bitmap)resources.GetObject("pic.Image");
      """);
    var png = PngWriter.EncodeRgba(1, 1, [0x55555555]);
    var original = this.Write("HomeAssets.resx", "<root/>");
    this.Write("Home.resx", $"""
      <root><data name="pic.Image" type="System.Drawing.Bitmap, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>{Convert.ToBase64String(png)}</value></data></root>
      """);
    Assert.ThrowsAsync<IOException>(async () => await this.Import());
    Assert.That(File.ReadAllText(original), Is.EqualTo("<root/>"));
    Assert.That(Directory.Exists(this.Output), Is.False);
  }

  [Test]
  public async Task Localized_form_moves_neutral_values_to_code_and_preserves_cultures() {
    this.WriteForm("private System.Windows.Forms.Button go;", """
        go = new System.Windows.Forms.Button();
        resources.ApplyResources(this.go, "go");
        resources.ApplyResources(this, "$this");
        this.Controls.Add(this.go);
        """);
    this.Write("Home.resx", """
      <root>
        <data name="go.Text"><value>Go</value></data>
        <data name="go.Location" type="System.Drawing.Point, System.Drawing"><value>5, 6</value></data>
        <data name="$this.Text"><value>Welcome</value></data>
        <data name="$this.ClientSize" type="System.Drawing.Size, System.Drawing"><value>440, 220</value></data>
      </root>
      """);
    this.Write("Home.de.resx", """<root><data name="go.Text"><value>Los</value></data></root>""");
    this.Write("Home.ar.resx", """<root><data name="go.Text"><value>اذهب</value></data></root>""");
    var result = await this.Import();
    var text = this.Read("Home.Designer.cs");
    var doc = DesignDocument.Parse(text);
    var localization = DesignLocalization.Open(doc, result.Forms.Single());
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    Assert.Multiple(() => {
      Assert.That(text, Does.Contain("ApplyCultureResources();").And.Not.Contain("resources.ApplyResources"));
      Assert.That(scene.RootText, Is.EqualTo("Welcome"));
      Assert.That(scene.Root.Width, Is.EqualTo(440));
      Assert.That(scene.Find("go")!.Text, Is.EqualTo("Go"));
      Assert.That(scene.Find("go")!.Left, Is.EqualTo(5));
      Assert.That(localization.IsLocalizable, Is.True);
      Assert.That(localization.Cultures, Is.EquivalentTo(new[] { "ar", "de" }));
      Assert.That(localization.GetEffectiveValue("go", "Text", "de")?.Code, Is.EqualTo("\"Los\""));
      Assert.That(localization.GetEffectiveValue("go", "Text", "ar")?.Code, Is.EqualTo("\"اذهب\""));
      Assert.That(ResxDocument.Load(Path.Combine(this.Output, "Home.resx")).Find("go.Text"), Is.Null);
    });
    this.Compile(result);
  }

  [Test]
  public async Task Resource_accessors_and_image_assignments_are_typed_and_non_images_stay_intact() {
    this.WriteForm("private System.Windows.Forms.PictureBox pic;", """
        this.pic = new System.Windows.Forms.PictureBox();
        this.pic.Image = global::Store.Properties.Resources.Logo;
        this.Text = Properties.Resources.Welcome;
        this.Controls.Add(this.pic);
        """);
    this.Write("Properties/Resources.Designer.cs", "namespace Store.Properties; internal class Resources { private static System.Resources.ResourceManager resourceMan; }");
    var png = PngWriter.EncodeRgba(2, 1, [0x55000011, 0x7f55aabb]);
    this.Write("Properties/Resources.resx", $"""
      <root>
        <data name="Logo" type="System.Drawing.Bitmap, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>{Convert.ToBase64String(png)}</value><comment>Company logo</comment></data>
        <data name="Welcome"><value>Hello</value></data>
        <data name="Unknown" mimetype="application/x-microsoft.net.object.binary.base64"><value>AQID</value></data>
      </root>
      """);
    var result = await this.Import();
    var doc = ResxDocument.Load(Path.Combine(this.Output, "Properties", "Resources.resx"));
    Assert.Multiple(() => {
      Assert.That(doc.Find("Logo")!.TypeFullName, Is.EqualTo("System.Byte[]"));
      Assert.That(doc.Find("Logo")!.Comment, Is.EqualTo("Company logo"));
      Assert.That(doc.Find("Welcome")!.Value, Is.EqualTo("Hello"));
      Assert.That(doc.Find("Unknown")!.Value, Is.EqualTo("AQID"));
      Assert.That(result.Report.Items.Any(i => i.Item == "Unknown" && i.Outcome == MigrationOutcome.NeedsAttention), Is.True);
      Assert.That(this.Read("Home.Designer.cs"), Does.Contain("AnimatedImage").And.Contain("Resources.Logo"));
    });
    this.Compile(result);
  }

  [Test]
  public async Task A_hand_made_ResourceManager_over_a_converted_resx_reads_the_typed_resources() {
    // The shape of dotnet/samples windowsforms/formatting-utility (#608): the form builds its own
    // manager over the root Resources.resx by manifest name and reads strings by key.
    this.WriteForm("", "this.Text = \"designed\";");
    this.Write("Home.cs", """
      using System.Resources;
      using System.Windows.Forms;
      namespace Store;
      public partial class Home : Form {
        private ResourceManager rm;
        private System.Resources.ResourceManager other;
        public Home() {
          InitializeComponent();
          rm = new ResourceManager("Store.Resources", this.GetType().Assembly);
          this.Text = rm.GetString("WindowCaption");
          other = new System.Resources.ResourceManager("Store.Unknown", typeof(Home).Assembly);
        }
      }
      """);
    this.Write("Resources.Designer.cs", """
      namespace Store {
        internal class Resources {
          private static global::System.Resources.ResourceManager resourceMan;
          internal static global::System.Resources.ResourceManager ResourceManager => resourceMan ??= new global::System.Resources.ResourceManager("Store.Resources", typeof(Resources).Assembly);
          internal static string WindowCaption => ResourceManager.GetString("WindowCaption");
        }
      }
      """);
    this.Write("Resources.resx", """
      <root>
        <data name="WindowCaption" xml:space="preserve"><value>Formatting Utility</value></data>
      </root>
      """);
    var result = await this.Import();
    var code = this.Read("Home.cs");
    var rewritten = result.Report.Items.SingleOrDefault(i => i.Item == "new ResourceManager(\"Store.Resources\")");
    var unknown = result.Report.Items.SingleOrDefault(i => i.Item == "new ResourceManager(\"Store.Unknown\")");
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("rm = global::Store.Resources.ResourceManager;"), code);
      Assert.That(code, Does.Contain("this.Text = rm.GetString(\"WindowCaption\");"), code);
      Assert.That(code, Does.Contain("new System.Resources.ResourceManager(\"Store.Unknown\""), "a base name no converted .resx has stays as written");
      Assert.That(rewritten, Is.Not.Null, string.Join("\n", result.Report.Items.Select(i => $"{i.File}:{i.Line} {i.Item} {i.Outcome}")));
      Assert.That((rewritten?.File, rewritten?.Line, rewritten?.Outcome), Is.EqualTo(("Home.cs", 9, MigrationOutcome.Adjusted)));
      Assert.That(unknown, Is.Not.Null);
      Assert.That((unknown?.File, unknown?.Line, unknown?.Outcome), Is.EqualTo(("Home.cs", 11, MigrationOutcome.NeedsAttention)));
    });
    this.Compile(result);
  }

  [Test]
  public async Task Linked_images_are_read_only_inside_the_import_and_unsupported_streams_are_preserved() {
    this.WriteForm("private System.Windows.Forms.PictureBox pic;", """
        this.pic = new System.Windows.Forms.PictureBox();
        this.pic.Image = (System.Drawing.Bitmap)resources.GetObject("pic.Image");
        this.Controls.Add(this.pic);
        """);
    var png = PngWriter.EncodeRgba(1, 1, [0x55555555]);
    File.WriteAllBytes(Path.Combine(this.Input, "Logo.png"), png);
    this.Write("Home.resx", """
      <root>
        <data name="pic.Image" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Logo.png;System.Drawing.Bitmap, System.Drawing</value></data>
        <data name="escaped.Image" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>../private.png;System.Drawing.Bitmap, System.Drawing</value></data>
        <data name="bad.ImageStream" mimetype="application/x-microsoft.net.object.binary.base64"><value>AAAA</value></data>
      </root>
      """);
    var result = await this.Import();
    Assert.That(this.Read("Home.Designer.cs"), Does.Contain("AnimatedImage").And.Not.Contain("resources.GetObject"));
    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item),
      Is.SupersetOf(new[] { "escaped.Image", "bad.ImageStream" }));
    Assert.That(this.Read("Home.resx"), Does.Contain("AAAA").And.Contain("../private.png"));
    this.Compile(result);
  }

  [Test]
  public async Task Given_background_images_and_their_layouts_Then_the_import_maps_them_onto_the_toolkit() {
    this.WriteForm("""
        private System.Windows.Forms.Panel header;
        private System.Windows.Forms.ListView files;
        private System.Windows.Forms.ToolStrip tools;
        private System.Windows.Forms.ToolStripButton save;
        """, """
        this.header = new System.Windows.Forms.Panel();
        this.files = new System.Windows.Forms.ListView();
        this.tools = new System.Windows.Forms.ToolStrip();
        this.save = new System.Windows.Forms.ToolStripButton();
        this.header.BackgroundImage = ((System.Drawing.Image)(resources.GetObject("header.BackgroundImage")));
        this.header.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Zoom;
        this.files.BackgroundImage = ((System.Drawing.Image)(resources.GetObject("header.BackgroundImage")));
        this.files.BackgroundImageTiled = true;
        this.save.BackgroundImage = ((System.Drawing.Image)(resources.GetObject("header.BackgroundImage")));
        this.save.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Center;
        this.tools.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.save });
        this.BackgroundImage = ((System.Drawing.Image)(resources.GetObject("$this.BackgroundImage")));
        this.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Stretch;
        this.Controls.Add(this.header);
        this.Controls.Add(this.files);
        this.Controls.Add(this.tools);
        """);
    var png = PngWriter.EncodeRgba(2, 1, [0x55000011, 0x7f55aabb]);
    this.Write("Home.resx", $"""
      <root>
        <data name="header.BackgroundImage" type="System.Drawing.Bitmap, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>{Convert.ToBase64String(png)}</value></data>
        <data name="$this.BackgroundImage" type="System.Drawing.Bitmap, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>{Convert.ToBase64String(png)}</value></data>
      </root>
      """);
    var result = await this.Import();
    var designer = this.Read("Home.Designer.cs");

    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("WINFORMS_ORIGINAL").And.Not.Contain("resources.GetObject"), designer);
      Assert.That(designer, Does.Contain("this.header.BackgroundImage =").And.Contain("this.BackgroundImage =").And.Contain("this.save.BackgroundImage ="), designer);
      Assert.That(designer, Does.Contain("ImageLayout.Zoom").And.Contain("ImageLayout.Stretch").And.Contain("ImageLayout.Center"), designer);
      Assert.That(designer, Does.Contain("this.files.BackgroundImage =").And.Contain("this.files.BackgroundImageTiled = true;"), designer);
    });
    this.Compile(result);
  }

  [Test]
  public async Task Only_a_form_icon_becomes_SetIcon_and_component_icons_are_assigned_as_images() {
    this.WriteForm("""
        private System.ComponentModel.IContainer components;
        private System.Windows.Forms.ErrorProvider errors;
        private System.Windows.Forms.NotifyIcon tray;
        private Popup popup;
        """, """
        this.components = new System.ComponentModel.Container();
        this.errors = new System.Windows.Forms.ErrorProvider(this.components);
        this.tray = new System.Windows.Forms.NotifyIcon(this.components);
        this.errors.Icon = ((System.Drawing.Icon)(resources.GetObject("errors.Icon")));
        this.tray.Icon = ((System.Drawing.Icon)(resources.GetObject("tray.Icon")));
        this.popup = new Popup();
        this.popup.Icon = ((System.Drawing.Icon)(resources.GetObject("popup.Icon")));
        this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
        """);
    this.Write("Popup.cs", "namespace Store; public class Dialog : System.Windows.Forms.Form { } public class Popup : Dialog { }");
    File.WriteAllBytes(Path.Combine(this.Input, "Mark.png"), PngWriter.EncodeRgba(1, 1, [0x55555555]));
    this.Write("Home.resx", """
      <root>
        <data name="errors.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
        <data name="tray.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
        <data name="popup.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
        <data name="$this.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
      </root>
      """);
    var result = await this.Import();
    var designer = this.Read("Home.Designer.cs");
    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.errors.Icon = global::Hawkynt.NativeForms.Drawing.AnimatedImage.Decode("));
      Assert.That(designer, Does.Contain("this.tray.Icon = global::Hawkynt.NativeForms.Drawing.AnimatedImage.Decode("));
      Assert.That(designer, Does.Not.Contain("this.errors.SetIcon(").And.Not.Contain("this.tray.SetIcon("));
      Assert.That(designer, Does.Contain("this.SetIcon(").And.Contain("this.popup.SetIcon("));
    });
    this.Compile(result);
  }

  private void Compile(ProjectImportResult result) {
    var project = XDocument.Load(result.EntryPoint);
    var removed = project.Descendants("Compile").Select(c => (string?)c.Attribute("Remove")).Where(f => f != null).ToHashSet();
    var trees = Directory.GetFiles(this.Output, "*.cs", SearchOption.AllDirectories)
      .Where(file => !removed.Contains(Path.GetRelativePath(this.Output, file))).Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file));
    var input = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(trees).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    var files = project.Descendants("AdditionalFiles").Select(e => (AdditionalText)new FileText(Path.Combine(this.Output, e.Attribute("Include")!.Value)));
    var driver = CSharpGeneratorDriver.Create([new ResxAccessorGenerator().AsSourceGenerator(), new FormResourceGenerator().AsSourceGenerator()],
      additionalTexts: files, optionsProvider: new OptionsProvider(this.Output));
    driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
    var errors = diagnostics.Concat(output.GetDiagnostics()).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    Assert.That(errors, Is.Empty, string.Join("\n", errors) + "\n" + this.Read("Home.Designer.cs"));
  }

  private sealed class FileText(string path) : AdditionalText {
    public override string Path => path;
    public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(File.ReadAllText(path));
  }

  private sealed class Options(string folder) : AnalyzerConfigOptions {
    public override bool TryGetValue(string key, out string value) {
      value = key switch {
        "build_property.RootNamespace" => "Store", "build_property.ProjectDir" => folder + Path.DirectorySeparatorChar, _ => "",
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
