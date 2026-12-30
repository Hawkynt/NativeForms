using System.Globalization;

namespace Hawkynt.NativeForms;

// The row-filter language of BindingSource.Filter: the part of DataColumn.Expression that filters use,
// parsed once into a predicate over the items' members.
public partial class BindingSource {
  /// <summary>
  /// Parses a <c>DataView</c> row filter — comparisons, <c>LIKE</c>, <c>IN</c>, <c>IS [NOT] NULL</c>,
  /// <c>AND</c>/<c>OR</c>/<c>NOT</c> and parentheses — into a predicate that reads members through a lookup.
  /// </summary>
  /// <remarks>
  /// The grammar and its semantics follow the <c>DataColumn.Expression</c> documentation: string comparison
  /// ignores case (a <c>DataTable</c>'s default), a comparison with <c>NULL</c> is false, and the wildcard of
  /// <c>LIKE</c> is allowed only at the start or the end of the pattern.
  /// </remarks>
  internal sealed class FilterExpression {
    private readonly string _text;
    private readonly Func<object?, string, object?> _read;
    private int _at;

    private FilterExpression(string text, Func<object?, string, object?> read) {
      _text = text;
      _read = read;
    }

    /// <summary>The predicate <paramref name="filter"/> describes; <paramref name="read"/> reads a named member off an item.</summary>
    /// <exception cref="ArgumentException">The text is not a filter expression this understands.</exception>
    public static Func<object?, bool> Parse(string filter, Func<object?, string, object?> read) {
      var parser = new FilterExpression(filter, read);
      var predicate = parser.Or();
      parser.SkipSpace();
      return parser._at == filter.Length ? predicate : throw parser.Error("an operator or the end");
    }

    private Func<object?, bool> Or() {
      var left = this.And();
      while (this.Keyword("OR")) {
        var (a, b) = (left, this.And());
        left = item => a(item) || b(item);
      }

      return left;
    }

    private Func<object?, bool> And() {
      var left = this.Not();
      while (this.Keyword("AND")) {
        var (a, b) = (left, this.Not());
        left = item => a(item) && b(item);
      }

      return left;
    }

    private Func<object?, bool> Not() {
      if (this.Keyword("NOT")) {
        var inner = this.Not();
        return item => !inner(item);
      }

      if (this.Symbol("(")) {
        var inner = this.Or();
        return this.Symbol(")") ? inner : throw this.Error("')'");
      }

      return this.Comparison();
    }

    private Func<object?, bool> Comparison() {
      var left = this.Operand();
      if (this.Keyword("IS")) {
        var negated = this.Keyword("NOT");
        if (!this.Keyword("NULL"))
          throw this.Error("NULL");

        return item => (left(item) is null or DBNull) != negated;
      }

      var not = this.Keyword("NOT");
      if (this.Keyword("LIKE")) {
        var pattern = this.Operand();
        return item => Like(left(item), pattern(item)) != not;
      }

      if (this.Keyword("IN")) {
        if (!this.Symbol("("))
          throw this.Error("'('");

        var values = new List<Func<object?, object?>> { this.Operand() };
        while (this.Symbol(","))
          values.Add(this.Operand());
        if (!this.Symbol(")"))
          throw this.Error("')'");

        return item => {
          var value = left(item);
          foreach (var candidate in values)
            if (Compare(value, candidate(item)) == 0)
              return !not;

          return not;
        };
      }

      if (not)
        throw this.Error("LIKE or IN");

      var op = this.Operator() ?? throw this.Error("a comparison");
      var right = this.Operand();
      return item => Compare(left(item), right(item)) is { } result && op switch {
        "=" => result == 0,
        "<>" or "!=" => result != 0,
        "<" => result < 0,
        "<=" => result <= 0,
        ">" => result > 0,
        _ => result >= 0,
      };
    }

