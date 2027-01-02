using System.Xml;
using System.Xml.Linq;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace Hawkynt.NativeForms.Design;

/// <summary>What the import does with a solution's own copy of the DataVisualization chart source (#1097).</summary>
public enum ChartSourceHandling {
  /// <summary>Leave the copy out unless other code uses a public member the copy added.</summary>
  Auto,

  /// <summary>Leave the copy out: the code that uses it converts to <c>Hawkynt.NativeForms.Charting</c>.</summary>
  Package,

  /// <summary>Convert the copy like the solution's own code, and leave the code that uses it on the copy's types.</summary>
  Convert,
}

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
  /// <c>0.0.0-local</c> for packages packed from a NativeForms checkout. Defaults to the versions released together with this importer, and
  /// for one built from a checkout to the last released set.</summary>
  public string? PackageVersion { get; init; }

  /// <summary>The set of toolkit packages to reference; those this importer was built with.</summary>
  internal ToolkitPackages Toolkit { get; init; } = ToolkitPackages.Current;

  /// <summary>The code page of sources that have no byte-order mark and are not valid UTF-8, unless their
  /// project sets <c>CodePage</c>. Defaults to Windows-1252, the ANSI code page of Western Windows systems.</summary>
  public int LegacyCodePage { get; init; } = 1252;

  /// <summary>Where WinForms mapping files come from (#473); defaults to the shipped files, the user's profile and
  /// the project's <c>.nativeforms/mappings</c> folder.</summary>
  public WinFormsMappingSources? Mappings { get; init; }

  /// <summary>What to do with a copy of the DataVisualization chart source in the solution (#1097).</summary>
  public ChartSourceHandling ChartSource { get; init; }
}

