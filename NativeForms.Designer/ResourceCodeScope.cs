using Hawkynt.NativeForms.Design;
using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The code a resource set belongs to (#230): the project's Roslyn solution, to find a key's uses and to
/// rename them with it, and the files those changes go to.
/// </summary>
internal interface IResourceCodeScope {
  /// <summary>The project with every file as it is now, or <see langword="null"/> when it cannot be loaded.</summary>
  Task<Solution?> GetSolutionAsync(CancellationToken cancellationToken);

  /// <summary>A code file's text now, or <see langword="null"/> when it cannot be read.</summary>
  string? ReadFile(string path);

  /// <summary>Writes a code file, keeping its encoding and line endings.</summary>
  /// <exception cref="IOException">The file cannot be written.</exception>
  void WriteFile(string path, string text);

  /// <summary>
  /// Gives the scope the <c>.resx</c> texts as the editor has them (saved or not), by full path, so the
  /// generated accessor the code is checked against follows a rename before it is saved.
  /// </summary>
  void UpdateResources(IReadOnlyDictionary<string, string> texts);
}

/// <summary>
/// The scope of a <c>.resx</c> file's project: the nearest <c>.csproj</c> upwards, loaded once, on first use,
/// as a <see cref="DesignWorkspace"/> (MSBuild, or ad hoc without an SDK).
/// </summary>
/// <param name="project">The <c>.csproj</c>.</param>
/// <param name="options">How it is loaded; <see langword="null"/>: the defaults.</param>
internal sealed class WorkspaceCodeScope(string project, DesignWorkspaceOptions? options = null) : IResourceCodeScope, IDisposable {
  private readonly SemaphoreSlim _gate = new(1, 1);
  private DesignWorkspace? _workspace;
  private readonly Dictionary<string, string> _resources = new(StringComparer.OrdinalIgnoreCase);
  private bool _failed;

  /// <summary>The scope of the project a file belongs to, or <see langword="null"/> when it has none.</summary>
  public static WorkspaceCodeScope? For(string resxFile) {
    var folder = Path.GetDirectoryName(Path.GetFullPath(resxFile));
    return folder is not null && DesignerPaths.FindProject(folder) is { } project ? new(project) : null;
  }

  /// <summary>The <c>.csproj</c>.</summary>
  public string Project { get; } = project;

  /// <inheritdoc/>
  public async Task<Solution?> GetSolutionAsync(CancellationToken cancellationToken) {
    await _gate.WaitAsync(cancellationToken);
    try {
      if (_workspace is null && !_failed)
        try {
          _workspace = await DesignWorkspace.LoadAsync(this.Project, options, cancellationToken);
          lock (_resources)
            foreach (var (file, text) in _resources)
              _workspace.UpdateAdditionalText(file, text);
        } catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException) {
          _failed = true;
        }

      return _workspace?.CurrentSolution;
    } finally {
      _gate.Release();
    }
  }

  /// <inheritdoc/>
  public string? ReadFile(string path) {
    try {
      return File.Exists(path) ? TextFile.Read(path).Text : null;
    } catch (DesignerException) {
      return null;
    }
  }

  /// <inheritdoc/>
  public void WriteFile(string path, string text) {
    try {
      var encoding = File.Exists(path) ? TextFile.Read(path).Encoding : default;
      TextFile.Write(path, text, encoding);
    } catch (DesignerException e) {
      throw new IOException(e.Message, e);
    }

    _workspace?.UpdateText(path, text);
  }

  /// <inheritdoc/>
  public void UpdateResources(IReadOnlyDictionary<string, string> texts) {
    ArgumentNullException.ThrowIfNull(texts);
    lock (_resources)
      foreach (var (file, text) in texts) {
        _resources[file] = text;
        _workspace?.UpdateAdditionalText(file, text);
      }
  }

  /// <inheritdoc/>
  public void Dispose() {
    _workspace?.Dispose();
    _gate.Dispose();
  }
}
