using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// The lexical grammar of the Visual Basic Language Specification (chapter 2): case-insensitive keywords,
/// <c>[escaped]</c> identifiers with type characters, <c>&amp;H</c>/<c>&amp;O</c>/<c>&amp;B</c> and suffixed
/// numbers, <c>""</c>-escaped and typographic-quote strings, <c>"x"c</c> characters, <c>#…#</c> dates,
/// interpolated strings, comments, explicit <c>_</c> continuations and preprocessing directives.
/// </summary>
/// <remarks>
/// A line end is a token. Implicit line continuation depends on the grammar, so the parser steps over the
/// <see cref="VbTokenKind.EndOfLine"/> tokens where the specification allows a break (VB spec 13.3.2).
/// <c>#If</c> blocks whose condition names only symbols stay in the token stream with their directives as
/// trivia, so the converter can keep them as C# <c>#if</c>; any other condition (<c>_MyType = "Console"</c>)
/// is evaluated against <see cref="VbLexerOptions.Constants"/> and the excluded branch becomes trivia.
/// </remarks>
internal sealed class VbLexer {
  internal static readonly HashSet<string> ReservedWords = new(StringComparer.OrdinalIgnoreCase) {
    "AddHandler", "AddressOf", "Alias", "And", "AndAlso", "As", "Boolean", "ByRef", "Byte", "ByVal", "Call", "Case", "Catch",
    "CBool", "CByte", "CChar", "CDate", "CDbl", "CDec", "Char", "CInt", "Class", "CLng", "CObj", "Const", "Continue", "CSByte",
    "CShort", "CSng", "CStr", "CType", "CUInt", "CULng", "CUShort", "Date", "Decimal", "Declare", "Default", "Delegate", "Dim",
    "DirectCast", "Do", "Double", "Each", "Else", "ElseIf", "End", "EndIf", "Enum", "Erase", "Error", "Event", "Exit", "False",
    "Finally", "For", "Friend", "Function", "Get", "GetType", "GetXmlNamespace", "Global", "GoSub", "GoTo", "Handles", "If",
    "Implements", "Imports", "In", "Inherits", "Integer", "Interface", "Is", "IsNot", "Let", "Lib", "Like", "Long", "Loop", "Me",
    "Mod", "Module", "MustInherit", "MustOverride", "MyBase", "MyClass", "NameOf", "Namespace", "Narrowing", "New", "Next", "Not",
    "Nothing", "NotInheritable", "NotOverridable", "Object", "Of", "On", "Operator", "Option", "Optional", "Or", "OrElse",
    "Overloads", "Overridable", "Overrides", "ParamArray", "Partial", "Private", "Property", "Protected", "Public", "RaiseEvent",
    "ReadOnly", "ReDim", "RemoveHandler", "Resume", "Return", "SByte", "Select", "Set", "Shadows", "Shared", "Short", "Single",
    "Static", "Step", "Stop", "String", "Structure", "Sub", "SyncLock", "Then", "Throw", "To", "True", "Try", "TryCast", "TypeOf",
    "UInteger", "ULong", "UShort", "Using", "Variant", "Wend", "When", "While", "Widening", "With", "WithEvents", "WriteOnly", "Xor",
  };

  private static readonly Dictionary<string, string> Canonical = ReservedWords.ToDictionary(w => w, w => w, StringComparer.OrdinalIgnoreCase);

  // Longest first: the lexer takes the longest operator that matches.
  private static readonly string[] Operators = [
    "<<=", ">>=", "?.", "?(", ":=", "&=", "*=", "+=", "-=", "/=", "\\=", "^=", "<=", ">=", "<>", "<<", ">>",
    "&", "*", "+", "-", "/", "\\", "^", "=", "<", ">", "(", ")", "{", "}", ",", ".", "!", "?", "#", "@",
  ];

  private readonly string _text;
  private readonly VbLexerOptions _options;
  private readonly List<VbToken> _tokens = [];
  private readonly List<VbTrivia> _trivia = [];
  private readonly VbConditionals _conditionals;
  private readonly List<int> _lineStarts = [0];
  private int _position;
  private int _triviaStart;

