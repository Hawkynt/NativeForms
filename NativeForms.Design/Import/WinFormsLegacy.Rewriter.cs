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

  /// <summary>Rewrites one file: types, members, values and, in <c>InitializeComponent</c>, whole statements.</summary>
  private sealed partial class Rewriter(Project project, SyntaxTree tree) : CSharpSyntaxRewriter {
    private readonly bool _usesForms = UsesForms(tree.GetCompilationUnitRoot());
    private ClassModel? _class;
    private int _line;

    private void Record(SyntaxNode node, string item, string reason, MigrationOutcome outcome = MigrationOutcome.Adjusted)
      => project.Report.Add(new(tree.FilePath, node.SyntaxTree == tree ? node.GetLocation().GetLineSpan().StartLinePosition.Line + 1 : _line, item, outcome, reason) {
        Original = node.ToString(),
      });

    public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node) {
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
        visited = visited.WithMembers(members);
      }
      _class = outer;
      return visited;
    }

    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node) {
      if (_class?.Replacements.TryGetValue(node.Identifier.ValueText, out var replacement) == true && _class.Method(node.Identifier.ValueText)?.Method == node) {
        this.Record(node, node.Identifier.ValueText, "The handler is split into one Click handler per button.");
        return null;
      }
      return base.VisitMethodDeclaration(node);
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
      if (node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax or NameEqualsSyntax or NameColonSyntax
          || node.Parent is MemberAccessExpressionSyntax access && access.Name == node)
        return node;
      if (project.LegacyName(node, _usesForms) is { } legacy && Successors.TryGetValue(legacy, out var successor) && IsTypePosition(node))
        return this.Modern(node, successor);
      return node;
    }

    public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node)
      => project.LegacyName(node, _usesForms) is { } legacy && Successors.TryGetValue(legacy, out var successor) ? this.Modern(node, successor) : base.VisitQualifiedName(node);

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

    public override SyntaxNode? VisitArrayCreationExpression(ArrayCreationExpressionSyntax node) {
      var element = node.Type.ElementType;
      if (project.TypeKind(element, _usesForms) is Kind.MenuItem or Kind.ToolBarButton or Kind.StatusBarPanel && node.Parent is ArgumentSyntax or EqualsValueClauseSyntax) {
        var visited = (ArrayCreationExpressionSyntax)base.VisitArrayCreationExpression(node)!;
        return visited.WithType(visited.Type.WithElementType(this.Modern(element, "ToolStripItem")));
      }
      return base.VisitArrayCreationExpression(node);
    }

    #endregion

    #region Statements

    public override SyntaxNode? VisitBlock(BlockSyntax node) {
      var designer = _class?.Initialize is { } initialize && initialize.Body == node;
      List<StatementSyntax> statements = [];
      foreach (var statement in node.Statements) {
        _line = statement.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        IEnumerable<StatementSyntax> expanded = [statement];
        if (((designer ? this.Designer(statement) : null) ?? this.Code(statement)) is { } structural)
          expanded = structural.Select(s => ParseStatement(s)).ToList();
        foreach (var part in expanded) {
          var parts = this.Translate(part) ?? [part];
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
      return node.WithStatements(List(statements)).WithOpenBraceToken(this.VisitToken(node.OpenBraceToken)).WithCloseBraceToken(this.VisitToken(node.CloseBraceToken));
    }

    private static SyntaxTriviaList Indent(StatementSyntax statement)
      => TriviaList(statement.GetLeadingTrivia().Reverse().TakeWhile(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse());

    /// <summary>A Translate rule's Set template for <c>r.P = v;</c> on a removed control, as statements.</summary>
    private List<StatementSyntax>? Translate(StatementSyntax statement) {
      if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax left, Right: var right } }
          || this.KindOf(left.Expression) is not (not Kind.None and not Kind.Form and var kind)
          || Mapping.FindProperty(Source(kind), left.Name.Identifier.ValueText) is not { Translation.Set: { } set } map)
        return null;

      var target = this.Visit(left.Expression)!.ToString();
      var value = this.Visit(right)!.ToString();
      this.Record(statement, $"{Source(kind)}.{map.Source}", "Translated to " + set.Split(';')[0].Replace("{target}", "", StringComparison.Ordinal).Trim(' ', '.') + ".");
      return set.Replace("{target}", target, StringComparison.Ordinal).Replace("{value}", value, StringComparison.Ordinal)
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(s => ParseStatement(s + ";")).Select(s => s.WithLeadingTrivia(statement.GetLeadingTrivia())).ToList();
    }

    #endregion

    #region Members

    public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
      var name = node.Name.Identifier.ValueText;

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
      var kind = this.KindOf(node.Expression);
      if (kind is Kind.None or Kind.Form)
        return base.VisitMemberAccessExpression(node);

      if (_class is { } model && model.FieldOf(node.Expression) is { } field && model.Redirects.TryGetValue((field, name), out var redirect)) {
        this.Record(node, $"{field}.{name}", $"Goes to {redirect.Field}.{redirect.Member}.");
        return ParseExpression($"this.{redirect.Field}.{redirect.Member}").WithTriviaFrom(node);
      }

      var receiver = (ExpressionSyntax)this.Visit(node.Expression)!;
      if (this.Special(node, kind, receiver) is { } special)
        return special.WithTriviaFrom(node);

      if (Mapping.FindProperty(Source(kind), name) is { Translation.Get: { } get } && !(node.Parent is AssignmentExpressionSyntax assignment && assignment.Left == node)) {
        this.Record(node, $"{Source(kind)}.{name}", "Translated to " + get.Replace("{target}", "", StringComparison.Ordinal).Trim('(', ')', '.') + ".");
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
        : Mapping.FindProperty(source, name) ?? Mapping.FindEvent(source, name);
      if (map is null && node.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax } call && call.Expression == node)
        map = Mapping.FindMethod(source, name + "." + call.Name.Identifier.ValueText);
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
      switch (kind, name) {
        case (Kind.ToolBarArgs, "Button"):
        case (Kind.PanelArgs, "StatusBarPanel"):
          this.Record(node, name, "The clicked item is e.ClickedItem.");
          return ParseExpression($"{receiver}.ClickedItem");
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
          return project.TypeKind(c.Type, _usesForms);
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression, Right: TypeSyntax type }:
          return project.TypeKind(type, _usesForms);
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
            ("Menu", Kind.Form) => Kind.MainMenu,
            ("ContextMenu", _) => Kind.ContextMenu,
            ("DropDownMenu", Kind.ToolBarButton) => Kind.ContextMenu,
            _ => _class?.FieldOf(expression) is { } f ? _class.KindOfField(f) : Kind.None,
          };
        case MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Menu" } when _class?.IsForm == true && !_class.AllFields.Contains("Menu"):
          return Kind.MainMenu;
        case MemberAccessExpressionSyntax or IdentifierNameSyntax when _class?.FieldOf(expression) is { } field && !this.Shadowed(expression):
          return _class.KindOfField(field);
        case IdentifierNameSyntax identifier:
          return this.LocalKind(identifier);
        default:
          return Kind.None;
      }
    }

    private bool Shadowed(ExpressionSyntax expression) => expression is IdentifierNameSyntax identifier && IsLocal(identifier);

    /// <summary>The kind of a local or parameter, from its declared type.</summary>
    private Kind LocalKind(IdentifierNameSyntax identifier) {
      var name = identifier.Identifier.ValueText;
      for (SyntaxNode? scope = identifier.Parent; scope is not null and not TypeDeclarationSyntax; scope = scope.Parent) {
        switch (scope) {
          case BaseMethodDeclarationSyntax method when method.ParameterList.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter:
            return project.TypeKind(parameter.Type, _usesForms);
          case LocalFunctionStatementSyntax function when function.ParameterList.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter:
            return project.TypeKind(parameter.Type, _usesForms);
          case ParenthesizedLambdaExpressionSyntax lambda when lambda.ParameterList.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter:
            return project.TypeKind(parameter.Type, _usesForms);
          case ForEachStatementSyntax loop when loop.Identifier.ValueText == name:
            return project.TypeKind(loop.Type, _usesForms);
          case BlockSyntax block:
            foreach (var local in block.Statements.OfType<LocalDeclarationStatementSyntax>().TakeWhile(s => s.SpanStart < identifier.SpanStart))
              if (local.Declaration.Variables.FirstOrDefault(v => v.Identifier.ValueText == name) is { } variable)
                return local.Declaration.Type.IsVar
                  ? variable.Initializer?.Value switch {
                    ObjectCreationExpressionSyntax creation => project.TypeKind(creation.Type, _usesForms),
                    { } value => this.KindOf(value),
                    null => Kind.None,
                  }
                  : project.TypeKind(local.Declaration.Type, _usesForms);
            break;
        }
      }
      return Kind.None;
    }

    #endregion
  }
}
