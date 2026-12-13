namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Runs <see cref="DesignRule"/>s over a design document and keeps their findings current. After every
/// change of the document (a command, undo, redo, a reload) it compares each component with its state
/// before and re-checks only what changed: a rule re-runs for a component when the component is new, has
/// a new type or parent, or one of the rule's <see cref="DesignRule.Properties"/> changed, and, for
/// rules that <see cref="DesignRule.WatchesRelatives"/>, when its parent or a child changed.
/// </summary>
/// <remarks>
/// A fix is a designer command, so <see cref="ApplyFix"/> is one undo step, and the re-check that follows
/// the edit drops the finding it fixed.
/// </remarks>
public sealed class DesignRuleEngine : IDisposable {
  private readonly DesignerCommands _commands;
  private readonly List<DesignRule> _rules;
  private readonly Dictionary<(string Rule, string Component), List<DesignFinding>> _found = [];
  private Dictionary<string, ComponentState> _states = new(StringComparer.Ordinal);
  private DesignRuleSettings _settings;
  private IReadOnlyList<DesignFinding> _findings = [];
  private bool _disposed;

  /// <summary>Starts checking a document.</summary>
  /// <param name="commands">The document's command layer: its history, catalog, scene, and the commands fixes run.</param>
  /// <param name="rules">The rules; <see cref="Builtin"/> by default.</param>
  /// <param name="settings">The severities; <see cref="DesignRuleSettings.Default"/> by default.</param>
  public DesignRuleEngine(DesignerCommands commands, IEnumerable<DesignRule>? rules = null, DesignRuleSettings? settings = null) {
    ArgumentNullException.ThrowIfNull(commands);
    _commands = commands;
    _rules = [.. rules ?? Builtin];
    var duplicate = _rules.GroupBy(r => r.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
    if (duplicate is not null)
      throw new ArgumentException($"Two rules have the id {duplicate.Key}.", nameof(rules));

    _settings = settings ?? DesignRuleSettings.Default;
    commands.History.Changed += this.OnHistoryChanged;
    this.Refresh();
  }

  /// <summary>The designer's own rules (see <c>docs/designer-rules.md</c>).</summary>
  public static IReadOnlyList<DesignRule> Builtin { get; } = BuiltinRules.Create();

  /// <summary>The rules, in the order given.</summary>
  public IReadOnlyList<DesignRule> Rules => _rules;

  /// <summary>The severities; setting them re-checks everything.</summary>
  public DesignRuleSettings Settings {
    get => _settings;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _settings = value;
      this.Refresh();
    }
  }

  /// <summary>The current findings, by component in document order (the form first), then by rule id.</summary>
  public IReadOnlyList<DesignFinding> Findings => _findings;

  /// <summary>How many single-component checks ran since the engine started.</summary>
  public int CheckCount { get; private set; }

  /// <summary>Raised when <see cref="Findings"/> changed.</summary>
  public event EventHandler? FindingsChanged;

