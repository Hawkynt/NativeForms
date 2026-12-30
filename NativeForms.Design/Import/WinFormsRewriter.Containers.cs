using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

// Component containers in hand-written code (#1030). A designer file's container always becomes the toolkit's; the
// code's own does when it goes to a WinForms component, or when a component of the project is made in one.
internal sealed partial class WinFormsRewriter {
  private const string SourceContainer = "System.ComponentModel.IContainer";
  private const string SourceComponent = "System.ComponentModel.Component";

  /// <summary>Plans the framework's <c>IContainer</c>, <c>Container</c> and <c>Component</c> as the toolkit's.</summary>
  private static void Containers(CSharpCompilation original, List<(SyntaxNode Root, SemanticModel Model)> files, Dictionary<SyntaxNode, PlannedEdit> plan) {
    var used = false;
    var components = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
    foreach (var (root, model) in files) {
      foreach (var node in root.DescendantNodes()) {
        switch (node) {
          // A container of the project's own is made for the framework's interface.
          case ClassDeclarationSyntax declaration when model.GetDeclaredSymbol(declaration) is { } type:
            if (type.Interfaces.Any(static i => i.ToDisplayString() is SourceContainer or "System.ComponentModel.INestedContainer")
                || type.BaseType?.ToDisplayString() is "System.ComponentModel.Container" or "System.ComponentModel.NestedContainer")
              return;
            if (type.BaseType?.ToDisplayString() == SourceComponent) {
              components.Add(type);
              used |= type.InstanceConstructors.Any(static c => c.Parameters.Any(static p => p.Type.ToDisplayString() == SourceContainer));
            }
            break;
          case ObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 0 } creation:
            used |= model.GetSymbolInfo(creation).Symbol is IMethodSymbol { ContainingType: { } made } constructor
              && constructor.Parameters.Any(static p => p.Type.ToDisplayString() == SourceContainer) && made.ContainingNamespace?.ToDisplayString() == Forms;
            break;
          // A member only the framework's have (sites, the container's service lookup).
          case SimpleNameSyntax name when model.GetSymbolInfo(name).Symbol is { ContainingType: { } owner } member && owner.ToDisplayString() is SourceComponent or SourceContainer or "System.ComponentModel.Container":
            if (owner.ToDisplayString() == SourceComponent && Derives(ReadOn(name, model), Forms + ".Control"))
              break; // a control's Site and the like: the control is the toolkit's anyway
            if (InOwnComponent(name, model))
              break;
            if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } || member.Name is "Dispose" or "Disposed" or "Container" or "Events" or "DesignMode" or "Components" || member is IMethodSymbol { Name: "Add" or "Remove", Parameters.Length: 1 })
              break;
            return;
        }
      }
    }
    if (!used)
      return;

    foreach (var (root, model) in files)
      foreach (var name in root.DescendantNodes().OfType<NameSyntax>()) {
        if (name.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax or MemberAccessExpressionSyntax or UsingDirectiveSyntax || InOwnComponent(name, model))
          continue;
        var type = model.GetSymbolInfo(name).Symbol switch {
          INamedTypeSymbol named => named.ToDisplayString(),
          _ => null,
        };
        if (type is SourceContainer or "System.ComponentModel.Container")
          plan.TryAdd(name, Retype(Components + "." + Simple(type), Simple(type), "Use the toolkit's component container: the toolkit's components go into it."));
        else if (type == SourceComponent && name.Parent is SimpleBaseTypeSyntax { Parent.Parent: ClassDeclarationSyntax derived } && model.GetDeclaredSymbol(derived) is { } declared && components.Contains(declared))
          plan.TryAdd(name, Retype(Components + ".Component", "Component", "Use the toolkit's component: a toolkit container owns no other."));
      }
  }

  /// <summary>Whether the code is in a class that is a component or a site by the framework's interface: its container is the framework's.</summary>
  private static bool InOwnComponent(SyntaxNode node, SemanticModel model)
    => node.FirstAncestorOrSelf<ClassDeclarationSyntax>() is { BaseList: not null } type
       && model.GetDeclaredSymbol(type)?.Interfaces.Any(static i => i.ToDisplayString() is "System.ComponentModel.ISite" or "System.ComponentModel.IComponent") == true;

  private static ITypeSymbol? ReadOn(SimpleNameSyntax name, SemanticModel model)
    => name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? model.GetTypeInfo(access.Expression).Type : model.GetEnclosingSymbol(name.SpanStart)?.ContainingType;

  /// <summary>Whether a designer file's class is a component without a window, which keeps its Dispose: it has no closing event to run it on.</summary>
  private bool IsDesignedComponent(SyntaxNode member)
    => member.FirstAncestorOrSelf<ClassDeclarationSyntax>() is { } type && model.GetDeclaredSymbol(type)?.BaseType?.ToDisplayString() == SourceComponent;
}