  private VbLexer(string text, VbLexerOptions? options) {
    _text = text;
    _options = options ?? new();
    _conditionals = new(_options.Constants);
    for (var i = 0; i < text.Length; ++i)
      if (IsLineBreak(text[i])) {
        if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
          ++i;
        _lineStarts.Add(i + 1);
      }
  }

  /// <summary>The tokens of <paramref name="text"/>, ending with <see cref="VbTokenKind.EndOfFile"/>.</summary>
  internal static IReadOnlyList<VbToken> Tokenize(string text, VbLexerOptions? options = null) {
    var lexer = new VbLexer(text, options);
    lexer.Run();
    return lexer._tokens;
  }

  /// <summary>The source text the tokens came from, rebuilt from their trivia and positions.</summary>
  internal static string FullText(string text, IReadOnlyList<VbToken> tokens) {
    var sb = new StringBuilder(text.Length);
    foreach (var token in tokens) {
      foreach (var trivia in token.Leading)
        sb.Append(text, trivia.Start, trivia.Length);
      sb.Append(text, token.Start, token.Length);
    }
    return sb.ToString();
  }

  /// <summary>The 1-based line of a source position.</summary>
  internal static int LineOf(IReadOnlyList<int> lineStarts, int position) {
    var index = lineStarts is List<int> list ? list.BinarySearch(position) : -1;
    if (index < 0)
      index = ~index - 1;
    return index + 1;
  }

  private bool AtLineStart {
    get {
      for (var i = _position - 1; i >= 0; --i) {
        var c = _text[i];
        if (IsLineBreak(c))
          return true;
        if (!IsWhitespace(c))
          return false;
      }
      return true;
    }
  }

  private char Peek(int offset = 0) => _position + offset < _text.Length ? _text[_position + offset] : '\0';

  private void Run() {
    while (true) {
      this.ScanTrivia();
      if (_position >= _text.Length) {
        this.Add(VbTokenKind.EndOfFile, _position, 0);
        return;
      }

      var c = _text[_position];
      var start = _position;
      if (IsLineBreak(c)) {
        _position += c == '\r' && this.Peek(1) == '\n' ? 2 : 1;
        this.Add(VbTokenKind.EndOfLine, start, _position - start);
      } else if (Halfwidth(c) == ':' && Halfwidth(this.Peek(1)) != '=') {
        ++_position;
        this.Add(VbTokenKind.Colon, start, 1);
      } else if (IsIdentifierStart(c) || c == '_' && IsIdentifierPart(this.Peek(1)))
        this.ScanIdentifier();
      else if (c == '[')
        this.ScanEscapedIdentifier();
      else if (char.IsAsciiDigit(c) || c == '.' && char.IsAsciiDigit(this.Peek(1)))
        this.ScanNumber();
      else if (c == '&' && char.ToUpperInvariant(this.Peek(1)) is 'H' or 'O' or 'B' && IsRadixDigit(char.ToUpperInvariant(this.Peek(1)), this.Peek(2)))
        this.ScanNumber();
      else if (IsQuote(c))
        this.ScanString(start, interpolated: false);
      else if (c == '$' && IsQuote(this.Peek(1)))
        this.ScanString(start, interpolated: true);
      else if (c == '#' && this.TryScanDate())
        continue;
      else if (c == '<' && this.XmlMayStart() && VbXml.Scan(_text, _position, out var xmlEnd) is { } xml) {
        _position = xmlEnd;
        this.Add(VbTokenKind.XmlLiteral, start, xmlEnd - start, xml: xml);
      }
      else if (c == '.' && this.ScanXmlAxis() is { } axisName)
        this.Add(VbTokenKind.XmlAxis, start, _position - start, identifier: axisName);
      else if (this.MatchOperator() is { } op) {
        _position += op.Length;
        this.Add(VbTokenKind.Punctuation, start, op.Length, text: op);
      } else {
        ++_position;
        this.Add(VbTokenKind.Bad, start, 1);
      }
    }
  }

