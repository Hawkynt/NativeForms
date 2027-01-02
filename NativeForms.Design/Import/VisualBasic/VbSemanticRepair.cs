using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// Completes the converted C# with the C# semantic model where VB's meaning depends on types the VB syntax does not
/// show: the <c>__Vb.*</c> placeholders of <see cref="VbConverter"/>, calls that are element accesses, method calls
/// written without parentheses, names spelled in another case, and the implicit conversions VB makes and C# does not,
/// with VB's rules (rounding to even, string parsing). It compiles the files, fixes what the errors point at, and
/// repeats until nothing changes.
/// </summary>
internal static partial class VbSemanticRepair {
  private const string CompilerServices = "Microsoft.VisualBasic.CompilerServices";
  internal const string LateBoundNamespace = "Hawkynt.NativeForms.WinForms.VisualBasic";
  private const int Rounds = 12;
  private const int LateRounds = 10;

  /// <summary>The assembly the converted sources of the projects a project references are checked as.</summary>
  private const string ReferencedProjects = "ReferencedProjects";

  private static readonly CSharpParseOptions Parse = new(LanguageVersion.Latest);

  internal static Dictionary<string, string> Repair(IReadOnlyDictionary<string, string> files, (IReadOnlyList<MetadataReference> Metadata, IReadOnlyList<string> Sources) references,
      MigrationReport report, string root, CancellationToken token, IReadOnlyDictionary<string, IReadOnlyList<string>>? imports = null, bool library = false, bool checks = true, bool wraps = false,
      List<OpenCall>? open = null) {
    var current = new Dictionary<string, string>(files, ProjectImporter.Paths);
    var metadata = WinFormsConverter.DesktopReferences().Append(ImportDiagnostics.Compat).Concat(references.Metadata).ToList();
    if (references.Sources.Count > 0)
      metadata.Add(CSharpCompilation.Create(ReferencedProjects, references.Sources.Select(s => CSharpSyntaxTree.ParseText(s, Parse, cancellationToken: token)),
        metadata, new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true)).ToMetadataReference());

