using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>Arguments passed <c>ByRef</c> that C# cannot pass by reference, and <c>For Each</c> variables that change.</summary>
internal static partial class VbSemanticRepair {
  private sealed partial class Fixer {
    private HashSet<string>? _names;

    /// <summary>
    /// A property, or a variable of another type, passed <c>ByRef</c>: Visual Basic passes a copy and writes it back after
    /// the call. The copy is a local around the statement of the call; inside a larger expression, where it is written
    /// back before the expression goes on, <c>(text = box.Text, F(ref text), box.Text = text).Item2</c>.
    /// </summary>
    /// <returns>Whether the argument was rewritten, or must stay as it is because a copy would lose what is written to it.</returns>
    private bool CopyBack(ArgumentSyntax argument) {
      if (argument.RefKindKeyword.RawKind == 0 || !this.IsWritable(Place(argument.Expression)))
        return false;
      if (argument.Ancestors().OfType<InvocationExpressionSyntax>().FirstOrDefault(i => i.ArgumentList == argument.Parent) is not { } call
          || argument.FirstAncestorOrSelf<StatementSyntax>(s => s.Parent is BlockSyntax or SwitchSectionSyntax or LabeledStatementSyntax) is not { } statement)
        return true;
      var direct = statement switch {
        ExpressionStatementSyntax { Expression: var expression } when expression == call => true,
        ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: IdentifierNameSyntax target, Right: var value } } when value == call
          => !call.ArgumentList.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => i.Identifier.ValueText == target.Identifier.ValueText),
        LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: var value }] } when value == call => true,
        _ => false,
      };
      if (this.Overlaps(direct ? statement.Span : new(statement.SpanStart, 0)) || !direct && (this.Overlaps(call.Span) || model.GetTypeInfo(call, token).Type is null or { SpecialType: SpecialType.System_Void }))
        return true;

      var copies = new List<(ExpressionSyntax Argument, string Name, string Declaration, string? Copy, string Back)>();
      foreach (var other in call.ArgumentList.Arguments) {
        if (other.RefKindKeyword.RawKind == 0)
          continue;
        var place = Place(other.Expression);
        if (!this.IsWritable(place) || model.GetTypeInfo(place, token).Type is not { } type || type is IErrorTypeSymbol || this.ParameterOf(other)?.Type is not { } declared || declared is IErrorTypeSymbol)
          continue;
        if (declared is ITypeParameterSymbol)
          declared = type;
        var same = SymbolEqualityComparer.Default.Equals(type, declared);
        if (same && place == other.Expression && !this.IsProperty(place))
          continue;
        var name = this.NewName(place);
        if (this.Implicitly(place, type, declared) is not { } copy || this.Implicitly(SyntaxFactory.IdentifierName(name), declared, type) is not { } back)
          return true;
        var received = other.RefKindKeyword.IsKind(SyntaxKind.OutKeyword);
        copies.Add((other.Expression, name, (same && direct && !received ? "var" : declared.ToMinimalDisplayString(model, statement.SpanStart)) + " " + name, received ? null : copy, place + " = " + back));
      }
      if (copies.Count == 0)
        return true;

      // The Visual Basic compiler writes the values back from the last argument to the first.
      var backs = copies.AsEnumerable().Reverse().Select(c => c.Back).ToList();
      var line = this.LineBefore(statement);
      if (direct)
        this.Replace(statement.Span, string.Concat(copies.Select(c => c.Declaration + (c.Copy is null ? "" : " = " + c.Copy) + ";" + line)) + Spliced(statement) + string.Concat(backs.Select(b => line + b + ";")));
      else {
        List<string> parts = [.. copies.Where(c => c.Copy is not null).Select(c => c.Name + " = " + c.Copy), Spliced(call), .. backs];
        this.Replace(call, "(" + string.Join(", ", parts) + ").Item" + (1 + copies.Count(c => c.Copy is not null)));
        _changes.Add(new(new(statement.SpanStart, 0), string.Concat(copies.Select(c => c.Declaration + ";" + line))));
      }
      return true;

      string Spliced(SyntaxNode node) {
        var source = node.ToString();
        foreach (var copy in Enumerable.Reverse(copies))
          source = source[..(copy.Argument.SpanStart - node.SpanStart)] + copy.Name + source[(copy.Argument.Span.End - node.SpanStart)..];
        return source;
      }
    }

    private bool IsProperty(ExpressionSyntax place) => model.GetSymbolInfo(place, token) is var info && (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is IPropertySymbol;

    /// <summary>The line break and indentation before a statement.</summary>
    private string LineBefore(SyntaxNode statement) {
      var source = tree.GetText(token);
      var line = source.Lines.GetLineFromPosition(statement.SpanStart);
      var text = line.ToString();
      return (source.ToString().Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n") + text[..(text.Length - text.TrimStart().Length)];
    }

    /// <summary>A value as a type that takes it: as it is, or converted as Visual Basic converts it; null if it does not.</summary>
    private string? Implicitly(ExpressionSyntax value, ITypeSymbol from, ITypeSymbol to)
      => model.Compilation.ClassifyConversion(from, to).IsImplicit ? value.ToString() : this.Convert(value, from, to);

    /// <summary>A name for a copy of a place, after its last part, that nothing in the file has yet.</summary>
    private string NewName(ExpressionSyntax place) {
      _names ??= _root.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
      var last = place switch {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        _ => "item",
      };
      last = char.ToLowerInvariant(last[0]) + last[1..];
      if (last[0] == '_' && last.Length > 1)
        last = last[1..];
      if (SyntaxFacts.GetKeywordKind(last) != SyntaxKind.None || !SyntaxFacts.IsValidIdentifier(last))
        last = "copy";
      var name = last;
      for (var i = 1; !_names.Add(name); ++i)
        name = last + "Copy" + (i == 1 ? "" : i);
      return name;
    }

    /// <summary>The variable or property under the conversions the converter wrote around an argument.</summary>
    private static ExpressionSyntax Place(ExpressionSyntax argument) {
      var value = argument;
      while (true)
        switch (value) {
          case ParenthesizedExpressionSyntax inner:
            value = inner.Expression;
            break;
          case CastExpressionSyntax cast:
            value = cast.Expression;
            break;
          case InvocationExpressionSyntax { ArgumentList.Arguments: [var only] } call when call.Expression.ToString() is var name && (name.StartsWith("Conversions.", StringComparison.Ordinal) || name.EndsWith("Math.Round", StringComparison.Ordinal)):
            value = only.Expression;
            break;
          default:
            return value;
        }
    }

    private bool IsWritable(ExpressionSyntax place) => model.GetSymbolInfo(place, token) is var info && (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) switch {
      IFieldSymbol field => !field.IsConst && !field.IsReadOnly,
      ILocalSymbol local => !local.IsConst && !local.IsForEach && !local.IsUsing,
      IPropertySymbol property => property.SetMethod is { IsInitOnly: false },
      IParameterSymbol parameter => !parameter.IsThis,
      _ => place is ElementAccessExpressionSyntax,
    };

    /// <summary>
    /// A <c>For Each</c> variable that the loop assigns or passes <c>ByRef</c>: in Visual Basic a variable like any other,
    /// in C# read-only, so the loop gets its own variable and copies it.
    /// </summary>
    private bool LoopVariable(SyntaxNode node) {
      var local = node.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Select(i => model.GetSymbolInfo(i, token)).Select(i => i.Symbol ?? i.CandidateSymbols.FirstOrDefault()).OfType<ILocalSymbol>().FirstOrDefault(l => l.IsForEach);
      if (local is null || local.DeclaringSyntaxReferences is not [var reference]
          || reference.GetSyntax(token) is not ForEachStatementSyntax { Statement: BlockSyntax block } loop)
        return false;
      var at = new TextSpan(block.OpenBraceToken.Span.End, 0);
      if (this.Overlaps(at) || this.Overlaps(loop.Identifier.Span))
        return true;
      var item = this.NewName(SyntaxFactory.IdentifierName(loop.Identifier.ValueText + "Item"));
      this.Replace(loop.Identifier.Span, item);
      this.Replace(at, this.LineBefore(loop) + "    var " + loop.Identifier.Text + " = " + item + ";");
      return true;
    }
  }
}
