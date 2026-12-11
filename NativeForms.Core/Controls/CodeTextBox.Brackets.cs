using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

// Bracket matching (the pair around the caret, Ctrl+] to jump), auto-closing pairs with type-over and
// selection wrapping, and smart indentation on Enter and on a typed closing bracket. Brackets and
// quotes inside the tokenizer's string and comment spans are ignored.
public partial class CodeTextBox {
  // How far the matcher looks for a partner, in lines, so a caret beside an unbalanced bracket in a
  // huge file does not scan all of it on every paint.
  private const int _BracketScanLines = 5000;

  private bool _matchBrackets = true;
  private string _bracketPairs = "()[]{}";

  // The highlight for the caret position it was computed at; recomputed when the text or caret moves.
  private int _bracketVersion = -1, _bracketCaret = -1;
  private (int Line, int Col) _bracketAt = (-1, -1), _bracketMatch = (-1, -1);

  /// <summary>Whether the bracket beside the caret and its partner are highlighted (an unmatched one in
  /// red). Default <see langword="true"/>.</summary>
  public bool MatchBrackets {
    get => _matchBrackets;
    set {
      _matchBrackets = value;
      this.Invalidate();
    }
  }

  /// <summary>The bracket pairs matching and smart indentation know, as consecutive opening/closing
  /// characters. Default <c>()[]{}</c>; add <c>&lt;&gt;</c> for markup or generics.</summary>
  /// <exception cref="ArgumentException">The string has an odd length.</exception>
  public string BracketPairs {
    get => _bracketPairs;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Length % 2 != 0)
        throw new ArgumentException("Pairs come as opening/closing characters.", nameof(value));

