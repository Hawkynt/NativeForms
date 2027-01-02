using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The WinForms API a project's code uses (#435), by call site. Shared by the import corpus run, which writes one
/// <c>Entry | api | Key | count</c> row per used member into each WinForms sample's baseline, and by
/// <c>docs/winforms-api-coverage.md</c>, which weights every member by those rows. A key names the declaring type
/// and the member: <c>System.Windows.Forms.Control.BeginInvoke(Delegate)</c>, <c>System.Windows.Forms.Control.Text</c>,
/// <c>System.Windows.Forms.ListView.ListViewItemCollection.this[int]</c>; a type used by name is its full name, and the
/// assignments of a property count once more under its key with <see cref="SetSuffix"/>.
/// </summary>
internal static class WinFormsApiUses {
  /// <summary>The assemblies whose public and protected API the report covers.</summary>
  internal static readonly IReadOnlySet<string> Assemblies = new HashSet<string>(StringComparer.Ordinal) {
    "System.Windows.Forms", "System.Windows.Forms.Primitives", "System.Drawing.Common", "System.Drawing.Primitives",
  };

  private static readonly SymbolDisplayFormat ParameterFormat = new(
    typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
    genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
    miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

  private static readonly SymbolDisplayFormat TypeFormat = new(
    typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
    genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters);

  /// <summary>Whether a type belongs to the covered API: public (or protected, nested) in one of <see cref="Assemblies"/>.</summary>
  internal static bool IsCovered(INamedTypeSymbol type) {
    if (type.ContainingAssembly is not { } assembly || !Assemblies.Contains(assembly.Name))
      return false;

    for (var t = type; t is not null; t = t.ContainingType)
      if (t.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
        return false;

    return true;
  }

  /// <summary>Whether a member is one of the covered API's own: declared public or protected, not an override, accessor or delegate plumbing.</summary>
  internal static bool IsCovered(ISymbol member)
    => member is IMethodSymbol or IPropertySymbol or IFieldSymbol or IEventSymbol
       && member.ContainingType is { TypeKind: not TypeKind.Delegate } type && IsCovered(type)
       && member.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal
       && !member.IsOverride && !member.IsImplicitlyDeclared
       && member is not IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove or MethodKind.StaticConstructor or MethodKind.Destructor };

  /// <summary>The key of a type.</summary>
  internal static string Key(INamedTypeSymbol type) => type.OriginalDefinition.ToDisplayString(TypeFormat);

  /// <summary>The key of a member.</summary>
  internal static string Key(ISymbol member) => $"{Key(member.ContainingType)}.{Id(member)}";

  /// <summary>
  /// A member within its type: the name, with the type parameters and parameter types of a method, constructor or
  /// indexer, and the result of a conversion operator (overloaded by it alone).
  /// </summary>
  internal static string Id(ISymbol member) => member switch {
    IMethodSymbol { MethodKind: MethodKind.Conversion } conversion => $"{conversion.Name}({Parameters(conversion.Parameters)}) → {conversion.ReturnType.ToDisplayString(ParameterFormat)}",
    IMethodSymbol method => $"{(method.MethodKind == MethodKind.Constructor ? ".ctor" : method.Name)}{(method.TypeParameters.IsEmpty ? "" : $"<{string.Join(", ", method.TypeParameters.Select(static t => t.Name))}>")}({Parameters(method.Parameters)})",
    IPropertySymbol { IsIndexer: true } indexer => $"this[{Parameters(indexer.Parameters)}]",
    _ => member.Name,
  };

  private static string Parameters(IEnumerable<IParameterSymbol> parameters)
    => string.Join(", ", parameters.Select(static p => (p.RefKind switch {
      RefKind.Ref => "ref ",
      RefKind.Out => "out ",
      RefKind.In => "in ",
      _ => "",
    }) + (p.IsParams ? "params " : "") + p.Type.ToDisplayString(ParameterFormat)));

  /// <summary>
  /// Counts the uses in <paramref name="compilation"/>: every name that binds to a covered type or member, every
  /// constructor call, user-defined operator and indexer, every override (counted for the member it overrides
  /// first) and every interface member a source type implements.
  /// </summary>
  internal static SortedDictionary<string, int> Count(Compilation compilation) {
    var uses = new SortedDictionary<string, int>(StringComparer.Ordinal);
    foreach (var tree in compilation.SyntaxTrees) {
      var model = compilation.GetSemanticModel(tree);
      foreach (var node in tree.GetRoot().DescendantNodes()) {
        switch (node) {
          case SimpleNameSyntax name:
            if (Add(uses, Bound(model.GetSymbolInfo(name)), IsAssigned(name)) is { IsStatic: false, ContainingType: { } declaring } used and not INamedTypeSymbol
                && Covering(Receiver(model, name)) is { } through && !SymbolEqualityComparer.Default.Equals(through, declaring.OriginalDefinition)) {
              var key = $"{Key(used)}{OnInfix}{Key(through)}";
              uses[key] = uses.GetValueOrDefault(key) + 1;
            }
            if (model.GetSymbolInfo(name).Symbol is IPropertySymbol property && IsCovered(property.OriginalDefinition) && CalledOn(name) is { } method) {
              var key = $"{Key(Root(property.OriginalDefinition)!)}{ThenInfix}{method}";
              uses[key] = uses.GetValueOrDefault(key) + 1;
            }
            break;
          case BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax or ElementAccessExpressionSyntax or BinaryExpressionSyntax or PrefixUnaryExpressionSyntax:
            if (Bound(model.GetSymbolInfo(node)) is { } special && special is IMethodSymbol or IPropertySymbol { IsIndexer: true })
              Add(uses, special, node is ElementAccessExpressionSyntax access && IsAssigned(access));
            break;
          case MemberDeclarationSyntax declaration when declaration.Modifiers.Any(SyntaxKind.OverrideKeyword):
            Add(uses, Root(model.GetDeclaredSymbol(declaration)));
            break;
          case TypeDeclarationSyntax type when model.GetDeclaredSymbol(type) is { } declared:
            foreach (var contract in declared.Interfaces.Where(IsCovered))
              foreach (var member in contract.GetMembers().Where(IsCovered))
                if (declared.FindImplementationForInterfaceMember(member) is { } implementation && implementation.Locations.Any(static l => l.IsInSource))
                  Add(uses, member);
            break;
        }
      }
    }

    return uses;
  }

  private static ISymbol? Bound(SymbolInfo info)
    => info.Symbol ?? (info.CandidateSymbols is [var only] ? only : null);

  private static ISymbol? Root(ISymbol? symbol) {
    while (true)
      switch (symbol) {
        case IMethodSymbol { OverriddenMethod: { } method }:
          symbol = method;
          continue;
        case IPropertySymbol { OverriddenProperty: { } property }:
          symbol = property;
          continue;
        case IEventSymbol { OverriddenEvent: { } @event }:
          symbol = @event;
          continue;
        default:
          return symbol;
      }
  }

  /// <summary>The suffix of the key that counts the assignments of a property (<c>Control.Parent (set)</c>).</summary>
  internal const string SetSuffix = " (set)";

  // The name, or the member access or element access it ends, is what an assignment (or an object initializer) writes.
  private static bool IsAssigned(ExpressionSyntax expression) {
    var node = expression;
    while (node.Parent is MemberAccessExpressionSyntax access && access.Name == node || node.Parent is MemberBindingExpressionSyntax)
      node = (ExpressionSyntax)node.Parent;
    if (node.Parent is ConditionalAccessExpressionSyntax conditional && conditional.WhenNotNull == node)
      node = conditional;
    return node.Parent is AssignmentExpressionSyntax assignment && assignment.Left == node;
  }

  /// <summary>
  /// The infix of the key that counts the uses of an inherited member through a more derived WinForms type
  /// (<c>Control.ClientSize on Form</c>): the nearest covered type of the receiver, or of the class for an unqualified
  /// name. The member's own key counts these uses too.
  /// </summary>
  internal const string OnInfix = " on ";

  /// <summary>
  /// The infix of the key that counts the uses of a property as the receiver of a method call
  /// (<c>ImageList.Images then SetKeyName</c>), which a mapping row may rewrite. The property's own key counts these uses too.
  /// </summary>
  internal const string ThenInfix = " then ";

  // The method called on the property the name reads (x.P.M(…) or P.M(…)), or null.
  private static string? CalledOn(SimpleNameSyntax name) {
    ExpressionSyntax read = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;
    return read.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax call } next && next.Expression == read && call.Expression == next
      ? next.Name.Identifier.ValueText : null;
  }

