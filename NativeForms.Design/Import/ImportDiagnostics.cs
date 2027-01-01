using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Check the rewritten sources against the toolkit. Only isolate a failing operation we can attribute
/// to the toolkit. Unresolved project and package references need a real build and must not cost code.
/// </summary>
internal static class ImportDiagnostics {
  internal static readonly MetadataReference Toolkit = MetadataReference.CreateFromFile(typeof(Control).Assembly.Location);
  private const string Package = "Hawkynt.NativeForms";
  private const string CompatPackage = WinFormsMapping.CompatPackage;
  internal static readonly MetadataReference Compat = MetadataReference.CreateFromFile(typeof(WinForms.ControlCompat).Assembly.Location);
  private static readonly MetadataReference ChartingReference = MetadataReference.CreateFromFile(typeof(Charting.Chart).Assembly.Location);

  /// <summary>The usings the SDK adds to a project with <c>ImplicitUsings</c> turned on (Microsoft.NET.Sdk).</summary>
  internal const string SdkImplicitUsings = """
    global using global::System;
    global using global::System.Collections.Generic;
    global using global::System.IO;
    global using global::System.Linq;
    global using global::System.Net.Http;
    global using global::System.Threading;
    global using global::System.Threading.Tasks;
    """;

  /// <summary>
  /// Compiles the files and keeps each statement that fails on a toolkit or package member under
  /// <c>#if WINFORMS_ORIGINAL</c>. A method in <paramref name="drawing"/> (by file, the methods whose GDI+ drawing
  /// was converted) is kept whole instead, as its drawing makes sense only together.
  /// </summary>
  /// <param name="unparsedBefore">The files whose original text already had syntax errors; for any other file, a syntax error is the converter's fault.</param>
  /// <param name="referenced">The converted sources of the projects this one references.</param>
  /// <param name="implicitUsings">Whether the project turns on the SDK's implicit usings.</param>
  /// <param name="generated">The project's <c>AdditionalFiles</c> and build properties, for the toolkit's source generators.</param>
  /// <param name="files">The converted sources, by path.</param>
  /// <param name="platform">The references the converted project compiles against.</param>
  /// <param name="report">Receives what the compiler finds.</param>
  /// <param name="token">Cancels the check.</param>
  /// <param name="drawing">By file, the methods whose GDI+ drawing is kept as the original code.</param>
  /// <param name="ports">The ported controls the project uses.</param>
  /// <param name="options">How the sources are parsed: with the constants the project defines.</param>
  internal static void Check(Dictionary<string, string> files, MetadataReference[] platform, MigrationReport report, CancellationToken token,
      IReadOnlySet<string>? unparsedBefore = null, IReadOnlyCollection<string>? referenced = null, IReadOnlyDictionary<string, List<string>>? drawing = null, bool implicitUsings = false,
      GeneratorInputs? generated = null, IReadOnlyList<MetadataReference>? ports = null,
      CSharpParseOptions? options = null) {
    MetadataReference[] references = [.. platform, Toolkit, Compat, .. (ports ?? []).Contains(FrameworkControls.References[0]) ? [] : new[] { ChartingReference }, .. ports ?? []];
    // The converted projects this one references, so their types are not taken for missing ones.
    if (referenced is { Count: > 0 })
      references = [.. references, CSharpCompilation.Create(WinFormsConverter.ReferencedProjects,
        referenced.Select(code => CSharpSyntaxTree.ParseText(code, cancellationToken: token)), references,
        new(OutputKind.DynamicallyLinkedLibrary)).ToMetadataReference()];
    var trees = files.Select(p => CSharpSyntaxTree.ParseText(p.Value, options, p.Key, cancellationToken: token)).ToList();
    if (implicitUsings)
      trees.Add(CSharpSyntaxTree.ParseText(SdkImplicitUsings, cancellationToken: token));
    var compilation = Generate(CSharpCompilation.Create("AfterImport", trees, references, new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true)), generated ?? GeneratorInputs.None, token);
    var kept = KeepUnderivable(files, ref compilation, report, token);
    for (var pass = 0; pass < 4; ++pass) {
      token.ThrowIfCancellationRequested();
      var changed = false;
      var errors = compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.IsInSource && !ImplementedByGenerator(d, token))
        .GroupBy(d => d.Location.SourceTree!).Where(g => files.ContainsKey(g.Key.FilePath)).ToArray();
      foreach (var group in errors) {
        var tree = group.Key;
        var root = tree.GetCompilationUnitRoot(token);
        var model = compilation.GetSemanticModel(tree);
        var text = tree.GetText(token);
        var guards = new Dictionary<StatementSyntax, Diagnostic>();
        var methods = new Dictionary<MethodDeclarationSyntax, Diagnostic>();
        var drawn = drawing?.GetValueOrDefault(tree.FilePath);
        foreach (var error in group) {
          var node = root.FindNode(error.Location.SourceSpan, getInnermostNodeForTie: true);
          if (drawn is not null && node.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault() is { } method
              && drawn.Contains(method.Identifier.ValueText)) {
            if (NativeMemberFailure(model, node, error.Id))
              methods.TryAdd(method, error);
            continue;
          }
          if (node.AncestorsAndSelf().OfType<StatementSyntax>()
              .FirstOrDefault(s => s.Parent is BlockSyntax && s is ExpressionStatementSyntax or IfStatementSyntax || IsDeviceContextUse(s, node)) is not { } statement)
            continue;
          if (!NativeMemberFailure(model, node, error.Id))
            continue;

          guards.TryAdd(statement, error);
        }

        if (guards.Count == 0 && methods.Count == 0)
          continue;
        var changes = new List<TextChange>();
        var newLine = files[tree.FilePath].Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        foreach (var (method, error) in methods.OrderBy(m => m.Key.SpanStart)) {
          var original = method.ToString();
          changes.Add(new(method.Span, $"{newLine}#if {WinFormsFallbacks.OriginalSymbol}{newLine}{original}{newLine}#endif{newLine}"));
          report.Add(new(tree.FilePath, method.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
            method.Identifier.ValueText, MigrationOutcome.NeedsAttention,
            $"Its GDI+ drawing was converted, but {error.GetMessage(System.Globalization.CultureInfo.InvariantCulture)} Converted declaration kept under #if {WinFormsFallbacks.OriginalSymbol}.") {
              Original = original,
            });
          drawn!.Remove(method.Identifier.ValueText);
        }
        foreach (var (statement, error) in guards.OrderBy(g => g.Key.SpanStart)) {
          if (statement.Ancestors().OfType<StatementSyntax>().Any(guards.ContainsKey))
            continue;
          var original = statement.ToString();
          changes.Add(new(statement.Span, $"{newLine}#if {WinFormsFallbacks.OriginalSymbol}{newLine}{original}{newLine}#endif{newLine}"));
          report.Add(new(tree.FilePath, statement.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
            GroupItems(error) is null ? error.Id : GroupItemsName, MigrationOutcome.NeedsAttention,
            $"{GroupItems(error) ?? error.GetMessage(System.Globalization.CultureInfo.InvariantCulture)} Original statement kept under #if {WinFormsFallbacks.OriginalSymbol}.") {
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
    foreach (var error in compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.IsInSource && files.ContainsKey(d.Location.SourceTree!.FilePath)
                 && !ImplementedByGenerator(d, token))) {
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
      if (error.Id is "CS0246" or "CS0103" or "CS0426" && kept.FirstOrDefault(k => message.Contains($"'{k}'", StringComparison.Ordinal)) is { } gone)
        message = $"'{gone}' is only there under #if {WinFormsFallbacks.OriginalSymbol}, see its own entry.";
      if (GroupItems(error) is { } view) {
        report.Add(new(line.Path, line.StartLinePosition.Line + 1, GroupItemsName, MigrationOutcome.NeedsAttention, view));
        continue;
      }
      if (AddedResult(error, compilation, token) is var (add, instead)) {
        report.Add(new(line.Path, line.StartLinePosition.Line + 1, add, MigrationOutcome.NeedsAttention, instead));
        continue;
      }
      report.Add(new(line.Path, line.StartLinePosition.Line + 1, error.Id, MigrationOutcome.NeedsAttention,
        (fault ? "The converter left code that does not parse; this is a converter fault, please report it with the original file. " : "Check after restoring the project. ") + message));
    }
  }

  private const string GroupItemsName = "ListViewGroup.Items";

  /// <summary>
  /// What to do where code passes a group's items on as a <c>ListViewItemCollection</c> (#1182): in Windows Forms the
  /// items of a list and of a group are one type, here a group's are a view of the list's.
  /// </summary>
  /// <returns>The report's text, or <see langword="null"/> for another error.</returns>
  private static string? GroupItems(Diagnostic error)
    => error.Id is "CS1503" or "CS0029" or "CS0266" && error.GetMessage(System.Globalization.CultureInfo.InvariantCulture) is var message
      && message.Contains("ListViewGroup.GroupItemCollection'", StringComparison.Ordinal) && message.Contains("ObservableList<", StringComparison.Ordinal)
        ? "The items of a ListViewGroup are a read-only view of the list's items, not a list of their own, so they do not fit a ListViewItemCollection. "
          + "Take IReadOnlyList<ListViewItem> where the code only reads, which fits both; to add an item to the group, set its Group and add it to the list's Items."
        : null;

  /// <summary>
  /// What to do where code uses the result of a collection's <c>Add</c> (#1182): in Windows Forms it is the position of
  /// the new entry, or the new item of a list view; the toolkit's lists return nothing.
  /// </summary>
  /// <returns>The member and the report's text, or <see langword="null"/> for another error.</returns>
  private static (string Member, string Detail)? AddedResult(Diagnostic error, Compilation compilation, CancellationToken token) {
    if (error.Id is not ("CS0019" or "CS0023" or "CS0029" or "CS0815" or "CS1503"))
      return null;
    var tree = error.Location.SourceTree!;
    var node = tree.GetRoot(token).FindNode(error.Location.SourceSpan, getInnermostNodeForTie: true);
    SemanticModel? model = null;
    foreach (var call in node.DescendantNodesAndSelf(static n => n is not AnonymousFunctionExpressionSyntax).OfType<InvocationExpressionSyntax>()) {
      if (call.Parent is ExpressionStatementSyntax || call.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" })
        continue;
      model ??= compilation.GetSemanticModel(tree);
      if (model.GetSymbolInfo(call, token).Symbol is not IMethodSymbol { ReturnsVoid: true, ContainingType: { Name: "ObservableList" or "TableLayoutStyleCollection", TypeArguments: [var entry] } list }
          || !list.ContainingNamespace.ToDisplayString().StartsWith("Hawkynt.NativeForms", StringComparison.Ordinal))
        continue;
      return ($"{list.Name}<{entry.Name}>.Add", "Add returns nothing. " + (entry.Name == "ListViewItem"
        ? "In Windows Forms it returns the new item: create the item in a variable first, add it, and go on with the item itself."
        : "In Windows Forms it returns the position of the new entry: read it after the call, as Count - 1, or with IndexOf where the list is sorted."));
    }

    return null;
  }

  /// <summary>
  /// Keeps each class that derives from a toolkit type nothing can derive from (<see cref="SealedTypes"/>) under
  /// <c>#if WINFORMS_ORIGINAL</c>, all its parts, with a report entry that says why and what to do instead (#1175).
  /// </summary>
  /// <returns>The names of those classes.</returns>
  private static List<string> KeepUnderivable(Dictionary<string, string> files, ref Compilation compilation, MigrationReport report, CancellationToken token) {
    var kept = new List<string>();
    var parts = new HashSet<SyntaxNode>();
    foreach (var tree in compilation.SyntaxTrees.Where(t => files.ContainsKey(t.FilePath))) {
      SemanticModel? model = null;
      foreach (var node in tree.GetRoot(token).DescendantNodes(static n => n is not (StatementSyntax or ExpressionSyntax))) {
        if (node is not TypeDeclarationSyntax { BaseList.Types: [{ Type: var written }, ..] } declaration || node is not (ClassDeclarationSyntax or RecordDeclarationSyntax))
          continue;
        model ??= compilation.GetSemanticModel(tree);
        if (model.GetTypeInfo(written, token).Type is not INamedTypeSymbol type || !IsPackage(type.ContainingAssembly?.Name) || SealedTypes.Obstacle(type) is not { } why
            || model.GetDeclaredSymbol(declaration, token) is not INamedTypeSymbol symbol)
          continue;

        kept.Add(symbol.Name);
        foreach (var reference in symbol.DeclaringSyntaxReferences)
          if (files.ContainsKey(reference.SyntaxTree.FilePath))
            parts.Add(reference.GetSyntax(token));
        report.Add(new(tree.FilePath, declaration.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1, symbol.Name, MigrationOutcome.NeedsAttention,
          $"It derives from {SealedTypes.Name(type)}, which {why} in NativeForms. {SealedTypes.WayOut(type)} Original declaration kept under #if {WinFormsFallbacks.OriginalSymbol}.") {
            Original = declaration.ToString(),
          });
      }
    }

    foreach (var file in parts.Where(p => !p.Ancestors().Any(parts.Contains)).GroupBy(static p => p.SyntaxTree)) {
      var newLine = files[file.Key.FilePath].Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
      var text = file.Key.GetText(token).WithChanges(file.OrderBy(static p => p.SpanStart).SelectMany(p => {
        // With the comments before it, unless a directive stands among them.
        var from = p.GetLeadingTrivia().Any(static t => t.IsDirective) ? p.SpanStart : p.FullSpan.Start;
        return new TextChange[] { new(new(from, 0), $"{newLine}#if {WinFormsFallbacks.OriginalSymbol}{newLine}"), new(new(p.Span.End, 0), $"{newLine}#endif{newLine}") };
      }));
      files[file.Key.FilePath] = text.ToString();
      compilation = compilation.ReplaceSyntaxTree(file.Key, file.Key.WithChangedText(text));
    }

    return kept;
  }

  /// <summary>
  /// Whether <paramref name="statement"/> is the <c>using</c> around a <c>GetHdc()</c> (#1030): what it does with the
  /// Win32 device context has no meaning without it, so it is kept aside as a whole.
  /// </summary>
  private static bool IsDeviceContextUse(StatementSyntax statement, SyntaxNode failing)
    => statement is UsingStatementSyntax { Parent: BlockSyntax }
      && failing.AncestorsAndSelf().OfType<MemberAccessExpressionSyntax>().Any(a => a.Name.Identifier.ValueText == "GetHdc");

  /// <summary>
  /// Whether the error is a <c>[LibraryImport]</c> partial method without its implementation (CS8795): the SDK's
  /// generator writes it in the real build, the check does not run that generator (#620).
  /// </summary>
  internal static bool ImplementedByGenerator(Diagnostic error, CancellationToken token)
    => error.Id == "CS8795" && error.Location.SourceTree is { } tree
      && tree.GetRoot(token).FindNode(error.Location.SourceSpan).FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } method
      && method.AttributeLists.SelectMany(l => l.Attributes).Any(a => (a.Name is QualifiedNameSyntax q ? q.Right : a.Name).ToString() is "LibraryImport" or "LibraryImportAttribute");

  /// <summary>
  /// Runs the generators the toolkit package adds to a converted project's build, so the check sees what they
  /// declare (a form's <c>…Assets</c>, a <c>Strings.resx</c> accessor) as the real build does (#577).
  /// </summary>
  private static Compilation Generate(Compilation compilation, GeneratorInputs inputs, CancellationToken token) {
    GeneratorDriver driver = CSharpGeneratorDriver.Create(
      [new ResxAccessorGenerator().AsSourceGenerator(), new FormResourceGenerator().AsSourceGenerator(),
       new BindableMemberGenerator().AsSourceGenerator(), new PropertyGridGenerator().AsSourceGenerator()],
      additionalTexts: inputs.Files, optionsProvider: new BuildProperties(inputs));
    driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, token);
    return output;
  }

  private sealed class BuildProperties(GeneratorInputs inputs) : AnalyzerConfigOptionsProvider {
    public override AnalyzerConfigOptions GlobalOptions { get; } = new Properties(inputs);
    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => this.GlobalOptions;
    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => this.GlobalOptions;
  }

  private sealed class Properties(GeneratorInputs inputs) : AnalyzerConfigOptions {
    public override bool TryGetValue(string key, out string value) {
      value = key switch {
        "build_property.RootNamespace" => inputs.RootNamespace,
        "build_property.ProjectDir" => inputs.ProjectDirectory,
        _ => "",
      };
      return value.Length > 0;
    }
  }

  private static bool IsPackage(string? assembly) => assembly is Package or CompatPackage or WinFormsMapping.ChartingPackage or FrameworkControls.ChartingCompat or FrameworkControls.Diagrams
    or FrameworkControls.DiagramsCompat || WinFormsPort.Find(assembly) is not null;

  private static bool NativeMemberFailure(SemanticModel model, SyntaxNode node, string id) {
    if (id == "CS0103" && node.Parent is AssignmentExpressionSyntax add && add.IsKind(SyntaxKind.AddAssignmentExpression)
        && model.GetSymbolInfo(add.Left).Symbol is IEventSymbol { ContainingAssembly.Name: { } declaring } && IsPackage(declaring))
      return true;
    // A bare name (`RecreateHandle()`, `TopLevel = false`) a WinForms base had and the toolkit base does not (#770). A
    // name that may be a type or a namespace (`NoteStore.Add`) may come from a reference only the real build resolves.
    if (id == "CS0103" && node is IdentifierNameSyntax name && !SyntaxFacts.IsInTypeOnlyContext(name)
        && name.Parent is not QualifiedNameSyntax && !(name.Parent is MemberAccessExpressionSyntax qualifier && qualifier.Expression == name)
        && InheritsFromPackage(model.GetEnclosingSymbol(node.SpanStart)?.ContainingType))
      return true;
    if (id is not ("CS1061" or "CS0117" or "CS0200" or "CS0122" or "CS1501" or "CS1503" or "CS0029" or "CS0123" or "CS0079" or "CS1656" or "CS0021"))
      return false;
    foreach (var access in node.AncestorsAndSelf().OfType<MemberAccessExpressionSyntax>())
      if (InheritsFromPackage(model.GetTypeInfo(access.Expression).Type as INamedTypeSymbol))
        return true;
    return false;

    static bool InheritsFromPackage(INamedTypeSymbol? type) {
      for (; type is not null; type = type.BaseType)
        if (IsPackage(type.ContainingAssembly?.Name))
          return true;
      return false;
    }
  }
}

/// <summary>What a converted project's build hands its source generators: the <c>AdditionalFiles</c> and the build properties they read.</summary>
/// <param name="Files">The <c>AdditionalFiles</c>, such as the converted <c>.resx</c> files.</param>
/// <param name="RootNamespace">The project's <c>RootNamespace</c>.</param>
/// <param name="ProjectDirectory">The project's folder, ending in a separator, as MSBuild's <c>ProjectDir</c>.</param>
internal sealed record GeneratorInputs(IReadOnlyList<AdditionalText> Files, string RootNamespace, string ProjectDirectory) {
  /// <summary>No additional files and no properties, for sources checked without a project.</summary>
  internal static readonly GeneratorInputs None = new([], "", "");

  /// <summary>The additional files read from disk now, so the check sees them as the build will.</summary>
  internal static GeneratorInputs FromFiles(IEnumerable<string> paths, string rootNamespace, string projectDirectory)
    => new([.. paths.Where(File.Exists).Select(p => (AdditionalText)new FileText(p, File.ReadAllText(p)))], rootNamespace,
      Path.EndsInDirectorySeparator(projectDirectory) ? projectDirectory : projectDirectory + Path.DirectorySeparatorChar);

  private sealed class FileText(string path, string text) : AdditionalText {
    private readonly SourceText _text = SourceText.From(text);
    public override string Path => path;
    public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
  }
}
