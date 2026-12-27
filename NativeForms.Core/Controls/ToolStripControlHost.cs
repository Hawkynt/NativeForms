namespace Hawkynt.NativeForms;

/// <summary>
/// A toolbar item that hosts a real <see cref="Control"/> — a combo box, a date/time picker, a colour
/// button, a check box — among the buttons, the toolbar counterpart of WinForms
/// <c>ToolStripControlHost</c>. The <see cref="ToolStrip"/> parents the control into its own
/// <see cref="Control.Controls"/>, positions it from the item layout, and hides its peer while the
/// item is pushed into the overflow.
/// </summary>
public class ToolStripControlHost : ToolStripItem {
  /// <summary>Creates a host item for the given control.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
  public ToolStripControlHost(Control control) {
    ArgumentNullException.ThrowIfNull(control);

    // A toolbar row is a fixed, deliberately short strip, and several desktops will not draw a combo
    // box or a slider that small — the widget keeps its own minimum and is clipped. Hosted controls
    // therefore stay on the owner-drawn painter, which honours whatever height the bar hands it
    // (PRD §12). An application that wants the platform widget can opt back in per control.
    control.UseNativeWidget ??= false;
    this.Control = control;
    this.OnSubscribeControlEvents(control);
  }

  /// <summary>Creates a host item for the given control with a <see cref="ToolStripItem.Name"/>.</summary>
  /// <param name="control">The hosted control.</param>
  /// <param name="name">The item's name; <see langword="null"/> for none.</param>
  /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
  public ToolStripControlHost(Control control, string? name) : this(control) => this.Name = name!;

  /// <summary>The hosted control.</summary>
  public Control Control { get; }

  /// <summary>The pixel width the toolbar reserves for the item, its inner padding included. On a
  /// <see cref="StatusStrip"/>, 0 gives the item the hosted control's own width plus that padding.</summary>
  public int HostWidth {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  } = 120;

  /// <summary>Gives the hosted control the keyboard focus.</summary>
  public void Focus() => this.Control.Focus();

  /// <summary>Whether the hosted control has the keyboard focus.</summary>
  public bool Focused => this.Control.Focused;

  /// <summary>
  /// Hook for a derived host to subscribe to its control's own events — a numeric box's
  /// <c>ValueChanged</c>, say — and re-raise them as item events. Called once from the constructor;
  /// the host's own forwarded events (<see cref="KeyDown"/>, <see cref="Enter"/>, …) need no call.
  /// </summary>
  protected virtual void OnSubscribeControlEvents(Control? control) { }

  /// <summary>Counterpart of <see cref="OnSubscribeControlEvents"/>, called from <see cref="Dispose"/>.</summary>
  protected virtual void OnUnsubscribeControlEvents(Control? control) { }

  /// <summary>Releases the item: unsubscribes from the hosted control, then disposes it.</summary>
  public void Dispose() {
    if (this.Control.IsDisposed)
      return;

    this.OnUnsubscribeControlEvents(this.Control);
    this.Control.Dispose();
  }

  /// <summary>Raised when the hosted control's text changes — every keystroke in a text box, every
  /// new selection or edit in a combo box.</summary>
  public new event EventHandler? TextChanged {
    add => this.Control.TextChanged += value;
    remove => this.Control.TextChanged -= value;
  }

  /// <summary>Raised when a key is pressed in the hosted control.</summary>
  public event EventHandler<KeyEventArgs>? KeyDown {
    add => this.Control.KeyDown += value;
    remove => this.Control.KeyDown -= value;
  }

  /// <summary>Raised when a key is released in the hosted control.</summary>
  public event EventHandler<KeyEventArgs>? KeyUp {
    add => this.Control.KeyUp += value;
    remove => this.Control.KeyUp -= value;
  }

  /// <summary>Raised for each character typed into the hosted control.</summary>
  public event EventHandler<KeyPressEventArgs>? KeyPress {
    add => this.Control.KeyPress += value;
    remove => this.Control.KeyPress -= value;
  }

  /// <summary>Raised when the hosted control becomes the active control.</summary>
  public event EventHandler? Enter {
    add => this.Control.Enter += value;
    remove => this.Control.Enter -= value;
  }

  /// <summary>Raised when the hosted control stops being the active control.</summary>
  public event EventHandler? Leave {
    add => this.Control.Leave += value;
    remove => this.Control.Leave -= value;
  }

  /// <summary>Raised when the hosted control receives the keyboard focus.</summary>
  public event EventHandler? GotFocus {
    add => this.Control.GotFocus += value;
    remove => this.Control.GotFocus -= value;
  }

  /// <summary>Raised when the hosted control loses the keyboard focus.</summary>
  public event EventHandler? LostFocus {
    add => this.Control.LostFocus += value;
    remove => this.Control.LostFocus -= value;
  }

  /// <summary>
  /// Whether moving the focus to the hosted control validates the control the focus leaves, and whether
  /// the hosted control validates; the hosted control's own <see cref="Control.CausesValidation"/>.
  /// </summary>
  public bool CausesValidation {
    get => this.Control.CausesValidation;
    set => this.Control.CausesValidation = value;
  }

  /// <summary>Raised when the hosted control is validated; see <see cref="Control.Validating"/>.</summary>
  public event EventHandler<System.ComponentModel.CancelEventArgs>? Validating {
    add => this.Control.Validating += value;
    remove => this.Control.Validating -= value;
  }

  /// <summary>Raised after the hosted control validated; see <see cref="Control.Validated"/>.</summary>
  public event EventHandler? Validated {
    add => this.Control.Validated += value;
    remove => this.Control.Validated -= value;
  }

  /// <summary>
  /// Whether the last layout pass placed the control on screen. The toolbar's child-peer veto reads
  /// it, so a hosted control pushed into the overflow keeps its own <see cref="Control.Visible"/>
  /// flag while its peer stays hidden.
  /// </summary>
  internal bool Placed { get; set; }
}
