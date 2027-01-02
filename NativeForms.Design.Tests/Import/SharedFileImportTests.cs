namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Projects of one solution that build the same files (#1030, the shape of DockPanelSuite's themes): each file converts
/// once, with the outcome a project of its own would get, and is reported once.
/// </summary>
[TestFixture]
internal sealed class SharedFileImportTests : ImportFixture {
  private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

  private static string Resx => $"""
    <root>
      <data name="Close" type="System.Drawing.Bitmap, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>{Png}</value></data>
      <data name="Palette" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>palette.bin;System.Byte[], mscorlib</value></data>
    </root>
    """;

  private static string Accessor(string ns) => $$"""
    namespace {{ns}} {
      internal class Resources {
        private static System.Resources.ResourceManager resourceMan;
        internal static System.Resources.ResourceManager ResourceManager => resourceMan ??= new System.Resources.ResourceManager("{{ns}}.Resources", typeof(Resources).Assembly);
        internal static System.Drawing.Bitmap Close => (System.Drawing.Bitmap)ResourceManager.GetObject("Close");
        internal static byte[] Palette => (byte[])ResourceManager.GetObject("Palette");
      }
    }
    """;

  private static string Project(string items) => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <UseWindowsForms>true</UseWindowsForms>
        <TargetFramework>net8.0-windows</TargetFramework>
        <RootNamespace>Dock</RootNamespace>
        <EnableDefaultItems>false</EnableDefaultItems>
      </PropertyGroup>
      <ItemGroup>{items}</ItemGroup>
    </Project>
    """;

  private const string SharedItems = """<Compile Include="Old\*.cs" /><EmbeddedResource Include="Old\Resources.resx" />""";

  private void WriteThemes() {
    this.Write("Dock.slnx", """<Solution><Project Path="Old.csproj" /><Project Path="New.csproj" /><Project Path="Newest.csproj" /></Solution>""");
    this.Write("Old.csproj", Project(SharedItems));
    this.Write("New.csproj", Project(SharedItems + """<Compile Include="New\*.cs" /><EmbeddedResource Include="New\Resources.resx" />"""));
    this.Write("Newest.csproj", Project(SharedItems));
    foreach (var name in new[] { "Old", "New" }) {
      this.Write(name + "/Resources.Designer.cs", Accessor("Dock." + name));
      this.Write(name + "/Resources.resx", Resx);
      this.Write(name + "/palette.bin", "RGB");
    }
    this.Write("Old/Strip.cs", """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Dock.Old {
        public class Strip : Control {
          private Image _close = Resources.Close;
          public byte[] Palette() => Resources.Palette;
          protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.DrawRectangle(SystemPens.ControlDark, 0, 0, 10, 10);
          }
        }
      }
      """);
    this.Write("New/Window.cs", """
      using System.Drawing;
      namespace Dock {
        using New;
        public class Window {
          public Image Close => Resources.Close;
        }
      }
      """);
    this.Write("New/Pane.cs", """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Dock.New {
        public class Pane : Dock.Old.Strip {
          public Image Other { get; } = Resources.Close;
        }
      }
      """);
  }

  [Test]
  public async Task A_file_several_projects_build_converts_once() {
    this.WriteThemes();

    await this.Import("Old.csproj");
    var alone = this.Read("Old/Strip.cs");
    Directory.Delete(this.Output, true);
    var result = await this.Import("Dock.slnx");

    Assert.Multiple(() => {
      Assert.That(this.Read("Old/Strip.cs"), Is.EqualTo(alone), "a second and third conversion change nothing");
      Assert.That(alone.Split("using var __graphics"), Has.Length.EqualTo(2));
      Assert.That(result.Report.Items.Where(i => i.File.EndsWith("Strip.cs", StringComparison.Ordinal)), Is.Unique);
    });
  }

  [Test]
  public async Task Image_resources_several_projects_embed_are_images_in_each_of_them() {
    this.WriteThemes();

    var result = await this.Import("Dock.slnx");

    Assert.Multiple(() => {
      Assert.That(this.Read("Old/Strip.cs"), Does.Contain("_close = global::Hawkynt.NativeForms.Drawing.AnimatedImage.Decode(global::Dock.Old.Resources.Close)"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => $"{i.File}:{i.Line} {i.Detail}"), Is.Empty);
    });
  }

  [Test]
  public async Task A_clone_of_an_image_resource_is_the_image_decoded_for_it() {
    this.WriteThemes();
    this.Write("New/Pane.cs", """
      using System.Drawing;
      namespace Dock.New {
        public unsafe class Pane {
          private readonly Image _close = (Image)Resources.Close.Clone();
          public static int First(int* pixels) { return *pixels; }
        }
      }
      """);

    var result = await this.Import("Dock.slnx");

    Assert.Multiple(() => {
      Assert.That(this.Read("New/Pane.cs"), Does.Contain("AnimatedImage.Decode(global::Dock.New.Resources.Close);"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => $"{i.File}:{i.Line} {i.Detail}"), Is.Empty);
    });
  }

  [Test]
  public async Task Resource_classes_of_one_name_are_told_apart_by_namespace_and_using() {
    this.WriteThemes();

    await this.Import("Dock.slnx");

    Assert.Multiple(() => {
      Assert.That(this.Read("New/Pane.cs"), Does.Contain("AnimatedImage.Decode(global::Dock.New.Resources.Close)"));
      Assert.That(this.Read("New/Window.cs"), Does.Contain("AnimatedImage.Decode(global::Dock.New.Resources.Close)"));
    });
  }

  [Test]
  public async Task A_byte_array_resource_reads_as_an_array() {
    this.WriteThemes();

    await this.Import("Old.csproj");

    Assert.That(this.Read("Old/Strip.cs"), Does.Contain("Palette() => Resources.Palette.ToArray();"));
  }

  [Test]
  public async Task A_shared_form_without_a_designer_file_is_split_once() {
    this.Write("Dock.slnx", """<Solution><Project Path="Old.csproj" /><Project Path="New.csproj" /></Solution>""");
    foreach (var project in new[] { "Old.csproj", "New.csproj" })
      this.Write(project, Project("""<Compile Include="Main.cs" />"""));
    this.Write("Main.cs", """
      using System.Windows.Forms;
      namespace Dock {
        public class Main : Form {
          public Main() { this.InitializeComponent(); }
          private void InitializeComponent() {
            this.Text = "Shop";
          }
        }
      }
      """);

    var result = await this.Import("Dock.slnx");

    Assert.Multiple(() => {
      Assert.That(this.Read("Main.Designer.cs"), Does.Contain("this.Text = \"Shop\";"));
      foreach (var project in new[] { "Old.csproj", "New.csproj" })
        Assert.That(this.Read(project), Does.Contain("Main.Designer.cs"), project);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }
}
