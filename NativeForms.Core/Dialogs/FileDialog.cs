using System.ComponentModel;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// Shared options of the native open/save dialogs: the file name, the type filter in WinForms
/// syntax, the start directory, the caption, and the checks run on what the user confirms.
/// </summary>
/// <remarks>
/// <para>
/// The options follow <c>System.Windows.Forms.FileDialog</c> with the same defaults. Presentation
/// options go to the platform's dialog where it has them (<c>docs/backends.md</c> lists which). The
/// checks — <see cref="AddExtension"/>, <see cref="CheckFileExists"/>, <see cref="CheckPathExists"/>,
/// <see cref="ValidateNames"/>, <see cref="DereferenceLinks"/>, the save dialog's prompts and the
/// <see cref="FileOk"/> veto — are the toolkit's own wherever the platform dialog does not perform
/// them, in the order Windows Forms runs them. A failed check keeps the dialog open on platforms that
/// let a confirmed dialog be refused, and reopens it on the same name and folder everywhere else.
/// </para>
/// <para>
/// As in Windows Forms, switching <see cref="ValidateNames"/> off skips every check but
/// <see cref="FileOk"/>.
/// </para>
/// </remarks>
public abstract class FileDialog : CommonDialog {
  private const FileDialogFlags _Defaults = FileDialogFlags.AddExtension | FileDialogFlags.CheckPathExists
      | FileDialogFlags.ValidateNames | FileDialogFlags.DereferenceLinks | FileDialogFlags.AddToRecent
      | FileDialogFlags.ShowPinnedPlaces | FileDialogFlags.AutoUpgrade;

  private FileDialogFlags _flags = _Defaults;
  private string[]? _fileNames;
  private FileDialogCustomPlacesCollection? _customPlaces;

  /// <inheritdoc cref="CommonDialog()"/>
  private protected FileDialog() { }

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  private protected FileDialog(IPlatformBackend backend) : base(backend) { }

  /// <summary>The selected file's absolute path after OK; pre-fills the dialog's name box before.</summary>
  public string FileName {
    get => field;
    set {
      field = value ?? string.Empty;
      _fileNames = null;
    }
  } = string.Empty;

  /// <summary>
  /// Every selected absolute path after OK — one element unless <see cref="OpenFileDialog.Multiselect"/>; before, the
  /// <see cref="FileName"/> set, or none. A copy: changing it changes nothing.
  /// </summary>
  public string[] FileNames => _fileNames is { } names ? (string[])names.Clone() : this.FileName.Length > 0 ? [this.FileName] : [];

  /// <summary>
  /// The identity the platform keeps the dialog's state under (its last folder, size and view), so dialogs with
  /// different GUIDs remember their own: <c>IFileDialog::SetClientGuid</c> on Win32's current dialog. GTK, Cocoa and
  /// Win32's legacy dialog keep no such state and ignore it. <see langword="null"/> (the default) shares the
  /// application's.
  /// </summary>
  [DesignerBrowsable(false)]
  public Guid? ClientGuid { get; set; }

  /// <summary>
  /// The places the dialog adds to its navigation pane: folder paths or Windows known folders (see
  /// <see cref="FileDialogCustomPlace"/>, which lists what each platform shows).
  /// </summary>
  public FileDialogCustomPlacesCollection CustomPlaces => _customPlaces ??= [];

  /// <summary>
  /// The type filter in WinForms syntax — display texts and glob patterns alternating around
  /// <c>'|'</c>, for example <c>"Text files|*.txt|All files|*.*"</c>. Empty shows every file.
  /// </summary>
  /// <exception cref="ArgumentException">The value has an odd number of <c>'|'</c>-separated segments.</exception>
  public string Filter {
    get => field;
    set {
      value ??= string.Empty;
      ParseFilter(value);
      field = value;
    }
  } = string.Empty;

  /// <summary>The 1-based index of the initially selected <see cref="Filter"/> entry, as in WinForms.</summary>
  public int FilterIndex { get; set; } = 1;

