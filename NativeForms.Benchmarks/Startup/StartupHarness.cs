using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Hawkynt.NativeForms.Benchmarks.Startup;

/// <summary>How the harness applies a profile's limits.</summary>
internal enum CgroupMode {
  /// <summary>Use a cgroup when one can be made (Linux with systemd); otherwise measure unconstrained and say so.</summary>
  Auto,

  /// <summary>Never constrain.</summary>
  Off,

  /// <summary>Constrain or fail: what a CI leg that gates on a constrained profile asks for.</summary>
  Require,
}

/// <summary>How a cgroup scope is obtained on this machine.</summary>
internal enum CgroupLauncher {
  /// <summary>No cgroup: the process runs directly.</summary>
  None,

  /// <summary><c>systemd-run --user --scope</c>: the user's own systemd manager.</summary>
  User,

  /// <summary><c>sudo systemd-run --scope --uid</c>: the system manager, the process still runs as this user.</summary>
  Sudo,
}

/// <summary>
/// The <c>startup</c> command of <c>NativeForms.Benchmarks</c> (PRD §4, #277): launches the demo and the startup
/// probe's fixture forms, each several times, reads their startup reports, takes the medians and holds them
/// against a profile's budgets. Writes the numbers as JSON and as a table, and exits 1 naming every metric that
/// regressed past its tolerance.
/// </summary>
internal static class StartupHarness {
  /// <summary>The scenarios in the order they run: the gallery and the two fixture sizes.</summary>
  public static readonly IReadOnlyList<string> Scenarios = ["demo", "fixture-100", "fixture-1000"];

  private const string Usage = """
    usage: startup --build jit|aot [--profile desktop|low|tiny] [--budgets FILE] [--demo EXE] [--probe EXE]
                   [--runs N] [--scenarios a,b] [--cgroup auto|off|require] [--out FILE] [--os linux|windows|macos]

      --build      the build measured; jit looks up the Release outputs, aot needs --demo and --probe
      --profile    the budget profile (default desktop); low and tiny carry limits applied as a cgroup on Linux
      --budgets    the budget file (default NativeForms.Benchmarks/startup-budgets.json)
      --runs       measured runs per scenario after one warm-up run (default 5); the median is checked
      --cgroup     auto: constrain where possible; require: fail when the limits cannot be applied
      --out        writes the results as JSON
    """;

  /// <summary>Runs the command; returns the process exit code (0 within budget, 1 regression, 2 harness error).</summary>
  public static int Run(string[] args) {
    try {
      return RunCore(StartupOptions.Parse(args));
    } catch (StartupHarnessException e) {
      Console.Error.WriteLine($"startup: {e.Message}");
      return 2;
    } catch (FormatException e) {
      Console.Error.WriteLine($"startup: {e.Message}");
      return 2;
    }
  }

