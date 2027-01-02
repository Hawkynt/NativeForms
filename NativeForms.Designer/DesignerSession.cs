using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// One open form: its two files, the <see cref="DesignHistory"/> that edits them, and what was last read
/// from or written to disk. It knows whether there is anything to save, saves only what changed, and
/// notices when another program changed either file.
/// </summary>
internal sealed class DesignerSession {
  private readonly TextFileEncoding _encoding;
  private readonly TextFileEncoding _codeEncoding;
  private string _savedText;
  private string? _savedCode;
  private Stamp _designerStamp;
  private Stamp _codeStamp;
  private DesignerCommands? _commands;
  private ResourceTable? _resources;
  private bool _resourcesDirty;
  internal bool HasTranslationEdits => _resourcesDirty;

  public ResourceTable FormResources {
    get {
      if (_resources is null) {
        _resources = ResourceTable.Load(DesignLocalization.ResourcePathOf(this.Paths.DesignerFile));
        _resources.Changed += (_, _) => {
          _resourcesDirty = _resources.IsDirty;
          this.StateChanged?.Invoke(this, EventArgs.Empty);
        };
      }
      return _resources;
    }
  }

  private DesignerSession(DesignerPaths paths, DesignHistory history, TextFileEncoding encoding, TextFileEncoding codeEncoding, string? code) {
    this.Paths = paths;
    this.History = history;
    _encoding = encoding;
    _codeEncoding = codeEncoding;
    _savedText = history.Text;
    _savedCode = code;
    _designerStamp = Stamp.Of(paths.DesignerFile);
    _codeStamp = Stamp.Of(paths.CodeFile);
    history.Changed += (_, _) => this.StateChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>The files.</summary>
  public DesignerPaths Paths { get; private set; }

  internal (string Designer, string? Code) SavedTexts => (_savedText, _savedCode);

  internal void AcceptRename(DesignerPaths paths, string designer, string? code) {
    _resources = null;
    this.Paths = paths;
    _savedText = designer;
    _savedCode = code;
    this.Commands.DesignerFileName = Path.GetFileName(paths.DesignerFile);
    this.Commands.CodeFileName = Path.GetFileName(paths.CodeFile);
    this.AcknowledgeExternalChanges();
  }

  /// <summary>The edits; its text is what a save writes.</summary>
  public DesignHistory History { get; }

  /// <summary>
  /// The command layer save runs its relocation through: the surface's once the window shows the
  /// session, a toolkit-catalog one before.
  /// </summary>
  public DesignerCommands Commands {
    get => _commands ??= new DesignerCommands(this.History, ToolkitCatalog.Catalog) {
      DesignerFileName = Path.GetFileName(this.Paths.DesignerFile),
      CodeFileName = Path.GetFileName(this.Paths.CodeFile),
    };
    set {
      ArgumentNullException.ThrowIfNull(value);
      value.DesignerFileName = Path.GetFileName(this.Paths.DesignerFile);
      value.CodeFileName = Path.GetFileName(this.Paths.CodeFile);
      _commands = value;
    }
  }

  /// <summary>The designed type's name, as the title shows it (<c>MyForm.Designer.cs</c>).</summary>
  public string DisplayName => Path.GetFileName(this.Paths.DesignerFile);

  /// <summary>Whether either file differs from what is on disk as far as the designer knows.</summary>
  public bool IsDirty => _resourcesDirty || !string.Equals(this.History.Text, _savedText, StringComparison.Ordinal)
    || !string.Equals(this.History.CodeBehind, _savedCode, StringComparison.Ordinal);

  /// <summary>Whether the <c>.Designer.cs</c> differs from what is on disk as far as the designer knows.</summary>
  public bool IsDesignerDirty => !string.Equals(this.History.Text, _savedText, StringComparison.Ordinal);

  /// <summary>Whether <c>MyForm.cs</c> differs from what is on disk as far as the designer knows.</summary>
  public bool IsCodeDirty => !string.Equals(this.History.CodeBehind, _savedCode, StringComparison.Ordinal);

  /// <summary>How the <c>.Designer.cs</c> is encoded; a save keeps it.</summary>
  public TextFileEncoding DesignerEncoding => _encoding;

  /// <summary>How <c>MyForm.cs</c> is encoded (the <c>.Designer.cs</c>'s encoding when it does not exist yet); a save keeps it.</summary>
  public TextFileEncoding CodeEncoding => _codeEncoding;

  /// <summary>Raised when an edit, an undo, a redo or a save may have changed <see cref="IsDirty"/>.</summary>
  public event EventHandler? StateChanged;

  /// <summary>Opens a form from either of its files.</summary>
  /// <param name="file">The <c>.Designer.cs</c> or the <c>.cs</c>.</param>
  /// <param name="project">The project from the command line, or <see langword="null"/>.</param>
  /// <exception cref="DesignerException">A file is missing, unreadable, or the <c>.Designer.cs</c> has errors.</exception>
  public static DesignerSession Open(string file, string? project = null) => Open(DesignerPaths.Resolve(file, project));

  /// <summary>Opens a form from resolved paths.</summary>
  /// <exception cref="DesignerException">A file is unreadable or the <c>.Designer.cs</c> has errors.</exception>
  public static DesignerSession Open(DesignerPaths paths) {
    ArgumentNullException.ThrowIfNull(paths);
    var (text, encoding) = TextFile.Read(paths.DesignerFile);
    string? code = null;
    var codeEncoding = encoding;
    if (File.Exists(paths.CodeFile))
      (code, codeEncoding) = TextFile.Read(paths.CodeFile);

    var constants = DesignConstants.Of(paths.DesignerFile, paths.Project);
    var document = DesignDocument.Parse(text, constants: constants);
    // A form derived from another of the project's forms shows the base's controls (visual inheritance).
    var baseDesign = document.HasErrors ? null : DesignInheritance.FindBase(paths.DesignerFile, code, paths.Project, constants);
    if (!document.HasErrors && (baseDesign is not null || CodeBehind.RootType(code, document.Header) is { } rootType && rootType != document.RootType))
      document = DesignDocument.Parse(text, rootType: CodeBehind.RootType(code, document.Header), baseDesign: baseDesign, constants: constants);

    if (document.HasErrors) {
      var errors = document.Diagnostics.Where(d => d.IsError).Take(5).Select(d => $"  {d}");
      throw new DesignerException($"'{Path.GetFileName(paths.DesignerFile)}' cannot be designed until these errors are fixed:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
    }

    return new(paths, new DesignHistory(document, codeBehind: code), encoding, codeEncoding, code);
  }

  /// <summary>
  /// Writes the files that changed since they were read or last saved: the <c>.Designer.cs</c>, and
  /// <c>MyForm.cs</c> when a handler stub, a rename or a move changed it (it is created when it did not
  /// exist). First, what is not UI initialization moves from the <c>.Designer.cs</c> to <c>MyForm.cs</c>
  /// (the <c>code.relocate</c> command, <see cref="DesignHistory.Relocate"/>), as one undo step. Each file
  /// keeps its byte-order mark and line endings, and each write is atomic.
  /// </summary>
  /// <returns>The report of what moved; <see cref="DesignRelocationResult.HasMoves"/> is false when nothing did.</returns>
  /// <exception cref="DesignerException">A file cannot be written; what was written before stays saved.</exception>
  public DesignRelocationResult Save() {
    var relocation = this.Relocate();
    var text = this.History.Text;
    if (!string.Equals(text, _savedText, StringComparison.Ordinal)) {
      TextFile.Write(this.Paths.DesignerFile, text, _encoding);
      _savedText = text;
      _designerStamp = Stamp.Of(this.Paths.DesignerFile);
    }

    var code = this.History.CodeBehind;
    if (code is not null && !string.Equals(code, _savedCode, StringComparison.Ordinal)) {
      TextFile.Write(this.Paths.CodeFile, code, _codeEncoding);
      _savedCode = code;
      _codeStamp = Stamp.Of(this.Paths.CodeFile);
    }

    this.SaveCultureResources();
    this.StateChanged?.Invoke(this, EventArgs.Empty);
    return relocation;
  }

  /// <summary>
  /// Brings a localizable form's <c>.resx</c> files in line with the code (#231): the <c>Localizable</c>
  /// row follows the <c>ApplyCultureResources</c> call, and rows of deleted components go.
  /// </summary>
  private void SaveCultureResources() {
    var resources = DesignLocalization.ResourcePathOf(this.Paths.DesignerFile);
    if (!this.History.Document.AppliesCultureResources && !File.Exists(resources))
      return;

    try {
      var localization = DesignLocalization.Over(this.History.Document, this.FormResources);
      localization.Synchronize();
      this.FormResources.CheckBeforeSave();
      localization.Save();
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
      throw new DesignerException($"{Path.GetFileName(resources)} could not be updated: {e.Message}", e);
    }
  }

  /// <summary>
  /// Writes the form under a new name, as File &gt; Save As does: both halves go next to the given file
  /// (<c>NewName.Designer.cs</c> and <c>NewName.cs</c>), and the type is renamed in both
  /// (<see cref="CodeBehind.RenameType"/>). The old files stay as they are on disk; the returned session
  /// edits the new ones. The same name as now is a plain <see cref="Save"/>.
  /// </summary>
  /// <param name="file">Either half of the new name (<c>Other.cs</c> or <c>Other.Designer.cs</c>).</param>
  /// <returns>The session over the new files.</returns>
  /// <exception cref="DesignerException">The name is no type name, a target file exists, or a write failed.</exception>
  public DesignerSession SaveAs(string file) {
    ArgumentException.ThrowIfNullOrEmpty(file);
    var full = Path.GetFullPath(file);
    var folder = Path.GetDirectoryName(full)!;
    var fileName = Path.GetFileName(full);
    var name = fileName.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase) ? fileName[..^".Designer.cs".Length]
      : fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? fileName[..^3]
      : fileName;
    if (!FormFiles.IsTypeName(name))
      throw new DesignerException($"'{name}' is not a valid type name.");

    var designerPath = Path.Combine(folder, name + ".Designer.cs");
    var codePath = Path.Combine(folder, name + ".cs");
    if (string.Equals(designerPath, this.Paths.DesignerFile, StringComparison.Ordinal)) {
      this.Save();
      return this;
    }

    foreach (var path in new[] { designerPath, codePath })
      if (File.Exists(path))
        throw new DesignerException($"'{path}' already exists. Choose another name.");

    this.Relocate();
    var header = this.History.Document.Header;
    var designer = CodeBehind.RenameType(this.History.Text, header, name, designerExtras: true);
    var code = this.History.CodeBehind is { } existing ? CodeBehind.RenameType(existing, header, name) : null;

    var files = new Dictionary<string, byte[]> { [designerPath] = TextFile.Encode(designer, _encoding) };
    if (code is not null)
      files.Add(codePath, TextFile.Encode(code, _codeEncoding));
    try {
      if (this.History.Document.AppliesCultureResources || File.Exists(DesignLocalization.ResourcePathOf(this.Paths.DesignerFile))) {
        var resources = this.FormResources;
        var target = new ResxCultureSet(folder, name, null, new Dictionary<string, string>());
        files.Add(target.PathOf(null), resources.Neutral.ToBytes());
        foreach (var culture in resources.Cultures)
          files.Add(target.PathOf(culture), resources.Document(culture)!.ToBytes());
      }
      TextFile.CreateCopies(files);
    } catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException) {
      throw new DesignerException($"Could not save a copy of the form. {error.Message}", error);
    }
    return Open(new DesignerPaths(designerPath, codePath, this.Paths.Project));
  }

