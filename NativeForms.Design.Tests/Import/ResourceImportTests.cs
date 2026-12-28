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
    Assert.That(this.Read("Home.Designer.cs"), Does.Contain("#if WINFORMS_ORIGINAL").And.Contain("resources.GetObject")
      .And.Contain("this.images.Images.SetKeyName(0, \"Original\")").And.Not.Contain("this.images.SetKeyName("), "no key for an image that was not converted");
    Assert.That(result.Report.Items.Any(i => i.Item == "images.ImageStream" && i.Detail.Contains("key names", StringComparison.Ordinal)), Is.True);
    Assert.That(DesignDocument.Parse(this.Read("Home.Designer.cs")).HasErrors, Is.False);
    this.Compile(result);
  }

  [Test]
  public async Task An_existing_asset_file_survives_a_conversion_collision() {
    this.WriteForm("private System.Windows.Forms.PictureBox pic;", """
      this.pic = new System.Windows.Forms.PictureBox();
      this.pic.Image = (System.Drawing.Bitmap)resources.GetObject("pic.Image");
      """);
    var png = PngWriter.EncodeRgba(1, 1, [0x55555555]);
    var original = this.Write("HomeAssets.resx", "<root/>");
    this.Write("Home.resx", $"""
      <root><data name="pic.Image" type="System.Drawing.Bitmap, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>{Convert.ToBase64String(png)}</value></data></root>
      """);
    // The project stays as it was, with the collision in the report.
    var result = await this.Import();
    Assert.That(File.ReadAllText(original), Is.EqualTo("<root/>"));
    Assert.That(this.Read("HomeAssets.resx"), Is.EqualTo("<root/>"));
    Assert.That(this.Read("Home.Designer.cs"), Is.EqualTo(File.ReadAllText(Path.Combine(this.Input, "Home.Designer.cs"))));
    Assert.That(result.Report.Items.Single(i => i.Item == nameof(IOException)).Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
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
  public async Task A_form_resource_read_in_the_constructor_becomes_its_value() {
    this.WriteForm("""
        private System.Windows.Forms.ToolStripMenuItem copy;
        private System.Windows.Forms.PictureBox picture;
        """, """
        this.copy = new System.Windows.Forms.ToolStripMenuItem();
        this.picture = new System.Windows.Forms.PictureBox();
        this.picture.Image = ((System.Drawing.Image)(resources.GetObject("picture.Image")));
        this.Controls.Add(this.picture);
        """);
    this.Write("Home.cs", """
      using System.Windows.Forms;
      namespace Store;
      public partial class Home : Form {
        public Home() {
          InitializeComponent();
          //the menu shares the picture
          System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Home));
          copy.Image = ((System.Drawing.Image)(resources.GetObject("picture.Image")));
          copy.Text = resources.GetString("copy.Hint").Trim();
        }

        string Named(string key) {
          var texts = new System.Resources.ResourceManager(typeof(Home));
          return texts.GetString(key);
        }
      }
      """);
    File.WriteAllBytes(Path.Combine(this.Input, "Mark.png"), PngWriter.EncodeRgba(1, 1, [0x55555555]));
    this.Write("Home.resx", """
      <root>
        <data name="picture.Image" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Bitmap, System.Drawing</value></data>
        <data name="copy.Hint" xml:space="preserve"><value>Copy "it"</value></data>
      </root>
      """);

    var result = await this.Import();

    var code = this.Read("Home.cs");
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("copy.Image = global::Hawkynt.NativeForms.Drawing.AnimatedImage.Decode(global::Store.HomeAssets.picture_Image);")
        .And.Contain("""copy.Text = "Copy \"it\"".Trim();""").And.Not.Contain("ComponentResourceManager"), code);
      Assert.That(code, Does.Contain("return texts.GetString(key);"), "a name only known at run time stays");
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => (i.File, i.Item, i.Line)), Is.EqualTo(new[] { ("Home.cs", "key", 14) }),
        string.Join("\n", result.Report.Items));
    });
    this.Compile(result);
  }

  [Test]
  public async Task Only_a_form_icon_becomes_SetIcon_and_component_icons_are_assigned_as_images() {
    this.WriteIconForm();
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

  [Test]
  public async Task The_icon_code_the_import_writes_stays_in_the_designer_file_and_needs_no_attention() {
    this.WriteIconForm();
    var result = await this.Import();
    var code = this.Read("Home.cs");
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("SetIcon(").And.Not.Contain("__icon"), "the relocation of hand-written statements leaves the icons alone");
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && (i.Original ?? i.Item).Contains("__icon", StringComparison.Ordinal)), Is.Empty);
    });
  }

  [Test]
  public async Task A_single_file_forms_icons_follow_the_form_rule_and_stay_in_the_designer_file_it_is_split_into() {
    this.Write("Legacy.csproj", """
      <Project DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003" ToolsVersion="3.5">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <RootNamespace>Legacy</RootNamespace>
          <TargetFrameworkVersion>v2.0</TargetFrameworkVersion>
        </PropertyGroup>
        <ItemGroup>
          <Reference Include="System" />
          <Reference Include="System.Drawing" />
          <Reference Include="System.Windows.Forms" />
        </ItemGroup>
        <ItemGroup>
          <Compile Include="Form1.cs"><SubType>Form</SubType></Compile>
          <EmbeddedResource Include="Form1.resx"><DependentUpon>Form1.cs</DependentUpon></EmbeddedResource>
        </ItemGroup>
        <Import Project="$(MSBuildBinPath)\Microsoft.CSharp.targets" />
      </Project>
      """);
    this.Write("Form1.cs", """
      namespace Legacy
      {
      	public class Form1 : System.Windows.Forms.Form
      	{
      		private System.Windows.Forms.Form popup;
      		private System.Windows.Forms.NotifyIcon tray;
      		private System.ComponentModel.IContainer components;

      		public Form1()
      		{
      			InitializeComponent();
      		}

      		#region Windows Form Designer generated code
      		private void InitializeComponent()
      		{
      			this.components = new System.ComponentModel.Container();
      			System.Resources.ResourceManager resources = new System.Resources.ResourceManager(typeof(Form1));
      			this.popup = new System.Windows.Forms.Form();
      			this.tray = new System.Windows.Forms.NotifyIcon(this.components);
      			this.popup.Icon = ((System.Drawing.Icon)(resources.GetObject("popup.Icon")));
      			this.tray.Icon = ((System.Drawing.Icon)(resources.GetObject("tray.Icon")));
      			this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
      			this.Name = "Form1";
      		}
      		#endregion
      	}
      }
      """);
    File.WriteAllBytes(Path.Combine(this.Input, "Mark.png"), PngWriter.EncodeRgba(1, 1, [0x55555555]));
    this.Write("Form1.resx", """
      <root>
        <data name="popup.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
        <data name="tray.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
        <data name="$this.Icon" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>Mark.png;System.Drawing.Icon, System.Drawing</value></data>
      </root>
      """);
    var result = await this.Import("Legacy.csproj");
    var designer = this.Read("Form1.Designer.cs");
    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.SetIcon(").And.Contain("this.popup.SetIcon(").And.Not.Contain("this.tray.SetIcon("), designer);
      Assert.That(designer, Does.Contain("this.tray.Icon = global::Hawkynt.NativeForms.Drawing.AnimatedImage.Decode("), designer);
      Assert.That(this.Read("Form1.cs"), Does.Not.Contain("SetIcon(").And.Not.Contain("__icon"));
      // The generated Form1Assets only exists once the project builds; the check says so for each use.
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.File.StartsWith("Form1", StringComparison.Ordinal) && i.Item != "CS0234"), Is.Empty,
        string.Join("\n", result.Report.Items));
    });
  }

  private void WriteIconForm() {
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
  }

  private static string Data(string name, byte[] payload, string? type = null)
    => type is null
      ? $"""<data name="{name}" mimetype="application/x-microsoft.net.object.binary.base64"><value>{Convert.ToBase64String(payload)}</value></data>"""
      : $"""<data name="{name}" type="{type}" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>{Convert.ToBase64String(payload)}</value></data>""";

  [Test]
  public async Task Localizable_form_with_serialized_nodes_items_lines_and_an_image_list_builds_and_runs_with_nothing_guarded() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.cs", """
      using System.Windows.Forms;
      namespace Store;
      public partial class Home : Form {
        public Home() { InitializeComponent(); }
        public void CopyTo(ImageList other) {
          other.ImageStream = images.ImageStream;
          other.Images.SetKeyName(0, "first");
        }
      }
      """);
    this.Write("Home.Designer.cs", """
      namespace Store;
      partial class Home {
        private System.ComponentModel.IContainer components = null;
        private System.Windows.Forms.ImageList images;
        private System.Windows.Forms.TreeView tree;
        private System.Windows.Forms.ListView list;
        private System.Windows.Forms.TextBox notes;
        private System.Windows.Forms.ComboBox pick;
        private void InitializeComponent() {
          this.components = new System.ComponentModel.Container();
          System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Home));
          System.Windows.Forms.ListViewItem listViewItem1 = ((System.Windows.Forms.ListViewItem)(resources.GetObject("list.Items")));
          System.Windows.Forms.ListViewItem listViewItem2 = ((System.Windows.Forms.ListViewItem)(resources.GetObject("list.Items1")));
          this.images = new System.Windows.Forms.ImageList(this.components);
          this.tree = new System.Windows.Forms.TreeView();
          this.list = new System.Windows.Forms.ListView();
          this.notes = new System.Windows.Forms.TextBox();
          this.pick = new System.Windows.Forms.ComboBox();
          this.SuspendLayout();
          //
          // images
          //
          this.images.ImageStream = ((System.Windows.Forms.ImageListStreamer)(resources.GetObject("images.ImageStream")));
          this.images.TransparentColor = System.Drawing.Color.Transparent;
          this.images.Images.SetKeyName(0, "red.png");
          this.images.Images.SetKeyName(1, "grey.png");
          this.images.Images.SetKeyName(2, "yellow.png");
          //
          // tree
          //
          resources.ApplyResources(this.tree, "tree");
          this.tree.ImageList = this.images;
          this.tree.Name = "tree";
          this.tree.Nodes.AddRange(new System.Windows.Forms.TreeNode[] {
          ((System.Windows.Forms.TreeNode)(resources.GetObject("tree.Nodes"))),
          ((System.Windows.Forms.TreeNode)(resources.GetObject("tree.Nodes1")))});
          //
          // list
          //
          resources.ApplyResources(this.list, "list");
          this.list.Items.AddRange(new System.Windows.Forms.ListViewItem[] {
          listViewItem1,
          listViewItem2});
          this.list.Name = "list";
          this.list.SmallImageList = this.images;
          //
          // notes
          //
          resources.ApplyResources(this.notes, "notes");
          this.notes.Name = "notes";
          //
          // pick
          //
          resources.ApplyResources(this.pick, "pick");
          this.pick.Items.AddRange(new object[] {
          resources.GetString("pick.Items"),
          resources.GetString("pick.Items1")});
          this.pick.Name = "pick";
          //
          // Home
          //
          resources.ApplyResources(this, "$this");
          this.Controls.Add(this.tree);
          this.Controls.Add(this.list);
          this.Controls.Add(this.notes);
          this.Controls.Add(this.pick);
          this.Cursor = ((System.Windows.Forms.Cursor)(resources.GetObject("$this.Cursor")));
          this.Name = "Home";
          this.ResumeLayout(false);
          this.PerformLayout();
        }
      }
      """);
    var stream = LegacyImageTests.Streamer(LegacyImageTests.ImageListStream(2, 2, 24, mask: true, LegacyImageTests.Three));
    var png = PngWriter.EncodeRgba(1, 1, [unchecked((int)0xFF112233)]);
    byte[] cursor = [0, 0, 2, 0, 1, 0, 1, 1, 0, 0, 1, 0, 0, 0, 0x30, 0, 0, 0, 0x16, 0, 0, 0, .. png];
    BitConverter.TryWriteBytes(cursor.AsSpan(14), png.Length);
    var root = SerializedValueTests.Node("Documents", name: "Documents", imageKey: "yellow.png",
      children: [SerializedValueTests.Node("Report", name: "Report", isChecked: true, image: 1, tip: "Quarterly")]);
    this.Write("Home.resx", $"""
      <root>
        <metadata name="$this.Localizable" type="System.Boolean, mscorlib"><value>True</value></metadata>
        {Data("images.ImageStream", stream)}
        <data name="tree.Location" type="System.Drawing.Point, System.Drawing"><value>12, 12</value></data>
        <data name="tree.Size" type="System.Drawing.Size, System.Drawing"><value>200, 150</value></data>
        {Data("tree.Nodes", NrbfWriter.Write(root))}
        {Data("tree.Nodes1", NrbfWriter.Write(SerializedValueTests.Node("Archive")))}
        <data name="list.Location" type="System.Drawing.Point, System.Drawing"><value>220, 12</value></data>
        {Data("list.Items", NrbfWriter.Write(SerializedValueTests.Item("Alpha", image: 0, subItems: ["2 KB"])))}
        {Data("list.Items1", NrbfWriter.Write(SerializedValueTests.Item("Beta", isChecked: true)))}
        <data name="notes.Multiline" type="System.Boolean, mscorlib"><value>True</value></data>
        {Data("notes.Lines", NrbfWriter.Write(new string?[] { "First line", "Second line" }))}
        <data name="notes.Font" type="System.Drawing.Font, System.Drawing"><value>Segoe UI, 12px, style=Bold</value></data>
        <data name="pick.Items" xml:space="preserve"><value>Small</value></data>
        <data name="pick.Items1" xml:space="preserve"><value>Large</value></data>
        <data name="$this.Text" xml:space="preserve"><value>Files</value></data>
        {Data("$this.Cursor", cursor, "System.Windows.Forms.Cursor, System.Windows.Forms")}
      </root>
      """);
    this.Write("Home.de.resx", $"""
      <root>
        <data name="$this.Text" xml:space="preserve"><value>Dateien</value></data>
        {Data("tree.Nodes1", NrbfWriter.Write(SerializedValueTests.Node("Archiv")))}
      </root>
      """);
    var result = await this.Import();
    var designer = this.Read("Home.Designer.cs");
    var code = this.Read("Home.cs");
    var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
    Assert.Multiple(() => {
      Assert.That(designer + code, Does.Not.Contain("WINFORMS_ORIGINAL").And.Not.Contain("GetObject").And.Not.Contain("GetString"), designer + code);
      Assert.That(code, Does.Contain("other.Clear();").And.Contain("other.AddRange(images);").And.Contain("other.SetKeyName(0, \"first\");"), code);
      Assert.That(attention.Select(i => (i.File, i.Item)), Is.EqualTo(new[] { ("Home.de.resx", "tree.Nodes1") }), string.Join("\n", attention.Select(i => i.Detail)));
      Assert.That(attention[0].Detail, Does.Contain("System.Windows.Forms.TreeNode"));
      Assert.That(result.Report.Items.Single(i => i.Item == "images.ImageStream" && i.File == "Home.resx").Detail, Does.Contain("from a 24-bit strip"));
      Assert.That(this.Read("Home.resx"), Does.Not.Contain("binary.base64"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var form = (Form)this.Run(result);
    var images = Field<ImageList>(form, "images");
    var tree = Field<TreeView>(form, "tree");
    var list = Field<ListView>(form, "list");
    var notes = Field<TextBox>(form, "notes");
    var pick = Field<ComboBox>(form, "pick");
    Assert.Multiple(() => {
      Assert.That(images.Count, Is.EqualTo(3));
      for (var i = 0; i < 3; ++i)
        Assert.That(Pixels(images, i), Is.EqualTo(LegacyImageTests.Three[i]), $"image {i} is pixel-identical");
      Assert.That(images.IndexOfKey("grey.png"), Is.EqualTo(1));
      Assert.That(tree.Nodes.Select(n => n.Text), Is.EqualTo(new[] { "Documents", "Archive" }));
      Assert.That(tree.Nodes[0].ImageKey, Is.EqualTo("yellow.png"));
      var report = tree.Nodes[0].Nodes.Single();
      Assert.That((report.Text, report.Checked, report.ImageIndex, report.ToolTipText), Is.EqualTo(("Report", true, 1, "Quarterly")));
      Assert.That(list.Items.Select(i => i.Text), Is.EqualTo(new[] { "Alpha", "Beta" }));
      Assert.That(list.Items[0].SubItems, Is.EqualTo(new[] { "2 KB" }));
      Assert.That(list.Items[1].Checked, Is.True);
      Assert.That(notes.Lines, Is.EqualTo(new[] { "First line", "Second line" }));
      Assert.That(notes.Font.SizeInPoints, Is.EqualTo(9f).Within(0.001f), "12px at 96 DPI is 9pt");
      Assert.That(pick.Items.Cast<object>(), Is.EqualTo(new[] { "Small", "Large" }));
      Assert.That(form.Text, Is.EqualTo("Files"));
      Assert.That(form.Cursor.Kind, Is.EqualTo(CursorKind.Custom));
    });
    using var copy = new ImageList(new System.Drawing.Size(2, 2));
    copy.Add([0, 0, 0, 0]);
    form.GetType().GetMethod("CopyTo")!.Invoke(form, [copy]);
    Assert.That((copy.Count, copy.IndexOfKey("first"), copy.IndexOfKey("grey.png")), Is.EqualTo((3, 0, 1)));
  }

  [Test]
  public async Task Linked_text_and_byte_files_are_embedded_for_the_accessor_generator() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Properties/Resources.Designer.cs", "namespace Store.Properties; internal class Resources { private static System.Resources.ResourceManager resourceMan; }");
    File.WriteAllBytes(Path.Combine(this.Input, "Properties", "readme.txt"), [0x47, 0x72, 0xFC, 0xDF, 0x65]);
    File.WriteAllBytes(Path.Combine(this.Input, "Properties", "data.bin"), [1, 2, 3]);
    File.WriteAllBytes(Path.Combine(this.Input, "Properties", "ding.wav"), [4, 5]);
    this.Write("Properties/Resources.resx", $"""
      <root>
        <data name="Readme" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>readme.txt;System.String, mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089;Windows-1252</value></data>
        <data name="Data" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>data.bin;System.Byte[], mscorlib</value></data>
        <data name="Ding" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>ding.wav;System.IO.MemoryStream, mscorlib</value></data>
        <data name="Missing" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>../outside.txt;System.String, mscorlib</value></data>
        {Data("Lines", NrbfWriter.Write(new string?[] { "a" }))}
      </root>
      """);
    var result = await this.Import();
    var doc = ResxDocument.Load(Path.Combine(this.Output, "Properties", "Resources.resx"));
    Assert.Multiple(() => {
      Assert.That(doc.Find("Readme")!.Value, Is.EqualTo("Grüße"));
      Assert.That(doc.Find("Data")!.GetBytes(), Is.EqualTo(new byte[] { 1, 2, 3 }));
      Assert.That(doc.Find("Ding")!.GetBytes(), Is.EqualTo(new byte[] { 4, 5 }));
      Assert.That(doc.Find("Missing")!.Kind, Is.EqualTo(ResxValueKind.FileReference));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item), Is.EquivalentTo(new[] { "Missing", "Lines" }));
      Assert.That(result.Report.Items.Single(i => i.Item == "Lines").Detail, Does.Contain("System.String[]"));
    });
  }

  [Test]
  public async Task The_compile_check_sees_the_accessor_the_generator_makes_from_a_strings_resx() {
    // The shape of dockpanelsuite (#577): a Strings.resx with Visual Studio's accessor, used by the code.
    this.WriteForm("", "this.Text = \"designed\";");
    this.Write("Home.cs", """
      using System.Windows.Forms;
      namespace Store;
      public partial class Home : Form {
        public Home() {
          InitializeComponent();
          this.Text = Strings.Caption;
          this.Controls.Add(new Label { Text = Strings.Greeting });
        }
      }
      """);
    this.Write("Strings.Designer.cs", """
      namespace Store {
        internal class Strings {
          private static global::System.Resources.ResourceManager resourceMan;
          internal static global::System.Resources.ResourceManager ResourceManager => resourceMan ??= new global::System.Resources.ResourceManager("Store.Strings", typeof(Strings).Assembly);
          internal static string Caption => ResourceManager.GetString("Caption");
          internal static string Greeting => ResourceManager.GetString("Greeting");
        }
      }
      """);
    this.Write("Strings.resx", """
      <root>
        <data name="Caption" xml:space="preserve"><value>Docking</value></data>
        <data name="Greeting" xml:space="preserve"><value>Hello</value></data>
      </root>
      """);
    var result = await this.Import();
    var code = this.Read("Home.cs");
    var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("this.Text = Strings.Caption;"), code);
      Assert.That(attention, Is.Empty, string.Join("\n", attention.Select(i => $"{i.File}:{i.Line} {i.Item} {i.Detail}")));
    });
    this.Compile(result);
  }

  /// <summary>Compiles the converted project with the resource generators and creates the form <c>Store.Home</c>.</summary>
  private object Run(ProjectImportResult result) {
    var compilation = this.Compile(result).WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    var assembly = System.Reflection.Assembly.Load(image.ToArray());
    return Activator.CreateInstance(assembly.GetType("Store.Home")!)!;
  }

  private static int[] Pixels(ImageList images, int index)
    => (int[])typeof(ImageList).GetMethod("GetPixels", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(images, [index])!;

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(owner)!;

  private Compilation Compile(ProjectImportResult result) {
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

    return output;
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
