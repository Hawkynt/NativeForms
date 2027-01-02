using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>The outcome of <see cref="WinFormsFallbacks.Apply"/>: the two files of a form, rewritten, and what happened.</summary>
/// <param name="Designer">The <c>.Designer.cs</c> text.</param>
/// <param name="CodeBehind">The code-behind text; it holds <c>OnUnsupportedWinFormsMembers</c> when anything moved.</param>
/// <param name="Report">The report the entries were added to.</param>
public sealed record WinFormsFallbackResult(string Designer, string CodeBehind, MigrationReport Report);

/// <summary>What a designed type inherits from another designed type of its project.</summary>
/// <param name="RootType">The WinForms type the chain of bases ends in, such as <c>System.Windows.Forms.Form</c>.</param>
/// <param name="Fields">The designer fields of the bases the type can reach (protected, internal or public), by name, with their types as written.</param>
public sealed record WinFormsInheritance(string RootType, IReadOnlyDictionary<string, string> Fields);

/// <summary>
/// The fallback policy of the WinForms importer (#236, owner decision on #177), applied to one form. Nothing
/// is dropped silently, and every change gets a report entry with file and line:
/// <list type="bullet">
///   <item>A control whose type has no NativeForms counterpart and a placeholder fallback becomes a
///   <c>Panel</c> with the same name, and its bounds, docking, anchoring and children are kept. The field
///   keeps the original type in <c>[MigratedFrom]</c>.</item>
///   <item>A component without a counterpart, and every statement that uses it, is kept under
///   <c>#if WINFORMS_ORIGINAL</c>.</item>
///   <item>An assignment, event hook-up or call in <c>InitializeComponent</c> the table marks unsupported or
///   dropped, or one a placeholder cannot take, moves to <c>partial void OnUnsupportedWinFormsMembers()</c> in
///   the code-behind. There it is kept under <c>#if WINFORMS_ORIGINAL</c>, so the form compiles and the code is
///   not lost.</item>
///   <item>A code-behind statement that uses a member a placeholder or a missing component does not have is
///   kept in place under <c>#if WINFORMS_ORIGINAL</c> and listed as needing attention.</item>
/// </list>
/// Everything the table maps is left for the rewrite step (#238); this pass only applies fallbacks.
/// </summary>
public static class WinFormsFallbacks {
  /// <summary>The symbol that brings the original WinForms code back in.</summary>
  public const string OriginalSymbol = "WINFORMS_ORIGINAL";

  /// <summary>The generated method unsupported <c>InitializeComponent</c> statements move to.</summary>
  public const string UnsupportedMethod = "OnUnsupportedWinFormsMembers";

  private const string PanelType = "global::Hawkynt.NativeForms.Panel";
  private const string AttributeType = "global::Hawkynt.NativeForms.ComponentModel.MigratedFrom";
  private const string PlaceholderSource = "System.Windows.Forms.Panel";
  private const string FormSource = "System.Windows.Forms.Form";

  private enum FieldKind { Placeholder, Missing }

  private sealed record Field(string Name, string Type, FieldKind Kind, string? Note);

