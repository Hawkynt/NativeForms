using Hawkynt.NativeForms.Text;
using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The C# language services of one code document in the designer: a <see cref="CodeTextBox"/> wired to a
/// <see cref="DesignWorkspace"/>, so the editor's providers are answered by Roslyn for that file.
/// </summary>
/// <remarks>
/// The editor's text is pushed into the workspace as unsaved text whenever a provider needs a newer version than
/// the workspace has (the editor joins lines with <c>\n</c>, and offsets are the editor's). Providers run on pool
/// threads and hand their results back through the editor's own asynchronous plumbing, which drops results for an
/// outdated version. <see cref="Dispose"/> unhooks the providers and leaves the workspace's text as it is.
/// </remarks>
/// <example>
/// <code>
/// using var workspace = await DesignWorkspace.LoadAsync("App/App.csproj");
/// var editor = new CodeTextBox { Text = File.ReadAllText("App/MyForm.cs") };
/// using var services = DesignCodeServices.Attach(editor, workspace, "App/MyForm.cs");
/// </code>
/// </example>
public sealed partial class DesignCodeServices : IDisposable {
  private readonly object _gate = new();
  private int _pushedVersion = -1;
  private bool _disposed;

  private DesignCodeServices(CodeTextBox editor, DesignWorkspace workspace, string filePath, CSharpColorScheme scheme) {
    this.Editor = editor;
    this.Workspace = workspace;
    this.FilePath = filePath;
    _scheme = scheme;
    _lexer = new CSharpLexicalTokenizer(scheme);
  }

  /// <summary>The editor the services answer.</summary>
  public CodeTextBox Editor { get; }

  /// <summary>The workspace the file belongs to.</summary>
  public DesignWorkspace Workspace { get; }

  /// <summary>The file, as a full path.</summary>
  public string FilePath { get; }

  /// <summary>Wires an editor to the workspace's services for one file.</summary>
  /// <param name="editor">The editor holding the file's text.</param>
  /// <param name="workspace">The workspace of the file's project.</param>
  /// <param name="filePath">The file.</param>
  /// <param name="scheme">The highlighting colours; <see langword="null"/> picks the palette for the editor's background.</param>
  /// <returns>The services; dispose them to unhook the editor.</returns>
  public static DesignCodeServices Attach(CodeTextBox editor, DesignWorkspace workspace, string filePath, CSharpColorScheme? scheme = null) {
    ArgumentNullException.ThrowIfNull(editor);
    ArgumentNullException.ThrowIfNull(workspace);
    ArgumentException.ThrowIfNullOrEmpty(filePath);
    var services = new DesignCodeServices(editor, workspace, Path.GetFullPath(filePath), scheme ?? CSharpColorScheme.For(editor.BackColor));
    services.AttachHighlighting();
    services.AttachCompletion();
    services.AttachFormatting();
    services.AttachSignatureHelp();
    services.AttachQuickInfo();
    services.AttachRename();
    return services;
  }

  /// <summary>Unhooks the editor's providers.</summary>
  public void Dispose() {
    lock (_gate) {
      if (_disposed)
        return;

      _disposed = true;
    }

    this.DetachRename();
    if (_hostedRename)
      return;

    this.DetachHighlighting();
    this.DetachCompletion();
    this.DetachFormatting();
    this.DetachSignatureHelp();
    this.DetachQuickInfo();
  }

  /// <summary>
  /// The file's document at a snapshot's version: the snapshot's text is pushed into the workspace first when the
  /// workspace holds an older one.
  /// </summary>
  internal Document? DocumentAt(TextSnapshot snapshot) {
    lock (_gate) {
      if (snapshot.Version > _pushedVersion || this.Workspace.FindDocument(this.FilePath) is null) {
        this.Workspace.UpdateText(this.FilePath, snapshot.GetText());
        _pushedVersion = snapshot.Version;
      }
    }

    return this.Workspace.FindDocument(this.FilePath);
  }
}
