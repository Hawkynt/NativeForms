using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Brings the designer code older and other designers wrote (#476) into the shape the designer reads, before
/// the WinForms conversion runs: a single-file form (Visual Studio .NET 2002/2003, <c>InitializeComponent</c>
/// in the form's own, non-partial class) becomes <c>Form1.cs</c> plus a partial <c>Form1.Designer.cs</c>;
/// <c>AutoScaleBaseSize</c> becomes <c>AutoScaleDimensions</c> and <c>AutoScaleMode</c>; statements a designer
/// does not write (loops, helper calls) move from <c>InitializeComponent</c> into
/// <c>OnComponentsInitialized()</c> in the code-behind, as a save does (<see cref="DesignRelocation"/>).
/// Every change gets a report entry with file and line.
/// </summary>
internal static class LegacyDesignerCode {
  private const string Initialize = "InitializeComponent";

  /// <summary>The <c>.Designer.cs</c> a code file pairs with: <c>Form1.cs</c> → <c>Form1.Designer.cs</c>.</summary>
  internal static string DesignerFileOf(string codeFile) => codeFile[..^".cs".Length] + WinFormsConverter.DesignerSuffix;

  /// <summary>Whether the text declares <c>InitializeComponent()</c> with a body, so it is a form's designer code.</summary>
  internal static bool DeclaresInitializeComponent(string text)
    => text.Contains(Initialize, StringComparison.Ordinal) && FormClass(CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot()) is not null;

  /// <summary>
  /// Puts the designed class, its members and the statements of <c>InitializeComponent</c> on lines of their own (#1017).
  /// The import takes a member or a statement out, or puts it under <c>#if</c>, by its lines, as designers write one per
  /// line; code on one line would lose its neighbours with it. Text that has those line breaks comes back unchanged.
  /// </summary>
  internal static string BreakLines(string text) {
    if (!text.Contains(Initialize, StringComparison.Ordinal) || FormClass(Parse(text)) is not { } type)
      return text;

    const string defaultUnit = "    ";
    var lines = new TextBlocks(text, null);
    var nl = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var edits = new List<(int Start, int End, string Text)>();
    var closers = new List<(SyntaxToken Brace, string Indent)>();

    var outer = "";
    foreach (var ns in type.Ancestors().OfType<NamespaceDeclarationSyntax>().Reverse()) {
      outer = lines.OwnsLine(ns) ? lines.IndentOfLine(ns.SpanStart) : outer;
      closers.Add((ns.CloseBraceToken, outer));
      outer += defaultUnit;
    }
    var classIndent = Own(type, outer);
    var firstMember = type.Members.FirstOrDefault(m => lines.OwnsLine(m));
    var memberIndent = firstMember is null ? classIndent + defaultUnit : lines.IndentOfLine(firstMember.SpanStart);
    foreach (var member in type.Members)
      Own(member, memberIndent);
    closers.Add((type.CloseBraceToken, classIndent));

    if (type.Members.OfType<MethodDeclarationSyntax>().First(IsInitialize).Body is { Statements: { Count: > 0 } statements } body) {
      var unit = memberIndent.Length > classIndent.Length && memberIndent.StartsWith(classIndent, StringComparison.Ordinal) ? memberIndent[classIndent.Length..] : defaultUnit;
      var firstStatement = statements.FirstOrDefault(s => lines.OwnsLine(s));
      var statementIndent = firstStatement is null ? memberIndent + unit : lines.IndentOfLine(firstStatement.SpanStart);
      foreach (var statement in statements)
        Own(statement, statementIndent);
      closers.Add((body.CloseBraceToken, memberIndent));
    }

    foreach (var (brace, indent) in closers)
      if (!lines.OwnsLine(brace))
        Break(brace.FullSpan.Start, indent);
    return edits.Count == 0 ? text : Apply(text, edits);

    string Own(SyntaxNode node, string indent) {
      if (lines.OwnsLine(node))
        return lines.IndentOfLine(node.SpanStart);
      Break(node.FullSpan.Start, indent);
      return indent;
    }

    // The blanks before the break are the end of the line now.
    void Break(int position, string indent) {
      var start = position;
      while (start > 0 && text[start - 1] is ' ' or '\t')
        --start;
      edits.Add((start, position, nl + indent));
    }
  }

  private static CompilationUnitSyntax Parse(string text)
    => CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview)).GetCompilationUnitRoot();

  private static bool IsInitialize(MethodDeclarationSyntax method)
    => method.Identifier.ValueText == Initialize && method.ParameterList.Parameters.Count == 0 && method.Body is not null;

  private static ClassDeclarationSyntax? FormClass(CompilationUnitSyntax root)
    => root.DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault(c => c.Members.OfType<MethodDeclarationSyntax>().Any(IsInitialize));

  /// <summary>
  /// Splits a single-file form into its code-behind and a new partial <c>.Designer.cs</c>: the component fields,
  /// <c>components</c>, the designer's <c>Dispose(bool)</c> and <c>InitializeComponent</c> (with its
  /// <c>#region</c>) move as written; everything else stays, and the class becomes <c>partial</c>.
  /// </summary>
  /// <returns>Both texts, or <see langword="null"/> when the file is no single-file form or cannot be split safely (reported).</returns>
  internal static (string Designer, string CodeBehind)? Split(string file, string text, MigrationReport report) {
    var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview));
    if (tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
      return null;
    var root = tree.GetCompilationUnitRoot();
    if (FormClass(root) is not { } type)
      return null;

    var designerName = Path.GetFileName(DesignerFileOf(file));
    var line = type.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
    if (type.Parent is TypeDeclarationSyntax || type.DescendantTrivia().Any(t => t.IsKind(SyntaxKind.IfDirectiveTrivia))) {
      report.Add(new(file, line, type.Identifier.ValueText, MigrationOutcome.NeedsAttention,
        $"InitializeComponent is in the form's own file, which is {(type.Parent is TypeDeclarationSyntax ? "a nested class" : "under conditional compilation")}; move it to a partial {designerName} by hand so the designer can open the form."));
      return null;
    }

    if (BreakLines(text) is var broken && !ReferenceEquals(broken, text)) {
      text = broken;
      root = Parse(text);
      type = FormClass(root)!;
    }
    var document = DesignDocument.Parse(text);
    if (document.HasErrors)
      return null;

    // A form derives from Form or UserControl, or has a base type and designer fields besides InitializeComponent;
    // any other class keeps its method. An empty dialog has no fields, so its base type decides (#600).
    var moving = type.Members.Where(m => IsDesignerMember(document, m)).ToList();
    if (type.BaseList is null || !(moving.Exists(m => m is FieldDeclarationSyntax) || DerivesFromFormType(type)))
      return null;
    var editor = new TextBlocks(text, type);
    var blocks = editor.Blocks(moving);
    var nl = document.NewLine;

    // The code-behind: the file without the moved blocks (adjacent ones removed as one, also across blank
    // lines, which each removal would otherwise claim), the class made partial.
    var merged = new List<(int Start, int End)>();
    foreach (var block in blocks)
      if (merged.Count > 0 && text.AsSpan(merged[^1].End, block.Start - merged[^1].End).IsWhiteSpace())
        merged[^1] = (merged[^1].Start, block.End);
      else
        merged.Add(block);
    var edits = merged.Select(b => editor.Removal(b.Start, b.End)).ToList();
    if (!type.Modifiers.Any(SyntaxKind.PartialKeyword))
      edits.Add((type.Keyword.SpanStart, type.Keyword.SpanStart, "partial "));
    var code = Apply(text, edits);

    // The designer file: the usings, the namespaces and a partial part of the class holding the blocks.
    var sb = new StringBuilder();
    foreach (var u in root.Usings)
      sb.Append(u.ToString().Trim()).Append(nl);
    if (root.Usings.Count > 0)
      sb.Append(nl);
    var closers = new Stack<string>();
    foreach (var ns in type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse()) {
      var indent = editor.IndentOfLine(ns.NamespaceKeyword.SpanStart);
      if (ns is FileScopedNamespaceDeclarationSyntax) {
        sb.Append(indent).Append("namespace ").Append(ns.Name.ToString()).Append(';').Append(nl).Append(nl);
        continue;
      }
      var block = (NamespaceDeclarationSyntax)ns;
      sb.Append(indent).Append("namespace ").Append(ns.Name.ToString());
      sb.Append(editor.SameLine(ns.Name.Span.End, block.OpenBraceToken.SpanStart) ? " {" : nl + editor.IndentOfLine(block.OpenBraceToken.SpanStart) + "{").Append(nl);
      closers.Push(editor.IndentOfLine(block.CloseBraceToken.SpanStart) + "}");
    }

    var classIndent = editor.IndentOfLine(type.Keyword.SpanStart);
    sb.Append(classIndent).Append("partial class ").Append(type.Identifier.ValueText).Append(type.TypeParameterList?.ToString());
    sb.Append(editor.SameLine(type.Identifier.Span.End, type.OpenBraceToken.SpanStart) ? " {" : nl + editor.IndentOfLine(type.OpenBraceToken.SpanStart) + "{").Append(nl);
    for (var i = 0; i < blocks.Count; ++i) {
      if (i > 0 && text.AsSpan(blocks[i - 1].End, blocks[i].Start - blocks[i - 1].End).Trim().Length > 0)
        sb.Append(nl);
      var piece = text[blocks[i].Start..blocks[i].End];
      sb.Append(i == 0 ? piece.TrimStart('\r', '\n') : piece);
    }
    if (sb[^1] != '\n')
      sb.Append(nl);
    sb.Append(editor.IndentOfLine(type.CloseBraceToken.SpanStart)).Append('}').Append(nl);
    while (closers.TryPop(out var closer))
      sb.Append(closer).Append(nl);

    report.Add(new(file, line, type.Identifier.ValueText, MigrationOutcome.Adjusted,
      $"Single-file form split into {Path.GetFileName(file)} and the partial {designerName}, so the designer can open and save it. Moved: {string.Join(", ", moving.Select(Describe))}.") {
      MovedTo = designerName,
    });
    return (sb.ToString(), code);
  }

  /// <summary>Whether the class names <c>Form</c> or <c>UserControl</c> as its base, qualified or not.</summary>
  private static bool DerivesFromFormType(ClassDeclarationSyntax type)
    => type.BaseList?.Types.FirstOrDefault()?.Type is { } baseType
      && (baseType is QualifiedNameSyntax q ? q.Right : baseType is AliasQualifiedNameSyntax a ? a.Name : baseType) is IdentifierNameSyntax { Identifier.ValueText: "Form" or "UserControl" }
      && (baseType is not QualifiedNameSyntax qualified || qualified.Left.ToString().Replace("global::", "", StringComparison.Ordinal) == "System.Windows.Forms");

  /// <summary>The members a designer owns: the component fields and <c>components</c>, <c>InitializeComponent</c> and its <c>Dispose(bool)</c>.</summary>
  private static bool IsDesignerMember(DesignDocument document, MemberDeclarationSyntax member) => member switch {
    FieldDeclarationSyntax field => field.Declaration.Variables.Any(v => document.IsDesignerField(v.Identifier.ValueText)),
    MethodDeclarationSyntax { Identifier.ValueText: Initialize, ParameterList.Parameters.Count: 0 } => true,
    _ => DesignRelocation.IsStandardDispose(member),
  };

  private static string Describe(MemberDeclarationSyntax member) => member switch {
    FieldDeclarationSyntax f => string.Join(", ", f.Declaration.Variables.Select(v => v.Identifier.ValueText)),
    MethodDeclarationSyntax m => m.Identifier.ValueText + "()",
    _ => member.Kind().ToString(),
  };

  /// <summary>
  /// Rewrites what a designer of another era wrote into what this designer reads and writes, then moves
  /// hand-written statements to the code-behind. The texts are the form's two files before conversion.
  /// </summary>
  internal static (string Designer, string CodeBehind) Normalize(string designerFile, string designer, string codeFile, string codeBehind, MigrationReport report) {
    designer = Decimals(AutoScale(designerFile, designer, report));
    var document = DesignDocument.Parse(designer);
    if (document.HasErrors || !document.HasInitializeComponent)
      return (designer, codeBehind);

    // The resource import ran first; a form's icon it turned into a local and a SetIcon call, and the list items and
    // tree nodes it wrote from serialized values, stay with the designed code.
    var result = DesignRelocation.Relocate(designer, codeBehind.Length == 0 ? null : codeBehind, CodeBehind.RootType(codeBehind, document.Header) ?? document.RootType,
      static s => ResourceRewriter.IsIconStatement(s) || ResourceRewriter.IsSerializedLocal(s));
    var codeName = Path.GetFileName(codeFile);
    foreach (var entry in result.Entries) {
      switch (entry.Kind) {
        case DesignRelocationKind.Statement:
          report.Add(new(designerFile, entry.Line, "InitializeComponent", MigrationOutcome.Adjusted,
            $"A statement the designer does not write moved to {DesignRelocation.HookName}() in {codeName}; it now runs after the designed initialization.") {
            Original = entry.What, MovedTo = codeName,
          });
          break;
        case DesignRelocationKind.Member or DesignRelocationKind.Dispose:
          report.Add(new(designerFile, entry.Line, entry.What, MigrationOutcome.Adjusted, $"Not designer code; moved to {codeName} as written.") { MovedTo = codeName });
          break;
        // The resource manager stays with the statements that read it; the resource import rewrites both.
        case DesignRelocationKind.Kept when !entry.What.Contains("ResourceManager", StringComparison.Ordinal):
          report.Add(new(designerFile, entry.Line, entry.What, MigrationOutcome.NeedsAttention,
            $"Left in {Path.GetFileName(designerFile)} because {entry.Reason}; the designer shows it read-only. Move it to {codeName} by hand.") { Original = entry.What });
          break;
      }
    }
    return result.HasMoves ? (result.DesignerText, result.CodeBehind ?? codeBehind) : (designer, codeBehind);
  }

  /// <summary>
  /// .NET 1.x scaling: <c>AutoScaleBaseSize</c> (a pangram's width over 44.55 characters, GDI+ measured)
  /// becomes <c>AutoScaleDimensions</c> (the alphabet's average character width) with <c>AutoScaleMode.Font</c>;
  /// the old measure reads a sixth narrower, so the width is scaled by 6/5 (5×13, MS Sans Serif 8.25, becomes
  /// 6×13, what Visual Studio 2005 writes for that font). <c>AutoScale = false</c> becomes <c>AutoScaleMode.None</c>.
  /// </summary>
  private static string AutoScale(string file, string designer, MigrationReport report) {
    var tree = CSharpSyntaxTree.ParseText(designer, new CSharpParseOptions(LanguageVersion.Preview));
    var method = FormClass(tree.GetCompilationUnitRoot())?.Members.OfType<MethodDeclarationSyntax>().First(m => m.Identifier.ValueText == Initialize && m.ParameterList.Parameters.Count == 0);
    if (method?.Body is not { } body)
      return designer;

    ExpressionStatementSyntax? baseSize = null, autoScale = null;
    var hasDimensions = false;
    foreach (var statement in body.Statements.OfType<ExpressionStatementSyntax>()) {
      if (statement.Expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment
          || RootMember(assignment.Left) is not { } member)
        continue;
      switch (member) {
        case "AutoScaleBaseSize":
          baseSize = statement;
          break;
        case "AutoScale":
          autoScale = statement;
          break;
        case "AutoScaleDimensions" or "AutoScaleMode":
          hasDimensions = true;
          break;
      }
    }
    if (baseSize is null && autoScale is null)
      return designer;

    var nl = designer.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var edits = new List<(int Start, int End, string Text)>();
    var off = autoScale?.Expression is AssignmentExpressionSyntax { Right: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.FalseLiteralExpression } };
    var anchor = baseSize ?? autoScale!;
    var assigned = (AssignmentExpressionSyntax)anchor.Expression;
    var self = assigned.Left is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } ? "this." : "";
    var qualified = baseSize?.Expression is AssignmentExpressionSyntax { Right: ObjectCreationExpressionSyntax { Type: QualifiedNameSyntax or AliasQualifiedNameSyntax } }
      || baseSize is null && designer.Contains("System.Windows.Forms.", StringComparison.Ordinal);
    var mode = (qualified ? "System.Windows.Forms." : "") + "AutoScaleMode.";
    var lines = new TextBlocks(designer, null);
    var indent = lines.IndentOfLine(anchor.SpanStart);
    string? replacement = null;
    if (off)
      replacement = $"{self}AutoScaleMode = {mode}None;";
    else if (!hasDimensions && baseSize?.Expression is AssignmentExpressionSyntax { Right: ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var w, var h] } }
             && w.Expression is LiteralExpressionSyntax { Token.Value: int width } && h.Expression is LiteralExpressionSyntax { Token.Value: int height }) {
      var dimensions = (qualified ? "System.Drawing." : "") + "SizeF";
      var scaled = (width * 6 / 5f).ToString("0.##", CultureInfo.InvariantCulture);
      replacement = $"{self}AutoScaleDimensions = new {dimensions}({scaled}F, {height.ToString(CultureInfo.InvariantCulture)}F);{nl}{indent}{self}AutoScaleMode = {mode}Font;";
    } else if (!hasDimensions && baseSize is not null) {
      report.Add(new(file, Line(baseSize), "AutoScaleBaseSize", MigrationOutcome.NeedsAttention,
        "AutoScaleBaseSize is not a literal size; set AutoScaleDimensions and AutoScaleMode by hand.") { Original = baseSize.ToString() });
      return designer;
    }

    foreach (var statement in new[] { baseSize, autoScale }.OfType<ExpressionStatementSyntax>().OrderBy(s => s.SpanStart)) {
      var text = statement == anchor ? replacement : null;
      if (text is null)
        edits.Add(lines.Removal(lines.LineStart(statement.SpanStart), statement.FullSpan.End));
      else
        edits.Add((statement.SpanStart, statement.Span.End, text));
      report.Add(new(file, Line(statement), RootMember(((AssignmentExpressionSyntax)statement.Expression).Left)!, MigrationOutcome.Adjusted,
        text is null ? "The .NET 1.x scaling switch; AutoScaleMode carries the setting."
          : off ? "AutoScale = false: the form does not scale (AutoScaleMode.None)."
          : "The .NET 1.x font measure became AutoScaleDimensions with AutoScaleMode.Font; the width is scaled by 6/5 from the pangram measure to the average character width.") {
        Original = statement.ToString(),
      });
    }
    return Apply(designer, edits);
  }

  /// <summary>
  /// CodeDom writes a decimal as its bits, <c>new decimal(new int[] { 50, 0, 0, 0 })</c> (<c>System.Decimal</c> in
  /// .NET 1.x); the same value as a literal (<c>50M</c>) is one the designer reads and edits.
  /// </summary>
  private static string Decimals(string designer) {
    if (!designer.Contains("ecimal(new int[]", StringComparison.Ordinal))
      return designer;
    var tree = CSharpSyntaxTree.ParseText(designer, new CSharpParseOptions(LanguageVersion.Preview));
    var method = FormClass(tree.GetCompilationUnitRoot())?.Members.OfType<MethodDeclarationSyntax>().First(m => m.Identifier.ValueText == Initialize && m.ParameterList.Parameters.Count == 0);
    var edits = new List<(int Start, int End, string Text)>();
    foreach (var creation in method?.Body?.DescendantNodes().OfType<ObjectCreationExpressionSyntax>() ?? [])
      if (creation is { Initializer: null, ArgumentList.Arguments: [{ Expression: ArrayCreationExpressionSyntax { Initializer.Expressions: { Count: 4 } bits } }] }
          && creation.Type.ToString().Replace("global::", "", StringComparison.Ordinal) is "decimal" or "Decimal" or "System.Decimal"
          && bits.Select(Bits).ToArray() is [int lo, int mid, int hi, int flags]
          && (flags & 0x7F00FFFF) == 0 && ((flags >> 16) & 0xFF) <= 28) {
        var value = new decimal(lo, mid, hi, flags < 0, (byte)((flags >> 16) & 0xFF));
        edits.Add((creation.SpanStart, creation.Span.End, value.ToString(CultureInfo.InvariantCulture) + "M"));
      }
    return Apply(designer, edits);

    static int? Bits(ExpressionSyntax e) => e switch {
      LiteralExpressionSyntax { Token.Value: int n } => n,
      PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression, Operand: LiteralExpressionSyntax { Token.Value: int n } } => -n,
      PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression, Operand: LiteralExpressionSyntax { Token.Value: uint u } } => unchecked((int)(0u - u)),
      LiteralExpressionSyntax { Token.Value: uint u } => unchecked((int)u),
      _ => null,
    };
  }

  /// <summary>The member of the form an assignment target names: <c>this.X</c> or a bare <c>X</c>.</summary>
  private static string? RootMember(ExpressionSyntax left) => left switch {
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax n } => n.Identifier.ValueText,
    IdentifierNameSyntax n => n.Identifier.ValueText,
    _ => null,
  };

  private static int Line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

  private static string Apply(string text, List<(int Start, int End, string Text)> edits) {
    edits.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));
    var sb = new StringBuilder(text.Length);
    var position = 0;
    foreach (var (start, end, replacement) in edits) {
      if (start < position)
        continue;
      sb.Append(text, position, start - position).Append(replacement);
      position = end;
    }
    return sb.Append(text, position, text.Length - position).ToString();
  }

  /// <summary>Line-based text ranges of a class's members, as the designer's own moves take them.</summary>
  private sealed class TextBlocks(string text, ClassDeclarationSyntax? type) {
    /// <summary>
    /// The ranges the members span, in file order: a member with the comments right above it through the end of
    /// its line; a <c>#region</c> of the class body that holds only such members goes whole.
    /// </summary>
    public List<(int Start, int End)> Blocks(List<MemberDeclarationSyntax> members) {
      var moving = members.ToHashSet();
      var regions = new List<(int Start, int End)>();
      var open = new Stack<SyntaxTrivia>();
      foreach (var t in type!.DescendantTrivia(descendIntoTrivia: true)) {
        if (t.IsKind(SyntaxKind.RegionDirectiveTrivia))
          open.Push(t);
        else if (t.IsKind(SyntaxKind.EndRegionDirectiveTrivia) && open.Count > 0) {
          var start = open.Pop();
          // Only regions between members; one inside a method body stays with the method.
          if (start.SpanStart > type.OpenBraceToken.SpanStart && !type.Members.Any(m => m.Span.Contains(start.SpanStart)))
            regions.Add((this.LineStart(start.SpanStart), this.LineEnd(t.Span.End)));
        }
      }

      var blocks = new List<(int Start, int End)>();
      var taken = new HashSet<MemberDeclarationSyntax>();
      foreach (var (start, end) in regions.OrderBy(r => r.Start).ThenByDescending(r => r.End)) {
        var inside = type.Members.Where(m => m.SpanStart > start && m.Span.End < end).ToList();
        if (inside.Count == 0 || !inside.TrueForAll(moving.Contains) || inside.Exists(taken.Contains)
            || type.Members.Any(m => !inside.Contains(m) && m.FullSpan.End > start && m.SpanStart < end))
          continue;
        blocks.Add((start, end));
        taken.UnionWith(inside);
      }
      foreach (var member in members.Where(m => !taken.Contains(m)))
        blocks.Add((this.AttachedStart(member), member.FullSpan.End));
      blocks.Sort();
      return blocks;
    }

    /// <summary>Where a member's own comments start: after the last blank line or directive above it.</summary>
    private int AttachedStart(SyntaxNode node) {
      var trivia = node.GetLeadingTrivia();
      var start = this.LineStart(node.SpanStart);
      for (var i = trivia.Count - 1; i >= 0; --i) {
        var t = trivia[i];
        if (t.IsKind(SyntaxKind.WhitespaceTrivia))
          continue;
        if (t.IsKind(SyntaxKind.EndOfLineTrivia)) {
          if (this.IsBlankLine(t.SpanStart))
            break;
          continue;
        }
        if (!(t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)
              || t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)))
          break;
        start = this.LineStart(t.SpanStart);
      }
      return start;
    }

    /// <summary>A removal that also takes a blank line next to it when it would leave two in a row, or one after an opening brace.</summary>
    public (int Start, int End, string Text) Removal(int start, int end) {
      if (start > 0 && end < text.Length) {
        var previousLine = this.LineStart(start - 1);
        var previous = text.AsSpan(previousLine, start - previousLine).Trim();
        var nextLineEnd = this.LineEnd(end);
        var next = text.AsSpan(end, nextLineEnd - end).Trim();
        if (previous.Length == 0 && (next.Length == 0 || next[0] == '}'))
          return (previousLine, end, "");
        if (next.Length == 0 && (previous.EndsWith("{") || previous.StartsWith("#region")))
          return (start, nextLineEnd, "");
      }
      return (start, end, "");
    }

    /// <summary>Whether nothing before the node or token shares its line.</summary>
    public bool OwnsLine(SyntaxNodeOrToken item) => item.FullSpan.Start == 0 || text[item.FullSpan.Start - 1] is '\n' or '\r';

    public bool SameLine(int a, int b) => text.AsSpan(a, b - a).IndexOf('\n') < 0;

    private bool IsBlankLine(int position) {
      var start = this.LineStart(position);
      return text.AsSpan(start, this.LineEnd(start) - start).Trim().Length == 0;
    }

    public int LineStart(int position) {
      while (position > 0 && text[position - 1] != '\n')
        --position;
      return position;
    }

    private int LineEnd(int position) {
      var lf = text.IndexOf('\n', position);
      return lf < 0 ? text.Length : lf + 1;
    }

    public string IndentOfLine(int position) {
      var start = this.LineStart(position);
      var end = start;
      while (end < text.Length && text[end] is ' ' or '\t')
        ++end;
      return text[start..end];
    }
  }
}

