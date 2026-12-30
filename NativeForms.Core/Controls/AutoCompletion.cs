namespace Hawkynt.NativeForms;

/// <summary>
/// The completion candidates of an <see cref="AutoCompleteSource"/> other than a list's own items: the
/// strings of a custom source, or the entries of the folder a typed path names. Shared by every control
/// that completes typed text, so each one only decides how to show what comes back.
/// </summary>
internal static class AutoCompletion {
  /// <summary>How many file-system entries one keystroke lists at most; a big folder must not stall typing.</summary>
  internal const int MaxFileSuggestions = 100;

  /// <summary>
  /// Adds the candidates of <paramref name="source"/> that continue <paramref name="prefix"/> to
  /// <paramref name="matches"/>, in source order for a custom source and in culture order for paths.
  /// </summary>
  /// <param name="source">Where the candidates come from; <see cref="AutoCompleteSource.None"/> and
  /// <see cref="AutoCompleteSource.ListItems"/> add nothing.</param>
  /// <param name="custom">The strings of a <see cref="AutoCompleteSource.CustomSource"/>, or <see langword="null"/>.</param>
  /// <param name="prefix">What has been typed.</param>
  /// <param name="matches">Receives the candidates.</param>
  public static void Collect(AutoCompleteSource source, IEnumerable<string>? custom, string prefix, List<string> matches) {
    if (prefix.Length == 0)
      return;

    switch (source) {
      case AutoCompleteSource.CustomSource:
        if (custom is not null)
          foreach (var candidate in custom)
            if (candidate is not null && candidate.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
              matches.Add(candidate);
        break;

      case AutoCompleteSource.FileSystem:
      case AutoCompleteSource.FileSystemDirectories:
        CollectPaths(prefix, source == AutoCompleteSource.FileSystemDirectories, matches);
        break;
    }
  }

  /// <summary>The entries of the folder a typed path names whose names continue it.</summary>
  private static void CollectPaths(string typed, bool directoriesOnly, List<string> matches) {
    var first = matches.Count;
    try {
      var endsInSeparator = typed.EndsWith(Path.DirectorySeparatorChar) || typed.EndsWith(Path.AltDirectorySeparatorChar);
      var folder = endsInSeparator ? typed : Path.GetDirectoryName(typed);
      if (string.IsNullOrEmpty(folder) || !Path.IsPathRooted(folder) || !Directory.Exists(folder))
        return;

      var name = endsInSeparator ? string.Empty : Path.GetFileName(typed);
      var entries = directoriesOnly ? Directory.EnumerateDirectories(folder) : Directory.EnumerateFileSystemEntries(folder);
      foreach (var entry in entries) {
        if (!Path.GetFileName(entry).StartsWith(name, StringComparison.OrdinalIgnoreCase))
          continue;

        // Keep what the user typed as the prefix, so the completion extends their text exactly.
        matches.Add(string.Concat(typed.AsSpan(0, typed.Length - name.Length), Path.GetFileName(entry)));
        if (matches.Count - first >= MaxFileSuggestions)
          break;
      }

      matches.Sort(first, matches.Count - first, StringComparer.CurrentCultureIgnoreCase);
    } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException) {
      matches.RemoveRange(first, matches.Count - first);
    }
  }
}
