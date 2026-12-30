using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

internal enum VbDirectiveKind {
  Unknown,
  If,
  ElseIf,
  Else,
  EndIf,
  Const,
  Region,
  EndRegion,
  ExternalSource,
  EndExternalSource,
  ExternalChecksum,
  DisableWarning,
  EnableWarning,
}

/// <summary>A preprocessing directive line (VB spec chapter 3) and its conditional compilation expressions.</summary>
internal sealed record VbDirective(VbDirectiveKind Kind, string Condition, string? Name) {
  internal static VbDirective Parse(string line) {
    var text = StripComment(line.Trim()).TrimStart('#').Trim();
    var space = text.IndexOfAny([' ', '\t', '(']);
    var word = (space < 0 ? text : text[..space]).ToUpperInvariant();
    var rest = space < 0 ? "" : text[space..].Trim();
    switch (word) {
      case "IF":
      case "ELSEIF":
        if (rest.EndsWith("Then", StringComparison.OrdinalIgnoreCase) && (rest.Length == 4 || !VbLexer.IsIdentifierPart(rest[^5])))
          rest = rest[..^4].TrimEnd();
        return new(word == "IF" ? VbDirectiveKind.If : VbDirectiveKind.ElseIf, rest, null);
      case "ELSE":
        if (rest.StartsWith("If", StringComparison.OrdinalIgnoreCase))
          goto case "ELSEIF";
        return new(VbDirectiveKind.Else, "", null);
      case "ENDIF":
        return new(VbDirectiveKind.EndIf, "", null);
      case "END": {
        var what = rest.ToUpperInvariant();
        return new(what switch {
          "IF" => VbDirectiveKind.EndIf,
          "REGION" => VbDirectiveKind.EndRegion,
          "EXTERNALSOURCE" => VbDirectiveKind.EndExternalSource,
          _ => VbDirectiveKind.Unknown,
        }, "", null);
      }
      case "CONST": {
        var equals = rest.IndexOf('=');
        return equals < 0 ? new(VbDirectiveKind.Unknown, rest, null) : new(VbDirectiveKind.Const, rest[(equals + 1)..].Trim(), rest[..equals].Trim());
      }
      case "REGION":
        return new(VbDirectiveKind.Region, "", Unquote(rest));
      case "EXTERNALSOURCE":
        return new(VbDirectiveKind.ExternalSource, rest, null);
      case "EXTERNALCHECKSUM":
        return new(VbDirectiveKind.ExternalChecksum, rest, null);
      case "DISABLE":
        return new(VbDirectiveKind.DisableWarning, rest.StartsWith("Warning", StringComparison.OrdinalIgnoreCase) ? rest[7..].Trim() : rest, null);
      case "ENABLE":
        return new(VbDirectiveKind.EnableWarning, rest.StartsWith("Warning", StringComparison.OrdinalIgnoreCase) ? rest[7..].Trim() : rest, null);
      default:
        return new(VbDirectiveKind.Unknown, text, null);
    }
  }

  private static string Unquote(string text) {
    text = text.Trim();
    return text.Length >= 2 && text[0] == '"' && text[^1] == '"' ? text[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal) : text;
  }

  private static string StripComment(string line) {
    var quoted = false;
    for (var i = 0; i < line.Length; ++i) {
      if (line[i] == '"')
        quoted = !quoted;
      else if (!quoted && line[i] is '\'' or '\u2018' or '\u2019')
        return line[..i].TrimEnd();
    }
    return line;
  }

  /// <summary>Whether a condition uses only symbols, <c>Not</c>, <c>And</c>, <c>Or</c>, <c>Xor</c>, <c>True</c>, <c>False</c> and parentheses, so C# <c>#if</c> can express it.</summary>
  internal static bool IsSymbolic(string condition) {
    var tokens = VbLexer.Tokenize(condition);
    if (tokens.Count <= 1)
      return false;
    foreach (var token in tokens)
      switch (token.Kind) {
        case VbTokenKind.EndOfFile:
        case VbTokenKind.Identifier when token.TypeCharacter is null:
        case VbTokenKind.Keyword when token.Keyword is "Not" or "And" or "AndAlso" or "Or" or "OrElse" or "Xor" or "True" or "False":
        case VbTokenKind.Punctuation when token.Text is "(" or ")":
          continue;
        default:
          return false;
      }
    return true;
  }

  /// <summary>The C# <c>#if</c> spelling of a symbolic condition.</summary>
  internal static string ToCSharp(string condition) {
    var sb = new StringBuilder();
    foreach (var token in VbLexer.Tokenize(condition)) {
      var text = token.Kind switch {
        VbTokenKind.Keyword => token.Keyword switch {
          "Not" => "!", "And" or "AndAlso" => " && ", "Or" or "OrElse" => " || ", "Xor" => " != ", "True" => "true", "False" => "false", _ => token.Text,
        },
        VbTokenKind.Identifier => token.Identifier!,
        _ => token.Text,
      };
      sb.Append(text);
    }
    return sb.ToString().Trim();
  }

