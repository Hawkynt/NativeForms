using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// The C# text emitter: lines with four-space indentation and Allman braces, the layout Visual Studio gives
/// C# WinForms projects, plus the C# spelling of names, literals and strings.
/// </summary>
internal sealed class CSharpWriter {
  private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal) {
    "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal",
    "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
    "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null",
    "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte",
    "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
    "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
  };

  private readonly StringBuilder _text = new();
  private int _indent;
  private bool _lineOpen;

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
      return;
    }
    this.EndLine();
    _text.Append(' ', _indent * 4).Append(text).Append(this.NewLine);
  }

  /// <summary>One blank line, unless the previous line is blank or opens a block.</summary>
  internal void BlankLine() {
    this.EndLine();
    if (!this.AtBlockStart)
      _text.Append(this.NewLine);
  }

  /// <summary>Appends a comment to the line just written: <c>x = 1; // note</c>.</summary>
  internal void Trailing(string comment) {
    var end = _text.Length;
    if (end >= this.NewLine.Length && _text.ToString(end - this.NewLine.Length, this.NewLine.Length) == this.NewLine)
      _text.Length = end - this.NewLine.Length;
    _text.Append(' ').Append(comment).Append(this.NewLine);
  }

  private void EndLine() {
    if (_lineOpen) {
      _text.Append(this.NewLine);
      _lineOpen = false;
    }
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

  /// <summary>Appends text written by another writer at the same indentation.</summary>
  internal void Raw(string text) {
    this.EndLine();
    _text.Append(text);
  }

  /// <summary>A directive line, always in column one.</summary>
  internal void Directive(string text) {
    this.EndLine();
    _text.Append(text).Append(this.NewLine);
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
