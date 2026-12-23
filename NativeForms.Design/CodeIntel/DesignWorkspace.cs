using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>How a <see cref="DesignWorkspace"/> came by its projects.</summary>
public enum DesignWorkspaceKind {
  /// <summary>Evaluated by MSBuild: the project's own references, packages, analyzers, generators and settings.</summary>
  MSBuild,

  /// <summary>
  /// Assembled without MSBuild from the folder's <c>.cs</c> files, the platform's and the restored packages'
  /// reference assemblies and the packages' analyzers: close, but conditions, imports and custom targets are not
  /// evaluated.
  /// </summary>
  AdHoc,
}

/// <summary>Options of <see cref="DesignWorkspace.LoadAsync"/>.</summary>
public sealed class DesignWorkspaceOptions {
  /// <summary>Whether to evaluate the project with MSBuild when an SDK is found; <see langword="false"/> always loads the ad-hoc workspace.</summary>
  public bool UseMSBuild { get; init; } = true;

  /// <summary>How long the background compilation waits after the last edit; 250 ms by default.</summary>
  public TimeSpan Debounce { get; init; } = TimeSpan.FromMilliseconds(250);

  /// <summary>Assemblies the ad-hoc workspace compiles against besides the platform's, the packages' and the toolkit's.</summary>
  public IReadOnlyList<string> AdditionalReferences { get; init; } = [];

  /// <summary>Analyzer and source-generator assemblies the ad-hoc workspace runs besides the packages'.</summary>
  public IReadOnlyList<string> AdditionalAnalyzers { get; init; } = [];

  /// <summary>MSBuild global properties for the evaluation (<c>Configuration</c>, …); none by default.</summary>
  public IReadOnlyDictionary<string, string>? Properties { get; init; }
}

/// <summary>Raised by <see cref="DesignWorkspace.Changed"/> once a background compilation finished.</summary>
/// <param name="version">The <see cref="DesignWorkspace.Version"/> the compilation covers.</param>
/// <param name="files">The files edited since the previous <see cref="DesignWorkspace.Changed"/>.</param>
public sealed class DesignWorkspaceChangedEventArgs(int version, IReadOnlyList<string> files) : EventArgs {
  /// <summary>The <see cref="DesignWorkspace.Version"/> the compilation covers.</summary>
  public int Version { get; } = version;

  /// <summary>The files edited since the previous <see cref="DesignWorkspace.Changed"/>, as full paths.</summary>
  public IReadOnlyList<string> Files { get; } = files;
}

/// <summary>
/// One document of a <see cref="DesignWorkspace"/> at one version, with its semantic model: what the code view's
/// language services (highlighting, completion, diagnostics, navigation, refactorings) work on.
/// </summary>
/// <param name="Document">The Roslyn document; its <c>Project.Solution</c> is the whole workspace at this version.</param>
/// <param name="Text">The document's text.</param>
/// <param name="SemanticModel">The semantic model of the document.</param>
/// <param name="Version">The <see cref="DesignWorkspace.Version"/> it was taken at.</param>
public sealed record DesignSnapshot(Document Document, SourceText Text, SemanticModel SemanticModel, int Version);

