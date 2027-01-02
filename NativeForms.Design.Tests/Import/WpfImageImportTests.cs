using System.Runtime.Loader;
using Hawkynt.NativeForms.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#492: the pictures of WPF views, imported, compiled and shown.</summary>
[TestFixture]
internal sealed class WpfImageImportTests : ImportFixture {
  private const string Names = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """;

  /// <summary>A picture of one colour, which tells the files apart.</summary>
  private static byte[] Picture(int width, int height, int argb = unchecked((int)0xFF336699)) => PngWriter.EncodeRgba(width, height, Enumerable.Repeat(argb, width * height).ToArray());

  private void Write(string path, byte[] bytes) {
    var file = Path.Combine(this.Input, path);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllBytes(file, bytes);
  }

  private sealed record View(string Designer, string? Images, System.Xml.Linq.XElement Project, Form Form, MigrationItem[] Items) {
    internal string[] Attention => [.. this.Items.Where(static i => i.File.EndsWith(".xaml", StringComparison.Ordinal) && i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.Line} {i.Item}: {i.Detail}")];
    internal T Find<T>(string name) where T : Control => (T)this.Form.Controls.Find(name, true).Single();
    internal string[] Embedded => [.. this.Project.Descendants("EmbeddedResource").Select(static e => $"{((string)e.Attribute("Include")!).Replace('\\', '/')} as {(string?)e.Attribute("LogicalName")}")];
  }

  /// <summary>Imports a window with <paramref name="content"/>, whose first line is 2, compiles its project with the files in it and makes the window.</summary>
  private async Task<View> Show(string content, string attributes = "", string items = "") {
    this.Write("Store.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup>{items}</Project>");
    this.Write("MainWindow.xaml", $"<Window {Names} x:Class=\"Store.MainWindow\" Width=\"400\" Height=\"300\" {attributes}>\n{content}\n</Window>");
    this.Write("MainWindow.xaml.cs", "using System.Windows; namespace Store; public partial class MainWindow : Window { public MainWindow() { InitializeComponent(); } }");
    var result = await this.Import();
    var designer = File.ReadAllText(result.Forms.Single());
    var project = System.Xml.Linq.XElement.Parse(this.Read("Store.csproj"));
    string PathOf(System.Xml.Linq.XElement item) => Path.Combine(this.Output, ((string)item.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar));
    var sources = project.Descendants("Compile").Select(c => File.ReadAllText(PathOf(c))).Where(static t => !t.Contains("class NativeFormsStartup", StringComparison.Ordinal));
    var resources = project.Descendants("EmbeddedResource").Select(e => new ResourceDescription((string)e.Attribute("LogicalName")!, () => File.OpenRead(PathOf(e)), true));
    using var image = new MemoryStream();
    var emitted = CSharpCompilation.Create("Store" + Guid.NewGuid().ToString("N"), sources.Append(ViewCode.Imports).Select(static t => CSharpSyntaxTree.ParseText(t)),
      [.. WinFormsConverter.Platform.Value, MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)], new(OutputKind.DynamicallyLinkedLibrary)).Emit(image, manifestResources: resources);
    Assert.That(emitted.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty, designer);
    var document = DesignDocument.Parse(designer);
    Assert.That(document.HasErrors, Is.False);
    DesignScene.Build(document, ToolkitCatalog.Catalog);
    image.Position = 0;
    var form = (Form)Activator.CreateInstance(new AssemblyLoadContext(null).LoadFromStream(image).GetType("Store.MainWindow")!)!;
    var images = Path.Combine(this.Output, "NativeFormsViews", "AppImages.cs");
    return new(designer, File.Exists(images) ? File.ReadAllText(images) : null, project, form, [.. result.Report.Items]);
  }

  private static (int, int, int) Look(IImage? image) {
    Assert.That(image, Is.Not.Null);
    var pixels = new int[image!.Width * image.Height];
    Assert.That(image.TryCopyPixels(pixels), Is.True);
    return (image.Width, image.Height, pixels[0]);
  }

  [TestCase("Images/logo.png")]
  [TestCase("/Images/logo.png")]
  [TestCase(@"\images\LOGO.png")]
  [TestCase("/Store;component/Images/logo.png")]
  [TestCase("pack://application:,,,/Images/logo.png")]
  [TestCase("pack://application:,,,/Store;component/Images/logo.png")]
  public async Task Given_an_address_of_a_file_Then_the_picture_box_shows_it(string address) {
    this.Write("Images/logo.png", Picture(8, 4));
    var view = await this.Show($"""<Image x:Name="box" Source="{address}"/>""");

    var box = view.Find<PictureBox>("box");
    Assert.Multiple(() => {
      Assert.That(Look(box.Image), Is.EqualTo((8, 4, unchecked((int)0xFF336699))));
      Assert.That(box.SizeMode, Is.EqualTo(PictureBoxSizeMode.Zoom));
      Assert.That(view.Attention, Is.Empty);
      Assert.That(view.Designer, Does.Contain("this.box.Image = AppImages.Logo;"));
      Assert.That(view.Embedded, Is.EqualTo(new[] { "Images/logo.png as Images/logo.png" }));
      Assert.That(File.Exists(Path.Combine(this.Output, "Images", "logo.png")), Is.True);
    });
  }

  [Test]
  public async Task Given_a_bitmap_written_out_or_among_the_resources_Then_it_is_the_same_picture() {
    this.Write("Images/a b.png", Picture(8, 4));
    var view = await this.Show("""
      <Window.Resources><BitmapImage x:Key="known" UriSource="Images/a b.png"/><Style TargetType="Image"><Setter Property="Source" Value="Images/a%20b.png"/></Style></Window.Resources>
      <StackPanel>
        <Image x:Name="one"><Image.Source><BitmapImage UriSource="Images/a b.png" CacheOption="OnLoad"/></Image.Source></Image>
        <Image x:Name="two" Source="{StaticResource known}"/>
        <Image x:Name="three"/>
      </StackPanel>
      """);

    var one = view.Find<PictureBox>("one").Image;
    Assert.Multiple(() => {
      Assert.That(Look(one).Item1, Is.EqualTo(8));
      Assert.That(view.Find<PictureBox>("two").Image, Is.SameAs(one));
      Assert.That(view.Find<PictureBox>("three").Image, Is.SameAs(one));
      Assert.That(view.Embedded, Has.Length.EqualTo(1));
      Assert.That(view.Attention, Is.Empty);
    });
  }

  [Test]
  public async Task Given_two_files_of_one_name_and_one_with_a_number_Then_each_has_a_name_of_its_own() {
    this.Write("Large/logo.png", Picture(8, 4, -1));
    this.Write("Small/logo.png", Picture(2, 2));
    this.Write("Small/16-x.png", Picture(3, 3));
    var view = await this.Show("""<StackPanel><Image x:Name="a" Source="Large/logo.png"/><Image x:Name="b" Source="Small/logo.png"/><Image x:Name="c" Source="Small/16-x.png"/></StackPanel>""");

    Assert.That(view.Images, Does.Contain(" Logo ").And.Contain(" Logo2 ").And.Contain(" _16X "));
    Assert.That(new[] { "a", "b", "c" }.Select(n => view.Find<PictureBox>(n).Image!.Width), Is.EqualTo(new[] { 8, 2, 3 }));
  }

  [Test]
  public async Task Given_a_linked_file_Then_the_address_is_that_of_the_link() {
    this.Write("App/Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup><ItemGroup><Resource Include=\"..\\Shared\\logo.png\" Link=\"Art\\logo.png\"/></ItemGroup></Project>");
    this.Write("App/MainWindow.xaml", $"<Window {Names} x:Class=\"Store.MainWindow\"><Image Source=\"Art/logo.png\"/></Window>");
    this.Write("Shared/logo.png", Picture(8, 4));
    this.Write("Store.sln", "Microsoft Visual Studio Solution File, Format Version 12.00\nProject(\"{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}\") = \"Store\", \"App\\Store.csproj\", \"{11111111-1111-1111-1111-111111111111}\"\nEndProject\n");

    await this.Import("Store.sln");

    var item = System.Xml.Linq.XElement.Parse(this.Read("App/Store.csproj")).Descendants("EmbeddedResource").Single();
    Assert.That((((string)item.Attribute("Include")!).Replace('\\', '/'), (string?)item.Attribute("LogicalName")), Is.EqualTo(("../Shared/logo.png", "Art/logo.png")));
  }

  [TestCase("Missing.png", "Missing.png")]
  [TestCase("/Other;component/a.png", "Other")]
  [TestCase("pack://siteoforigin:,,,/a.png", "siteoforigin")]
  [TestCase("broken.tif", "broken.tif")]
  public async Task Given_a_picture_that_cannot_come_along_Then_the_report_says_which_and_where(string address, string named) {
    this.Write("broken.tif", [0x49, 0x49, 0x2A, 0, 8, 0, 0, 0]);
    var view = await this.Show($"""<Image x:Name="box" Source="{address}"/>""");

    Assert.That(view.Find<PictureBox>("box").Image, Is.Null);
    Assert.That(view.Attention, Has.Length.EqualTo(1));
    Assert.That(view.Attention[0], Does.StartWith("2 Source: Recreate").And.Contain(named));
    Assert.That(view.Images, Is.Null);
  }

  [Test]
  public async Task Given_a_web_address_Then_the_box_loads_it() {
    var view = await this.Show("""<Image x:Name="box" Source="https://example.com/a.png"/>""");

    Assert.That(view.Designer, Does.Contain("this.box.ImageLocation = \"https://example.com/a.png\";"));
    Assert.That(view.Attention, Is.Empty);
  }

  [TestCase("", PictureBoxSizeMode.Zoom)]
  [TestCase("Stretch=\"Uniform\"", PictureBoxSizeMode.Zoom)]
  [TestCase("Stretch=\"Fill\"", PictureBoxSizeMode.StretchImage)]
  [TestCase("Stretch=\"None\"", PictureBoxSizeMode.CenterImage)]
  public async Task Given_a_stretch_Then_the_box_fits_the_picture_the_same_way(string stretch, PictureBoxSizeMode mode) {
    this.Write("a.png", Picture(8, 4));
    var view = await this.Show($"""<Image x:Name="box" Source="a.png" {stretch}/>""");

    Assert.That(view.Find<PictureBox>("box").SizeMode, Is.EqualTo(mode));
    Assert.That(view.Attention, Is.Empty);
  }

  [Test]
  public async Task Given_a_stretch_that_cuts_the_picture_Then_it_is_shown_whole_and_reported() {
    this.Write("a.png", Picture(8, 4));
    var view = await this.Show("""<Image x:Name="box" Source="a.png" Stretch="UniformToFill"/>""");

    Assert.That(view.Find<PictureBox>("box").SizeMode, Is.EqualTo(PictureBoxSizeMode.Zoom));
    Assert.That(view.Attention.Single(), Does.StartWith("2 Stretch: ").And.Contain("UniformToFill"));
  }

  // The sizes WPF's Image.MeasureOverride gives: as large as the room allows, by its shape.
  [TestCase("Canvas", "", 80, 40)]
  [TestCase("StackPanel Orientation=\"Horizontal\"", "Height=\"20\"", 40, 20)]
  [TestCase("StackPanel", "Width=\"160\"", 160, 80)]
  [TestCase("StackPanel", "HorizontalAlignment=\"Left\" MaxWidth=\"120\"", 120, 60)]
  [TestCase("StackPanel", "HorizontalAlignment=\"Left\" Stretch=\"None\"", 80, 40)]
  public async Task Given_an_image_without_a_size_Then_it_has_the_one_of_its_picture(string panel, string image, int width, int height) {
    this.Write("a.png", Picture(80, 40));
    var view = await this.Show($"""<{panel}><Image x:Name="box" Source="a.png" {image}/></{panel.Split(' ')[0]}>""");

    Assert.That(view.Find<PictureBox>("box").Size, Is.EqualTo(new System.Drawing.Size(width, height)));
  }

  [Test]
  public async Task Given_a_picture_with_a_resolution_Then_its_size_counts_that() {
    // pHYs, 7559 pixels per metre: 192 dpi, so half the size in WPF's units.
    var png = Picture(80, 40);
    byte[] chunk = [0, 0, 0, 9, (byte)'p', (byte)'H', (byte)'Y', (byte)'s', 0, 0, 0x1D, 0x87, 0, 0, 0x1D, 0x87, 1, 0, 0, 0, 0];
    this.Write("a.png", [.. png[..33], .. chunk, .. png[33..]]);
    var view = await this.Show("""<Canvas><Image x:Name="box" Source="a.png"/></Canvas>""");

    Assert.That(view.Find<PictureBox>("box").Size, Is.EqualTo(new System.Drawing.Size(40, 20)));
  }

  [Test]
  public async Task Given_pictures_as_the_content_of_buttons_Then_they_are_their_images() {
    this.Write("a.png", Picture(8, 4));
    var view = await this.Show("""
      <StackPanel>
        <Button x:Name="only"><Image Source="a.png" Stretch="None"/></Button>
        <Button x:Name="beside"><StackPanel Orientation="Horizontal"><Image Source="a.png"/><TextBlock Text="Save_as &amp; go" VerticalAlignment="Center"/></StackPanel></Button>
        <Button x:Name="above"><StackPanel><Label Content="_Up"/><Image Source="a.png"/></StackPanel></Button>
        <CheckBox x:Name="docked"><DockPanel><Image DockPanel.Dock="Right" Source="a.png"/><TextBlock>Right</TextBlock></DockPanel></CheckBox>
      </StackPanel>
      """);

    var (only, beside, above, docked) = (view.Find<Button>("only"), view.Find<Button>("beside"), view.Find<Button>("above"), view.Find<CheckBox>("docked"));
    Assert.Multiple(() => {
      Assert.That(new ButtonBase[] { only, beside, above, docked }.Select(static b => b.Image?.Width), Is.All.EqualTo(8));
      Assert.That((beside.Text, beside.TextImageRelation), Is.EqualTo(("Save_as && go", TextImageRelation.ImageBeforeText)));
      Assert.That((above.Text, above.TextImageRelation), Is.EqualTo(("&Up", TextImageRelation.TextAboveImage)));
      Assert.That((docked.Text, docked.TextImageRelation), Is.EqualTo(("Right", TextImageRelation.TextBeforeImage)));
      Assert.That(view.Attention, Is.Empty);
    });
  }

  [Test]
  public async Task Given_a_button_that_scales_its_picture_Then_the_report_has_both_sizes() {
    this.Write("a.png", Picture(64, 32));
    var view = await this.Show("""<Canvas><Button x:Name="go"><Image Source="a.png" Width="16"/></Button></Canvas>""");

    Assert.That(view.Find<Button>("go").Image?.Width, Is.EqualTo(64));
    Assert.That(view.Attention.Single(), Does.StartWith("2 Image: ").And.Contain("64 x 32").And.Contain("16 x 8"));
  }

  [Test]
  public async Task Given_a_picture_beside_a_bound_text_Then_the_picture_stays_and_the_text_is_reported() {
    this.Write("a.png", Picture(8, 4));
    var view = await this.Show("""<Canvas><Button x:Name="go"><StackPanel><Image Source="a.png"/><TextBlock Text="{Binding Title}"/></StackPanel></Button></Canvas>""");

    Assert.That(view.Find<Button>("go").Image, Is.Not.Null);
    Assert.That(view.Attention.Single(), Does.StartWith("2 Text: ").And.Contain("{Binding Title}"));
  }

  [Test]
  public async Task Given_icons_of_menu_and_bar_items_Then_the_items_have_them() {
    this.Write("a.png", Picture(8, 4));
    var view = await this.Show("""
      <DockPanel>
        <Menu x:Name="menu" DockPanel.Dock="Top"><MenuItem Header="_Open"><MenuItem.Icon><Image Source="a.png" Width="16" Height="16"/></MenuItem.Icon></MenuItem><MenuItem><MenuItem.Header><Image Source="a.png"/></MenuItem.Header></MenuItem></Menu>
        <ToolBar x:Name="bar" DockPanel.Dock="Top"><Button ToolTip="Save"><Image Source="a.png"/></Button></ToolBar>
        <Grid/>
      </DockPanel>
      """);

    var (menu, bar) = (view.Find<MenuStrip>("menu"), view.Find<ToolStrip>("bar"));
    Assert.Multiple(() => {
      Assert.That(menu.Items.Select(static i => (i.Text, i.Image?.Width)), Is.EqualTo(new (string, int?)[] { ("&Open", 8), ("", 8) }));
      Assert.That(bar.Items.Single().Image?.Width, Is.EqualTo(8));
      Assert.That(view.Attention, Is.Empty);
    });
  }

  [Test]
  public async Task Given_a_button_with_other_content_Then_what_is_not_converted_does_not_count_for_its_style() {
    var view = await this.Show("""
      <Window.Resources><Style TargetType="TextBox"><Setter Property="Background" Value="Red"/></Style></Window.Resources>
      <Button><StackPanel><TextBox/><TextBox/></StackPanel></Button>
      """);

    Assert.That(view.Items.Single(static i => i.Item == "Styles").Detail, Does.StartWith("No converted element has the style"));
  }

  [Test]
  public async Task Given_the_icon_of_a_window_Then_the_form_has_it() {
    this.Write("app.png", Picture(8, 4));
    var view = await this.Show("<Grid/>", "Icon=\"app.png\"");

    Assert.That(Look(view.Form.Icon).Item1, Is.EqualTo(8));
    Assert.That(view.Attention, Is.Empty);
  }

  [Test]
  public async Task Given_an_animation_Then_its_first_picture_stands_still_as_in_WPF() {
    // Two frames of one pixel, from the GIF89a specification's blocks.
    byte[] frame = [0x21, 0xF9, 4, 0, 10, 0, 0, 0, 0x2C, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 0x44, 1, 0];
    this.Write("a.gif", [.. "GIF89a"u8, 1, 0, 1, 0, 0x80, 0, 0, 0xFF, 0, 0, 0, 0, 0xFF, .. frame, .. frame, 0x3B]);
    var view = await this.Show("""<Image x:Name="box" Source="a.gif"/>""");

    var image = (AnimatedImage)view.Find<PictureBox>("box").Image!;
    Assert.That((image.FrameCount, image.IsAnimated), Is.EqualTo((2, false)));
  }

  [Test]
  public async Task Given_a_project_with_a_class_of_that_name_Then_the_pictures_get_another() {
    this.Write("a.png", Picture(8, 4));
    this.Write("AppImages.cs", "namespace Store; public class AppImages { }");
    var view = await this.Show("""<Image x:Name="box" Source="a.png"/>""");

    Assert.That(view.Designer, Does.Contain("AppImages2.A;"));
    Assert.That(view.Find<PictureBox>("box").Image, Is.Not.Null);
  }
}
