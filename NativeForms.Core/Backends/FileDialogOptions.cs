namespace Hawkynt.NativeForms.Backends;

/// <summary>Which native file dialog <see cref="IPlatformBackend.ShowFileDialog"/> presents.</summary>
public enum FileDialogKind {
  /// <summary>Pick one or more existing files to open.</summary>
  Open,

  /// <summary>Pick a target path to save to.</summary>
  Save,

  /// <summary>Pick one or more directories.</summary>
  SelectFolder,
}

/// <summary>
/// The behaviour switches of a file, save or folder dialog (<see cref="FileDialogOptions.Flags"/>), and
/// the checks a backend performs itself (<see cref="IPlatformBackend.HandledFileDialogFlags"/>).
/// </summary>
/// <remarks>
/// The checks — <see cref="CheckFileExists"/> through <see cref="SelectReadOnly"/> — are the core's to
/// run when a backend does not claim them: it applies them to what the dialog answered and, when one
/// fails, keeps the dialog open (through <see cref="FileDialogOptions.Validate"/>) or opens it again.
/// The rest are presentation hints a backend maps to its own dialog where the platform has them.
/// </remarks>
[Flags]
public enum FileDialogFlags {
  /// <summary>Nothing set.</summary>
  None = 0,

  /// <summary>The chosen file must exist.</summary>
  CheckFileExists = 1 << 0,

  /// <summary>The chosen file's directory must exist.</summary>
  CheckPathExists = 1 << 1,

  /// <summary>A save dialog asks before overwriting an existing file.</summary>
  OverwritePrompt = 1 << 2,

  /// <summary>A save dialog asks before creating a file that does not exist yet.</summary>
  CreatePrompt = 1 << 3,

  /// <summary>A name typed without an extension gets the filter's or the default extension.</summary>
  AddExtension = 1 << 4,

  /// <summary>Names are checked for characters a path cannot hold.</summary>
  ValidateNames = 1 << 5,

  /// <summary>A chosen shortcut or symbolic link answers with its target.</summary>
  DereferenceLinks = 1 << 6,

  /// <summary>A save dialog checks that the chosen file can be written.</summary>
  CheckWriteAccess = 1 << 7,

  /// <summary>Read-only files may be chosen; without it they are refused.</summary>
  SelectReadOnly = 1 << 8,

  /// <summary>An open dialog shows the "open as read-only" check box.</summary>
  ShowReadOnly = 1 << 9,

  /// <summary>The "open as read-only" check box starts ticked.</summary>
  ReadOnlyChecked = 1 << 10,

  /// <summary>An open dialog shows a preview of the selected file.</summary>
  ShowPreview = 1 << 11,

  /// <summary>The dialog shows a Help button (<see cref="FileDialogOptions.HelpRequested"/>).</summary>
  ShowHelp = 1 << 12,

  /// <summary>Hidden and system files are listed.</summary>
  ShowHiddenFiles = 1 << 13,

  /// <summary>The chosen item is added to the platform's recent documents.</summary>
  AddToRecent = 1 << 14,

  /// <summary>The navigation pane shows the pinned places.</summary>
  ShowPinnedPlaces = 1 << 15,

  /// <summary>OK stays disabled until the user has interacted with the view.</summary>
  OkRequiresInteraction = 1 << 16,

  /// <summary>The platform's current dialog generation is used rather than its legacy one.</summary>
  AutoUpgrade = 1 << 17,

  /// <summary>A save dialog opens with its browser expanded.</summary>
  ExpandedMode = 1 << 18,

  /// <summary>A folder dialog lets the user create a folder.</summary>
  ShowNewFolderButton = 1 << 19,
}

/// <summary>
/// One entry of a file dialog's type drop-down: a display name plus its glob patterns —
/// the parsed form of one <c>"Text files|*.txt"</c> pair from the WinForms filter syntax.
/// </summary>
public readonly struct FileDialogFilter(string name, string patterns) {
  /// <summary>The human-readable entry name (for example <c>"Text files"</c>).</summary>
  public string Name { get; } = name;

  /// <summary>The glob patterns, <c>';'</c>-separated (for example <c>"*.txt;*.log"</c>).</summary>
  public string Patterns { get; } = patterns;
}

/// <summary>
/// Everything a backend needs to show a native file, save or folder dialog — the marshalled form of
/// <see cref="OpenFileDialog"/>, <see cref="SaveFileDialog"/> and <see cref="FolderBrowserDialog"/>.
/// Passed by <c>in</c> reference through <see cref="IPlatformBackend.ShowFileDialog"/>.
/// </summary>
public readonly struct FileDialogOptions {
  /// <summary>Which dialog to present.</summary>
  public FileDialogKind Kind { get; init; }

  /// <summary>The window the dialog opens over and blocks, or <see langword="null"/> for none (<see cref="CommonDialog.ShowDialog(IWin32Window?)"/>).</summary>
  public IWindowPeer? Owner { get; init; }

  /// <summary>The title-bar caption; empty picks the platform default.</summary>
  public string Title { get; init; }

  /// <summary>The pre-filled file name (save) or initial selection (open); may be empty.</summary>
  public string FileName { get; init; }

  /// <summary>The directory the dialog starts in; empty picks the platform default.</summary>
  public string InitialDirectory { get; init; }

  /// <summary>The parsed filter entries; empty shows every file.</summary>
  public FileDialogFilter[] Filters { get; init; }

  /// <summary>The 1-based index of the initially selected filter entry, as in WinForms.</summary>
  public int FilterIndex { get; init; }

  /// <summary>Whether the user may pick several files (or, for a folder dialog, folders) at once.</summary>
  public bool Multiselect { get; init; }

  /// <summary>The behaviour switches; see <see cref="FileDialogFlags"/>.</summary>
  public FileDialogFlags Flags { get; init; }

  /// <summary>The extension, without a dot, a backend that adds extensions itself appends; may be null or empty.</summary>
  public string? DefaultExtension { get; init; }

  /// <summary>The identity the platform keeps the dialog's state under (<see cref="FileDialog.ClientGuid"/>), or null to share the application's.</summary>
  public Guid? ClientGuid { get; init; }

  /// <summary>The places to add to the dialog's navigation pane (<see cref="FileDialog.CustomPlaces"/>), or null for none.</summary>
  public FileDialogCustomPlace[]? CustomPlaces { get; init; }

  /// <summary>The folder a folder dialog's tree is rooted at (the legacy Win32 browser), or null for the desktop.</summary>
  public string? RootFolder { get; init; }

  /// <summary>
  /// The check the dialog's owner runs on the paths the user confirmed, for backends that can keep
  /// the dialog open: it answers the paths to return (extensions added, links resolved), or
  /// <see langword="null"/> when the dialog must stay open. A backend that calls it returns the very
  /// array it answered, so the owner knows not to check again. Null when nothing needs checking.
  /// </summary>
  public Func<string[], string[]?>? Validate { get; init; }

  /// <summary>Called when the user presses the Help button <see cref="FileDialogFlags.ShowHelp"/> asked for.</summary>
  public Action? HelpRequested { get; init; }

  /// <summary>Called before a confirmed dialog returns with whether its "open as read-only" box was ticked.</summary>
  public Action<bool>? ReadOnlyCheckedChanged { get; init; }

  /// <summary>Whether <paramref name="flag"/> is set in <see cref="Flags"/>.</summary>
  public bool Has(FileDialogFlags flag) => (this.Flags & flag) == flag;
}
