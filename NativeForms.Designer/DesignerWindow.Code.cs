using Hawkynt.NativeForms.Design;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The code view: the form's two files as <see cref="CodeDocument"/> tabs beside the design surface. F7
/// shows <c>MyForm.cs</c>, Shift+F7 the design; every document has a Design|Code switch. Edits in a code
/// document go into the form's <see cref="DesignHistory"/> (typing runs fold into one step), so undo in
/// either view walks one history over both files, and a change made anywhere else shows in the editors.
/// </summary>
internal sealed partial class DesignerWindow {
  private readonly List<CodeDocument> _codeDocuments = [];
  private readonly Stack<CodeDocumentKind> _closedDocuments = new();
  private readonly SegmentedControl _designSwitch = CodeDocument.CreateSwitch(0);
  private readonly ToolStripStatusLabel _documentInfo = new();
  private bool _syncingEditors;
  private DockContent? _closingPane;
  private bool _resettingSwitches;

  /// <summary>The open code documents, in the order they were opened.</summary>
  public IReadOnlyList<CodeDocument> CodeDocuments => _codeDocuments;

  /// <summary>The Design|Code switch over the design surface.</summary>
  public SegmentedControl DesignSwitch => _designSwitch;

  /// <summary>The status bar's field for the active document's encoding and line breaks (<c>UTF-8 BOM · CRLF</c>).</summary>
  public ToolStripStatusLabel DocumentInfo => _documentInfo;

  /// <summary>Raised when a code document opens, so language services can attach to its editor.</summary>
  public event EventHandler<CodeDocument>? CodeDocumentOpened;

  /// <summary>F7: shows <c>MyForm.cs</c> in the code view, opening it when needed.</summary>
  /// <returns>The document, or <see langword="null"/> when no form is open.</returns>
  public CodeDocument? ViewCode() => this.ShowDocument(CodeDocumentKind.CodeBehind);

  /// <summary>Shift+F7: shows the design surface.</summary>
  public void ViewDesigner() {
    _documentPane.Activate();
    _designSwitch.SelectedIndex = 0;
  }

  /// <summary>Shows <c>MyForm.Designer.cs</c> as text, read-only until its bar's action allows editing.</summary>
  /// <returns>The document, or <see langword="null"/> when no form is open.</returns>
  public CodeDocument? ViewDesignerFile() => this.ShowDocument(CodeDocumentKind.Designer);

  /// <summary>
  /// Opens one of the form's files in the code view and selects a range of it: the navigation the
  /// Errors pane, handler stubs and other tools use.
  /// </summary>
  /// <param name="file">The <c>.Designer.cs</c> or the code-behind of the open form.</param>
  /// <param name="start">Where the selection starts, as an offset in the file's text.</param>
  /// <param name="length">How many characters of the file's text to select.</param>
  /// <returns>The document, or <see langword="null"/> when the file is not one of the open form's.</returns>
  public CodeDocument? ShowCode(string file, int start, int length = 0) {
    ArgumentNullException.ThrowIfNull(file);
    if (this.Session is not { } session)
      return null;

    var full = Path.GetFullPath(file);
    CodeDocumentKind kind;
    if (PathsEqual(full, session.Paths.CodeFile))
      kind = CodeDocumentKind.CodeBehind;
    else if (PathsEqual(full, session.Paths.DesignerFile))
      kind = CodeDocumentKind.Designer;
    else
      return null;

    if (this.ShowDocument(kind) is not { } document)
      return null;

    var text = document.FileText;
    var from = CodeDocument.ToEditorOffset(text, start);
    var to = CodeDocument.ToEditorOffset(text, start + Math.Max(0, length));
    document.Editor.Select(from, to - from);
    document.Editor.ScrollToCaret();
    document.Editor.Focus();
    return document;
  }

