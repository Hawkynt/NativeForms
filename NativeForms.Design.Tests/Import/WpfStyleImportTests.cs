using System.Drawing;
using System.Reflection;
using Hawkynt.NativeForms.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#483: styles, resources and the colours of the system in an imported WPF project.</summary>
[TestFixture]
internal sealed class WpfStyleImportTests : ImportFixture {
  private const string Names = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:sys="clr-namespace:System;assembly=mscorlib" """;

  private sealed record Converted(string Designer, string Class, DesignScene Scene, IReadOnlyList<MigrationItem> Items, string? Constants) {
    internal T Get<T>(string name) where T : Control => (T)this.Scene.Find(name)!;
    internal string[] Attention => [.. this.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item is not ("Project" or "Application")).Select(static i => $"{i.File}:{i.Line} {i.Item}")];
  }

  /// <summary>Imports a window of a project with those application resources.</summary>
  private async Task<Converted> Show(string window, string application = "", string attributes = "") {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("App.xaml", $"<Application x:Class=\"Store.App\" {Names}><Application.Resources>\n{application}\n</Application.Resources></Application>");
    this.Write("MainWindow.xaml", $"<Window x:Class=\"Store.MainWindow\" {Names} {attributes}>\n{window}\n</Window>");
    var result = await this.Import();
    var file = result.Forms.Single();
    var designer = File.ReadAllText(file);
    var constants = Directory.GetFiles(Path.GetDirectoryName(file)!, "AppResources*.cs").SingleOrDefault();
    var document = DesignDocument.Parse(designer, constants: DesignConstants.Of(file, Path.Combine(this.Output, "Store.csproj")));
    Assert.That(document.HasErrors, Is.False);
    return new(designer, File.ReadAllText(file.Replace(".Designer.cs", ".cs")), DesignScene.Build(document, ToolkitCatalog.Catalog), result.Report.Items, constants is null ? null : File.ReadAllText(constants));
  }

  [Test]
  public async Task Given_AnImplicitStyleInTheApplication_Then_EveryButtonHasItsMargin() {
    var view = await this.Show("""<StackPanel><Button x:Name="a"/><Button x:Name="b" Margin="0"/><CheckBox x:Name="c"/></StackPanel>""",
      """<Style TargetType="Button"><Setter Property="Margin" Value="4"/></Style>""");
    Assert.That(new[] { "a", "b", "c" }.Select(n => view.Get<Control>(n).Margin), Is.EqualTo(new[] { new Padding(4), new Padding(0), new Padding(0) }));
    Assert.That(view.Attention, Is.Empty);
    Assert.That(view.Items.Where(static i => i.Item == "Styles").Select(static i => (i.File, i.Outcome, i.Detail)),
      Is.EqualTo(new[] { ("Store.csproj", MigrationOutcome.Adjusted, "1 style became plain values on 2 elements: a change to one is a change to each of these elements.") }));
  }

  [Test]
  public async Task Given_StylesBasedOnOneAnother_Then_TheNearestSetterCountsAndTheElementItself() {
    var view = await this.Show("""<StackPanel><Button x:Name="a" Style="{StaticResource Third}"/><Button x:Name="b" Style="{StaticResource Third}" FontWeight="Normal" Width="80"/></StackPanel>""", """
      <Style x:Key="First" TargetType="Control"><Setter Property="FontSize" Value="16"/><Setter Property="Width" Value="100"/><Setter Property="FontWeight" Value="Bold"/></Style>
      <Style x:Key="Second" TargetType="Button" BasedOn="{StaticResource First}"><Setter Property="Width" Value="110"/><Setter Property="Content" Value="Go"/></Style>
      <Style x:Key="Third" TargetType="Button" BasedOn="{StaticResource Second}"><Setter Property="Width" Value="120"/></Style>
      """);
    var (a, b) = (view.Get<Button>("a"), view.Get<Button>("b"));
    using (Assert.EnterMultipleScope()) {
      Assert.That((a.Width, a.Text, a.Font.SizeInPoints, a.Font.Style == FontStyle.Bold), Is.EqualTo((120, "Go", 12f, true)));
      Assert.That((b.Width, b.Text, b.Font.SizeInPoints, b.Font.Style == FontStyle.Bold), Is.EqualTo((80, "Go", 12f, false)));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ResourcesInMergedDictionaries_Then_ValuesTextsTracksAndColoursTakeThem() {
    this.Write("Look/Base.xaml", $"""
      <ResourceDictionary {Names}><Color x:Key="Deep">#102030</Color><GridLength x:Key="Side">60</GridLength><sys:String x:Key="Ok">Accept</sys:String>
      <Thickness x:Key="Gap">1,2,3,4</Thickness></ResourceDictionary>
      """);
    this.Write("Look/Theme.xaml", $"""<ResourceDictionary {Names}><ResourceDictionary.MergedDictionaries><ResourceDictionary Source="Base.xaml"/></ResourceDictionary.MergedDictionaries><SolidColorBrush x:Key="Face" Color="{"{StaticResource Deep}"}"/></ResourceDictionary>""");
    this.Write("Unused.xaml", $"<ResourceDictionary {Names}/>");
    var view = await this.Show("""
      <Grid Background="{DynamicResource Face}"><Grid.ColumnDefinitions><ColumnDefinition Width="{StaticResource Side}"/><ColumnDefinition/></Grid.ColumnDefinitions>
        <Button x:Name="a" Content="{StaticResource Ok}" Margin="{StaticResource Gap}"/><TextBlock x:Name="t" Foreground="White" Grid.Column="1" Text="x"/></Grid>
      """, """<ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary Source="/Store;component/look/theme.xaml"/></ResourceDictionary.MergedDictionaries></ResourceDictionary>""");
    using (Assert.EnterMultipleScope()) {
      Assert.That((view.Get<Button>("a").Text, view.Get<Button>("a").Margin), Is.EqualTo(("Accept", new Padding(1, 2, 3, 4))));
      Assert.That(view.Designer, Does.Contain("SizeType.Absolute, AppResources.Side)").And.Contain("tableLayoutPanel1.BackColor = AppResources.Face;").And.Contain("this.t.ForeColor = Color.White;"));
      Assert.That(view.Constants, Does.Contain("internal static readonly Color Deep = Color.FromArgb(16, 32, 48);").And.Contain("internal static readonly Color Face = Deep;").And.Contain("internal const float Side = 60F;")
        .And.Contain("internal const string Ok = \"Accept\";").And.Contain("internal static readonly Padding Gap = new Padding(1, 2, 3, 4);"));
      Assert.That(((TableLayoutPanel)view.Scene.Find("tableLayoutPanel1")!).ColumnStyles[0].Width, Is.EqualTo(60f));
      Assert.That(view.Attention, Is.EqualTo(new[] { "Unused.xaml:1 ResourceDictionary" }));
    }
  }

  [Test]
  public async Task Given_ColoursAroundAControl_Then_AButtonAndAFieldKeepTheirOwnAndTextTakesThem() {
    var view = await this.Show("""
      <StackPanel Background="Navy" TextElement.FontSize="3"><TextBlock x:Name="t" Text="x"/><Button x:Name="b"/><TextBox x:Name="f"/><Button x:Name="c" Background="Transparent"/>
        <TextBox x:Name="g" Background="#80FFFFFF"/></StackPanel>
      """, attributes: "Foreground=\"White\" Background=\"{x:Null}\"");
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.ForeColor = Color.White;").And.Contain("tableLayoutPanel1.BackColor = Color.Navy;"));
      Assert.That(view.Designer, Does.Not.Contain("this.t.BackColor").And.Not.Contain("this.t.ForeColor").And.Not.Contain("this.BackColor"));
      Assert.That(view.Designer, Does.Not.Contain("this.b.BackColor").And.Contain("this.c.BackColor = Color.Transparent;").And.Contain("this.b.ForeColor = theme.ControlText;").And.Contain("this.f.BackColor = theme.FieldBackground;"));
      Assert.That(view.Attention, Is.EqualTo(new[] { "MainWindow.xaml:2 TextElement.FontSize", "MainWindow.xaml:3 Background" }), "a colour that lets something through is left (#488)");
    }
  }

  [Test]
  public async Task Given_ColoursOfTheControlsThemselves_Then_NothingIsWritten() {
    var view = await this.Show("""
      <StackPanel Background="{DynamicResource {x:Static SystemColors.ControlBrushKey}}"><TextBlock Text="x" Foreground="{DynamicResource TextFillColorPrimaryBrush}"/>
        <TextBox Background="{x:Static SystemColors.WindowBrush}"/><Button Background="{DynamicResource ControlFillColorDefaultBrush}"/></StackPanel>
      """);
    Assert.That(view.Designer, Does.Not.Contain("Color"));
    Assert.That(view.Attention, Is.Empty);
  }

  [Test]
  public async Task Given_AColourOfTheSystem_When_TheThemeChanges_Then_TheControlFollowsUntilTheWindowIsGone() {
    var view = await this.Show("""<StackPanel><TextBlock x:Name="t" Foreground="{DynamicResource Mark}" Text="x"/></StackPanel>""",
      """<SolidColorBrush x:Key="Mark" Color="{DynamicResource {x:Static SystemColors.AccentColorKey}}"/>""");
    var compilation = WinFormsReference.Instance.Toolkit.WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
      CSharpSyntaxTree.ParseText(view.Designer), CSharpSyntaxTree.ParseText(view.Class));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty);

    var before = Application.Theme;
    try {
      using var form = (Form)Activator.CreateInstance(Assembly.Load(image.ToArray()).GetType("Store.MainWindow")!)!;
      var text = (Label)form.GetType().GetField("t", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
      form.GetType().GetMethod("ApplyThemeColors", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, [form, EventArgs.Empty]);
      Assert.That(text.ForeColor, Is.EqualTo(Application.SystemTheme.Accent));
      Application.Theme = DarkTheme.Instance;
      Assert.That(text.ForeColor, Is.EqualTo(DarkTheme.Instance.Accent));
      form.Dispose();
      Application.Theme = DefaultTheme.Instance;
      Assert.That(text.ForeColor, Is.EqualTo(DarkTheme.Instance.Accent));
    } finally {
      Application.Theme = before;
    }
  }

  [Test]
  public async Task Given_WhatIsNotConverted_Then_TheReportHasItOnceWhereItIs() {
    var view = await this.Show("""
      <StackPanel><StackPanel.Resources><DataTemplate x:Key="D"/><DataTemplate x:Key="E"/></StackPanel.Resources>
        <Button Content="1"/><Button Content="2"/><CheckBox Content="3" Style="{StaticResource Later}"/><Button Content="4" Style="{StaticResource {x:Type Button}}"/></StackPanel>
      """, """
      <Style TargetType="Button">
        <Setter Property="Template"><Setter.Value><ControlTemplate/></Setter.Value></Setter>
        <Setter Property="SnapsToDevicePixels" Value="True"/>
        <Setter Property="Width" Value="wide"/>
        <Setter Property="ToolTip" Value="{Binding Tip}"/>
        <Style.Triggers><Trigger Property="IsMouseOver" Value="True"/></Style.Triggers>
      </Style>
      <LinearGradientBrush x:Key="Fade"/>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Attention, Is.EquivalentTo(new[] {
        "App.xaml:3 Setter Template", "App.xaml:5 Button.Width", "App.xaml:6 Setter ToolTip", "App.xaml:7 Style.Triggers", "App.xaml:9 LinearGradientBrush", "MainWindow.xaml:2 DataTemplate", "MainWindow.xaml:3 Later",
      }));
      string Detail(string item) => view.Items.Single(i => i.Item == item).Detail;
      Assert.That(Detail("Setter Template"), Is.EqualTo("Not converted for Button (#486). Review it in the original style."));
      Assert.That(Detail("Setter ToolTip"), Does.EndWith("Recreate the binding, resource or expression {Binding Tip}."));
      Assert.That(Detail("Setter SnapsToDevicePixels"), Does.StartWith("Left out: "));
      Assert.That(Detail("Style.Triggers"), Does.Contain("(#487)"));
      Assert.That(Detail("DataTemplate"), Does.StartWith("2 resources of this kind").And.Contain("(#486)"));
    }
  }

  [Test]
  public async Task Given_CodeThatReplacesAResource_Then_TheReportHasItsLine() {
    this.Write("Skin.cs", "class Skin {\n  void Dark(System.Windows.Application app) {\n    app.Resources[\"Face\"] = null;\n    var known = app.Resources[\"Face\"] == null;\n    app.Resources[\"Other\"] = null;\n  }\n}");
    var view = await this.Show("""<Grid Background="{DynamicResource Face}"/>""", """<SolidColorBrush x:Key="Face" Color="Red"/>""");
    Assert.That(view.Attention.Where(static a => a.EndsWith("Face", StringComparison.Ordinal)), Is.EqualTo(new[] { "Skin.cs:3 Face" }));
  }

  /// <summary>Compiles a converted window and shows it.</summary>
  private static Form Run(Converted view, string? constants = null) {
    var compilation = WinFormsReference.Instance.Toolkit.WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
      new[] { view.Designer, view.Class, constants ?? view.Constants ?? "" }.Select(static t => CSharpSyntaxTree.ParseText(t)));
    using var image = new MemoryStream();
    Assert.That(compilation.Emit(image).Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
    return (Form)Activator.CreateInstance(Assembly.Load(image.ToArray()).GetType("Store.MainWindow")!)!;
  }

  private static T Field<T>(Form form, string name) => (T)form.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;

  [Test]
  public async Task Given_ABrushThatFortyButtonsUse_When_ItsConstantChanges_Then_AllHaveTheNewColourInTheDesignViewAndTheApplication() {
    var names = Enumerable.Range(0, 40).Select(static i => $"b{i}").ToArray();
    // Half of them have it from a style.
    var view = await this.Show($"<StackPanel>{string.Concat(names.Select(static (n, i) => $"<Button x:Name=\"{n}\" {(i % 2 == 0 ? "Background=\"{StaticResource accent.brush}\"" : "Style=\"{DynamicResource Strong}\"")}/>"))}</StackPanel>", """
      <SolidColorBrush x:Key="accent.brush" Color="Navy"/>
      <Style x:Key="Strong" TargetType="Button"><Setter Property="Background" Value="{StaticResource accent.brush}"/></Style>
      """);
    Assert.That(names.Select(n => view.Get<Button>(n).BackColor), Is.All.EqualTo(Color.Navy));
    using (var form = Run(view))
      Assert.That(names.Select(n => Field<Button>(form, n).BackColor), Is.All.EqualTo(Color.Navy));

    var file = Path.Combine(this.Output, "NativeFormsViews", "AppResources.cs");
    var changed = view.Constants!.Replace("AccentBrush = Color.Navy;", "AccentBrush = Color.Teal;", StringComparison.Ordinal);
    Assert.That(changed, Is.Not.EqualTo(view.Constants));
    File.WriteAllText(file, changed);
    var again = DesignScene.Build(DesignDocument.Parse(view.Designer, constants: DesignConstants.Of(file, Path.Combine(this.Output, "Store.csproj"))), ToolkitCatalog.Catalog);
    Assert.That(names.Select(n => again.Find(n)!.BackColor), Is.All.EqualTo(Color.Teal));
    using (var form = Run(view, changed))
      Assert.That(names.Select(n => Field<Button>(form, n).BackColor), Is.All.EqualTo(Color.Teal));
    Assert.That(view.Attention, Is.Empty);
    Assert.That(view.Items.Single(static i => i.Item == "Resources").Detail, Is.EqualTo("1 named resource is a constant in NativeFormsViews/AppResources.cs: a change there is one for every element that has the value."));
  }

  [Test]
  public async Task Given_NumbersAndTexts_Then_TheConstantsHaveThemAsTheControlsTakeThem() {
    var view = await this.Show("""
      <StackPanel><Button x:Name="a" Content="{StaticResource save}" FontSize="{StaticResource Big}" Width="{StaticResource Wide}" ToolTip="{StaticResource Tip}"/>
        <TextBlock x:Name="t" Text="{StaticResource Tip}"/><CheckBox x:Name="c" Content="{StaticResource save}"/></StackPanel>
      """, """
      <sys:String x:Key="save">_Save</sys:String><sys:Double x:Key="Big">16</sys:Double><sys:Double x:Key="Wide">120</sys:Double><sys:String x:Key="Tip">A &amp; "B"</sys:String>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.a.Text = AppResources.Save;").And.Contain("this.c.Text = AppResources.Save;").And.Contain("Font(\"Segoe UI\", AppResources.Big, ").And.Contain("Size = new Size(AppResources.Wide, "));
      Assert.That(view.Constants, Does.Contain("const string Save = \"&Save\";").And.Contain("const float Big = 12F;").And.Contain("const int Wide = 120;"));
      // A label takes the & twice, a hint does not: two texts.
      Assert.That(view.Designer, Does.Contain("SetToolTip(this.a, AppResources.Tip").And.Contain("this.t.Text = AppResources.Tip"));
      var (a, t) = (view.Get<Button>("a"), view.Get<Label>("t"));
      Assert.That((a.Text, a.Font.SizeInPoints, a.Width, t.Text), Is.EqualTo(("&Save", 12f, 120, "A && \"B\"")));
      Assert.That(view.Attention, Is.Empty);
    }

    using var form = Run(view);
    Assert.That((Field<Button>(form, "a").Text, Field<Button>(form, "a").Width, Field<Label>(form, "t").Text), Is.EqualTo(("&Save", 120, "A && \"B\"")));
  }

  [Test]
  public async Task Given_ResourcesInTexts_Then_ALabelHasTheConstantsAndTheReportThoseInsideABox() {
    var view = await this.Show("""
      <StackPanel><TextBlock x:Name="one" FontSize="{StaticResource Big}" Foreground="{StaticResource Ink}"><Bold>All</Bold></TextBlock>
        <TextBlock x:Name="two" FontSize="{StaticResource Big}" Foreground="{StaticResource Ink}">Some <Run Foreground="{StaticResource Warn}">red</Run></TextBlock></StackPanel>
      """, """<sys:Double x:Key="Big">16</sys:Double><SolidColorBrush x:Key="Ink" Color="Navy"/><SolidColorBrush x:Key="Warn" Color="Red"/>""");
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.one.Font = new Hawkynt.NativeForms.Drawing.Font(\"Segoe UI\", AppResources.Big, Hawkynt.NativeForms.Drawing.FontStyle.Bold);").And.Contain("this.one.ForeColor = AppResources.Ink;"));
      Assert.That(view.Designer, Does.Contain("this.two.ForeColor = AppResources.Ink;").And.Contain("this.two.Font = new Hawkynt.NativeForms.Drawing.Font(\"Segoe UI\", 12F, "), "the parts have the size themselves");
      Assert.That(view.Get<Control>("two"), Is.InstanceOf<RichTextBox>());
      Assert.That(view.Items.Where(static i => i.Detail.Contains("written out", StringComparison.Ordinal)).Select(static i => (i.Item, i.Outcome)), Is.EquivalentTo(new[] { ("Big", MigrationOutcome.Adjusted), ("Warn", MigrationOutcome.Adjusted) }));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_TwoResourcesOfOneColour_Then_EachKeepsItsName() {
    var view = await this.Show("""<StackPanel Background="{StaticResource Outer}"><StackPanel x:Name="p" Background="{StaticResource Inner}"/></StackPanel>""",
      """<SolidColorBrush x:Key="Outer" Color="Red"/><SolidColorBrush x:Key="Inner" Color="Red"/>""");
    Assert.That(view.Designer, Does.Contain("BackColor = AppResources.Outer;").And.Contain("this.p.BackColor = AppResources.Inner;"));
  }

  [Test]
  public async Task Given_KeysThatAreNoNamesOrTaken_Then_TheConstantsHaveOthersAndCompile() {
    this.Write("Names.cs", "namespace Store { class Color { } class AppResources { } }");
    var view = await this.Show("""
      <StackPanel><Button x:Name="a" Background="{StaticResource Color}"/><Button x:Name="b" Background="{StaticResource 1st one}"/><Button x:Name="c" Background="{StaticResource Equals}"/>
        <StackPanel><StackPanel.Resources><SolidColorBrush x:Key="Color" Color="Green"/></StackPanel.Resources><Button x:Name="d" Background="{StaticResource Color}"/></StackPanel></StackPanel>
      """, """<SolidColorBrush x:Key="Color" Color="Red"/><SolidColorBrush x:Key="1st one" Color="Blue"/><SolidColorBrush x:Key="Equals" Color="#010203"/>""");
    Assert.That(new[] { "a", "b", "c", "d" }.Select(n => view.Get<Button>(n).BackColor), Is.EqualTo(new[] { Color.Red, Color.Blue, Color.FromArgb(1, 2, 3), Color.Green }));
    Assert.That(view.Constants, Does.Contain("class AppResources2").And.Contain(" Color2 = ").And.Contain(" _1stOne = ").And.Contain(" Equals2 = ").And.Contain(" Color3 = "));
    using var form = Run(view);
    Assert.That(Field<Button>(form, "d").BackColor, Is.EqualTo(Color.Green));
  }

  [Test]
  public async Task Given_AValueThatIsComputedWithAnother_Then_TheReportSaysWhereItIsWrittenOut() {
    var view = await this.Show("""<Border BorderThickness="3" Padding="{StaticResource Gap}"><Button x:Name="a" HorizontalAlignment="{StaticResource Side}"/></Border>""",
      """<Thickness x:Key="Gap">4</Thickness><HorizontalAlignment x:Key="Side">Right</HorizontalAlignment>""");
    Assert.That(view.Constants, Is.Null);
    Assert.That(view.Designer, Does.Contain("new Padding(7)"));
    Assert.That(view.Items.Where(static i => i.File == "App.xaml" && i.Item is "Gap" or "Side").Select(static i => (i.Item, i.Line, i.Outcome, i.Detail)), Is.EquivalentTo(new[] {
      ("Gap", 2, MigrationOutcome.Adjusted, "Padding in MainWindow.xaml:2 has the value of this resource written out, as it is converted or computed there. Change it there as well."),
      ("Side", 2, MigrationOutcome.Adjusted, "HorizontalAlignment in MainWindow.xaml:2 has the value of this resource written out, as it is converted or computed there. Change it there as well."),
    }));
  }

  [Test]
  public async Task Given_CodeThatReplacesAConstant_Then_TheReportNamesIt() {
    this.Write("Skin.cs", "class Skin {\n  void Dark(System.Windows.Application app) => app.Resources[\"Face\"] = null;\n}");
    var view = await this.Show("""<Grid Background="{DynamicResource Face}"/>""", """<SolidColorBrush x:Key="Face" Color="Red"/>""");
    Assert.That(view.Items.Single(static i => i.Item == "Face").Detail, Does.Contain("the constant AppResources.Face"));
  }

  [Test]
  public async Task Given_AViewInAnotherNamespaceAndATypeNamedColor_Then_ItNamesTheConstantInFullAndCompiles() {
    this.Write("Names.cs", "namespace Store { class Color { } }");
    this.Write("Box.xaml", $"""<UserControl x:Class="Other.Box" {Names}><Button x:Name="a" Background="{"{StaticResource Face}"}"/></UserControl>""");
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("App.xaml", $"""<Application x:Class="Store.App" {Names}><Application.Resources><SolidColorBrush x:Key="Face" Color="Red"/></Application.Resources></Application>""");
    var file = (await this.Import()).Forms.Single();
    var (designer, constants) = (File.ReadAllText(file), this.Read("NativeFormsViews/AppResources.cs"));
    Assert.That(designer, Does.Contain("this.a.BackColor = global::Store.AppResources.Face;"));
    var compilation = WinFormsReference.Instance.Toolkit.WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
      new[] { designer, File.ReadAllText(file.Replace(".Designer.cs", ".cs")), constants, "namespace Store { class Color { } }" }.Select(static t => CSharpSyntaxTree.ParseText(t)));
    Assert.That(compilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
    var scene = DesignScene.Build(DesignDocument.Parse(designer, constants: DesignConstants.Of(file, Path.Combine(this.Output, "Store.csproj"))), ToolkitCatalog.Catalog);
    Assert.That(scene.Find("a")!.BackColor, Is.EqualTo(Color.Red));
  }
}