/// <summary>
/// The semantic model of the designed project for the designer's language services: the project loaded with
/// MSBuild (or, without an SDK, assembled ad hoc), open documents pushed in as unsaved text on every edit, and a
/// debounced background compilation that raises <see cref="Changed"/>.
/// </summary>
/// <remarks>
/// <para>
/// MSBuild is found with <c>MSBuildLocator</c> (Visual Studio or the .NET SDK) and evaluates the project in
/// Roslyn's out-of-process build host, so the project's references, packages, analyzers and source generators (the
/// toolkit's own among them) are those the compiler sees. Only that project and the projects it references are
/// loaded, never the rest of a solution. Without an SDK, or when the evaluation fails, the ad-hoc workspace takes
/// over: the project folder's <c>.cs</c> files, the platform's reference assemblies, the restored packages'
/// compile assets and analyzers (<c>obj/project.assets.json</c>) and the toolkit; <see cref="Status"/> says so.
/// </para>
/// <para>
/// The workspace never writes a file. Edits are held as unsaved text until <see cref="Revert"/> drops them; saving is
/// the designer's business. Consumers take <see cref="DesignSnapshot"/>s and never touch MSBuild. <see cref="Changed"/>
/// is raised on a pool thread; a view marshals it to its UI thread.
/// </para>
/// <para>
/// Roslyn composes its services with MEF, which reflects over its own assemblies. That happens inside this tool
/// only: the no-reflection rule covers the toolkit and applications, and neither references this assembly.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using var workspace = await DesignWorkspace.LoadAsync("App/App.csproj");
/// workspace.UpdateText("App/MyForm.cs", editor.Text);
/// var snapshot = await workspace.GetSnapshotAsync("App/MyForm.cs");
/// var symbol = snapshot?.SemanticModel.GetSymbolInfo(node).Symbol;
/// </code>
/// </example>
public sealed class DesignWorkspace : IDisposable {
  private static readonly StringComparer _PathComparer = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
  private static readonly object _LocatorGate = new();
  private static string? _registeredMSBuild;

  private readonly object _gate = new();
  private readonly Workspace _workspace;
  private readonly ProjectId _projectId;
  private readonly TimeSpan _debounce;
  private readonly HashSet<string> _pending = new(_PathComparer);
  private Solution _solution;
  private int _version;
  private CancellationTokenSource? _compile;
  private Task _idle = Task.CompletedTask;
  private bool _disposed;

  private DesignWorkspace(Workspace workspace, ProjectId projectId, DesignWorkspaceKind kind, string? projectPath, string status, IReadOnlyList<string> loadDiagnostics, TimeSpan debounce) {
    _workspace = workspace;
    _projectId = projectId;
    _solution = workspace.CurrentSolution;
    _debounce = debounce;
    this.Kind = kind;
    this.ProjectPath = projectPath;
    this.Status = status;
    this.LoadDiagnostics = loadDiagnostics;
  }

  /// <summary>How the projects were loaded.</summary>
  public DesignWorkspaceKind Kind { get; }

  /// <summary>Whether the workspace was assembled without MSBuild, so references and settings may differ from the build's.</summary>
  public bool IsReducedAccuracy => this.Kind == DesignWorkspaceKind.AdHoc;

  /// <summary>The <c>.csproj</c>, or <see langword="null"/> for a folder without one.</summary>
  public string? ProjectPath { get; }

  /// <summary>A one-line description for the status bar: how the project was loaded and, for the ad-hoc workspace, why and what that costs.</summary>
  public string Status { get; }

  /// <summary>What went wrong or was skipped while loading (MSBuild's evaluation messages, unreadable files).</summary>
  public IReadOnlyList<string> LoadDiagnostics { get; }

  /// <summary>The Roslyn workspace, for its language services (<c>CompletionService.GetService</c>, <c>Formatter</c>, …).</summary>
  public Workspace Workspace => _workspace;

  /// <summary>Increments with every <see cref="UpdateText"/> and <see cref="Revert"/>.</summary>
  public int Version {
    get {
      lock (_gate)
        return _version;
    }
  }

  /// <summary>The whole workspace with every unsaved edit.</summary>
  public Solution CurrentSolution {
    get {
      lock (_gate)
        return _solution;
    }
  }

  /// <summary>The designed project with every unsaved edit.</summary>
  public Project Project => this.CurrentSolution.GetProject(_projectId)!;

  /// <summary>Raised on a pool thread when the background compilation of the latest edits finished.</summary>
  public event EventHandler<DesignWorkspaceChangedEventArgs>? Changed;

