using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

internal static partial class WinFormsLegacy {
  /// <summary>The members every tool strip item has, so that an item read from a collection needs no cast for them.</summary>
  private static readonly HashSet<string> ItemMembers = new(StringComparer.Ordinal) {
    "Text", "Enabled", "Visible", "ToolTipText", "Tag", "Image", "ImageIndex", "ImageKey", "Click", "PerformClick", "Owner", "OwnerItem",
    "Bounds", "Width", "Height", "Name",
  };

  /// <summary>
  /// The condition under which an event's translated handler runs, where the toolkit event is raised more often
  /// than the original (written with <c>{sender}</c>); none so far.
  /// </summary>
  private static readonly Dictionary<(Kind Kind, string Event), string> EventConditions = [];

  /// <summary>
  /// An override of a removed control's protected member in a project's class deriving from it, and the toolkit
  /// member it overrides instead: its name, the parameter type when that changes, and a guard put before its body
  /// that leaves the call to the base when the original would not have run.
  /// </summary>
  private static readonly Dictionary<(Kind Kind, string Member), (string Name, string? Parameter, string? Guard)> Overrides = new() {
    [(Kind.DataGrid, "OnRowHeaderClick")] = ("OnRowHeaderMouseClick", Forms + "DataGridViewCellMouseEventArgs", null),
    [(Kind.DataGrid, "OnScroll")] = ("OnScroll", Forms + "ScrollEventArgs", null),
    [(Kind.MenuItem, "OnPopup")] = ("OnDropDownOpening", null, null),
    [(Kind.MenuItem, "OnInitMenuPopup")] = ("OnDropDownOpening", null, null),
    [(Kind.MenuItem, "OnSelect")] = ("OnHighlighted", null, null),
    [(Kind.ContextMenu, "OnPopup")] = ("OnOpening", "System.ComponentModel.CancelEventArgs", null),
    [(Kind.ContextMenu, "OnCollapse")] = ("OnClosed", Forms + "ToolStripDropDownClosedEventArgs", null),
    [(Kind.MainMenu, "OnCollapse")] = ("OnMenuDeactivate", null, null),
    [(Kind.StatusBar, "OnPanelClick")] = ("OnItemClicked", null, null),
    [(Kind.ToolBar, "OnButtonClick")] = ("OnItemClicked", null, null),
    [(Kind.ToolBar, "OnButtonDropDown")] = ("OnItemDropDownOpening", null, null),
  };

  /// <summary>The status bar's and tool bar's enums the compatibility package keeps, which translated members read as.</summary>
  private static readonly HashSet<string> CompatEnums = new(StringComparer.Ordinal) {
    "StatusBarPanelAutoSize", "StatusBarPanelBorderStyle", "StatusBarPanelStyle", "ToolBarAppearance", "ToolBarTextAlign", "ToolBarButtonStyle",
  };

  /// <summary>Rewrites one file: types, members, values and, in <c>InitializeComponent</c>, whole statements.</summary>
  private sealed partial class Rewriter(Project project, SyntaxTree tree) : CSharpSyntaxRewriter {
    private readonly bool _usesForms = UsesForms(tree.GetCompilationUnitRoot());
    private ClassModel? _class;
    private int _line;

    /// <summary>Whether the statements visited are InitializeComponent's, whose own rules give a panel its defaults.</summary>
    private bool _designer;

    /// <summary>Statements written in the successors' terms (a label's AutoSize and BorderStyle), which no rule translates again.</summary>
    private readonly HashSet<string> _successorStatements = new(StringComparer.Ordinal);

    /// <summary>Whether the file keeps a member the compatibility package serves.</summary>
    public bool UsesCompat { get; private set; }

    private void Record(SyntaxNode node, string item, string reason, MigrationOutcome outcome = MigrationOutcome.Adjusted)
      => project.Report.Add(new(tree.FilePath, node.SyntaxTree == tree ? node.GetLocation().GetLineSpan().StartLinePosition.Line + 1 : _line, item, outcome, reason) {
        Original = node.ToString(),
      });

