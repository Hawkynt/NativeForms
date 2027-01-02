namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1251: the code of a view is found by its <c>x:Class</c>, whatever the file is called.</summary>
[TestFixture]
internal sealed class CodeBehindImportTests : ImportFixture {
  private const string Project = """
    <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><UseWpf>true</UseWpf><OutputType>WinExe</OutputType><EnableDefaultItems>false</EnableDefaultItems></PropertyGroup>
    <ItemGroup><Page Include="MainWindow.xaml" /><Compile Include="**\*.cs" /></ItemGroup></Project>
    """;

  private const string Window = """
    <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Class="Store.MainWindow">
      <StackPanel><Button x:Name="go" Content="Go" Click="Go_Click" /><TextBlock x:Name="text" /></StackPanel>
    </Window>
    """;

  private const string Code = """
    using System.Windows;
    using System.Windows.Controls;

    namespace Store
    {
        /// <summary>The window.</summary>
        public partial class MainWindow : Window
        {
            private int _clicks;
            public MainWindow() { InitializeComponent(); }
            private void Go_Click(object sender, RoutedEventArgs e) { _clicks++; text.Text = _clicks.ToString(); }
        }
    }
    """;

  private string Hand => this.Read("NativeFormsViews/MainWindow.cs");
  private string Designer => this.Read("NativeFormsViews/MainWindow.Designer.cs");

  private static string[] Attention(ProjectImportResult result, string file)
    => [.. result.Report.Items.Where(i => i.File.Replace('\\', '/') == file && i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => $"{i.Line} {i.Item}")];

  /// <summary>Compiles what the converted project compiles.</summary>
  private void AssertBuilds() {
    foreach (var symbols in new string[][] { [], ["DEBUG"] })
      this.AssertBuilds(Microsoft.CodeAnalysis.CSharp.CSharpParseOptions.Default.WithPreprocessorSymbols(symbols));
  }