  // An XML axis property: "." or "..." then "<name>", or ".@" then "name", "p:name" or "<name>" (VB spec 11.24). A "." is
  // never followed by "<" or "@" otherwise, so this reads no member access or comparison as an axis.
  private string? ScanXmlAxis() {
    var p = _position + 1;
    var descendant = this.Peek(1) == '.' && this.Peek(2) == '.';
    if (descendant)
      p += 2;
    var attribute = !descendant && p < _text.Length && _text[p] == '@';
    if (attribute)
      ++p;
    string? name;
    if (p < _text.Length && _text[p] == '<') {
      var end = p + 1;
      while (end < _text.Length && IsXmlNameChar(_text[end]))
        ++end;
      if (end >= _text.Length || _text[end] != '>' || !IsXmlQualifiedName(_text[(p + 1)..end]))
        return null;
      name = _text[(p + 1)..end];
      p = end + 1;
    } else if (attribute && p < _text.Length && IsIdentifierStart(_text[p])) {
      var end = p + 1;
      // ".@p:name": a colon right before a name belongs to it.
      while (end < _text.Length && (IsIdentifierPart(_text[end]) || _text[end] == ':' && end + 1 < _text.Length && IsIdentifierStart(_text[end + 1]) && !_text.AsSpan(p, end - p).Contains(':')))
        ++end;
      name = _text[p..end];
      p = end;
    } else
      return null;
    _position = p;
    return name;
  }

  private static bool IsXmlNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or ':';

  private static bool IsXmlQualifiedName(string name) {
    var colon = name.IndexOf(':');
    return colon < 0 ? IsXmlLocalName(name) : IsXmlLocalName(name[..colon]) && IsXmlLocalName(name[(colon + 1)..]);

    static bool IsXmlLocalName(string part) => part.Length > 0 && (char.IsLetter(part[0]) || part[0] == '_') && !part.Contains(':');
  }

  private string? MatchOperator() {
    foreach (var op in Operators)
      if (this.Follows(op))
        return op;
    return null;
  }

  private bool Follows(string op) {
    for (var i = 0; i < op.Length; ++i)
      if (Halfwidth(this.Peek(i)) != op[i])
        return false;
    return true;
  }

  /// <summary>East Asian input methods write punctuation in full width, which Visual Basic reads as the ASCII sign.</summary>
  private static char Halfwidth(char c) => c is >= '\uFF01' and <= '\uFF5E' ? (char)(c - 0xFEE0) : c;

  private void Add(VbTokenKind kind, int start, int length, string? keyword = null, string? identifier = null, bool escaped = false,
      string? typeCharacter = null, object? value = null, VbLiteralType literalType = VbLiteralType.None, char radix = '\0',
      IReadOnlyList<VbInterpolationPart>? parts = null, VbXmlNode? xml = null, string? text = null) {
    var line = LineOf(_lineStarts, start);
    _tokens.Add(new() {
      Kind = kind, Start = start, Length = length, FullStart = _triviaStart, Line = line, Column = start - _lineStarts[line - 1] + 1,
      Text = text ?? _text.Substring(start, length), Leading = [.. _trivia], Keyword = keyword, Identifier = identifier, Escaped = escaped,
      TypeCharacter = typeCharacter, Value = value, LiteralType = literalType, Radix = radix, Parts = parts, Xml = xml,
    });
    _trivia.Clear();
  }

  private void ScanTrivia() {
    _triviaStart = _position;
    while (_position < _text.Length) {
      var c = _text[_position];
      var start = _position;
      if (IsWhitespace(c)) {
        while (_position < _text.Length && IsWhitespace(_text[_position]))
          ++_position;
        _trivia.Add(new(VbTriviaKind.Whitespace, start, _position - start));
      } else if (IsCommentStart()) {
        var documentation = c == '\'' && this.Peek(1) == '\'' && this.Peek(2) == '\'' && this.Peek(3) != '\'';
        this.SkipToLineEnd();
        _trivia.Add(new(documentation ? VbTriviaKind.DocumentationComment : VbTriviaKind.Comment, start, _position - start));
      } else if (c == '_' && !IsIdentifierPart(this.Peek(1)) && this.IsContinuation()) {
        // "_", then optional whitespace and comment, then the line end: all one piece of trivia.
        ++_position;
        while (_position < _text.Length && IsWhitespace(_text[_position]))
          ++_position;
        if (IsCommentStart())
          this.SkipToLineEnd();
        this.SkipLineBreak();
        _trivia.Add(new(VbTriviaKind.LineContinuation, start, _position - start));
      } else if (c == '#' && this.AtLineStart && this.DirectiveWord() is not null) {
        this.SkipToLineEnd();
        _trivia.Add(new(VbTriviaKind.Directive, start, _position - start));
        var lineEnd = _position;
        this.SkipLineBreak();
        if (_position > lineEnd)
          _trivia.Add(new(VbTriviaKind.DirectiveLineEnd, lineEnd, _position - lineEnd));
        this.Directive(_text[start.._position].TrimEnd('\r', '\n', '\u2028', '\u2029', '\u0085'));
        if (this.Disabled)
          this.SkipDisabled();
      } else
        return;
    }

    bool IsCommentStart() {
      var ch = this.Peek();
      if (ch is '\'' or '\u2018' or '\u2019')
        return true;
      return (ch is 'R' or 'r') && string.Compare(_text, _position, "REM", 0, 3, StringComparison.OrdinalIgnoreCase) == 0
        && !IsIdentifierPart(this.Peek(3)) && this.Peek(3) is not ('$' or '%' or '&' or '@' or '!' or '#');
    }
  }

