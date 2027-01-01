namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#483: which style and which resource an element gets, on the XAML model.</summary>
[TestFixture]
internal sealed class XamlStyleTests {
  private const string Names = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:sys="clr-namespace:System;assembly=mscorlib" xmlns:local="clr-namespace:Store" """;

  private MigrationReport _report = null!;
  private Dictionary<string, string> _files = null!;

  [SetUp]
  public void Start() => (_report, _files) = (new(), new(StringComparer.OrdinalIgnoreCase));

  private IEnumerable<string> Reported => _report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => $"{i.File}:{i.Line} {i.Item}");

  /// <summary>Reads a window with what is in it, within the application's resources, and gives the value of a member of its element <c>it</c>.</summary>
  private object? Value(string window, string member, string? app = null) {
    if (app is not null)
      _files["App.xaml"] = $"<Application {Names}><Application.Resources>\n{app}\n</Application.Resources></Application>";
    _files["Main.xaml"] = $"<Window x:Class=\"Store.Main\" {Names}>\n{window}\n</Window>";
    var resources = new XamlResources(f => _files.GetValueOrDefault(f), "", "Store", _report, XamlDialect.Wpf);
    if (app is not null)
      resources.ReadApplication("App.xaml");
    var document = XamlDocument.Read(new StringReader(_files["Main.xaml"]), "Main.xaml", _report, XamlDialect.Wpf);
    var scope = resources.Enter(document.Root!, document, "Main.xaml", resources.Application);
    Assert.That(Find(document.Root!, scope), Is.Not.Null, "the window has an element named it");
    var (it, around) = Find(document.Root!, scope)!.Value;
    return resources.Style(it, document, around)?.Value(member, it.Type)?.Value;

    (XamlObject, XamlScope)? Find(XamlObject at, XamlScope outer) {
      if (at.Name == "it")
        return (at, outer);
      foreach (var child in at.Members.Where(static m => m.Name != "Resources").SelectMany(static m => m.Values).OfType<XamlObject>())
        if (Find(child, resources.Enter(child, document, "Main.xaml", outer)) is { } found)
          return found;
      return null;
    }
  }

  private static readonly XamlThickness Four = new(4, 4, 4, 4);

  [Test]
  public void Given_AnImplicitStyleInTheApplication_Then_EveryElementOfTheTypeHasItsSetters() {
    Assert.That(this.Value("""<Button x:Name="it"/>""", "Margin", """<Style TargetType="Button"><Setter Property="Margin" Value="4"/></Style>"""), Is.EqualTo(Four));
    Assert.That(this.Value("""<Button x:Name="it"/>""", "Margin", """<Style TargetType="{x:Type Button}"><Setter Property="Control.Margin"><Setter.Value>4</Setter.Value></Setter></Style>"""), Is.EqualTo(Four));
    Assert.That(this.Value("""<CheckBox x:Name="it"/>""", "Margin", """<Style TargetType="Button"><Setter Property="Margin" Value="4"/></Style>"""), Is.Null);
    Assert.That(this.Reported, Is.Empty);
  }

  [Test]
  public void Given_AStyleForABaseType_Then_OnlyAKeyBringsItToTheElement() {
    const string styles = """<Style TargetType="Control"><Setter Property="Margin" Value="9"/></Style><Style x:Key="Base" TargetType="{x:Type Control}"><Setter Property="Margin" Value="4"/></Style>""";
    Assert.That(this.Value("""<Button x:Name="it"/>""", "Margin", styles), Is.Null);
    Assert.That(this.Value("""<Button x:Name="it" Style="{StaticResource Base}"/>""", "Margin", styles), Is.EqualTo(Four));
    Assert.That(this.Reported, Is.Empty);

    Assert.That(this.Value("""<TextBlock x:Name="it" Style="{StaticResource Base}"/>""", "Margin", styles), Is.Null);
    Assert.That(this.Reported, Is.EqualTo(new[] { "Main.xaml:2 Style" }), "a TextBlock is no Control");
  }

  [Test]
  public void Given_AWindowStyleWithoutAKey_Then_TheDerivedWindowDoesNotGetIt() {
    Assert.That(this.Root("""<Style TargetType="Window"><Setter Property="FontSize" Value="20"/></Style>"""), Is.Null);
    Assert.That(this.Root("""<Style TargetType="local:Main"><Setter Property="FontSize" Value="20"/></Style>"""), Is.EqualTo(20d));
  }

  private object? Root(string app) {
    _files["App.xaml"] = $"<Application {Names}><Application.Resources>{app}</Application.Resources></Application>";
    var resources = new XamlResources(f => _files.GetValueOrDefault(f), "", "Store", _report, XamlDialect.Wpf);
    resources.ReadApplication("App.xaml");
    var document = XamlDocument.Read(new StringReader($"<Window x:Class=\"Store.Main\" {Names}/>"), "Main.xaml", _report, XamlDialect.Wpf);
    return resources.Style(document.Root!, document, resources.Application)?.Value("FontSize", document.Root!.Type)?.Value;
  }

  [Test]
  public void Given_AChainOfThreeStyles_Then_TheMostDerivedSetterWins() {
    const string styles = """
      <Style x:Key="A" TargetType="Button"><Setter Property="Margin" Value="1"/><Setter Property="Width" Value="10"/><Setter Property="Height" Value="7"/></Style>
      <Style x:Key="B" TargetType="Button" BasedOn="{StaticResource A}"><Setter Property="Margin" Value="2"/><Setter Property="Width" Value="20"/></Style>
      <Style x:Key="C" TargetType="Button" BasedOn="{StaticResource B}"><Setter Property="Margin" Value="4"/></Style>
      """;
    Assert.Multiple(() => {
      Assert.That(this.Value("""<Button x:Name="it" Style="{StaticResource C}"/>""", "Margin", styles), Is.EqualTo(Four));
      Assert.That(this.Value("""<Button x:Name="it" Style="{StaticResource C}"/>""", "Width", styles), Is.EqualTo(20d));
      Assert.That(this.Value("""<Button x:Name="it" Style="{StaticResource C}"/>""", "Height", styles), Is.EqualTo(7d));
      Assert.That(this.Reported, Is.Empty);
    });
  }

  [Test]
  public void Given_BasedOnTheTypesOwnStyle_Then_TheOneAroundIsTaken() {
    const string app = """<Style TargetType="Button"><Setter Property="Margin" Value="4"/><Setter Property="Width" Value="10"/></Style>""";
    const string window = """<Window.Resources><Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}"><Setter Property="Width" Value="20"/></Style></Window.Resources><Button x:Name="it"/>""";
    Assert.That((this.Value(window, "Margin", app), this.Value(window, "Width", app)), Is.EqualTo((Four, 20d)));
    Assert.That(this.Value(window, "Width"), Is.EqualTo(20d));
    Assert.That(this.Reported, Is.Empty, "without a style of the application it is the one of the framework, which the control has anyway");
  }

  [Test]
  public void Given_AKeyedStyleOrNone_Then_TheImplicitOneDoesNotCount() {
    const string styles = """<Style TargetType="Button"><Setter Property="Width" Value="10"/></Style><Style x:Key="Own" TargetType="Button"><Setter Property="Margin" Value="4"/></Style>""";
    Assert.That(this.Value("""<Button x:Name="it" Style="{StaticResource Own}"/>""", "Width", styles), Is.Null);
    Assert.That(this.Value("""<Button x:Name="it" Style="{x:Null}"/>""", "Width", styles), Is.Null);
    Assert.That(this.Value("""<Button x:Name="it"><Button.Style><Style TargetType="Button"><Setter Property="Width" Value="30"/></Style></Button.Style></Button>""", "Width", styles), Is.EqualTo(30d));
    Assert.That(this.Reported, Is.Empty);
  }

  [Test]
  public void Given_TheSameKeyInTwoScopes_Then_TheNearestCounts() {
    const string app = """<Style x:Key="S" TargetType="Button"><Setter Property="Width" Value="1"/></Style>""";
    const string window = """
      <Window.Resources><Style x:Key="S" TargetType="Button"><Setter Property="Width" Value="2"/></Style></Window.Resources>
      <StackPanel><StackPanel.Resources><Style x:Key="S" TargetType="Button"><Setter Property="Width" Value="3"/></Style></StackPanel.Resources><Button {0}/></StackPanel>
      """;
    Assert.That(this.Value(window.Replace("{0}", """x:Name="it" Style="{StaticResource S}" """), "Width", app), Is.EqualTo(3d));
    Assert.That(this.Value("""<Window.Resources><Style x:Key="S" TargetType="Button"><Setter Property="Width" Value="2"/></Style></Window.Resources><Button x:Name="it" Style="{StaticResource S}"/>""", "Width", app), Is.EqualTo(2d));
  }

  [Test]
  public void Given_AResourceUsedBeforeItsDefinition_Then_ItIsReportedOrTheOneAroundIsTaken() {
    const string window = """
      <StackPanel><Button x:Name="it"><Button.Style><Style TargetType="Button" BasedOn="{StaticResource Late}"/></Button.Style></Button></StackPanel>
      <Window.Resources><Style x:Key="Late" TargetType="Button"><Setter Property="Width" Value="2"/></Style></Window.Resources>
      """;
    Assert.That(this.Value(window, "Width"), Is.Null);
    Assert.That(_report.Items.Single(static i => i.Item == "Late").Detail, Does.Contain("before its definition in line 3"));
    Assert.That(this.Value(window, "Width", """<Style x:Key="Late" TargetType="Button"><Setter Property="Width" Value="5"/></Style>"""), Is.EqualTo(5d));
  }

  [Test]
  public void Given_MergedDictionaries_Then_OwnKeysAndLaterFilesWin() {
    _files["Styles/One.xaml"] = $"""<ResourceDictionary {Names}><sys:Double x:Key="Big">1</sys:Double><sys:Double x:Key="Wide">11</sys:Double></ResourceDictionary>""";
    _files["Styles/Two.xaml"] = $"""<ResourceDictionary {Names}><ResourceDictionary.MergedDictionaries><ResourceDictionary Source="Three.xaml"/><ResourceDictionary Source="Two.xaml"/></ResourceDictionary.MergedDictionaries><sys:Double x:Key="Big">2</sys:Double></ResourceDictionary>""";
    _files["Styles/Three.xaml"] = $"""<ResourceDictionary {Names}><sys:Double x:Key="Deep">3</sys:Double><sys:Double x:Key="Big">33</sys:Double></ResourceDictionary>""";
    const string app = """
      <ResourceDictionary><ResourceDictionary.MergedDictionaries>
        <ResourceDictionary Source="Styles/One.xaml"/><ResourceDictionary Source="pack://application:,,,/Store;component/styles/Two.xaml"/>
      </ResourceDictionary.MergedDictionaries><sys:Double x:Key="Mine">4</sys:Double>
      <Style TargetType="Button"><Setter Property="Width" Value="{StaticResource Big}"/><Setter Property="Height" Value="{StaticResource Deep}"/><Setter Property="MinWidth" Value="{DynamicResource Wide}"/><Setter Property="MinHeight" Value="{StaticResource Mine}"/></Style></ResourceDictionary>
      """;
    Assert.That(new[] { "Width", "Height", "MinWidth", "MinHeight" }.Select(m => this.Value("""<Button x:Name="it"/>""", m, app)), Is.EqualTo(new object[] { 2d, 3d, 11d, 4d }));
    Assert.That(this.Reported, Is.Empty);
  }

  [Test]
  public void Given_ADictionaryOfAPackagedApp_Then_ItsAddressIsAFileOfTheProject() {
    _files["Look.xaml"] = $"""<ResourceDictionary {Names}><sys:Double x:Key="Big">7</sys:Double></ResourceDictionary>""";
    const string app = """<ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary Source="ms-appx:///Look.xaml"/></ResourceDictionary.MergedDictionaries><Style TargetType="Button"><Setter Property="Width" Value="{StaticResource Big}"/></Style></ResourceDictionary>""";
    Assert.That(this.Value("""<Button x:Name="it"/>""", "Width", app), Is.EqualTo(7d));
    Assert.That(this.Reported, Is.Empty);
  }

  [Test]
  public void Given_WhatCannotBeFound_Then_ItIsReportedOnceWithItsLine() {
    const string app = """<ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary Source="Gone.xaml"/><ResourceDictionary Source="/Other;component/Look.xaml"/></ResourceDictionary.MergedDictionaries></ResourceDictionary>""";
    Assert.That(this.Value("\n<Button x:Name=\"it\" Style=\"{StaticResource Nope}\"/>", "Width", app), Is.Null);
    Assert.That(this.Reported, Is.EqualTo(new[] { "App.xaml:2 Gone.xaml", "App.xaml:2 /Other;component/Look.xaml", "Main.xaml:3 Nope" }));
  }

  [Test]
  public void Given_BrushesAndColours_Then_ASolidOneIsAColourAndAnotherIsNone() {
    const string app = """
      <Color x:Key="Deep">#102030</Color><SolidColorBrush x:Key="A" Color="{StaticResource Deep}"/><SolidColorBrush x:Key="B">Red</SolidColorBrush>
      <LinearGradientBrush x:Key="G"><GradientStop Color="Red"/></LinearGradientBrush><SolidColorBrush x:Key="Half" Color="Red" Opacity="0.5"/>
      <Style TargetType="Button"><Setter Property="Background" Value="{StaticResource A}"/><Setter Property="Foreground" Value="{StaticResource B}"/></Style>
      <Style TargetType="CheckBox"><Setter Property="Background" Value="{StaticResource G}"/><Setter Property="Foreground" Value="{StaticResource Half}"/></Style>
      """;
    Assert.Multiple(() => {
      Assert.That(this.Value("""<Button x:Name="it"/>""", "Background", app), Is.EqualTo(System.Drawing.Color.FromArgb(0x10, 0x20, 0x30)));
      Assert.That(((System.Drawing.Color)this.Value("""<Button x:Name="it"/>""", "Foreground", app)!).ToArgb(), Is.EqualTo(System.Drawing.Color.Red.ToArgb()));
      Assert.That(this.Value("""<CheckBox x:Name="it"/>""", "Background", app), Is.InstanceOf<XamlObject>());
      Assert.That(this.Value("""<CheckBox x:Name="it"/>""", "Foreground", app), Is.InstanceOf<XamlObject>());
    });
  }

  [Test]
  public void Given_AttachedMembersAndTheirOwners_Then_TheyKeepTheirName() {
    const string app = """<Style TargetType="Button"><Setter Property="Grid.Row" Value="2"/><Setter Property="TextElement.FontSize" Value="8"/></Style>""";
    Assert.That((this.Value("""<Button x:Name="it"/>""", "Grid.Row", app), this.Value("""<Button x:Name="it"/>""", "FontSize", app)), Is.EqualTo((2, 8d)));
  }
}
