using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// Gives arithmetic on small integers the type Visual Basic computes it in: two <c>Byte</c> values add up to a
/// <c>Byte</c>, where C# computes every sum as <c>int</c>. A result that does not fit then overflows, or wraps under
/// <c>RemoveIntegerChecks</c>, where Visual Basic does it.
/// </summary>
/// <remarks>
/// <c>Not</c> and the shifts drop bits without a check in either setting, so their casts are <c>unchecked</c> in a project
/// that checks its arithmetic. A shift of a small integer takes its count modulo the operand's width.
/// </remarks>
/// <param name="model">The model of the file.</param>
/// <param name="checks">Whether some build configuration of the project checks integer arithmetic.</param>
/// <param name="wraps">Whether some build configuration removes the checks.</param>
/// <param name="token">Cancels the pass.</param>
internal sealed partial class VbArithmetic(SemanticModel model, bool checks, bool wraps, CancellationToken token) : CSharpSyntaxRewriter {
  public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node) {
    var visited = (BinaryExpressionSyntax)base.VisitBinaryExpression(node)!;
    if (this.IsLateArithmetic(node))
      return this.Late(node, visited);
    if (this.IsLateShift(node))
      return this.LateShift(node, visited);
    if (this.Operand(node) is not { IsNarrow: true } type)
      return visited;
    if (IsShift(node.Kind()))
      visited = visited.WithRight(this.Count(node.Right, visited.Right, type.Type));
    return node.Kind() switch {
      SyntaxKind.LeftShiftExpression => this.Fitted(node, visited, type, dropsBits: true),
      SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression => this.Fitted(node, visited, type, dropsBits: false),
      // A quotient only leaves the type for the least value divided by -1.
      SyntaxKind.DivideExpression when IsSigned(type.Type) && model.GetConstantValue(node.Right, token) is not { HasValue: true, Value: not (sbyte)-1 and not (short)-1 } => this.Fitted(node, visited, type, dropsBits: false),
      _ => this.Typed(node, visited, type),
    };
  }

  public override SyntaxNode? VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node) {
    var visited = (PrefixUnaryExpressionSyntax)base.VisitPrefixUnaryExpression(node)!;
    if (this.IsLateArithmetic(node))
      return this.Late(node, visited);
    if (this.Operand(node) is not { IsNarrow: true } type)
      return visited;
    // The complement of a signed value fits; of an unsigned one, the bits above it are only gone beside And with another one.
    return node.Kind() switch {
      SyntaxKind.BitwiseNotExpression when !IsSigned(type.Type) && !this.IsMask(node) => this.Fitted(node, visited, type, dropsBits: true),
      SyntaxKind.UnaryMinusExpression when this.Operand(node.Operand) is { } operand && IsSigned(operand.Type) => this.Fitted(node, visited, type, dropsBits: false),
      _ => this.Typed(node, visited, type),
    };
  }

  public override SyntaxNode? VisitAssignmentExpression(AssignmentExpressionSyntax node) {
    var visited = (AssignmentExpressionSyntax)base.VisitAssignmentExpression(node)!;
    if (node.Kind() is not (SyntaxKind.LeftShiftAssignmentExpression or SyntaxKind.RightShiftAssignmentExpression) || this.Operand(node.Left) is not { IsNarrow: true } target)
      return visited;
    visited = visited.WithRight(this.Count(node.Right, visited.Right, target.Type));
    if (!checks || node.IsKind(SyntaxKind.RightShiftAssignmentExpression))
      return visited;
    var shift = SyntaxFactory.ParseExpression(visited.Left.WithoutTrivia() + " << " + (visited.Right is BinaryExpressionSyntax ? "(" + visited.Right.WithoutTrivia() + ")" : visited.Right.WithoutTrivia().ToString()));
    return visited.WithOperatorToken(SyntaxFactory.Token(SyntaxKind.EqualsToken).WithTriviaFrom(visited.OperatorToken)).WithRight(Unchecked(Cast(target, shift)).WithTriviaFrom(visited.Right)) is var written
      ? SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, written.Left, written.OperatorToken, written.Right) : visited;
  }

  /// <summary>A compound shift whose target has a side effect stays one statement, so the target is evaluated once.</summary>
  public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node) {
    if (wraps && node.Expression is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression or (int)SyntaxKind.SubtractAssignmentExpression or (int)SyntaxKind.MultiplyAssignmentExpression } sum
        && this.Operand(sum.Left) is not null && this.Operand(sum.Right) is not null && (this.IsLate(sum.Left) || this.IsLate(sum.Right)))
      return SyntaxFactory.ParseStatement("checked { " + base.VisitExpressionStatement(node)!.WithoutTrivia() + " }").WithTriviaFrom(node);
    if (!checks || node.Expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.LeftShiftAssignmentExpression } shift || !shift.Left.DescendantNodesAndSelf().Any(n => n is InvocationExpressionSyntax)
        || this.Operand(shift.Left) is not { IsNarrow: true } target)
      return base.VisitExpressionStatement(node);
    var statement = node.WithExpression(shift.Update((ExpressionSyntax)this.Visit(shift.Left), shift.OperatorToken, this.Count(shift.Right, (ExpressionSyntax)this.Visit(shift.Right), target.Type)));
    return SyntaxFactory.ParseStatement("unchecked { " + statement.WithoutTrivia() + " }").WithTriviaFrom(node);
  }

  // ---- Types ------------------------------------------------------------------------------------------------

  /// <summary>An integer type, and whether the value can be <c>Nothing</c>.</summary>
  private readonly record struct Number(SpecialType Type, bool Nullable) {
    internal bool IsNarrow => this.Type is SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16;
  }

  private static bool IsSigned(SpecialType type) => type is SpecialType.System_SByte or SpecialType.System_Int16;

  private static bool IsShift(SyntaxKind kind) => kind is SyntaxKind.LeftShiftExpression or SyntaxKind.RightShiftExpression;

  /// <summary>The type Visual Basic gives an operand, which is C#'s except where C# widened a small result.</summary>
  private Number? Operand(ExpressionSyntax expression) => this.IsLate(expression) ? Of(model.GetTypeInfo(expression, token).Type) : expression switch {
    ParenthesizedExpressionSyntax inner => this.Operand(inner.Expression),
    BinaryExpressionSyntax binary when IsShift(binary.Kind()) && this.Operand(binary.Left) is { IsNarrow: true } shifted => shifted,
    BinaryExpressionSyntax binary when this.ResultOf(binary) is { IsNarrow: true } result => result,
    PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.BitwiseNotExpression or (int)SyntaxKind.UnaryPlusExpression } unary when this.Operand(unary.Operand) is { IsNarrow: true } operand => operand,
    PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression } minus when this.Operand(minus.Operand) is { IsNarrow: true } operand
      => operand.Type == SpecialType.System_UInt16 ? operand with { Type = SpecialType.System_Int32 } : operand.Type == SpecialType.System_Byte ? operand with { Type = SpecialType.System_Int16 } : operand,
    _ => Of(model.GetTypeInfo(expression, token).Type),
  };

  private static Number? Of(ITypeSymbol? type) => type switch {
    INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [{ } value] } => Of(value) is { } number ? number with { Nullable = true } : null,
    { SpecialType: >= SpecialType.System_SByte and <= SpecialType.System_UInt64 } => new(type.SpecialType, false),
    _ => null,
  };

  /// <summary>
  /// The type of <c>+</c>, <c>-</c>, <c>*</c>, <c>\</c>, <c>Mod</c> and the bit operators on two small integers: theirs,
  /// or the smallest that holds the values of both (Visual Basic Language Specification, 11.13.2).
  /// </summary>
  private Number? ResultOf(BinaryExpressionSyntax binary) {
    if (binary.Kind() is not (SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression or SyntaxKind.ModuloExpression
          or SyntaxKind.BitwiseAndExpression or SyntaxKind.BitwiseOrExpression or SyntaxKind.ExclusiveOrExpression)
        || this.Operand(binary.Left) is not { IsNarrow: true } left || this.Operand(binary.Right) is not { IsNarrow: true } right)
      return null;
    return new(Common(left.Type, right.Type), left.Nullable || right.Nullable);
  }

  /// <summary>The smallest type that holds the values of two small ones.</summary>
  private static SpecialType Common(SpecialType left, SpecialType right) => left == right ? left : (left, right) switch {
    (SpecialType.System_UInt16, SpecialType.System_Byte) or (SpecialType.System_Byte, SpecialType.System_UInt16) => SpecialType.System_UInt16,
    (SpecialType.System_UInt16, _) or (_, SpecialType.System_UInt16) => SpecialType.System_Int32,
    _ => SpecialType.System_Int16,
  };

  /// <summary><c>b And Not m</c> on unsigned values: the <c>And</c> drops the bits C# adds.</summary>
  private bool IsMask(PrefixUnaryExpressionSyntax complement) {
    SyntaxNode node = complement;
    while (node.Parent is ParenthesizedExpressionSyntax outer)
      node = outer;
    var other = node.Parent switch {
      BinaryExpressionSyntax { RawKind: (int)SyntaxKind.BitwiseAndExpression } mask => mask.Left == node ? mask.Right : mask.Left,
      AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AndAssignmentExpression } mask when mask.Right == node => mask.Left,
      _ => null,
    };
    return other is not null && this.Operand(other) is { Type: SpecialType.System_Byte or SpecialType.System_UInt16 } bits
      && (bits.Type == SpecialType.System_Byte || this.Operand(complement.Operand)?.Type == SpecialType.System_UInt16);
  }

  // ---- Text -------------------------------------------------------------------------------------------------

  /// <summary>The result cast to its Visual Basic type, unless the cast is there or a constant fits.</summary>
  private ExpressionSyntax Fitted(ExpressionSyntax node, ExpressionSyntax visited, Number type, bool dropsBits) {
    if (model.GetConstantValue(node, token) is { HasValue: true, Value: int value } && Fits(value, type.Type))
      return this.Typed(node, visited, type);
    SyntaxNode outer = node;
    while (outer.Parent is ParenthesizedExpressionSyntax parentheses)
      outer = parentheses;
    // The checked cast is written already; the one that drops bits is completed where the cast is visited.
    if (outer.Parent is CastExpressionSyntax cast && Of(model.GetTypeInfo(cast.Type, token).Type) is { } target && target.Type == type.Type)
      return visited;
    var converted = Cast(type, visited.WithoutTrivia());
    return (dropsBits && (checks || model.GetConstantValue(node, token).HasValue) ? (ExpressionSyntax)Unchecked(converted) : converted).WithTriviaFrom(visited);
  }

  /// <summary>
  /// A result whose value fits either type is only cast where its type shows: in an <c>Object</c>, or in a variable that
  /// takes its type from it.
  /// </summary>
  private ExpressionSyntax Typed(ExpressionSyntax node, ExpressionSyntax visited, Number type) {
    ExpressionSyntax outer = node;
    while (outer.Parent is ParenthesizedExpressionSyntax parentheses)
      outer = parentheses;
    var shows = outer.Parent switch {
      EqualsValueClauseSyntax { Parent.Parent: VariableDeclarationSyntax { Type.IsVar: true } } => true,
      // A text joined with it reads the same.
      BinaryExpressionSyntax or CastExpressionSyntax => false,
      _ => model.GetTypeInfo(outer, token).ConvertedType is { SpecialType: SpecialType.System_Object or SpecialType.System_ValueType },
    };
    return shows ? Cast(type, visited.WithoutTrivia()).WithTriviaFrom(visited) : visited;
  }

  /// <summary>
  /// <c>Conversions.ToInteger</c> of a number checks it in any project. Without checks Visual Basic only keeps the low bits,
  /// as the cast does.
  /// </summary>
  public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node) {
    var visited = (InvocationExpressionSyntax)base.VisitInvocationExpression(node)!;
    if (!wraps || node.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "Conversions" }, Name.Identifier.ValueText: var name } || node.ArgumentList.Arguments is not [{ Expression: var argument }]
        || name switch { "ToByte" => "byte", "ToSByte" => "sbyte", "ToShort" => "short", "ToUShort" => "ushort", "ToInteger" => "int", "ToUInteger" => "uint", "ToLong" => "long", "ToULong" => "ulong", _ => null } is not { } type)
      return visited;
    // The runtime converts the Object a late-bound shift gives, and checks it.
    if (Bare(argument) is BinaryExpressionSyntax shift && this.IsLateShift(shift))
      return visited;
    var value = visited.ArgumentList.Arguments[0].Expression.WithoutTrivia();
    var number = model.GetTypeInfo(argument, token).Type;
    var text = number switch {
      { SpecialType: SpecialType.System_Single or SpecialType.System_Double }
        // By way of int, as Visual Basic's runtime went: a direct cast to a small type saturates from .NET 11 on instead of keeping the low bits.
        => (type is "byte" or "sbyte" or "short" or "ushort" ? "(int)" : "") + "global::System.Math.Round(" + value + ")",
      _ when Of(number) is { Nullable: false } => value is BinaryExpressionSyntax or ConditionalExpressionSyntax or CastExpressionSyntax ? "(" + value + ")" : value.ToString(),
      _ => null,
    };
    if (text is null)
      return visited;
    var cast = SyntaxFactory.ParseExpression(this.IsLate(argument) ? "checked((" + type + ")" + text + ")" : "(" + type + ")" + text);
    return (node.Parent is MemberAccessExpressionSyntax or ElementAccessExpressionSyntax ? SyntaxFactory.ParenthesizedExpression(cast) : cast).WithTriviaFrom(visited);
  }

  /// <summary>A cast the conversion wrote around <c>Not</c> or a shift: it drops bits as Visual Basic does.</summary>
  public override SyntaxNode? VisitCastExpression(CastExpressionSyntax node) {
    var visited = (CastExpressionSyntax)base.VisitCastExpression(node)!;
    // The operator Visual Basic calls checks the pointer; C# converts it like a number.
    if (wraps && model.GetTypeInfo(node.Type, token).Type?.SpecialType == SpecialType.System_Int32 && model.GetTypeInfo(node.Expression, token).Type?.SpecialType == SpecialType.System_IntPtr)
      return SyntaxFactory.ParseExpression((node.Expression is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax ? visited.Expression.WithoutTrivia().ToString() : "(" + visited.Expression.WithoutTrivia() + ")") + ".ToInt32()").WithTriviaFrom(visited);
    if (wraps && this.IsCheckedLate(node))
      return SyntaxFactory.ParseExpression("checked(" + visited.WithoutTrivia() + ")").WithTriviaFrom(visited);
    if (Of(model.GetTypeInfo(node.Type, token).Type) is not { IsNarrow: true } target)
      return visited;
    var inner = node.Expression;
    while (inner is ParenthesizedExpressionSyntax parentheses)
      inner = parentheses.Expression;
    var dropsBits = inner switch {
      BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LeftShiftExpression } shift => this.Operand(shift.Left)?.Type == target.Type,
      PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.BitwiseNotExpression } complement => !IsSigned(target.Type) && this.Operand(complement.Operand)?.Type == target.Type,
      _ => false,
    };
    if (!dropsBits || !checks && !model.GetConstantValue(inner, token).HasValue || node.Parent is CheckedExpressionSyntax { RawKind: (int)SyntaxKind.UncheckedExpression }
        || model.GetConstantValue(inner, token) is { HasValue: true, Value: int value } && Fits(value, target.Type))
      return visited;
    return Unchecked(visited.WithoutTrivia()).WithTriviaFrom(visited);
  }

  /// <summary><c>((byte)(a + b))</c> needs the parentheses only where a member follows.</summary>
  public override SyntaxNode? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node) {
    var visited = (ParenthesizedExpressionSyntax)base.VisitParenthesizedExpression(node)!;
    return node.Expression is not (CastExpressionSyntax or CheckedExpressionSyntax) && (visited.Expression is CheckedExpressionSyntax
        || visited.Expression is CastExpressionSyntax && node.Parent is not (MemberAccessExpressionSyntax or ElementAccessExpressionSyntax or PostfixUnaryExpressionSyntax or CastExpressionSyntax))
      ? visited.Expression.WithTriviaFrom(visited) : visited;
  }

  private static bool Fits(int value, SpecialType type) => type switch {
    SpecialType.System_Byte => value is >= byte.MinValue and <= byte.MaxValue,
    SpecialType.System_SByte => value is >= sbyte.MinValue and <= sbyte.MaxValue,
    SpecialType.System_Int16 => value is >= short.MinValue and <= short.MaxValue,
    _ => value is >= ushort.MinValue and <= ushort.MaxValue,
  };

  private static CastExpressionSyntax Cast(Number type, ExpressionSyntax value) {
    var name = type.Type switch { SpecialType.System_Byte => "byte", SpecialType.System_SByte => "sbyte", SpecialType.System_Int16 => "short", _ => "ushort" };
    return (CastExpressionSyntax)SyntaxFactory.ParseExpression("(" + name + (type.Nullable ? "?" : "") + ")" + (value is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.BitwiseNotExpression } ? value : "(" + value + ")"));
  }

  private static CheckedExpressionSyntax Unchecked(ExpressionSyntax value) => (CheckedExpressionSyntax)SyntaxFactory.ParseExpression("unchecked(" + value + ")");

  /// <summary>The count of a shift, which Visual Basic takes modulo 8 or 16 for a small operand and C# modulo 32.</summary>
  private ExpressionSyntax Count(ExpressionSyntax node, ExpressionSyntax visited, SpecialType type) {
    var mask = type is SpecialType.System_Byte or SpecialType.System_SByte ? 7 : 15;
    if (model.GetConstantValue(node, token) is { HasValue: true, Value: IConvertible constant and (int or short or byte or sbyte or ushort) }) {
      var count = constant.ToInt32(null);
      return (count & mask) == count ? visited : SyntaxFactory.ParseExpression((count & mask).ToString(System.Globalization.CultureInfo.InvariantCulture)).WithTriviaFrom(visited);
    }
    // Written by an earlier pass over the file.
    if (node is ParenthesizedExpressionSyntax { Expression: BinaryExpressionSyntax { RawKind: (int)SyntaxKind.BitwiseAndExpression } masked } && model.GetConstantValue(masked.Right, token) is { HasValue: true, Value: int known } && known == mask)
      return visited;
    var text = visited.WithoutTrivia().ToString();
    if (visited is BinaryExpressionSyntax or ConditionalExpressionSyntax)
      text = "(" + text + ")";
    return SyntaxFactory.ParseExpression("(" + text + " & " + mask + ")").WithTriviaFrom(visited);
  }
}
