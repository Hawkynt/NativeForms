using System.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// Converts one parsed VB.NET file of a <see cref="VbProjectModel"/> to C# text. Names are bound case-insensitively
/// against the project's declarations and spelled as declared; comments, documentation comments, regions and
/// symbolic <c>#If</c> blocks are carried over at their places. Where VB semantics depend on operand types the
/// syntax does not give (<c>&amp;</c>, <c>\</c>, <c>/</c>, <c>Not</c>, <c>CInt</c>), the text holds a
/// <c>__Vb.*</c> placeholder that <see cref="VbSemanticRepair"/> resolves with the C# semantic model.
/// </summary>
/// <remarks>
/// Each construct that is not converted, or converted with a change in behaviour, is reported with its VB
/// file and line. A statement that cannot be converted is kept as VB under <c>#if VISUALBASIC_ORIGINAL</c>.
/// </remarks>
internal sealed partial class VbConverter {
  /// <summary>The symbol under which unconverted VB statements are kept.</summary>
  internal const string OriginalSymbol = "VISUALBASIC_ORIGINAL";

  private readonly VbProjectModel _project;
  private readonly VbFile _file;
  private readonly VbSyntaxTree _tree;
  private readonly MigrationReport? _report;
  private readonly SortedSet<string> _usings = new(StringComparer.Ordinal);
  private readonly List<(VbTriviaKind Kind, int Start, int Line, string Text)> _comments = [];
  private readonly List<int> _lineStarts = [0];
  private readonly VbConditionals _conditionals;
  private CSharpWriter _w;
  /// <summary>The Visual Basic line being converted, which every writer of the file tags its lines with.</summary>
  private readonly CSharpWriter.SourceLine _source = new();
  private int _nextComment;
  private int _lastLine;
  private bool _reportedDisabled;

  // The place being converted.
  private string _ns = "";
  private VbTypeSymbol? _type;
  private MethodContext? _method;
  private readonly List<Dictionary<string, Local>> _scopes = [];
  private readonly List<Breakable> _breakables = [];
  private readonly List<string> _withTargets = [];
  private readonly HashSet<string> _usedNames = new(StringComparer.Ordinal);

  private VbConverter(VbProjectModel project, VbFile file, MigrationReport? report, IReadOnlyDictionary<string, object?> constants) {
    _project = project;
    _file = file;
    _tree = file.Tree;
    _report = report;
    _conditionals = new(constants);
    _w = new() { Source = _source };
    var text = _tree.Text;
    for (var i = 0; i < text.Length; ++i)
      if (VbLexer.IsLineBreak(text[i])) {
        if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
          ++i;
        _lineStarts.Add(i + 1);
      }
    foreach (var token in _tree.Tokens)
      foreach (var trivia in token.Leading)
        if (trivia.Kind is VbTriviaKind.Comment or VbTriviaKind.DocumentationComment or VbTriviaKind.Directive or VbTriviaKind.DisabledText)
          _comments.Add((trivia.Kind, trivia.Start, VbLexer.LineOf(_lineStarts, trivia.Start), text.Substring(trivia.Start, trivia.Length)));
  }

  /// <summary>
  /// Converts a file. <paramref name="report"/> is null in the first pass over the project, which only records what
  /// other files need (default instances of forms); the second pass writes the text and reports.
  /// </summary>
  /// <param name="lines">Receives, for each line of the C#, the Visual Basic line it came from (0 for none).</param>
  /// <param name="project">The project the file belongs to.</param>
  /// <param name="file">The file to convert.</param>
  /// <param name="report">Receives what was adjusted or kept; <see langword="null"/> in the first pass.</param>
  /// <param name="constants">The conditional compilation constants.</param>
  internal static string Convert(VbProjectModel project, VbFile file, MigrationReport? report, IReadOnlyDictionary<string, object?> constants, List<int>? lines = null) {
    var converter = new VbConverter(project, file, report, constants);
    return converter.ConvertFile(lines);
  }

  // ---- Context --------------------------------------------------------------------------------------------

  /// <summary>A local variable or parameter: its C# name and, when known, its C# type.</summary>
  private sealed record Local(string Name, string? Type, bool IsArray = false, string? ElementType = null, bool IsByRefParameter = false);

  private sealed class MethodContext {
    internal required string Name { get; init; }
    internal bool IsFunction { get; init; }
    internal string? ReturnType { get; init; }
    internal bool IsShared { get; init; }
    internal bool IsConstructor { get; init; }
    internal bool IsIterator { get; init; }
    internal bool InitializeComponent { get; init; }
    /// <summary>The local that holds a function's value when VB assigns it to the function name.</summary>
    internal string? ResultVariable { get; set; }
    /// <summary>Fields that the method's <c>Static</c> locals became.</summary>
    internal List<string> StaticFields { get; } = [];
  }

