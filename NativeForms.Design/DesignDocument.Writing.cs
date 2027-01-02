using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignDocument {
  private const string DefaultIndent = "    ";

  /// <summary>
  /// Writes the document. A parsed file gets minimal text edits: unchanged statements keep their exact
  /// text, comments and blank lines, so an unedited document comes back byte for byte. A new document is
  /// written whole, in canonical order.
  /// </summary>
  /// <exception cref="InvalidOperationException">The document has errors; saving would have to guess.</exception>
  public string Write() {
    this.ThrowIfErrors();
    return _isNew ? this.WriteNew() : this.WriteEdits();
  }

  private string WriteNew() {
    var nl = _newLine;
    var sb = new StringBuilder();
    if (_statements.Exists(s => !s.Removed && s.Kind == DesignStatementKind.Binding))
      sb.Append("using ").Append(BindingNamespace).Append(';').Append(nl).Append(nl);

    if (this.Header.Namespace.Length > 0)
      sb.Append("namespace ").Append(this.Header.Namespace).Append(';').Append(nl).Append(nl);

    sb.Append("partial class ").Append(CodeNames.Escape(this.Header.Name)).Append(nl).Append('{').Append(nl);
    sb.Append(this.MethodText(DefaultIndent, DefaultIndent, allman: true));
    var fields = this.NewFieldsText(DefaultIndent);
    if (fields.Length > 0)
      sb.Append(nl).Append(fields);

    return sb.Append('}').Append(nl).ToString();
  }

  private string WriteEdits() {
    List<(int Start, int End, string Text)> edits = [];

    foreach (var s in _statements.Where(s => s.Original is not null))
      if (s.Removed)
        edits.Add((this.DeletionStart(s), s.Original!.FullSpan.End, ""));
      else
        edits.AddRange(s.Edits.Select(e => (e.Span.Start, e.Span.End, e.Text)));

    if (_method?.Body is { } body)
      this.AddStatementInsertions(body, edits);

    this.AddFieldEdits(edits);
    this.AddBindingUsing(edits);
    return Apply(_text, edits);
  }

  /// <summary>
  /// New statements go right after the nearest preceding parsed statement that stays, so they never land
  /// between a statement and its comments; with none before them, before the next one; in an empty body,
  /// right after the opening brace.
  /// </summary>
  private void AddStatementInsertions(BlockSyntax body, List<(int, int, string)> edits) {
    DesignStatement? previous = null;
    List<DesignStatement> run = [];

    foreach (var s in _statements) {
      if (s.Original is null) {
        run.Add(s);
        continue;
      }

      if (s.Removed)
        continue;

      if (run.Count > 0) {
        edits.Add(previous is not null ? this.InsertAfter(previous.Original!, run) : this.InsertBefore(s.Original, run));
        run.Clear();
      }

      previous = s;
    }

    if (run.Count == 0)
      return;

    if (previous is not null) {
      edits.Add(this.InsertAfter(previous.Original!, run));
      return;
    }

    var position = body.OpenBraceToken.FullSpan.End;
    var indent = this.IndentOfLine(_method!.SpanStart) + this.IndentUnit();
    var lead = _text[position - 1] == '\n' ? "" : _newLine;
    var tail = body.CloseBraceToken.GetPreviousToken().TrailingTrivia.Any(SyntaxKind.EndOfLineTrivia) || lead.Length == 0 ? "" : this.IndentOfLine(_method.SpanStart);
    edits.Add((position, position, lead + this.RenderStatements(run, indent) + tail));
  }

  private (int, int, string) InsertAfter(StatementSyntax anchor, List<DesignStatement> run) {
    var position = anchor.FullSpan.End;
    var lead = _text[position - 1] == '\n' ? "" : _newLine;
    return (position, position, lead + this.RenderStatements(run, this.IndentOfLine(anchor.SpanStart)));
  }

  private (int, int, string) InsertBefore(StatementSyntax anchor, List<DesignStatement> run) {
    var position = anchor.FullSpan.Start;
    var lead = position == this.LineStart(position) ? "" : _newLine;
    return (position, position, lead + this.RenderStatements(run, this.IndentOfLine(anchor.SpanStart)));
  }

  private string RenderStatements(IEnumerable<DesignStatement> statements, string indent) {
    var sb = new StringBuilder();
    foreach (var s in statements) {
      if (s.Banner is { } banner)
        sb.Append(indent).Append("//").Append(_newLine)
          .Append(indent).Append("// ").Append(banner).Append(_newLine)
          .Append(indent).Append("//").Append(_newLine);
      sb.Append(indent).Append(s.Text).Append(_newLine);
    }

    return sb.ToString();
  }

  /// <summary>
  /// A removed statement goes with its line and trailing comment. Comments on the lines above stay, except
  /// the <c>// name</c> banner when the whole component goes.
  /// </summary>
  private int DeletionStart(DesignStatement s) {
    var original = s.Original!;
    var start = Math.Max(original.FullSpan.Start, this.LineStart(original.SpanStart));
    // An extender call sits in the block of the control it extends, under that control's banner.
    var owner = s.Kind == DesignStatementKind.Extender ? s.Arguments[0] : s.Target;
    if (!s.RemoveBanner || owner is null)
      return start;

    var trivia = original.GetLeadingTrivia();
    for (var i = 0; i < trivia.Count; ++i) {
      if (!trivia[i].IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia[i].ToString()[2..].Trim() != owner)
        continue;

      var bannerStart = trivia[i].SpanStart;
      for (var j = i - 1; j >= 0; --j) {
        if (trivia[j].IsKind(SyntaxKind.WhitespaceTrivia) || trivia[j].IsKind(SyntaxKind.EndOfLineTrivia))
          continue;
        if (trivia[j].IsKind(SyntaxKind.SingleLineCommentTrivia) && trivia[j].ToString().Trim() == "//")
          bannerStart = trivia[j].SpanStart;
        break;
      }

      return Math.Min(start, this.LineStart(bannerStart));
    }

    return start;
  }

  private void AddFieldEdits(List<(int, int, string)> edits) {
    foreach (var group in _fields.Where(f => f.Declaration is not null).GroupBy(f => f.Declaration!)) {
      if (!group.Any(f => f.Removed))
        continue;

      var declaration = group.Key;
      var variables = declaration.Declaration.Variables;
      if (group.All(f => f.Removed) && group.Count() == variables.Count) {
        var start = this.LineStart(declaration.SpanStart);
        if (_text.AsSpan(start, declaration.SpanStart - start).Trim().Length > 0)
          start = declaration.SpanStart;
        edits.Add((start, declaration.FullSpan.End, ""));
        continue;
      }

      var keep = variables.Select(v => !group.Any(f => f.Removed && f.Declarator == v)).ToArray();
      edits.AddRange(CutEdits([.. variables], keep).Select(e => (e.Item1.Start, e.Item1.End, e.Item2)));
    }

    var added = this.NewFieldsText(null);
    var needsMethod = !this.HasInitializeComponent && _statements.Count > 0;
    if (added.Length == 0 && !needsMethod)
      return;

    // After the last component field that stays; a file without one (or without InitializeComponent, whose
    // fields cannot be components yet) gets them at the end of the class, after the created method.
    var anchor = _fields
      .Where(f => f.IsComponent && !f.Removed)
      .Select(f => f.Declaration!)
      .MaxBy(d => d.SpanStart);
    if (anchor is not null && !needsMethod) {
      var position = anchor.FullSpan.End;
      edits.Add((position, position, this.NewFieldsText(this.IndentOfLine(anchor.SpanStart))));
      return;
    }

    var close = _class!.CloseBraceToken;
    var lineStart = this.LineStart(close.SpanStart);
    var onOwnLine = _text.AsSpan(lineStart, close.SpanStart - lineStart).Trim().Length == 0;
    var memberIndent = this.MemberIndent();
    var sb = new StringBuilder(onOwnLine ? "" : _newLine);
    var hasPrevious = _class.Members.Count > 0;
    if (needsMethod) {
      if (hasPrevious)
        sb.Append(_newLine);
      sb.Append(this.MethodText(memberIndent, this.IndentUnit(), this.IsAllman()));
      hasPrevious = true;
    }

    if (added.Length > 0) {
      if (hasPrevious)
        sb.Append(_newLine);
      sb.Append(this.NewFieldsText(memberIndent));
    }

    if (!onOwnLine)
      sb.Append(this.IndentOfLine(_class.SpanStart));

    var at = onOwnLine ? lineStart : close.SpanStart;
    edits.Add((at, at, sb.ToString()));
  }

  private string NewFieldsText(string? indent) {
    var sb = new StringBuilder();
    foreach (var f in _fields.Where(f => f.Declaration is null))
      sb.Append(indent ?? "").Append("private ").Append(f.TypeName).Append(' ').Append(CodeNames.Escape(f.Name)).Append(';').Append(_newLine);
    return sb.ToString();
  }

  private string MethodText(string indent, string unit, bool allman) {
    var sb = new StringBuilder(indent).Append("private void InitializeComponent()");
    if (allman)
      sb.Append(_newLine).Append(indent).Append('{').Append(_newLine);
    else
      sb.Append(" {").Append(_newLine);

    return sb.Append(this.RenderStatements(_statements, indent + unit)).Append(indent).Append('}').Append(_newLine).ToString();
  }

  private bool IsAllman() {
    var open = _class!.OpenBraceToken;
    return this.LineStart(open.SpanStart) != this.LineStart(open.GetPreviousToken().SpanStart);
  }

  /// <summary>The indent of the class's members: taken from the first member, else one unit past the class.</summary>
  private string MemberIndent()
    => _class!.Members.FirstOrDefault() is { } first ? this.IndentOfLine(first.SpanStart) : this.IndentOfLine(_class.SpanStart) + this.IndentUnit();

  /// <summary>One level of indentation as the file uses it: the step from the class to its members.</summary>
  private string IndentUnit() {
    if (_class?.Members.FirstOrDefault() is not { } member)
      return DefaultIndent;

    var outer = this.IndentOfLine(_class.SpanStart);
    var inner = this.IndentOfLine(member.SpanStart);
    return inner.Length > outer.Length && inner.StartsWith(outer, StringComparison.Ordinal) ? inner[outer.Length..] : DefaultIndent;
  }

  private int LineStart(int position) {
    var start = position;
    while (start > 0 && _text[start - 1] != '\n')
      --start;
    return start;
  }

  private string IndentOfLine(int position) {
    var start = this.LineStart(position);
    var end = start;
    while (end < _text.Length && _text[end] is ' ' or '\t')
      ++end;
    return _text[start..end];
  }

  /// <summary>Applies non-overlapping edits; at one position an insertion goes before a deletion.</summary>
  private static string Apply(string text, List<(int Start, int End, string Text)> edits) {
    if (edits.Count == 0)
      return text;

    edits.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : (a.End - a.Start).CompareTo(b.End - b.Start));
    var sb = new StringBuilder(text.Length + 256);
    var position = 0;
    foreach (var (start, end, replacement) in edits) {
      if (start < position)
        throw new InvalidOperationException("Overlapping edits; this is a bug in the code model.");

      sb.Append(text, position, start - position).Append(replacement);
      position = end;
    }

    return sb.Append(text, position, text.Length - position).ToString();
  }
}
