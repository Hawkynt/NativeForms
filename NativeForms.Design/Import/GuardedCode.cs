using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>One statement a conversion kept under <c>#if WINFORMS_ORIGINAL</c>, and what it fails on.</summary>
/// <param name="File">The converted file.</param>
/// <param name="Line">The one-based line of the guarded statement in the converted file.</param>
/// <param name="Symbols">
/// What the statement uses that the toolkit lacks, each as <c>Type.Member</c> (the toolkit type the receiver
/// has, so a user's form reads as <c>Form</c>) or as a bare type name the toolkit does not have.
/// </param>
/// <param name="IsGuarded">
/// Whether the statement is under the guard; <see langword="false"/> for an error the conversion left in live code,
/// which the project's own build reports.
/// </param>
internal sealed record GuardedStatement(string File, int Line, IReadOnlyList<string> Symbols, bool IsGuarded = true);

/// <summary>
/// Measures converted code (#471): compiles it with <c>WINFORMS_ORIGINAL</c> defined, so the guarded statements
/// are back in, against the toolkit and the compatibility package, and names the symbol every error inside a
/// guarded region fails on. What a conversion guards is what the importer cannot translate yet.
/// </summary>
internal static class GuardedCode {
  private const string ToolkitAssembly = "Hawkynt.NativeForms";

  /// <summary>The guarded statements of the converted files, in file and line order.</summary>
  public static IReadOnlyList<GuardedStatement> Find(IReadOnlyDictionary<string, string> files, CancellationToken token = default) {
    ArgumentNullException.ThrowIfNull(files);
    var options = CSharpParseOptions.Default.WithPreprocessorSymbols(WinFormsFallbacks.OriginalSymbol);
    var trees = files.OrderBy(f => f.Key, StringComparer.Ordinal)
      .Select(f => CSharpSyntaxTree.ParseText(f.Value, options, f.Key, cancellationToken: token)).ToArray();
    var compilation = CSharpCompilation.Create("Guarded", trees,
      [.. WinFormsConverter.Platform.Value, ImportDiagnostics.Toolkit, ImportDiagnostics.Compat], new(OutputKind.DynamicallyLinkedLibrary));
    var errors = compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.IsInSource)
      .ToLookup(d => d.Location.SourceTree!);

    var found = new List<GuardedStatement>();
    foreach (var tree in trees) {
      var root = tree.GetCompilationUnitRoot(token);
      var model = compilation.GetSemanticModel(tree);
      var regions = Regions(root).ToList();
      foreach (var region in regions) {
        var symbols = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var error in errors[tree].Where(e => region.Contains(e.Location.SourceSpan)))
          symbols.Add(Symbol(model, root.FindNode(error.Location.SourceSpan, getInnermostNodeForTie: true)) ?? $"({error.Id})");

        // A region without errors guards code that compiles now: the toolkit caught up since the conversion ran.
        if (symbols.Count > 0)
          found.Add(new(tree.FilePath, tree.GetLineSpan(region).StartLinePosition.Line + 1, [.. symbols]));
      }

      // Errors in live code, by statement. The design assembly has no backend references, as in ImportDiagnostics.
      foreach (var statement in errors[tree].Where(e => !regions.Any(r => r.Contains(e.Location.SourceSpan)))
                 .Where(e => !(e.Id == "CS0234" && e.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Contains("Hawkynt.NativeForms.Backends", StringComparison.Ordinal)))
                 .GroupBy(e => tree.GetLineSpan(e.Location.SourceSpan).StartLinePosition.Line + 1))
        found.Add(new(tree.FilePath, statement.Key,
          [.. statement.Select(e => Symbol(model, root.FindNode(e.Location.SourceSpan, getInnermostNodeForTie: true)) ?? $"({e.Id})").Distinct().Order(StringComparer.Ordinal)], IsGuarded: false));
    }

    return found;
  }

  /// <summary>How many statements use each symbol, as <c>guarded Type.Member</c> or <c>broken Type.Member</c>.</summary>
  public static SortedDictionary<string, int> Count(IEnumerable<GuardedStatement> statements) {
    var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
    foreach (var statement in statements)
      foreach (var symbol in statement.Symbols) {
        var key = (statement.IsGuarded ? "guarded " : "broken ") + symbol;
        counts[key] = counts.GetValueOrDefault(key) + 1;
      }
    return counts;
  }

  /// <summary>The spans between each <c>#if WINFORMS_ORIGINAL</c> and its <c>#endif</c>.</summary>
  private static IEnumerable<Microsoft.CodeAnalysis.Text.TextSpan> Regions(CompilationUnitSyntax root) {
    foreach (var directive in root.DescendantTrivia(descendIntoTrivia: true).Select(t => t.GetStructure()).OfType<IfDirectiveTriviaSyntax>()) {
      if (directive.Condition is not IdentifierNameSyntax { Identifier.ValueText: WinFormsFallbacks.OriginalSymbol })
        continue;
      if (directive.GetRelatedDirectives().LastOrDefault() is EndIfDirectiveTriviaSyntax end)
        yield return Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(directive.FullSpan.End, end.FullSpan.Start);
    }
  }

  /// <summary>The symbol an error at <paramref name="node"/> fails on, or <see langword="null"/>.</summary>
  private static string? Symbol(SemanticModel model, SyntaxNode node) {
    // The innermost member access whose name is, or contains, the failing node.
    foreach (var candidate in node.AncestorsAndSelf()) {
      switch (candidate) {
        case MemberAccessExpressionSyntax access when access.Name.Span.IntersectsWith(node.Span) || node == access:
          return $"{Receiver(model, access.Expression) ?? DesignValue.LastIdentifier(access.Expression)}.{access.Name.Identifier.ValueText}";
        case IdentifierNameSyntax identifier when identifier.Parent is MemberAccessExpressionSyntax parent && parent.Name == identifier:
          continue;
        case IdentifierNameSyntax identifier: {
          // An implicit this member (ModifierKeys) or a type the toolkit does not have (Screen).
          var info = model.GetSymbolInfo(identifier);
          if (info.Symbol is null && info.CandidateSymbols.IsEmpty && model.GetEnclosingSymbol(identifier.SpanStart)?.ContainingType is { } type
              && Toolkit(type) is { } owner && identifier.Parent is not QualifiedNameSyntax && !IsTypePosition(identifier))
            return $"{owner}.{identifier.Identifier.ValueText}";
          return identifier.Identifier.ValueText;
        }
        case QualifiedNameSyntax qualified:
          return qualified.Right.Identifier.ValueText;
        case StatementSyntax:
          return null;
      }
    }

    return null;
  }

  private static bool IsTypePosition(IdentifierNameSyntax identifier) => identifier.Parent switch {
    VariableDeclarationSyntax or ObjectCreationExpressionSyntax or CastExpressionSyntax or TypeArgumentListSyntax or ArrayTypeSyntax => true,
    MemberAccessExpressionSyntax access => access.Expression == identifier,
    _ => false,
  };

  /// <summary>The receiver's nearest toolkit type, by simple name; a type name written as the receiver counts as itself.</summary>
  private static string? Receiver(SemanticModel model, ExpressionSyntax expression) {
    var type = model.GetSymbolInfo(expression).Symbol as ITypeSymbol ?? model.GetTypeInfo(expression).Type;
    if (type is null or { TypeKind: TypeKind.Error })
      return null;
    return Toolkit(type) ?? type.Name;
  }

  private static string? Toolkit(ITypeSymbol type) {
    for (var t = type; t is not null; t = t.BaseType)
      if (t.ContainingAssembly?.Name == ToolkitAssembly)
        return t.Name;
    return null;
  }
}