  /// <summary>An enclosing loop, <c>Select Case</c> or <c>Try</c>, for <c>Exit</c> and <c>Continue</c>.</summary>
  private sealed class Breakable {
    internal required string Kind { get; init; }
    /// <summary>Whether C# <c>break</c> leaves this construct (a loop or a switch, not an if-chain).</summary>
    internal bool BreakTarget { get; init; }
    internal bool Loop { get; init; }
    internal string? BreakLabel { get; set; }
    internal string? ContinueLabel { get; set; }
  }

  private void PushScope() => _scopes.Add(new(StringComparer.OrdinalIgnoreCase));

  private void PopScope() => _scopes.RemoveAt(_scopes.Count - 1);

  private Local Declare(string vbName, string? type, bool isArray = false, string? elementType = null, bool byRef = false) {
    var name = CSharpWriter.Name(vbName);
    var local = new Local(name, type, isArray, elementType, byRef);
    if (_scopes.Count == 0)
      this.PushScope();
    _scopes[^1][vbName] = local;
    _usedNames.Add(vbName);
    return local;
  }

  private Local? FindLocal(string name) {
    for (var i = _scopes.Count - 1; i >= 0; --i)
      if (_scopes[i].TryGetValue(name, out var local))
        return _queries > 0 && QueryKeywords.Contains(local.Name) ? local with { Name = "@" + local.Name } : local;
    return null;
  }

  /// <summary>A name no local, parameter or member of the current type uses yet: <c>loopTo</c>, <c>loopTo1</c>, …</summary>
  private string Fresh(string stem) {
    for (var n = 0; ; ++n) {
      var name = n == 0 ? stem : stem + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
      if (!_usedNames.Contains(name) && this.FindLocal(name) is null && _type?.Find(name) is null) {
        _usedNames.Add(name);
        return name;
      }
    }
  }

  private void Using(string ns) {
    if (ns.Length > 0)
      _usings.Add(ns);
  }

  private void Using(IEnumerable<string> namespaces) {
    foreach (var ns in namespaces)
      this.Using(ns);
  }

  // ---- Reporting --------------------------------------------------------------------------------------------

  private int LineOf(VbNode node) => _tree.LineOf(node);

  private void Report(VbNode node, string item, MigrationOutcome outcome, string detail) => this.Report(this.LineOf(node), item, outcome, detail);

  private void Report(int line, string item, MigrationOutcome outcome, string detail)
    => _report?.Add(new(_file.Path, line, item, outcome, detail));

  /// <summary>Thrown inside an expression the converter does not translate; the statement around it is kept as VB.</summary>
  private sealed class Unsupported(string what, string detail) : Exception(detail) {
    internal string What { get; } = what;
  }

  private static Exception NotConverted(string what, string detail) => new Unsupported(what, detail);

  // ---- Comments, blank lines and directives ---------------------------------------------------------------

  /// <summary>Writes the comments and directives that come before <paramref name="position"/>.</summary>
  private void Flush(int position) {
    while (_nextComment < _comments.Count && _comments[_nextComment].Start < position) {
      var (kind, start, line, text) = _comments[_nextComment++];
      if (kind == VbTriviaKind.DisabledText) {
        if (!_reportedDisabled)
          this.Report(line, "#If", MigrationOutcome.Adjusted, "Code excluded by an #If condition was left out; its condition was evaluated with the project's constants.");
        _reportedDisabled = true;
        _lastLine = line;
        continue;
      }
      _reportedDisabled = false;
      _source.Line = line;
      if (kind == VbTriviaKind.Directive) {
        this.Directive(text, line);
        _lastLine = line;
        continue;
      }
      this.Gap(line);
      _w.Line(Comment(kind, text));
      _lastLine = line;
      _ = start;
    }
  }

  private static string Comment(VbTriviaKind kind, string text) {
    if (kind == VbTriviaKind.DocumentationComment)
      return "///" + text[3..];
    var body = text[0] is '\'' or '\u2018' or '\u2019' ? text[1..] : text[3..];
    return "//" + body.TrimEnd();
  }

  /// <summary>Keeps one blank line where the VB source had one or more.</summary>
  private void Gap(int line) {
    if (_lastLine > 0 && line > _lastLine + 1)
      _w.BlankLine();
  }

  /// <summary>Writes a comment that ends the line <paramref name="line"/> after the statement just written.</summary>
  private void TrailingComment(int line) {
    if (_nextComment < _comments.Count && _comments[_nextComment] is { Kind: VbTriviaKind.Comment } next && next.Line == line) {
      _w.Trailing(Comment(next.Kind, next.Text));
      ++_nextComment;
    }
  }

