using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// The C# text emitter: lines with four-space indentation and Allman braces, the layout Visual Studio gives
/// C# WinForms projects, plus the C# spelling of names, literals and strings.
/// </summary>
internal sealed class CSharpWriter {
  /// <summary>The line of the Visual Basic source being converted; 0 before the first.</summary>
  internal sealed class SourceLine {
    internal int Line { get; set; }
  }

  private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal) {
    "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal",
    "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
    "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null",
    "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte",
    "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
    "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
  };

  private readonly StringBuilder _text = new();
  private readonly List<int> _sources = [];
  private int _tagged;
  private int _indent;
  private bool _lineOpen;

  /// <summary>The Visual Basic line being converted, shared by the writers of one file; each line written is tagged with it.</summary>
  internal SourceLine Source { get; init; } = new();

  /// <summary>For each line written, the Visual Basic line it was written for (0 for none), so report entries name both (#620).</summary>
  internal IReadOnlyList<int> Sources {
    get {
      this.Tag();
      return _sources;
    }
  }

  internal string NewLine { get; init; } = "\r\n";

  internal int Indent {
    get => _indent;
    set => _indent = Math.Max(0, value);
  }

  internal int Length => _text.Length;

  /// <summary>Whether the last written line is empty or an opening brace, so no blank line is due.</summary>
  internal bool AtBlockStart {
    get {
      var end = _text.Length;
      while (end > 0 && _text[end - 1] is '\r' or '\n')
        --end;
      if (end == 0)
        return true;
      var start = end;
      while (start > 0 && _text[start - 1] is not ('\r' or '\n'))
        --start;
      var last = _text.ToString(start, end - start).Trim();
      return last.Length == 0 || last == "{" || end < _text.Length - this.NewLine.Length;
    }
  }

  internal void Line(string text = "") {
    if (text.Length == 0) {
      this.EndLine();
      _text.Append(this.NewLine);
      this.Tag();
      return;
    }
    this.EndLine();
    _text.Append(' ', _indent * 4).Append(text).Append(this.NewLine);
    this.Tag();
  }

  /// <summary>One blank line, unless the previous line is blank or opens a block.</summary>
  internal void BlankLine() {
    this.EndLine();
    if (!this.AtBlockStart)
      _text.Append(this.NewLine);
    this.Tag();
  }

  /// <summary>Appends a comment to the line just written: <c>x = 1; // note</c>.</summary>
  internal void Trailing(string comment) {
    this.Tag();
    var end = _text.Length;
    if (end >= this.NewLine.Length && _text.ToString(end - this.NewLine.Length, this.NewLine.Length) == this.NewLine) {
      _text.Length = end - this.NewLine.Length;
      // The line keeps the source it was written for.
      _tagged = _text.Length;
      _text.Append(' ').Append(comment).Append(this.NewLine);
      _tagged = _text.Length;
      return;
    }
    _text.Append(' ').Append(comment).Append(this.NewLine);
    this.Tag();
  }

  private void EndLine() {
    if (_lineOpen) {
      _text.Append(this.NewLine);
      _lineOpen = false;
    }
  }

  /// <summary>Tags the lines written since the last call with the current source line.</summary>
  private void Tag() {
    for (; _tagged < _text.Length; ++_tagged)
      if (_text[_tagged] == '\n')
        _sources.Add(this.Source.Line);
  }

  internal void Open(string header) {
    this.Line(header);
    this.Line("{");
    ++_indent;
  }

  internal void Close(string suffix = "") {
    --_indent;
    this.Line("}" + suffix);
  }

  /// <summary>Appends text written by another writer at the same indentation, with the source lines it was tagged with.</summary>
  internal void Raw(CSharpWriter other) {
    this.EndLine();
    this.Tag();
    _text.Append(other._text);
    _sources.AddRange(other.Sources);
    _tagged = _text.Length;
  }

  /// <summary>A directive line, always in column one.</summary>
  internal void Directive(string text) {
    this.EndLine();
    _text.Append(text).Append(this.NewLine);
    this.Tag();
  }

  public override string ToString() => _text.ToString();

  // ---- Spelling ------------------------------------------------------------------------------------------

  internal static bool IsKeyword(string name) => Keywords.Contains(name);

  /// <summary>A name as a C# identifier: <c>@class</c> for a C# keyword.</summary>
  internal static string Name(string name) => Keywords.Contains(name) ? "@" + name : name;

  /// <summary>A C# string literal: verbatim when it holds backslashes and no control characters.</summary>
  internal static string String(string value) {
    if (value.Contains('\\') && !value.Any(char.IsControl))
      return "@\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    var sb = new StringBuilder(value.Length + 2).Append('"');
    foreach (var c in value)
      sb.Append(Escape(c, '"'));
    return sb.Append('"').ToString();
  }

  internal static string Char(char value) => "'" + Escape(value, '\'') + "'";

  /// <summary>The text of a C# interpolated string part: braces doubled, quotes and controls escaped.</summary>
  internal static string InterpolationText(string value) {
    var sb = new StringBuilder(value.Length);
    foreach (var c in value)
      sb.Append(c switch { '{' => "{{", '}' => "}}", _ => Escape(c, '"') });
    return sb.ToString();
  }

  private static string Escape(char c, char quote) => c switch {
    '\\' => "\\\\",
    '\0' => "\\0",
    '\a' => "\\a",
    '\b' => "\\b",
    '\f' => "\\f",
    '\n' => "\\n",
    '\r' => "\\r",
    '\t' => "\\t",
    '\v' => "\\v",
    _ when c == quote => "\\" + c,
    _ when char.IsControl(c) => "\\u" + ((int)c).ToString("X4", CultureInfo.InvariantCulture),
    _ => c.ToString(),
  };
}