  private bool IsContinuation() {
    var i = _position + 1;
    while (i < _text.Length && IsWhitespace(_text[i]))
      ++i;
    return i >= _text.Length || IsLineBreak(_text[i]) || _text[i] is '\'' or '\u2018' or '\u2019';
  }

  private void SkipToLineEnd() {
    while (_position < _text.Length && !IsLineBreak(_text[_position]))
      ++_position;
  }

  private void SkipLineBreak() {
    if (_position < _text.Length && IsLineBreak(_text[_position]))
      _position += _text[_position] == '\r' && this.Peek(1) == '\n' ? 2 : 1;
  }

  private string? DirectiveWord() {
    var i = _position + 1;
    while (i < _text.Length && IsWhitespace(_text[i]))
      ++i;
    var start = i;
    while (i < _text.Length && IsIdentifierPart(_text[i]))
      ++i;
    var word = _text[start..i];
    return word.ToUpperInvariant() switch {
      "IF" or "ELSEIF" or "ELSE" or "END" or "ENDIF" or "CONST" or "REGION" or "EXTERNALSOURCE" or "EXTERNALCHECKSUM" or "DISABLE" or "ENABLE" => word,
      _ => null,
    };
  }

  // ---- Conditional compilation -------------------------------------------------------------------------

  private bool Disabled => _conditionals.Disabled;

  private void Directive(string line) => _conditionals.Apply(VbDirective.Parse(line));

  /// <summary>Turns the lines of an excluded branch into trivia, up to the directive that ends it.</summary>
  private void SkipDisabled() {
    while (_position < _text.Length) {
      var lineStart = _position;
      var i = _position;
      while (i < _text.Length && IsWhitespace(_text[i]))
        ++i;
      if (i < _text.Length && _text[i] == '#') {
        _position = i;
        var word = this.DirectiveWord();
        _position = lineStart;
        if (word is not null && word.ToUpperInvariant() is "IF" or "ELSEIF" or "ELSE" or "END" or "ENDIF")
          return;
      }
      this.SkipToLineEnd();
      if (_position > lineStart)
        _trivia.Add(new(VbTriviaKind.DisabledText, lineStart, _position - lineStart));
      var lineEnd = _position;
      this.SkipLineBreak();
      if (_position > lineEnd)
        _trivia.Add(new(VbTriviaKind.DirectiveLineEnd, lineEnd, _position - lineEnd));
    }
  }

  // ---- Identifiers -------------------------------------------------------------------------------------

  private void ScanIdentifier() {
    var start = _position;
    while (_position < _text.Length && IsIdentifierPart(_text[_position]))
      ++_position;
    var name = _text[start.._position];
    if (Canonical.TryGetValue(name, out var keyword) && !IsTypeCharacter(this.Peek(), this.Peek(1))) {
      this.Add(VbTokenKind.Keyword, start, _position - start, keyword: keyword, identifier: name);
      return;
    }

    string? typeCharacter = null;
    if (IsTypeCharacter(this.Peek(), this.Peek(1))) {
      typeCharacter = this.Peek().ToString();
      ++_position;
    }
    this.Add(VbTokenKind.Identifier, start, _position - start, identifier: name, typeCharacter: typeCharacter);
  }

