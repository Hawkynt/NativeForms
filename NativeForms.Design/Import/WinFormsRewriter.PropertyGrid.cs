using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// PropertyGrid.SelectedObject: WinForms reads the object's properties by reflection, NativeForms asks the
// object through IGridEditable. A class of the project assigned to it is marked [GridEditable], as is the
// class of a property with an ExpandableObjectConverter, which opens into rows of its own, so the source generator writes its rows; any other object is reported.
internal sealed partial class WinFormsRewriter {
  private const string GridEditable = "global::" + Toolkit + ".GridEditable";

  /// <summary>The classes the project assigns to a property grid's selection, by full name; set by the converter.</summary>
  internal IReadOnlySet<string>? Described { get; init; }

  /// <summary>
  /// Finds what the project assigns to <c>PropertyGrid.SelectedObject</c> and <c>SelectedObjects</c>: the
  /// classes declared in its sources that the generator can describe, by full name. Every other object is
  /// reported, as it shows no rows until it implements <c>IGridEditable</c>.
  /// </summary>
  internal static HashSet<string> DescribedTypes(CSharpCompilation compilation, IEnumerable<SyntaxTree> trees, MigrationReport report) {
    var described = new HashSet<string>(StringComparer.Ordinal);
    foreach (var tree in trees) {
      var model = compilation.GetSemanticModel(tree);
      foreach (var assignment in tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>()) {
        if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || Member(assignment.Left) is not { Name: "SelectedObject" or "SelectedObjects" } member
            || !IsPropertyGridMember(model, member.Node, member.Receiver))
          continue;

        IEnumerable<ExpressionSyntax> values = member.Name == "SelectedObject" ? [assignment.Right] : SelectedElements(assignment.Right);
        foreach (var value in values) {
          if (value.IsKind(SyntaxKind.NullLiteralExpression))
            continue;

          var type = model.GetTypeInfo(value).Type;
          if (member.Name == "SelectedObjects" && ReferenceEquals(value, assignment.Right))
            type = (type as IArrayTypeSymbol)?.ElementType;

          var line = value.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
          if (Describable(type) is not null)
            AddDescribed(described, (INamedTypeSymbol)type!);
          else
            report.Add(new(tree.FilePath, line, member.Name, MigrationOutcome.NeedsAttention,
              $"{value} ({type?.ToDisplayString() ?? "unknown type"}) shows no rows until it implements IGridEditable; mark its class [GridEditable] or describe it with PopulateGrid.") {
              Original = assignment.ToString(),
            });
        }
      }
    }

    return described;
  }

  /// <summary>
  /// Adds <paramref name="type"/> and the classes of its properties that WinForms opens into child rows: those with an
  /// <c>ExpandableObjectConverter</c>, on the class or on the property. They need a description of their own to open here.
  /// </summary>
  private static void AddDescribed(HashSet<string> described, INamedTypeSymbol type) {
    if (!described.Add(type.ToDisplayString()))
      return;

    foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
      if (property is { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public, Type: INamedTypeSymbol value }
          && (HasExpandableConverter(property) || HasExpandableConverter(value)) && Describable(value) is not null)
        AddDescribed(described, value);
  }

  private static bool HasExpandableConverter(ISymbol symbol) {
    foreach (var attribute in symbol.GetAttributes())
      if (attribute.AttributeClass?.Name == "TypeConverterAttribute" && attribute.ConstructorArguments is [{ Value: ITypeSymbol converter }])
        for (var type = converter; type is not null; type = type.BaseType)
          if (type.Name == "ExpandableObjectConverter")
            return true;

    return false;
  }

  private static bool IsPropertyGridMember(SemanticModel model, ExpressionSyntax node, ExpressionSyntax? receiver) {
    if (model.GetSymbolInfo(node).Symbol is IPropertySymbol property)
      return InheritsPropertyGrid(property.ContainingType);

    // Without the reference pack the member does not resolve: go by the receiver's declared type.
    return receiver is not null && model.GetTypeInfo(receiver).Type is { } type
      && (InheritsPropertyGrid(type) || type.Name == "PropertyGrid");
  }

  private static bool InheritsPropertyGrid(ITypeSymbol? type) {
    for (; type is not null; type = type.BaseType)
      if (type.ToDisplayString() == Forms + ".PropertyGrid")
        return true;

    return false;
  }

  /// <summary>The elements of a written array (<c>new object[] { a, b }</c>, <c>[a, b]</c>), or the expression itself.</summary>
  private static IEnumerable<ExpressionSyntax> SelectedElements(ExpressionSyntax value) => value switch {
    ArrayCreationExpressionSyntax { Initializer: { } init } => init.Expressions,
    ImplicitArrayCreationExpressionSyntax { Initializer: { } init } => init.Expressions,
    CollectionExpressionSyntax collection => collection.Elements.OfType<ExpressionElementSyntax>().Select(static e => e.Expression),
    _ => [value],
  };

  /// <summary>The full name of a class the generator can describe: declared in the project's sources,
  /// top-level, non-generic and not static; otherwise <see langword="null"/>.</summary>
  private static string? Describable(ITypeSymbol? type)
    => type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsStatic: false, IsGenericType: false, ContainingType: null } named
       && named.Locations.Any(static l => l.IsInSource)
        ? named.ToDisplayString()
        : null;

  /// <summary>Marks <paramref name="visited"/> (the rewritten <paramref name="node"/>) <c>[GridEditable]</c>
  /// and <c>partial</c> when the project selects it into a property grid.</summary>
  private ClassDeclarationSyntax DescribeForPropertyGrid(ClassDeclarationSyntax node, ClassDeclarationSyntax visited) {
    if (this.Described is not { Count: > 0 } described || model.GetDeclaredSymbol(node) is not { } symbol
        || !described.Contains(symbol.ToDisplayString()))
      return visited;

    if (!visited.Modifiers.Any(SyntaxKind.PartialKeyword)) {
      var keyword = visited.Keyword;
      var partial = Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(Space);
      visited = visited.Modifiers.Count == 0
        ? visited.WithKeyword(keyword.WithLeadingTrivia()).WithModifiers(TokenList(partial.WithLeadingTrivia(keyword.LeadingTrivia)))
        : visited.WithModifiers(visited.Modifiers.Add(partial));
    }

    // The attribute goes on one declaration only: the first, where a partial class has several.
    if (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() != node
        || node.AttributeLists.SelectMany(static a => a.Attributes).Any(static a => a.Name.ToString() is "GridEditable" or "GridEditableAttribute"))
      return visited;

    var leading = visited.GetLeadingTrivia();
    var indent = leading.Count > 0 && leading[^1].IsKind(SyntaxKind.WhitespaceTrivia) ? leading[^1] : default;
    var attribute = AttributeList(SingletonSeparatedList(Attribute(ParseName(GridEditable))))
      .WithLeadingTrivia(leading).WithTrailingTrivia(indent == default ? TriviaList(LineFeed) : TriviaList(LineFeed, indent));
    this.Record(node, symbol.Name, "Marked [GridEditable] so a property grid lists its properties without reflection.");
    return visited.WithoutLeadingTrivia().WithAttributeLists(visited.AttributeLists.Insert(0, attribute));
  }
}
