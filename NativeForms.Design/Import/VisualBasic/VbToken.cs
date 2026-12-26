namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>The lexical class of a <see cref="VbToken"/>.</summary>
internal enum VbTokenKind {
  EndOfFile,
  /// <summary>A line end that terminates a statement. Implicit continuation leaves it in the stream; the parser steps over it.</summary>
  EndOfLine,
  /// <summary>The statement separator <c>:</c>.</summary>
  Colon,
  Identifier,
  /// <summary>A reserved word; <see cref="VbToken.Keyword"/> holds its canonical spelling.</summary>
  Keyword,
  IntegerLiteral,
  FloatingLiteral,
  DecimalLiteral,
  StringLiteral,
  CharacterLiteral,
  DateLiteral,
  /// <summary><c>$"…{expression}…"</c>; <see cref="VbToken.Parts"/> holds the pieces.</summary>
  InterpolatedString,
  /// <summary>An XML literal; <see cref="VbToken.Xml"/> holds its structure.</summary>
  XmlLiteral,
  /// <summary>An XML axis property (VB spec 11.24): <c>.&lt;name&gt;</c>, <c>...&lt;name&gt;</c>, <c>.@name</c> or
  /// <c>.@&lt;name&gt;</c>; <see cref="VbToken.Identifier"/> holds the XML name.</summary>
  XmlAxis,
  /// <summary>An operator or punctuator; <see cref="VbToken.Text"/> says which.</summary>
  Punctuation,
  /// <summary>A character no rule accepts.</summary>
  Bad,
}

/// <summary>What a piece of <see cref="VbTrivia"/> is.</summary>
internal enum VbTriviaKind {
  Whitespace,
  /// <summary>A <c>'</c> or <c>REM</c> comment, up to the line end.</summary>
  Comment,
  /// <summary>A <c>'''</c> documentation comment line.</summary>
  DocumentationComment,
  /// <summary>An explicit continuation: <c>_</c>, optional comment, and the line end.</summary>
  LineContinuation,
  /// <summary>A preprocessing directive line (<c>#If</c>, <c>#Region</c>, …) without its line end.</summary>
  Directive,
  /// <summary>Source text that an <c>#If</c> evaluated at conversion time excludes.</summary>
  DisabledText,
  /// <summary>The line end after a directive or disabled text.</summary>
  DirectiveLineEnd,
}

/// <summary>Text the parser does not see: whitespace, comments, continuations and directives.</summary>
internal readonly record struct VbTrivia(VbTriviaKind Kind, int Start, int Length);

/// <summary>The VB.NET type a literal or a type character denotes.</summary>
internal enum VbLiteralType {
  None,
  Integer,
  Long,
  Short,
  UInteger,
  ULong,
  UShort,
  Single,
  Double,
  Decimal,
  String,
  Char,
  Date,
}

/// <summary>One piece of an interpolated string: literal text, or an embedded expression with its alignment and format.</summary>
internal sealed record VbInterpolationPart(string? Text, int ExpressionStart, int ExpressionLength, string? Alignment, string? Format);

/// <summary>
/// One token of VB.NET source with its leading trivia. Every character of the source belongs to exactly one
/// token's trivia or text, so the tokens of a file concatenate to the file (<see cref="VbLexer.FullText"/>).
/// </summary>
internal sealed class VbToken {
  internal required VbTokenKind Kind { get; init; }
  /// <summary>Where the token's text starts in the source.</summary>
  internal required int Start { get; init; }
  internal required int Length { get; init; }
  /// <summary>Where its leading trivia starts.</summary>
  internal required int FullStart { get; init; }
  /// <summary>The 1-based line of the token's text.</summary>
  internal required int Line { get; init; }
  /// <summary>The 1-based column of the token's text.</summary>
  internal required int Column { get; init; }
  /// <summary>The source text of the token, without trivia.</summary>
  internal required string Text { get; init; }
  internal VbTrivia[] Leading { get; init; } = [];
  /// <summary>The canonical spelling of a keyword (<c>AndAlso</c> for <c>andalso</c>).</summary>
  internal string? Keyword { get; init; }
  /// <summary>An identifier's name without brackets and type character.</summary>
  internal string? Identifier { get; init; }
  /// <summary>Whether an identifier was written in brackets (<c>[Next]</c>).</summary>
  internal bool Escaped { get; init; }
  /// <summary>The type character of an identifier or the suffix of a literal (<c>%</c>, <c>UL</c>, …).</summary>
  internal string? TypeCharacter { get; init; }
  /// <summary>The value of a literal: <see cref="ulong"/>, <see cref="double"/>, <see cref="decimal"/>, <see cref="string"/>, <see cref="char"/> or <see cref="DateTime"/>.</summary>
  internal object? Value { get; init; }
  internal VbLiteralType LiteralType { get; init; }
  /// <summary>Whether an integer literal was written in hexadecimal, octal or binary (<c>&amp;H</c>, <c>&amp;O</c>, <c>&amp;B</c>).</summary>
  internal char Radix { get; init; }
  internal IReadOnlyList<VbInterpolationPart>? Parts { get; init; }
  /// <summary>The structure of an <see cref="VbTokenKind.XmlLiteral"/>.</summary>
  internal VbXmlNode? Xml { get; init; }

  internal bool Is(string punctuation) => this.Kind == VbTokenKind.Punctuation && this.Text == punctuation;

  internal bool IsKeyword(string keyword) => this.Kind == VbTokenKind.Keyword && this.Keyword == keyword;

  /// <summary>A keyword, or an identifier that is a contextual keyword here (<c>From</c>, <c>Custom</c>, <c>Async</c>, …).</summary>
  internal bool IsWord(string word) => this.Kind == VbTokenKind.Keyword && this.Keyword == word
    || this.Kind == VbTokenKind.Identifier && !this.Escaped && this.TypeCharacter is null && string.Equals(this.Identifier, word, StringComparison.OrdinalIgnoreCase);

  internal bool IsTerminator => this.Kind is VbTokenKind.EndOfLine or VbTokenKind.Colon or VbTokenKind.EndOfFile;

  public override string ToString() => this.Kind + " " + this.Text;
}