  private void ScanEscapedIdentifier() {
    var start = _position;
    var end = _text.IndexOf(']', start + 1);
    if (end < 0 || end == start + 1 || _text.AsSpan(start + 1, end - start - 1).ContainsAny('\r', '\n')) {
      ++_position;
      this.Add(VbTokenKind.Bad, start, 1);
      return;
    }
    _position = end + 1;
    this.Add(VbTokenKind.Identifier, start, _position - start, identifier: _text[(start + 1)..end], escaped: true);
  }

  // A type character ends an identifier only if no identifier character follows: "x!y" is a dictionary access.
  private static bool IsTypeCharacter(char c, char next) => c switch {
    '%' or '@' or '$' => true,
    '&' => !IsIdentifierPart(next) && next != '=',
    '!' => !IsIdentifierStart(next) && next != '[' && next != '_',
    '#' => !IsIdentifierPart(next) && next != '#',
    _ => false,
  };

  // ---- Numbers -----------------------------------------------------------------------------------------

  private static bool IsRadixDigit(char radix, char c) => radix switch {
    'H' => char.IsAsciiHexDigit(c) || c == '_',
    'O' => c is >= '0' and <= '7' or '_',
    'B' => c is '0' or '1' or '_',
    _ => false,
  };

  private void ScanNumber() {
    var start = _position;
    var radix = '\0';
    ulong integer = 0;
    var floating = false;
    var overflow = false;
    if (this.Peek() == '&') {
      radix = char.ToUpperInvariant(this.Peek(1));
      _position += 2;
      var bits = radix switch { 'H' => 4, 'O' => 3, _ => 1 };
      while (_position < _text.Length && IsRadixDigit(radix, _text[_position])) {
        var c = _text[_position++];
        if (c == '_')
          continue;
        var digit = (ulong)Convert.ToInt32(c.ToString(), 16);
        if (integer >> (64 - bits) != 0)
          overflow = true;
        integer = (integer << bits) | digit;
      }
    } else {
      while (char.IsAsciiDigit(this.Peek()) || this.Peek() == '_' && char.IsAsciiDigit(this.Peek(1)))
        ++_position;
      if (this.Peek() == '.' && char.IsAsciiDigit(this.Peek(1))) {
        floating = true;
        ++_position;
        while (char.IsAsciiDigit(this.Peek()) || this.Peek() == '_' && char.IsAsciiDigit(this.Peek(1)))
          ++_position;
      }
      if (char.ToUpperInvariant(this.Peek()) == 'E' && (char.IsAsciiDigit(this.Peek(1)) || this.Peek(1) is '+' or '-' && char.IsAsciiDigit(this.Peek(2)))) {
        floating = true;
        _position += 2;
        while (char.IsAsciiDigit(this.Peek()))
          ++_position;
      }
    }

    var digits = _text[(radix == '\0' ? start : start + 2).._position].Replace("_", "", StringComparison.Ordinal);
    var suffix = this.NumberSuffix(radix != '\0');
    var type = suffix?.ToUpperInvariant() switch {
      "S" => VbLiteralType.Short, "US" => VbLiteralType.UShort, "I" or "%" => VbLiteralType.Integer, "UI" => VbLiteralType.UInteger,
      "L" or "&" => VbLiteralType.Long, "UL" => VbLiteralType.ULong, "D" or "@" => VbLiteralType.Decimal, "F" or "!" => VbLiteralType.Single,
      "R" or "#" => VbLiteralType.Double, _ => VbLiteralType.None,
    };
    var length = _position - start;
    if (type is VbLiteralType.Decimal) {
      decimal.TryParse(digits.Length == 0 ? "0" : digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var value);
      this.Add(VbTokenKind.DecimalLiteral, start, length, typeCharacter: suffix, value: radix != '\0' ? (decimal)integer : value, literalType: type, radix: radix);
    } else if (floating || type is VbLiteralType.Single or VbLiteralType.Double) {
      double.TryParse(digits.Length == 0 ? "0" : digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var value);
      this.Add(VbTokenKind.FloatingLiteral, start, length, typeCharacter: suffix, value: radix != '\0' ? (double)integer : value,
        literalType: type == VbLiteralType.None ? VbLiteralType.Double : type, radix: radix);
    } else {
      if (radix == '\0' && !ulong.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out integer))
        overflow = true;
      // An unsuffixed literal is an Integer if it fits, else a Long (VB spec 2.4.2).
      if (type == VbLiteralType.None)
        type = radix != '\0' ? (integer <= uint.MaxValue ? VbLiteralType.Integer : VbLiteralType.Long)
          : integer <= int.MaxValue ? VbLiteralType.Integer : VbLiteralType.Long;
      this.Add(overflow ? VbTokenKind.Bad : VbTokenKind.IntegerLiteral, start, length, typeCharacter: suffix, value: integer, literalType: type, radix: radix);
    }
  }

  private string? NumberSuffix(bool radix) {
    var c = char.ToUpperInvariant(this.Peek());
    var next = char.ToUpperInvariant(this.Peek(1));
    string? suffix = null;
    if (c == 'U' && next is 'S' or 'I' or 'L')
      suffix = _text.Substring(_position, 2);
    else if (c is 'S' or 'I' or 'L' || !radix && c is 'D' or 'F' or 'R')
      suffix = _text.Substring(_position, 1);
    else if (c is '%' or '&' or '@' or '!' or '#' && (c != '&' || !IsIdentifierPart(this.Peek(1))))
      suffix = _text.Substring(_position, 1);
    if (suffix is null || suffix.Length == 1 && char.IsLetter(suffix[0]) && IsIdentifierPart(this.Peek(1)) || suffix.Length == 2 && IsIdentifierPart(this.Peek(2)))
      return null;
    _position += suffix.Length;
    return suffix;
  }

  // ---- Strings, characters, dates ----------------------------------------------------------------------

  private static bool IsQuote(char c) => c is '"' or '\u201C' or '\u201D';

  private void ScanString(int start, bool interpolated) {
    _position += interpolated ? 2 : 1;
    var value = new StringBuilder();
    var parts = interpolated ? new List<VbInterpolationPart>() : null;
    var terminated = false;
    // Visual Basic 14 lets a string span lines; one never closed ends at its first line break, so the lines after it still read.
    var lineBreak = -1;
    var lineBreakValue = 0;
    while (_position < _text.Length) {
      var c = _text[_position];
      if (IsQuote(c)) {
        if (IsQuote(this.Peek(1))) {
          value.Append('"');
          _position += 2;
          continue;
        }
        ++_position;
        terminated = true;
        break;
      }
      if (interpolated && c is '{' or '}') {
        if (this.Peek(1) == c) {
          value.Append(c);
          _position += 2;
          continue;
        }
        if (c == '{') {
          if (value.Length > 0)
            parts!.Add(new(value.ToString(), 0, 0, null, null));
          value.Clear();
          parts!.Add(this.ScanHole());
          continue;
        }
      }
      if (IsLineBreak(c) && !interpolated && lineBreak < 0) {
        lineBreak = _position;
        lineBreakValue = value.Length;
      }
      value.Append(c);
      ++_position;
    }
    if (!terminated && lineBreak >= 0) {
      _position = lineBreak;
      value.Length = lineBreakValue;
    }

    if (interpolated) {
      if (value.Length > 0)
        parts!.Add(new(value.ToString(), 0, 0, null, null));
      this.Add(terminated ? VbTokenKind.InterpolatedString : VbTokenKind.Bad, start, _position - start, parts: parts, literalType: VbLiteralType.String);
      return;
    }
    if (terminated && char.ToUpperInvariant(this.Peek()) == 'C' && !IsIdentifierPart(this.Peek(1))) {
      ++_position;
      this.Add(value.Length == 1 ? VbTokenKind.CharacterLiteral : VbTokenKind.Bad, start, _position - start,
        value: value.Length == 1 ? value[0] : null, literalType: VbLiteralType.Char);
      return;
    }
    this.Add(terminated ? VbTokenKind.StringLiteral : VbTokenKind.Bad, start, _position - start, value: value.ToString(), literalType: VbLiteralType.String);
  }

  /// <summary>One <c>{expression[,alignment][:format]}</c> hole; nested brackets, parentheses and strings are skipped.</summary>
  private VbInterpolationPart ScanHole() {
    ++_position;
    var expressionStart = _position;
    var depth = 0;
    int? comma = null, colon = null;
    while (_position < _text.Length) {
      var c = _text[_position];
      if (IsQuote(c)) {
        ++_position;
        while (_position < _text.Length && !(IsQuote(_text[_position]) && !IsQuote(this.Peek(1)))) {
          if (IsQuote(_text[_position]))
            ++_position;
          ++_position;
        }
        ++_position;
        continue;
      }
      if (c is '(' or '[' or '{')
        ++depth;
      else if (c is ')' or ']')
        --depth;
      else if (c == '}' && depth == 0)
        break;
      else if (c == '}')
        --depth;
      else if (c == ',' && depth == 0 && comma is null && colon is null)
        comma = _position;
      else if (c == ':' && depth == 0 && colon is null)
        colon = _position;
      else if (IsLineBreak(c))
        break;
      ++_position;
    }
    var end = _position;
    var expressionEnd = comma ?? colon ?? end;
    var alignment = comma is { } a ? _text[(a + 1)..(colon ?? end)].Trim() : null;
    var format = colon is { } f ? _text[(f + 1)..end] : null;
    if (_position < _text.Length && _text[_position] == '}')
      ++_position;
    return new(null, expressionStart, expressionEnd - expressionStart, alignment, format);
  }

  // An XML literal starts only where an expression may: after an operator, an opening bracket, a comma or a keyword
  // such as Return. There a "<" is no comparison; an attribute such as "(<Out> x" is not well-formed XML.
  private static readonly HashSet<string> XmlPrecedingKeywords = new(StringComparer.Ordinal) { "Return", "Yield", "Is", "IsNot", "In", "Select", "Await" };

  private bool XmlMayStart() {
    for (var i = _tokens.Count - 1; i >= 0; --i) {
      var previous = _tokens[i];
      if (previous.Kind == VbTokenKind.EndOfLine)
        continue;
      return previous.Kind switch {
        VbTokenKind.Punctuation => previous.Text is "=" or "(" or "," or ":=" or "&" or "{" or "+" or "<>",
        VbTokenKind.Keyword => XmlPrecedingKeywords.Contains(previous.Keyword!),
        _ => false,
      };
    }
    return false;
  }

  private bool TryScanDate() {
    // "#" starts a date literal only where an expression may start and a closing "#" follows on the line.
    if (_tokens.Count > 0 && _tokens[^1] is { Kind: VbTokenKind.Identifier or VbTokenKind.IntegerLiteral or VbTokenKind.FloatingLiteral or VbTokenKind.StringLiteral } previous
        && previous.Start + previous.Length == _position)
      return false;
    var end = _position + 1;
    while (end < _text.Length && _text[end] != '#' && !IsLineBreak(_text[end]))
      ++end;
    if (end >= _text.Length || _text[end] != '#')
      return false;
    var content = _text[(_position + 1)..end].Trim();
    if (!VbDate.TryParse(content, out var date))
      return false;
    var start = _position;
    _position = end + 1;
    this.Add(VbTokenKind.DateLiteral, start, _position - start, value: date, literalType: VbLiteralType.Date);
    return true;
  }

  // ---- Character classes (VB spec 2.1, 2.2) ------------------------------------------------------------

  internal static bool IsLineBreak(char c) => c is '\r' or '\n' or '\u2028' or '\u2029' or '\u0085';

  internal static bool IsWhitespace(char c) => c is ' ' or '\t' or '\u00A0' or '\u3000' || c != '\r' && c != '\n' && char.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator;

  internal static bool IsIdentifierStart(char c) => char.IsLetter(c) || char.GetUnicodeCategory(c) == UnicodeCategory.LetterNumber;

  internal static bool IsIdentifierPart(char c) => c == '_' || char.IsLetterOrDigit(c) || char.GetUnicodeCategory(c) is UnicodeCategory.LetterNumber
    or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.ConnectorPunctuation or UnicodeCategory.Format;
}

