using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// A project type, or a framework type outside WinForms, can share its simple name with a toolkit type:
// DockPanelSuite's DockContent and DockState, System.ComponentModel.BindableAttribute. The converted file
// imports Hawkynt.NativeForms, so the name would turn ambiguous or bind to the toolkit. A reference keeps
// the type it bound to in the original compilation, written fully qualified.
internal sealed partial class WinFormsRewriter {
  // The public types of the namespaces a converted file can import, by metadata name, each with its namespace.
  private static readonly Lazy<Dictionary<string, string>> ToolkitTypeNames = new(() => {
    var compilation = CSharpCompilation.Create("ToolkitNames", references: [ImportDiagnostics.Toolkit, ImportDiagnostics.Compat]);
    var names = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var reference in compilation.References)
      if (compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly)
        foreach (var name in new[] { Toolkit, Components, WinFormsMapping.CompatNamespace })
          if (Namespace(assembly.GlobalNamespace, name) is { } ns)
            foreach (var type in ns.GetTypeMembers())
              if (type.DeclaredAccessibility == Accessibility.Public)
                names.TryAdd(type.MetadataName, name);
    return names;
  });

  /// <summary>The names already reported as clashing with a toolkit type in this project; set by the converter.</summary>
  internal HashSet<string>? Clashes { get; init; }

  private static INamespaceSymbol? Namespace(INamespaceSymbol global, string name) {
    INamespaceSymbol? current = global;
    foreach (var part in name.Split('.'))
      current = current?.GetNamespaceMembers().FirstOrDefault(n => n.Name == part);
    return current;
  }

  public override SyntaxNode? VisitGenericName(GenericNameSyntax node) {
    var visited = (GenericNameSyntax)base.VisitGenericName(node)!;
    return this.Qualifier(node) is { } qualifier ? ParseName(qualifier + visited.WithoutTrivia()).WithTriviaFrom(node) : visited;
  }

  /// <summary>The original binding of a simple type name, fully qualified, when a toolkit type of that name would capture it.</summary>
  private NameSyntax? KeepBinding(IdentifierNameSyntax node)
    => this.Qualifier(node) is { } qualifier ? ParseName(qualifier + node.Identifier.Text).WithTriviaFrom(node) : null;

  /// <summary>The prefix that qualifies the name, <c>global::Some.Namespace.</c>, or <see langword="null"/> when it keeps its binding as written.</summary>
  private string? Qualifier(SimpleNameSyntax node) {
    // The outer type of a nested one (DockPanel.IPaneIndicator) starts its qualified name; what follows a dot is bound by it.
    if (node.Parent is QualifiedNameSyntax outer && outer.Left != node || node.Parent is AliasQualifiedNameSyntax or NameEqualsSyntax or NameColonSyntax or UsingDirectiveSyntax
        || node.Parent is MemberAccessExpressionSyntax m && m.Name == node || node.Parent is MemberBindingExpressionSyntax)
      return null;
    var text = node.Identifier.ValueText;
    var arity = node is GenericNameSyntax generic ? generic.Arity : 0;
    var info = model.GetSymbolInfo(node);
    // A project type named like a type newer than the project's framework (FastColoredTextBox's Range
    // and System.Range) is ambiguous: the project meant its own.
    var symbol = info is { Symbol: null, CandidateReason: CandidateReason.Ambiguous } && info.CandidateSymbols.Count(IsProjectType) == 1
      ? info.CandidateSymbols.First(IsProjectType)
      : this.Captures(Metadata(text, arity)) || node.Parent is AttributeSyntax && this.Captures(Metadata(text + "Attribute", arity)) ? info.Symbol : null;
    if (symbol is null || model.GetAliasInfo(node) is not null)
      return null;
    if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor)
      symbol = constructor.ContainingType;
    if (symbol is not INamedTypeSymbol { TypeKind: not TypeKind.Error, ContainingType: null } type)
      return null;
    var ns = type.ContainingNamespace;
    var full = ns.IsGlobalNamespace ? "" : ns.ToDisplayString();
    if (full == Forms || full.StartsWith(Forms + ".", StringComparison.Ordinal) || full == Toolkit || full.StartsWith(Toolkit + ".", StringComparison.Ordinal))
      return null;
    // Members of an enclosing namespace win over every using directive outside it.
    if (this.Encloses(node, ns))
      return null;

    if (Clashes?.Add(text) != false)
      this.Record(node, text, $"The project uses {type.ToDisplayString()}. A NativeForms type has the same name, so the reference is written fully qualified.");
    return ns.IsGlobalNamespace ? "global::" : "global::" + full + ".";

    static string Metadata(string name, int arity) => arity == 0 ? name : name + "`" + arity;
  }

  private static bool IsProjectType(ISymbol symbol)
    => symbol is INamedTypeSymbol && (symbol.Locations.Any(l => l.IsInSource) || symbol.ContainingAssembly?.Name == WinFormsConverter.ReferencedProjects);

  // Every converted file can import the toolkit namespace. The others only come with the code that needs them.
  private bool Captures(string name)
    => ToolkitTypeNames.Value.TryGetValue(name, out var ns) && (ns == Toolkit || designer || _imports.Contains(ns));

  private bool Encloses(SyntaxNode node, INamespaceSymbol ns) {
    // A toolkit import inside a nested namespace declaration is searched before an outer namespace's members.
    foreach (var declaration in node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()) {
      if (SymbolEqualityComparer.Default.Equals(model.GetDeclaredSymbol(declaration), ns))
        return true;
      if (declaration.Usings.Any(u => u.Alias is null && u.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) is Forms or Toolkit))
        return false;
    }
    if (ns.IsGlobalNamespace)
      return true;
    for (var outer = node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().LastOrDefault() is { } top
           ? model.GetDeclaredSymbol(top)?.ContainingNamespace : null; outer is { IsGlobalNamespace: false }; outer = outer.ContainingNamespace)
      if (SymbolEqualityComparer.Default.Equals(outer, ns))
        return true;
    return false;
  }
}
