using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>What a save moved out of the <c>.Designer.cs</c>, or kept there.</summary>
public enum DesignRelocationKind {
  /// <summary>A member that is not the designer's (a method, a non-component field, a nested type, ...), moved as written.</summary>
  Member,

  /// <summary>A customized <c>Dispose(bool)</c>, moved as written.</summary>
  Dispose,

  /// <summary>A <see cref="DesignStatementKind.Foreign"/> statement of <c>InitializeComponent</c>, moved into <c>OnComponentsInitialized()</c>.</summary>
  Statement,

  /// <summary>A using directive of the <c>.Designer.cs</c> the moved code may need, added to the code-behind.</summary>
  Using,

  /// <summary>Something that would have moved but stays where it is; <see cref="DesignRelocationEntry.Reason"/> says why.</summary>
  Kept,
}

/// <summary>One line of a save report.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="What">What it is about: <c>method LoadSettings()</c>, <c>field _count</c>, the statement's code.</param>
/// <param name="Reason">Why a <see cref="DesignRelocationKind.Kept"/> entry stayed; otherwise <see langword="null"/>.</param>
public sealed record DesignRelocationEntry(DesignRelocationKind Kind, string What, string? Reason = null) {
  /// <summary>The 1-based line in the <c>.Designer.cs</c> the moved or kept code starts on; 0 when it is about no single place.</summary>
  public int Line { get; init; }

  /// <inheritdoc/>
  public override string ToString() => this.Reason is null ? $"{this.Kind}: {this.What}" : $"{this.Kind}: {this.What} ({this.Reason})";
}

/// <summary>The outcome of <see cref="DesignRelocation.Relocate(string, string?, string, System.Func{string, bool}?)"/>: both texts and the report of what moved where.</summary>
/// <param name="DesignerText">The new <c>.Designer.cs</c> text; the old one when nothing moved.</param>
/// <param name="CodeBehind">The new code-behind text (created when it did not exist and something moved), or the old one.</param>
/// <param name="Entries">What moved, in file order, then what was kept and why.</param>
public sealed record DesignRelocationResult(string DesignerText, string? CodeBehind, IReadOnlyList<DesignRelocationEntry> Entries) {
  /// <summary>Whether anything moved.</summary>
  public bool HasMoves => this.Entries.Any(e => e.Kind is not (DesignRelocationKind.Kept or DesignRelocationKind.Using));

  /// <summary>
  /// The report as one line for a status bar, or empty when there is nothing to say:
  /// <c>Moved to MyForm.cs: field _count, method LoadSettings(), 2 statements into OnComponentsInitialized(). Kept: ...</c>
  /// </summary>
  /// <param name="codeFileName">The code-behind's file name, as the report names it.</param>
  public string Summary(string codeFileName) {
    ArgumentNullException.ThrowIfNull(codeFileName);
    var sb = new StringBuilder();
    List<string> moved = [.. this.Entries.Where(e => e.Kind is DesignRelocationKind.Member or DesignRelocationKind.Dispose).Select(e => e.What)];
    var statements = this.Entries.Count(e => e.Kind == DesignRelocationKind.Statement);
    if (statements > 0)
      moved.Add($"{statements} statement{(statements == 1 ? "" : "s")} into {DesignRelocation.HookName}()");
    if (moved.Count > 0)
      sb.Append("Moved to ").Append(codeFileName).Append(": ").Append(string.Join(", ", moved)).Append('.');

    var kept = this.Entries.Where(e => e.Kind == DesignRelocationKind.Kept).Select(e => $"{e.What} ({e.Reason})").ToList();
    if (kept.Count > 0)
      sb.Append(sb.Length > 0 ? " " : "").Append("Kept in the designer file: ").Append(string.Join(", ", kept)).Append('.');

    return sb.ToString();
  }
}