/// <summary>Inputs of the lexer: the conditional compilation constants a non-symbolic <c>#If</c> is evaluated with.</summary>
internal sealed record VbLexerOptions {
  /// <summary>Project constants such as <c>_MyType</c>, <c>CONFIG</c>, <c>TARGET</c>, <c>VBC_VER</c>; names are case-insensitive.</summary>
  internal IReadOnlyDictionary<string, object?> Constants { get; init; } = new Dictionary<string, object?>();
}

/// <summary>Date literals (VB spec 2.4.6): <c>#M/d/yyyy#</c>, <c>#yyyy-MM-dd#</c>, an optional time with AM/PM, or a time alone.</summary>
internal static class VbDate {
  private static readonly string[] Formats = [
    "M/d/yyyy", "M-d-yyyy", "yyyy-M-d", "yyyy/M/d",
    "M/d/yyyy h:mm:ss tt", "M/d/yyyy h:mm tt", "M/d/yyyy h tt", "M/d/yyyy H:mm:ss", "M/d/yyyy H:mm",
    "M-d-yyyy h:mm:ss tt", "M-d-yyyy h:mm tt", "M-d-yyyy H:mm:ss", "M-d-yyyy H:mm",
    "yyyy-M-d h:mm:ss tt", "yyyy-M-d h:mm tt", "yyyy-M-d H:mm:ss", "yyyy-M-d H:mm",
    "h:mm:ss tt", "h:mm tt", "h tt", "H:mm:ss", "H:mm",
  ];

