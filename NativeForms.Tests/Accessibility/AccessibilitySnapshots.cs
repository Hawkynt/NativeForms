using System.Runtime.CompilerServices;
using System.Text;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests.Accessibility;

/// <summary>
/// The committed accessibility trees, one file per fixture and platform
/// (<c>Snapshots/&lt;fixture&gt;.&lt;atspi|uia|ax&gt;.txt</c>), each holding <c>## case</c> sections.
/// </summary>
/// <remarks>
/// A mismatch, or a case that has no snapshot yet, fails with the tree that was read, so a CI leg's log is
/// enough to review and commit a new platform's snapshot. Setting
/// <c>NATIVEFORMS_UPDATE_A11Y_SNAPSHOTS=1</c> rewrites this machine's file from the trees read instead.
/// </remarks>
internal static class AccessibilitySnapshots {
  private const string UpdateVariable = "NATIVEFORMS_UPDATE_A11Y_SNAPSHOTS";

  /// <summary>Asserts that <paramref name="actual"/> is the committed tree of <paramref name="caseName"/>.</summary>
  public static void Match(string fixture, string caseName, AccessibleNode actual) {
    var text = actual.Format();
    var file = $"{fixture}.{AccessibilityTreeHost.Platform}.txt";
    var sections = Load(Path.Combine(AppContext.BaseDirectory, "Accessibility", "Snapshots", file));

    if (Environment.GetEnvironmentVariable(UpdateVariable) == "1") {
      Update(SourcePath(file), caseName, text);
      return;
    }

    if (!sections.TryGetValue(caseName, out var expected))
      Assert.Fail($"No snapshot for \"{caseName}\" in {file}. The platform reported:\n{text}");

    Assert.That(text, Is.EqualTo(expected), $"The {AccessibilityTreeHost.Platform} tree of \"{caseName}\" changed. The platform reported:\n{text}");
  }

  private static Dictionary<string, string> Load(string path) {
    var sections = new Dictionary<string, string>();
    if (!File.Exists(path))
      return sections;

    string? current = null;
    var body = new StringBuilder();
    foreach (var line in File.ReadAllText(path).Replace("\r\n", "\n").Split('\n')) {
      if (line.StartsWith("## ", StringComparison.Ordinal)) {
        if (current is not null)
          sections[current] = body.ToString();

        current = line[3..];
        body.Clear();
      } else if (current is not null && line.Length > 0)
        body.Append(line).Append('\n');
    }

    if (current is not null)
      sections[current] = body.ToString();

    return sections;
  }

  private static readonly Lock _gate = new();

  private static void Update(string path, string caseName, string text) {
    lock (_gate) {
      var sections = Load(path);
      sections[caseName] = text;
      var builder = new StringBuilder();
      foreach (var name in sections.Keys.Order(StringComparer.Ordinal))
        builder.Append("## ").Append(name).Append('\n').Append(sections[name]).Append('\n');

      Directory.CreateDirectory(Path.GetDirectoryName(path)!);
      File.WriteAllText(path, builder.ToString());
    }
  }

  private static string SourcePath(string file, [CallerFilePath] string self = "")
      => Path.Combine(Path.GetDirectoryName(self)!, "Snapshots", file);
}
