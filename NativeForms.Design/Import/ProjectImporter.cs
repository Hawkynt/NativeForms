using System.Xml.Linq;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace Hawkynt.NativeForms.Design;

/// <summary>Destination and progress for a project or solution migration.</summary>
public sealed record ProjectImportOptions {
  /// <summary>A new or empty folder. Defaults to a sibling named after the input.</summary>
  public string? OutputDirectory { get; init; }

  /// <summary>Apply the staged conversion to the originals after making a separate backup.</summary>
  public bool InPlace { get; init; }

  /// <summary>A file the caller will write after building. Refuse collisions before publishing a conversion.</summary>
  public string? ReservedReportPath { get; init; }

  /// <summary>Receives the names of the files being processed.</summary>
  public IProgress<string>? Progress { get; init; }

  /// <summary>One version for every <c>Hawkynt.NativeForms</c> package the converted projects reference, such as
  /// <c>0.0.0-local</c> for packages packed from a NativeForms checkout. Defaults to the latest released set.</summary>
  public string? PackageVersion { get; init; }

  /// <summary>The code page of sources that have no byte-order mark and are not valid UTF-8, unless their
  /// project sets <c>CodePage</c>. Defaults to Windows-1252, the ANSI code page of Western Windows systems.</summary>
  public int LegacyCodePage { get; init; } = 1252;

  /// <summary>Where WinForms mapping files come from (#473); defaults to the shipped files, the user's profile and
  /// the project's <c>.nativeforms/mappings</c> folder.</summary>
  public WinFormsMappingSources? Mappings { get; init; }
}

/// <summary>The project or solution to build, its projects and forms, and the changes made.</summary>
public sealed record ProjectImportResult(string EntryPoint, IReadOnlyList<string> Projects, IReadOnlyList<string> Forms,
    MigrationReport Report, string? BackupDirectory, bool AlreadyImported);

/// <summary>
/// Converts a C# project or a solution to NativeForms without executing the source project's MSBuild
/// targets, constructors or resource code. Only a successfully converted tree is published.
/// </summary>
public static class ProjectImporter {
  internal static readonly StringComparer Paths = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

