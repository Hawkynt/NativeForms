using System.Runtime.Loader;
using Hawkynt.NativeForms.Tests.Fakes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Imports a WPF window with code, compiles what comes out of it and runs it (#491).</summary>
internal abstract class WpfCodeFixture : ImportFixture {
  private protected const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """;
  private protected const string Constructor = "public MainWindow() { InitializeComponent(); } ";

  private protected string Hand => this.Read("NativeFormsViews/MainWindow.cs");
  private protected MigrationItem[] _items = [];

  /// <summary>What was not taken of the code.</summary>
  private protected string[] Lost => [.. _items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention && i.File.EndsWith(".cs", StringComparison.Ordinal)).Select(static i => $"{i.Line} {i.Item}: {i.Detail}")];

  private const string Body = "<StackPanel><Button x:Name=\"go\" Content=\"Go\" Click=\"Go_Click\"/><TextBlock x:Name=\"text\"/></StackPanel>";

  /// <summary>Imports a window, without a <paramref name="body"/> with a button "go" and a text "text", and compiles everything; the code starts in line 2.</summary>
  private protected async Task<byte[]> Convert(string code, string usings = "", string project = "", string body = Body) {
    this.Write("Store.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF>{project}</PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\" Width=\"400\" Height=\"300\">{body}</Window>");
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

  private protected sealed record Running(Form Form, HeadlessBackend Backend) {
    internal string Text => this.Of<Control>("text").Text;
    internal void Go() => this.Of<Button>("go").PerformClick();
    internal T Of<T>(string name) where T : Control => (T)this.Form.Controls.Find(name, true).Single();
  }

  /// <summary>Shows the converted window on a screen nobody sees, and does <paramref name="what"/> while the application runs.</summary>
  private protected async Task Show(string code, Action<Running> what, string usings = "", HeadlessBackend? backend = null, string body = Body) {
    var image = await this.Convert(code, usings, body: body);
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
}
