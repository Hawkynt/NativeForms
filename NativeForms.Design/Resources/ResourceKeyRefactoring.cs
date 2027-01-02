using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>How code uses a resource key.</summary>
public enum ResourceKeyUsageKind {
  /// <summary>The generated accessor: <c>Strings.Greeting</c> (or <c>Strings.Images.Logo</c>).</summary>
  Accessor,

  /// <summary>The key constant: <c>Strings.Keys.Greeting</c>.</summary>
  KeyConstant,

  /// <summary>A lookup by a string literal: <c>Strings.GetString("Greeting")</c>, <c>resources.GetString("Greeting")</c>.</summary>
  Lookup,
}

/// <summary>One use of a resource key in code; line and column are 1-based.</summary>
/// <param name="File">The file, as a full path.</param>
/// <param name="Line">The 1-based line.</param>
/// <param name="Column">The 1-based column.</param>
/// <param name="Kind">How the key is used.</param>
/// <param name="LineText">The line, trimmed, for a list of uses.</param>
public sealed record ResourceKeyUsage(string File, int Line, int Column, ResourceKeyUsageKind Kind, string LineText) {
  internal TextSpan Span { get; init; }

  internal DocumentId? Document { get; init; }
}

/// <summary>A key rename computed over the code: the new text of every file it changes, or why it is refused.</summary>
public sealed class ResourceKeyRename {
  internal ResourceKeyRename(string oldKey, string newKey, IReadOnlyDictionary<string, string> files, IReadOnlyDictionary<string, string> originals,
      IReadOnlyList<ResourceKeyUsage> usages, IReadOnlyList<string> conflicts, Solution? newSolution = null) {
    this.NewSolution = newSolution;
    this.OldKey = oldKey;
    this.NewKey = newKey;
    this.Files = files;
    this.Originals = originals;
    this.Usages = usages;
    this.Conflicts = conflicts;
  }

  /// <summary>The key before.</summary>
  public string OldKey { get; }

  /// <summary>The key after.</summary>
  public string NewKey { get; }

  /// <summary>The new text of each code file the rename changes, by full path.</summary>
  public IReadOnlyDictionary<string, string> Files { get; }

  /// <summary>The text of each of those files before, for undo.</summary>
  public IReadOnlyDictionary<string, string> Originals { get; }

  /// <summary>The uses the rename changes.</summary>
  public IReadOnlyList<ResourceKeyUsage> Usages { get; }

  /// <summary>Why the rename is refused; empty when it is not.</summary>
  public IReadOnlyList<string> Conflicts { get; }

  /// <summary>Whether the rename can be applied.</summary>
  public bool Succeeded => this.Conflicts.Count == 0;

  /// <summary>The solution with the code and the <c>.resx</c> files renamed.</summary>
  internal Solution? NewSolution { get; }
}

/// <summary>
/// Renaming a resource key safely (#230): every culture file, every use of the generated accessor
/// (<c>Strings.Greeting</c>, <c>Strings.Keys.Greeting</c>, <c>Strings.Images.Logo</c>) and every lookup by a
/// string literal (<c>GetString("Greeting")</c>) across the project, found with Roslyn. A rename to a key that
/// exists, to a name whose accessor would clash, or one that leaves the project with new compile errors is
/// refused.
/// </summary>
/// <example>
/// <code>
/// var rename = await ResourceKeyRefactoring.PlanRenameAsync(workspace.CurrentSolution, table, "Greeting", "WelcomeText");
/// if (rename.Succeeded) {
///   table.RenameKey("Greeting", "WelcomeText");
///   foreach (var (file, text) in rename.Files)
///     File.WriteAllText(file, text);
/// }
/// </code>
/// </example>
public static class ResourceKeyRefactoring {
  private const string GeneratorName = "NativeForms.Generators.ResxAccessorGenerator";
  private static readonly HashSet<string> _LookupMethods = new(StringComparer.Ordinal) { "GetString", "GetObject", "GetStream" };

  /// <summary>Finds every use of a key of a resource set in the solution's code (generated code excluded).</summary>
  public static async Task<IReadOnlyList<ResourceKeyUsage>> FindUsagesAsync(Solution solution, ResourceTable table, string key, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(solution);
    ArgumentNullException.ThrowIfNull(table);
    ArgumentException.ThrowIfNullOrEmpty(key);
    var all = await FindAllUsagesAsync(solution, table, [key], cancellationToken);
    return all.GetValueOrDefault(key) ?? [];
  }

