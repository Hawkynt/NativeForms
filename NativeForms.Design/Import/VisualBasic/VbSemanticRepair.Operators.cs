using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>Operators: the converter's placeholders, operands C# does not combine, and the late-bound ones of <c>Object</c>.</summary>
internal static partial class VbSemanticRepair {
  private sealed partial class Fixer {
    // ---- Placeholders ---------------------------------------------------------------------------------

    /// <summary>A resolved placeholder: its C# text and, where it matters to an operator around it, its type.</summary>
    private readonly Dictionary<SyntaxNode, (string Text, ITypeSymbol? Type)> _resolved = [];

    private static bool IsPlaceholder(SyntaxNode node) => node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "__Vb" } } };

    /// <summary>
    /// Writes the operators the converter left open because the source does not show their operands' types. Placeholders
    /// in each other resolve together: each round compiles the project, and a long expression would need many.
    /// </summary>
    internal void Placeholders(bool force) {
      foreach (var call in _root.DescendantNodes().Where(IsPlaceholder).Cast<InvocationExpressionSyntax>().Reverse()) {
        if (call.ArgumentList.DescendantNodes().Any(i => IsPlaceholder(i) && !_resolved.ContainsKey(i)))
          continue;
        var args = call.ArgumentList.Arguments.Select(a => a.Expression).ToList();
        if (args.FirstOrDefault(this.IsUncalledMethod) is { } uncalled) {
          this.Replace(uncalled, uncalled + "()");
          continue;
        }
        var types = args.Select(a => _resolved.TryGetValue(Unparenthesized(a), out var inner) ? inner.Type : model.GetTypeInfo(a, token).Type).ToList();
        if (!force && args.Zip(types).Any(a => a.Second is null or IErrorTypeSymbol && !IsNull(a.First)))
          continue;
        for (var i = 0; i < args.Count; ++i)
          if (args[i].DescendantNodesAndSelf().Any(_resolved.ContainsKey))
            args[i] = SyntaxFactory.ParseExpression(this.Substituted(args[i]));
        var name = ((MemberAccessExpressionSyntax)call.Expression).Name.Identifier.ValueText;
        (string Text, ITypeSymbol? Type)? result = name switch {
          "Concat" => (this.Concatenation(args, types, assigned: call.Parent is AssignmentExpressionSyntax { Left: var target } && target.ToString() == args[0].ToString()), this.Special(SpecialType.System_String)),
          "Add" => this.Sum(args, types),
          "Divide" when args.Count == 2 => this.Divide(args, types),
          "IntDiv" when args.Count == 2 => this.IntegerDivide(args, types),
          "Not" when args.Count == 1 => this.Not(args[0], types[0]),
          "Is" when args.Count == 2 => (types.Any(IsObject) ? "ReferenceEquals(" + args[0] + ", " + args[1] + ")" : Operand(args[0]) + " == " + Operand(args[1]), this.Special(SpecialType.System_Boolean)),
          "Empty" when args.Count == 1 => (IsObject(types[0]) ? this.LateBound("==", args[0], "\"\"") : "string.IsNullOrEmpty(" + args[0] + ")", this.Special(SpecialType.System_Boolean)),
          ['T', 'e', 'x', 't', .. var comparison] when args.Count == 2 => (this.CompareText(Array.Find(_comparisons, o => LateBoundName(o) == comparison)!, args, types), this.Special(SpecialType.System_Boolean)),
          _ => null,
        };
        if (result is { } text)
          _resolved[call] = text;
      }
      foreach (var call in _resolved.Keys.Where(c => !c.Ancestors().Any(_resolved.ContainsKey)))
        if (!this.CompoundAssignment(call))
          // The converter writes a plus before the placeholder of a label, which otherwise reads as a pattern.
          this.Replace(call.Parent is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryPlusExpression } sign ? sign : call, this.Embedded(call));
    }

    /// <summary><c>x = x + y</c>, as the converter writes <c>x &amp;= y</c>, becomes <c>x += y</c> again.</summary>
    private bool CompoundAssignment(SyntaxNode call) {
      if (call.Parent is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment || assignment.Right != call
          || ((InvocationExpressionSyntax)call).ArgumentList.Arguments is not [var first, _] || first.ToString() != assignment.Left.ToString())
        return false;
      var start = assignment.Left + " + ";
      return _resolved[call].Text is var text && text.StartsWith(start, StringComparison.Ordinal) && SyntaxFactory.ParseExpression(text) is BinaryExpressionSyntax sum && sum.Left.ToString() == assignment.Left.ToString()
        && this.Replace(assignment, assignment.Left + " += " + (sum.Right is ParenthesizedExpressionSyntax inner ? inner.Expression : sum.Right));
    }

    /// <summary>The source of a node with the placeholders in it resolved.</summary>
    private string Substituted(SyntaxNode node) {
      var source = tree.GetText(token);
      var text = new System.Text.StringBuilder();
      var position = node.SpanStart;
      foreach (var inner in node.DescendantNodesAndSelf(n => !_resolved.ContainsKey(n)).Where(_resolved.ContainsKey)) {
        text.Append(source.ToString(TextSpan.FromBounds(position, inner.SpanStart))).Append(this.Embedded(inner));
        position = inner.Span.End;
      }
      return text.Append(source.ToString(TextSpan.FromBounds(position, node.Span.End))).ToString();
    }

    private string Embedded(SyntaxNode call) => Embedded((ExpressionSyntax)call, _resolved[call].Text);

    /// <summary>A text in the place of an expression, in parentheses where the operator around it needs them.</summary>
    private static string Embedded(ExpressionSyntax place, string text) => NeedsParentheses(place, SyntaxFactory.ParseExpression(text)) ? "(" + text + ")" : text;

    private static bool NeedsParentheses(ExpressionSyntax place, ExpressionSyntax text) {
      var inner = Precedence(text);
      return inner < Primary && place.Parent switch {
        BinaryExpressionSyntax binary => binary.Left == place ? inner < Precedence(binary) : inner <= Precedence(binary),
        AssignmentExpressionSyntax or ParenthesizedExpressionSyntax or LambdaExpressionSyntax => false,
        ConditionalExpressionSyntax conditional => conditional.Condition == place ? inner <= 1 : inner < 1,
        InterpolationSyntax => text is ConditionalExpressionSyntax,
        ExpressionSyntax => true,
        _ => false,
      };
    }

    private const int Primary = 13;

    private static int Precedence(ExpressionSyntax expression) => expression switch {
      AssignmentExpressionSyntax or LambdaExpressionSyntax => 0,
      ConditionalExpressionSyntax => 1,
      IsPatternExpressionSyntax => 8,
      BinaryExpressionSyntax binary => binary.Kind() switch {
        SyntaxKind.CoalesceExpression => 2,
        SyntaxKind.LogicalOrExpression => 3,
        SyntaxKind.LogicalAndExpression => 4,
        SyntaxKind.BitwiseOrExpression or SyntaxKind.ExclusiveOrExpression => 5,
        SyntaxKind.BitwiseAndExpression => 6,
        SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression => 7,
        SyntaxKind.LeftShiftExpression or SyntaxKind.RightShiftExpression => 9,
        SyntaxKind.AddExpression or SyntaxKind.SubtractExpression => 10,
        SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression or SyntaxKind.ModuloExpression => 11,
        _ => 8,
      },
      CastExpressionSyntax or PrefixUnaryExpressionSyntax or AwaitExpressionSyntax => 12,
      _ => Primary,
    };

    private static bool IsNull(ExpressionSyntax expression) => Unparenthesized(expression).Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression;

    private INamedTypeSymbol Special(SpecialType type) => model.Compilation.GetSpecialType(type);

    private static bool IsString(ITypeSymbol? type) => type?.SpecialType == SpecialType.System_String;

    private static bool IsBoolean(ITypeSymbol? type) => type?.SpecialType == SpecialType.System_Boolean;

    private string Conversion(string method, object value) {
      _usings.Add(CompilerServices);
      return "Conversions." + method + "(" + Bare(value) + ")";
    }

    /// <summary>An argument without parentheses of its own.</summary>
    private static object Bare(object value) => value is ExpressionSyntax expression ? Unparenthesized(expression) : value;

    // ---- Texts and sums ---------------------------------------------------------------------------------

    /// <summary>
    /// <c>a &amp; b &amp; c</c>. C# joins strings, numbers and Boolean values to the same text; a date, an enum value and an
    /// <c>Object</c> read differently in Visual Basic (no time at midnight, the number, no error for DBNull).
    /// </summary>
    private string Concatenation(List<ExpressionSyntax> args, List<ITypeSymbol?> types, bool assigned) {
      var parts = args.Zip(types, (arg, type) => ((string Text, bool String))(type switch {
        null when IsNull(arg) => ("\"\"", true),
        { SpecialType: SpecialType.System_Object } => (this.LateText(arg), true),
        { SpecialType: SpecialType.System_DateTime } => (this.Conversion("ToString", arg), true),
        IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Char } => ("new string(" + arg + ")", true),
        _ when Underlying(type) is { } number => ("(" + number + ")" + Operand(arg), false),
        _ => (arg.ToString(), IsString(type)),
      })).ToList();
      // The target of x &= y can have a type of a missing reference: the assignment keeps its form.
      if (parts.Take(2).Any(p => p.String) || assigned && types[0] is null or IErrorTypeSymbol)
        return string.Join(" + ", parts.Select((p, i) => Term(p.Text, first: i == 0)));
      return "string.Concat(" + string.Join(", ", parts.Select(p => Unparenthesized(SyntaxFactory.ParseExpression(p.Text)))) + ")";
    }

    private string LateText(object value) {
      _usings.Add(LateBoundNamespace);
      return "LateBound.Text(" + Bare(value) + ")";
    }

    /// <summary>A term of a sum: in parentheses unless its operators bind tighter than <c>+</c>.</summary>
    private static string Term(string text, bool first) => SyntaxFactory.ParseExpression(text) is var parsed && Precedence(parsed) is var p && (first ? p >= 10 : p > 10) ? text : "(" + text + ")";

    /// <summary>
    /// <c>a + b + c</c>, from left to right: a text only of two texts. A string beside a number is the number it holds, and
    /// beside an <c>Object</c> the values decide at run time.
    /// </summary>
    private (string Text, ITypeSymbol? Type) Sum(List<ExpressionSyntax> args, List<ITypeSymbol?> types) {
      var text = args[0].ToString();
      var type = types[0];
      for (var i = 1; i < args.Count; ++i)
        (text, type) = this.Sum(text, type, args[i].ToString(), types[i]);
      return (text, type);
    }

    private (string Text, ITypeSymbol? Type) Sum(string left, ITypeSymbol? leftType, string right, ITypeSymbol? rightType) {
      if (IsObject(leftType) || IsObject(rightType)) {
        _usings.Add(LateBoundNamespace);
        return ("LateBound.Add(" + left + ", " + right + ")", this.Special(SpecialType.System_Object));
      }
      var plain = Term(left, first: true) + " + " + Term(right, first: false);
      if (leftType is null or IErrorTypeSymbol || rightType is null or IErrorTypeSymbol)
        return (plain, IsString(leftType) || IsString(rightType) ? this.Special(SpecialType.System_String) : null);
      if (IsText(leftType) && IsText(rightType))
        return (IsString(leftType) || IsString(rightType) ? plain : Operand(left) + ".ToString() + " + Term(right, first: false), this.Special(SpecialType.System_String));
      if (IsText(leftType) && rightType.SpecialType == SpecialType.System_DateTime || leftType.SpecialType == SpecialType.System_DateTime && (IsText(rightType) || rightType.SpecialType == SpecialType.System_DateTime))
        return (Term(AsText(left, leftType), first: true) + " + " + Term(AsText(right, rightType), first: false), this.Special(SpecialType.System_String));
      if (IsString(leftType) && IsComputed(rightType) || IsString(rightType) && IsComputed(leftType))
        return (this.Number(left, leftType) + " + " + this.Number(right, rightType), this.Special(SpecialType.System_Double));
      if (IsComputed(leftType) && IsComputed(rightType)) {
        if (IsBoolean(leftType) || IsBoolean(rightType) || leftType.TypeKind == TypeKind.Enum || rightType.TypeKind == TypeKind.Enum) {
          (left, right) = (this.Whole(left, leftType, rightType), this.Whole(right, rightType, leftType));
          return (Term(left, first: true) + " + " + Term(right, first: false), IsFloating(leftType) ? leftType : IsFloating(rightType) ? rightType
            : this.Special((leftType.SpecialType, rightType.SpecialType) switch {
              (SpecialType.System_Boolean, SpecialType.System_SByte) or (SpecialType.System_SByte, SpecialType.System_Boolean) => SpecialType.System_SByte,
              (SpecialType.System_Boolean, SpecialType.System_Boolean or SpecialType.System_Byte or SpecialType.System_Int16) or (SpecialType.System_Byte or SpecialType.System_Int16, SpecialType.System_Boolean) => SpecialType.System_Int16,
              _ => SpecialType.System_Int32,
            }));
        }
        return (plain, IsFloating(leftType) && leftType.SpecialType != SpecialType.System_Decimal ? leftType : IsFloating(rightType) ? rightType : leftType);
      }
      return (plain, SymbolEqualityComparer.Default.Equals(leftType, rightType) || IsComputed(rightType) ? leftType : null);

      string AsText(string value, ITypeSymbol valueType) => valueType.SpecialType == SpecialType.System_DateTime ? this.Conversion("ToString", value) : value;
    }

    private static bool IsText(ITypeSymbol? type) => type?.SpecialType is SpecialType.System_String or SpecialType.System_Char;

    /// <summary>What Visual Basic computes with: a number, an enum value or True and False.</summary>
    private static bool IsComputed(ITypeSymbol? type) => IsNumeric(type) || IsBoolean(type) || type?.TypeKind == TypeKind.Enum;

    /// <summary>An operand as a <c>Double</c>, which Visual Basic computes with beside a string.</summary>
    private string Number(object value, ITypeSymbol? type) => type switch {
      { SpecialType: SpecialType.System_String or SpecialType.System_Boolean } => this.Conversion("ToDouble", value),
      { SpecialType: SpecialType.System_Decimal } => "(double)" + Operand(value.ToString()!),
      null or IErrorTypeSymbol => this.Conversion("ToDouble", value),
      _ => this.Whole(value, type),
    };

    /// <summary>An operand as the number it stands for: an enum value's, and -1 for <c>True</c>.</summary>
    private string Whole(object value, ITypeSymbol? type, ITypeSymbol? other = null)
      => IsBoolean(type) ? this.Conversion(other?.SpecialType == SpecialType.System_SByte ? "ToSByte" : "ToShort", value) : Underlying(type) is { } number ? "(" + number + ")" + Operand(value.ToString()!) : Term(value.ToString()!, first: false);

    /// <summary>
    /// A Boolean operand as Visual Basic computes with it: a <c>Short</c>, or an <c>SByte</c> beside one (Visual Basic Language
    /// Specification, 11.13.2). Beside a larger number C# takes that one's type for the result.
    /// </summary>
    private string Minus1(ExpressionSyntax value, ExpressionSyntax other) {
      return this.Conversion(IsSByte(other) ? "ToSByte" : "ToShort", value);

      bool IsSByte(ExpressionSyntax part) => part switch {
        ParenthesizedExpressionSyntax inner => IsSByte(inner.Expression),
        // C# computes the parts as int.
        PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression or (int)SyntaxKind.UnaryPlusExpression or (int)SyntaxKind.BitwiseNotExpression } unary => IsSByte(unary.Operand),
        BinaryExpressionSyntax { OperatorToken.Text: "+" or "-" or "*" or "%" or "&" or "|" or "^" } binary => IsSByte(binary.Left) && IsSByte(binary.Right),
        _ => model.GetTypeInfo(part, token).Type?.SpecialType == SpecialType.System_SByte,
      };
    }

    private static string Operand(string text) => Operand(SyntaxFactory.ParseExpression(text));

    // ---- Division and Not --------------------------------------------------------------------------------

    private (string, ITypeSymbol?) Divide(List<ExpressionSyntax> args, List<ITypeSymbol?> types) {
      if (types.Any(IsObject))
        return (this.Late("/", args[0], args[1]), this.Special(SpecialType.System_Object));
      var type = types.Any(t => t?.SpecialType == SpecialType.System_Decimal) && types.All(t => t?.SpecialType == SpecialType.System_Decimal || IsIntegral(t)) ? SpecialType.System_Decimal : SpecialType.System_Double;
      if (types.Any(IsFloating) && types.All(t => IsNumeric(t)))
        return (Operand(args[0]) + " / " + Operand(args[1]), this.Special(type));
      if (types.All(t => IsIntegral(t) || t?.TypeKind == TypeKind.Enum))
        return ("(double)" + Operand(args[0]) + " / " + Operand(args[1]), this.Special(SpecialType.System_Double));
      if (types.All(t => IsNumber(t) && !IsString(t)))
        return ("(double?)" + Operand(args[0]) + " / " + Operand(args[1]), null);
      if (types.All(t => t is null || IsComputed(t) || IsString(t) || t is IErrorTypeSymbol))
        return (this.Number(args[0], types[0]) + " / " + this.Number(args[1], types[1]), this.Special(SpecialType.System_Double));
      return (Operand(args[0]) + " / " + Operand(args[1]), null);
    }

    private (string, ITypeSymbol?) IntegerDivide(List<ExpressionSyntax> args, List<ITypeSymbol?> types) {
      if (types.Any(IsObject))
        return (this.Late("\\", args[0], args[1]), this.Special(SpecialType.System_Object));
      if (types.All(IsIntegral))
        return (Operand(args[0]) + " / " + Operand(args[1]), types[0]);
      if (types.All(t => IsIntegral(t) && t!.SpecialType != SpecialType.System_UInt64 || IsBoolean(t)))
        return (Part(0) + " / " + Part(1), null);
      // VB converts both operands to Long, rounding to even.
      return (Rounded(0) + " / " + Rounded(1), this.Special(SpecialType.System_Int64));

      string Part(int i) => IsBoolean(types[i]) ? this.Minus1(args[i], args[1 - i]) : Operand(args[i]);

      string Rounded(int i) => IsIntegral(types[i]) && types[i]!.SpecialType != SpecialType.System_UInt64 && types.Any(t => t is not null and not IErrorTypeSymbol && !IsIntegral(t)) ? Operand(args[i]) : this.Conversion("ToLong", args[i]);
    }

    private (string, ITypeSymbol?) Not(ExpressionSyntax operand, ITypeSymbol? type) {
      if (IsObject(type))
        return (this.LateUnary("Not", operand), type);
      if (IsFloating(type) || IsString(type))
        return ("~" + this.Conversion("ToLong", operand), this.Special(SpecialType.System_Int64));
      return ((IsIntegral(type) || type?.TypeKind == TypeKind.Enum ? "~" : "!") + Operand(operand), type);
    }

    // ---- Late-bound operators ---------------------------------------------------------------------------

    /// <summary>The compatibility package's method for a C# operator, <c>\</c> being the division of whole numbers.</summary>
    private static string? LateName(string op) => op switch {
      "+" => "Add", "-" => "Subtract", "*" => "Multiply", "/" => "Divide", "\\" => "IntegerDivide", "%" => "Modulo",
      "&" => "And", "|" => "Or", "^" => "Xor", "<<" => "ShiftLeft", ">>" => "ShiftRight", _ => null,
    };

    private string Late(string op, object left, object right) {
      _usings.Add(LateBoundNamespace);
      return "LateBound." + LateName(op) + "(" + Bare(left) + ", " + Bare(right) + ")";
    }

    private string LateUnary(string name, object operand) {
      _usings.Add(LateBoundNamespace);
      return "LateBound." + name + "(" + Bare(operand) + ")";
    }

    private void LateOperands(BinaryExpressionSyntax binary) {
      var left = model.GetTypeInfo(binary.Left, token).Type;
      var right = model.GetTypeInfo(binary.Right, token).Type;
      // A text joined with an Object is one the converter wrote.
      if (binary.OperatorToken.Text != "+" || !IsString(left) && !IsString(right))
        this.LateArithmetic(binary, left, right);
    }

    /// <summary>Arithmetic with an <c>Object</c>, which Visual Basic does at run time by the values' types.</summary>
    private bool LateArithmetic(BinaryExpressionSyntax binary, ITypeSymbol? left, ITypeSymbol? right) {
      if (!IsObject(left) && !IsObject(right) || left is IErrorTypeSymbol || right is IErrorTypeSymbol || LateName(binary.OperatorToken.Text) is null
          || !IsValue(binary.Left, left) || !IsValue(binary.Right, right) || this.InExpressionTree(binary))
        return false;
      return this.Replace(binary, this.Late(binary.OperatorToken.Text, binary.Left, binary.Right));
    }

    // ---- Operators ------------------------------------------------------------------------------------

    private void Operator(SyntaxNode node) {
      if (node.FirstAncestorOrSelf<ExpressionSyntax>(e => e is BinaryExpressionSyntax or AssignmentExpressionSyntax) is AssignmentExpressionSyntax compound) {
        this.ExpandAssignment(compound);
        return;
      }
      if (node.FirstAncestorOrSelf<BinaryExpressionSyntax>() is not { } binary)
        return;
      var left = model.GetTypeInfo(binary.Left, token).Type;
      var right = model.GetTypeInfo(binary.Right, token).Type;
      var op = binary.OperatorToken.Text;
      // A method called without parentheses.
      foreach (var operand in new[] { binary.Left, binary.Right })
        if (this.IsUncalledMethod(operand)) {
          this.Replace(operand, operand + "()");
          return;
        }
      if (op == "??") {
        // The result is an Object where the two have no common type.
        if (left is { IsReferenceType: true } && left is not IErrorTypeSymbol && right is not null)
          this.Replace(new TextSpan(binary.Left.SpanStart, 0), "(object)");
        return;
      }
      if (op is "&&" or "||") {
        this.Condition(binary.Left, left);
        this.Condition(binary.Right, right);
        return;
      }
      if (this.LateArithmetic(binary, left, right))
        return;
      if (IsString(left) && IsString(right)) {
        if (op is "<" or ">" or "<=" or ">=")
          this.Replace(binary, "string.CompareOrdinal(" + binary.Left + ", " + binary.Right + ") " + op + " 0");
        else if (op is "&" or "|" or "^")
          this.Operands(binary, (o, _) => this.Conversion("ToLong", o));
        else
          this.Operands(binary, (o, _) => this.Conversion("ToDouble", o));
        return;
      }
      // VB compares a string and a character as strings.
      if (IsString(left) && right?.SpecialType == SpecialType.System_Char || IsString(right) && left?.SpecialType == SpecialType.System_Char) {
        var character = IsString(left) ? binary.Right : binary.Left;
        this.Replace(character, Operand(character) + ".ToString()");
        return;
      }
      // Beside a string, VB computes with the value it holds: a Boolean, a date, or else a Double.
      if (IsString(left) && right is not null || IsString(right) && left is not null) {
        var other = IsString(left) ? right! : left!;
        if (IsBoolean(other) && op is "==" or "!=" or "&" or "|" or "^" or "<" or ">" or "<=" or ">=")
          this.Operands(binary, (o, t) => IsString(t) ? this.Conversion("ToBoolean", o) : null);
        else if (other.SpecialType == SpecialType.System_DateTime)
          this.Operands(binary, (o, t) => IsString(t) ? this.Conversion("ToDate", o) : null);
        else if (IsComputed(other) || Underlying(other) is not null || other is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var value] } && IsNumeric(value))
          this.Operands(binary, (o, t) => op is "&" or "|" or "^" ? IsString(t) || IsFloating(t) ? this.Conversion("ToLong", o) : Underlying(t) is { } n ? "(" + n + ")" + Operand(o) : null
            : IsString(t) ? this.Conversion("ToDouble", o) : Underlying(t) is { } number ? "(" + number + ")" + Operand(o) : t?.SpecialType == SpecialType.System_Decimal ? "(double)" + Operand(o) : null);
        return;
      }
      // VB computes with the number an enum value stands for; C# only with one enum type at a time.
      if ((Underlying(left) is not null && IsNumber(right) || Underlying(right) is not null && IsNumber(left)) && !SymbolEqualityComparer.Default.Equals(left, right)) {
        this.Operands(binary, (o, t) => Underlying(t) is { } number ? "(" + number + ")" + Operand(o) : null);
        return;
      }
      // True is the number -1.
      if (IsBoolean(left) && IsComputed(right) || IsBoolean(right) && IsComputed(left)) {
        this.Operands(binary, (o, t) => IsBoolean(t) ? op is "+" or "-" or "*" or "%" or "&" or "|" or "^" ? this.Minus1(o, o == binary.Left ? binary.Right : binary.Left)
          : this.Conversion(op is "<<" or ">>" && o == binary.Left ? "ToShort" : "ToInteger", o) : Underlying(t) is { } number ? "(" + number + ")" + Operand(o) : null);
        return;
      }
      // Bits are those of whole numbers.
      if (op is "&" or "|" or "^" && IsNumeric(left) && IsNumeric(right)) {
        this.Operands(binary, (o, t) => IsFloating(t) || t?.SpecialType == SpecialType.System_UInt64 ? this.Conversion("ToLong", o) : null);
        return;
      }
      if (op is "<<" or ">>" && IsComputed(left) && IsComputed(right)) {
        if (IsFloating(left))
          this.Replace(binary.Left, this.Conversion("ToLong", binary.Left));
        if (right!.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Int16 or SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_UInt16))
          this.Replace(binary.Right, "(int)" + Operand(binary.Right));
        return;
      }
      // An unsigned Long and a signed number have no integer type in common: VB computes in Decimal.
      if (op is "+" or "-" or "*" or "%" or "==" or "!=" or "<" or "<=" or ">" or ">=" && IsIntegral(left) && IsIntegral(right) && (left!.SpecialType == SpecialType.System_UInt64 || right!.SpecialType == SpecialType.System_UInt64)) {
        this.Replace(binary.Left, "(decimal)" + Operand(binary.Left));
        return;
      }
      // Double and Decimal mix to Double in VB; C# has no implicit conversion between them.
      if (left?.SpecialType == SpecialType.System_Decimal && right?.SpecialType is SpecialType.System_Double or SpecialType.System_Single
          || right?.SpecialType == SpecialType.System_Decimal && left?.SpecialType is SpecialType.System_Double or SpecialType.System_Single)
        this.Operands(binary, (o, t) => t?.SpecialType == SpecialType.System_Decimal ? "(double)" + Operand(o) : null);
    }

    /// <summary>Rewrites the operands for which <paramref name="converted"/> has another text.</summary>
    private void Operands(BinaryExpressionSyntax binary, Func<ExpressionSyntax, ITypeSymbol?, string?> converted) {
      foreach (var operand in new[] { binary.Left, binary.Right })
        if (converted(operand, model.GetTypeInfo(operand, token).Type) is { } text)
          this.Replace(operand, text);
    }

    /// <summary>An operand of <c>AndAlso</c>, <c>OrElse</c>, which Visual Basic converts to Boolean; a nullable without a value is no True.</summary>
    private void Condition(ExpressionSyntax operand, ITypeSymbol? type) {
      if (type is null or IErrorTypeSymbol || IsBoolean(type))
        return;
      if (IsNumeric(type) || type.TypeKind == TypeKind.Enum)
        this.Replace(operand, "(" + Operand(operand) + " != 0)");
      else if (IsString(type) || IsObject(type))
        this.Replace(operand, this.Conversion("ToBoolean", operand));
      else if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [{ SpecialType: SpecialType.System_Boolean }] })
        this.Replace(operand, "(" + Operand(operand) + " == true)");
    }

    /// <summary>
    /// <c>x -= y</c> where the result does not fit <c>x</c>: written out, the operator and the conversion of its result
    /// convert like any other.
    /// </summary>
    private void ExpandAssignment(AssignmentExpressionSyntax assignment) {
      if (assignment.OperatorToken.Text is not ['+' or '-' or '*' or '/' or '%' or '&' or '|' or '^' or '<' or '>', .., '='] op || assignment.Parent is not ExpressionStatementSyntax || model.GetTypeInfo(assignment.Left, token).Type is null or IErrorTypeSymbol)
        return;
      this.Replace(assignment, assignment.Left + " = " + assignment.Left + " " + op[..^1] + " " + (Precedence(assignment.Right) >= 12 ? assignment.Right.ToString() : "(" + assignment.Right + ")"));
    }
  }
}
