using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>
/// <c>.github/generated-files.txt</c> read the way <c>.github/workflows/scripts/generated-files.sh</c> hands it to
/// git: one glob per line relative to the repository root, <c>*</c> within one path segment, <c>**</c> across
/// them; a line starting with <c>!</c> takes matching paths out again; blank lines and <c>#</c> comments do
/// nothing.
/// </summary>
internal sealed class GeneratedFileList(IReadOnlyList<string> includes, IReadOnlyList<string> excludes) {
  public IReadOnlyList<string> Includes { get; } = includes;
  public IReadOnlyList<string> Excludes { get; } = excludes;

  public static GeneratedFileList Parse(string text) {
    var includes = new List<string>();
    var excludes = new List<string>();
    foreach (var raw in text.ReplaceLineEndings("\n").Split('\n')) {
      var line = raw.Trim();
      if (line.Length == 0 || line.StartsWith('#'))
        continue;
      if (line.StartsWith('!'))
        excludes.Add(line[1..]);
      else
        includes.Add(line);
    }
    return new(includes, excludes);
  }

  public static string RepositoryRoot() {
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;
    return root!.FullName;
  }

  public static GeneratedFileList Load() => Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), ".github", "generated-files.txt")));

  public bool Matches(string path) => Includes.Any(p => Glob(p).IsMatch(path)) && !Excludes.Any(p => Glob(p).IsMatch(path));

  /// <summary>The files under <paramref name="root"/> one pattern names, as repository-relative paths.</summary>
  public static IEnumerable<string> Expand(string root, string pattern) {
    // Segment by segment, so a pattern never walks build output it does not name. No `**` in the list.
    IEnumerable<string> current = [""];
    var segments = pattern.Split('/');
    for (var i = 0; i < segments.Length; ++i) {
      var last = i == segments.Length - 1;
      var segment = Glob(segments[i]);
      current = current.SelectMany(prefix => {
        var directory = Path.Combine(root, prefix);
        if (!Directory.Exists(directory))
          return [];
        var entries = last ? Directory.EnumerateFiles(directory) : Directory.EnumerateDirectories(directory);
        return entries.Select(Path.GetFileName).Where(name => segment.IsMatch(name!)).Select(name => prefix.Length == 0 ? name! : prefix + "/" + name);
      }).ToList();
    }
    return current;
  }

  private static Regex Glob(string pattern) {
    var regex = Regex.Escape(pattern).Replace(@"\*\*/", "(.*/)?").Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*").Replace(@"\?", "[^/]");
    return new("^" + regex + "$", RegexOptions.CultureInvariant);
  }
}
