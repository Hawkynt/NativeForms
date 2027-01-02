using System.Drawing;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Converts a property value between its code form (<see cref="DesignValue"/>) and its <c>.resx</c> form,
/// the text WinForms' type converters write: <c>75, 23</c> for a size, <c>Top, Left</c> for flags,
/// <c>Segoe UI, 9pt, style=Bold</c> for a font, a colour by name or as <c>r, g, b</c> (#231).
/// </summary>
public static class DesignResourceValue {
  private const string ToolkitAssembly = "Hawkynt.NativeForms";
  private const string DrawingAssembly = "System.Drawing";
  private static readonly CultureInfo _Invariant = CultureInfo.InvariantCulture;

  /// <summary>Whether a value can live in a <c>.resx</c> file: no <c>null</c>, no reference to another component.</summary>
  public static bool CanStore(DesignValue value) {
    ArgumentNullException.ThrowIfNull(value);
    try {
      return ToEntry("x", value) is not null;
    } catch (ArgumentException) {
      return false;
    }
  }

  /// <summary>The <c>.resx</c> row for a value.</summary>
  /// <param name="key">The row name (<c>button1.Text</c>).</param>
  /// <param name="value">The value.</param>
  /// <exception cref="ArgumentException">The value has no <c>.resx</c> form (<c>null</c>, a component reference, an expression outside the subset).</exception>
  public static ResxEntry ToEntry(string key, DesignValue value) {
    ArgumentException.ThrowIfNullOrEmpty(key);
    ArgumentNullException.ThrowIfNull(value);
    value = value.Plain;
    var expression = SyntaxFactory.ParseExpression(value.Code);
    return value.Kind switch {
      DesignValueKind.Literal => Literal(key, expression),
      DesignValueKind.Enum => Typed(key, string.Join(", ", EnumMembers(expression, out var type)), EnumTypeName(type)),
      DesignValueKind.Color => Typed(key, ColorText(expression), $"System.Drawing.Color, {DrawingAssembly}"),
      DesignValueKind.Constructed => Constructed(key, (ObjectCreationExpressionSyntax)Unwrap(expression)),
      _ => throw new ArgumentException($"'{value.Code}' cannot be stored in a resource file.", nameof(value)),
    };
  }

  /// <summary>The code form of a <c>.resx</c> row, or <see langword="null"/> when it has none (a file, a byte array, an unknown type).</summary>
  public static DesignValue? FromEntry(ResxEntry entry) {
    ArgumentNullException.ThrowIfNull(entry);
    if (entry.Value is not { } text || entry.Kind is not (ResxValueKind.String or ResxValueKind.Primitive or ResxValueKind.Typed))
      return null;

    var type = entry.TypeFullName;
    if (type is null or "System.String")
      return DesignValue.String(text);

    var simple = type[(type.LastIndexOf('.') + 1)..];
    try {
      return type switch {
        "System.Boolean" => bool.TryParse(text.Trim(), out var b) ? DesignValue.Bool(b) : null,
        "System.Char" => text.Length == 1 ? new(DesignValueKind.Literal, SymbolDisplay.FormatLiteral(text[0], quote: true)) : null,
        "System.Int32" or "System.Int16" or "System.Byte" or "System.SByte" or "System.UInt16"
          => int.TryParse(text.Trim(), NumberStyles.Integer, _Invariant, out var i) ? DesignValue.Int(i) : null,
        "System.Int64" => Number(text, "L"),
        "System.UInt32" => Number(text, "U"),
        "System.UInt64" => Number(text, "UL"),
        "System.Single" => Number(text, "F"),
        "System.Double" => Number(text, "D"),
        "System.Decimal" => Number(text, "M"),
        "System.Drawing.Point" or "System.Drawing.Size" or "System.Drawing.Rectangle" => Numbers(simple, text, integer: true),
        "System.Drawing.PointF" or "System.Drawing.SizeF" or "System.Drawing.RectangleF" => Numbers(simple, text, integer: false),
        "System.Drawing.Color" => Color(text),
        _ when simple == "Padding" => Padding(text),
        _ when simple == "Font" => Font(text),
        _ => Enum(simple, text),
      };
    } catch (FormatException) {
      return null;
    }
  }

  private static ResxEntry Typed(string key, string text, string typeName) => new(key, text, TypeName: typeName);

  private static ExpressionSyntax Unwrap(ExpressionSyntax expression) => expression switch {
    ParenthesizedExpressionSyntax p => Unwrap(p.Expression),
    CastExpressionSyntax c => Unwrap(c.Expression),
    _ => expression,
  };

