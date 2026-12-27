using System.Diagnostics;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Cocoa runtime services (#471, #578) on a Mac: the gallery's <c>--runtime-check</c> (<see cref="RuntimeCheck"/>)
/// uses them from a running window, as a child process because AppKit works on the main thread only, and each of its
/// checks is one test here.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class CocoaRuntimeServicesTests {
  private static Dictionary<string, string>? _results;
  private static string _output = string.Empty;

  public static IEnumerable<string> Names => RuntimeCheck.Checks.Select(static c => c.Name).Append(RuntimeCheck.Exit);

  [Test]
  public void The_checks_have_distinct_names() => Assert.That(Names, Is.Unique);

  [TestCaseSource(nameof(Names))]
  public void The_service_works_from_a_running_window(string name) {
    if (!OperatingSystem.IsMacOS())
      Assert.Ignore("Cocoa is only exercised on macOS.");

    _results ??= Run();
    Assert.That(_results.GetValueOrDefault(name, "did not run"), Is.EqualTo("ok"), _output);
  }

  /// <summary>Runs the checks once: what each one reported, by name.</summary>
  private static Dictionary<string, string> Run() {
    var file = Path.Combine(Path.GetTempPath(), $"nativeforms-runtime-{Guid.NewGuid():N}.txt");
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet") {
      UseShellExecute = false,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
    };
    start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Hawkynt.NativeForms.Demo.dll"));
    start.ArgumentList.Add("--runtime-check");
    start.ArgumentList.Add(file);
    using var process = Process.Start(start) ?? throw new InvalidOperationException("the gallery did not start");
    var output = process.StandardOutput.ReadToEndAsync();
    var errors = process.StandardError.ReadToEndAsync();
    var finished = process.WaitForExit(TimeSpan.FromMinutes(2));
    if (!finished)
      process.Kill(true);

    _output = $"exit {(finished ? process.ExitCode : "none within two minutes")}\n{output.Result}\n{errors.Result}";
    var lines = File.Exists(file) ? File.ReadAllLines(file) : [];
    File.Delete(file);
    var results = new Dictionary<string, string>();
    foreach (var name in Names)
      if (lines.Contains("ok " + name))
        results[name] = "ok";
      else if (lines.FirstOrDefault(l => l.StartsWith($"failed {name}: ", StringComparison.Ordinal)) is { } failure)
        results[name] = failure;
    return results;
  }
}