    /// <summary>A member or a literal, as a reader of its value for an item.</summary>
    private Func<object?, object?> Operand() {
      this.SkipSpace();
      if (_at >= _text.Length)
        throw this.Error("a value");

      var c = _text[_at];
      if (c == '\'') {
        var literal = this.Quoted('\'');
        return _ => literal;
      }

      if (c == '#') {
        var text = this.Quoted('#');
        var date = DateTime.Parse(text, CultureInfo.InvariantCulture);
        return _ => date;
      }

      if (c == '[') {
        var name = this.Quoted(']', '[');
        return item => _read(item, name);
      }

      if (char.IsAsciiDigit(c) || c is '-' or '+' or '.') {
        var start = _at++;
        while (_at < _text.Length && (char.IsAsciiDigit(_text[_at]) || _text[_at] is '.' or 'e' or 'E'))
          ++_at;

        var number = decimal.Parse(_text.AsSpan(start, _at - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        return _ => number;
      }

      if (char.IsLetter(c) || c == '_') {
        var start = _at;
        while (_at < _text.Length && (char.IsLetterOrDigit(_text[_at]) || _text[_at] is '_' or '.'))
          ++_at;

        var word = _text[start.._at];
        if (word.Equals("TRUE", StringComparison.OrdinalIgnoreCase))
          return static _ => true;
        if (word.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
          return static _ => false;
        if (word.Equals("NULL", StringComparison.OrdinalIgnoreCase))
          return static _ => null;

        return item => _read(item, word);
      }

      throw this.Error("a value");
    }

    private string Quoted(char close, char open = '\0') {
      var start = ++_at;
      var text = new System.Text.StringBuilder();
      while (_at < _text.Length) {
        var c = _text[_at++];
        if (c != close) {
          text.Append(c);
          continue;
        }

        if (open == '\0' && _at < _text.Length && _text[_at] == close) {
          text.Append(close); // '' is a quote inside a string
          ++_at;
          continue;
        }

        return text.ToString();
      }

      _at = start - 1;
      throw this.Error($"a closing {close}");
    }

    private string? Operator() {
      this.SkipSpace();
      foreach (var op in (ReadOnlySpan<string>)["<>", "!=", "<=", ">=", "=", "<", ">"])
        if (string.CompareOrdinal(_text, _at, op, 0, op.Length) == 0) {
          _at += op.Length;
          return op;
        }

      return null;
    }

    private bool Symbol(string symbol) {
      this.SkipSpace();
      if (string.CompareOrdinal(_text, _at, symbol, 0, symbol.Length) != 0)
        return false;

      _at += symbol.Length;
      return true;
    }

    private bool Keyword(string keyword) {
      this.SkipSpace();
      var end = _at + keyword.Length;
      if (end > _text.Length || string.Compare(_text, _at, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) != 0
          || end < _text.Length && (char.IsLetterOrDigit(_text[end]) || _text[end] == '_'))
        return false;

      _at = end;
      return true;
    }

    public void SkipSpace() {
      while (_at < _text.Length && char.IsWhiteSpace(_text[_at]))
        ++_at;
    }

    private ArgumentException Error(string expected)
      => new($"The filter '{_text}' expects {expected} at position {_at + 1}.", "value");

    /// <summary>How two values compare, or <see langword="null"/> when either is null (a comparison with NULL is never true).</summary>
    private static int? Compare(object? left, object? right) {
      if (left is null or DBNull || right is null or DBNull)
        return null;

      // A literal is a string or a number: bring it to the member's type where that is how they compare.
      if (left is bool && right is string text && bool.TryParse(text, out var flag))
        right = flag;
      else if (left is DateTime && right is string date && DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        right = parsed;
      else if (left is Enum && right is decimal number)
        left = Convert.ToDecimal(left, CultureInfo.InvariantCulture);

      return CompareValues(left, right, ignoreCase: true);
    }

    private static bool Like(object? value, object? pattern) {
      if (value is null or DBNull || pattern?.ToString() is not { } text)
        return false;

      var subject = Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;
      var starts = text.Length > 0 && text[0] is '*' or '%';
      var ends = text.Length > 1 && text[^1] is '*' or '%';
      var core = text[(starts ? 1 : 0)..(ends ? text.Length - 1 : text.Length)];
      return (starts, ends) switch {
        (true, true) => subject.Contains(core, StringComparison.CurrentCultureIgnoreCase),
        (true, false) => subject.EndsWith(core, StringComparison.CurrentCultureIgnoreCase),
        (false, true) => subject.StartsWith(core, StringComparison.CurrentCultureIgnoreCase),
        _ => subject.Equals(core, StringComparison.CurrentCultureIgnoreCase),
      };
    }
  }
}
