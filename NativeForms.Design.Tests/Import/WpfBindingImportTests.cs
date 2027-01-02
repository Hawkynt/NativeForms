using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#484: the data bindings of WPF views, imported, compiled and run.</summary>
[TestFixture]
internal sealed class WpfBindingImportTests : ImportFixture {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:local="clr-namespace:Store" xmlns:d="http://schemas.microsoft.com/expression/blend/2008" xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" mc:Ignorable="d" """;

  private const string Model = """
    using System.Collections.ObjectModel;
    using System.ComponentModel;
    using System.Runtime.CompilerServices;
    namespace Store;
    public class Notifier : INotifyPropertyChanged {
      public event PropertyChangedEventHandler PropertyChanged;
      protected void Set<T>(ref T field, T value, [CallerMemberName] string name = null) { field = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name)); }
    }
    public class Customer : Notifier {
      private string _name = "Ada"; public string Name { get => _name; set => Set(ref _name, value); }
      public int Id { get; set; }
    }
    public enum Size2 { Small, Large }
    public class MainViewModel : Notifier {
      private Customer _customer = new Customer { Id = 1 }; public Customer Customer { get => _customer; set => Set(ref _customer, value); }
      private bool _busy; public bool IsBusy { get => _busy; set => Set(ref _busy, value); }
      private int _count = 3; public int Count { get => _count; set => Set(ref _count, value); }
      private double _volume = 2.4; public double Volume { get => _volume; set => Set(ref _volume, value); }
      private decimal _price = 1234.5m; public decimal Price { get => _price; set => Set(ref _price, value); }
      public int? Age { get; set; }
      public string Nick { get; set; }
      public string Title => "Shop";
      public Size2 Size { get; set; }
      public static MainViewModel Instance { get; } = new MainViewModel();
      public ObservableCollection<Customer> Customers { get; } = new ObservableCollection<Customer> { new Customer { Id = 1 }, new Customer { Name = "Bob", Id = 2 } };
      private Customer _selected; public Customer Selected { get => _selected; set => Set(ref _selected, value); }
      public int SelectedId { get; set; } = 2;
    }
    """;

  /// <summary>An imported window that runs: its project is compiled and the window made, without a display.</summary>
  private sealed record View(string Designer, DesignDocument Document, Form Form, object? Model, MigrationItem[] Items) {
    internal string[] Attention => [.. this.Items.Where(static i => i.File.EndsWith(".xaml", StringComparison.Ordinal) && i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.Line} {i.Item}: {i.Detail}")];

    internal T Find<T>(string name) where T : Control => (T)this.Form.Controls.Find(name, true).Single();

    internal object? Value(string path) {
      var value = this.Model;
      foreach (var name in path.Split('.'))
        value = value?.GetType().GetProperty(name)!.GetValue(value);
      return value;
    }

    internal void Set(string path, object? value) {
      var dot = path.LastIndexOf('.');
      var owner = dot < 0 ? this.Model! : this.Value(path[..dot])!;
      owner.GetType().GetProperty(path[(dot + 1)..])!.SetValue(owner, value);
    }
  }

  private const string SetsModel = "public MainWindow() { InitializeComponent(); DataContext = new MainViewModel(); }";

