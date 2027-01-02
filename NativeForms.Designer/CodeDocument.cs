using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>Which file of the open form a <see cref="CodeDocument"/> shows.</summary>
internal enum CodeDocumentKind {
  /// <summary><c>MyForm.cs</c>, the code-behind: editable.</summary>
  CodeBehind,

  /// <summary><c>MyForm.Designer.cs</c>: read-only until the warning bar's action allows editing.</summary>
  Designer,
}

/// <summary>
/// One file of the open form as a tab in the document well: a header with the Design|Code switch, an
/// information bar (the read-only notice of the designer file, or the parse error that keeps the last good
/// design) and a <see cref="CodeTextBox"/> with line numbers and C# colouring. The window keeps its text
/// and the form's <see cref="DesignHistory"/> in step, so undo covers both views.
/// </summary>
internal sealed class CodeDocument {
  /// <summary>The height of the header strip that holds the Design|Code switch.</summary>
  public const int HeaderHeight = 32;

  /// <summary>The height of the information bar while it shows.</summary>
  public const int BarHeight = 52;

  internal CodeDocument(CodeDocumentKind kind, string filePath, string lineEnding) {
    this.Kind = kind;
    this.FilePath = filePath;
    this.LineEnding = lineEnding;
    this.Pane = new(Path.GetFileName(filePath)) { AllowClose = true, ImageKey = kind == CodeDocumentKind.CodeBehind ? "Code" : "CodeFile" };
    this.Switch = CreateSwitch(1);
    this.Editor = new() { Dock = DockStyle.Fill, ReadOnly = kind == CodeDocumentKind.Designer };
    this.Editor.StatefulTokenizer = new CSharpLexicalTokenizer(CSharpColorScheme.For(this.Editor.BackColor)).Tokenize;
    this.Bar = new() { Dock = DockStyle.Top, Height = BarHeight, ShowCloseButton = false };
    var header = new Panel { Dock = DockStyle.Top, Height = HeaderHeight };
    this.Switch.Location = new(6, 4);
    header.Controls.Add(this.Switch);
    this.Pane.Controls.Add(this.Editor);
    this.Pane.Controls.Add(this.Bar);
    this.Pane.Controls.Add(header);
    this.ShowNotice();
  }

  /// <summary>Which file it shows.</summary>
  public CodeDocumentKind Kind { get; }

  /// <summary>The file, as a full path.</summary>
  public string FilePath { get; internal set; }

  internal DesignCodeServices? RenameServices { get; set; }

  internal void EndRename() {
    if (this.RenameServices is not { } services)
      return;

    this.Editor.CancelLinkedEdit();
    this.RenameServices = null;
    services.Dispose();
    services.Workspace.Dispose();
  }

  /// <summary>The file's line break (<c>\r\n</c> or <c>\n</c>); the editor works in <c>\n</c> and a save writes this.</summary>
  public string LineEnding { get; }

  /// <summary>The tab in the document well.</summary>
  public DockContent Pane { get; }

  /// <summary>The editor.</summary>
  public CodeTextBox Editor { get; }

  /// <summary>The bar over the editor: the designer file's read-only notice, or its parse error.</summary>
  public InfoBar Bar { get; }

  /// <summary>The Design|Code switch in the header.</summary>
  public SegmentedControl Switch { get; }

  /// <summary>
  /// The first error of an edited <c>.Designer.cs</c> text that does not parse, with its offset in the
  /// file; <see langword="null"/> while the text parses. As long as there is one, the design shows the last
  /// text that parsed and the design cannot be saved.
  /// </summary>
  public (string Message, int Start, int Length)? Error { get; private set; }

  /// <summary>The file's text as the editor holds it, in the file's line breaks.</summary>
  public string FileText => ToFile(this.Editor.Text, this.LineEnding);

  /// <summary>The Design|Code switch: Design is segment 0, Code segment 1.</summary>
  public static SegmentedControl CreateSwitch(int selected) {
    var control = new SegmentedControl { Size = new(160, 24), AccessibleName = "View" };
    control.SetSegments("Design", "Code");
    control.SelectedIndex = selected;
    return control;
  }

  /// <summary>Sets or clears the parse error and shows it in the bar.</summary>
  public void SetError((string Message, int Start, int Length)? error) {
    this.Error = error;
    this.ShowNotice();
  }

  /// <summary>Allows editing the designer file, as the bar's action does.</summary>
  public void AllowEditing() {
    this.Editor.ReadOnly = false;
    this.ShowNotice();
  }

  private void ShowNotice() {
    var bar = this.Bar;
    var show = true;
    if (this.Error is { } error) {
      bar.Severity = InfoBarSeverity.Error;
      bar.Title = error.Message;
      bar.Message = "The design keeps the last version that parsed; saving waits for a fix.";
      bar.ActionText = string.Empty;
    } else if (this.Kind == CodeDocumentKind.Designer && this.Editor.ReadOnly) {
      bar.Severity = InfoBarSeverity.Warning;
      bar.Title = "Written by the designer";
      bar.Message = "The surface rewrites it on every change.";
      bar.ActionText = "Edit anyway";
    } else
      show = false;

    // The dock layout keeps a hidden child's room, so a hidden bar also gives up its height.
    bar.Visible = show;
    bar.Height = show ? BarHeight : 0;
  }

  /// <summary>A file text as the editor holds it: every line break as <c>\n</c>.</summary>
  public static string ToEditor(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

  /// <summary>An editor text in a file's line breaks.</summary>
  public static string ToFile(string editorText, string lineEnding)
    => lineEnding == "\n" ? editorText : editorText.Replace("\n", lineEnding, StringComparison.Ordinal);

  /// <summary>The line break a file text uses: <c>\r\n</c> when it has any, else <c>\n</c>.</summary>
  public static string LineEndingOf(string? text) => text?.Contains("\r\n", StringComparison.Ordinal) == true ? "\r\n" : "\n";

  /// <summary>A file offset as an editor offset: each <c>\r\n</c> before it counts as one character.</summary>
  public static int ToEditorOffset(string fileText, int offset) {
    offset = Math.Clamp(offset, 0, fileText.Length);
    var pairs = 0;
    for (var i = 0; i < offset - 1; ++i)
      if (fileText[i] == '\r' && fileText[i + 1] == '\n')
        ++pairs;

    return offset - pairs;
  }
}
