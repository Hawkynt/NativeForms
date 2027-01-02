using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The named constants of a project (#1192): <c>const</c> and <c>static readonly</c> fields that a designer file refers to
/// as <c>AppResources.Accent</c>. Their values are read from the source; nothing of the project runs. A field whose
/// value is no constant expression of the readable subset is not one, and the property with it keeps its default.
/// </summary>
/// <remarks>
/// A constant may refer to another one of its class, or by class name to one elsewhere. Files are read when the first
/// name is looked up, and again by <see cref="Reload"/> once one of them changed on disk.
/// </remarks>
/// <example>
/// <code>
/// var constants = DesignConstants.Of("MyForm.Designer.cs", "App.csproj");
/// var document = DesignDocument.Parse(File.ReadAllText("MyForm.Designer.cs"), constants: constants);
/// </code>
/// </example>
/// <param name="files">The C# files to look in.</param>
public sealed class DesignConstants(IEnumerable<string> files) {
  private sealed record Holder(string FullName, Dictionary<string, ExpressionSyntax> Values);

  private readonly string[] _files = [.. (files ?? throw new ArgumentNullException(nameof(files))).Where(static f => !f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))];
  private readonly Dictionary<string, (DateTime Written, long Length)> _stamps = new(StringComparer.Ordinal);
  private List<string>? _sources;
  private readonly Dictionary<string, List<Holder>> _holders = new(StringComparer.Ordinal);

  /// <summary>How often the files were read again; what was made from their values is out of date once it grows.</summary>
  internal int Version { get; private set; }

  /// <summary>The constants a designer file can refer to: of its project, or without one of the files beside it.</summary>
  /// <param name="designerFile">The <c>.Designer.cs</c>.</param>
  /// <param name="project">The project, or <see langword="null"/>.</param>
  public static DesignConstants Of(string designerFile, string? project = null) {
    ArgumentNullException.ThrowIfNull(designerFile);
    if (project is not null && File.Exists(project))
      return new(ProjectCatalog.Sources(Path.GetFullPath(project)));

    try {
      return new(Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(designerFile))!, "*.cs"));
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      return new([]);
    }
  }

  /// <summary>Reads the files again when one of them changed on disk since.</summary>
  /// <returns>Whether a constant that was looked up is another one now; a file can change without that.</returns>
  public bool Reload() {
    if (_sources is null || !_files.Any(f => _stamps.GetValueOrDefault(f) != Stamp(f)))
      return false;

    var known = _holders.ToDictionary(static h => h.Key, static h => Written(h.Value));
    _sources = null;
    _holders.Clear();
    if (known.All(h => Written(this.HoldersNamed(h.Key)) == h.Value))
      return false;

    ++this.Version;
    return true;

    static string Written(List<Holder> holders)
      => string.Join('\n', holders.SelectMany(static h => h.Values.Select(v => $"{h.FullName}.{v.Key} = {v.Value}")).Order(StringComparer.Ordinal));
  }

  /// <summary>An expression with the constants it names replaced by their values.</summary>
  /// <param name="expression">The expression.</param>
  /// <param name="names">The constants it names, as written.</param>
  /// <returns>The expression; <see langword="null"/> when it names none, or one that has no readable value.</returns>
  internal ExpressionSyntax? Expand(ExpressionSyntax expression, out string names) {
    var found = new List<string>();
    var expanded = this.Replace(expression, null, [], found);
    names = string.Join(", ", found.Distinct());
    return found.Count == 0 ? null : expanded;
  }

  /// <summary>A collection's item as code, its constants replaced; as it is without any.</summary>
  internal static string Expand(DesignConstants? constants, string code)
    => constants?.Expand(SyntaxFactory.ParseExpression(code), out _)?.ToString() ?? code;

  private ExpressionSyntax? Replace(ExpressionSyntax expression, Holder? within, HashSet<ExpressionSyntax> around, List<string> names) {
    var isReadable = true;
    Dictionary<ExpressionSyntax, ExpressionSyntax> values = [];
    foreach (var node in expression.DescendantNodesAndSelf(static n => n is not MemberAccessExpressionSyntax).OfType<ExpressionSyntax>()) {
      if (node is not (MemberAccessExpressionSyntax or IdentifierNameSyntax) || !IsValue(node) || this.Find(node, within) is not var (holder, name, value))
        continue;
      names.Add(node.ToString());
      if (value is null || !around.Add(value)) {
        isReadable = false;
        break;
      }

      var inner = this.Replace(value, holder, around, []);
      around.Remove(value);
      if (inner is null) {
        isReadable = false;
        break;
      }

      values[node] = inner is LiteralExpressionSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ObjectCreationExpressionSyntax
        ? inner : SyntaxFactory.ParenthesizedExpression(inner);
    }

    return !isReadable ? null : values.Count == 0 ? expression : expression.ReplaceNodes(values.Keys, (node, _) => values[node].WithTriviaFrom(node));
  }

  /// <summary>Whether a name is a value where it stands, not a type, an argument's name or a member that is set.</summary>
  private static bool IsValue(ExpressionSyntax name) => name.Parent switch {
    ObjectCreationExpressionSyntax creation => creation.Type != name,
    CastExpressionSyntax cast => cast.Type != name,
    AssignmentExpressionSyntax assignment => assignment.Left != name,
    TypeSyntax or NameColonSyntax or BaseArgumentListSyntax => false,
    _ => true,
  };

  /// <summary>The constant a name stands for: in a class of the files, or of the class the name is in.</summary>
  /// <returns>The class, the name and the value (none when it cannot be read); <see langword="null"/> for a name that is no constant.</returns>
  private (Holder Holder, string Name, ExpressionSyntax? Value)? Find(ExpressionSyntax node, Holder? within) {
    if (node is IdentifierNameSyntax { Identifier.ValueText: var own })
      return within is not null && within.Values.TryGetValue(own, out var sibling) ? (within, own, sibling) : null;
    if (node is not MemberAccessExpressionSyntax { Name: IdentifierNameSyntax { Identifier.ValueText: var name } } access || QualifierOf(access.Expression) is not { } qualifier)
      return null;

    var holders = this.HoldersNamed(qualifier[(qualifier.LastIndexOf('.') + 1)..])
      .Where(h => h.Values.ContainsKey(name) && (h.FullName == qualifier || h.FullName.EndsWith("." + qualifier, StringComparison.Ordinal))).ToArray();
    // Two classes of one name in different namespaces: which one is meant takes a compiler.
    return holders.Length == 0 ? null : (holders[0], name, holders.Length == 1 ? holders[0].Values[name] : null);
  }

  private static string? QualifierOf(ExpressionSyntax expression) => expression switch {
    IdentifierNameSyntax name => name.Identifier.ValueText,
    AliasQualifiedNameSyntax { Alias.Identifier.ValueText: "global" } alias => alias.Name.Identifier.ValueText,
    MemberAccessExpressionSyntax { Name: IdentifierNameSyntax name } access when QualifierOf(access.Expression) is { } around => around + "." + name.Identifier.ValueText,
    _ => null,
  };

  private List<Holder> HoldersNamed(string type) {
    if (_holders.TryGetValue(type, out var known))
      return known;

    var found = new Dictionary<string, Holder>(StringComparer.Ordinal);
    foreach (var source in _sources ??= this.Read())
      if (source.Contains(type, StringComparison.Ordinal))
        foreach (var declaration in CSharpSyntaxTree.ParseText(source).GetCompilationUnitRoot().DescendantNodes().OfType<TypeDeclarationSyntax>().Where(t => t.Identifier.ValueText == type))
          Collect(declaration);
    return _holders[type] = [.. found.Values];

    void Collect(TypeDeclarationSyntax declaration) {
      var fullName = string.Join('.', declaration.AncestorsAndSelf().Reverse().Select(static n => n switch {
        BaseNamespaceDeclarationSyntax space => space.Name.ToString(),
        TypeDeclarationSyntax outer => outer.Identifier.ValueText,
        _ => null,
      }).Where(static n => n is not null));
      if (!found.TryGetValue(fullName, out var holder))
        found[fullName] = holder = new(fullName, new(StringComparer.Ordinal));
      // A static constructor can set a read-only field to anything.
      var isSetElsewhere = declaration.Members.OfType<ConstructorDeclarationSyntax>().Any(static c => c.Modifiers.Any(SyntaxKind.StaticKeyword));
      foreach (var field in declaration.Members.OfType<FieldDeclarationSyntax>())
        if (field.Modifiers.Any(SyntaxKind.ConstKeyword) || !isSetElsewhere && field.Modifiers.Any(SyntaxKind.StaticKeyword) && field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword))
          foreach (var variable in field.Declaration.Variables)
            if (variable.Initializer is { Value: var value })
              holder.Values.TryAdd(variable.Identifier.ValueText, value);
    }
  }

  /// <summary>The text of the files that have such fields.</summary>
  private List<string> Read() {
    var sources = new List<string>();
    foreach (var file in _files) {
      _stamps[file] = Stamp(file);
      try {
        if (File.ReadAllText(file) is var text && (text.Contains("const ", StringComparison.Ordinal) || text.Contains("readonly ", StringComparison.Ordinal)))
          sources.Add(text);
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        // A file being written or gone has no constants until it can be read.
      }
    }

    return sources;
  }

  private static (DateTime Written, long Length) Stamp(string file) {
    var info = new FileInfo(file);
    return info.Exists ? (info.LastWriteTimeUtc, info.Length) : default;
  }
}
