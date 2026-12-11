using Hawkynt.NativeForms.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

// Organize usings and formatting: Roslyn's formatter and import sorter on the workspace's document, whose options
// come from the project's .editorconfig files. Each command is one undo step in the editor; a result for text that
// changed meanwhile is dropped.
public sealed partial class DesignCodeServices {
  private const string _UnnecessaryUsing = "CS8019";

  private char _typedFormatChar;
  private (int Start, int LengthBefore)? _paste;
  private CancellationTokenSource? _formatCancel;

  /// <summary>
  /// Whether typing <c>;</c> or <c>}</c> formats the statement or block it ends, as Visual Studio does. Off by
  /// default.
  /// </summary>
  public bool FormatOnType { get; set; }

  /// <summary>Whether pasted text (<c>Ctrl+V</c>, <c>Shift+Insert</c>) is formatted. Off by default.</summary>
  public bool FormatOnPaste { get; set; }

  /// <summary>
  /// Removes the usings nothing in the file needs and sorts the rest (<c>System</c> first unless the
  /// <c>.editorconfig</c> says otherwise), as one undo step.
  /// </summary>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>Whether the text changed; <see langword="false"/> also when it was edited meanwhile.</returns>
  public Task<bool> OrganizeUsingsAsync(CancellationToken cancellationToken = default)
    => this.RunCommandAsync((snapshot, token) => this.OrganizeUsingsEditsAsync(snapshot, token), cancellationToken);

  /// <summary>Formats the whole file by the project's <c>.editorconfig</c>, as one undo step.</summary>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>Whether the text changed; <see langword="false"/> also when it was edited meanwhile.</returns>
  public Task<bool> FormatDocumentAsync(CancellationToken cancellationToken = default)
    => this.RunCommandAsync((snapshot, token) => this.FormatEditsAsync(snapshot, new TextSpan(0, snapshot.Length), token), cancellationToken);

  /// <summary>
  /// Formats the lines the selection touches (the caret's line without a selection) by the project's
  /// <c>.editorconfig</c>, as one undo step.
  /// </summary>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>Whether the text changed; <see langword="false"/> also when it was edited meanwhile.</returns>
  public Task<bool> FormatSelectionAsync(CancellationToken cancellationToken = default) {
    var snapshot = this.Editor.CurrentSnapshot;
    var (first, _) = snapshot.GetPosition(this.Editor.SelectionStart);
    var (last, _) = snapshot.GetPosition(this.Editor.SelectionStart + this.Editor.SelectionLength);
    var start = snapshot.GetOffset(first, 0);
    var end = snapshot.GetOffset(last, snapshot.GetLine(last).Length);
    return this.RunCommandAsync((s, token) => this.FormatEditsAsync(s, TextSpan.FromBounds(start, end), token), cancellationToken);
  }

  private async Task<bool> RunCommandAsync(Func<TextSnapshot, CancellationToken, Task<IReadOnlyList<TextEdit>>> edits, CancellationToken cancellationToken) {
    var snapshot = this.Editor.CurrentSnapshot;
    var result = await Task.Run(() => edits(snapshot, cancellationToken), cancellationToken);
    if (result.Count == 0 || this.Editor.CurrentSnapshot.Version != snapshot.Version)
      return false;

    this.ApplyKeepingCaret(result);
    return true;
  }

  /// <summary>Applies edits as one undo step with the caret staying where it was in the text around them.</summary>
  private void ApplyKeepingCaret(IReadOnlyList<TextEdit> edits) {
    var caret = this.Editor.SelectionStart;
    this.Editor.ApplyEdits(edits);
    this.Editor.Select(MapOffset(caret, edits), 0);
  }

  /// <summary>Where an offset lands after edits: shifted by those before it, at the end of one that covers it.</summary>
  internal static int MapOffset(int offset, IReadOnlyList<TextEdit> edits) {
    var shift = 0;
    foreach (var edit in edits.OrderBy(e => e.Offset)) {
      if (edit.Offset + edit.Length <= offset)
        shift += edit.NewText.Length - edit.Length;
      else if (edit.Offset < offset)
        return edit.Offset + shift + edit.NewText.Length;
    }

    return offset + shift;
  }

  /// <summary>The edits that drop the unnecessary usings and sort the rest.</summary>
  internal async Task<IReadOnlyList<TextEdit>> OrganizeUsingsEditsAsync(TextSnapshot snapshot, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document)
      return [];