  private DesignRelocationResult Relocate() => (DesignRelocationResult)this.Commands.Execute("code.relocate").Value!;

  /// <summary>
  /// Whether another program changed either file since the designer read or wrote it. A touch that
  /// leaves the text as it was, and a deleted file, count as no change.
  /// </summary>
  public bool HasExternalChanges() {
    var designer = Stamp.Of(this.Paths.DesignerFile);
    var code = Stamp.Of(this.Paths.CodeFile);
    if (designer == _designerStamp && code == _codeStamp)
      return false;

    var changed = designer != _designerStamp && designer.Exists && ReadOrNull(this.Paths.DesignerFile) is { } text && text != _savedText
      || code != _codeStamp && code.Exists && ReadOrNull(this.Paths.CodeFile) is { } codeText && codeText != _savedCode;
    if (!changed)
      this.AcknowledgeExternalChanges();

    return changed;
  }

  /// <summary>
  /// Combines the changes another program made to the files with the designer's unsaved ones: a three-way
  /// merge per file of the last loaded or saved text (base), the designer's text (ours) and the file on disk
  /// (theirs). A clean merge becomes one undo step and the disk's text the new saved state, so the session
  /// stays dirty with only the designer's own changes. With a conflict, or a merged <c>.Designer.cs</c> that
  /// no longer reads, nothing changes.
  /// </summary>
  /// <returns>The conflicts per file name; empty when the merge was applied.</returns>
  public IReadOnlyList<(string File, MergeConflict Conflict)> MergeExternalChanges() {
    var diskDesigner = ReadOrNull(this.Paths.DesignerFile) ?? _savedText;
    var diskCode = File.Exists(this.Paths.CodeFile) ? ReadOrNull(this.Paths.CodeFile) ?? _savedCode : _savedCode;

    var designer = ThreeWayMerge.Merge(_savedText, this.History.Text, diskDesigner);
    var code = ThreeWayMerge.Merge(_savedCode ?? "", this.History.CodeBehind ?? "", diskCode ?? "");
    List<(string, MergeConflict)> conflicts = [
      .. designer.Conflicts.Select(c => (Path.GetFileName(this.Paths.DesignerFile), c)),
      .. code.Conflicts.Select(c => (Path.GetFileName(this.Paths.CodeFile), c)),
    ];
    if (conflicts.Count > 0)
      return conflicts;

    var mergedCode = code.Text!.Length == 0 && this.History.CodeBehind is null && diskCode is null ? null : code.Text;
    try {
      this.History.Replace("Merge external changes", designer.Text!, mergedCode);
    } catch (ArgumentException e) {
      return [(Path.GetFileName(this.Paths.DesignerFile), new MergeConflict(1, [], 1, [], 1, [e.Message]))];
    }

    _savedText = diskDesigner;
    _savedCode = diskCode;
    this.AcknowledgeExternalChanges();
    this.StateChanged?.Invoke(this, EventArgs.Empty);
    return [];
  }

  /// <summary>Accepts the files as they are on disk now without reading them: the user keeps the designer's version, which the next save writes.</summary>
  public void AcknowledgeExternalChanges() {
    _designerStamp = Stamp.Of(this.Paths.DesignerFile);
    _codeStamp = Stamp.Of(this.Paths.CodeFile);
  }

  /// <summary>Reads both files again into a new session; this one is left as it was.</summary>
  /// <exception cref="DesignerException">The files cannot be read or now have errors.</exception>
  public DesignerSession Reload() => Open(this.Paths);

  private static string? ReadOrNull(string path) {
    try {
      return TextFile.Read(path).Text;
    } catch (DesignerException) {
      return null;
    }
  }

  /// <summary>What identifies a file's version cheaply: whether it exists, its size and its last write time.</summary>
  private readonly record struct Stamp(bool Exists, long Length, DateTime LastWrite) {
    public static Stamp Of(string path) {
      var info = new FileInfo(path);
      return info.Exists ? new(true, info.Length, info.LastWriteTimeUtc) : default;
    }
  }
}
