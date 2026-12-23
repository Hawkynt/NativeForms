using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Check the rewritten sources against the toolkit. Only isolate a failing operation we can attribute
/// to the toolkit. Unresolved project and package references need a real build and must not cost code.
/// </summary>
internal static class ImportDiagnostics {
  internal static readonly MetadataReference Toolkit = MetadataReference.CreateFromFile(typeof(Control).Assembly.Location);
  internal static readonly MetadataReference Compat = MetadataReference.CreateFromFile(typeof(WinForms.ControlCompat).Assembly.Location);
  private static readonly MetadataReference ChartingReference = MetadataReference.CreateFromFile(typeof(Charting.Chart).Assembly.Location);

  /// <param name="unparsedBefore">The files whose original text already had syntax errors; for any other file, a syntax error is the converter's fault.</param>
  /// <param name="referenced">The converted sources of the projects this one references.</param>
  internal static void Check(Dictionary<string, string> files, MetadataReference[] platform, MigrationReport report, CancellationToken token,
      IReadOnlySet<string>? unparsedBefore = null, IReadOnlyCollection<string>? referenced = null) {
    MetadataReference[] references = [.. platform, Toolkit, Compat, ChartingReference];
    // The converted projects this one references, so their types are not taken for missing ones.
    if (referenced is { Count: > 0 })
      references = [.. references, CSharpCompilation.Create(WinFormsConverter.ReferencedProjects,
        referenced.Select(code => CSharpSyntaxTree.ParseText(code, cancellationToken: token)), references,
        new(OutputKind.DynamicallyLinkedLibrary)).ToMetadataReference()];
    var compilation = CSharpCompilation.Create("AfterImport",
      files.Select(p => CSharpSyntaxTree.ParseText(p.Value, path: p.Key, cancellationToken: token)),
      references, new(OutputKind.DynamicallyLinkedLibrary));
    for (var pass = 0; pass < 4; ++pass) {
      token.ThrowIfCancellationRequested();
      var changed = false;
      var errors = compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.IsInSource)
        .GroupBy(d => d.Location.SourceTree!).ToArray();
      foreach (var group in errors) {
        var tree = group.Key;
        var root = tree.GetCompilationUnitRoot(token);
        var model = compilation.GetSemanticModel(tree);
        var text = tree.GetText(token);
        var guards = new Dictionary<StatementSyntax, Diagnostic>();
        foreach (var error in group) {
          var node = root.FindNode(error.Location.SourceSpan, getInnermostNodeForTie: true);
          if (node.AncestorsAndSelf().OfType<StatementSyntax>()
              .FirstOrDefault(s => s.Parent is BlockSyntax && s is ExpressionStatementSyntax or IfStatementSyntax) is not { } statement)
            continue;
          if (!NativeMemberFailure(model, node, error.Id))
            continue;

          guards.TryAdd(statement, error);
        }

        if (guards.Count == 0)
          continue;
        var changes = new List<TextChange>();
        var newLine = files[tree.FilePath].Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        foreach (var (statement, error) in guards.OrderBy(g => g.Key.SpanStart)) {
          if (statement.Ancestors().OfType<StatementSyntax>().Any(guards.ContainsKey))
            continue;
          var original = statement.ToString();
          changes.Add(new(statement.Span, $"{newLine}#if {WinFormsFallbacks.OriginalSymbol}{newLine}{original}{newLine}#endif{newLine}"));
          report.Add(new(tree.FilePath, statement.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
            error.Id, MigrationOutcome.NeedsAttention,
            $"{error.GetMessage(System.Globalization.CultureInfo.InvariantCulture)} Original statement kept under #if {WinFormsFallbacks.OriginalSymbol}.") {
              Original = original,
            });
        }
        var result = text.WithChanges(changes);
        files[tree.FilePath] = result.ToString();
        compilation = compilation.ReplaceSyntaxTree(tree, tree.WithChangedText(result));
        changed = true;
      }
      if (!changed)
        break;
    }

    var syntaxErrors = new Dictionary<SyntaxTree, HashSet<Diagnostic>>();
    foreach (var error in compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.IsInSource)) {
      var line = error.Location.GetLineSpan();
      var message = error.GetMessage(System.Globalization.CultureInfo.InvariantCulture);
      // The design assembly deliberately has no references to platform backends. The real project
      // build checks those and the packages and project references unavailable to this preview.
      if (error.Id == "CS0234" && message.Contains("Hawkynt.NativeForms.Backends", StringComparison.Ordinal))
        continue;
      // A file that parsed before the import and does not after it was broken by a rewrite or a guard (#587).
      var tree = error.Location.SourceTree!;
      if (!syntaxErrors.TryGetValue(tree, out var syntax))
        syntaxErrors[tree] = syntax = [.. tree.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error)];
      var fault = unparsedBefore?.Contains(line.Path) != true && syntax.Contains(error);
      report.Add(new(line.Path, line.StartLinePosition.Line + 1, error.Id, MigrationOutcome.NeedsAttention,
        (fault ? "The converter left code that does not parse; this is a converter fault, please report it with the original file. " : "Check after restoring the project. ") + message));
    }
  }

  private static bool NativeMemberFailure(SemanticModel model, SyntaxNode node, string id) {
    if (id == "CS0103" && node.Parent is AssignmentExpressionSyntax add && add.IsKind(SyntaxKind.AddAssignmentExpression)
        && model.GetSymbolInfo(add.Left).Symbol is IEventSymbol { ContainingAssembly.Name: "Hawkynt.NativeForms" or "Hawkynt.NativeForms.Charting" })
      return true;
    if (id is not ("CS1061" or "CS0117" or "CS0200" or "CS0122" or "CS1501" or "CS1503" or "CS0029" or "CS0123" or "CS0079" or "CS1656" or "CS0021"))
      return false;
    foreach (var access in node.AncestorsAndSelf().OfType<MemberAccessExpressionSyntax>()) {
      var type = model.GetTypeInfo(access.Expression).Type as INamedTypeSymbol;
      for (; type is not null; type = type.BaseType)
        if (type.ContainingAssembly?.Name is "Hawkynt.NativeForms" or "Hawkynt.NativeForms.Charting")
          return true;
    }
    return false;
  }
}