  /// <summary>Ctrl+Shift+T: opens the code document closed last again.</summary>
  /// <returns>Whether one was reopened.</returns>
  public bool ReopenClosedDocument() {
    while (_closedDocuments.Count > 0) {
      var kind = _closedDocuments.Pop();
      if (_codeDocuments.All(d => d.Kind != kind))
        return this.ShowDocument(kind) is not null;
    }

    return false;
  }

  /// <summary>The code document of a file, opened (and activated) when needed.</summary>
  private CodeDocument? ShowDocument(CodeDocumentKind kind) {
    if (this.Session is not { } session)
      return null;

    if (this.Culture.Length != 0)
      this.SelectCulture("");

    if (_codeDocuments.FirstOrDefault(d => d.Kind == kind) is not { } document) {
      var path = kind == CodeDocumentKind.CodeBehind ? session.Paths.CodeFile : session.Paths.DesignerFile;
      var text = kind == CodeDocumentKind.CodeBehind ? session.History.CodeBehind ?? string.Empty : session.History.Text;
      document = new CodeDocument(kind, path, CodeDocument.LineEndingOf(text));
      document.Editor.Text = CodeDocument.ToEditor(text);
      this.Hook(document);
      _codeDocuments.Add(document);
      _dock.AddDocument(document.Pane);
      this.CodeDocumentOpened?.Invoke(this, document);
    }

    document.Pane.Activate();
    document.Editor.Focus();
    this.UpdateState();
    return document;
  }

  private void Hook(CodeDocument document) {
    this.HookRename(document);
    var editor = document.Editor;
    editor.TextChanged += (_, _) => this.OnEditorChanged(document);
    editor.KeyDown += (_, e) => this.OnCodeKeyDown(e);
    document.Bar.ActionClicked += (_, _) => document.AllowEditing();
    document.Switch.SelectedIndexChanged += (_, _) => this.OnSwitch(document.Switch);
  }

  /// <summary>A key in a code editor: undo and redo walk the form's one history, so they cover both files and the design.</summary>
  internal void OnCodeKeyDown(KeyEventArgs e) {
    if (!e.Control || e.Alt || (e.KeyCode != Keys.Z && e.KeyCode != Keys.Y))
      return;

    e.Handled = true;
    var redo = e.KeyCode == Keys.Y || e.Shift;

    // An edit of the designer file that does not parse is the newest change: undo drops it first.
    if (!redo && this.BrokenDesignerDocument is { } broken) {
      broken.SetError(null);
      this.SyncEditors();
      this.ShowFindings();
      this.UpdateState();
      return;
    }

    if (redo)
      this.Surface?.Redo();
    else
      this.Surface?.Undo();
  }

  /// <summary>A Design|Code switch was clicked: shows the design, or the code-behind.</summary>
  private void OnSwitch(SegmentedControl control) {
    if (_resettingSwitches)
      return;

    switch (control.SelectedIndex) {
      case 0 when !ReferenceEquals(control, _designSwitch):
        this.ViewDesigner();
        break;
      case 1:
        this.ViewCode();
        break;
      default:
        return;
    }

    // Each switch shows where it is: its own document's view, not the one just switched to.
    _resettingSwitches = true;
    try {
      _designSwitch.SelectedIndex = 0;
      foreach (var document in _codeDocuments)
        document.Switch.SelectedIndex = 1;
    } finally {
      _resettingSwitches = false;
    }
  }

  /// <summary>The user changed a code document: the text goes into the history as one typing step.</summary>
  private void OnEditorChanged(CodeDocument document) {
    if (_syncingEditors || this.Session is not { } session || document.RenameServices is not null && document.Editor.LinkedEditActive)
      return;

    var history = session.History;
    var name = Path.GetFileName(document.FilePath);
    var text = document.FileText;
    _syncingEditors = true;
    try {
      if (document.Kind == CodeDocumentKind.CodeBehind) {
        if (history.CodeBehind is null && text.Length == 0)
          return;

        history.Replace("Edit " + name, history.Text, text, "code:" + name);
        return;
      }

      if (FirstError(text) is { } error) {
        document.SetError(error);
        return;
      }

      try {
        history.Replace("Edit " + name, text, history.CodeBehind, "code:" + name);
        document.SetError(null);
      } catch (ArgumentException e) {
        document.SetError((e.Message, 0, 0));
      }
    } finally {
      _syncingEditors = false;
      this.ScheduleDiagnostics();
      this.ShowFindings();
      this.UpdateState();
    }
  }

