using System.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Classification;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The code view's immediate C# colouring: one line at a time from Roslyn's lexer, fit for
/// <see cref="CodeTextBox.StatefulTokenizer"/>. The state entering a line is the lexer mode the previous lines left
/// open (a <c>/* */</c> comment, a verbatim string or a multi-line raw string), so every line of those is coloured
/// even when only the middle was edited.
/// </summary>
/// <remarks>
/// Lexing knows keywords, literals, comments, documentation comments and directives; what an identifier names
/// (a class, a local) comes from the semantic pass that paints over it. Contextual keywords that are keywords
/// wherever they appear in practice (<c>var</c>, <c>async</c>, <c>await</c>, …) are coloured here too. Lines seen
/// before are answered from a small cache, so a repaint does not lex them again.
/// </remarks>
public sealed class CSharpLexicalTokenizer {
  /// <summary>The state of a line outside any multi-line construct.</summary>
  public const int Normal = 0;

  /// <summary>The state inside a <c>/* … */</c> comment.</summary>
  public const int InComment = 1;

  /// <summary>The state inside a verbatim string (<c>@"…"</c>, <c>$@"…"</c>).</summary>
  public const int InVerbatimString = 2;

  /// <summary>The state inside a multi-line raw string is this plus the number of quotes that close it.</summary>
  public const int InRawString = 100;

  private const int CacheLimit = 4096;
  private static readonly CSharpParseOptions _Options = new(LanguageVersion.Preview, DocumentationMode.Parse);
  private static readonly HashSet<string> _ContextualKeywords = new(StringComparer.Ordinal) {
    "var", "async", "await", "dynamic", "nameof", "partial", "record", "required", "yield", "global", "when", "where", "init", "get", "set",
    "value", "add", "remove", "notnull", "unmanaged", "with", "and", "or", "not",
  };

  private readonly Dictionary<(string Line, int State), (IReadOnlyList<CodeToken> Tokens, int EndState)> _cache = [];
  private CSharpColorScheme _scheme;

  /// <summary>Creates a tokenizer drawing in a scheme's colours.</summary>
  /// <param name="scheme">The colours.</param>
  public CSharpLexicalTokenizer(CSharpColorScheme scheme) {
    ArgumentNullException.ThrowIfNull(scheme);
    _scheme = scheme;
  }

