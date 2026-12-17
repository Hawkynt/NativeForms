using System.Xml.Linq;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>Disk snapshots for one project rename. Undo and redo check all inputs before moving anything.</summary>
internal sealed class RenameFiles {
  private sealed record Change(string Source, string Target, byte[]? Before, byte[]? After) {
    internal Change Reverse() => new(this.Target, this.Source, this.After, this.Before);
  }

  private readonly List<Change> _changes = [];
  private readonly Dictionary<string, string> _moves;
  private static readonly StringComparer _paths = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

  internal RenameFiles(DesignerSession session, DesignRenameResult result, string designer, string? code) {
    _moves = result.FileRenames.ToDictionary(p => p.From, p => p.To, _paths);
    var paths = session.Paths;
    if (_moves.TryGetValue(paths.DesignerFile, out var renamed)) {
      var resources = ResxCultureSet.Of(DesignLocalization.ResourcePathOf(paths.DesignerFile));
      var newBase = Path.GetFileNameWithoutExtension(DesignLocalization.ResourcePathOf(renamed));
      foreach (var path in resources.Cultures.Values.Append(resources.NeutralPath).OfType<string>())
        _moves.Add(path, Path.Combine(resources.Directory, newBase + Path.GetFileName(path)[resources.BaseName.Length..]));

      // A designer-only type can acquire its code-behind later.
      if (!File.Exists(paths.CodeFile))
        _moves[paths.CodeFile] = Path.ChangeExtension(DesignLocalization.ResourcePathOf(renamed), ".cs");
    }

    this.Paths = paths with { CodeFile = this.Target(paths.CodeFile), DesignerFile = this.Target(paths.DesignerFile) };
    var saved = session.SavedTexts;
    foreach (var (path, text) in result.Files) {
      if (_paths.Equals(path, paths.DesignerFile))
        this.Add(path, saved.Designer, designer, session.DesignerEncoding);
      else if (_paths.Equals(path, paths.CodeFile))
        this.Add(path, saved.Code, code!, session.CodeEncoding);
      else
        this.Add(path, result.Originals[path], text);
    }

    foreach (var path in _moves.Keys)
      if (!result.Files.ContainsKey(path) && File.Exists(path)) {
        var bytes = File.ReadAllBytes(path);
        _changes.Add(new(path, this.Target(path), bytes, bytes));
      }

    if (_moves.Count > 0 && paths.Project is { } project)
      this.UpdateProject(project);
  }

  internal DesignerPaths Paths { get; }

  private string Target(string path) => _moves.GetValueOrDefault(path, path);

  private void Add(string path, string? expected, string replacement, TextFileEncoding encoding = TextFileEncoding.Utf8) {
    var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
    if (before is null) {
      if (expected is not null)
        throw Changed(path);
    } else {
      var decoded = TextFile.Decode(before, path);
      if (decoded.Text != expected)
        throw Changed(path);
      encoding = decoded.Encoding;
    }

    _changes.Add(new(path, this.Target(path), before, TextFile.Encode(replacement, encoding)));
  }

  private void UpdateProject(string project) {
    var folder = Path.GetDirectoryName(project)!;
    var (original, _) = TextFile.Read(project);
    var xml = XDocument.Parse(original, LoadOptions.PreserveWhitespace);
    var changed = false;
    foreach (var item in xml.Descendants().Where(e => e.Name.LocalName is "Compile" or "EmbeddedResource" or "AdditionalFiles" or "None")) {
      foreach (var attribute in item.Attributes().Where(a => a.Name.LocalName is "Include" or "Update" or "Remove")) {
        var value = attribute.Value;
        if (value.IndexOfAny(['*', '?', '$', ';']) >= 0)
          continue;

        var path = Path.GetFullPath(value.Replace('\\', '/'), folder);
        if (_moves.TryGetValue(path, out var target)) {
          attribute.Value = value[..(value.LastIndexOfAny(['/', '\\']) + 1)] + Path.GetFileName(target);
          changed = true;
        }

        foreach (var child in item.Elements().Where(e => e.Name.LocalName == "DependentUpon"))
          if (_moves.TryGetValue(Path.Combine(Path.GetDirectoryName(path)!, child.Value), out var parent)) {
            child.Value = Path.GetFileName(parent);
            changed = true;
          }
      }
    }

    if (!changed)
      return;

    var updated = (xml.Declaration?.ToString() + xml.ToString(SaveOptions.DisableFormatting)).ReplaceLineEndings(CodeDocument.LineEndingOf(original));
    this.Add(project, original, updated);
  }

  private static DesignerException Changed(string path) => new($"'{path}' changed outside this rename. No files were replaced.");

  internal void Apply(bool forward) {
    var changes = forward ? _changes : _changes.Select(c => c.Reverse()).ToList();
    var targets = new HashSet<string>(_paths);
    foreach (var change in changes) {
      if (!targets.Add(change.Target) || Directory.Exists(change.Target) ||
          (!_paths.Equals(change.Source, change.Target) && File.Exists(change.Target)))
        throw new DesignerException($"'{change.Target}' already exists.");

      if (File.Exists(change.Source) != (change.Before is not null) ||
          change.Before is not null && (!File.ReadAllBytes(change.Source).AsSpan().SequenceEqual(change.Before)
            || File.GetAttributes(change.Source).HasFlag(FileAttributes.ReparsePoint)))
        throw Changed(change.Source);
    }

    // Stage alongside each destination. Keep the originals until every replacement has succeeded.
    var suffix = "." + Guid.NewGuid().ToString("N");
    List<string> staged = [];
    List<Change> backedUp = [];
    List<string> installed = [];
    try {
      foreach (var change in changes)
        if (change.After is { } bytes) {
          var temp = change.Target + suffix + ".tmp";
          using var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write);
          staged.Add(temp);
          stream.Write(bytes);
        }

      foreach (var change in changes) {
        if (change.Before is not null) {
          var backup = change.Source + suffix + ".bak";
          File.Move(change.Source, backup);
          backedUp.Add(change);
          if (!File.ReadAllBytes(backup).AsSpan().SequenceEqual(change.Before))
            throw Changed(change.Source);
        }

        if (change.After is null)
          continue;

        File.Move(change.Target + suffix + ".tmp", change.Target);
        installed.Add(change.Target);
      }
    } catch {
      foreach (var path in installed)
        File.Delete(path);
      foreach (var change in backedUp)
        File.Move(change.Source + suffix + ".bak", change.Source);
      throw;
    } finally {
      foreach (var path in staged)
        Cleanup(path);
    }

    foreach (var change in backedUp)
      Cleanup(change.Source + suffix + ".bak");
  }

  private static void Cleanup(string path) {
    try {
      File.Delete(path);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      // The rename is complete. A leftover backup is safer than reverting a committed change.
    }
  }
}
