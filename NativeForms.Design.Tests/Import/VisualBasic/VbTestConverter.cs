using Hawkynt.NativeForms.Design.VisualBasic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Converts VB sources in memory the way an import does, and compiles the result against WinForms.</summary>
internal static class VbTestConverter {
  internal static readonly string[] DefaultImports = [
    "Microsoft.VisualBasic", "System", "System.Collections", "System.Collections.Generic", "System.Diagnostics", "System.Linq", "System.Drawing", "System.Windows.Forms",
  ];

  /// <summary>What converted code compiles against: WinForms and the compatibility package.</summary>
  private static IEnumerable<MetadataReference> References => WinFormsConverter.DesktopReferences().Append(ImportDiagnostics.Compat);

  /// <summary>Converts the files (path to VB source) of one project; the result maps each <c>.vb</c> path to its C#.</summary>
  internal static (Dictionary<string, string> Files, MigrationReport Report) ConvertProject(IReadOnlyDictionary<string, string> files, VbOptions? options = null,
      string rootNamespace = "App", IReadOnlyList<string>? imports = null, IReadOnlyDictionary<string, object?>? constants = null, bool repair = true, bool checks = true) {
    var model = new VbProjectModel { RootNamespace = rootNamespace, Options = options ?? new(), ProjectImports = imports ?? DefaultImports };
    constants ??= new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["TRACE"] = true, ["CONFIG"] = "Release" };
    foreach (var (path, text) in files)
      model.Files.Add(new(path, VbSyntaxTree.Parse(text, new() { Constants = constants })));
    model.Bind();
    var report = new MigrationReport();
    foreach (var file in model.Files)
      VbConverter.Convert(model, file, null, constants);
    var output = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var file in model.Files)
      output[Path.ChangeExtension(file.Path, ".cs")] = VbConverter.Convert(model, file, report, constants);
    if (repair)
      output = VbSemanticRepair.Repair(output, ([], []), report, "", CancellationToken.None,
        model.Files.ToDictionary(f => Path.ChangeExtension(f.Path, ".cs"), f => (IReadOnlyList<string>)f.Imports), checks: checks, wraps: !checks);
    return (model.Files.ToDictionary(f => f.Path, f => output[Path.ChangeExtension(f.Path, ".cs")]), report);
  }

  internal static (string CSharp, MigrationReport Report) Convert(string vb, VbOptions? options = null, bool repair = true, bool checks = true) {
    var (files, report) = ConvertProject(new Dictionary<string, string> { ["Test.vb"] = vb }, options, repair: repair, checks: checks);
    return (files["Test.vb"], report);
  }

  /// <summary>The compiler errors of C# sources compiled together as a WinForms application library.</summary>
  /// <param name="libraryImports">Whether to run the SDK's LibraryImport generator, which implements the <c>[LibraryImport]</c> partial methods.</param>
  /// <param name="sources">The C# sources.</param>
  internal static List<string> Errors(IEnumerable<string> sources, bool libraryImports = false) {
    var trees = sources.Select((s, i) => CSharpSyntaxTree.ParseText(s, path: "File" + i + ".cs")).ToList();
    Compilation compilation = CSharpCompilation.Create("Converted", trees, References, new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
    if (libraryImports) {
      var generators = LibraryImportGenerator.Value.GetGenerators(LanguageNames.CSharp);
      Assert.That(generators, Is.Not.Empty, "The LibraryImport generator of the reference pack did not load.");
      CSharpGeneratorDriver.Create(generators).RunGeneratorsAndUpdateCompilation(compilation, out compilation, out var failures);
      Assert.That(failures.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
    }
    return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
  }

  /// <summary>Compiles the C# and calls the parameterless static method <paramref name="method"/> of the type named <paramref name="type"/>.</summary>
  /// <param name="cs">The C# source.</param>
  /// <param name="type">The name of the type.</param>
  /// <param name="method">The name of the method.</param>
  /// <param name="checks">Whether integer arithmetic is checked, as the project file sets it.</param>
  internal static object? Run(string cs, string type, string method, bool checks = false) {
    var compilation = CSharpCompilation.Create("Converted" + Guid.NewGuid().ToString("N"), [CSharpSyntaxTree.ParseText(cs)], References,
      new(OutputKind.DynamicallyLinkedLibrary, checkOverflow: checks));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, () => string.Join("\n", emitted.Diagnostics) + "\n\n" + cs);
    var context = new System.Runtime.Loader.AssemblyLoadContext(null, isCollectible: true);
    try {
      image.Position = 0;
      return context.LoadFromStream(image).GetTypes().Single(t => t.Name == type).GetMethod(method)!.Invoke(null, null);
    } finally {
      context.Unload();
    }
  }

  /// <summary>Asserts that the C# compiles; on failure the message shows the errors and the code.</summary>
  internal static void AssertCompiles(params string[] sources) => AssertCompiles(false, sources);

  /// <inheritdoc cref="AssertCompiles(string[])"/>
  internal static void AssertCompiles(bool libraryImports, params string[] sources) {
    var errors = Errors(sources, libraryImports);
    Assert.That(errors, Is.Empty, () => string.Join("\n", errors) + "\n\n" + string.Join("\n-----\n", sources));
  }

  /// <summary>The LibraryImport generator the SDK runs in every build, from the reference pack beside the running runtime.</summary>
  private static readonly Lazy<AnalyzerFileReference> LibraryImportGenerator = new(() => {
    var packs = Path.GetFullPath("../../../packs/Microsoft.NETCore.App.Ref", Path.GetDirectoryName(typeof(object).Assembly.Location)!);
    var version = Environment.Version;
    var folder = Directory.GetDirectories(packs, version.Major + "." + version.Minor + ".*")
      .Select(d => Path.Combine(d, "analyzers", "dotnet", "cs")).Where(Directory.Exists)
      .OrderByDescending(d => Version.TryParse(Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(d)))), out var v) ? v : new()).First();
    var loader = new PackLoader();
    loader.AddDependencyLocation(Path.Combine(folder, "Microsoft.Interop.SourceGeneration.dll"));
    return new(Path.Combine(folder, "Microsoft.Interop.LibraryImportGenerator.dll"), loader);
  });

  private sealed class PackLoader : IAnalyzerAssemblyLoader {
    // The generator's own helper assembly is not on the probing path of the test host: load it up front.
    public void AddDependencyLocation(string fullPath) => this.LoadFromPath(fullPath);
    public System.Reflection.Assembly LoadFromPath(string fullPath) => System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(fullPath);
  }
}