  /// <summary>The colours; setting one forgets the cached lines.</summary>
  public CSharpColorScheme Scheme {
    get => _scheme;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _scheme = value;
      lock (_cache)
        _cache.Clear();
    }
  }

  /// <summary>Colours one line.</summary>
  /// <param name="line">The line, without its line break.</param>
  /// <param name="state">The state entering it: <see cref="Normal"/> for the first line, else what the previous line returned.</param>
  /// <returns>The coloured spans (offsets within the line) and the state entering the next line.</returns>
  public (IReadOnlyList<CodeToken> Tokens, int EndState) Tokenize(string line, int state) {
    ArgumentNullException.ThrowIfNull(line);
    lock (_cache)
      if (_cache.TryGetValue((line, state), out var known))
        return known;

    List<CodeToken> tokens = [];
    var endState = this.Lex(line, state, tokens);
    var result = ((IReadOnlyList<CodeToken>)tokens, endState);
    lock (_cache) {
      if (_cache.Count >= CacheLimit)
        _cache.Clear();

      _cache[(line, state)] = result;
    }

    return result;
  }

  private int Lex(string line, int state, List<CodeToken> tokens) {
    var start = 0;
    switch (state) {
      case InComment: {
        var close = line.IndexOf("*/", StringComparison.Ordinal);
        if (close < 0) {
          this.Add(tokens, 0, line.Length, ClassificationTypeNames.Comment, CodeTokenKind.Comment);
          return InComment;
        }

        this.Add(tokens, 0, close + 2, ClassificationTypeNames.Comment, CodeTokenKind.Comment);
        start = close + 2;
        break;
      }
      case InVerbatimString: {
        var close = VerbatimEnd(line, 0);
        if (close < 0) {
          this.Add(tokens, 0, line.Length, ClassificationTypeNames.VerbatimStringLiteral, CodeTokenKind.String);
          return InVerbatimString;
        }

        this.Add(tokens, 0, close + 1, ClassificationTypeNames.VerbatimStringLiteral, CodeTokenKind.String);
        start = close + 1;
        break;
      }
      case > InRawString: {
        var quotes = state - InRawString;
        var indent = 0;
        while (indent < line.Length && char.IsWhiteSpace(line[indent]))
          ++indent;

        var run = 0;
        while (indent + run < line.Length && line[indent + run] == '"')
          ++run;

        if (run < quotes) {
          this.Add(tokens, 0, line.Length, ClassificationTypeNames.StringLiteral, CodeTokenKind.String);
          return state;
        }

        this.Add(tokens, 0, indent + run, ClassificationTypeNames.StringLiteral, CodeTokenKind.String);
        start = indent + run;
        break;
      }
    }

    return start >= line.Length ? Normal : this.LexNormal(line, start, tokens);
  }

  // Lexes the line from an offset outside any multi-line construct.
  private int LexNormal(string line, int offset, List<CodeToken> tokens) {
    var endState = Normal;
    foreach (var token in SyntaxFactory.ParseTokens(line[offset..], options: _Options)) {
      foreach (var trivia in token.LeadingTrivia)
        endState = this.AddTrivia(trivia, offset, tokens);
      if (token.IsKind(SyntaxKind.EndOfFileToken))
        break;

      endState = this.AddToken(token, offset, tokens);
      foreach (var trivia in token.TrailingTrivia)
        endState = this.AddTrivia(trivia, offset, tokens);
    }

    return endState;
  }

  private int AddTrivia(SyntaxTrivia trivia, int offset, List<CodeToken> tokens) {
    // The full span: a documentation comment's span leaves out its leading "///".
    var start = offset + trivia.FullSpan.Start;
    var length = trivia.FullSpan.Length;
    switch (trivia.Kind()) {
      case SyntaxKind.SingleLineCommentTrivia:
        this.Add(tokens, start, length, ClassificationTypeNames.Comment, CodeTokenKind.Comment);
        return Normal;
      case SyntaxKind.MultiLineCommentTrivia:
        this.Add(tokens, start, length, ClassificationTypeNames.Comment, CodeTokenKind.Comment);
        return IsClosedComment(trivia.ToString()) ? Normal : InComment;
      case SyntaxKind.SingleLineDocumentationCommentTrivia:
        this.Add(tokens, start, length, ClassificationTypeNames.XmlDocCommentText, CodeTokenKind.Comment);
        return Normal;
      case SyntaxKind.MultiLineDocumentationCommentTrivia:
        this.Add(tokens, start, length, ClassificationTypeNames.XmlDocCommentText, CodeTokenKind.Comment);
        return IsClosedComment(trivia.ToFullString()) ? Normal : InComment;
      case SyntaxKind.DisabledTextTrivia:
        this.Add(tokens, start, length, ClassificationTypeNames.ExcludedCode, CodeTokenKind.Comment);
        return Normal;
      default:
        if (trivia.IsDirective)
          this.Add(tokens, start, length, ClassificationTypeNames.PreprocessorKeyword, CodeTokenKind.Keyword);
        return Normal;
    }
  }

  private int AddToken(SyntaxToken token, int offset, List<CodeToken> tokens) {
    var start = offset + token.SpanStart;
    var length = token.Span.Length;
    var kind = token.Kind();
    switch (kind) {
      case SyntaxKind.NumericLiteralToken:
        this.Add(tokens, start, length, ClassificationTypeNames.NumericLiteral, CodeTokenKind.Number);
        return Normal;
      case SyntaxKind.CharacterLiteralToken:
      case SyntaxKind.Utf8StringLiteralToken:
      case SyntaxKind.Utf8SingleLineRawStringLiteralToken:
        this.Add(tokens, start, length, ClassificationTypeNames.StringLiteral, CodeTokenKind.String);
        return Normal;
      case SyntaxKind.StringLiteralToken:
      case SyntaxKind.InterpolatedStringToken:
      case SyntaxKind.SingleLineRawStringLiteralToken:
      case SyntaxKind.MultiLineRawStringLiteralToken: {
        var text = token.Text;
        var verbatim = text.TrimStart('$').StartsWith('@') || text.StartsWith("@$", StringComparison.Ordinal);
        this.Add(tokens, start, length, verbatim ? ClassificationTypeNames.VerbatimStringLiteral : ClassificationTypeNames.StringLiteral, CodeTokenKind.String);
        // An opening run of three or more quotes alone on its line starts a multi-line raw string. Roslyn 5
        // lexes a bare """ without a diagnostic, so the run itself decides.
        var quotes = text.TrimStart('$');
        var opensRaw = quotes.Length >= 3 && quotes.All(c => c == '"');
        if (!token.ContainsDiagnostics && !opensRaw)
          return Normal;

        if (verbatim)
          return InVerbatimString;

        return opensRaw ? InRawString + quotes.Length : Normal;
      }
      case SyntaxKind.IdentifierToken:
        if (_ContextualKeywords.Contains(token.ValueText) && token.Text.Length == token.ValueText.Length)
          this.Add(tokens, start, length, ClassificationTypeNames.Keyword, CodeTokenKind.Keyword);
        return Normal;
      default:
        if (SyntaxFacts.IsKeywordKind(kind))
          this.Add(tokens, start, length, IsControlKeyword(kind) ? ClassificationTypeNames.ControlKeyword : ClassificationTypeNames.Keyword, CodeTokenKind.Keyword);
        return Normal;
    }
  }

  private void Add(List<CodeToken> tokens, int start, int length, string classification, CodeTokenKind kind) {
    if (length <= 0)
      return;

    var color = _scheme.Resolve(classification) ?? Color.Empty;
    tokens.Add(new CodeToken(start, length, kind, color));
  }

  private static bool IsClosedComment(string text) => text.Length >= 4 && text.EndsWith("*/", StringComparison.Ordinal);

  // The index of the quote that ends a verbatim string from an offset ("" is an escaped quote), or -1.
  private static int VerbatimEnd(string line, int from) {
    for (var i = from; i < line.Length; ++i) {
      if (line[i] != '"')
        continue;

      if (i + 1 < line.Length && line[i + 1] == '"') {
        ++i;
        continue;
      }

      return i;
    }

    return -1;
  }

  /// <summary>The keywords Roslyn classifies as control keywords: they change the flow of control.</summary>
  internal static bool IsControlKeyword(SyntaxKind kind) => kind is SyntaxKind.IfKeyword or SyntaxKind.ElseKeyword or SyntaxKind.WhileKeyword
    or SyntaxKind.ForKeyword or SyntaxKind.ForEachKeyword or SyntaxKind.DoKeyword or SyntaxKind.SwitchKeyword or SyntaxKind.CaseKeyword
    or SyntaxKind.TryKeyword or SyntaxKind.CatchKeyword or SyntaxKind.FinallyKeyword or SyntaxKind.GotoKeyword or SyntaxKind.BreakKeyword
    or SyntaxKind.ContinueKeyword or SyntaxKind.ReturnKeyword or SyntaxKind.ThrowKeyword or SyntaxKind.YieldKeyword or SyntaxKind.DefaultKeyword;
}
