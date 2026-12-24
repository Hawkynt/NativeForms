using Hawkynt.NativeForms.Design.VisualBasic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Converts VB sources in memory the way an import does, and compiles the result against WinForms.</summary>
internal static class VbTestConverter {
  internal static readonly string[] DefaultImports = [
    "Microsoft.VisualBasic", "System", "System.Collections", "System.Collections.Generic", "System.Diagnostics", "System.Linq", "System.Drawing", "System.Windows.Forms",
  ];

  /// <summary>Converts the files (path to VB source) of one project; the result maps each <c>.vb</c> path to its C#.</summary>
  internal static (Dictionary<string, string> Files, MigrationReport Report) ConvertProject(IReadOnlyDictionary<string, string> files, VbOptions? options = null,
      string rootNamespace = "App", IReadOnlyList<string>? imports = null, IReadOnlyDictionary<string, object?>? constants = null, bool repair = true) {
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
      output = VbSemanticRepair.Repair(output, ([], []), report, "", CancellationToken.None);
    return (model.Files.ToDictionary(f => f.Path, f => output[Path.ChangeExtension(f.Path, ".cs")]), report);
  }

  internal static (string CSharp, MigrationReport Report) Convert(string vb, VbOptions? options = null, bool repair = true) {
    var (files, report) = ConvertProject(new Dictionary<string, string> { ["Test.vb"] = vb }, options, repair: repair);
    return (files["Test.vb"], report);
  }

  /// <summary>The compiler errors of C# sources compiled together as a WinForms application library.</summary>
  internal static List<string> Errors(IEnumerable<string> sources) {
    var trees = sources.Select((s, i) => CSharpSyntaxTree.ParseText(s, path: "File" + i + ".cs")).ToList();
    var compilation = CSharpCompilation.Create("Converted", trees, WinFormsConverter.DesktopReferences(), new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
    return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
  }

  /// <summary>Asserts that the C# compiles; on failure the message shows the errors and the code.</summary>
  internal static void AssertCompiles(params string[] sources) {
    var errors = Errors(sources);
    Assert.That(errors, Is.Empty, () => string.Join("\n", errors) + "\n\n" + string.Join("\n-----\n", sources));
  }
}
