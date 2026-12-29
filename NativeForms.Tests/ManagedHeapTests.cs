using System.Diagnostics;
using System.Globalization;
using Hawkynt.NativeForms.StartupProbe;

namespace Hawkynt.NativeForms.Tests;

/// <summary>What the startup report calls the managed heap: live objects, counted once (#1087).</summary>
[TestFixture]
[NonParallelizable]
internal sealed class ManagedHeapTests {
  private const int Objects = 50_000;
  private const int Bytes = Objects * 88; // a long[8]: header, type, length, 64 bytes

  [Test]
  public void Given_objects_that_survive_collections_When_the_heap_is_read_Then_they_count_once() {
    var before = ManagedHeap.LiveBytes();
    var kept = new long[Objects][];
    for (var i = 0; i < kept.Length; ++i)
      kept[i] = new long[8];

    var held = ManagedHeap.LiveBytes() - before;
    GC.KeepAlive(kept);

    Assert.That(held, Is.InRange((long)(Bytes * 0.95), (long)(Bytes * 1.25)));
  }

  [Test]
  public void Given_garbage_between_live_objects_When_the_heap_is_read_Then_it_does_not_count() {
    var before = ManagedHeap.LiveBytes();
    var kept = new long[Objects][];
    for (var i = 0; i < kept.Length; ++i) {
      kept[i] = new long[8];
      _ = new byte[64];
    }

    var held = ManagedHeap.LiveBytes() - before;
    GC.KeepAlive(kept);

    Assert.That(held, Is.InRange((long)(Bytes * 0.95), (long)(Bytes * 1.25)));
  }

  /// <summary>The runtime's own collector and the standalone one without regions, which is how macOS is built.</summary>
  public static string[] Collectors => ["", OperatingSystem.IsWindows() ? "clrgc.dll" : OperatingSystem.IsMacOS() ? "libclrgc.dylib" : "libclrgc.so"];

  [TestCaseSource(nameof(Collectors))]
  public void Given_objects_leaked_per_control_When_the_heap_is_read_Then_it_rises_by_their_size(string collector) {
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet") {
      UseShellExecute = false,
      RedirectStandardOutput = true,
    };
    start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Hawkynt.NativeForms.StartupProbe.dll"));
    start.ArgumentList.Add("--scenario");
    start.ArgumentList.Add("held");
    start.Environment.Remove("DOTNET_GCName");
    if (collector.Length > 0)
      start.Environment["DOTNET_GCName"] = collector;

    using var process = Process.Start(start) ?? throw new InvalidOperationException("the probe did not start");
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    var line = output.Split('\n').FirstOrDefault(static l => l.StartsWith("held ", StringComparison.Ordinal));
    Assert.That(line, Is.Not.Null, $"exit {process.ExitCode}: {output}");
    var figures = line!.Split(' ').Skip(1).Select(static f => long.Parse(f, CultureInfo.InvariantCulture)).ToArray();
    TestContext.Out.WriteLine(line);

    Assert.That(figures[1] - figures[0], Is.InRange((long)(figures[2] * 0.95), (long)(figures[2] * 1.05)), line);
  }
}