  private static int RunCore(StartupOptions options) {
    if (options.Help) {
      Console.WriteLine(Usage);
      return 0;
    }

    var root = RepositoryRoot();
    var budgets = StartupBudgets.Parse(File.ReadAllText(options.BudgetsPath ?? Path.Combine(root ?? ".", "NativeForms.Benchmarks", "startup-budgets.json")));
    if (!budgets.Profiles.TryGetValue(options.Profile, out var profile))
      throw new StartupHarnessException($"the budget file has no profile '{options.Profile}' (it has {string.Join(", ", budgets.Profiles.Keys)})");

    var os = options.Os ?? CurrentOs();
    var demo = options.DemoPath ?? DefaultExecutable(root, options.Build, "NativeForms.Demo", "Hawkynt.NativeForms.Demo");
    var probe = options.ProbePath ?? DefaultExecutable(root, options.Build, "NativeForms.StartupProbe", "Hawkynt.NativeForms.StartupProbe");

    var launcher = CgroupLauncher.None;
    string? constraintNote = null;
    if (profile.Limits is { } limits && options.Cgroup != CgroupMode.Off) {
      launcher = DetectLauncher();
      if (launcher == CgroupLauncher.None) {
        constraintNote = OperatingSystem.IsLinux()
            ? "no systemd scope could be created (neither systemd-run --user nor sudo -n systemd-run)"
            : "cgroup limits exist on Linux only";
        if (options.Cgroup == CgroupMode.Require)
          throw new StartupHarnessException($"profile '{profile.Name}' needs {limits.Cpus} CPU / {limits.MemoryMb} MiB, but {constraintNote}");

        Console.Error.WriteLine($"startup: measuring '{profile.Name}' unconstrained: {constraintNote}");
      }
    }

    var identity = launcher == CgroupLauncher.Sudo ? UserIdentity() : (Uid: 0, Gid: 0);
    var results = new List<ScenarioResult>();
    var verdicts = new List<BudgetVerdict>();
    var errors = new List<string>();
    foreach (var scenario in options.Scenarios) {
      var (exe, arguments) = scenario switch {
        "demo" => (demo, new[] { "--measure-startup" }),
        "demo-minimal" => (demo, new[] { "--measure-startup-minimal" }),
        _ => (probe, new[] { "--scenario", scenario }),
      };

      // A scenario that crashes or never paints is reported and the others still run, so one broken
      // scenario does not hide the numbers of the rest; the exit code says 2 all the same.
      var command = Wrap(launcher, profile.Limits, identity.Uid, identity.Gid, exe, arguments);
      var reference = Wrap(launcher, profile.Limits, identity.Uid, identity.Gid, probe, ["--scenario", StartupBudgets.Reference]);
      var runs = new List<IReadOnlyDictionary<string, double>>();
      var references = new List<IReadOnlyDictionary<string, double>>();
      try {
        // The reference alternates with the scenario, so both meet the machine in the same state.
        for (var run = 0; run <= options.Runs; ++run) {
          var speed = RunOnce(reference, StartupBudgets.Reference);
          var report = RunOnce(command, scenario);
          if (run == 0)
            continue;

          references.Add(speed);
          runs.Add(report);
        }
      } catch (StartupHarnessException e) {
        Console.Error.WriteLine($"startup: {e.Message}");
        errors.Add(scenario);
        continue;
      }

      var key = $"{scenario}/{options.Build}";
      var medians = Medians(runs);
      results.Add(new(key, runs, medians));
      var referenceMs = Medians(references)["startup_ms"];
      var slowness = StartupBudgets.Slowness(profile, os, options.Build, referenceMs);
      Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{key}: reference work {referenceMs:0.#} ms, timing limit x{slowness:0.##}"));
      verdicts.AddRange(budgets.Check(profile, os, key, medians, slowness));
    }

    var constrained = launcher != CgroupLauncher.None;
    PrintTable(profile, os, constrained, results, verdicts);
    if (options.OutPath is { } outPath)
      File.WriteAllText(outPath, ResultsJson(profile, os, options.Build, constrained, launcher, constraintNote, results, verdicts, errors));

    var failures = verdicts.Where(v => v.Failed).ToList();
    if (failures.Count > 0) {
      Console.WriteLine();
      Console.WriteLine("Startup budgets exceeded:");
      foreach (var failure in failures)
        Console.WriteLine($"  {failure}");
    }

    if (errors.Count > 0) {
      Console.WriteLine();
      Console.WriteLine($"Not measured (the runs failed): {string.Join(", ", errors)}");
      return 2;
    }

    return failures.Count == 0 ? 0 : 1;
  }

  /// <summary>
  /// The command line that runs <paramref name="exe"/> under <paramref name="limits"/>: directly, or inside a transient
  /// systemd scope with <c>MemoryMax</c>, swap off and <c>CPUQuota</c> (100 % per core, which the .NET runtime reads
  /// back as its processor count).
  /// </summary>
  public static (string FileName, IReadOnlyList<string> Arguments) Wrap(CgroupLauncher launcher, StartupLimits? limits, int uid, int gid, string exe, IReadOnlyList<string> arguments) {
    if (launcher == CgroupLauncher.None || limits is null)
      return (exe, arguments);

    var scope = new List<string>();
    if (launcher == CgroupLauncher.Sudo)
      scope.AddRange(["-n", "--preserve-env", "systemd-run", "--scope", "--quiet", $"--uid={uid}", $"--gid={gid}"]);
    else
      scope.AddRange(["--user", "--scope", "--quiet"]);

    scope.AddRange([
        "-p", $"MemoryMax={limits.MemoryMb}M",
        "-p", "MemorySwapMax=0",
        "-p", $"CPUQuota={limits.Cpus * 100}%",
        "--", exe]);
    scope.AddRange(arguments);
    return (launcher == CgroupLauncher.Sudo ? "sudo" : "systemd-run", scope);
  }

  /// <summary>Finds the startup report in a run's output and reads its numbers.</summary>
  /// <exception cref="StartupHarnessException">No report line, or one that is not JSON.</exception>
  public static IReadOnlyDictionary<string, double> ParseReport(string output) {
    const string prefix = "startup-report ";
    foreach (var line in output.Split('\n')) {
      var trimmed = line.TrimEnd('\r');
      if (!trimmed.StartsWith(prefix, StringComparison.Ordinal))
        continue;

      try {
        using var document = JsonDocument.Parse(trimmed[prefix.Length..]);
        var values = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var property in document.RootElement.EnumerateObject())
          if (property.Value.ValueKind == JsonValueKind.Number)
            values[property.Name] = property.Value.GetDouble();

        return values;
      } catch (JsonException e) {
        throw new StartupHarnessException($"the startup report is not JSON: {e.Message}");
      }
    }

    throw new StartupHarnessException("the run wrote no startup report");
  }

