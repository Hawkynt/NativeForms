using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A toolbar item that hosts a real <see cref="Control"/> — a combo box, a date/time picker, a colour
/// button, a check box — among the buttons, the toolbar counterpart of WinForms
/// <c>ToolStripControlHost</c>. The <see cref="ToolStrip"/> parents the control into its own
/// <see cref="Control.Controls"/>, positions it from the item layout, and hides its peer while the
/// item is pushed into the overflow. In a <see cref="ToolStripDropDown"/> the control is live inside the
/// popup, in a row as large as the control.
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
    control.Resize += this.OnControlResize;
    this.OnSubscribeControlEvents(control);
  }

  /// <summary>Creates a host item for the given control with a <see cref="ToolStripItem.Name"/>.</summary>
  /// <param name="control">The hosted control.</param>
  /// <param name="name">The item's name; <see langword="null"/> for none.</param>
  /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
  public ToolStripControlHost(Control control, string? name) : this(control) => this.Name = name!;

  /// <summary>Set while the strip places the control, so its own resize is no <see cref="OnHostedControlResize"/>.</summary>
  private bool _placing;

  /// <summary>
  /// Where the hosted control sits in the item when it does not take the whole slot — a control whose
  /// <see cref="Control.MaximumSize"/> keeps it smaller. Defaults to <see cref="ContentAlignment.MiddleCenter"/>.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a single <see cref="ContentAlignment"/>.</exception>
  public ContentAlignment ControlAlign {
    get => field;
    set {
      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ContentAlignment value.");

      if (field == value)
        return;

      field = value;
      if (this.Placed && this.Control.Parent is not null)
        this.PlaceControl(_area);
    }
  } = ContentAlignment.MiddleCenter;

  /// <summary>The area the strip last gave the control.</summary>
  private Rectangle _area;

  /// <summary>
  /// Gives the hosted control <paramref name="area"/>; a control that keeps a smaller size is then aligned in it by
  /// <see cref="ControlAlign"/>.
  /// </summary>
  internal void PlaceControl(Rectangle area) {
    _area = area;
    _placing = true;
    try {
      var control = this.Control;
      control.Bounds = area;
      if (control.Size != area.Size)
        control.Bounds = ContentLayout.Anchor(area, control.Size, this.ControlAlign);
    } finally {
      _placing = false;
    }
  }

  /// <summary>The size the control asked for before a drop-down stretched it to its row; empty while none did.</summary>
  private Size _wanted;

  /// <summary>
  /// What the item takes in a drop-down, <see cref="ToolStripItem.Margin"/> and <see cref="ToolStripItem.Padding"/>
  /// included: the hosted control's size, or the item's <see cref="ToolStripItem.Size"/> while its
  /// <see cref="ToolStripItem.AutoSize"/> is off.
  /// </summary>
  internal Size DropDownSlotSize {
    get {
      var wanted = _wanted.IsEmpty ? this.Control.Size : _wanted;
      if (this is ToolStripTextBox or ToolStripComboBox)
        wanted.Width = this.HostWidth;

      var set = this.AutoSize ? Size.Empty : this.Size;
      return new(
          (set.Width > 0 ? set.Width : wanted.Width + this.Padding.Horizontal) + this.Margin.Horizontal,
          (set.Height > 0 ? set.Height : wanted.Height + this.Padding.Vertical) + this.Margin.Vertical);
    }
  }

  /// <summary>Gives the hosted control its row of a drop-down, without <see cref="ToolStripItem.Margin"/> and <see cref="ToolStripItem.Padding"/>.</summary>
  internal void PlaceInDropDown(Rectangle row) {
    if (_wanted.IsEmpty)
      _wanted = this.Control.Size;

    var (margin, padding) = (this.Margin, this.Padding);
    this.PlaceControl(new(
        row.X + margin.Left + padding.Left,
        row.Y + margin.Top + padding.Top,
        Math.Max(0, row.Width - margin.Horizontal - padding.Horizontal),
        Math.Max(0, row.Height - margin.Vertical - padding.Vertical)));
  }

  private void OnControlResize(object? sender, EventArgs e) {
    if (_placing)
      return;

    _wanted = Size.Empty;
    this.OnHostedControlResize(e);
    (this.Owner as ToolStripDropDown)?.Host?.Refit();
  }

  /// <summary>
  /// Called when the hosted control's size changes other than by the strip placing it. The strip owns the
  /// control's geometry, so the base asks it for a new layout pass, which places the control again.
  /// </summary>
  protected virtual void OnHostedControlResize(EventArgs e) => this.NotifyOwner();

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
  protected override void Dispose(bool disposing) {
    if (disposing && !this.Control.IsDisposed) {
      this.Control.Resize -= this.OnControlResize;
      this.OnUnsubscribeControlEvents(this.Control);
      this.Control.Dispose();
    }

    base.Dispose(disposing);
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

  /// <summary>
  /// The element of a control hosted on a strip: the control's own (<see cref="ControlAccessibleObject"/>), whose
  /// parent is the element of the item hosting it rather than of the strip the control is parented to, as Windows
  /// Forms' <c>ToolStripControlHost.ToolStripHostedControlAccessibleObject</c>.
  /// </summary>
  /// <param name="toolStripHostedControl">The hosted control.</param>
  /// <param name="toolStripControlHost">The item hosting it.</param>
  public class ToolStripHostedControlAccessibleObject(Control toolStripHostedControl, ToolStripControlHost toolStripControlHost)
      : ControlAccessibleObject(toolStripHostedControl) {
    /// <inheritdoc/>
    public override AccessibleObject? Parent => toolStripControlHost.AccessibilityObject;
  }
}