  private static ResxEntry Literal(string key, ExpressionSyntax expression) {
    var negative = false;
    expression = Unwrap(expression);
    if (expression is PrefixUnaryExpressionSyntax { Operand: LiteralExpressionSyntax operand } unary) {
      negative = unary.IsKind(SyntaxKind.UnaryMinusExpression);
      expression = operand;
    }

    var token = ((LiteralExpressionSyntax)expression).Token;
    var sign = negative ? "-" : "";
    return token.Value switch {
      string s => ResxEntry.String(key, s),
      bool b => Typed(key, b ? "True" : "False", "System.Boolean, mscorlib"),
      char c => Typed(key, c.ToString(), "System.Char, mscorlib"),
      int i => Typed(key, sign + i.ToString(_Invariant), "System.Int32, mscorlib"),
      long l => Typed(key, sign + l.ToString(_Invariant), "System.Int64, mscorlib"),
      uint u => Typed(key, u.ToString(_Invariant), "System.UInt32, mscorlib"),
      ulong u => Typed(key, u.ToString(_Invariant), "System.UInt64, mscorlib"),
      float f => Typed(key, sign + f.ToString("R", _Invariant), "System.Single, mscorlib"),
      double d => Typed(key, sign + d.ToString("R", _Invariant), "System.Double, mscorlib"),
      decimal m => Typed(key, sign + m.ToString(_Invariant), "System.Decimal, mscorlib"),
      _ => throw new ArgumentException($"'{expression}' cannot be stored in a resource file."),
    };
  }

  /// <summary>The members of <c>A.X | A.Y</c>, and the type they belong to.</summary>
  private static List<string> EnumMembers(ExpressionSyntax expression, out string type) {
    List<string> members = [];
    var found = "";
    void Walk(ExpressionSyntax e) {
      switch (Unwrap(e)) {
        case BinaryExpressionSyntax b:
          Walk(b.Left);
          Walk(b.Right);
          break;
        case MemberAccessExpressionSyntax m:
          members.Add(m.Name.Identifier.ValueText);
          found = m.Expression.ToString();
          break;
        default:
          throw new ArgumentException($"'{e}' is not an enum member.");
      }
    }

    Walk(expression);
    type = found.StartsWith("global::", StringComparison.Ordinal) ? found[8..] : found;
    return members;
  }

  /// <summary>The assembly-qualified name of a toolkit enum, from its simple or full name.</summary>
  private static string EnumTypeName(string type) {
    var full = type.Contains('.')
      ? type
      : ToolkitCatalog.Catalog.EnumTypes.FirstOrDefault(n => n.EndsWith("." + type, StringComparison.Ordinal)) ?? $"{ToolkitAssembly}.{type}";
    return full.StartsWith(ToolkitAssembly + ".", StringComparison.Ordinal) ? $"{full}, {ToolkitAssembly}" : full;
  }

  private static string ColorText(ExpressionSyntax expression) {
    switch (Unwrap(expression)) {
      case MemberAccessExpressionSyntax member:
        return member.Name.Identifier.ValueText;
      case InvocationExpressionSyntax invocation:
        var parts = invocation.ArgumentList.Arguments.Select(a => ConstantInt(a.Expression)).ToList();
        return parts.Count == 4 && parts[0] == 255 ? string.Join(", ", parts.Skip(1)) : string.Join(", ", parts);
      default:
        throw new ArgumentException($"'{expression}' is not a colour.");
    }
  }

  private static ResxEntry Constructed(string key, ObjectCreationExpressionSyntax creation) {
    var type = DesignValue.LastIdentifier(creation.Type);
    var arguments = creation.ArgumentList!.Arguments.Select(a => Unwrap(a.Expression)).ToList();
    switch (type) {
      case "Point" or "Size" or "Rectangle" or "PointF" or "SizeF" or "RectangleF":
        return Typed(key, string.Join(", ", arguments.Select(NumberText)), $"System.Drawing.{type}, {DrawingAssembly}");
      case "Padding":
        var values = arguments.Select(NumberText).ToList();
        return Typed(key, string.Join(", ", values.Count == 1 ? [values[0], values[0], values[0], values[0]] : values), $"{ToolkitAssembly}.Padding, {ToolkitAssembly}");
      case "Font":
        var family = arguments[0] is LiteralExpressionSyntax { Token.Value: string name } ? name : throw new ArgumentException("A font needs a family name.");
        var text = $"{family}, {NumberText(arguments[1])}pt";
        if (arguments.Count > 2)
          text += ", style=" + string.Join(", ", EnumMembers(arguments[2], out _));

        return Typed(key, text, $"{ToolkitAssembly}.Drawing.Font, {ToolkitAssembly}");
      default:
        throw new ArgumentException($"'{creation}' cannot be stored in a resource file.");
    }
  }

  private static string NumberText(ExpressionSyntax expression) {
    expression = Unwrap(expression);
    var negative = expression is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression };
    if (expression is PrefixUnaryExpressionSyntax { Operand: var operand })
      expression = operand;

