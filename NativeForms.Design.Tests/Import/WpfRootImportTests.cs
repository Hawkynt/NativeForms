using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1253: views whose root is a panel or a control, and WPF projects without views.</summary>
[TestFixture]
internal sealed class WpfRootImportTests : ImportFixture {
  private const string Names = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:local="clr-namespace:Store" """;
  private const string App = $"""<Application {Names} x:Class="Store.App" StartupUri="Pane.xaml" />""";

  private static string Project(string more = "") => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <TargetFramework>net8.0-windows</TargetFramework>
        <UseWPF>true</UseWPF>{more}
      </PropertyGroup>
    </Project>
    """;

  private string Hand => this.Read("NativeFormsViews/Pane.cs");
  private string Designer => this.Read("NativeFormsViews/Pane.Designer.cs");

  private static (string File, int Line, string Item)[] Attention(ProjectImportResult result)
    => [.. result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => (i.File.Replace('\\', '/'), i.Line, i.Item))];

  /// <summary>Compiles what the converted project compiles, and makes its view.</summary>
  private UserControl Make() {
    var sources = System.Xml.Linq.XElement.Parse(this.Read("Store.csproj")).Descendants("Compile").Select(c => this.Read(((string)c.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar)));
    using var image = new MemoryStream();
    var compiled = CSharpCompilation.Create("Store" + Guid.NewGuid().ToString("N"), sources.Append(ViewCode.Imports).Select(static t => CSharpSyntaxTree.ParseText(t)),
      [.. WinFormsConverter.Platform.Value, MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)], new(OutputKind.DynamicallyLinkedLibrary)).Emit(image);
    Assert.That(compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
    image.Position = 0;
    return (UserControl)Activator.CreateInstance(new System.Runtime.Loader.AssemblyLoadContext(null).LoadFromStream(image).GetType("Store.Pane")!)!;
  }

  [TestCase("Canvas", "Panel")]
  [TestCase("StackPanel", "TableLayoutPanel")]
  [TestCase("Grid", "TableLayoutPanel")]
  [TestCase("DockPanel", "TableLayoutPanel")]
  [TestCase("Border", "Panel")]
  public async Task Given_a_panel_as_the_root_Then_it_is_in_a_user_control(string root, string control) {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $"""
      <{root} {Names} x:Class="Store.Pane" x:Name="all" Width="300" Height="200" Background="#123456">
        <Button x:Name="go" Content="Go" Click="Go_Click"/>
      </{root}>
      """);
    this.Write("Pane.xaml.cs", $"using System.Windows;\nnamespace Store;\npublic partial class Pane : {root} {{\n  public Pane() {{ InitializeComponent(); }}\n  private void Go_Click(object sender, RoutedEventArgs e) => go.Content = null;\n  private void Plain() {{ }}\n}}");

    var result = await this.Import();

    using var pane = this.Make();
    var all = pane.Controls.Find("all", true).Single();
    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("class Pane : Hawkynt.NativeForms.UserControl").And.Contain("private void Plain()"));
      Assert.That(pane.Size, Is.EqualTo(new System.Drawing.Size(300, 200)));
      Assert.That(all.GetType().Name, Is.EqualTo(control));
      Assert.That(all.BackColor, Is.EqualTo(System.Drawing.Color.FromArgb(0x12, 0x34, 0x56)));
      Assert.That(all.Controls.Find("go", true), Has.Length.EqualTo(1));
      Assert.That(result.Forms.Select(Path.GetFileName), Is.EqualTo(new[] { "Pane.Designer.cs" }));
      var entry = result.Report.Items.Single(static i => i.Detail.StartsWith("Converted to Store.Pane", StringComparison.Ordinal));
      Assert.That((entry.Line, entry.Item, entry.Outcome), Is.EqualTo((1, root, MigrationOutcome.Adjusted)));
      Assert.That(entry.Detail, Does.Contain("user control"));
      Assert.That(DesignDocument.Parse(this.Designer).HasErrors, Is.False);
    });
  }

  [Test]
  public async Task Given_a_control_as_the_root_Then_it_is_in_a_user_control() {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $"""<GroupBox {Names} x:Class="Store.Pane" x:Name="box" Header="Details"><CheckBox x:Name="on" Content="On"/></GroupBox>""");

    await this.Import();

    using var pane = this.Make();
    Assert.That(pane.Controls.Find("box", true).Single(), Is.InstanceOf<GroupBox>().With.Property("Text").EqualTo("Details"));
    Assert.That(pane.Controls.Find("on", true).Single(), Is.InstanceOf<CheckBox>());
  }

  [Test]
  public async Task Given_a_margin_around_the_root_Then_the_user_control_has_room_for_it() {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $"""<Canvas {Names} x:Class="Store.Pane" Width="300" Height="200" Margin="10,20,30,40"/>""");

    await this.Import();

    using var pane = this.Make();
    Assert.That(pane.Size, Is.EqualTo(new System.Drawing.Size(340, 260)));
  }

  [Test]
  public async Task Given_Loaded_on_the_root_Then_it_is_the_Load_of_the_user_control() {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $"""<Grid {Names} x:Class="Store.Pane" Loaded="Pane_Loaded"/>""");
    this.Write("Pane.xaml.cs", "using System.Windows;\nnamespace Store;\npublic partial class Pane { public Pane() { InitializeComponent(); } private void Pane_Loaded(object sender, RoutedEventArgs e) { } }");

    var result = await this.Import();

    Assert.That(this.Designer, Does.Contain("this.Load += this.Pane_Loaded;"));
    Assert.That(Attention(result).Where(static i => i.File.EndsWith(".xaml", StringComparison.Ordinal)), Is.Empty);
    this.Make().Dispose();
  }

  [Test]
  public async Task Given_commands_and_keys_on_the_root_Then_the_panel_answers_each_once() {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $"""
      <Grid {Names} x:Class="Store.Pane" x:Name="all">
        <Grid.CommandBindings><CommandBinding Command="Save" Executed="OnSave"/></Grid.CommandBindings>
        <Grid.InputBindings><KeyBinding Key="F2" Command="Save"/></Grid.InputBindings>
        <Button x:Name="save" Content="Save" Command="Save"/>
      </Grid>
      """);
    this.Write("Pane.xaml.cs", "using System.Windows.Controls;\nusing System.Windows.Input;\nnamespace Store;\npublic partial class Pane : Grid { public Pane() { InitializeComponent(); } private void OnSave(object sender, ExecutedRoutedEventArgs e) => Tag = (int)(Tag ?? 0) + 1; }");

    var result = await this.Import();

    var pane = this.Make();
    var form = new Form();
    form.Controls.Add(pane);
    Application.Run(form, new Hawkynt.NativeForms.Tests.Fakes.HeadlessBackend());
    var save = (Button)pane.Controls.Find("save", true).Single();
    // As soon as the application is idle.
    ComponentModel.CommandRequery.Suggest();
    save.PerformClick();
    Assert.Multiple(() => {
      Assert.That(pane.Tag, Is.EqualTo(1));
      Assert.That(form.ProcessDialogKey(save, new KeyEventArgs(Keys.F2)), Is.True);
      Assert.That(pane.Tag, Is.EqualTo(2));
      Assert.That(this.Designer.Split("GetCommandBindings()"), Has.Length.EqualTo(2), "one registration");
      Assert.That(this.Designer.Split("GetInputBindings()"), Has.Length.EqualTo(2), "one registration");
      Assert.That(Attention(result).Where(static i => i.File != "Store.csproj"), Is.Empty);
    });
  }

  [Test]
  public async Task Given_a_button_as_the_root_Then_its_bound_command_is_set_once() {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $$"""<Button {{Names}} x:Class="Store.Pane" x:Name="go" Content="Go" Command="{Binding Go}"><Button.DataContext><local:Model/></Button.DataContext></Button>""");
    this.Write("Model.cs", "using System.Windows.Input;\nnamespace Store;\npublic class Model { public ICommand Go { get; } = new RoutedUICommand(\"Go\", \"Go\", typeof(Model)); }");

    var result = await this.Import();

    using var pane = this.Make();
    Assert.Multiple(() => {
      Assert.That(this.Designer.Split("\"Go\", [], "), Has.Length.EqualTo(2), this.Designer);
      Assert.That(Attention(result).Where(static i => i.File != "Store.csproj"), Is.Empty);
    });
  }

  [TestCase("""<Grid.DataContext><local:Model/></Grid.DataContext>""", "")]
  [TestCase("", " DataContext = new Model();")]
  public async Task Given_a_data_context_on_the_root_Then_the_view_has_it_once(string markup, string code) {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $$"""<Grid {{Names}} x:Class="Store.Pane">{{markup}}<TextBox x:Name="name" Text="{Binding Name}"/></Grid>""");
    this.Write("Pane.xaml.cs", $"namespace Store;\npublic partial class Pane {{ public Pane() {{ InitializeComponent();{code} }} }}");
    this.Write("Model.cs", "namespace Store;\npublic class Model { public static int Made; public Model() { ++Made; } public string Name { get; set; } = \"Ada\"; }");

    await this.Import();

    using var pane = this.Make();
    Assert.Multiple(() => {
      Assert.That(pane.DataContext, Is.Not.Null);
      Assert.That(pane.Controls.Find("name", true).Single().Text, Is.EqualTo("Ada"));
      Assert.That(pane.DataContext?.GetType().GetField("Made")!.GetValue(null), Is.EqualTo(1));
    });
  }

  [Test]
  public async Task Given_an_application_that_starts_with_a_panel_Then_the_report_says_it_has_no_window() {
    this.Write("Store.csproj", Project("<OutputType>WinExe</OutputType>"));
    this.Write("App.xaml", App);
    this.Write("Pane.xaml", $"""<StackPanel {Names} x:Class="Store.Pane"/>""");

    var result = await this.Import();

    var entry = result.Report.Items.Single(static i => i.Item == "OutputType");
    Assert.That((entry.Outcome, entry.Detail), Is.EqualTo((MigrationOutcome.NeedsAttention, "No view is a window, so the project builds as a library. Put Store.Pane on a form and start that.")));
  }

  [TestCase("<StackPanel", "")]
  [TestCase("<FlowDocument", "x:Class=\"Store.Text\"")]
  public async Task Given_markup_that_is_no_view_beside_one_Then_it_stays_as_it_is(string root, string type) {
    this.Write("Store.csproj", Project());
    this.Write("Pane.xaml", $"""<Grid {Names} x:Class="Store.Pane"/>""");
    this.Write("Loose.xaml", $"{root} {Names} {type}/>");

    var result = await this.Import();

    Assert.That(result.Forms, Has.Count.EqualTo(1));
    Assert.That(result.Report.Items.Single(static i => i.File == "Loose.xaml").Detail, Does.StartWith("Kept as original markup."));
  }

  [TestCase("UseWPF")]
  [TestCase("UseWpf")] // MSBuild does not mind the case of a property
  public async Task Given_windows_in_code_only_Then_the_report_names_the_files_and_the_project_stays(string property) {
    var project = Project("<OutputType>WinExe</OutputType>").Replace("UseWPF", property);
    this.Write("Store.csproj", project);
    this.Write("Shell.cs", "using System;\nusing System.Windows;\nusing System.Windows.Controls;\nclass Shell : Window { }\n");
    this.Write("Full.cs", "// System.Windows.Window\nclass Full {\n  System.Windows.Window Owner;\n}\n");
    this.Write("Plain.cs", "using System;\nclass Plain { }\n");

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(Attention(result), Is.EquivalentTo(new[] { ("Store.csproj", 4, property), ("Shell.cs", 2, "System.Windows"), ("Full.cs", 3, "System.Windows.Window") }));
      Assert.That(result.Report.Items.Single(i => i.Item == property).Detail, Does.Contain("2 files").And.Contain("left as it was"));
      Assert.That(this.Read("Store.csproj"), Is.EqualTo(project));
      Assert.That(result.Forms, Is.Empty);
    });
  }

  [Test]
  public async Task Given_a_library_of_styles_Then_the_report_names_the_files_and_the_project_stays() {
    var project = Project();
    this.Write("Store.csproj", project);
    this.Write("Themes/Generic.xaml", $"<ResourceDictionary {Names}/>");
    this.Write("Knob.cs", "using System.Windows.Controls;\nclass Knob : Control { }\n");

    var result = await this.Import();

    Assert.That(Attention(result), Is.EquivalentTo(new[] { ("Store.csproj", 4, "UseWPF"), ("Themes/Generic.xaml", 1, "ResourceDictionary"), ("Knob.cs", 1, "System.Windows.Controls") }));
    Assert.That(this.Read("Store.csproj"), Is.EqualTo(project));
  }

  [Test]
  public async Task Given_a_reference_to_WPF_and_windows_in_code_Then_the_report_names_the_files() {
    this.Write("Store.csproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <ItemGroup><Reference Include="PresentationFramework"/></ItemGroup>
      </Project>
      """);
    this.Write("Shell.cs", "using System.Windows;\nclass Shell : Window { }\n");

    var result = await this.Import();

    Assert.That(Attention(result), Is.EquivalentTo(new[] { ("Store.csproj", 2, "Reference"), ("Shell.cs", 1, "System.Windows") }));
  }

  [Test]
  public async Task Given_UseWPF_without_any_WPF_Then_the_project_is_converted_without_it() {
    this.Write("Store.csproj", Project());
    this.Write("Plain.cs", "using System;\nclass Plain { }\n");

    var result = await this.Import();

    Assert.That(this.Read("Store.csproj"), Does.Not.Contain("UseWPF").And.Contain("net10.0"));
    Assert.That(result.Report.Items.Single(static i => i.Item == "UseWPF").Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
  }
}
