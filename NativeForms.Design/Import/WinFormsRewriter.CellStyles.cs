using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// DataGridViewCellStyle (#448) is a class in WinForms and a value type in NativeForms. The designer writes a
// style as a local filled member by member and then assigned; that becomes one object initializer, which the
// NativeForms designer reads back as the property's value. `x.DefaultCellStyle.Member = v` would change a
// copy, so it becomes `x.DefaultCellStyle = x.DefaultCellStyle with { Member = v }`.
//
// A WinForms style is one shared object, so changing it through any reference changes it everywhere it was given.
// A local read from a property, or given to properties, writes every change back to them:
// `a.Style = b.Style = s = s with { Member = v }`. Where that cannot be done — the local is assigned again, a target is
// out of reach, the style is a field given to a property, or a parameter the caller's change would have reached — the
// change is reported as needing attention, never left to change a copy unnoticed. `ApplyStyle` changes its style the
// same way (`s = other.InheritFrom(s)`); `Clone()` and the copy constructor are plain copies of a value.
internal sealed partial class WinFormsRewriter {
  private const string CellStyle = Forms + ".DataGridViewCellStyle";

  /// <summary>Where a style local stands for in WinForms: the properties it was read from or given to, so far.</summary>
  private sealed class StyleShares {
    public List<(string Text, ExpressionSyntax Original)> Targets { get; } = [];
    public bool Unreachable { get; set; }
    public bool Reassigned { get; set; }
  }

  private Dictionary<ISymbol, StyleShares>? _styleShares;
  private Dictionary<ISymbol, bool>? _sharedStyleFields;

  private StyleShares SharesOf(ISymbol local) => (_styleShares ??= new(SymbolEqualityComparer.Default)).TryGetValue(local, out var shares)
      ? shares : _styleShares[local] = new();

  private bool IsCellStyle(ExpressionSyntax expression) => model.GetTypeInfo(expression).Type?.ToDisplayString() == CellStyle;

  public override SyntaxNode? VisitVariableDeclarator(VariableDeclaratorSyntax node) {
    var visited = (VariableDeclaratorSyntax)base.VisitVariableDeclarator(node)!;
    if (model.GetDeclaredSymbol(node) is not ILocalSymbol { Type: var type } local || type.ToDisplayString() != CellStyle)
      return visited;

    if (node.Initializer?.Value is { } read && visited.Initializer?.Value is { } converted && model.GetSymbolInfo(read).Symbol is IPropertySymbol or IFieldSymbol) {
      var shares = this.SharesOf(local);
      if (IsRereadable(read))
        shares.Targets.Add((converted.ToString().Trim(), read));
      else
        shares.Unreachable = true;
    }

    if (this.IsReassigned(local, node))
      this.SharesOf(local).Reassigned = true;
    return visited;
  }

