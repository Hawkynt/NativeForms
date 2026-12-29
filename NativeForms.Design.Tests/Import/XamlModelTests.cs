using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#479: the XAML model as <c>docs/designer.md</c> ("The XAML model") specifies it.</summary>
[TestFixture]
internal sealed class XamlModelTests {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" xmlns:d="http://schemas.microsoft.com/expression/blend/2008" mc:Ignorable="d" """;
  private const string WinUI = Wpf + """xmlns:local="using:Store" """;
  private const string Maui = """xmlns="http://schemas.microsoft.com/dotnet/2021/maui" xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml" """;

  private MigrationReport _report = null!;

  [SetUp]
  public void Start() => _report = new();

  private XamlDocument Read(string markup, XamlDialect? dialect = null) => XamlDocument.Read(new StringReader(markup), "View.xaml", _report, dialect);

  private XamlObject Root(string markup) => this.Read(markup).Root!;

  private IEnumerable<string> Reported => _report.Items.Select(i => $"{i.File}:{i.Line} {i.Item}");

  // The four acceptance cases of the issue.

  [Test]
  public void Given_AGridWithRowDefinitions_When_Read_Then_ItHasOneStarRowOfWeightTwo() {
    var document = this.Read($"""<Grid {Wpf}><Grid.RowDefinitions><RowDefinition Height="2*"/></Grid.RowDefinitions></Grid>""");

    var row = (XamlObject)document.Root!["RowDefinitions"]!.Values.Single();
    Assert.That((document.Root.Type.Name, row.Type.Name), Is.EqualTo(("Grid", "RowDefinition")));
    Assert.That(document.Value(row, "Height"), Is.EqualTo(new XamlGridLength(2, XamlGridUnit.Star)));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_AnAttributeWithABinding_When_Read_Then_TheContentIsABindingNode() {
    var binding = (XamlObject)this.Root($$"""<Button {{Wpf}} Content="{Binding Title, Mode=TwoWay}"/>""")["Content"]!.Value!;

    Assert.That((binding.Type.Name, binding.Form, binding.Text("Path"), binding.Text("Mode")), Is.EqualTo(("Binding", XamlForm.Extension, "Title", "TwoWay")));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_TextWithABoldSpan_When_Read_Then_TheContentIsARunAndTheSpan() {
    var inlines = this.Root($"<TextBlock {Wpf}>Hello <Bold>world</Bold></TextBlock>")["Inlines"]!.Values.Cast<XamlObject>().ToArray();

    Assert.That(inlines.Select(i => (i.Type.Name, i.Form)), Is.EqualTo(new[] { ("Run", XamlForm.Implicit), ("Bold", XamlForm.Element) }));
    Assert.That(inlines[0].Text("Text"), Is.EqualTo("Hello "));
    Assert.That(((XamlObject)inlines[1]["Inlines"]!.Value!).Text("Text"), Is.EqualTo("world"));
  }

  [Test]
  public void Given_AnUnknownElement_When_Read_Then_ItIsKeptAndReportedAndItsChildrenAreRead() {
    var root = this.Root($"""
      <StackPanel {Wpf}>
        <Gadget Speed="3">
          <Button Content="Go"/>
        </Gadget>
      </StackPanel>
      """);

    var gadget = (XamlObject)root["Children"]!.Values.Single();
    Assert.That((gadget.Type.Name, gadget.Position.Line, gadget.Text("Speed")), Is.EqualTo(("Gadget", 2, "3")));
    Assert.That(((XamlObject)gadget.Content!.Value!).Text("Content"), Is.EqualTo("Go"));
    Assert.That(this.Reported, Is.EqualTo(new[] { "View.xaml:2 Gadget" }));
  }

  // Input.

  [TestCase("<Grid>\n<Button></Grid>", 2, TestName = "a tag that is not closed")]
  [TestCase("", 1, TestName = "an empty file")]
  [TestCase("<Grid>\n&nope;</Grid>", 2, TestName = "an unknown entity")]
  [TestCase("<!DOCTYPE Grid [<!ENTITY a \"b\">]>\n<Grid>&a;</Grid>", 1, TestName = "a DTD")]
  [TestCase("<Grid>\n<x:Null/></Grid>", 2, TestName = "a prefix without a namespace")]
  public void Given_AFileThatCannotBeRead_When_Read_Then_TheReportHasItsLineAndNothingThrows(string markup, int line) {
    Assert.That(this.Read(markup).Root, Is.Null);
    Assert.That(_report.Items.Select(i => (i.File, i.Line, i.Outcome)), Is.EqualTo(new[] { ("View.xaml", line, MigrationOutcome.NeedsAttention) }));
  }

  [Test]
  public void Given_AnExternalEntity_When_Read_Then_TheOtherFileIsNotOpened() {
    var secret = Path.Combine(TestContext.CurrentContext.WorkDirectory, "secret.txt");
    File.WriteAllText(secret, "secret");
    var root = this.Read($"""<!DOCTYPE a [<!ENTITY s SYSTEM "{new Uri(secret)}">]><TextBlock>&s;</TextBlock>""").Root;
    Assert.That((root, _report.Items.Any(i => i.Detail.Contains("secret", StringComparison.Ordinal))), Is.EqualTo(((XamlObject?)null, false)));
  }

  [Test]
  public void Given_ElementsNestedTooDeep_When_Read_Then_TheRestIsReported() {
    var root = this.Root($"<Border {Wpf}>" + string.Concat(Enumerable.Repeat("<Border>\n", 5000)) + string.Concat(Enumerable.Repeat("</Border>", 5000)) + "</Border>");
    var depth = 0;
    for (var o = root; o is not null; o = o["Child"]?.Value as XamlObject)
      ++depth;
    Assert.That((depth, _report.Items.Count), Is.EqualTo((XamlDocument.MaxDepth, 1)));
    Assert.That(_report.Items[0].Line, Is.EqualTo(XamlDocument.MaxDepth - 1), "the last one that is read");
  }

  // Members.

  [Test]
  public void Given_MembersOfEachKind_When_Read_Then_TheyKeepOwnerKindAndPosition() {
    var button = this.Root($"<Button {Wpf}\n  x:Name=\"ok\"\n  Grid.Row=\"1\"\n  Width=\"80\"/>");

    Assert.That(button.Members.Select(m => (m.Kind, m.Owner?.Name, m.Name, m.Position.Line)), Is.EqualTo(new[] {
      (XamlMemberKind.Directive, null, "Name", 2), (XamlMemberKind.Attached, "Grid", "Row", 3), (XamlMemberKind.Own, null, "Width", 4),
    }));
    Assert.That((button.Name, button.Attached("Grid", "Row")?.Text, button.Directive("Name")?.Text), Is.EqualTo(("ok", "1", "ok")));
  }

  [TestCase("""<Button {0} Content="OK"/>""")]
  [TestCase("<Button {0}>OK</Button>")]
  [TestCase("<Button {0}><Button.Content>OK</Button.Content></Button>")]
  [TestCase("""<Button {0} ContentControl.Content="OK"/>""")]
  public void Given_TheSameMemberInAnotherForm_When_Read_Then_TheModelIsTheSame(string markup) {
    var member = this.Root(markup.Replace("{0}", Wpf)).Members.Single();
    Assert.That((member.Kind, member.Name, member.Text), Is.EqualTo((XamlMemberKind.Own, "Content", "OK")));
  }

  [Test]
  public void Given_TypesOfTheProject_When_Read_Then_TheyKeepTheirNamespaceAndAreNotUnknown() {
    var root = this.Root($"""<StackPanel {Wpf} xmlns:my="clr-namespace:Store.Controls;assembly=Store"><my:Gauge my:Gauge.Unit="bar" Level="3"/></StackPanel>""");

    var gauge = (XamlObject)root["Children"]!.Value!;
    Assert.That((gauge.Type, gauge.Text("Unit"), gauge.Text("Level")), Is.EqualTo((new XamlTypeName("clr-namespace:Store.Controls;assembly=Store", "Gauge"), "bar", "3")));
    Assert.That(gauge.Type.ClrNamespace, Is.EqualTo("Store.Controls"));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_AMemberTheTypeDoesNotHave_When_Read_Then_ItIsKeptAndReported() {
    var button = this.Root($"<Button {Wpf}\n  Colour=\"Red\" Grid.Rwo=\"1\" Click=\"Go\" Tag=\"t\"/>");
    Assert.That(button.Text("Colour"), Is.EqualTo("Red"));
    Assert.That(this.Reported, Is.EqualTo(new[] { "View.xaml:2 Button.Colour", "View.xaml:2 Grid.Rwo" }));
  }

  [Test]
  public void Given_AMemberSetTwice_When_Read_Then_BothAreKeptAndItIsReported() {
    var button = this.Root($"""<Button {Wpf} Content="a"><Button.Content>b</Button.Content></Button>""");
    Assert.That(button["Content"]!.Values.Cast<XamlText>().Select(t => t.Text), Is.EqualTo(new[] { "a", "b" }));
    Assert.That(this.Reported, Is.EqualTo(new[] { "View.xaml:1 Button.Content" }));
  }

  [Test]
  public void Given_TypeArguments_When_Read_Then_TheTypeHasThem() {
    var type = this.Root($"""<OnPlatform {Maui} xmlns:s="clr-namespace:System;assembly=mscorlib" x:TypeArguments="s:Pair(x:String, Color)"/>""").Type;
    Assert.That(type.ToString(), Is.EqualTo("OnPlatform(Pair(String, Color))"));
    Assert.That(type.Arguments.Single().Namespace, Does.StartWith("clr-namespace:System"));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_XamlLanguageElements_When_Read_Then_TheyAreObjectsAndDirectives() {
    var root = this.Root($$"""
      <ResourceDictionary {{Wpf}} xmlns:s="clr-namespace:System;assembly=mscorlib">
        <x:Array x:Key="names" Type="{x:Type s:String}"><s:String>a b</s:String><x:Null/></x:Array>
        <Style TargetType="Button"><x:Key>plain</x:Key></Style>
      </ResourceDictionary>
      """);

    var (array, style) = ((XamlObject)root.Content!.Values[0], (XamlObject)root.Content.Values[1]);
    Assert.That((array.Type.Name, array.Directive("Key")!.Text, style.Directive("Key")!.Text), Is.EqualTo(("Array", "names", "plain")));
    var type = (XamlObject)array["Type"]!.Value!;
    Assert.That(type.TypeNamed(type.Text("TypeName")!), Is.EqualTo(new XamlTypeName("clr-namespace:System;assembly=mscorlib", "String")));
    Assert.That(array["Items"]!.Values.Cast<XamlObject>().Select(o => (o.Type.Name, o.Content?.Text)), Is.EqualTo(new[] { ("String", "a b"), ("Null", (string?)null) }));
    Assert.That(_report.Items, Is.Empty);
  }

  // Extensions.

  [TestCase("{StaticResource brush}", "StaticResource", "ResourceKey", "brush")]
  [TestCase("{DynamicResource brush}", "DynamicResource", "ResourceKey", "brush")]
  [TestCase("{TemplateBinding Background}", "TemplateBinding", "Property", "Background")]
  [TestCase("{RelativeSource Self}", "RelativeSource", "Mode", "Self")]
  [TestCase("{x:Static SystemColors.WindowBrush}", "Static", "Member", "SystemColors.WindowBrush")]
  [TestCase("{x:Type Button}", "Type", "TypeName", "Button")]
  [TestCase("{x:Reference other}", "Reference", "Name", "other")]
  public void Given_AnArgumentWithoutAName_When_ReadAsWpf_Then_ItHasTheNameTheExtensionGivesIt(string value, string type, string member, string text)
    => this.Argument($"<Button {Wpf} Tag=\"{value}\"/>", type, member, text);

  [TestCase("{ThemeResource brush}", "ThemeResource", "ResourceKey", "brush")]
  [TestCase("{StaticResource brush}", "StaticResource", "ResourceKey", "brush")]
  [TestCase("{TemplateBinding Background}", "TemplateBinding", "Property", "Background")]
  [TestCase("{Binding Title}", "Binding", "Path", "Title")]
  [TestCase("{x:Bind local:Tax.Net(Price, 'a, b'), Mode=OneWay}", "Bind", "Path", "local:Tax.Net(Price, 'a, b')")]
  [TestCase("{x:Bind (local:Tax)Item, Mode=OneWay}", "Bind", "Path", "(local:Tax)Item")]
  [TestCase("{CustomResource key}", "CustomResource", "ResourceKey", "key")]
  public void Given_AnArgumentWithoutAName_When_ReadAsWinUI_Then_ItHasTheNameTheExtensionGivesIt(string value, string type, string member, string text)
    => this.Argument($"<Button {WinUI} Tag=\"{value}\"/>", type, member, text);

  [TestCase("{StaticResource brush}", "StaticResource", "Key", "brush")]
  [TestCase("{Binding Title}", "Binding", "Path", "Title")]
  [TestCase("{OnPlatform 10, iOS=20}", "OnPlatform", "Default", "10")]
  [TestCase("{OnIdiom 10, Phone=20}", "OnIdiom", "Default", "10")]
  [TestCase("{AppThemeBinding Light=Red, Dark=Blue}", "AppThemeBinding", "Dark", "Blue")]
  [TestCase("{Binding Price, StringFormat='{0:C}, net'}", "Binding", "StringFormat", "{0:C}, net")]
  public void Given_AnArgumentWithoutAName_When_ReadAsMaui_Then_ItHasTheNameTheExtensionGivesIt(string value, string type, string member, string text)
    => this.Argument($"<Button {Maui} Text=\"{value}\"/>", type, member, text);

  private void Argument(string markup, string type, string member, string text) {
    var extension = (XamlObject)this.Root(markup).Members.Single().Value!;
    Assert.That((extension.Type.Name, extension.Text(member)), Is.EqualTo((type, text)));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_AMalformedExtension_When_Read_Then_ItStaysTextAndIsReported() {
    var button = this.Root($$"""
      <Button {{Wpf}}
        Content="{Binding Title"/>
      """);
    Assert.That(button.Text("Content"), Is.EqualTo("{Binding Title"));
    Assert.That(this.Reported, Is.EqualTo(new[] { "View.xaml:2 Button.Content" }));
  }

  [Test]
  public void Given_AnExtensionOfTheProject_When_Read_Then_ItKeepsItsNamespaceAndArguments() {
    var extension = (XamlObject)this.Root($$"""<Button {{Wpf}} xmlns:my="clr-namespace:Store" Content="{my:Loc Title, Upper=True}"/>""")["Content"]!.Value!;
    Assert.That((extension.Type.ClrNamespace, extension.Type.Name, extension.Text("Upper")), Is.EqualTo(("Store", "Loc", "True")));
    Assert.That(extension.Arguments.Select(a => ((XamlText)a.Value!).Text), Is.EqualTo(new[] { "Title" }));
    Assert.That(_report.Items, Is.Empty);
  }

  // Markup compatibility.

  [Test]
  public void Given_DesignTimeMembers_When_Read_Then_TheyAreKeptApart() {
    var root = this.Root($$"""<Grid {{Wpf}} d:DesignWidth="300" d:DataContext="{d:DesignInstance Shop}" Width="1"><d:Thing/><Button d:Content="Demo"/></Grid>""");

    Assert.That(root.Members.Select(m => m.Name), Is.EqualTo(new[] { "Width", "Children" }));
    Assert.That(root.Apart.Members.Select(m => m.Name), Is.EqualTo(new[] { "DesignWidth", "DataContext" }));
    Assert.That(root.Apart.Members[1].Value, Is.InstanceOf<XamlObject>());
    Assert.That(root.Apart.Objects.Single().Type.Name, Is.EqualTo("Thing"));
    Assert.That(((XamlObject)root["Children"]!.Value!).Apart.Members.Single().Text, Is.EqualTo("Demo"));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_ADesignTimeElementInAPropertyElement_When_Read_Then_ItIsKeptApartToo() {
    var root = this.Root($"<Grid {Wpf}><Grid.RowDefinitions><d:Thing/><RowDefinition/></Grid.RowDefinitions></Grid>");
    Assert.That((root.Apart.Objects.Single().Type.Name, root["RowDefinitions"]!.Values.Count), Is.EqualTo(("Thing", 1)));
  }

  [Test]
  public void Given_AnotherIgnorableNamespace_When_Read_Then_ItIsKeptApartToo() {
    var root = this.Root("""<Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" xmlns:v="urn:vendor" mc:Ignorable="v" v:Note="n"><v:Thing/><Button/></Grid>""");
    Assert.That((root.Apart.Members.Single().Text, root.Apart.Objects.Single().Type.Name, root["Children"]!.Values.Count), Is.EqualTo(("n", "Thing", 1)));
  }

  [Test]
  public void Given_ANamespaceThatMustBeUnderstood_When_ItIsNotKnown_Then_ItIsReported() {
    this.Root("""<Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" xmlns:v="urn:vendor" mc:MustUnderstand="v"/>""");
    Assert.That(this.Reported, Is.EqualTo(new[] { "View.xaml:1 mc:MustUnderstand" }));
  }

  [Test]
  public void Given_AnAlternateContent_When_Read_Then_TheFirstChoiceThatIsUnderstoodCounts() {
    var root = this.Root($"""
      <StackPanel {Wpf} xmlns:v="urn:vendor">
        <mc:AlternateContent><mc:Choice Requires="v"><v:Fast/></mc:Choice><mc:Choice Requires="x"><Button/></mc:Choice><mc:Fallback><Label/></mc:Fallback></mc:AlternateContent>
      </StackPanel>
      """);
    Assert.That(root["Children"]!.Values.Cast<XamlObject>().Select(o => o.Type.Name), Is.EqualTo(new[] { "Button" }));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_WinUIConditions_When_Read_Then_TheNewestSystemCounts() {
    const string space = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    var root = this.Root($"""
      <Grid {WinUI} xmlns:new="{space}?IsApiContractPresent(Windows.Foundation.UniversalApiContract,8)" xmlns:old="{space}?IsApiContractNotPresent(Windows.Foundation.UniversalApiContract,8)"
        new:Width="2" old:Width="1"><old:TextBox/><new:Button/></Grid>
      """);
    Assert.That((root.Text("Width"), ((XamlObject)root["Children"]!.Values.Single()).Type.Name), Is.EqualTo(("2", "Button")));
    Assert.That((root.Apart.Members.Single().Text, root.Apart.Objects.Single().Type.Name), Is.EqualTo(("1", "TextBox")));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_AnXmlDataIsland_When_Read_Then_ItsNamesAreNotTheFrameworks() {
    var root = this.Root($"""<XmlDataProvider {Wpf} XPath="Inventory"><x:XData><Inventory xmlns=""><Book ISBN="1"><Title>A</Title></Book></Inventory></x:XData></XmlDataProvider>""");
    Assert.That(((XamlObject)root.Content!.Value!).Type.Name, Is.EqualTo("XData"));
    Assert.That(_report.Items, Is.Empty);
  }

  // Values.

  [TestCase("WinUI", "500px", 500.0)]
  [TestCase("WinUI", "Auto", double.NaN)]
  [TestCase("WinUI", "1in", null)]
  [TestCase("WPF", "1in", 96.0)]
  public void Given_ALengthWithAUnit_When_Converted_Then_TheDialectDecides(string dialect, string text, double? expected) {
    var document = this.Read($"""<Button {(dialect == "WPF" ? Wpf : WinUI)} Width="{text}"/>""");
    Assert.That(document.Value(document.Root!, "Width"), Is.EqualTo(expected));
    Assert.That(_report.Items, Has.Count.EqualTo(expected is null ? 1 : 0));
  }

  [Test]
  public void Given_MauisOwnMemberConverters_When_Converted_Then_TheirNamesCount() {
    var document = this.Read($"""<Label {Maui} FontSize="Large" AbsoluteLayout.LayoutBounds="0.5, 1, AutoSize, 30"/>""");
    Assert.That(document.Value(document.Root!, "FontSize"), Is.EqualTo(new XamlEnum("NamedSize", ["Large"])));
    Assert.That(document.Value(document.Root!, "LayoutBounds", "AbsoluteLayout"), Is.EqualTo(new XamlRect(0.5, 1, double.NaN, 30)));
    Assert.That(_report.Items, Is.Empty);
  }

  [Test]
  public void Given_AnArgumentWithoutANameAfterANamedOne_When_Read_Then_OnlyMauiTakesIt() {
    this.Argument($$"""<Button {{Maui}} Text="{OnPlatform iOS=12, 7}"/>""", "OnPlatform", "Default", "7");
    Assert.That(this.Root($$"""<Button {{Wpf}} Tag="{Binding Mode=OneWay, Title}"/>""")["Tag"]!.Value, Is.InstanceOf<XamlText>());
    Assert.That(this.Reported, Is.EqualTo(new[] { "View.xaml:1 Button.Tag" }));
  }

  [Test]
  public void Given_ATriggerInMaui_When_Read_Then_TheTypeOfItsConstructorIsAMember() {
    this.Root($"""<Trigger {Maui} TargetType="Entry" Property="IsFocused" Value="True"/>""");
    Assert.That(_report.Items, Is.Empty);
  }

  [TestCase("Margin", "1 2", "2 1 2 1")]
  [TestCase("Margin", "1,2", "1 2 1 2")]
  [TestCase("Margin", "1 2 3", "2 1 2 3")]
  [TestCase("Margin", "1 2 3 4", "4 1 2 3")]
  [TestCase("Margin", "1,2,3,4", "1 2 3 4")]
  [TestCase("Margin", "1px", null)]
  public void Given_AMauiThickness_When_Converted_Then_SpacesMeanTheOrderOfCss(string member, string text, string? expected) {
    var document = this.Read($"""<Button {Maui} {member}="{text}"/>""");
    Assert.That(document.Value(document.Root!, member) is XamlThickness t ? $"{t.Left} {t.Top} {t.Right} {t.Bottom}" : null, Is.EqualTo(expected));
    Assert.That(_report.Items, Has.Count.EqualTo(expected is null ? 1 : 0));
  }

  [TestCase("1,2,3,4", 1, 2, 4, 3)]
  [TestCase("1 2", 1, 2, 1, 2)]
  [TestCase("7", 7, 7, 7, 7)]
  public void Given_AMauiCornerRadius_When_Converted_Then_TheBottomLeftComesThird(string text, double topLeft, double topRight, double bottomRight, double bottomLeft) {
    var document = this.Read($"""<BoxView {Maui} CornerRadius="{text}"/>""");
    Assert.That(document.Value(document.Root!, "CornerRadius"), Is.EqualTo(new XamlCornerRadius(topLeft, topRight, bottomRight, bottomLeft)));
  }

  [TestCase("rgb(255, 0, 128)", 255, 255, 0, 128)]
  [TestCase("rgba(100%, 0, 0, 0.5)", 128, 255, 0, 0)]
  [TestCase("hsl(120, 100%, 50%)", 255, 0, 255, 0)]
  [TestCase("hsv(240, 100%, 100%)", 255, 0, 0, 255)]
  [TestCase("darkgrey", 255, 169, 169, 169)]
  [TestCase("#8F00", 136, 255, 0, 0)]
  public void Given_AMauiColor_When_Converted_Then_FunctionsCount(string text, int alpha, int red, int green, int blue) {
    var document = this.Read($"""<Label {Maui} TextColor="{text}"/>""");
    Assert.That(((Color)document.Value(document.Root!, "TextColor")!).ToArgb(), Is.EqualTo(Color.FromArgb(alpha, red, green, blue).ToArgb()));
  }

  [Test]
  public void Given_AValueTheTypeDoesNotTake_When_Converted_Then_ItIsReportedAndNoDefault() {
    var document = this.Read($"<Button {Wpf}\n  Margin=\"wide\" HorizontalAlignment=\"Middle\" Width=\"80\" Content=\"wide\"/>");
    var button = document.Root!;
    Assert.That(new[] { "Margin", "HorizontalAlignment", "Width", "Content" }.Select(m => document.Value(button, m)), Is.EqualTo(new object?[] { null, null, 80.0, "wide" }));
    Assert.That(this.Reported, Is.EqualTo(new[] { "View.xaml:2 Button.Margin", "View.xaml:2 Button.HorizontalAlignment" }));
  }

  [Test]
  public void Given_AttachedAndObjectValues_When_Converted_Then_TheTypeComesFromTheOwner() {
    var document = this.Read($$"""<Button {{Wpf}} Grid.Row="2" DockPanel.Dock="Left" Background="{StaticResource b}" Foreground="Red" Focusable="false"/>""");
    var button = document.Root!;
    Assert.That((document.Value(button, "Row", "Grid"), document.Value(button, "Dock", "DockPanel"), document.Value(button, "Focusable")), Is.EqualTo((2, new XamlEnum("Dock", ["Left"]), false)));
    Assert.That((document.Value(button, "Background") as XamlObject)?.Type.Name, Is.EqualTo("StaticResource"));
    Assert.That(((Color)document.Value(button, "Foreground")!).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
    Assert.That(document.Value(button, "Height"), Is.Null);
    Assert.That(_report.Items, Is.Empty);
  }

  // Dialects.

  [TestCase("<Window " + Wpf + "/>", "WPF")]
  [TestCase("<Page " + WinUI + "/>", "WinUI")]
  [TestCase("<ContentPage " + Maui + "/>", "MAUI")]
  [TestCase("""<ContentPage xmlns="http://xamarin.com/schemas/2014/forms"/>""", "MAUI")]
  [TestCase("<ContentPage/>", "MAUI")]
  [TestCase("<Window/>", "WPF")]
  public void Given_ARoot_When_Read_Then_ItsNamespaceGivesTheDialect(string markup, string dialect)
    => Assert.That(this.Read(markup).Dialect.Name, Is.EqualTo(dialect));

  [Test]
  public void Given_AProjectOfAnotherDialect_When_ReadWithIt_Then_ItCounts() {
    Assert.That(this.Read($"<Window {Wpf}/>", XamlDialect.WinUI).Dialect, Is.SameAs(XamlDialect.WinUI));
    Assert.That(this.Read($"<Application {WinUI}/>", XamlDialect.Maui).Dialect, Is.SameAs(XamlDialect.WinUI), "a MAUI project's Windows head");
    Assert.That(XamlDialect.WinUI.Find("Button")!.Bases.Select(t => t.Name), Does.Contain("Control").And.Contain("UIElement"));
  }

  [TestCase("WPF", "Button", "Content")]
  [TestCase("WPF", "TextBlock", "Inlines")]
  [TestCase("WPF", "Window", "Content")]
  [TestCase("WinUI", "Button", "Content")]
  [TestCase("WinUI", "NavigationView", "Content")]
  [TestCase("WinUI", "Pivot", "Items")]
  [TestCase("MAUI", "Label", "Text")]
  [TestCase("MAUI", "ContentPage", "Content")]
  [TestCase("MAUI", "Grid", "Children")]
  [TestCase("MAUI", "RelativeLayout", "Children")]
  public void Given_AType_When_LookedUp_Then_ItsContentPropertyIsTheFrameworksOwn(string dialect, string type, string content)
    => Assert.That(new[] { XamlDialect.Wpf, XamlDialect.WinUI, XamlDialect.Maui }.Single(d => d.Name == dialect).Find(type)!.Content, Is.EqualTo(content));

  [Test]
  public void Given_AFormattedMauiLabel_When_Read_Then_SpansKeepTheirText() {
    var root = this.Root($"""<Label {Maui}><Label.FormattedText><FormattedString><Span Text="a "/><Span> b </Span></FormattedString></Label.FormattedText></Label>""");
    var spans = ((XamlObject)root["FormattedText"]!.Value!).Content!.Values.Cast<XamlObject>();
    Assert.That(spans.Select(s => s.Text("Text")), Is.EqualTo(new[] { "a ", "b" }));
    Assert.That(_report.Items, Is.Empty);
  }
}
