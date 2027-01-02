using System.Runtime.Loader;
using Hawkynt.NativeForms.Tests.Fakes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#491: the code of a WPF view with the names of the toolkit, imported, compiled and run.</summary>
[TestFixture]
internal sealed class WpfCodeImportTests : ImportFixture {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """;
  private const string Constructor = "public MainWindow() { InitializeComponent(); } ";

  private string Hand => this.Read("NativeFormsViews/MainWindow.cs");
  private MigrationItem[] _items = [];

  /// <summary>What was not taken of the code.</summary>
  private string[] Lost => [.. _items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention && i.File.EndsWith(".cs", StringComparison.Ordinal)).Select(static i => $"{i.Line} {i.Item}: {i.Detail}")];

  /// <summary>Imports a window with a button "go" and a text "text", and compiles everything; the code starts in line 2.</summary>
  private async Task<byte[]> Convert(string code, string usings = "", string project = "") {
    this.Write("Store.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF>{project}</PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\" Width=\"400\" Height=\"300\"><StackPanel><Button x:Name=\"go\" Content=\"Go\" Click=\"Go_Click\"/><TextBlock x:Name=\"text\"/></StackPanel></Window>");
    this.Write("MainWindow.xaml.cs", $"using System; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Threading; {usings} namespace Store; public partial class MainWindow : Window {{\n{Constructor}{code} }}");
    var result = await this.Import();
    _items = [.. result.Report.Items];
    var compiled = System.Xml.Linq.XElement.Parse(this.Read("Store.csproj")).Descendants("Compile").Select(c => this.Read(((string)c.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar))).Where(static t => !t.Contains("BackendRegistry", StringComparison.Ordinal));
    using var image = new MemoryStream();
    var implicits = ViewCode.Imports + (project.Contains("ImplicitUsings", StringComparison.Ordinal) ? string.Concat(ViewCode.LaterUsings.Select(static n => $" global using {n};")) : "");
    var emitted = CSharpCompilation.Create("Store" + Guid.NewGuid().ToString("N"), compiled.Append(implicits).Select(static t => CSharpSyntaxTree.ParseText(t)),
      [.. WinFormsConverter.Platform.Value, MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)], new(OutputKind.DynamicallyLinkedLibrary)).Emit(image);
    Assert.That(emitted.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty, this.Hand);
    return image.ToArray();
  }

  private sealed record Running(Form Form, HeadlessBackend Backend) {
    internal string Text => this.Form.Controls.Find("text", true).Single().Text;
    internal void Go() => ((Button)this.Form.Controls.Find("go", true).Single()).PerformClick();
  }

  /// <summary>Shows the converted window on a screen nobody sees, and does <paramref name="what"/> while the application runs.</summary>
  private async Task Show(string code, Action<Running> what, string usings = "", HeadlessBackend? backend = null) {
    var image = await this.Convert(code, usings);
    Assert.That(this.Lost, Is.Empty, this.Hand);
    var form = (Form)Activator.CreateInstance(new AssemblyLoadContext(null).LoadFromStream(new MemoryStream(image)).GetType("Store.MainWindow")!)!;
    backend ??= new();
    var isDone = false;
    backend.RunAction = () => {
      what(new(form, backend));
      isDone = true;
    };
    Application.Run(form, backend);
    Assert.That(isDone);
  }

  // --- usings ---

  [Test]
  public async Task Given_usings_of_the_file_Then_their_types_are_found_and_those_of_wpf_and_of_nothing_are_gone() {
    this.Write("Models/Shelf.cs", "namespace Store.Models; public static class Shelf { public static string Name => \"A1\"; }");
    await this.Show("private readonly ObservableCollection<string> _all = new ObservableCollection<string>(); private void Go_Click(object sender, RoutedEventArgs e) { _all.Add(Shelf.Name); text.Text = string.Join(\",\", _all) + Inv.InvariantCulture.Name + Max(1, 2); }", static running => {
      running.Go();
      Assert.That(running.Text, Is.EqualTo("A12"));
    }, "using System.Collections.ObjectModel; using Store.Models; using Inv = System.Globalization.CultureInfo; using static System.Math; using Company.Missing;");
    Assert.That(this.Hand, Does.Contain("using Store.Models;").And.Contain("using static System.Math;").And.Not.Contain("Company.Missing").And.Not.Contain("using System.Windows;").And.Not.Contain("System.Windows.Controls"));
  }

  [Test]
  public async Task Given_usings_for_the_whole_project_Then_the_code_of_the_view_has_them() {
    this.Write("GlobalUsings.cs", "global using System.Diagnostics;\nglobal using System.Windows.Controls;");
    await this.Convert("private void Go_Click(object sender, RoutedEventArgs e) { text.Text = nameof(Process) + CultureInfo.InvariantCulture.Name; }",
      project: "</PropertyGroup><ItemGroup><Using Include=\"System.Globalization\"/><Using Remove=\"System.Net.Http\"/></ItemGroup><PropertyGroup>");
    Assert.That(this.Lost.Where(static l => !l.Contains("Source", StringComparison.Ordinal)), Is.Empty, this.Hand);
    Assert.That(this.Hand, Does.Contain("using System.Diagnostics;").And.Contain("using System.Globalization;"));
  }

  /// <summary>The runtime the importer itself has is newer than that of the converted project, and has more in it.</summary>
  [Test]
  public async Task Given_a_using_only_a_later_runtime_has_Then_it_is_gone_and_code_that_needs_it_is_reported() {
    await this.Convert("private Microsoft.Extensions.Hosting.IHost _host; private void Go_Click(object sender, RoutedEventArgs e) { text.Text = \"a\"; }", "using Microsoft.Extensions.Hosting;");
    Assert.That(this.Hand, Does.Not.Contain("Microsoft.Extensions").And.Contain("Go_Click"));
    Assert.That(this.Lost, Has.Exactly(1).StartsWith("2 FieldDeclaration"));
  }

  [TestCase("using System.Threading;", "")]
  [TestCase("", "<ImplicitUsings>enable</ImplicitUsings>")]
  public async Task Given_a_type_the_toolkit_has_too_Then_it_is_the_one_the_code_meant(string usings, string project) {
    await this.Convert("private Timer _timer; private void Go_Click(object sender, RoutedEventArgs e) { _timer = new Timer(_ => { }, null, 0, 10); }", usings, project);
    Assert.That(this.Lost, Is.Empty);
    Assert.That(this.Hand, Does.Contain("using Timer = System.Threading.Timer;"));
  }

  // --- names ---

  [TestCase("text.Text = MessageBox.Show(\"Sure?\", \"Store\", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes ? \"yes\" : \"no\";", "MessageBox.Show(\"Sure?\", \"Store\", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes")]
  [TestCase("System.Windows.MessageBoxResult r = System.Windows.MessageBox.Show(this, \"a\");", "DialogResult r = MessageBox.Show(this, \"a\");")]
  [TestCase("MessageBox.Show(\"a\", \"b\", MessageBoxButton.YesNoCancel, MessageBoxImage.None, MessageBoxResult.No);", "MessageBoxIcon.None, MessageBoxDefaultButton.Button2);")]
  [TestCase("MessageBox.Show(\"a\", \"b\", MessageBoxButton.OKCancel, MessageBoxImage.None, MessageBoxResult.None);", "MessageBoxDefaultButton.Button1);")]
  [TestCase("Application.Current.Shutdown();", "Application.Exit();")]
  [TestCase("if (e != null) System.Windows.Application.Current.Shutdown(3);", "{ System.Environment.ExitCode = 3; Application.Exit(); }")]
  [TestCase("var main = (MainWindow)Application.Current.MainWindow;", "(MainWindow)System.Linq.Enumerable.FirstOrDefault(Application.OpenForms)")]
  [TestCase("foreach (Window w in Application.Current.Windows) { }", null)]
  [TestCase("foreach (var w in Application.Current.Windows) w.Close();", "in Application.OpenForms")]
  [TestCase("System.Windows.Clipboard.SetText(\"a\");", "Clipboard.SetText(\"a\");")]
  [TestCase("text.Text = SystemParameters.PrimaryScreenWidth + \" \" + SystemParameters.HighContrast;", "SystemInformation.PrimaryMonitorSize.Width + \" \" + SystemInformation.HighContrast")]
  [TestCase("Keyboard.Focus(go);", "go.Focus();")]
  [TestCase("var p = Mouse.GetPosition(go);", "go.PointToClient(Control.MousePosition)")]
  [TestCase("if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightCtrl)) return;", "((Control.ModifierKeys & Keys.Shift) != 0) || ((Control.ModifierKeys & Keys.Control) != 0)")]
  [TestCase("if (Keyboard.IsKeyDown(Key.Space)) return;", null)]
  [TestCase("go.Click += new RoutedEventHandler(Go_Click); Go_Click(go, new RoutedEventArgs());", "new EventHandler(Go_Click); Go_Click(go, new EventArgs());")]
  [TestCase("if (e.Source == go) e.Handled = true; e.Handled = true; go.Text = ((Button)e.OriginalSource).Text;", "if (sender == go) { }")]
  [TestCase("go.Text = \"a\";\n// stop here\ne.Handled = true;\ngo.Text = \"b\";", "// stop here\n{ }\ngo.Text = \"b\";")]
  [TestCase("string WithDispatcherTimer = \"a\"; text.Text = WithDispatcherTimer;", "text.Text = WithDispatcherTimer;")]
  [TestCase("var d = new Microsoft.Win32.OpenFileDialog { Filter = \"a|*.a\" };", "new OpenFileDialog { Filter")]
  [TestCase("var d = new Microsoft.Win32.OpenFolderDialog { FolderName = \"a\" }; text.Text = d.FolderName;", "new FolderBrowserDialog { SelectedPath = \"a\" }; text.Text = d.SelectedPath;")]
  public async Task Given_a_name_of_wpf_Then_it_is_that_of_the_toolkit_or_the_handler_is_reported(string statement, string? expected) {
    await this.Convert($"private void Go_Click(object sender, RoutedEventArgs e) {{ {statement} }}");
    if (expected is null)
      Assert.That(this.Lost, Has.Exactly(1).StartsWith("2 Go_Click"));
    else {
      Assert.That(this.Lost, Is.Empty, this.Hand);
      Assert.That(this.Hand, Does.Contain(expected));
      Assert.That(this.Read("Store.csproj"), Does.Not.Contain("WpfThreading.cs"));
    }
  }

  [Test]
  public async Task Given_names_the_class_has_itself_Then_they_stay() {
    await this.Convert("private readonly string Dispatcher = \"d\"; private readonly string[] Cursors = { \"c\" }; private bool ShowDialog() => true; private void Go_Click(object sender, RoutedEventArgs e) { if (ShowDialog() == true) text.Text = Dispatcher + Cursors.Length; }");
    Assert.That(this.Lost, Is.Empty);
    Assert.That(this.Hand, Does.Contain("if (ShowDialog() == true) text.Text = Dispatcher + Cursors.Length;"));
  }

  // --- dialogs ---

  [TestCase("if (d.ShowDialog() == true) text.Text = d.FileName;", "d.ShowDialog() == DialogResult.OK")]
  [TestCase("if (d.ShowDialog(this) != true) return; text.Text = d.FileName;", "d.ShowDialog(this) != DialogResult.OK")]
  [TestCase("if (d.ShowDialog() == false) return; text.Text = d.FileName;", "d.ShowDialog() != DialogResult.OK")]
  [TestCase("if (!(bool)d.ShowDialog()) return; text.Text = d.FileName;", "!(d.ShowDialog() == DialogResult.OK)")]
  [TestCase("if (d.ShowDialog().GetValueOrDefault()) text.Text = d.FileName;", "if (d.ShowDialog() == DialogResult.OK)")]
  [TestCase("if (d.ShowDialog() ?? false) text.Text = d.FileName;", "if (d.ShowDialog() == DialogResult.OK)")]
  [TestCase("bool? answer = d.ShowDialog(); if (answer.HasValue && answer.Value) text.Text = d.FileName;", "bool? answer = (bool?)(d.ShowDialog() == DialogResult.OK);")]
  [TestCase("if (d.ShowDialog() is true) text.Text = d.FileName;", "(bool?)(d.ShowDialog() == DialogResult.OK)")]
  public async Task Given_a_file_dialog_When_it_is_answered_or_cancelled_Then_the_code_does_what_it_did(string statement, string expected) {
    var backend = new HeadlessBackend();
    backend.FileDialogScript.Enqueue(null);
    backend.FileDialogScript.Enqueue(["/tmp/a.txt"]);
    await this.Show($"private void Go_Click(object sender, RoutedEventArgs e) {{ var d = new OpenFileDialog {{ CheckFileExists = false }}; {statement} }}", static running => {
      running.Go();
      Assert.That(running.Text, Is.Empty);
      running.Go();
      Assert.That(running.Text, Does.EndWith("a.txt"));
    }, "using Microsoft.Win32;", backend);
    Assert.That(this.Hand, Does.Contain(expected));
  }

  [TestCase("DialogResult = true;", "True", "DialogResult = DialogResult.OK;")]
  [TestCase("this.DialogResult = false;", "False", "this.DialogResult = DialogResult.Cancel;")]
  [TestCase("DialogResult = Title2.Length > 1;", "True", "DialogResult = (Title2.Length > 1) == true ? DialogResult.OK : DialogResult.Cancel;")]
  [TestCase("if (DialogResult == null) Close();", "False", "if ((DialogResult == DialogResult.None)) Close();")]
  public async Task Given_a_window_as_a_dialog_When_it_sets_its_result_Then_the_caller_gets_it(string statement, string answer, string expected) {
    this.Write("Ask.xaml", $"<Window {Wpf} x:Class=\"Store.Ask\" Loaded=\"OnLoaded\"><TextBlock Text=\"?\"/></Window>");
    this.Write("Ask.xaml.cs", $"using System.Windows; namespace Store; public partial class Ask : Window {{ public string Title2 = \"ab\"; public Ask() {{ InitializeComponent(); }} private void OnLoaded(object sender, RoutedEventArgs e) {{ {statement} }} }}");
    await this.Show("private void Go_Click(object sender, RoutedEventArgs e) { var ask = new Ask(); var result = ask.ShowDialog(); text.Text = result + \" \" + (ask.DialogResult == true); }", running => {
      running.Go();
      Assert.That(running.Text, Is.EqualTo(answer + " " + answer));
    });
    Assert.That(this.Read("NativeFormsViews/Ask.cs"), Does.Contain(expected));
  }

  // --- threads ---

  [Test]
  public async Task Given_work_for_the_dispatcher_Then_the_control_does_it() {
    await this.Show("""
      private void Put(string a, int b) { text.Text += a + b; }
      private void Done() { text.Text += "done"; }
      private async void Go_Click(object sender, RoutedEventArgs e) {
        if (!Dispatcher.CheckAccess()) return;
        Dispatcher.Invoke(() => text.Text = "Done");
        text.Text += Dispatcher.Invoke(() => 7);
        Application.Current.Dispatcher.Invoke(DispatcherPriority.Send, new Action(Done));
        this.Dispatcher.Invoke(new System.Threading.ThreadStart(Done), DispatcherPriority.Normal);
        text.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action<string, int>(Put), "a", 1);
        Dispatcher.BeginInvoke(new Action<string, int>(Put), new object[] { "b", 2 });
      }
      """.ReplaceLineEndings(" "), static running => {
      running.Go();
      Assert.That(running.Text, Is.EqualTo("Done7donedonea1b2"));
    });
    Assert.That(this.Hand, Does.Contain("!!this.InvokeRequired").And.Contain("text.BeginInvoke(new Action<string, int>(Put), \"a\", 1)").And.Contain("this.Invoke(Done)").And.Not.Contain("Dispatcher"));
    Assert.That(_items.Where(static i => i.Detail.Contains("DispatcherPriority.Background", StringComparison.Ordinal)).Select(static i => (i.Item, i.Outcome)), Is.EqualTo(new[] { ("Go_Click", MigrationOutcome.Adjusted) }));
  }

  [Test]
  public async Task Given_a_dispatcher_timer_When_it_ticks_Then_the_handler_runs() {
    await this.Show("private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; private void Go_Click(object sender, RoutedEventArgs e) { _timer.Tick += OnTick; _timer.Start(); } private void OnTick(object sender, EventArgs e) { text.Text = ((DispatcherTimer)sender).Interval + \" \" + _timer.IsEnabled; _timer.Stop(); }", static running => {
      running.Go();
      var timer = running.Backend.Timers.Single();
      Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { 2000 }));
      timer.FireTick();
      Assert.That((running.Text, timer.IsRunning), Is.EqualTo(("00:00:02 True", false)));
    });
    Assert.That(this.Read("Store.csproj"), Does.Contain("WpfThreading.cs"));
  }

  [Test]
  public async Task Given_code_that_reads_the_modifiers_Then_they_are_those_of_wpf() {
    var backend = new HeadlessBackend { ModifierKeys = Keys.Control | Keys.Shift };
    await this.Show("private void Go_Click(object sender, RoutedEventArgs e) { text.Text = (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) + \" \" + Keyboard.Modifiers + \" \" + Keyboard.IsKeyDown(Key.LeftCtrl) + Keyboard.IsKeyDown(Key.LeftAlt); }", static running => {
      running.Go();
      Assert.That(running.Text, Is.EqualTo("True Control, Shift TrueFalse"));
    }, "", backend);
  }
}
