using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

internal static partial class WinFormsLegacy {
  /// <summary>The height of a MenuStrip, by which a form with a MainMenu grows when its menu moves into the client area.</summary>
  internal const int MenuHeight = 24;

  private sealed partial class ClassModel {
    /// <summary>Fields the conversion removes, with every statement that uses them.</summary>
    public readonly HashSet<string> Removed = new(StringComparer.Ordinal);

    /// <summary>Members that go to another field: (field, member) → (field, member).</summary>
    public readonly Dictionary<(string Field, string Member), (string Field, string Member)> Redirects = [];

    /// <summary>The CheckedGroup of each radio menu item.</summary>
    public readonly Dictionary<string, string> Groups = new(StringComparer.Ordinal);

    /// <summary>The form's MainMenu, when it has one.</summary>
    public string? MenuField;

    private void AnalyzeMenus() {
      foreach (var (field, kind) in this.Fields)
        if (kind == Kind.MenuItem && Text(this.Value(field, "Text")) == "-")
          this.FieldTypes[field] = "ToolStripSeparator";

      foreach (var (owner, items) in this.Children) {
        if (this.KindOfField(owner) is not (Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem))
          continue;
        var run = 0;
        foreach (var item in items) {
          if (this.FieldTypes.GetValueOrDefault(item) == "ToolStripSeparator")
            ++run;
          else if (Flag(this.Value(item, "RadioCheck")) == true)
            this.Groups[item] = owner + "." + run.ToString(CultureInfo.InvariantCulture);
        }
      }

      if (this.FieldOf(this.Value("", "Menu") ?? IdentifierName("_")) is { } menu && this.KindOfField(menu) == Kind.MainMenu)
        this.MenuField = menu;
    }
  }

  private sealed partial class Rewriter {
    /// <summary>
    /// What a statement of <c>InitializeComponent</c> becomes, as C# statements; <see langword="null"/> keeps it for
    /// the member-by-member rewrite.
    /// </summary>
    private IEnumerable<string>? Designer(StatementSyntax statement) {
      var model = _class!;
      var expression = (statement as ExpressionStatementSyntax)?.Expression;
      var (field, member) = expression switch {
        AssignmentExpressionSyntax { Left: var left } => model.Chain(left) ?? ("", "?"),
        InvocationExpressionSyntax { Expression: var callee } => model.Chain(callee) ?? ("", "?"),
        _ => ("", "?"),
      };
      if (model.Folded.TryGetValue(field, out var grid))
        return this.StyleStatement(statement, model, field, grid, member);
      if (statement.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => model.Removed.Contains(i.Identifier.ValueText) && model.AllFields.Contains(i.Identifier.ValueText)))
        return [];
      if (expression is null)
        return null;

      var assignment = expression as AssignmentExpressionSyntax;
      var value = assignment is { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } ? assignment.Right : null;
      return this.DesignerMenus(statement, model, field, member, value)
        ?? this.DesignerToolBar(statement, model, field, member, assignment)
        ?? this.DesignerStatusBar(statement, model, field, member, assignment)
        ?? this.DesignerGrid(statement, model, field, member, assignment);
    }

