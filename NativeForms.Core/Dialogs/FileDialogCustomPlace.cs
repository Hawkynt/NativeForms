using System.Collections.ObjectModel;
using System.Globalization;

namespace Hawkynt.NativeForms;

/// <summary>
/// A place a file dialog adds to its navigation pane, as <c>System.Windows.Forms.FileDialogCustomPlace</c>: a folder
/// path, or a Windows known folder by its <c>FOLDERID_*</c> GUID. Setting one clears the other.
/// </summary>
/// <remarks>
/// Win32 adds each place with <c>IFileDialog::AddPlace</c>; GTK adds a path, or a known folder it can resolve, as a
/// shortcut folder of the chooser; the Cocoa panels have no API for their sidebar and ignore the places
/// (<c>docs/backends.md</c>).
/// </remarks>
public sealed class FileDialogCustomPlace {
  /// <summary>Creates a place for a folder path.</summary>
  public FileDialogCustomPlace(string path) => this.Path = path;

  /// <summary>Creates a place for a Windows known folder (<c>FOLDERID_*</c>).</summary>
  public FileDialogCustomPlace(Guid knownFolderGuid) => this.KnownFolderGuid = knownFolderGuid;

  private string _path = string.Empty;
  private Guid _knownFolder;

  /// <summary>The folder path, or empty for a known folder.</summary>
  public string Path {
    get => _path;
    set {
      _path = value ?? string.Empty;
      _knownFolder = Guid.Empty;
    }
  }

  /// <summary>The known folder's GUID, or <see cref="Guid.Empty"/> for a path.</summary>
  public Guid KnownFolderGuid {
    get => _knownFolder;
    set {
      _knownFolder = value;
      _path = string.Empty;
    }
  }

  /// <summary>The place in WinForms' format, with its path and known folder.</summary>
  public override string ToString()
      => string.Format(CultureInfo.InvariantCulture, "{0} Path: {1} KnownFolderGuid: {2}", base.ToString(), this.Path, this.KnownFolderGuid);

  /// <summary>
  /// The folder the place stands for where a platform has no known folders: its path, or for the common known folders
  /// (desktop, documents, downloads, music, pictures, videos, profile) the user's own; <see langword="null"/> otherwise.
  /// </summary>
  internal string? ResolvePath() {
    if (this.Path.Length > 0)
      return this.Path;

    var folder = KnownFolder(this.KnownFolderGuid);
    if (folder is null)
      return null;

    var path = folder == Downloads
        ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
        : Environment.GetFolderPath(folder.Value);
    return path.Length > 0 ? path : null;
  }

  /// <summary>Stands in for <c>FOLDERID_Downloads</c>, which has no <see cref="Environment.SpecialFolder"/>.</summary>
  private const Environment.SpecialFolder Downloads = (Environment.SpecialFolder)(-1);

  /// <summary>The special folder of a <c>FOLDERID_*</c> GUID (KnownFolders.h), or <see langword="null"/>.</summary>
  private static Environment.SpecialFolder? KnownFolder(Guid id) => id.ToString("D").ToUpperInvariant() switch {
    "B4BFCC3A-DB2C-424C-B029-7FE99A87C641" => Environment.SpecialFolder.DesktopDirectory,
    "FDD39AD0-238F-46AF-ADB4-6C85480369C7" => Environment.SpecialFolder.MyDocuments,
    "374DE290-123F-4565-9164-39C4925E467B" => Downloads,
    "4BD8D571-6D19-48D3-BE97-422220080E43" => Environment.SpecialFolder.MyMusic,
    "33E28130-4E1E-4676-835A-98395C3BC3BB" => Environment.SpecialFolder.MyPictures,
    "18989B1D-99B5-455B-841C-AB7C74E4DDFC" => Environment.SpecialFolder.MyVideos,
    "5E6C858F-0E22-4760-9AFE-EA3317B67173" => Environment.SpecialFolder.UserProfile,
    _ => null,
  };
}

/// <summary>The custom places of a file dialog (<see cref="FileDialog.CustomPlaces"/>), as <c>System.Windows.Forms.FileDialogCustomPlacesCollection</c>.</summary>
public sealed class FileDialogCustomPlacesCollection : Collection<FileDialogCustomPlace> {
  /// <summary>Adds a folder path.</summary>
  public void Add(string path) => this.Add(new FileDialogCustomPlace(path));

  /// <summary>Adds a Windows known folder (<c>FOLDERID_*</c>).</summary>
  public void Add(Guid knownFolderGuid) => this.Add(new FileDialogCustomPlace(knownFolderGuid));
}
