using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Rename;

namespace Hawkynt.NativeForms.Design;

/// <summary>What a rename also changes besides the symbol's references.</summary>
public sealed record DesignRenameOptions {
  /// <summary>Whether the old name is also replaced inside comments.</summary>
  public bool InComments { get; init; }

  /// <summary>Whether the old name is also replaced inside string literals.</summary>
  public bool InStrings { get; init; }

  /// <summary>Whether a method's overloads are renamed with it.</summary>
  public bool Overloads { get; init; }
}

/// <summary>
/// The outcome of a semantic rename: every file it changes with its new text, the conflicts that refuse it, and the
/// file renames it offers when a type is renamed.
/// </summary>
public sealed class DesignRenameResult {
  internal DesignRenameResult(string oldName, string newName, IReadOnlyDictionary<string, string> files, IReadOnlyList<string> conflicts,
      IReadOnlyList<(string From, string To)> fileRenames, Solution? newSolution = null) {
    this.NewSolution = newSolution;
    this.OldName = oldName;
    this.NewName = newName;
    this.Files = files;
    this.Conflicts = conflicts;
    this.FileRenames = fileRenames;
  }

  /// <summary>The symbol's name before.</summary>
  public string OldName { get; }

  /// <summary>The new name.</summary>
  public string NewName { get; }

  /// <summary>The new text of each file the rename changes, by full path.</summary>
  public IReadOnlyDictionary<string, string> Files { get; }

  internal IReadOnlyDictionary<string, string> Originals { get; init; } = new Dictionary<string, string>();

  /// <summary>Why the rename is refused (an invalid name, a name that clashes with another symbol); empty when it is not.</summary>
  public IReadOnlyList<string> Conflicts { get; }

  /// <summary>
  /// For a renamed type, the files named after it (<c>MyForm.cs</c>, <c>MyForm.Designer.cs</c>) and the names they
  /// would take; the host offers them.
  /// </summary>
  public IReadOnlyList<(string From, string To)> FileRenames { get; }

  /// <summary>The renamed solution, for the editor's own file.</summary>
  internal Solution? NewSolution { get; }

  /// <summary>Whether the rename can be applied.</summary>
  public bool Succeeded => this.Conflicts.Count == 0;
}

/// <summary>Roslyn's <see cref="Renamer"/> with the conflicts it leaves read from the compiler's new errors.</summary>
internal static class DesignRename {
  /// <summary>Renames a symbol across the solution.</summary>
  public static async Task<DesignRenameResult> RenameAsync(Solution solution, ISymbol symbol, string newName, DesignRenameOptions? options, CancellationToken cancellationToken) {
    options ??= new();
    var oldName = symbol.Name;

    // A generated resource accessor (Strings.Greeting) is renamed through its key (#230).
    if (await ResourceKeyRefactoring.RenameAccessorAsync(solution, symbol, newName, cancellationToken) is { } resource)
      return resource;

    if (Invalid(newName) is { } invalid)
      return new(oldName, newName, new Dictionary<string, string>(), [invalid], []);

    var renamed = await Renamer.RenameSymbolAsync(solution, symbol,
      new SymbolRenameOptions(RenameOverloads: options.Overloads, RenameInStrings: options.InStrings, RenameInComments: options.InComments),
      newName, cancellationToken);

    var changes = renamed.GetChanges(solution);
    var changed = changes.GetProjectChanges().SelectMany(p => p.GetChangedDocuments(onlyGetDocumentsWithTextChanges: true)).ToList();
    Dictionary<string, string> files = new(StringComparer.Ordinal);
    Dictionary<string, string> originals = new(StringComparer.Ordinal);
    foreach (var id in changed)
      if (renamed.GetDocument(id) is { FilePath: { } path } document) {
        files[path] = (await document.GetTextAsync(cancellationToken)).ToString();
        originals[path] = (await solution.GetDocument(id)!.GetTextAsync(cancellationToken)).ToString();
      }

    List<string> conflicts = [];
    foreach (var projectId in changed.Select(d => d.ProjectId).Distinct())
      conflicts.AddRange(await NewErrorsAsync(solution.GetProject(projectId)!, renamed.GetProject(projectId)!, cancellationToken));

    return new(oldName, newName, files, conflicts, symbol is INamedTypeSymbol ? FileRenames(solution, symbol, oldName, newName.TrimStart('@')) : [], renamed) {
      Originals = originals,
    };
  }

  /// <summary>Why a name cannot be an identifier, or <see langword="null"/>.</summary>
  internal static string? Invalid(string name) {
    var bare = name.StartsWith('@') ? name[1..] : name;
    if (!SyntaxFacts.IsValidIdentifier(bare))
      return $"'{name}' is not a valid identifier.";

    return !name.StartsWith('@') && (SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None) ? $"'{name}' is a keyword." : null;
  }

  /// <summary>
  /// The compiler errors the rename adds: a name that now clashes (CS0102 a duplicate member, CS0128 a duplicate local,
  /// CS0136 a local hiding another, CS0111 a duplicate signature) or binds differently.
  /// </summary>
  internal static async Task<IEnumerable<string>> NewErrorsAsync(Project before, Project after, CancellationToken cancellationToken) {
    static Dictionary<string, int> Count(IEnumerable<Diagnostic> errors) => errors.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.Count());

    var old = await before.GetCompilationAsync(cancellationToken);
    var now = await after.GetCompilationAsync(cancellationToken);
    if (old is null || now is null)
      return [];

