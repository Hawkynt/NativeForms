namespace Hawkynt.NativeForms.Design;

// Files several projects of one import build (DockPanelSuite's themes share a folder and compile parts of one
// another). Each project is converted from the original text: converting the converted text again would wrap its
// drawing twice and find no images left in its resources (#1030).
internal sealed partial class ImportSolution {
  private readonly Dictionary<string, byte[]> _sharedOriginals = new(ProjectImporter.Paths);
  private readonly Dictionary<string, byte[]> _sharedOutcomes = new(ProjectImporter.Paths);
  private readonly HashSet<string> _created = new(ProjectImporter.Paths);
  private readonly HashSet<MigrationItem> _reported = [];
  private string _root = "";

  /// <summary>Remembers the original content of the files more than one of the projects builds.</summary>
  private void ReadShared(string root, IEnumerable<string> built) {
    _root = root;
    foreach (var file in built.GroupBy(f => f, ProjectImporter.Paths).Where(g => g.Skip(1).Any()).Select(g => g.Key))
      _sharedOriginals[file] = File.ReadAllBytes(file);
  }

  /// <summary>
  /// Puts back the original text of the files <paramref name="project"/> shares with a project converted before, for
  /// the time of its own conversion. Call <see cref="SharedFiles.Complete"/> when the conversion succeeded.
  /// </summary>
  internal SharedFiles Shared(string project, MigrationReport report) => new(this, project, report);

  /// <summary>Whether the entry about a shared file repeats one an earlier project's conversion of it made.</summary>
  internal bool AlreadyReported(MigrationItem item) => _sharedOriginals.ContainsKey(Path.Combine(_root, item.File)) && !_reported.Add(item);

  /// <summary>The shared files of one project while it is converted.</summary>
  internal sealed class SharedFiles : IDisposable {
    private readonly ImportSolution _solution;
    private readonly MigrationReport _report;
    private readonly string _folder;
    private readonly List<string> _own = [];
    private readonly HashSet<string> _before;
    private bool _completed;

    internal SharedFiles(ImportSolution solution, string project, MigrationReport report) {
      _solution = solution;
      _report = report;
      _folder = Path.GetDirectoryName(Path.Combine(solution._root, project))!;
      if (solution._sharedOriginals.Count > 0)
        _own.AddRange(solution._built.GetValueOrDefault(project, []).Where(solution._sharedOriginals.ContainsKey));
      if (_own.Count == 0) {
        _before = [];
        return;
      }

      foreach (var file in _own.Where(solution._sharedOutcomes.ContainsKey)) {
        File.WriteAllBytes(file, solution._sharedOriginals[file]);
        // What the earlier conversion wrote next to it is written again.
        foreach (var created in solution._created.Where(c => IsWrittenFor(c, file)).ToList()) {
          File.Delete(created);
          solution._created.Remove(created);
        }
      }
      _before = [.. ProjectConversion.Files(_folder, CancellationToken.None)];
    }

    /// <summary>Whether the import writes <paramref name="created"/> for <paramref name="source"/>: a split form's designer file, a form's image resources.</summary>
    private static bool IsWrittenFor(string created, string source) {
      if (!ProjectImporter.Paths.Equals(Path.GetDirectoryName(created), Path.GetDirectoryName(source)))
        return false;
      var stem = Path.GetFileNameWithoutExtension(source);
      var name = Path.GetFileName(created);
      return name.Equals(stem + WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase)
        || Path.GetExtension(source).Equals(".resx", StringComparison.OrdinalIgnoreCase)
          && ResxCultureSet.Split(name).BaseName.Equals(ResxCultureSet.Split(Path.GetFileName(source)).BaseName + "Assets", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Keeps the outcome. All projects compile the one file, so it stays as the first project's conversion left it;
    /// where this one came out differently, the report says so.
    /// </summary>
    internal void Complete() {
      _completed = true;
      if (_own.Count == 0)
        return;
      foreach (var file in _own) {
        if (!File.Exists(file))
          continue;
        var outcome = File.ReadAllBytes(file);
        if (_solution._sharedOutcomes.TryAdd(file, outcome) || outcome.AsSpan().SequenceEqual(_solution._sharedOutcomes[file]))
          continue;
        File.WriteAllBytes(file, _solution._sharedOutcomes[file]);
        _report.Add(new(Path.GetRelativePath(_solution._root, file), 0, Path.GetFileName(file), MigrationOutcome.NeedsAttention,
          "Several projects build this file and it converts differently in them. It stays as the first one needs it; check it in the others."));
      }
      _solution._created.UnionWith(ProjectConversion.Files(_folder, CancellationToken.None).Where(f => !_before.Contains(f)));
    }

    /// <summary>After a conversion that failed, the files go back to what the earlier projects made of them.</summary>
    public void Dispose() {
      if (_completed)
        return;
      foreach (var file in _own)
        if (_solution._sharedOutcomes.TryGetValue(file, out var outcome))
          File.WriteAllBytes(file, outcome);
    }
  }
}