    var organized = await Formatter.OrganizeImportsAsync(await RemoveUnnecessaryUsingsAsync(document, cancellationToken), cancellationToken);
    return await EditsAsync(document, organized, cancellationToken);
  }

  /// <summary>
  /// The document without the using directives the compiler reports as unnecessary (CS8019, what the IDE0005 fix
  /// removes). Documentation comments are parsed for this, so a using only a <c>cref</c> needs stays.
  /// </summary>
  private static async Task<Document> RemoveUnnecessaryUsingsAsync(Document document, CancellationToken cancellationToken) {
    if (document.Project.ParseOptions is CSharpParseOptions { DocumentationMode: DocumentationMode.None } options)
      document = document.Project.WithParseOptions(options.WithDocumentationMode(DocumentationMode.Parse)).GetDocument(document.Id)!;

    if (await document.GetSyntaxRootAsync(cancellationToken) is not CompilationUnitSyntax root
        || await document.GetSemanticModelAsync(cancellationToken) is not { } model)
      return document;

    var unnecessary = model.GetDiagnostics(cancellationToken: cancellationToken)
      .Where(d => d.Id == _UnnecessaryUsing && d.Location.SourceTree == root.SyntaxTree)
      .Select(d => root.FindNode(d.Location.SourceSpan).FirstAncestorOrSelf<UsingDirectiveSyntax>())
      .OfType<UsingDirectiveSyntax>()
      .Where(u => u.GlobalKeyword.IsKind(SyntaxKind.None))
      .Distinct()
      .ToList();
    if (unnecessary.Count == 0)
      return document;

    var trimmed = root.RemoveNodes(unnecessary, SyntaxRemoveOptions.KeepLeadingTrivia | SyntaxRemoveOptions.KeepUnbalancedDirectives)!;
    if (trimmed.Usings.Count == 0 && trimmed.Externs.Count == 0)
      trimmed = WithoutLeadingBlankLines(trimmed);

    return document.WithSyntaxRoot(trimmed);
  }

  /// <summary>The file without the blank lines the removed usings left at its start.</summary>
  private static CompilationUnitSyntax WithoutLeadingBlankLines(CompilationUnitSyntax root) {
    var first = root.GetFirstToken(includeZeroWidth: true);
    var trivia = first.LeadingTrivia;
    var skip = 0;
    for (var i = 0; i < trivia.Count; ++i) {
      if (trivia[i].IsKind(SyntaxKind.EndOfLineTrivia))
        skip = i + 1;
      else if (!trivia[i].IsKind(SyntaxKind.WhitespaceTrivia))
        break;
    }

    return skip == 0 ? root : root.ReplaceToken(first, first.WithLeadingTrivia(trivia.Skip(skip)));
  }

  /// <summary>The edits that format a span of the file.</summary>
  internal async Task<IReadOnlyList<TextEdit>> FormatEditsAsync(TextSnapshot snapshot, TextSpan span, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document)
      return [];

    var formatted = await Formatter.FormatAsync(document, span, cancellationToken: cancellationToken);
    return await EditsAsync(document, formatted, cancellationToken);
  }

  /// <summary>
  /// The edits that format what a typed <c>;</c> or <c>}</c> at <paramref name="offset"/> ends: the statement or
  /// member up to the semicolon, the block or type up to the brace. Nothing for a character inside a comment or a
  /// literal, or one that ends nothing.
  /// </summary>
  internal async Task<IReadOnlyList<TextEdit>> FormatOnTypeEditsAsync(TextSnapshot snapshot, int offset, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document || await document.GetSyntaxRootAsync(cancellationToken) is not { } root)
      return [];

    var token = root.FindToken(offset);
    if (token.SpanStart != offset || token.IsMissing || EndedBy(token) is not { } node)
      return [];

    return await this.FormatEditsAsync(snapshot, node.Span, cancellationToken);
  }

  /// <summary>The statement, member or block a <c>;</c> or <c>}</c> token closes, or <see langword="null"/>.</summary>
  private static SyntaxNode? EndedBy(SyntaxToken token) {
    if (!token.IsKind(SyntaxKind.SemicolonToken) && !token.IsKind(SyntaxKind.CloseBraceToken))
      return null;

    // The outermost node the token is the last one of: a block's statement or method, an initializer's statement.
    SyntaxNode? ended = null;
    for (var node = token.Parent; node is not null and not CompilationUnitSyntax && node.GetLastToken() == token; node = node.Parent)
      if (node is StatementSyntax or MemberDeclarationSyntax or AccessorDeclarationSyntax or UsingDirectiveSyntax
          or SwitchSectionSyntax or AnonymousFunctionExpressionSyntax or InitializerExpressionSyntax)
        ended = node;

    return ended ?? (token.Parent is BlockSyntax block ? block : null);
  }

  /// <summary>
  /// The text changes from one version of the document to another, as editor edits: line endings the editor's way
  /// (<c>\n</c>), and the changes that only differed in those dropped.
  /// </summary>
  private static async Task<IReadOnlyList<TextEdit>> EditsAsync(Document before, Document after, CancellationToken cancellationToken) {
    var old = await before.GetTextAsync(cancellationToken);
    List<TextEdit> edits = [];
    foreach (var change in await after.GetTextChangesAsync(before, cancellationToken)) {
      var text = (change.NewText ?? "").ReplaceLineEndings("\n");
      if (text != old.ToString(change.Span))
        edits.Add(new TextEdit(change.Span.Start, change.Span.Length, text));
    }

    return edits;
  }

  #region Format on type and paste

  private void AttachFormatting() {
    this.Editor.KeyPress += this.OnFormatKeyPress;
    this.Editor.KeyDown += this.OnFormatKeyDown;
    this.Editor.TextChanged += this.OnFormatTextChanged;
  }

  private void DetachFormatting() {
    this.Editor.KeyPress -= this.OnFormatKeyPress;
    this.Editor.KeyDown -= this.OnFormatKeyDown;
    this.Editor.TextChanged -= this.OnFormatTextChanged;
    Interlocked.Exchange(ref _formatCancel, null)?.Cancel();
  }

  // Raised before the editor inserts the character: the change that follows is the one to format.
  internal void OnFormatKeyPress(object? sender, KeyPressEventArgs e) {
    _paste = null;
    _typedFormatChar = this.FormatOnType && e.KeyChar is ';' or '}' ? e.KeyChar : '\0';
  }

  internal void OnFormatKeyDown(object? sender, KeyEventArgs e) {
    _typedFormatChar = '\0';
    var paste = e.KeyCode == Keys.V && e.Control && !e.Alt && !e.Shift || e.KeyCode == Keys.Insert && e.Shift && !e.Control && !e.Alt;
    _paste = this.FormatOnPaste && paste
      ? (this.Editor.SelectionStart, this.Editor.CurrentSnapshot.Length - this.Editor.SelectionLength)
      : null;
  }

  private void OnFormatTextChanged(object? sender, EventArgs e) {
    var snapshot = this.Editor.CurrentSnapshot;
    if (_paste is { } paste) {
      _paste = null;
      var inserted = snapshot.Length - paste.LengthBefore;
      if (inserted > 0)
        this.FormatLater(snapshot, (s, token) => this.FormatEditsAsync(s, new TextSpan(paste.Start, inserted), token));
      return;
    }

    // A completion commit may change the text before the character lands; wait for the change that holds it.
    var caret = this.Editor.SelectionStart;
    if (_typedFormatChar == '\0' || caret == 0 || caret > snapshot.Length || snapshot.GetText(caret - 1, 1)[0] != _typedFormatChar)
      return;

    _typedFormatChar = '\0';
    this.FormatLater(snapshot, (s, token) => this.FormatOnTypeEditsAsync(s, caret - 1, token));
  }

  /// <summary>Formats in the background and applies the edits on the UI thread when the text is still that snapshot's.</summary>
  private void FormatLater(TextSnapshot snapshot, Func<TextSnapshot, CancellationToken, Task<IReadOnlyList<TextEdit>>> edits) {
    var cancel = new CancellationTokenSource();
    Interlocked.Exchange(ref _formatCancel, cancel)?.Cancel();
    this.PendingFormat = Task.Run(async () => {
      var result = await edits(snapshot, cancel.Token);
      if (result.Count == 0 || cancel.IsCancellationRequested)
        return;

      void Apply() {
        if (!cancel.IsCancellationRequested && this.Editor.CurrentSnapshot.Version == snapshot.Version)
          this.ApplyKeepingCaret(result);
      }

      if (this.Editor.IsHandleCreated)
        this.Editor.BeginInvoke(Apply);
      else
        Apply(); // not on screen (tests, a detached editor): nothing else touches it
    }, cancel.Token);
  }

  /// <summary>The last background format, for tests to wait on.</summary>
  internal Task PendingFormat { get; private set; } = Task.CompletedTask;

  #endregion
}
