using Hawkynt.NativeForms.Benchmarks.Startup;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The startup and memory harness of PRD §4 (#277): the budget file, the verdicts that fail a regression and
/// name its metric, the startup report it reads and the cgroup command line it runs a profile under.
/// </summary>
[TestFixture]
public sealed class StartupBudgetTests {
  private const string Budgets = """
    {
      "tolerance": { "startup_ms": 0.5, "working_set_kb": 0.25 },
      "profiles": {
        "desktop": { "limits": null, "budgets": { "linux": { "demo/aot": { "startup_ms": 400, "working_set_kb": 40000 } } } },
        "low": { "description": "1 core, 512 MiB", "limits": { "cpus": 1, "memory_mb": 512 },
                 "budgets": { "linux": { "demo/aot": { "startup_ms": 800, "managed_heap_kb": 9000 } } } }
      }
    }
    """;

  private static Dictionary<string, double> Measured(double startup, double workingSet, double heap) => new() {
    ["startup_ms"] = startup,
    ["working_set_kb"] = workingSet,
    ["managed_heap_kb"] = heap,
  };

  [Test]
  public void Reads_profiles_limits_and_tolerances() {
    var budgets = StartupBudgets.Parse(Budgets);

    Assert.That(budgets.Profiles.Keys, Is.EquivalentTo(new[] { "desktop", "low" }));
    Assert.That(budgets.Profiles["desktop"].Limits, Is.Null);
    Assert.That(budgets.Profiles["low"].Limits, Is.EqualTo(new StartupLimits(1, 512)));
    Assert.That(budgets.ToleranceOf("startup_ms"), Is.EqualTo(0.5));
    Assert.That(budgets.ToleranceOf("managed_heap_kb"), Is.Zero);
    Assert.That(budgets.Profiles["low"].For("linux", "demo/aot")["startup_ms"], Is.EqualTo(800));
    Assert.That(budgets.Profiles["low"].For("windows", "demo/aot"), Is.Empty);
  }

  [Test]
  public void Within_tolerance_passes() {
    var budgets = StartupBudgets.Parse(Budgets);
    var verdicts = budgets.Check(budgets.Profiles["desktop"], "linux", "demo/aot", Measured(599, 49_999, 7000));

    Assert.That(verdicts.Where(v => v.Failed), Is.Empty);
    Assert.That(verdicts.Single(v => v.Metric == "managed_heap_kb").Budget, Is.Null, "measured without a budget is reported, not gated");
  }

  [Test]
  public void Regression_past_tolerance_fails_and_names_the_metric() {
    var budgets = StartupBudgets.Parse(Budgets);
    var verdicts = budgets.Check(budgets.Profiles["desktop"], "linux", "demo/aot", Measured(601, 40_000, 7000));

    var failure = verdicts.Single(v => v.Failed);
    Assert.That(failure.Metric, Is.EqualTo("startup_ms"));
    Assert.That(failure.Limit, Is.EqualTo(600));
    Assert.That(failure.ToString(), Does.StartWith("FAIL desktop/linux demo/aot startup_ms: 601 exceeds the budget 400 by 50 %"));
  }

  [Test]
  public void Memory_regression_fails_on_its_own_tolerance() {
    var budgets = StartupBudgets.Parse(Budgets);
    var verdicts = budgets.Check(budgets.Profiles["desktop"], "linux", "demo/aot", Measured(100, 50_001, 7000));

    Assert.That(verdicts.Single(v => v.Failed).Metric, Is.EqualTo("working_set_kb"));
  }

  [TestCase(100, 1)]
  [TestCase(200, 1)]
  [TestCase(260, 1.3)]
  [TestCase(900, StartupBudgets.MaximumSlowness)]
  public void Slowness_follows_the_reference_work_and_never_tightens(double referenceMs, double expected) {
    var budgets = StartupBudgets.Parse("""{ "profiles": { "desktop": { "budgets": { "macos": { "reference/jit": { "startup_ms": 200 } } } } } }""");

    Assert.That(StartupBudgets.Slowness(budgets.Profiles["desktop"], "macos", "jit", referenceMs), Is.EqualTo(expected).Within(1e-9));
    Assert.That(StartupBudgets.Slowness(budgets.Profiles["desktop"], "macos", "aot", referenceMs), Is.EqualTo(1), "no reference budget");
  }

  [Test]
  public void A_slow_machine_widens_the_timing_limit_but_not_the_memory_limits() {
    // #705: demo/jit took 2259 ms against a limit of 1920 on a runner whose every timing was 30 to 45 % high.
    var budgets = StartupBudgets.Parse(Budgets);
    var verdicts = budgets.Check(budgets.Profiles["desktop"], "linux", "demo/aot", Measured(780, 50_001, 7000), slowness: 1.4);

    Assert.That(verdicts.Single(v => v.Metric == "startup_ms").Limit, Is.EqualTo(840).Within(1e-9));
    Assert.That(verdicts.Single(v => v.Failed).Metric, Is.EqualTo("working_set_kb"));
  }

  [Test]
  public void Budgeted_metric_that_was_not_measured_fails() {
    var budgets = StartupBudgets.Parse(Budgets);
    var verdicts = budgets.Check(budgets.Profiles["low"], "linux", "demo/aot", new Dictionary<string, double> { ["startup_ms"] = 700 });

    var failure = verdicts.Single(v => v.Failed);
    Assert.That(failure.Metric, Is.EqualTo("managed_heap_kb"));
    Assert.That(failure.ToString(), Does.Contain("not measured"));
  }

  [TestCase("""{ "profiles": { "x": { "budgets": { "linux": { "demo/jit": { "startup_seconds": 1 } } } } } }""", "startup_seconds")]
  [TestCase("""{ "profiles": { "x": { "budgets": { "linux": { "demo/jit": { "startup_ms": -1 } } } } } }""", "greater than 0")]
  [TestCase("""{ "profiles": { "x": { "limits": { "cpus": 1 } } } }""", "memory_mb")]
  [TestCase("""{ "tolerance": { "startup_ms": "high" }, "profiles": {} }""", "must be a number")]
  [TestCase("""{ }""", "no 'profiles'")]
  public void Malformed_budget_file_is_refused_with_the_place(string json, string message)
    => Assert.That(() => StartupBudgets.Parse(json), Throws.TypeOf<FormatException>().With.Message.Contains(message));

  [Test]
  public void Committed_budget_file_covers_every_leg() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    var budgets = StartupBudgets.Parse(File.ReadAllText(Path.Combine(root!.FullName, "NativeForms.Benchmarks", "startup-budgets.json")));
    Assert.That(budgets.Profiles.Keys, Is.SupersetOf(new[] { "desktop", "low", "tiny" }));
    Assert.That(budgets.Profiles["low"].Limits, Is.EqualTo(new StartupLimits(1, 512)));
    Assert.That(budgets.Profiles["tiny"].Limits, Is.EqualTo(new StartupLimits(1, 256)));

    // Every CI leg gates every scenario in both builds: desktop on all three systems, the constrained
    // profiles on Linux, the only system with cgroups.
    foreach (var (profile, systems) in new[] { ("desktop", new[] { "linux", "windows", "macos" }), ("low", new[] { "linux" }), ("tiny", new[] { "linux" }) })
      foreach (var os in systems)
        foreach (var build in new[] { "jit", "aot" }) {
          Assert.That(budgets.Profiles[profile].For(os, $"{StartupBudgets.Reference}/{build}").Keys, Is.EqualTo(new[] { "startup_ms" }), $"{profile}/{os} reference/{build}");
          foreach (var scenario in StartupHarness.Scenarios)
            Assert.That(budgets.Profiles[profile].For(os, $"{scenario}/{build}").Keys, Is.EquivalentTo(StartupBudgets.Metrics),
                $"{profile}/{os} {scenario}/{build}");
        }
  }

  [Test]
  public void Report_line_is_found_among_other_output() {
    var values = StartupHarness.ParseReport("""
      phase constructed: 12.0 ms
      startup-to-loaded: 30.5 ms
      startup-report {"scenario":"demo","runtime":"aot","startup_ms":81.5,"working_set_kb":40960,"managed_heap_kb":7135}
      """.Replace("\n", "\r\n"));

    Assert.That(values["startup_ms"], Is.EqualTo(81.5));
    Assert.That(values["working_set_kb"], Is.EqualTo(40960));
    Assert.That(values.ContainsKey("scenario"), Is.False, "only numbers are metrics");
  }

  [Test]
  public void Run_without_a_report_is_a_harness_error()
    => Assert.That(() => StartupHarness.ParseReport("startup-to-loaded: 30 ms\n"), Throws.TypeOf<StartupHarnessException>().With.Message.Contains("no startup report"));

  [Test]
  public void Median_of_odd_and_even_run_counts() {
    var odd = StartupHarness.Medians([Run(300), Run(100), Run(200)]);
    var even = StartupHarness.Medians([Run(400), Run(100), Run(300), Run(200)]);

    Assert.That(odd["startup_ms"], Is.EqualTo(200));
    Assert.That(even["startup_ms"], Is.EqualTo(250));

    static IReadOnlyDictionary<string, double> Run(double startup) => new Dictionary<string, double> { ["startup_ms"] = startup };
  }

  [Test]
  public void Unconstrained_run_is_the_bare_command() {
    var (file, arguments) = StartupHarness.Wrap(CgroupLauncher.None, new StartupLimits(1, 512), 0, 0, "/app/demo", ["--measure-startup"]);

    Assert.That(file, Is.EqualTo("/app/demo"));
    Assert.That(arguments, Is.EqualTo(new[] { "--measure-startup" }));
  }

  [Test]
  public void User_scope_applies_memory_swap_and_cpu_limits() {
    var (file, arguments) = StartupHarness.Wrap(CgroupLauncher.User, new StartupLimits(1, 256), 0, 0, "/app/probe", ["--scenario", "fixture-100"]);

    Assert.That(file, Is.EqualTo("systemd-run"));
    Assert.That(arguments, Is.EqualTo(new[] {
      "--user", "--scope", "--quiet",
      "-p", "MemoryMax=256M", "-p", "MemorySwapMax=0", "-p", "CPUQuota=100%",
      "--", "/app/probe", "--scenario", "fixture-100",
    }));
  }

  [Test]
  public void Sudo_scope_runs_the_process_as_the_calling_user() {
    var (file, arguments) = StartupHarness.Wrap(CgroupLauncher.Sudo, new StartupLimits(2, 512), 1001, 118, "/app/demo", []);

    Assert.That(file, Is.EqualTo("sudo"));
    Assert.That(arguments, Is.EqualTo(new[] {
      "-n", "--preserve-env", "systemd-run", "--scope", "--quiet", "--uid=1001", "--gid=118",
      "-p", "MemoryMax=512M", "-p", "MemorySwapMax=0", "-p", "CPUQuota=200%",
      "--", "/app/demo",
    }));
  }

  [TestCase(new[] { "--profile", "low" }, "--build")]
  [TestCase(new[] { "--build", "native" }, "jit or aot")]
  [TestCase(new[] { "--build", "jit", "--runs", "0" }, "positive")]
  [TestCase(new[] { "--build", "jit", "--cgroup", "maybe" }, "auto, off or require")]
  [TestCase(new[] { "--build", "jit", "--scenarios", "demo,editor" }, "editor")]
  [TestCase(new[] { "--build", "jit", "--frobnicate", "1" }, "unknown switch")]
  public void Bad_command_line_is_refused(string[] args, string message)
    => Assert.That(() => StartupOptions.Parse(args), Throws.TypeOf<StartupHarnessException>().With.Message.Contains(message));
}
