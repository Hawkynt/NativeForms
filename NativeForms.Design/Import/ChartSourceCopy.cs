using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A solution's own copy of the DataVisualization chart source (#1097): a project, or files of one, that declare
/// <c>System.Windows.Forms.DataVisualization.Charting.Chart</c>. Left out, the code that uses it converts to
/// <see cref="WinFormsMapping.ChartingPackage"/> as if it came from the package.
/// </summary>
/// <param name="Projects">The projects that were nothing but the copy.</param>
/// <param name="Files">Every file taken out of the staged copy, relative to its root.</param>
internal sealed record ChartSourceCopy(IReadOnlyList<string> Projects, IReadOnlyList<string> Files) {
  private const string Charting = "System.Windows.Forms.DataVisualization.Charting";
  private const string Design = "System.Windows.Forms.Design.DataVisualization.Charting";
  private const string ItemName = "DataVisualization chart source";

  private static readonly Lazy<IReadOnlySet<string>> _original = new(() => {
    const string resource = "DataVisualization.api.txt";
    using var stream = typeof(ChartSourceCopy).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException($"The embedded listing '{resource}' is missing.");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(l => !l.StartsWith('#')).ToHashSet(StringComparer.Ordinal);
  });

  /// <summary>One public type or member: <c>Series</c>, <c>Points</c> and <c>Series.Points: DataPointCollection</c>. A type has no member name.</summary>
  internal sealed record Member(string Type, string Name, string Signature, SyntaxNode Node) {
    public string File => this.Node.SyntaxTree.FilePath;
    public int Line => this.Node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
  }

  private sealed record Source(string File, SyntaxTree Tree, bool Chart, bool Own);

  private sealed record Copy(string Project, XElement Xml, IReadOnlyList<Source> Sources) {
    public IEnumerable<Source> Chart => this.Sources.Where(s => s.Chart);
    public bool IsWhole => !this.Sources.Any(s => s.Own);
  }