  /// <summary>
  /// Loads a project with MSBuild, or a project or folder ad hoc when MSBuild is unavailable or fails; see the type's
  /// remarks.
  /// </summary>
  /// <param name="path">The <c>.csproj</c>, or a folder whose <c>.cs</c> files make an ad-hoc project.</param>
  /// <param name="options">The options; <see langword="null"/> for the defaults.</param>
  /// <param name="cancellationToken">Cancels the load.</param>
  /// <returns>The loaded workspace; its <see cref="Status"/> says how it was loaded.</returns>
  /// <exception cref="FileNotFoundException">Neither the project nor the folder exists.</exception>
  public static async Task<DesignWorkspace> LoadAsync(string path, DesignWorkspaceOptions? options = null, CancellationToken cancellationToken = default) {
    ArgumentException.ThrowIfNullOrEmpty(path);
    options ??= new();
    var full = Path.GetFullPath(path);
    var isProject = File.Exists(full) && full.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    if (!isProject && !Directory.Exists(full))
      throw new FileNotFoundException($"The project or folder '{path}' does not exist.", full);

    string reason;
    if (!isProject)
      reason = "the folder has no project";
    else if (!options.UseMSBuild)
      reason = "MSBuild is turned off";
    else if (!TryRegisterMSBuild(out var msbuild))
      reason = "no .NET SDK or Visual Studio with MSBuild was found";
    else {
      var loaded = await TryLoadWithMSBuildAsync(full, msbuild, options, cancellationToken).ConfigureAwait(false);
      if (loaded.Workspace is { } workspace)
        return workspace;

      reason = loaded.Failure!;
    }

    return LoadAdHoc(full, isProject, reason, options);
  }

  /// <summary>Pushes the unsaved text of a file; a <c>.cs</c> file the project does not have yet is added to it.</summary>
  /// <param name="filePath">The file.</param>
  /// <param name="text">Its whole text as the editor holds it.</param>
  public void UpdateText(string filePath, string text) {
    ArgumentException.ThrowIfNullOrEmpty(filePath);
    ArgumentNullException.ThrowIfNull(text);
    var full = Path.GetFullPath(filePath);
    lock (_gate) {
      ObjectDisposedException.ThrowIf(_disposed, this);
      var source = SourceText.From(text);
      var ids = this.DocumentIds(full);
      if (ids.Length == 0) {
        var id = DocumentId.CreateNewId(_projectId, full);
        _solution = _solution.AddDocument(id, Path.GetFileName(full), source, filePath: full);
      } else
        _solution = _solution.WithDocumentText(ids, source, PreservationMode.PreserveIdentity);

      this.Edited(full);
    }
  }

  /// <summary>
  /// Pushes the text of a project's additional file (a <c>.resx</c> the source generators read), so the
  /// generated code follows; a file the project does not have as one is ignored.
  /// </summary>
  /// <returns>Whether a project has the file.</returns>
  public bool UpdateAdditionalText(string filePath, string text) {
    ArgumentException.ThrowIfNullOrEmpty(filePath);
    ArgumentNullException.ThrowIfNull(text);
    var full = Path.GetFullPath(filePath);
    lock (_gate) {
      ObjectDisposedException.ThrowIf(_disposed, this);
      var ids = this.DocumentIds(full).Where(id => _solution.GetAdditionalDocument(id) is not null).ToList();
      if (ids.Count == 0)
        return false;

      foreach (var id in ids)
        _solution = _solution.WithAdditionalDocumentText(id, SourceText.From(text), PreservationMode.PreserveIdentity);

      this.Edited(full);
      return true;
    }
  }

  /// <summary>Drops the unsaved text of a file: the file's text on disk comes back, or a file added by <see cref="UpdateText"/> that was never saved leaves.</summary>
  /// <param name="filePath">The file.</param>
  public void Revert(string filePath) {
    ArgumentException.ThrowIfNullOrEmpty(filePath);
    var full = Path.GetFullPath(filePath);
    lock (_gate) {
      ObjectDisposedException.ThrowIf(_disposed, this);
      var ids = this.DocumentIds(full);
      if (ids.Length == 0)
        return;

      if (File.Exists(full)) {
        var source = SourceText.From(ReadFile(full) ?? "");
        _solution = _solution.WithDocumentText(ids, source, PreservationMode.PreserveIdentity);
      } else if (_workspace.CurrentSolution.GetDocumentIdsWithFilePath(full).IsEmpty)
        _solution = _solution.RemoveDocuments(ids);

      this.Edited(full);
    }
  }