  /// <summary>Imports a window with <paramref name="content"/>, whose first line is 2, compiles everything and makes the window.</summary>
  private async Task<View> Show(string content, string code = SetsModel, string attributes = "", string more = "", string bases = "") {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\" Width=\"400\" Height=\"300\" {attributes}>\n{content}\n</Window>");
    this.Write("MainWindow.xaml.cs", $"using System.Windows; using System.ComponentModel; namespace Store; public partial class MainWindow : Window{bases} {{ {code} }}");
    this.Write("Model.cs", Model);
    if (more.Length > 0)
      this.Write("More.cs", more);
    var result = await this.Import();
    var designer = File.ReadAllText(result.Forms.Single());
    var compiled = System.Xml.Linq.XElement.Parse(this.Read("Store.csproj")).Descendants("Compile").Select(c => this.Read(((string)c.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar))).Where(static t => !t.Contains("class NativeFormsStartup", StringComparison.Ordinal));
    using var image = new MemoryStream();
    var compilation = CSharpCompilation.Create("Store" + Guid.NewGuid().ToString("N"), compiled.Append(ViewCode.Imports).Select(static t => CSharpSyntaxTree.ParseText(t)),
      [.. WinFormsConverter.Platform.Value, MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)], new(OutputKind.DynamicallyLinkedLibrary)).Emit(image);
    Assert.That(compilation.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty, designer);
    var document = DesignDocument.Parse(designer);
    Assert.That(document.HasErrors, Is.False);
    Assert.That(DesignScene.Build(document, ToolkitCatalog.Catalog).Find("box"), designer.Contains(" box;", StringComparison.Ordinal) ? Is.Not.Null : Is.Null, "the design view opens it");
    image.Position = 0;
    var form = (Form)Activator.CreateInstance(new AssemblyLoadContext(null).LoadFromStream(image).GetType("Store.MainWindow")!)!;
    return new(designer, document, form, form.DataContext, [.. result.Report.Items]);
  }

  private static void Leave(Control control) => typeof(Control).GetMethod("PerformControlValidation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(control, null);

  [Test]
  public async Task Given_APathWithPropertyChanged_When_TheUserTypes_Then_TheModelHasEachKeyAndTheOtherWayRound() {
    var view = await this.Show("""<TextBox x:Name="box" Text="{Binding Customer.Name, UpdateSourceTrigger=PropertyChanged}"/>""");
    var box = view.Find<TextBox>("box");
    Assert.That(view.Attention, Is.Empty);
    Assert.That(box.Text, Is.EqualTo("Ada"));
    box.Text = "Adam";
    Assert.That(view.Value("Customer.Name"), Is.EqualTo("Adam"));
    view.Set("Customer.Name", "Eve");
    Assert.That(box.Text, Is.EqualTo("Eve"));
    view.Set("Customer", null);
    Assert.That(box.Text, Is.Empty);
    Assert.That(view.Items.Single(static i => i.Item == "Text").Detail, Is.EqualTo("{Binding Customer.Name, UpdateSourceTrigger=PropertyChanged} → Store.MainViewModel.Customer.Name"));
  }

  [Test]
  public async Task Given_NamedResourcesBesideBindings_Then_BothAreInTheRunningWindow() {
    var view = await this.Show("""
      <Window.Resources><SolidColorBrush x:Key="Accent" Color="#123456"/><local:Shout x:Key="shout"/></Window.Resources>
      <TextBox x:Name="box" Background="{StaticResource Accent}" Text="{Binding Customer.Name, Mode=OneWay, Converter={StaticResource shout}}"/>
      """, more: """
      using System; using System.Globalization; using System.Windows.Data;
      namespace Store;
      public class Shout : IValueConverter {
        public object Convert(object value, Type type, object parameter, CultureInfo culture) => value + "!";
        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => throw new NotSupportedException();
      }
      """);
    var box = view.Find<TextBox>("box");
    Assert.That(view.Attention, Is.Empty);
    Assert.That(view.Designer, Does.Contain("this.box.BackColor = AppResources.Accent;"));
    Assert.That((box.BackColor.ToArgb(), box.Text), Is.EqualTo((unchecked((int)0xFF123456), "Ada!")));
    Assert.That(view.Items.Count(static i => i.Item == "Resources"), Is.EqualTo(1));
  }

  [Test]
  public async Task Given_ANumberInATextBox_Then_ItIsWrittenWhenTheFocusLeavesInWpfsCulture() {
    var view = await this.Show("""<StackPanel><TextBox x:Name="box" Text="{Binding Price, StringFormat=N2}"/><TextBox x:Name="age" Text="{Binding Age, TargetNullValue=unknown}"/><TextBox x:Name="size" Text="{Binding Size}"/></StackPanel>""");
    var (box, age, size) = (view.Find<TextBox>("box"), view.Find<TextBox>("age"), view.Find<TextBox>("size"));
    Assert.That((box.Text, age.Text, size.Text), Is.EqualTo(("1,234.50", "unknown", "Small")));
    box.Text = "2.5";
    Assert.That(view.Value("Price"), Is.EqualTo(1234.5m));
    Leave(box);
    Assert.That((view.Value("Price"), box.Text), Is.EqualTo((2.5m, "2.50")));
    box.Text = "abc";
    Leave(box);
    Assert.That((view.Value("Price"), box.Text), Is.EqualTo((2.5m, "abc")));
    age.Text = "7";
    Leave(age);
    Assert.That(view.Value("Age"), Is.EqualTo(7));
    age.Text = "unknown";
    Leave(age);
    Assert.That(view.Value("Age"), Is.Null);
    size.Text = "Large";
    Leave(size);
    Assert.That(view.Value("Size")!.ToString(), Is.EqualTo("Large"));
    Assert.That(view.Attention, Is.Empty);
  }

  [Test]
  public async Task Given_AConverterOfTheProjectAndWpfsOwn_Then_TheElementCollapses() {
    var view = await this.Show("""
      <StackPanel><StackPanel.Resources><BooleanToVisibilityConverter x:Key="show"/><local:BoolToVisibilityConverter x:Key="hide" WhenTrue="Collapsed"/></StackPanel.Resources>
        <Button x:Name="a" Visibility="{Binding IsBusy, Converter={StaticResource show}}"/><Button x:Name="b" Visibility="{Binding IsBusy, Converter={StaticResource hide}}"/>
        <TextBox x:Name="box" Text="{Binding Count, Converter={StaticResource twice}, ConverterParameter=!, UpdateSourceTrigger=PropertyChanged}"/></StackPanel>
      """, attributes: "", more: """
      using System; using System.Globalization; using System.Windows; using System.Windows.Data;
      namespace Store;
      [ValueConversion(typeof(bool), typeof(Visibility))]
      public class BoolToVisibilityConverter : IValueConverter {
        public Visibility WhenTrue { get; set; }
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? WhenTrue : Visibility.Visible;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
      }
      """);
    var (a, b) = (view.Find<Button>("a"), view.Find<Button>("b"));
    Assert.That((a.Visible, b.Visible), Is.EqualTo((false, true)));
    view.Set("IsBusy", true);
    Assert.That((a.Visible, b.Visible), Is.EqualTo((true, false)));
    // A resource that is not there.
    Assert.That(view.Attention.Select(static t => t.Split(':')[0]), Is.EquivalentTo(new[] { "4 twice", "4 Text" }));
    Assert.That(this.Read("NativeFormsViews/NativeFormsBindings.cs"), Does.Contain("hide = new global::Store.BoolToVisibilityConverter { WhenTrue = global::System.Windows.Visibility.Collapsed };"));
  }

  [Test]
  public async Task Given_RadioButtonsOfAnEnumConverter_Then_OneIsCheckedAndAClickIsWritten() {
    var view = await this.Show("""
      <StackPanel><StackPanel.Resources><local:EnumConverter x:Key="is"/></StackPanel.Resources>
        <RadioButton x:Name="small" IsChecked="{Binding Size, Converter={StaticResource is}, ConverterParameter={x:Static local:Size2.Small}}"/><RadioButton x:Name="large" IsChecked="{Binding Size, Converter={StaticResource is}, ConverterParameter={x:Static local:Size2.Large}}"/></StackPanel>
      """, more: """
      using System; using System.Globalization; using System.Windows.Data;
      namespace Store;
      public class EnumConverter : IValueConverter {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Equals(value, parameter);
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? parameter : Binding.DoNothing;
      }
      """);
    Assert.That(view.Attention, Is.Empty);
    var (small, large) = (view.Find<RadioButton>("small"), view.Find<RadioButton>("large"));
    Assert.That((small.Checked, large.Checked), Is.EqualTo((true, false)));
    large.Checked = true;
    Assert.That((view.Value("Size")!.ToString(), small.Checked), Is.EqualTo(("Large", false)));
  }

  [Test]
  public async Task Given_AListWithAnItemsSource_Then_ItFollowsTheCollectionAndTheSelectionGoesBothWays() {
    var view = await this.Show("""
      <StackPanel><ListBox x:Name="list" ItemsSource="{Binding Customers}" DisplayMemberPath="Name" SelectedItem="{Binding Selected}"/>
        <ComboBox x:Name="combo" ItemsSource="{Binding Customers}" DisplayMemberPath="Name" SelectedValuePath="Id" SelectedValue="{Binding SelectedId}"/>
        <TextBox x:Name="box" Text="{Binding ElementName=list, Path=SelectedItem.Name, UpdateSourceTrigger=PropertyChanged}"/>
        <StackPanel DataContext="{Binding Selected}"><TextBlock x:Name="name" Text="{Binding Name}"/></StackPanel></StackPanel>
      """);
    Assert.That(view.Attention, Is.Empty, view.Designer);
    var (list, combo, box, name) = (view.Find<ListBox>("list"), view.Find<ComboBox>("combo"), view.Find<TextBox>("box"), view.Find<Label>("name"));
    Assert.That((list.Items.Count, list.SelectedIndex, list.DisplaySelector(list.Items[1]), combo.SelectedIndex, name.Text), Is.EqualTo((2, -1, "Bob", 1, "")));
    list.SelectedIndex = 1;
    Assert.That((view.Value("Selected.Name"), name.Text, box.Text), Is.EqualTo(("Bob", "Bob", "Bob")));
    box.Text = "Rob";
    Assert.That((view.Value("Selected.Name"), name.Text), Is.EqualTo(("Rob", "Rob")));
    combo.SelectedIndex = 0;
    Assert.That(view.Value("SelectedId"), Is.EqualTo(1));
    var customers = (System.Collections.IList)view.Value("Customers")!;
    customers.Insert(0, Activator.CreateInstance(customers[0]!.GetType()));
    Assert.That((list.Items.Count, list.SelectedIndex, view.Value("Selected.Name")), Is.EqualTo((3, 2, "Rob")));
    view.Set("Selected", customers[0]);
    Assert.That(list.SelectedIndex, Is.Zero);
  }

  [Test]
  public async Task Given_ElementsAsSources_Then_TheyFollowEachOther() {
    var view = await this.Show("""
      <StackPanel x:Name="panel"><Slider x:Name="slider" Maximum="20" Value="{Binding Volume}"/><TextBlock x:Name="text" Text="{Binding Value, ElementName=slider, StringFormat={}{0:F1} dB}"/>
        <CheckBox x:Name="check" IsChecked="True" IsEnabled="{Binding DataContext.IsBusy, RelativeSource={RelativeSource AncestorType=Window}}"/><TextBox x:Name="box" IsEnabled="{Binding IsChecked, ElementName=check}"/>
        <Button x:Name="b" Content="{Binding Title}"/></StackPanel>
      """, attributes: "Title=\"{Binding Title}\"");
    Assert.That(view.Attention, Is.Empty);
    var (slider, text, check, box) = (view.Find<TrackBar>("slider"), view.Find<Label>("text"), view.Find<CheckBox>("check"), view.Find<TextBox>("box"));
    Assert.That((slider.Value, text.Text, view.Form.Text, view.Find<Button>("b").Text), Is.EqualTo((2, "2.0 dB", "Shop", "Shop")));
    Assert.That(view.Value("Volume"), Is.EqualTo(2.4), "the rounded value is not written back");
    slider.Value = 7;
    Assert.That((view.Value("Volume"), text.Text), Is.EqualTo((7d, "7.0 dB")));
    Assert.That((check.Enabled, box.Enabled), Is.EqualTo((false, true)));
    view.Set("IsBusy", true);
    check.Checked = false;
    Assert.That((check.Enabled, box.Enabled), Is.EqualTo((true, false)));
  }

  private static readonly object[] _contexts = [
    new[] { "<Window.DataContext><local:MainViewModel Count=\"9\"/></Window.DataContext>", "", "public MainWindow() { InitializeComponent(); }", "9" },
    new[] { "", "DataContext=\"{x:Static local:MainViewModel.Instance}\"", "public MainWindow() { InitializeComponent(); }", "3" },
    new[] { "<Window.Resources><local:MainViewModel x:Key=\"vm\" Count=\"5\"/></Window.Resources>", "DataContext=\"{DynamicResource vm}\"", "public MainWindow() { InitializeComponent(); }", "5" },
    new[] { "", "d:DataContext=\"{d:DesignInstance Type=local:MainViewModel}\"", "public MainWindow() { InitializeComponent(); object o = new MainViewModel(); DataContext = o; }", "3" },
    new[] { "", "d:DataContext=\"{d:DesignInstance local:MainViewModel}\"", "public MainWindow() { InitializeComponent(); object o = new MainViewModel(); DataContext = o; }", "3" },
    new[] { "", "", "public MainWindow() { InitializeComponent(); var vm = new MainViewModel(); this.DataContext = vm; }", "3" },
    new[] { "", "", "private readonly MainViewModel _model = new MainViewModel(); public MainWindow() { InitializeComponent(); DataContext = _model; }", "3" },
  ];

  [TestCaseSource(nameof(_contexts))]
  public async Task Given_ADataContext_Then_ItsTypeIsFound(string element, string attribute, string code, string expected) {
    var view = await this.Show($"{element}<TextBlock x:Name=\"text\" Text=\"{{Binding Count}}\"/>", code, attribute);
    Assert.That(view.Attention.Where(static a => !a.Contains("Design time", StringComparison.Ordinal)), Is.Empty);
    Assert.That(view.Find<Label>("text").Text, Is.EqualTo(expected));
  }

  [Test]
  public async Task Given_AWindowThatIsItsOwnModel_Then_ItTellsItsBindings() {
    var view = await this.Show("""<TextBlock x:Name="text" Text="{Binding Status}"/>""", """
      public event PropertyChangedEventHandler PropertyChanged;
      private string _status = "idle";
      public string Status { get { return _status; } set { _status = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Status")); } }
      public MainWindow() { InitializeComponent(); }
      """, "DataContext=\"{Binding RelativeSource={RelativeSource Self}}\"", bases: ", INotifyPropertyChanged");
    Assert.That(view.Attention, Is.Empty);
    Assert.That(view.Find<Label>("text").Text, Is.EqualTo("idle"));
    view.Form.GetType().GetProperty("Status")!.SetValue(view.Form, "busy");
    Assert.That(view.Find<Label>("text").Text, Is.EqualTo("busy"));
  }

  [Test]
  public async Task Given_BindingsThatCannotBeConverted_Then_TheReportSaysWhy() {
    var view = await this.Show("""
      <StackPanel><TextBlock Text="{Binding Customer.Nmae}"/>
        <TextBlock Text="{Binding Customers[0].Name}"/>
        <Button Visibility="{Binding Count}"/>
        <TextBox Text="{Binding Name, ElementName=nobody}"/>
        <TextBox x:Name="box" Text="{Binding Nick, ValidatesOnDataErrors=True}"/>
        <TextBox Text="{Binding Title}"/>
        <TextBlock><TextBlock.Text><MultiBinding StringFormat="{}{0} {1}"><Binding Path="Title"/><Binding Path="Count"/></MultiBinding></TextBlock.Text></TextBlock></StackPanel>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Attention.First(static a => a[0] == '2'), Is.EqualTo("2 Text: Recreate the binding, resource or expression {Binding Customer.Nmae}. Store.Customer has no property Nmae, which Customer.Nmae needs."));
      Assert.That(view.Attention.Select(static a => a.Split(':')[0]), Is.EquivalentTo(new[] { "2 Text", "3 Text", "4 Visibility", "5 Text", "6 Text", "8 TextBlock.Text" }));
      Assert.That(view.Attention.Single(static a => a.StartsWith('4')), Does.Contain("MainViewModel.Count").Or.Contain("Count is int"));
      Assert.That(view.Items.Where(static i => i.Line == 7 && i.Item == "Text").Select(static i => i.Outcome), Is.EquivalentTo(new[] { MigrationOutcome.Mapped, MigrationOutcome.Adjusted }));
      Assert.That(view.Document.UnmodeledBindings, Has.Count.EqualTo(2));
    }
  }

  [Test]
  public async Task Given_NoKnownContext_Then_EachBindingIsReported() {
    var view = await this.Show("""<TextBlock Text="{Binding Name}"/>""", "public MainWindow() { InitializeComponent(); }");
    Assert.That(view.Attention, Is.EqualTo(new[] { "2 Text: Recreate the binding, resource or expression {Binding Name}. The type of its data context is not known: neither the view nor the code sets one." }));
  }

  [Test]
  public async Task Given_APopupWithBindings_Then_ItHasTheContextOfItsPlace() {
    var view = await this.Show("""<StackPanel DataContext="{Binding Customer}"><Popup x:Name="pop"><StackPanel x:Name="inside"><TextBlock x:Name="text" Text="{Binding Name}"/></StackPanel></Popup><TextBox x:Name="box"/></StackPanel>""");
    Assert.That(view.Attention, Is.Empty, view.Designer);
    var text = (Label)view.Form.GetType().GetField("text", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(view.Form)!;
    Assert.That(text.Text, Is.EqualTo("Ada"));
  }

  [Test]
  public async Task Given_AModelThatDoesNotCompileHere_Then_ItsBindingsAreReportedAndTheRestRuns() {
    var view = await this.Show("""<StackPanel><TextBlock Text="{Binding Total}"/><Slider x:Name="slider" Value="4"/><TextBlock x:Name="text" Text="{Binding Value, ElementName=slider}"/></StackPanel>""",
      "public MainWindow() { InitializeComponent(); } private void Later() { DataContext = new Orders(); }", more: "namespace Store; public class Orders { public int Total { get; set; } private Some.Package.Thing _thing; }");
    Assert.That(view.Attention, Has.Length.EqualTo(1));
    Assert.That(view.Attention[0], Does.StartWith("2 Text: Recreate the binding, resource or expression {Binding Total}. "));
    Assert.That(view.Find<Label>("text").Text, Is.EqualTo("4"));
  }

  [Test]
  public async Task Given_AProjectTypeNamedLikeAControl_Then_TheBindingsStillCompile() {
    var view = await this.Show("""<TextBox x:Name="box" Text="{Binding Nick, Mode=OneWayToSource, UpdateSourceTrigger=PropertyChanged}"/>""", more: "namespace Store; public class TextBox { } public class BindingMode { } public class DataSourceUpdateMode { }");
    Assert.That(view.Attention, Is.Empty, view.Designer);
    view.Find<TextBox>("box").Text = "x";
    Assert.That(view.Value("Nick"), Is.EqualTo("x"));
  }

  [TestCase("", true)]
  [TestCase("<ImplicitUsings>enable</ImplicitUsings>", false)]
  public async Task Given_AProjectWithOrWithoutImplicitUsings_Then_TheConvertedOneHasThoseItsCodeWasCheckedWith(string setting, bool isKept) {
    this.Write("Store.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF>{setting}</PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\"/>");
    this.Write("Clock.cs", "using System.Timers; namespace Store; public class Clock { public Timer Timer { get; } = new Timer(); }");
    await this.Import();
    var project = System.Xml.Linq.XElement.Parse(this.Read("Store.csproj"));
    Assert.That(project.Descendants("Using").Select(static u => (string?)u.Attribute("Remove")), Is.EqualTo(isKept ? new[] { "System.Net.Http", "System.Threading" } : []));
    Assert.That(project.Descendants("Compile").Any(static c => (string?)c.Attribute("Include") == "Clock.cs"), Is.EqualTo(isKept), "Timer is ambiguous with the usings of the SDK");
  }

  [Test]
  public async Task Given_APathThatReadsTheCurrentItem_Then_TheReportSaysSo() {
    var view = await this.Show("""<StackPanel DataContext="{Binding Customers}"><TextBlock Text="{Binding Name}"/></StackPanel>""");
    Assert.That(view.Attention, Has.Length.EqualTo(1));
    Assert.That(view.Attention[0], Does.EndWith("has no property Name. WPF takes that of the current item of the collection: bind to the item that is selected."));
  }

  [Test]
  public async Task Given_TextsOfSeveralParts_Then_TheirOwnBindingsWorkAndThoseOfAPartAreReported() {
    var view = await this.Show("""
      <StackPanel><TextBlock x:Name="box" IsEnabled="{Binding IsBusy}">See <Hyperlink NavigateUri="https://example.org">docs</Hyperlink></TextBlock>
        <TextBlock x:Name="note" IsEnabled="{Binding IsBusy}">One <Bold>two</Bold></TextBlock>
        <TextBlock x:Name="part">Name: <Run Text="{Binding Title}"/></TextBlock>
        <TextBlock x:Name="link"><Hyperlink NavigateUri="{Binding Title}">there</Hyperlink></TextBlock></StackPanel>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.box.BindPath<LinkLabel, ").And.Contain("this.note.BindPath<RichTextBox, "));
      Assert.That(view.Attention, Has.Length.EqualTo(2));
      Assert.That(view.Attention.Select(static a => a[..a.IndexOf(':')]), Is.EquivalentTo(new[] { "4 Text", "5 NavigateUri" }));
      Assert.That(view.Attention, Has.All.Contains("{Binding Title}"));
      Assert.That((view.Find<LinkLabel>("box").Enabled, view.Find<RichTextBox>("note").Enabled), Is.EqualTo((false, false)));
      view.Set("IsBusy", true);
      Assert.That((view.Find<LinkLabel>("box").Enabled, view.Find<RichTextBox>("note").Enabled), Is.EqualTo((true, true)));
    }
  }
}