  /// <summary>
  /// Finds the copies among the staged projects, reports what becomes of them and, when they are left out, removes their
  /// files. Returns <see langword="null"/> when there is none or it is converted like any other code.
  /// </summary>
  internal static ChartSourceCopy? Resolve(string root, string entry, IReadOnlyList<string> projects, ChartSourceHandling handling, MigrationReport report, CancellationToken token) {
    var sources = new Dictionary<string, List<Source>>(ProjectImporter.Paths);
    var copies = new List<Copy>();
    foreach (var project in projects) {
      token.ThrowIfCancellationRequested();
      if (Load(root, project) is not { } xml)
        continue;
      var folder = Path.GetDirectoryName(Path.Combine(root, project))!;
      var files = new ProjectItems(folder, xml, ProjectConversion.Files(folder, token)).Sources.Where(f => ProjectImporter.Within(root, f) && File.Exists(f)).ToList();
      // Only a project that names the namespace can hold a copy, or use one.
      var read = files.Select(f => (File: f, Text: File.ReadAllText(f))).ToList();
      if (!read.Any(r => r.Text.Contains(WinFormsRewriter.ChartingMarker, StringComparison.Ordinal)))
        continue;
      var symbols = xml.Descendants().Where(e => e.Name.LocalName == "DefineConstants").SelectMany(e => e.Value.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Where(SyntaxFacts.IsValidIdentifier);
      var parsed = sources[project] = [.. read.Select(r => Parse(r.File, r.Text, symbols, token))];
      if (!xml.Descendants("NativeFormsImported").Any() && parsed.Any(s => s.Chart && DeclaresChart(s.Tree, token)))
        copies.Add(new(project, xml, parsed));
    }
    if (copies.Count == 0)
      return null;

    var api = PublicApi(copies.SelectMany(c => c.Chart).DistinctBy(s => s.File, ProjectImporter.Paths).Select(s => s.Tree));
    var added = Added(api);
    var obstacle = Obstacle(root, entry, projects, copies);
    var reason = obstacle
      ?? (handling == ChartSourceHandling.Convert ? "as requested" : null)
      ?? (handling == ChartSourceHandling.Auto && Used(root, added, copies, sources, token) is { } used ? used : null);
    if (reason is not null) {
      foreach (var copy in copies)
        report.Add(new(copy.Project, 0, ItemName, MigrationOutcome.NeedsAttention,
          $"A copy of the DataVisualization chart source, converted like the solution's own code: {reason}."
          + (obstacle is null ? $" With --chart-source package it is left out and its users convert to {WinFormsMapping.ChartingPackage}." : "")));
      return null;
    }

    foreach (var copy in copies)
      report.Add(new(copy.Project, 0, ItemName, MigrationOutcome.Adjusted,
        $"A copy of the DataVisualization chart source, left out: the code that uses it converts to {WinFormsMapping.ChartingPackage}. "
        + (added.Count == 0 ? "Its public API adds nothing to the original's." : "The public members it adds to the original's are lost and listed.")
        + " With --chart-source convert it is converted like the solution's own code."));
    foreach (var type in added.GroupBy(m => m.Type, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
      report.Add(new(Path.GetRelativePath(root, type.First().File), type.First().Line, type.Key, MigrationOutcome.NeedsAttention,
        type.Any(m => m.Name.Length == 0) ? "A type the solution added to its copy of the chart source. It is left out with the copy."
          : "Added or changed in the solution's copy of the chart source and left out with it: " + string.Join("; ", type.Select(m => m.Signature[(type.Key.Length + 1)..])) + "."));
    return Remove(root, entry, projects, copies);
  }

  /// <summary>Why the copy cannot be left out whatever was asked for.</summary>
  private static string? Obstacle(string root, string entry, IReadOnlyList<string> projects, List<Copy> copies) {
    var whole = copies.Where(c => c.IsWhole).ToList();
    if (whole.Any(c => ProjectImporter.Paths.Equals(c.Project, entry)) || whole.Count == projects.Count)
      return "it is all there is to convert";
    return copies.SelectMany(c => c.Chart).FirstOrDefault(s => s.Own) is { } mixed
      ? $"{Path.GetRelativePath(root, mixed.File)} declares types of another namespace too" : null;
  }

  private static XElement? Load(string root, string project) {
    try {
      var path = Path.Combine(root, project);
      return VisualStudioProject.AsMsBuild(XElement.Load(path), root, path);
    } catch (XmlException) {
      // The conversion reports it.
      return null;
    }
  }

  private static Source Parse(string file, string text, IEnumerable<string> symbols, CancellationToken token) {
    var tree = ParseTree(file, text, [.. symbols, "WINFORMS_CONTROL"], token);
    var types = Types(tree.GetCompilationUnitRoot(token)).Select(Namespace).ToList();
    // The accessors of a project's resources and settings are no code of its own.
    var generated = file.EndsWith(WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase)
      && (text.Contains("System.Resources.ResourceManager", StringComparison.Ordinal) || text.Contains("ApplicationSettingsBase", StringComparison.Ordinal));
    return new(file, tree, types.Any(IsChartNamespace), !generated && types.Any(n => !IsChartNamespace(n)) || types.Count == 0 && tree.GetCompilationUnitRoot(token).Members.OfType<GlobalStatementSyntax>().Any());
  }

  private static SyntaxTree ParseTree(string file, string text, IEnumerable<string> symbols, CancellationToken token)
    => CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(preprocessorSymbols: symbols), file, cancellationToken: token);

  private static bool DeclaresChart(SyntaxTree tree, CancellationToken token)
    => Types(tree.GetCompilationUnitRoot(token)).Any(t => t is ClassDeclarationSyntax { Identifier.ValueText: "Chart" } && Namespace(t) == Charting);

  /// <summary>The types that are not nested in another one.</summary>
  private static IEnumerable<MemberDeclarationSyntax> Types(CompilationUnitSyntax unit)
    => unit.DescendantNodes(n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<MemberDeclarationSyntax>()
      .Where(t => t is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax);

  private static string Namespace(SyntaxNode type)
    => string.Join('.', type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));

  private static bool IsChartNamespace(string name)
    => name is Charting or Design || name.StartsWith(Charting + ".", StringComparison.Ordinal) || name.StartsWith(Design + ".", StringComparison.Ordinal);

  // An overload or a changed signature shows its type once; a member of an added type does not show at all.
  private static List<Member> Added(IReadOnlyList<Member> api) {
    var original = _original.Value;
    var added = api.Where(m => !original.Contains(m.Signature)).DistinctBy(m => m.Signature, StringComparer.Ordinal).ToList();
    var types = added.Where(m => m.Name.Length == 0).Select(m => m.Type).ToList();
    return [.. added.Where(m => !types.Any(t => m.Type.StartsWith(t + ".", StringComparison.Ordinal) || m.Type == t && m.Name.Length > 0))];
  }

  /// <summary>
  /// The first added member that code outside the copies uses, as the reason to keep them. The code is bound against the
  /// copy, so an overload the copy added counts and a member of another type with the same name does not. Where a
  /// reference is missing and a name does not bind, one that the original's API does not have counts too.
  /// </summary>
  private static string? Used(string root, List<Member> added, List<Copy> copies, Dictionary<string, List<Source>> sources, CancellationToken token) {
    if (added.Count == 0)
      return null;

    var declared = added.Select(m => (m.Node.SyntaxTree, m.Node.Span)).ToHashSet();
    var names = added.Select(m => m.Name.Length > 0 ? m.Name : m.Type[(m.Type.LastIndexOf('.') + 1)..].Split('<')[0]).ToHashSet(StringComparer.Ordinal);
    var known = _original.Value.SelectMany(s => s.Split(['.', ' ', '(', ')', ',', ':', '<', '>', '[', ']'], StringSplitOptions.RemoveEmptyEntries)).ToHashSet(StringComparer.Ordinal);
    var chart = copies.SelectMany(c => c.Chart).DistinctBy(s => s.File, ProjectImporter.Paths).ToList();
    var copied = chart.Select(s => s.File).ToHashSet(ProjectImporter.Paths);
    var outside = sources.Values.SelectMany(l => l).Where(s => !copied.Contains(s.File)).DistinctBy(s => s.File, ProjectImporter.Paths).ToList();
    var compilation = CSharpCompilation.Create("ChartSource", chart.Concat(outside).Select(s => s.Tree),
      WinFormsConverter.SourceReferences(WinFormsConverter.LocateReferencePack(), new()), new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
    foreach (var source in outside) {
      token.ThrowIfCancellationRequested();
      var namesChart = source.Tree.ToString().Contains(WinFormsRewriter.ChartingMarker, StringComparison.Ordinal);
      SemanticModel? model = null;
      foreach (var node in source.Tree.GetRoot(token).DescendantNodes()) {
        var name = node switch {
          SimpleNameSyntax n => n.Identifier.ValueText,
          BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax => "new",
          ElementAccessExpressionSyntax or ElementBindingExpressionSyntax => "this",
          BinaryExpressionSyntax or CastExpressionSyntax or PrefixUnaryExpressionSyntax => "operator",
          _ => null,
        };
        if (name is null || !names.Contains(name))
          continue;
        var info = (model ??= compilation.GetSemanticModel(source.Tree)).GetSymbolInfo(node, token);
        var symbols = info.Symbol is { } symbol ? [symbol] : info.CandidateSymbols;
        if (symbols.Any(IsAdded) || symbols.IsEmpty && namesChart && node is SimpleNameSyntax && !known.Contains(name))
          return string.Create(CultureInfo.InvariantCulture,
            $"{Path.GetRelativePath(root, source.File)}({node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}) uses {Describe(symbols.FirstOrDefault(IsAdded), name)}, which the copy added");
      }
    }
    return null;

    bool IsAdded(ISymbol symbol) => symbol.OriginalDefinition.DeclaringSyntaxReferences.Any(r => declared.Contains((r.SyntaxTree, r.Span)));

    static string Describe(ISymbol? symbol, string name) => symbol?.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat) ?? name;
  }

  private static ChartSourceCopy Remove(string root, string entry, IReadOnlyList<string> projects, List<Copy> copies) {
    var whole = copies.Where(c => c.IsWhole).ToList();
    var kept = projects.Except(whole.Select(c => c.Project), ProjectImporter.Paths).Select(p => Path.Combine(root, p)).ToList();
    var files = new HashSet<string>(ProjectImporter.Paths);
    foreach (var copy in copies) {
      var project = Path.Combine(root, copy.Project);
      var folder = Path.GetDirectoryName(project)!;
      var chart = copy.Chart.Select(s => s.File).ToList();
      files.UnionWith(chart);
      if (copy.IsWhole) {
        files.Add(project);
        files.UnionWith(copy.Sources.Select(s => s.File).Where(f => ProjectImporter.Within(folder, f)));
        if (!Holds(folder, kept))
          files.UnionWith(ProjectConversion.Files(folder, default));
        continue;
      }

      // The folder of the copy with its resources and notes, unless something else is in it.
      var common = Path.GetDirectoryName(chart[0])!;
      while (chart.Any(f => !ProjectImporter.Within(common, f)))
        common = Path.GetDirectoryName(common)!;
      if (!Holds(common, kept) && copy.Sources.All(s => s.Chart || !ProjectImporter.Within(common, s.File)))
        files.UnionWith(ProjectConversion.Files(common, default));
      else
        files.UnionWith(chart.Select(f => Path.ChangeExtension(f, ".resx")).Where(File.Exists));
    }

    foreach (var project in kept)
      ForgetItems(project, files);
    foreach (var file in files)
      File.Delete(file);
    foreach (var folder in files.Select(f => Path.GetDirectoryName(f)!).Distinct(ProjectImporter.Paths))
      DeleteEmptyFolders(root, folder);
    return new([.. whole.Select(c => c.Project)], [.. files.Select(f => Path.GetRelativePath(root, f))]);

    bool Holds(string folder, IEnumerable<string> others) => others.Append(Path.Combine(root, entry)).Any(p => ProjectImporter.Within(folder, p));
  }

  internal static void DeleteEmptyFolders(string root, string folder) {
    for (var current = folder; !ProjectImporter.Paths.Equals(current, root) && Directory.Exists(current) && !Directory.EnumerateFileSystemEntries(current).Any(); current = Path.GetDirectoryName(current)!)
      Directory.Delete(current);
  }

  /// <summary>Takes the files out of the item lists of a project that stays.</summary>
  private static void ForgetItems(string project, HashSet<string> files) {
    XElement xml;
    try {
      xml = XElement.Load(project, LoadOptions.PreserveWhitespace);
    } catch (XmlException) {
      return;
    }
    var folder = Path.GetDirectoryName(project)!;
    var changed = false;
    foreach (var item in xml.Descendants().Where(e => e.Parent?.Name.LocalName == "ItemGroup").ToList())
      foreach (var name in new[] { "Include", "Update", "Remove" }) {
        if ((string?)item.Attribute(name) is not { } value)
          continue;
        var parts = value.Split(';');
        var left = parts.Where(p => p.Contains('*', StringComparison.Ordinal) || p.Contains("$(", StringComparison.Ordinal) || p.Trim().Length == 0 || !files.Contains(ProjectImporter.Resolve(folder, p.Trim()))).ToArray();
        if (left.Length == parts.Length)
          continue;
        changed = true;
        if (left.All(string.IsNullOrWhiteSpace))
          item.Remove();
        else
          item.SetAttributeValue(name, string.Join(';', left));
        break;
      }
    if (changed)
      xml.Save(project, SaveOptions.DisableFormatting);
  }

  /// <summary>The API listing of these sources, as <c>Ports/DataVisualization.api.txt</c> holds the original's.</summary>
  internal static IReadOnlyList<string> Listing(IEnumerable<string> sources, CancellationToken token = default)
    => [.. PublicApi(sources.Select(s => ParseTree("", s, ["WINFORMS_CONTROL"], token))).Select(m => m.Signature).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

  /// <summary>
  /// The public and protected types and members of the chart namespaces, without what only documents itself: overrides,
  /// parameter names, default values. Types are named without their namespace.
  /// </summary>
  private static List<Member> PublicApi(IEnumerable<SyntaxTree> trees) {
    var types = trees.SelectMany(t => t.GetCompilationUnitRoot().DescendantNodes().OfType<MemberDeclarationSyntax>()
      .Where(m => m is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax && IsChartNamespace(Namespace(m)))).ToList();
    // One part of a partial type can carry the modifier for all of them.
    var visible = types.Where(t => IsVisible(t.Modifiers) || t.Parent is InterfaceDeclarationSyntax).Select(Name).ToHashSet(StringComparer.Ordinal);
    var api = new List<Member>();
    foreach (var type in types) {
      var name = Name(type);
      if (!visible.Contains(name) || type.Ancestors().OfType<BaseTypeDeclarationSyntax>().Any(o => !visible.Contains(Name(o))))
        continue;
      switch (type) {
        case DelegateDeclarationSyntax d:
          Add(d, name, "", $"delegate {name}{Parameters(d.ParameterList)}: {Text(d.ReturnType)}");
          break;
        case EnumDeclarationSyntax e:
          Add(e, name, "", "enum " + name);
          foreach (var member in e.Members)
            Add(member, name, member.Identifier.ValueText, $"{name}.{member.Identifier.ValueText}");
          break;
        case TypeDeclarationSyntax t:
          Add(t, name, "", $"{t.Keyword.ValueText} {name}");
          foreach (var member in t.Members)
            AddMember(member, name, t is InterfaceDeclarationSyntax);
          break;
      }
    }
    return api;

    void Add(SyntaxNode node, string type, string member, string signature)
      => api.Add(new(type, member, signature, node));

    void AddMember(MemberDeclarationSyntax member, string type, bool always) {
      if (!always && !IsVisible(member.Modifiers) || member.Modifiers.Any(SyntaxKind.OverrideKeyword))
        return;
      switch (member) {
        case ConstructorDeclarationSyntax c:
          Add(c, type, "new", $"{type}.new{Parameters(c.ParameterList)}");
          break;
        case MethodDeclarationSyntax m:
          Add(m, type, m.Identifier.ValueText, $"{type}.{m.Identifier.ValueText}{Text(m.TypeParameterList)}{Parameters(m.ParameterList)}: {Text(m.ReturnType)}");
          break;
        case OperatorDeclarationSyntax o:
          Add(o, type, "operator", $"{type}.operator {o.OperatorToken.ValueText}{Parameters(o.ParameterList)}: {Text(o.ReturnType)}");
          break;
        case ConversionOperatorDeclarationSyntax o:
          Add(o, type, "operator", $"{type}.operator {Text(o.Type)}{Parameters(o.ParameterList)}");
          break;
        case PropertyDeclarationSyntax p:
          Add(p, type, p.Identifier.ValueText, $"{type}.{p.Identifier.ValueText}: {Text(p.Type)}{(IsSettable(p) ? " set" : "")}");
          break;
        case IndexerDeclarationSyntax i:
          Add(i, type, "this", $"{type}.this{Parameters(i.ParameterList)}: {Text(i.Type)}{(IsSettable(i) ? " set" : "")}");
          break;
        case EventDeclarationSyntax e:
          Add(e, type, e.Identifier.ValueText, $"{type}.{e.Identifier.ValueText}: event {Text(e.Type)}");
          break;
        case BaseFieldDeclarationSyntax f:
          foreach (var variable in f.Declaration.Variables)
            Add(variable, type, variable.Identifier.ValueText, $"{type}.{variable.Identifier.ValueText}: {(f is EventFieldDeclarationSyntax ? "event " : "")}{Text(f.Declaration.Type)}");
          break;
      }
    }

    static string Name(MemberDeclarationSyntax type) {
      var names = type.AncestorsAndSelf().Select(n => n switch {
        TypeDeclarationSyntax t => t.Identifier.ValueText + Text(t.TypeParameterList),
        BaseTypeDeclarationSyntax t => t.Identifier.ValueText,
        DelegateDeclarationSyntax d => d.Identifier.ValueText + Text(d.TypeParameterList),
        _ => null,
      }).OfType<string>().Reverse();
      return string.Join('.', names);
    }

    // private protected is not visible outside, protected internal is.
    static bool IsVisible(SyntaxTokenList modifiers)
      => modifiers.Any(SyntaxKind.PublicKeyword) || modifiers.Any(SyntaxKind.ProtectedKeyword) && !modifiers.Any(SyntaxKind.PrivateKeyword);

    static bool IsSettable(BasePropertyDeclarationSyntax property)
      => property.AccessorList?.Accessors.Any(a => a.Keyword.ValueText is "set" or "init" && !a.Modifiers.Any(m => m.ValueText is "private" or "internal")) == true;

    static string Parameters(BaseParameterListSyntax list)
      => "(" + string.Join(", ", list.Parameters.Select(p => (p.Modifiers.FirstOrDefault(m => m.ValueText is "ref" or "out" or "in").ValueText is { Length: > 0 } by ? by + " " : "") + Text(p.Type))) + ")";
  }

  /// <summary>A type as its simple names, however it is qualified: <c>System.Double</c> and <c>double</c> are one.</summary>
  private static string Text(SyntaxNode? type) => type switch {
    null => "",
    QualifiedNameSyntax q => Text(q.Right),
    AliasQualifiedNameSyntax a => Text(a.Name),
    NullableTypeSyntax n => Text(n.ElementType),
    ArrayTypeSyntax a => Text(a.ElementType) + string.Concat(a.RankSpecifiers.Select(r => "[" + new string(',', r.Rank - 1) + "]")),
    GenericNameSyntax g => g.Identifier.ValueText + "<" + string.Join(", ", g.TypeArgumentList.Arguments.Select(Text)) + ">",
    TypeParameterListSyntax t => "<" + string.Join(", ", t.Parameters.Select(p => p.Identifier.ValueText)) + ">",
    IdentifierNameSyntax i => i.Identifier.ValueText switch {
      "Boolean" => "bool", "Int32" => "int", "Int64" => "long", "Double" => "double", "Single" => "float", "String" => "string", "Object" => "object", "Byte" => "byte",
      var name => name,
    },
    _ => type.ToString(),
  };
}
