using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

internal sealed record ImportRequest(string Input, string? OutputDirectory = null, bool InPlace = false, string? ReportPath = null, bool Build = true, string? PackageVersion = null) {
  /// <summary>Mapping files or folders read over the shipped, profile and project ones (<c>--mapping</c>, #473).</summary>
  public IReadOnlyList<string> Mappings { get; init; } = [];

  /// <summary>The code page of sources without a byte-order mark that are not UTF-8 and whose project sets no
  /// <c>CodePage</c> (<c>--code-page</c>, #600); <see langword="null"/>: the importer's default, Windows-1252.</summary>
  public int? LegacyCodePage { get; init; }

  /// <summary>What to do with a solution's own copy of the chart source (<c>--chart-source</c>, #1097).</summary>
  public ChartSourceHandling ChartSource { get; init; }

  /// <summary>How long the check build may take before it is stopped and recorded as not finished (#736);
  /// <see langword="null"/>: no limit.</summary>
  public TimeSpan? BuildTimeout { get; init; }

  /// <inheritdoc/>
  public bool Equals(ImportRequest? other)
    => other is not null && (this.Input, this.OutputDirectory, this.InPlace, this.ReportPath, this.Build, this.PackageVersion, this.LegacyCodePage, this.BuildTimeout, this.ChartSource)
      == (other.Input, other.OutputDirectory, other.InPlace, other.ReportPath, other.Build, other.PackageVersion, other.LegacyCodePage, other.BuildTimeout, other.ChartSource)
      && this.Mappings.SequenceEqual(other.Mappings);

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(this.Input, this.OutputDirectory, this.InPlace, this.ReportPath, this.Build, this.PackageVersion, this.LegacyCodePage, this.Mappings.Count);
}

internal sealed record MigrationResult(ProjectImportResult Project, string ReportPath, bool? Built);

internal static class ImportCommand {
  internal static async Task<int> RunAsync(ImportRequest request, TextWriter output, TextWriter errors, CancellationToken token = default) {
    try {
      var result = await ProjectMigration.RunAsync(request, token: token).ConfigureAwait(false);
      var project = result.Project;
      output.WriteLine(project.EntryPoint);
      if (project.BackupDirectory is { } backup)
        output.WriteLine($"Backup: {backup}");
      if (project.AlreadyImported)
        output.WriteLine("Already imported. No files changed.");
      if (File.Exists(result.ReportPath))
        output.WriteLine($"Report: {result.ReportPath}");
      output.WriteLine(FormattableString.Invariant($"{project.Forms.Count} forms, {project.Report.Count(MigrationOutcome.Fallback)} fallbacks, {project.Report.Count(MigrationOutcome.NeedsAttention)} need attention."));
      if (project.Projects.Count == 0) {
        errors.WriteLine("Nothing was converted.");
        foreach (var item in project.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention))
          errors.WriteLine($"{item.File}({item.Line}): {item.Item} {item.Detail}");
        return 1;
      }
      if (result.Built is false) {
        errors.WriteLine("Build failed.");
        foreach (var item in project.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention))
          errors.WriteLine($"{item.File}({item.Line}): {item.Item} {item.Detail}");
        return 1;
      }
      if (result.Built is true)
        output.WriteLine("Build succeeded.");
      return 0;
    } catch (OperationCanceledException) when (token.IsCancellationRequested) {
      errors.WriteLine("Import cancelled.");
      return 130;
    } catch (Exception e) {
      errors.WriteLine(e.Message);
      return 1;
    }
  }
}

/// <summary>One operation for both entry points. Project conversion never runs a build itself.</summary>
internal static partial class ProjectMigration {
  internal static Task<MigrationResult> RunAsync(ImportRequest request, IProgress<string>? progress = null, CancellationToken token = default)
    => Task.Run(() => ConvertAsync(request, progress, token), token);

