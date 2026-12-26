using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// DataGridViewCellStyle (#448) is a class in WinForms and a value type in NativeForms. The designer writes a
// style as a local filled member by member and then assigned; that becomes one object initializer, which the
// NativeForms designer reads back as the property's value. `x.DefaultCellStyle.Member = v` would change a
// copy, so it becomes `x.DefaultCellStyle = x.DefaultCellStyle with { Member = v }`. A local that holds a style read
// from a property is the very object in WinForms, a copy in NativeForms: `s.Member = v` writes the changed copy back,
// `x.Style = s = s with { Member = v }`.
internal sealed partial class WinFormsRewriter {
  private const string CellStyle = Forms + ".DataGridViewCellStyle";

  // The style locals read from a property, with the converted expression they were read from.
  private Dictionary<ILocalSymbol, string>? _styleAliases;

  // The style locals read from a property that cannot be written back: read through a call, or assigned again.
  private HashSet<ILocalSymbol>? _styleCopies;

  public override SyntaxNode? VisitVariableDeclarator(VariableDeclaratorSyntax node) {
    var visited = (VariableDeclaratorSyntax)base.VisitVariableDeclarator(node)!;
    if (node.Initializer?.Value is { } read && visited.Initializer?.Value is { } converted
        && model.GetDeclaredSymbol(node) is ILocalSymbol { Type: var type } local && type.ToDisplayString() == CellStyle
        && model.GetSymbolInfo(read).Symbol is IPropertySymbol) {
      if (IsRereadable(read) && !this.IsReassigned(local, node))
        (_styleAliases ??= new(SymbolEqualityComparer.Default))[local] = converted.ToString().Trim();
      else
        (_styleCopies ??= new(SymbolEqualityComparer.Default)).Add(local);
    }

    return visited;
  }

  /// <summary>Whether reading an expression again reads the same thing: names, member and element accesses with plain
  /// arguments, nothing that calls or creates.</summary>
  private static bool IsRereadable(ExpressionSyntax expression) => expression switch {
    IdentifierNameSyntax or ThisExpressionSyntax or LiteralExpressionSyntax => true,
    MemberAccessExpressionSyntax access => IsRereadable(access.Expression),
    ElementAccessExpressionSyntax element => IsRereadable(element.Expression) && element.ArgumentList.Arguments.All(a => IsRereadable(a.Expression)),
    ParenthesizedExpressionSyntax parenthesized => IsRereadable(parenthesized.Expression),
    _ => false,
  };

  /// <summary>Whether a local is assigned anywhere after its declaration, so it may stop holding what it was read from.</summary>
  private bool IsReassigned(ILocalSymbol local, VariableDeclaratorSyntax declarator) {
    var scope = declarator.Ancestors().FirstOrDefault(a => a is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);
    if (scope is null)
      return true;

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
  /// for a style read from a property (a copy in NativeForms); a local or a field is changed in place as before.
  /// </summary>
  private ExpressionSyntax? CellStyleMemberAssignment(AssignmentExpressionSyntax node, AssignmentExpressionSyntax visited) {
    if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression) || node.Left is not MemberAccessExpressionSyntax { Expression: var holder } access
        || visited.Left is not MemberAccessExpressionSyntax { Expression: var target, Name: var name }
        || model.GetTypeInfo(holder).Type?.ToDisplayString() != CellStyle
        || Mapping.FindProperty(CellStyle, access.Name.Identifier.ValueText) is not { IsMapped: true })
      return null;

    if (model.GetSymbolInfo(holder).Symbol is ILocalSymbol local) {
      if (_styleAliases?.TryGetValue(local, out var source) != true || node.Parent is not ExpressionStatementSyntax) {
        if (_styleCopies?.Contains(local) == true)
          this.Record(node, node.Left.ToString(), "Changes a copy: NativeForms cell styles are values, and this local cannot be written back to the style it was read from. Assign the changed style to the grid, the column, the row or the cell.", MigrationOutcome.NeedsAttention);
        return null;
      }

      this.Record(node, node.Left.ToString(), "Write the changed copy back: the local holds a copy of the style it was read from, as NativeForms cell styles are values.");
      var aliasText = target.ToString().Trim();
      return ParseExpression($"{source} = {aliasText} = {aliasText} with {{ {name.Identifier.ValueText} = {visited.Right.ToString().Trim()} }}").WithTriviaFrom(node);
    }

    if (model.GetSymbolInfo(holder).Symbol is not IPropertySymbol)
      return null;

    this.Record(node, node.Left.ToString(), "Assign a changed copy: NativeForms cell styles are values.");
    var holderText = target.ToString().Trim();
    return ParseExpression($"{holderText} = {holderText} with {{ {name.Identifier.ValueText} = {visited.Right.ToString().Trim()} }}").WithTriviaFrom(node);
  }
}