  internal static bool TryParse(string text, out DateTime value) {
    text = string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Replace(" :", ":", StringComparison.Ordinal);
    if (DateTime.TryParseExact(text, Formats, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault | DateTimeStyles.AllowWhiteSpaces, out value)) {
      // A time alone is on 1 January of year 1.
      if (value.Date == DateTime.MinValue.Date || value.Year == 1)
        value = new DateTime(1, 1, 1, value.Hour, value.Minute, value.Second);
      return true;
    }
    return false;
  }
}

/// <summary>
/// The state of nested <c>#If</c> blocks (VB spec 3.4). A block whose condition names only symbols stays in the
/// source for C# <c>#if</c>; any other is evaluated with the constants, and its excluded branches are disabled.
/// The lexer and the converter run the same state over the same directives, so they agree on every line.
/// </summary>
internal sealed class VbConditionals(IReadOnlyDictionary<string, object?> constants) {
  private sealed class Group {
    internal bool Symbolic;
    internal bool ParentDisabled;
    internal bool Taken;
    internal bool Active;
  }

  private readonly Dictionary<string, object?> _constants = new(constants, StringComparer.OrdinalIgnoreCase);
  private readonly Stack<Group> _groups = new();

  /// <summary>Whether the current line is in an excluded branch.</summary>
  internal bool Disabled => _groups.TryPeek(out var top) && (top.ParentDisabled || !top.Symbolic && !top.Active);