/// <summary>
/// Moves what is not UI initialization out of a <c>.Designer.cs</c> into the code-behind (<c>MyForm.cs</c>),
/// as a save does: members other than the component fields, <c>components</c>, <c>InitializeComponent</c>
/// and the standard <c>Dispose(bool)</c> move as written, with their comments; a customized
/// <c>Dispose(bool)</c> moves whole; <see cref="DesignStatementKind.Foreign"/> statements move, in order,
/// into <c>partial void OnComponentsInitialized()</c>, which the <c>.Designer.cs</c> declares and calls as
/// the last statement of <c>InitializeComponent</c>.
/// </summary>
/// <remarks>
/// Both files get text edits only: every byte that does not move stays. A part of the designed type with
/// the identical header is created in the code-behind when it has none, and the file when it does not
/// exist. Running it again on its own output moves nothing. Whatever cannot move safely stays and is
/// listed as <see cref="DesignRelocationKind.Kept"/> with the reason: a name the code-behind already
/// declares, a statement that shares a local variable with one that stays, a jump, conditional
/// compilation, or a code-behind with syntax errors.
/// </remarks>
/// <example>
/// <code>
/// var result = DesignRelocation.Relocate(designerText, File.Exists(codePath) ? File.ReadAllText(codePath) : null);
/// Console.WriteLine(result.Summary("MainForm.cs"));
/// </code>
/// </example>
public static class DesignRelocation {
  /// <summary>The partial method that runs the moved statements.</summary>
  public const string HookName = "OnComponentsInitialized";

  /// <summary>Computes the move. The texts are not changed in place; see <see cref="DesignRelocationResult"/>.</summary>
  /// <param name="designerText">The <c>.Designer.cs</c> text.</param>
  /// <param name="codeBehind">The code-behind text, or <see langword="null"/> when the file does not exist.</param>
  /// <param name="rootType">The base type a new part of the type gets when the <c>.Designer.cs</c> has no base list.</param>
  /// <param name="isEnumType">How to read the <c>.Designer.cs</c>; see <see cref="DesignDocument.Parse"/>.</param>
  /// <exception cref="InvalidOperationException">The <c>.Designer.cs</c> has errors; a save never guesses.</exception>
  public static DesignRelocationResult Relocate(string designerText, string? codeBehind, string rootType = "Form", Func<string, bool>? isEnumType = null) {
    ArgumentNullException.ThrowIfNull(designerText);
    ArgumentNullException.ThrowIfNull(rootType);
    var document = DesignDocument.Parse(designerText, isEnumType, rootType);
    if (document.HasErrors)
      throw new InvalidOperationException("The document has errors: " + document.Diagnostics.First(d => d.IsError));

    return new Mover(document, codeBehind, rootType).Run();
  }

  /// <summary>
  /// <see cref="Relocate(string, string?, string, Func{string, bool}?)"/> for the import: a statement
  /// <paramref name="stays"/> accepts is designer code the import wrote and stays without a report.
  /// </summary>
  internal static DesignRelocationResult Relocate(string designerText, string? codeBehind, string rootType, Func<StatementSyntax, bool> stays) {
    var document = DesignDocument.Parse(designerText, null, rootType);
    if (document.HasErrors)
      throw new InvalidOperationException("The document has errors: " + document.Diagnostics.First(d => d.IsError));

    return new Mover(document, codeBehind, rootType, stays).Run();
  }

  /// <summary>Whether a member is the <c>Dispose(bool)</c> a designer writes, give or take comments, braces and <c>this.</c>.</summary>
  internal static bool IsStandardDispose(MemberDeclarationSyntax member)
    => member is MethodDeclarationSyntax m && Mover.IsDispose(m) && Mover.IsStandardDispose(m);

  private sealed class Mover(DesignDocument document, string? codeBehind, string rootType, Func<StatementSyntax, bool>? stays = null) {
    private readonly string _text = document.SourceText;
    private readonly string _nl = document.NewLine;
    private readonly ClassDeclarationSyntax? _class = document.ClassSyntax;
    private readonly DesignTypeHeader _header = document.Header;
    private readonly List<DesignRelocationEntry> _entries = [];
    private readonly List<DesignRelocationEntry> _kept = [];