  /// <summary>The directory the dialog starts in; empty picks the platform default.</summary>
  public string InitialDirectory {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The title-bar caption; empty picks the platform default.</summary>
  public string Title {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>
  /// The extension, without its dot, given to a name typed without one when the current filter entry
  /// offers none (a leading dot is dropped). Empty adds none.
  /// </summary>
  public string DefaultExt {
    get => field;
    set => field = value is null ? string.Empty : value.StartsWith('.') ? value[1..] : value;
  } = string.Empty;

  /// <summary>Whether a name typed without an extension gets the current filter's (or <see cref="DefaultExt"/>). Default <see langword="true"/>.</summary>
  public bool AddExtension {
    get => this.Get(FileDialogFlags.AddExtension);
    set => this.Set(FileDialogFlags.AddExtension, value);
  }

  /// <summary>Whether a name that does not exist is refused with a warning. Default <see langword="false"/> (<see langword="true"/> for <see cref="OpenFileDialog"/>).</summary>
  public virtual bool CheckFileExists {
    get => this.Get(FileDialogFlags.CheckFileExists);
    set => this.Set(FileDialogFlags.CheckFileExists, value);
  }

  /// <summary>Whether a name whose folder does not exist is refused with a warning. Default <see langword="true"/>.</summary>
  public bool CheckPathExists {
    get => this.Get(FileDialogFlags.CheckPathExists);
    set => this.Set(FileDialogFlags.CheckPathExists, value);
  }

  /// <summary>Whether a chosen shortcut or symbolic link answers with its target. Default <see langword="true"/>.</summary>
  public bool DereferenceLinks {
    get => this.Get(FileDialogFlags.DereferenceLinks);
    set => this.Set(FileDialogFlags.DereferenceLinks, value);
  }

  /// <summary>Whether names are checked for characters a path cannot hold; off skips every check but <see cref="FileOk"/>. Default <see langword="true"/>.</summary>
  public bool ValidateNames {
    get => this.Get(FileDialogFlags.ValidateNames);
    set => this.Set(FileDialogFlags.ValidateNames, value);
  }

  /// <summary>Whether the chosen file is added to the platform's recent documents. Default <see langword="true"/>.</summary>
  public bool AddToRecent {
    get => this.Get(FileDialogFlags.AddToRecent);
    set => this.Set(FileDialogFlags.AddToRecent, value);
  }

  /// <summary>Whether the platform's current file dialog is used rather than its legacy one. Default <see langword="true"/>.</summary>
  public bool AutoUpgradeEnabled {
    get => this.Get(FileDialogFlags.AutoUpgrade);
    set => this.Set(FileDialogFlags.AutoUpgrade, value);
  }

  /// <summary>Whether OK stays disabled until the user has interacted with the view. Default <see langword="false"/>.</summary>
  public bool OkRequiresInteraction {
    get => this.Get(FileDialogFlags.OkRequiresInteraction);
    set => this.Set(FileDialogFlags.OkRequiresInteraction, value);
  }

  /// <summary>Whether the dialog shows a Help button, which raises <see cref="CommonDialog.HelpRequest"/>. Default <see langword="false"/>.</summary>
  public bool ShowHelp {
    get => this.Get(FileDialogFlags.ShowHelp);
    set => this.Set(FileDialogFlags.ShowHelp, value);
  }

  /// <summary>Whether hidden and system files are listed. Default <see langword="false"/>.</summary>
  public bool ShowHiddenFiles {
    get => this.Get(FileDialogFlags.ShowHiddenFiles);
    set => this.Set(FileDialogFlags.ShowHiddenFiles, value);
  }

  /// <summary>Whether the navigation pane shows the pinned places. Default <see langword="true"/>.</summary>
  public bool ShowPinnedPlaces {
    get => this.Get(FileDialogFlags.ShowPinnedPlaces);
    set => this.Set(FileDialogFlags.ShowPinnedPlaces, value);
  }

  /// <summary>Whether the process's current directory is put back after the dialog closes. Default <see langword="false"/>.</summary>
  public bool RestoreDirectory { get; set; }

  /// <summary>
  /// Whether a filter pattern's extension is everything after its first dot (<c>*.tar.gz</c> adds
  /// <c>tar.gz</c>) rather than its last. Default <see langword="false"/>.
  /// </summary>
  public bool SupportMultiDottedExtensions { get; set; }

  /// <summary>
  /// Raised once the user confirmed a choice and every check passed, before the dialog returns;
  /// setting <see cref="CancelEventArgs.Cancel"/> refuses it and the dialog stays open (or reopens).
  /// <see cref="FileName"/> already carries the choice while the handler runs.
  /// </summary>
  public event CancelEventHandler? FileOk;

  /// <summary>Raises <see cref="FileOk"/>.</summary>
  protected virtual void OnFileOk(CancelEventArgs e) => this.FileOk?.Invoke(this, e);

  /// <summary>The dialog kind the backend should present.</summary>
  private protected abstract FileDialogKind Kind { get; }

  /// <summary>Whether several files may be picked at once (open dialogs only).</summary>
  private protected virtual bool SelectsMultiple => false;

  /// <summary>The flag set the dialog runs with; subclasses add theirs.</summary>
  private protected FileDialogFlags Flags => _flags;

  /// <summary>Stores the user's choice once every check passed.</summary>
  private protected virtual void Accept(string[] paths) {
    this.FileName = paths[0];
    _fileNames = paths;
  }

  /// <summary>
  /// Puts every option back to its default, as a new dialog has it, and forgets the selected files, the client GUID
  /// and the custom places.
  /// </summary>
  public override void Reset() {
    _flags = _Defaults;
    this.FileName = string.Empty;
    this.Filter = string.Empty;
    this.FilterIndex = 1;
    this.InitialDirectory = string.Empty;
    this.Title = string.Empty;
    this.DefaultExt = string.Empty;
    this.RestoreDirectory = false;
    this.SupportMultiDottedExtensions = false;
    this.ClientGuid = null;
    _customPlaces?.Clear();
  }

  /// <inheritdoc/>
  protected override bool RunDialog(nint hwndOwner) => this.RunOnBackend();

  /// <summary>Stores what the dialog reported about its read-only check box.</summary>
  private protected virtual void AcceptReadOnly(bool isChecked) { }

  /// <summary>The extra checks a subclass runs on one name, after the shared ones; false refuses it.</summary>
  private protected virtual bool CheckName(string name, bool changed, FileDialogFlags handled, IPlatformBackend backend) => true;

  /// <inheritdoc/>
  private protected sealed override DialogResult RunDialog(IPlatformBackend backend) {
    var directory = this.RestoreDirectory ? Environment.CurrentDirectory : null;
    try {
      return this.Run(backend);
    } finally {
      if (directory is not null)
        Environment.CurrentDirectory = directory;
    }
  }

  private DialogResult Run(IPlatformBackend backend) {
    var handled = FileDialogFlags.None;
    string[]? validated = null;
    var readOnly = this.Get(FileDialogFlags.ReadOnlyChecked);
    var options = new FileDialogOptions {
      Owner = this.OwnerWindow,
      Kind = this.Kind,
      Title = this.Title,
      FileName = this.FileName,
      InitialDirectory = this.InitialDirectory,
      Filters = ParseFilter(this.Filter),
      FilterIndex = this.FilterIndex,
      Multiselect = this.SelectsMultiple,
      Flags = this.Flags,
      DefaultExtension = this.DefaultExt,
      Validate = paths => validated = this.Process(paths, handled, backend),
      HelpRequested = this.ShowHelp ? this.RaiseHelpRequest : null,
      ReadOnlyCheckedChanged = value => readOnly = value,
      ClientGuid = this.ClientGuid,
      CustomPlaces = _customPlaces is { Count: > 0 } places ? [.. places] : null,
    };
    handled = backend.HandledFileDialogFlags(in options);

    while (true) {
      validated = null;
      var paths = backend.ShowFileDialog(in options);
      if (paths is not { Length: > 0 })
        return DialogResult.Cancel;

      // A backend that ran Validate itself hands back the very array it answered; anything else is
      // checked now, and a refusal opens the dialog again where the user left it.
      if (!ReferenceEquals(paths, validated)) {
        var processed = this.Process(paths, handled, backend);
        if (processed is null) {
          options = options with {
            FileName = paths.Length == 1 ? paths[0][NameStart(paths[0])..] : string.Empty,
            InitialDirectory = FolderOf(paths[0]) ?? options.InitialDirectory,
            Flags = readOnly ? options.Flags | FileDialogFlags.ReadOnlyChecked : options.Flags & ~FileDialogFlags.ReadOnlyChecked,
          };
          continue;
        }

        paths = processed;
      }

      this.Accept(paths);
      this.AcceptReadOnly(readOnly);
      return DialogResult.OK;
    }
  }

  /// <summary>
  /// Runs every check the backend left to the core over the confirmed names, then <see cref="FileOk"/>:
  /// answers the names to keep, or <see langword="null"/> when one was refused. Windows Forms' own
  /// order: extension, then the existence checks, then the prompts.
  /// </summary>
  private string[]? Process(string[] paths, FileDialogFlags handled, IPlatformBackend backend) {
    var result = (string[])paths.Clone();
    if (this.ValidateNames)
      for (var i = 0; i < result.Length; ++i) {
        var name = result[i];
        if ((handled & FileDialogFlags.ValidateNames) == 0 && !IsValidName(name)) {
          Warn(backend, Strings.FileDialogInvalidName, name, this.Title);
          return null;
        }

        if (this.DereferenceLinks && (handled & FileDialogFlags.DereferenceLinks) == 0)
          name = Dereference(name);

        var changed = false;
        if (this.AddExtension && (handled & FileDialogFlags.AddExtension) == 0 && !Path.HasExtension(name)) {
          var extended = this.WithExtension(name);
          changed = !string.Equals(extended, name, StringComparison.Ordinal);
          name = extended;
        }

        if (this.CheckPathExists && (handled & FileDialogFlags.CheckPathExists) == 0
            && Path.GetDirectoryName(name) is { Length: > 0 } folder && !Directory.Exists(folder)) {
          Warn(backend, Strings.FileDialogPathNotFound, name, this.Title);
          return null;
        }

        if (this.CheckFileExists && ((handled & FileDialogFlags.CheckFileExists) == 0 || changed) && !File.Exists(name)) {
          Warn(backend, Strings.FileDialogFileNotFound, name, this.Title);
          return null;
        }

        if (!this.CheckName(name, changed, handled, backend))
          return null;

        result[i] = name;
      }

    // The handler sees the choice it is asked about; a veto puts the previous one back.
    var (fileName, previous) = (this.FileName, this.SnapshotNames());
    this.Accept(result);
    var e = new CancelEventArgs();
    this.OnFileOk(e);
    if (!e.Cancel)
      return result;

    this.FileName = fileName;
    this.RestoreNames(previous);
    return null;
  }

  /// <summary>The selection state <see cref="Accept"/> overwrites, for a <see cref="FileOk"/> veto to restore.</summary>
  private string[]? SnapshotNames() => _fileNames;

  /// <summary>Restores what <see cref="SnapshotNames"/> took.</summary>
  private void RestoreNames(string[]? names) => _fileNames = names;

  /// <summary>
  /// The name with the extension Windows Forms would give it: <see cref="DefaultExt"/> first, then the
  /// current filter entry's patterns, the first one that names a real extension winning — or, when
  /// <see cref="CheckFileExists"/> is set, the first that names an existing file.
  /// </summary>
  internal string WithExtension(string name) {
    foreach (var extension in this.FilterExtensions()) {
      var candidate = extension.AsSpan().IndexOfAny('*', '?') >= 0 ? name : name + "." + extension;
      if (!this.CheckFileExists || File.Exists(candidate))
        return candidate;
    }

    return name;
  }

  /// <summary><see cref="DefaultExt"/>, then the extensions of the current filter entry's patterns.</summary>
  private List<string> FilterExtensions() {
    var extensions = new List<string>();
    if (this.DefaultExt.Length > 0)
      extensions.Add(this.DefaultExt);

    var filters = ParseFilter(this.Filter);
    if (this.FilterIndex < 1 || this.FilterIndex > filters.Length)
      return extensions;

    foreach (var pattern in TrimmedSplit.Split(filters[this.FilterIndex - 1].Patterns, ';')) {
      var dot = this.SupportMultiDottedExtensions ? pattern.IndexOf('.') : pattern.LastIndexOf('.');
      if (dot >= 0)
        extensions.Add(pattern[(dot + 1)..]);
    }

    return extensions;
  }

  /// <summary>Where the file name starts in a path that may have been refused: <see cref="Path"/> throws at such characters on .NET Framework.</summary>
  private static int NameStart(string path) => path.LastIndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) + 1;

  /// <summary>The folder of a path that may have been refused, or null when it has none or cannot be told.</summary>
  private static string? FolderOf(string path) {
    var folder = path[..NameStart(path)];
    return folder.Length == 0 || folder.AsSpan().IndexOfAny(Path.GetInvalidPathChars()) >= 0 ? null : Path.GetDirectoryName(folder) ?? folder;
  }

  /// <summary>Whether a full path holds only characters a path and a file name may hold.</summary>
  private static bool IsValidName(string path) {
    if (path.AsSpan().IndexOfAny(Path.GetInvalidPathChars()) >= 0)
      return false;

    var name = Path.GetFileName(path);
    return name.Length > 0 && name.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
  }

#if NET6_0_OR_GREATER
  /// <summary>The final target of a symbolic link, or the path itself when it is none (or dangles).</summary>
  private static string Dereference(string path) {
    try {
      var info = new FileInfo(path);
      return info.LinkTarget is not null && info.ResolveLinkTarget(returnFinalTarget: true) is { Exists: true } target
          ? target.FullName
          : path;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) {
      return path;
    }
  }
#else
  /// <summary>The path itself: following a symbolic link came with .NET 6.</summary>
  private static string Dereference(string path) => path;
#endif

  /// <summary>Shows a check's warning, naming the file, on the dialog's backend.</summary>
  private protected static void Warn(IPlatformBackend backend, string format, string name, string caption)
      => backend.ShowMessageBox(string.Format(System.Globalization.CultureInfo.CurrentCulture, format, name), caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);

  /// <summary>Asks a check's yes/no question, naming the file; answers whether the user said yes.</summary>
  private protected static bool Ask(IPlatformBackend backend, string format, string name, string caption)
      => backend.ShowMessageBox(string.Format(System.Globalization.CultureInfo.CurrentCulture, format, name), caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;

  private protected bool Get(FileDialogFlags flag) => (_flags & flag) != 0;

  private protected void Set(FileDialogFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;

  /// <summary>
  /// Splits a WinForms filter string into name/pattern pairs, validating that the segments pair up.
  /// </summary>
  internal static FileDialogFilter[] ParseFilter(string filter) {
    if (string.IsNullOrEmpty(filter))
      return [];

    var segments = filter.Split('|');
    if ((segments.Length & 1) != 0)
      throw new ArgumentException(
          $"Invalid filter \"{filter}\": expected pairs of display text and patterns separated by '|', for example \"Text files|*.txt|All files|*.*\".",
          nameof(filter));

    var result = new FileDialogFilter[segments.Length / 2];
    for (var i = 0; i < result.Length; ++i)
      result[i] = new(segments[i * 2], segments[i * 2 + 1]);

    return result;
  }
}

/// <summary>
/// The platform's native "Open file" dialog. Set the options, call
/// <see cref="CommonDialog.ShowDialog()"/>, and read <see cref="FileDialog.FileName"/> (or
/// <see cref="FileDialog.FileNames"/> with <see cref="Multiselect"/>) after <see cref="DialogResult.OK"/>.
/// </summary>
public sealed class OpenFileDialog : FileDialog {
  /// <inheritdoc cref="CommonDialog()"/>
  public OpenFileDialog() => this.Init();

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal OpenFileDialog(IPlatformBackend backend) : base(backend) => this.Init();

  private void Init() {
    this.CheckFileExists = true;
    this.SelectReadOnly = true;
  }

  /// <summary>Whether the user may pick several files at once; they arrive in <see cref="FileDialog.FileNames"/>.</summary>
  public bool Multiselect { get; set; }

  /// <summary>The selected file's name without its folder, or empty.</summary>
  public string SafeFileName => Path.GetFileName(this.FileName);

  /// <summary>The selected files' names without their folders.</summary>
  public string[] SafeFileNames {
    get {
      var names = this.FileNames;
      for (var i = 0; i < names.Length; ++i)
        names[i] = Path.GetFileName(names[i]);
      return names;
    }
  }

  /// <summary>Opens the selected file (<see cref="FileDialog.FileName"/>) read-only.</summary>
  /// <exception cref="ArgumentNullException">No file is selected.</exception>
  public Stream OpenFile() {
    if (this.FileName.Length == 0)
      throw new ArgumentNullException(nameof(this.FileName));

    return new FileStream(this.FileName, FileMode.Open, FileAccess.Read, FileShare.Read);
  }

  /// <inheritdoc cref="FileDialog.Reset"/>
  public override void Reset() {
    base.Reset();
    this.Multiselect = false;
    this.Init();
  }

  /// <summary>Whether a name that does not exist is refused with a warning. Default <see langword="true"/>.</summary>
  public override bool CheckFileExists {
    get => base.CheckFileExists;
    set => base.CheckFileExists = value;
  }

  /// <summary>Whether the dialog shows an "open as read-only" check box (<see cref="ReadOnlyChecked"/>). Default <see langword="false"/>.</summary>
  public bool ShowReadOnly {
    get => this.Get(FileDialogFlags.ShowReadOnly);
    set => this.Set(FileDialogFlags.ShowReadOnly, value);
  }

  /// <summary>Whether the "open as read-only" box is ticked: its start state, and after OK the user's answer. Default <see langword="false"/>.</summary>
  public bool ReadOnlyChecked {
    get => this.Get(FileDialogFlags.ReadOnlyChecked);
    set => this.Set(FileDialogFlags.ReadOnlyChecked, value);
  }

  /// <summary>Whether read-only files may be chosen; off refuses them with a warning. Default <see langword="true"/>.</summary>
  public bool SelectReadOnly {
    get => this.Get(FileDialogFlags.SelectReadOnly);
    set => this.Set(FileDialogFlags.SelectReadOnly, value);
  }

  /// <summary>Whether the dialog shows a preview of the selected file. Default <see langword="false"/>.</summary>
  public bool ShowPreview {
    get => this.Get(FileDialogFlags.ShowPreview);
    set => this.Set(FileDialogFlags.ShowPreview, value);
  }


  /// <inheritdoc/>
  private protected override FileDialogKind Kind => FileDialogKind.Open;

  /// <inheritdoc/>
  private protected override bool SelectsMultiple => this.Multiselect;

  /// <inheritdoc/>
  private protected override void AcceptReadOnly(bool isChecked) => this.ReadOnlyChecked = this.ShowReadOnly && isChecked;

  /// <inheritdoc/>
  private protected override bool CheckName(string name, bool changed, FileDialogFlags handled, IPlatformBackend backend) {
    if (this.SelectReadOnly || (handled & FileDialogFlags.SelectReadOnly) != 0 || !IsReadOnly(name))
      return true;

    Warn(backend, Strings.FileDialogReadOnly, name, this.Title);
    return false;
  }

  /// <summary>Whether an existing file carries the read-only attribute (or, on Unix, no write permission).</summary>
  private static bool IsReadOnly(string path) {
    try {
      if (!File.Exists(path))
        return false;

      if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
        return true;

#if !NET7_0_OR_GREATER
      return false; // the attribute above already stands for the write permissions there
#else
      return !OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) & (UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) == 0;
#endif
    } catch (IOException) {
      return false;
    } catch (UnauthorizedAccessException) {
      return false;
    }
  }
}

/// <summary>
/// The platform's native "Save file" dialog. Set the options, call
/// <see cref="CommonDialog.ShowDialog()"/>, and read <see cref="FileDialog.FileName"/> after
/// <see cref="DialogResult.OK"/>. It asks before overwriting an existing file unless
/// <see cref="OverwritePrompt"/> is switched off.
/// </summary>
public sealed class SaveFileDialog : FileDialog {
  /// <inheritdoc cref="CommonDialog()"/>
  public SaveFileDialog() => this.Init();

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal SaveFileDialog(IPlatformBackend backend) : base(backend) => this.Init();

  private void Init() {
    this.OverwritePrompt = true;
    this.CheckWriteAccess = true;
    this.ExpandedMode = true;
  }

  /// <summary>Creates (or truncates) the selected file (<see cref="FileDialog.FileName"/>) and opens it to read and write.</summary>
  /// <exception cref="ArgumentNullException">No file is selected.</exception>
  public Stream OpenFile() {
    if (this.FileName.Length == 0)
      throw new ArgumentNullException(nameof(this.FileName));

    return new FileStream(this.FileName, FileMode.Create, FileAccess.ReadWrite);
  }

  /// <inheritdoc cref="FileDialog.Reset"/>
  public override void Reset() {
    base.Reset();
    this.Init();
  }

  /// <summary>Whether the user is asked before an existing file is overwritten. Default <see langword="true"/>.</summary>
  public bool OverwritePrompt {
    get => this.Get(FileDialogFlags.OverwritePrompt);
    set => this.Set(FileDialogFlags.OverwritePrompt, value);
  }

  /// <summary>Whether the user is asked before a file that does not exist yet is created. Default <see langword="false"/>.</summary>
  public bool CreatePrompt {
    get => this.Get(FileDialogFlags.CreatePrompt);
    set => this.Set(FileDialogFlags.CreatePrompt, value);
  }

  /// <summary>Whether the chosen file is checked to be writable before the dialog returns. Default <see langword="true"/>.</summary>
  public bool CheckWriteAccess {
    get => this.Get(FileDialogFlags.CheckWriteAccess);
    set => this.Set(FileDialogFlags.CheckWriteAccess, value);
  }

  /// <summary>Whether the dialog opens with its folder browser expanded. Default <see langword="true"/>.</summary>
  public bool ExpandedMode {
    get => this.Get(FileDialogFlags.ExpandedMode);
    set => this.Set(FileDialogFlags.ExpandedMode, value);
  }


  /// <inheritdoc/>
  private protected override FileDialogKind Kind => FileDialogKind.Save;

  /// <inheritdoc/>
  /// <remarks>
  /// A prompt the backend claims is still asked here when the name changed after the dialog answered
  /// (an extension was added), because the platform asked about a different file.
  /// </remarks>
  private protected override bool CheckName(string name, bool changed, FileDialogFlags handled, IPlatformBackend backend) {
    var exists = File.Exists(name);
    if (this.OverwritePrompt && exists && ((handled & FileDialogFlags.OverwritePrompt) == 0 || changed)
        && !Ask(backend, Strings.FileDialogOverwritePrompt, name, this.Title))
      return false;

    if (this.CreatePrompt && !exists && ((handled & FileDialogFlags.CreatePrompt) == 0 || changed)
        && !Ask(backend, Strings.FileDialogCreatePrompt, name, this.Title))
      return false;

    if (this.CheckWriteAccess && (handled & FileDialogFlags.CheckWriteAccess) == 0 && !CanWrite(name, exists)) {
      Warn(backend, Strings.FileDialogNoWriteAccess, name, this.Title);
      return false;
    }

    return true;
  }

  /// <summary>Whether a file can be written: an existing one opened for writing, a new one created and removed again.</summary>
  private static bool CanWrite(string path, bool exists) {
    try {
      if (exists) {
        using var _ = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        return true;
      }

      if (Path.GetDirectoryName(path) is { Length: > 0 } folder && !Directory.Exists(folder))
        return true; // CheckPathExists answers for a missing folder.

      using (new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
      return true;
    } catch (IOException) {
      return false;
    } catch (UnauthorizedAccessException) {
      return false;
    }
  }
}
