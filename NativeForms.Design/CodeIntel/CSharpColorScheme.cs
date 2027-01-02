using System.Drawing;
using Microsoft.CodeAnalysis.Classification;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The colours of the code view's C# highlighting, one per Roslyn classification
/// (<see cref="ClassificationTypeNames"/>): a light and a dark palette, picked by the editor's background, and
/// overridable per classification.
/// </summary>
/// <remarks>
/// A classification without a colour of its own falls back to its family: the XML documentation parts to
/// <see cref="ClassificationTypeNames.XmlDocCommentText"/>, the regular-expression and JSON parts of a string to
/// <see cref="ClassificationTypeNames.StringLiteral"/>, the record and overloaded kinds to the class and operator
/// colours. Anything else is drawn in <see cref="Text"/>.
/// </remarks>
/// <example>
/// <code>
/// var scheme = CSharpColorScheme.For(editor.BackColor);
/// scheme[ClassificationTypeNames.LocalName] = Color.DarkCyan;
/// </code>
/// </example>
public sealed class CSharpColorScheme {
  private readonly Dictionary<string, Color> _colors;

  private CSharpColorScheme(bool isDark, Color text, Dictionary<string, Color> colors) {
    this.IsDark = isDark;
    this.Text = text;
    _colors = colors;
  }

  /// <summary>Whether this is a palette for a dark background.</summary>
  public bool IsDark { get; }

  /// <summary>The colour of plain text, identifiers without a class, operators and punctuation.</summary>
  public Color Text { get; set; }

  /// <summary>The colour of a classification, or <see cref="Text"/> when neither it nor its family has one.</summary>
  /// <param name="classification">A <see cref="ClassificationTypeNames"/> name.</param>
  /// <remarks>Setting overrides this scheme's colour for exactly that classification.</remarks>
  public Color this[string classification] {
    get => this.Resolve(classification) ?? this.Text;
    set {
      ArgumentException.ThrowIfNullOrEmpty(classification);
      _colors[classification] = value;
    }
  }

  /// <summary>The classifications this scheme has a colour of its own for.</summary>
  public IEnumerable<string> Classifications => _colors.Keys;

  /// <summary>The colour of a classification, its family's, or <see langword="null"/> when it is drawn as plain text.</summary>
  /// <param name="classification">A <see cref="ClassificationTypeNames"/> name.</param>
  /// <returns>The colour, or <see langword="null"/>.</returns>
  public Color? Resolve(string classification) {
    if (_colors.TryGetValue(classification, out var color))
      return color;

    string? family = classification switch {
      ClassificationTypeNames.RecordClassName => ClassificationTypeNames.ClassName,
      ClassificationTypeNames.RecordStructName => ClassificationTypeNames.StructName,
      ClassificationTypeNames.OperatorOverloaded => ClassificationTypeNames.Operator,
      ClassificationTypeNames.ModuleName => ClassificationTypeNames.ClassName,
      _ when classification.StartsWith("xml doc comment", StringComparison.Ordinal) => ClassificationTypeNames.XmlDocCommentText,
      _ when classification.StartsWith("regex", StringComparison.Ordinal) || classification.StartsWith("json", StringComparison.Ordinal)
        => ClassificationTypeNames.StringLiteral,
      _ => null,
    };
    return family is not null && _colors.TryGetValue(family, out color) ? color : null;
  }

  /// <summary>A copy, so overrides in one editor do not reach another.</summary>
  /// <returns>An independent scheme with the same colours.</returns>
  public CSharpColorScheme Clone() => new(this.IsDark, this.Text, new(_colors, StringComparer.Ordinal));

  /// <summary>The light palette (Visual Studio's light theme).</summary>
  /// <returns>A new scheme.</returns>
  public static CSharpColorScheme CreateLight() {
    var type = Color.FromArgb(0x2B, 0x91, 0xAF);
    var variable = Color.FromArgb(0x1F, 0x37, 0x7F);
    var member = Color.FromArgb(0x00, 0x10, 0x80);
    var grey = Color.FromArgb(0x80, 0x80, 0x80);
    return new(false, Color.Black, new(StringComparer.Ordinal) {
      [ClassificationTypeNames.Keyword] = Color.FromArgb(0x00, 0x00, 0xFF),
      [ClassificationTypeNames.ControlKeyword] = Color.FromArgb(0x8F, 0x08, 0xC4),
      [ClassificationTypeNames.ClassName] = type,
      [ClassificationTypeNames.StructName] = type,
      [ClassificationTypeNames.InterfaceName] = type,
      [ClassificationTypeNames.EnumName] = type,
      [ClassificationTypeNames.DelegateName] = type,
      [ClassificationTypeNames.TypeParameterName] = type,
      [ClassificationTypeNames.MethodName] = Color.FromArgb(0x74, 0x53, 0x1F),
      [ClassificationTypeNames.ExtensionMethodName] = Color.FromArgb(0x74, 0x53, 0x1F),
      [ClassificationTypeNames.PropertyName] = member,
      [ClassificationTypeNames.EventName] = member,
      [ClassificationTypeNames.FieldName] = member,
      [ClassificationTypeNames.ConstantName] = member,
      [ClassificationTypeNames.EnumMemberName] = member,
      [ClassificationTypeNames.LocalName] = variable,
      [ClassificationTypeNames.ParameterName] = variable,
      [ClassificationTypeNames.StringLiteral] = Color.FromArgb(0xA3, 0x15, 0x15),
      [ClassificationTypeNames.VerbatimStringLiteral] = Color.FromArgb(0x80, 0x00, 0x00),
      [ClassificationTypeNames.StringEscapeCharacter] = Color.FromArgb(0xB7, 0x76, 0xFB),
      [ClassificationTypeNames.NumericLiteral] = Color.FromArgb(0x09, 0x86, 0x58),
      [ClassificationTypeNames.Comment] = Color.FromArgb(0x00, 0x80, 0x00),
      [ClassificationTypeNames.XmlDocCommentText] = grey,
      [ClassificationTypeNames.PreprocessorKeyword] = grey,
      [ClassificationTypeNames.PreprocessorText] = grey,
      [ClassificationTypeNames.ExcludedCode] = grey,
      [ClassificationTypeNames.Operator] = Color.Black,
    });
  }