  /// <summary>The rule of an id, or <see langword="null"/>.</summary>
  public DesignRule? Find(string id) => _rules.Find(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));

  /// <summary>The findings about one component.</summary>
  public IEnumerable<DesignFinding> FindingsOf(string component) => _findings.Where(f => f.Component == component);

  /// <summary>Re-checks every component with every enabled rule.</summary>
  public void Refresh() {
    _found.Clear();
    var document = _commands.History.Document;
    _states = Snapshot(document);
    var context = this.NewContext(document);
    foreach (var component in All(document))
      foreach (var rule in _rules)
        this.Run(rule, component, context);

    this.Publish();
  }

  /// <summary>Applies one of a finding's fixes through its command: one undo step.</summary>
  /// <returns>The command's result; a refused fix carries its error.</returns>
  public DesignerCommandResult ApplyFix(DesignFix fix) {
    ArgumentNullException.ThrowIfNull(fix);
    return _commands.Execute(fix.Command, fix.Arguments.DeepClone().AsObject());
  }

  /// <inheritdoc/>
  public void Dispose() {
    if (_disposed)
      return;

    _disposed = true;
    _commands.History.Changed -= this.OnHistoryChanged;
  }

  private void OnHistoryChanged(object? sender, EventArgs e) {
    var document = _commands.History.Document;
    var states = Snapshot(document);
    Dictionary<string, HashSet<string>?> changed = new(StringComparer.Ordinal); // null: everything changed
    foreach (var (name, state) in states)
      if (!_states.TryGetValue(name, out var old) || old.TypeName != state.TypeName || old.Parent != state.Parent)
        changed[name] = null;
      else if (old.Changes(state) is { Count: > 0 } properties)
        changed[name] = properties;

    var before = _states;
    var removed = before.Keys.Where(n => !states.ContainsKey(n)).ToList();
    _states = states;
    if (changed.Count == 0 && removed.Count == 0)
      return;

    foreach (var key in _found.Keys.Where(k => removed.Contains(k.Component)).ToList())
      _found.Remove(key);

    var context = this.NewContext(document);
    var components = All(document).ToDictionary(c => c.Name, StringComparer.Ordinal);
    foreach (var rule in _rules) {
      HashSet<string> targets = new(StringComparer.Ordinal);
      foreach (var (name, properties) in changed)
        if (properties is null || rule.Properties is null || properties.Overlaps(rule.Properties)) {
          targets.Add(name);
          if (rule.WatchesRelatives)
            AddRelatives(name);
        }

      if (rule.WatchesRelatives)
        foreach (var name in removed)
          AddRelatives(name);

      if (rule.WatchesForm && (targets.Count > 0 || removed.Count > 0))
        targets.UnionWith(components.Keys);

      foreach (var name in targets)
        if (components.TryGetValue(name, out var component))
          this.Run(rule, component, context);

      // The parents and children of a changed component, before and after the edit.
      void AddRelatives(string name) {
        foreach (var map in (Dictionary<string, ComponentState>[])[before, states])
          if (map.TryGetValue(name, out var state)) {
            if (state.Parent is { } parent)
              targets.Add(parent);

            targets.UnionWith(state.Children);
          }
      }
    }

    this.Publish();
  }

  private void Run(DesignRule rule, DesignComponent component, DesignRuleContext context) {
    var key = (rule.Id, component.Name);
    _found.Remove(key);
    var severity = _settings.SeverityOf(rule);
    if (severity == DesignRuleSeverity.None || !rule.AppliesTo(component, context))
      return;

    ++this.CheckCount;
    List<DesignFinding> findings = [.. rule.Check(component, context).Select(f => f with { Severity = severity })];
    if (findings.Count > 0)
      _found[key] = findings;
  }

  private void Publish() {
    var order = All(_commands.History.Document).Select((c, i) => (c.Name, i)).ToDictionary(p => p.Name, p => p.i, StringComparer.Ordinal);
    IReadOnlyList<DesignFinding> findings = [.. _found.Values.SelectMany(f => f)
      .OrderBy(f => order.GetValueOrDefault(f.Component, int.MaxValue))
      .ThenBy(f => f.RuleId, StringComparer.Ordinal)];
    if (findings.SequenceEqual(_findings, FindingComparer.Instance))
      return;

    _findings = findings;
    this.FindingsChanged?.Invoke(this, EventArgs.Empty);
  }

  private DesignRuleContext NewContext(DesignDocument document) => new(document, _commands.Catalog, () => _commands.Scene);

  private static IEnumerable<DesignComponent> All(DesignDocument document)
    => document.RootComponent is { } root ? [root, .. document.Components] : document.Components;

  private static Dictionary<string, ComponentState> Snapshot(DesignDocument document) {
    Dictionary<string, ComponentState> states = new(StringComparer.Ordinal);
    foreach (var component in All(document))
      states[component.Name] = new(
        component.TypeName,
        component.Parent?.Name,
        component.Properties.ToDictionary(p => p.Name, p => p.Value.Code, StringComparer.Ordinal),
        [.. component.Children.Select(c => c.Name)]);

    return states;
  }

  private sealed record ComponentState(string TypeName, string? Parent, Dictionary<string, string> Properties, string[] Children) {
    public HashSet<string> Changes(ComponentState now) {
      HashSet<string> changed = new(StringComparer.Ordinal);
      foreach (var (name, code) in now.Properties)
        if (!this.Properties.TryGetValue(name, out var old) || old != code)
          changed.Add(name);
      foreach (var name in this.Properties.Keys)
        if (!now.Properties.ContainsKey(name))
          changed.Add(name);

      // A child added or removed changes the component's Controls.
      if (!this.Children.SequenceEqual(now.Children))
        changed.Add("Controls");

      return changed;
    }
  }

  private sealed class FindingComparer : IEqualityComparer<DesignFinding> {
    public static readonly FindingComparer Instance = new();

    public bool Equals(DesignFinding? x, DesignFinding? y)
      => x is not null && y is not null && x.RuleId == y.RuleId && x.Severity == y.Severity && x.Component == y.Component && x.Property == y.Property && x.Message == y.Message;

    public int GetHashCode(DesignFinding obj) => HashCode.Combine(obj.RuleId, obj.Component, obj.Message);
  }
}