    var value = ((LiteralExpressionSyntax)expression).Token.Value;
    var text = value switch {
      float f => f.ToString("R", _Invariant),
      double d => d.ToString("R", _Invariant),
      decimal m => m.ToString(_Invariant),
      IFormattable n => n.ToString(null, _Invariant),
      _ => throw new ArgumentException($"'{expression}' is not a number."),
    };
    return negative ? "-" + text : text;
  }

  private static int ConstantInt(ExpressionSyntax expression) => int.Parse(NumberText(expression), NumberStyles.Integer, _Invariant);

  private static DesignValue Number(string text, string suffix) {
    var trimmed = text.Trim();
    if (!decimal.TryParse(trimmed, NumberStyles.Float, _Invariant, out _))
      throw new FormatException();

    return new(DesignValueKind.Literal, trimmed + suffix);
  }

  private static string[] Split(string text) => [.. text.Split(',').Select(p => p.Trim())];

  private static DesignValue Numbers(string type, string text, bool integer) {
    var parts = Split(text);
    if (parts.Length != (type.StartsWith("Rectangle", StringComparison.Ordinal) ? 4 : 2))
      throw new FormatException();

    var code = parts.Select(p => integer
      ? int.Parse(p, NumberStyles.Integer, _Invariant).ToString(_Invariant)
      : float.Parse(p, NumberStyles.Float, _Invariant).ToString("R", _Invariant) + "F");
    return new(DesignValueKind.Constructed, $"new {type}({string.Join(", ", code)})");
  }

  private static DesignValue Padding(string text) {
    var parts = Split(text).Select(p => int.Parse(p, NumberStyles.Integer, _Invariant)).ToList();
    if (parts.Count is not (1 or 4))
      throw new FormatException();

    return new(DesignValueKind.Constructed, parts.Count == 1 || parts.Distinct().Count() == 1
      ? $"new Padding({parts[0].ToString(_Invariant)})"
      : $"new Padding({string.Join(", ", parts.Select(p => p.ToString(_Invariant)))})");
  }

  private static DesignValue? Color(string text) {
    var parts = Split(text);
    if (parts.Length is 3 or 4) {
      var numbers = parts.Select(p => int.Parse(p, NumberStyles.Integer, _Invariant)).ToList();
      return new(DesignValueKind.Color, $"Color.FromArgb({string.Join(", ", numbers.Select(n => n.ToString(_Invariant)))})");
    }

    if (parts.Length != 1 || !CodeNames.IsValid(parts[0]))
      return null;

    var name = parts[0];
    var system = System.Enum.TryParse<KnownColor>(name, out var known) && System.Drawing.Color.FromKnownColor(known).IsSystemColor;
    return new(DesignValueKind.Color, $"{(system ? "SystemColors" : "Color")}.{name}");
  }

  /// <summary>Font size units and their points, pixels taken at 96 DPI as on a WinForms default screen.</summary>
  private static readonly (string Suffix, float Points)[] _Units = [
    ("pt", 1f), ("px", 0.75f), ("display", 0.75f), ("world", 0.75f), ("in", 72f), ("mm", 72f / 25.4f), ("doc", 72f / 300f),
  ];

  private static DesignValue? Font(string text) {
    // "Segoe UI, 9pt" or "Segoe UI, 9.75pt, style=Bold, Italic".
    var style = text.IndexOf("style=", StringComparison.OrdinalIgnoreCase);
    var head = Split(style < 0 ? text : text[..style].TrimEnd().TrimEnd(','));
    if (head.Length < 2)
      return null;

    // FontConverter writes the unit after the size: pt, px, in, mm, doc, world or display (#475).
    var (size, scale) = _Units.FirstOrDefault(u => head[1].EndsWith(u.Suffix, StringComparison.OrdinalIgnoreCase)) is ({ } suffix, var factor)
      ? (head[1][..^suffix.Length].TrimEnd(), factor)
      : (head[1], 1f);
    var points = (float.Parse(size, NumberStyles.Float, _Invariant) * scale).ToString("R", _Invariant) + "F";
    var code = $"new Font({SymbolDisplay.FormatLiteral(head[0], quote: true)}, {points}";
    if (style >= 0) {
      var styles = Split(text[(style + 6)..]).Where(s => s.Length > 0).ToList();
      if (styles.Count > 0)
        code += ", " + string.Join(" | ", styles.Select(s => "FontStyle." + s));
    }

    return new(DesignValueKind.Constructed, code + ")");
  }

  private static DesignValue? Enum(string type, string text) {
    var members = Split(text).Where(m => m.Length > 0).ToArray();
    return members.Length > 0 && members.All(CodeNames.IsValid) ? DesignValue.Enum(type, members) : null;
  }
}