  /// <summary>Applies the fallbacks to a form's designer file and code-behind.</summary>
  /// <param name="designerFile">The designer file's name, for the report.</param>
  /// <param name="designer">The designer file's text.</param>
  /// <param name="codeBehindFile">The code-behind's name, for the report.</param>
  /// <param name="codeBehind">The code-behind's text.</param>
  /// <param name="mapping">The table; <see langword="null"/>: <see cref="WinFormsMapping.Default"/>.</param>
  /// <param name="report">The report to add to; <see langword="null"/>: a new one.</param>
  /// <param name="inherited">For a form or user control that derives from another one of the project: the WinForms
  /// base it ends in (<c>System.Windows.Forms.Form</c>) and the base's designer fields it can reach, with their types,
  /// so its statements on inherited controls map as on its own; <see langword="null"/> for none.</param>
  /// <param name="kept">The simple names of the types the project keeps as the compatibility package's, whose statements all stay (#1135).</param>
  public static WinFormsFallbackResult Apply(string designerFile, string designer, string codeBehindFile, string codeBehind,
      WinFormsMapping? mapping = null, MigrationReport? report = null, WinFormsInheritance? inherited = null,
      IReadOnlySet<string>? kept = null) {
    ArgumentNullException.ThrowIfNull(designerFile);
    ArgumentNullException.ThrowIfNull(designer);
    ArgumentNullException.ThrowIfNull(codeBehindFile);
    ArgumentNullException.ThrowIfNull(codeBehind);
    mapping ??= WinFormsMapping.Default;
    report ??= new();

    // The pass works in \n; a file written with \r\n gets them back at the end.
    var designerCrLf = designer.Contains("\r\n", StringComparison.Ordinal);
    var codeBehindCrLf = codeBehind.Contains("\r\n", StringComparison.Ordinal);
    var originalDesigner = designer;
    var originalCodeBehind = codeBehind;
    designer = designer.ReplaceLineEndings("\n");
    codeBehind = codeBehind.ReplaceLineEndings("\n");

    var tree = CSharpSyntaxTree.ParseText(designer);
    var root = tree.GetCompilationUnitRoot();
    var type = root.DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault(c => c.Members.OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.ValueText == "InitializeComponent"));
    if (type is null)
      return new(originalDesigner, originalCodeBehind, report);

    var formType = inherited?.RootType ?? FormBase(codeBehind, mapping) ?? FormSource;
    var initialize = type.Members.OfType<MethodDeclarationSyntax>().First(m => m.Identifier.ValueText == "InitializeComponent");
    var statements = initialize.Body?.Statements ?? [];
    var fields = new Dictionary<string, Field>(StringComparer.Ordinal);
    foreach (var declaration in type.Members.OfType<FieldDeclarationSyntax>()) {
      var written = Name(declaration.Declaration.Type);
      if (FindType(mapping, written) is { IsSupported: false } map)
        foreach (var variable in declaration.Declaration.Variables)
          fields[variable.Identifier.ValueText] = new(variable.Identifier.ValueText, map.Source,
            map.Fallback == WinFormsFallback.Placeholder ? FieldKind.Placeholder : FieldKind.Missing, map.Note);
      else if (FindType(mapping, written) is null && mapping.FindSuite(written) is { } suite)
        // A type of a suite a mapping file describes, which the file does not list (#473): a control keeps its place.
        foreach (var variable in declaration.Declaration.Variables) {
          var name = variable.Identifier.ValueText;
          fields[name] = new(name, written, IsPlaced(statements, name) ? FieldKind.Placeholder : FieldKind.Missing,
            $"The {suite.Name} mapping ({Path.GetFileName(suite.Origin ?? "")}) has no entry for {written}; add one in a mapping file (docs/winforms-import-mapping-files.md).");
        }
    }

    var text = SourceText.From(designer);
    List<TextChange> changes = [];
    List<(StatementSyntax Statement, string Item, string Reason, MigrationOutcome Outcome)> moved = [];

    // The fields.
    foreach (var declaration in type.Members.OfType<FieldDeclarationSyntax>()) {
      var names = declaration.Declaration.Variables.Select(v => v.Identifier.ValueText).ToList();
      if (names.Count == 0 || !fields.TryGetValue(names[0], out var field))
        continue;

      var line = Line(text, declaration);
      if (field.Kind == FieldKind.Placeholder) {
        changes.Add(new(declaration.Declaration.Type.Span, PanelType));
        changes.Add(new(new(declaration.SpanStart, 0), $"[{AttributeType}(\"{field.Type}\")]\n{Indent(text, declaration)}"));
        foreach (var name in names)
          report.Add(new(designerFile, line, $"{name} ({Simple(field.Type)})", MigrationOutcome.Fallback,
            $"No NativeForms counterpart; a placeholder Panel keeps its name, bounds, docking and children. {field.Note}".TrimEnd()) {
            Original = declaration.ToString(),
          });
      } else {
        changes.Add(Guard(text, declaration));
        foreach (var name in names)
          report.Add(new(designerFile, line, $"{name} ({Simple(field.Type)})", MigrationOutcome.NeedsAttention,
            $"No NativeForms counterpart; the component and its statements are kept under #if {OriginalSymbol}. {field.Note}".TrimEnd()) {
            Original = declaration.ToString(),
          });
      }
    }

