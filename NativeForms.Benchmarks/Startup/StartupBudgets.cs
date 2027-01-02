using System.Globalization;
using System.Text.Json;

namespace Hawkynt.NativeForms.Benchmarks.Startup;

/// <summary>The resource limits a profile runs under: CPU cores and memory, applied as a cgroup on Linux.</summary>
/// <param name="Cpus">Cores the process may use.</param>
/// <param name="MemoryMb">Memory the process may use, in MiB (swap excluded).</param>
internal sealed record StartupLimits(int Cpus, int MemoryMb);

/// <summary>A named measuring profile: its limits and its budgets per operating system and scenario.</summary>
/// <param name="Name">The profile's key: <c>desktop</c>, <c>low</c>, <c>tiny</c>.</param>
/// <param name="Description">What the profile stands for.</param>
/// <param name="Limits">The limits, or <see langword="null"/> for an unconstrained run.</param>
/// <param name="Budgets">Operating system (<c>linux</c>, <c>windows</c>, <c>macos</c>) to scenario key (<c>demo/aot</c>)
/// to metric to budget.</param>
internal sealed record StartupProfile(
    string Name,
    string Description,
    StartupLimits? Limits,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>> Budgets) {
  /// <summary>The budgets of one scenario on one system, or an empty map when none are set.</summary>
  public IReadOnlyDictionary<string, double> For(string os, string key)
    => this.Budgets.TryGetValue(os, out var keys) && keys.TryGetValue(key, out var metrics)
        ? metrics
        : new Dictionary<string, double>();
}

/// <summary>
/// The startup and memory budgets of PRD §4 (#277), read from <c>startup-budgets.json</c>: per-metric
/// tolerances and the profiles. A measurement fails its budget when it exceeds the budget by more than the
/// metric's tolerance; the budgets are the expected values, the tolerance is the regression allowance.
/// </summary>
internal sealed class StartupBudgets {
  /// <summary>The metrics a budget may name, as the startup report writes them.</summary>
  public static readonly IReadOnlyList<string> Metrics = ["startup_ms", "working_set_kb", "managed_heap_kb"];

  private StartupBudgets(IReadOnlyDictionary<string, double> tolerances, IReadOnlyDictionary<string, StartupProfile> profiles) {
    this.Tolerances = tolerances;
    this.Profiles = profiles;
  }

  /// <summary>Metric to tolerance, as a fraction (0.25 allows 25 % over the budget).</summary>
  public IReadOnlyDictionary<string, double> Tolerances { get; }

  /// <summary>Profile name to profile.</summary>
  public IReadOnlyDictionary<string, StartupProfile> Profiles { get; }

  /// <summary>The tolerance of <paramref name="metric"/>; 0 when the file sets none.</summary>
  public double ToleranceOf(string metric) => this.Tolerances.GetValueOrDefault(metric);

  /// <summary>Reads a budget file.</summary>
  /// <exception cref="FormatException">The file is not a budget file; the message says where.</exception>
  public static StartupBudgets Parse(string json) {
    using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    var root = Expect(document.RootElement, JsonValueKind.Object, "the file");

    var tolerances = new Dictionary<string, double>(StringComparer.Ordinal);
    if (root.TryGetProperty("tolerance", out var tolerance))
      foreach (var entry in Expect(tolerance, JsonValueKind.Object, "tolerance").EnumerateObject())
        tolerances[KnownMetric(entry.Name, "tolerance")] = NonNegative(entry.Value, $"tolerance.{entry.Name}");

    if (!root.TryGetProperty("profiles", out var profilesElement))
      throw new FormatException("The budget file has no 'profiles'.");

    var profiles = new Dictionary<string, StartupProfile>(StringComparer.Ordinal);
    foreach (var profile in Expect(profilesElement, JsonValueKind.Object, "profiles").EnumerateObject())
      profiles[profile.Name] = ReadProfile(profile.Name, Expect(profile.Value, JsonValueKind.Object, $"profiles.{profile.Name}"));

    return new(tolerances, profiles);
  }

  /// <summary>Checks one scenario's measurements against its budgets.</summary>
  /// <param name="profile">The profile measured.</param>
  /// <param name="os">The operating system measured on.</param>
  /// <param name="key">The scenario and build, such as <c>demo/aot</c>.</param>
  /// <param name="measured">Metric to measured value.</param>
  /// <param name="slowness">How much slower than the budgets' machine this one ran (<see cref="Slowness"/>); it widens the timing's limit only.</param>
  /// <returns>One verdict per metric that was measured or budgeted, in <see cref="Metrics"/> order.</returns>
  public IReadOnlyList<BudgetVerdict> Check(StartupProfile profile, string os, string key, IReadOnlyDictionary<string, double> measured, double slowness = 1) {
    var budgets = profile.For(os, key);
    var verdicts = new List<BudgetVerdict>();
    foreach (var metric in Metrics) {
      var hasValue = measured.TryGetValue(metric, out var value);
      var hasBudget = budgets.TryGetValue(metric, out var budget);
      if (!hasValue && !hasBudget)
        continue;

      verdicts.Add(new(profile.Name, os, key, metric,
          hasValue ? value : null,
          hasBudget ? budget : null,
          hasBudget ? budget * (1 + this.ToleranceOf(metric)) * (metric == "startup_ms" ? slowness : 1) : null));
    }

    return verdicts;
  }

