using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

/// <summary>Writes the toolkit's names for those of the FrameworkExtensions charts and diagrams in one file (#557).</summary>
internal sealed class FrameworkControlsRewriter(SemanticModel model, MigrationReport report) : CSharpSyntaxRewriter(visitIntoStructuredTrivia: true) {
  private const string Moved = "FrameworkControls.Using";
  private readonly HashSet<string> _reported = new(StringComparer.Ordinal);

  /// <summary>The methods of a <c>List&lt;T&gt;</c> the compatibility package has for the toolkit's collections.</summary>
  private static readonly HashSet<string> ListMethods = ["Find", "FindAll", "FindIndex", "FindLast", "Exists", "TrueForAll", "RemoveAll", "RemoveRange", "InsertRange", "GetRange", "ForEach", "Sort", "ConvertAll", "AddRange"];

  /// <summary>The namespaces the file needs, for its types and for extension members.</summary>
  internal HashSet<string> Imports { get; } = new(StringComparer.Ordinal);

  /// <summary>Whether every type is written with its namespace.</summary>
  internal bool FullNames { get; init; }

  /// <summary>Whether the project draws C4 diagrams, which show a node's <c>Tag</c> as its description.</summary>
  internal bool DescribesC4 { get; init; }

  /// <summary>Whether the project turns a control's animation on.</summary>
  internal bool Animates { get; init; }

  #region Names

  private static bool IsOriginal(ISymbol? symbol) => symbol?.ContainingAssembly?.Name == FrameworkControls.SourcePackage;

  /// <summary>The original's type a name stands for.</summary>
  private INamedTypeSymbol? TypeOf(SyntaxNode node) {
    if (model.GetAliasInfo(node) is not null)
      return null;
    var info = model.GetSymbolInfo(node);
    return (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is INamedTypeSymbol type && IsOriginal(type) ? type : null;
  }

  /// <summary>The original's member an expression names.</summary>
  private ISymbol? MemberOf(ExpressionSyntax node) {
    var info = model.GetSymbolInfo(node);
    return (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is (IPropertySymbol or IEventSymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary } or IFieldSymbol) and var symbol
      && IsOriginal(symbol) ? symbol.OriginalDefinition : null;
  }

  private string Name(INamedTypeSymbol type, SyntaxNode node) {
    var target = node.Parent is ObjectCreationExpressionSyntax or BaseTypeSyntax ? FrameworkControlsTable.OwnTypeName(type) : FrameworkControlsTable.TypeName(type);
    if (_reported.Add(target))
      this.Report(node, type.ToDisplayString(), $"Becomes {target}.", MigrationOutcome.Mapped);
    return this.Name(target, FrameworkControlsTable.Element(type), node);
  }

  /// <summary>A toolkit type that may be generic over the counterpart of an original one.</summary>
  private string Name(string target, INamedTypeSymbol? element, SyntaxNode node) => target.IndexOf('<') is var generic and > 0
    ? $"{this.Name(target[..generic], node)}<{this.Name(FrameworkControlsTable.TypeName(element!), node)}>"
    : this.Name(target, node);

  /// <summary>A toolkit type as the file can write it: its simple name where that means nothing else there.</summary>
  private string Name(string target, SyntaxNode node) {
    var dot = target.LastIndexOf('.');
    var simple = target[(dot + 1)..];
    // A using directive does not see what the others bring in.
    if (this.FullNames || node.FirstAncestorOrSelf<UsingDirectiveSyntax>() is not null || model.LookupNamespacesAndTypes(node.SpanStart, name: simple).Any(static s => !IsOriginal(s)) || node.SyntaxTree.FilePath.EndsWith(WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase))
      return "global::" + target;
    this.Imports.Add(target[..dot]);
    return simple;
  }

  private void Report(SyntaxNode node, string item, string detail, MigrationOutcome outcome = MigrationOutcome.Adjusted)
    => report.Add(new(model.SyntaxTree.FilePath, node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, item, outcome, detail) {
      Original = outcome == MigrationOutcome.Mapped ? null : node.ToString(),
    });

  public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node)
    => this.TypeOf(node) is { } type ? ParseName(this.Name(type, node)).WithTriviaFrom(node) : base.VisitQualifiedName(node);