    private IEnumerable<string>? DesignerMenus(StatementSyntax statement, ClassModel model, string field, string member, ExpressionSyntax? value) {
      if (field.Length == 0) {
        if (model.MenuField is not { } menu)
          return null;
        if (member == "Menu" && value is not null) {
          this.Record(statement, "Form.Menu", $"The MainMenu is a MenuStrip docked at the top; the form grows by {MenuHeight} pixels and its controls move down.");
          return [$"this.{menu}.Dock = {Forms}DockStyle.Top;", $"this.Controls.Add(this.{menu});"];
        }
        if (member == "ClientSize" && value is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var width, var height] } && Number(height.Expression) is { } h)
          return [$"this.ClientSize = new System.Drawing.Size({width}, {(h + MenuHeight).ToString(CultureInfo.InvariantCulture)});"];
        return null;
      }

      if (model.MenuField is not null && member == "Location" && value is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var x, var y] }
          && Number(y.Expression) is { } top && model.Parents.GetValueOrDefault(field) == "" && model.Value(field, "Dock") is null
          && model.KindOfField(field) is not (Kind.ToolBar or Kind.StatusBar))
        return [$"this.{field}.Location = new System.Drawing.Point({x}, {(top + MenuHeight).ToString(CultureInfo.InvariantCulture)});"];

      if (model.KindOfField(field) != Kind.MenuItem)
        return null;
      if (member == "Index") {
        this.Record(statement, $"{field}.Index", "Left out: the order of the items gives the position.");
        return [];
      }
      if (model.FieldTypes.GetValueOrDefault(field) == "ToolStripSeparator" && member is not ("" or "Visible" or "Enabled" or "Tag")) {
        if (member == "Text")
          this.Record(statement, field, "A MenuItem with the Text \"-\" is a ToolStripSeparator.");
        return [];
      }
      if (member == "MdiList") {
        var root = field;
        while (model.OwnerOf(root) is { } owner)
          root = owner;
        if (Flag(value) == true && model.KindOfField(root) == Kind.MainMenu) {
          this.Record(statement, $"{field}.MdiList", $"The item lists the MDI children: it is the MdiWindowListItem of {root}.");
          return [$"this.{root}.MdiWindowListItem = this.{field};"];
        }
        return Flag(value) == false ? [] : null;
      }
      if (member == "RadioCheck") {
        if (Flag(value) == true && model.Groups.TryGetValue(field, out var group)) {
          this.Record(statement, $"{field}.RadioCheck", $"Shown with a bullet in the CheckedGroup \"{group}\" of the items between the same separators; checking one unchecks the others.");
          return [$"this.{field}.CheckedGroup = \"{group}\";"];
        }
        return Flag(value) == false ? [] : null;
      }
      return null;
    }

    private static int? Number(ExpressionSyntax expression)
      => expression is LiteralExpressionSyntax { Token.Value: int number } ? number
        : expression is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression, Operand: LiteralExpressionSyntax { Token.Value: int negative } } ? -negative
        : null;

    public override SyntaxNode? VisitObjectCreationExpression(ObjectCreationExpressionSyntax node) {
      var legacy = project.LegacyName(node.Type, _usesForms);
      if (legacy is null || !Successors.ContainsKey(legacy) && !(node.Parent is AssignmentExpressionSyntax { Left: var target } && _class?.FieldOf(target) is { } own && _class.FieldTypes.ContainsKey(own)))
        return base.VisitObjectCreationExpression(node);

      // this.menuItem3 = new MenuItem() for a separator, a drop-down button.
      if (node.Parent is AssignmentExpressionSyntax { Left: var left } && _class?.FieldOf(left) is { } field && _class.FieldTypes.TryGetValue(field, out var type))
        return node.WithType(this.Modern(node.Type, type)).WithArgumentList(node.ArgumentList is null ? null : ArgumentList());

      if (this.IsSeparator(node, legacy))
        return this.Separator(node);
      if (IsDropDown(node, legacy))
        return this.DropDownButton(node);

      var arguments = node.ArgumentList?.Arguments ?? default;
      var visited = (ObjectCreationExpressionSyntax)base.VisitObjectCreationExpression(node)!;
      var args = visited.ArgumentList?.Arguments ?? default;
      switch (legacy) {
        case "MainMenu" or "ContextMenu" when arguments is [var only] && Elements(only.Expression) is { } items:
          this.Record(node, legacy, $"The items go to the {Successors[legacy]}'s Items.");
          return ParseExpression($"new {visited.Type} {{ Items = {{ {string.Join(", ", Elements(((ArgumentSyntax)args[0]).Expression)!)} }} }}").WithTriviaFrom(node);
        case "MainMenu" or "ContextMenu" when arguments is [var container] && DesignValueName(container.Expression) == "components":
          return visited.WithArgumentList(ArgumentList());
        case "MenuItem" when arguments is [var text] && Text(text.Expression) == "-":
          return ParseExpression($"new {this.Modern(node.Type, "ToolStripSeparator")}()").WithTriviaFrom(node);
        case "MenuItem" when args is [var text, var second] && this.IsItems(arguments[1].Expression):
          this.Record(node, "MenuItem(text, items)", "Became the ToolStripMenuItem constructor with drop-down items.");
          return visited.WithArgumentList(ArgumentList(SeparatedList([text, Argument(ParseExpression("null")), second])));
        case "MenuItem" when args is [var text, var handler]:
          return visited.WithArgumentList(ArgumentList(SeparatedList([text, Argument(ParseExpression("null")), handler])));
        case "MenuItem" when args is [var text, var handler, var shortcut]:
          return visited.WithArgumentList(ArgumentList(SeparatedList([text, Argument(ParseExpression("null")), handler, shortcut])));
        case "MenuItem" when args.Count == 8:
          if (Text(arguments[3].Expression) == "-")
            return ParseExpression($"new {this.Modern(node.Type, "ToolStripSeparator")}()").WithTriviaFrom(node);
          this.UsesCompat = true;
          this.Record(node, "MenuItem(mergeType, …, items)", "The item is created with the merge settings, the shortcut, the handlers and the items by the compatibility package.");
          return ParseExpression($"{MenuCompat}.SetUp(new {visited.Type}() {visited.Initializer}, {string.Join(", ", args)})".Replace("() ,", "(),", StringComparison.Ordinal)).WithTriviaFrom(node);
        case "StatusBar" when !_designer:
          // A new bar shows its Text until ShowPanels is set; the initializer still has the last word.
          this.UsesCompat = true;
          this.Record(node, "StatusBar", "A new bar shows its Text rather than its panels, as a new StatusBar.");
          return WithDefaults(visited, "ShowPanels = false").WithTriviaFrom(node);
        case "StatusBarPanel" when args.Count == 0 && !_designer:
          // A new panel is 100 wide with a sunken border, as the removed one was; the initializer still has the last word.
          this.Record(node, "StatusBarPanel", "A fixed-width label, 100 wide, with a sunken border on all sides, as a new StatusBarPanel.");
          return WithDefaults(visited, "AutoSize = false", "Width = 100", $"BorderSides = {Toolkit}ToolStripStatusLabelBorderSides.All", $"BorderStyle = {Toolkit}Border3DStyle.SunkenOuter").WithTriviaFrom(node);
        case "StatusBarPanelClickEventArgs" when args.Count > 1 && project.KeepsPanels:
          return visited;
        case "StatusBarPanelClickEventArgs" when args.Count > 1:
          this.Record(node, "StatusBarPanelClickEventArgs", "The arguments carry the clicked label; the button, the click count and the position are not passed.");
          return visited.WithArgumentList(ArgumentList(SingletonSeparatedList(args[0])));
        default:
          return visited;
      }
    }

    /// <summary>A creation whose initializer sets the removed type's defaults first, but for the members it sets itself.</summary>
    private static ExpressionSyntax WithDefaults(ObjectCreationExpressionSyntax creation, params string[] defaults) {
      var own = creation.Initializer?.Expressions.ToList() ?? [];
      var set = own.OfType<AssignmentExpressionSyntax>().Select(a => a.Left.ToString()).ToHashSet(StringComparer.Ordinal);
      return ParseExpression($"new {creation.Type}() {{ {string.Join(", ", defaults.Where(d => !set.Contains(d[..d.IndexOf(' ')])).Concat(own.Select(e => e.ToString())))} }}");
    }

    private const string MenuCompat = "global::" + WinFormsMapping.CompatNamespace + ".MenuCompat";

    /// <summary>
    /// A constructor of a class deriving from <c>MenuItem</c> that calls the base with the merge settings, handlers and
    /// items: the item is set up in the constructor's body instead, before anything it did there.
    /// </summary>
    private ConstructorDeclarationSyntax MergeItemBase(ConstructorDeclarationSyntax node, ConstructorDeclarationSyntax visited) {
      if (visited.Initializer is not { RawKind: (int)SyntaxKind.BaseConstructorInitializer, ArgumentList.Arguments: { Count: 8 } arguments } || this.BaseKind(node) != Kind.MenuItem)
        return visited;

      this.UsesCompat = true;
      this.Record(node.Initializer!, "MenuItem(mergeType, …, items)", "The item gets the merge settings, the shortcut, the handlers and the items at the start of the constructor.");
      var setUp = ParseStatement($"{MenuCompat}.SetUp(this, {string.Join(", ", arguments)});");
      visited = visited.WithInitializer(null).WithParameterList(visited.ParameterList.WithTrailingTrivia(visited.Initializer.GetTrailingTrivia()));
      if (visited.ExpressionBody is { } expression)
        return visited.WithExpressionBody(null).WithSemicolonToken(default).WithBody(Block([setUp, ExpressionStatement(expression.Expression.WithoutTrivia())]).WithTrailingTrivia(visited.SemicolonToken.TrailingTrivia));
      var body = visited.Body!;
      var first = body.Statements.FirstOrDefault();
      return visited.WithBody(body.WithStatements(body.Statements.Insert(0, setUp.WithLeadingTrivia(first?.GetLeadingTrivia() ?? default).WithTrailingTrivia(first?.GetTrailingTrivia() ?? TriviaList(Space)))));
    }

    private static string DesignValueName(ExpressionSyntax expression) => expression switch {
      MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
      IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
      _ => "",
    };

    /// <summary>Whether a MenuItem constructor argument is the item array rather than the click handler.</summary>
    private bool IsItems(ExpressionSyntax argument) => Elements(argument) is not null
      || argument is IdentifierNameSyntax identifier && _class?.Methods.Any(m => m.Method.Identifier.ValueText == identifier.Identifier.ValueText) != true
        && !identifier.Identifier.ValueText.EndsWith("Handler", StringComparison.Ordinal);

    public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node) {
      // menu.MenuItems.Add("text"[, handler]) and Add(index, item).
      if (node.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" or "AddRange" } add
          && add.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "MenuItems" } collection
          && this.KindOf(collection.Expression) is Kind.MainMenu or Kind.ContextMenu or Kind.MenuItem) {
        var visited = (InvocationExpressionSyntax)base.VisitInvocationExpression(node)!;
        var arguments = visited.ArgumentList.Arguments;
        var item = this.Modern(ParseTypeName("MenuItem"), "ToolStripMenuItem");
        if (add.Name.Identifier.ValueText == "Add" && node.ArgumentList.Arguments is [{ } first, ..] && Text(first.Expression) is not null || node.ArgumentList.Arguments is [{ Expression: InterpolatedStringExpressionSyntax }, ..]
            || add.Name.Identifier.ValueText == "Add" && node.ArgumentList.Arguments is [_, { Expression: var items }] && Elements(items) is not null) {
          this.Record(node, "MenuItems.Add(text)", "Adds a ToolStripMenuItem.");
          var created = arguments.Count == 1 && Text(node.ArgumentList.Arguments[0].Expression) == "-"
            ? $"new {this.Modern(ParseTypeName("MenuItem"), "ToolStripSeparator")}()"
            : arguments.Count == 1 ? $"new {item}({arguments[0]})" : $"new {item}({arguments[0]}, null, {arguments[1]})";
          return visited.WithArgumentList(ParseArgumentList($"({created})")).WithTriviaFrom(node);
        }
        if (add.Name.Identifier.ValueText == "Add" && node.ArgumentList.Arguments is [_, { Expression: var second }] && (second is ObjectCreationExpressionSyntax || this.KindOf(second) == Kind.MenuItem) && visited.Expression is MemberAccessExpressionSyntax renamed) {
          this.Record(node, "MenuItems.Add(index, item)", "Inserts the item.");
          return visited.WithExpression(renamed.WithName(IdentifierName("Insert")));
        }
        return visited;
      }
      return base.VisitInvocationExpression(node);
    }
  }
}