  /// <summary>The first error of a <c>.Designer.cs</c> text, or <see langword="null"/> when it parses.</summary>
  private static (string Message, int Start, int Length)? FirstError(string text) {
    var parsed = DesignDocument.Parse(text);
    if (!parsed.HasErrors)
      return null;

    var error = parsed.Diagnostics.First(d => d.IsError);
    var tree = CSharpSyntaxTree.ParseText(text);
    var syntax = tree.GetDiagnostics().FirstOrDefault(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
    if (syntax is null)
      return (error.ToString(), 0, 0);

    var line = syntax.Location.GetLineSpan().StartLinePosition.Line + 1;
    var message = $"Line {line}: {syntax.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}";
    return (message, syntax.Location.SourceSpan.Start, syntax.Location.SourceSpan.Length);
  }

  /// <summary>The history changed (an edit, an undo, a reload): editors that show something else follow it.</summary>
  private void SyncEditors() {
    if (_syncingEditors || this.Session is not { } session)
      return;

    _syncingEditors = true;
    try {
      foreach (var document in _codeDocuments) {
        // A designer file that does not parse keeps what the user typed until it does.
        if (document.Error is not null)
          continue;

        var text = document.Kind == CodeDocumentKind.CodeBehind ? session.History.CodeBehind ?? string.Empty : session.History.Text;
        SetKeepingCaret(document.Editor, CodeDocument.ToEditor(text));
      }
    } finally {
      _syncingEditors = false;
      this.ScheduleDiagnostics();
    }
  }

  /// <summary>Replaces an editor's text and puts the caret at the end of what changed, as an undo would.</summary>
  private static void SetKeepingCaret(CodeTextBox editor, string text) {
    var old = editor.Text;
    if (string.Equals(old, text, StringComparison.Ordinal))
      return;

    var prefix = 0;
    var max = Math.Min(old.Length, text.Length);
    while (prefix < max && old[prefix] == text[prefix])
      ++prefix;

    var suffix = 0;
    while (suffix < max - prefix && old[^(suffix + 1)] == text[^(suffix + 1)])
      ++suffix;

    editor.Text = text;
    editor.Select(text.Length - suffix, 0);
    editor.ScrollToCaret();
  }

  /// <summary>A new session: documents of the same files follow its text, others close.</summary>
  private void RebindCodeDocuments(DesignerSession session) {
    foreach (var document in _codeDocuments.ToArray()) {
      document.EndRename();
      var path = document.Kind == CodeDocumentKind.CodeBehind ? session.Paths.CodeFile : session.Paths.DesignerFile;
      if (!PathsEqual(path, document.FilePath)) {
        _codeDocuments.Remove(document);
        _closingPane = document.Pane;
        try {
          _dock.Close(document.Pane);
        } finally {
          _closingPane = null;
        }

        continue;
      }

      document.SetError(null);
    }

    _closedDocuments.Clear();
    session.History.Changed += (_, _) => {
      if (ReferenceEquals(this.Session, session))
        this.SyncEditors();
    };
    this.SyncEditors();
  }

  /// <summary>A code document's tab closed: forget it, and remember it for <see cref="ReopenClosedDocument"/>.</summary>
  private bool CloseCodeDocument(DockContent pane) {
    if (_codeDocuments.FirstOrDefault(d => ReferenceEquals(d.Pane, pane)) is not { } document)
      return false;

    document.EndRename();
    _codeDocuments.Remove(document);
    _closedDocuments.Push(document.Kind);
    this.ScheduleDiagnostics();
    if (document.Error is not null)
      _status.Text = $"{Path.GetFileName(document.FilePath)} was closed with an edit that did not parse; the design keeps the last version that did.";

    this.ShowFindings();
    this.UpdateState();
    return true;
  }

  /// <summary>Where the caret goes in a new or shown handler: at the start of the first line inside its body.</summary>
  /// <returns>The offset in the code-behind text, or -1 when the handler is not there.</returns>
  public static int HandlerBodyOffset(string code, string handler) {
    ArgumentNullException.ThrowIfNull(code);
    ArgumentNullException.ThrowIfNull(handler);
    var method = CSharpSyntaxTree.ParseText(code).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
      .FirstOrDefault(m => m.Identifier.ValueText == handler);
    if (method?.Body is not { } body)
      return method?.SpanStart ?? -1;

    var open = body.OpenBraceToken.Span.End;
    var close = body.CloseBraceToken.SpanStart;
    var lineStart = code.IndexOf('\n', open);
    if (lineStart < 0 || lineStart + 1 >= close)
      return open;

    var position = lineStart + 1;
    while (position < close && code[position] is ' ' or '\t')
      ++position;

    // An empty body ("{", "}" on the next line): the caret goes inside, one indent deeper than the brace.
    return position >= close ? open : position;
  }

  /// <summary>Shows a handler in the code view with the caret inside its body.</summary>
  private void ShowHandlerCode(string handler) {
    if (this.Session is not { } session || session.History.CodeBehind is not { } code)
      return;

    var offset = HandlerBodyOffset(code, handler);
    if (offset >= 0)
      this.ShowCode(session.Paths.CodeFile, offset);
  }

  /// <summary>The active document's encoding and line breaks for the status bar.</summary>
  private void ShowDocumentInfo() {
    if (this.Session is not { } session) {
      _documentInfo.Text = string.Empty;
      return;
    }

    var code = _codeDocuments.FirstOrDefault(d => ReferenceEquals(d.Pane, _dock.ActiveContent));
    var codeBehind = code?.Kind == CodeDocumentKind.CodeBehind;
    var encoding = codeBehind ? session.CodeEncoding : session.DesignerEncoding;
    var text = codeBehind ? session.History.CodeBehind : session.History.Text;
    _documentInfo.Text = $"{EncodingName(encoding)} · {(CodeDocument.LineEndingOf(text) == "\r\n" ? "CRLF" : "LF")}";
  }

  private static string EncodingName(TextFileEncoding encoding) => encoding switch {
    TextFileEncoding.Utf8Bom => "UTF-8 BOM",
    TextFileEncoding.Utf16LittleEndian => "UTF-16 LE",
    TextFileEncoding.Utf16BigEndian => "UTF-16 BE",
    _ => "UTF-8",
  };

  /// <summary>Dirty markers on the tabs: the design and each code document.</summary>
  private void ShowDocumentTitles() {
    if (this.Session is not { } session)
      return;

    var designerPending = _codeDocuments.Any(d => d.Kind == CodeDocumentKind.Designer && d.Error is not null);
    _documentPane.Title = Path.GetFileName(session.Paths.CodeFile) + " [Design]" + (session.IsDesignerDirty || designerPending ? " *" : "");
    foreach (var document in _codeDocuments) {
      var dirty = document.Kind == CodeDocumentKind.CodeBehind ? session.IsCodeDirty : session.IsDesignerDirty || document.Error is not null;
      document.Pane.Title = Path.GetFileName(document.FilePath) + (dirty ? " *" : "");
    }
  }

  /// <summary>The designer file's parse error, when an edit in the code view left it unparsable.</summary>
  private CodeDocument? BrokenDesignerDocument => _codeDocuments.FirstOrDefault(d => d.Kind == CodeDocumentKind.Designer && d.Error is not null);

  private static bool PathsEqual(string a, string b)
    => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
