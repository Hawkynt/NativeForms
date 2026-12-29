using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Removed controls in object initializers, and the classes that derive from them (#1054).
internal static partial class WinFormsLegacy {
  /// <summary>Whether members of a kind are translated on an object of a deriving class and in an initializer; the grids have rules of their own.</summary>
  private static bool IsStrip(Kind kind) => kind is Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem or Kind.ToolBar or Kind.ToolBarButton or Kind.StatusBar or Kind.StatusBarPanel;

  private sealed partial class Project {
    /// <summary>The removed control a class derives from, itself or through classes of the project, or <see cref="Kind.None"/>.</summary>
    public Kind BaseKind(ClassModel? model) {
      HashSet<ClassModel> seen = [];
      while (model is not null && seen.Add(model)) {
        if (model.BaseType is not { } type)
          return Kind.None;
        if (this.TypeKind(type, model.BaseUsesForms) is not Kind.None and var kind)
          return kind;
        model = this.ClassNamed(type);
      }
      return Kind.None;
    }

    /// <summary>Whether a file uses a class that derives from a removed control, or is part of one or of a class that holds one, though it may not name the control.</summary>
    public bool Derives(SyntaxTree tree) {
      _derived ??= this.Classes.Values.Where(c => IsInheritable(this.BaseKind(c))).Select(c => Simple(c.Name)).ToHashSet(StringComparer.Ordinal);
      return _derived.Count > 0 && (tree.GetRoot().DescendantTokens().Any(t => t.IsKind(SyntaxKind.IdentifierToken) && _derived.Contains(t.ValueText))
        || this.Classes.Values.Any(c => c.Parts.Any(p => p.Tree == tree) && c.DeclaredTypes.Values.Any(d => _derived.Contains(Simple(d.Type.ToString())))));
    }

    private HashSet<string>? _derived;

    /// <summary>The removed control a type is, or the removed menu, tool bar or status bar it derives from.</summary>
    public Kind KindOrStrip(TypeSyntax? type, bool usesForms)
      => type is null ? Kind.None : this.TypeKind(type, usesForms) is not Kind.None and var kind ? kind : this.BaseKind(this.ClassNamed(type)) is var held && IsInheritable(held) ? held : Kind.None;

    /// <summary>The project's only class of a type's simple name, or <see langword="null"/>.</summary>
    public ClassModel? ClassNamed(TypeSyntax type) {
      _named ??= this.Classes.Values.GroupBy(c => Simple(c.Name), StringComparer.Ordinal).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
      return _named.GetValueOrDefault(Simple(type.ToString()));
    }

    private Dictionary<string, ClassModel>? _named;

    /// <summary>Whether a class or a base of it in the project declares a member, which hides the removed control's of that name.</summary>
    public bool Declares(ClassModel? model, string member) {
      HashSet<ClassModel> seen = [];
      for (; model is not null && seen.Add(model); model = model.BaseType is { } type ? this.ClassNamed(type) : null)
        if (model.Members.Contains(member))
          return true;
      return false;
    }
  }

  /// <summary>
  /// Writes out what the conversion of a file needs spelled: <c>this.</c> before the members a class inherits from a
  /// removed control (<c>ShowPanels = true;</c>), and the type where a <c>new()</c> creates one. Lines stay where they are.
  /// </summary>
  private sealed partial class Speller(Project project, SyntaxTree tree, MigrationReport report) : CSharpSyntaxRewriter {
    private readonly bool _usesForms = UsesForms(tree.GetCompilationUnitRoot());

    private ClassModel? _class;
    private Kind _kind;

    public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node) {
      var (outer, kind) = (_class, _kind);
      _class = project.Classes.GetValueOrDefault(Key(node));
      _kind = project.BaseKind(_class);
      var visited = base.VisitClassDeclaration(node);
      (_class, _kind) = (outer, kind);
      return visited;
    }

    public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node) {
      var name = node.Identifier.ValueText;
      if (!IsInheritable(_kind) || !IsInherited(_kind, name) || project.Declares(_class, name) || !IsMemberUse(node, name) || Hides(node, name))
        return node;
      return MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, ThisExpression(), node.WithoutTrivia()).WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitImplicitObjectCreationExpression(ImplicitObjectCreationExpressionSyntax node) {
      var visited = (ImplicitObjectCreationExpressionSyntax)base.VisitImplicitObjectCreationExpression(node)!;
      if (this.Target(node) is not { } target) {
        if (LooksRemoved(node.Initializer))
          report.Add(new(tree.FilePath, node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, "new()", MigrationOutcome.NeedsAttention,
            "The members set here are a removed control's, but no declaration in the project tells the type new() creates. Write the type out and import again.") { Original = node.ToString() });
        return visited;
      }
      if (this.Spelled(target) is not { } type)
        return visited;
      return ObjectCreationExpression(type.WithoutTrivia().WithTrailingTrivia(visited.NewKeyword.TrailingTrivia), visited.ArgumentList, visited.Initializer)
        .WithNewKeyword(visited.NewKeyword.WithTrailingTrivia(Space)).WithTrailingTrivia(visited.GetTrailingTrivia());
    }

    /// <summary>Whether a removed control has a member of a name that becomes something else.</summary>
    private static bool IsInherited(Kind kind, string name)
      => name is "MenuItems" && kind is Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem || kind == Kind.DataGrid && GridLosses.ContainsKey(name)
        || (Mapping.FindProperty(Source(kind), name) ?? Mapping.FindEvent(Source(kind), name) ?? Mapping.FindMethod(Source(kind), name)) is { Kind: not WinFormsMemberKind.Same };

    /// <summary>Whether a name reads, sets or calls a member of the object, rather than naming a type, an argument or another object's member.</summary>
    private static bool IsMemberUse(IdentifierNameSyntax node, string name) {
      switch (node.Parent) {
        case MemberAccessExpressionSyntax access when access.Name == node:
        case MemberBindingExpressionSyntax or NameColonSyntax or NameEqualsSyntax or QualifiedNameSyntax or AliasQualifiedNameSyntax or AttributeSyntax:
        case AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax } assignment when assignment.Left == node:
        // Shortcut.CtrlO is the enum's value, though the class has a Shortcut property.
        case MemberAccessExpressionSyntax { Name.Identifier.ValueText: var member } when name == "Shortcut" && ShortcutKeys(member) is not null:
          return false;
      }
      if (SyntaxFacts.IsInTypeOnlyContext(node))
        return false;

      for (var outer = node.Parent; outer is not null; outer = outer.Parent)
        switch (outer) {
          case InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } }:
          case AttributeListSyntax or ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax or ParameterListSyntax:
          case EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax or VariableDeclaratorSyntax { Parent.Parent: BaseFieldDeclarationSyntax } }:
          case LocalFunctionStatementSyntax function when function.Modifiers.Any(SyntaxKind.StaticKeyword):
          case AnonymousFunctionExpressionSyntax lambda when lambda.Modifiers.Any(SyntaxKind.StaticKeyword):
            return false;
          case MemberDeclarationSyntax member:
            return !member.Modifiers.Any(SyntaxKind.StaticKeyword) && member is not BaseTypeDeclarationSyntax;
        }
      return false;
    }

    /// <summary>Whether the member around a name declares a local, a parameter or a function of that name.</summary>
    private static bool Hides(SyntaxNode node, string name)
      => node.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault() is { } member && member.DescendantNodes().Any(n => n switch {
        VariableDeclaratorSyntax variable => variable.Identifier.ValueText == name,
        ParameterSyntax parameter => parameter.Identifier.ValueText == name,
        SingleVariableDesignationSyntax designation => designation.Identifier.ValueText == name,
        ForEachStatementSyntax loop => loop.Identifier.ValueText == name,
        CatchDeclarationSyntax caught => caught.Identifier.ValueText == name,
        LocalFunctionStatementSyntax function => function.Identifier.ValueText == name,
        FromClauseSyntax from => from.Identifier.ValueText == name,
        LetClauseSyntax let => let.Identifier.ValueText == name,
        JoinClauseSyntax join => join.Identifier.ValueText == name,
        JoinIntoClauseSyntax into => into.Identifier.ValueText == name,
        QueryContinuationSyntax query => query.Identifier.ValueText == name,
        _ => false,
      });
  }

  private sealed partial class Rewriter {
    /// <summary>The members of a new removed control as the initializer of its successor.</summary>
    private InitializerExpressionSyntax InitializeMembers(InitializerExpressionSyntax initializer, Kind kind, ClassModel? own) {
      List<ExpressionSyntax> members = [];
      foreach (var member in initializer.Expressions)
        members.AddRange(member is AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } assignment && !project.Declares(own, name.Identifier.ValueText) ? this.InitializeMember(initializer, assignment, name.Identifier.ValueText, kind) : [(ExpressionSyntax)this.Visit(member)!]);
      if (members.Count == initializer.Expressions.Count)
        return initializer.WithExpressions(SeparatedList(members, initializer.Expressions.GetSeparators()));

      // Members that became several, or none: the ones left take the line of the one they come from.
      List<SyntaxNodeOrToken> list = [];
      for (var i = 0; i < members.Count; ++i) {
        list.Add(members[i].WithTrailingTrivia(i == members.Count - 1 ? initializer.Expressions.Last().GetTrailingTrivia() : TriviaList()));
        if (i < members.Count - 1)
          list.Add(Token(SyntaxKind.CommaToken).WithTrailingTrivia(StartsLine(members[i + 1]) ? LineFeed : Space));
        else if (initializer.Expressions.SeparatorCount == initializer.Expressions.Count)
          list.Add(initializer.Expressions.GetSeparators().Last());
      }
      return initializer.WithExpressions(SeparatedList<ExpressionSyntax>(list));

      static bool StartsLine(ExpressionSyntax member) => member.GetLeadingTrivia().Any(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
    }

    private IEnumerable<ExpressionSyntax> InitializeMember(InitializerExpressionSyntax initializer, AssignmentExpressionSyntax assignment, string name, Kind kind) {
      var source = Source(kind);
      if (IsColumn(kind)) {
        // The grid's own column rules take the rest.
        if (name == "MappingName") {
          this.UsesCompat = true;
          this.Record(assignment, $"{source}.{name}", $"Served by {WinFormsMapping.CompatPackage}: the column reads and writes the field of this name.");
        }
        return [(ExpressionSyntax)this.Visit(assignment)!];
      }
      if (kind == Kind.DataGrid && (GridLosses.GetValueOrDefault(name)
          ?? (Mapping.FindProperty(source, name)?.Translation?.Set?.Split(" = ", 2) is [_, var right] && right.Contains("{target}", StringComparison.Ordinal) ? "The value goes into a cell style the new grid has; set it in a statement after the grid is created." : null)) is { } lost) {
        if (GridLosses.ContainsKey(name))
          project.KeepGrids(name);
        this.Record(assignment, $"{source}.{name}", "Left out: " + lost, MigrationOutcome.NeedsAttention);
        return [];
      }
      if (assignment.Right is InitializerExpressionSyntax { RawKind: (int)SyntaxKind.CollectionInitializerExpression } items && ElementKind(name, kind) is not Kind.None and var element)
        return [assignment.WithLeft(IdentifierName(kind == Kind.MenuItem ? "DropDownItems" : "Items").WithTriviaFrom(assignment.Left))
          .WithRight(items.WithExpressions(SeparatedList(items.Expressions.Select(e => this.InitializeItem(e, element)), items.Expressions.GetSeparators())))];

      var map = Mapping.FindProperty(source, name);
      // Nothing to set on the successor; Restructure is a rule for InitializeComponent, which sees more than this object.
      if (map is { Kind: WinFormsMemberKind.Drop } or { Kind: WinFormsMemberKind.Translate, Translation: { Set: null, Structure: not null } } && (kind, name) != (Kind.ToolBar, "ImageList")) {
        this.Record(assignment, $"{source}.{name}", "Left out: " + (map.Note ?? map.Translation?.Structure));
        return [];
      }

      var value = (ExpressionSyntax)this.Visit(assignment.Right)!;
      if (map?.Translation?.Set is not { } set)
        return [assignment.WithLeft(IdentifierName(this.Rename(kind, name, assignment.Left) ?? name).WithTriviaFrom(assignment.Left)).WithRight(value)];

      this.UsesCompat |= set.Contains(WinFormsMapping.CompatPackage + ".", StringComparison.Ordinal);
      this.Record(assignment, $"{source}.{name}", "Translated to " + set.Split(';')[0].Replace("{target}", "", StringComparison.Ordinal).Trim(' ', '.') + ".");
      // What the rules read from the object is known for a new one.
      if (kind == Kind.ToolBarButton)
        set = name switch {
          "Style" => $"{{target}}.CheckOnClick = {{value}} == global::{WinFormsMapping.CompatNamespace}.ToolBarButtonStyle.ToggleButton;",
          "PartialPush" => set.Replace("{target}.CheckState == global::Hawkynt.NativeForms.CheckState.Indeterminate", "false", StringComparison.Ordinal)
            .Replace(": {target}.CheckState;", $": {PushedOf(initializer) ?? "false"} ? global::Hawkynt.NativeForms.CheckState.Checked : global::Hawkynt.NativeForms.CheckState.Unchecked;", StringComparison.Ordinal),
          _ => set,
        };
      var written = value.WithoutTrivia() is var bare && (bare is ConditionalExpressionSyntax || bare is BinaryExpressionSyntax && set.Contains("{value} ==", StringComparison.Ordinal)) ? $"({bare})" : bare.ToString();
      var parts = set.Replace("{value}", written, StringComparison.Ordinal).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(s => (ExpressionSyntax)new Folder().Visit(ParseExpression(s.Replace("{target}.", "", StringComparison.Ordinal)))).ToList();
      return parts.Select((p, i) => i == 0 ? p.WithLeadingTrivia(assignment.GetLeadingTrivia()).WithTrailingTrivia(i == parts.Count - 1 ? assignment.GetTrailingTrivia() : TriviaList()) : p.WithoutTrivia());
    }

    /// <summary>The value an initializer gives <c>Pushed</c>, or <see langword="null"/>.</summary>
    private static string? PushedOf(InitializerExpressionSyntax initializer)
      => initializer.Expressions.OfType<AssignmentExpressionSyntax>().FirstOrDefault(a => a.Left is IdentifierNameSyntax { Identifier.ValueText: "Pushed" })?.Right is { } pushed ? $"({pushed})" : null;

    /// <summary>What a removed control's collection holds, or <see cref="Kind.None"/>.</summary>
    public static Kind ElementKind(string collection, Kind owner) => (collection, owner) switch {
      ("MenuItems", Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem) => Kind.MenuItem,
      ("Buttons", Kind.ToolBar) => Kind.ToolBarButton,
      ("Panels", Kind.StatusBar) => Kind.StatusBarPanel,
      _ => Kind.None,
    };

    /// <summary>
    /// An item of a collection initializer. A text, or a text with a handler or items, stands for <c>Add(text, …)</c>,
    /// which makes an item of it.
    /// </summary>
    private ExpressionSyntax InitializeItem(ExpressionSyntax item, Kind kind) {
      List<ExpressionSyntax>? arguments = item is InitializerExpressionSyntax { RawKind: (int)SyntaxKind.ComplexElementInitializerExpression } several ? [.. several.Expressions]
        : Text(item) is not null || item is InterpolatedStringExpressionSyntax ? [item] : null;
      if (arguments is not [var first, ..] || Text(first) is null && first is not InterpolatedStringExpressionSyntax)
        return (ExpressionSyntax)this.Visit(item)!;

      var type = Forms + Source(kind);
      var created = kind == Kind.MenuItem ? $"new {type}({string.Join(", ", arguments.Select(a => a.WithoutTrivia()))})" : $"new {type} {{ Text = {first.WithoutTrivia()} }}";
      return ((ExpressionSyntax)this.Visit(ParseExpression(created))!).WithTriviaFrom(item);
    }

    /// <summary>The initializer of a creation, when it sets members of a removed control or of a class deriving from one.</summary>
    public override SyntaxNode? VisitInitializerExpression(InitializerExpressionSyntax node)
      => node.IsKind(SyntaxKind.ObjectInitializerExpression) && node.Parent is ObjectCreationExpressionSyntax creation
          && project.KindOrStrip(creation.Type, _usesForms) is var kind && (IsInheritable(kind) || IsColumn(kind))
        ? this.InitializeMembers(node, kind, project.ClassNamed(creation.Type))
        : base.VisitInitializerExpression(node);

    /// <summary>
    /// Whether a new item is a separator: its text is <c>-</c>, or its style says so. Only where any item fits, in a
    /// collection or as an argument; a variable typed as the item keeps its type.
    /// </summary>
    private bool IsSeparator(ObjectCreationExpressionSyntax node, string legacy)
      => node.Initializer is { } initializer && node.Parent is null or ArgumentSyntax or InitializerExpressionSyntax
        && initializer.Expressions.OfType<AssignmentExpressionSyntax>().Any(a => (legacy, a.Left.ToString()) switch {
          ("MenuItem", "Text") => Text(a.Right) == "-",
          ("ToolBarButton", "Style") => Member(a.Right) == "Separator",
          _ => false,
        });

    /// <summary>Whether a new tool bar button is a drop-down one, where any item fits.</summary>
    private static bool IsDropDown(ObjectCreationExpressionSyntax node, string legacy)
      => legacy == "ToolBarButton" && node.Initializer is { } initializer && node.Parent is ArgumentSyntax or InitializerExpressionSyntax
        && initializer.Expressions.OfType<AssignmentExpressionSyntax>().Any(a => a.Left.ToString() == "Style" && Member(a.Right) == "DropDownButton");

    /// <summary>A drop-down button, whose menu is its <c>DropDown</c>.</summary>
    private ExpressionSyntax DropDownButton(ObjectCreationExpressionSyntax node) {
      this.Record(node, "ToolBarButton.Style", "Became a ToolStripDropDownButton, which opens its menu on a click.");
      var initializer = node.Initializer!;
      var members = initializer.Expressions.OfType<AssignmentExpressionSyntax>().Where(a => a.Left.ToString() != "Style")
        .SelectMany(a => a.Left.ToString() == "DropDownMenu" ? [$"DropDown = {this.Visit(a.Right)}"] : this.InitializeMember(initializer, a, a.Left.ToString(), Kind.ToolBarButton).Select(m => m.WithoutTrivia().ToString()));
      return ParseExpression($"new {this.Modern(node.Type.WithoutTrivia(), "ToolStripDropDownButton")}() {{ {string.Join(", ", members)} }}").WithTriviaFrom(node);
    }

    /// <summary>A separator with what an initializer sets that one has.</summary>
    private ExpressionSyntax Separator(ObjectCreationExpressionSyntax node) {
      var kept = node.Initializer!.Expressions.OfType<AssignmentExpressionSyntax>().Where(a => a.Left.ToString() is "Visible" or "Enabled" or "Tag").Select(a => this.Visit(a)!.ToString()).ToList();
      this.Record(node, node.Type.ToString(), "Became a ToolStripSeparator.");
      return ParseExpression($"new {this.Modern(node.Type.WithoutTrivia(), "ToolStripSeparator")}(){(kept.Count == 0 ? "" : $" {{ {string.Join(", ", kept)} }}")}").WithTriviaFrom(node);
    }

    /// <summary>The kind of the object whose member is accessed; <see cref="Kind.None"/> for a member the class declares itself.</summary>
    private Kind OwnerKind(MemberAccessExpressionSyntax access)
      => project.Declares(this.ClassOf(access.Expression), access.Name.Identifier.ValueText) ? Kind.None : this.KindOf(access.Expression);

    /// <summary>The class of the project an object is of, as far as declarations tell, or <see langword="null"/>.</summary>
    private ClassModel? ClassOf(ExpressionSyntax expression) => expression switch {
      ThisExpressionSyntax => _class,
      BaseExpressionSyntax => _class?.BaseType is { } parent ? project.ClassNamed(parent) : null,
      ParenthesizedExpressionSyntax p => this.ClassOf(p.Expression),
      CastExpressionSyntax cast => project.ClassNamed(cast.Type),
      ObjectCreationExpressionSyntax creation => project.ClassNamed(creation.Type),
      _ when _class?.FieldOf(expression) is { } field && !this.Shadowed(expression) => project.ClassNamed(_class.DeclaredTypes[field].Type),
      IdentifierNameSyntax local => this.LocalType(local) switch {
        ({ } type, _) => project.ClassNamed(type),
        (_, { } value) => this.ClassOf(value),
        _ => null,
      },
      _ => null,
    };

    /// <summary>The kind of a field, also one declared with a class deriving from a removed control, which InitializeComponent's rules leave alone.</summary>
    private Kind HeldKind(ClassModel model, string field)
      => model.KindOfField(field) is not Kind.None and var kind ? kind
        : model.DeclaredTypes.TryGetValue(field, out var declared) ? project.KindOrStrip(declared.Type, declared.UsesForms) : Kind.None;

    /// <summary>Whether an array of menu items goes to a parameter of the project's own code, which is declared with the item type.</summary>
    private bool IsOwnArgument(SyntaxNode? node) => node is ArgumentSyntax { Parent.Parent: var call } && call switch {
      ObjectCreationExpressionSyntax creation => project.ClassNamed(creation.Type) is not null,
      ConstructorInitializerSyntax { RawKind: (int)SyntaxKind.ThisConstructorInitializer } => true,
      ConstructorInitializerSyntax => _class?.BaseType is { } parent && project.ClassNamed(parent) is not null,
      InvocationExpressionSyntax { Expression: IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } } own
        => project.Declares(_class, (own.Expression as IdentifierNameSyntax ?? (IdentifierNameSyntax)((MemberAccessExpressionSyntax)own.Expression).Name).Identifier.ValueText),
      _ => false,
    };

    /// <summary>A constructor's <c>base(text, onClick[, shortcut])</c> or <c>base(text, items)</c> call as <c>ToolStripMenuItem</c>'s, which take an image second.</summary>
    private ConstructorDeclarationSyntax ItemBase(ConstructorDeclarationSyntax node, ConstructorDeclarationSyntax visited) {
      if (visited.Initializer is not { RawKind: (int)SyntaxKind.BaseConstructorInitializer, ArgumentList.Arguments: { Count: 2 or 3 } arguments } initializer || this.BaseKind(node) != Kind.MenuItem)
        return visited;

      this.Record(node.Initializer!, "MenuItem(text, …)", "Calls the ToolStripMenuItem constructor, which takes an image after the text.");
      SeparatedSyntaxList<ArgumentSyntax> all = arguments is [var text, { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression }]
        ? [text] : arguments.Insert(1, Argument(LiteralExpression(SyntaxKind.NullLiteralExpression)));
      return visited.WithInitializer(initializer.WithArgumentList(initializer.ArgumentList.WithArguments(SeparatedList(all, Enumerable.Repeat(Token(SyntaxKind.CommaToken).WithTrailingTrivia(Space), all.Count - 1)))));
    }

    /// <summary>The members of a class deriving from <c>StatusBar</c>, which shows its <c>Text</c> until <c>ShowPanels</c> is set.</summary>
    private SyntaxList<MemberDeclarationSyntax> StatusBarDefaults(ClassDeclarationSyntax node, SyntaxList<MemberDeclarationSyntax> members, ClassModel model) {
      if (model.BaseType is not { } type || project.TypeKind(type, model.BaseUsesForms) != Kind.StatusBar)
        return members;

      const string Hide = "this.ShowPanels = false;";
      if (model.Parts.Any(p => p.Type.ParameterList is not null)) {
        if (node.ParameterList is not null)
          this.Record(node.BaseList!, model.Name, "A StatusBar shows its Text until ShowPanels is set; set ShowPanels = false on the new bar, as a primary constructor has no body.", MigrationOutcome.NeedsAttention);
        return members;
      }

      var changed = false;
      for (var i = 0; i < members.Count; ++i)
        if (members[i] is ConstructorDeclarationSyntax { Body: { } body } constructor && !constructor.Modifiers.Any(SyntaxKind.StaticKeyword) && !constructor.Initializer.IsKind(SyntaxKind.ThisConstructorInitializer)) {
          var first = body.Statements.FirstOrDefault();
          members = members.Replace(constructor, constructor.WithBody(body.WithStatements(body.Statements.Insert(0,
            ParseStatement(Hide).WithLeadingTrivia(first is null ? TriviaList(Space) : Indent(first)).WithTrailingTrivia(first is not null && body.OpenBraceToken.TrailingTrivia.Any(SyntaxKind.EndOfLineTrivia) ? LineFeed : Space)))));
          changed = true;
        } else if (members[i] is ConstructorDeclarationSyntax { ExpressionBody: { } expression } arrow && !arrow.Modifiers.Any(SyntaxKind.StaticKeyword) && !arrow.Initializer.IsKind(SyntaxKind.ThisConstructorInitializer)) {
          members = members.Replace(arrow, arrow.WithExpressionBody(null).WithSemicolonToken(default)
            .WithBody(Block([ParseStatement(Hide), ExpressionStatement(expression.Expression.WithoutTrivia())]).WithTrailingTrivia(arrow.SemicolonToken.TrailingTrivia)));
          changed = true;
        }

      if (!model.Parts.SelectMany(p => p.Type.Members).OfType<ConstructorDeclarationSyntax>().Any(c => !c.Modifiers.Any(SyntaxKind.StaticKeyword))
          && model.CodePart is { } code && code.Tree == tree && code.Type.Span == node.Span) {
        var indent = members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() ?? " ";
        members = members.Insert(0, ParseMemberDeclaration($"public {node.Identifier.ValueText}() {{ {Hide} }}")!.WithLeadingTrivia(Whitespace(indent)).WithTrailingTrivia(members.Count == 0 ? Space : LineFeed));
        changed = true;
      }
      if (!changed)
        return members;

      this.UsesCompat = true;
      this.Record(node.BaseList!, model.Name, "The bar shows its Text rather than its panels until ShowPanels is set, as a StatusBar.");
      return members;
    }
  }
}
