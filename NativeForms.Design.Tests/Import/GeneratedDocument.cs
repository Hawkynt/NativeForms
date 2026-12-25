namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// How a test treats a generated file (<c>.github/generated-files.txt</c>). Those files are main-only and
/// refreshed by <c>generate.yml</c> after each landing, so between a landing and its refresh the committed
/// copy lags. By default a test therefore regenerates the file into its output folder and passes; only
/// <c>NATIVEFORMS_ASSERT_GENERATED=1</c> (ci.yml on main, the release run) holds the committed copy to the
/// generated text, and <c>NATIVEFORMS_REGENERATE_DOCS=1</c> (the documented refresh) rewrites it.
/// Behavioural checks (a coverage row that got worse, an unmapped toolkit member) fail in every mode.
/// </summary>
internal static class GeneratedDocument {
  /// <summary>What a run does with a generated file.</summary>
  internal enum Mode {
    /// <summary>Writes the generated text into the test output folder; the committed file stays untouched.</summary>
    Regenerate,

    /// <summary>Fails when the committed file differs from the generated text.</summary>
    Assert,

    /// <summary>Rewrites the committed file.</summary>
    Rewrite,
  }

  /// <summary>The mode of this run, from <c>NATIVEFORMS_ASSERT_GENERATED</c> and <c>NATIVEFORMS_REGENERATE_DOCS</c>.</summary>
  internal static Mode Current
      => ModeOf(Environment.GetEnvironmentVariable("NATIVEFORMS_ASSERT_GENERATED"), Environment.GetEnvironmentVariable("NATIVEFORMS_REGENERATE_DOCS"));

  /// <summary>A rewrite wins over an assertion: what it writes is current by definition.</summary>
  internal static Mode ModeOf(string? assert, string? rewrite)
      => rewrite == "1" ? Mode.Rewrite : assert == "1" ? Mode.Assert : Mode.Regenerate;

  /// <summary>Where a regenerating run writes <paramref name="relative"/>: under the test output folder.</summary>
  internal static string OutputFolder => Path.Combine(TestContext.CurrentContext.WorkDirectory, "generated");

  /// <summary>Checks or refreshes <paramref name="relative"/> under <paramref name="root"/> in this run's mode.</summary>
  internal static string? Problem(string root, string relative, string expected) => Problem(root, relative, expected, Current, OutputFolder);

  /// <summary>
  /// Applies <paramref name="mode"/> to the generated file <paramref name="relative"/> (with <c>/</c>) under
  /// <paramref name="root"/>; returns why the committed file is not current, or <see langword="null"/>.
  /// </summary>
  internal static string? Problem(string root, string relative, string expected, Mode mode, string output) {
    var committed = Path.Combine(root, relative);
    switch (mode) {
      case Mode.Rewrite:
        File.WriteAllText(committed, expected);
        return null;
      case Mode.Regenerate:
        Write(Path.Combine(output, relative), expected);
        return null;
      default:
        if (!File.Exists(committed))
          return $"{relative} is missing; regenerate with NATIVEFORMS_REGENERATE_DOCS=1.";

        return File.ReadAllText(committed).ReplaceLineEndings("\n") == expected
            ? null
            : $"{relative} is stale; regenerate with NATIVEFORMS_REGENERATE_DOCS=1 (the regenerated copy of a pull-request run is in {output}).";
    }
  }

  /// <summary>Writes <paramref name="text"/> to <paramref name="path"/>, creating its folder.</summary>
  internal static void Write(string path, string text) {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, text);
  }
}