    // InitializeComponent.
    var coloured = statements.Select(Target).Where(static t => t is { Member: "BackColor", Field: not null }).Select(static t => t!.Field!).ToHashSet(StringComparer.Ordinal);
    foreach (var statement in statements) {
      // A statement that uses a missing component anywhere (this.Controls.Add(this.statusPanel1)).
      if (statement.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => fields.TryGetValue(i.Identifier.ValueText, out var f) && f.Kind == FieldKind.Missing)) {
        changes.Add(Guard(text, statement));
        continue;
      }

      var target = Target(statement);
      // this.chart1 = … names the field itself.
      if (target is { Field: null, Member: { } own } && fields.ContainsKey(own))
        target = target with { Field = own, Member = null };

      if (target is { Field: { } name } && fields.TryGetValue(name, out var field)) {

        if (target.Member is null && IsCreation(statement, name)) {
          var creation = statement.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().First();
          changes.Add(new(creation.Type.Span, PanelType));
          continue;
        }

        if (target.CastType is { } cast)
          moved.Add((statement, $"{name}.{target.Member} (as {Simple(cast)})", $"A placeholder Panel is no {Simple(cast)}.", MigrationOutcome.NeedsAttention));
        else if (!Fits(mapping, PlaceholderSource, target))
          moved.Add((statement, $"{name}.{target.Member}", $"A placeholder Panel has no {target.Member}.", MigrationOutcome.NeedsAttention));
        continue;
      }