  private void Directive(string text, int line) {
    var directive = VbDirective.Parse(text);
    var kept = _conditionals.Apply(directive);
    switch (directive.Kind) {
      case VbDirectiveKind.If when kept:
        _w.Directive("#if " + VbDirective.ToCSharp(directive.Condition));
        break;
      case VbDirectiveKind.ElseIf when kept:
        _w.Directive("#elif " + VbDirective.ToCSharp(directive.Condition));
        break;
      case VbDirectiveKind.Else when kept:
        _w.Directive("#else");
        break;
      case VbDirectiveKind.EndIf when kept:
        _w.Directive("#endif");
        break;
      case VbDirectiveKind.Region:
        this.Gap(line);
        _w.Line("#region " + directive.Name);
        break;
      case VbDirectiveKind.EndRegion:
        _w.Line("#endregion");
        break;
      case VbDirectiveKind.Const:
        this.Report(line, "#Const " + directive.Name, MigrationOutcome.Adjusted, "Evaluated during the conversion; C# defines symbols only at the top of a file or in the project.");
        break;
      case VbDirectiveKind.If or VbDirectiveKind.ElseIf or VbDirectiveKind.Else or VbDirectiveKind.EndIf:
        break;
      case VbDirectiveKind.DisableWarning or VbDirectiveKind.EnableWarning or VbDirectiveKind.ExternalSource or VbDirectiveKind.EndExternalSource or VbDirectiveKind.ExternalChecksum:
        this.Report(line, text.Trim(), MigrationOutcome.Adjusted, "Visual Basic compiler directive dropped.");
        break;
      default:
        this.Report(line, text.Trim(), MigrationOutcome.NeedsAttention, "Unknown directive dropped.");
        break;
    }
  }

  /// <summary>Writes the comments before a node, then a blank line if the source had one.</summary>
  private void Before(VbNode node) {
    var token = _tree.Tokens[node.First];
    this.Flush(token.Start);
    this.Gap(token.Line);
    _source.Line = token.Line;
  }

  private void After(VbNode node) {
    var line = _tree.Tokens[node.Last].Line;
    this.TrailingComment(line);
    _lastLine = Math.Max(_lastLine, line);
  }

  // ---- The file ---------------------------------------------------------------------------------------------

  private string ConvertFile(List<int>? lines) {
    var root = _tree.Root;
    foreach (var diagnostic in _tree.Diagnostics)
      this.Report(diagnostic.Line, "Syntax", MigrationOutcome.NeedsAttention, diagnostic.Message);

    var header = new CSharpWriter { Source = _source };
    var body = _w;
    var first = root.Members.FirstOrDefault(m => m is not (VbOption or VbImports));
    _w = header;
    this.Flush(first is null ? int.MaxValue : _tree.Tokens[first.First].Start);
    _w = body;
    _lastLine = 0;

    foreach (var member in root.Members) {
      switch (member) {
        case VbOption option:
          this.Option(option);
          continue;
        case VbImports imports:
          this.Imports(imports);
          continue;
      }
    }

    // The project's imports apply to assembly attributes too, in a file without any type as well.
    var assembly = root.Members.OfType<VbAttributesStatement>().ToList();
    if (assembly.Count > 0)
      this.ProjectUsings();
    foreach (var statement in assembly) {
      this.Before(statement);
      foreach (var list in statement.Attributes)
        _w.Line(this.AttributeList(list, list.Target?.ToLowerInvariant()));
      this.After(statement);
    }

    var declarations = root.Members.Where(m => m is not (VbOption or VbImports or VbAttributesStatement)).ToList();
    var inRoot = new List<VbDeclaration>();
    void FlushRoot() {
      if (inRoot.Count == 0)
        return;
      this.NamespaceBlock(_project.RootNamespace, inRoot);
      inRoot.Clear();
    }
    foreach (var declaration in declarations) {
      if (declaration is VbNamespace ns && ns.Name.Global) {
        FlushRoot();
        this.NamespaceBlock(ns.Name.Dotted, ns.Members, ns);
        continue;
      }
      inRoot.Add(declaration);
    }
    FlushRoot();
    this.Flush(int.MaxValue);

    var usings = new SortedSet<string>(_usings, Comparer<string>.Create(CompareUsings));
    var sb = new StringBuilder();
    sb.Append(header);
    lines?.AddRange(header.Sources);
    foreach (var ns in usings) {
      sb.Append(ns.Contains('=') ? "using " + ns + ";" : "using " + ns + ";").Append(_w.NewLine);
      lines?.Add(0);
    }
    if (usings.Count > 0 && _w.Length > 0) {
      sb.Append(_w.NewLine);
      lines?.Add(0);
    }
    sb.Append(_w);
    lines?.AddRange(_w.Sources);
    return sb.ToString();
  }