  /// <summary>The median of every metric across the runs (the mean of the middle two for an even count).</summary>
  public static IReadOnlyDictionary<string, double> Medians(IReadOnlyList<IReadOnlyDictionary<string, double>> runs) {
    var medians = new Dictionary<string, double>(StringComparer.Ordinal);
    if (runs.Count == 0)
      return medians;

    foreach (var metric in runs[0].Keys) {
      var values = runs.Where(r => r.ContainsKey(metric)).Select(r => r[metric]).Order().ToArray();
      medians[metric] = values.Length % 2 == 1
          ? values[values.Length / 2]
          : (values[values.Length / 2 - 1] + values[values.Length / 2]) / 2;
    }

    return medians;
  }

  private static IReadOnlyDictionary<string, double> RunOnce((string FileName, IReadOnlyList<string> Arguments) command, string scenario) {
    var info = new ProcessStartInfo(command.FileName) {
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
    };
    foreach (var argument in command.Arguments)
      info.ArgumentList.Add(argument);

    using var process = Process.Start(info) ?? throw new StartupHarnessException($"{scenario}: {command.FileName} did not start");
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(TimeSpan.FromSeconds(120))) {
      process.Kill(entireProcessTree: true);
      throw new StartupHarnessException($"{scenario}: no exit within 120 s");
    }

    var output = stdout.Result;
    if (process.ExitCode != 0)
      throw new StartupHarnessException($"{scenario}: exit code {process.ExitCode}{Environment.NewLine}{output}{stderr.Result}");