  private static async Task<MigrationResult> ConvertAsync(ImportRequest request, IProgress<string>? progress, CancellationToken token) {
    var requested = request.ReportPath is null ? null : Path.GetFullPath(request.ReportPath);
    var input = Path.GetFullPath(request.Input);
    progress?.Report("Converting " + Path.GetFileName(input));
    var options = new ProjectImportOptions {
      OutputDirectory = request.OutputDirectory, InPlace = request.InPlace, Progress = progress, ReservedReportPath = requested,
      PackageVersion = request.PackageVersion, ChartSource = request.ChartSource,
      Mappings = request.Mappings.Count == 0 ? null : new WinFormsMappingSources { Files = [.. request.Mappings.Select(Path.GetFullPath)] },
    };
    if (request.LegacyCodePage is { } codePage)
      options = options with { LegacyCodePage = codePage };
    var project = await ProjectImporter.ImportAsync(input, options, token).ConfigureAwait(false);
    var folder = Path.GetDirectoryName(project.EntryPoint)!;
    if (project.AlreadyImported)
      return PreviousResult(project, folder, requested, token);

    var reportPath = requested ?? DefaultReport(folder, findExisting: false);
    var report = LocateItems(project.Report, folder, project.LineMaps);
    if (project.BackupDirectory is { } backup)
      report.Add(new(Path.GetFileName(project.EntryPoint), 0, "Backup", MigrationOutcome.Adjusted, $"Original files saved in {backup}"));
    bool? built = null;
    if (request.Build && project.Projects.Count > 0) {
      progress?.Report("Building " + Path.GetFileName(project.EntryPoint));
      built = await BuildAsync(project.EntryPoint, folder, report, request.BuildTimeout, token).ConfigureAwait(false);
      if (built.Value) {
        var confirmed = new MigrationReport();
        foreach (var item in report.Items)
          if (!item.Detail.StartsWith("Check after restoring the project. ", StringComparison.Ordinal))
            confirmed.Add(item);
        report = confirmed;
      }
    }

    token.ThrowIfCancellationRequested();
    var directory = Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!).FullName;
    var external = Relocate(report, folder, directory);
    var content = reportPath.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? external.ToMarkdown() : external.ToJson();
    using (var stream = new FileStream(reportPath, FileMode.CreateNew, FileAccess.Write))
    using (var writer = new StreamWriter(stream))
      writer.Write(content);
    return new(project with { Report = report }, reportPath, built);
  }

  private static string DefaultReport(string folder, bool findExisting) {
    for (var n = 0; ; ++n) {
      var file = n switch {
        0 => "migration.json",
        1 => "migration.nativeforms.json",
        _ => FormattableString.Invariant($"migration.nativeforms-{n}.json"),
      };
      var path = Path.Combine(folder, file);
      if (!Path.Exists(path) || findExisting && AlreadyReported(path))
        return path;
    }
  }

  private static bool AlreadyReported(string path) {
    if (!File.Exists(path) || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
      return false;
    try {
      _ = MigrationReport.FromJson(File.ReadAllText(path));
      return true;
    } catch (FormatException) {
      return false;
    }
  }

  private static MigrationResult PreviousResult(ProjectImportResult project, string folder, string? requested, CancellationToken token) {
    var reportPath = requested ?? DefaultReport(folder, findExisting: true);
    if (AlreadyReported(reportPath)) {
      var saved = MigrationReport.FromJson(File.ReadAllText(reportPath));
      project = project with { Report = Relocate(saved, Path.GetDirectoryName(reportPath)!, folder) };
    }
    var forms = new List<string>();
    foreach (var path in project.Projects)
      Visit(Path.GetDirectoryName(path)!);
    return new(project with { Forms = forms }, reportPath, null);

    void Visit(string directory) {
      foreach (var file in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal)) {
        token.ThrowIfCancellationRequested();
        if (Path.GetFileName(file) is "bin" or "obj" or ".git" or ".vs" or "node_modules" or "packages"
            || File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
          continue;
        if (Directory.Exists(file)) {
          if (!Directory.EnumerateFiles(file, "*.csproj").Any())
            Visit(file);
        } else if (file.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase)
            && DesignDocument.Parse(File.ReadAllText(file)).HasInitializeComponent)
          forms.Add(file);
      }
    }
  }

  private static MigrationReport Relocate(MigrationReport report, string from, string to) {
    if (from == to)
      return report;
    var moved = new MigrationReport();
    foreach (var item in report.Items)
      moved.Add(item.File.Length == 0 ? item : item with { File = Path.GetRelativePath(to, Path.GetFullPath(item.File, from)) });
    return moved;
  }

  // The rewrite can insert imports, resource assignments or guarded statements ahead of a
  // location. Navigate to the occurrence in the final file closest to the source line.
  // An entry of a file converted from Visual Basic names the .vb line of the line it lands on (#620).
  private static MigrationReport LocateItems(MigrationReport original, string folder, IReadOnlyList<Design.VisualBasic.VbLineMap> maps) {
    var report = new MigrationReport();
    var sources = new Dictionary<string, string[]>(StringComparer.Ordinal);
    foreach (var item in original.Items) {
      var line = item.Line;
      if (line > 0 && item.File.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) {
        if (!sources.TryGetValue(item.File, out var lines)) {
          var file = Path.Combine(folder, item.File);
          sources[item.File] = lines = File.Exists(file) ? File.ReadAllLines(file) : [];
        }
        if (lines.Length > 0) {
          line = Math.Clamp(line, 1, lines.Length);
          var needle = item.Original?.Split('\n', 2)[0].Trim();
          line = Find(needle) ?? Find(item.Item) ?? line;
          int? Find(string? name) {
            if (string.IsNullOrEmpty(name))
              return null;
            for (var delta = 0; delta < lines.Length; ++delta) {
              if (line + delta <= lines.Length && lines[line + delta - 1].Contains(name, StringComparison.Ordinal))
                return line + delta;
              if (delta > 0 && line - delta > 0 && lines[line - delta - 1].Contains(name, StringComparison.Ordinal))
                return line - delta;
            }
            return null;
          }
        }
      }
      var located = item with { Line = line };
      if (line != item.Line && line > 0 && maps.FirstOrDefault(m => string.Equals(m.CsFile, item.File, StringComparison.Ordinal)) is { } map && map.VbLineOf(line) is > 0 and var vbLine)
        located = located with { ConvertedFrom = Design.VisualBasic.VbLineMap.Place(map.VbFile, vbLine) };
      report.Add(located);
    }
    return report;
  }

  [GeneratedRegex(@"^(?<file>.+?)(?:\((?<line>\d+)(?:,\d+)*\))?\s*:\s*(?<severity>error|warning)\s+(?<code>[A-Z]+\d+)\s*:\s*(?<message>.+)$", RegexOptions.CultureInvariant)]
  private static partial Regex BuildDiagnostic();

  /// <summary>
  /// The analysis settings of the project stay in the converted project, but the check build runs with the
  /// default analysis and without warnings as errors (#736): a heavy analyzer configuration can neither keep it
  /// busy for many minutes nor fail it, and the platform check (CA1416) the report lists still runs.
  /// </summary>
  internal static readonly string[] CheckBuildProperties = [
    "-p:AnalysisMode=Default", "-p:AnalysisLevelSuffix=", "-p:TreatWarningsAsErrors=false", "-p:CodeAnalysisTreatWarningsAsErrors=false",
    "-p:WarningsAsErrors=", "-p:CodeAnalysisRuleSet=",
  ];

  private static async Task<bool> BuildAsync(string entry, string folder, MigrationReport report, TimeSpan? timeout, CancellationToken token) {
    // Build through the resolved path: given a path through a symbolic link, MSBuild keeps the link in
    // ProjectDir while the compiler resolves its inputs, and the two no longer share a prefix.
    entry = RealPath(entry);
    folder = RealPath(folder);
    var info = new ProcessStartInfo("dotnet") {
      ArgumentList = { "build", entry, "-c", "Release", "--nologo", "--disable-build-servers", "-v", "minimal" },
      WorkingDirectory = folder,
      RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
      Environment = { ["DOTNET_CLI_UI_LANGUAGE"] = "en" },
    };
    foreach (var property in CheckBuildProperties)
      info.ArgumentList.Add(property);
    using var process = new Process { StartInfo = info };
    using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
    if (timeout is { } span)
      limit.CancelAfter(span);
    try {
      token.ThrowIfCancellationRequested();
      process.Start();
    } catch (System.ComponentModel.Win32Exception e) {
      report.Add(new(Path.GetFileName(entry), 0, "dotnet build", MigrationOutcome.NeedsAttention, e.Message));
      return false;
    }
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    try {
      await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
    } catch (OperationCanceledException) {
      try {
        process.Kill(entireProcessTree: true);
      } catch (InvalidOperationException) when (process.HasExited) { }
      await process.WaitForExitAsync().ConfigureAwait(false);
      await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
      token.ThrowIfCancellationRequested();
      report.Add(new(Path.GetFileName(entry), 0, "Build timeout", MigrationOutcome.NeedsAttention,
        FormattableString.Invariant($"The check build did not finish within {timeout!.Value.TotalSeconds:0.###} s and was stopped.")));
      return false;
    } finally {
      await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
    }
    var succeeded = process.ExitCode == 0;
    var hasError = false;
    var log = SecretRedactor.Shared.Redact(stdout.Result + Environment.NewLine + stderr.Result);
    var found = new HashSet<MigrationItem>();
    foreach (var text in log.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
      var match = BuildDiagnostic().Match(text);
      if (!match.Success)
        continue;
      var error = match.Groups["severity"].Value == "error";
      if (!error && match.Groups["code"].Value != "CA1416")
        continue;
      hasError |= error;
      var file = match.Groups["file"].Value.Trim();
      file = Path.IsPathRooted(file) ? ProjectImporter.RelativeDiagnosticPath(folder, file) : File.Exists(Path.Combine(folder, file)) ? file : Path.GetFileName(entry);
      _ = int.TryParse(match.Groups["line"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var line);
      var item = new MigrationItem(file, line, match.Groups["code"].Value, MigrationOutcome.NeedsAttention, match.Groups["message"].Value);
      if (found.Add(item))
        report.Add(item);
    }
    if (!succeeded && !hasError)
      report.Add(new(Path.GetFileName(entry), 0, "dotnet build", MigrationOutcome.NeedsAttention, log.Trim()));
    return succeeded;
  }

  /// <summary>An existing path with every symbolic link or junction along it resolved; a missing part stays as written.</summary>
  internal static string RealPath(string path) {
    var full = Path.GetFullPath(path);
    var root = Path.GetPathRoot(full) ?? "";
    var current = root;
    var parts = full[root.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
    for (var i = 0; i < parts.Length; ++i) {
      var next = Path.Combine(current, parts[i]);
      FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
      if (!info.Exists)
        return Path.Combine([next, .. parts[(i + 1)..]]);
      current = info.LinkTarget is not null && info.ResolveLinkTarget(returnFinalTarget: true) is { } target
        ? RealPath(target.FullName)
        : next;
    }
    return current;
  }
}
