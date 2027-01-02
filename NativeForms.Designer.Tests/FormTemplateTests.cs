using System.Diagnostics;
using Hawkynt.NativeForms.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>
/// #114: <c>dotnet new nativeforms-form</c> creates a form that compiles against the toolkit and opens in the
/// designer, in its plain, generic and private-constructor shapes. Runs the real <c>dotnet new</c> against
/// the template folder in a private template hive.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class FormTemplateTests {
  private ScratchFolder _scratch = null!;
  private string _hive = null!;

  [OneTimeSetUp]
  public void Install() {
    _scratch = new ScratchFolder();
    _hive = _scratch.File("hive");
    var template = FindTemplate();
    var (code, output) = DotnetNew(_scratch.Path, "install", template, "--debug:custom-hive", _hive);
    Assert.That(code, Is.Zero, output);
  }

  [OneTimeTearDown]
  public void Uninstall() => _scratch.Dispose();

  [Test]
  public void Given_NoOptions_When_Created_Then_APublicFormCompilesAndOpensInTheDesigner() {
    var folder = this.Create("MainForm");
    var code = File.ReadAllText(Path.Combine(folder, "MainForm.cs"));
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("namespace MyApp;"));
      Assert.That(code, Does.Contain("public partial class MainForm : Form"));
      Assert.That(code, Does.Contain("public MainForm()"));
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("TParameter"));
    });
    AssertCompiles(folder);
    AssertDesignable(folder, "MainForm");
  }

  [Test]
  public void Given_Generic_When_Created_Then_AGenericFormCompilesAndOpensInTheDesigner() {
    var folder = this.Create("Picker", "--generic", "TItem");
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(Path.Combine(folder, "Picker.cs")), Does.Contain("public partial class Picker<TItem> : Form"));
      Assert.That(File.ReadAllText(Path.Combine(folder, "Picker.Designer.cs")), Does.Contain("partial class Picker<TItem>"));
    });
    AssertCompiles(folder);
    AssertDesignable(folder, "Picker");
  }

  [Test]
  public void Given_NoDefaultCtor_When_Created_Then_TheConstructorIsPrivateAndAFactoryCreatesIt() {
    var folder = this.Create("Dialog", "--no-default-ctor");
    var code = File.ReadAllText(Path.Combine(folder, "Dialog.cs"));
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("private Dialog()"));
      Assert.That(code, Does.Contain("public static Dialog Create() => new();"));
      Assert.That(code, Does.Not.Contain("public Dialog()"));
    });
    AssertCompiles(folder);
    AssertDesignable(folder, "Dialog");
  }

  [Test]
  public void Given_GenericAndNoDefaultCtor_When_Created_Then_BothShapesCombine() {
    var folder = this.Create("Chooser", "--generic", "T", "--no-default-ctor");
    Assert.That(File.ReadAllText(Path.Combine(folder, "Chooser.cs")), Does.Contain("public static Chooser<T> Create() => new();"));
    AssertCompiles(folder);
    AssertDesignable(folder, "Chooser");
  }

  [Test]
  public void Given_ANamespace_When_Created_Then_BothHalvesUseIt() {
    var folder = this.Create("MainForm", "--namespace", "Acme.Ui");
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(Path.Combine(folder, "MainForm.cs")), Does.Contain("namespace Acme.Ui;"));
      Assert.That(File.ReadAllText(Path.Combine(folder, "MainForm.Designer.cs")), Does.Contain("namespace Acme.Ui;"));
    });
    AssertCompiles(folder);
  }

  [Test]
  public void Given_TheUserControlBase_When_Created_Then_AUserControlCompilesAndOpensAsOne() {
    var folder = this.Create("AddressBox", "--base", "UserControl", "--namespace", "Acme.Ui");
    var (designer, code) = FormFiles.Texts("AddressBox", "Acme.Ui", "UserControl");
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(Path.Combine(folder, "AddressBox.cs")), Does.Contain("public partial class AddressBox : UserControl"));
      Assert.That(designer, Is.EqualTo(File.ReadAllText(Path.Combine(folder, "AddressBox.Designer.cs")).ReplaceLineEndings("\n")), "File > New writes the same");
      Assert.That(code, Is.EqualTo(File.ReadAllText(Path.Combine(folder, "AddressBox.cs")).ReplaceLineEndings("\n")));
      Assert.That(DesignerSession.Open(Path.Combine(folder, "AddressBox.cs")).History.Document.RootType, Is.EqualTo("UserControl"));
    });
    AssertCompiles(folder);
    AssertDesignable(folder, "AddressBox");
  }

  [Test]
  public void Given_AGenericUserControl_When_Created_Then_BothOptionsCombine() {
    var folder = this.Create("Picker", "--base", "UserControl", "--generic", "TItem");
    Assert.That(File.ReadAllText(Path.Combine(folder, "Picker.cs")), Does.Contain("public partial class Picker<TItem> : UserControl"));
    AssertCompiles(folder);
  }

  [Test]
  public void Given_FileNew_When_ComparedWithTheTemplate_Then_BothWriteTheSameFiles() {
    var folder = this.Create("MainForm", "--namespace", "Acme.Ui");
    var (designer, code) = FormFiles.Texts("MainForm", "Acme.Ui", "Form");

    // The template's files carry the checkout's line endings (CRLF on a Windows runner); File > New writes LF.
    Assert.Multiple(() => {
      Assert.That(designer, Is.EqualTo(File.ReadAllText(Path.Combine(folder, "MainForm.Designer.cs")).ReplaceLineEndings("\n")));
      Assert.That(code, Is.EqualTo(File.ReadAllText(Path.Combine(folder, "MainForm.cs")).ReplaceLineEndings("\n")));
    });
  }

  /// <summary>
  /// The template package: <c>dotnet pack</c> of templates/NativeForms.Templates.csproj, then
  /// <c>dotnet new install</c> of the .nupkg into a private hive, then the form from it.
  /// </summary>
  [Test]
  public void Given_TheTemplatePackage_When_InstalledFromItsNupkg_Then_ItCreatesAFormThatCompiles() {
    var project = Path.Combine(Path.GetDirectoryName(FindTemplate())!, "NativeForms.Templates.csproj");
    var output = _scratch.File("nupkg");
    var (packed, packOutput) = Dotnet(_scratch.Path, ["pack", project, "-c", "Release", "-o", output, "-p:BaseIntermediateOutputPath=" + _scratch.File("pack-obj") + "/", "-p:BaseOutputPath=" + _scratch.File("pack-bin") + "/"]);
    Assert.That(packed, Is.Zero, packOutput);
    var nupkg = Directory.GetFiles(output, "Hawkynt.NativeForms.Templates.*.nupkg").Single();

    var hive = _scratch.File("package-hive");
    var (installed, installOutput) = DotnetNew(_scratch.Path, "install", nupkg, "--debug:custom-hive", hive);
    Assert.That(installed, Is.Zero, installOutput);

    var folder = _scratch.File("FromPackage");
    var (created, createOutput) = DotnetNew(_scratch.Path, "nativeforms-form", "-n", "Packed", "--generic", "T", "-o", folder, "--debug:custom-hive", hive);
    Assert.That(created, Is.Zero, createOutput);
    Assert.That(File.ReadAllText(Path.Combine(folder, "Packed.cs")), Does.Contain("public partial class Packed<T> : Form"));
    AssertCompiles(folder);
    AssertDesignable(folder, "Packed");
  }

  private string Create(string name, params string[] options) {
    var folder = _scratch.File(name + "-" + Guid.NewGuid().ToString("N")[..6]);
    var (code, output) = DotnetNew(_scratch.Path, ["nativeforms-form", "-n", name, "-o", folder, "--debug:custom-hive", _hive, .. options]);
    Assert.That(code, Is.Zero, output);
    return folder;
  }

  /// <summary>Both halves compile against the toolkit with no error.</summary>
  internal static void AssertCompiles(string folder) {
    var trees = Directory.GetFiles(folder, "*.cs").Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), new CSharpParseOptions(LanguageVersion.Preview), f));
    var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
    var references = platform.Append(typeof(Form).Assembly.Location).Select(p => MetadataReference.CreateFromFile(p));
    var compilation = CSharpCompilation.Create("TemplateProbe", trees, references,
      new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString());
    Assert.That(errors, Is.Empty);
  }

  /// <summary>The form opens in the designer, takes an edit and saves it.</summary>
  private static void AssertDesignable(string folder, string name) {
    var session = DesignerSession.Open(Path.Combine(folder, name + ".cs"));
    var surface = new DesignSurface(session.History, ToolkitCatalog.Catalog);
    Assert.That(surface.Drop("Button", new(20, 20)), Is.EqualTo("button1"));
    session.Save();
    Assert.That(DesignerSession.Open(Path.Combine(folder, name + ".Designer.cs")).History.Document.FindComponent("button1"), Is.Not.Null);
    AssertCompiles(folder);
  }

  private static string FindTemplate() {
    for (var folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); folder is not null; folder = folder.Parent) {
      var candidate = Path.Combine(folder.FullName, "templates", "nativeforms-form");
      if (Directory.Exists(candidate))
        return candidate;
    }

    throw new DirectoryNotFoundException("templates/nativeforms-form was not found above " + TestContext.CurrentContext.TestDirectory);
  }

  private static (int ExitCode, string Output) DotnetNew(string workingDirectory, params string[] args) => Dotnet(workingDirectory, ["new", .. args]);

  private static (int ExitCode, string Output) Dotnet(string workingDirectory, string[] args) {
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet") {
      WorkingDirectory = workingDirectory,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
    };
    foreach (var arg in args)
      start.ArgumentList.Add(arg);
    start.Environment["DOTNET_NOLOGO"] = "1";
    start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
    start.Environment["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1";

    using var process = Process.Start(start)!;
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(TimeSpan.FromMinutes(2))) {
      process.Kill(entireProcessTree: true);
      return (-1, "dotnet new timed out");
    }

    return (process.ExitCode, stdout.Result + stderr.Result);
  }
}
