using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The charts and diagrams of <c>FrameworkExtensions.System.Windows.Forms</c> (#557): <c>SimpleChart</c>,
/// <c>AdvancedChart</c> and <c>DiagramControl</c> become the toolkit's <c>Chart</c> and <c>DiagramControl</c> before the
/// WinForms conversion runs. A name counts by the type it is bound to, so the same simple name of another library
/// (<c>DataVisualization</c>'s <c>LegendItem</c>, a <c>ChartSeries</c> of the project's own) stays what it is.
/// </summary>
internal static class FrameworkControls {
  /// <summary>The package the controls come from, and the assembly name their declarations are bound under.</summary>
  internal const string SourcePackage = "FrameworkExtensions.System.Windows.Forms";

  internal const string Charting = "Hawkynt.NativeForms.Charting";
  internal const string ChartingCompat = Charting + ".WinForms";
  internal const string Diagrams = "Hawkynt.NativeForms.Diagrams";
  internal const string DiagramsCompat = Diagrams + ".WinForms";

  /// <summary>The namespace of the <c>List&lt;T&gt;</c> methods for the toolkit's collections, in <see cref="WinFormsMapping.CompatPackage"/>.</summary>
  internal const string Lists = WinFormsMapping.CompatNamespace + ".Collections";

  /// <summary>The packages of the toolkit the converted code can need, a longer id before the one it starts with.</summary>
  internal static readonly string[] Packages = [ChartingCompat, DiagramsCompat, Charting, Diagrams];

  private const string Forms = "System.Windows.Forms";
  private const string Resource = "FrameworkExtensions.Charting.api.txt";
  private static readonly string[] Controls = [Forms + ".SimpleChart", Forms + ".Charting.AdvancedChart", Forms + ".Charting.Diagrams.DiagramControl"];

  private static readonly Lazy<string> _api = new(() => {
    using var stream = typeof(FrameworkControls).Assembly.GetManifestResourceStream(Resource) ?? throw new InvalidOperationException($"The embedded declarations '{Resource}' are missing.");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  });

  /// <summary>The original's public API as C# declarations without bodies.</summary>
  internal static string Api => _api.Value;

  /// <summary>The assemblies of the toolkit's charts and diagrams.</summary>
  internal static readonly MetadataReference[] References = [.. new[] {
    typeof(global::Hawkynt.NativeForms.Charting.Chart), typeof(global::Hawkynt.NativeForms.Charting.WinForms.ChartExtensions),
    typeof(global::Hawkynt.NativeForms.Diagrams.DiagramControl), typeof(global::Hawkynt.NativeForms.Diagrams.WinForms.GraphicsDiagramRenderer),
  }.Select(t => (MetadataReference)MetadataReference.CreateFromFile(t.Assembly.Location))];

  /// <summary>What the conversion made of a project's sources.</summary>
  /// <param name="Files">The project's sources.</param>
  /// <param name="Referenced">The sources of the projects it references.</param>
  /// <param name="Declarations">What the converted code names, declared over WinForms types, for the WinForms conversion to bind it against.</param>
  internal sealed record Result(IReadOnlyDictionary<string, string> Files, IReadOnlyCollection<string> Referenced, string Declarations);

  /// <summary>Whether the sources name one of the controls or their namespaces, and take them from the package rather than declare them.</summary>
  internal static bool AreUsed(IReadOnlySet<string> declared, IEnumerable<string> sources)
    => !Controls.Any(declared.Contains)
      && sources.Any(static s => s.Contains("SimpleChart", StringComparison.Ordinal) || s.Contains("Forms.Charting", StringComparison.Ordinal));

  /// <summary>Converts the controls in the sources; everything else stays as it is, to the letter.</summary>
  /// <param name="files">The project's sources by path; only C# is read.</param>
  /// <param name="referenced">The sources of the projects it references.</param>
  /// <param name="platform">.NET's and WinForms' reference assemblies.</param>
  /// <param name="usings">The usings that apply to every file.</param>
  /// <param name="options">How the sources are parsed: with the constants the project defines.</param>
  /// <param name="report">Receives what became of each member.</param>
  /// <param name="token">Cancels the conversion.</param>
  internal static Result Convert(IReadOnlyDictionary<string, string> files, IReadOnlyCollection<string> referenced, IReadOnlyCollection<MetadataReference> platform,
      SyntaxTree usings, CSharpParseOptions options, MigrationReport report, CancellationToken token) {
    var library = Compile(SourcePackage, [CSharpSyntaxTree.ParseText(Api, cancellationToken: token)], platform);
    MetadataReference[] references = [.. platform, library.ToMetadataReference()];

    var others = referenced.Select(text => CSharpSyntaxTree.ParseText(text, cancellationToken: token)).ToArray();
    var projects = Compile(WinFormsConverter.ReferencedProjects, [.. others, usings], references);
    var trees = files.Where(static f => f.Key.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
      .Select(f => CSharpSyntaxTree.ParseText(f.Value, options, f.Key, cancellationToken: token)).ToArray();
    var project = Compile("BeforeFrameworkControls", [.. trees, usings], [.. references, projects.ToMetadataReference()]);

    var converted = new Dictionary<string, string>(files, ProjectImporter.Paths);
    foreach (var (tree, text) in Rewrite(project, trees, report, token))
      converted[tree.FilePath] = text;
    // Their own import reports what became of them.
    var sources = Rewrite(projects, others, new(), token);
    return new(converted, [.. others.Select(tree => sources[tree])], FrameworkControlsStub.Create(library, token));
  }

  private static CSharpCompilation Compile(string name, IEnumerable<SyntaxTree> trees, IEnumerable<MetadataReference> references)
    => CSharpCompilation.Create(name, trees, references, new(OutputKind.DynamicallyLinkedLibrary));

  private static Dictionary<SyntaxTree, string> Rewrite(CSharpCompilation compilation, IReadOnlyList<SyntaxTree> trees, MigrationReport report, CancellationToken token) {
    // Names of the DataVisualization charts are read by their spelling later on: where a project has both, these are written in full.
    var full = trees.Any(t => t.GetText(token).ToString().Contains(WinFormsRewriter.ChartingMarker, StringComparison.Ordinal));
    var c4 = trees.Any(t => t.GetText(token).ToString().Contains("DiagramType.C4", StringComparison.Ordinal));
    var animated = trees.Any(t => t.GetText(token).ToString().Contains("EnableAnimation", StringComparison.Ordinal));
    var rewritten = new List<(SyntaxTree Tree, CompilationUnitSyntax Root, FrameworkControlsRewriter Rewriter)>();
    var used = new HashSet<string>(StringComparer.Ordinal);
    foreach (var tree in trees) {
      token.ThrowIfCancellationRequested();
      var rewriter = new FrameworkControlsRewriter(compilation.GetSemanticModel(tree), report) { FullNames = full, DescribesC4 = c4, Animates = animated };
      rewritten.Add((tree, (CompilationUnitSyntax)rewriter.Visit(tree.GetRoot(token))!, rewriter));
      used.UnionWith(rewriter.Imports);
    }

    var result = new Dictionary<SyntaxTree, string>();
    foreach (var (tree, root, rewriter) in rewritten) {
      var original = tree.GetText(token).ToString();
      var newLine = original.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
      result[tree] = root == tree.GetRoot(token) ? original : rewriter.Finish(root, used, newLine).ToFullString();
    }

    return result;
  }

  /// <summary>Whether the code imports the extension members of <see cref="WinFormsMapping.CompatPackage"/>.</summary>
  internal static bool UsesCompat(string source) => source.Contains("using " + WinFormsMapping.CompatNamespace + ";", StringComparison.Ordinal) || source.Contains("using " + Lists + ";", StringComparison.Ordinal);

  /// <summary>The packages of the toolkit the compiled code names, but not what stays under <c>#if</c>.</summary>
  internal static List<string> PackagesUsed(IEnumerable<string> sources) {
    var used = new HashSet<string>(StringComparer.Ordinal);
    foreach (var source in sources)
      if (Packages.Any(p => source.Contains(p, StringComparison.Ordinal)))
        foreach (var node in CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes())
          if (node is UsingDirectiveSyntax { Name: { } import })
            Add(import.ToString());
          else if (node is QualifiedNameSyntax { Parent: not (QualifiedNameSyntax or UsingDirectiveSyntax) } or MemberAccessExpressionSyntax { Parent: not MemberAccessExpressionSyntax })
            Add(node.ToString());
    return [.. Packages.Where(used.Contains)];

    void Add(string name) {
      name = name.Replace("global::", "", StringComparison.Ordinal);
      foreach (var package in Packages)
        if (name.StartsWith(package, StringComparison.Ordinal) && (name.Length == package.Length || name[package.Length] is '.' or '(' or '[')) {
          used.Add(package);
          return;
        }
    }
  }
}