  /// <summary>The dark palette (Visual Studio's dark theme).</summary>
  /// <returns>A new scheme.</returns>
  public static CSharpColorScheme CreateDark() {
    var member = Color.FromArgb(0xDC, 0xDC, 0xDC);
    var variable = Color.FromArgb(0x9C, 0xDC, 0xFE);
    var grey = Color.FromArgb(0x9B, 0x9B, 0x9B);
    return new(true, Color.FromArgb(0xDC, 0xDC, 0xDC), new(StringComparer.Ordinal) {
      [ClassificationTypeNames.Keyword] = Color.FromArgb(0x56, 0x9C, 0xD6),
      [ClassificationTypeNames.ControlKeyword] = Color.FromArgb(0xD8, 0xA0, 0xDF),
      [ClassificationTypeNames.ClassName] = Color.FromArgb(0x4E, 0xC9, 0xB0),
      [ClassificationTypeNames.StructName] = Color.FromArgb(0x86, 0xC6, 0x91),
      [ClassificationTypeNames.InterfaceName] = Color.FromArgb(0xB8, 0xD7, 0xA3),
      [ClassificationTypeNames.EnumName] = Color.FromArgb(0xB8, 0xD7, 0xA3),
      [ClassificationTypeNames.DelegateName] = Color.FromArgb(0x4E, 0xC9, 0xB0),
      [ClassificationTypeNames.TypeParameterName] = Color.FromArgb(0xB8, 0xD7, 0xA3),
      [ClassificationTypeNames.MethodName] = Color.FromArgb(0xDC, 0xDC, 0xAA),
      [ClassificationTypeNames.ExtensionMethodName] = Color.FromArgb(0xDC, 0xDC, 0xAA),
      [ClassificationTypeNames.PropertyName] = member,
      [ClassificationTypeNames.EventName] = member,
      [ClassificationTypeNames.FieldName] = member,
      [ClassificationTypeNames.ConstantName] = member,
      [ClassificationTypeNames.EnumMemberName] = member,
      [ClassificationTypeNames.LocalName] = variable,
      [ClassificationTypeNames.ParameterName] = variable,
      [ClassificationTypeNames.StringLiteral] = Color.FromArgb(0xD6, 0x9D, 0x85),
      [ClassificationTypeNames.VerbatimStringLiteral] = Color.FromArgb(0xD6, 0x9D, 0x85),
      [ClassificationTypeNames.StringEscapeCharacter] = Color.FromArgb(0xFF, 0xD6, 0x8F),
      [ClassificationTypeNames.NumericLiteral] = Color.FromArgb(0xB5, 0xCE, 0xA8),
      [ClassificationTypeNames.Comment] = Color.FromArgb(0x57, 0xA6, 0x4A),
      [ClassificationTypeNames.XmlDocCommentText] = Color.FromArgb(0x60, 0x8B, 0x4E),
      [ClassificationTypeNames.PreprocessorKeyword] = grey,
      [ClassificationTypeNames.PreprocessorText] = grey,
      [ClassificationTypeNames.ExcludedCode] = grey,
      [ClassificationTypeNames.Operator] = Color.FromArgb(0xB4, 0xB4, 0xB4),
    });
  }

  /// <summary>The palette for a background: dark below half luminance, light otherwise (and for an unset colour).</summary>
  /// <param name="background">The editor's background colour.</param>
  /// <returns>A new scheme.</returns>
  public static CSharpColorScheme For(Color background) =>
    background.A > 0 && (0.2126 * background.R) + (0.7152 * background.G) + (0.0722 * background.B) < 128 ? CreateDark() : CreateLight();
}
