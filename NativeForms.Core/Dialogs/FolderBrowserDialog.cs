using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The platform's native "Select folder" dialog. <see cref="SelectedPath"/> seeds the initial
/// location and carries the chosen directory after <see cref="DialogResult.OK"/>; with
/// <see cref="Multiselect"/>, <see cref="SelectedPaths"/> carries every chosen directory.
/// </summary>
/// <remarks>
/// The options follow <c>System.Windows.Forms.FolderBrowserDialog</c> with the same defaults; which
/// platform honours which is listed in <c>docs/backends.md</c>.
/// </remarks>
public sealed class FolderBrowserDialog : CommonDialog {
  private const FileDialogFlags _Defaults = FileDialogFlags.AddToRecent | FileDialogFlags.AutoUpgrade
      | FileDialogFlags.ShowNewFolderButton | FileDialogFlags.ShowPinnedPlaces;

  private FileDialogFlags _flags = _Defaults;

  /// <inheritdoc cref="CommonDialog()"/>
  public FolderBrowserDialog() { }

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal FolderBrowserDialog(IPlatformBackend backend) : base(backend) { }

  /// <summary>The chosen directory after OK (the first, with <see cref="Multiselect"/>); pre-selects the dialog's start location before.</summary>
  public string SelectedPath {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>Every chosen directory after OK — one element unless <see cref="Multiselect"/>.</summary>
  public string[] SelectedPaths { get; private set; } = [];

  /// <summary>The title-bar caption; empty falls back to <see cref="Description"/>, then the platform default.</summary>
  public string Title { get; set; } = string.Empty;

  /// <summary>
  /// What the user is asked to pick. The platform folder pickers have no separate description line,
  /// so it is shown as the title whenever <see cref="Title"/> is empty or <see cref="UseDescriptionForTitle"/> is set.
  /// </summary>
  public string Description { get; set; } = string.Empty;

  /// <summary>Whether <see cref="Description"/> is the title even when <see cref="Title"/> is set. Default <see langword="false"/>.</summary>
  public bool UseDescriptionForTitle { get; set; }

  /// <summary>The directory the dialog starts in when <see cref="SelectedPath"/> is empty; empty picks <see cref="RootFolder"/>.</summary>
  public string InitialDirectory {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>
  /// The special folder the browse starts from: the root of the legacy Win32 tree, and everywhere the
  /// start location while neither <see cref="SelectedPath"/> nor <see cref="InitialDirectory"/> is set.
  /// Default <see cref="Environment.SpecialFolder.Desktop"/>, which leaves the start to the platform.
  /// </summary>
  public Environment.SpecialFolder RootFolder { get; set; } = Environment.SpecialFolder.Desktop;

  /// <summary>Whether the user may pick several folders; they arrive in <see cref="SelectedPaths"/>. Default <see langword="false"/>.</summary>
  public bool Multiselect { get; set; }

  /// <summary>Whether hidden and system folders are listed. Default <see langword="false"/>.</summary>
  public bool ShowHiddenFiles {
    get => this.Get(FileDialogFlags.ShowHiddenFiles);
    set => this.Set(FileDialogFlags.ShowHiddenFiles, value);
  }

  /// <summary>Whether the user may create a folder from the dialog. Default <see langword="true"/>.</summary>
  public bool ShowNewFolderButton {
    get => this.Get(FileDialogFlags.ShowNewFolderButton);
    set => this.Set(FileDialogFlags.ShowNewFolderButton, value);
  }

  /// <summary>Whether the chosen folder is added to the platform's recent items. Default <see langword="true"/>.</summary>
  public bool AddToRecent {
    get => this.Get(FileDialogFlags.AddToRecent);
    set => this.Set(FileDialogFlags.AddToRecent, value);
  }

  /// <summary>Whether the platform's current folder picker is used rather than its legacy one. Default <see langword="true"/>.</summary>
  public bool AutoUpgradeEnabled {
    get => this.Get(FileDialogFlags.AutoUpgrade);
    set => this.Set(FileDialogFlags.AutoUpgrade, value);
  }

  /// <summary>Whether OK stays disabled until the user has interacted with the view. Default <see langword="false"/>.</summary>
  public bool OkRequiresInteraction {
    get => this.Get(FileDialogFlags.OkRequiresInteraction);
    set => this.Set(FileDialogFlags.OkRequiresInteraction, value);
  }

  /// <summary>Whether the navigation pane shows the pinned places. Default <see langword="true"/>.</summary>
  public bool ShowPinnedPlaces {
    get => this.Get(FileDialogFlags.ShowPinnedPlaces);
    set => this.Set(FileDialogFlags.ShowPinnedPlaces, value);
  }

  /// <summary>The identity the platform keeps the dialog's state under (see <see cref="FileDialog.ClientGuid"/>).</summary>
  [DesignerBrowsable(false)]
  public Guid? ClientGuid { get; set; }

  /// <summary>Puts every option back to its default and forgets the selection.</summary>
  public override void Reset() {
    _flags = _Defaults;
    this.SelectedPath = string.Empty;
    this.SelectedPaths = [];
    this.Title = string.Empty;
    this.Description = string.Empty;
    this.UseDescriptionForTitle = false;
    this.InitialDirectory = string.Empty;
    this.RootFolder = Environment.SpecialFolder.Desktop;
    this.Multiselect = false;
    this.ClientGuid = null;
  }

  /// <inheritdoc/>
  protected override bool RunDialog(nint hwndOwner) => this.RunOnBackend();

  /// <inheritdoc/>
  private protected override DialogResult RunDialog(IPlatformBackend backend) {
    // The desktop is every platform's default anyway; leaving it unset keeps the platform's own choice.
    var root = this.RootFolder == Environment.SpecialFolder.Desktop ? string.Empty : SpecialFolderPath(this.RootFolder);
    var start = this.SelectedPath.Length > 0 ? this.SelectedPath
        : this.InitialDirectory.Length > 0 ? this.InitialDirectory
        : root;

    var options = new FileDialogOptions {
      Owner = this.OwnerWindow,
      Kind = FileDialogKind.SelectFolder,
      Title = this.UseDescriptionForTitle || this.Title.Length == 0 ? this.Description : this.Title,
      FileName = string.Empty,
      InitialDirectory = start,
      Filters = [],
      FilterIndex = 1,
      Multiselect = this.Multiselect,
      Flags = _flags,
      RootFolder = root.Length > 0 ? root : null,
      ClientGuid = this.ClientGuid,
    };

    var paths = backend.ShowFileDialog(in options);
    if (paths is not { Length: > 0 })
      return DialogResult.Cancel;

    this.SelectedPath = paths[0];
    this.SelectedPaths = paths;
    return DialogResult.OK;
  }

  /// <summary>The path of a special folder, or empty where the platform has none.</summary>
  private static string SpecialFolderPath(Environment.SpecialFolder folder) {
    try {
      return Environment.GetFolderPath(folder);
    } catch (ArgumentException) {
      return string.Empty;
    }
  }

  private bool Get(FileDialogFlags flag) => (_flags & flag) != 0;

  private void Set(FileDialogFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;
}