    try {
      return ParseReport(output);
    } catch (StartupHarnessException e) {
      throw new StartupHarnessException($"{scenario}: {e.Message}{Environment.NewLine}{output}{stderr.Result}");
    }
  }

  private static CgroupLauncher DetectLauncher() {
    if (!OperatingSystem.IsLinux())
      return CgroupLauncher.None;
    if (Succeeds("systemd-run", ["--user", "--scope", "--quiet", "-p", "MemoryMax=64M", "--", "true"]))
      return CgroupLauncher.User;
    if (Succeeds("sudo", ["-n", "systemd-run", "--scope", "--quiet", "-p", "MemoryMax=64M", "--", "true"]))
      return CgroupLauncher.Sudo;

    return CgroupLauncher.None;
  }

  private static bool Succeeds(string fileName, string[] arguments) {
    try {
      var info = new ProcessStartInfo(fileName) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
      foreach (var argument in arguments)
        info.ArgumentList.Add(argument);

      using var process = Process.Start(info);
      if (process is null)
        return false;

      process.StandardOutput.ReadToEnd();
      process.StandardError.ReadToEnd();
      return process.WaitForExit(TimeSpan.FromSeconds(20)) && process.ExitCode == 0;
    } catch (System.ComponentModel.Win32Exception) {
      return false;
    }
  }

  private static (int Uid, int Gid) UserIdentity() {
    static int Id(string flag) {
      var info = new ProcessStartInfo("id", flag) { RedirectStandardOutput = true, UseShellExecute = false };
      using var process = Process.Start(info) ?? throw new StartupHarnessException("'id' did not start");
      var text = process.StandardOutput.ReadToEnd().Trim();
      process.WaitForExit();
      return int.Parse(text, CultureInfo.InvariantCulture);
    }

    return (Id("-u"), Id("-g"));
  }

  private static string CurrentOs()
    => OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";

  private static string? RepositoryRoot() {
    for (var directory = new DirectoryInfo(Environment.CurrentDirectory); directory is not null; directory = directory.Parent)
      if (File.Exists(Path.Combine(directory.FullName, "NativeForms.sln")))
        return directory.FullName;

    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
      if (File.Exists(Path.Combine(directory.FullName, "NativeForms.sln")))
        return directory.FullName;

    return null;
  }

  private static string DefaultExecutable(string? root, string build, string project, string assembly) {
    if (build != "jit")
      throw new StartupHarnessException($"--build {build} needs --demo and --probe: the published executables");
    if (root is null)
      throw new StartupHarnessException("the repository root was not found; pass --demo and --probe");

    var path = Path.Combine(root, project, "bin", "Release", $"net{Environment.Version.Major}.0", assembly + (OperatingSystem.IsWindows() ? ".exe" : string.Empty));
    return File.Exists(path) ? path : throw new StartupHarnessException($"{path} does not exist; build the solution in Release first");
  }

  private static void PrintTable(StartupProfile profile, string os, bool constrained, List<ScenarioResult> results, List<BudgetVerdict> verdicts) {
    var limits = profile.Limits is { } l ? $"{l.Cpus} CPU / {l.MemoryMb} MiB, {(constrained ? "cgroup applied" : "NOT applied")}" : "unconstrained";
    Console.WriteLine($"Startup profile '{profile.Name}' on {os} ({limits}), medians of {results.FirstOrDefault()?.Runs.Count ?? 0} runs");
    Console.WriteLine($"  {"scenario",-20} {"controls",9} {"startup ms",11} {"main->paint",12} {"working set KB",15} {"heap KB",9}");
    foreach (var result in results) {
      var m = result.Medians;
      Console.WriteLine($"  {result.Key,-20} {Cell(m, "controls"),9} {Cell(m, "startup_ms"),11} {Cell(m, "main_to_paint_ms"),12} {Cell(m, "working_set_kb"),15} {Cell(m, "managed_heap_kb"),9}");
    }

    Console.WriteLine();
    foreach (var verdict in verdicts)
      Console.WriteLine($"  {verdict}");
  }

  private static string Cell(IReadOnlyDictionary<string, double> values, string metric)
    => values.TryGetValue(metric, out var value) ? value.ToString("0.#", CultureInfo.InvariantCulture) : "-";

  private static string ResultsJson(StartupProfile profile, string os, string build, bool constrained, CgroupLauncher launcher, string? note, List<ScenarioResult> results, List<BudgetVerdict> verdicts, List<string> errors) {
    using var buffer = new MemoryStream();
    using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true })) {
      json.WriteStartObject();
      json.WriteString("profile", profile.Name);
      json.WriteString("os", os);
      json.WriteString("build", build);
      json.WriteString("machine", Environment.MachineName);
      json.WriteNumber("processors", Environment.ProcessorCount);
      if (profile.Limits is { } limits) {
        json.WriteStartObject("limits");
        json.WriteNumber("cpus", limits.Cpus);
        json.WriteNumber("memory_mb", limits.MemoryMb);
        json.WriteEndObject();
      }

      json.WriteBoolean("constrained", constrained);
      json.WriteString("cgroup", launcher.ToString().ToLowerInvariant());
      if (note is not null)
        json.WriteString("note", note);

      json.WriteStartArray("errors");
      foreach (var error in errors)
        json.WriteStringValue(error);

      json.WriteEndArray();
      json.WriteStartArray("scenarios");
      foreach (var result in results) {
        json.WriteStartObject();
        json.WriteString("key", result.Key);
        json.WritePropertyName("median");
        WriteValues(json, result.Medians);
        json.WriteStartArray("runs");
        foreach (var run in result.Runs)
          WriteValues(json, run);

        json.WriteEndArray();
        json.WriteEndObject();
      }

      json.WriteEndArray();
      json.WriteStartArray("verdicts");
      foreach (var verdict in verdicts) {
        json.WriteStartObject();
        json.WriteString("key", verdict.Key);
        json.WriteString("metric", verdict.Metric);
        WriteNullable(json, "measured", verdict.Measured);
        WriteNullable(json, "budget", verdict.Budget);
        WriteNullable(json, "limit", verdict.Limit);
        json.WriteBoolean("failed", verdict.Failed);
        json.WriteEndObject();
      }

      json.WriteEndArray();
      json.WriteEndObject();
    }

    return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
  }

  private static void WriteValues(Utf8JsonWriter json, IReadOnlyDictionary<string, double> values) {
    json.WriteStartObject();
    foreach (var (metric, value) in values)
      json.WriteNumber(metric, value);

    json.WriteEndObject();
  }

  private static void WriteNullable(Utf8JsonWriter json, string name, double? value) {
    if (value is { } v)
      json.WriteNumber(name, v);
    else
      json.WriteNull(name);
  }

  private sealed record ScenarioResult(string Key, IReadOnlyList<IReadOnlyDictionary<string, double>> Runs, IReadOnlyDictionary<string, double> Medians);
}