  /// <summary>The document of a file at the current version, or <see langword="null"/> when no project has it.</summary>
  /// <param name="filePath">The file.</param>
  /// <returns>The document of the designed project when it has the file, else that of the first referenced project that does.</returns>
  public Document? FindDocument(string filePath) {
    ArgumentException.ThrowIfNullOrEmpty(filePath);
    var full = Path.GetFullPath(filePath);
    lock (_gate) {
      var ids = this.DocumentIds(full);
      if (ids.Length == 0)
        return null;

      foreach (var id in ids)
        if (id.ProjectId == _projectId)
          return _solution.GetDocument(id);

      return _solution.GetDocument(ids[0]);
    }
  }

  /// <summary>The snapshot of a file at the current version: document, text and semantic model.</summary>
  /// <param name="filePath">The file.</param>
  /// <param name="cancellationToken">Cancels the compilation.</param>
  /// <returns>The snapshot, or <see langword="null"/> when no project has the file.</returns>
  public async Task<DesignSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default) {
    int version;
    lock (_gate)
      version = _version;

    if (this.FindDocument(filePath) is not { } document)
      return null;

    var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
    var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
    return model is null ? null : new DesignSnapshot(document, text, model, version);
  }

  /// <summary>Completes once no background compilation is pending (tests and batch tools wait on it).</summary>
  /// <returns>A task that completes when the latest edit's compilation ran or was superseded by none.</returns>
  public async Task WhenIdleAsync() {
    while (true) {
      Task idle;
      lock (_gate)
        idle = _idle;

      try {
        await idle.ConfigureAwait(false);
      } catch (OperationCanceledException) {
      }

      lock (_gate)
        if (ReferenceEquals(idle, _idle))
          return;
    }
  }

  /// <summary>Cancels the background compilation and releases the Roslyn workspace (and MSBuild's build host).</summary>
  public void Dispose() {
    lock (_gate) {
      if (_disposed)
        return;

      _disposed = true;
      _compile?.Cancel();
      _compile?.Dispose();
      _compile = null;
    }

    _workspace.Dispose();
  }

  private ImmutableArray<DocumentId> DocumentIds(string fullPath) => _solution.GetDocumentIdsWithFilePath(fullPath);

  // Under _gate: the next version, and a fresh debounced compilation that supersedes the pending one.
  private void Edited(string fullPath) {
    ++_version;
    _pending.Add(fullPath);
    _compile?.Cancel();
    _compile?.Dispose();
    _compile = new CancellationTokenSource();
    // The next keystroke can dispose the source before the queued delegate even starts.
    var token = _compile.Token;
    var version = _version;
    var solution = _solution;
    _idle = Task.Run(() => this.CompileAsync(solution, version, token), token);
  }

  private async Task CompileAsync(Solution solution, int version, CancellationToken cancellationToken) {
    await Task.Delay(_debounce, cancellationToken).ConfigureAwait(false);
    if (solution.GetProject(_projectId) is { } project)
      await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);

    string[] files;
    lock (_gate) {
      if (cancellationToken.IsCancellationRequested || version != _version)
        return;

      files = [.. _pending];
      _pending.Clear();
    }

    this.Changed?.Invoke(this, new(version, files));
  }

  private static string? ReadFile(string path) {
    try {
      return File.ReadAllText(path);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      return null;
    }
  }

  #region MSBuild

  // MSBuild's assemblies come from the SDK the locator finds, once per process; later loads reuse that one.
  private static bool TryRegisterMSBuild(out string description) {
    lock (_LocatorGate) {
      if (_registeredMSBuild is { } registered) {
        description = registered;
        return true;
      }

      try {
        if (MSBuildLocator.IsRegistered) {
          description = _registeredMSBuild = "MSBuild";
          return true;
        }

        var instance = MSBuildLocator.QueryVisualStudioInstances().OrderByDescending(i => i.Version).FirstOrDefault();
        if (instance is null) {
          description = "";
          return false;
        }

        MSBuildLocator.RegisterInstance(instance);
        description = _registeredMSBuild = $"MSBuild {instance.Version} ({instance.Name})";
        return true;
      } catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException) {
        description = "";
        return false;
      }
    }
  }

  private static async Task<(DesignWorkspace? Workspace, string? Failure)> TryLoadWithMSBuildAsync(string projectPath, string msbuild, DesignWorkspaceOptions options, CancellationToken cancellationToken) {
    var properties = options.Properties?.ToDictionary(p => p.Key, p => p.Value) ?? [];
    var workspace = MSBuildWorkspace.Create(properties);
    List<string> diagnostics = [];
    _ = workspace.RegisterWorkspaceFailedHandler(e => {
      lock (diagnostics)
        diagnostics.Add(e.Diagnostic.Message);
    });

    try {
      var watch = Stopwatch.StartNew();
      var project = await workspace.OpenProjectAsync(projectPath, cancellationToken: cancellationToken).ConfigureAwait(false);
      if (project.Language != LanguageNames.CSharp) {
        workspace.Dispose();
        return (null, "the project is not a C# project");
      }

      var status = $"{Path.GetFileName(projectPath)} loaded with {msbuild} in {watch.Elapsed.TotalSeconds:0.0} s.";
      lock (diagnostics)
        return (new DesignWorkspace(workspace, project.Id, DesignWorkspaceKind.MSBuild, projectPath, status, [.. diagnostics], options.Debounce), null);
    } catch (OperationCanceledException) {
      workspace.Dispose();
      throw;
    } catch (Exception e) when (e is not OutOfMemoryException) {
      workspace.Dispose();
      return (null, $"MSBuild could not load the project ({e.Message.TrimEnd('.')})");
    }
  }

  #endregion

  #region Ad hoc

  private static DesignWorkspace LoadAdHoc(string path, bool isProject, string reason, DesignWorkspaceOptions options) {
    var folder = isProject ? Path.GetDirectoryName(path)! : path;
    var name = isProject ? Path.GetFileNameWithoutExtension(path) : Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    List<string> diagnostics = [];

    var parse = new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse);
    var compilation = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, allowUnsafe: true);
    var projectId = ProjectId.CreateNewId(name);

    List<DocumentInfo> documents = [];
    foreach (var file in ProjectCatalog.Sources(isProject ? path : Path.Combine(folder, name + ".csproj"))) {
      if (ReadFile(file) is not { } text) {
        diagnostics.Add($"'{file}' could not be read.");
        continue;
      }

      documents.Add(DocumentInfo.Create(DocumentId.CreateNewId(projectId, file), Path.GetFileName(file),
        loader: TextLoader.From(TextAndVersion.Create(SourceText.From(text), VersionStamp.Create(), file)), filePath: file));
    }

    // The SDK's implicit usings; a project without them still compiles, the extra usings are harmless.
    documents.Add(DocumentInfo.Create(DocumentId.CreateNewId(projectId), "ImplicitUsings.g.cs",
      loader: TextLoader.From(TextAndVersion.Create(SourceText.From("""
        global using global::System;
        global using global::System.Collections.Generic;
        global using global::System.IO;
        global using global::System.Linq;
        global using global::System.Threading;
        global using global::System.Threading.Tasks;
        """), VersionStamp.Create()))));

    var references = ProjectCatalog.PlatformReferences(isProject ? path : null, options.AdditionalReferences);
    List<AnalyzerReference> analyzers = [];
    var loader = new AnalyzerLoader();
    foreach (var analyzer in (isProject ? ProjectCatalog.PackageAnalyzers(path) : []).Concat(options.AdditionalAnalyzers).Distinct(_PathComparer))
      if (File.Exists(analyzer))
        analyzers.Add(new AnalyzerFileReference(analyzer, loader));
      else
        diagnostics.Add($"The analyzer '{analyzer}' does not exist.");

    // The project's AdditionalFiles (its .resx files), so the source generators see what MSBuild would give them.
    List<DocumentInfo> additional = [];
    if (isProject)
      foreach (var file in ProjectCatalog.AdditionalFiles(path))
        if (ReadFile(file) is { } text)
          additional.Add(DocumentInfo.Create(DocumentId.CreateNewId(projectId, file), Path.GetFileName(file),
            loader: TextLoader.From(TextAndVersion.Create(SourceText.From(text), VersionStamp.Create(), file)), filePath: file));

    var workspace = new AdhocWorkspace(MefHostServices.DefaultHost);
    workspace.AddProject(ProjectInfo.Create(projectId, VersionStamp.Create(), name, name, LanguageNames.CSharp,
      filePath: isProject ? path : null, compilationOptions: compilation, parseOptions: parse,
      documents: documents, metadataReferences: references, analyzerReferences: analyzers, additionalDocuments: additional)
      .WithAnalyzerConfigDocuments(EditorConfigs(folder, projectId)));

    var status = $"{(isProject ? Path.GetFileName(path) : folder)} loaded without MSBuild ({reason}): references and settings are approximated, "
      + "so some symbols may not resolve.";
    return new DesignWorkspace(workspace, projectId, DesignWorkspaceKind.AdHoc, isProject ? path : null, status, diagnostics, options.Debounce);
  }

  /// <summary>
  /// The <c>.editorconfig</c> files from the project's folder up to the root (or to one marked <c>root = true</c>), as
  /// the SDK hands them to the compiler; formatting and the code style read their settings from these.
  /// </summary>
  private static List<DocumentInfo> EditorConfigs(string folder, ProjectId projectId) {
    List<DocumentInfo> configs = [];
    for (var current = new DirectoryInfo(Path.GetFullPath(folder)); current is not null; current = current.Parent) {
      var file = Path.Combine(current.FullName, ".editorconfig");
      if (!File.Exists(file) || ReadFile(file) is not { } text)
        continue;

      configs.Add(DocumentInfo.Create(DocumentId.CreateNewId(projectId, file), ".editorconfig",
        loader: TextLoader.From(TextAndVersion.Create(SourceText.From(text), VersionStamp.Create(), file)), filePath: file));
      if (IsRootConfig(text))
        break;
    }

    return configs;
  }

  /// <summary>Whether an <c>.editorconfig</c> says <c>root = true</c> before its first section.</summary>
  internal static bool IsRootConfig(string text) {
    foreach (var raw in text.Split('\n')) {
      var line = raw.Trim();
      if (line.StartsWith('['))
        return false;

      var equals = line.IndexOf('=');
      if (equals > 0 && line[..equals].Trim().Equals("root", StringComparison.OrdinalIgnoreCase))
        return line[(equals + 1)..].Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    return false;
  }

  /// <summary>
  /// Loads each analyzer and generator assembly in a context of its own folder, so its private dependencies resolve
  /// beside it while Roslyn and the platform stay the host's.
  /// </summary>
  private sealed class AnalyzerLoader : Microsoft.CodeAnalysis.IAnalyzerAssemblyLoader {
    private readonly Dictionary<string, FolderContext> _contexts = new(_PathComparer);

    public void AddDependencyLocation(string fullPath) {
    }

    public System.Reflection.Assembly LoadFromPath(string fullPath) {
      var folder = Path.GetDirectoryName(fullPath)!;
      FolderContext context;
      lock (_contexts)
        if (!_contexts.TryGetValue(folder, out context!))
          _contexts[folder] = context = new FolderContext(folder);

      return context.LoadFromAssemblyPath(fullPath);
    }

    private sealed class FolderContext(string folder) : System.Runtime.Loader.AssemblyLoadContext("analyzers: " + folder) {
      protected override System.Reflection.Assembly? Load(System.Reflection.AssemblyName name) {
        foreach (var host in Default.Assemblies)
          if (string.Equals(host.GetName().Name, name.Name, StringComparison.OrdinalIgnoreCase))
            return null;

        var beside = Path.Combine(folder, name.Name + ".dll");
        return File.Exists(beside) ? this.LoadFromAssemblyPath(beside) : null;
      }
    }
  }

  #endregion
}