  /// <summary>Imports a .csproj, .vbproj, .sln or .slnx; Visual Basic projects are converted to C# first. A second import of the converted project does nothing.</summary>
  public static async Task<ProjectImportResult> ImportAsync(string input, ProjectImportOptions? options = null, CancellationToken cancellationToken = default) {
    ArgumentException.ThrowIfNullOrWhiteSpace(input);
    options ??= new();
    cancellationToken.ThrowIfCancellationRequested();
    if (options.InPlace && options.OutputDirectory is not null)
      throw new ArgumentException("Choose either an output directory or an in-place conversion.", nameof(options));

    var entry = Path.GetFullPath(input);
    var root = Path.GetDirectoryName(entry)!;
    if (!File.Exists(entry))
      throw new FileNotFoundException("The selected project or solution does not exist.", entry);
    if (Directory.GetParent(root) is not { } parent)
      throw new ArgumentException("Select a project in its own folder.", nameof(input));

    var report = new MigrationReport();
    var single = ProjectConversion.IsView(entry);
    if (single && options.InPlace)
      throw new ArgumentException("Choose a separate output folder when importing a single view.");
    var entryName = single || VisualBasic.VisualBasicProject.IsVisualBasic(entry) ? Path.GetFileNameWithoutExtension(entry) + ".csproj" : Path.GetFileName(entry);
    List<string> projects = single ? [entryName] : await ProjectsAsync(entry, root, report, options.LegacyCodePage, cancellationToken).ConfigureAwait(false);
    var forms = new List<string>();
    ProjectImportResult Result(string directory, string? backup = null, bool alreadyImported = false)
      => new(Path.Combine(directory, entryName), projects.Select(p => Path.Combine(directory, p)).ToArray(),
        forms.Select(p => Path.Combine(directory, p)).ToArray(), report, backup, alreadyImported);

    if (!single && projects.All(p => ProjectConversion.IsImported(Path.Combine(root, p), options.LegacyCodePage))) {
      report.Add(new(Path.GetFileName(entry), 0, "Project", MigrationOutcome.Mapped, "Already imported. No files changed."));
      return Result(root, alreadyImported: true);
    }

    var output = options.InPlace ? root : Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.OutputDirectory
      ?? Path.Combine(parent.FullName, Path.GetFileNameWithoutExtension(entry) + ".NativeForms")));
    if (!options.InPlace) {
      var sourcePath = PhysicalDirectory(root);
      var destinationPath = PhysicalDirectory(output);
      if (Within(sourcePath, destinationPath) || Within(destinationPath, sourcePath))
        throw new ArgumentException("Choose a destination outside the source folder.", nameof(options));
      if (File.Exists(output) || Directory.Exists(output) && (IsLink(output) || Directory.EnumerateFileSystemEntries(output).Any()))
        throw new IOException($"The destination '{output}' must be new or empty.");
    }

    var destinationParent = Directory.GetParent(output)!.FullName;
    Directory.CreateDirectory(destinationParent);
    var workspace = Directory.CreateDirectory(Path.Combine(destinationParent, ".nativeforms-" + Guid.NewGuid().ToString("N"))).FullName;
    try {
      var stage = Directory.CreateDirectory(Path.Combine(workspace, "converted")).FullName;
      var original = options.InPlace ? Directory.CreateDirectory(Path.Combine(workspace, "original")).FullName : stage;
      if (single) {
        if (IsLink(entry))
          throw new IOException("Select the original view instead of a file link.");
        File.Copy(entry, Path.Combine(stage, Path.GetFileName(entry)));
        if (File.Exists(entry + ".cs") && !IsLink(entry + ".cs"))
          File.Copy(entry + ".cs", Path.Combine(stage, Path.GetFileName(entry) + ".cs"));
        File.WriteAllText(Path.Combine(stage, entryName), "<Project />");
      } else
        CopySources(root, original, report, options.InPlace ? null : report, options.LegacyCodePage, options.Progress, cancellationToken);
      // The backup keeps the original bytes. Only the staged copy is converted to UTF-8.
      if (options.InPlace)
        CopySources(original, stage, null, report, options.LegacyCodePage, null, cancellationToken);
      projects = VisualBasic.VisualBasicProject.ConvertAll(stage, projects, report, cancellationToken);
      var solution = new ImportSolution(stage, projects, cancellationToken);
      foreach (var project in solution.Order(projects)) {
        cancellationToken.ThrowIfCancellationRequested();
        options.Progress?.Report(project);
        var conversion = new ProjectConversion(stage, project, report, options.PackageVersion, solution, options.Mappings);
        conversion.Convert(forms, cancellationToken);
        solution.Converted(project);
      }

      cancellationToken.ThrowIfCancellationRequested();
      if (options.ReservedReportPath is { } reserved) {
        var path = Path.GetFullPath(reserved);
        if (Path.Exists(path) || Within(output, path) && Path.Exists(Path.Combine(stage, Path.GetRelativePath(output, path))))
          throw new IOException($"Choose a new report file. '{path}' is already in use.");
      }
      if (options.InPlace) {
        var backup = root + ".backup-" + Guid.NewGuid().ToString("N")[..12];
        Directory.Move(original, backup);
        ApplyChanges(stage, root, backup, cancellationToken);
        return Result(root, backup);
      }

      // An existing directory is removed only if it is still empty. A concurrent writer
      // makes the operation fail before the rename and keeps all of their files.
      if (Directory.Exists(output))
        Directory.Delete(output);
      Directory.Move(stage, output);
      return Result(output);
    } finally {
      Directory.Delete(workspace, recursive: true);
    }
  }

  private static async Task<List<string>> ProjectsAsync(string entry, string root, MigrationReport report, int codePage, CancellationToken token) {
    var projects = new List<string>();
    if (Path.GetExtension(entry).ToLowerInvariant() is ".csproj" or ".vbproj")
      Add(entry);
    else {
      var serializer = SolutionSerializers.GetSerializerByMoniker(entry)
        ?? throw new ArgumentException("Choose a .csproj, .vbproj, .sln or .slnx file.", nameof(entry));
      var solution = await serializer.OpenAsync(entry, token).ConfigureAwait(false);
      foreach (var project in solution.SolutionProjects)
        Add(Resolve(root, project.FilePath));
    }

    // Follow references even when the solution omits a helper project. A cycle is visited once.
    for (var i = 0; i < projects.Count; ++i) {
      token.ThrowIfCancellationRequested();
      var project = Path.Combine(root, projects[i]);
      var xml = SourceEncoding.LoadXml(project, codePage);
      if (VisualStudioProject.Is(xml))
        xml = VisualStudioProject.ToMsBuild(xml, root, Path.GetDirectoryName(project)!, projects[i], null);
      foreach (var reference in xml.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
        if ((string?)reference.Attribute("Include") is { } path && !path.Contains("$(", StringComparison.Ordinal))
          Add(Resolve(Path.GetDirectoryName(project)!, path));
    }

    if (projects.Count == 0)
      throw new InvalidDataException("The solution contains no C# or Visual Basic projects.");
    return projects;

    void Add(string path) {
      if (!Within(root, path))
        throw new InvalidDataException($"'{path}' is outside the selected folder. Import the containing solution instead.");
      var relative = Path.GetRelativePath(root, path);
      if (!path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) && !VisualBasic.VisualBasicProject.IsVisualBasic(path)) {
        report.Add(new(relative, 0, "Project", MigrationOutcome.NeedsAttention, "Only C# and Visual Basic projects can be converted. This project was left unchanged."));
        return;
      }

      if (projects.Contains(relative, Paths))
        return;
      RejectLinkedParents(root, Path.GetDirectoryName(path)!);
      if (!File.Exists(path) || IsLink(path))
        throw new InvalidDataException($"The referenced project '{relative}' is missing or is a link.");
      projects.Add(relative);
    }
  }

  internal static string Resolve(string folder, string path)
    => Path.GetFullPath(path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar), folder);

  internal static bool Within(string root, string path) {
    var relative = Path.GetRelativePath(root, path);
    return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
  }

  private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

  /// <summary>Make a compiler path relative to the output, including when MSBuild resolved a linked ancestor.</summary>
  public static string RelativeDiagnosticPath(string folder, string file) {
    if (!Within(folder, file)) {
      var physical = PhysicalDirectory(folder);
      if (Within(physical, file))
        return Path.GetRelativePath(physical, file);
    }

    return Path.GetRelativePath(folder, file);
  }

  // Resolve existing ancestors for the overlap check. System temp folders themselves can
  // be aliases (e.g. /var on macOS), but links below the source root must never be followed.
  private static string PhysicalDirectory(string path, int depth = 0) {
    if (depth > 40)
      throw new IOException($"Too many nested directory links in '{path}'.");

    var current = Path.GetPathRoot(path)!;
    foreach (var part in path[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)) {
      current = Path.Combine(current, part);
      if (Directory.Exists(current) && IsLink(current)) {
        // ResolveLinkTarget follows the last component. Its absolute target may still
        // start with a link, for example /var inside a macOS temporary directory.
        var target = Directory.ResolveLinkTarget(current, returnFinalTarget: true)!.FullName;
        current = PhysicalDirectory(target, depth + 1);
      }
    }
    return current;
  }

  private static void RejectLinkedParents(string root, string folder) {
    for (var directory = new DirectoryInfo(folder); directory is not null && !Paths.Equals(root, directory.FullName); directory = directory.Parent)
      if (directory.Exists && directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
        throw new IOException($"The path '{folder}' crosses a directory link. Use its real path for conversion.");
  }

  /// <summary>Copies the sources. With <paramref name="encodings"/>, text files are staged as UTF-8 and each
  /// re-encoded file is reported there; a project's <c>CodePage</c> applies to its folder and below.</summary>
  private static void CopySources(string root, string output, MigrationReport? report, MigrationReport? encodings, int codePage,
      IProgress<string>? progress, CancellationToken token) {
    Visit(root, codePage);

    void Visit(string directory, int codePage) {
      if (encodings is not null && Directory.EnumerateFiles(directory, "*.csproj").Concat(Directory.EnumerateFiles(directory, "*.vbproj")).Order(StringComparer.Ordinal).FirstOrDefault() is { } project)
        codePage = SourceEncoding.ProjectCodePage(project, codePage);
      foreach (var file in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal)) {
        token.ThrowIfCancellationRequested();
        var name = Path.GetFileName(file);
        var relative = Path.GetRelativePath(root, file);
        if (name is ".git" or ".svn" or ".hg" or ".vs" or ".idea")
          continue;
        var attributes = File.GetAttributes(file);
        if ((attributes & FileAttributes.ReparsePoint) != 0) {
          report?.Add(new(relative, 0, "Link", MigrationOutcome.NeedsAttention, "Skipped a file or directory link. Copy its contents explicitly if needed."));
          continue;
        }

        var target = Path.Combine(output, relative);
        if ((attributes & FileAttributes.Directory) != 0) {
          if (name.Equals("bin", StringComparison.OrdinalIgnoreCase) || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
              || name is "node_modules" or "packages")
            continue;
          Directory.CreateDirectory(target);
          Visit(file, codePage);
        } else {
          progress?.Report(relative);
          if (encodings is not null && SourceEncoding.IsText(file))
            SourceEncoding.Stage(file, target, relative, codePage, encodings);
          else
            File.Copy(file, target);
        }
      }
    }
  }

  private static void ApplyChanges(string stage, string root, string backup, CancellationToken token) {
    var applied = new Stack<(string Path, string Original)>();
    try {
      foreach (var file in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories)) {
        token.ThrowIfCancellationRequested();
        var relative = Path.GetRelativePath(stage, file);
        var target = Path.Combine(root, relative);
        var original = Path.Combine(backup, relative);
        if (File.Exists(original) && Identical(file, original))
          continue;

        RejectLinkedParents(root, Path.GetDirectoryName(target)!);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (File.Exists(target) != File.Exists(original) || File.Exists(target) && (IsLink(target) || !Identical(target, original)))
          throw new IOException($"'{relative}' changed during import. The backup is at '{backup}'.");
        File.Move(file, target, overwrite: File.Exists(original));
        applied.Push((target, original));
      }
    } catch {
      while (applied.TryPop(out var change)) {
        if (File.Exists(change.Original))
          File.Copy(change.Original, change.Path, overwrite: true);
        else
          File.Delete(change.Path);
      }
      throw;
    }
  }

  private static bool Identical(string a, string b) {
    using var first = File.OpenRead(a);
    using var second = File.OpenRead(b);
    if (first.Length != second.Length)
      return false;
    Span<byte> left = stackalloc byte[4096];
    Span<byte> right = stackalloc byte[4096];
    while (first.ReadAtLeast(left, left.Length, throwOnEndOfStream: false) is var length && length > 0) {
      second.ReadExactly(right[..length]);
      if (!left[..length].SequenceEqual(right[..length]))
        return false;
    }
    return true;
  }
}