  /// <summary>Applies a directive; true if it belongs to a symbolic block and so is kept as a C# directive.</summary>
  internal bool Apply(VbDirective directive) {
    var outer = this.Disabled;
    switch (directive.Kind) {
      case VbDirectiveKind.If: {
        var symbolic = !outer && VbDirective.IsSymbolic(directive.Condition);
        var active = !outer && (symbolic || VbDirective.Evaluate(directive.Condition, _constants));
        _groups.Push(new() { Symbolic = symbolic, ParentDisabled = outer, Taken = active, Active = active });
        return symbolic;
      }
      case VbDirectiveKind.ElseIf when _groups.TryPeek(out var top):
        if (!top.Symbolic) {
          top.Active = !top.Taken && !top.ParentDisabled && VbDirective.Evaluate(directive.Condition, _constants);
          top.Taken |= top.Active;
        }
        return top.Symbolic;
      case VbDirectiveKind.Else when _groups.TryPeek(out var top):
        if (!top.Symbolic) {
          top.Active = !top.Taken && !top.ParentDisabled;
          top.Taken = true;
        }
        return top.Symbolic;
      case VbDirectiveKind.EndIf:
        return _groups.TryPop(out var group) && group.Symbolic;
      case VbDirectiveKind.Const when !outer && directive.Name is { } name:
        _constants[name] = VbDirective.Value(directive.Condition, _constants);
        return false;
      default:
        return false;
    }
  }
}