  // System first, then alphabetical; aliases last (Visual Studio's order).
  private static int CompareUsings(string a, string b) {
    static int Rank(string ns) => ns.Contains('=') ? 2 : ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal) ? 0 : 1;
    var rank = Rank(a).CompareTo(Rank(b));
    return rank != 0 ? rank : string.CompareOrdinal(a, b);
  }

  private void Option(VbOption option) {
    var on = option.Value is null || option.Value.Equals("On", StringComparison.OrdinalIgnoreCase);
    switch (option.Name.ToUpperInvariant()) {
      case "STRICT" when !on:
        this.Report(option, "Option Strict Off", MigrationOutcome.Adjusted, "C# checks types strictly: implicit narrowing conversions became explicit ones, late-bound calls are reported.");
        break;
      case "COMPARE" when option.Value?.Equals("Text", StringComparison.OrdinalIgnoreCase) == true:
        this.Report(option, "Option Compare Text", MigrationOutcome.Adjusted, "String comparisons use StringComparison.CurrentCultureIgnoreCase.");
        break;
      case "EXPLICIT" when !on:
        this.Report(option, "Option Explicit Off", MigrationOutcome.NeedsAttention, "Variables used without a declaration need one in C#.");
        break;
    }
  }

  private void Imports(VbImports imports) {
    foreach (var clause in imports.Clauses) {
      if (clause.Xml is not null) {
        // The XML literals, axis properties and GetXmlNamespace of the file resolve the prefix.
        if (!this.XmlImport(clause.Xml))
          this.Report(imports, "Imports " + clause.Xml, MigrationOutcome.NeedsAttention, "This XML namespace import is malformed.");
        continue;
      }
      var target = this.TypeName(clause.Target!);
      if (target.StartsWith("Microsoft.VisualBasic", StringComparison.Ordinal) && target != CompilerServices && clause.Alias is null)
        continue;
      this.Using(clause.Alias is null ? target : clause.Alias + " = " + target);
    }
  }

  /// <summary>The namespaces every file of the project imports, without the VB runtime (used only where a mapping needs it).</summary>
  private void ProjectUsings() {
    foreach (var import in _project.ProjectImports)
      if (!import.StartsWith("Microsoft.VisualBasic", StringComparison.OrdinalIgnoreCase))
        this.Using(import);
  }

  private void NamespaceBlock(string name, IReadOnlyList<VbDeclaration> members, VbNamespace? node = null) {
    var outer = _ns;
    _ns = name;
    if (node is not null)
      this.Before(node);
    if (name.Length > 0) {
      this.Gap(_lastLine + 2);
      _w.Open("namespace " + name);
    }
    this.ProjectUsings();
    this.Members(members);
    if (node is not null)
      this.Flush(_tree.Tokens[node.Last].Start);
    if (name.Length > 0)
      _w.Close();
    _ns = outer;
  }

  /// <summary>Declarations of a namespace or type, with the comments between them.</summary>
  private void Members(IEnumerable<VbDeclaration> members) {
    foreach (var member in members) {
      if (member is VbNamespace inner) {
        this.Before(inner);
        var outer = _ns;
        _ns = _project.NamespaceOf(_ns, inner.Name);
        _w.Open("namespace " + inner.Name.Dotted);
        this.Members(inner.Members);
        this.Flush(_tree.Tokens[inner.Last].Start);
        _w.Close();
        _ns = outer;
        continue;
      }
      this.Declaration(member);
    }
  }

  /// <summary>Keeps a declaration or statement as VB under <c>#if VISUALBASIC_ORIGINAL</c> and reports it.</summary>
  private void KeepOriginal(VbNode node, string what, string detail) {
    this.Report(node, what, MigrationOutcome.NeedsAttention, detail + $" The original is kept under #if {OriginalSymbol}.");
    _source.Line = this.LineOf(node);
    _w.Directive("#if " + OriginalSymbol);
    foreach (var line in _tree.TextOf(node).Split('\n')) {
      _w.Directive(line.TrimEnd('\r'));
      ++_source.Line;
    }
    --_source.Line;
    _w.Directive("#endif");
    // The comments inside are part of the kept text.
    var end = _tree.Tokens[node.Last];
    while (_nextComment < _comments.Count && _comments[_nextComment].Start < end.Start + end.Length) {
      if (_comments[_nextComment].Kind == VbTriviaKind.Directive)
        _conditionals.Apply(VbDirective.Parse(_comments[_nextComment].Text));
      ++_nextComment;
    }
    _lastLine = end.Line;
  }
}