    public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node) {
      // A class deriving from a removed menu calls the members the compatibility package serves on itself (CloneMenu, FindMergePosition).
      if (node.BaseList?.Types is [var first, ..] && project.TypeKind(first.Type, _usesForms) is Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem)
        this.UsesCompat = true;
      var outer = _class;
      _class = project.Classes.GetValueOrDefault(Key(node));
      var visited = (ClassDeclarationSyntax)base.VisitClassDeclaration(node)!;
      if (_class is { } model) {
        var members = visited.Members;
        var designerPart = model.Initialize?.SyntaxTree == tree && node.Members.Contains(model.Initialize);
        if (designerPart)
          foreach (var (name, type, after) in model.NewFields) {
            var index = members.IndexOf(m => m is FieldDeclarationSyntax f && f.Declaration.Variables.Any(v => v.Identifier.ValueText == after));
            var anchor = index >= 0 ? members[index] : members.Last();
            var field = ParseMemberDeclaration($"private {Forms}{type} {name};")!.WithLeadingTrivia(anchor.GetLeadingTrivia()).WithTrailingTrivia(LineFeed);
            members = members.Insert(index >= 0 ? index + 1 : members.Count, field);
          }

        if (model.CodePart is { } code && code.Tree == tree && code.Type.Span == node.Span && model.Generated.Count > 0) {
          var indent = members.FirstOrDefault()?.GetLeadingTrivia().Where(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).LastOrDefault().ToString() ?? "    ";
          foreach (var member in model.Generated)
            members = members.Add(ParseMemberDeclaration(string.Join("\n", member.Split('\n').Select((l, i) => i == 0 ? l : indent + l)))!
              .WithLeadingTrivia(LineFeed, Whitespace(indent)).WithTrailingTrivia(LineFeed));
        }
        visited = visited.WithMembers(this.StatusBarDefaults(node, members, model));
      }
      _class = outer;
      return visited;
    }

    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node) {
      if (_class?.Replacements.TryGetValue(node.Identifier.ValueText, out var replacement) == true && _class.Method(node.Identifier.ValueText)?.Method == node) {
        this.Record(node, node.Identifier.ValueText, "The handler is split into one Click handler per button.");
        return null;
      }
      if (this.LostOverride(node) is { } lost)
        return lost;
      if (node.Modifiers.Any(SyntaxKind.OverrideKeyword) && node.ParameterList.Parameters is [var parameter]
          && project.BaseKind(_class) is not Kind.None and var kind && Overrides.TryGetValue((kind, node.Identifier.ValueText), out var target))
        return this.Override(node, parameter, target);
      return this.WithStatements((MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!);
    }

    /// <summary>The removed control the class around a member derives from, or <see cref="Kind.None"/>.</summary>
    private Kind BaseKind(SyntaxNode member)
      => member.Parent is ClassDeclarationSyntax { BaseList.Types: [var first, ..] } ? project.TypeKind(first.Type, _usesForms) : Kind.None;

    /// <summary>An override renamed to the toolkit member it becomes, its <c>base</c> calls with it.</summary>
    private SyntaxNode Override(MethodDeclarationSyntax node, ParameterSyntax parameter, (string Name, string? Parameter, string? Guard) target) {
      var original = node.Identifier.ValueText;
      var visited = this.WithStatements((MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!);
      visited = visited.ReplaceNodes(visited.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
          .Where(a => a.Expression is BaseExpressionSyntax && a.Name.Identifier.ValueText == original),
        (_, access) => access.WithName(IdentifierName(target.Name).WithTriviaFrom(access.Name)));
      if ((target.Parameter ?? (original == "OnPanelClick" && project.KeepsPanels ? Forms + "ToolStripItemClickedEventArgs" : null)) is { } type)
        visited = visited.WithParameterList(visited.ParameterList.WithParameters(SingletonSeparatedList(
          visited.ParameterList.Parameters[0].WithType(ParseTypeName(type).WithTriviaFrom(visited.ParameterList.Parameters[0].Type!)))));
      if (target.Guard is { } guard && visited.Body is { } body)
        visited = visited.WithBody(body.WithStatements(body.Statements.Insert(0,
          ParseStatement(guard.Replace("{e}", parameter.Identifier.ValueText, StringComparison.Ordinal)).WithLeadingTrivia(body.Statements.FirstOrDefault()?.GetLeadingTrivia() ?? default).WithTrailingTrivia(LineFeed))));
      this.Record(node, original, $"Overrides {target.Name}, the successor's counterpart of {original}.");
      return visited.WithIdentifier(Identifier(target.Name).WithTriviaFrom(node.Identifier));
    }

    public override SyntaxNode? VisitFieldDeclaration(FieldDeclarationSyntax node) {
      if (_class is { } model && node.Declaration.Variables is [var only]) {
        var name = only.Identifier.ValueText;
        if (model.Removed.Contains(name))
          return null;
        if (model.FieldTypes.TryGetValue(name, out var type))
          return node.WithDeclaration(node.Declaration.WithType(this.Modern(node.Declaration.Type, type)));
      }
      return base.VisitFieldDeclaration(node);
    }

    /// <summary>A modern WinForms type, written as <paramref name="original"/> was (qualified or not).</summary>
    private TypeSyntax Modern(TypeSyntax original, string name)
      => name.Contains('.', StringComparison.Ordinal) ? ParseTypeName("global::" + name).WithTriviaFrom(original) : ParseTypeName(original is IdentifierNameSyntax && _usesForms ? name : (original.ToString().StartsWith("global::", StringComparison.Ordinal) ? "global::" : "") + Forms + name)
        .WithTriviaFrom(original);

    #region Types

    public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node) {
      if (_usesForms && CompatEnums.Contains(node.Identifier.ValueText) && !project.Declared.Contains(node.Identifier.ValueText))
        this.UsesCompat = true;
      if (GridCompatTypes.Contains(node.Identifier.ValueText) && !project.Declared.Contains(node.Identifier.ValueText))
        this.UsesCompat = true;
      if (node.Parent is InvocationExpressionSyntax or AssignmentExpressionSyntax && this.GridCall(node, node) is { } call)
        return IdentifierName(call).WithTriviaFrom(node);
      if (this.FoldedStyle(node) is { } folded)
        return folded;
      if (node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax or NameEqualsSyntax or NameColonSyntax
          || node.Parent is MemberAccessExpressionSyntax access && access.Name == node)
        return node;
      if (project.LegacyName(node, _usesForms) is { } legacy && project.Successor(legacy, out var successor) && (legacy == "Menu" ? IsDeclaredType(node) : IsTypePosition(node)))
        return this.Modern(node, successor);
      return node;
    }

    /// <summary>
    /// Whether a simple name is the type of a declaration, a cast or a type test: <c>Menu</c> is also the form's
    /// property, which a form's code reads without <c>this</c>.
    /// </summary>
    private static bool IsDeclaredType(IdentifierNameSyntax node) => node.Parent switch {
      VariableDeclarationSyntax declaration => declaration.Type == node,
      ParameterSyntax parameter => parameter.Type == node,
      CastExpressionSyntax cast => cast.Type == node,
      BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression or (int)SyntaxKind.AsExpression } test => test.Right == node,
      MethodDeclarationSyntax method => method.ReturnType == node,
      PropertyDeclarationSyntax property => property.Type == node,
      ForEachStatementSyntax loop => loop.Type == node,
      TypeArgumentListSyntax or ArrayTypeSyntax or NullableTypeSyntax or DeclarationPatternSyntax or TypePatternSyntax => true,
      _ => false,
    };

    public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node)
      => project.LegacyName(node, _usesForms) is { } legacy && project.Successor(legacy, out var successor) ? this.Modern(node, successor) : base.VisitQualifiedName(node);

    /// <summary>Whether a simple name stands for a type (and not for a member, a local or a field of that name).</summary>
    private bool IsTypePosition(IdentifierNameSyntax node) => node.Parent switch {
      MemberAccessExpressionSyntax access when access.Expression == node => _class?.Members.Contains(node.Identifier.ValueText) != true
        && !IsLocal(node),
      BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression or (int)SyntaxKind.AsExpression } test => test.Right == node,
      ExpressionStatementSyntax or ArgumentSyntax or AssignmentExpressionSyntax or BinaryExpressionSyntax => false,
      _ => true,
    };

    private static bool IsLocal(IdentifierNameSyntax node) {
      var name = node.Identifier.ValueText;
      var member = node.FirstAncestorOrSelf<BaseMethodDeclarationSyntax>() as SyntaxNode ?? node.FirstAncestorOrSelf<AccessorDeclarationSyntax>();
      return member is not null && (member.DescendantNodes().OfType<VariableDeclaratorSyntax>().Any(v => v.Identifier.ValueText == name)
        || member.DescendantNodes().OfType<ParameterSyntax>().Any(p => p.Identifier.ValueText == name));
    }

    public override SyntaxNode? VisitElementAccessExpression(ElementAccessExpressionSyntax node) {
      if (this.GridElement(node) is { } element)
        return element;
      var visited = base.VisitElementAccessExpression(node)!;
      // menu.MenuItems[i] is a ToolStripItem; where a menu item is wanted it is the ToolStripMenuItem it holds.
      if (node.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: var collection } access && ItemOf(collection, this.KindOf(access.Expression)) is { } item
          && node.Parent switch {
            EqualsValueClauseSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax or ConditionalExpressionSyntax => true,
            AssignmentExpressionSyntax assignment => assignment.Right == node,
            _ => false,
          }) {
        this.Record(node, collection + "[index]", $"The item read from the collection is the {item} it holds.");
        return ParseExpression($"(({Forms}{item}){visited})").WithTriviaFrom(node);
      }
      return visited;
    }

    public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax node) {
      // foreach (MenuItem item in menu.MenuItems): the items of that type, which a menu item's separators are not.
      if (node.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: var collection } access && ItemOf(collection, this.KindOf(access.Expression)) is { } item
          && project.TypeKind(node.Type, _usesForms) is Kind.MenuItem or Kind.StatusBarPanel) {
        var visited = (ForEachStatementSyntax)base.VisitForEachStatement(node)!;
        this.Record(node, collection, $"Loops over the {item}s of the collection; its separators are skipped.");
        return visited.WithExpression(ParseExpression($"global::System.Linq.Enumerable.OfType<{Forms}{item}>({visited.Expression})").WithTriviaFrom(node.Expression));
      }
      return base.VisitForEachStatement(node);
    }

    /// <summary>The item type a removed control's collection holds (<c>MenuItems</c> of a menu, <c>Buttons</c>, <c>Panels</c>), or <see langword="null"/>.</summary>
    private static string? ItemOf(string collection, Kind owner) => (collection, owner) switch {
      ("MenuItems", Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem) => "ToolStripMenuItem",
      ("Panels", Kind.StatusBar) => "ToolStripStatusLabel",
      _ => null,
    };

    public override SyntaxNode? VisitArrayCreationExpression(ArrayCreationExpressionSyntax node) {
      var element = node.Type.ElementType;
      if (project.TypeKind(element, _usesForms) is Kind.MenuItem or Kind.ToolBarButton or Kind.StatusBarPanel && node.Parent is ArgumentSyntax or EqualsValueClauseSyntax && !this.IsOwnArgument(node.Parent)) {
        var visited = (ArrayCreationExpressionSyntax)base.VisitArrayCreationExpression(node)!;
        return visited.WithType(visited.Type.WithElementType(this.Modern(element, "ToolStripItem")));
      }
      return base.VisitArrayCreationExpression(node);
    }

    #endregion

    #region Statements

    public override SyntaxNode? VisitBlock(BlockSyntax node) {
      var designer = _class?.Initialize is { } initialize && initialize.Body == node;
      var outerDesigner = _designer;
      _designer = designer;
      var outerStyles = _styles;
      if (!designer)
        _styles = this.StylesOf(node);
      List<StatementSyntax> statements = [];
      foreach (var statement in node.Statements.SelectMany(s => this.StyleDeclaration(s) ?? [s])) {
        if (statement.SyntaxTree == tree)
          _line = statement.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        IEnumerable<StatementSyntax> expanded = [statement];
        var designed = designer ? this.Designer(statement) : null;
        if (designed is null && this.Lose(statement) is { } lost) {
          statements.AddRange(lost);
          continue;
        }
        if ((designed ?? this.Code(Expression(statement), statement)) is { } structural)
          expanded = structural.Select(s => ParseStatement(s)).ToList();
        foreach (var part in expanded) {
          // What the status bar's InitializeComponent rules wrote sets the label's own members.
          var parts = (designer && _successorStatements.Contains(part.ToString()) ? null : this.Translate(Expression(part), part)) ?? [part];
          foreach (var piece in parts) {
            var visited = (StatementSyntax?)this.Visit(piece);
            if (visited is null)
              continue;
            statements.Add(piece == statement ? visited
              : visited.WithLeadingTrivia(statements.Count == 0 || piece != parts[0] || part != expanded.First() ? Indent(statement) : statement.GetLeadingTrivia())
                .WithTrailingTrivia(LineFeed));
          }
        }
      }
      _designer = outerDesigner;
      _styles = outerStyles;
      return node.WithStatements(List(statements)).WithOpenBraceToken(this.VisitToken(node.OpenBraceToken)).WithCloseBraceToken(this.VisitToken(node.CloseBraceToken));
    }

    private static ExpressionSyntax? Expression(StatementSyntax statement) => (statement as ExpressionStatementSyntax)?.Expression;

    /// <summary>
    /// What an expression in place of a statement becomes: an expression body, or a statement that stands alone under
    /// an <c>if</c> or a <c>case</c>. <see langword="null"/> when no rule applies, and it is rewritten member by member.
    /// </summary>
    private List<StatementSyntax>? Expand(ExpressionSyntax expression, SyntaxNode origin) {
      if (origin.SyntaxTree == tree)
        _line = origin.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
      var structural = this.Code(expression, origin)?.Select(s => ParseStatement(s)).ToList();
      if (structural is null && this.Translate(expression, origin) is { } translated)
        return Visited(translated);
      return structural is null ? null : Visited(structural.SelectMany(s => this.Translate(Expression(s), s) ?? [s]));

      List<StatementSyntax> Visited(IEnumerable<StatementSyntax> statements)
        => statements.Select(s => (StatementSyntax?)this.Visit(s)).OfType<StatementSyntax>().Select(s => s.WithoutTrivia()).ToList();
    }

    /// <summary>Statements as a block on one line, <c>{ a; b; }</c>.</summary>
    private static BlockSyntax Block(List<StatementSyntax> statements)
      => (BlockSyntax)ParseStatement(statements.Count == 0 ? "{ }" : $"{{ {string.Join(" ", statements)} }}");

    /// <summary>A statement outside a block: <c>if (x) panel.Style = …;</c>, or one of a <c>case</c>.</summary>
    public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node) {
      if (node.Parent is null or BlockSyntax || this.Expand(node.Expression, node) is not { } statements)
        return base.VisitExpressionStatement(node);
      // An if statement a rule wrote stays in a block, so that no else of the original binds to it.
      return (statements is [ExpressionStatementSyntax only] ? (StatementSyntax)only : Block(statements)).WithTriviaFrom(node);
    }

    /// <summary>The statements the expression body just visited became, which its member takes as its block.</summary>
    private List<StatementSyntax>? _body;

    public override SyntaxNode? VisitArrowExpressionClause(ArrowExpressionClauseSyntax node) {
      if (!IsStatement(node) || this.Expand(node.Expression, node.Expression) is not { } statements)
        return base.VisitArrowExpressionClause(node);
      if (statements is [ExpressionStatementSyntax only])
        return node.WithExpression(only.Expression.WithTriviaFrom(node.Expression));
      _body = statements;
      return node;
    }

    /// <summary>Whether an expression body runs as a statement: its member returns nothing.</summary>
    private static bool IsStatement(ArrowExpressionClauseSyntax node) => node.Parent switch {
      MethodDeclarationSyntax method => IsVoid(method.ReturnType),
      LocalFunctionStatementSyntax function => IsVoid(function.ReturnType),
      ConstructorDeclarationSyntax or DestructorDeclarationSyntax => true,
      AccessorDeclarationSyntax accessor => !accessor.IsKind(SyntaxKind.GetAccessorDeclaration),
      _ => false,
    };

    private static bool IsVoid(TypeSyntax type) => type is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword };

    /// <summary>The block that takes an expression body's place, when it became several statements or none.</summary>
    private BlockSyntax? TakeBody(SyntaxToken end) {
      if (_body is not { } statements)
        return null;
      _body = null;
      return Block(statements).WithTrailingTrivia(end.TrailingTrivia);
    }

    private MethodDeclarationSyntax WithStatements(MethodDeclarationSyntax node)
      => this.TakeBody(node.SemicolonToken) is { } body ? node.WithExpressionBody(null).WithSemicolonToken(default).WithBody(body) : node;

    public override SyntaxNode? VisitConstructorDeclaration(ConstructorDeclarationSyntax node) {
      var visited = (ConstructorDeclarationSyntax)base.VisitConstructorDeclaration(node)!;
      if (this.TakeBody(node.SemicolonToken) is { } body)
        visited = visited.WithExpressionBody(null).WithSemicolonToken(default).WithBody(body);
      return this.ItemBase(node, this.MergeItemBase(node, visited));
    }

    public override SyntaxNode? VisitDestructorDeclaration(DestructorDeclarationSyntax node) {
      var visited = (DestructorDeclarationSyntax)base.VisitDestructorDeclaration(node)!;
      return this.TakeBody(node.SemicolonToken) is { } body ? visited.WithExpressionBody(null).WithSemicolonToken(default).WithBody(body) : visited;
    }

    public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node) {
      var visited = (AccessorDeclarationSyntax)base.VisitAccessorDeclaration(node)!;
      return this.TakeBody(node.SemicolonToken) is { } body ? visited.WithExpressionBody(null).WithSemicolonToken(default).WithBody(body) : visited;
    }

    public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node) {
      var visited = (LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!;
      return this.TakeBody(node.SemicolonToken) is { } body ? visited.WithExpressionBody(null).WithSemicolonToken(default).WithBody(body) : visited;
    }

    // A lambda whose expression is an assignment or a call of a removed control's member: () => panel.Style = ….
    public override SyntaxNode? VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
      => this.LambdaBody(node) is { } body
        ? node.WithParameterList((ParameterListSyntax)this.Visit(node.ParameterList)!).WithBody(body)
        : base.VisitParenthesizedLambdaExpression(node);

    public override SyntaxNode? VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
      => this.LambdaBody(node) is { } body ? node.WithBody(body) : base.VisitSimpleLambdaExpression(node);

    private CSharpSyntaxNode? LambdaBody(LambdaExpressionSyntax node) {
      if (node.ExpressionBody is not (AssignmentExpressionSyntax or InvocationExpressionSyntax) || this.Expand(node.ExpressionBody, node.ExpressionBody) is not { } statements)
        return null;
      return (statements is [ExpressionStatementSyntax only] ? (CSharpSyntaxNode)only.Expression : Block(statements)).WithTriviaFrom(node.ExpressionBody);
    }

    private static SyntaxTriviaList Indent(StatementSyntax statement)
      => TriviaList(statement.GetLeadingTrivia().Reverse().TakeWhile(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse());

    /// <summary>
    /// A Translate rule for a statement's expression on a removed control, as statements: the Set template for <c>r.P = v;</c>,
    /// the Call template for <c>r.M(a, b);</c>, and the Event the handler of <c>r.E += h;</c> goes to, through an
    /// adapter when the rule builds other arguments.
    /// </summary>
    private List<StatementSyntax>? Translate(ExpressionSyntax? expression, SyntaxNode statement) {
      switch (expression) {
        // A bar of InitializeComponent has the label its Text went to, which takes turns with the panels.
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ShowPanels" } shown, Right: var show }
            when this.TextLabelOf(shown) is { } label:
          this.UsesCompat = true;
          this.Record(statement, "StatusBar.ShowPanels", $"The bar shows its panels, or its Text through {label}.");
          return [ParseStatement($"{StatusBarCompat}.SetShowPanels({this.Visit(shown.Expression)}, this.{label}, {this.Visit(show)});").WithLeadingTrivia(statement.GetLeadingTrivia())];
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax left, Right: var right }
            when this.OwnerKind(left) is not (Kind.None or Kind.Form) and var kind
              && Mapping.FindProperty(Source(kind), left.Name.Identifier.ValueText) is { Translation.Set: { } set } map: {
          var target = left.Expression is BaseExpressionSyntax ? "this" : this.Visit(left.Expression)!.ToString();
          var value = this.Visit(right)!.ToString();
          if (right is ConditionalExpressionSyntax or BinaryExpressionSyntax && set.Contains("{value} ==", StringComparison.Ordinal))
            value = $"({value})"; // compared as a whole
          this.UsesCompat |= set.Contains(WinFormsMapping.CompatPackage + ".", StringComparison.Ordinal);
          this.Record(statement, $"{Source(kind)}.{map.Source}", "Translated to " + set.Split(';')[0].Replace("{target}", "", StringComparison.Ordinal).Trim(' ', '.') + ".");
          return Statements(set.Replace("{target}", target, StringComparison.Ordinal).Replace("{value}", value, StringComparison.Ordinal));
        }
        // bar.Panels[i] = panel: the collection it becomes has no setter, so the item at the index is replaced.
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: ElementAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax collection, ArgumentList.Arguments: [var index] }, Right: var item }
            when collection.Name.Identifier.ValueText is "MenuItems" or "Buttons" or "Panels" && this.KindOf(collection.Expression) is Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem or Kind.ToolBar or Kind.StatusBar: {
          var items = this.Visit(collection)!.ToString();
          var at = this.Visit(index.Expression)!.ToString();
          this.Record(statement, collection.Name.Identifier.ValueText + "[index]", "The item at the index is replaced: removed, and the new one inserted there.");
          return [ParseStatement($"{{ var __index = {at}; {items}.RemoveAt(__index); {items}.Insert(__index, {this.Visit(item)}); }}").WithLeadingTrivia(statement.GetLeadingTrivia())];
        }
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax callee, ArgumentList.Arguments: var arguments }
            when this.OwnerKind(callee) is not (Kind.None or Kind.Form) and var kind
              && Mapping.FindMethod(Source(kind), callee.Name.Identifier.ValueText) is { Translation.Call: { } call } map
              // Select() of the control takes no row.
              && !call.Contains("{" + arguments.Count.ToString(CultureInfo.InvariantCulture) + "}", StringComparison.Ordinal): {
          var filled = call.Replace("{target}", this.Visit(callee.Expression)!.ToString(), StringComparison.Ordinal);
          for (var i = 0; i < arguments.Count; ++i)
            filled = filled.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", this.Visit(arguments[i].Expression)!.ToString(), StringComparison.Ordinal);
          this.Record(statement, $"{Source(kind)}.{map.Source}", "Translated the call: " + map.Note);
          return Statements(filled);
        }
        // panel.BeginInit(): a call with nothing to do on the successor goes. A dropped call whose behaviour is lost
        // (DataGrid.Expand, NavigateTo, …) stays under #if WINFORMS_ORIGINAL instead.
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax callee }
            when callee.Name.Identifier.ValueText is "BeginInit" or "EndInit"
              && this.InitializedKind(callee) is not (Kind.None or Kind.Form) and var kind
              && Mapping.FindMethod(Source(kind), callee.Name.Identifier.ValueText) is { Kind: WinFormsMemberKind.Drop } map:
          this.Record(statement, $"{Source(kind)}.{map.Source}", "Left out: " + map.Note);
          return [];
        // Code that asks for the button or the place gets them for a click of every button (#1135).
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression or (int)SyntaxKind.SubtractAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "PanelClick" } clicked, Right: var called } panelClick
            when project.KeepsPanels && this.OwnerKind(clicked) == Kind.StatusBar: {
          this.UsesCompat = true;
          this.Record(statement, "StatusBar.PanelClick", $"The handler runs for a click of any button on a panel, through {WinFormsMapping.CompatPackage}.");
          var bar = clicked.Expression is BaseExpressionSyntax ? "this" : this.Visit(clicked.Expression)!.ToString();
          var method = this.Visit(called is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var named] } ? named.Expression : called)!;
          var adds = panelClick.IsKind(SyntaxKind.AddAssignmentExpression);
          return [ParseStatement($"{StatusBarCompat}.{(adds ? "Add" : "Remove")}PanelClick({bar}, {method}{(adds && this.TextLabelOf(clicked) is { } shownText ? $", this.{shownText}" : "")});").WithLeadingTrivia(statement.GetLeadingTrivia())];
        }
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression or (int)SyntaxKind.SubtractAssignmentExpression, Left: MemberAccessExpressionSyntax left, Right: var right } subscription
            when this.OwnerKind(left) is not (Kind.None or Kind.Form) and var kind
              && Mapping.FindEvent(Source(kind), left.Name.Identifier.ValueText) is { Translation.Event: { } target } map: {
          var receiver = this.Visit(left.Expression)!.ToString();
          var handler = (ExpressionSyntax)this.Visit(right is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var method] } ? method.Expression : right)!;
          var adding = subscription.IsKind(SyntaxKind.AddAssignmentExpression);
          // The label that shows the Text of a bar without panels is no panel.
          var condition = map.Source == "PanelClick" && this.TextLabelOf(left) is { } text ? $"__e.ClickedItem != this.{text}" : EventConditions.GetValueOrDefault((kind, map.Source));
          if (map.Translation.Args is null && condition is null) {
            this.Record(statement, $"{Source(kind)}.{map.Source}", $"The handler is subscribed to {target}. {map.Note}".TrimEnd());
            return [ParseStatement($"{receiver}.{target} {(adding ? "+=" : "-=")} {handler};").WithLeadingTrivia(statement.GetLeadingTrivia())];
          }
          if (!adding || handler is AnonymousFunctionExpressionSyntax) {
            this.Record(statement, $"{Source(kind)}.{map.Source}", $"Not translated: the handler goes to {target} through an adapter, which {(adding ? "needs a named method" : "cannot be unsubscribed")}. {map.Note}".TrimEnd(), MigrationOutcome.NeedsAttention);
            return null;
          }
          var args = (map.Translation.Args ?? "{e}").Replace("{target}", receiver, StringComparison.Ordinal).Replace("{sender}", "__sender", StringComparison.Ordinal).Replace("{e}", "__e", StringComparison.Ordinal);
          var call = $"{handler}(__sender, {args});";
          this.Record(statement, $"{Source(kind)}.{map.Source}", $"The handler runs from {target}. {map.Note}".TrimEnd());
          return [ParseStatement($"{receiver}.{target} += (__sender, __e) => {{ {(condition is null ? call : $"if ({condition.Replace("{sender}", "__sender", StringComparison.Ordinal)}) {call}")} }};")
            .WithLeadingTrivia(statement.GetLeadingTrivia())];
        }
        default:
          return null;
      }

      List<StatementSyntax> Statements(string code) => code.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(s => (StatementSyntax)new Folder().Visit(ParseStatement(s + ";"))).Select(s => s.WithLeadingTrivia(statement.GetLeadingTrivia())).ToList();
    }

    /// <summary>
    /// Folds what a template compares of two values of the compatibility package's enums (<c>StatusBarPanelAutoSize.Contents
    /// == StatusBarPanelAutoSize.Spring</c>) and the conditional it decides, so a constant assigned translates to constants.
    /// </summary>
    private sealed class Folder : CSharpSyntaxRewriter {
      public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node) {
        var visited = (BinaryExpressionSyntax)base.VisitBinaryExpression(node)!;
        if (visited.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression && EnumValue(visited.Left) is { } left && EnumValue(visited.Right) is { } right && left.Type == right.Type)
          return LiteralExpression(left.Member == right.Member == visited.IsKind(SyntaxKind.EqualsExpression) ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression).WithTriviaFrom(node);
        return visited;
      }

      public override SyntaxNode? VisitConditionalExpression(ConditionalExpressionSyntax node) {
        var visited = (ConditionalExpressionSyntax)base.VisitConditionalExpression(node)!;
        return visited.Condition.Kind() switch {
          SyntaxKind.TrueLiteralExpression => visited.WhenTrue.WithTriviaFrom(node),
          SyntaxKind.FalseLiteralExpression => visited.WhenFalse.WithTriviaFrom(node),
          _ => visited,
        };
      }

      private static (string Type, string Member)? EnumValue(ExpressionSyntax expression)
        => expression is MemberAccessExpressionSyntax { Expression: var type, Name: IdentifierNameSyntax member }
          && (type is MemberAccessExpressionSyntax qualified ? qualified.Name.Identifier.ValueText : type is IdentifierNameSyntax simple ? simple.Identifier.ValueText : (type as QualifiedNameSyntax)?.Right.Identifier.ValueText) is { } name
          && CompatEnums.Contains(name) ? (name, member.Identifier.ValueText) : null;
    }

    #endregion

    #region Members

    public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
      var name = node.Name.Identifier.ValueText;
      if (this.FoldedStyle(node) is { } folded)
        return folded;
      if (this.HitTestNested(node) is { } nested)
        return nested;
      if (node.Expression is ThisExpressionSyntax or BaseExpressionSyntax && this.GridCall(node.Name, node) is { } call)
        return node.WithName(IdentifierName(call).WithTriviaFrom(node.Name));

      // Shortcut.CtrlO is Keys.Control | Keys.O.
      if (project.LegacyName(node.Expression, _usesForms) == "Shortcut" && ShortcutKeys(name) is { } keys) {
        var prefix = node.Expression is IdentifierNameSyntax ? "" : (node.Expression.ToString().StartsWith("global::", StringComparison.Ordinal) ? "global::" : "") + Forms;
        var chord = string.Join(" | ", keys.Select(k => $"{prefix}Keys.{k}"));
        return ParseExpression(keys.Count > 1 && node.Parent is not ParenthesizedExpressionSyntax and not ArgumentSyntax and not EqualsValueClauseSyntax ? $"({chord})" : chord)
          .WithTriviaFrom(node);
      }

      // dataGrid1.CurrentCell.RowNumber is the selected row, ColumnNumber the current column.
      if (name is "RowNumber" or "ColumnNumber" && node.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CurrentCell" } cell
          && this.KindOf(cell.Expression) == Kind.DataGrid) {
        this.Record(node, "DataGrid.CurrentCell." + name, name == "RowNumber" ? "Reads SelectedRowIndex." : "Reads CurrentColumnIndex.");
        return ParseExpression($"{this.Visit(cell.Expression)}.{(name == "RowNumber" ? "SelectedRowIndex" : "CurrentColumnIndex")}").WithTriviaFrom(node);
      }

      // The form's own members (Form.Menu among them) are the WinForms mapping's.
      var kind = this.OwnerKind(node);
      if (kind is Kind.None or Kind.Form)
        return base.VisitMemberAccessExpression(node);

      if (_class is { } model && model.FieldOf(node.Expression) is { } field && model.Redirects.TryGetValue((field, name), out var redirect)) {
        this.Record(node, $"{field}.{name}", $"Goes to {redirect.Field}.{redirect.Member}.");
        return ParseExpression($"this.{redirect.Field}.{redirect.Member}").WithTriviaFrom(node);
      }

      if (!_designer && kind is Kind.DataGrid or Kind.TableStyle && GridLosses.ContainsKey(name))
        project.KeepGrids(name);
      if (kind == Kind.DataGrid && GridLosses.TryGetValue(name, out var lost))
        this.Record(node, "DataGrid." + name, lost, MigrationOutcome.NeedsAttention);

      var receiver = (ExpressionSyntax)this.Visit(node.Expression)!;
      // What the rules and the compatibility package write takes the object as an argument, which base cannot be.
      if (receiver is BaseExpressionSyntax && (Mapping.FindProperty(Source(kind), name) ?? Mapping.FindMethod(Source(kind), name)) is { Kind: WinFormsMemberKind.Translate or WinFormsMemberKind.Compat })
        receiver = ThisExpression().WithTriviaFrom(receiver);
      if (this.Special(node, kind, receiver) is { } special)
        return special.WithTriviaFrom(node);

      if (Mapping.FindProperty(Source(kind), name) is { Translation.Get: { } get } && !(node.Parent is AssignmentExpressionSyntax assignment && assignment.Left == node)) {
        this.Record(node, $"{Source(kind)}.{name}", "Translated to " + get.Replace("{target}", "", StringComparison.Ordinal).Trim('(', ')', '.') + ".");
        this.UsesCompat |= get.Contains(WinFormsMapping.CompatPackage + ".", StringComparison.Ordinal);
        return ParseExpression(get.Replace("{target}", receiver.ToString(), StringComparison.Ordinal)).WithTriviaFrom(node);
      }

      var target = this.Rename(kind, name, node);

      var renamed = node.WithExpression(receiver).WithName(IdentifierName(target ?? name).WithTriviaFrom(node.Name));
      // An item read from Items is a ToolStripItem; members of the button or label it is need a cast.
      if (this.IsLooseItem(node.Expression) && !ItemMembers.Contains(target ?? name) && ItemType(kind) is { } itemType)
        renamed = renamed.WithExpression(ParseExpression($"(({Forms}{itemType}){receiver})"));
      return renamed;
    }

    /// <summary>The member a removed control's member becomes, from the table; <see langword="null"/> when it keeps its name.</summary>
    private string? Rename(Kind kind, string name, SyntaxNode node) {
      var source = Source(kind);
      var map = node.Parent is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression or (int)SyntaxKind.SubtractAssignmentExpression } assignment && assignment.Left == node
        ? Mapping.FindEvent(source, name)
        : node.Parent is InvocationExpressionSyntax invocation && invocation.Expression == node
          ? Mapping.FindMethod(source, name)
          : Mapping.FindProperty(source, name) ?? Mapping.FindEvent(source, name);
      if (map is null && node.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax } call && call.Expression == node)
        map = Mapping.FindMethod(source, name + "." + call.Name.Identifier.ValueText);
      if (map is { Kind: WinFormsMemberKind.Compat }) {
        this.UsesCompat = true;
        this.Record(node, $"{source}.{name}", $"Served by {WinFormsMapping.CompatPackage}. {map.Note}".TrimEnd(), Navigation.Contains(name) ? MigrationOutcome.NeedsAttention : MigrationOutcome.Adjusted);
      }
      if (map?.Target is not { } target)
        return name switch {
          "MenuItems" => kind == Kind.MenuItem ? "DropDownItems" : "Items",
          "Buttons" or "Panels" => "Items",
          _ => null,
        };

      var member = target.Split('.')[0];
      if (map.Source.Split('.')[0] == member)
        return null;
      this.Record(node, $"{source}.{name}", $"Renamed to {member}.");
      return member;
    }

    private static string? ItemType(Kind kind) => kind switch {
      Kind.MenuItem => "ToolStripMenuItem",
      Kind.ToolBarButton => "ToolStripButton",
      Kind.StatusBarPanel => "ToolStripStatusLabel",
      _ => null,
    };

    /// <summary>Whether an expression is an item as a collection or event arguments hand it out, typed <c>ToolStripItem</c>.</summary>
    private bool IsLooseItem(ExpressionSyntax expression) => expression switch {
      ParenthesizedExpressionSyntax p => this.IsLooseItem(p.Expression),
      ElementAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "MenuItems" or "Buttons" or "Panels" } } => true,
      MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Button" or "StatusBarPanel" } args => this.KindOf(args.Expression) is Kind.ToolBarArgs or Kind.PanelArgs,
      _ => false,
    };

    /// <summary>The members that change shape rather than name.</summary>
    private ExpressionSyntax? Special(MemberAccessExpressionSyntax node, Kind kind, ExpressionSyntax receiver) {
      var name = node.Name.Identifier.ValueText;
      if (kind == Kind.PanelArgs && !node.Ancestors().OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.ValueText == "OnPanelClick" && m.Modifiers.Any(SyntaxKind.OverrideKeyword))) {
        if (project.KeepsPanels)
          return null;
        if (name is "Button" or "Clicks" or "X" or "Y" or "Location" or "Delta")
          project.KeepsPanels = true;
      }
      switch (kind, name) {
        case (Kind.StatusBar, "ShowPanels") when this.TextLabelOf(node) is { } label:
          this.Record(node, "StatusBar.ShowPanels", $"Reads whether {label}, which shows the bar's Text, is hidden.");
          return ParseExpression($"(!this.{label}.Available)");
        case (Kind.HitTestInfo, "Row" or "Column"):
          this.Record(node, "DataGrid.HitTestInfo." + name, $"Reads {name}Index.");
          return ParseExpression($"{receiver}.{name}Index");
        case (Kind.ToolBarArgs, "Button"):
        case (Kind.PanelArgs, "StatusBarPanel"):
          this.Record(node, name, "The clicked item is e.ClickedItem.");
          return ParseExpression($"{receiver}.ClickedItem");
        case (Kind.PanelArgs, "Button"):
          this.Record(node, "StatusBarPanelClickEventArgs.Button", "The strip raises ItemClicked for the left button.");
          return ParseExpression("global::Hawkynt.NativeForms.MouseButtons.Left");
        case (Kind.PanelArgs, "Clicks"):
          this.Record(node, "StatusBarPanelClickEventArgs.Clicks", "The strip raises ItemClicked for one click.");
          return LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(1));
        case (Kind.PanelArgs, "X" or "Y" or "Location" or "Delta"):
          this.Record(node, "StatusBarPanelClickEventArgs." + name, "ItemClicked passes no position; use the bar's MouseUp, or e.ClickedItem.Bounds.", MigrationOutcome.NeedsAttention);
          return null;
        default:
          return null;
      }
    }

    #endregion

    #region Kinds

    /// <summary>Which removed control (or its event arguments) an expression is.</summary>
    private Kind KindOf(ExpressionSyntax expression) {
      switch (expression) {
        case ParenthesizedExpressionSyntax p:
          return this.KindOf(p.Expression);
        case CastExpressionSyntax c:
          return project.KindOrStrip(c.Type, _usesForms);
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression, Right: TypeSyntax type }:
          return project.KindOrStrip(type, _usesForms);
        case ObjectCreationExpressionSyntax creation:
          return project.KindOrStrip(creation.Type, _usesForms);
        case ThisExpressionSyntax or BaseExpressionSyntax when project.BaseKind(_class) is var own && IsInheritable(own):
          return own;
        case ThisExpressionSyntax when _class?.IsForm == true:
          return Kind.Form;
        case ElementAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax collection }:
          return (collection.Name.Identifier.ValueText, this.KindOf(collection.Expression)) switch {
            ("MenuItems", Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem) => Kind.MenuItem,
            ("Buttons", Kind.ToolBar) => Kind.ToolBarButton,
            ("Panels", Kind.StatusBar) => Kind.StatusBarPanel,
            ("TableStyles", Kind.DataGrid) => Kind.TableStyle,
            ("GridColumnStyles", Kind.TableStyle) => Kind.ColumnStyle,
            _ => Kind.None,
          };
        case MemberAccessExpressionSyntax { Name.Identifier.ValueText: var member } access when access.Expression is not ThisExpressionSyntax:
          return (member, this.KindOf(access.Expression)) switch {
            ("Button", Kind.ToolBarArgs) => Kind.ToolBarButton,
            ("StatusBarPanel", Kind.PanelArgs) => Kind.StatusBarPanel,
            ("Panel", Kind.PanelDrawArgs) => Kind.StatusBarPanel,
            ("Menu", Kind.Form) => Kind.MainMenu,
            ("ContextMenu", _) => Kind.ContextMenu,
            ("DropDownMenu", Kind.ToolBarButton) => Kind.ContextMenu,
            _ => _class?.FieldOf(expression) is { } f ? this.HeldKind(_class, f) : Kind.None,
          };
        case MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Menu" } when _class?.IsForm == true && !_class.AllFields.Contains("Menu"):
          return Kind.MainMenu;
        case MemberAccessExpressionSyntax or IdentifierNameSyntax when _class?.FieldOf(expression) is { } field && !this.Shadowed(expression):
          return this.HeldKind(_class, field);
        case IdentifierNameSyntax identifier when _styles.ContainsKey(identifier.Identifier.ValueText):
          return Kind.TableStyle;
        case IdentifierNameSyntax identifier:
          return this.LocalType(identifier) switch {
            ({ } type, _) => project.KindOrStrip(type, _usesForms),
            (_, { } value) => this.KindOf(value),
            _ => this.HandlerArgument(identifier) is not Kind.None and var args ? args
              : new Speller(project, tree, project.Report).LambdaParameter(identifier, _class) is { } given ? project.KindOrStrip(given.Type, given.UsesForms) : Kind.None,
          };
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "HitTest" } hit } when this.KindOf(hit.Expression) == Kind.DataGrid:
          return Kind.HitTestInfo;
        default:
          return Kind.None;
      }
    }

    /// <summary>The arguments the second parameter of a lambda without types stands for, from the event it handles: <c>bar.PanelClick += (s, e) => …</c>.</summary>
    private Kind HandlerArgument(IdentifierNameSyntax identifier) {
      if (identifier.Ancestors().OfType<ParenthesizedLambdaExpressionSyntax>().FirstOrDefault(l => l.ParameterList.Parameters.Any(p => p.Identifier.ValueText == identifier.Identifier.ValueText)) is not { ParameterList.Parameters: [_, { Type: null } args] } lambda
          || args.Identifier.ValueText != identifier.Identifier.ValueText)
        return Kind.None;
      SyntaxNode handler = lambda;
      if (lambda.Parent is ArgumentSyntax { Parent.Parent: BaseObjectCreationExpressionSyntax created })
        handler = created;
      return handler.Parent is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression, Left: MemberAccessExpressionSyntax raised } ? (this.OwnerKind(raised), raised.Name.Identifier.ValueText) switch {
        (Kind.StatusBar, "PanelClick") => Kind.PanelArgs,
        (Kind.StatusBar, "DrawItem") => Kind.PanelDrawArgs,
        _ => Kind.None,
      } : Kind.None;
    }

    private bool Shadowed(ExpressionSyntax expression) => expression is IdentifierNameSyntax identifier && IsLocal(identifier);

    /// <summary>The removed control a <c>BeginInit</c> or <c>EndInit</c> is for, also through the interface: <c>((ISupportInitialize)(this.grid)).BeginInit()</c>.</summary>
    private Kind InitializedKind(MemberAccessExpressionSyntax call)
      => call.Expression is ParenthesizedExpressionSyntax { Expression: CastExpressionSyntax cast } && Simple(cast.Type.ToString()) == "ISupportInitialize" ? this.KindOf(cast.Expression) : this.OwnerKind(call);

    /// <summary>The declared type of a local or parameter, or the value a <c>var</c> starts with.</summary>
    private (TypeSyntax? Type, ExpressionSyntax? Value) LocalType(IdentifierNameSyntax identifier) {
      var name = identifier.Identifier.ValueText;
      for (SyntaxNode? scope = identifier.Parent; scope is not null and not TypeDeclarationSyntax; scope = scope.Parent) {
        switch (scope) {
          case BaseMethodDeclarationSyntax method when method.ParameterList.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter:
            return (parameter.Type, null);
          case LocalFunctionStatementSyntax function when function.ParameterList.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter:
            return (parameter.Type, null);
          case ParenthesizedLambdaExpressionSyntax lambda when lambda.ParameterList.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter:
            return (parameter.Type, null);
          case AnonymousMethodExpressionSyntax { ParameterList: { } list } when list.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter:
            return (parameter.Type, null);
          case ForEachStatementSyntax loop when loop.Identifier.ValueText == name:
            return (loop.Type, null);
          case BlockSyntax block:
            foreach (var local in block.Statements.OfType<LocalDeclarationStatementSyntax>().TakeWhile(s => s.SpanStart < identifier.SpanStart))
              if (local.Declaration.Variables.FirstOrDefault(v => v.Identifier.ValueText == name) is { } variable)
                return local.Declaration.Type.IsVar ? (null, variable.Initializer?.Value) : (local.Declaration.Type, null);
            break;
        }
      }
      return default;
    }

    #endregion
  }
}