/// <summary>The project or solution to build, its projects and forms, and the changes made.</summary>
public sealed record ProjectImportResult(string EntryPoint, IReadOnlyList<string> Projects, IReadOnlyList<string> Forms,
    MigrationReport Report, string? BackupDirectory, bool AlreadyImported) {
  /// <summary>Which Visual Basic line each line of a converted file came from, the files named as the report names them (#620).</summary>
  internal IReadOnlyList<VisualBasic.VbLineMap> LineMaps { get; init; } = [];
}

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
    if (Directory.GetParent(root) is null)
      throw new ArgumentException("Select a project in its own folder.", nameof(input));

    var report = new MigrationReport();
    var single = ProjectConversion.IsView(entry);
    if (single && options.InPlace)
      throw new ArgumentException("Choose a separate output folder when importing a single view.");
    var graph = single ? new ProjectGraph(root) : await ProjectsAsync(entry, root, options.InPlace, report, options.LegacyCodePage, cancellationToken).ConfigureAwait(false);
    var source = graph.Base;
    if (Directory.GetParent(source) is not { } sourceParent)
      throw new ArgumentException("The selected projects have no common folder. Select them from their own folders.", nameof(input));
    var entryName = single ? Path.GetFileNameWithoutExtension(entry) + ".csproj" : Path.GetRelativePath(source, entry);
    if (VisualBasic.VisualBasicProject.IsVisualBasic(entryName))
      entryName = Path.ChangeExtension(entryName, ".csproj");
    List<string> projects = single ? [entryName] : graph.Projects.Select(p => Path.GetRelativePath(source, p)).ToList();
    var forms = new List<string>();
    List<VisualBasic.VbLineMap> convertedMaps = [];
    ProjectImportResult Result(string directory, string? backup = null, bool alreadyImported = false)
      => new(Path.Combine(directory, entryName), projects.Select(p => Path.Combine(directory, p)).ToArray(),
        forms.Select(p => Path.Combine(directory, p)).ToArray(), report, backup, alreadyImported) { LineMaps = convertedMaps };

    if (!single && projects.Count > 0 && projects.All(p => ProjectConversion.IsImported(Path.Combine(source, p), options.LegacyCodePage))) {
      report.Add(new(Path.GetFileName(entry), 0, "Project", MigrationOutcome.Mapped, "Already imported. No files changed."));
      return Result(source, alreadyImported: true);
    }

    // A copy that pulls in projects from outside the selected folder holds their common folder, so its
    // default place is next to that folder.
    var output = options.InPlace ? root : Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.OutputDirectory
      ?? Path.Combine(sourceParent.FullName, Path.GetFileNameWithoutExtension(entry) + ".NativeForms")));
    if (!options.InPlace) {
      var destinationPath = PhysicalDirectory(output);
      foreach (var folder in graph.Folders.Prepend(root)) {
        var sourcePath = PhysicalDirectory(folder);
        if (Within(sourcePath, destinationPath) || Within(destinationPath, sourcePath))
          throw new ArgumentException("Choose a destination outside the source folder.", nameof(options));
      }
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
        else if (Path.ChangeExtension(entry, ".cs") is var code && File.Exists(code) && !IsLink(code) && ViewCode.Belongs(code, entry))
          File.Copy(code, Path.Combine(stage, Path.GetFileName(code)));
        File.WriteAllText(Path.Combine(stage, entryName), "<Project />");
      } else {
        var encodings = options.InPlace ? null : report;
        CopySources(root, Under(original, Path.GetRelativePath(source, root)), root, null, report, encodings, options.LegacyCodePage, options.Progress, cancellationToken);
        foreach (var folder in graph.Folders)
          CopySources(folder, Under(original, Path.GetRelativePath(source, folder)), root, OwnFiles(root), report, encodings, options.LegacyCodePage, options.Progress, cancellationToken);
        foreach (var file in graph.Files) {
          var target = Path.Combine(original, Path.GetRelativePath(source, file));
          if (File.Exists(target))
            continue;
          Directory.CreateDirectory(Path.GetDirectoryName(target)!);
          if (encodings is not null && SourceEncoding.IsText(file))
            SourceEncoding.Stage(file, target, Path.GetRelativePath(root, file), options.LegacyCodePage, encodings);
          else
            File.Copy(file, target);
        }
      }
      // The backup keeps the original bytes. Only the staged copy is converted to UTF-8.
      if (options.InPlace)
        CopySources(original, stage, original, null, null, report, options.LegacyCodePage, null, cancellationToken);
      var staged = new MigrationReport();
      var lineMaps = new Dictionary<string, VisualBasic.VbLineMap>(Paths);
      projects = VisualBasic.VisualBasicProject.ConvertAll(stage, projects, staged, cancellationToken, lineMaps);
      var fromVisualBasic = staged.Items.Count;
      var chart = ChartSourceCopy.Resolve(stage, entryName, projects, options.ChartSource, staged, cancellationToken);
      if (chart is not null) {
        projects = projects.Except(chart.Projects, Paths).ToList();
        foreach (var project in chart.Projects)
          graph.References[Path.GetFullPath(Path.Combine(source, project))] = new(MigrationOutcome.Adjusted,
            $"The solution's own copy of the DataVisualization chart. {WinFormsMapping.ChartingPackage} replaces it.", Remove: true);
        await RemoveFromSolutionAsync(Path.Combine(stage, entryName), chart.Projects.Select(p => Path.Combine(stage, p)), cancellationToken).ConfigureAwait(false);
      }
      var solution = new ImportSolution(stage, projects, cancellationToken);
      foreach (var project in solution.Order(projects)) {
        cancellationToken.ThrowIfCancellationRequested();
        options.Progress?.Report(project);
        var done = new MigrationReport();
        var converted = forms.Count;
        try {
          var conversion = new ProjectConversion(stage, project, done, options.PackageVersion, solution, options.Mappings) {
            Source = Path.GetDirectoryName(Path.Combine(source, project)),
            References = graph.References,
            Toolkit = options.Toolkit,
          };
          using var shared = solution.Shared(project, done);
          conversion.Convert(forms, cancellationToken);
          shared.Complete();
        } catch (Exception e) when (e is not (OperationCanceledException or WinFormsMappingException) && (!single || e is UnreadableViewException)) {
          // One project that cannot be converted does not end the import: it stays as it was, with the reason.
          // A broken mapping file is the import's own input and still stops it, with its line.
          forms.RemoveRange(converted, forms.Count - converted);
          if (single) {
            // The copy of the view is all there is, and it has not changed.
            staged.Add(((UnreadableViewException)e).Item);
            continue;
          }

          var folder = Path.GetDirectoryName(project)!;
          Restore(Under(options.InPlace ? original : source, folder), Under(stage, folder), OwnFiles(root), OwnFiles(Under(stage, Path.GetRelativePath(source, root))),
            options.LegacyCodePage, cancellationToken);
          var (file, line) = Location(e, stage);
          staged.Add(new(file ?? project, line, e.GetType().Name, MigrationOutcome.NeedsAttention,
            $"The conversion stopped: {e.Message} The project was left as it was; none of it is converted."));
          continue;
        }
        foreach (var item in done.Items)
          if (!solution.AlreadyReported(item))
            staged.Add(item);
        solution.Converted(project);
      }
      var finalMaps = lineMaps.Count > 0 ? VisualBasic.VisualBasicProject.Follow(staged, fromVisualBasic, lineMaps) : [];
      // The conversion names files from the root of the copy. The report names them from the entry point's folder.
      string Relative(string file) => Paths.Equals(source, root) || Path.IsPathRooted(file) ? file : Path.GetRelativePath(root, Path.Combine(source, file));
      string? Rooted(string? place) => place?.LastIndexOf(':') is > 0 and var colon ? Relative(place[..colon]) + place[colon..] : place;
      convertedMaps = [.. finalMaps.Select(m => m with { VbFile = Relative(m.VbFile), CsFile = Relative(m.CsFile) })];
      foreach (var item in staged.Items)
        report.Add(item.File.Length == 0 || Path.IsPathRooted(item.File) || Paths.Equals(source, root) ? item
          : item with { File = Path.GetRelativePath(root, Path.Combine(source, item.File)), ConvertedTo = Rooted(item.ConvertedTo), ConvertedFrom = Rooted(item.ConvertedFrom) });

      cancellationToken.ThrowIfCancellationRequested();
      if (options.ReservedReportPath is { } reserved) {
        var path = Path.GetFullPath(reserved);
        if (Path.Exists(path) || Within(output, path) && Path.Exists(Path.Combine(stage, Path.GetRelativePath(output, path))))
          throw new IOException($"Choose a new report file. '{path}' is already in use.");
      }
      if (options.InPlace) {
        var backup = root + ".backup-" + Guid.NewGuid().ToString("N")[..12];
        Directory.Move(original, backup);
        ApplyChanges(stage, root, backup, chart?.Files ?? [], cancellationToken);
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

  private static string Under(string folder, string relative) => relative == "." ? folder : Path.Combine(folder, relative);

  /// <summary>Skips the folders that are not part of a project's own files: another project's, and any that holds the selected folder.</summary>
  private static Func<string, bool> OwnFiles(string selected)
    => folder => Within(folder, selected) || Directory.EnumerateFiles(folder, "*.csproj").Any();

  /// <summary>Where an exception points, relative to the root of the copy: the file and line of unreadable XML, or a missing file.</summary>
  private static (string? File, int Line) Location(Exception e, string stage) {
    if (e is UnreadableViewException view)
      return (view.Item.File, view.Item.Line);

    string? file = e switch {
      XmlException { SourceUri: { Length: > 0 } uri } when Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && parsed.IsFile => parsed.LocalPath,
      FileNotFoundException { FileName: { Length: > 0 } name } => name,
      _ => null,
    };
    if (file is not null)
      file = Within(stage, file) ? Path.GetRelativePath(stage, file) : null;
    return (file, e is XmlException xml ? xml.LineNumber : 0);
  }

  /// <summary>Puts a project's own files back as they were staged before a failed conversion, removing what it wrote.</summary>
  private static void Restore(string from, string to, Func<string, bool> skipSource, Func<string, bool> skipCopy, int codePage, CancellationToken token) {
    Clear(to);
    // Staged as before, in UTF-8; the encodings were reported then.
    CopySources(from, to, from, skipSource, null, new MigrationReport(), codePage, null, token);

    void Clear(string folder) {
      foreach (var file in Directory.EnumerateFiles(folder))
        File.Delete(file);
      foreach (var child in Directory.EnumerateDirectories(folder))
        if (!skipCopy(child)) {
          Clear(child);
          Directory.Delete(child);
        }
    }
  }

  /// <summary>The projects to convert and what comes with them from outside the selected folder.</summary>
  private sealed class ProjectGraph(string root) {
    /// <summary>The selected folder, or the common folder of it and everything pulled in from outside it.</summary>
    public string Base { get; set; } = root;

    /// <summary>Full paths of the C# projects to convert, the entry point's first.</summary>
    public List<string> Projects { get; } = [];

    /// <summary>Folders of projects outside the selected folder that are copied with it.</summary>
    public List<string> Folders { get; } = [];

    /// <summary>Single files outside the selected folder that a project includes or imports.</summary>
    public List<string> Files { get; } = [];

    /// <summary>What to do with a project reference, by the full path of the referenced project.</summary>
    public Dictionary<string, ReferenceDecision> References { get; } = new(Paths);
  }

  // Projects and files outside the selected folder:
  // - a project that exists is copied with its folder and converted too, at the same place relative to the
  //   selected folder, so its references keep working; the copy's root is the common folder of all of them;
  //   an in-place import leaves it where it is, unconverted, and reports it;
  // - a single file a project includes or imports (a linked source, a shared .props) is copied alone;
  // - a referenced project that does not exist is removed with a report, so the converted project builds;
  //   a project of WinForms itself (System.Windows.Forms.csproj in a dotnet/winforms checkout) is removed
  //   because NativeForms replaces it.
  private static async Task<ProjectGraph> ProjectsAsync(string entry, string root, bool inPlace, MigrationReport report, int codePage, CancellationToken token) {
    var graph = new ProjectGraph(root);
    var seen = new HashSet<string>(Paths);
    var solution = false;
    if (Path.GetExtension(entry).ToLowerInvariant() is ".csproj" or ".vbproj")
      Add(entry, null);
    else if (Path.GetExtension(entry).EndsWith("proj", StringComparison.OrdinalIgnoreCase))
      report.Add(new(Path.GetFileName(entry), 0, "Project", MigrationOutcome.NeedsAttention, "Only C# and Visual Basic projects can be converted. This project was left unchanged."));
    else {
      solution = true;
      var serializer = SolutionSerializers.GetSerializerByMoniker(entry)
        ?? throw new ArgumentException("Choose a .csproj, .vbproj, .sln or .slnx file.", nameof(entry));
      var model = await serializer.OpenAsync(entry, token).ConfigureAwait(false);
      foreach (var project in model.SolutionProjects)
        Add(Resolve(root, project.FilePath), null);
    }

    // Follow references even when the solution omits a helper project. A cycle is visited once.
    var unreadable = new List<string>();
    for (var i = 0; i < graph.Projects.Count; ++i) {
      token.ThrowIfCancellationRequested();
      var project = graph.Projects[i];
      XElement xml;
      try {
        xml = SourceEncoding.LoadXml(project, codePage, LoadOptions.SetLineInfo);
      } catch (XmlException e) when (!Paths.Equals(project, entry)) {
        // Another project of the import that is not XML stays as it is; the selected one ends the import.
        unreadable.Add(project);
        report.Add(new(Path.GetRelativePath(root, project), e.LineNumber, nameof(XmlException), MigrationOutcome.NeedsAttention,
          $"Not readable as an MSBuild project: {e.Message} It was left unchanged."));
        continue;
      }
      xml = VisualStudioProject.AsMsBuild(xml, root, project);
      foreach (var reference in xml.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
        if ((string?)reference.Attribute("Include") is { } path && !path.Contains("$(", StringComparison.Ordinal))
          Add(Resolve(Path.GetDirectoryName(project)!, path), project);
    }

    graph.Projects.RemoveAll(unreadable.Contains);
    if (graph.Projects.Count == 0 && solution && unreadable.Count == 0)
      report.Add(new(Path.GetFileName(entry), 0, "Project", MigrationOutcome.NeedsAttention, "The solution contains no C# or Visual Basic projects. Nothing was converted."));
    if (!inPlace)
      foreach (var project in graph.Projects)
        PullInFiles(project);
    foreach (var path in graph.Folders.Concat(graph.Files.Select(f => Path.GetDirectoryName(f)!)))
      graph.Base = Common(graph.Base, path);
    return graph;

    void Add(string path, string? referrer) {
      if (!seen.Add(path))
        return;
      var outside = !Within(root, path);
      if (referrer is not null && IsWinFormsItself(path)) {
        graph.References[path] = new(MigrationOutcome.Adjusted, "A project of WinForms itself. NativeForms replaces it.", Remove: true);
        return;
      }
      if (!File.Exists(path)) {
        if (referrer is null && !outside)
          throw new InvalidDataException($"The referenced project '{Path.GetRelativePath(root, path)}' is missing or is a link.");
        if (referrer is null)
          report.Add(new(Path.GetFileName(entry), 0, Path.GetRelativePath(root, path), MigrationOutcome.NeedsAttention, "The project does not exist. It was not converted."));
        else
          graph.References[path] = new(MigrationOutcome.NeedsAttention,
            "The referenced project does not exist. Removed so the project builds; add the project and import its solution, or replace what it provided.", Remove: true);
        return;
      }
      RejectLinkedParents(outside ? Common(root, path) : root, Path.GetDirectoryName(path)!);
      if (IsLink(path))
        throw new InvalidDataException($"The referenced project '{Path.GetRelativePath(root, path)}' is missing or is a link.");

      var relative = Path.GetRelativePath(root, path);
      var convertible = path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || VisualBasic.VisualBasicProject.IsVisualBasic(path);
      if (outside && inPlace) {
        if (referrer is null)
          report.Add(new(Path.GetFileName(entry), 0, relative, MigrationOutcome.NeedsAttention,
            "Outside the selected folder. An in-place import leaves it unconverted; import its own folder or a solution above both."));
        else
          graph.References[path] = new(MigrationOutcome.NeedsAttention,
            "Outside the selected folder. It still points at the original project, which an in-place import leaves unconverted.", Remove: false);
        return;
      }
      if (outside) {
        var folder = Path.GetDirectoryName(path)!;
        if (!graph.Folders.Contains(folder, Paths))
          graph.Folders.Add(folder);
        report.Add(new(relative, 0, "Project", convertible ? MigrationOutcome.Adjusted : MigrationOutcome.NeedsAttention, convertible
          ? "Copied from outside the selected folder with its folder and converted with the import."
          : "Copied unchanged from outside the selected folder. Only C# and Visual Basic projects can be converted."));
      }
      if (!convertible) {
        if (!outside)
          report.Add(new(relative, 0, "Project", MigrationOutcome.NeedsAttention, "Only C# and Visual Basic projects can be converted. This project was left unchanged."));
        return;
      }
      graph.Projects.Add(path);
    }

    void PullInFiles(string project) {
      var folder = Path.GetDirectoryName(project)!;
      foreach (var element in VisualStudioProject.AsMsBuild(SourceEncoding.LoadXml(project, codePage), root, project).Descendants()) {
        var attribute = element.Name.LocalName switch {
          "Compile" or "EmbeddedResource" or "None" or "Content" or "Page" or "Resource" or "ApplicationDefinition" => "Include",
          "Import" => "Project",
          _ => null,
        };
        if (attribute is null || (string?)element.Attribute(attribute) is not { } value)
          continue;
        foreach (var part in value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
          if (part.Contains('*', StringComparison.Ordinal) || part.Contains("$(", StringComparison.Ordinal) || part.Contains("%(", StringComparison.Ordinal)
              || part.Contains("@(", StringComparison.Ordinal))
            continue;
          var file = Resolve(folder, part);
          if (Within(root, file) || graph.Folders.Any(f => Within(f, file)) || graph.Files.Contains(file, Paths)
              || !File.Exists(file) || IsLink(file))
            continue;
          RejectLinkedParents(Common(root, file), Path.GetDirectoryName(file)!);
          graph.Files.Add(file);
          report.Add(new(Path.GetRelativePath(root, file), 0, "File", MigrationOutcome.Adjusted,
            $"Copied from outside the selected folder: {Path.GetFileName(project)} {(attribute == "Project" ? "imports" : "includes")} it."));
        }
      }
    }
  }

  /// <summary>The innermost folder that holds both paths.</summary>
  private static string Common(string folder, string path) {
    while (!Within(folder, path) && Directory.GetParent(folder) is { } parent)
      folder = parent.FullName;
    return folder;
  }

  // dotnet/winforms references its own assemblies as projects, under the framework's names; some are facades.
  private static readonly HashSet<string> WinFormsProjects = new(StringComparer.OrdinalIgnoreCase) {
    "Accessibility", "Microsoft.VisualBasic.Forms", "System.Design", "System.Drawing", "System.Drawing.Common", "System.Drawing.Design",
    "System.Private.Windows.Core", "System.Private.Windows.GdiPlus", "System.Windows.Forms", "System.Windows.Forms.Analyzers",
    "System.Windows.Forms.Analyzers.CSharp", "System.Windows.Forms.Analyzers.VisualBasic", "System.Windows.Forms.Design",
    "System.Windows.Forms.Design.Editors", "System.Windows.Forms.Primitives", "System.Windows.Forms.PrivateSourceGenerators",
  };

  internal static bool IsWinFormsItself(string project) {
    var name = Path.GetFileNameWithoutExtension(project);
    return WinFormsProjects.Contains(name.EndsWith(".Facade", StringComparison.OrdinalIgnoreCase) ? name[..^".Facade".Length] : name);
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

  /// <summary>
  /// Copies a source folder without the folders <paramref name="skipFolder"/> names (see <see cref="OwnFiles"/>).
  /// Links are skipped and reported relative to <paramref name="reportRoot"/>. With <paramref name="encodings"/>,
  /// text files are staged as UTF-8 and each re-encoded file is reported there; a project's <c>CodePage</c>
  /// applies to its folder and below.
  /// </summary>
  private static void CopySources(string root, string output, string reportRoot, Func<string, bool>? skipFolder, MigrationReport? report, MigrationReport? encodings,
      int codePage, IProgress<string>? progress, CancellationToken token) {
    Directory.CreateDirectory(output);
    Visit(root, codePage);

    void Visit(string directory, int codePage) {
      if (encodings is not null && Directory.EnumerateFiles(directory, "*.csproj").Concat(Directory.EnumerateFiles(directory, "*.vbproj")).Order(StringComparer.Ordinal).FirstOrDefault() is { } project)
        codePage = SourceEncoding.ProjectCodePage(project, codePage);
      foreach (var file in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal)) {
        token.ThrowIfCancellationRequested();
        var name = Path.GetFileName(file);
        var relative = Path.GetRelativePath(reportRoot, file);
        if (name is ".git" or ".svn" or ".hg" or ".vs" or ".idea")
          continue;
        var attributes = File.GetAttributes(file);
        if ((attributes & FileAttributes.ReparsePoint) != 0) {
          report?.Add(new(relative, 0, "Link", MigrationOutcome.NeedsAttention, "Skipped a file or directory link. Copy its contents explicitly if needed."));
          continue;
        }

        var target = Path.Combine(output, Path.GetRelativePath(root, file));
        if ((attributes & FileAttributes.Directory) != 0) {
          if (name.Equals("bin", StringComparison.OrdinalIgnoreCase) || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
              || name is "node_modules" or "packages")
            continue;
          if (skipFolder?.Invoke(file) == true)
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

  /// <summary>Takes projects the import leaves out off the selected solution's list.</summary>
  private static async Task RemoveFromSolutionAsync(string entry, IEnumerable<string> projects, CancellationToken token) {
    var left = projects.Select(Path.GetFullPath).ToHashSet(Paths);
    if (left.Count == 0 || SolutionSerializers.GetSerializerByMoniker(entry) is not { } serializer)
      return;

    var model = await serializer.OpenAsync(entry, token).ConfigureAwait(false);
    var listed = model.SolutionProjects.Where(p => left.Contains(Resolve(Path.GetDirectoryName(entry)!, p.FilePath))).ToList();
    if (listed.Count == 0)
      return;
    foreach (var project in listed)
      model.RemoveProject(project);
    await serializer.SaveAsync(entry, model, token).ConfigureAwait(false);
  }

  // removed: the files the conversion left out, relative to the root. Any other file missing from the stage was never staged.
  private static void ApplyChanges(string stage, string root, string backup, IReadOnlyCollection<string> removed, CancellationToken token) {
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
      // A file the staging itself made, from Visual Basic, is not in the originals.
      foreach (var relative in removed.Where(r => File.Exists(Path.Combine(backup, r)))) {
        token.ThrowIfCancellationRequested();
        var target = Path.Combine(root, relative);
        var original = Path.Combine(backup, relative);
        RejectLinkedParents(root, Path.GetDirectoryName(target)!);
        if (!File.Exists(target) || IsLink(target) || !Identical(target, original))
          throw new IOException($"'{relative}' changed during import. The backup is at '{backup}'.");
        File.Delete(target);
        applied.Push((target, original));
      }
      foreach (var relative in removed)
        ChartSourceCopy.DeleteEmptyFolders(root, Path.GetDirectoryName(Path.Combine(root, relative))!);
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