  /// <summary>A style local given to a property: a later change through the local reaches it in WinForms.</summary>
  private void NoteStyleShare(AssignmentExpressionSyntax node, AssignmentExpressionSyntax visited) {
    if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression) || UnParenthesized(node.Right) is not IdentifierNameSyntax given
        || model.GetSymbolInfo(given).Symbol is not ILocalSymbol local || local.Type.ToDisplayString() != CellStyle
        || model.GetSymbolInfo(node.Left).Symbol is not (IPropertySymbol or IFieldSymbol) || !this.IsCellStyle(node.Left))
      return;

    var shares = this.SharesOf(local);
    if (IsRereadable(node.Left))
      shares.Targets.Add((visited.Left.ToString().Trim(), node.Left));
    else
      shares.Unreachable = true;
  }

  private static ExpressionSyntax UnParenthesized(ExpressionSyntax expression)
      => expression is ParenthesizedExpressionSyntax parenthesized ? UnParenthesized(parenthesized.Expression) : expression;

  /// <summary>Whether reading an expression again reads the same thing: names, member and element accesses with plain
  /// arguments, nothing that calls or creates.</summary>
  private static bool IsRereadable(ExpressionSyntax expression) => expression switch {
    IdentifierNameSyntax or ThisExpressionSyntax or LiteralExpressionSyntax => true,
    MemberAccessExpressionSyntax access => IsRereadable(access.Expression),
    ElementAccessExpressionSyntax element => IsRereadable(element.Expression) && element.ArgumentList.Arguments.All(a => IsRereadable(a.Expression)),
    ParenthesizedExpressionSyntax parenthesized => IsRereadable(parenthesized.Expression),
    _ => false,
  };

  /// <summary>Whether every local and parameter an expression names is in scope at <paramref name="site"/> and holds
  /// there what it held at the expression: declared around the site and never assigned again.</summary>
  private bool IsReachableAt(ExpressionSyntax expression, SyntaxNode site) {
    foreach (var name in expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()) {
      switch (model.GetSymbolInfo(name).Symbol) {
        case ILocalSymbol local when local.DeclaringSyntaxReferences is [var loop] && loop.GetSyntax() is ForEachStatementSyntax each:
          if (!each.Statement.Span.Contains(site.Span))
            return false;
          break;
        case ILocalSymbol local:
          if (local.DeclaringSyntaxReferences is not [var declared] || declared.GetSyntax() is not VariableDeclaratorSyntax declarator
              || declarator.Ancestors().FirstOrDefault(a => a is BlockSyntax or SwitchSectionSyntax) is not { } scope || !scope.Span.Contains(site.Span)
              || this.IsReassigned(local, declarator))
            return false;
          break;
        case IParameterSymbol parameter:
          if (parameter.ContainingSymbol.DeclaringSyntaxReferences is not [var method] || !method.Span.Contains(site.Span))
            return false;
          break;
      }
    }

    return true;
  }

  /// <summary>Whether a local is assigned anywhere after its declaration, so it may stop holding what it was read from.</summary>
  private bool IsReassigned(ILocalSymbol local, VariableDeclaratorSyntax declarator) {
    var scope = declarator.Ancestors().FirstOrDefault(a => a is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);
    if (scope is null)
      return declarator.Parent?.Parent is not ForEachStatementSyntax;

    foreach (var name in scope.DescendantNodes().OfType<IdentifierNameSyntax>()) {
      if (name.Identifier.ValueText != local.Name || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, local))
        continue;
      if (name.Parent is AssignmentExpressionSyntax assignment && assignment.Left == name)
        return true;
      if (name.Parent is ArgumentSyntax { RefKindKeyword.RawKind: not 0 })
        return true;
    }

    return false;
  }

  /// <summary>Whether a style field is given to a property, or read from one, anywhere in the project: then a change
  /// through the field would reach that property in WinForms, at a time no rewrite can tell.</summary>
  private bool IsSharedStyleField(IFieldSymbol field) {
    if ((_sharedStyleFields ??= new(SymbolEqualityComparer.Default)).TryGetValue(field, out var shared))
      return shared;

    shared = false;
    foreach (var tree in model.Compilation.SyntaxTrees) {
      var treeModel = tree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(tree);
      foreach (var assignment in tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>()) {
        if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
          continue;
        var (left, right) = (treeModel.GetSymbolInfo(assignment.Left).Symbol, treeModel.GetSymbolInfo(UnParenthesized(assignment.Right)).Symbol);
        if ((SymbolEqualityComparer.Default.Equals(right, field) && left is IPropertySymbol)
            || (SymbolEqualityComparer.Default.Equals(left, field) && right is IPropertySymbol)) {
          shared = true;
          break;
        }
      }

      if (shared)
        break;
    }

    foreach (var declarator in field.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<VariableDeclaratorSyntax>())
      if (declarator.Initializer?.Value is { } initial && declarator.SyntaxTree == model.SyntaxTree && model.GetSymbolInfo(initial).Symbol is IPropertySymbol)
        shared = true;

    return _sharedStyleFields[field] = shared;
  }

  /// <summary>The WinForms designer's default colours per style slot; the theme supplies them in NativeForms.</summary>
  private static string? DefaultSystemColor(string slot, string member) => (slot, member) switch {
    ("DefaultCellStyle", "BackColor") => "Window",
    ("DefaultCellStyle", "ForeColor") => "ControlText",
    ("ColumnHeadersDefaultCellStyle" or "RowHeadersDefaultCellStyle", "BackColor") => "Control",
    ("ColumnHeadersDefaultCellStyle" or "RowHeadersDefaultCellStyle", "ForeColor") => "WindowText",
    (_, "SelectionBackColor") => "Highlight",
    (_, "SelectionForeColor") => "HighlightText",
    _ => null,
  };

  private sealed class StyleLocal(LocalDeclarationStatementSyntax declaration) {
    public LocalDeclarationStatementSyntax Declaration { get; } = declaration;
    public List<(StatementSyntax Statement, string Member, ExpressionSyntax Value)> Members { get; } = [];
    public ExpressionStatementSyntax? Use { get; set; }
    public bool Spoiled { get; set; }
  }

  /// <summary>
  /// Finds the cell-style locals of a block that are filled and then assigned exactly once, and plans their
  /// statements: the declaration and member assignments go (<see langword="null"/>), the assignment becomes the
  /// object initializer. A local used any other way keeps its code, which still compiles: the struct is copied
  /// at the assignment, after its members were set.
  /// </summary>
  private Dictionary<StatementSyntax, string?>? PlanCellStyles(SyntaxList<StatementSyntax> statements) {
    Dictionary<string, StyleLocal>? locals = null;
    foreach (var statement in statements) {
      if (statement is LocalDeclarationStatementSyntax { Declaration: { Variables: [{ Initializer.Value: ObjectCreationExpressionSyntax creation } variable] } declaration } local
          && this.SourceType(declaration.Type is IdentifierNameSyntax { IsVar: true } ? creation.Type : declaration.Type) == CellStyle
          && this.SourceType(creation.Type) == CellStyle && creation.ArgumentList?.Arguments.Count is null or 0) {
        var entry = new StyleLocal(local);
        if (creation.Initializer is { } initializer)
          foreach (var part in initializer.Expressions) {
            if (part is AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } set)
              entry.Members.Add((local, name.Identifier.ValueText, set.Right));
            else
              entry.Spoiled = true;
          }

        (locals ??= new(StringComparer.Ordinal))[variable.Identifier.ValueText] = entry;
        continue;
      }

      if (locals is null)
        continue;

      if (statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment } expression) {
        if (assignment.Left is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax owner, Name: IdentifierNameSyntax member }
            && locals.TryGetValue(owner.Identifier.ValueText, out var filled) && filled.Use is null
            && !assignment.Right.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(i => locals.ContainsKey(i.Identifier.ValueText))) {
          filled.Members.Add((statement, member.Identifier.ValueText, assignment.Right));
          continue;
        }

        if (assignment.Right is IdentifierNameSyntax used && locals.TryGetValue(used.Identifier.ValueText, out var assigned)
            && assignment.Left is MemberAccessExpressionSyntax && assigned.Use is null
            && !assignment.Left.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(i => locals.ContainsKey(i.Identifier.ValueText))) {
          assigned.Use = expression;
          continue;
        }
      }

      foreach (var identifier in statement.DescendantNodes().OfType<IdentifierNameSyntax>())
        if (locals.TryGetValue(identifier.Identifier.ValueText, out var mentioned))
          mentioned.Spoiled = true;
    }

    if (locals is null)
      return null;

    Dictionary<StatementSyntax, string?>? plan = null;
    foreach (var local in locals.Values) {
      if (local.Spoiled || local.Use is not { Expression: AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax slot } use } statement)
        continue;

      plan ??= [];
      plan[local.Declaration] = null;
      var initializers = new List<string>();
      var kept = new List<string>();
      foreach (var (memberStatement, member, value) in local.Members) {
        if (memberStatement != local.Declaration)
          plan[memberStatement] = null;

        var map = Mapping.FindProperty(CellStyle, member);
        if (map is { Kind: WinFormsMemberKind.Unsupported }) {
          kept.Add(memberStatement == local.Declaration
            ? $"{local.Declaration.Declaration.Variables[0].Identifier.ValueText}.{member} = {value};"
            : memberStatement.ToString().Trim());
          this.Record(memberStatement, $"DataGridViewCellStyle.{member}", $"{map.Note} Original kept under #if {WinFormsFallbacks.OriginalSymbol}.", MigrationOutcome.Fallback);
          continue;
        }

        if (map is not { IsMapped: true, Target: { } target }) {
          if (map is { Kind: WinFormsMemberKind.Drop })
            this.Record(memberStatement, $"DataGridViewCellStyle.{member}", "Dropped: " + map.Note);
          continue;
        }

        if (DefaultSystemColor(slot.Name.Identifier.ValueText, member) is { } systemColor
            && value is MemberAccessExpressionSyntax color && color.Name.Identifier.ValueText == systemColor
            && DesignValue.LastIdentifier(color.Expression) == "SystemColors") {
          this.Record(memberStatement, $"{slot.Name.Identifier.ValueText}.{member}", "WinForms' default colour for this style; the NativeForms theme supplies it.");
          continue;
        }

        initializers.Add($"{target} = {((ExpressionSyntax)this.Visit(value)!).ToString().Trim()}");
      }

      _imports.Add(Toolkit);
      var body = initializers.Count == 0 ? "()" : " { " + string.Join(", ", initializers) + " }";
      var replacement = $"{((ExpressionSyntax)this.Visit(use.Left)!).ToString().Trim()} = new DataGridViewCellStyle{body};";
      if (kept.Count > 0)
        replacement = $"#if {WinFormsFallbacks.OriginalSymbol}\n{string.Join("\n", kept)}\n#endif\n{replacement}";
      plan[statement] = replacement;
      this.Record(statement, slot.ToString(), "Build the style as one object initializer; NativeForms cell styles are values.");
    }

    return plan;
  }

  /// <summary>
  /// <c>x.DefaultCellStyle.BackColor = v</c> → <c>x.DefaultCellStyle = x.DefaultCellStyle with { BackColor = v }</c>,
  /// for a style read from a property (a copy in NativeForms); through a local, the change is written back to where the
  /// local stands for (see the file comment).
  /// </summary>
  private ExpressionSyntax? CellStyleMemberAssignment(AssignmentExpressionSyntax node, AssignmentExpressionSyntax visited) {
    this.NoteStyleShare(node, visited);
    if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression) || node.Left is not MemberAccessExpressionSyntax { Expression: var holder } access
        || visited.Left is not MemberAccessExpressionSyntax { Expression: var target, Name: var name }
        || !this.IsCellStyle(holder)
        || Mapping.FindProperty(CellStyle, access.Name.Identifier.ValueText) is not { IsMapped: true })
      return null;

    var holderText = target.ToString().Trim();
    return this.ChangeCellStyle(node, holder, holderText, $"{holderText} with {{ {name.Identifier.ValueText} = {visited.Right.ToString().Trim()} }}",
        inPlace: null);
  }

  /// <summary>A style's <c>ApplyStyle</c> or <c>Clone</c>, which the rules here translate rather than the table's.</summary>
  private bool IsCellStyleCall(ExpressionSyntax expression)
      => expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ApplyStyle" or "Clone", Expression: var holder } }
         && this.IsCellStyle(holder);

  /// <summary><c>a.ApplyStyle(b)</c>: <paramref name="node"/>'s style takes every member <c>b</c> sets, as
  /// <c>a = b.InheritFrom(a)</c>, written back like a member change.</summary>
  private ExpressionSyntax? ApplyCellStyle(InvocationExpressionSyntax node) {
    if (node.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ApplyStyle", Expression: var holder }
        || node.ArgumentList.Arguments is not [var applied] || !this.IsCellStyle(holder) || !this.IsCellStyle(applied.Expression))
      return null;

    var holderText = ((ExpressionSyntax)this.Visit(holder)!).ToString().Trim();
    var appliedText = ((ExpressionSyntax)this.Visit(applied.Expression)!).ToString().Trim();
    var changed = $"({appliedText}).InheritFrom({holderText})";
    return this.ChangeCellStyle(node, holder, holderText, changed, inPlace: $"{holderText} = {changed}") ?? ParseExpression($"{holderText} = {changed}").WithTriviaFrom(node);
  }

  /// <summary><c>s.Clone()</c> and <c>new DataGridViewCellStyle(s)</c> copy a style: a value is copied by reading it.</summary>
  private ExpressionSyntax? CopiedCellStyle(InvocationExpressionSyntax node) {
    if (node.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Clone", Expression: var copied }
        || node.ArgumentList.Arguments.Count != 0 || !this.IsCellStyle(copied))
      return null;

    this.Record(node, node.ToString(), "Read the style: NativeForms cell styles are values, so reading one copies it.");
    return ParseExpression($"({((ExpressionSyntax)this.Visit(copied)!).ToString().Trim()})").WithTriviaFrom(node);
  }

  private ExpressionSyntax? CopiedCellStyle(ObjectCreationExpressionSyntax node, ObjectCreationExpressionSyntax visited) {
    if (this.SourceType(node.Type) != CellStyle || node.ArgumentList?.Arguments is not [var copied] || !this.IsCellStyle(copied.Expression))
      return null;

    this.Record(node, node.Type + "(…)", "Copy the style by value: NativeForms cell styles are values.");
    var source = visited.ArgumentList!.Arguments[0].Expression.ToString().Trim();
    return ParseExpression(visited.Initializer is { } initializer ? $"({source}) with {initializer}" : $"({source})").WithTriviaFrom(node);
  }

  /// <summary>
  /// Writes a changed style (<paramref name="changed"/>, computed from <paramref name="holder"/>) back to everything the
  /// holder stands for in WinForms, or reports why it cannot. Returns the rewritten expression, or <see langword="null"/>
  /// to keep the visited one (an in-place change of a value that is all there is).
  /// </summary>
  private ExpressionSyntax? ChangeCellStyle(ExpressionSyntax node, ExpressionSyntax holder, string holderText, string changed, string? inPlace) {
    const string Copy = "NativeForms cell styles are values";
    var item = node is AssignmentExpressionSyntax assignment ? assignment.Left.ToString() : node.ToString();
    switch (model.GetSymbolInfo(holder).Symbol) {
      case IPropertySymbol:
        this.Record(node, item, $"Assign a changed copy: {Copy}.");
        return ParseExpression($"{holderText} = {changed}").WithTriviaFrom(node);

      case ILocalSymbol local: {
          if (_styleShares?.TryGetValue(local, out var shares) != true || shares!.Targets.Count == 0 && !shares.Unreachable)
            return null; // a style of its own, made here: changing the local is all WinForms did too

          if (shares.Unreachable || shares.Reassigned || node.Parent is not ExpressionStatementSyntax
              || shares.Targets.Any(t => !this.IsReachableAt(t.Original, node))) {
            this.Record(node, item, $"Changes a copy: {Copy}, and this local cannot be written back to the style it was read from or given to. Assign the changed style to the grid, the column, the row or the cell.", MigrationOutcome.NeedsAttention);
            return null;
          }

          var chain = string.Concat(shares.Targets.Select(t => t.Text + " = ").Distinct(StringComparer.Ordinal));
          this.Record(node, item, $"Write the changed copy back to where the style was read from or given to: {Copy}.");
          return ParseExpression($"{chain}{holderText} = {changed}").WithTriviaFrom(node);
        }

      case IFieldSymbol field when this.IsSharedStyleField(field):
        this.Record(node, item, $"Changes the field's own copy: {Copy}, so the change no longer reaches the property this field was given to or read from. Assign the changed style there.", MigrationOutcome.NeedsAttention);
        return null;

      case IParameterSymbol { RefKind: RefKind.None }:
        this.Record(node, item, $"Changes the method's own copy: {Copy}, so the caller's style no longer changes. Return the changed style, or pass it by ref.", MigrationOutcome.NeedsAttention);
        return null;

      default:
        return null;
    }
  }
}