    var oldErrors = Count(old.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error));
    var newErrors = now.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    return newErrors.GroupBy(e => e.Id)
      .Where(g => g.Count() > oldErrors.GetValueOrDefault(g.Key))
      .SelectMany(g => g.Select(e => e.GetMessage(System.Globalization.CultureInfo.InvariantCulture)).Distinct())
      .ToList();
  }

  /// <summary>The files named after a renamed type, the partial halves included.</summary>
  private static List<(string From, string To)> FileRenames(Solution solution, ISymbol type, string oldName, string newName) {
    List<(string, string)> renames = [];
    foreach (var location in type.Locations.Where(l => l.IsInSource))
      if (solution.GetDocument(location.SourceTree) is { FilePath: { } path }) {
        var name = Path.GetFileName(path);
        if (name.StartsWith(oldName + ".", StringComparison.Ordinal))
          renames.Add((path, Path.Combine(Path.GetDirectoryName(path)!, newName + name[oldName.Length..])));
      }

    return [.. renames.Distinct()];
  }

  /// <summary>The source symbol at a position (or just before it, at a word's end), or <see langword="null"/>.</summary>
  public static async Task<ISymbol?> SymbolAtAsync(Document document, int position, CancellationToken cancellationToken) {
    foreach (var at in new[] { position, position - 1 }) {
      if (at < 0)
        continue;

      var symbol = await SymbolFinder.FindSymbolAtPositionAsync(document, at, cancellationToken);
      if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.Destructor } constructor)
        symbol = constructor.ContainingType;
      if (symbol is not null && symbol.Locations.Any(l => l.IsInSource) && !symbol.IsImplicitlyDeclared)
        return symbol;
    }

    return null;
  }
}

/// <summary>
/// The designer's <c>(Name)</c> rename done semantically: Roslyn renames the component's field across the project, so
/// the code-behind changes only where it means that field (a parameter of the same name stays), and a clash refuses
/// the rename. The designer file itself is renamed the designer's way, banner comments and <c>Name</c> value
/// included. Set it as <see cref="DesignerCommands.Renamer"/>; without it the rename is syntactic.
/// </summary>
/// <param name="workspace">The project's workspace.</param>
/// <param name="designerFile">The <c>.Designer.cs</c>.</param>
/// <param name="codeFile">The code-behind (<c>MyForm.cs</c>), which need not exist.</param>
public sealed class DesignComponentRenamer(DesignWorkspace workspace, string designerFile, string codeFile) {
  /// <summary>The workspace.</summary>
  public DesignWorkspace Workspace { get; } = workspace ?? throw new ArgumentNullException(nameof(workspace));

  /// <summary>The designer file, as a full path.</summary>
  public string DesignerFile { get; } = Path.GetFullPath(designerFile);

  /// <summary>The code-behind, as a full path.</summary>
  public string CodeFile { get; } = Path.GetFullPath(codeFile);

  /// <summary>
  /// Applies a rename made in the code view to the designer's history when it renamed one of the components: the
  /// designer file is renamed the designer's way, the code-behind takes the editor's text, as one undo step.
  /// </summary>
  /// <param name="history">The designer's history.</param>
  /// <param name="result">The rename, from <see cref="DesignCodeServices.Renamed"/>.</param>
  /// <param name="codeText">The code-behind's text now (the editor's); <see langword="null"/> takes the rename's.</param>
  /// <returns>Whether the rename was a component's and was applied.</returns>
  public bool Apply(DesignHistory history, DesignRenameResult result, string? codeText = null) {
    ArgumentNullException.ThrowIfNull(history);
    ArgumentNullException.ThrowIfNull(result);
    if (!result.Succeeded || result.OldName == result.NewName || history.Document.FindComponent(result.OldName) is null)
      return false;

    // The designer file the designer's way (field, InitializeComponent, banner comments, Name value); Roslyn's
    // result is what the rename did to the other files.
    var designer = CodeBehind.Rename(history.Text, history.Document.Header, result.OldName, result.NewName, designerExtras: true);
    var code = codeText ?? result.Files.GetValueOrDefault(this.CodeFile, history.CodeBehind ?? "");
    return history.Replace("Rename " + result.OldName, designer, history.CodeBehind is null && codeText is null ? null : code);
  }

  /// <summary>
  /// Renames a component's field with the two files' current texts (pushed into the workspace first) and returns
  /// the result; <see langword="null"/> when the field is not found, so the caller falls back to the syntactic rename.
  /// </summary>
  public DesignRenameResult? Rename(string designerText, string? codeText, string component, string newName)
    => Task.Run(() => this.RenameAsync(designerText, codeText, component, newName, CancellationToken.None)).GetAwaiter().GetResult();

  /// <inheritdoc cref="Rename"/>
  public async Task<DesignRenameResult?> RenameAsync(string designerText, string? codeText, string component, string newName, CancellationToken cancellationToken) {
    this.Workspace.UpdateText(this.DesignerFile, designerText);
    if (codeText is not null)
      this.Workspace.UpdateText(this.CodeFile, codeText);

    if (this.Workspace.FindDocument(this.DesignerFile) is not { } document
        || await document.GetSyntaxRootAsync(cancellationToken) is not { } root
        || await document.GetSemanticModelAsync(cancellationToken) is not { } model)
      return null;

    var declarator = root.DescendantNodes().OfType<VariableDeclaratorSyntax>()
      .FirstOrDefault(v => v.Identifier.ValueText == component && v.Parent?.Parent is FieldDeclarationSyntax);
    if (declarator is null || model.GetDeclaredSymbol(declarator, cancellationToken) is not IFieldSymbol field)
      return null;

    return await DesignRename.RenameAsync(document.Project.Solution, field, newName, null, cancellationToken);
  }
}