  /// <summary>Evaluates a condition as a Boolean (VB spec 3.1); an undefined constant is <c>Nothing</c>.</summary>
  internal static bool Evaluate(string condition, IReadOnlyDictionary<string, object?> constants) => ToBoolean(Value(condition, constants));

  internal static object? Value(string expression, IReadOnlyDictionary<string, object?> constants) {
    var tokens = VbLexer.Tokenize(expression).Where(t => t.Kind != VbTokenKind.EndOfLine).ToList();
    var p = 0;
    try {
      return Or();
    } catch (FormatException) {
      return null;
    } catch (InvalidCastException) {
      return null;
    }

    VbToken Peek() => tokens[Math.Min(p, tokens.Count - 1)];
    object? Or() {
      var left = And();
      while (Peek() is { Kind: VbTokenKind.Keyword, Keyword: "Or" or "OrElse" or "Xor" } op) {
        ++p;
        var right = And();
        left = op.Keyword == "Xor" ? ToBoolean(left) ^ ToBoolean(right) : ToBoolean(left) || ToBoolean(right);
      }
      return left;
    }
    object? And() {
      var left = Not();
      while (Peek() is { Kind: VbTokenKind.Keyword, Keyword: "And" or "AndAlso" }) {
        ++p;
        var right = Not();
        left = ToBoolean(left) && ToBoolean(right);
      }
      return left;
    }
    object? Not() {
      if (Peek().IsKeyword("Not")) {
        ++p;
        return !ToBoolean(Not());
      }
      return Compare();
    }
    object? Compare() {
      var left = Additive();
      while (Peek() is { Kind: VbTokenKind.Punctuation, Text: "=" or "<>" or "<" or ">" or "<=" or ">=" } op) {
        ++p;
        var right = Additive();
        var order = left is string || right is string
          ? string.CompareOrdinal(ToText(left), ToText(right))
          : ToNumber(left).CompareTo(ToNumber(right));
        left = op.Text switch {
          "=" => order == 0, "<>" => order != 0, "<" => order < 0, ">" => order > 0, "<=" => order <= 0, _ => order >= 0,
        };
      }
      return left;
    }
    object? Additive() {
      var left = Multiplicative();
      while (Peek() is { Kind: VbTokenKind.Punctuation, Text: "+" or "-" or "&" } op) {
        ++p;
        var right = Multiplicative();
        left = op.Text == "&" || op.Text == "+" && left is string && right is string ? ToText(left) + ToText(right)
          : op.Text == "+" ? ToNumber(left) + ToNumber(right) : ToNumber(left) - ToNumber(right);
      }
      return left;
    }
    object? Multiplicative() {
      var left = Unary();
      while (Peek() is { Kind: VbTokenKind.Punctuation, Text: "*" or "/" } op) {
        ++p;
        var right = Unary();
        left = op.Text == "*" ? ToNumber(left) * ToNumber(right) : ToNumber(left) / ToNumber(right);
      }
      return left;
    }
    object? Unary() {
      if (Peek().Is("-")) {
        ++p;
        return -ToNumber(Unary());
      }
      var token = Peek();
      ++p;
      switch (token.Kind) {
        case VbTokenKind.IntegerLiteral:
          return (double)(ulong)token.Value!;
        case VbTokenKind.FloatingLiteral:
          return (double)token.Value!;
        case VbTokenKind.StringLiteral:
          return token.Value;
        case VbTokenKind.Keyword when token.Keyword == "True":
          return true;
        case VbTokenKind.Keyword when token.Keyword is "False" or "Nothing":
          return token.Keyword == "False" ? false : null;
        case VbTokenKind.Identifier:
          return constants.TryGetValue(token.Identifier!, out var value) ? value : null;
        case VbTokenKind.Punctuation when token.Text == "(": {
          var inner = Or();
          if (Peek().Is(")"))
            ++p;
          return inner;
        }
        default:
          throw new FormatException();
      }
    }
  }

  private static bool ToBoolean(object? value) => value switch {
    null => false,
    bool b => b,
    double d => d != 0,
    string s => bool.TryParse(s, out var b) ? b : double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d != 0,
    _ => false,
  };

  private static double ToNumber(object? value) => value switch {
    null => 0,
    bool b => b ? -1 : 0,
    double d => d,
    string s => double.Parse(s, CultureInfo.InvariantCulture),
    _ => 0,
  };

  private static string ToText(object? value) => value switch {
    null => "",
    bool b => b ? "True" : "False",
    double d => d.ToString(CultureInfo.InvariantCulture),
    _ => value.ToString() ?? "",
  };
}