  public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node) {
    if (node.IsVar || node.Parent is NameEqualsSyntax or MemberBindingExpressionSyntax || node.Parent is MemberAccessExpressionSyntax access && access.Name == node)
      return node;
    if (this.TypeOf(node) is { } type)
      return ParseName(this.Name(type, node)).WithTriviaFrom(node);
    if (this.MemberOf(node) is not { } member)
      return (node.Parent is InvocationExpressionSyntax or ArgumentSyntax or EqualsValueClauseSyntax ? this.ListMember(node, null, node) : null) ?? base.VisitIdentifierName(node);
    if (node.Parent is CrefSyntax)
      return this.Member(node, null, member) as IdentifierNameSyntax ?? node;
    if (node.Parent is NameColonSyntax { Parent: SubpatternSyntax tested } && member is { Name: "Element", ContainingType.Name: "DiagramElementEventArgs" } && !this.NamesElements(tested.Pattern)) {
      this.Imports.Add(FrameworkControls.DiagramsCompat);
      return IdentifierName("Subject").WithTriviaFrom(node);
    }

    if (node.Parent is NameColonSyntax)
      return node.Parent.Parent is SubpatternSyntax && FrameworkControlsTable.Find(member) is var (found, _) ? IdentifierName(found.Path ?? member.Name).WithTriviaFrom(node) : node;
    return this.Member(node, null, member) ?? node;
  }

  public override SyntaxNode? VisitGenericName(GenericNameSyntax node)
    => node.Parent is InvocationExpressionSyntax && this.ListMember(node, null, node) is { } converted ? converted : base.VisitGenericName(node);

  public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
    if (this.TypeOf(node) is { } type)
      return ParseExpression(this.Name(type, node)).WithTriviaFrom(node);
    if (this.MemberOf(node) is { } member && this.Member(node, node.Expression, member) is { } converted)
      return converted;
    return this.ListMember(node, node.Expression, node.Name) ?? base.VisitMemberAccessExpression(node);
  }

  public override SyntaxNode? VisitMemberBindingExpression(MemberBindingExpressionSyntax node) {
    if (this.MemberOf(node) is not { } member || this.Find(member, node) is not var (found, import))
      return base.VisitMemberBindingExpression(node);
    if (import is not null)
      this.Imports.Add(import);
    if (found.Path is not { } path)
      return node;

    this.Renamed(node, member, path);
    var names = path.Split('.');
    ExpressionSyntax result = node.WithName(IdentifierName(names[0])).WithoutTrivia();
    foreach (var name in names.Skip(1))
      result = MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, result, IdentifierName(name));
    return result.WithTriviaFrom(node);
  }

  #endregion

  #region Members

  private void Renamed(SyntaxNode node, ISymbol member, string path) => this.Report(node, $"{member.ContainingType.Name}.{member.Name}", $"Becomes {path}.");

  /// <summary>What becomes of a member where it is read; see <see cref="FrameworkControlsTable.Find(ISymbol)"/>.</summary>
  private (FrameworkMember Member, string? Import)? Find(ISymbol member, ExpressionSyntax node)
    => member is { Name: "Element", ContainingType.Name: "DiagramElementEventArgs" } && !this.AsksForElement(node) ? (new("Subject"), FrameworkControls.DiagramsCompat) : FrameworkControlsTable.Find(member);

  /// <summary>
  /// Whether code only wants to know if what was clicked is a certain element of the diagram's data. What else may have been
  /// clicked, an object a renderer of the application registered, is a no there; anywhere else the code needs that object.
  /// </summary>
  private bool AsksForElement(ExpressionSyntax node) {
    while (node.Parent is ParenthesizedExpressionSyntax || node.Parent is ConditionalAccessExpressionSyntax access && access.WhenNotNull == node)
      node = (ExpressionSyntax)node.Parent;
    return node.Parent switch {
      BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression or (int)SyntaxKind.AsExpression } b => this.TypeOf(b.Right) is not null,
      BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } b => model.GetTypeInfo(b.Left == node ? b.Right : b.Left).Type is { TypeKind: TypeKind.Class } other && IsOriginal(other),
      CastExpressionSyntax c => this.TypeOf(c.Type) is not null,
      IsPatternExpressionSyntax p => this.NamesElements(p.Pattern),
      SwitchExpressionSyntax s => s.Arms.All(a => this.NamesElements(a.Pattern)),
      SwitchStatementSyntax s => s.Sections.SelectMany(static x => x.Labels).All(l => l is DefaultSwitchLabelSyntax || l is CasePatternSwitchLabelSyntax c && this.NamesElements(c.Pattern) || l is CaseSwitchLabelSyntax v && this.TypeOf(v.Value) is not null),
      _ => false,
    };
  }

  /// <summary>Whether a pattern only accepts elements of the original's data, or everything without giving it a name.</summary>
  private bool NamesElements(PatternSyntax pattern) => pattern switch {
    DeclarationPatternSyntax d => this.TypeOf(d.Type) is not null,
    RecursivePatternSyntax r => r.Type is { } type && this.TypeOf(type) is not null,
    TypePatternSyntax t => this.TypeOf(t.Type) is not null,
    ConstantPatternSyntax c => this.TypeOf(c.Expression) is not null,
    UnaryPatternSyntax u => this.NamesElements(u.Pattern),
    BinaryPatternSyntax b => this.NamesElements(b.Left) && this.NamesElements(b.Right),
    ParenthesizedPatternSyntax p => this.NamesElements(p.Pattern),
    _ => pattern is DiscardPatternSyntax,
  };

  /// <summary>A member of the original as the toolkit has it; <see langword="null"/> where nothing changes.</summary>
  private ExpressionSyntax? Member(ExpressionSyntax node, ExpressionSyntax? receiver, ISymbol member) {
    if (member is IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } value)
      return ParseExpression($"{this.Name(value.ContainingType, node)}.{FrameworkControlsTable.Value(value)}").WithTriviaFrom(node);
    if (FrameworkControlsTable.Static(member) is { } @static) {
      var dot = @static.LastIndexOf('.');
      this.Renamed(node, member, @static);
      return ParseExpression($"{this.Name(@static[..dot], node)}{@static[dot..]}").WithTriviaFrom(node);
    }

    if (member.IsStatic || this.Find(member, node) is not var (found, import))
      return null;

    var target = receiver is null ? "this" : this.Visit(receiver)!.WithoutTrivia().ToString();
    var assigned = node.Parent is AssignmentExpressionSyntax assignment && assignment.Left == node;
    if (found.Read is { } read && !assigned) {
      // Where null is what the code asks about, the member itself answers.
      if (found.Path is null && (read.Contains(" as ", StringComparison.Ordinal) || read.Contains(" ?? ", StringComparison.Ordinal)) && this.MayBeNull(node))
        read = "{0}." + member.Name;
      else if (read != "{0}")
        this.Renamed(node, member, read.Replace("{0}.", "", StringComparison.Ordinal));
      if (import is not null)
        this.Imports.Add(import);
      var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, read, target);
      return ParseExpression(text).WithTriviaFrom(node);
    }

    var path = found.Path ?? member.Name;
    if (found.List is { } list && (assigned || this.IsTakenAsList(node)))
      (path, import) = (list, FrameworkControlsTable.Import(FrameworkControlsTable.TypeName(member.ContainingType), list));
    else if (assigned && node.Parent is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Right: var right })
      if (found.Write is { } write)
        path = write;
      else if (found.Plain is { } plain && this.IsPlain(right))
        path = plain;
    if (path != (found.Path ?? member.Name) && path != found.List)
      import = null;
    // Without a name for the point there is nothing an extension member would add.
    if (path == "AddNamedPoint" && node.Parent is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 2 })
      (path, import) = (member.Name, null);
    if (import is not null)
      this.Imports.Add(import);
    if (path == member.Name && import is null)
      return null;

    if (path != member.Name)
      this.Renamed(node, member, path);
    // An extension member needs its object written out, and is none of the base class's own.
    if (receiver is BaseExpressionSyntax && import is not null)
      target = "this";
    return ParseExpression($"{target}.{path}").WithTriviaFrom(node);
  }

  /// <summary>Whether a read is compared, tested with a pattern, given a value for <see langword="null"/> or handed to a member of the same kind.</summary>
  private bool MayBeNull(ExpressionSyntax node) => node.Parent switch {
    BinaryExpressionSyntax b => b.IsKind(SyntaxKind.EqualsExpression) || b.IsKind(SyntaxKind.NotEqualsExpression) || b.IsKind(SyntaxKind.CoalesceExpression) && b.Left == node,
    IsPatternExpressionSyntax => true,
    AssignmentExpressionSyntax a => a.Right == node && this.MemberOf(a.Left) is { } target && FrameworkControlsTable.Find(target)?.Member.Read?.Contains(" ?? ", StringComparison.Ordinal) == true,
    _ => false,
  };

  /// <summary>Whether what takes a list wants a <c>List&lt;T&gt;</c>, not just its items.</summary>
  private bool IsTakenAsList(ExpressionSyntax node) => node.Parent is not (MemberAccessExpressionSyntax or ElementAccessExpressionSyntax or ForEachStatementSyntax or ConditionalAccessExpressionSyntax
      or EqualsValueClauseSyntax { Parent.Parent: VariableDeclarationSyntax { Type.IsVar: true } })
    && model.GetTypeInfo(node).ConvertedType?.Name == "List";

  /// <summary>Whether a value cannot be <see langword="null"/>, though the member it goes to may be.</summary>
  private bool IsPlain(ExpressionSyntax value) => model.GetTypeInfo(value).Type is { IsValueType: true, OriginalDefinition.SpecialType: not SpecialType.System_Nullable_T };

  /// <summary>Whether an expression is a <c>List&lt;T&gt;</c> in the original and a collection of another kind in the toolkit.</summary>
  private bool IsOwnList(ExpressionSyntax expression)
    => this.MemberOf(expression) is { } member && FrameworkControlsTable.Find(member) is ({ List: not null }, _)
      || Collection(model.GetTypeInfo(expression).Type) is { } collection && !FrameworkControlsTable.IsList(collection);

  /// <summary>The original's collection a type is or derives from, or <see langword="null"/>.</summary>
  private static INamedTypeSymbol? Collection(ITypeSymbol? type) {
    for (var t = type as INamedTypeSymbol; t is not null; t = t.BaseType)
      if (IsOriginal(t))
        return FrameworkControlsTable.Element(t) is null ? null : t;
    return null;
  }

  /// <summary>
  /// A method of <c>List&lt;T&gt;</c> on a collection that is no such list in the toolkit; without a receiver it is called
  /// inside a class that derives from the collection.
  /// </summary>
  private ExpressionSyntax? ListMember(ExpressionSyntax node, ExpressionSyntax? receiver, SimpleNameSyntax called) {
    if (model.GetSymbolInfo(node).Symbol is not IMethodSymbol { ContainingType: { Name: "List", ContainingNamespace.Name: "Generic" } list } member)
      return null;

    INamedTypeSymbol? own = null;
    if (receiver is null or BaseExpressionSyntax) {
      own = Collection(model.GetEnclosingSymbol(node.SpanStart)?.ContainingType);
      if (own is null || FrameworkControlsTable.IsList(own))
        return null;
    } else if (!this.IsOwnList(receiver))
      return null;

    if (member.Name != "Reverse" && !ListMethods.Contains(member.Name))
      return null;
    this.Imports.Add(FrameworkControls.Lists);
    var name = member.Name == "Reverse" ? "ReverseItems" : member.Name;
    // Written out, the type arguments of an extension start with the item's.
    if (called is GenericNameSyntax generic) {
      var item = list.TypeArguments[0];
      name += $"<{(item is INamedTypeSymbol type && IsOriginal(type) ? this.Name(type, node) : item.ToMinimalDisplayString(model, node.SpanStart))}, {string.Join(", ", generic.TypeArgumentList.Arguments.Select(a => this.Visit(a)))}>";
    }

    // What the class itself has under the name must not be called for the base's.
    var target = receiver switch {
      null => "this",
      BaseExpressionSyntax => $"(({this.Name(own!, node)})this)",
      _ => this.Visit(receiver)!.WithoutTrivia().ToString(),
    };
    return ParseExpression($"{target}.{name}").WithTriviaFrom(node);
  }

  public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node) {
    if (node.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToArray" } access && node.ArgumentList.Arguments.Count == 0
        && this.IsOwnList(access.Expression))
      return ParseExpression($"global::System.Linq.Enumerable.ToArray({this.Visit(access.Expression)!.WithoutTrivia()})").WithTriviaFrom(node);
    return base.VisitInvocationExpression(node);
  }

  #endregion

  #region Assignments and initializers

  /// <summary>What a setting that goes was, or <see langword="null"/> for any other member.</summary>
  private (ISymbol Member, string Reason)? Dropped(ExpressionSyntax left)
    => this.MemberOf(left) is { } member && FrameworkControlsTable.Find(member) is ({ Dropped: { } reason }, _) ? (member, reason) : null;

  private void ReportDropped(SyntaxNode node, ISymbol member, string reason) => this.Report(node, $"{member.ContainingType.Name}.{member.Name}", "Dropped: " + reason);

  /// <summary>Whether leaving an expression out leaves nothing undone.</summary>
  private bool HasNoEffect(ExpressionSyntax value) => value.DescendantNodesAndSelf().All(n => n is not (InvocationExpressionSyntax or AssignmentExpressionSyntax or AwaitExpressionSyntax or PostfixUnaryExpressionSyntax)
    && n is not PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression }
    && (n is not BaseObjectCreationExpressionSyntax || model.GetTypeInfo(n).Type?.ContainingNamespace?.ToDisplayString().StartsWith("System.Drawing", StringComparison.Ordinal) == true));

  public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node) {
    if (node.Expression is AssignmentExpressionSyntax { Left: var left, Right: var right } && this.Dropped(left) is var (member, reason)) {
      this.ReportDropped(node, member, reason);
      if (!this.HasNoEffect(right))
        return node.WithExpression(ParseExpression($"_ = {this.Visit(right)!.WithoutTrivia()}"));
      return node.Parent is BlockSyntax or SwitchSectionSyntax && !node.GetLeadingTrivia().Any(static t => t.IsDirective) ? null : EmptyStatement().WithTriviaFrom(node);
    }

    // The diagram repaints on its own when its data changes; what a Refresh adds is the animation.
    if (this.Animates && node.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Refresh" } refresh }
        && this.MemberOf(refresh) is { ContainingType.Name: "DiagramControl" } refreshed) {
      var diagram = this.Visit(refresh.Expression)!.WithoutTrivia();
      this.Renamed(node, refreshed, "Refresh and Animate");
      return ParseStatement($"{{ {diagram}.Refresh(); {diagram}.Animate(); }}").WithTriviaFrom(node);
    }

    return base.VisitExpressionStatement(node);
  }

  public override SyntaxNode? VisitAssignmentExpression(AssignmentExpressionSyntax node) {
    if (this.Dropped(node.Left) is var (member, reason)) {
      this.ReportDropped(node, member, reason);
      return this.Visit(node.Right)!.WithTriviaFrom(node);
    }

    var visited = (AssignmentExpressionSyntax)base.VisitAssignmentExpression(node)!;
    return this.IsDescription(node) && node.Left is MemberAccessExpressionSyntax { Expression: var owner }
      ? visited.WithRight(ParseExpression($" {this.Visit(owner)!.WithoutTrivia()}.Description = {visited.Right.WithoutTrivia()}").WithTrailingTrivia(visited.Right.GetTrailingTrivia()))
      : visited;
  }

  /// <summary>Whether a text goes into a node's <c>Tag</c>, where a C4 diagram reads what it says about the node.</summary>
  private bool IsDescription(AssignmentExpressionSyntax node)
    => this.DescribesC4 && this.MemberOf(node.Left) is { Name: "Tag", ContainingType.Name: "DiagramNode" } && model.GetTypeInfo(node.Right).Type?.SpecialType == SpecialType.System_String;

  public override SyntaxNode? VisitInitializerExpression(InitializerExpressionSyntax node) {
    if (!node.IsKind(SyntaxKind.ObjectInitializerExpression))
      return base.VisitInitializerExpression(node);

    var expressions = node.Expressions;
    for (int i = 0, at = 0; i < node.Expressions.Count; ++i, ++at) {
      if (node.Expressions[i] is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } assignment || this.MemberOf(name) is not { } member) {
        expressions = expressions.Replace(expressions[at], (ExpressionSyntax)this.Visit(node.Expressions[i])!);
        continue;
      }

      if (this.Dropped(name) is var (dropped, reason)) {
        this.ReportDropped(assignment, dropped, reason);
        expressions = expressions.RemoveAt(at--);
        continue;
      }

      var path = member.Name;
      if (FrameworkControlsTable.Find(member) is ({ List: { } list }, _)) {
        // A new list with its items: they go straight into the toolkit's.
        if (assignment.Right is BaseObjectCreationExpressionSyntax { ArgumentList: null or { Arguments.Count: 0 }, Initializer: { } items }) {
          expressions = expressions.Replace(expressions[at], assignment.WithRight((ExpressionSyntax)this.Visit(items)!));
          continue;
        }

        if (assignment.Right is not InitializerExpressionSyntax) {
          path = list;
          this.Imports.Add(FrameworkControls.DiagramsCompat);
          this.Renamed(assignment, member, path);
        }
      } else if (FrameworkControlsTable.Find(member) is var (found, import)) {
        path = found.Write ?? (found.Plain is { } plain && this.IsPlain(assignment.Right) ? plain : found.Path ?? path);
        if (import is not null && path == (found.Path ?? member.Name))
          this.Imports.Add(import);
        if (path != member.Name)
          this.Renamed(assignment, member, path);
      }

      var value = (ExpressionSyntax)this.Visit(assignment.Right)!;
      expressions = expressions.Replace(expressions[at], assignment.WithLeft(IdentifierName(path).WithTriviaFrom(name)).WithRight(value));
      if (this.IsDescription(assignment) && this.HasNoEffect(assignment.Right))
        expressions = expressions.Insert(at++, ParseExpression($"Description = {value.WithoutTrivia()}").WithLeadingTrivia(assignment.GetLeadingTrivia()));
    }

    return node.WithExpressions(expressions);
  }

  #endregion

  #region Creation

  public override SyntaxNode? VisitObjectCreationExpression(ObjectCreationExpressionSyntax node) => this.Created(node, (BaseObjectCreationExpressionSyntax)base.VisitObjectCreationExpression(node)!);

  public override SyntaxNode? VisitImplicitObjectCreationExpression(ImplicitObjectCreationExpressionSyntax node) => this.Created(node, (BaseObjectCreationExpressionSyntax)base.VisitImplicitObjectCreationExpression(node)!);

  private ExpressionSyntax Created(BaseObjectCreationExpressionSyntax node, BaseObjectCreationExpressionSyntax visited) {
    if (model.GetTypeInfo(node).Type is not INamedTypeSymbol type || !IsOriginal(type))
      return visited;

    // Any object can be what an element's event is about.
    if (type.Name == "DiagramElementEventArgs" && visited.ArgumentList is { } about)
      return ParseExpression($"{this.Name(FrameworkControls.DiagramsCompat + ".FrameworkDiagramEvents", node)}.ElementArgs{about.WithoutTrivia()}").WithTriviaFrom(node);

    // The type the code declares takes the control's own collection too, so a new list is named.
    if (visited is ImplicitObjectCreationExpressionSyntax { ArgumentList: var given } && FrameworkControlsTable.OwnTypeName(type) is var own && own != FrameworkControlsTable.TypeName(type))
      return ObjectCreationExpression(ParseTypeName(this.Name(own, FrameworkControlsTable.Element(type)!, node)).WithLeadingTrivia(Space), given, visited.Initializer).WithTriviaFrom(node);

    // The third argument of a point names it on the axis; the toolkit's third is what its label says.
    if (type.Name == "ChartPoint" && visited.ArgumentList is { Arguments: { Count: 3 } arguments } list) {
      var label = Enumerable.Range(0, 3).FirstOrDefault(i => arguments[i].NameColon?.Name.Identifier.ValueText == "label", 2);
      var text = arguments[label].Expression;
      visited = WithArguments(visited, list.WithArguments(arguments.RemoveAt(label)));
      return text.IsKind(SyntaxKind.NullLiteralExpression) ? visited : WithMembers(visited, [$"AxisLabel = {text.WithoutTrivia()}"]);
    }

    // The arguments of the chart's events name the point by its place in the series.
    if (FrameworkControlsTable.TypeName(type) == FrameworkControls.Charting + ".ChartPointEventArgs" && visited.ArgumentList is { } raised)
      return ParseExpression($"{this.Name(FrameworkControls.ChartingCompat + ".FrameworkChartEvents", node)}.PointArgs{raised.WithoutTrivia()}").WithTriviaFrom(node);

    if (Defaults(type) is not { } defaults || InInitializeComponent(node))
      return visited;
    var set = node.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>().Select(static a => a.Left.ToString()).ToHashSet(StringComparer.Ordinal) ?? [];
    foreach (var _ in defaults)
      this.Imports.Add(FrameworkControls.ChartingCompat);
    return WithMembers(visited, [.. defaults.Where(d => !set.Contains(d.Member)).Select(d => $"{d.Member} = {this.Fill(d.Value, node)}")]);
  }

  private static BaseObjectCreationExpressionSyntax WithArguments(BaseObjectCreationExpressionSyntax node, ArgumentListSyntax arguments) => node switch {
    ObjectCreationExpressionSyntax o => o.WithArgumentList(arguments),
    ImplicitObjectCreationExpressionSyntax i => i.WithArgumentList(arguments),
    _ => node,
  };

  /// <summary>A creation that sets more members, before the ones it sets already.</summary>
  private static BaseObjectCreationExpressionSyntax WithMembers(BaseObjectCreationExpressionSyntax node, string[] members) {
    if (members.Length == 0)
      return node;

    var comma = Token(SyntaxKind.CommaToken).WithTrailingTrivia(Space);
    var added = members.Select(static m => ParseExpression(m)).ToArray();
    if (node.Initializer is { Expressions.Count: > 0 } initializer) {
      var first = initializer.Expressions[0];
      added[0] = added[0].WithLeadingTrivia(first.GetLeadingTrivia());
      var separators = Enumerable.Repeat(comma, added.Length).ToArray();
      // Where the members stand below each other, these do too.
      if (first.GetLeadingTrivia().Any(static t => t.IsKind(SyntaxKind.WhitespaceTrivia)) && initializer.OpenBraceToken.TrailingTrivia.Any(static t => t.IsKind(SyntaxKind.EndOfLineTrivia)))
        separators[^1] = comma.WithTrailingTrivia(initializer.OpenBraceToken.TrailingTrivia.Where(static t => t.IsKind(SyntaxKind.EndOfLineTrivia)).Take(1));
      else
        initializer = initializer.WithExpressions(initializer.Expressions.Replace(first, first.WithLeadingTrivia()));
      return node.WithInitializer(initializer.WithExpressions(SeparatedList(added.Concat(initializer.Expressions), separators.Concat(initializer.Expressions.GetSeparators()))));
    }

    var trailing = node.GetTrailingTrivia();
    var created = InitializerExpression(SyntaxKind.ObjectInitializerExpression, SeparatedList(added, Enumerable.Repeat(comma, added.Length - 1)))
      .WithOpenBraceToken(Token(SyntaxKind.OpenBraceToken).WithLeadingTrivia(Space).WithTrailingTrivia(Space))
      .WithCloseBraceToken(Token(SyntaxKind.CloseBraceToken).WithLeadingTrivia(Space));
    if (node is ObjectCreationExpressionSyntax { ArgumentList: null } bare)
      node = bare.WithType(bare.Type.WithoutTrailingTrivia());
    return WithInitializerOf(node.WithInitializer(null).WithoutTrailingTrivia(), created).WithTrailingTrivia(trailing);

    static BaseObjectCreationExpressionSyntax WithInitializerOf(BaseObjectCreationExpressionSyntax node, InitializerExpressionSyntax value) => node.WithInitializer(value);
  }

  /// <summary>
  /// What the original's constructor sets otherwise than the toolkit's: the size, dashed grid lines on both axes, and
  /// data labels that show a point's name.
  /// </summary>
  private static (string Member, string Value)[]? Defaults(INamedTypeSymbol type) => type.Name switch {
    "AdvancedChart" => [("Size", "new(500, 400)"), ("ShowGrid", "true"), ("GridLineStyle", "{ChartGridLineStyle}.Dashed"), ("DataLabelsShowNames", "true")],
    "SimpleChart" => [("Size", "new(400, 300)"), ("ShowGrid", "true")],
    _ => null,
  };

  private string Fill(string value, SyntaxNode node) => value.Contains("{ChartGridLineStyle}", StringComparison.Ordinal)
    ? value.Replace("{ChartGridLineStyle}", this.Name(FrameworkControls.ChartingCompat + ".ChartGridLineStyle", node), StringComparison.Ordinal) : value;

  private static bool InInitializeComponent(SyntaxNode node) => node.FirstAncestorOrSelf<MethodDeclarationSyntax>()?.Identifier.ValueText == "InitializeComponent";

  /// <summary>
  /// In <c>InitializeComponent</c>, the statements that give a chart the original's defaults, right after its creation; the
  /// original's designer writes none of them. The toolkit's own members, so that the designer shows them.
  /// </summary>
  public override SyntaxNode? VisitBlock(BlockSyntax node) {
    var visited = (BlockSyntax)base.VisitBlock(node)!;
    if (!InInitializeComponent(node))
      return visited;

    var assigned = node.Statements.OfType<ExpressionStatementSyntax>().Select(static s => s.Expression).OfType<AssignmentExpressionSyntax>().Select(static a => a.Left.ToString()).ToHashSet(StringComparer.Ordinal);
    var statements = new List<StatementSyntax>();
    // Statements that went have no counterpart: follow the creations by what they assign.
    var creations = node.Statements.Select(s => (Statement: s, Target: this.CreatedChart(s))).Where(static c => c.Target is not null).ToDictionary(static c => c.Target!, static c => c.Statement, StringComparer.Ordinal);
    foreach (var statement in visited.Statements) {
      statements.Add(statement);
      if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: var left, Right: BaseObjectCreationExpressionSyntax } } || !creations.Remove(left.ToString(), out var original))
        continue;

      var target = left.ToString();
      var type = ((INamedTypeSymbol)model.GetTypeInfo(((AssignmentExpressionSyntax)((ExpressionStatementSyntax)original).Expression).Right).Type!).Name;
      var dash = $"global::{FrameworkControls.Charting}.ChartLineStyle.Dash";
      (string Original, string Statement)[] defaults = type == "AdvancedChart" ? [
        ("Size", "Size = new System.Drawing.Size(500, 400)"),
        ("XAxis.ShowGrid", "XAxis.MajorGrid.Enabled = true"), ("YAxis.ShowGrid", "YAxis.MajorGrid.Enabled = true"),
        ("XAxis.GridLineStyle", "XAxis.MajorGrid.LineDashStyle = " + dash), ("YAxis.GridLineStyle", "YAxis.MajorGrid.LineDashStyle = " + dash),
        ("", "DataLabelsShowNames = true"),
      ] : [
        ("Size", "Size = new System.Drawing.Size(400, 300)"),
        ("ShowGrid", "XAxis.MajorGrid.Enabled = true"), ("ShowGrid", "YAxis.MajorGrid.Enabled = true"),
      ];
      var added = defaults.Where(d => !assigned.Contains($"{target}.{d.Original}")).Select(d => $"{target}.{d.Statement};").ToArray();
      this.Report(original, target, "Keep the original's look: " + string.Join(" ", added));
      var indent = original.GetLeadingTrivia().LastOrDefault(static t => t.IsKind(SyntaxKind.WhitespaceTrivia));
      statements.AddRange(added.Select(s => ParseStatement(s + "\n").WithLeadingTrivia(indent)));
    }

    return visited.WithStatements(List(statements));
  }

  private string? CreatedChart(StatementSyntax statement)
    => statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: var left, Right: BaseObjectCreationExpressionSyntax creation } }
      && model.GetTypeInfo(creation).Type is INamedTypeSymbol type && IsOriginal(type) && Defaults(type) is not null ? left.ToString() : null;

  #endregion

  #region Derived controls

  /// <summary>
  /// A class derived from one of the controls: its constructors give it the original's defaults, and an <c>On…</c> method
  /// the toolkit's control does not have becomes a handler of the event.
  /// </summary>
  public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node) {
    var visited = (ClassDeclarationSyntax)base.VisitClassDeclaration(node)!;
    if (model.GetDeclaredSymbol(node) is not { BaseType: { } parent } declared || !IsOriginal(parent) || parent.TypeKind != TypeKind.Class
        || !declared.DeclaringSyntaxReferences.Select(static r => r.GetSyntax()).OfType<ClassDeclarationSyntax>().First(static c => c.BaseList is not null).Equals(node))
      return visited;

    var statements = new List<string>();
    if (Defaults(parent) is { } defaults) {
      this.Imports.Add(FrameworkControls.ChartingCompat);
      statements.AddRange(defaults.Select(d => $"this.{d.Member} = {this.Fill(d.Value, node)};"));
    }

    foreach (var method in node.Members.OfType<MethodDeclarationSyntax>())
      if (this.RaisedEvent(method) is var (raised, import)) {
        if (import is not null)
          this.Imports.Add(import);
        statements.Add($"this.{raised} += (_, e) => this.{method.Identifier.ValueText}(e);");
      }
    if (statements.Count == 0)
      return visited;

    this.Report(node.BaseList!, declared.Name, "Its constructors start with: " + string.Join(" ", statements));
    var constructors = visited.Members.OfType<ConstructorDeclarationSyntax>().Where(static c => !c.Modifiers.Any(SyntaxKind.StaticKeyword)).ToArray();
    var eol = node.ToFullString().Contains("\r\n", StringComparison.Ordinal) ? CarriageReturnLineFeed : LineFeed;
    if (constructors.Length == 0) {
      var indent = visited.Members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(static t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() ?? "  ";
      var text = $"{indent}public {declared.Name}() {{{eol}{string.Concat(statements.Select(s => $"{indent}  {s}{eol}"))}{indent}}}{eol}{eol}";
      var first = ParseMemberDeclaration(text)!;
      if (visited.OpenBraceToken.TrailingTrivia.All(static t => !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        first = first.WithLeadingTrivia(first.GetLeadingTrivia().Insert(0, eol));
      return visited.WithMembers(visited.Members.Insert(0, first));
    }

    return visited.ReplaceNodes(constructors.Where(static c => c.Initializer is not { RawKind: (int)SyntaxKind.ThisConstructorInitializer }), (_, constructor) => {
      var body = constructor.Body ?? Block(ExpressionStatement(constructor.ExpressionBody!.Expression)).WithTrailingTrivia(eol);
      var indent = constructor.GetLeadingTrivia().LastOrDefault(static t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() + "  ";
      var added = statements.Select(s => ParseStatement(s).WithLeadingTrivia(Whitespace(indent)).WithTrailingTrivia(eol));
      return constructor.WithExpressionBody(null).WithSemicolonToken(default).WithBody(body.WithStatements(body.Statements.InsertRange(0, added)));
    });
  }

  /// <summary>The event an override raises in the original, as the toolkit names it, where the toolkit has no such method.</summary>
  private (string Path, string? Import)? RaisedEvent(MethodDeclarationSyntax method) {
    if (model.GetDeclaredSymbol(method)?.OverriddenMethod is not { } overridden || !IsOriginal(overridden) || !overridden.Name.StartsWith("On", StringComparison.Ordinal)
        || FrameworkControlsTable.Find(overridden) is not null
        || overridden.ContainingType.GetMembers(overridden.Name[2..]).OfType<IEventSymbol>().FirstOrDefault() is not { } raised || FrameworkControlsTable.Find(raised) is not var (found, import))
      return null;
    return (found.Path ?? raised.Name, import);
  }

  public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node) {
    if (this.RaisedEvent(node) is null)
      return base.VisitMethodDeclaration(node);

    // Its base raised the event, which happens before this is called now.
    var name = node.Identifier.ValueText;
    var calls = node.DescendantNodes().OfType<ExpressionStatementSyntax>().Where(s => s.Parent is BlockSyntax && s.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name.Identifier.ValueText: var called } } && called == name).ToHashSet();
    _raising.UnionWith(calls);
    var visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
    return visited.WithModifiers(TokenList(visited.Modifiers.Select(static m => m.IsKind(SyntaxKind.OverrideKeyword) ? Token(SyntaxKind.VirtualKeyword).WithTriviaFrom(m) : m)));
  }

  private readonly HashSet<ExpressionStatementSyntax> _raising = [];

  public override SyntaxNode? Visit(SyntaxNode? node) => node is ExpressionStatementSyntax statement && _raising.Contains(statement) ? null : base.Visit(node);

  #endregion

  #region Switches

  /// <summary>Two names of the original that mean the same chart (<c>Bar</c>, <c>GroupedBar</c>): the first label of a switch keeps it.</summary>
  public override SyntaxNode? VisitSwitchStatement(SwitchStatementSyntax node) {
    var visited = (SwitchStatementSyntax)base.VisitSwitchStatement(node)!;
    if (model.GetTypeInfo(node.Expression).Type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } type || !IsOriginal(type))
      return visited;

    var seen = new HashSet<string>(StringComparer.Ordinal);
    var sections = new List<SwitchSectionSyntax>();
    foreach (var section in visited.Sections) {
      var labels = section.Labels.Where(l => l is not CaseSwitchLabelSyntax { Value: var value } || seen.Add(value.WithoutTrivia().ToString())).ToArray();
      if (labels.Length == 0)
        this.Report(node, type.Name, "A case went: an earlier one stands for the same chart type now.", MigrationOutcome.NeedsAttention);
      else
        sections.Add(section.WithLabels(List(labels)));
    }

    return visited.WithSections(List(sections));
  }

  public override SyntaxNode? VisitSwitchExpression(SwitchExpressionSyntax node) {
    var visited = (SwitchExpressionSyntax)base.VisitSwitchExpression(node)!;
    if (model.GetTypeInfo(node.GoverningExpression).Type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } type || !IsOriginal(type))
      return visited;

    var seen = new HashSet<string>(StringComparer.Ordinal);
    var arms = visited.Arms;
    for (var i = 0; i < arms.Count; ++i)
      if (arms[i] is { WhenClause: null, Pattern: ConstantPatternSyntax pattern } && !seen.Add(pattern.WithoutTrivia().ToString())) {
        this.Report(node, type.Name, "An arm went: an earlier one stands for the same chart type now.", MigrationOutcome.NeedsAttention);
        arms = arms.RemoveAt(i--);
      }
    return visited.WithArms(arms);
  }

  #endregion

  #region Usings

  public override SyntaxNode? VisitUsingDirective(UsingDirectiveSyntax node) {
    if (node.StaticKeyword.IsKind(SyntaxKind.None) && node.Name is { } name && Namespace(name.ToString().Replace("global::", "", StringComparison.Ordinal)) is { } target) {
      var moved = node.WithName(ParseName(target).WithTriviaFrom(name));
      return node.Alias is null ? moved.WithAdditionalAnnotations(new SyntaxAnnotation(Moved, target)) : moved;
    }

    return base.VisitUsingDirective(node);

    static string? Namespace(string name) => name switch {
      "System.Windows.Forms.Charting" => FrameworkControls.Charting,
      "System.Windows.Forms.Charting.Renderers" => FrameworkControls.ChartingCompat + ".Renderers",
      "System.Windows.Forms.Charting.Diagrams" => FrameworkControls.Diagrams,
      "System.Windows.Forms.Charting.Diagrams.Renderers" => FrameworkControls.DiagramsCompat + ".Renderers",
      _ => null,
    };
  }

  /// <summary>The file with the usings it needs: those of the original go where nothing uses their counterpart.</summary>
  /// <param name="root">The rewritten file.</param>
  /// <param name="project">The namespaces any file of the project needs, for the global usings.</param>
  /// <param name="newLine">The file's line ending.</param>
  internal CompilationUnitSyntax Finish(CompilationUnitSyntax root, IReadOnlySet<string> project, string newLine) {
    var moved = root.GetAnnotatedNodes(Moved).OfType<UsingDirectiveSyntax>().ToArray();
    var needed = new HashSet<string>(this.Imports, StringComparer.Ordinal);
    var unused = new List<UsingDirectiveSyntax>();
    foreach (var directive in moved) {
      var name = directive.Name!.ToString();
      if (!(directive.GlobalKeyword.IsKind(SyntaxKind.None) ? needed.Remove(name) : project.Contains(name)))
        unused.Add(directive);
    }

    // A namespace the file still needs takes the place of one it does not.
    var missing = new Queue<string>(needed.Where(n => !root.Usings.Any(u => u.Alias is null && u.StaticKeyword.IsKind(SyntaxKind.None) && !unused.Contains(u) && u.Name?.ToString() == n)).Order(StringComparer.Ordinal));
    var replaced = new Dictionary<UsingDirectiveSyntax, UsingDirectiveSyntax>();
    foreach (var directive in unused.Where(static u => u.GlobalKeyword.IsKind(SyntaxKind.None)).ToArray())
      if (missing.TryDequeue(out var name)) {
        replaced[directive] = directive.WithName(ParseName(name).WithTriviaFrom(directive.Name!));
        unused.Remove(directive);
      }

    root = root.TrackNodes(unused);
    root = root.ReplaceNodes(replaced.Keys.Select(k => root.DescendantNodes().OfType<UsingDirectiveSyntax>().First(u => u.IsEquivalentTo(k) && u.HasAnnotations(Moved))).Distinct(),
      (_, current) => replaced.First(r => r.Key.IsEquivalentTo(current)).Value);
    foreach (var directive in unused)
      root = root.RemoveNode(root.GetCurrentNode(directive)!, directive.GetLeadingTrivia().Any(static t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)) ? SyntaxRemoveOptions.KeepLeadingTrivia : SyntaxRemoveOptions.KeepNoTrivia)!;
    foreach (var name in missing) {
      var directive = UsingDirective(ParseName(name)).NormalizeWhitespace().WithTrailingTrivia(EndOfLine(newLine));
      if (root.Usings.LastOrDefault() is { } previous && !previous.GetTrailingTrivia().Any(static t => t.IsKind(SyntaxKind.EndOfLineTrivia)))
        directive = directive.WithLeadingTrivia(EndOfLine(newLine));
      root = root.AddUsings(directive);
    }

    return root;
  }

  #endregion
}
