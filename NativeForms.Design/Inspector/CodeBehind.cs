using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>A method of the designed type, as written in its source: what the events tab offers as a handler.</summary>
/// <param name="Name">The method name, unescaped.</param>
/// <param name="ParameterTypes">The parameter types as written (<c>object?</c>, <c>EventArgs</c>).</param>
/// <param name="ReturnsVoid">Whether it returns <c>void</c>.</param>
/// <param name="IsStatic">Whether it is <c>static</c> (a static method cannot be wired as <c>this.M</c>).</param>
/// <param name="IsGeneric">Whether it has type parameters of its own.</param>
public sealed record CodeBehindMethod(string Name, IReadOnlyList<string> ParameterTypes, bool ReturnsVoid, bool IsStatic, bool IsGeneric) {
  /// <summary>
  /// Whether the method can handle an event whose arguments are of <paramref name="argumentsTypeName"/>:
  /// <c>void M(object sender, TArgs e)</c>, or <c>EventArgs</c> for the second parameter, which every
  /// event-arguments type derives from. Read syntactically: the type names are compared by their last
  /// identifier.
  /// </summary>
  /// <param name="argumentsTypeName">The event-arguments type, simple or full (<c>Hawkynt.NativeForms.MouseEventArgs</c>).</param>
  public bool IsCompatibleWith(string argumentsTypeName) {
    ArgumentNullException.ThrowIfNull(argumentsTypeName);
    if (!this.ReturnsVoid || this.IsStatic || this.IsGeneric || this.ParameterTypes.Count != 2)
      return false;

    var sender = CodeBehind.SimpleTypeName(this.ParameterTypes[0]);
    var args = CodeBehind.SimpleTypeName(this.ParameterTypes[1]);
    return sender is "object" or "Object" && (args == CodeBehind.SimpleTypeName(argumentsTypeName) || args == "EventArgs");
  }
}

/// <summary>
/// Reads and edits the hand-written half of a designed type (<c>MyForm.cs</c>) with Roslyn: lists its
/// methods, inserts event-handler stubs and renames a component's uses. Every edit is an insertion or a
/// token replacement inside the designed type; nothing else in the file is touched or reformatted.
/// </summary>
/// <remarks>
/// The user's project is not compiled, so the reading is syntactic. The designed type is found by its
/// namespace, its containing types, its name and its number of type parameters, as the
/// <see cref="DesignTypeHeader"/> of the <c>.Designer.cs</c> gives them.
/// </remarks>
public static class CodeBehind {
  private const string DefaultIndent = "    ";

  /// <summary>Where new members go: their indentation, the file's indent step, brace style and line ending.</summary>
  internal readonly record struct MemberLayout(string Indent, string Unit, bool Allman, string NewLine);

