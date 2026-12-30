using System.Diagnostics;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1165: which of a container's overlapping children covers the others, read off the picture of a real window on each
/// platform. The gallery takes it (<c>--sibling-order</c>, <see cref="SiblingOrder"/>), as AppKit needs the main thread.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class SiblingOrderTests {
  private static readonly string _demo = Path.Combine(AppContext.BaseDirectory, "Hawkynt.NativeForms.Demo.dll");

  [Test]
  public void Given_the_child_order_of_Windows_Forms_then_the_first_child_is_on_top(
      [ValueSource(typeof(SiblingOrder), nameof(SiblingOrder.Containers))] string container)
      => Assert.That(Run(container, ContainerChildOrder.WindowsForms), Is.EqualTo("added: red red button\nraised: blue red magenta\n"));

  [Test]
  public void Given_no_child_order_then_the_last_child_is_on_top(
      [ValueSource(typeof(SiblingOrder), nameof(SiblingOrder.Containers))] string container) {
    if (OperatingSystem.IsWindows())
      Assert.Ignore("Windows keeps the first window on top there (#1174).");

    Assert.That(Run(container, ContainerChildOrder.LastOnTop), Is.EqualTo("added: blue green magenta\nraised: red red button\n"));
  }

  private static string Run(string container, ContainerChildOrder order) {
    if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: the picture needs a real window (run under Xvfb).");

    var file = Path.Combine(Path.GetTempPath(), $"nativeforms-siblings-{Guid.NewGuid():N}.txt");
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet") {
      UseShellExecute = false,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
    };
    foreach (var argument in (string[])[_demo, "--sibling-order", file, container, order.ToString()])
      start.ArgumentList.Add(argument);

    using var process = Process.Start(start) ?? throw new InvalidOperationException("the gallery did not start");
    var output = process.StandardOutput.ReadToEndAsync();
    var errors = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(TimeSpan.FromMinutes(2)))
      process.Kill(true);

    var text = File.Exists(file) ? File.ReadAllText(file) : "";
    File.Delete(file);
    TestContext.Out.WriteLine($"exit {(process.HasExited ? process.ExitCode : "none")}\n{output.Result}\n{errors.Result}");
    return text;
  }
}
