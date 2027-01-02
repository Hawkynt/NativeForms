namespace Hawkynt.NativeForms;

public partial class Form {
  private BreakpointCollection? _breakpoints;
  private List<BreakpointSlot>? _breakpointSlots;
  private bool _updatingBreakpoint;

  /// <summary>
  /// Named width thresholds that switch the form between layouts at run time — a side panel that turns
  /// into a hamburger pane below 800 pixels, a ribbon that minimizes on a small screen — without
  /// hand-written resize code. Widths are logical (96-DPI) pixels, so a breakpoint means the same
  /// physical width at every scale. See <see cref="ActiveBreakpoint"/> and
  /// <see cref="AddBreakpointOverride{TComponent, TValue}"/>.
  /// </summary>
  public BreakpointCollection Breakpoints => _breakpoints ??= new(this);

  /// <summary>The breakpoint in force, or <see langword="null"/> while none holds (or none is defined).</summary>
  public Breakpoint? ActiveBreakpoint { get; private set; }

  /// <summary>
  /// How far past a threshold, in logical pixels, the width must move before the breakpoint switches —
  /// so a window dragged back and forth across 800 does not flip its layout on every pixel. Defaults to 4.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int BreakpointHysteresis {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      field = value;
    }
  } = 4;

  /// <summary>Raised after <see cref="ActiveBreakpoint"/> changes, once the overrides are applied.</summary>
  public event EventHandler<BreakpointChangedEventArgs>? BreakpointChanged;

  /// <summary>Raises <see cref="BreakpointChanged"/>.</summary>
  protected virtual void OnBreakpointChanged(BreakpointChangedEventArgs e) => this.BreakpointChanged?.Invoke(this, e);

  /// <summary>
  /// Registers what one property of one component is while breakpoint <paramref name="breakpoint"/> is
  /// active. The property is named by <paramref name="property"/> and read and written through the two
  /// delegates — no reflection, so the table survives trimming and NativeAOT. Its value outside every
  /// breakpoint that overrides it is captured the first time an override replaces it and restored when
  /// none applies.
  /// </summary>
  /// <example>
  /// <code>
  /// Breakpoints.Add(new Breakpoint("Narrow", 0));
  /// Breakpoints.Add(new Breakpoint("Wide", 800));
  /// AddBreakpointOverride("Narrow", details, "Visible", static c => c.Visible, static (c, v) => c.Visible = v, false);
  /// AddBreakpointOverride("Narrow", nav, "PaneDisplayMode", static c => c.PaneDisplayMode,
  ///     static (c, v) => c.PaneDisplayMode = v, NavigationViewPaneDisplayMode.Minimal);
  /// </code>
  /// </example>
  /// <exception cref="ArgumentException"><paramref name="breakpoint"/> or <paramref name="property"/> is empty.</exception>
  public void AddBreakpointOverride<TComponent, TValue>(
      string breakpoint,
      TComponent component,
      string property,
      Func<TComponent, TValue> getter,
      Action<TComponent, TValue> setter,
      TValue value) where TComponent : class {
    ArgumentException.ThrowIfNullOrEmpty(breakpoint);
    ArgumentNullException.ThrowIfNull(component);
    ArgumentException.ThrowIfNullOrEmpty(property);
    ArgumentNullException.ThrowIfNull(getter);
    ArgumentNullException.ThrowIfNull(setter);

    var slots = _breakpointSlots ??= [];
    BreakpointSlot<TComponent, TValue>? slot = null;
    foreach (var existing in slots)
      if (existing is BreakpointSlot<TComponent, TValue> typed && ReferenceEquals(typed.Component, component) && typed.Property == property) {
        slot = typed;
        break;
      }

    if (slot is null) {
      slot = new BreakpointSlot<TComponent, TValue>(component, property, getter, setter);
      slots.Add(slot);
    }

    slot.Set(breakpoint, value);

    // A table written after the switch applies at once.
    if (this.ActiveBreakpoint is { } active && active.Name == breakpoint)
      this.ApplySlots(active);
  }

  /// <summary>
  /// Called after the override table of a newly active breakpoint is applied, inside the same
  /// <see cref="Control.SuspendLayout"/>/<see cref="Control.ResumeLayout()"/>. A designer-generated form
  /// overrides it in its <c>.Designer.cs</c> for what the table cannot express.
  /// </summary>
  /// <param name="breakpoint">The breakpoint now active, or <see langword="null"/>.</param>
  protected virtual void ApplyBreakpoint(Breakpoint? breakpoint) { }

  /// <summary>Re-evaluates <see cref="ActiveBreakpoint"/> against the current client size and DPI.</summary>
  /// <param name="fresh">Ignore the hysteresis band — the breakpoints themselves changed, not the width.</param>
  internal void UpdateBreakpoint(bool fresh = false) {
    if (_updatingBreakpoint)
      return;

    var scale = this.Backend?.GetDpiScale() ?? 1.0;
    if (scale <= 0)
      scale = 1.0;

    var size = this.ClientSize;
    var width = (int)Math.Round(size.Width / scale);
    var height = (int)Math.Round(size.Height / scale);
    var next = this.SelectBreakpoint(width, height, scale, fresh);
    if (ReferenceEquals(next, this.ActiveBreakpoint))
      return;

    _updatingBreakpoint = true;
    var previous = this.ActiveBreakpoint;
    this.SuspendLayout();
    try {
      this.ActiveBreakpoint = next;
      this.ApplySlots(next);
      this.ApplyBreakpoint(next);
    } finally {
      this.ResumeLayout();
      _updatingBreakpoint = false;
    }

    this.OnBreakpointChanged(new BreakpointChangedEventArgs(previous, next));
  }

  /// <summary>
  /// The breakpoint for a logical width, with hysteresis: from the active one, a larger breakpoint takes
  /// over only once the width is <see cref="BreakpointHysteresis"/> past its threshold, and a smaller one
  /// only once the width is that far below the active threshold.
  /// </summary>
  private Breakpoint? SelectBreakpoint(int width, int height, double scale, bool fresh) {
    if (_breakpoints is not { Count: > 0 } breakpoints)
      return null;

    var active = this.ActiveBreakpoint;
    if (fresh || active is null || !breakpoints.Contains(active) || !active.ConditionsHold(width, height, scale))
      return Highest(breakpoints, width, height, scale);

    var band = this.BreakpointHysteresis;
    var up = Highest(breakpoints, width - band, height, scale);
    if (up is not null && up.MinWidth > active.MinWidth)
      return up;

    var down = Highest(breakpoints, width + band, height, scale);
    if (down is null || down.MinWidth < active.MinWidth)
      return Highest(breakpoints, width, height, scale);

    return active;

    static Breakpoint? Highest(BreakpointCollection all, int width, int height, double scale) {
      Breakpoint? best = null;
      for (var i = 0; i < all.Count; ++i) {
        var candidate = all[i];
        if (candidate.MinWidth <= width && candidate.ConditionsHold(width, height, scale) && (best is null || candidate.MinWidth > best.MinWidth))
          best = candidate;
      }

      return best;
    }
  }

  /// <summary>Puts every overridden property at its value for <paramref name="breakpoint"/>: the override
  /// when there is one, else the captured base value.</summary>
  private void ApplySlots(Breakpoint? breakpoint) {
    if (_breakpointSlots is not { } slots)
      return;

    foreach (var slot in slots)
      slot.Apply(breakpoint?.Name);
  }

  /// <inheritdoc/>
  private protected override void OnBoundsChanged() {
    // The resize and a breakpoint switch it causes share one layout pass.
    this.SuspendLayout();
    try {
      this.UpdateBreakpoint();
      base.OnBoundsChanged();
    } finally {
      this.ResumeLayout();
    }
  }

  /// <summary>One overridden property of one component, with its value per breakpoint.</summary>
  private abstract class BreakpointSlot {
    public abstract void Apply(string? breakpoint);
  }

  private sealed class BreakpointSlot<TComponent, TValue>(
      TComponent component,
      string property,
      Func<TComponent, TValue> getter,
      Action<TComponent, TValue> setter) : BreakpointSlot where TComponent : class {
    private readonly List<(string Breakpoint, TValue Value)> _values = [];
    private TValue _base = default!;
    private bool _hasBase;
    private bool _overridden;

    public TComponent Component { get; } = component;

    public string Property { get; } = property;

    public void Set(string breakpoint, TValue value) {
      for (var i = 0; i < _values.Count; ++i)
        if (_values[i].Breakpoint == breakpoint) {
          _values[i] = (breakpoint, value);
          return;
        }

      _values.Add((breakpoint, value));
    }

    public override void Apply(string? breakpoint) {
      for (var i = 0; i < _values.Count; ++i)
        if (_values[i].Breakpoint == breakpoint) {
          // Capture what the property is outside every breakpoint before the first override replaces it.
          if (!_overridden) {
            _base = getter(this.Component);
            _hasBase = true;
            _overridden = true;
          }

          setter(this.Component, _values[i].Value);
          return;
        }

      if (_overridden && _hasBase)
        setter(this.Component, _base);

      _overridden = false;
    }
  }
}