  /// <summary>The methods of the designed type declared in a file, in file order; empty for no text.</summary>
  /// <param name="text">The file's text, or <see langword="null"/> when it does not exist.</param>
  /// <param name="header">The designed type.</param>
  public static IReadOnlyList<CodeBehindMethod> Methods(string? text, DesignTypeHeader header) {
    ArgumentNullException.ThrowIfNull(header);
    if (string.IsNullOrEmpty(text))
      return [];

    return [.. Parts(Parse(text), header)
      .SelectMany(c => c.Members.OfType<MethodDeclarationSyntax>())
      .Select(m => new CodeBehindMethod(
        m.Identifier.ValueText,
        [.. m.ParameterList.Parameters.Select(p => p.Type?.ToString() ?? "")],
        m.ReturnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword },
        m.Modifiers.Any(SyntaxKind.StaticKeyword),
        m.TypeParameterList is not null))];
  }

  /// <summary>
  /// The toolkit base the designed type derives from, read from the base list of its part in a file:
  /// <c>UserControl</c> when that names <c>UserControl</c>, else <c>Form</c>. A <c>.Designer.cs</c> usually has no
  /// base list, so this is where a user control's base is found; pass it to <see cref="DesignDocument.Parse"/>.
  /// </summary>
  /// <param name="text">The file's text, or <see langword="null"/> when it does not exist.</param>
  /// <param name="header">The designed type.</param>
  /// <returns>The base, or <see langword="null"/> when no part of the type in the file has a base list.</returns>
  public static string? RootType(string? text, DesignTypeHeader header) {
    ArgumentNullException.ThrowIfNull(header);
    if (string.IsNullOrEmpty(text))
      return null;

    foreach (var part in Parts(Parse(text), header))
      if (part.BaseList?.Types.FirstOrDefault()?.Type is { } type)
        return DesignValue.LastIdentifier(type) == "UserControl" ? "UserControl" : "Form";

    return null;
  }

  /// <summary>The right-most identifier of the designed type's base class (<c>Form</c> for <c>System.Windows.Forms.Form</c>), or <see langword="null"/> when no part in the file names one.</summary>
  internal static string? BaseTypeName(string? text, DesignTypeHeader header) {
    ArgumentNullException.ThrowIfNull(header);
    if (string.IsNullOrEmpty(text))
      return null;

    foreach (var part in Parts(Parse(text), header))
      if (part.BaseList?.Types.FirstOrDefault()?.Type is { } type)
        return DesignValue.LastIdentifier(type);

    return null;
  }

  /// <summary>The first entry of the designed type's base list in a file, as written; <see langword="null"/> when no part of it in the file has one.</summary>
  internal static string? BaseTypeText(string? text, DesignTypeHeader header) {
    if (string.IsNullOrEmpty(text))
      return null;

    foreach (var part in Parts(Parse(text), header))
      if (part.BaseList?.Types.FirstOrDefault()?.Type is { } type)
        return type.ToString();

    return null;
  }

  /// <summary>Every member name the designed type declares in a file (fields, properties, methods, events, nested types).</summary>
  /// <param name="text">The file's text, or <see langword="null"/> when it does not exist.</param>
  /// <param name="header">The designed type.</param>
  public static IReadOnlySet<string> MemberNames(string? text, DesignTypeHeader header) {
    ArgumentNullException.ThrowIfNull(header);
    HashSet<string> names = new(StringComparer.Ordinal);
    if (string.IsNullOrEmpty(text))
      return names;

    foreach (var part in Parts(Parse(text), header))
      foreach (var member in part.Members)
        switch (member) {
          case BaseFieldDeclarationSyntax field:
            foreach (var v in field.Declaration.Variables)
              names.Add(v.Identifier.ValueText);
            break;
          case MethodDeclarationSyntax m:
            names.Add(m.Identifier.ValueText);
            break;
          case PropertyDeclarationSyntax p:
            names.Add(p.Identifier.ValueText);
            break;
          case EventDeclarationSyntax e:
            names.Add(e.Identifier.ValueText);
            break;
          case BaseTypeDeclarationSyntax t:
            names.Add(t.Identifier.ValueText);
            break;
        }

    return names;
  }

  /// <summary>
  /// Adds an event-handler stub, <c>private void name(object? sender, TArgs e)</c> with an empty body, to
  /// the designed type: before the closing brace of its first part in the file, in the file's indentation,
  /// line ending and brace style. A file without such a part gets one appended with the type's header; no
  /// file at all gets a new one. A method of that name that already exists is left alone.
  /// </summary>
  /// <param name="text">The file's text, or <see langword="null"/> when it does not exist yet.</param>
  /// <param name="header">The designed type, from the <c>.Designer.cs</c>.</param>
  /// <param name="rootType">The toolkit base, written as the base type of a new part when the <c>.Designer.cs</c> has none.</param>
  /// <param name="methodName">The handler's name.</param>
  /// <param name="argumentsTypeName">The event-arguments type (the catalog's full name); written by its simple name where the file imports its namespace.</param>
  /// <param name="newLine">The line ending of a new file.</param>
  /// <param name="style">The project's <c>.editorconfig</c> settings; a brace style it sets wins over the file's.</param>
  /// <returns>The new text; the old one when the method already exists.</returns>
  /// <exception cref="ArgumentException">An invalid method or type name.</exception>
  /// <exception cref="InvalidOperationException">The file declares another file-scoped namespace, so the type cannot be added to it.</exception>
  public static string AddHandler(string? text, DesignTypeHeader header, string rootType, string methodName, string argumentsTypeName, string newLine = "\n", CodeStyle? style = null) {
    ArgumentNullException.ThrowIfNull(header);
    ArgumentNullException.ThrowIfNull(rootType);
    CodeNames.ThrowIfInvalid(methodName, nameof(methodName));
    CodeNames.ThrowIfInvalidType(argumentsTypeName.Replace('+', '.'), nameof(argumentsTypeName));
    ArgumentNullException.ThrowIfNull(newLine);
    argumentsTypeName = argumentsTypeName.Replace('+', '.');

    if (string.IsNullOrEmpty(text)) {
      var dot = argumentsTypeName.LastIndexOf('.');
      return dot > 0
        ? NewFile(header, rootType, [$"using {argumentsTypeName[..dot]};"], l => Stub(methodName, argumentsTypeName[(dot + 1)..], l.Indent, l.Allman, l.NewLine), newLine, style)
        : NewFile(header, rootType, [], l => Stub(methodName, argumentsTypeName, l.Indent, l.Allman, l.NewLine), newLine, style);
    }

    if (Methods(text, header).Any(m => m.Name == methodName))
      return text;

    var args = ArgumentsType(Parse(text), argumentsTypeName, header.Namespace);
    return AddMembers(text, header, rootType, l => Stub(methodName, args, l.Indent, l.Allman, l.NewLine), newLine, style: style);
  }

  /// <summary>
  /// Adds members to the designed type: before the closing brace of its first part in the file (after a
  /// blank line), in the file's indentation, line ending and brace style. A file without such a part gets
  /// one appended with the type's header (inside the matching namespace); no file at all gets a new one.
  /// </summary>
  /// <param name="text">The file's text, or <see langword="null"/> when it does not exist yet.</param>
  /// <param name="header">The designed type.</param>
  /// <param name="rootType">The base type of a new part when the header has none.</param>
  /// <param name="members">Renders the members for a layout; each line ends with its line ending.</param>
  /// <param name="newLine">The line ending of a new file.</param>
  /// <param name="usings">The using directives a new file starts with.</param>
  /// <param name="style">The project's <c>.editorconfig</c> settings: its brace style wins over the file's, its
  /// indentation and line ending apply to a new file.</param>
  /// <exception cref="InvalidOperationException">The file declares another file-scoped namespace.</exception>
  internal static string AddMembers(string? text, DesignTypeHeader header, string rootType, Func<MemberLayout, string> members, string newLine, IReadOnlyList<string>? usings = null, CodeStyle? style = null) {
    if (string.IsNullOrEmpty(text))
      return NewFile(header, rootType, usings ?? [], members, newLine, style);

    var root = Parse(text);
    var nl = DetectNewLine(text) ?? newLine;
    if (Parts(root, header).FirstOrDefault() is not { } part)
      return AppendPart(text, root, header, rootType, members, nl, style);

    var unit = IndentUnit(text, part);
    var memberIndent = part.Members.FirstOrDefault() is { } first ? IndentOfLine(text, first.SpanStart) : IndentOfLine(text, part.SpanStart) + unit;
    var body = members(new(memberIndent, unit, style?.MethodBraceOnNewLine ?? IsAllman(text, part), nl));

    var close = part.CloseBraceToken.SpanStart;
    var lineStart = LineStart(text, close);
    var onOwnLine = text.AsSpan(lineStart, close - lineStart).Trim().Length == 0;
    var sb = new StringBuilder();
    if (!onOwnLine)
      sb.Append(nl);
    if (part.Members.Count > 0)
      sb.Append(nl);
    sb.Append(body);
    if (!onOwnLine)
      sb.Append(IndentOfLine(text, part.SpanStart));

    var at = onOwnLine ? lineStart : close;
    return text.Insert(at, sb.ToString());
  }

  /// <summary>
  /// Appends statements to the end of the block body of a parameterless method of the designed type
  /// (<c>OnComponentsInitialized</c>) in the file.
  /// </summary>
  /// <param name="text">The file's text.</param>
  /// <param name="header">The designed type.</param>
  /// <param name="methodName">The method.</param>
  /// <param name="statements">Renders the statements for an indentation and a line ending; each line ends with its line ending.</param>
  /// <returns>The new text, or <see langword="null"/> when the type has no such method with a block body.</returns>
  internal static string? AppendToMethod(string text, DesignTypeHeader header, string methodName, Func<string, string, string> statements) {
    var root = Parse(text);
    var method = Parts(root, header)
      .SelectMany(p => p.Members.OfType<MethodDeclarationSyntax>())
      .FirstOrDefault(m => m.Identifier.ValueText == methodName && m.ParameterList.Parameters.Count == 0 && m.Body is not null);
    if (method?.Body is not { } body)
      return null;

    var nl = DetectNewLine(text) ?? "\n";
    var indent = body.Statements.FirstOrDefault() is { } first
      ? IndentOfLine(text, first.SpanStart)
      : IndentOfLine(text, method.SpanStart) + DetectIndentUnit(text);
    var close = body.CloseBraceToken.SpanStart;
    var lineStart = LineStart(text, close);
    var onOwnLine = text.AsSpan(lineStart, close - lineStart).Trim().Length == 0;
    var rendered = statements(indent, nl);
    return onOwnLine
      ? text.Insert(lineStart, rendered)
      : text.Insert(close, nl + rendered + IndentOfLine(text, method.SpanStart));
  }

  /// <summary>
  /// Adds using directives the file lacks, after its last top-level one (or at its start); the directives
  /// are compared as written, without whitespace.
  /// </summary>
  internal static string AddUsings(string text, IEnumerable<string> usings) {
    var root = Parse(text);
    var present = root.Usings.Select(u => Squeeze(u.ToString())).ToHashSet(StringComparer.Ordinal);
    var missing = usings.Where(u => present.Add(Squeeze(u))).ToList();
    if (missing.Count == 0)
      return text;

    var nl = DetectNewLine(text) ?? "\n";
    var sb = new StringBuilder();
    if (root.Usings.LastOrDefault() is { } last) {
      var at = last.FullSpan.End;
      var lead = text[at - 1] == '\n' ? "" : nl;
      sb.Append(lead);
      foreach (var u in missing)
        sb.Append(IndentOfLine(text, last.SpanStart)).Append(u).Append(nl);
      return text.Insert(at, lead.Length == 0 ? sb.ToString() : sb.ToString().TrimEnd('\r', '\n'));
    }

    foreach (var u in missing)
      sb.Append(u).Append(nl);
    sb.Append(nl);
    var start = root.Externs.LastOrDefault() is { } e ? e.FullSpan.End : 0;
    return text.Insert(start, sb.ToString());
  }

  /// <summary>Whether a file has syntax errors.</summary>
  internal static bool HasSyntaxErrors(string text) => Parse(text).GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error);

  /// <summary>
  /// Whether the designed type declares, in a file, a member that a member of the <c>.Designer.cs</c> would
  /// clash with: a method of the same name and parameter types (a partial declaration and its
  /// implementation do not clash), or any other member of the same name.
  /// </summary>
  internal static bool Declares(string? text, DesignTypeHeader header, MemberDeclarationSyntax member) {
    if (string.IsNullOrEmpty(text))
      return false;

    var parts = Parts(Parse(text), header).ToList();
    if (member is MethodDeclarationSyntax method) {
      var signature = Signature(method);
      var isPartial = method.Modifiers.Any(SyntaxKind.PartialKeyword);
      return parts.SelectMany(p => p.Members.OfType<MethodDeclarationSyntax>()).Any(m =>
        Signature(m) == signature
        && !(isPartial && m.Modifiers.Any(SyntaxKind.PartialKeyword) && (m.Body is null && m.ExpressionBody is null) != (method.Body is null && method.ExpressionBody is null)));
    }

    if (member is ConstructorDeclarationSyntax ctor) {
      var signature = Squeeze(ctor.ParameterList.ToString());
      return parts.SelectMany(p => p.Members.OfType<ConstructorDeclarationSyntax>())
        .Any(c => c.Modifiers.Any(SyntaxKind.StaticKeyword) == ctor.Modifiers.Any(SyntaxKind.StaticKeyword) && Squeeze(c.ParameterList.ToString()) == signature);
    }

    var names = MemberNames(text, header);
    return DeclaredNames(member).Any(names.Contains);
  }

  /// <summary>The names a member declares: its identifier, or each variable of a field.</summary>
  internal static IEnumerable<string> DeclaredNames(MemberDeclarationSyntax member) => member switch {
    BaseFieldDeclarationSyntax f => f.Declaration.Variables.Select(v => v.Identifier.ValueText),
    MethodDeclarationSyntax m => [m.Identifier.ValueText],
    PropertyDeclarationSyntax p => [p.Identifier.ValueText],
    EventDeclarationSyntax e => [e.Identifier.ValueText],
    BaseTypeDeclarationSyntax t => [t.Identifier.ValueText],
    DelegateDeclarationSyntax d => [d.Identifier.ValueText],
    _ => [],
  };

  private static string Signature(MethodDeclarationSyntax m)
    => m.Identifier.ValueText + "`" + (m.TypeParameterList?.Parameters.Count ?? 0) + "(" + string.Join(",", m.ParameterList.Parameters.Select(p => Squeeze(p.Type?.ToString() ?? ""))) + ")";

  private static string Squeeze(string code) => string.Concat(code.Where(c => !char.IsWhiteSpace(c)));

  /// <summary>
  /// Renames a component's uses inside the designed type: <c>this.old</c>, a bare <c>old</c> that is not a
  /// local or parameter of the enclosing member, <c>nameof(old)</c> and the field's declarator. A member
  /// of another object (<c>other.old</c>), a named argument and an object-initializer member are left alone,
  /// as is everything outside the type. Only the identifier tokens change.
  /// </summary>
  /// <param name="text">The file's text.</param>
  /// <param name="header">The designed type.</param>
  /// <param name="oldName">The component's current name.</param>
  /// <param name="newName">The new name.</param>
  /// <param name="designerExtras">
  /// Also renames what the designer writes about the component in <c>InitializeComponent</c>: its
  /// <c>// old</c> banner comment and the <c>"old"</c> literal of its <c>Name</c> property.
  /// </param>
  /// <returns>The new text; the same text when nothing referred to the component.</returns>
  public static string Rename(string text, DesignTypeHeader header, string oldName, string newName, bool designerExtras = false) {
    ArgumentNullException.ThrowIfNull(text);
    ArgumentNullException.ThrowIfNull(header);
    CodeNames.ThrowIfInvalid(oldName, nameof(oldName));
    CodeNames.ThrowIfInvalid(newName, nameof(newName));
    if (oldName == newName || text.Length == 0)
      return text;

    var root = Parse(text);
    var escaped = CodeNames.Escape(newName);
    List<(int Start, int End, string Text)> edits = [];
    foreach (var part in Parts(root, header)) {
      foreach (var token in part.DescendantTokens())
        if (token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText == oldName && RefersToField(token, oldName))
          edits.Add((token.SpanStart, token.Span.End, escaped));

      if (!designerExtras)
        continue;

      foreach (var method in part.Members.OfType<MethodDeclarationSyntax>().Where(m => m.Identifier.ValueText == "InitializeComponent" && m.Body is not null)) {
        foreach (var trivia in method.Body!.DescendantTrivia())
          if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && trivia.ToString()[2..].Trim() == oldName) {
            var comment = trivia.ToString();
            var at = trivia.SpanStart + comment.LastIndexOf(oldName, StringComparison.Ordinal);
            edits.Add((at, at + oldName.Length, newName));
          }

        foreach (var assignment in method.Body.DescendantNodes().OfType<AssignmentExpressionSyntax>())
          if (assignment.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Name" } left
              && IsFieldAccess(left.Expression, oldName)
              && assignment.Right is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } literal
              && literal.Token.ValueText == oldName)
            edits.Add((literal.SpanStart, literal.Span.End, SymbolDisplay.FormatLiteral(newName, quote: true)));
      }
    }

    if (edits.Count == 0)
      return text;

    var sb = new StringBuilder(text);
    foreach (var (start, end, replacement) in edits.Distinct().OrderByDescending(e => e.Start))
      sb.Remove(start, end - start).Insert(start, replacement);

    return sb.ToString();
  }

  /// <summary>
  /// Renames the designed type in a file, for a "save as": the name of each of its parts, its constructors
  /// and finalizer, and its uses inside those parts (<c>new MyForm()</c>, <c>MyForm.Create()</c>,
  /// <c>nameof(MyForm)</c>, <c>MyForm&lt;T&gt;</c>). A member of another object of that name
  /// (<c>other.MyForm</c>) and everything outside the parts are left alone. Only identifier tokens change.
  /// </summary>
  /// <param name="text">The file's text.</param>
  /// <param name="header">The designed type, as the <c>.Designer.cs</c> declares it.</param>
  /// <param name="newName">The new name.</param>
  /// <param name="designerExtras">Also renames what the designer writes about the form in <c>InitializeComponent</c>: its
  /// <c>// MyForm</c> banner comment and the <c>"MyForm"</c> literal of <c>this.Name</c>.</param>
  /// <returns>The new text; the same text when the type does not occur.</returns>
  /// <exception cref="ArgumentException">An invalid name.</exception>
  public static string RenameType(string text, DesignTypeHeader header, string newName, bool designerExtras = false) {
    ArgumentNullException.ThrowIfNull(text);
    ArgumentNullException.ThrowIfNull(header);
    CodeNames.ThrowIfInvalid(newName, nameof(newName));
    return RenameTypeCore(text, header, header.Name, newName, designerExtras, renameIdentifiers: true);
  }

  // Roslyn has already renamed the identifiers. Only the form's banner and matching Name literal remain.
  internal static string RenameFormMetadata(string text, DesignTypeHeader renamed, string oldName)
    => RenameTypeCore(text, renamed, oldName, renamed.Name, designerExtras: true, renameIdentifiers: false);

  private static string RenameTypeCore(string text, DesignTypeHeader header, string oldName, string newName, bool designerExtras, bool renameIdentifiers) {
    if (oldName == newName || text.Length == 0)
      return text;

    var escaped = CodeNames.Escape(newName);
    List<(int Start, int End, string Text)> edits = [];
    foreach (var part in Parts(Parse(text), header)) {
      foreach (var token in renameIdentifiers ? part.DescendantTokens() : []) {
        if (!token.IsKind(SyntaxKind.IdentifierToken) || token.ValueText != oldName)
          continue;

        var renames = token.Parent switch {
          ClassDeclarationSyntax c => c == part,
          ConstructorDeclarationSyntax or DestructorDeclarationSyntax => true,
          SimpleNameSyntax name => name.Parent switch {
            MemberAccessExpressionSyntax member when member.Name == name => false,
            MemberBindingExpressionSyntax or NameColonSyntax => false,
            QualifiedNameSyntax q when q.Right == name => false,
            _ => true,
          },
          _ => false,
        };
        if (renames)
          edits.Add((token.SpanStart, token.Span.End, escaped));
      }

      if (!designerExtras)
        continue;

      foreach (var method in part.Members.OfType<MethodDeclarationSyntax>().Where(m => m.Identifier.ValueText == "InitializeComponent" && m.Body is not null)) {
        foreach (var trivia in method.Body!.DescendantTrivia())
          if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && trivia.ToString()[2..].Trim() == oldName) {
            var at = trivia.SpanStart + trivia.ToString().LastIndexOf(oldName, StringComparison.Ordinal);
            edits.Add((at, at + oldName.Length, newName));
          }

        foreach (var assignment in method.Body.DescendantNodes().OfType<AssignmentExpressionSyntax>())
          if (assignment.Left is var left && (left is IdentifierNameSyntax { Identifier.ValueText: "Name" } || left is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name.Identifier.ValueText: "Name" })
              && assignment.Right is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } literal
              && literal.Token.ValueText == oldName)
            edits.Add((literal.SpanStart, literal.Span.End, SymbolDisplay.FormatLiteral(newName, quote: true)));
      }
    }

    if (edits.Count == 0)
      return text;

    var sb = new StringBuilder(text);
    foreach (var (start, end, replacement) in edits.Distinct().OrderByDescending(e => e.Start))
      sb.Remove(start, end - start).Insert(start, replacement);

    return sb.ToString();
  }

  /// <summary>The right-most identifier of a type name (<c>System.EventArgs</c> and <c>EventArgs?</c> give <c>EventArgs</c>).</summary>
  internal static string SimpleTypeName(string type) {
    var name = type.Trim().TrimEnd('?');
    if (name.StartsWith("global::", StringComparison.Ordinal))
      name = name[8..];

    var dot = name.LastIndexOf('.');
    return dot < 0 ? name : name[(dot + 1)..];
  }

  private static CompilationUnitSyntax Parse(string text)
    => CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview)).GetCompilationUnitRoot();

  /// <summary>The parts of the designed type in a file: same namespace, containing types, name and arity.</summary>
  private static IEnumerable<ClassDeclarationSyntax> Parts(CompilationUnitSyntax root, DesignTypeHeader header) {
    var arity = header.TypeParameters.Length == 0 ? 0 : header.TypeParameters.Count(c => c == ',') + 1;
    var containing = header.ContainingTypes.Select(ContainingName).ToList();
    foreach (var c in root.DescendantNodes().OfType<ClassDeclarationSyntax>()) {
      if (c.Identifier.ValueText != header.Name || (c.TypeParameterList?.Parameters.Count ?? 0) != arity)
        continue;

      var outer = c.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(t => t.Identifier.ValueText).ToList();
      var ns = string.Join(".", c.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));
      if (ns == header.Namespace && outer.SequenceEqual(containing))
        yield return c;
    }
  }

  /// <summary>The name in a containing-type header such as <c>public partial class Outer&lt;T&gt;</c>.</summary>
  private static string ContainingName(string declaration) {
    var member = SyntaxFactory.ParseMemberDeclaration(declaration + " { }");
    return member is BaseTypeDeclarationSyntax t ? t.Identifier.ValueText : declaration;
  }

  /// <summary>Whether an identifier named like the component means the component's field.</summary>
  private static bool RefersToField(SyntaxToken token, string name) {
    switch (token.Parent) {
      case VariableDeclaratorSyntax declarator:
        return declarator.Parent?.Parent is FieldDeclarationSyntax;
      case IdentifierNameSyntax identifier:
        break;
      default:
        return false;
    }

    var node = (IdentifierNameSyntax)token.Parent;
    switch (node.Parent) {
      case MemberAccessExpressionSyntax member when member.Name == node:
        return member.Expression is ThisExpressionSyntax;
      case MemberBindingExpressionSyntax:
      case NameColonSyntax:
      case QualifiedNameSyntax q when q.Right == node:
        return false;
      case AssignmentExpressionSyntax assignment when assignment.Left == node && assignment.Parent is InitializerExpressionSyntax { RawKind: (int)SyntaxKind.ObjectInitializerExpression }:
        return false;
    }

    return !IsShadowed(node, name);
  }

  /// <summary>Whether a local, parameter, range or pattern variable of that name is declared in the enclosing member.</summary>
  private static bool IsShadowed(SyntaxNode node, string name) {
    var member = node.Ancestors().FirstOrDefault(a => a is MemberDeclarationSyntax);
    if (member is null)
      return false;

    foreach (var d in member.DescendantNodes())
      switch (d) {
        case ParameterSyntax p when p.Identifier.ValueText == name:
        case VariableDeclaratorSyntax v when v.Identifier.ValueText == name && v.Parent?.Parent is not FieldDeclarationSyntax:
        case SingleVariableDesignationSyntax s when s.Identifier.ValueText == name:
        case ForEachStatementSyntax f when f.Identifier.ValueText == name:
        case CatchDeclarationSyntax c when c.Identifier.ValueText == name:
        case FromClauseSyntax from when from.Identifier.ValueText == name:
        case LetClauseSyntax let when let.Identifier.ValueText == name:
        case LocalFunctionStatementSyntax lf when lf.Identifier.ValueText == name:
          return true;
      }

    return false;
  }

  private static bool IsFieldAccess(ExpressionSyntax expression, string name) => expression switch {
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax n } => n.Identifier.ValueText == name,
    IdentifierNameSyntax n => n.Identifier.ValueText == name,
    _ => false,
  };

  /// <summary>The arguments type as the stub writes it: by simple name when the file imports its namespace, else in full.</summary>
  private static string ArgumentsType(CompilationUnitSyntax root, string fullName, string typeNamespace) {
    var dot = fullName.LastIndexOf('.');
    if (dot < 0)
      return fullName;

    var ns = fullName[..dot];
    var imported = root.DescendantNodes().OfType<UsingDirectiveSyntax>()
      .Any(u => u.Alias is null && u.StaticKeyword.RawKind == 0 && u.NamespaceOrType.ToString() == ns);
    var enclosing = typeNamespace == ns || typeNamespace.StartsWith(ns + ".", StringComparison.Ordinal);
    return imported || enclosing ? fullName[(dot + 1)..] : fullName;
  }

  private static string Stub(string methodName, string argumentsType, string indent, bool allman, string nl) {
    var sb = new StringBuilder(indent).Append("private void ").Append(CodeNames.Escape(methodName))
      .Append("(object? sender, ").Append(argumentsType).Append(" e)");
    if (allman)
      sb.Append(nl).Append(indent).Append('{').Append(nl);
    else
      sb.Append(" {").Append(nl);

    return sb.Append(indent).Append('}').Append(nl).ToString();
  }

  /// <summary>A new <c>MyForm.cs</c>: the usings, the namespace, the containing types and the part with its members.</summary>
  private static string NewFile(DesignTypeHeader header, string rootType, IReadOnlyList<string> usings, Func<MemberLayout, string> members, string nl, CodeStyle? style) {
    nl = style?.NewLine ?? nl;
    var sb = new StringBuilder();
    foreach (var u in usings)
      sb.Append(u).Append(nl);
    if (usings.Count > 0)
      sb.Append(nl);

    if (header.Namespace.Length > 0)
      sb.Append("namespace ").Append(header.Namespace).Append(';').Append(nl).Append(nl);

    sb.Append(PartText(header, rootType, members, "", style?.IndentUnit ?? DefaultIndent, nl, style));
    return sb.ToString();
  }

  /// <summary>Appends a part of the designed type to a file that has none, inside the matching namespace.</summary>
  private static string AppendPart(string text, CompilationUnitSyntax root, DesignTypeHeader header, string rootType, Func<MemberLayout, string> members, string nl, CodeStyle? style) {
    var unit = DetectIndentUnit(text);
    var tail = text.EndsWith('\n') ? "" : nl;
    var fileScoped = root.Members.OfType<FileScopedNamespaceDeclarationSyntax>().FirstOrDefault();
    if (fileScoped is not null) {
      if (fileScoped.Name.ToString() != header.Namespace)
        throw new InvalidOperationException($"The file is in namespace '{fileScoped.Name}', not '{header.Namespace}'; the designed type cannot be added to it.");

      return text + tail + nl + PartText(header, rootType, members, "", unit, nl, style);
    }

    if (header.Namespace.Length > 0
        && root.Members.OfType<NamespaceDeclarationSyntax>().FirstOrDefault(n => n.Name.ToString() == header.Namespace) is { } block) {
      var close = block.CloseBraceToken.SpanStart;
      var lineStart = LineStart(text, close);
      var indent = IndentOfLine(text, block.SpanStart) + unit;
      var part = PartText(header, rootType, members, indent, unit, nl, style);
      return text.AsSpan(lineStart, close - lineStart).Trim().Length == 0
        ? text.Insert(lineStart, (block.Members.Count > 0 ? nl : "") + part)
        : text.Insert(close, nl + part);
    }

    if (header.Namespace.Length == 0)
      return text + tail + nl + PartText(header, rootType, members, "", unit, nl, style);

    var body = PartText(header, rootType, members, unit, unit, nl, style);
    return text + tail + nl + "namespace " + header.Namespace + nl + "{" + nl + body + "}" + nl;
  }

  /// <summary>
  /// The part's declaration (wrapped in its containing types) holding the members, Allman style unless the
  /// <c>.editorconfig</c> says otherwise.
  /// </summary>
  private static string PartText(DesignTypeHeader header, string rootType, Func<MemberLayout, string> members, string indent, string unit, string nl, CodeStyle? style) {
    var typeBrace = style?.TypeBraceOnNewLine ?? true;
    string Open(string at) => typeBrace ? nl + at + "{" + nl : " {" + nl;
    var sb = new StringBuilder();
    var current = indent;
    foreach (var outer in header.ContainingTypes) {
      sb.Append(current).Append(outer.Contains("partial", StringComparison.Ordinal) ? outer : "partial " + outer).Append(Open(current));
      current += unit;
    }

    var modifiers = header.Modifiers.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
    if (!modifiers.Contains("partial"))
      modifiers.Add("partial");

    sb.Append(current).Append(string.Join(' ', modifiers)).Append(" class ").Append(CodeNames.Escape(header.Name)).Append(header.TypeParameters);
    if (header.BaseType.Length == 0)
      sb.Append(" : ").Append(rootType);
    if (header.Constraints.Length > 0)
      sb.Append(' ').Append(header.Constraints);

    sb.Append(Open(current))
      .Append(members(new(current + unit, unit, style?.MethodBraceOnNewLine ?? true, nl)))
      .Append(current).Append('}').Append(nl);

    for (var i = header.ContainingTypes.Count - 1; i >= 0; --i) {
      current = current[..^unit.Length];
      sb.Append(current).Append('}').Append(nl);
    }

    return sb.ToString();
  }

  private static string? DetectNewLine(string text)
    => text.IndexOf('\n') is var lf and >= 0 ? lf > 0 && text[lf - 1] == '\r' ? "\r\n" : "\n" : null;

  /// <summary>The step from the type to its members, else the file's smallest indentation, else four spaces.</summary>
  private static string IndentUnit(string text, TypeDeclarationSyntax part) {
    if (part.Members.FirstOrDefault() is { } member) {
      var outer = IndentOfLine(text, part.SpanStart);
      var inner = IndentOfLine(text, member.SpanStart);
      if (inner.Length > outer.Length && inner.StartsWith(outer, StringComparison.Ordinal))
        return inner[outer.Length..];
    }

    return DetectIndentUnit(text);
  }

  private static string DetectIndentUnit(string text) {
    string? best = null;
    foreach (var line in text.Split('\n')) {
      var indent = line[..(line.Length - line.TrimStart(' ', '\t').Length)];
      if (indent.Length == 0 || indent.Length == line.TrimEnd('\r').Length)
        continue;
      if (best is null || indent.Length < best.Length)
        best = indent;
    }

    return best ?? DefaultIndent;
  }

  private static bool IsAllman(string text, TypeDeclarationSyntax part) {
    var open = part.OpenBraceToken;
    return LineStart(text, open.SpanStart) != LineStart(text, open.GetPreviousToken().SpanStart);
  }

  private static int LineStart(string text, int position) {
    var start = position;
    while (start > 0 && text[start - 1] != '\n')
      --start;
    return start;
  }

  private static string IndentOfLine(string text, int position) {
    var start = LineStart(text, position);
    var end = start;
    while (end < text.Length && text[end] is ' ' or '\t')
      ++end;
    return text[start..end];
  }
}