    public DesignRelocationResult Run() {
      if (_class is null)
        return this.Unchanged();

      var members = this.MovableMembers();
      var statements = this.MovableStatements();
      if (members.Count == 0 && statements.Count == 0)
        return this.Unchanged();

      if (_class.DescendantTrivia().Any(t => t.IsKind(SyntaxKind.IfDirectiveTrivia))) {
        _kept.Add(new(DesignRelocationKind.Kept, "everything", "the class uses conditional compilation"));
        return this.Unchanged();
      }

      if (codeBehind is not null && CodeBehind.HasSyntaxErrors(codeBehind)) {
        _kept.Add(new(DesignRelocationKind.Kept, "everything", "the code-behind has syntax errors"));
        return this.Unchanged();
      }

      if (statements.Count > 0 && !_class.Modifiers.Any(SyntaxKind.PartialKeyword)) {
        foreach (var s in statements)
          _kept.Add(new(DesignRelocationKind.Kept, Describe(s), "the class is not partial") { Line = this.LineOf(s) });
        statements.Clear();
      }

      if (statements.Count > 0 && codeBehind is not null && this.HasExpressionBodiedHook(codeBehind)) {
        foreach (var s in statements)
          _kept.Add(new(DesignRelocationKind.Kept, Describe(s), $"{HookName}() in the code-behind has no block body") { Line = this.LineOf(s) });
        statements.Clear();
      }

      if (members.Count == 0 && statements.Count == 0)
        return this.Unchanged();

      string designer;
      string code;
      try {
        designer = this.EditDesigner(members, statements);
        code = this.EditCodeBehind(members, statements);
      } catch (InvalidOperationException e) {
        _kept.Clear();
        _entries.Clear();
        _kept.Add(new(DesignRelocationKind.Kept, "everything", e.Message));
        return this.Unchanged();
      }

      // A move must never break either file; when it would, nothing moves.
      var check = DesignDocument.Parse(designer, rootType: rootType);
      if (check.HasErrors || CodeBehind.HasSyntaxErrors(code)) {
        _entries.Clear();
        _kept.Clear();
        _kept.Add(new(DesignRelocationKind.Kept, "everything", "moving it would break a file"));
        return this.Unchanged();
      }

      return new(designer, code, [.. _entries, .. _kept]);
    }

    private DesignRelocationResult Unchanged() => new(_text, codeBehind, [.. _kept]);

    // ---- what moves -------------------------------------------------------------------------------------

    private List<MemberDeclarationSyntax> MovableMembers() {
      List<MemberDeclarationSyntax> result = [];
      foreach (var member in _class!.Members) {
        if (this.IsDesignerMember(member, out var mixed)) {
          if (mixed)
            _kept.Add(new(DesignRelocationKind.Kept, DescribeMember(member), "it declares components and other fields together") { Line = this.LineOf(member) });
          continue;
        }

        if (CodeBehind.Declares(codeBehind, _header, member)) {
          _kept.Add(new(DesignRelocationKind.Kept, DescribeMember(member), "the code-behind already declares it") { Line = this.LineOf(member) });
          continue;
        }

        result.Add(member);
      }

      return result;
    }

    /// <summary>The fields of components and <c>components</c>, <c>InitializeComponent</c>, the standard <c>Dispose</c> and the hook's declaration.</summary>
    private bool IsDesignerMember(MemberDeclarationSyntax member, out bool mixed) {
      mixed = false;
      switch (member) {
        case FieldDeclarationSyntax field: {
          var designer = field.Declaration.Variables.Count(v => document.IsDesignerField(v.Identifier.ValueText));
          mixed = designer > 0 && designer < field.Declaration.Variables.Count;
          return designer > 0;
        }
        case MethodDeclarationSyntax m when m == document.MethodSyntax:
          return true;
        case MethodDeclarationSyntax m when IsHookDeclaration(m):
          return true;
        case MethodDeclarationSyntax m when IsDispose(m):
          return IsStandardDispose(m);
        default:
          return false;
      }
    }

