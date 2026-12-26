using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class WinFormsRewriter {
  private static bool DisposeOverride(MethodDeclarationSyntax method) =>
    method.Identifier.ValueText == "Dispose" && method.Modifiers.Any(SyntaxKind.OverrideKeyword)
    && method.ParameterList.Parameters is [{ Type: PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.BoolKeyword } }];

  public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node) {
    if (node.ParameterList.Parameters is [.., { Type: { } printArgs, Identifier.ValueText: var printName }] && this.SourceType(printArgs) == SourcePrinting + ".PrintPageEventArgs"
        && node.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(a => a.Name.Identifier.ValueText == "Graphics"
          && a.Expression is IdentifierNameSyntax { Identifier.ValueText: var owner } && owner == printName))
      return this.KeepOriginal(node, node.Identifier.ValueText, "Port the GDI+ drawing on PrintPageEventArgs.Graphics to the NativeForms graphics interface; pages are in hundredths of an inch as before.");
    // The grid's paint events carry over (#450); only their GDI+ drawing on e.Graphics needs porting.
    if (node.ParameterList.Parameters is [.., { Type: { } paintArgs, Identifier.ValueText: var paintName }]
        && this.SourceType(paintArgs) is Forms + ".DataGridViewCellPaintingEventArgs" or Forms + ".DataGridViewRowPrePaintEventArgs" or Forms + ".DataGridViewRowPostPaintEventArgs"
        && node.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(a => a.Name.Identifier.ValueText == "Graphics"
          && a.Expression is IdentifierNameSyntax { Identifier.ValueText: var paintOwner } && paintOwner == paintName))
      return this.KeepOriginal(node, node.Identifier.ValueText, "Port the GDI+ drawing on the grid paint event's Graphics to the NativeForms graphics interface.");
    // A text cell's editor carries over (#715); a combo box cell picks in a popup and hosts no editing control.
    if (node.ParameterList.Parameters.Any(p => p.Type is { } type && this.SourceType(type) is Forms + ".DataGridViewEditingControlShowingEventArgs")
        && node.DescendantNodes().OfType<TypeSyntax>().Any(t => this.SourceType(t) is Forms + ".DataGridViewComboBoxEditingControl"))
      return this.KeepOriginal(node, node.Identifier.ValueText, "A combo box cell picks in a popup list and hosts no DataGridViewComboBoxEditingControl; react to CellValueChanged instead.");
    if (designer && DisposeOverride(node)) {
      this.Record(node, "Dispose", "Run the component cleanup when the form closes or the user control loses its handle.");
      var body = node.Body ?? Block();
      var calls = body.DescendantNodes().OfType<ExpressionStatementSyntax>().Where(s =>
        s.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name.Identifier.ValueText: "Dispose" } });
      // Keep any hand-written cleanup code and the original disposing parameter.
      return node.WithModifiers(TokenList(Token(SyntaxKind.PrivateKeyword).WithTrailingTrivia(Space)))
        .WithIdentifier(Identifier("DisposeImportedComponents")).WithBody(body.RemoveNodes(calls, SyntaxRemoveOptions.KeepExteriorTrivia))
        .WithExpressionBody(null).WithSemicolonToken(default).WithTriviaFrom(node);
    }

    // An override that draws gets its GDI+ names converted and is still relayed as a custom override.
    if (this.DrawingMember(node, node.Identifier.ValueText, n => this.CustomOverride(n) ?? base.VisitMethodDeclaration(n)) is { } drawn)
      return drawn;

    if (this.CustomOverride(node) is { } custom)
      return custom;

    var wasInitializing = _initializing;
    _initializing = designer && node.Identifier.ValueText == "InitializeComponent";
    var result = base.VisitMethodDeclaration(node);
    _initializing = wasInitializing;
    return result;
  }

  public override SyntaxNode? VisitBlock(BlockSyntax node) {
    var statements = new List<StatementSyntax>();
    var trivia = new SyntaxTriviaList();
    var styles = _initializing ? this.PlanCellStyles(node.Statements) : null;
    var suspended = 0;
    foreach (var statement in node.Statements) {
      suspended += OwnLayoutSuspension(statement);
      List<StatementSyntax> rewritten;
      if (styles is not null && styles.TryGetValue(statement, out var style)) {
        rewritten = [];
        if (style is not null) {
          var parsed = ParseStatement(style);
          var indent = statement.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
          var leading = statement.GetLeadingTrivia();
          if (parsed.GetLeadingTrivia().Count > 0)
            leading = leading.AddRange(parsed.GetLeadingTrivia()).Add(indent);
          rewritten.Add(parsed.WithLeadingTrivia(leading).WithTrailingTrivia(statement.GetTrailingTrivia()));
        }
      } else {
        rewritten = this.Statements(statement).ToList();
        if (_initializing && rewritten.Count != 0)
          rewritten.AddRange(this.ChartingDefaults(statement));
      }
      if (_initializing && statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax {
            Left: MemberAccessExpressionSyntax { Expression: var label, Name.Identifier.ValueText: "Click" },
          } subscription } && subscription.IsKind(SyntaxKind.AddAssignmentExpression)
          && this.Owner(label) == "Label" && (_clickableLabels ??= new(StringComparer.Ordinal)).Add(DesignValue.LastIdentifier(label))) {
        this.Record(statement, label + ".Click", "Enable pointer activation on published NativeForms labels.");
        rewritten.Add(ParseStatement($"EnableImportedLabelClicks({label});\n").WithLeadingTrivia(Whitespace("    ")));
      }
      if (_initializing && !userControl && suspended <= 0 && rewritten.Count != 0 && node.Parent is MethodDeclarationSyntax
          && OwnAutoScaleAssignment(statement) is { } scaling) {
        this.Record(statement, scaling, "Windows Forms scales the form when this is set while its layout is not suspended; the controls and sizes set after it keep their designed pixels.");
        rewritten.Add(ParseStatement("this.PerformAutoScale();\n").WithLeadingTrivia(statement.GetLeadingTrivia().Where(t => t.IsKind(SyntaxKind.WhitespaceTrivia))));
      }
      if (rewritten.Count == 0) {
        trivia = trivia.AddRange(statement.GetLeadingTrivia()).AddRange(statement.GetTrailingTrivia());
        continue;
      }

      if (trivia.Count != 0) {
        rewritten[0] = rewritten[0].WithLeadingTrivia(trivia.AddRange(rewritten[0].GetLeadingTrivia()));
        trivia = default;
      }
      statements.AddRange(rewritten);
    }
    if (this.SurfaceLocals(node).ToList() is { Count: > 0 } locals) {
      var indent = node.Statements[0].GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
      statements.InsertRange(0, locals.Select(l => l.WithLeadingTrivia(indent).WithTrailingTrivia(LineFeed)));
    }
    if (_initializing && _dispose && node.Parent is MethodDeclarationSyntax) {
      var signal = userControl ? "HandleDestroyed" : "FormClosed";
      statements.Add(ParseStatement($"this.{signal} += (_, _) => this.DisposeImportedComponents(true);\n")
        .WithLeadingTrivia(LineFeed, Whitespace("    ")));
    }

    return node.WithStatements(List(statements)).WithCloseBraceToken(node.CloseBraceToken.WithLeadingTrivia(trivia.AddRange(node.CloseBraceToken.LeadingTrivia)));
  }

  /// <summary>+1 for the form's own <c>SuspendLayout()</c>, -1 for its <c>ResumeLayout(...)</c>, 0 for anything else.</summary>
  private static int OwnLayoutSuspension(StatementSyntax statement) => statement is ExpressionStatementSyntax {
    Expression: InvocationExpressionSyntax { Expression: var callee },
  } && OwnMember(callee) is { } name
    ? name switch { "SuspendLayout" => 1, "ResumeLayout" => -1, _ => 0 }
    : 0;

  /// <summary>The name of the form's own <c>AutoScaleDimensions</c> or <c>AutoScaleMode</c> this statement assigns.</summary>
  private static string? OwnAutoScaleAssignment(StatementSyntax statement) => statement is ExpressionStatementSyntax {
    Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: var target },
  } && OwnMember(target) is "AutoScaleDimensions" or "AutoScaleMode"
    ? OwnMember(target)
    : null;

  /// <summary>The member name of <c>this.Name</c> or a bare <c>Name</c>; null for a member of anything else.</summary>
  private static string? OwnMember(ExpressionSyntax expression) => expression switch {
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name.Identifier.ValueText: var name } => name,
    IdentifierNameSyntax { Identifier.ValueText: var name } => name,
    _ => null,
  };

  public override SyntaxNode? VisitGlobalStatement(GlobalStatementSyntax node) {
    // A top-level program has no BlockSyntax around Application.Run.
    var statements = this.Statements(node.Statement).ToList();
    return statements.Count switch {
      0 => node.WithStatement(EmptyStatement().WithTriviaFrom(node.Statement)),
      1 => node.WithStatement(statements[0]),
      _ => node.WithStatement(Block(statements).NormalizeWhitespace().WithTriviaFrom(node.Statement)),
    };
  }

  public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node) {
    // A statement on its own (the body of an if) that a rule turns into several needs a block.
    if (node.Parent is not (BlockSyntax or GlobalStatementSyntax) && this.TranslateStatement(node) is { } translated)
      return translated is [var single]
        ? ParseStatement(single).WithTriviaFrom(node)
        : Block(translated.Select(s => ParseStatement(s))).NormalizeWhitespace().WithTriviaFrom(node);
    if (node.Parent is BlockSyntax or GlobalStatementSyntax || node.Expression is not InvocationExpressionSyntax {
        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Run" } run }
        || this.SourceType(run.Expression) != Forms + ".Application")
      return base.VisitExpressionStatement(node);
    return Block(this.Statements(node)).NormalizeWhitespace().WithTriviaFrom(node);
  }

  private IEnumerable<StatementSyntax> Statements(StatementSyntax statement) {
    if (statement is not ExpressionStatementSyntax expression) {
      yield return (StatementSyntax)this.Visit(statement)!;
      yield break;
    }

    if (this.IsControlStyle(expression) || this.IsDroppedAssignment(expression))
      yield break;

    if (this.GridStatement(expression.Expression) is { } grid) {
      yield return ParseStatement(grid).WithTriviaFrom(statement);
      yield break;
    }

    if (this.ListBindingStatement(expression.Expression) is { } list) {
      foreach (var line in Expand(statement, list))
        yield return line;
      yield break;
    }

    if (expression.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax call } invocation) {
      var method = call.Name.Identifier.ValueText;
      var owner = this.SourceType(call.Expression);
      if (owner == Forms + ".Application" && method is "EnableVisualStyles" or "SetHighDpiMode" or "SetCompatibleTextRenderingDefault"
          || method == "Initialize" && call.Expression.ToString() == "ApplicationConfiguration" && model.GetSymbolInfo(call.Expression).Symbol is null) {
        this.Record(statement, method, "Theme, high DPI and text rendering are supplied by the backend.");
        yield break;
      }
      if (owner == Forms + ".Application" && method == "Run") {
        this.Record(statement, "Application.Run", "Register the Win32, GTK and Cocoa backends before running the form.");
        foreach (var line in Expand(statement, [
          "global::Hawkynt.NativeForms.Backends.BackendRegistry.Register(new global::Hawkynt.NativeForms.Backends.Windows.Win32Backend());",
          "global::Hawkynt.NativeForms.Backends.BackendRegistry.Register(new global::Hawkynt.NativeForms.Backends.Gtk.GtkBackend());",
          "global::Hawkynt.NativeForms.Backends.BackendRegistry.Register(new global::Hawkynt.NativeForms.Backends.MacOS.CocoaBackend());",
          base.VisitExpressionStatement(expression)!.ToString(),
        ]))
          yield return line;
        yield break;
      }

      if (method == "Add" && call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataBindings" } bindings
          && this.Binding(invocation, bindings.Expression) is { } binding) {
        this.Record(statement, "DataBindings.Add", "Use a typed NativeForms binding to the source property.");
        yield return ParseStatement(binding).WithTriviaFrom(statement);
        yield break;
      }

      if (DataBindingsAdd(invocation, model) is var (control, arguments) && this.DataBindingStatement(invocation, control, arguments) is { } added) {
        yield return ParseStatement(added).WithTriviaFrom(statement);
        yield break;
      }

      if (method == "AddRange" && call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Columns" } columns
          && this.Owner(columns.Expression) == "DataGridView" && invocation.ArgumentList.Arguments is [var array]
          && Elements(array.Expression) is { } elements) {
        this.Record(statement, "Columns.AddRange", "Add grid columns in the original order.");
        foreach (var line in Expand(statement, elements.Select(e => $"{columns}.Add({this.Visit(e)});").ToArray()))
          yield return line;
        yield break;
      }
    }

    if (_initializing && expression.Expression is AssignmentExpressionSyntax { Right: ObjectCreationExpressionSyntax creation } assignment) {
      var type = this.SourceType(creation.Type);
      var field = assignment.Left.ToString();
      if (creation.Initializer is null && this.GridKind(creation.Type) is { } kind) {
        this.Record(statement, field, $"Create a {kind} column. It shows its cell of an unbound row; set its selector to read a bound model.");
        foreach (var line in Expand(statement, [
          $"{field} = new global::Hawkynt.NativeForms.DataGridViewColumn(\"\");",
          $"{field}.Kind = global::Hawkynt.NativeForms.DataGridViewColumnKind.{kind};",
        ]))
          yield return line;
        yield break;
      }
      if (type is Forms + ".Timer" or Forms + ".NotifyIcon" or Forms + ".ToolTip" or Forms + ".ContextMenuStrip" or Forms + ".ErrorProvider"
          && creation.ArgumentList?.Arguments is [var container] && DesignValue.LastIdentifier(container.Expression) == "components") {
        this.Record(statement, field, "Add to the form's component container.");
        foreach (var line in Expand(statement, [
          $"{field} = new global::{this.TargetType(type)}();",
          $"{container.Expression}.Add({field});",
        ]))
          yield return line;
        yield break;
      }
    }

    if (this.TranslateStatement(expression) is { } translated) {
      foreach (var line in Expand(statement, translated))
        yield return line;
      yield break;
    }

    var result = (StatementSyntax)this.Visit(statement)!;
    if (_initializing) {
      var item = expression.Expression switch {
        AssignmentExpressionSyntax a => a.Left.ToString(),
        InvocationExpressionSyntax i => i.Expression.ToString(),
        _ => expression.Expression.ToString(),
      };
      this.Record(statement, item, "Carried over to InitializeComponent.", MigrationOutcome.Mapped);
    }
    yield return result;
  }

  private string? Binding(InvocationExpressionSyntax invocation, ExpressionSyntax target) {
    // Only the shapes Bind keeps as they are: no formatting, the default update mode.
    if (invocation.ArgumentList.Arguments is not [var to, var source, var from, ..]
        || invocation.ArgumentList.Arguments.Count > 4
        || invocation.ArgumentList.Arguments.Count == 4 && !invocation.ArgumentList.Arguments[3].Expression.IsKind(SyntaxKind.FalseLiteralExpression)
        || model.GetConstantValue(to.Expression).Value as string is not { } targetProperty
        || model.GetConstantValue(from.Expression).Value as string is not { } path
        || !CodeNames.IsValid(targetProperty) || !CodeNames.IsValid(path)
        || model.GetTypeInfo(source.Expression).Type is not INamedTypeSymbol sourceType
        || sourceType.GetMembers(path).OfType<IPropertySymbol>().FirstOrDefault() is not { GetMethod: not null } property
        || !sourceType.AllInterfaces.Any(t => t.ToDisplayString() == "System.ComponentModel.INotifyPropertyChanged"))
      return null;

    var sourceName = DesignValue.LastIdentifier(source.Expression);
    if (!CodeNames.IsValid(sourceName) || source.Expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }))
      return null;

    var writes = property.SetMethod?.DeclaredAccessibility == Accessibility.Public && targetProperty is "Text" or "Checked" or "SelectedIndex" or "Value";
    var binding = new DesignBinding(target.ToString(), targetProperty, sourceName, path, writes ? BindingMode.TwoWay : BindingMode.OneWay,
      sourceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
    _imports.Add(Components);
    return binding.Render(_ => source.Expression.ToString(), target.ToString());
  }

  private static IEnumerable<StatementSyntax> Expand(StatementSyntax original, string[] replacements) {
    var indent = original.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToFullString();
    for (var i = 0; i < replacements.Length; i++)
      yield return ParseStatement(replacements[i])
        .WithLeadingTrivia(i == 0 ? original.GetLeadingTrivia() : TriviaList(Whitespace(indent)))
        .WithTrailingTrivia(i == replacements.Length - 1 ? original.GetTrailingTrivia() : TriviaList(LineFeed));
  }

  private static IEnumerable<ExpressionSyntax>? Elements(ExpressionSyntax array) => array switch {
    ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
    ImplicitArrayCreationExpressionSyntax a => a.Initializer.Expressions,
    CollectionExpressionSyntax c when c.Elements.All(e => e is ExpressionElementSyntax) => c.Elements.Cast<ExpressionElementSyntax>().Select(e => e.Expression),
    _ => null,
  };

  private static string? ColumnKind(string type) => type switch {
    "DataGridViewTextBoxColumn" or "DataGridViewColumn" => "Text",
    "DataGridViewCheckBoxColumn" => "Check",
    "DataGridViewButtonColumn" => "Button",
    "DataGridViewComboBoxColumn" => "ComboBox",
    "DataGridViewLinkColumn" => "Link",
    "DataGridViewImageColumn" => "Image",
    _ => null,
  };
}