      _bracketPairs = value;
      _bracketVersion = -1;
      this.Invalidate();
    }
  }

  /// <summary>Whether typing an opening character of <see cref="AutoClosingPairs"/> inserts its partner,
  /// typing the partner over it steps past, Backspace between an empty pair deletes both, and an
  /// opening character typed over a selection wraps it. Default <see langword="true"/>.</summary>
  public bool AutoCloseBrackets { get; set; } = true;

  /// <summary>The pairs auto-closing knows, as consecutive opening/closing characters. Default
  /// <c>()[]{}""''</c>.</summary>
  /// <exception cref="ArgumentException">The string has an odd length.</exception>
  public string AutoClosingPairs {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Length % 2 != 0)
        throw new ArgumentException("Pairs come as opening/closing characters.", nameof(value));

      field = value;
    }
  } = "()[]{}\"\"''";

  /// <summary>Whether Enter after an opening bracket indents one level (putting a closing bracket that
  /// followed the caret on its own line), and a closing bracket typed at the start of a line outdents it
  /// to its partner's line. Default <see langword="true"/>.</summary>
  public bool SmartIndent { get; set; } = true;

  /// <summary>
  /// A language service's indentation rule: given the text and the caret offset where Enter is pressed,
  /// the indentation for the new line, or <see langword="null"/> for the built-in rule.
  /// </summary>
  public Func<TextSnapshot, int, string?>? IndentationStrategy { get; set; }

  /// <summary>The offset of the bracket matching the one beside the caret (before it first), or -1.</summary>
  public int GetMatchingBracketOffset() {
    this.UpdateBracketHighlight();
    return _bracketMatch.Line < 0 ? -1 : this.OffsetOf(_bracketMatch.Line, _bracketMatch.Col);
  }

  // --- Matching ---------------------------------------------------------------------------------

  /// <summary>Whether a column of a line lies inside a string or comment span of the tokenizer.</summary>
  private static bool InStringOrComment(IReadOnlyList<CodeToken>? tokens, int col) {
    if (tokens is null)
      return false;

    foreach (var token in tokens)
      if (token.Start <= col && col < token.Start + token.Length)
        return token.Kind is CodeTokenKind.String or CodeTokenKind.Comment;

    return false;
  }

  /// <summary>Whether the caret column sits strictly inside a string or comment span (not at its edges).</summary>
  private static bool CaretInStringOrComment(IReadOnlyList<CodeToken>? tokens, int col) {
    if (tokens is null)
      return false;

    foreach (var token in tokens)
      if (token.Start < col && col < token.Start + token.Length)
        return token.Kind is CodeTokenKind.String or CodeTokenKind.Comment;

    return false;
  }

  /// <summary>The partner of the bracket at a position, skipping strings and comments; (-1, -1) when unmatched.</summary>
  private (int Line, int Col) FindMatchingBracket(int line, int col) {
    var c = _lines[line][col];
    var index = _bracketPairs.IndexOf(c);
    if (index < 0)
      return (-1, -1);

    var forward = index % 2 == 0;
    var open = forward ? c : _bracketPairs[index - 1];
    var close = forward ? _bracketPairs[index + 1] : c;
    var depth = 0;
    var lastLine = forward ? Math.Min(_lines.Count - 1, line + _BracketScanLines) : Math.Max(0, line - _BracketScanLines);
    for (var l = line; forward ? l <= lastLine : l >= lastLine; l += forward ? 1 : -1) {
      var text = _lines[l];
      var tokens = this.TokensFor(l);
      var start = l == line ? col : forward ? 0 : text.Length - 1;
      for (var i = start; forward ? i < text.Length : i >= 0; i += forward ? 1 : -1) {
        var ch = text[i];
        if ((ch != open && ch != close) || InStringOrComment(tokens, i))
          continue;

        depth += ch == (forward ? open : close) ? 1 : -1;
        if (depth == 0)
          return (l, i);
      }
    }

    return (-1, -1);
  }

  /// <summary>The bracket beside the caret worth highlighting: the one before it first, then the one after.</summary>
  private (int Line, int Col) BracketBesideCaret() {
    var text = _lines[_caretLine];
    var tokens = this.TokensFor(_caretLine);
    if (_caretCol > 0 && _bracketPairs.Contains(text[_caretCol - 1]) && !InStringOrComment(tokens, _caretCol - 1))
      return (_caretLine, _caretCol - 1);

    if (_caretCol < text.Length && _bracketPairs.Contains(text[_caretCol]) && !InStringOrComment(tokens, _caretCol))
      return (_caretLine, _caretCol);

    return (-1, -1);
  }

  private void UpdateBracketHighlight() {
    var caret = this.OffsetOf(_caretLine, _caretCol);
    if (_bracketVersion == _version && _bracketCaret == caret)
      return;

    _bracketVersion = _version;
    _bracketCaret = caret;
    _bracketAt = this.BracketBesideCaret();
    _bracketMatch = _bracketAt.Line < 0 ? (-1, -1) : this.FindMatchingBracket(_bracketAt.Line, _bracketAt.Col);
  }

  /// <summary>Boxes the caret's bracket and its partner on a piece of a line; an unmatched one in red.</summary>
  private void PaintBracketHighlight(IGraphics g, ITheme theme, int line, int from, int to, int x0, int y, int lineHeight) {
    if (!_matchBrackets || !this.Focused)
      return;

    this.UpdateBracketHighlight();
    if (_bracketAt.Line < 0)
      return;

    var matched = _bracketMatch.Line >= 0;
    var fill = matched ? Blend(theme.Accent, this.BackColor, 0.28) : Blend(Color.FromArgb(0xD1, 0x34, 0x38), this.BackColor, 0.4);
    var text = _lines[line];
    foreach (var (l, c) in (ReadOnlySpan<(int, int)>)[_bracketAt, _bracketMatch]) {
      if (l != line || c < from || c >= to)
        continue;

      var x = this.ColumnX(text, from, c, x0);
      var width = Math.Max(1, this.ColumnX(text, from, c + 1, x0) - x);
      g.FillRectangle(fill, new Rectangle(x, y, width, lineHeight));
      g.DrawRectangle(matched ? theme.DisabledText : Color.FromArgb(0xD1, 0x34, 0x38), new Rectangle(x, y, width - 1, lineHeight - 1));
    }
  }

  /// <summary>Ctrl+] — moves the caret to the partner of the bracket beside it, on the same side of it.</summary>
  private bool JumpToMatchingBracket(bool select) {
    this.UpdateBracketHighlight();
    if (_bracketMatch.Line < 0)
      return false;

    var after = _bracketAt.Line == _caretLine && _bracketAt.Col == _caretCol - 1;
    this.MoveCaretTo(_bracketMatch.Line, _bracketMatch.Col + (after ? 1 : 0), select);
    return true;
  }

  // --- Auto-closing ------------------------------------------------------------------------------

  /// <summary>Handles a typed character for pairs: wraps a selection, steps over a closer, or inserts the
  /// partner. <see langword="true"/> when the character was consumed.</summary>
  private bool HandleAutoClose(char c) {
    if (!this.AutoCloseBrackets)
      return false;

    var pairs = this.AutoClosingPairs;
    var index = pairs.IndexOf(c);
    if (index < 0)
      return false;

    var text = _lines[_caretLine];
    var isOpener = index % 2 == 0;
    var isQuote = isOpener && pairs[index + 1] == c;

    if (this.HasSelection && isOpener) {
      // Wrap the selection, keeping the wrapped text selected.
      var (startLine, startCol, endLine, endCol) = this.OrderedSelection();
      var selected = this.GetRange(startLine, startCol, endLine, endCol);
      var start = this.OffsetOf(startLine, startCol);
      this.Replace(startLine, startCol, endLine, endCol, c + selected + pairs[index + 1]);
      this.Select(start + 1, selected.Length);
      return true;
    }

    if (this.HasSelection)
      return false;

    // Type over the closer the caret sits before.
    var next = _caretCol < text.Length ? text[_caretCol] : '\0';
    var closes = !isOpener || isQuote;
    var tokens = this.TokensFor(_caretLine);
    if (closes && next == c && !(isQuote && !CaretInStringOrComment(tokens, _caretCol) && !QuoteClosesHere(text, _caretCol, c))) {
      this.MoveCaretTo(_caretLine, _caretCol + 1, select: false);
      return true;
    }

    if (!isOpener || CaretInStringOrComment(tokens, _caretCol))
      return false;

    // Insert the partner only before whitespace, the end, a closer or a separator.
    if (next != '\0' && !char.IsWhiteSpace(next) && pairs.IndexOf(next) % 2 != 1 && next is not (';' or ','))
      return false;

    if (isQuote) {
      var previous = _caretCol > 0 ? text[_caretCol - 1] : '\0';
      if (IsWordChar(previous) || CountOutsideComments(text, _caretCol, c, tokens) % 2 != 0)
        return false; // an apostrophe in a word, or the closing quote of an open string
    }

    this.Replace(_caretLine, _caretCol, _caretLine, _caretCol, $"{c}{pairs[index + 1]}");
    this.MoveCaretTo(_caretLine, _caretCol - 1, select: false);
    return true;
  }

  /// <summary>Whether the quote at a column closes a string opened before it on the line.</summary>
  private static bool QuoteClosesHere(string text, int col, char quote) {
    var count = 0;
    for (var i = 0; i < col; ++i)
      if (text[i] == quote && (i == 0 || text[i - 1] != '\\'))
        ++count;

    return count % 2 != 0;
  }

  private static int CountOutsideComments(string text, int col, char c, IReadOnlyList<CodeToken>? tokens) {
    var count = 0;
    for (var i = 0; i < col; ++i)
      if (text[i] == c && (i == 0 || text[i - 1] != '\\') && !(tokens is not null && IsComment(tokens, i)))
        ++count;

    return count;
  }

  private static bool IsComment(IReadOnlyList<CodeToken> tokens, int col) {
    foreach (var token in tokens)
      if (token.Start <= col && col < token.Start + token.Length)
        return token.Kind == CodeTokenKind.Comment;

    return false;
  }

  /// <summary>Backspace between an empty pair (<c>(|)</c>) deletes both; <see langword="true"/> when it did.</summary>
  private bool BackspaceEmptyPair() {
    if (!this.AutoCloseBrackets || this.HasSelection || _caretCol == 0)
      return false;

    var text = _lines[_caretLine];
    if (_caretCol >= text.Length)
      return false;

    var pairs = this.AutoClosingPairs;
    for (var i = 0; i < pairs.Length; i += 2)
      if (text[_caretCol - 1] == pairs[i] && text[_caretCol] == pairs[i + 1]) {
        this.Replace(_caretLine, _caretCol - 1, _caretLine, _caretCol + 1, string.Empty);
        return true;
      }

    return false;
  }

  // --- Smart indentation -------------------------------------------------------------------------

  private string IndentUnit => new(' ', this.TabWidth);

  /// <summary>Enter: the language service's indentation, else the line's own plus one level after an
  /// opening bracket — with a closing bracket right after the caret moved to a line of its own.</summary>
  private void SmartNewLine() {
    var (startLine, startCol, endLine, endCol) = this.OrderedSelection();
    var head = _lines[startLine][..startCol];
    var tail = _lines[endLine][endCol..];
    var indent = LeadingWhitespace(head + tail);
    if (this.IndentationStrategy is { } strategy && strategy(this.CurrentSnapshot, this.OffsetOf(startLine, startCol)) is { } custom) {
      this.Replace(startLine, startCol, endLine, endCol, "\n" + custom);
      return;
    }

    var before = head.TrimEnd();
    var after = tail.TrimStart();
    var opener = before.Length > 0 ? _bracketPairs.IndexOf(before[^1]) : -1;
    if (!this.SmartIndent || opener < 0 || opener % 2 != 0) {
      this.Replace(startLine, startCol, endLine, endCol, "\n" + indent);
      return;
    }

    var inner = indent + this.IndentUnit;
    if (after.Length > 0 && after[0] == _bracketPairs[opener + 1]) {
      // "{|}" becomes the block with the caret on the indented blank line.
      this.Replace(startLine, startCol, endLine, endCol + (tail.Length - after.Length), "\n" + inner + "\n" + indent);
      this.MoveCaretTo(startLine + 1, inner.Length, select: false);
      return;
    }

    this.Replace(startLine, startCol, endLine, endCol, "\n" + inner);
  }

  /// <summary>After a closing bracket was typed first on its line, aligns the line with its partner's.</summary>
  private void OutdentClosingBracket() {
    if (!this.SmartIndent || _caretCol == 0)
      return;

    var text = _lines[_caretLine];
    var close = _caretCol - 1;
    var index = _bracketPairs.IndexOf(text[close]);
    if (index < 0 || index % 2 != 1 || text[..close].Trim().Length != 0)
      return;

    var (matchLine, _) = this.FindMatchingBracket(_caretLine, close);
    if (matchLine < 0 || matchLine == _caretLine)
      return;

    var indent = LeadingWhitespace(_lines[matchLine]);
    if (indent == text[..close])
      return;

    // One undo step together with the typed bracket: amend the history's last step.
    var line = _caretLine;
    this.Replace(line, 0, line, close, indent);
    this.MoveCaretTo(line, indent.Length + 1, select: false);
    this.MergeLastTwoUndoSteps();
  }

  /// <summary>Folds the last two recorded edits into one undo step.</summary>
  private void MergeLastTwoUndoSteps() {
    if (_undo is not { Count: >= 2 } undo)
      return;

    var second = undo[^1];
    var first = undo[^2];
    undo.RemoveRange(undo.Count - 2, 2);
    undo.Add(new EditStep(first.Offset, string.Empty, string.Empty, 0, 0, false,
        [.. first.Group ?? [first], .. second.Group ?? [second]],
        first.Group is null ? [new CaretSelection(first.AnchorBefore, first.CaretBefore)] : first.CaretsBefore));
  }
}