    // Code an #if switches off is no code to the compiler; it is completed with every symbol the files ask for.
    var symbols = current.Values.SelectMany(t => CSharpSyntaxTree.ParseText(t, Parse, cancellationToken: token).GetRoot(token).DescendantTrivia(descendIntoTrivia: true))
      .Where(t => t.IsKind(SyntaxKind.IfDirectiveTrivia) || t.IsKind(SyntaxKind.ElifDirectiveTrivia)).SelectMany(t => t.GetStructure()!.DescendantTokens())
      .Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).Distinct().ToList();
    var reasons = new Dictionary<string, string>(StringComparer.Ordinal);
    var entries = new List<LateEntry>();
    // The usings such code needs, which the rest of its file may not.
    var needed = new HashSet<(string File, string Using)>();
    if (symbols.Count > 0 && Complete(current, metadata, Parse.WithPreprocessorSymbols(symbols), null, report, root, imports, library, checks, wraps, reasons, entries, token).Compilation is { } whole)
      foreach (var tree in whole.SyntaxTrees.Where(t => t.GetRoot(token).ContainsDirectives)) {
        var unused = Unused(whole, tree, token).Select(s => Directive(tree, s)).ToHashSet(StringComparer.Ordinal);
        needed.UnionWith(tree.GetCompilationUnitRoot(token).Usings.Select(u => u.ToString().Trim()).Where(u => !unused.Contains(u)).Select(u => (tree.FilePath, u)));
      }
    var (compilation, diagnostics) = Complete(current, metadata, Parse, needed, report, root, imports, library, checks, wraps, reasons, entries, token);
    if (compilation is not null)
      ReportLateBinding(compilation, diagnostics, reasons, report, root, token);
    foreach (var (path, text) in current.Where(f => f.Value.Contains(VbArithmetic.LateMark, StringComparison.Ordinal)).ToList())
      current[path] = text.Replace(VbArithmetic.LateMark, "", StringComparison.Ordinal);
    foreach (var entry in entries) {
      var (_, moved) = LineMatch.Map(Lines(entry.Text.Replace(VbArithmetic.LateMark, "", StringComparison.Ordinal)), Lines(current[entry.Path]));
      report.Add(new(root.Length > 0 ? Path.GetRelativePath(root, entry.Path) : entry.Path, moved[entry.Line] + 1, entry.Item, MigrationOutcome.Adjusted, entry.Detail));
      if (entry.Open is { } call)
        open?.Add(call with { Line = moved[entry.Line] + 1 });
    }
    return current;
  }

  private static (CSharpCompilation? Compilation, Dictionary<SyntaxTree, List<Diagnostic>> Diagnostics) Complete(Dictionary<string, string> current, List<MetadataReference> metadata, CSharpParseOptions options,
      HashSet<(string File, string Using)>? needed, MigrationReport report, string root, IReadOnlyDictionary<string, IReadOnlyList<string>>? imports, bool library, bool checks, bool wraps, Dictionary<string, string> reasons, List<LateEntry> entries, CancellationToken token) {
    var force = false;
    var late = 0;
    var computed = 0;
    CSharpCompilation? compilation = null;
    Dictionary<SyntaxTree, List<Diagnostic>> diagnostics = [];
    for (var round = 0; round < Rounds; ++round) {
      token.ThrowIfCancellationRequested();
      var last = round == Rounds - 1;
      var trees = current.Select(f => CSharpSyntaxTree.ParseText(f.Value, options, f.Key, cancellationToken: token)).ToList();
      compilation = CSharpCompilation.Create("VisualBasicImport", trees, metadata, new(OutputKind.WindowsApplication, allowUnsafe: true));
      diagnostics = compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.SourceTree is not null && !ImportDiagnostics.ImplementedByGenerator(d, token))
        .GroupBy(d => d.Location.SourceTree!).ToDictionary(g => g.Key, g => g.ToList());
      if (RenameNamesakes(current, compilation, diagnostics, report, root, token))
        continue;
      var changed = false;
      foreach (var tree in trees) {
        var fixer = new Fixer(compilation.GetSemanticModel(tree), tree, imports?.GetValueOrDefault(tree.FilePath) ?? [], token, wraps);
        fixer.Placeholders(force: force || last || round >= 6);
        fixer.RedundantConversions(computed > 0);
        fixer.LateComparisons();
        fixer.Queries();
        foreach (var diagnostic in diagnostics.GetValueOrDefault(tree, []))
          fixer.Fix(diagnostic);
        if (fixer.Apply() is { } text) {
          current[tree.FilePath] = text;
          changed = true;
        }
      }
      if (!changed) {
        // Members of an Object are bound when everything around them has its type, and before an operator beside them is guessed.
        if (late++ < LateRounds && BindLateMembers(current, compilation, diagnostics, library, reasons, entries, token)) {
          round = -1;
          continue;
        }
        // Placeholders whose operand types stay unknown get VB's general conversion once nothing else changes.
        if (!force && current.Values.Any(t => t.Contains("__Vb.", StringComparison.Ordinal))) {
          force = true;
          continue;
        }
        // Every operand has its type now.
        if (computed++ == 0 || computed < Rounds && current.Values.Any(t => t.Contains(VbArithmetic.LateMark, StringComparison.Ordinal))) {
          if (Compute(current, compilation, checks, wraps, token)) {
            round = -1;
            continue;
          }
        }
        if (needed is not null)
          RemoveUnusedUsings(current, compilation, diagnostics, needed, token);
        break;
      }
    }
    return (compilation, diagnostics);
  }

  /// <summary>Gives arithmetic on small integers its Visual Basic type.</summary>
  /// <returns>Whether a file changed.</returns>
  private static bool Compute(Dictionary<string, string> files, CSharpCompilation compilation, bool checks, bool wraps, CancellationToken token) {
    var changed = false;
    foreach (var tree in compilation.SyntaxTrees) {
      var root = tree.GetRoot(token);
      var arithmetic = new VbArithmetic(compilation.GetSemanticModel(tree), checks, wraps, token);
      var text = arithmetic.Visit(root)!.ToFullString().Replace(VbArithmetic.LateMark, "", StringComparison.Ordinal);
      if (text == files[tree.FilePath])
        continue;
      var usings = ((CompilationUnitSyntax)root).Usings;
      foreach (var needed in arithmetic.Usings.Where(ns => !usings.Any(u => u.Name?.ToString() == ns && u.Alias is null && u.StaticKeyword.IsKind(SyntaxKind.None))))
        text = text.Insert(usings.FirstOrDefault()?.SpanStart ?? 0, "using " + needed + ";\r\n");
      files[tree.FilePath] = text;
      changed = true;
    }
    return changed;
  }

  /// <summary>What a member named like its type gets after its name.</summary>
  private const string NamesakeSuffix = "Member";

  /// <summary>
  /// A member named like its type, which Visual Basic allows and C# keeps for the constructor, gets <c>Member</c> after
  /// its name wherever the project names it.
  /// </summary>
  private static bool RenameNamesakes(Dictionary<string, string> files, CSharpCompilation compilation, Dictionary<SyntaxTree, List<Diagnostic>> diagnostics, MigrationReport report, string root, CancellationToken token) {
    var renamed = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);
    foreach (var (tree, errors) in diagnostics)
      foreach (var error in errors.Where(e => e.Id == "CS0542")) {
        var declaration = tree.GetRoot(token).FindToken(error.Location.SourceSpan.Start).Parent;
        if (declaration?.FirstAncestorOrSelf<SyntaxNode>(n => n is MemberDeclarationSyntax or VariableDeclaratorSyntax) is not { } node
            || compilation.GetSemanticModel(tree).GetDeclaredSymbol(node, token) is not { ContainingType: { } type } member)
          continue;
        var name = member.Name + NamesakeSuffix;
        while (type.GetMembers(name).Length > 0)
          name += "_";
        if (renamed.TryAdd(member, name))
          report.Add(new(root.Length > 0 ? Path.GetRelativePath(root, tree.FilePath) : tree.FilePath, error.Location.GetLineSpan().StartLinePosition.Line + 1, type.Name + "." + member.Name, MigrationOutcome.Adjusted,
            $"C# keeps the name of a type for its constructors; the member became '{name}'."));
      }
    if (renamed.Count == 0)
      return false;
    var spellings = renamed.Keys.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
    var edited = false;
    foreach (var tree in compilation.SyntaxTrees) {
      var changes = new List<TextChange>();
      SemanticModel? model = null;
      foreach (var identifier in tree.GetRoot(token).DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken) && spellings.Contains(t.ValueText) && t.Parent is not (BaseTypeDeclarationSyntax or ConstructorDeclarationSyntax))) {
        model ??= compilation.GetSemanticModel(tree);
        var info = model.GetSymbolInfo(identifier.Parent!, token);
        var symbol = model.GetDeclaredSymbol(identifier.Parent!, token) ?? info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
        if (symbol is not null && renamed.TryGetValue(symbol.OriginalDefinition, out var name))
          changes.Add(new(identifier.Span, name));
      }
      if (changes.Count == 0)
        continue;
      files[tree.FilePath] = tree.GetText(token).WithChanges(changes).ToString();
      edited = true;
    }
    return edited;
  }

  /// <summary>
  /// Members called on <c>Object</c>: VB binds them at run time under <c>Option Strict Off</c>, C# does not compile
  /// them. Each is reported where it stays; the import's own diagnostics then keep the statement aside. A comparison of
  /// an <c>Object</c> works as before, but is reported too: a cast makes it cheaper and clearer.
  /// </summary>
  private static void ReportLateBinding(CSharpCompilation compilation, Dictionary<SyntaxTree, List<Diagnostic>> diagnostics, Dictionary<string, string> reasons, MigrationReport report, string root, CancellationToken token) {
    foreach (var tree in compilation.SyntaxTrees.Where(t => t.GetCompilationUnitRoot(token).Usings.Any(u => u.Name?.ToString() == LateBoundNamespace)))
      foreach (var line in tree.GetRoot(token).DescendantNodes().OfType<InvocationExpressionSyntax>()
                 .Where(c => IsLateBound(c) && !c.Ancestors().Any(IsLateBound))
                 .GroupBy(c => c.GetLocation().GetLineSpan().StartLinePosition.Line))
        report.Add(new(root.Length > 0 ? Path.GetRelativePath(root, tree.FilePath) : tree.FilePath, line.Key + 1, "Late binding: " + string.Join(", ", line), MigrationOutcome.Adjusted,
          "An Object is compared, computed with or indexed by the type it has at run time, as in Visual Basic, through the compatibility package. Cast it to its type to use a C# operator."));
    // LateBound.Text only writes a value and Missing throws; there is nothing to clarify.
    static bool IsLateBound(SyntaxNode node) => node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "LateBound" }, Name.Identifier.ValueText: not ("Text" or "Missing") } };
    foreach (var (tree, errors) in diagnostics)
      foreach (var (error, access) in errors.Select(e => (e, LateAccess(tree, e, compilation, token))).DistinctBy(e => e.Item2))
        if (access is not null)
          report.Add(new(root.Length > 0 ? Path.GetRelativePath(root, tree.FilePath) : tree.FilePath, error.Location.GetLineSpan().StartLinePosition.Line + 1,
            "Late binding: " + (access is MemberBindingExpressionSyntax ? LateReceiver(access) + "?" : "") + access, MigrationOutcome.NeedsAttention,
            $"'{LateMember(access)}' is called on an Object; Visual Basic binds it at run time, C# needs the type. "
            + reasons.GetValueOrDefault(tree.FilePath + "|" + access, "Cast the object to the type that declares it.")));
  }

  private static List<TextSpan> Unused(CSharpCompilation compilation, SyntaxTree tree, CancellationToken token)
    => compilation.GetSemanticModel(tree).GetDiagnostics(cancellationToken: token).Where(d => d.Id == "CS8019").Select(d => d.Location.SourceSpan).ToList();

  private static string Directive(SyntaxTree tree, TextSpan span) => tree.GetText().ToString(span).Trim();

  /// <summary>Drops the project-wide imports a file does not use; VB imports them into every file, C# needs them written.</summary>
  private static void RemoveUnusedUsings(Dictionary<string, string> files, CSharpCompilation compilation, Dictionary<SyntaxTree, List<Diagnostic>> errors, HashSet<(string File, string Using)> needed, CancellationToken token) {
    foreach (var tree in compilation.SyntaxTrees) {
      if (errors.ContainsKey(tree))
        continue;
      var unused = Unused(compilation, tree, token).Where(s => !needed.Contains((tree.FilePath, Directive(tree, s)))).ToList();
      if (unused.Count == 0)
        continue;
      var root = tree.GetRoot(token);
      var directives = root.DescendantNodes().OfType<UsingDirectiveSyntax>().Where(u => unused.Any(s => s.Contains(u.Span) || u.Span.Contains(s))).ToList();
      if (directives.Count > 0)
        files[tree.FilePath] = root.RemoveNodes(directives, SyntaxRemoveOptions.KeepNoTrivia | SyntaxRemoveOptions.KeepLeadingTrivia)!.ToFullString();
    }
  }

  /// <summary>The compatibility package's <c>LateBound</c> method for a C# comparison operator.</summary>
  internal static string LateBoundName(string op) => op switch {
    "==" => "Equal", "!=" => "NotEqual", "<" => "Less", "<=" => "LessOrEqual", ">" => "Greater", _ => "GreaterOrEqual",
  };

  private sealed partial class Fixer(SemanticModel model, SyntaxTree tree, IReadOnlyList<string> imports, CancellationToken token, bool wraps = false) {
    private readonly CompilationUnitSyntax _root = (CompilationUnitSyntax)tree.GetRoot(token);
    private readonly List<TextChange> _changes = [];
    private readonly HashSet<string> _usings = new(StringComparer.Ordinal);

    internal string? Apply() {
      // One insertion: a second one at the same place would count as overlapping.
      var missing = _usings.Where(ns => !_root.Usings.Any(u => u.Name?.ToString() == ns && u.Alias is null && u.StaticKeyword.IsKind(SyntaxKind.None))).Order(StringComparer.Ordinal).ToList();
      var at = _root.Usings.FirstOrDefault()?.SpanStart ?? _root.Members.FirstOrDefault()?.SpanStart ?? 0;
      if (missing.Count > 0 && !this.Overlaps(new(at, 0)))
        _changes.Add(new(new(at, 0), string.Concat(missing.Select(ns => "using " + ns + ";\r\n"))));
      if (_changes.Count == 0)
        return null;
      return tree.GetText(token).WithChanges(_changes.OrderBy(c => c.Span.Start).ThenBy(c => c.Span.Length)).ToString();
    }

    private bool Overlaps(TextSpan span) => _changes.Any(c => c.Span.OverlapsWith(span)
      || span.Length == 0 && (c.Span.Start < span.Start && span.Start < c.Span.End || c.Span.Length == 0 && c.Span.Start == span.Start)
      || c.Span.Length == 0 && span.Start < c.Span.Start && c.Span.Start < span.End);

    private bool Replace(SyntaxNode node, string text) => this.Replace(node.Span, text);

    private bool Replace(TextSpan span, string text) {
      if (this.Overlaps(span))
        return false;
      _changes.Add(new(span, text));
      return true;
    }

    private static readonly string[] _comparisons = ["==", "!=", "<", "<=", ">", ">="];

    /// <summary>Whether a value is a <c>Char</c> or <c>Char?</c>.</summary>
    private bool IsCharacter(ExpressionSyntax value) => model.GetTypeInfo(value, token).Type is { } type
      && (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [{ } underlying] } ? underlying : type).SpecialType == SpecialType.System_Char;

    private static bool IsObject(ITypeSymbol? type) => type?.SpecialType == SpecialType.System_Object;

    /// <summary>A comparison under <c>Option Compare Text</c>, once the types of its operands are known.</summary>
    private string CompareText(string op, List<ExpressionSyntax> args, List<ITypeSymbol?> types) {
      if (types.Any(IsObject))
        return this.LateBound(op, args[0], args[1] + ", true");
      if (types.All(t => t?.SpecialType != SpecialType.System_String))
        return Operand(args[0]) + " " + op + " " + Operand(args[1]);
      _usings.Add("System");
      var texts = args.Zip(types, (a, t) => t?.SpecialType == SpecialType.System_Char ? Operand(a) + ".ToString()" : a.ToString()).ToList();
      var operands = "(" + texts[0] + ", " + texts[1] + ", StringComparison.CurrentCultureIgnoreCase)";
      return op switch { "==" => "string.Equals" + operands, "!=" => "!string.Equals" + operands, _ => "string.Compare" + operands + " " + op + " 0" };
    }

    private string LateBound(string op, object left, object right) {
      _usings.Add(LateBoundNamespace);
      return "LateBound." + LateBoundName(op) + "(" + Bare(left) + ", " + Bare(right) + ")";
    }

    /// <summary>
    /// Comparisons with an <c>Object</c>, which Visual Basic makes at run time by the values' types: C# compares the
    /// references, or nothing at all. What <c>Is</c> compares is written as <c>ReferenceEquals</c> or <c>is</c>.
    /// </summary>
    internal void LateComparisons() {
      foreach (var node in _root.DescendantNodes())
        if (node is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression or (int)SyntaxKind.LessThanExpression
              or (int)SyntaxKind.LessThanOrEqualExpression or (int)SyntaxKind.GreaterThanExpression or (int)SyntaxKind.GreaterThanOrEqualExpression } binary)
          this.LateComparison(binary);
        else if (node is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } sum && this.IsCharacter(sum.Left) && this.IsCharacter(sum.Right))
          // Two Char make a String in Visual Basic, the sum of their codes in C#.
          this.Replace(sum.Left, Operand(sum.Left) + ".ToString()");
        else if (node is BinaryExpressionSyntax arithmetic && LateName(arithmetic.OperatorToken.Text) is not null)
          this.LateOperands(arithmetic);
        else if (node is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression or (int)SyntaxKind.BitwiseNotExpression or (int)SyntaxKind.LogicalNotExpression } unary && IsObject(model.GetTypeInfo(unary.Operand, token).Type))
          this.Replace(unary, this.LateUnary(unary.OperatorToken.Text == "-" ? "Negate" : "Not", unary.Operand));
        else if (node is SwitchStatementSyntax { Expression: var selector } && this.IsUncalledMethod(selector))
          this.Replace(selector, selector + "()");
        else if (node is VariableDeclarationSyntax { Type.IsVar: true, Variables: [{ Initializer.Value: { } value }] } && this.IsUncalledMethod(value))
          // C# would infer a delegate; the selector of a Select Case is held in such a variable.
          this.Replace(value, value + "()");
        else if (node is SwitchStatementSyntax select && IsObject(model.GetTypeInfo(select.Expression, token).Type))
          this.LateSwitch(select);
    }

    private void LateComparison(BinaryExpressionSyntax binary) {
      var left = model.GetTypeInfo(binary.Left, token).Type;
      var right = model.GetTypeInfo(binary.Right, token).Type;
      if (!IsObject(left) && !IsObject(right) || left is IErrorTypeSymbol || right is IErrorTypeSymbol || !IsValue(binary.Left, left) || !IsValue(binary.Right, right) || this.InExpressionTree(binary))
        return;
      var (untyped, other) = IsObject(left) ? (binary.Left, right) : (binary.Right, left);
      // The base library's types with operators are known to the helper; the project's own bring theirs.
      if (other is INamedTypeSymbol { SpecialType: SpecialType.None, TypeKind: TypeKind.Class or TypeKind.Struct } type && HasOperators(type) && !_compared.Contains(type.ToDisplayString()))
        this.Replace(untyped, "(" + type.ToMinimalDisplayString(model, untyped.SpanStart) + ")" + Operand(untyped));
      else
        this.Replace(binary, this.LateBound(binary.OperatorToken.Text, binary.Left, binary.Right));
    }

    private static readonly string[] _compared = [
      "System.TimeSpan", "System.DateTimeOffset", "System.Guid", "System.Type", "System.Drawing.Color", "System.Drawing.Point", "System.Drawing.Size", "System.Drawing.Rectangle",
    ];

    private static bool HasOperators(INamedTypeSymbol type) {
      for (var t = type; t is not null; t = t.BaseType)
        if (t.GetMembers("op_Equality").Length > 0 || t.GetMembers("op_LessThan").Length > 0)
          return type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T;
      return false;
    }

    /// <summary>Whether an operand has a type or is <c>null</c>; a method that is not called yet has neither.</summary>
    private static bool IsValue(ExpressionSyntax operand, ITypeSymbol? type) => type is not null || Unparenthesized(operand).Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression;

    /// <summary>Whether code becomes an expression tree, as a query a database runs: it has no use for a call only this program can make.</summary>
    private bool InExpressionTree(SyntaxNode node) => node.Ancestors().Any(a => a switch {
      LambdaExpressionSyntax lambda => model.GetTypeInfo(lambda, token).ConvertedType is { Name: "Expression" },
      QueryClauseSyntax clause => model.GetQueryClauseInfo(clause, token).OperationInfo.Symbol?.ContainingType.Name == "Queryable",
      OrderingSyntax or SelectOrGroupClauseSyntax => model.GetSymbolInfo(a, token).Symbol?.ContainingType.Name == "Queryable",
      _ => false,
    });

    /// <summary>A C# <c>switch</c> tests the type with the value; Visual Basic compares an <c>Object</c> with each case.</summary>
    private void LateSwitch(SwitchStatementSyntax select) => this.CompareCases(select, select.Sections, late: true);

    /// <summary>Writes the labels of sections as comparisons, <c>case var value when value == x:</c>.</summary>
    private void CompareCases(SwitchStatementSyntax select, IEnumerable<SwitchSectionSyntax> sections, bool late) {
      var taken = (select.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault() ?? (SyntaxNode)_root).DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
      if (select.Ancestors().Any(a => a is AccessorDeclarationSyntax { Keyword.RawKind: not (int)SyntaxKind.GetKeyword }))
        taken.Add("value");
      // A name an earlier round gave another section of this switch serves again.
      foreach (var designation in select.Sections.SelectMany(s => s.Labels).OfType<CasePatternSwitchLabelSyntax>().Select(l => l.Pattern).OfType<VarPatternSyntax>())
        if (!select.Ancestors().OfType<SwitchStatementSyntax>().Any())
          taken.Remove(designation.Designation.ToString());
      // One switch in another needs its own name.
      var number = 1 + select.Ancestors().OfType<SwitchStatementSyntax>().Count();
      var name = number == 1 ? "value" : "value" + number;
      while (taken.Contains(name))
        name = "value" + ++number;
      var selector = model.GetTypeInfo(select.Expression, token).Type;
      foreach (var section in sections) {
        var labels = section.Labels.Where(l => l is not DefaultSwitchLabelSyntax).ToList();
        var tests = labels.Select(l => l switch {
          CaseSwitchLabelSyntax constant => this.CaseTest("==", name, constant.Value, selector, late),
          CasePatternSwitchLabelSyntax { WhenClause: null } pattern => this.CasePattern(name, pattern.Pattern, selector, late),
          _ => null,
        }).ToList();
        if (labels.Count == 0 || tests.Contains(null))
          continue;
        var condition = string.Join(" || ", tests.Select(t => tests.Count > 1 && t!.Contains(" && ", StringComparison.Ordinal) ? "(" + t + ")" : t));
        if (this.Replace(labels[0], "case var " + name + " when " + condition + ":"))
          foreach (var label in labels.Skip(1))
            _changes.Add(new(TextSpan.FromBounds(label.GetFirstToken().GetPreviousToken().Span.End, label.Span.End), ""));
      }
    }

    /// <summary>A label as a comparison: Visual Basic converts the label to the selector's type, and orders strings as text.</summary>
    private string CaseTest(string op, string name, ExpressionSyntax value, ITypeSymbol? selector, bool late) {
      if (late)
        return this.LateBound(op, name, value);
      var label = this.CaseLabel(value, selector) ?? Operand(value);
      return IsString(selector) && op is not ("==" or "!=") ? "string.CompareOrdinal(" + name + ", " + label + ") " + op + " 0" : name + " " + op + " " + label;
    }

    private string? CasePattern(string name, PatternSyntax pattern, ITypeSymbol? selector, bool late) => pattern switch {
      ConstantPatternSyntax constant => this.CaseTest("==", name, constant.Expression, selector, late),
      UnaryPatternSyntax { Pattern: ConstantPatternSyntax constant } => this.CaseTest("!=", name, constant.Expression, selector, late),
      RelationalPatternSyntax relational => this.CaseTest(relational.OperatorToken.Text, name, relational.Expression, selector, late),
      BinaryPatternSyntax { RawKind: (int)SyntaxKind.AndPattern } both when this.CasePattern(name, both.Left, selector, late) is { } from && this.CasePattern(name, both.Right, selector, late) is { } to => from + " && " + to,
      _ => null,
    };

    /// <summary>A label converted to the selector's type; null where C# compares the two as they are.</summary>
    private string? CaseLabel(ExpressionSyntax value, ITypeSymbol? selector) {
      if (selector is null or IErrorTypeSymbol || model.GetTypeInfo(value, token).Type is not { } type || type is IErrorTypeSymbol || SymbolEqualityComparer.Default.Equals(type, selector))
        return null;
      if (this.ConstantLabel(value, type, selector) is { } constant)
        return constant;
      if (IsString(selector) && IsComputed(type) || IsBoolean(selector) && IsNumeric(type))
        return this.Conversion(IsString(selector) ? "ToString" : "ToBoolean", Underlying(type) is { } number ? "(" + number + ")" + Operand(value) : value);
      var fits = model.Compilation.ClassifyConversion(type, selector).IsImplicit || model.Compilation.ClassifyConversion(selector, type).IsImplicit && !IsFloating(type);
      return fits || this.Convert(value, type, selector) is not { } text ? null : Operand(text);
    }

    /// <summary>A constant label as a literal of the selector's type: <c>5</c> beside a string is <c>"5"</c>.</summary>
    private string? ConstantLabel(ExpressionSyntax value, ITypeSymbol type, ITypeSymbol selector) => type.TypeKind == TypeKind.Enum ? null : model.GetConstantValue(value, token).Value switch {
      char character when IsString(selector) => SymbolDisplay.FormatLiteral(character.ToString(), quote: true),
      IFormattable number and (int or long or short or byte) when IsString(selector) => "\"" + number.ToString(null, System.Globalization.CultureInfo.InvariantCulture) + "\"",
      IConvertible number and (int or long or short or byte or double or float or decimal) when IsBoolean(selector) => number.ToBoolean(null) ? "true" : "false",
      IConvertible number and (double or float or decimal) when IsIntegral(selector) && Math.Abs(number.ToDouble(null)) < int.MaxValue => Math.Round(number.ToDecimal(null)).ToString("0", System.Globalization.CultureInfo.InvariantCulture),
      _ => null,
    };

    /// <summary>
    /// Drops <c>Conversions.ToX(e)</c> where <c>e</c> already is an X: the converter writes VB's general conversion
    /// when it cannot see the operand's type, as for a member of a referenced assembly. Arithmetic keeps it until
    /// <see cref="VbArithmetic"/> has run, for which it is where a late-bound sum overflows.
    /// </summary>
    internal void RedundantConversions(bool computed) {
      foreach (var call in _root.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
        if (call.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } || call.ArgumentList.Arguments is not [{ RefKindKeyword.RawKind: 0, Expression: var argument }])
          continue;
        if (!computed && Unparenthesized(argument) is BinaryExpressionSyntax or PrefixUnaryExpressionSyntax)
          continue;
        var target = name switch {
          "ToInteger" => SpecialType.System_Int32, "ToLong" => SpecialType.System_Int64, "ToShort" => SpecialType.System_Int16, "ToByte" => SpecialType.System_Byte,
          "ToDouble" => SpecialType.System_Double, "ToSingle" => SpecialType.System_Single, "ToDecimal" => SpecialType.System_Decimal,
          "ToBoolean" => SpecialType.System_Boolean, "ToString" => SpecialType.System_String, "ToChar" => SpecialType.System_Char, "ToDate" => SpecialType.System_DateTime,
          _ => SpecialType.None,
        };
        if (target == SpecialType.None || model.GetTypeInfo(argument, token).Type?.SpecialType != target
            || model.GetSymbolInfo(call, token).Symbol is not IMethodSymbol { ContainingType: { Name: "Conversions" } type } || type.ContainingNamespace.ToDisplayString() != CompilerServices)
          continue;
        this.Replace(call, Embedded(call, argument.ToString()));
      }
    }

    /// <summary>
    /// What a query expression leaves to the types: methods named without parentheses, and the range variables of a
    /// collection that is not generic (Visual Basic reads its elements as <c>Object</c>) or that declare another type
    /// than its elements have, which Visual Basic converts where C#'s <c>Cast&lt;T&gt;()</c> only unboxes.
    /// </summary>
    internal void Queries() {
      foreach (var node in _root.DescendantNodes()) {
        ExpressionSyntax[] values = node switch {
          FromClauseSyntax from => [from.Expression],
          JoinClauseSyntax join => [join.InExpression, join.LeftExpression, join.RightExpression],
          LetClauseSyntax let => [let.Expression],
          WhereClauseSyntax where => [where.Condition],
          OrderingSyntax ordering => [ordering.Expression],
          SelectClauseSyntax select => [select.Expression],
          GroupClauseSyntax group => [group.GroupExpression, group.ByExpression],
          _ => [],
        };
        foreach (var value in values)
          if (this.IsUncalledMethod(value))
            this.Replace(value, value + "()");
          else if (Unparenthesized(value) is LambdaExpressionSyntax lambda)
            this.TypeLambda(lambda);
          else if (value is AnonymousObjectCreationExpressionSyntax row)
            foreach (var member in row.Initializers)
              if (Unparenthesized(member.Expression) is LambdaExpressionSyntax inRow)
                this.TypeLambda(inRow);
        switch (node) {
          case FromClauseSyntax from:
            this.RangeVariable(from.Type, from.Identifier, from.Expression);
            break;
          case JoinClauseSyntax join:
            this.RangeVariable(join.Type, join.Identifier, join.InExpression);
            this.JoinKeys(join.LeftExpression, join.RightExpression);
            break;
        }
      }
    }

    private static ExpressionSyntax Unparenthesized(ExpressionSyntax expression) => expression is ParenthesizedExpressionSyntax inner ? Unparenthesized(inner.Expression) : expression;

    /// <summary>
    /// Gives a lambda its delegate type where C# infers none: as an element or a variable of a query, or as the result
    /// of another lambda. A parameter without a type is an <c>Object</c>, as in Visual Basic.
    /// </summary>
    private void TypeLambda(LambdaExpressionSyntax lambda) {
      if (lambda.Parent is ParenthesizedExpressionSyntax { Parent: CastExpressionSyntax })
        return;
      var parameters = lambda is ParenthesizedLambdaExpressionSyntax list ? list.ParameterList.Parameters.ToList() : [((SimpleLambdaExpressionSyntax)lambda).Parameter];
      if (parameters.Any(p => p.Type is null)) {
        var text = "(" + string.Join(", ", parameters.Select(p => p.Type is null ? "object " + p.Identifier.Text : p.ToString())) + ")";
        this.Replace(lambda is ParenthesizedLambdaExpressionSyntax typed ? typed.ParameterList : parameters[0], text);
        return;
      }
      if (parameters.Count > 16 || parameters.Any(p => p.Modifiers.Count > 0) || model.GetSymbolInfo(lambda, token).Symbol is not IMethodSymbol { ReturnType: { } result } || result is IErrorTypeSymbol)
        return;
      var types = parameters.Select(p => p.Type!.ToString()).ToList();
      if (result.SpecialType != SpecialType.System_Void)
        types.Add(result.ToMinimalDisplayString(model, lambda.SpanStart));
      _usings.Add("System");
      var type = (result.SpecialType == SpecialType.System_Void ? "Action" : "Func") + (types.Count == 0 ? "" : "<" + string.Join(", ", types) + ">");
      ExpressionSyntax whole = lambda;
      while (whole.Parent is ParenthesizedExpressionSyntax outer)
        whole = outer;
      this.Replace(whole, "(" + type + ")(" + lambda + ")");
    }

    /// <summary>A call whose type arguments C# cannot infer because a lambda among its arguments returns a lambda.</summary>
    private void ReturnedLambdas(SyntaxNode node) {
      if (node.AncestorsAndSelf().OfType<InvocationExpressionSyntax>().FirstOrDefault(i => i.Expression.Span.Contains(node.Span)) is not { } call)
        return;
      foreach (var argument in call.ArgumentList.Arguments)
        if (Unparenthesized(argument.Expression) is LambdaExpressionSyntax { ExpressionBody: { } body } && Unparenthesized(body) is LambdaExpressionSyntax returned)
          this.TypeLambda(returned);
    }

    /// <summary>C# wants both keys of a join to have one type; Visual Basic converts the narrower one.</summary>
    private void JoinKeys(ExpressionSyntax left, ExpressionSyntax right) {
      if (left is AnonymousObjectCreationExpressionSyntax { Initializers: var outer } && right is AnonymousObjectCreationExpressionSyntax { Initializers: var inner }) {
        foreach (var (a, b) in outer.Zip(inner))
          this.JoinKeys(a.Expression, b.Expression);
        return;
      }
      if (model.GetTypeInfo(left, token).Type is not { } from || model.GetTypeInfo(right, token).Type is not { } to || from is IErrorTypeSymbol || to is IErrorTypeSymbol
          || SymbolEqualityComparer.Default.Equals(from, to))
        return;
      if (model.Compilation.ClassifyConversion(from, to).IsImplicit)
        this.Replace(left, "(" + to.ToMinimalDisplayString(model, left.SpanStart) + ")" + Operand(left));
      else if (model.Compilation.ClassifyConversion(to, from).IsImplicit)
        this.Replace(right, "(" + from.ToMinimalDisplayString(model, right.SpanStart) + ")" + Operand(right));
    }

    /// <summary>Whether an expression names a method that takes no arguments without calling it.</summary>
    private bool IsUncalledMethod(ExpressionSyntax expression) {
      if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax) || model.GetTypeInfo(expression, token).Type is not (null or IErrorTypeSymbol))
        return false;
      if (model.GetMemberGroup(expression, token).Any(s => s is IMethodSymbol { Parameters.Length: 0 }))
        return true;
      return expression is MemberAccessExpressionSyntax access && model.GetTypeInfo(access.Expression, token).Type is { } receiver and not IErrorTypeSymbol
        && model.LookupSymbols(access.Name.SpanStart, receiver, access.Name.Identifier.ValueText, includeReducedExtensionMethods: true).Any(s => s is IMethodSymbol { Parameters.Length: 0 });
    }

    private void RangeVariable(TypeSyntax? type, SyntaxToken variable, ExpressionSyntax source) {
      // Inside a query that does not bind, the model gives no type; the source on its own has one.
      if ((model.GetTypeInfo(source, token).Type ?? model.GetSpeculativeTypeInfo(source.SpanStart, source, SpeculativeBindingOption.BindAsExpression).Type) is not { } collection || collection is IErrorTypeSymbol)
        return;
      var element = ElementType(collection);
      var generic = element is not null;
      if (!generic) {
        if (collection.AllInterfaces.Append(collection).All(i => i.SpecialType != SpecialType.System_Collections_IEnumerable)) {
          // Visual Basic queries a DataTable, or any type with AsEnumerable, through that method.
          if (model.LookupSymbols(source.SpanStart, collection, "AsEnumerable", includeReducedExtensionMethods: true).Any(s => s is IMethodSymbol { Parameters.Length: 0 }))
            this.Replace(source, Operand(source) + ".AsEnumerable()");
          return;
        }
        element = model.Compilation.GetSpecialType(SpecialType.System_Object);
        if (type is null)
          this.Replace(new TextSpan(variable.SpanStart, 0), "object ");
      }
      if (type is null || element is IErrorTypeSymbol || model.GetTypeInfo(type, token).Type is not { } declared || declared is IErrorTypeSymbol)
        return;
      if (SymbolEqualityComparer.Default.Equals(element, declared)) {
        // The elements of a collection that is not generic take their type from the clause.
        if (generic)
          this.Replace(TextSpan.FromBounds(type.SpanStart, variable.SpanStart), "");
        return;
      }
      var item = SyntaxFactory.IdentifierName(variable);
      var widened = model.Compilation.ClassifyConversion(element!, declared) is { IsImplicit: true, IsReference: false, IsBoxing: false } ? "(" + type + ")" + item : null;
      if ((declared.IsValueType || declared.SpecialType == SpecialType.System_String) && (this.Convert(item, element!, declared) ?? widened) is { } converted
          && this.Replace(source, Operand(source) + (generic ? "" : ".Cast<object>()") + ".Select(" + variable.Text + " => " + converted + ")"))
        this.Replace(TextSpan.FromBounds(type.SpanStart, variable.SpanStart), "");
    }

    /// <summary>The <c>T</c> of the one <c>IEnumerable&lt;T&gt;</c> a type is or implements.</summary>
    private static ITypeSymbol? ElementType(ITypeSymbol type) {
      var sequences = type.AllInterfaces.Append(type).OfType<INamedTypeSymbol>().Where(i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T).ToList();
      return sequences.Count == 1 ? sequences[0].TypeArguments[0] : null;
    }

    /// <summary>An expression as the operand of a binary operator.</summary>
    private static string Operand(ExpressionSyntax e) => e is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ElementAccessExpressionSyntax
      or LiteralExpressionSyntax or ParenthesizedExpressionSyntax or ThisExpressionSyntax or ObjectCreationExpressionSyntax ? e.ToString() : "(" + e + ")";

    private static bool IsIntegral(ITypeSymbol? type) => type?.SpecialType is SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16
      or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64;

    private static bool IsFloating(ITypeSymbol? type) => type?.SpecialType is SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal;

    /// <summary>The C# number type under an enum, <c>int?</c> for a nullable one; null for any other type.</summary>
    private static string? Underlying(ITypeSymbol? type) => type switch {
      INamedTypeSymbol { EnumUnderlyingType: { } number } => number.ToDisplayString(),
      INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [INamedTypeSymbol { EnumUnderlyingType: { } number }] } => number.ToDisplayString() + "?",
      _ => null,
    };

    /// <summary>What Visual Basic computes with as a number beside an enum value: a number or enum, nullable or not, or a string it parses.</summary>
    private static bool IsNumber(ITypeSymbol? type) => IsNumeric(type) || type?.SpecialType == SpecialType.System_String || Underlying(type) is not null
      || type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var value] } && IsNumeric(value);

    private static bool IsNumeric(ITypeSymbol? type) => IsIntegral(type) || IsFloating(type);

    // ---- Diagnostics ----------------------------------------------------------------------------------

    internal void Fix(Diagnostic diagnostic) {
      var span = diagnostic.Location.SourceSpan;
      var node = _root.FindNode(span, getInnermostNodeForTie: true);
      switch (diagnostic.Id) {
        case "CS0121":
          this.Overload(node);
          break;
        case "CS1929" when node.AncestorsAndSelf().OfType<MemberAccessExpressionSyntax>().FirstOrDefault(m => m.Parent is InvocationExpressionSyntax) is { } property
            && model.GetTypeInfo(property.Expression, token).Type is { } holding && model.LookupSymbols(property.SpanStart, holding, property.Name.Identifier.ValueText).Any(s => s is IPropertySymbol):
          this.Replace((InvocationExpressionSyntax)property.Parent!, property + "[" + ((InvocationExpressionSyntax)property.Parent!).ArgumentList.Arguments + "]");
          break;
        case "CS1501" when node.AncestorsAndSelf().OfType<MemberAccessExpressionSyntax>().FirstOrDefault(m => m.Parent is InvocationExpressionSyntax) is { Parent: InvocationExpressionSyntax indexedCall } indexed
            && model.GetTypeInfo(indexed.Expression, token).Type is { } owning && model.LookupSymbols(indexed.SpanStart, owning, indexed.Name.Identifier.ValueText).Any(s => s is IPropertySymbol):
          this.Replace(indexedCall, indexed + "[" + indexedCall.ArgumentList.Arguments + "]");
          break;
        case "CS0411" when node.AncestorsAndSelf().OfType<InvocationExpressionSyntax>().FirstOrDefault() is { ArgumentList.Arguments.Count: 0, Expression: MemberAccessExpressionSyntax read }
            && model.GetTypeInfo(read.Expression, token).Type is { } counted && model.LookupSymbols(read.SpanStart, counted, read.Name.Identifier.ValueText).Any(s => s is IPropertySymbol):
          this.Replace((InvocationExpressionSyntax)read.Parent!, read.ToString());
          break;
        case "CS0133" when node.FirstAncestorOrSelf<FieldDeclarationSyntax>() is { } constant && constant.Modifiers.FirstOrDefault(m => m.IsKind(SyntaxKind.ConstKeyword)) is { RawKind: not 0 } keyword:
          // ChrW(27) & "x" and 10 ^ -19 are constants in Visual Basic only.
          this.Replace(keyword.Span, "static readonly");
          break;
        case "CS0133" when node.FirstAncestorOrSelf<LocalDeclarationStatementSyntax>() is { } constant && constant.Modifiers.FirstOrDefault(m => m.IsKind(SyntaxKind.ConstKeyword)) is { RawKind: not 0 } keyword:
          this.Replace(TextSpan.FromBounds(keyword.SpanStart, constant.Declaration.SpanStart), "");
          break;
        case "CS1955" or "CS0118" or "CS0149" or "CS1593":
          this.CallToElementAccess(node);
          break;
        case "CS0021":
          this.ElementAccessToCall(node);
          break;
        case "CS1061" when node.FirstAncestorOrSelf<MemberAccessExpressionSyntax>() is { Name.Identifier.ValueText: "GetUpperBound" or "GetLowerBound" } bound && IsObject(model.GetTypeInfo(bound.Expression, token).Type):
          // UBound takes any Object that holds an array.
          _usings.Add("System");
          this.Replace(bound.Expression, "((Array)" + Operand(bound.Expression) + ")");
          break;
        case "CS1061" or "CS0117":
          this.MissingMember(node);
          break;
        case "CS0103":
          this.MissingName(node);
          break;
        case "CS0246" or "CS0234":
          this.MissingType(node);
          break;
        case "CS8917" when node is ExpressionSyntax inferred && model.GetSymbolInfo(inferred, token).CandidateSymbols.Any(s => s is IMethodSymbol { Parameters.Length: 0 }):
          this.Replace(inferred, inferred + "()");
          break;
        case "CS0446" when node is ExpressionSyntax sequence && this.IsUncalledMethod(sequence):
          this.Replace(sequence, sequence + "()");
          break;
        case "CS0837" when node.FirstAncestorOrSelf<IsPatternExpressionSyntax>() is { } unset && this.IsUncalledMethod(unset.Expression):
          this.Replace(unset.Expression, unset.Expression + "()");
          break;
        case "CS0119" when (node.Parent is MemberAccessExpressionSyntax named && named.Name == node ? named : node) is ExpressionSyntax uncalled && this.IsUncalledMethod(uncalled):
          this.Replace(uncalled, uncalled + "()");
          break;
        case "CS0828" when node.FirstAncestorOrSelf<AnonymousObjectMemberDeclaratorSyntax>() is { } member && this.IsUncalledMethod(member.Expression):
          // C# names the member after the method only while it is not called.
          this.Replace(member, (member.NameEquals ?? SyntaxFactory.NameEquals(((member.Expression as MemberAccessExpressionSyntax)?.Name ?? (SimpleNameSyntax)member.Expression).Identifier.ValueText + " ")).ToString().TrimEnd() + " " + member.Expression + "()");
          break;
        case "CS8122" when node.FirstAncestorOrSelf<IsPatternExpressionSyntax>() is { } test:
          // An expression tree (a query on an IQueryable) takes no pattern.
          if (test.Pattern is ConstantPatternSyntax or UnaryPatternSyntax { Pattern: ConstantPatternSyntax })
            this.Replace(TextSpan.FromBounds(test.IsKeyword.SpanStart, test.Pattern.Span.End), test.Pattern is ConstantPatternSyntax ? "== null" : "!= null");
          break;
        case "CS0428":
          if (node is ExpressionSyntax group)
            this.Replace(group, group + "()");
          break;
        case "CS0023":
          if (node.FirstAncestorOrSelf<PrefixUnaryExpressionSyntax>() is { OperatorToken.Text: "!" } not && model.GetTypeInfo(not.Operand, token).Type is var operand
              && (IsIntegral(operand) || operand?.TypeKind == TypeKind.Enum))
            this.Replace(not.OperatorToken.Span, "~");
          else if (node.FirstAncestorOrSelf<PrefixUnaryExpressionSyntax>() is { OperatorToken.Text: "-" } minus && IsBoolean(model.GetTypeInfo(minus.Operand, token).Type))
            this.Replace(minus.Operand, this.Conversion("ToShort", minus.Operand));
          break;
        case "CS0029" or "CS0266" or "CS0030":
          this.Conversion(node, diagnostic);
          break;
        case "CS0123":
          var method = node is AssignmentExpressionSyntax subscription ? subscription.Right : node as ExpressionSyntax;
          if (method is not null)
            this.Relaxed(method, model.GetTypeInfo(method, token).ConvertedType is INamedTypeSymbol { TypeKind: TypeKind.Delegate } converted ? converted
              : method.Parent is AssignmentExpressionSyntax { Left: var @event } ? (model.GetTypeInfo(@event, token).Type ?? (model.GetSymbolInfo(@event, token).Symbol as IEventSymbol)?.Type) as INamedTypeSymbol : null);
          break;
        case "CS1615" when node.FirstAncestorOrSelf<ArgumentSyntax>() is { RefKindKeyword.RawKind: not 0 } byValue:
          this.Replace(TextSpan.FromBounds(byValue.RefKindKeyword.SpanStart, byValue.Expression.SpanStart), "");
          break;
        case "CS0037":
          // IsNothing of a structure, and Nothing as its default value.
          if (node.FirstAncestorOrSelf<IsPatternExpressionSyntax>() is { Pattern: ConstantPatternSyntax or UnaryPatternSyntax { Pattern: ConstantPatternSyntax } } nothing)
            this.Replace(nothing, nothing.Pattern is ConstantPatternSyntax ? "false" : "true");
          else if (node.IsKind(SyntaxKind.NullLiteralExpression))
            this.Replace(node, "default");
          break;
        case "CS0826" when node.FirstAncestorOrSelf<ImplicitArrayCreationExpressionSyntax>() is { } untyped:
          this.ArrayOf(untyped);
          break;
        case "CS1503":
          this.ArgumentConversion(node, diagnostic);
          break;
        // For Each converts any Object to IEnumerable.
        case "CS1579" when node is ExpressionSyntax sequence && IsObject(model.GetTypeInfo(sequence, token).Type):
          _usings.Add("System.Collections");
          var elements = "(IEnumerable)" + Operand(sequence);
          // Visual Basic converts each element to the declared type, where C# only unboxes it.
          if (sequence.Parent is ForEachStatementSyntax { Type.IsVar: false } loop && model.GetTypeInfo(loop.Type, token).Type is { } declared && ConversionMethod(declared.SpecialType) is { } conversion) {
            _usings.Add("System.Linq");
            elements = "(" + elements + ").Cast<object>().Select(" + loop.Identifier.Text + " => " + this.Conversion(conversion, loop.Identifier.Text) + ")";
          }
          this.Replace(sequence, elements);
          break;
        case "CS0031" or "CS0221" when wraps:
          this.WrapConstant(node);
          break;
        case "CS0019" or "CS0034":
          this.Operator(node);
          break;
        case "CS0104":
          this.Ambiguous(node, diagnostic);
          break;
        case "CS1620":
          if (node.FirstAncestorOrSelf<ArgumentSyntax>() is { RefKindKeyword.RawKind: 0 } argument)
            this.Replace(new TextSpan(argument.Expression.SpanStart, 0), diagnostic.GetMessage().Contains("'out'", StringComparison.Ordinal) ? "out " : "ref ");
          break;
        case "CS1939" or "CS1510":
          this.CopyByReference(node);
          break;
        case "CS0206" or "CS0192" or "CS0199" or "CS1605":
          // A range variable read from a row or a group is a property too, one without a setter.
          this.CopyByReference(node);
          break;
        case "CS1654" or "CS1655" or "CS1656" or "CS1657":
          if (!this.LoopVariable(node) && diagnostic.Id == "CS1657")
            this.CopyByReference(node);
          break;
        case "CS0411":
          this.ReturnedLambdas(node);
          break;
        case "CS0165":
          this.Unassigned(node);
          break;
        case "CS0138":
          // VB imports a module or class as it imports a namespace: its shared members and nested types.
          if (node.FirstAncestorOrSelf<UsingDirectiveSyntax>() is { Alias: null, StaticKeyword.RawKind: 0 } directive)
            this.Replace(new TextSpan(directive.UsingKeyword.Span.End, 0), " static");
          break;
        case "CS0176":
          if (node.FirstAncestorOrSelf<MemberAccessExpressionSyntax>() is { } staticAccess && model.GetSymbolInfo(staticAccess, token).CandidateSymbols.FirstOrDefault()?.ContainingType is { } owner)
            this.Replace(staticAccess.Expression, owner.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
          break;
        case "CS9135" or "CS0150" or "CS0152" or "CS8120" or "CS8781" when node.FirstAncestorOrSelf<SwitchLabelSyntax>() is { Parent: SwitchSectionSyntax { Parent: SwitchStatementSyntax choice } section }:
          // Visual Basic compares with any value, a variable or one it already compared with.
          this.CompareCases(choice, [section], late: false);
          break;
        case "CS0170":
          // A field of a tuple or structure: the variable that holds it needs the value.
          var holder = node;
          while (holder is MemberAccessExpressionSyntax field)
            holder = field.Expression;
          this.Unassigned(holder);
          break;
      }
    }

    private void CallToElementAccess(SyntaxNode node) {
      var call = node.AncestorsAndSelf().OfType<InvocationExpressionSyntax>().FirstOrDefault(i => i.Expression.Span.Contains(node.Span));
      if (call is null)
        return;
      if (call.ArgumentList.Arguments.Count == 0) {
        // Visual Basic allows empty parentheses after a property.
        if (model.GetSymbolInfo(call.Expression, token) is { CandidateReason: CandidateReason.NotInvocable, CandidateSymbols: [IPropertySymbol, ..] })
          this.Replace(call, call.Expression.ToString());
        return;
      }
      var symbol = model.GetSymbolInfo(call.Expression, token);
      // F()(0) indexes what the method F returns.
      if (call.Expression is not (InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax) && symbol.Symbol is IMethodSymbol || symbol.CandidateSymbols.Any(s => s is IMethodSymbol) && symbol.Symbol is null && symbol.CandidateReason != CandidateReason.NotInvocable)
        return;
      if (model.GetTypeInfo(call.Expression, token).Type?.TypeKind == TypeKind.Delegate || this.LateIndex(call, call.Expression, call.ArgumentList.Arguments))
        return;
      this.Replace(call, Operand(call.Expression) + "[" + call.ArgumentList.Arguments.ToString() + "]");
    }

    /// <summary>
    /// A call C# finds ambiguous. Visual Basic also widens a <c>Decimal</c> to <c>Single</c> and <c>Double</c>, so a whole
    /// number passed where all three are possible is a <c>Decimal</c>; and the anonymous method the converter writes
    /// for <c>AddressOf</c> fits delegates with and without parameters, the method itself only its own.
    /// </summary>
    private void Overload(SyntaxNode node) {
      if (node.AncestorsAndSelf().Select(a => a switch { InvocationExpressionSyntax i => (i, i.ArgumentList), BaseObjectCreationExpressionSyntax c => (c, c.ArgumentList), _ => default((ExpressionSyntax Call, ArgumentListSyntax? List)) }).FirstOrDefault(a => a.List is not null) is not { List: { } list } found)
        return;
      var candidates = model.GetSymbolInfo(found.Call, token).CandidateSymbols.OfType<IMethodSymbol>().ToList();
      foreach (var argument in list.Arguments) {
        if (argument.Expression is AnonymousMethodExpressionSyntax { ParameterList: null, Block.Statements: [ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } called }] }) {
          this.Replace(argument.Expression, called.Expression.ToString());
          continue;
        }
        var index = list.Arguments.IndexOf(argument);
        if (argument.NameColon is null && argument.RefKindKeyword.RawKind == 0 && model.GetTypeInfo(argument.Expression, token).Type is { } whole && IsIntegral(whole)
            && candidates.Select(c => c.Parameters.ElementAtOrDefault(index)?.Type).Where(t => t is not null && !IsObject(t) && model.Compilation.ClassifyConversion(whole, t).IsImplicit).Select(t => t!.SpecialType).ToHashSet() is var types && types.Contains(SpecialType.System_Decimal)
            && types.All(t => t is SpecialType.System_Decimal or SpecialType.System_Single or SpecialType.System_Double))
          this.Replace(argument.Expression, "(decimal)" + Operand(argument.Expression));
      }
      this.BesideConstants(list, candidates);
    }

    /// <summary>
    /// <c>Math.Min(s, 5)</c> with a <c>Short</c>: to C# the constant fits the overload for <c>short</c> as well, Visual Basic
    /// calls the one that takes an <c>Integer</c> in its place.
    /// </summary>
    private void BesideConstants(ArgumentListSyntax list, List<IMethodSymbol> candidates) {
      if (list.Arguments.Any(a => a.NameColon is not null))
        return;
      var constants = Enumerable.Range(0, list.Arguments.Count).Where(i => model.GetConstantValue(list.Arguments[i].Expression, token) is { HasValue: true, Value: int }).ToList();
      if (constants.Count == 0 || candidates.Where(c => constants.All(i => c.Parameters.ElementAtOrDefault(i)?.Type.SpecialType == SpecialType.System_Int32)).ToList() is not [var called])
        return;
      foreach (var (argument, parameter) in list.Arguments.Zip(called.Parameters))
        if (argument.RefKindKeyword.RawKind == 0 && model.GetTypeInfo(argument.Expression, token).Type?.SpecialType is SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16
            && parameter.Type.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64)
          this.Replace(argument.Expression, "(" + parameter.Type.ToDisplayString() + ")" + Operand(argument.Expression));
    }

    /// <summary>An <c>Object</c> indexed with parentheses, whose default property Visual Basic looks up at run time.</summary>
    private bool LateIndex(ExpressionSyntax place, ExpressionSyntax indexed, SeparatedSyntaxList<ArgumentSyntax> indices) {
      if (model.GetTypeInfo(indexed, token).Type is not { SpecialType: SpecialType.System_Object or SpecialType.System_Array } || indices.Any(i => i.NameColon is not null || i.RefKindKeyword.RawKind != 0))
        return false;
      _usings.Add(LateBoundNamespace);
      var read = "LateBound.Index(" + Unparenthesized(indexed) + ", " + indices + ")";
      if (place.Parent is AssignmentExpressionSyntax { Parent: ExpressionStatementSyntax } assignment && assignment.Left == place) {
        var op = assignment.OperatorToken.Text[..^1];
        if (op.Length > 0 && LateName(op) is null)
          return true;
        return this.Replace(assignment, "LateBound.SetIndex(" + Unparenthesized(indexed) + ", [" + indices + "], " + (op.Length == 0 ? Unparenthesized(assignment.Right).ToString() : this.Late(op, read, assignment.Right)) + ")") || true;
      }
      return this.Replace(place, read) || true;
    }

    private void ElementAccessToCall(SyntaxNode node) {
      if (node.AncestorsAndSelf().OfType<ElementAccessExpressionSyntax>().FirstOrDefault() is not { } access)
        return;
      // Visual Basic indexes any sequence, as the result of a query.
      if (access.ArgumentList.Arguments.Count == 1 && model.GetTypeInfo(access.Expression, token).Type is { } type && ElementType(type) is not null) {
        _usings.Add("System.Linq");
        this.Replace(access, access.Expression + ".ElementAtOrDefault(" + access.ArgumentList.Arguments + ")");
      } else if (!this.LateIndex(access, access.Expression, access.ArgumentList.Arguments))
        this.Replace(access, access.Expression + "(" + access.ArgumentList.Arguments + ")");
    }

    private void MissingMember(SyntaxNode node) {
      if (node.FirstAncestorOrSelf<MemberAccessExpressionSyntax>() is not { } access || access.Name.Span != node.Span && !access.Name.Span.Contains(node.Span))
        return;
      var name = access.Name.Identifier.ValueText;
      var receiver = model.GetTypeInfo(access.Expression, token).Type ?? model.GetSymbolInfo(access.Expression, token).Symbol as ITypeSymbol;
      var namespaceSymbol = model.GetSymbolInfo(access.Expression, token).Symbol as INamespaceSymbol;
      if (receiver is null && namespaceSymbol is null)
        return;
      // x.Item(i) is VB's spelling of the default property: x[i] in C#.
      if (name.Equals("Item", StringComparison.OrdinalIgnoreCase) && access.Parent is InvocationExpressionSyntax call && call.Expression == access && receiver is not null) {
        this.Replace(call, Operand(access.Expression) + "[" + call.ArgumentList.Arguments + "]");
        return;
      }
      if (name.Equals("Item", StringComparison.OrdinalIgnoreCase) && access.Parent is ElementAccessExpressionSyntax && receiver is not null) {
        this.Replace(access, access.Expression.ToString());
        return;
      }
      IEnumerable<ISymbol> candidates = namespaceSymbol is not null ? namespaceSymbol.GetMembers()
        : model.LookupSymbols(access.Name.SpanStart, receiver, includeReducedExtensionMethods: true);
      if (receiver is not null && model.GetSymbolInfo(access.Expression, token).Symbol is ITypeSymbol)
        candidates = model.LookupStaticMembers(access.Name.SpanStart, receiver);
      var match = candidates.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && s.Name != name);
      // A referenced project's member named like its type got its new name when that project was converted.
      for (var type = receiver; match is null && type is not null; type = type.BaseType)
        if (type.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
          match = type.GetMembers().FirstOrDefault(m => m.Name.TrimEnd('_') == type.Name + NamesakeSuffix);
      if (match is not null)
        this.Replace(access.Name.Identifier.Span, match.Name);
      else if (receiver is not null && access.Parent is InvocationExpressionSyntax { ArgumentList.Arguments: { Count: > 0 } indices } read && read.Expression == access)
        this.PropertyWithParameters(access, read, indices, candidates.OfType<IMethodSymbol>().Where(m => m.DeclaringSyntaxReferences.Length > 0));
    }

    /// <summary><c>x.Cells(1, 2)</c> where <c>Cells</c> is a property with parameters, which the converter wrote as <c>GetCells</c> and <c>SetCells</c>.</summary>
    private void PropertyWithParameters(MemberAccessExpressionSyntax access, InvocationExpressionSyntax read, SeparatedSyntaxList<ArgumentSyntax> indices, IEnumerable<IMethodSymbol> methods) {
      var stored = read.Parent is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Parent: ExpressionStatementSyntax } assignment && assignment.Left == read ? assignment : null;
      if (methods.FirstOrDefault(m => m.Name.Equals((stored is null ? "Get" : "Set") + access.Name.Identifier.ValueText, StringComparison.OrdinalIgnoreCase)) is not { } accessor)
        return;
      if (stored is null)
        this.Replace(access.Name.Identifier.Span, accessor.Name);
      else
        this.Replace(stored, access.Expression + "." + accessor.Name + "(" + indices + ", " + stored.Right + ")");
    }

    private void MissingName(SyntaxNode node) {
      if (node is not IdentifierNameSyntax identifier || identifier.Identifier.ValueText == "__Vb")
        return;
      var name = identifier.Identifier.ValueText;
      var match = model.LookupSymbols(identifier.SpanStart).FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && s.Name != name);
      if (match is not null)
        this.Replace(identifier.Identifier.Span, match.Name);
      else
        this.ImportedNamespace(identifier);
    }

    private void MissingType(SyntaxNode node) {
      var identifier = node as SimpleNameSyntax ?? (node as QualifiedNameSyntax)?.Right;
      if (identifier is null)
        return;
      var name = identifier.Identifier.ValueText;
      IEnumerable<ISymbol> candidates = identifier.Parent is QualifiedNameSyntax { Left: var left } qualified && qualified.Right == identifier
        && model.GetSymbolInfo(left, token).Symbol is INamespaceOrTypeSymbol container
        ? container.GetMembers()
        : model.LookupNamespacesAndTypes(identifier.SpanStart);
      var match = candidates.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && s.Name != name);
      if (match is not null)
        this.Replace(identifier.Identifier.Span, match.Name);
      else
        this.ImportedNamespace(identifier);
    }

    /// <summary>
    /// VB resolves the start of a qualified name inside imported namespaces too (<c>IO.File</c> with <c>Imports System</c>);
    /// C# does not, so the start becomes the full namespace.
    /// </summary>
    private void ImportedNamespace(SimpleNameSyntax identifier) {
      var leftmost = identifier.Parent switch {
        QualifiedNameSyntax qualified => qualified.Left == identifier,
        MemberAccessExpressionSyntax access => access.Expression == identifier,
        _ => false,
      };
      if (!leftmost)
        return;
      var name = identifier.Identifier.ValueText;
      foreach (var import in identifier.Ancestors().SelectMany(a => a switch {
                 CompilationUnitSyntax unit => unit.Usings,
                 BaseNamespaceDeclarationSyntax ns => ns.Usings,
                 _ => default,
               }).Where(u => u.Alias is null && u.StaticKeyword.IsKind(SyntaxKind.None))) {
        if (model.GetSymbolInfo(import.Name!, token).Symbol is not INamespaceSymbol imported)
          continue;
        var inner = imported.GetNamespaceMembers().FirstOrDefault(n => n.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (inner is not null) {
          this.Replace(identifier.Identifier.Span, inner.ToDisplayString());
          return;
        }
      }
    }

    /// <summary>
    /// A range variable or a value without a place, passed <c>ByRef</c>: Visual Basic passes a copy and drops what the
    /// method writes to it. The element of an array made for the call is such a copy.
    /// </summary>
    private void CopyByReference(SyntaxNode node) {
      if (node.FirstAncestorOrSelf<ArgumentSyntax>() is not { RefKindKeyword.RawKind: not 0 } argument)
        return;
      if (this.LoopVariable(argument.Expression) || this.CopyBack(argument))
        return;
      if (argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword)) {
        this.Replace(argument.Expression, "_");
        return;
      }
      var type = model.GetTypeInfo(argument.Expression, token).Type;
      var declared = this.ParameterOf(argument)?.Type;
      if (type is IErrorTypeSymbol)
        return;
      if (declared is null or ITypeParameterSymbol || SymbolEqualityComparer.Default.Equals(declared, type)) {
        // The array takes its type from the value.
        if (type is not null)
          this.Replace(argument.Expression, "new[] { " + argument.Expression + " }[0]");
        return;
      }
      // Nothing, or a value Visual Basic converts to the parameter's type.
      var value = type is null || model.Compilation.ClassifyConversion(type, declared).IsImplicit ? argument.Expression.ToString() : this.Convert(argument.Expression, type, declared);
      if (value is not null)
        this.Replace(argument.Expression, "new " + declared.ToMinimalDisplayString(model, argument.SpanStart) + "[] { " + value + " }[0]");
    }

    /// <summary>The parameter an argument is for, when the call names one method.</summary>
    private IParameterSymbol? ParameterOf(ArgumentSyntax argument) {
      if (argument.Parent is not ArgumentListSyntax { Parent: { } call } list)
        return null;
      var info = model.GetSymbolInfo(call, token);
      if ((info.Symbol ?? (info.CandidateSymbols.Length == 1 ? info.CandidateSymbols[0] : null)) is not IMethodSymbol method)
        return null;
      return argument.NameColon is { } name ? method.Parameters.FirstOrDefault(p => p.Name == name.Name.Identifier.ValueText) : method.Parameters.ElementAtOrDefault(list.Arguments.IndexOf(argument));
    }

    private void Unassigned(SyntaxNode node) {
      if (model.GetSymbolInfo(node, token).Symbol is not ILocalSymbol local)
        return;
      foreach (var reference in local.DeclaringSyntaxReferences)
        if (reference.GetSyntax(token) is VariableDeclaratorSyntax { Initializer: null } declarator && declarator.SyntaxTree == tree)
          this.Replace(new TextSpan(declarator.Identifier.Span.End, 0), " = default");
    }

    // ---- Conversions --------------------------------------------------------------------------------

    private void Conversion(SyntaxNode node, Diagnostic diagnostic) {
      if (node is not ExpressionSyntax expression)
        return;
      if (expression is AssignmentExpressionSyntax { RawKind: not (int)SyntaxKind.SimpleAssignmentExpression } compound) {
        this.ExpandAssignment(compound);
        return;
      }
      if (expression is CastExpressionSyntax cast && diagnostic.Id == "CS0030") {
        var castTarget = model.GetTypeInfo(cast.Type, token).Type;
        var castSource = model.GetTypeInfo(cast.Expression, token).Type;
        if (castSource is null && this.IsUncalledMethod(Unparenthesized(cast.Expression)))
          this.Replace(cast.Expression, cast.Expression + "()");
        else if (castTarget is not null && castSource is not null && this.Convert(cast.Expression, castSource, castTarget) is { } converted)
          this.Replace(cast, Embedded(cast, converted));
        return;
      }
      var info = model.GetTypeInfo(expression, token);
      var target = info.ConvertedType;
      // The condition of an If or a loop: the model gives it no other type than its own.
      if (diagnostic.Id is "CS0029" or "CS0266" && SymbolEqualityComparer.Default.Equals(info.Type, target) && diagnostic.GetMessage().Contains(" to 'bool'", StringComparison.Ordinal))
        target = this.Special(SpecialType.System_Boolean);
      if (info.Type is null || target is null || target is IErrorTypeSymbol || SymbolEqualityComparer.Default.Equals(info.Type, target))
        return;
      if (expression.FirstAncestorOrSelf<SwitchLabelSyntax>() is not null && this.ConstantLabel(expression, info.Type, target) is { } literal) {
        this.Replace(expression, literal);
        return;
      }
      if ((this.Convert(expression, info.Type, target) ?? (expression.FirstAncestorOrSelf<SwitchLabelSyntax>() is null ? null : this.CaseLabel(expression, target))) is not { } text)
        return;
      if (expression.FirstAncestorOrSelf<SwitchLabelSyntax>() is { Parent: SwitchSectionSyntax { Parent: SwitchStatementSyntax choice } section } && SyntaxFactory.ParseExpression(text) is not CastExpressionSyntax { Expression: LiteralExpressionSyntax })
        // A label takes a constant; a comparison converts its operands like any other.
        this.CompareCases(choice, [section], late: false);
      else
        this.Replace(expression, Embedded(expression, text));
    }

    /// <summary>A constant that does not fit its type, which Visual Basic only refuses in a project with integer checks.</summary>
    private void WrapConstant(SyntaxNode node) {
      if (node.FirstAncestorOrSelf<ExpressionSyntax>() is not { } expression)
        return;
      if (expression.FirstAncestorOrSelf<CastExpressionSyntax>(e => model.GetTypeInfo(e, token).Type is { } type && IsIntegral(type)) is { } cast)
        this.Replace(cast, "unchecked(" + cast + ")");
      else if (model.GetTypeInfo(expression, token).ConvertedType is { } target && IsIntegral(target))
        this.Replace(expression, "unchecked((" + target.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + ")" + (expression is LiteralExpressionSyntax ? expression.ToString() : "(" + expression + ")") + ")");
    }

    private void ArgumentConversion(SyntaxNode node, Diagnostic diagnostic) {
      if (node.FirstAncestorOrSelf<ArgumentSyntax>() is not { } argument)
        return;
      // Nothing passed ByRef: a new variable of the parameter's type.
      if (argument is { RefKindKeyword.RawKind: 0, Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.DefaultLiteralExpression or (int)SyntaxKind.NullLiteralExpression } }
          && this.ParameterOf(argument) is { RefKind: RefKind.Ref, Type: { TypeKind: not (TypeKind.TypeParameter or TypeKind.Error) } variable }) {
        this.Replace(argument.Expression, "ref new " + variable.ToMinimalDisplayString(model, argument.SpanStart) + "[] { " + argument.Expression + " }[0]");
        return;
      }
      var source = model.GetTypeInfo(argument.Expression, token).Type;
      var message = diagnostic.GetMessage();
      if (argument.RefKindKeyword.RawKind != 0) {
        // A copy of a value that has another type than the parameter.
        if (argument.Expression is ElementAccessExpressionSyntax { Expression: ImplicitArrayCreationExpressionSyntax { Initializer.Expressions: [{ } copied] } } && this.ParameterOf(argument)?.Type is { TypeKind: not TypeKind.TypeParameter } wanted
            && model.GetTypeInfo(copied, token).Type is { } own && this.Convert(copied, own, wanted) is { } copy)
          this.Replace(argument.Expression, "new " + wanted.ToMinimalDisplayString(model, argument.SpanStart) + "[] { " + copy + " }[0]");
        else
          this.CopyBack(argument);
        return;
      }
      if (argument.Expression.IsKind(SyntaxKind.NullLiteralExpression)) {
        // Nothing for a structure or a type parameter.
        this.Replace(argument.Expression, "default");
        return;
      }
      if (message.Contains(" to 'ref ", StringComparison.Ordinal) || message.Contains(" to 'out ", StringComparison.Ordinal)) {
        this.Replace(new TextSpan(argument.Expression.SpanStart, 0), message.Contains(" to 'ref ", StringComparison.Ordinal) ? "ref " : "out ");
        return;
      }
      // A method VB calls without parentheses, or one AddressOf names whose parameters differ from the delegate's.
      if (source is null && message.Contains("'method group'", StringComparison.Ordinal) && model.GetSymbolInfo(argument.Expression, token).CandidateSymbols.Any(s => s is IMethodSymbol)) {
        if (this.IsUncalledMethod(argument.Expression) || !this.CandidateParameters(argument).OfType<INamedTypeSymbol>().Any(t => this.Relaxed(argument.Expression, t)))
          this.Replace(argument.Expression, argument.Expression + "()");
        return;
      }
      if (source is null && argument.Expression is ConditionalExpressionSyntax conditional) {
        foreach (var branch in new[] { conditional.WhenTrue, conditional.WhenFalse })
          if (this.IsUncalledMethod(branch))
            this.Replace(branch, branch + "()");
        return;
      }
      if (this.ConvertArguments(argument))
        return;
      var to = message.LastIndexOf(" to '", StringComparison.Ordinal);
      if (source is null || to < 0)
        return;
      var targetName = message[(to + 5)..].TrimEnd('\'', '.', '?');
      var target = SpecialTypeNamed(model.Compilation, targetName);
      if (target is null && model.Compilation.GetSymbolsWithName(targetName.Split('.')[^1], SymbolFilter.Type, token).OfType<ITypeSymbol>().FirstOrDefault(t => t.ToDisplayString() == targetName) is { } named)
        target = named;
      if (target is not null && this.Convert(argument.Expression, source, target) is { } text) {
        this.Replace(argument.Expression, text);
      }
    }

    /// <summary>The types the methods a call may mean have for one of its arguments.</summary>
    private IEnumerable<ITypeSymbol> CandidateParameters(ArgumentSyntax argument)
      => argument is not { NameColon: null, Parent: ArgumentListSyntax { Parent: { } call } list } ? []
        : Candidates(model.GetSymbolInfo(call, token)).Select(m => m.Parameters.ElementAtOrDefault(list.Arguments.IndexOf(argument))?.Type).OfType<ITypeSymbol>();

    private static IEnumerable<IMethodSymbol> Candidates(SymbolInfo info) => info.CandidateSymbols.Prepend(info.Symbol).OfType<IMethodSymbol>();

    /// <summary>
    /// Converts the arguments of a call no method takes as they are, for the method that needs the fewest conversions:
    /// the compiler's message names a parameter of any of them.
    /// </summary>
    private bool ConvertArguments(ArgumentSyntax argument) {
      if (argument.Parent is not ArgumentListSyntax { Parent: { } call } list || list.Arguments.Any(a => a.NameColon is not null))
        return false;
      var sources = list.Arguments.Select(a => model.GetTypeInfo(a.Expression, token).Type).ToList();
      var best = Candidates(model.GetSymbolInfo(call, token)).Where(m => m.Parameters.Length >= sources.Count && m.Parameters.Skip(sources.Count).All(p => p.IsOptional))
        .Select(m => (Method: m, Cost: sources.Select((s, i) => this.Cost(list.Arguments[i], s, m.Parameters[i])).Sum())).Where(m => m.Cost < Impossible).OrderBy(m => m.Cost).ToList();
      if (best.Count == 0 || best.Count > 1 && best[0].Cost == best[1].Cost)
        return false;
      var changed = false;
      for (var i = 0; i < sources.Count; ++i)
        if (sources[i] is { } source && best[0].Method.Parameters[i] is { RefKind: RefKind.None, Type: var type } && !model.Compilation.ClassifyConversion(source, type).IsImplicit && this.Convert(list.Arguments[i].Expression, source, type) is { } text)
          changed |= this.Replace(list.Arguments[i].Expression, text);
      return changed;
    }

    private const int Impossible = 1000;

    private int Cost(ArgumentSyntax argument, ITypeSymbol? source, IParameterSymbol parameter) {
      if ((parameter.RefKind != RefKind.None) != (argument.RefKindKeyword.RawKind != 0))
        return Impossible;
      if (source is null || source is IErrorTypeSymbol)
        return 0;
      var conversion = model.Compilation.ClassifyConversion(source, parameter.Type);
      if (conversion.IsIdentity)
        return 0;
      if (conversion.IsImplicit)
        return parameter.Type.SpecialType == SpecialType.System_Object ? 2 : 1;
      if (parameter.RefKind != RefKind.None || this.Convert(argument.Expression, source, parameter.Type) is null)
        return Impossible;
      if (IsString(source) && model.GetConstantValue(argument.Expression, token).Value is string text)
        return parameter.Type.SpecialType == SpecialType.System_Char ? text.Length == 1 ? 1 : Impossible : IsNumeric(parameter.Type) && !double.TryParse(text, out _) ? Impossible : 10;
      return 10;
    }

    /// <summary>
    /// A method that <c>AddressOf</c> gives to a delegate with other parameters: Visual Basic converts the arguments, and a
    /// method without parameters takes any.
    /// </summary>
    private bool Relaxed(ExpressionSyntax group, INamedTypeSymbol? type) {
      if (type?.DelegateInvokeMethod is not { } invoke)
        return false;
      var methods = model.GetMemberGroup(group, token).OfType<IMethodSymbol>().ToList();
      if (methods.Any(m => m.Parameters.Length == 0) && invoke.ReturnsVoid)
        return this.Replace(group, "delegate { " + group + "(); }");
      foreach (var method in methods.Where(m => m.Parameters.Length == invoke.Parameters.Length && m.Parameters.All(p => p.RefKind == RefKind.None))) {
        var names = invoke.Parameters.Select((p, i) => SyntaxFacts.GetKeywordKind(p.Name) != SyntaxKind.None || p.Name.Length == 0 ? "p" + i : p.Name).ToList();
        var arguments = method.Parameters.Select((p, i) => this.Implicitly(SyntaxFactory.IdentifierName(names[i]), invoke.Parameters[i].Type, p.Type)).ToList();
        if (arguments.All(a => a is not null))
          return this.Replace(group, (names.Count == 1 ? names[0] : "(" + string.Join(", ", names) + ")") + " => " + group + "(" + string.Join(", ", arguments) + ")");
      }
      return false;
    }

    /// <summary><c>{a, b}</c> without a type both have: an array of the parameter it is passed for, else of <c>Object</c>.</summary>
    private void ArrayOf(ImplicitArrayCreationExpressionSyntax array) {
      var element = array.Parent is ArgumentSyntax argument ? this.CandidateParameters(argument).OfType<IArrayTypeSymbol>().Select(a => a.ElementType).FirstOrDefault(e => e is not ITypeParameterSymbol) : null;
      this.Replace(TextSpan.FromBounds(array.NewKeyword.Span.End, array.CloseBracketToken.Span.End), " " + ((element?.IsReferenceType == true ? element.WithNullableAnnotation(NullableAnnotation.None) : element)?.ToMinimalDisplayString(model, array.SpanStart) ?? "object") + "[]");
    }

    private static ITypeSymbol? SpecialTypeNamed(Compilation compilation, string name) => name switch {
      "bool" => compilation.GetSpecialType(SpecialType.System_Boolean), "byte" => compilation.GetSpecialType(SpecialType.System_Byte),
      "sbyte" => compilation.GetSpecialType(SpecialType.System_SByte), "short" => compilation.GetSpecialType(SpecialType.System_Int16),
      "ushort" => compilation.GetSpecialType(SpecialType.System_UInt16), "int" => compilation.GetSpecialType(SpecialType.System_Int32),
      "uint" => compilation.GetSpecialType(SpecialType.System_UInt32), "long" => compilation.GetSpecialType(SpecialType.System_Int64),
      "ulong" => compilation.GetSpecialType(SpecialType.System_UInt64), "float" => compilation.GetSpecialType(SpecialType.System_Single),
      "double" => compilation.GetSpecialType(SpecialType.System_Double), "decimal" => compilation.GetSpecialType(SpecialType.System_Decimal),
      "char" => compilation.GetSpecialType(SpecialType.System_Char), "string" => compilation.GetSpecialType(SpecialType.System_String),
      "object" => compilation.GetSpecialType(SpecialType.System_Object), "System.DateTime" => compilation.GetSpecialType(SpecialType.System_DateTime),
      _ => null,
    };

    private static string? ConversionMethod(SpecialType type) => type switch {
      SpecialType.System_Boolean => "ToBoolean", SpecialType.System_Byte => "ToByte", SpecialType.System_SByte => "ToSByte", SpecialType.System_Int16 => "ToShort",
      SpecialType.System_UInt16 => "ToUShort", SpecialType.System_Int32 => "ToInteger", SpecialType.System_UInt32 => "ToUInteger", SpecialType.System_Int64 => "ToLong",
      SpecialType.System_UInt64 => "ToULong", SpecialType.System_Single => "ToSingle", SpecialType.System_Double => "ToDouble", SpecialType.System_Decimal => "ToDecimal",
      SpecialType.System_Char => "ToChar", SpecialType.System_String => "ToString", SpecialType.System_DateTime => "ToDate",
      _ => null,
    };

    /// <summary>The expression converted from <paramref name="source"/> to <paramref name="target"/> as VB converts it implicitly; null if VB would not.</summary>
    private string? Convert(ExpressionSyntax expression, ITypeSymbol source, ITypeSymbol target) {
      var type = (target.IsReferenceType ? target.WithNullableAnnotation(NullableAnnotation.None) : target).ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
      if (target is IErrorTypeSymbol || source is IErrorTypeSymbol)
        return null;
      if (IsIntegral(target) && IsFloating(source))
        // By way of int, see VbArithmetic; a decimal is checked by its own conversion.
        return "(" + type + ")" + (source.SpecialType != SpecialType.System_Decimal && target.SpecialType is (SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16) ? "(int)" : "")
          + "global::System.Math.Round(" + expression + ")";
      if (target.SpecialType == SpecialType.System_String && (IsNumeric(source) || source.SpecialType is SpecialType.System_Boolean or SpecialType.System_Char || source.TypeKind == TypeKind.Enum))
        return Operand(expression) + ".ToString()";
      if (IsBoolean(target) && (IsNumeric(source) || source.TypeKind == TypeKind.Enum))
        return Operand(expression) + " != 0";
      if (IsIntegral(target) && source.SpecialType == SpecialType.System_Boolean)
        return "(" + Operand(expression) + " ? " + (target.SpecialType is SpecialType.System_Byte or SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_UInt64 ? type + ".MaxValue" : "(" + type + ")(-1)") + " : (" + type + ")0)";
      if (ConversionMethod(target.SpecialType) is { } method && source.SpecialType is SpecialType.System_String or SpecialType.System_Object or SpecialType.System_Char or SpecialType.System_Boolean
          && !(target.SpecialType == SpecialType.System_Char && source.SpecialType == SpecialType.System_Boolean)) {
        _usings.Add(CompilerServices);
        return "Conversions." + method + "(" + expression + ")";
      }
      if (target.SpecialType == SpecialType.System_String && source.SpecialType == SpecialType.System_DateTime) {
        _usings.Add(CompilerServices);
        return "Conversions.ToString(" + expression + ")";
      }
      if (target.SpecialType == SpecialType.System_String && source is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Char })
        return "new string(" + expression + ")";
      if (target.TypeKind == TypeKind.Enum && (IsString(source) || IsObject(source))) {
        _usings.Add(CompilerServices);
        return "(" + type + ")Conversions." + (ConversionMethod(((INamedTypeSymbol)target).EnumUnderlyingType!.SpecialType) ?? "ToInteger") + "(" + expression + ")";
      }
      // Nullable values, pointers and numbers, and what only a cast can tell.
      if (target is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [{ } underlying] } && !SymbolEqualityComparer.Default.Equals(underlying, source) && this.Convert(expression, source, underlying) is { } inner)
        return inner;
      if (NullableNumber(source) is { } from && NullableNumber(target) is { } to && !(IsFloating(from) && IsIntegral(to)))
        return "(" + type + ")" + Operand(expression);
      if (target.SpecialType is SpecialType.System_IntPtr or SpecialType.System_UIntPtr && (IsIntegral(source) || source.TypeKind == TypeKind.Enum)
          || source.SpecialType is SpecialType.System_IntPtr or SpecialType.System_UIntPtr && (IsIntegral(target) || target.TypeKind == TypeKind.Enum)
          || target is ITypeParameterSymbol && IsObject(source))
        return "(" + type + ")" + Operand(expression);
      if (target.TypeKind == TypeKind.Enum && (IsIntegral(source) || source.TypeKind == TypeKind.Enum) || source.TypeKind == TypeKind.Enum && IsIntegral(target)
          || IsNumeric(target) && IsNumeric(source) || target.SpecialType == SpecialType.System_Char && IsIntegral(source))
        return "(" + type + ")" + Operand(expression);
      if (target.IsReferenceType && (source.SpecialType == SpecialType.System_Object || source.TypeKind is TypeKind.Interface or TypeKind.Class && Derives(target, source)))
        return "(" + type + ")" + Operand(expression);
      if (target.IsValueType && source.SpecialType == SpecialType.System_Object || model.Compilation.ClassifyConversion(source, target) is { IsUserDefined: true, IsExplicit: true })
        return "(" + type + ")" + Operand(expression);
      return null;
    }

    /// <summary>The number type a <c>T?</c> holds.</summary>
    private static ITypeSymbol? NullableNumber(ITypeSymbol type)
      => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [{ } value] } && IsNumeric(value) ? value : null;

    internal static bool Derives(ITypeSymbol type, ITypeSymbol baseType) {
      for (var t = type.BaseType; t is not null; t = t.BaseType)
        if (SymbolEqualityComparer.Default.Equals(t, baseType))
          return true;
      return type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, baseType));
    }

    /// <summary>
    /// A name that two imported namespaces declare. The sources were written against .NET Framework, which lacks the
    /// newer <c>System</c> types (<c>System.Range</c>), so the other one is meant: an alias says so. Of two <c>System</c>
    /// types it is the one the file itself imports, which Visual Basic asks before the project's imports.
    /// </summary>
    private void Ambiguous(SyntaxNode node, Diagnostic diagnostic) {
      if (node is not SimpleNameSyntax name)
        return;
      var candidates = System.Text.RegularExpressions.Regex.Matches(diagnostic.GetMessage(), "'([^']+)'").Select(m => m.Groups[1].Value).Skip(1).ToList();
      var chosen = candidates.Where(c => !c.StartsWith("System.", StringComparison.Ordinal)).ToList();
      if (chosen.Count != 1)
        chosen = candidates.Where(c => c.LastIndexOf('.') is var dot and > 0 && imports.Contains(c[..dot], StringComparer.OrdinalIgnoreCase)).ToList();
      // What MsgBox became.
      if (chosen.Count != 1 && candidates.Contains("System.Windows.Forms.MessageBox"))
        chosen = ["System.Windows.Forms.MessageBox"];
      if (chosen.Count != 1 || _aliases.Contains(name.Identifier.ValueText))
        return;
      _aliases.Add(name.Identifier.ValueText);
      var at = _root.Usings.LastOrDefault()?.Span.End ?? 0;
      if (!this.Overlaps(new(at, 0)))
        _changes.Add(new(new(at, 0), (at == 0 ? "" : "\r\n") + "using " + name.Identifier.ValueText + " = global::" + chosen[0] + ";" + (at == 0 ? "\r\n" : "")));
    }

    private readonly HashSet<string> _aliases = new(StringComparer.Ordinal);
  }
}