    private List<StatementSyntax> MovableStatements() {
      if (document.MethodSyntax?.Body is not { } body)
        return [];

      var foreign = document.Statements.Where(s => s.Kind == DesignStatementKind.Foreign && stays?.Invoke(s.Original!) != true).Select(s => s.Original!).ToHashSet();
      foreach (var s in foreign.Where(IsJump).ToList()) {
        foreign.Remove(s);
        _kept.Add(new(DesignRelocationKind.Kept, Describe(s), "it changes the control flow") { Line = this.LineOf(s) });
      }

      // A statement that shares a local variable with one that stays has to stay too, until nothing changes.
      var declared = body.Statements.ToDictionary(s => s, DeclaredLocals);
      var used = body.Statements.ToDictionary(s => s, s => s.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Select(i => i.Identifier.ValueText).ToHashSet(StringComparer.Ordinal));
      bool changed;
      do {
        changed = false;
        var staying = body.Statements.Where(s => !foreign.Contains(s)).ToList();
        var stayingDeclares = staying.SelectMany(s => declared[s]).ToHashSet(StringComparer.Ordinal);
        var stayingUses = staying.SelectMany(s => used[s]).ToHashSet(StringComparer.Ordinal);
        foreach (var s in foreign.ToList())
          if (used[s].Overlaps(stayingDeclares) || declared[s].Overlaps(stayingUses)) {
            foreign.Remove(s);
            _kept.Add(new(DesignRelocationKind.Kept, Describe(s), "it shares a local variable with a statement that stays") { Line = this.LineOf(s) });
            changed = true;
          }
      } while (changed);

      return [.. body.Statements.Where(foreign.Contains)];
    }

    private static HashSet<string> DeclaredLocals(StatementSyntax statement) {
      HashSet<string> names = new(StringComparer.Ordinal);
      foreach (var node in statement.DescendantNodesAndSelf())
        switch (node) {
          case VariableDeclaratorSyntax v:
            names.Add(v.Identifier.ValueText);
            break;
          case SingleVariableDesignationSyntax d:
            names.Add(d.Identifier.ValueText);
            break;
          case LocalFunctionStatementSyntax f:
            names.Add(f.Identifier.ValueText);
            break;
          case ForEachStatementSyntax f:
            names.Add(f.Identifier.ValueText);
            break;
        }

      return names;
    }

    private static bool IsJump(StatementSyntax s)
      => s is ReturnStatementSyntax or GotoStatementSyntax or LabeledStatementSyntax or YieldStatementSyntax or BreakStatementSyntax or ContinueStatementSyntax
        || s.DescendantNodes(n => n is not (LambdaExpressionSyntax or AnonymousMethodExpressionSyntax or LocalFunctionStatementSyntax))
          .Any(n => n is ReturnStatementSyntax or GotoStatementSyntax or LabeledStatementSyntax or YieldStatementSyntax);

    private static bool IsHookDeclaration(MethodDeclarationSyntax m)
      => m.Identifier.ValueText == HookName && m.ParameterList.Parameters.Count == 0 && m.Body is null && m.ExpressionBody is null
        && m.Modifiers.Any(SyntaxKind.PartialKeyword);

    internal static bool IsDispose(MethodDeclarationSyntax m)
      => m.Identifier.ValueText == "Dispose" && m.ParameterList.Parameters is [{ Type: PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.BoolKeyword } }];

    private static readonly HashSet<string> _StandardDisposeBodies = BuildStandardBodies();

    private static HashSet<string> BuildStandardBodies() {
      string[] conditions = ["disposing && (components != null)", "disposing && components != null", "disposing && (components is not null)", "disposing && components is not null"];
      HashSet<string> result = new(StringComparer.Ordinal);
      foreach (var condition in conditions) {
        result.Add(Normalize($"{{ if ({condition}) {{ components.Dispose(); }} base.Dispose(disposing); }}"));
        result.Add(Normalize($"{{ if ({condition}) components.Dispose(); base.Dispose(disposing); }}"));
      }

      result.Add(Normalize("{ if (disposing) { components?.Dispose(); } base.Dispose(disposing); }"));
      result.Add(Normalize("{ if (disposing) components?.Dispose(); base.Dispose(disposing); }"));

      // Visual Studio .NET 2003 and SharpDevelop test the container inside the disposing branch.
      foreach (var inner in new[] { "components != null", "(components != null)", "components is not null" })
        foreach (var dispose in new[] { "{ components.Dispose(); }", "components.Dispose();" })
          foreach (var wrap in new[] { "{{ {0} }}", "{0}" })
            result.Add(Normalize($"{{ if (disposing) {string.Format(System.Globalization.CultureInfo.InvariantCulture, wrap, $"if ({inner}) {dispose}")} base.Dispose(disposing); }}"));
      return result;
    }

