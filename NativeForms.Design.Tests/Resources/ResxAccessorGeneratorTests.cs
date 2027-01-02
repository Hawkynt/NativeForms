using System.Collections.Immutable;
using System.Runtime.Loader;
using Hawkynt.NativeForms.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#227: typed, reflection-free accessors generated from <c>.resx</c> files.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class ResxAccessorGeneratorTests {
  private const string RedPng = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAEUlEQVR4nGP4z8DwH4QZYAwAR8oH+WdZbrcAAAAASUVORK5CYII=";
  private const string BluePng = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAEElEQVR4nGNgYPj/H4KhDAA/0gf5tBJPzQAAAABJRU5ErkJggg==";
  private const string ProjectDir = "/src/App/";

  private static readonly CSharpParseOptions _ParseOptions = new(LanguageVersion.Preview);
  private static ImmutableArray<MetadataReference>? _references;
  private string _culture = "";

  private static string Resx(params (string Name, string Value)[] rows) => Resx(rows.Select(r => Row(r.Name, r.Value)).ToArray());

  private static string Resx(params string[] rows) {
    var document = ResxDocument.CreateEmpty("\n");
    var text = document.ToText();
    return text.Replace("</root>", string.Concat(rows) + "</root>");
  }

  private static string Row(string name, string value, string? comment = null)
    => $"  <data name=\"{name}\" xml:space=\"preserve\">\n    <value>{value}</value>\n" + (comment is null ? "" : $"    <comment>{comment}</comment>\n") + "  </data>\n";

  private static string Image(string name, string base64)
    => $"  <data name=\"{name}\" type=\"System.Drawing.Bitmap, System.Drawing\" mimetype=\"application/x-microsoft.net.object.bytearray.base64\">\n    <value>{base64}</value>\n  </data>\n";

  private static readonly (string Path, string Text)[] _Strings = [
    ("/src/App/Strings.resx", Resx(Row("Greeting", "Hello", "Shown on start"), Row("Save", "Save"), Row("Only", "Neutral only"), Image("Logo", RedPng))),
    ("/src/App/Strings.de.resx", Resx(Row("Greeting", "Hallo"), Row("Save", "Speichern"), Image("Logo", BluePng))),
    ("/src/App/Strings.de-CH.resx", Resx(Row("Greeting", "Grüezi"))),
  ];

  private const string Use = """
    public static class Probe {
      public static string Greeting() => App.Strings.Greeting;
      public static string Save() => App.Strings.Save;
      public static string Only() => App.Strings.Only;
      public static string? ByKey(string key) => App.Strings.GetString(key);
      public static string Key() => App.Strings.Keys.Greeting;
      public static byte[] Logo() => App.Strings.Logo.ToArray();
      public static Hawkynt.NativeForms.Drawing.DecodedImage LogoImage() => App.Strings.Images.Logo;
    }
    """;

  [SetUp]
  public void SetUp() => _culture = Application.UICulture;

  [TearDown]
  public void TearDown() => Application.UICulture = _culture;

  [Test]
  public void Given_StringsAndGerman_When_UICultureIsGerman_Then_TheGermanTextIsReturned() {
    var probe = Load(Run(Use, _Strings));

    Application.UICulture = "";
    var neutral = (probe("Greeting"), probe("Save"));
    Application.UICulture = "de";
    var german = (probe("Greeting"), probe("Save"), probe("Only"));
    Application.UICulture = "de-AT";
    var austrian = probe("Greeting");
    Application.UICulture = "de-CH";
    var swiss = (probe("Greeting"), probe("Save"));
    Application.UICulture = "fr";
    var french = probe("Greeting");

    Assert.Multiple(() => {
      Assert.That(neutral, Is.EqualTo(("Hello", "Save")));
      Assert.That(german, Is.EqualTo(("Hallo", "Speichern", "Neutral only")), "a key missing in de falls back to neutral");
      Assert.That(austrian, Is.EqualTo("Hallo"), "de-AT falls back to de");
      Assert.That(swiss, Is.EqualTo(("Grüezi", "Speichern")), "de-CH, then de");
      Assert.That(french, Is.EqualTo("Hello"));
    });
  }

  [Test]
  public void Given_Accessors_Then_KeysAreConstantsAndGetStringLooksUpByKey() {
    var run = Run(Use, _Strings);
    var probe = Load(run);
    Application.UICulture = "de";

    Assert.Multiple(() => {
      Assert.That(probe("Key"), Is.EqualTo("Greeting"));
      Assert.That(Invoke(run, "ByKey", "Save"), Is.EqualTo("Speichern"));
      Assert.That(Invoke(run, "ByKey", "Missing"), Is.Null);
      Assert.That(run.Generated, Does.Contain("public const string Greeting = \"Greeting\";"));
      Assert.That(run.Generated, Does.Contain("/// <summary>Shown on start</summary>"));
    });
  }

  private const string UseManager = """
    public static class Probe {
      public static string? ByKey(string key) => App.Strings.ResourceManager.GetString(key);
      public static string? ByKeyIn(string key, string culture) => App.Strings.ResourceManager.GetString(key, new Named(culture));
      // The tests run with InvariantGlobalization, where only the invariant culture can be created; the
      // manager reads nothing but the name.
      private sealed class Named(string name) : System.Globalization.CultureInfo("") {
        public override string Name => name;
      }
      public static object? ObjectByKey(string key) => App.Strings.ResourceManager.GetObject(key);
      public static bool IsManager() => App.Strings.ResourceManager is System.Resources.ResourceManager && ReferenceEquals(App.Strings.ResourceManager, App.Strings.ResourceManager);
    }
    """;

  [Test]
  public void Given_Accessors_Then_AResourceManagerReadsTheSameTablesByName() {
    var run = Run(UseManager, _Strings);
    Application.UICulture = "de";

    Assert.Multiple(() => {
      Assert.That(Invoke(run, "IsManager"), Is.True, "one manager instance, assignable to a System.Resources.ResourceManager field");
      Assert.That(Invoke(run, "ByKey", "Save"), Is.EqualTo("Speichern"), "no culture follows Application.UICulture");
      Assert.That(Invoke(run, "ByKey", "Missing"), Is.Null);
      Assert.That(Invoke(run, "ByKeyIn", "Greeting", "de-CH"), Is.EqualTo("Grüezi"), "an explicit culture walks its own fallbacks");
      Assert.That(Invoke(run, "ByKeyIn", "Save", "de-CH"), Is.EqualTo("Speichern"));
      Assert.That(Invoke(run, "ByKeyIn", "Greeting", ""), Is.EqualTo("Hello"), "the invariant culture reads the neutral table");
      Assert.That(Invoke(run, "ObjectByKey", "Only"), Is.EqualTo("Neutral only"));
      Assert.That(Invoke(run, "ObjectByKey", "Logo"), Is.EqualTo(Convert.FromBase64String(BluePng)), "byte resources come back as byte[]");
      Assert.That(Invoke(run, "ObjectByKey", "Missing"), Is.Null);
    });
  }

  [Test]
  public void Given_AnImagePerCulture_Then_BytesAndDecodedPixelsFollowTheCulture() {
    var run = Run(Use, _Strings);
    Application.UICulture = "";
    var red = (DecodedImage)Invoke(run, "LogoImage")!;
    var neutralBytes = (byte[])Invoke(run, "Logo")!;
    Application.UICulture = "de-AT";
    var blue = (DecodedImage)Invoke(run, "LogoImage")!;

    Assert.Multiple(() => {
      Assert.That(neutralBytes, Is.EqualTo(Convert.FromBase64String(RedPng)));
      Assert.That((red.Width, red.Height), Is.EqualTo((2, 2)));
      Assert.That((uint)red.Frames[0].Argb[0], Is.EqualTo(0xFFFF0000u));
      Assert.That((uint)blue.Frames[0].Argb[0], Is.EqualTo(0xFF0000FFu));
    });
  }

  [Test]
  public void Given_AKeyRenamedInTheResx_When_AStaleUseCompiles_Then_ItIsACompileError() {
    var renamed = _Strings.Select(f => (f.Path, f.Text.Replace("\"Greeting\"", "\"WelcomeText\""))).ToArray();
    var run = Run("public static class Probe { public static string Greeting() => App.Strings.Greeting; }", renamed);
    var errors = run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    Assert.That(errors.Select(e => e.Id), Does.Contain("CS0117"), string.Join(Environment.NewLine, errors));
  }

  [Test]
  public void Given_TheGeneratedCode_Then_ItCompilesWithoutWarnings() {
    var run = Run(Use, _Strings);
    var problems = run.Output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).ToList();

    Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems) + Environment.NewLine + run.Generated);
  }

  [Test]
  public void Given_KeysThatAreNotIdentifiers_Then_TheyAreSanitizedAndReported() {
    var files = new[] { ("/src/App/Form1.resx", Resx(("button1.Text", "OK"), ("1st", "First"), ("class", "Class"), ("button1_Text", "clash"))) };
    var run = Run("public static class Probe { public static string A() => App.Form1.button1_Text + App.Form1._1st + App.Form1.@class + App.Form1.button1_Text_2; }", files);

    Assert.Multiple(() => {
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
      Assert.That(run.Diagnostics.Where(d => d.Id == "NFG022").Select(d => d.GetMessage()), Has.Some.Contains("'button1.Text'").And.Some.Contains("'button1_Text_2'"));
    });
  }

  [Test]
  public void Given_RowsWithoutAnAccessorKind_Then_TheyAreSkippedAndReported() {
    var files = new[] { ("/src/App/Form1.resx", Resx(
      Row("Title", "Form"),
      "  <data name=\"button1.Size\" type=\"System.Drawing.Size, System.Drawing\"><value>75, 23</value></data>\n",
      "  <data name=\"img\" mimetype=\"application/x-microsoft.net.object.binary.base64\"><value>AAEAAAD/////</value></data>\n",
      "  <data name=\"link\" type=\"System.Resources.ResXFileRef, System.Windows.Forms\"><value>a.png;System.Drawing.Bitmap, System.Drawing</value></data>\n")) };
    var run = Run("public static class Probe { public static string A() => App.Form1.Title; }", files);
    var messages = run.Diagnostics.Where(d => d.Id == "NFG021").Select(d => d.GetMessage()).ToList();

    Assert.Multiple(() => {
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
      Assert.That(messages, Has.Count.EqualTo(3));
      Assert.That(messages, Has.Some.Contains("never deserialized").And.Some.Contains("file link").And.Some.Contains("System.Drawing.Size"));
      Assert.That(run.Generated, Does.Not.Contain("button1_Size"));
    });
  }

  // The build resolves a symbolic link in its working directory while ProjectDir keeps it (macOS's /var is
  // /private/var), so the project folder and the resx path may disagree on the prefix of the same directory.
  [TestCase("/var/folders/t/nf-1/converted/", "/private/var/folders/t/nf-1/converted/Paging/MainFormAssets.resx")]
  [TestCase("/private/var/folders/t/nf-1/converted/", "/var/folders/t/nf-1/converted/Paging/MainFormAssets.resx")]
  [TestCase("/home/me/link/nf-1/converted/", "/home/me/real/nf-1/converted/Paging/MainFormAssets.resx")]
  [TestCase("/home/me/link/converted/", "/home/me/real/converted/Paging/MainFormAssets.resx")]
  [TestCase("C:\\Users\\me\\App\\", "C:/Users/me/App/Paging/MainFormAssets.resx")]
  public void Given_TheSameFolderThroughAnotherPrefix_Then_TheNamespaceStillFollowsTheFolder(string projectDir, string path) {
    var run = Run("public static class Probe { public static string A() => App.Paging.MainFormAssets.Title; }", [(path, Resx(("Title", "T")))], projectDir: projectDir);

    Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
  }

  [Test]
  public void Given_AResxInASubfolder_Then_TheNamespaceFollowsTheFolder() {
    var run = Run("public static class Probe { public static string A() => App.Properties.Resources.Title; }", [("/src/App/Properties/Resources.resx", Resx(("Title", "T")))]);

    Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
  }

  [Test]
  public void Given_OnlyACultureFileOrNoToolkit_Then_NothingIsGenerated() {
    var orphan = Run("", [("/src/App/Lonely.de.resx", Resx(("A", "B")))]);
    var withoutToolkit = Run("", _Strings, withToolkit: false);

    Assert.Multiple(() => {
      Assert.That(orphan.Generated, Is.Empty);
      Assert.That(withoutToolkit.Generated, Is.Empty);
    });
  }

  [Test]
  public void Given_AMalformedResx_Then_AWarningNamesTheFile() {
    var run = Run("", [("/src/App/Broken.resx", "<root><data name=\"a\"><value>x</root>")]);

    Assert.That(run.Diagnostics.Single(d => d.Id == "NFG020").GetMessage(), Does.Contain("Broken.resx"));
  }

  private sealed record GeneratorRun(Compilation Output, ImmutableArray<Diagnostic> Diagnostics, string Generated);

  private sealed class Text(string path, string text) : AdditionalText {
    public override string Path => path;

    public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
  }

  private sealed class Options(Dictionary<string, string> values) : AnalyzerConfigOptions {
    public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
  }

  private sealed class OptionsProvider(AnalyzerConfigOptions global) : AnalyzerConfigOptionsProvider {
    private static readonly Options _Empty = new([]);

    public override AnalyzerConfigOptions GlobalOptions => global;

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _Empty;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _Empty;
  }

  private static GeneratorRun Run(string source, (string Path, string Text)[] files, bool withToolkit = true, string projectDir = ProjectDir) {
    var references = withToolkit ? References() : References().Where(r => !(r.Display ?? "").EndsWith("Hawkynt.NativeForms.dll", StringComparison.OrdinalIgnoreCase)).ToImmutableArray();
    var compilation = CSharpCompilation.Create(
        "ResxSample" + Guid.NewGuid().ToString("N"),
        [CSharpSyntaxTree.ParseText(source, _ParseOptions)],
        references,
        new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    var options = new OptionsProvider(new Options(new() { ["build_property.RootNamespace"] = "App", ["build_property.ProjectDir"] = projectDir }));
    GeneratorDriver driver = CSharpGeneratorDriver.Create(
        [new ResxAccessorGenerator().AsSourceGenerator()],
        files.Select(f => (AdditionalText)new Text(f.Path, f.Text)),
        _ParseOptions,
        options);
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
    var generated = string.Join(Environment.NewLine, output.SyntaxTrees.Skip(1).Select(t => t.ToString()));
    return new(output, diagnostics, generated);
  }

  private static ImmutableArray<MetadataReference> References() => _references ??= BuildReferences();

  private static ImmutableArray<MetadataReference> BuildReferences() {
    var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToHashSet(StringComparer.OrdinalIgnoreCase);
    paths.Add(typeof(Control).Assembly.Location);
    return [.. paths.Where(File.Exists).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))];
  }

  private static readonly Dictionary<GeneratorRun, System.Reflection.Assembly> _Loaded = [];

  private static System.Reflection.Assembly Assembly(GeneratorRun run) {
    if (_Loaded.TryGetValue(run, out var loaded))
      return loaded;

    using var stream = new MemoryStream();
    var result = run.Output.Emit(stream);
    Assert.That(result.Success, Is.True, string.Join(Environment.NewLine, result.Diagnostics) + Environment.NewLine + run.Generated);
    stream.Position = 0;
    return _Loaded[run] = new AssemblyLoadContext("resx" + Guid.NewGuid().ToString("N"), isCollectible: true).LoadFromStream(stream);
  }

  private static object? Invoke(GeneratorRun run, string method, params object[] args)
    => Assembly(run).GetType("Probe", throwOnError: true)!.GetMethod(method)!.Invoke(null, args);

  private static Func<string, string?> Load(GeneratorRun run) => method => (string?)Invoke(run, method);
}