  // The static type a member is used on: the expression before the dot (or ?.), the object an initializer sets, or
  // the class around an unqualified name.
  private static ITypeSymbol? Receiver(SemanticModel model, SimpleNameSyntax name) => name.Parent switch {
    MemberAccessExpressionSyntax access when access.Name == name => model.GetTypeInfo(access.Expression).Type,
    MemberBindingExpressionSyntax => name.Ancestors().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault() is { } conditional
      ? model.GetTypeInfo(conditional.Expression).Type : null,
    AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax created } } assignment when assignment.Left == name
      => model.GetTypeInfo(created).Type,
    QualifiedNameSyntax or AliasQualifiedNameSyntax => null,
    _ => model.GetEnclosingSymbol(name.SpanStart) switch {
      INamedTypeSymbol type => type,
      { ContainingType: { } type } => type,
      _ => null,
    },
  };

  // The receiver itself or its nearest base WinForms declares.
  private static INamedTypeSymbol? Covering(ITypeSymbol? type) {
    for (var t = type as INamedTypeSymbol; t is not null; t = t.BaseType)
      if (IsCovered(t.OriginalDefinition))
        return t.OriginalDefinition;
    return null;
  }

  private static ISymbol? Add(SortedDictionary<string, int> uses, ISymbol? symbol, bool assigned = false) {
    if (symbol is IAliasSymbol alias)
      symbol = alias.Target;
    symbol = symbol switch {
      IMethodSymbol { ReducedFrom: { } reduced } => reduced,
      IMethodSymbol method => method.OriginalDefinition,
      IPropertySymbol property => property.OriginalDefinition,
      IFieldSymbol field => field.OriginalDefinition,
      IEventSymbol @event => @event.OriginalDefinition,
      _ => symbol,
    };
    symbol = Root(symbol);
    string? key = symbol switch {
      INamedTypeSymbol type when IsCovered(type) => Key(type),
      INamedTypeSymbol => null,
      IMethodSymbol { MethodKind: MethodKind.Constructor, ContainingType.TypeKind: TypeKind.Delegate } => null,
      not null when IsCovered(symbol) => Key(symbol),
      _ => null,
    };
    if (key is null)
      return null;

    uses[key] = uses.GetValueOrDefault(key) + 1;
    if (assigned && symbol is IPropertySymbol)
      uses[key + SetSuffix] = uses.GetValueOrDefault(key + SetSuffix) + 1;
    return symbol;
  }

  /// <summary>
  /// Parses C# sources and binds them against <paramref name="references"/> (the runtime and the WinForms reference
  /// pack). Errors elsewhere in the project (a missing third-party library) only leave those names unbound.
  /// </summary>
  internal static CSharpCompilation Compile(IEnumerable<(string Path, string Text)> sources, IEnumerable<MetadataReference> references) {
    var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
    var trees = sources.OrderBy(static s => s.Path, StringComparer.Ordinal).Select(s => CSharpSyntaxTree.ParseText(s.Text, options, s.Path));
    return CSharpCompilation.Create("Uses", trees, references, new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
  }

  /// <summary>One baseline row per used key: <c>Entry | api | Key | count</c>.</summary>
  internal static IEnumerable<string> Rows(string entry, IReadOnlyDictionary<string, int> uses)
    => uses.Select(u => $"{entry} | api | {u.Key} | {u.Value}");
}