    private static string Normalize(string block)
      => SyntaxFactory.ParseStatement(block).NormalizeWhitespace().ToFullString().Replace("this.", "", StringComparison.Ordinal);

    /// <summary>The <c>Dispose(bool)</c> the Windows Forms designer writes, give or take comments, braces and <c>this.</c>.</summary>
    internal static bool IsStandardDispose(MethodDeclarationSyntax m) {
      if (m.Body is not { } body)
        return false;

      var stripped = SyntaxFactory.ParseStatement(body.ToString()).WithoutTrivia();
      var clean = (BlockSyntax)new CommentStripper().Visit(stripped);
      return _StandardDisposeBodies.Contains(clean.NormalizeWhitespace().ToFullString().Replace("this.", "", StringComparison.Ordinal));
    }

    private sealed class CommentStripper : CSharpSyntaxRewriter {
      public override SyntaxTrivia VisitTrivia(SyntaxTrivia trivia)
        => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) ? default : trivia;
    }

    private bool HasExpressionBodiedHook(string code) {
      var root = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Preview)).GetCompilationUnitRoot();
      return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
        .Any(m => m.Identifier.ValueText == HookName && m.ParameterList.Parameters.Count == 0 && m.ExpressionBody is not null
          && m.Parent is ClassDeclarationSyntax c && c.Identifier.ValueText == _header.Name);
    }

    // ---- the .Designer.cs -------------------------------------------------------------------------------

    private string EditDesigner(List<MemberDeclarationSyntax> members, List<StatementSyntax> statements) {
      List<(int Start, int End)> removals = [.. this.MemberBlocks(members).Select(b => (b.Start, b.End)), .. statements.Select(s => (this.StatementStart(s), s.FullSpan.End))];
      removals.Sort();

      // Adjacent removals are one, so the blank lines around them are judged once.
      List<(int Start, int End, string Text)> edits = [];
      for (var i = 0; i < removals.Count; ++i) {
        var (start, end) = removals[i];
        while (i + 1 < removals.Count && removals[i + 1].Start <= end)
          end = Math.Max(end, removals[++i].End);

        var (s, e) = this.Extend(start, end);
        edits.Add((s, e, ""));
      }

      if (statements.Count > 0) {
        var method = document.MethodSyntax!;
        var body = method.Body!;
        if (!body.Statements.Any(DesignDocument.IsInitializedHook)) {
          var call = (document.QualifiesMembers ? "this." : "") + HookName + "();";
          var anchor = body.Statements.LastOrDefault(s => !statements.Contains(s));
          if (anchor is not null) {
            var at = anchor.FullSpan.End;
            var lead = _text[at - 1] == '\n' ? "" : _nl;
            edits.Add((at, at, lead + this.IndentOfLine(anchor.SpanStart) + call + _nl));
          } else {
            var at = body.OpenBraceToken.FullSpan.End;
            var lead = _text[at - 1] == '\n' ? "" : _nl;
            var indent = this.IndentOfLine(method.SpanStart) + this.IndentUnit();
            var closeOnOwnLine = this.LineStart(body.CloseBraceToken.SpanStart) != this.LineStart(at - 1) || lead.Length > 0;
            edits.Add((at, at, lead + indent + call + _nl + (lead.Length > 0 && !closeOnOwnLine ? this.IndentOfLine(method.SpanStart) : "")));
          }
        }

        if (!_class!.Members.OfType<MethodDeclarationSyntax>().Any(IsHookDeclaration)) {
          var at = method.FullSpan.End;
          var lead = _text[at - 1] == '\n' ? "" : _nl;
          edits.Add((at, at, lead + _nl + this.IndentOfLine(method.SpanStart) + "partial void " + HookName + "();" + _nl));
        }
      }

      return Apply(_text, edits);
    }

    /// <summary>
    /// The text ranges that move, in file order: a member with the comments right above it (not past a blank
    /// line or a directive) through the end of its line; a <c>#region</c> whose members all move goes whole.
    /// </summary>
    private List<(int Start, int End, List<MemberDeclarationSyntax> Members)> MemberBlocks(List<MemberDeclarationSyntax> members) {
      var moving = members.ToHashSet();
      List<(int Start, int End, List<MemberDeclarationSyntax> Members)> blocks = [];

      // Regions in the class body, paired; the outermost one whose members all move goes whole.
      List<(int Start, int End)> regions = [];
      Stack<SyntaxTrivia> open = [];
      foreach (var t in _class!.DescendantTrivia(descendIntoTrivia: true)) {
        if (t.IsKind(SyntaxKind.RegionDirectiveTrivia))
          open.Push(t);
        else if (t.IsKind(SyntaxKind.EndRegionDirectiveTrivia) && open.Count > 0) {
          var start = open.Pop();
          if (start.SpanStart > _class.OpenBraceToken.SpanStart)
            regions.Add((this.LineStart(start.SpanStart), this.LineEnd(t.Span.End)));
        }
      }

      HashSet<MemberDeclarationSyntax> taken = [];
      foreach (var (start, end) in regions.OrderBy(r => r.Start).ThenByDescending(r => r.End)) {
        var inside = _class.Members.Where(m => m.SpanStart > start && m.Span.End < end).ToList();
        if (inside.Count == 0 || !inside.TrueForAll(moving.Contains) || inside.Exists(taken.Contains))
          continue;

        // Nothing else of the class may lie in it (a kept member's comment, a statement of InitializeComponent).
        if (_class.Members.Any(m => !inside.Contains(m) && m.FullSpan.End > start && m.SpanStart < end))
          continue;

        blocks.Add((start, end, inside));
        taken.UnionWith(inside);
      }

      foreach (var member in members.Where(m => !taken.Contains(m))) {
        blocks.Add((this.AttachedStart(member, statement: false), member.FullSpan.End, [member]));
      }

      blocks.Sort((a, b) => a.Start.CompareTo(b.Start));
      return blocks;
    }

    /// <summary>Where a node's own comments start: after the last blank line or directive in its leading trivia; a statement leaves a <c>//</c> banner behind.</summary>
    private int AttachedStart(SyntaxNode node, bool statement) {
      var trivia = node.GetLeadingTrivia();
      var start = this.LineStart(node.SpanStart);
      if (_text.AsSpan(start, node.SpanStart - start).Trim().Length > 0)
        return node.FullSpan.Start;

      for (var i = trivia.Count - 1; i >= 0; --i) {
        var t = trivia[i];
        if (t.IsKind(SyntaxKind.WhitespaceTrivia) || t.IsKind(SyntaxKind.EndOfLineTrivia)) {
          if (t.IsKind(SyntaxKind.EndOfLineTrivia) && this.IsBlankLine(t.SpanStart))
            break;
          continue;
        }

        var isComment = t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)
          || t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
        if (!isComment || (statement && t.ToString().Trim() == "//"))
          break;

        start = this.LineStart(t.SpanStart);
      }

      return start;
    }

    private int StatementStart(StatementSyntax s) => this.AttachedStart(s, statement: true);

    /// <summary>
    /// A removal also takes one blank line next to it when it would otherwise leave two in a row, or one
    /// right after an opening brace or a <c>#region</c>, or right before a closing brace.
    /// </summary>
    private (int Start, int End) Extend(int start, int end) {
      if (start == 0 || end >= _text.Length)
        return (start, end);

      var previousLine = this.LineStart(start - 1);
      var previous = _text.AsSpan(previousLine, start - previousLine).Trim();
      var nextLineEnd = this.LineEnd(end);
      var next = _text.AsSpan(end, nextLineEnd - end).Trim();

      if (previous.Length == 0 && (next.Length == 0 || next[0] == '}'))
        return (previousLine, end);
      if (next.Length == 0 && (previous.EndsWith("{") || previous.StartsWith("#region")))
        return (start, nextLineEnd);

      return (start, end);
    }

    // ---- the code-behind --------------------------------------------------------------------------------

    private string EditCodeBehind(List<MemberDeclarationSyntax> members, List<StatementSyntax> statements) {
      var code = codeBehind;
      var blocks = this.MemberBlocks(members);
      foreach (var block in blocks)
        foreach (var m in block.Members)
          _entries.Add(new(m is MethodDeclarationSyntax d && IsDispose(d) ? DesignRelocationKind.Dispose : DesignRelocationKind.Member, DescribeMember(m)) { Line = this.LineOf(m) });
      foreach (var s in statements)
        _entries.Add(new(DesignRelocationKind.Statement, Describe(s)) { Line = this.LineOf(s) });

      var appendToHook = statements.Count > 0 && code is not null
        ? CodeBehind.AppendToMethod(code, _header, HookName, (indent, nl) => this.RenderStatements(statements, indent, nl))
        : null;
      if (appendToHook is not null) {
        code = appendToHook;
        statements = [];
      }

      if (blocks.Count > 0 || statements.Count > 0)
        code = CodeBehind.AddMembers(code, _header, rootType, layout => this.RenderMembers(blocks, statements, layout), _nl, this.Usings());

      if (codeBehind is not null) {
        var before = code!;
        code = CodeBehind.AddUsings(code!, this.Usings());
        if (!ReferenceEquals(before, code))
          foreach (var u in this.Usings().Where(u => !codeBehind.Contains(u, StringComparison.Ordinal)))
            _entries.Add(new(DesignRelocationKind.Using, u));
      }

      return code!;
    }

    private List<string> Usings() {
      var root = _class!.SyntaxTree.GetCompilationUnitRoot();
      return [.. root.Usings.Select(u => u.ToString().Trim())];
    }

    private string RenderMembers(List<(int Start, int End, List<MemberDeclarationSyntax> Members)> blocks, List<StatementSyntax> statements, CodeBehind.MemberLayout layout) {
      var sb = new StringBuilder();
      foreach (var block in blocks) {
        if (sb.Length > 0)
          sb.Append(layout.NewLine);

        var text = _text[block.Start..block.End];
        var first = block.Members[0];
        sb.Append(this.Reindent(text.TrimStart('\r', '\n'), block.Start + (text.Length - text.TrimStart('\r', '\n').Length), this.IndentOfLine(first.SpanStart), layout.Indent, layout.NewLine));
        if (sb[^1] != '\n')
          sb.Append(layout.NewLine);
      }

      if (statements.Count > 0) {
        if (sb.Length > 0)
          sb.Append(layout.NewLine);

        sb.Append(layout.Indent).Append("partial void ").Append(HookName).Append("()");
        if (layout.Allman)
          sb.Append(layout.NewLine).Append(layout.Indent).Append('{').Append(layout.NewLine);
        else
          sb.Append(" {").Append(layout.NewLine);

        sb.Append(this.RenderStatements(statements, layout.Indent + layout.Unit, layout.NewLine))
          .Append(layout.Indent).Append('}').Append(layout.NewLine);
      }

      return sb.ToString();
    }

    private string RenderStatements(List<StatementSyntax> statements, string indent, string nl) {
      var sb = new StringBuilder();
      foreach (var s in statements) {
        var start = this.StatementStart(s);
        var text = _text[start..s.FullSpan.End];
        sb.Append(this.Reindent(text, start, this.IndentOfLine(s.SpanStart), indent, nl));
        if (sb[^1] != '\n')
          sb.Append(nl);
      }

      return sb.ToString();
    }

    /// <summary>
    /// Moves a block of lines from one indentation to another and to another line ending. Lines that start
    /// inside a multi-line string or comment are left exactly as they are, line break included.
    /// </summary>
    private string Reindent(string block, int offset, string from, string to, string nl) {
      var root = _class!.SyntaxTree.GetRoot();
      var sb = new StringBuilder(block.Length + 64);
      var position = 0;
      var protectedLine = false;
      while (position < block.Length) {
        var lf = block.IndexOf('\n', position);
        var lineEnd = lf < 0 ? block.Length : lf + 1;
        var line = block[position..lineEnd];
        var content = line.TrimEnd('\r', '\n');
        var lineBreak = line[content.Length..];

        if (!protectedLine && content.StartsWith(from, StringComparison.Ordinal))
          content = to + content[from.Length..];
        else if (!protectedLine && content.Trim().Length == 0)
          content = "";

        var nextProtected = lineEnd < block.Length && IsInsideToken(root, offset + lineEnd);
        sb.Append(content).Append(lineBreak.Length == 0 ? "" : nextProtected ? lineBreak : nl);
        protectedLine = nextProtected;
        position = lineEnd;
      }

      return sb.ToString();
    }

    private static bool IsInsideToken(SyntaxNode root, int position) {
      var token = root.FindToken(position, findInsideTrivia: true);
      if (token.SpanStart < position && position < token.Span.End)
        return true;

      var trivia = root.FindTrivia(position, findInsideTrivia: true);
      return trivia.SpanStart < position && position < trivia.Span.End
        && (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) || trivia.IsKind(SyntaxKind.DisabledTextTrivia));
    }

    // ---- descriptions and text helpers ------------------------------------------------------------------

    private static string Describe(StatementSyntax s) {
      var text = s.ToString();
      var firstLine = text.Split('\n')[0].TrimEnd('\r').Trim();
      return firstLine.Length > 60 ? firstLine[..57] + "..." : firstLine;
    }

    private static string DescribeMember(MemberDeclarationSyntax member) => member switch {
      MethodDeclarationSyntax m when IsDispose(m) => "Dispose(bool)",
      MethodDeclarationSyntax m => $"method {m.Identifier.ValueText}({string.Join(", ", m.ParameterList.Parameters.Select(p => p.Type?.ToString()))})",
      ConstructorDeclarationSyntax c => $"constructor {c.Identifier.ValueText}({string.Join(", ", c.ParameterList.Parameters.Select(p => p.Type?.ToString()))})",
      FieldDeclarationSyntax f => $"field {string.Join(", ", f.Declaration.Variables.Select(v => v.Identifier.ValueText))}",
      EventFieldDeclarationSyntax e => $"event {string.Join(", ", e.Declaration.Variables.Select(v => v.Identifier.ValueText))}",
      EventDeclarationSyntax e => $"event {e.Identifier.ValueText}",
      PropertyDeclarationSyntax p => $"property {p.Identifier.ValueText}",
      IndexerDeclarationSyntax => "indexer",
      BaseTypeDeclarationSyntax t => $"type {t.Identifier.ValueText}",
      DelegateDeclarationSyntax d => $"delegate {d.Identifier.ValueText}",
      OperatorDeclarationSyntax o => $"operator {o.OperatorToken.ValueText}",
      ConversionOperatorDeclarationSyntax c => $"conversion to {c.Type}",
      DestructorDeclarationSyntax d => $"finalizer ~{d.Identifier.ValueText}()",
      _ => member.Kind().ToString(),
    };

    private int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    private bool IsBlankLine(int position) {
      var start = this.LineStart(position);
      var end = this.LineEnd(start);
      return _text.AsSpan(start, end - start).Trim().Length == 0;
    }

    private int LineStart(int position) {
      var start = position;
      while (start > 0 && _text[start - 1] != '\n')
        --start;
      return start;
    }

    /// <summary>The position after the line's break (or the end of the text).</summary>
    private int LineEnd(int position) {
      var lf = _text.IndexOf('\n', position);
      return lf < 0 ? _text.Length : lf + 1;
    }

    private string IndentOfLine(int position) {
      var start = this.LineStart(position);
      var end = start;
      while (end < _text.Length && _text[end] is ' ' or '\t')
        ++end;
      return _text[start..end];
    }

    private string IndentUnit() {
      if (_class!.Members.FirstOrDefault() is not { } member)
        return "    ";

      var outer = this.IndentOfLine(_class.SpanStart);
      var inner = this.IndentOfLine(member.SpanStart);
      return inner.Length > outer.Length && inner.StartsWith(outer, StringComparison.Ordinal) ? inner[outer.Length..] : "    ";
    }

    private static string Apply(string text, List<(int Start, int End, string Text)> edits) {
      edits.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : (a.End - a.Start).CompareTo(b.End - b.Start));
      var sb = new StringBuilder(text.Length);
      var position = 0;
      foreach (var (start, end, replacement) in edits) {
        if (start < position)
          throw new InvalidOperationException("the moves overlap");

        sb.Append(text, position, start - position).Append(replacement);
        position = end;
      }

      return sb.Append(text, position, text.Length - position).ToString();
    }
  }
}