  private void AssertBuilds(Microsoft.CodeAnalysis.CSharp.CSharpParseOptions options) {
    var files = System.Xml.Linq.XElement.Parse(this.Read("Store.csproj")).Descendants("Compile").Select(c => (string)c.Attribute("Include")!).Where(static f => !f.EndsWith("NativeFormsStartup.g.cs", StringComparison.Ordinal));
    var trees = files.Select(f => Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(this.Read(f), options)).Append(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(ViewCode.Imports));
    var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("Converted", trees,
      [.. WinFormsConverter.Platform.Value, Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)], new(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary));
    Assert.That(compilation.GetDiagnostics().Where(static d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error), Is.Empty);
  }

  [TestCase("MainWindow.xaml.cs")]
  [TestCase("MainWindow.cs")]
  [TestCase("Code/Shell.cs")]
  public async Task Given_the_class_of_a_view_in_any_file_Then_its_members_and_handlers_are_there(string file) {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window);
    this.Write(file, Code);

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("private int _clicks;").And.Contain("private void Go_Click(object sender, EventArgs e)"));
      Assert.That(this.Designer, Does.Contain("go.Click += this.Go_Click;"));
      Assert.That(result.Report.Items.Single(static i => i.Item == "Code-behind").File.Replace('\\', '/'), Is.EqualTo(file));
      Assert.That(Attention(result, file), Is.Empty);
      Assert.That(Attention(result, "MainWindow.xaml"), Is.Empty);
    });
    this.AssertBuilds();
  }

  [Test]
  public async Task Given_a_class_in_several_files_Then_the_members_of_all_are_there() {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window);
    this.Write("MainWindow.xaml.cs", "namespace Store;\npublic partial class MainWindow : System.Windows.Window { public MainWindow() { InitializeComponent(); } }");
    this.Write("MainWindow.Clicks.cs", "namespace Store;\npublic partial class MainWindow { private void Go_Click(object sender, System.Windows.RoutedEventArgs e) => this.Count++; }\npublic partial class MainWindow { public int Count { get; set; } }");

    await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("Go_Click").And.Contain("public int Count"));
      Assert.That(this.Designer, Does.Contain("go.Click += this.Go_Click;"));
    });
    this.AssertBuilds();
  }

  [TestCase("MainWindow.xaml.cs", "Notify.cs")]
  [TestCase("Notify.cs", "MainWindow.xaml.cs")]
  [TestCase("MainWindow.cs", "Notify.cs")]
  public async Task Given_one_part_that_says_INotifyPropertyChanged_and_the_event_in_another_Then_the_converted_class_has_both(string type, string notifier) {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window.Replace(" Click=\"Go_Click\"", ""));
    this.Write(type, "namespace Store;\npublic partial class MainWindow : System.Windows.Window, System.ComponentModel.INotifyPropertyChanged { public MainWindow() { InitializeComponent(); } }");
    this.Write(notifier, "using System.ComponentModel;\nnamespace Store;\npublic partial class MainWindow { public event PropertyChangedEventHandler PropertyChanged; }");

    await this.Import();

    Assert.That(this.Hand, Does.Contain(", INotifyPropertyChanged").And.Contain("PropertyChangedEventHandler PropertyChanged;"));
    this.AssertBuilds();
  }

  [Test]
  public async Task Given_a_class_of_that_name_in_another_namespace_Then_it_is_not_the_code_of_the_view() {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window);
    this.Write("MainWindow.cs", "namespace Other;\npublic class MainWindow { public void Go_Click(object sender, System.EventArgs e) { } }");

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Not.Contain("Go_Click"));
      Assert.That(result.Report.Items.Any(static i => i.Item == "Go_Click" && i.Detail.Contains("Handler was not found", StringComparison.Ordinal)), Is.True);
      Assert.That(this.Read("Store.csproj"), Does.Contain("Include=\"MainWindow.cs\""), "it stays a helper");
    });
  }

  [TestCase("MainWindow.xaml.cs")]
  [TestCase("MainWindow.cs")]
  public async Task Given_other_types_beside_the_class_Then_they_are_compiled_or_reported_with_their_line(string file) {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window);
    this.Write(file, Code + "\nnamespace Store\n{\n    public enum Mode { Slow, Fast }\n\n    /// <summary>A panel of WPF.</summary>\n    public class Tray : Canvas { }\n\n    public class Order { public Mode Mode { get; set; } }\n}\n");

    var result = await this.Import();

    var types = this.Read("NativeFormsViews/MainWindow.Types.cs");
    Assert.Multiple(() => {
      Assert.That(types, Does.Contain("public enum Mode").And.Contain("public class Order").And.Not.Contain("MainWindow").And.Not.Contain("Tray"));
      Assert.That(types.Split('\n').Count(string.IsNullOrWhiteSpace), Is.LessThan(5), "no holes where the class was");
      Assert.That(Attention(result, file), Is.EqualTo(new[] { "19 Tray" }));
      Assert.That(this.Hand, Does.Contain("Go_Click"));
    });
    this.AssertBuilds();
  }

  [TestCase("MainWindow.xaml.cs")]
  [TestCase("Shell.cs")]
  public async Task Given_a_class_of_commands_beside_the_class_Then_the_commands_types_come_along(string file) {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window.Replace("Click=\"Go_Click\"", "Command=\"{x:Static local:ShellCommands.Stop}\"").Replace("x:Class", "xmlns:local=\"clr-namespace:Store\" x:Class"));
    this.Write(file, """
      using System.Windows;
      using System.Windows.Input;

      namespace Store
      {
          public partial class MainWindow : Window
          {
              public MainWindow() { InitializeComponent(); }
          }

          public static class ShellCommands
          {
              public static readonly RoutedUICommand Stop = new RoutedUICommand("Stop", "Stop", typeof(ShellCommands), new InputGestureCollection { new KeyGesture(Key.F4, ModifierKeys.Alt) });
          }
      }
      """);

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Designer, Does.Contain("go.Command = ").And.Contain("Store.ShellCommands.Stop"));
      Assert.That(this.Read("NativeFormsViews/MainWindow.Types.cs".Replace("MainWindow", file.Split('.')[0])), Does.Contain("RoutedUICommand Stop"));
      Assert.That(Attention(result, file), Is.Empty);
      Assert.That(Attention(result, "MainWindow.xaml"), Is.Empty);
    });
    this.AssertBuilds();
  }

  [Test]
  public async Task Given_methods_for_a_command_in_a_second_file_Then_they_answer_it_with_the_types_of_wpf() {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window.Replace(" Click=\"Go_Click\"", " Command=\"Save\"").Replace("  <StackPanel>", "  <Window.CommandBindings><CommandBinding Command=\"Save\" Executed=\"OnSave\" CanExecute=\"CanSave\" /></Window.CommandBindings>\n  <StackPanel>"));
    this.Write("MainWindow.xaml.cs", "namespace Store;\npublic partial class MainWindow : System.Windows.Window { public MainWindow() { InitializeComponent(); } }");
    this.Write("MainWindow.Commands.cs", """
      using System.Windows.Input;
      namespace Store;
      public partial class MainWindow {
        private void OnSave(object sender, ExecutedRoutedEventArgs e) => text.Text = (Keyboard(ModifierKeys.Control)).ToString();
        private void CanSave(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = true;
        private static bool Keyboard(ModifierKeys keys) => keys == ModifierKeys.Control;
      }
      """);

    var result = await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("OnSave").And.Contain("CanSave"));
      Assert.That(this.Designer, Does.Contain("this.OnSave, this.CanSave"));
      Assert.That(Attention(result, "MainWindow.Commands.cs"), Is.Empty);
      Assert.That(Attention(result, "MainWindow.xaml"), Is.Empty);
    });
    this.AssertBuilds();
  }

  [Test]
  public async Task Given_views_of_two_platforms_for_one_class_Then_each_has_the_code_of_its_own_file() {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    foreach (var folder in new[] { "A", "B" }) {
      this.Write(folder + "/MainWindow.xaml", Window);
      this.Write(folder + "/MainWindow.xaml.cs", $"namespace Store;\npublic partial class MainWindow {{ private void Go_Click(object sender, System.EventArgs e) {{ }} public int In{folder}; }}");
    }

    await this.Import();

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("InA").And.Not.Contain("InB"));
      Assert.That(this.Read("NativeFormsViews/MainWindow2.cs"), Does.Contain("InB").And.Not.Contain("InA"));
    });
  }

  [Test]
  public async Task Given_a_single_view_Then_the_code_of_its_class_beside_it_comes_along() {
    this.Write("MainWindow.xaml", Window);
    this.Write("MainWindow.cs", Code);

    await this.Import("MainWindow.xaml");

    Assert.That(this.Hand, Does.Contain("Go_Click"));
  }

  [Test]
  public async Task Given_a_single_view_Then_a_file_of_that_name_with_another_class_stays_where_it_is() {
    this.Write("MainWindow.xaml", Window);
    this.Write("MainWindow.cs", "namespace Other;\npublic class MainWindow { }");

    await this.Import("MainWindow.xaml");

    Assert.That(File.Exists(Path.Combine(this.Output, "MainWindow.cs")), Is.False);
  }

  /// <summary>Converts the window with these lines in its class, which begins in line 3.</summary>
  private Task<ProjectImportResult> ImportMembers(string members) {
    this.Write("Store.csproj", Project);
    this.Write("MainWindow.xaml", Window);
    this.Write("MainWindow.xaml.cs", "using System.Windows;\nnamespace Store;\npublic partial class MainWindow : Window {\n" + members + "\n}\n");
    return this.Import();
  }

  private static string WhyNotWired(ProjectImportResult result)
    => result.Report.Items.Single(static i => i.File.EndsWith(".xaml", StringComparison.Ordinal) && i.Item == "Go_Click" && i.Outcome == MigrationOutcome.NeedsAttention).Detail;

  [TestCase("#region Events\n{0}\n#endregion")]
  [TestCase("#region Fields\nprivate int _a;\n#endregion\n{0}")]
  [TestCase("#pragma warning disable CS0168\n{0}\n#pragma warning restore CS0168")]
  [TestCase("#warning Look at this\n{0}")]
  [TestCase("#if SILVERLIGHT\nprivate int _a;\n#endif\n{0}")]
  public async Task Given_directives_before_a_handler_Then_it_is_taken_and_wired(string around) {
    var result = await this.ImportMembers(string.Format(System.Globalization.CultureInfo.InvariantCulture, around, "private void Go_Click(object sender, RoutedEventArgs e) => text.Text = \"x\";"));

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("private void Go_Click(object sender, EventArgs e)").And.Not.Contain("#"));
      Assert.That(this.Designer, Does.Contain("go.Click += this.Go_Click;"));
      Assert.That(Attention(result, "MainWindow.xaml"), Is.Empty);
    });
    this.AssertBuilds();
  }

  [Test]
  public async Task Given_conditions_and_regions_inside_a_handler_Then_it_is_taken_with_them() {
    var result = await this.ImportMembers("""
      private void Go_Click(object sender, RoutedEventArgs e) {
        #region Text
      #if DEBUG
        text.Text = "debug";
      #else
        text.Text = "release";
      #endif
        #endregion
      }
      """);

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("#if DEBUG").And.Contain("\"debug\"").And.Contain("#else").And.Contain("\"release\"").And.Contain("#endif").And.Contain("#endregion"));
      Assert.That(this.Designer, Does.Contain("go.Click += this.Go_Click;"));
      Assert.That(Attention(result, "MainWindow.xaml.cs"), Is.Empty);
    });
    this.AssertBuilds();
  }

  [Test]
  public async Task Given_code_that_only_the_debug_build_has_and_that_does_not_compile_Then_the_member_is_reported() {
    var result = await this.ImportMembers("private void Go_Click(object sender, RoutedEventArgs e) {\n#if DEBUG\n  System.Windows.Media.VisualTreeHelper.GetParent(this);\n#endif\n}");

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Not.Contain("Go_Click"));
      Assert.That(this.Designer, Does.Not.Contain("Go_Click"));
      Assert.That(Attention(result, "MainWindow.xaml.cs"), Is.EqualTo(new[] { "4 Go_Click" }));
    });
    this.AssertBuilds();
  }

  [TestCase("#if DEBUG")]
  [TestCase("#if !DEBUG")]
  public async Task Given_a_condition_around_several_members_Then_all_are_reported_and_the_event_says_why(string condition) {
    var result = await this.ImportMembers(condition + """

      private void Go_Click(object sender, RoutedEventArgs e) { }
      private int _first;
      #if TRACE
      private void Deeper() { }
      #endif
      #else
      private void Other() { }
      #endif
      private void After() { }
      """);

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Contain("After").And.Not.Contain("_first").And.Not.Contain("Other").And.Not.Contain("Deeper").And.Not.Contain("Go_Click"));
      Assert.That(Attention(result, "MainWindow.xaml.cs"), Is.EqualTo(new[] { "5 Go_Click", "6 FieldDeclaration", "8 Deeper", "11 Other" }));
      Assert.That(WhyNotWired(result), Does.Contain("MainWindow.xaml.cs, line 5").And.Contain("#if in line 4").And.Not.Contain("was not found"));
    });
    this.AssertBuilds();
  }

  [TestCase("#if DEBUG\nprivate void Go_Click(object sender, RoutedEventArgs e) {\n#else\nprivate void Go_Click(object sender, RoutedEventArgs e) {\n#endif\n}", "begins in it and ends outside")]
  [TestCase("private void Go_Click(object sender, RoutedEventArgs e) {\n#if DEBUG\n  if (e != null) {\n#endif\n}", "complete code")]
  public async Task Given_a_condition_that_cuts_through_a_handler_Then_the_event_says_why_it_is_not_wired(string members, string why) {
    var result = await this.ImportMembers(members + "\nprivate void After() { }");

    Assert.Multiple(() => {
      Assert.That(this.Hand, Does.Not.Contain("Go_Click").And.Contain("After"));
      Assert.That(WhyNotWired(result), Does.Contain(why));
    });
    this.AssertBuilds();
  }
}