  /// <summary>Finds the uses of several keys at once (the grid's count column), keyed by resource key.</summary>
  public static async Task<IReadOnlyDictionary<string, IReadOnlyList<ResourceKeyUsage>>> FindAllUsagesAsync(Solution solution, ResourceTable table,
      IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(solution);
    ArgumentNullException.ThrowIfNull(table);
    ArgumentNullException.ThrowIfNull(keys);
    var result = keys.ToDictionary(k => k, _ => new List<ResourceKeyUsage>(), StringComparer.Ordinal);
    foreach (var project in solution.Projects) {
      if (await project.GetCompilationAsync(cancellationToken) is not { } compilation)
        continue;

      var accessor = AccessorClass(compilation, table);
      foreach (var key in keys) {
        if (accessor is null)
          continue;

        foreach (var (symbol, kind) in AccessorSymbols(accessor, key))
          foreach (var reference in await SymbolFinder.FindReferencesAsync(symbol, solution, ImmutableHashSet.Create(project.Documents.ToArray()), cancellationToken))
            foreach (var location in reference.Locations)
              if (!location.IsImplicit && location.Document is { FilePath: not null } document && document is not SourceGeneratedDocument)
                result[key].Add(await UsageAsync(document, location.Location.SourceSpan, kind, cancellationToken));
      }

      foreach (var document in project.Documents) {
        if (document.FilePath is null || await document.GetTextAsync(cancellationToken) is not { } text)
          continue;

        var source = text.ToString();
        var wanted = keys.Where(k => source.Contains(SymbolDisplay.FormatLiteral(k, quote: true), StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        if (wanted.Count == 0
            || await document.GetSyntaxRootAsync(cancellationToken) is not { } root
            || await document.GetSemanticModelAsync(cancellationToken) is not { } model)
          continue;

        foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
          if (invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression is not LiteralExpressionSyntax { Token.Value: string literal } argument
              || !wanted.Contains(literal) || !IsLookup(model, invocation, accessor, cancellationToken))
            continue;

          result[literal].Add(await UsageAsync(document, argument.Span, ResourceKeyUsageKind.Lookup, cancellationToken));
        }
      }
    }

    return result.ToDictionary(p => p.Key, p => (IReadOnlyList<ResourceKeyUsage>)[.. p.Value.DistinctBy(u => (u.File, u.Span)).OrderBy(u => u.File, StringComparer.Ordinal).ThenBy(u => u.Span.Start)],
      StringComparer.Ordinal);
  }

  /// <summary>
  /// Computes a key rename over the code. Nothing is written: the caller renames the key in the table and
  /// writes <see cref="ResourceKeyRename.Files"/>, and puts <see cref="ResourceKeyRename.Originals"/> back on undo.
  /// </summary>
  public static async Task<ResourceKeyRename> PlanRenameAsync(Solution solution, ResourceTable table, string key, string newKey, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(solution);
    ArgumentNullException.ThrowIfNull(table);
    ArgumentException.ThrowIfNullOrEmpty(key);
    ArgumentNullException.ThrowIfNull(newKey);
    var empty = new Dictionary<string, string>();
    List<string> conflicts = [];
    if (string.IsNullOrWhiteSpace(newKey))
      conflicts.Add("A key cannot be empty.");
    else if (newKey != key && table.Keys.Contains(newKey))
      conflicts.Add($"A resource '{newKey}' already exists.");
    if (!table.Keys.Contains(key))
      conflicts.Add($"There is no resource '{key}'.");
    if (conflicts.Count > 0 || newKey == key)
      return new(key, newKey, empty, empty, [], conflicts);

    var usages = await FindUsagesAsync(solution, table, key, cancellationToken);
    var newMember = AccessorName(newKey);
    foreach (var project in solution.Projects)
      if (await project.GetCompilationAsync(cancellationToken) is { } compilation && AccessorClass(compilation, table) is { } accessor
          && accessor.GetMembers(newMember).Any() && !AccessorSymbols(accessor, key).Any(s => s.Symbol.Name == newMember))
        conflicts.Add($"'{newKey}' would be accessed as '{accessor.Name}.{newMember}', which exists already.");

    // The edits, per document.
    var changed = solution;
    Dictionary<string, string> files = new(StringComparer.Ordinal);
    Dictionary<string, string> originals = new(StringComparer.Ordinal);
    foreach (var group in usages.GroupBy(u => u.Document!)) {
      var document = solution.GetDocument(group.Key)!;
      var text = await document.GetTextAsync(cancellationToken);
      var edits = group.Select(u => new TextChange(u.Span, u.Kind == ResourceKeyUsageKind.Lookup ? SymbolDisplay.FormatLiteral(newKey, quote: true) : newMember));
      var updated = text.WithChanges(edits);
      changed = changed.WithDocumentText(document.Id, updated);
      files[document.FilePath!] = updated.ToString();
      originals[document.FilePath!] = text.ToString();
    }

    // The .resx files the compiler sees, so the generated accessor follows and the check below means something.
    var resx = new HashSet<string>(table.Cultures.Select(c => Path.GetFullPath(table.Set.PathOf(c))).Prepend(Path.GetFullPath(table.Set.PathOf(null))), StringComparer.OrdinalIgnoreCase);
    foreach (var project in solution.Projects)
      foreach (var additional in project.AdditionalDocuments)
        if (additional.FilePath is { } path && resx.Contains(Path.GetFullPath(path)) && await additional.GetTextAsync(cancellationToken) is { } text) {
          var renamed = RenameInResx(text.ToString(), key, newKey);
          if (renamed is not null)
            changed = changed.WithAdditionalDocumentText(additional.Id, SourceText.From(renamed));
        }

    if (conflicts.Count == 0)
      foreach (var projectId in solution.ProjectIds)
        conflicts.AddRange(await DesignRename.NewErrorsAsync(solution.GetProject(projectId)!, changed.GetProject(projectId)!, cancellationToken));

    return new(key, newKey, files, originals, usages, conflicts, changed);
  }

  /// <summary>
  /// A rename started on a generated accessor member in code (F2 on <c>Strings.Greeting</c>): the key is
  /// renamed to the new name in every culture file and every use, as <see cref="PlanRenameAsync"/> does; the
  /// result's files include the <c>.resx</c> files. <see langword="null"/> when the symbol is no accessor member.
  /// </summary>
  internal static async Task<DesignRenameResult?> RenameAccessorAsync(Solution solution, ISymbol symbol, string newName, CancellationToken cancellationToken) {
    var accessor = symbol.ContainingType is { Name: "Keys" or "Images", ContainingType: { } outer } ? outer : symbol.ContainingType;
    if (accessor is null || !IsGenerated(accessor) || symbol is not (IPropertySymbol or IFieldSymbol))
      return null;

    var key = KeyConstants(accessor).Where(c => c.Name == symbol.Name).Select(c => c.Value).FirstOrDefault();
    var resx = solution.Projects.SelectMany(p => p.AdditionalDocuments).Select(d => d.FilePath)
      .Where(f => f is not null && f.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
      .Select(f => ResxCultureSet.Of(f!))
      .FirstOrDefault(set => AccessorName(set.BaseName).TrimStart('@') == accessor.Name && File.Exists(set.PathOf(null)));
    if (key is null || resx is null)
      return null;

    var newKey = newName.TrimStart('@');
    ResourceTable table;
    try {
      table = ResourceTable.Load(resx);
    } catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException) {
      return new(symbol.Name, newName, new Dictionary<string, string>(), [$"{Path.GetFileName(resx.PathOf(null))} could not be read: {e.Message}"], []);
    }

    if (DesignRename.Invalid(newName) is { } invalid)
      return new(symbol.Name, newName, new Dictionary<string, string>(), [invalid], []);

    var rename = await PlanRenameAsync(solution, table, key, newKey, cancellationToken);
    if (!rename.Succeeded)
      return new(symbol.Name, newName, new Dictionary<string, string>(), rename.Conflicts, []);

    Dictionary<string, string> files = new(rename.Files, StringComparer.Ordinal);
    Dictionary<string, string> originals = new(rename.Originals, StringComparer.Ordinal);
    foreach (var culture in table.Cultures.Prepend(null))
      if (table.Document(culture) is { } document && document.Contains(key)) {
        originals[Path.GetFullPath(resx.PathOf(culture))] = document.ToText();
        document.Rename(key, newKey);
        files[Path.GetFullPath(resx.PathOf(culture))] = document.ToText();
      }

    return new(symbol.Name, newName, files, [], [], rename.NewSolution) { Originals = originals };
  }

  private static bool IsGenerated(INamedTypeSymbol type)
    => type.GetAttributes().Any(a => a.AttributeClass?.Name == "GeneratedCodeAttribute" && a.ConstructorArguments.FirstOrDefault().Value as string == GeneratorName);

  /// <summary>The accessor member a key gets, as the generator names it (<c>button1.Text</c> → <c>button1_Text</c>).</summary>
  public static string AccessorName(string key) {
    ArgumentNullException.ThrowIfNull(key);
    var builder = new System.Text.StringBuilder(key.Length + 1);
    foreach (var c in key)
      builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');

    if (builder.Length == 0 || char.IsDigit(builder[0]))
      builder.Insert(0, '_');

    var name = builder.ToString();
    return SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;
  }

  /// <summary>The generated accessor class of a resource set: named after the base name, made by the accessor generator, with the set's keys.</summary>
  private static INamedTypeSymbol? AccessorClass(Compilation compilation, ResourceTable table) {
    var name = AccessorName(table.Set.BaseName).TrimStart('@');
    var keys = table.Neutral.Entries.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
    return compilation.GetSymbolsWithName(name, SymbolFilter.Type).OfType<INamedTypeSymbol>()
      .Where(IsGenerated)
      .OrderByDescending(t => KeyConstants(t).Count(c => keys.Contains(c.Value)))
      .FirstOrDefault();
  }

  private static IEnumerable<(string Name, string Value)> KeyConstants(INamedTypeSymbol accessor)
    => accessor.GetTypeMembers("Keys").SelectMany(k => k.GetMembers()).OfType<IFieldSymbol>()
      .Where(f => f is { IsConst: true, ConstantValue: string }).Select(f => (f.Name, (string)f.ConstantValue!));

  /// <summary>The generated members of a key: its accessor (and decoded image), its key constant.</summary>
  private static IEnumerable<(ISymbol Symbol, ResourceKeyUsageKind Kind)> AccessorSymbols(INamedTypeSymbol accessor, string key) {
    foreach (var constant in accessor.GetTypeMembers("Keys").SelectMany(k => k.GetMembers()).OfType<IFieldSymbol>())
      if (constant is { IsConst: true, ConstantValue: string value } && value == key) {
        yield return (constant, ResourceKeyUsageKind.KeyConstant);
        foreach (var member in accessor.GetMembers(constant.Name).Where(m => m is IPropertySymbol or IFieldSymbol))
          yield return (member, ResourceKeyUsageKind.Accessor);
        foreach (var image in accessor.GetTypeMembers("Images").SelectMany(i => i.GetMembers(constant.Name)))
          yield return (image, ResourceKeyUsageKind.Accessor);
      }
  }

  /// <summary>Whether an invocation looks a key up: <c>GetString</c>/<c>GetObject</c>/<c>GetStream</c> of the accessor class or of a <c>ResourceManager</c>.</summary>
  private static bool IsLookup(SemanticModel model, InvocationExpressionSyntax invocation, INamedTypeSymbol? accessor, CancellationToken cancellationToken) {
    var name = invocation.Expression switch {
      MemberAccessExpressionSyntax m => m.Name.Identifier.ValueText,
      IdentifierNameSyntax i => i.Identifier.ValueText,
      _ => null,
    };
    if (name is null || !_LookupMethods.Contains(name) || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
      return false;

    if (accessor is not null && SymbolEqualityComparer.Default.Equals(method.ContainingType, accessor))
      return true;

    for (var type = method.ContainingType; type is not null; type = type.BaseType)
      if (type.Name == "ResourceManager" && type.ContainingNamespace?.ToDisplayString() == "System.Resources")
        return true;

    return false;
  }

  private static async Task<ResourceKeyUsage> UsageAsync(Document document, TextSpan span, ResourceKeyUsageKind kind, CancellationToken cancellationToken) {
    var text = await document.GetTextAsync(cancellationToken);
    var position = text.Lines.GetLinePosition(span.Start);
    return new(document.FilePath!, position.Line + 1, position.Character + 1, kind, text.Lines[position.Line].ToString().Trim()) {
      Span = span,
      Document = document.Id,
    };
  }

  /// <summary>A <c>.resx</c> text with a row renamed, or <see langword="null"/> when it lacks the row or does not parse.</summary>
  private static string? RenameInResx(string text, string key, string newKey) {
    try {
      var document = ResxDocument.Parse(text);
      if (!document.Contains(key))
        return null;

      document.Rename(key, newKey);
      return document.ToText();
    } catch (FormatException) {
      return null;
    }
  }
}