internal sealed partial class ProjectConversion {
  /// <summary>
  /// Splits every single-file form on disk before the items and resources are converted, so its <c>.resx</c>
  /// and the project nest under the new <c>.Designer.cs</c> as they do for a form Visual Studio 2005 made.
  /// </summary>
  private string[] SplitSingleFileForms(string[] files, CancellationToken token) {
    var result = files.ToList();
    foreach (var file in files.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase))) {
      token.ThrowIfCancellationRequested();
      var designer = LegacyDesignerCode.DesignerFileOf(file);
      // A file of that name is the form's designer file, or a resource class generated from the form's own .resx
      // (#1030). The form reads its resources by itself, so the class makes room for the designer file.
      var present = files.FirstOrDefault(f => f.Equals(designer, StringComparison.OrdinalIgnoreCase));
      if (present is not null && !IsResourceClass(present))
        continue;

      string text;
      Encoding encoding;
      try {
        using var reader = new StreamReader(file, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
        text = reader.ReadToEnd();
        encoding = reader.CurrentEncoding;
      } catch (DecoderFallbackException) {
        continue;
      }
      if (!LegacyDesignerCode.DeclaresInitializeComponent(text) || LegacyDesignerCode.Split(Path.GetRelativePath(_root, file), text, _report) is not { } split)
        continue;

      if (present is not null) {
        foreach (var generated in _xml.Descendants("Compile").Where(e => Include(e) is { Length: > 0 } path && !path.Contains('*') && ProjectImporter.Paths.Equals(ProjectImporter.Resolve(_folder, path), present)).ToList())
          generated.Remove();
        File.Delete(present);
        result.Remove(present);
        this.Change(_xml, Path.GetFileName(present), $"Removed: the resource class generated from {Path.GetFileNameWithoutExtension(file)}.resx, which the form itself reads. Its name belongs to the form's designer file.");
      }
      File.WriteAllText(file, split.CodeBehind, encoding);
      using (var stream = new FileStream(designer, FileMode.CreateNew, FileAccess.Write))
      using (var writer = new StreamWriter(stream, encoding))
        writer.Write(split.Designer);
      result.Add(designer);

      // An explicit item list names the new file next to its form, nested under it.
      var item = _xml.Descendants("Compile").FirstOrDefault(e => Include(e) is { Length: > 0 } path && !path.Contains('*')
        && ProjectImporter.Paths.Equals(ProjectImporter.Resolve(_folder, path), file));
      if (item is not null)
        item.AddAfterSelf(new XElement("Compile", new XAttribute("Include", Include(item)[..^".cs".Length] + WinFormsConverter.DesignerSuffix),
          new XElement("DependentUpon", Path.GetFileName(file))));
    }
    return [.. result];

    static bool IsResourceClass(string file) {
      var text = File.ReadAllText(file);
      return text.Contains("ResourceManager", StringComparison.Ordinal) && !text.Contains("InitializeComponent", StringComparison.Ordinal);
    }
  }
}