/// <summary>A harness failure that is not a budget verdict: bad arguments, a run that crashed or reported nothing.</summary>
internal sealed class StartupHarnessException(string message) : Exception(message);

/// <summary>The parsed command line of <see cref="StartupHarness"/>.</summary>
internal sealed class StartupOptions {
  public bool Help { get; private set; }
  public string Build { get; private set; } = string.Empty;
  public string Profile { get; private set; } = "desktop";
  public string? BudgetsPath { get; private set; }
  public string? DemoPath { get; private set; }
  public string? ProbePath { get; private set; }
  public string? OutPath { get; private set; }
  public string? Os { get; private set; }
  public int Runs { get; private set; } = 5;
  public CgroupMode Cgroup { get; private set; } = CgroupMode.Auto;
  public IReadOnlyList<string> Scenarios { get; private set; } = StartupHarness.Scenarios;

  /// <exception cref="StartupHarnessException">An unknown switch, a missing value or a bad one.</exception>
  public static StartupOptions Parse(IReadOnlyList<string> args) {
    var options = new StartupOptions();
    for (var i = 0; i < args.Count; ++i) {
      var name = args[i];
      if (name is "-h" or "--help") {
        options.Help = true;
        return options;
      }

      var value = i + 1 < args.Count ? args[++i] : throw new StartupHarnessException($"{name} needs a value");
      switch (name) {
        case "--build":
          options.Build = value is "jit" or "aot" ? value : throw new StartupHarnessException("--build is jit or aot");
          break;
        case "--profile":
          options.Profile = value;
          break;
        case "--budgets":
          options.BudgetsPath = value;
          break;
        case "--demo":
          options.DemoPath = Path.GetFullPath(value);
          break;
        case "--probe":
          options.ProbePath = Path.GetFullPath(value);
          break;
        case "--out":
          options.OutPath = value;
          break;
        case "--os":
          options.Os = value is "linux" or "windows" or "macos" ? value : throw new StartupHarnessException("--os is linux, windows or macos");
          break;
        case "--runs":
          options.Runs = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var runs) && runs > 0
              ? runs
              : throw new StartupHarnessException("--runs is a positive whole number");
          break;
        case "--cgroup":
          options.Cgroup = value switch {
            "auto" => CgroupMode.Auto,
            "off" => CgroupMode.Off,
            "require" => CgroupMode.Require,
            _ => throw new StartupHarnessException("--cgroup is auto, off or require"),
          };
          break;
        case "--scenarios":
          options.Scenarios = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
          foreach (var scenario in options.Scenarios)
            if (scenario is not ("demo" or "demo-minimal" or "fixture-100" or "fixture-1000" or "minimal"))
              throw new StartupHarnessException($"unknown scenario '{scenario}'");
          break;
        default:
          throw new StartupHarnessException($"unknown switch {name}");
      }
    }

    if (options.Build.Length == 0)
      throw new StartupHarnessException("--build jit|aot is required");

    return options;
  }
}
