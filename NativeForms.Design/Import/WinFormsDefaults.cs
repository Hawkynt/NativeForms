using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Writes out the WinForms defaults the toolkit does not share (#546). The WinForms designer never writes a
/// value equal to its default, so a <c>MenuStrip</c> docked at the top has no <c>Dock</c> line; NativeForms
/// starts strips undocked, and the imported form would change. For every control <c>InitializeComponent</c>
/// creates, each <see cref="WinFormsMemberMap.WinFormsDefault"/> of its type that the method does not assign is
/// added as a WinForms statement at the top of the control's block, before the mapping and the fallbacks run,
/// so it converts like the designer had written it. The designer then shows it as a set value.
/// </summary>
internal static class WinFormsDefaults {
  private const string Forms = "System.Windows.Forms.";

  private sealed record Created(string Field, bool ViaThis, WinFormsTypeMap Type, StatementSyntax Statement);

  /// <summary>The designer file with the WinForms defaults written out; the text itself when there are none.</summary>
  /// <param name="designerFile">The designer file's name, for the report.</param>
  /// <param name="designer">The designer file's WinForms text.</param>
  /// <param name="mapping">The table.</param>
  /// <param name="report">The report each written-out default is added to.</param>
  /// <param name="rootType">The WinForms type the designed class derives from directly (<c>Form</c>, <c>UserControl</c>), or
  /// <see langword="null"/> for one that derives from another designed class: its own defaults are the base class's to write.</param>
  public static string Apply(string designerFile, string designer, WinFormsMapping mapping, MigrationReport report, string? rootType = null) {
    var root = CSharpSyntaxTree.ParseText(designer).GetCompilationUnitRoot();
    if (root.DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault(m => m.Identifier.ValueText == "InitializeComponent" && m.Body is not null)
        is not { Body: { } body, Parent: TypeDeclarationSyntax owner })
      return designer;

    var fields = owner.Members.OfType<FieldDeclarationSyntax>().SelectMany(f => f.Declaration.Variables).Select(v => v.Identifier.ValueText).ToHashSet(StringComparer.Ordinal);
    var importsForms = root.Usings.Any(u => u.Alias is null && u.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) == Forms[..^1]);
    var created = new List<Created>();
    var assigned = new HashSet<(string Field, string Member)>();
    var anchors = new Dictionary<string, StatementSyntax>(StringComparer.Ordinal);
    // The designed class itself, under the empty field name: its block is the one of this.Member assignments.
    // Its defaults go before the first of them; a class that assigns none of its own has no block to write them to.
    if (rootType is not null && mapping.FindType(Forms + rootType) is { IsSupported: true } designed && designed.Source == Forms + rootType
        && body.Statements.Any(statement => IsRootAssignment(statement, fields)))
      created.Add(new("", true, designed, body.Statements[0]));
    foreach (var statement in body.Statements) {
      if (IsRootAssignment(statement, fields) && statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax own } rootAssignment }) {
        if (rootAssignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
          assigned.Add(("", own.Name.Identifier.ValueText));
        anchors.TryAdd("", statement);
        continue;
      }

      switch ((statement as ExpressionStatementSyntax)?.Expression) {
        case AssignmentExpressionSyntax { Left: var left, Right: ObjectCreationExpressionSyntax creation } a
            when a.IsKind(SyntaxKind.SimpleAssignmentExpression) && Field(left, fields) is { } field:
          if (TypeOf(creation.Type, mapping, importsForms) is { } type)
            created.Add(new(field, left is MemberAccessExpressionSyntax, type, statement));
          break;
        case AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax target } a when Field(target.Expression, fields) is { } field:
          if (a.IsKind(SyntaxKind.SimpleAssignmentExpression))
            assigned.Add((field, target.Name.Identifier.ValueText));
          anchors.TryAdd(field, statement);
          break;
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax collection } }
            when Field(collection.Expression, fields) is { } field:
          anchors.TryAdd(field, statement);
          break;
        // A localizable form sets the control's values from its resources: they must come after the default.
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ApplyResources" }, ArgumentList.Arguments: [var target, ..] }
            when Field(target.Expression, fields) is { } field:
          anchors.TryAdd(field, statement);
          break;
      }
    }

    var text = SourceText.From(designer);
    var newLine = designer.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var inserts = new List<(int At, string Statement, string Item, string Value)>();
    foreach (var control in created) {
      var anchor = anchors.GetValueOrDefault(control.Field) ?? control.Statement;
      var start = text.Lines.GetLineFromPosition(anchor.SpanStart).Start;
      var indent = text.ToString(TextSpan.FromBounds(start, anchor.SpanStart));
      var at = anchor == control.Statement ? text.Lines.GetLineFromPosition(anchor.Span.End).EndIncludingLineBreak : start;
      foreach (var member in mapping.DefaultsThatDiffer(control.Type.Source)) {
        if (assigned.Contains((control.Field, member.Source))
            || member.WinFormsDefaultWhen.Count > 0 && !member.WinFormsDefaultWhen.Any(w => assigned.Contains((control.Field, w))))
          continue;

        var item = control.Field.Length == 0 ? $"this.{member.Source}" : $"{(control.ViaThis ? "this." : "")}{control.Field}.{member.Source}";
        inserts.Add((at, $"{indent}{item} = {member.WinFormsDefault};{newLine}", item, member.WinFormsDefault!));
      }
    }
    if (inserts.Count == 0)
      return designer;

    // Stable, so the statements of one control stay in table order; the report names each at its new line.
    var ordered = inserts.OrderBy(static i => i.At).ToList();
    for (var i = 0; i < ordered.Count; ++i)
      report.Add(new(designerFile, text.Lines.GetLineFromPosition(ordered[i].At).LineNumber + i + 1,
        ordered[i].Item, MigrationOutcome.Adjusted,
        $"WinForms' default {ordered[i].Value} written out: the WinForms designer leaves it out, and NativeForms starts with another value."));

    return text.WithChanges(ordered.GroupBy(static i => i.At).Select(g => new TextChange(new(g.Key, 0), string.Concat(g.Select(static i => i.Statement))))).ToString();
  }

  /// <summary>Whether <paramref name="statement"/> assigns a member of the designed class itself (<c>this.Text = …</c>), not one of a field.</summary>
  private static bool IsRootAssignment(StatementSyntax statement, HashSet<string> fields)
      => statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax name } } }
          && !fields.Contains(name.Identifier.ValueText);

  /// <summary>The designer field a receiver names (<c>this.menu</c> or <c>menu</c>), or <see langword="null"/>.</summary>
  private static string? Field(ExpressionSyntax expression, HashSet<string> fields) => expression switch {
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax name } when fields.Contains(name.Identifier.ValueText) => name.Identifier.ValueText,
    IdentifierNameSyntax name when fields.Contains(name.Identifier.ValueText) => name.Identifier.ValueText,
    _ => null,
  };

  /// <summary>The WinForms type a creation names, fully qualified or through <c>using System.Windows.Forms</c>, or a fully
  /// qualified type of a mapped control suite; a user's own type is not one.</summary>
  private static WinFormsTypeMap? TypeOf(TypeSyntax type, WinFormsMapping mapping, bool importsForms) {
    var name = type.ToString().Replace("global::", "", StringComparison.Ordinal);
    var full = name.Contains('.', StringComparison.Ordinal) ? name : importsForms ? Forms + name : null;
    return full is null ? null : mapping.FindType(full) is { IsSupported: true } found && found.Source == full ? found : null;
  }
}