      if (target is { Member: { } member }) {
        var owner = target.Field is null ? formType : FieldType(type, target.Field) ?? inherited?.Fields.GetValueOrDefault(target.Field);
        if (owner is null || kept?.Contains(Simple(owner)) == true || FindType(mapping, owner) is not { IsSupported: true } ownerMap)
          continue;

        var source = ownerMap.Source;
        var map = target.Kind switch {
          TargetKind.Event => mapping.FindEvent(source, member),
          TargetKind.Call when target.CastType is { } castType => mapping.FindMethod(source, Simple(castType) + "." + member),
          TargetKind.Call => mapping.FindPath(source, member, call: true),
          _ => mapping.FindPath(source, member),
        };
        var item = target.Field is null ? $"this.{member}" : $"{target.Field}.{member}";
        if (map is { Kind: WinFormsMemberKind.Unsupported })
          moved.Add((statement, item, map.Note ?? "Unsupported in NativeForms.", MigrationOutcome.Fallback));
        else if (map is { Kind: WinFormsMemberKind.Drop } && !(member == "UseVisualStyleBackColor" && target.Field is { } button && coloured.Contains(button))) // decides about the colour (WinFormsRewriter.ButtonColours)
          moved.Add((statement, item, "Dropped: " + (map.Note ?? "NativeForms has no such setting."), MigrationOutcome.Adjusted));
      }
    }

    foreach (var (statement, _, _, _) in moved)
      changes.Add(new(FullLines(text, statement), ""));

    if (moved.Count > 0) {
      var last = statements.Last();
      var lastSpan = FullLines(text, last);
      var indent = Indent(text, last);
      var call = $"{indent}this.{UnsupportedMethod}();\n";
      // After the last statement, unless that one moves.
      var anchor = moved.Any(m => m.Statement == last) ? lastSpan.Start : lastSpan.End;
      changes.Add(new(new(anchor, 0), call));
      var methodIndent = Indent(text, initialize);
      changes.Add(new(new(FullLines(text, initialize).End, 0),
        $"\n{methodIndent}/// <summary>The WinForms settings NativeForms does not support; kept under #if {OriginalSymbol} in the code-behind.</summary>\n{methodIndent}partial void {UnsupportedMethod}();\n"));
    }

    var newDesigner = text.WithChanges(Order(changes)).ToString();
    var newCodeBehind = GuardCodeBehind(codeBehindFile, codeBehind, fields, mapping, report);
    if (moved.Count > 0)
      newCodeBehind = AddUnsupportedMethod(designerFile, text, codeBehindFile, newCodeBehind, type.Identifier.ValueText, moved, report);

    return new(
      newDesigner == designer ? originalDesigner : designerCrLf ? newDesigner.ReplaceLineEndings("\r\n") : newDesigner,
      newCodeBehind == codeBehind ? originalCodeBehind : codeBehindCrLf ? newCodeBehind.ReplaceLineEndings("\r\n") : newCodeBehind,
      report);
  }

  #region Statements

  private enum TargetKind { Assignment, Event, Call }

  /// <summary>What a statement works on: <c>this.button1.FlatStyle = …</c> is field <c>button1</c>, member <c>FlatStyle</c>.</summary>
  private sealed record StatementTarget(string? Field, string? Member, TargetKind Kind, bool IsThis) {
    /// <summary>The type the field is cast to first (<c>ISupportInitialize</c>), or <see langword="null"/>.</summary>
    public string? CastType { get; init; }
  }

  private static StatementTarget? Target(StatementSyntax statement) {
    if (statement is not ExpressionStatementSyntax { Expression: var expression })
      return null;

    var (left, kind) = expression switch {
      AssignmentExpressionSyntax a when a.IsKind(SyntaxKind.AddAssignmentExpression) || a.IsKind(SyntaxKind.SubtractAssignmentExpression) => (a.Left, TargetKind.Event),
      AssignmentExpressionSyntax a => (a.Left, TargetKind.Assignment),
      InvocationExpressionSyntax i => (i.Expression, TargetKind.Call),
      _ => ((ExpressionSyntax?)null, TargetKind.Assignment),
    };
    if (left is null)
      return null;

    // Peel the chain down to its root: this.chart1.Series.Add → root this.chart1, path Series.Add.
    List<string> path = [];
    var current = left;
    while (true) {
      switch (current) {
        case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } m:
          path.Reverse();
          return path.Count == 0
            ? new(null, m.Name.Identifier.ValueText, kind, true)
            : new(m.Name.Identifier.ValueText, string.Join('.', path), kind, true);
        case MemberAccessExpressionSyntax m:
          path.Add(m.Name.Identifier.ValueText);
          current = m.Expression;
          continue;
        case ElementAccessExpressionSyntax e:
          path.Clear(); // an indexer: what follows is not a member of the field itself
          current = e.Expression;
          continue;
        case ParenthesizedExpressionSyntax { Expression: CastExpressionSyntax cast }:
          // ((ISupportInitialize)(this.chart1)).BeginInit(): a call through an interface the field is cast to.
          path.Reverse();
          return Root(cast.Expression) is { } field ? new(field, string.Join('.', path), kind, true) { CastType = cast.Type.ToString() } : null;
        case ParenthesizedExpressionSyntax p:
          current = p.Expression;
          continue;
        case CastExpressionSyntax c:
          current = c.Expression;
          continue;
        case IdentifierNameSyntax i:
          path.Reverse();
          return path.Count == 0 ? new(null, i.Identifier.ValueText, kind, false) : new(i.Identifier.ValueText, string.Join('.', path), kind, false);
        default:
          return null;
      }
    }
  }

  /// <summary>The field an expression is (<c>this.chart1</c>, <c>(chart1)</c>), or <see langword="null"/>.</summary>
  private static string? Root(ExpressionSyntax expression) => expression switch {
    ParenthesizedExpressionSyntax p => Root(p.Expression),
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var name } => name.Identifier.ValueText,
    IdentifierNameSyntax i => i.Identifier.ValueText,
    _ => null,
  };

  private static bool IsCreation(StatementSyntax statement, string field)
    => statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Right: ObjectCreationExpressionSyntax, Left: var left } a }
       && a.IsKind(SyntaxKind.SimpleAssignmentExpression) && Root(left) == field;

  /// <summary>Whether a placeholder takes a statement: a Panel property, event or call the table maps.</summary>
  private static bool Fits(WinFormsMapping mapping, string type, StatementTarget target) {
    if (target.Member is not { } member)
      return false;

    var map = target.Kind switch {
      TargetKind.Event => mapping.FindEvent(type, member),
      TargetKind.Call => mapping.FindMethod(type, member),
      _ => mapping.FindProperty(type, member.Split('.')[0]),
    };
    return map?.IsMapped == true;
  }

  #endregion

  #region Code-behind

  /// <summary>Keeps code-behind statements that use what a placeholder or missing component lacks under <c>#if WINFORMS_ORIGINAL</c>.</summary>
  private static string GuardCodeBehind(string file, string code, Dictionary<string, Field> fields, WinFormsMapping mapping, MigrationReport report) {
    if (fields.Count == 0)
      return code;

    var text = SourceText.From(code);
    var root = CSharpSyntaxTree.ParseText(code).GetCompilationUnitRoot();
    List<TextChange> changes = [];
    var guarded = new HashSet<StatementSyntax>();
    foreach (var statement in root.DescendantNodes().OfType<StatementSyntax>()) {
      // A simple statement is checked whole; a control-flow statement by its header (condition, expression), so a
      // condition that names a missing component takes the whole statement with it (#600). Bodies are checked on their own.
      var checkedPart = statement is ExpressionStatementSyntax or LocalDeclarationStatementSyntax or ReturnStatementSyntax or ThrowStatementSyntax or YieldStatementSyntax
        ? [statement] : Header(statement);
      if (checkedPart.Count == 0 || statement.Ancestors().OfType<StatementSyntax>().Any(guarded.Contains))
        continue;

      var reason = checkedPart.SelectMany(n => n.DescendantNodesAndSelf()).Select(n => n switch {
        MemberAccessExpressionSyntax m => Unfit(m, fields, mapping),
        IdentifierNameSyntax i => MissingReference(i, fields),
        _ => null,
      }).FirstOrDefault(r => r is not null);
      if (reason is null)
        continue;

      guarded.Add(statement);
      changes.Add(Guard(text, statement));
      report.Add(new(file, Line(text, statement), statement.ToString().Trim(), MigrationOutcome.NeedsAttention,
        $"{reason} The statement is kept under #if {OriginalSymbol}; replace it with NativeForms code.") {
        Original = statement.ToString().Trim(),
      });
    }

    return changes.Count == 0 ? code : text.WithChanges(Order(changes)).ToString();
  }

  /// <summary>The parts of a control-flow statement outside its body, which run before it; empty for any other statement.</summary>
  private static List<SyntaxNode> Header(StatementSyntax statement) => statement switch {
    IfStatementSyntax s => [s.Condition],
    WhileStatementSyntax s => [s.Condition],
    DoStatementSyntax s => [s.Condition],
    SwitchStatementSyntax s => [s.Expression],
    CommonForEachStatementSyntax s => [s.Expression],
    ForStatementSyntax s => [.. (s.Declaration is null ? [] : new SyntaxNode[] { s.Declaration }), .. s.Initializers, .. (s.Condition is null ? [] : new SyntaxNode[] { s.Condition }), .. s.Incrementors],
    UsingStatementSyntax s => s.Declaration is not null ? [s.Declaration] : s.Expression is not null ? [s.Expression] : [],
    LockStatementSyntax s => [s.Expression],
    _ => [],
  };

  /// <summary>Why a name refers to a missing component, which is kept under <c>#if</c> and so does not exist; else <see langword="null"/>.</summary>
  private static string? MissingReference(IdentifierNameSyntax name, Dictionary<string, Field> fields) {
    if (!fields.TryGetValue(name.Identifier.ValueText, out var field) || field.Kind != FieldKind.Missing)
      return null;
    // other.row1 is another object's member; this.row1 and row1 are the field.
    if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name && access.Expression is not ThisExpressionSyntax)
      return null;
    return $"{field.Name} was a {Simple(field.Type)}, which NativeForms does not have.";
  }

  /// <summary>Why a member access does not compile against the fallback, or <see langword="null"/>.</summary>
  private static string? Unfit(MemberAccessExpressionSyntax access, Dictionary<string, Field> fields, WinFormsMapping mapping) {
    var owner = access.Expression switch {
      IdentifierNameSyntax i => i.Identifier.ValueText,
      MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var n } => n.Identifier.ValueText,
      _ => null,
    };
    if (owner is null || !fields.TryGetValue(owner, out var field))
      return null;

    var member = access.Name.Identifier.ValueText;
    if (field.Kind == FieldKind.Missing)
      return $"{owner} was a {Simple(field.Type)}, which NativeForms does not have.";

    var fits = (mapping.FindProperty(PlaceholderSource, member) ?? mapping.FindEvent(PlaceholderSource, member) ?? mapping.FindMethod(PlaceholderSource, member))?.IsMapped == true;
    return fits ? null : $"{owner} is a placeholder Panel for a {Simple(field.Type)}, which has no {member}.";
  }

  /// <summary>The full name of the namespace a type is declared in; empty for the global namespace.</summary>
  private static string NamespaceOf(SyntaxNode type)
    => string.Join('.', type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));

  /// <summary>Adds <c>partial void OnUnsupportedWinFormsMembers()</c> with the moved statements to the form's class in the code-behind.</summary>
  private static string AddUnsupportedMethod(string designerFile, SourceText designer, string codeBehindFile, string code, string className,
      List<(StatementSyntax Statement, string Item, string Reason, MigrationOutcome Outcome)> moved, MigrationReport report) {
    var root = CSharpSyntaxTree.ParseText(code).GetCompilationUnitRoot();
    // The designer's own class: a class of that name in another namespace is another type (a Visual Basic project
    // may pair MainForm.Designer.vb of App.MainForm with MainForm.vb declaring App.App.MainForm).
    var designerType = CSharpSyntaxTree.ParseText(designer.ToString()).GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
      .FirstOrDefault(c => c.Identifier.ValueText == className);
    var designerNamespace = designerType is null ? null : NamespaceOf(designerType);
    var type = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
      .FirstOrDefault(c => c.Identifier.ValueText == className && (designerNamespace is null || NamespaceOf(c) == designerNamespace));
    var text = SourceText.From(code);
    var memberIndent = type?.Members.FirstOrDefault() is { } first ? Indent(text, first) : (type is null ? "  " : Indent(text, type) + "  ");
    var body = memberIndent + "  ";

    var method = new StringBuilder();
    method.Append('\n').Append(memberIndent).Append("/// <summary>What InitializeComponent set that NativeForms does not support; see the migration report.</summary>\n");
    method.Append(memberIndent).Append("partial void ").Append(UnsupportedMethod).Append("() {\n");
    method.Append("#if ").Append(OriginalSymbol).Append('\n');
    foreach (var (statement, _, _, _) in moved)
      method.Append(body).Append(statement.ToString().Trim()).Append('\n');
    method.Append("#endif\n");
    method.Append(memberIndent).Append("}\n");

    string result;
    if (type is null) {
      var ns = designerNamespace is { Length: > 0 } ? designerNamespace
        : designerNamespace is null ? CSharpSyntaxTree.ParseText(designer.ToString()).GetCompilationUnitRoot().DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() : null;
      result = code.TrimEnd() + "\n\n" + (ns is null ? "" : $"namespace {ns} {{\n") + $"partial class {className} {{{method}}}\n" + (ns is null ? "" : "}\n");
    } else {
      var close = type.CloseBraceToken.SpanStart;
      var lineStart = text.Lines.GetLineFromPosition(close).Start;
      var insertion = text.ToString(TextSpan.FromBounds(lineStart, close)).AsSpan().Trim().IsEmpty ? lineStart : close;
      result = text.WithChanges(new TextChange(new(insertion, 0), method.ToString())).ToString();
    }

    // Each moved statement's line in the code-behind, for the report.
    var lines = result.Split('\n');
    var searchFrom = Array.FindIndex(lines, l => l.Contains("partial void " + UnsupportedMethod + "()", StringComparison.Ordinal));
    foreach (var (statement, item, reason, outcome) in moved) {
      var code1 = statement.ToString().Trim();
      var index = Array.FindIndex(lines, Math.Max(0, searchFrom), l => l.Trim() == code1);
      if (index >= 0)
        searchFrom = index + 1; // the same statement twice goes to two lines
      report.Add(new(designerFile, Line(designer, statement), item, outcome, $"{reason} Kept under #if {OriginalSymbol} in {UnsupportedMethod}.") {
        Original = code1,
        MovedTo = index < 0 ? Path.GetFileName(codeBehindFile) : $"{Path.GetFileName(codeBehindFile)}:{(index + 1).ToString(CultureInfo.InvariantCulture)}",
      });
    }

    return result;
  }

  #endregion

  #region Helpers

  /// <summary>A WinForms type by its name as written: full, simple, or as the NativeForms type it already became.</summary>
  private static WinFormsTypeMap? FindType(WinFormsMapping mapping, string name)
    => mapping.FindType(name)
       ?? (name.StartsWith("Hawkynt.NativeForms.", StringComparison.Ordinal) || name.StartsWith("System.Windows.Forms.", StringComparison.Ordinal)
         ? mapping.FindType(Simple(name))
         : null);

  private static string? FormBase(string codeBehind, WinFormsMapping mapping) {
    var root = CSharpSyntaxTree.ParseText(codeBehind).GetCompilationUnitRoot();
    var type = root.DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault(c => c.BaseList is not null);
    if (type?.BaseList?.Types.FirstOrDefault() is not { } first)
      return null;

    // A third-party base (KryptonForm) is found through the code-behind's usings.
    var name = Name(first.Type);
    var usings = root.DescendantNodes().OfType<UsingDirectiveSyntax>().Where(u => u.Alias is null && u.Name is not null)
      .Select(u => u.Name!.ToString().Replace("global::", "", StringComparison.Ordinal));
    return mapping.Resolve(name, usings) is { } thirdParty && !WinFormsMapping.IsFramework(thirdParty) ? thirdParty : name;
  }

  /// <summary>Whether <c>InitializeComponent</c> places a field on a form: adds it to a control collection, or sets its bounds.</summary>
  private static bool IsPlaced(IEnumerable<StatementSyntax> statements, string field) {
    foreach (var statement in statements) {
      if (statement is not ExpressionStatementSyntax { Expression: var expression })
        continue;
      if (expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" or "AddRange", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Controls" } } } add
          && add.ArgumentList.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => i.Identifier.ValueText == field))
        return true;
      if (expression is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Location" or "Size" or "Dock" or "Anchor" or "Bounds" } placed }
          && Root(placed.Expression) == field)
        return true;
    }

    return false;
  }

  private static string? FieldType(ClassDeclarationSyntax type, string field)
    => type.Members.OfType<FieldDeclarationSyntax>().FirstOrDefault(f => f.Declaration.Variables.Any(v => v.Identifier.ValueText == field)) is { } declaration
      ? Name(declaration.Declaration.Type)
      : null;

  /// <summary>A type's name as written, without <c>global::</c>.</summary>
  private static string Name(TypeSyntax type) => type.ToString().Replace("global::", "", StringComparison.Ordinal).Trim();

  private static string Simple(string type) => type[(type.LastIndexOf('.') + 1)..];

  private static int Line(SourceText text, SyntaxNode node) => text.Lines.GetLineFromPosition(node.SpanStart).LineNumber + 1;

  private static string Indent(SourceText text, SyntaxNode node) {
    var line = text.Lines.GetLineFromPosition(node.SpanStart);
    var content = text.ToString(line.Span);
    return content[..(content.Length - content.TrimStart().Length)];
  }

  /// <summary>Include indentation and the line break only where this node owns the line.</summary>
  private static TextSpan FullLines(SourceText text, SyntaxNode node) {
    var first = text.Lines.GetLineFromPosition(node.SpanStart);
    var last = text.Lines.GetLineFromPosition(node.Span.End);
    var start = text.ToString(TextSpan.FromBounds(first.Start, node.SpanStart)).AsSpan().Trim().IsEmpty ? first.Start : node.SpanStart;
    var end = text.ToString(TextSpan.FromBounds(node.Span.End, last.End)).AsSpan().Trim().IsEmpty ? last.EndIncludingLineBreak : node.Span.End;
    return TextSpan.FromBounds(start, end);
  }

  /// <summary>
  /// Puts a node's lines between <c>#if WINFORMS_ORIGINAL</c> and <c>#endif</c>. The unbraced body of an
  /// <c>if</c>, <c>else</c>, loop, <c>using</c>, <c>lock</c>, <c>fixed</c> or label gets a block around the guard
  /// first, so the statement before it still has a body when the symbol is undefined (#587).
  /// </summary>
  private static TextChange Guard(SourceText text, SyntaxNode node) {
    var span = FullLines(text, node);
    var lines = text.ToString(span);
    var ownsLine = lines.EndsWith('\n');
    if (!ownsLine)
      lines += "\n";

    var prefix = span.Start > 0 && text[span.Start - 1] != '\n' ? "\n" : "";
    var guarded = $"{prefix}#if {OriginalSymbol}\n{lines}#endif\n";
    if (!IsEmbedded(node))
      return new(span, guarded);

    // { goes right after the token that takes the body (")", else, do, the label's colon), the statement and } on
    // lines of their own; a comment in between stays after the {.
    var open = node.GetFirstToken().GetPreviousToken().Span.End;
    var between = text.ToString(TextSpan.FromBounds(open, span.Start));
    var outer = Indent(text, node.Parent!);
    if (prefix.Length != 0)
      guarded = $"\n#if {OriginalSymbol}\n{outer}  {lines}#endif\n";
    var head = between.AsSpan().Trim().IsEmpty ? (prefix.Length != 0 ? "" : "\n") : " " + between.TrimStart(' ', '\t');
    return new(TextSpan.FromBounds(open, span.End), $" {{{head}{guarded}{outer}}}{(ownsLine ? "\n" : "")}");
  }

  /// <summary>Whether a statement is the body of another statement rather than one of a block's statements.</summary>
  private static bool IsEmbedded(SyntaxNode node)
    => node is StatementSyntax && node.Parent is not (BlockSyntax or SwitchSectionSyntax or GlobalStatementSyntax);

  /// <summary>The changes in text order; an insertion at a removed span's start comes first.</summary>
  private static IEnumerable<TextChange> Order(List<TextChange> changes)
    => changes.OrderBy(c => c.Span.Start).ThenBy(c => c.Span.Length);

  #endregion
}
