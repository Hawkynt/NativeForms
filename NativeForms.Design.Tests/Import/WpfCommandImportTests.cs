using System.Runtime.Loader;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#485: the commands of WPF views and the keys and clicks that start them, imported, compiled and run.</summary>
[TestFixture]
internal sealed class WpfCommandImportTests : ImportFixture {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:local="clr-namespace:Store" """;

  /// <summary>A view model with the command class most WPF projects have.</summary>
  private const string Model = """
    using System;
    using System.Collections.Generic;
    using System.Windows.Input;
    namespace Store;
    public class RelayCommand : ICommand {
      private readonly Action<object> _run; private readonly Predicate<object> _can;
      public RelayCommand(Action<object> run, Predicate<object> can = null) { _run = run; _can = can; }
      public event EventHandler CanExecuteChanged { add { CommandManager.RequerySuggested += value; } remove { CommandManager.RequerySuggested -= value; } }
      public bool CanExecute(object parameter) => _can == null || _can(parameter);
      public void Execute(object parameter) => _run(parameter);
    }
    public class MainViewModel {
      public static List<string> Log { get; } = new List<string>();
      public static MainViewModel Instance { get; } = new MainViewModel();
      public static ICommand Quit { get; } = new RelayCommand(_ => Log.Add("quit"));
      public bool CanSave { get; set; } = true;
      public ICommand SaveCommand { get; }
      public RelayCommand OpenCommand { get; } = new RelayCommand(p => Log.Add("open " + p));
      public string File => "a.txt";
      public MainViewModel() { Log.Clear(); SaveCommand = new RelayCommand(_ => Log.Add("save"), _ => CanSave); }
    }
    public static class Commands {
      public static readonly RoutedUICommand Exit = new RoutedUICommand("E_xit", "Exit", typeof(Commands), new InputGestureCollection { new KeyGesture(Key.F4, ModifierKeys.Alt | ModifierKeys.Shift) });
      public static RoutedCommand Mark { get; } = new RoutedCommand("Mark", typeof(Commands));
      public static string Name => "no command";
    }
    """;

  private sealed record View(string Designer, Form Form, object? Model, List<string> Log, MigrationItem[] Items, HeadlessBackend Backend) {
    internal string[] Attention => [.. this.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback && i.File.Contains(".xaml", StringComparison.Ordinal)).Select(static i => $"{i.Line} {i.Item}: {i.Detail}")];

    internal T Find<T>(string name) where T : Control => (T)this.Form.Controls.Find(name, true).Single();

    internal ToolStripMenuItem Item(params string[] path) => path.Skip(1).Aggregate((ToolStripMenuItem)this.Form.MainMenuStrip!.Items.Cast<ToolStripItem>().Single(i => i.Text == path[0]), static (at, name) => (ToolStripMenuItem)at.DropDownItems.Cast<ToolStripItem>().Single(i => i.Text == name));

    internal bool Press(Keys keys, string? from = null) => this.Form.ProcessDialogKey(from is null ? this.Form : this.Find<Control>(from), new KeyEventArgs(keys));

    internal void Set(string name, object? value) => this.Model!.GetType().GetProperty(name)!.SetValue(this.Model, value);
  }

  private const string SetsModel = "public MainWindow() { InitializeComponent(); DataContext = new MainViewModel(); } ";

  /// <summary>Imports a window with <paramref name="content"/>, whose first line is 2, compiles everything and shows the window on a screen nobody sees.</summary>
  private async Task<View> Show(string content, string code = SetsModel, string more = "") {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\" x:Name=\"window\" Width=\"400\" Height=\"300\">\n{content}\n</Window>");
    this.Write("MainWindow.xaml.cs", $"using System.Windows; using System.Windows.Input; namespace Store; public partial class MainWindow : Window {{ {code} }}");
    this.Write("Model.cs", Model);
    if (more.Length > 0)
      this.Write("More.cs", more);
    var result = await this.Import();
    Assert.That(result.Forms, Has.Count.EqualTo(1), string.Join("\n", result.Report.Items.Select(static i => $"{i.File}({i.Line}) {i.Item}: {i.Detail}")));
    var designer = File.ReadAllText(result.Forms.Single());
    var compiled = System.Xml.Linq.XElement.Parse(this.Read("Store.csproj")).Descendants("Compile").Select(c => this.Read(((string)c.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar))).Where(static t => !t.Contains("BackendRegistry", StringComparison.Ordinal));
    using var image = new MemoryStream();
    var compilation = CSharpCompilation.Create("Store" + Guid.NewGuid().ToString("N"), compiled.Append(ViewCode.Imports).Select(static t => CSharpSyntaxTree.ParseText(t)),
      [.. WinFormsConverter.Platform.Value, MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)], new(OutputKind.DynamicallyLinkedLibrary)).Emit(image);
    Assert.That(compilation.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty, designer);
    var document = DesignDocument.Parse(designer);
    Assert.That(document.HasErrors, Is.False);
    DesignScene.Build(document, ToolkitCatalog.Catalog);
    image.Position = 0;
    var assembly = new AssemblyLoadContext(null).LoadFromStream(image);
    var form = (Form)Activator.CreateInstance(assembly.GetType("Store.MainWindow")!)!;
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return new(designer, form, form.DataContext, (List<string>)assembly.GetType("Store.MainViewModel")!.GetProperty("Log")!.GetValue(null)!, [.. result.Report.Items], backend);
  }

  [Test]
  public async Task Given_AKeyBindingWithABoundCommand_When_TheKeysArePressed_Then_ItRunsAndTheButtonFollowsIt() {
    var view = await this.Show("""
      <Window.InputBindings><KeyBinding Key="S" Modifiers="Control" Command="{Binding SaveCommand}"/><KeyBinding Gesture="Ctrl+O" Command="{Binding OpenCommand}" CommandParameter="{Binding File}"/></Window.InputBindings>
      <StackPanel><TextBox x:Name="box"/><Button x:Name="save" Content="Save" Command="{Binding SaveCommand}"/><Button x:Name="open" Content="Open" Command="{Binding OpenCommand}" CommandParameter="b.txt"/></StackPanel>
      """);
    Assert.That(view.Attention, Is.Empty);
    Assert.That((view.Press(Keys.Control | Keys.S, "box"), view.Press(Keys.Control | Keys.O, "box"), view.Press(Keys.Control | Keys.K, "box")), Is.EqualTo((true, true, false)));
    view.Find<Button>("open").PerformClick();
    Assert.That(view.Log, Is.EqualTo(new[] { "save", "open a.txt", "open b.txt" }));
    Assert.That(view.Find<Button>("save").Enabled, Is.True);
    view.Set("CanSave", false);
    CommandRequery.Suggest();
    Assert.That(view.Find<Button>("save").Enabled, Is.False);
    view.Press(Keys.Control | Keys.S, "box");
    Assert.That(view.Log, Has.Count.EqualTo(3));
    Assert.That(view.Items.Where(static i => i.Item == "Command").Select(static i => i.Detail), Does.Contain("{Binding SaveCommand} → Store.MainViewModel.SaveCommand"));
  }

  [Test]
  public async Task Given_ALinkAndAButtonWithAnAccessKey_When_TheyHaveCommandsAndHandlers_Then_TheHandlerReadsTheKeysAndTheLinksCommandIsReported() {
    var view = await this.Show("""
      <StackPanel><TextBlock x:Name="site">Our <Hyperlink NavigateUri="https://example.com/a" RequestNavigate="OnNavigate">site</Hyperlink></TextBlock>
      <TextBlock x:Name="more"><Hyperlink Command="{Binding SaveCommand}">Save it</Hyperlink></TextBlock>
      <Button x:Name="save" Content="_Save" Command="{Binding SaveCommand}"/></StackPanel>
      """, SetsModel + """
      private void OnNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e) { MainViewModel.Log.Add(e.Uri.AbsoluteUri + " " + (ModifierKeys.Control | ModifierKeys.Shift)); e.Handled = true; }
      """);
    var site = view.Find<LinkLabel>("site");
    ((HeadlessCanvasPeer)site.Peer!).RaiseKeyDown(Keys.Enter);
    Assert.That(view.Find<Button>("save").Text, Is.EqualTo("&Save"));
    view.Find<Button>("save").PerformClick();
    Assert.That(view.Log, Is.EqualTo(new[] { "https://example.com/a Control, Shift", "save" }));
    Assert.That(view.Attention, Has.Exactly(1).Matches<string>(static a => a.StartsWith("3 ", StringComparison.Ordinal) && a.Contains("Command")));
  }

  [Test]
  public async Task Given_AMenuWithTheEditingCommands_When_ATextBoxHasTheFocus_Then_CopyCopiesItsSelection() {
    var view = await this.Show("""
      <DockPanel><Menu DockPanel.Dock="Top"><MenuItem Header="_Edit"><MenuItem Command="ApplicationCommands.Copy"/><MenuItem Command="Paste" Header="In_sert"/><MenuItem Command="{x:Static ApplicationCommands.SelectAll}"/></MenuItem></Menu>
      <TextBox x:Name="box" Text="one two"/></DockPanel>
      """);
    Assert.That(view.Attention, Is.Empty);
    var box = view.Find<TextBox>("box");
    view.Form.ActiveControl = box;
    var copy = view.Item("&Edit", "Copy");
    Assert.That((copy.Enabled, copy.ShortcutText), Is.EqualTo((false, "Ctrl+C")));
    box.Select(4, 3);
    copy.PerformClick();
    Assert.That(view.Backend.ClipboardTexts.LastOrDefault(), Is.EqualTo("two"));
    view.Item("&Edit", "Select All").PerformClick();
    Assert.That(box.SelectedText, Is.EqualTo("one two"));
    Assert.That(view.Item("&Edit", "In&sert").Command, Is.SameAs(ApplicationCommands.Paste));
  }

  [Test]
  public async Task Given_CommandBindings_When_AMenuAButtonOrAKeyStartsTheCommand_Then_TheMethodsOfTheViewAnswer() {
    var view = await this.Show("""
      <Window.Resources><RoutedUICommand x:Key="Print" Text="Print it"/></Window.Resources>
      <Window.CommandBindings>
        <CommandBinding Command="local:Commands.Exit" Executed="OnExit" CanExecute="CanExit"/>
        <CommandBinding Command="ApplicationCommands.Save" Executed="OnSave"/>
        <CommandBinding Command="{StaticResource Print}" Executed="OnSave"/>
        <CommandBinding Command="NavigationCommands.Refresh" Executed="OnSave"/>
      </Window.CommandBindings>
      <DockPanel><Menu DockPanel.Dock="Top"><MenuItem Header="File"><MenuItem x:Name="exit" Command="{x:Static local:Commands.Exit}"/><MenuItem x:Name="print" Command="{StaticResource Print}" CommandParameter="draft"/></MenuItem></Menu>
      <StackPanel><Button x:Name="save" Content="Save" Command="Save" CommandParameter="{x:Null}"/><Button x:Name="mark" Content="Mark" Command="local:Commands.Mark"/></StackPanel></DockPanel>
      """, SetsModel + """
      public bool MayExit = true;
      private void OnExit(object sender, ExecutedRoutedEventArgs e) { MainViewModel.Log.Add("exit " + (sender == this)); e.Handled = true; }
      private void CanExit(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = MayExit;
      private void OnSave(object sender, ExecutedRoutedEventArgs e) => MainViewModel.Log.Add(((RoutedCommand)e.Command).Name + " " + e.Parameter);
      """);
    Assert.That(view.Attention, Is.Empty);
    // As soon as the application is idle.
    CommandRequery.Suggest();
    var exit = view.Item("File", "E_xit");
    Assert.That((exit.Enabled, exit.ShortcutText), Is.EqualTo((true, "Shift+Alt+F4")));
    exit.PerformClick();
    view.Press(Keys.Alt | Keys.Shift | Keys.F4);
    view.Find<Button>("save").PerformClick();
    view.Press(Keys.Control | Keys.S);
    view.Item("File", "Print it").PerformClick();
    view.Press(Keys.F5);
    Assert.That(view.Log, Is.EqualTo(new[] { "exit True", "exit True", "Save ", "Save ", " draft", "Refresh " }));
    Assert.That(view.Find<Button>("mark").Enabled, Is.False, "nobody answers it");
    view.Form.GetType().GetField("MayExit")!.SetValue(view.Form, false);
    Assert.That(exit.Enabled, Is.False);
  }

  [Test]
  public async Task Given_ItemsWithCommands_Then_TheyHaveTheContextParametersAndTargetsOfTheirMenu() {
    var view = await this.Show("""
      <StackPanel><TextBox x:Name="box" Text="abc"/><TextBox x:Name="other" Text="xyz"/>
      <ToolBar><Button Content="All" Command="SelectAll" CommandTarget="{Binding ElementName=other}"/><Button Content="Open" Command="{Binding OpenCommand}" CommandParameter="{Binding Text, ElementName=box}"/></ToolBar>
      <Label x:Name="label" Content="x"><Label.ContextMenu><ContextMenu><MenuItem Header="Open" InputGestureText="Ctrl+O" Command="{Binding DataContext.OpenCommand, RelativeSource={RelativeSource AncestorType=Window}}" CommandParameter="{Binding File}"/>
      <MenuItem Header="Mark" Command="local:Commands.Mark" CommandTarget="{Binding PlacementTarget, RelativeSource={RelativeSource AncestorType=ContextMenu}}"/></ContextMenu></Label.ContextMenu></Label></StackPanel>
      """);
    Assert.That(view.Attention, Is.Empty);
    var bar = view.Form.Controls.Find("toolStrip1", true).OfType<ToolStrip>().Single();
    ((ToolStripButton)bar.Items[0]).PerformClick();
    Assert.That((view.Find<TextBox>("other").SelectedText, view.Find<TextBox>("box").SelectedText), Is.EqualTo(("xyz", "")));
    ((ToolStripButton)bar.Items[1]).PerformClick();
    view.Find<TextBox>("box").Text = "def";
    ((ToolStripButton)bar.Items[1]).PerformClick();
    var menu = view.Find<Control>("label").ContextMenuStrip!;
    var open = (ToolStripMenuItem)menu.Items[0];
    Assert.That((open.ShortcutKeys, open.ShortcutText), Is.EqualTo((Keys.None, "Ctrl+O")), "WPF only shows it");
    open.PerformClick();
    Assert.That(view.Log, Is.EqualTo(new[] { "open abc", "open def", "open a.txt" }));
    Assert.That(((ToolStripMenuItem)menu.Items[1]).CommandTarget, Is.SameAs(view.Find<Control>("label")));
  }

  [Test]
  public async Task Given_TheCodeBehindBindsCommands_Then_ItsCodeIsKept() {
    var view = await this.Show("""<TextBox x:Name="box"/>""", """
      public static readonly RoutedCommand Own = new RoutedCommand();
      public MainWindow() {
        InitializeComponent();
        CommandBindings.Add(new CommandBinding(Own, (s, e) => MainViewModel.Log.Add("own"), (s, e) => e.CanExecute = true));
        this.InputBindings.Add(new KeyBinding(Own, new KeyGesture(Key.Next, ModifierKeys.Control)));
        Tag = (Keyed(ModifierKeys.Alt), 1);
        InputBindings.Add(new KeyBinding(Own, Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift));
        InputBindings.Add(new KeyBinding { Command = MainViewModel.Quit, Key = Key.Q, Modifiers = ModifierKeys.Control });
      }
      private static bool Keyed(ModifierKeys keys) => keys == System.Windows.Input.ModifierKeys.Alt;
      """);
    Assert.That(view.Attention, Is.Empty);
    foreach (var keys in (Keys[])[Keys.Control | Keys.PageDown, Keys.Control | Keys.Shift | Keys.Oemplus, Keys.Control | Keys.Q])
      Assert.That(view.Press(keys, "box"), Is.True, keys.ToString());
    Assert.That(view.Log, Is.EqualTo(new[] { "own", "own", "quit" }));
  }

  [Test]
  public async Task Given_AMouseBinding_When_TheControlIsClickedTwice_Then_TheCommandRuns() {
    var view = await this.Show("""
      <Canvas x:Name="canvas" Width="100" Height="100"><Canvas.InputBindings><MouseBinding Gesture="LeftDoubleClick" Command="{Binding OpenCommand}" CommandParameter="two"/><MouseBinding MouseAction="RightClick" Command="local:MainViewModel.Quit"/></Canvas.InputBindings></Canvas>
      """);
    Assert.That(view.Attention, Is.Empty);
    var bindings = view.Find<Control>("canvas").GetInputBindings();
    Assert.That(bindings.Select(static b => (b.Button, b.Clicks, b.Command is not null, b.CommandParameter)), Is.EqualTo(new (MouseButtons, int, bool, object?)[] { (MouseButtons.Right, 1, true, null), (MouseButtons.Left, 2, true, "two") }).AsCollection
      .Or.EqualTo(new (MouseButtons, int, bool, object?)[] { (MouseButtons.Left, 2, true, "two"), (MouseButtons.Right, 1, true, null) }).AsCollection);
  }

  [Test]
  public async Task Given_ASampleWhoseWindowHasItsOwnCommand_When_ConvertedAndOpened_Then_TheCommandStartsAtItsTarget() {
    // Built like CustomRoutedCommand of the WPF samples.
    var view = await this.Show("""
      <Window.CommandBindings><CommandBinding Command="{x:Static local:MainWindow.Colour}" Executed="Run" CanExecute="Can"/></Window.CommandBindings>
      <DockPanel>
        <Menu DockPanel.Dock="Top"><MenuItem Header="Commands"><MenuItem x:Name="item" Header="Colour" Command="{x:Static local:MainWindow.Colour}"/></MenuItem></Menu>
        <StackPanel x:Name="first">
          <StackPanel.CommandBindings><CommandBinding Command="{x:Static local:MainWindow.Colour}" Executed="Run" CanExecute="Can"/></StackPanel.CommandBindings>
          <Button x:Name="one" Command="{x:Static local:MainWindow.Colour}" CommandParameter="ButtonOne" CommandTarget="{Binding ElementName=first}" Content="First"/>
          <Button x:Name="two" Command="{x:Static local:MainWindow.Colour}" Content="Second"/>
        </StackPanel>
      </DockPanel>
      """, """
      public static RoutedCommand Colour = new RoutedCommand();
      public MainWindow() { InitializeComponent(); }
      private void Run(object sender, ExecutedRoutedEventArgs e) => MainViewModel.Log.Add(((Hawkynt.NativeForms.Control)sender).Name + " " + e.Parameter);
      private void Can(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = e.Source is Hawkynt.NativeForms.Panel or Hawkynt.NativeForms.TableLayoutPanel;
      """);
    Assert.That(view.Attention, Is.Empty);
    CommandRequery.Suggest();
    Assert.That((view.Find<Button>("one").Enabled, view.Find<Button>("two").Enabled, view.Item("Commands", "Colour").Enabled), Is.EqualTo((true, false, false)));
    view.Find<Button>("one").PerformClick();
    Assert.That(view.Log, Is.EqualTo(new[] { "first ButtonOne" }));
  }

  [TestCase("""<Button Content="x" Command="{Binding Missing}"/>""", "2 Command: Recreate the binding, resource or expression {Binding Missing}. Store.MainViewModel has no property Missing.")]
  [TestCase("""<Button Content="x" Command="{Binding File}"/>""", "2 Command: Recreate the binding, resource or expression {Binding File}. File is string, which Command does not take.")]
  [TestCase("""<Button Content="x" Command="EditingCommands.ToggleBold"/>""", "2 Command: Recreate the binding, resource or expression EditingCommands.ToggleBold. The toolkit has no command EditingCommands.ToggleBold.")]
  [TestCase("""<Button Content="x" Command="local:Commands.Name"/>""", "2 Command: Recreate the binding, resource or expression local:Commands.Name. local:Commands.Name is string, no command.")]
  [TestCase("""<Button Content="x" Command="local:Commands.Lost"/>""", "2 Command: Recreate the binding, resource or expression local:Commands.Lost. The project has no local:Commands.Lost.")]
  [TestCase("""<Button Content="x" Command="Copy" CommandTarget="{Binding ElementName=nobody}"/>""", "2 CommandTarget: Recreate the binding, resource or expression nobody. The view has no converted element nobody.")]
  [TestCase("""<Button Content="x" Command="{Binding SaveCommand}" IsEnabled="{Binding CanSave}"/>""", "2 IsEnabled: The button is enabled while its command can execute. Put this condition into the command.")]
  [TestCase("""<Grid><Grid.InputBindings><KeyBinding Key="Q" Modifiers="Windows" Command="Copy"/></Grid.InputBindings></Grid>""", "2 KeyBinding: Recreate this KeyBinding: the toolkit has no such keys or mouse action.")]
  [TestCase("""<Grid><Grid.InputBindings><MouseBinding MouseAction="WheelClick" Command="Copy"/></Grid.InputBindings></Grid>""", "2 MouseBinding: Recreate this MouseBinding: the toolkit has no such keys or mouse action.")]
  [TestCase("""<Grid><Grid.InputBindings><KeyBinding Key="Q" Modifiers="Ctrl" Command="{Binding Missing}" CommandParameter="{Binding File}"/></Grid.InputBindings></Grid>""", "2 Command: Recreate the binding, resource or expression {Binding Missing}. Store.MainViewModel has no property Missing.")]
  [TestCase("""<Grid><Grid.CommandBindings><CommandBinding Command="Copy" Executed="Gone"/></Grid.CommandBindings></Grid>""", "2 CommandBinding: Recreate the binding, resource or expression Copy. ")]
  [TestCase("""<Grid><Grid.CommandBindings><CommandBinding Command="local:MainViewModel.Quit" Executed="Gone"/></Grid.CommandBindings></Grid>""", "2 CommandBinding: Recreate the binding, resource or expression local:MainViewModel.Quit. System.Windows.Input.ICommand is no routed command.")]
  [TestCase("""<Grid><Grid.CommandBindings><CommandBinding Command="Copy" Executed="OnCopy" PreviewExecuted="OnCopy"/></Grid.CommandBindings></Grid>""", "2 PreviewExecuted: Review CommandBinding.PreviewExecuted = OnCopy in the original view.")]
  public async Task Given_ACommandTheImportCannotGive_Then_TheReportHasItWithItsLine(string markup, string expected) {
    var view = await this.Show(markup, SetsModel + "private void OnCopy(object sender, ExecutedRoutedEventArgs e) { }");
    Assert.That(view.Attention, Has.Length.EqualTo(1));
    Assert.That(view.Attention[0], Does.StartWith(expected));
  }

  [TestCase("Ctrl+S", Keys.Control | Keys.S)]
  [TestCase("ctrl + shift + Del", Keys.Control | Keys.Shift | Keys.Delete)]
  [TestCase("Alt+1", Keys.Alt | Keys.D1)]
  [TestCase("Prior", Keys.PageUp)]
  [TestCase("Ctrl+OemComma,Ctrl+,", Keys.Control | Keys.Oemcomma)]
  [TestCase("Win+E", null)]
  [TestCase("Ctrl+Nothing", null)]
  [TestCase("Ctrl+", null)]
  public void Given_AGestureOfWpf_Then_ItIsTheToolkitsKeys(string gesture, Keys? expected) => Assert.That(WpfCommands.Gesture(gesture), Is.EqualTo(expected));

  [Test]
  public void Given_TheCommandsOfWpf_Then_TheirTextsAreThoseTheToolkitHas() {
    foreach (var property in typeof(ApplicationCommands).GetProperties().Where(static p => p.Name != "NotACommand")) {
      var command = (RoutedUICommand)property.GetValue(null)!;
      Assert.That(WpfCommands.Library(property.Name), Is.EqualTo(($"{WpfCommands.Space}.ApplicationCommands.{command.Name}", command.Text)));
    }
  }
}