  /// <summary>The scenario that times fixed work without the toolkit; its budget is what that work takes on the budgets' machine.</summary>
  public const string Reference = "reference";

  /// <summary>The most a slow machine widens a timing's limit: past it the run says nothing about the toolkit.</summary>
  public const double MaximumSlowness = 2;

  /// <summary>
  /// How much slower than the budgets' machine this one ran the reference work: 1 for a machine as fast or faster (the
  /// limit never tightens) and without a reference budget, at most <see cref="MaximumSlowness"/>.
  /// </summary>
  public static double Slowness(StartupProfile profile, string os, string build, double referenceMs)
    => profile.For(os, $"{Reference}/{build}").TryGetValue("startup_ms", out var budget)
        ? Math.Clamp(referenceMs / budget, 1, MaximumSlowness)
        : 1;

  private static StartupProfile ReadProfile(string name, JsonElement element) {
    var description = element.TryGetProperty("description", out var text) && text.ValueKind == JsonValueKind.String
        ? text.GetString()!
        : string.Empty;

    StartupLimits? limits = null;
    if (element.TryGetProperty("limits", out var limitsElement) && limitsElement.ValueKind != JsonValueKind.Null) {
      var path = $"profiles.{name}.limits";
      Expect(limitsElement, JsonValueKind.Object, path);
      limits = new(
          (int)Positive(Required(limitsElement, "cpus", path), $"{path}.cpus"),
          (int)Positive(Required(limitsElement, "memory_mb", path), $"{path}.memory_mb"));
    }

    var budgets = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>>(StringComparer.Ordinal);
    if (element.TryGetProperty("budgets", out var budgetsElement))
      foreach (var os in Expect(budgetsElement, JsonValueKind.Object, $"profiles.{name}.budgets").EnumerateObject()) {
        var keys = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);
        foreach (var key in Expect(os.Value, JsonValueKind.Object, $"profiles.{name}.budgets.{os.Name}").EnumerateObject()) {
          var path = $"profiles.{name}.budgets.{os.Name}.{key.Name}";
          var metrics = new Dictionary<string, double>(StringComparer.Ordinal);
          foreach (var metric in Expect(key.Value, JsonValueKind.Object, path).EnumerateObject())
            metrics[KnownMetric(metric.Name, path)] = Positive(metric.Value, $"{path}.{metric.Name}");

          keys[key.Name] = metrics;
        }

        budgets[os.Name] = keys;
      }

    return new(name, description, limits, budgets);
  }

  private static JsonElement Expect(JsonElement element, JsonValueKind kind, string path)
    => element.ValueKind == kind
        ? element
        : throw new FormatException($"{path} must be a JSON {kind.ToString().ToLowerInvariant()}, not {element.ValueKind.ToString().ToLowerInvariant()}.");

  private static JsonElement Required(JsonElement element, string property, string path)
    => element.TryGetProperty(property, out var value) ? value : throw new FormatException($"{path} has no '{property}'.");

  private static string KnownMetric(string metric, string path) {
    foreach (var known in Metrics)
      if (known == metric)
        return metric;

    throw new FormatException($"{path} names '{metric}', which is not a metric; use {string.Join(", ", Metrics)}.");
  }

  private static double Positive(JsonElement element, string path) {
    var value = Number(element, path);
    return value > 0 ? value : throw new FormatException($"{path} must be greater than 0.");
  }

  private static double NonNegative(JsonElement element, string path) {
    var value = Number(element, path);
    return value >= 0 ? value : throw new FormatException($"{path} must not be negative.");
  }

  private static double Number(JsonElement element, string path)
    => element.ValueKind == JsonValueKind.Number ? element.GetDouble() : throw new FormatException($"{path} must be a number.");
}

/// <summary>One metric of one scenario held against its budget.</summary>
/// <param name="Profile">The profile.</param>
/// <param name="Os">The operating system.</param>
/// <param name="Key">The scenario and build, such as <c>demo/aot</c>.</param>
/// <param name="Metric">The metric, such as <c>startup_ms</c>.</param>
/// <param name="Measured">The measured value, or <see langword="null"/> when the run did not report it.</param>
/// <param name="Budget">The budget, or <see langword="null"/> when none is set.</param>
/// <param name="Limit">The budget plus its tolerance: the value a measurement must not exceed.</param>
internal sealed record BudgetVerdict(string Profile, string Os, string Key, string Metric, double? Measured, double? Budget, double? Limit) {
  /// <summary>Whether the measurement regressed past the tolerance, or a budgeted metric was not measured.</summary>
  public bool Failed => this.Limit is { } limit && (this.Measured is not { } measured || measured > limit);

  /// <summary>The verdict in one line, naming the metric.</summary>
  public override string ToString() {
    var where = $"{this.Profile}/{this.Os} {this.Key} {this.Metric}";
    if (this.Measured is not { } measured)
      return $"FAIL {where}: not measured (budget {Format(this.Budget!.Value)})";
    if (this.Budget is not { } budget)
      return $"info {where}: {Format(measured)} (no budget)";

    var percent = (measured / budget - 1) * 100;
    return this.Failed
        ? $"FAIL {where}: {Format(measured)} exceeds the budget {Format(budget)} by {percent:F0} %, past the tolerance limit {Format(this.Limit!.Value)}"
        : $"ok   {where}: {Format(measured)} within the budget {Format(budget)} (limit {Format(this.Limit!.Value)}, {percent:+0;-0;0} %)";
  }

  private static string Format(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
