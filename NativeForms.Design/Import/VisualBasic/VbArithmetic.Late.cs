using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// Arithmetic on integers of late-bound members. Visual Basic takes the next larger type when a result does not fit
/// (<c>Integer</c> to <c>Long</c>), and only converting it to a smaller one overflows. The typed member computes as
/// <c>int</c>, so it is widened where that shows.
/// </summary>
internal sealed partial class VbArithmetic {
  /// <summary>Stands before the name of a member Visual Basic binds at run time, until this pass has read it.</summary>
  internal const string LateMark = "/*late-bound*/";

  private const double LongLimit = 9.2e18;

  /// <summary>The namespaces the pass needs a <c>using</c> for.</summary>
  internal HashSet<string> Usings { get; } = [];

  private readonly Dictionary<ISymbol, bool> _lateVariables = new(SymbolEqualityComparer.Default);

  /// <summary>Whether an expression is an <c>Object</c> to Visual Basic, because it comes from a member bound at run time.</summary>
  private bool IsLate(ExpressionSyntax expression) => expression switch {
    ParenthesizedExpressionSyntax inner => this.IsLate(inner.Expression),
    MemberAccessExpressionSyntax member => member.OperatorToken.TrailingTrivia.Any(IsMark) || model.GetSymbolInfo(member, token).Symbol is not INamespaceOrTypeSymbol && this.IsLate(member.Expression),
    InvocationExpressionSyntax call => this.IsLate(call.Expression),
    ElementAccessExpressionSyntax element => this.IsLate(element.Expression),
    ConditionalExpressionSyntax conditional => this.IsLate(conditional.WhenTrue) || this.IsLate(conditional.WhenFalse),
    PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression or (int)SyntaxKind.UnaryPlusExpression or (int)SyntaxKind.BitwiseNotExpression } unary => this.IsLate(unary.Operand),
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression or (int)SyntaxKind.SubtractExpression or (int)SyntaxKind.MultiplyExpression or (int)SyntaxKind.DivideExpression or (int)SyntaxKind.ModuloExpression
      or (int)SyntaxKind.BitwiseAndExpression or (int)SyntaxKind.BitwiseOrExpression or (int)SyntaxKind.ExclusiveOrExpression or (int)SyntaxKind.LeftShiftExpression or (int)SyntaxKind.RightShiftExpression } binary
      => this.IsLate(binary.Left) || this.IsLate(binary.Right),
    IdentifierNameSyntax { Parent: not MemberAccessExpressionSyntax or MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax } } name when name.Parent is not MemberAccessExpressionSyntax access || access.Expression == name => this.IsLateVariable(name),
    _ => false,
  };

  private static bool IsMark(SyntaxTrivia trivia) => trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) && trivia.ToString() == LateMark;

  /// <summary>A local that Visual Basic infers as <c>Object</c> from what it starts with, or from what a loop runs over.</summary>
  private bool IsLateVariable(IdentifierNameSyntax name) {
    if (model.GetSymbolInfo(name, token).Symbol is not ILocalSymbol { DeclaringSyntaxReferences: [var reference] } local)
      return false;
    if (_lateVariables.TryGetValue(local, out var known))
      return known;
    _lateVariables[local] = false;
    return _lateVariables[local] = reference.GetSyntax(token) switch {
      VariableDeclaratorSyntax { Initializer.Value: var value, Parent: VariableDeclarationSyntax { Type.IsVar: true } } => this.IsLate(value),
      ForEachStatementSyntax { Type.IsVar: true } loop => this.IsLate(loop.Expression),
      _ => false,
    };
  }

  /// <summary><c>+</c>, <c>-</c> or <c>*</c> on two integers of which one is late-bound.</summary>
  private bool IsLateArithmetic(ExpressionSyntax node) => node switch {
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression or (int)SyntaxKind.SubtractExpression or (int)SyntaxKind.MultiplyExpression } binary
      => IsWhole(binary) && IsWhole(binary.Left) && IsWhole(binary.Right) && this.IsLate(binary),
    PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression } minus => IsWhole(minus) && IsWhole(minus.Operand) && this.IsLate(minus),
    _ => false,
  };

  private bool IsWhole(ExpressionSyntax value) => Of(model.GetTypeInfo(value, token).Type) is { Nullable: false, Type: not SpecialType.System_UInt64 };

  /// <summary>A conversion of a late-bound value to a smaller integer, which overflows in any project.</summary>
  private bool IsCheckedLate(CastExpressionSyntax cast) {
    if (Of(model.GetTypeInfo(cast.Type, token).Type) is null || cast.Parent is CheckedExpressionSyntax)
      return false;
    var value = Bare(cast.Expression);
    if (value is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Round" }, ArgumentList.Arguments: [{ Expression: var rounded }] })
      value = Bare(rounded);
    return this.IsLate(value) && model.GetTypeInfo(value, token).Type is { SpecialType: >= SpecialType.System_SByte and <= SpecialType.System_Double };
  }

  private static ExpressionSyntax Bare(ExpressionSyntax value) => value is ParenthesizedExpressionSyntax inner ? Bare(inner.Expression) : value;

  private static ExpressionSyntax Outer(ExpressionSyntax node) => node.Parent is ParenthesizedExpressionSyntax outer ? Outer(outer) : node;

  /// <summary>The whole late-bound sum, computed so that it only overflows where Visual Basic does.</summary>
  private ExpressionSyntax Late(ExpressionSyntax node, ExpressionSyntax visited) {
    var place = Outer(node);
    if (place.Parent is ExpressionSyntax and not CastExpressionSyntax && this.IsLateArithmetic((ExpressionSyntax)place.Parent))
      return visited;
    if (place.Parent is BinaryExpressionSyntax shift && shift.Left == place && IsShift(shift.Kind()) && this.IsLateShift(shift))
      return visited;
    var (limit, operations) = this.Measure(node);
    if (limit <= int.MaxValue)
      // It fits; the narrowing of Byte + Byte must not happen here, nor when the code is read again.
      return this.Wide(node, visited, "int").WithTriviaFrom(visited);

    // CInt and its like.
    var converts = place.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "Conversions" } } } call } && Of(model.GetTypeInfo(call, token).Type) is not null ? call : null;
    var target = this.TargetOf(place, converts);
    if (Of(target) is { Nullable: false } number) {
      // One operation that does not fit does not fit the target either.
      if (operations == 1 && number.Type <= Of(model.GetTypeInfo(node, token).Type)!.Value.Type)
        return wraps ? SyntaxFactory.ParseExpression("checked(" + visited.WithoutTrivia() + ")").WithTriviaFrom(visited) : visited;
      if (limit >= LongLimit) {
        this.Usings.Add("Microsoft.VisualBasic.CompilerServices");
        var converted = SyntaxFactory.ParseExpression("Conversions." + Conversion(number.Type) + "(" + this.LateCall(node, visited) + ")");
        return converted.WithTriviaFrom(visited);
      }
      var wide = this.Wide(node, visited, "long").WithoutTrivia();
      return number.Type is SpecialType.System_Int64 || converts is not null || place.Parent is CastExpressionSyntax ? wide.WithTriviaFrom(visited)
        : SyntaxFactory.ParseExpression((wraps ? "checked((" : "(") + target!.ToMinimalDisplayString(model, node.SpanStart) + ")(" + wide + ")" + (wraps ? ")" : "")).WithTriviaFrom(visited);
    }
    if (target is { SpecialType: SpecialType.System_Object })
      return SyntaxFactory.ParseExpression(this.LateCall(node, visited)).WithTriviaFrom(visited);
    return this.Wide(node, visited, "long").WithTriviaFrom(visited);
  }

  /// <summary>The type the place of a late-bound result asks for; <see langword="null"/> where Visual Basic infers or goes on computing.</summary>
  private ITypeSymbol? TargetOf(ExpressionSyntax place, InvocationExpressionSyntax? converts) => place.Parent switch {
    EqualsValueClauseSyntax { Parent.Parent: VariableDeclarationSyntax { Type.IsVar: true } } => null,
    _ when converts is not null => model.GetTypeInfo(converts, token).Type,
    CastExpressionSyntax cast => model.GetTypeInfo(cast.Type, token).Type,
    EqualsValueClauseSyntax or ArgumentSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax or LambdaExpressionSyntax or InitializerExpressionSyntax
      or AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } => model.GetTypeInfo(place, token).ConvertedType,
    _ => null,
  };

  /// <summary>
  /// A shift of a late-bound sum whose type depends on the values: the sum widens where it does not fit, and the shift drops
  /// the bits of, and takes its count modulo, the type the sum has then.
  /// </summary>
  private bool IsLateShift(BinaryExpressionSyntax shift) => IsShift(shift.Kind()) && Bare(shift.Left) is var sum && this.IsLateArithmetic(sum)
    && this.Natural(sum) is var type && (new Number(type, false).IsNarrow || this.Measure(sum).Limit > (type switch {
      SpecialType.System_Int32 => int.MaxValue, SpecialType.System_UInt32 => uint.MaxValue, _ => LongLimit,
    }));

  /// <summary>The type a late-bound sum has in Visual Basic while it fits.</summary>
  private SpecialType Natural(ExpressionSyntax node) {
    node = Bare(node);
    switch (node) {
      case BinaryExpressionSyntax binary when this.IsLateArithmetic(binary):
        var (left, right) = (new Number(this.Natural(binary.Left), false), new Number(this.Natural(binary.Right), false));
        if (left.IsNarrow && right.IsNarrow)
          return Common(left.Type, right.Type);
        break;
      case PrefixUnaryExpressionSyntax minus when this.IsLateArithmetic(minus) && new Number(this.Natural(minus.Operand), false) is { IsNarrow: true } operand:
        return operand.Type switch { SpecialType.System_Byte => SpecialType.System_Int16, SpecialType.System_UInt16 => SpecialType.System_Int32, _ => operand.Type };
    }
    return Of(model.GetTypeInfo(node, token).Type)?.Type ?? SpecialType.None;
  }

  /// <summary>The shift through the compatibility package, converted to what its place takes.</summary>
  private ExpressionSyntax LateShift(BinaryExpressionSyntax node, BinaryExpressionSyntax visited) {
    var call = "LateBound." + (node.IsKind(SyntaxKind.LeftShiftExpression) ? "ShiftLeft" : "ShiftRight") + "(" + this.LateCall(node.Left, visited.Left) + ", " + Bare(visited.Right).WithoutTrivia() + ")";
    var place = Outer(node);
    var target = this.TargetOf(place, null);
    if (target is not { SpecialType: SpecialType.System_Object } && !(place.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "Conversions" } } } })) {
      this.Usings.Add("Microsoft.VisualBasic.CompilerServices");
      call = "Conversions." + Conversion(Of(target) is { Nullable: false } number ? number.Type : SpecialType.System_Int64) + "(" + call + ")";
    }
    return SyntaxFactory.ParseExpression(call).WithTriviaFrom(visited);
  }

  private static string Conversion(SpecialType type) => type switch {
    SpecialType.System_Byte => "ToByte", SpecialType.System_SByte => "ToSByte", SpecialType.System_Int16 => "ToShort", SpecialType.System_UInt16 => "ToUShort",
    SpecialType.System_Int32 => "ToInteger", SpecialType.System_UInt32 => "ToUInteger", SpecialType.System_Int64 => "ToLong", _ => "ToULong",
  };

  /// <summary>The largest value a sum or one of its parts can reach, and how many operations it has.</summary>
  private (double Limit, int Operations) Measure(ExpressionSyntax node) {
    node = Bare(node);
    if (model.GetConstantValue(node, token) is { HasValue: true, Value: IConvertible constant and not (bool or char or string) })
      return (Math.Abs(constant.ToDouble(null)), 0);
    switch (node) {
      case BinaryExpressionSyntax binary when this.IsLateArithmetic(binary):
        var left = this.Measure(binary.Left);
        var right = this.Measure(binary.Right);
        return (Math.Max(Math.Max(left.Limit, right.Limit), binary.IsKind(SyntaxKind.MultiplyExpression) ? left.Limit * right.Limit : left.Limit + right.Limit), left.Operations + right.Operations + 1);
      case PrefixUnaryExpressionSyntax minus when this.IsLateArithmetic(minus):
        var operand = this.Measure(minus.Operand);
        return (operand.Limit, operand.Operations + (operand.Limit > int.MaxValue ? 1 : 0));
      // Written as a long.
      case BinaryExpressionSyntax shift when this.IsLateShift(shift):
        return (LongLimit * 1.01, 1);
    }
    return (Of(model.GetTypeInfo(node, token).Type)?.Type switch {
      SpecialType.System_Byte => byte.MaxValue, SpecialType.System_SByte => 128, SpecialType.System_Int16 => 32768, SpecialType.System_UInt16 => ushort.MaxValue,
      SpecialType.System_Int32 => 2147483648, SpecialType.System_UInt32 => uint.MaxValue, _ => LongLimit * 1.01,
    }, 0);
  }

  /// <summary>The sum computed in <paramref name="type"/>: one operand of each operation is cast unless C# takes the type already.</summary>
  private ExpressionSyntax Wide(ExpressionSyntax node, ExpressionSyntax visited, string type) {
    var natural = model.GetTypeInfo(node, token).Type?.SpecialType;
    switch (node, visited) {
      case (ParenthesizedExpressionSyntax inner, ParenthesizedExpressionSyntax outer):
        return outer.WithExpression(this.Wide(inner.Expression, outer.Expression, type));
      case (BinaryExpressionSyntax binary, BinaryExpressionSyntax written) when this.IsLateArithmetic(binary):
        var left = this.IsLateArithmetic(Bare(binary.Left));
        var right = this.IsLateArithmetic(Bare(binary.Right));
        written = written.Update(this.Wide(binary.Left, written.Left, type), written.OperatorToken, this.Wide(binary.Right, written.Right, type));
        // A constant part stays an int.
        var isWide = natural == SpecialType.System_Int64 || left && !this.IsConstant(binary.Left) || right && !this.IsConstant(binary.Right);
        if (isWide || type == "int" && !(this.IsNarrow(binary.Left) && this.IsNarrow(binary.Right)))
          return written;
        return written.WithLeft(CastTo(type, written.Left));
      case (PrefixUnaryExpressionSyntax minus, PrefixUnaryExpressionSyntax written) when this.IsLateArithmetic(minus):
        if (type == "int")
          return this.IsNarrow(minus.Operand) ? written.WithOperand(CastTo(type, written.Operand)) : written;
        return natural == SpecialType.System_Int64 || this.IsLateArithmetic(Bare(minus.Operand)) ? written.WithOperand(this.Wide(minus.Operand, written.Operand, type)) : written.WithOperand(CastTo(type, written.Operand));
      default:
        return visited;
    }
  }

  private bool IsNarrow(ExpressionSyntax value) => Of(model.GetTypeInfo(value, token).Type) is { IsNarrow: true };

  private bool IsConstant(ExpressionSyntax value) => model.GetConstantValue(value, token).HasValue;

  private static ExpressionSyntax CastTo(string type, ExpressionSyntax value)
    => SyntaxFactory.ParseExpression("(" + type + ")" + (value is BinaryExpressionSyntax or ConditionalExpressionSyntax ? "(" + value.WithoutTrivia() + ")" : value.WithoutTrivia().ToString())).WithTriviaFrom(value);

  /// <summary>The sum through the compatibility package, for an <c>Object</c> or a result that can leave a <c>Long</c>.</summary>
  private string LateCall(ExpressionSyntax node, ExpressionSyntax visited) {
    this.Usings.Add(VbSemanticRepair.LateBoundNamespace);
    return (Bare(node), Bare(visited)) switch {
      (BinaryExpressionSyntax binary, BinaryExpressionSyntax written) when this.IsLateArithmetic(binary)
        => "LateBound." + (binary.Kind() switch { SyntaxKind.AddExpression => "Add", SyntaxKind.SubtractExpression => "Subtract", _ => "Multiply" }) + "(" + this.LateCall(binary.Left, written.Left) + ", " + this.LateCall(binary.Right, written.Right) + ")",
      (PrefixUnaryExpressionSyntax minus, PrefixUnaryExpressionSyntax written) when this.IsLateArithmetic(minus) => "LateBound.Negate(" + this.LateCall(minus.Operand, written.Operand) + ")",
      (_, var value) => value.WithoutTrivia().ToString(),
    };
  }
}
