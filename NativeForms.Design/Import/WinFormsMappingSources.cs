using System.Collections.Concurrent;

namespace Hawkynt.NativeForms.Design;

/// <summary>Where a mapping file was found; later places take precedence over earlier ones.</summary>
public enum WinFormsMappingSource {
  /// <summary>Shipped with the designer, next to its assemblies (<c>mappings/</c>).</summary>
  Shipped,

  /// <summary>The user's own, in the profile (<c>NativeForms/mappings</c> under the application data folder).</summary>
  Profile,

  /// <summary>The project's or solution's own, in <c>.nativeforms/mappings</c> next to it.</summary>
  Project,

  /// <summary>Named for this import (<c>--mapping</c>, <see cref="WinFormsMappingSources.Files"/>).</summary>
  Explicit,
}

/// <summary>One mapping file that was loaded, and from where.</summary>
/// <param name="File">The file read.</param>
/// <param name="Source">Where it was found.</param>
public sealed record WinFormsMappingLoad(WinFormsMappingFile File, WinFormsMappingSource Source);

/// <summary>
/// The places mapping files are loaded from (#473), in order of precedence, lowest first: the built-in table,
/// the files shipped with the designer, the user's profile, the project's <c>.nativeforms/mappings</c> folder,
/// and the files named for one import. Each folder is read in file-name order; a later file overrides what an
/// earlier one says about the same type, member or enum.
/// </summary>
public sealed record WinFormsMappingSources {
  /// <summary>The project-relative folder an imported project keeps its own mapping files in.</summary>
  public const string ProjectFolder = ".nativeforms/mappings";

  private static readonly ConcurrentDictionary<(string Path, DateTime Written, long Length), WinFormsMappingFile> _cache = new();

  /// <summary>The folder of the files shipped with the designer; <see langword="null"/>: none.</summary>
  public string? ShippedDirectory { get; init; } = Path.Combine(AppContext.BaseDirectory, "mappings");

  /// <summary>The user's folder; <see langword="null"/>: none.</summary>
  public string? ProfileDirectory { get; init; } = DefaultProfileDirectory();

  /// <summary>Whether the project's own <see cref="ProjectFolder"/> is read.</summary>
  public bool ReadProjectFolder { get; init; } = true;

  /// <summary>Files, or folders of files, named for this import; they take precedence over every other place.</summary>
  public IReadOnlyList<string> Files { get; init; } = [];

  /// <summary>Only the built-in table: no folder and no file.</summary>
  public static WinFormsMappingSources None { get; } = new() { ShippedDirectory = null, ProfileDirectory = null, ReadProjectFolder = false };

  /// <summary>The mapping files that apply to a project in one or more folders (a solution's and the project's), in precedence order.</summary>
  /// <exception cref="WinFormsMappingException">A file does not match the format, or a named file is missing.</exception>
  public IReadOnlyList<WinFormsMappingLoad> Find(params string[] projectDirectories) {
    ArgumentNullException.ThrowIfNull(projectDirectories);
    var found = new List<WinFormsMappingLoad>();
    var errors = new List<WinFormsMappingError>();
    var seen = new HashSet<string>(ProjectImporter.Paths);
    void Folder(string? directory, WinFormsMappingSource source) {
      if (directory is null || !Directory.Exists(directory))
        return;

      foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        Add(file, source);
    }

    void Add(string file, WinFormsMappingSource source) {
      if (!seen.Add(Path.GetFullPath(file)))
        return;

      try {
        found.Add(new(Read(file), source));
      } catch (WinFormsMappingException e) {
        errors.AddRange(e.Errors);
      }
    }

    Folder(this.ShippedDirectory, WinFormsMappingSource.Shipped);
    Folder(this.ProfileDirectory, WinFormsMappingSource.Profile);
    if (this.ReadProjectFolder)
      foreach (var directory in projectDirectories)
        Folder(Path.Combine(directory, ".nativeforms", "mappings"), WinFormsMappingSource.Project);

    foreach (var file in this.Files) {
      if (Directory.Exists(file))
        Folder(file, WinFormsMappingSource.Explicit);
      else if (File.Exists(file))
        Add(file, WinFormsMappingSource.Explicit);
      else
        errors.Add(new(file, 0, 0, "The mapping file does not exist."));
    }

    if (errors.Count > 0)
      throw new WinFormsMappingException(errors);

    return found;
  }

  /// <summary>The built-in table with every file that applies laid over it.</summary>
  /// <exception cref="WinFormsMappingException">A file does not match the format, or names a base no table lists.</exception>
  public WinFormsMapping Load(params string[] projectDirectories)
    => this.Load(projectDirectories, out _);

  /// <summary>The built-in table with every file that applies laid over it, and the files that were read.</summary>
  /// <exception cref="WinFormsMappingException">A file does not match the format, or names a base no table lists.</exception>
  public WinFormsMapping Load(string[] projectDirectories, out IReadOnlyList<WinFormsMappingLoad> files) {
    files = this.Find(projectDirectories);
    return files.Count == 0 ? WinFormsMapping.Default : WinFormsMappingFile.Merge(WinFormsMapping.Default, files.Select(static f => f.File));
  }

  /// <summary>A file, parsed once for as long as it does not change.</summary>
  private static WinFormsMappingFile Read(string file) {
    var info = new FileInfo(file);
    return _cache.GetOrAdd((info.FullName, info.LastWriteTimeUtc, info.Length), static (_, path) => WinFormsMappingFile.Load(path), file);
  }

  private static string? DefaultProfileDirectory() {
    var data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    return data.Length == 0 ? null : Path.Combine(data, "NativeForms", "mappings");
  }
}
