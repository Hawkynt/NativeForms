using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Base class for every visual element. The API mirrors <c>System.Windows.Forms.Control</c> closely
/// enough that porting is mostly a namespace swap: absolute <see cref="Bounds"/> in parent-client
/// pixels, a <see cref="Controls"/> child collection, and familiar <see cref="Click"/>/
/// <see cref="TextChanged"/> events.
/// </summary>
/// <remarks>
/// A control carries its state in managed fields until it is <em>realized</em> against a backend,
/// at which point it acquires an <see cref="IControlPeer"/>. Property writes made before realization
/// are buffered by the peer and flushed when the native widget is created; writes made afterwards
/// are forwarded to the widget immediately.
/// </remarks>
public abstract partial class Control : IWin32Window {
  /// <summary>Packed flag state, kept in one word so focus and layout cost no per-flag fields.</summary>
  [Flags]
  private enum State : uint {
    /// <summary><see cref="TabStop"/> was assigned explicitly and overrides the per-kind default.</summary>
    TabStopAssigned = 1,

    /// <summary>The explicitly assigned <see cref="TabStop"/> value.</summary>
    TabStop = 2,

    /// <summary>The peer currently holds keyboard focus.</summary>
    Focused = 4,

    /// <summary><see cref="Anchor"/> was assigned explicitly and overrides the Top|Left default.</summary>
    AnchorAssigned = 8,

    /// <summary>Bits 4–7: the assigned <see cref="AnchorStyles"/> flags, shifted by <see cref="_AnchorShift"/>.</summary>
    AnchorBits = 0xF << _AnchorShift,

    /// <summary>Bits 8–10: the <see cref="DockStyle"/> value, shifted by <see cref="_DockShift"/>.</summary>
    DockBits = 0x7 << _DockShift,

    /// <summary>A layout pass is running; re-entrant <see cref="PerformLayout()"/> calls return at once.</summary>
    LayoutInProgress = 1 << 11,

    /// <summary>A layout was requested while suspended and runs on the closing <see cref="ResumeLayout()"/>.</summary>
    LayoutPending = 1 << 12,

    /// <summary>A light-dismiss surface owned by this control is on screen holding the grab.</summary>
    PopupOpen = 1 << 13,

    /// <summary><see cref="UseNativeWidget"/> was assigned and overrides the application default.</summary>
    NativePreferenceAssigned = 1 << 14,

    /// <summary>The explicitly assigned <see cref="UseNativeWidget"/> value.</summary>
    NativePreference = 1 << 15,

    /// <summary><see cref="AutoSize"/> is on.</summary>
    AutoSize = 1 << 16,

    /// <summary>The <see cref="AutoSizeMode"/> is <see cref="AutoSizeMode.GrowAndShrink"/>; clear is
    /// <see cref="AutoSizeMode.GrowOnly"/>, the Windows Forms default.</summary>
    GrowAndShrink = 1 << 17,

    /// <summary><see cref="Dispose(bool)"/> is running.</summary>
    Disposing = 1 << 18,

    /// <summary><see cref="Dispose()"/> has run; see <see cref="IsDisposed"/>.</summary>
    Disposed = 1 << 19,

    /// <summary><see cref="OnCreateControl"/> has run; see <see cref="Created"/>.</summary>
    Created = 1 << 20,

    /// <summary><see cref="Margin"/> was assigned; a table with the cells of Windows Forms takes its default for one that was not.</summary>
    MarginAssigned = 1 << 21,

    /// <summary>The children without an assigned <see cref="Margin"/> have the one of Windows Forms; see <see cref="ContainerSpacing"/>.</summary>
    WindowsFormsChildSpacing = 1 << 22,

    /// <summary>The first child is on top and a filling one docks at its turn; see <see cref="ContainerChildOrder"/>.</summary>
    FirstChildOnTop = 1 << 23,

    /// <summary>This control bounds a shared-size scope for <see cref="TableLayoutStyle.SharedSizeGroup"/> tracks.</summary>
    SharedSizeScope = 1 << 24,
  }

  /// <summary>The bit position of the packed <see cref="AnchorStyles"/> flags inside <see cref="_state"/>.</summary>
  private const int _AnchorShift = 4;

  /// <summary>The bit position of the packed <see cref="DockStyle"/> value inside <see cref="_state"/>.</summary>
  private const int _DockShift = 8;

  private IControlPeer? _peer;
  private IPlatformBackend? _backend;
  private Rectangle _bounds;
  private int _tabIndex;
  private State _state;
  private byte _layoutSuspend;
  private bool _visible = true;
  private bool _enabled = true;
  private Rectangle _layoutBounds;
  private AppearanceState? _appearance;
  private ControlCollection? _controls;
  private Control? _parent;

  /// <summary>
  /// The rarely-set appearance slots, allocated on the first explicit set so the thousands of
  /// controls that never touch them pay a single null reference — the footprint rule from
  /// <c>docs/PRD.md</c> §4. A <see langword="null"/> slot means "unset": the property getters then
  /// fall back to the ambient value inherited from the <see cref="Parent"/> chain and finally to
  /// the theme, exactly like the Windows Forms ambient properties.
  /// </summary>
  private sealed partial class AppearanceState {
    /// <summary>The explicitly set font, or <see langword="null"/> for ambient.</summary>
    public Font? Font;

    /// <summary>The explicitly set text color; <see cref="Color.Empty"/> for ambient.</summary>
    public Color ForeColor;

    /// <summary>The explicitly set background color; <see cref="Color.Empty"/> for ambient.</summary>
    public Color BackColor;

    /// <summary>The interior spacing between the control's edges and its content.</summary>
    public Padding Padding;

    /// <summary>The explicitly set pointer shape, or <see langword="null"/> for ambient.</summary>
    public Cursor? Cursor;

    /// <summary>The explicitly set accessible name, or <see langword="null"/> for the caption.</summary>
    public string? AccessibleName;

    /// <summary>The explicitly set accessible description, or <see langword="null"/> for none.</summary>
    public string? AccessibleDescription;

    /// <summary>The validation message an <see cref="ErrorProvider"/> shows for the control, or
    /// <see langword="null"/> for none.</summary>
    public string? ErrorText;

    /// <summary>The explicitly set role, or <see cref="AccessibleRole.Default"/> for the control's own.</summary>
    public AccessibleRole AccessibleRole;

    /// <summary>The theme set for this subtree, or <see langword="null"/> for the ambient one.</summary>
    public ITheme? Theme;

    /// <summary>The control's accessible element, made on the first request.</summary>
    public AccessibleObject? Accessibility;

    /// <summary>The cap on the control's size; a zero component leaves that axis unbounded.</summary>
    public Size MaximumSize;

    /// <summary>The floor under the control's size; it wins over <see cref="MaximumSize"/>.</summary>
    public Size MinimumSize;

    /// <summary>The explicitly set data context, or <see langword="null"/> to inherit the parent's.</summary>
    public object? DataContext;

    /// <summary>The <see cref="AttachedProperty{T}"/> values set on the control, or <see langword="null"/> for none.</summary>
    public AttachedValue[]? Attached;

    /// <summary>The image painted behind the content, or <see langword="null"/> for none.</summary>
    public IImage? BackgroundImage;

    /// <summary>The explicitly set <see cref="Control.BackgroundImageLayout"/>, or <see langword="null"/> for the control's default.</summary>
    public ImageLayout? BackgroundImageLayout;
  }

  /// <summary>One <see cref="AttachedProperty{T}"/> value: the property is the key.</summary>
  internal partial struct AttachedValue {
    public object Key;
    public object? Value;
  }

  /// <summary>An attached value by its property, or <see langword="false"/> when the control has none.</summary>
  internal bool TryGetAttached(object key, out object? value) {
    if (_appearance?.Attached is { } values)
      foreach (ref readonly var entry in values.AsSpan())
        if (ReferenceEquals(entry.Key, key)) {
          value = entry.Value;
          return true;
        }

    value = null;
    return false;
  }

  /// <summary>Sets an attached value; the slot array grows by one for a property the control did not carry yet.</summary>
  internal void SetAttached(object key, object? value) {
    var state = _appearance ??= new();
    var values = state.Attached;
    if (values is not null)
      for (var i = 0; i < values.Length; ++i)
        if (ReferenceEquals(values[i].Key, key)) {
          values[i].Value = value;
          return;
        }

    var grown = new AttachedValue[(values?.Length ?? 0) + 1];
    values?.CopyTo(grown, 0);
    grown[^1] = new() { Key = key, Value = value };
    state.Attached = grown;
  }

  /// <summary>Removes an attached value; <see langword="false"/> when the control had none.</summary>
  internal bool ClearAttached(object key) {
    if (_appearance is not { Attached: { } values } state)
      return false;

    var index = values.Length - 1;
    while (index >= 0 && !ReferenceEquals(values[index].Key, key))
      --index;
    if (index < 0)
      return false;

    if (values.Length == 1) {
      state.Attached = null;
      return true;
    }

    var shrunk = new AttachedValue[values.Length - 1];
    Array.Copy(values, 0, shrunk, 0, index);
    Array.Copy(values, index + 1, shrunk, index, values.Length - index - 1);
    state.Attached = shrunk;
    return true;
  }

  /// <summary>The caption text: a button label, a form's title bar, a label's text.</summary>
  public virtual string Text {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      _peer?.SetText(this.PeerCaption);

      // The caption is the accessible name unless one was given, so renaming the control renames
      // it for a screen reader too.
      if (this.AccessibleName is null)
        this.PushAccessibility();

      this.OnTextChanged(EventArgs.Empty);
      this.RequestAutoSize(nameof(this.Text));
    }
  } = string.Empty;

  /// <summary>Starts the control at its <see cref="DefaultSize"/>, as Windows Forms does.</summary>
  protected Control() {
    _bounds.Size = this.DefaultSize;
    this.ApplyDefaultSpacing();
  }

  /// <summary>
  /// The size a control has before anything sets one, as in Windows Forms (a <see cref="Label"/> is
  /// 100×23); <see cref="Size.Empty"/> here. Read once, from the constructor, so an override must
  /// return a constant and not touch the derived control's own fields.
  /// </summary>
  protected virtual Size DefaultSize => Size.Empty;

  /// <summary>Position and size relative to the parent's client area, in pixels.</summary>
  [DesignerBrowsable(false)]
  public Rectangle Bounds {
    get => _bounds;
    set {
      if (value == _bounds)
        this.SetBounds(value, sizeGiven: true);
      else
        this.SetBoundsCore(value.X, value.Y, value.Width, value.Height, BoundsSpecified.All);
    }
  }

  /// <summary>Sets location and size at once, as Windows Forms' <c>SetBounds</c>.</summary>
  public void SetBounds(int x, int y, int width, int height) => this.SetBounds(x, y, width, height, BoundsSpecified.All);

  /// <summary>
  /// Sets the parts of the bounds <paramref name="specified"/> names; the others keep their values. Calls
  /// <see cref="SetBoundsCore"/> when anything changes.
  /// </summary>
  public void SetBounds(int x, int y, int width, int height, BoundsSpecified specified) {
    var bounds = _bounds;
    if ((specified & BoundsSpecified.X) == 0)
      x = bounds.X;
    if ((specified & BoundsSpecified.Y) == 0)
      y = bounds.Y;
    if ((specified & BoundsSpecified.Width) == 0)
      width = bounds.Width;
    if ((specified & BoundsSpecified.Height) == 0)
      height = bounds.Height;

    if (x != bounds.X || y != bounds.Y || width != bounds.Width || height != bounds.Height)
      this.SetBoundsCore(x, y, width, height, specified);
  }

  /// <summary>
  /// Applies new bounds, as Windows Forms' <c>SetBoundsCore</c>: every write of <see cref="Bounds"/>,
  /// <see cref="Location"/>, <see cref="Size"/>, the edges, <see cref="SetBounds(int, int, int, int, BoundsSpecified)"/>
  /// and a layout engine placing the control ends here, so an override can constrain them (keep the control
  /// square, snap it to a grid) and call the base with the values it wants. <see cref="MinimumSize"/> and
  /// <see cref="MaximumSize"/> still apply after it. A native window reporting a user's move or resize does not
  /// pass through it.
  /// </summary>
  protected virtual void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
      => this.SetBounds(new(x, y, width, height), sizeGiven: (specified & BoundsSpecified.Size) != 0);

  /// <summary>A size write: unchanged, it still runs the given-size bookkeeping; changed, it goes through <see cref="SetBoundsCore"/>.</summary>
  private void SetSizePart(int width, int height, BoundsSpecified specified) {
    var bounds = _bounds;
    if (width == bounds.Width && height == bounds.Height)
      this.SetBounds(bounds, sizeGiven: true);
    else
      this.SetBoundsCore(bounds.X, bounds.Y, width, height, specified);
  }

  /// <summary>
  /// Re-applies <see cref="MinimumSize"/> and <see cref="MaximumSize"/> to the current bounds. The size is
  /// not one the caller gave: a container still at its <see cref="DefaultSize"/> keeps waiting for its
  /// first real size before the anchor engine takes its baseline.
  /// </summary>
  private void ApplySizeLimits() => this.SetBounds(_bounds, sizeGiven: false);

  /// <summary>
  /// Applies new bounds. <paramref name="sizeGiven"/> says the caller gave the size, not only a
  /// location: a container given a size equal to its <see cref="DefaultSize"/> has been sized all the
  /// same, so the anchor engine takes its baseline from it there and then.
  /// </summary>
  private void SetBounds(Rectangle value, bool sizeGiven) {
    value.Size = this.ConstrainSize(value.Size);
    if (sizeGiven && _layoutBounds == default && value.Size == _bounds.Size && value.Size == this.DefaultSize
        && (this.Parent?.HasLayoutSize ?? true) && this.DisplayRectangle is { Width: > 0, Height: > 0 } given)
      _layoutBounds = given;

    if (_bounds == value)
      return;

    var resized = _bounds.Size != value.Size;
    var moved = _bounds.Location != value.Location;
    _bounds = value;
    this.PushPeerBounds();
    this.OnBoundsChanged();
    if (moved)
      this.OnLocationChanged(EventArgs.Empty);
    if (resized)
      this.RaiseSizeEvents();

    this.Parent?.OnChildLayoutChanged(this);
  }

  /// <summary>The top-left corner of <see cref="Bounds"/>.</summary>
  public Point Location {
    get => this.Bounds.Location;
    set => this.SetBounds(value.X, value.Y, 0, 0, BoundsSpecified.Location);
  }

  /// <summary>The size of <see cref="Bounds"/>.</summary>
  public Size Size {
    get => this.Bounds.Size;
    set => this.SetSizePart(value.Width, value.Height, BoundsSpecified.Size);
  }

  /// <summary>The x-coordinate of the left edge.</summary>
  [DesignerBrowsable(false)]
  public int Left {
    get => this.Bounds.X;
    set => this.SetBounds(value, 0, 0, 0, BoundsSpecified.X);
  }

  /// <summary>The y-coordinate of the top edge.</summary>
  [DesignerBrowsable(false)]
  public int Top {
    get => this.Bounds.Y;
    set => this.SetBounds(0, value, 0, 0, BoundsSpecified.Y);
  }

  /// <summary>The width in pixels.</summary>
  [DesignerBrowsable(false)]
  public int Width {
    get => this.Bounds.Width;
    set => this.SetSizePart(value, this.Bounds.Height, BoundsSpecified.Width);
  }

  /// <summary>The height in pixels.</summary>
  [DesignerBrowsable(false)]
  public int Height {
    get => this.Bounds.Height;
    set => this.SetSizePart(this.Bounds.Width, value, BoundsSpecified.Height);
  }

  /// <summary>
  /// Whether the widget is shown. The getter is <em>effective</em>, exactly like Windows Forms: a
  /// control inside a hidden ancestor reports <see langword="false"/> even while its own flag is
  /// still set. A container that hides its content wholesale without touching the children's flags
  /// — a collapsed <see cref="Expander"/>, a collapsed <see cref="SplitContainer"/> panel — counts
  /// as such an ancestor: its veto (<see cref="GetChildPeerVisible"/>) is what the peer obeys, so
  /// reporting anything else here would contradict the pixels. The setter only writes this
  /// control's own flag; the peer receives the local value — native widget nesting already hides
  /// children with their parent.
  /// </summary>
  public bool Visible {
    get {
      for (var control = this; control is not null; control = control.Parent) {
        if (!control._visible)
          return false;

        // The veto is asked per level and combines with the child's *own* flag, never with
        // this effective getter — so consulting it here cannot recurse.
        if (control.Parent is { } parent && !parent.GetChildPeerVisible(control))
          return false;
      }

      return true;
    }
    set => this.SetVisibleCore(value);
  }

  /// <summary>
  /// Sets the control's own visibility flag, as WinForms' <c>SetVisibleCore</c>: what assigning
  /// <see cref="Visible"/>, <see cref="Show"/> and <see cref="Hide"/> run. Override to veto or delay a
  /// change (call the base with the value to apply). A <see cref="Form"/>'s window is shown by
  /// <c>Form.Show</c>, <c>Form.ShowDialog</c> and <c>Application.Run</c>,
  /// which do not run it.
  /// </summary>
  /// <param name="value">The visibility to apply.</param>
  protected virtual void SetVisibleCore(bool value) {
    if (_visible == value)
      return;

    var was = this.Visible;
    _visible = value;
    this.Parent?.OnChildVisibilityChanged(this);

    // The whole subtree, not just this peer: a container between here and a descendant may
    // veto that descendant's visibility (a collapsed Expander), and showing an ancestor has
    // to give every such container its say again.
    this.PushPeerVisibleTree();
    _pointer?.VisibleChanged?.Invoke(this, EventArgs.Empty);
    if (this.Visible != was)
      this.RaiseVisibleChanged();
  }

  /// <summary>
  /// Whether the widget accepts user interaction. The getter is <em>effective</em>, exactly like
  /// Windows Forms: a control inside a disabled ancestor reports <see langword="false"/> even
  /// while its own flag is still set. The setter only writes this control's own flag; the peer
  /// receives the local value — native widgets grey out with their disabled parent already.
  /// </summary>
  public bool Enabled {
    get {
      for (var control = this; control is not null; control = control.Parent)
        if (!control._enabled)
          return false;

      return true;
    }
    set {
      if (_enabled == value)
        return;

      var was = this.Enabled;
      _enabled = value;
      _peer?.SetEnabled(value);
      if (this.Enabled != was)
        this.RaiseEnabledChanged();
    }
  }

  /// <summary>This control's own <see cref="Visible"/> flag, ignoring the ancestor chain — the
  /// value peers are fed and container vetoes combine with.</summary>
  internal bool IsVisibleLocal => _visible;

  /// <summary>Visibility at the immediate parent's boundary, including the container's veto.</summary>
  internal bool IsVisibleInParent => this.Parent is { } parent ? parent.GetChildPeerVisible(this) : _visible;

  /// <summary>Arbitrary caller-owned data attached to the control, exactly like Windows Forms —
  /// the toolkit never reads it.</summary>
  public object? Tag { get; set; }

  /// <summary>The programmatic name of the control — designer-style lookup data, never rendered.
  /// Defaults to the empty string; assigning <see langword="null"/> resets to it.</summary>
  public string Name {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>
  /// Requests a full repaint. Owner-drawn controls forward to their canvas surface; controls
  /// backed by a native widget repaint themselves through the platform and treat this as a no-op —
  /// <see cref="IControlPeer"/> exposes no invalidation seam.
  /// </summary>
  public virtual void Invalidate() => this.NotifyInvalidated(this.ClientRectangle);

  /// <summary>Requests a repaint of a client-space sub-region (see <see cref="Invalidate()"/>).</summary>
  public virtual void Invalidate(Rectangle region) => this.NotifyInvalidated(region);

  /// <summary>
  /// Invalidates the whole control. Unlike Windows Forms the repaint is not forced synchronously —
  /// it arrives with the platform's next paint cycle, which every backend schedules promptly.
  /// </summary>
  public void Refresh() => this.Invalidate();

  /// <summary>
  /// The spacing layout containers (<see cref="FlowLayoutPanel"/>, <see cref="TableLayoutPanel"/>)
  /// keep around this control. Plain containers position children by <see cref="Bounds"/> alone
  /// and count only the far edges' margins when they size themselves to their children. Zero until assigned, or what
  /// Windows Forms starts with in a container whose <c>ChildSpacing</c> says so.
  /// </summary>
  public Padding Margin {
    get => (_state & State.MarginAssigned) == 0 && this.Parent is { GivesWindowsFormsMargins: true } ? this.WindowsFormsMargin : field;
    set {
      var old = this.Margin;
      _state |= State.MarginAssigned;
      field = value;
      if (old == value)
        return;

      this.Parent?.OnChildLayoutChanged(this);
      this.OnMarginChanged(EventArgs.Empty);
    }
  }

  /// <summary>The margin Windows Forms gives this kind of control where none is assigned.</summary>
  private protected virtual Padding WindowsFormsMargin => new(3);

  /// <summary>Whether children without an assigned <see cref="Margin"/> have the one of Windows Forms here.</summary>
  private protected virtual bool GivesWindowsFormsMargins => (_state & State.WindowsFormsChildSpacing) != 0;

  /// <summary>The store behind the containers' <c>ChildSpacing</c>.</summary>
  private protected ContainerSpacing ChildSpacingCore {
    get => (_state & State.WindowsFormsChildSpacing) != 0 ? ContainerSpacing.WindowsForms : ContainerSpacing.None;
    set {
      if (this.ChildSpacingCore == value)
        return;

      _state ^= State.WindowsFormsChildSpacing;
      if (_controls is { Count: > 0 })
        this.PerformLayout();
    }
  }

  /// <summary>Whether the start of <see cref="Controls"/> is the top of the z-order, and not the end.</summary>
  internal bool FirstChildOnTop => (_state & State.FirstChildOnTop) != 0;

  /// <summary>Whether <see cref="Controls"/> say how the children are stacked; not where the control stacks them itself.</summary>
  internal virtual bool StacksChildren => true;

  /// <summary>The store behind the containers' <c>ChildOrder</c>.</summary>
  private protected ContainerChildOrder ChildOrderCore {
    get => this.FirstChildOnTop ? ContainerChildOrder.WindowsForms : ContainerChildOrder.LastOnTop;
    set {
      if (this.ChildOrderCore == value)
        return;

      _state ^= State.FirstChildOnTop;
      if (_controls is not { Count: > 0 })
        return;

      this.RestackChildren(0, _controls.Count - 1);
      this.PerformLayout();
    }
  }

  /// <summary>
  /// The container edges this control is bound to, <see cref="AnchorStyles.Top"/> |
  /// <see cref="AnchorStyles.Left"/> by default. When the parent resizes, every anchored edge
  /// keeps its distance to the matching edge of the parent's <see cref="DisplayRectangle"/>:
  /// opposing anchors stretch the control, a single anchor translates it, and
  /// <see cref="AnchorStyles.None"/> drifts by half the delta. Assigning an anchor resets
  /// <see cref="Dock"/> to <see cref="DockStyle.None"/> — the two are mutually exclusive and the
  /// property assigned last wins, exactly like Windows Forms.
  /// </summary>
  public AnchorStyles Anchor {
    get => (_state & State.AnchorAssigned) != 0
        ? (AnchorStyles)((int)(_state & State.AnchorBits) >> _AnchorShift)
        : AnchorStyles.Top | AnchorStyles.Left;
    set {
      if (this.Dock == DockStyle.None && (_state & State.AnchorAssigned) != 0 && this.Anchor == value)
        return;

      _state = _state & ~State.AnchorBits & ~State.DockBits
          | State.AnchorAssigned
          | (State)(((int)value << _AnchorShift) & (int)State.AnchorBits);
      this.Parent?.PerformLayout(this, nameof(this.Anchor));
    }
  }

  /// <summary>
  /// The parent edge this control glues itself to, <see cref="DockStyle.None"/> by default.
  /// Docked siblings claim their edges of the parent's <see cref="DisplayRectangle"/> in reverse
  /// <see cref="Controls"/> order — the last-added sibling docks first — each shrinking the
  /// rectangle left for the next; <see cref="DockStyle.Fill"/> takes whatever remains. Assigning
  /// a dock resets
  /// <see cref="Anchor"/> to its default — the property assigned last wins, exactly like
  /// Windows Forms.
  /// </summary>
  public DockStyle Dock {
    get => (DockStyle)((int)(_state & State.DockBits) >> _DockShift);
    set {
      if (this.Dock == value)
        return;

      var state = _state & ~State.DockBits | (State)(((int)value << _DockShift) & (int)State.DockBits);
      if (value != DockStyle.None)
        state &= ~State.AnchorBits & ~State.AnchorAssigned;

      _state = state;
      this.Parent?.PerformLayout(this, nameof(this.Dock));
      this.OnDockChanged(EventArgs.Empty);
    }
  }

  /// <summary>Whether <see cref="Anchor"/> was assigned explicitly (layout containers with their
  /// own placement rules, like the table's in-cell arrangement, only honor explicit anchors).</summary>
  internal bool IsAnchorAssigned => (_state & State.AnchorAssigned) != 0;

  /// <summary>
  /// The position of this control in its container's tab order. Siblings are visited in ascending
  /// <see cref="TabIndex"/> (ties keep the <see cref="Controls"/> insertion order), depth-first
  /// through nested containers — the Windows Forms traversal. Defaults to 0.
  /// </summary>
  public int TabIndex {
    get => _tabIndex;
    set {
      if (_tabIndex == value)
        return;

      _tabIndex = value;
      this.OnTabIndexChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// Whether Tab stops on this control. Until assigned it follows the per-kind default: focusable
  /// controls are tab stops, static and container kinds (labels, panels, group boxes, picture
  /// boxes, progress bars, scroll bars, strips) are not, the menu bar opts out because Alt —
  /// not Tab — reaches it, and a <see cref="RadioButton"/> starts out of the order and follows its
  /// selection, matching Windows Forms.
  /// </summary>
  public bool TabStop {
    get => (_state & State.TabStopAssigned) != 0 ? (_state & State.TabStop) != 0 : this.DefaultTabStop;
    set {
      var was = this.TabStop;
      _state = (_state | State.TabStopAssigned) & ~State.TabStop | (value ? State.TabStop : 0);
      if (value != was)
        this.OnTabStopChanged(EventArgs.Empty);
    }
  }

  /// <summary>Whether the peer currently holds keyboard focus, tracked from its focus events.</summary>
  public bool Focused => (_state & State.Focused) != 0;

  /// <summary>
  /// Whether <see cref="Focus"/> would succeed right now: the control kind takes focus at all, the
  /// control is visible and enabled, and a native peer exists to receive it.
  /// </summary>
  public bool CanFocus => _peer is not null && this.Focusable && this.Visible && this.Enabled;

  /// <summary>
  /// Whether this kind of control can take keyboard focus at all. Interactive native widgets
  /// (buttons, text boxes) can; static kinds (<see cref="Label"/>) and non-interactive owner-drawn
  /// surfaces override to <see langword="false"/>.
  /// </summary>
  protected virtual bool Focusable => true;

  internal bool TakesFocus => this.Focusable;

  /// <summary>Whether Tab stops here until <see cref="TabStop"/> is assigned. Follows <see cref="Focusable"/>.</summary>
  private protected virtual bool DefaultTabStop => this.Focusable;

  /// <summary>
  /// Whether the tab order stops here even though <see cref="TabStop"/> is off: the stand-in stop of a
  /// group that has none of its own. A radio group is the one such group — its stop follows the
  /// selection, so a group nothing is selected in would otherwise be out of reach of the keyboard.
  /// </summary>
  private protected virtual bool IsImplicitTabStop => false;

  /// <summary>Whether the Tab walk stops here: an explicit or per-kind <see cref="TabStop"/>, or the stand-in stop of a group.</summary>
  internal bool StopsTab => this.TabStop || this.IsImplicitTabStop;

  /// <summary>
  /// The control that actually takes the keyboard on this one's behalf. Plain controls answer with
  /// themselves; a composite that hosts a native editor inside an owner-drawn surface answers with
  /// that editor, because the editor — not the painted shell — is the widget that takes text.
  /// </summary>
  private protected virtual Control FocusTarget => this;

  /// <summary>
  /// Moves keyboard focus to this control by asking the peer (<c>SetFocus</c> on Win32,
  /// <c>gtk_widget_grab_focus</c> on GTK). A no-op while <see cref="CanFocus"/> is
  /// <see langword="false"/>; <see cref="Focused"/> flips when the platform reports the change.
  /// On a composite the focus lands on its <see cref="FocusTarget"/>.
  /// </summary>
  public void Focus() {
    // A user control hands the focus to its active control, which may be a composite handing it on again.
    var target = this.FocusTarget;
    for (var next = target.FocusTarget; !ReferenceEquals(next, target); next = target.FocusTarget)
      target = next;
    if (!target.CanFocus)
      return;

    var from = DropDownSurface.EnterFocus(target);
    try {
      target._peer!.Focus();
    } finally {
      DropDownSurface.LeaveFocus(from);
    }
  }

  /// <summary>The form this control sits on — itself for a form — or <see langword="null"/> while unparented.</summary>
  public Form? FindForm() {
    for (Control? control = this; control is not null; control = control.Parent)
      if (control is Form form)
        return form;

    return null;
  }

  /// <summary>
  /// Whether the control claims <paramref name="keyData"/> for its own input, exempting the key
  /// from the owning form's dialog handling (Tab navigation, Enter → <see cref="Form.AcceptButton"/>,
  /// Escape → <see cref="Form.CancelButton"/>). The base claims nothing; controls that consume
  /// Enter or Escape themselves — an open drop-down, a grid edit — override this.
  /// </summary>
  protected virtual bool IsInputKey(Keys keyData) => false;

  /// <summary>Whether the control takes the key as input: a <see cref="PreviewKeyDown"/> handler claims it, or <see cref="IsInputKey"/> does.</summary>
  internal bool WantsInputKey(Keys keyData) => this.PreviewClaimsKey(keyData) || this.IsInputKey(keyData);

  /// <summary>Whether a <see cref="PreviewKeyDown"/> handler claims the key as input, ahead of every key preprocessing.</summary>
  internal bool PreviewClaimsKey(Keys keyData) {
    if (_pointer?.PreviewKeyDown is not { } preview)
      return false;

    var e = new PreviewKeyDownEventArgs(keyData);
    preview(this, e);
    return e.IsInputKey;
  }

  /// <summary>
  /// Processes a command key before the control sees it, as <c>System.Windows.Forms.Control.ProcessCmdKey</c>:
  /// the form's key chain calls it on the focused control for a key that went down, and <see langword="true"/>
  /// consumes the key (no dialog key, menu shortcut, <see cref="KeyDown"/> or own handling follows). The base
  /// asks the <see cref="Parent"/>, so an override on a container or the form sees its children's keys; return
  /// <c>base.ProcessCmdKey(ref msg, keyData)</c> for a key it does not handle. The menu shortcuts run after the
  /// chain declined the key. <paramref name="msg"/> is a <c>WM_KEYDOWN</c> (<c>WM_SYSKEYDOWN</c> with Alt) for the
  /// key code.
  /// </summary>
  /// <remarks>
  /// It runs for owner-drawn controls and native widgets on every backend; only a <see cref="WebView"/> keeps its keys.
  /// </remarks>
  protected virtual bool ProcessCmdKey(ref Message msg, Keys keyData) => this.Parent is { } parent && parent.ProcessCmdKey(ref msg, keyData);

  /// <summary>
  /// Processes a dialog key, as <c>System.Windows.Forms.Control.ProcessDialogKey</c>: after <see cref="ProcessCmdKey"/>
  /// declined the key and <see cref="IsInputKey"/> did not claim it, before the form's own navigation (Tab, the
  /// arrows of a radio group, Enter, Escape, F1, F10). <see langword="true"/> consumes the key. The base asks the
  /// <see cref="Parent"/>.
  /// </summary>
  protected virtual bool ProcessDialogKey(Keys keyData) => this.Parent is { } parent && parent.ProcessDialogKey(keyData);

  /// <summary>
  /// Whether the control takes the typed <paramref name="charCode"/> itself, as <c>System.Windows.Forms.Control.IsInputChar</c>:
  /// asked before <see cref="KeyPress"/>. A character it does not take goes to <see cref="ProcessDialogChar"/> first, so the
  /// plain letter of a mnemonic activates it. Buttons, links, sliders and the like take none; everything else takes all of
  /// them, a custom control too: only it knows whether it is typed into, so one that is not returns <see langword="false"/>.
  /// </summary>
  protected virtual bool IsInputChar(char charCode) => true;

  /// <summary>
  /// Processes a character the focused control does not take (<see cref="IsInputChar"/>), as
  /// <c>System.Windows.Forms.Control.ProcessDialogChar</c>; <see langword="true"/> consumes it before <see cref="KeyPress"/>.
  /// The base asks the <see cref="Parent"/>; a <see cref="UserControl"/>, a <see cref="SplitContainer"/> and the form look for a
  /// mnemonic among their controls first.
  /// </summary>
  protected virtual bool ProcessDialogChar(char charCode) => this.Parent is { } parent && parent.ProcessDialogChar(charCode);

  /// <summary>Offers a typed character to the mnemonics around this control, unless it takes characters; whether one was activated.</summary>
  private protected bool OfferDialogCharacter(char character) {
    var command = _commandKey;
    _commandKey = false;
    return !command && !this.IsInputChar(character) && this.ProcessDialogChar(character);
  }

  /// <summary>
  /// Whether the key that went down last is held with Control but not Alt (AltGr). GTK and macOS give Ctrl+1 and Command+K
  /// the character of the bare key, Windows none, and it is no mnemonic.
  /// </summary>
  private static bool _commandKey;

  /// <summary>Notes the modifiers of a key going down for the character that follows it.</summary>
  private protected static void NoteModifiers(KeyEventArgs e) => _commandKey = e.Control && !e.Alt;

  /// <summary>The mnemonic search of a container that is asked before those around it.</summary>
  private protected bool ActivateOwnMnemonic(char character) => this.FindForm() is { } form && form.ActivateMnemonic(character, this);

  /// <summary>The <see cref="ProcessCmdKey"/> and <see cref="ProcessDialogKey(Keys)"/> chain of the form's key processing,
  /// for a key that went down on this control; <see langword="true"/> when one consumed it.</summary>
  internal bool PreprocessKey(Keys keyData, out bool claimedAsInput) {
    var message = Message.Create(this.Handle, (keyData & Keys.Alt) != 0 ? 0x0104 : 0x0100, (nint)(int)(keyData & Keys.KeyCode), 0);
    if (this.ProcessCmdKey(ref message, keyData)) {
      claimedAsInput = false;
      return true;
    }

    if (ComponentModel.CommandRouting.ProcessKey(this, keyData)) {
      claimedAsInput = false;
      return true;
    }

    claimedAsInput = this.IsInputKey(keyData);
    return !claimedAsInput && this.ProcessDialogKey(keyData);
  }

  /// <summary>Whether the control keeps <paramref name="keyData"/> for itself (<see cref="IsInputKey"/>).</summary>
  internal bool ClaimsInput(Keys keyData) => this.IsInputKey(keyData);

  /// <summary>Whether this control is an ancestor of <paramref name="descendant"/>.</summary>
  internal bool IsAncestorOf(Control? descendant) {
    for (var control = descendant?.Parent; control is not null; control = control.Parent)
      if (ReferenceEquals(control, this))
        return true;

    return false;
  }

  /// <summary>
  /// Whether this control accepts in-process drag-and-drop: only opted-in controls are considered
  /// by the hit-test a drag performs, and only they raise <see cref="DragEnter"/>/
  /// <see cref="DragOver"/>/<see cref="DragLeave"/>/<see cref="DragDrop"/>.
  /// </summary>
  public bool AllowDrop { get; set; }

  /// <summary>Whether the drag engine offers drags to this control: <see cref="AllowDrop"/>, or more for a control whose
  /// parts take drops of their own (a strip whose items allow them).</summary>
  internal virtual bool AcceptsDrops => this.AllowDrop;

  /// <summary>
  /// The text direction, <see cref="NativeForms.RightToLeft.Inherit"/> by default: the effective
  /// value comes from the nearest ancestor with an explicit setting, falling back to
  /// <see cref="NativeForms.RightToLeft.No"/>. When it resolves to
  /// <see cref="NativeForms.RightToLeft.Yes"/> text reads right to left and owner-drawn controls put
  /// their glyphs on the right and align their text toward them. Mirroring the coordinate system as
  /// well — where children sit, and the surface of a tree, list, tab strip or gauge — is what
  /// <c>RightToLeftLayout</c> adds on the controls that offer it (<see cref="Form.RightToLeftLayout"/>
  /// for a whole window), as in Windows Forms.
  /// </summary>
  public RightToLeft RightToLeft {
    get => field;
    set {
      if (field == value)
        return;

      var was = this.IsRightToLeft;
      field = value;
      if (this.IsRightToLeft != was)
        this.NotifyRightToLeftChanged();
    }
  } = RightToLeft.Inherit;

  /// <summary>Fans a direction change out to this control and every descendant that inherits it.</summary>
  private void NotifyRightToLeftChanged() {
    this.OnRightToLeftChanged(EventArgs.Empty);
    this.OnMirroringChanged();
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i) {
      // Re-place every child under this container's (now flipped) mirroring — the child's own
      // direction only governs its descendants, not where this container puts it.
      children[i].PushPeerBounds();
      children[i].OnParentRightToLeftChanged(EventArgs.Empty);
    }
  }

  /// <summary>The parent's effective <see cref="RightToLeft"/> changed: a control that inherits it raises <see cref="RightToLeftChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentRightToLeftChanged(EventArgs e) {
    if (this.RightToLeft == RightToLeft.Inherit)
      this.NotifyRightToLeftChanged();
  }

  /// <summary>The resolved text direction: walks the <see cref="Parent"/> chain past
  /// <see cref="NativeForms.RightToLeft.Inherit"/> values, defaulting to left-to-right.</summary>
  internal bool IsRightToLeft {
    get {
      for (var control = this; control is not null; control = control.Parent)
        if (control.RightToLeft != RightToLeft.Inherit)
          return control.RightToLeft == RightToLeft.Yes;

      return false;
    }
  }

  /// <summary>
  /// The font the control's text renders in — an ambient property: unset controls inherit the
  /// nearest ancestor's font and finally the theme's default, exactly like Windows Forms.
  /// <see cref="ResetFont"/> returns an explicitly set control to the ambient value.
  /// </summary>
  public Font Font {
    get => this.GetAmbientFont() ?? Application.DefaultFontOverride ?? this.AmbientTheme.DefaultFont;
    set {
      if (_appearance?.Font == value)
        return;

      var was = this.Font;
      (_appearance ??= new()).Font = value;
      this.PushAmbientFont(value);
      if (!this.Font.Equals(was))
        this.RaiseFontChanged();
    }
  }

  /// <summary>Clears an explicitly set <see cref="Font"/> so the control inherits again.</summary>
  public void ResetFont() {
    if (_appearance is not { Font: not null } state)
      return;

    var was = this.Font;
    state.Font = null;
    this.PushAmbientFont(this.Font);
    if (!this.Font.Equals(was))
      this.RaiseFontChanged();
  }

  /// <summary>
  /// The text color — ambient like <see cref="Font"/>: unset controls inherit from the parent
  /// chain, then the theme. <see cref="ResetForeColor"/> returns to the ambient value.
  /// </summary>
  public Color ForeColor {
    get {
      var color = this.GetAmbientForeColor();
      return color.IsEmpty ? this.FallbackForeColor : color;
    }
    set {
      if ((_appearance?.ForeColor ?? Color.Empty) == value)
        return;

      var was = this.ForeColor;
      (_appearance ??= new()).ForeColor = value;
      this.PushAmbientColors();
      if (this.ForeColor != was)
        this.RaiseForeColorChanged();
    }
  }

  /// <summary>Clears an explicitly set <see cref="ForeColor"/> so the control inherits again.</summary>
  public void ResetForeColor() {
    if (_appearance is not { } state || state.ForeColor.IsEmpty)
      return;

    var was = this.ForeColor;
    state.ForeColor = Color.Empty;
    this.PushAmbientColors();
    if (this.ForeColor != was)
      this.RaiseForeColorChanged();
  }

  /// <summary>
  /// The background color — ambient like <see cref="Font"/>: unset controls inherit from the
  /// parent chain, then the theme. <see cref="ResetBackColor"/> returns to the ambient value.
  /// </summary>
  public Color BackColor {
    get {
      var color = this.GetAmbientBackColor();
      return color.IsEmpty ? this.FallbackBackColor : color;
    }
    set {
      if ((_appearance?.BackColor ?? Color.Empty) == value)
        return;

      var was = this.BackColor;
      (_appearance ??= new()).BackColor = value;
      this.PushAmbientColors();
      if (this.BackColor != was)
        this.RaiseBackColorChanged();
    }
  }

  /// <summary>Clears an explicitly set <see cref="BackColor"/> so the control inherits again.</summary>
  public void ResetBackColor() {
    if (_appearance is not { } state || state.BackColor.IsEmpty)
      return;

    var was = this.BackColor;
    state.BackColor = Color.Empty;
    this.PushAmbientColors();
    if (this.BackColor != was)
      this.RaiseBackColorChanged();
  }

  /// <summary>
  /// The image painted over <see cref="BackColor"/> behind the control's content and children, laid out
  /// by <see cref="BackgroundImageLayout"/>; <see langword="null"/> (the default) for none. Not ambient:
  /// a child does not inherit it, and paints its own background over it unless it has none of its own.
  /// </summary>
  /// <remarks>
  /// Owner-drawn surfaces paint it in the shared paint path (panels, group boxes, tab pages, user
  /// controls, labels, buttons, check boxes, radio buttons, picture boxes, tool strips, list views);
  /// a control that would otherwise be a platform widget is drawn by the toolkit while it has one, as
  /// with an image beside a caption. A <see cref="Form"/> hands it to its window, which paints it behind
  /// every child on each backend. Kept in the rarely-set slots, so a control without one pays nothing.
  /// </remarks>
  public IImage? BackgroundImage {
    get => _appearance?.BackgroundImage;
    set {
      if (ReferenceEquals(_appearance?.BackgroundImage, value))
        return;

      (_appearance ??= new()).BackgroundImage = value;
      this.OnBackgroundImageSettingsChanged();
      this.RaiseBackgroundImageChanged();
    }
  }

  /// <summary>
  /// How <see cref="BackgroundImage"/> is laid out over the client area: <see cref="ImageLayout.Tile"/>
  /// by default, as in Windows Forms (a <see cref="ListView"/> defaults to <see cref="ImageLayout.None"/>,
  /// its untiled WinForms picture).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not an <see cref="ImageLayout"/> member.</exception>
  public ImageLayout BackgroundImageLayout {
    get => _appearance?.BackgroundImageLayout ?? this.DefaultBackgroundImageLayout;
    set {
      if (value is < ImageLayout.None or > ImageLayout.Zoom)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not an ImageLayout value.");

      if (this.BackgroundImageLayout == value)
        return;

      (_appearance ??= new()).BackgroundImageLayout = value;
      this.OnBackgroundImageSettingsChanged();
      this.OnBackgroundImageLayoutChanged(EventArgs.Empty);
    }
  }

  /// <summary>The <see cref="BackgroundImageLayout"/> of a control nobody set it on.</summary>
  private protected virtual ImageLayout DefaultBackgroundImageLayout => ImageLayout.Tile;

  /// <summary>
  /// Hook for the controls that show <see cref="BackgroundImage"/>: it or its layout changed. Owner-drawn
  /// controls repaint, promotable ones reconsider their platform widget, a form re-pushes its window.
  /// </summary>
  private protected virtual void OnBackgroundImageSettingsChanged() { }

  /// <summary>
  /// The interior spacing between the control's edges and its content, in pixels per side. Not
  /// ambient (each control owns its padding); owner-drawn controls honor it through
  /// <see cref="DisplayRectangle"/> and their content layout.
  /// </summary>
  public Padding Padding {
    get => _appearance?.Padding ?? default;
    set {
      if ((_appearance?.Padding ?? default) == value)
        return;

      (_appearance ??= new()).Padding = value;
      this.OnAppearanceChanged();
      this.PerformLayout(this, nameof(this.Padding)); // the DisplayRectangle changed, so docked/anchored children move
      this.OnPaddingChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// The largest size the control takes, as in Windows Forms; <see cref="Size.Empty"/> (or a zero
  /// component) leaves that axis unbounded. Every bounds write is capped by it — a layout pass, an
  /// auto-size result, an assignment — and assigning it shrinks a larger control on the spot. An
  /// auto-sized <see cref="Label"/> word-wraps at <c>MaximumSize.Width</c>. On a <see cref="Form"/> it
  /// is also the largest size the user can resize the window to. Kept in the rarely-set slots, so a
  /// control that never sets it pays nothing for it.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
  public Size MaximumSize {
    get => _appearance?.MaximumSize ?? Size.Empty;
    set {
      if (value.Width < 0 || value.Height < 0)
        throw new ArgumentOutOfRangeException(nameof(value), value, "MaximumSize cannot be negative.");

      if ((_appearance?.MaximumSize ?? Size.Empty) == value)
        return;

      (_appearance ??= new()).MaximumSize = value;
      this.ApplySizeLimits();
      this.OnMaximumSizeChanged();
    }
  }

  /// <summary>
  /// The smallest size the control takes, as in Windows Forms; <see cref="Size.Empty"/> (or a zero
  /// component) sets no floor on that axis. Every bounds write is raised to it — a layout pass that
  /// offers less, an auto-size result, an assignment — and it wins over <see cref="MaximumSize"/>
  /// where the two cross. Assigning it grows a smaller control on the spot. On a <see cref="Form"/> it
  /// is also the smallest size the user can resize the window to. Kept in the rarely-set slots, so a
  /// control that never sets it pays nothing for it.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
  public Size MinimumSize {
    get => _appearance?.MinimumSize ?? Size.Empty;
    set {
      if (value.Width < 0 || value.Height < 0)
        throw new ArgumentOutOfRangeException(nameof(value), value, "MinimumSize cannot be negative.");

      if ((_appearance?.MinimumSize ?? Size.Empty) == value)
        return;

      (_appearance ??= new()).MinimumSize = value;
      this.ApplySizeLimits();
      this.OnMinimumSizeChanged();
    }
  }

  /// <summary>
  /// Whether this control bounds a shared-size scope for <see cref="TableLayoutStyle.SharedSizeGroup"/>
  /// tracks of itself and its descendants. Stored in a flag bit, so an unset control pays nothing.
  /// </summary>
  [DesignerCategory("Layout")]
  public bool IsSharedSizeScope {
    get => (_state & State.SharedSizeScope) != 0;
    set {
      if (((_state & State.SharedSizeScope) != 0) == value)
        return;

      if (value)
        _state |= State.SharedSizeScope;
      else
        _state &= ~State.SharedSizeScope;

      if (TableLayoutPanel.HasAnySharedSizeGroups)
        TableLayoutPanel.RefreshSharedSizeScopeBoundary(this);
    }
  }

  /// <summary>Hook for controls that size themselves: <see cref="MaximumSize"/> changed.</summary>
  private protected virtual void OnMaximumSizeChanged() { }

  /// <summary>Hook for controls that size themselves: <see cref="MinimumSize"/> changed.</summary>
  private protected virtual void OnMinimumSizeChanged() { }

  /// <summary>
  /// Fits <paramref name="size"/> into <see cref="MaximumSize"/> and <see cref="MinimumSize"/>, the
  /// Windows Forms order: capped on each bounded axis first, then raised to the floor, so the minimum
  /// wins where the two cross.
  /// </summary>
  private protected Size ApplySizeConstraints(Size size) {
    if (_appearance is not { } state || (state.MaximumSize.IsEmpty && state.MinimumSize.IsEmpty))
      return size;

    var maximum = state.MaximumSize;
    var minimum = state.MinimumSize;
    var width = maximum.Width > 0 ? Math.Min(size.Width, maximum.Width) : size.Width;
    var height = maximum.Height > 0 ? Math.Min(size.Height, maximum.Height) : size.Height;
    return new(Math.Max(width, minimum.Width), Math.Max(height, minimum.Height));
  }

  /// <summary>
  /// The size a bounds write actually gives the control: <see cref="ApplySizeConstraints"/> here.
  /// A control whose size is partly its own (a track bar's auto-sized thickness) overrides it, the
  /// counterpart of Windows Forms' <c>ApplyBoundsConstraints</c>.
  /// </summary>
  private protected virtual Size ConstrainSize(Size size) => this.ApplySizeConstraints(size);

  /// <summary>
  /// The pointer shape shown over the control — ambient like <see cref="Font"/>: unset controls
  /// inherit from the parent chain, then <see cref="Cursors.Arrow"/>.
  /// <see cref="ResetCursor"/>, or <see langword="null"/> as in Windows Forms, returns to the ambient value.
  /// </summary>
  [System.Diagnostics.CodeAnalysis.AllowNull]
  public Cursor Cursor {
    get => this.GetAmbientCursor() ?? Cursors.Arrow;
    set {
      if (value is null) {
        this.ResetCursor();
        return;
      }

      if (ReferenceEquals(_appearance?.Cursor, value))
        return;

      var was = this.Cursor;
      (_appearance ??= new()).Cursor = value;
      this.PushAmbientCursor(value);
      if (!ReferenceEquals(this.Cursor, was))
        this.RaiseCursorChanged();
    }
  }

  /// <summary>Clears an explicitly set <see cref="Cursor"/> so the control inherits again.</summary>
  public void ResetCursor() {
    if (_appearance is not { Cursor: not null } state)
      return;

    var was = this.Cursor;
    state.Cursor = null;
    this.PushAmbientCursor(this.Cursor);
    if (!ReferenceEquals(this.Cursor, was))
      this.RaiseCursorChanged();
  }

  /// <summary>
  /// The client area at the origin, matching <c>System.Windows.Forms.Control.ClientRectangle</c>: a control's
  /// whole size, and a form's <see cref="Form.ClientSize"/>.
  /// </summary>
  public virtual Rectangle ClientRectangle => new(0, 0, this.Width, this.Height);

  /// <summary>
  /// The size of the client area, <see cref="ClientRectangle"/>'s size, as <c>System.Windows.Forms.Control.ClientSize</c>.
  /// Setting it resizes the control so its client area gets that size; the location stays. A control's client area
  /// is its whole size, so on a control this is <see cref="Size"/>; a <see cref="Form"/> has its own.
  /// </summary>
  [DesignerBrowsable(false)]
  public virtual Size ClientSize {
    get => this.ClientRectangle.Size;
    set => this.SetClientSizeCore(value.Width, value.Height);
  }

  /// <summary>Sets the size that gives the client area <paramref name="x"/> × <paramref name="y"/>, as WinForms' <c>SetClientSizeCore</c>: what <see cref="ClientSize"/> assigns.</summary>
  protected virtual void SetClientSizeCore(int x, int y) => this.Size = this.SizeFromClientSize(new(x, y));

  /// <summary>The control size whose client area is <paramref name="clientSize"/>, as WinForms' <c>SizeFromClientSize</c>: the client size plus what the control keeps around it.</summary>
  protected virtual Size SizeFromClientSize(Size clientSize) {
    var client = this.ClientRectangle.Size;
    return new(clientSize.Width + this.Width - client.Width, clientSize.Height + this.Height - client.Height);
  }

  /// <summary>
  /// The client rectangle available to content: the full client area deflated by
  /// <see cref="Padding"/>. Containers with chrome of their own (a <see cref="GroupBox"/> frame)
  /// deflate further.
  /// </summary>
  public virtual Rectangle DisplayRectangle {
    get {
      var padding = this.Padding;
      return new(
          padding.Left,
          padding.Top,
          Math.Max(0, this.Width - padding.Horizontal),
          Math.Max(0, this.Height - padding.Vertical));
    }
  }

  /// <summary>
  /// The containing control, or <see langword="null"/> for a top-level form. Setting it moves the control, as in
  /// Windows Forms: it leaves its parent's <see cref="Controls"/> and joins the new parent's, with the same events and
  /// realization as <see cref="ControlCollection.Add"/> and <see cref="ControlCollection.Remove"/>; <see langword="null"/>
  /// only removes it.
  /// </summary>
  public Control? Parent {
    get => _parent;
    set {
      if (ReferenceEquals(_parent, value))
        return;

      if (value is null)
        _parent?.Controls.Remove(this);
      else
        value.Controls.Add(this);
    }
  }

  /// <summary>Sets <see cref="Parent"/> alone, for <see cref="ControlCollection"/> and a control's own parts that are not among its children.</summary>
  internal void SetParentCore(Control? parent) => _parent = parent;

  /// <summary>
  /// Forces this control onto a real platform widget (<see langword="true"/>) or onto the owner-drawn
  /// painter (<see langword="false"/>); <see langword="null"/> — the default — follows
  /// <see cref="Application.PreferNativeWidgets"/>. Controls that have no platform counterpart ignore
  /// it entirely (PRD §12).
  /// </summary>
  /// <remarks>
  /// <see langword="true"/> is a preference, never an override of the truth: a control is promoted only
  /// while its properties stay inside what the platform widget can express, and a backend that has no
  /// such widget declines regardless. Assigning this on a realized control does not swap its peer — a
  /// form on screen should not change its rendering out from under the user; a property change that
  /// crosses the eligibility line does, because there the alternative is drawing something wrong.
  /// <para>
  /// Setting it to <see langword="false"/> is the escape hatch for a host that imposes a size a
  /// platform widget will not accept — <see cref="ToolStripControlHost"/> does exactly that, because a
  /// toolbar row is shorter than several desktops will draw a combo box in.
  /// </para>
  /// </remarks>
  /// <remarks>
  /// Packed into the state flags rather than held in a field of its own: this is on every control in
  /// the library, and the per-instance budgets of PRD §4 do not have room for two more bytes on all of
  /// them.
  /// </remarks>
  /// <summary>
  /// Whether this control is currently rendered by a real platform widget rather than by the
  /// owner-drawn painter. Controls that only ever had a native peer — <see cref="Button"/>,
  /// <see cref="Label"/>, <see cref="TextBox"/>, <see cref="Form"/> — are always
  /// <see langword="true"/>; <see cref="OwnerDrawnControl"/> is <see langword="false"/> unless it was
  /// promoted, and a promoted control reports whichever peer it currently holds (PRD §12).
  /// </summary>
  public virtual bool IsNativeWidget => true;

  /// <summary>
  /// What assistive technology calls this control. Unset, it falls back to
  /// <see cref="DefaultAccessibleName"/>, which is the control's own text for anything that has one.
  /// </summary>
  /// <remarks>
  /// Set it where the visible text is not the whole story: a toolbar button showing only an icon, a
  /// field whose meaning lives in a separate label, a close glyph. Everything else is already named by
  /// what it says.
  /// </remarks>
  public string? AccessibleName {
    get => _appearance?.AccessibleName;
    set {
      (_appearance ??= new()).AccessibleName = value;
      this.PushAccessibility();
    }
  }

  private static readonly object _accessibleDefaultActionKey = new();

  /// <summary>
  /// What the control's default action does, in a word, as assistive technology reads it (WinForms'
  /// <c>AccessibleDefaultActionDescription</c>): the <see cref="ControlAccessibleObject.DefaultAction"/> of
  /// its <see cref="AccessibilityObject"/>. Kept in the sparse slots, so a control without one pays nothing.
  /// GTK exposes it as the ATK action of an owner-drawn control; Win32 UI Automation and Cocoa have no
  /// default-action text and do not read it.
  /// </summary>
  [DesignerBrowsable(false)]
  public string? AccessibleDefaultActionDescription {
    get => this.TryGetAttached(_accessibleDefaultActionKey, out var value) ? (string?)value : null;
    set {
      if (value is null)
        this.ClearAttached(_accessibleDefaultActionKey);
      else
        this.SetAttached(_accessibleDefaultActionKey, value);
    }
  }

  /// <summary>A longer description announced after the name, for what the name cannot carry.</summary>
  public string? AccessibleDescription {
    get => _appearance?.AccessibleDescription;
    set {
      (_appearance ??= new()).AccessibleDescription = value;
      this.PushAccessibility();
    }
  }

  /// <summary>
  /// The validation message an <see cref="ErrorProvider"/> currently shows beside this control, or
  /// <see langword="null"/> for none. Assistive technology hears it with the description, so a field
  /// that fails validation says why without the user finding the icon.
  /// </summary>
  internal string? AccessibleErrorText {
    get => _appearance?.ErrorText;
    set {
      if (string.IsNullOrEmpty(value))
        value = null;

      if (value == _appearance?.ErrorText)
        return;

      (_appearance ??= new()).ErrorText = value;
      this.PushAccessibility();
    }
  }

  /// <summary>The description announced: <see cref="AccessibleDescription"/> followed by the
  /// <see cref="AccessibleErrorText"/>, whichever of the two is set.</summary>
  internal string? EffectiveAccessibleDescription {
    get {
      var description = this.AccessibleDescription;
      var error = _appearance?.ErrorText;
      return error is null ? description : string.IsNullOrEmpty(description) ? error : description + " " + error;
    }
  }

  /// <summary>
  /// What this control is, announced after its name. Unset, it falls back to
  /// <see cref="DefaultAccessibleRole"/>, which every control overrides to say what it is.
  /// </summary>
  public AccessibleRole AccessibleRole {
    get => _appearance?.AccessibleRole ?? AccessibleRole.Default;
    set {
      (_appearance ??= new()).AccessibleRole = value;
      this.PushAccessibility();
    }
  }

  /// <summary>
  /// The name to announce when <see cref="AccessibleName"/> is unset: the control's text, which is what
  /// the user sees, so without the <c>&amp;</c> of a mnemonic. A control whose text is decorative overrides this.
  /// </summary>
  private protected virtual string? DefaultAccessibleName
      => this.Text.Length == 0 ? null : this.TextHasMnemonic ? Drawing.Mnemonics.Strip(this.Text) : this.Text;

  /// <summary>Whether <c>&amp;</c> in <see cref="Text"/> marks a mnemonic and is not shown.</summary>
  internal virtual bool TextHasMnemonic => false;

  /// <summary>What this kind of control is. Overridden by every control with a role worth announcing.</summary>
  private protected virtual AccessibleRole DefaultAccessibleRole => AccessibleRole.Default;

  /// <summary>The name announced: <see cref="AccessibleName"/>, else <see cref="DefaultAccessibleName"/>.</summary>
  internal string? EffectiveAccessibleName => this.AccessibleName ?? this.DefaultAccessibleName;

  /// <summary>The role announced: <see cref="AccessibleRole"/>, else <see cref="DefaultAccessibleRole"/>.</summary>
  internal AccessibleRole EffectiveAccessibleRole
      => this.AccessibleRole == AccessibleRole.Default ? this.DefaultAccessibleRole : this.AccessibleRole;

  /// <summary>States this kind of control adds to the common ones: a check box's mark, for instance.</summary>
  internal virtual AccessibleStates AccessibleStateFlags => AccessibleStates.None;

  /// <summary>Whether a painted control of this kind has something a client can press (<see cref="PressAccessible"/>).</summary>
  internal virtual bool HasAccessiblePress => false;

  /// <summary>What <see cref="ControlAccessibleObject.DoDefaultAction"/> does for a control with <see cref="HasAccessiblePress"/>: the click.</summary>
  internal virtual void PressAccessible() => this.PerformClick();

  /// <summary>Where a control with a range stands, for a client that asks; <see langword="null"/> for one without.</summary>
  internal virtual AccessibleRange? AccessibleRange => null;

  /// <summary>Moves a control the user can slide by one small step: up for a positive <paramref name="direction"/>, down for a negative one.</summary>
  internal virtual void StepAccessible(int direction) { }

  /// <summary>The text a control shows as its value beside its name, such as the chosen item of a combo box.</summary>
  internal virtual string? AccessibleValueText => null;

  /// <summary>Hands the peer the current name, description and role.</summary>
  private protected void PushAccessibility() {
    if (_peer is not { } peer)
      return;

    peer.SetAccessibleInfo(this.EffectiveAccessibleName, this.EffectiveAccessibleDescription, this.EffectiveAccessibleRole);
    this.NotifyAccessible(AccessibleEvent.NameChange);
  }

  /// <summary>
  /// The element assistive technology knows this control by, with its children for an item-based
  /// control. Made on the first request (normally the platform's, when a screen reader looks), so an
  /// application nobody reads with assistive technology never allocates it.
  /// </summary>
  public AccessibleObject AccessibilityObject {
    get {
      if (_appearance?.Accessibility is { } made)
        return made;

      var created = this.CreateAccessibilityInstance();
      created.RootOf = this;
      (_appearance ??= new()).Accessibility = created;
      return created;
    }
  }

  /// <summary>
  /// A rectangle in this control's client coordinates as an <see cref="AccessibleObject.Bounds"/>: on screen,
  /// or empty while the control is not shown or the rectangle has no area.
  /// </summary>
  internal Rectangle AccessibleScreenBounds(Rectangle client)
      => _peer is null || client.Width <= 0 || client.Height <= 0 ? Rectangle.Empty : this.RectangleToScreen(client);

  /// <summary>The Win32 object id of a window's client area, <c>OBJID_CLIENT</c>, whose children the accessibility child ids count.</summary>
  internal const int ClientObjectId = -4;

  /// <summary>
  /// Tells assistive technology that <paramref name="accEvent"/> happened to the part of this control at
  /// <paramref name="childID"/> (a child of <see cref="AccessibilityObject"/>), or to the control itself for a
  /// negative id. Nothing happens before a client has asked for the control's element: nobody is listening.
  /// </summary>
  protected void AccessibilityNotifyClients(AccessibleEvent accEvent, int childID)
      => this.AccessibilityNotifyClients(accEvent, ClientObjectId, childID);

  /// <summary>
  /// <see cref="AccessibilityNotifyClients(AccessibleEvent, int)"/> for an object id: the client area's
  /// (<c>OBJID_CLIENT</c>, -4) children by <paramref name="childID"/>; a positive id is an object of the
  /// control's own, found through <see cref="GetAccessibilityObjectById"/>; any other, such as a scroll bar's,
  /// is the control itself.
  /// </summary>
  protected void AccessibilityNotifyClients(AccessibleEvent accEvent, int objectID, int childID) {
    if (_appearance?.Accessibility is not { } root)
      return;

    var element = objectID switch {
      ClientObjectId => childID >= 0 ? root.GetChild(childID) : root,
      > 0 => this.GetAccessibilityObjectById(objectID),
      _ => root,
    };
    this.NotifyAccessible(accEvent, element ?? root);
  }

  /// <summary>
  /// The element of this control's that a positive object id names, for a control that numbers parts of
  /// its own outside <see cref="AccessibilityObject"/>'s children; <see langword="null"/> (the control's own
  /// element) by default.
  /// </summary>
  protected virtual AccessibleObject? GetAccessibilityObjectById(int objectId) => null;

  /// <summary>Whether <see cref="AccessibilityObject"/> was ever asked for.</summary>
  internal bool HasAccessibilityObject => _appearance?.Accessibility is not null;

  /// <summary>
  /// Creates <see cref="AccessibilityObject"/>; a control with parts a screen reader should reach
  /// (rows, nodes, items) returns its own <see cref="ControlAccessibleObject"/> subclass with children.
  /// </summary>
  protected virtual AccessibleObject CreateAccessibilityInstance() => new ControlAccessibleObject(this);

  /// <summary>Announces <paramref name="text"/> as the new content of a live region on this control (<see cref="Label.LiveSetting"/>).</summary>
  /// <returns>Whether the platform was told: false for <see cref="AutomationLiveSetting.Off"/> or before the control is shown.</returns>
  internal bool NotifyLiveRegion(string text, AutomationLiveSetting setting) {
    if (setting == AutomationLiveSetting.Off || _peer is not { } peer)
      return false;

    peer.NotifyLiveRegion(text, setting);
    return true;
  }

  /// <summary>Has the platform announce <paramref name="text"/> for <paramref name="element"/> (<see cref="AccessibleObject.RaiseAutomationNotification"/>).</summary>
  internal bool NotifyAutomation(AccessibleObject element, AutomationNotificationKind kind, AutomationNotificationProcessing processing, string text)
      => _peer is { } peer && peer.NotifyAutomation(element, kind, processing, text);

  /// <summary>
  /// Tells the platform that <paramref name="element"/> (the control itself when null) changed. Nothing
  /// happens until the accessibility object exists: no client has asked, so nobody is listening.
  /// </summary>
  internal void NotifyAccessible(AccessibleEvent kind, AccessibleObject? element = null) {
    if (_peer is { } peer && _appearance?.Accessibility is { } root)
      peer.NotifyAccessible(kind, element ?? root);
  }

  public bool? UseNativeWidget {
    get => (_state & State.NativePreferenceAssigned) == 0 ? null : (_state & State.NativePreference) != 0;
    set {
      if (value is not { } preferred) {
        _state &= ~(State.NativePreferenceAssigned | State.NativePreference);
        return;
      }

      _state |= State.NativePreferenceAssigned;
      if (preferred)
        _state |= State.NativePreference;
      else
        _state &= ~State.NativePreference;
    }
  }

  /// <summary>
  /// The context menu a right-click on this control opens at the cursor, or <see langword="null"/>
  /// for none. Owner-drawn controls open it from their mouse pipeline; native-widget controls open
  /// it from their peer's <see cref="Backends.IControlPeer.ContextMenuRequested"/>.
  /// </summary>
  public ContextMenuStrip? ContextMenuStrip {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.OnContextMenuStripChanged(EventArgs.Empty);
    }
  }

  /// <summary>The child controls hosted by this control. Created on first access, so the many leaf
  /// controls that never host children pay no collection allocation — internal traversals go
  /// through <see cref="ChildrenOrNull"/> and skip the empty case.</summary>
  public ControlCollection Controls => _controls ??= this.CreateControlsInstance();

  /// <summary>Whether the control hosts any child; unlike <see cref="Controls"/>, asking creates no collection.</summary>
  public bool HasChildren => _controls is { Count: > 0 };

  /// <summary>Creates the child collection on first access; a layout panel hands out a derived one
  /// with its own <c>Add</c> overloads (Windows Forms' <c>CreateControlsInstance</c>).</summary>
  private protected virtual ControlCollection CreateControlsInstance() => new(this);

  /// <summary>The child collection when one exists, or <see langword="null"/> for a control no
  /// child was ever added to — the allocation-free traversal seam.</summary>
  internal ControlCollection? ChildrenOrNull => _controls;

  /// <summary>Raised when the control is activated by the user.</summary>
  public event EventHandler? Click {
    add {
      var first = _click is null;
      _click += value;
      if (first && _click is not null)
        this.OnClickInterestChanged();
    }
    remove {
      if (_click is null)
        return;
      _click -= value;
      if (_click is null)
        this.OnClickInterestChanged();
    }
  }

  private EventHandler? _click;
  private protected bool HandlesClick => _click is not null;
  private protected virtual void OnClickInterestChanged() { }

  /// <summary>Raised after <see cref="Text"/> changes.</summary>
  public event EventHandler? TextChanged;

  /// <summary>Raised after the control gains keyboard focus, following <see cref="Enter"/>.</summary>
  public event EventHandler? GotFocus;

  /// <summary>Raised when the control loses keyboard focus, before <see cref="Leave"/>.</summary>
  public event EventHandler? LostFocus;

  /// <summary>
  /// Raised when focus enters the control — and, on the containers along the way, when focus
  /// enters their subtree from outside. On the focused control itself it precedes
  /// <see cref="GotFocus"/>, the Windows Forms order.
  /// </summary>
  public event EventHandler? Enter;

  /// <summary>
  /// Raised when focus leaves the control — and, on containers, when focus leaves their subtree
  /// entirely. On the control itself it follows <see cref="LostFocus"/>.
  /// </summary>
  public event EventHandler? Leave;

  /// <summary>Raised when an in-process drag first moves over this control (see <see cref="AllowDrop"/>).</summary>
  public event EventHandler<DragEventArgs>? DragEnter;

  /// <summary>Raised while an in-process drag keeps moving over this control.</summary>
  public event EventHandler<DragEventArgs>? DragOver;

  /// <summary>Raised when an in-process drag moves off this control or ends refused.</summary>
  public event EventHandler? DragLeave;

  /// <summary>Raised when an in-process drag is dropped on this control with an accepted effect.</summary>
  public event EventHandler<DragEventArgs>? DragDrop;

  /// <summary>Raises <see cref="Click"/>.</summary>
  protected virtual void OnClick(EventArgs e) => _click?.Invoke(this, e);

  /// <summary>Raises <see cref="TextChanged"/>.</summary>
  protected virtual void OnTextChanged(EventArgs e) => this.TextChanged?.Invoke(this, e);

  /// <summary>
  /// Whether the focus arriving right now is a peer swap putting it back where it was rather than the
  /// user moving it. Thread-static because a toolkit may run more than one UI thread, and the flag
  /// describes a moment on one of them.
  /// </summary>
  [ThreadStatic]
  private static bool _restoringFocus;

  /// <summary>
  /// Whether this focus arrival came from re-realizing a peer (PRD §12) rather than from the user.
  /// A promotion is state transparent, so a control that would otherwise change its own state on
  /// focus has to sit that one out.
  /// </summary>
  private protected static bool IsRestoringFocus => _restoringFocus;

  /// <summary>Raises <see cref="GotFocus"/>.</summary>
  protected virtual void OnGotFocus(EventArgs e) => this.GotFocus?.Invoke(this, e);

  /// <summary>Raises <see cref="LostFocus"/>.</summary>
  protected virtual void OnLostFocus(EventArgs e) => this.LostFocus?.Invoke(this, e);

  /// <summary>Raises <see cref="Enter"/>.</summary>
  protected virtual void OnEnter(EventArgs e) => this.Enter?.Invoke(this, e);

  /// <summary>Raises <see cref="Leave"/>.</summary>
  protected virtual void OnLeave(EventArgs e) => this.Leave?.Invoke(this, e);

  /// <summary>Raises <see cref="Enter"/> on a container crossed by a focus change (called by the form).</summary>
  internal void RaiseEnter() => this.OnEnter(EventArgs.Empty);

  /// <summary>Raises <see cref="Leave"/> on a container abandoned by a focus change (called by the form).</summary>
  internal void RaiseLeave() => this.OnLeave(EventArgs.Empty);

  /// <summary>
  /// Adopts a focus gain the peer reports: marks the control focused, lets the owning form update
  /// <see cref="Form.ActiveControl"/>, validate the control the focus left and walk Enter/Leave across
  /// the container chain, then raises <see cref="Enter"/> followed by <see cref="GotFocus"/>. When the
  /// validation cancels and keeps the focus where it was, the form has already moved it back, and the
  /// arrival is not announced at all.
  /// </summary>
  private void OnPeerGotFocus(object? sender, EventArgs e) {
    if ((_state & State.Focused) != 0)
      return;

    _state |= State.Focused;
    if (this.FindForm() is { } form) {
      if (!form.NotifyFocusGained(this))
        return; // validation kept the focus on the control it was leaving
    } else
      DropDownSurface.Of(this)?.NotifyFocusGained(this);

    this.OnEnter(EventArgs.Empty);
    this.OnGotFocus(EventArgs.Empty);
  }

  /// <summary>
  /// Adopts a focus loss the peer reports: clears the flag and raises <see cref="LostFocus"/>
  /// followed by <see cref="Leave"/>. Deliberately not guarded by <see cref="Focused"/> — some
  /// platforms report a loss for a widget that never announced its gain, and controls (spin boxes
  /// committing an edit) rely on hearing it.
  ///
  /// It is guarded by <see cref="OwnsOpenPopup"/> though: a light-dismiss surface takes a grab, and
  /// toolkits report that grab as the owning widget losing focus even though the user never moved
  /// focus anywhere. Adopting it would have the field tear down the very surface it just opened, so
  /// while the surface is up the loss is treated as the toolkit's own bookkeeping and dropped; the
  /// grab's outside-press dismissal is what ends the interaction.
  /// </summary>
  private void OnPeerLostFocus(object? sender, EventArgs e) {
    if (this.OwnsOpenPopup)
      return;

    _state &= ~State.Focused;
    if (this.FindForm() is { } form && form.TakeVetoedFocus(this))
      return; // the arrival was refused by validation and never announced, so neither is the loss

    this.OnLostFocus(EventArgs.Empty);
    this.OnLeave(EventArgs.Empty);
  }

  /// <summary>
  /// Opens this control's <see cref="ContextMenuStrip"/> where a native peer reports a right-click
  /// or Menu-key request, and marks the request handled so the peer suppresses the widget's own
  /// default menu. Owner-drawn controls open the same menu from their canvas mouse pipeline, so this
  /// path serves only the native-widget controls whose peers raise the request.
  /// </summary>
  private void OnPeerContextMenuRequested(object? sender, ContextMenuRequestedEventArgs e) {
    if (this.ContextMenuStrip is not { } menu)
      return;

    menu.Show(this, e.Location);
    e.Handled = true;
  }

  /// <summary>
  /// (Re)subscribes an image to the shared <see cref="AnimationClock"/> when it is an animated image
  /// and the control is realized, invoking <paramref name="onFrame"/> as each frame advances, and
  /// unsubscribes otherwise. Owner-drawn controls pass <see cref="Invalidate()"/>; native-widget
  /// controls pass their peer re-push. The subscription is dropped centrally when the control
  /// unrealizes, so callers only re-track when the image or realized state changes.
  /// </summary>
  private protected void TrackImageAnimation(IImage? image, Action onFrame) {
    if (image is AnimatedImage { IsAnimated: true } animated && this.IsRealized)
      AnimationClock.Instance.Register(this, animated, () => this.Visible, onFrame);
    else
      AnimationClock.Instance.Unregister(this);
  }

  /// <summary>
  /// Resolves an image to the frame to paint now: an <see cref="AnimatedImage"/> yields its current
  /// frame — frozen and greyed while the control is disabled — and a still image yields itself. Draw
  /// or push this rather than the raw image so an animated image assigned to a plain image property
  /// animates.
  /// </summary>
  /// <remarks>
  /// Every control that paints an image has to go through here, including the ones an application
  /// writes for itself — an <see cref="AnimatedImage"/> handed straight to
  /// <see cref="IGraphics.DrawImage(IImage, System.Drawing.Rectangle)"/> has no frame to draw and silently paints nothing. It was
  /// <c>private protected</c>, which is to say unreachable from a control in any other assembly, so
  /// an application deriving from <see cref="OwnerDrawnControl"/> had no way to draw an image that
  /// might be animated and no hint as to why its picture was missing.
  /// </remarks>
  protected internal IImage? CurrentFrameOf(IImage? image) {
    if (image is not AnimatedImage animated || this.Backend is not { } backend)
      return this.Enabled || image is null ? image : image.DisabledImage ?? image;

    var now = Environment.TickCount64;
    if (this.Enabled && animated.IsPaused)
      animated.Resume(now);
    else if (!this.Enabled && !animated.IsPaused)
      animated.Pause(now);

    var index = animated.CurrentFrameIndex(now);
    return this.Enabled ? animated.FrameImage(backend, index) : animated.FrameImageGray(backend, index);
  }

  /// <summary>
  /// Gives up focus the control can no longer hold because it was hidden or disabled and nothing
  /// else took it — the form's last resort in <see cref="Form.ReconcileActiveControlVisibility"/>.
  /// Guarded by the flag so it is a no-op when the platform already reported the loss (a real
  /// backend fires focus-out as the widget unmaps), which keeps the crossing events single.
  /// </summary>
  internal void AbandonFocus() {
    if ((_state & State.Focused) == 0)
      return;

    _state &= ~State.Focused;
    this.OnLostFocus(EventArgs.Empty);
    this.OnLeave(EventArgs.Empty);
  }

  /// <summary>
  /// Whether this control currently owns a shown <see cref="Backends.IPopupPeer"/>. Every popup
  /// owner sets it across the surface's lifetime — from just before <c>ShowAt</c> until the surface
  /// is hidden or light-dismissed — which is what keeps the grab's spurious focus loss from closing
  /// it. Packed into the existing state bits, so it costs no per-instance footprint.
  /// </summary>
  private protected bool OwnsOpenPopup {
    get => (_state & State.PopupOpen) != 0;
    set => _state = value ? _state | State.PopupOpen : _state & ~State.PopupOpen;
  }

  /// <summary>Raises <see cref="RightToLeftChanged"/>; owner-drawn controls also repaint here.</summary>
  protected virtual void OnRightToLeftChanged(EventArgs e) => this.RaiseEvent(_rightToLeftChangedEvent, e);

  /// <summary>Raises <see cref="DragEnter"/>.</summary>
  protected virtual void OnDragEnter(DragEventArgs e) => this.DragEnter?.Invoke(this, e);

  /// <summary>Raises <see cref="DragOver"/>.</summary>
  protected virtual void OnDragOver(DragEventArgs e) => this.DragOver?.Invoke(this, e);

  /// <summary>Raises <see cref="DragLeave"/>.</summary>
  protected virtual void OnDragLeave(EventArgs e) => this.DragLeave?.Invoke(this, e);

  /// <summary>Raises <see cref="DragDrop"/>.</summary>
  protected virtual void OnDragDrop(DragEventArgs e) => this.DragDrop?.Invoke(this, e);

  /// <summary>Routes the drag engine's enter notification into <see cref="OnDragEnter"/>.</summary>
  internal void RaiseDragEnter(DragEventArgs e) => this.OnDragEnter(e);

  /// <summary>Routes the drag engine's over notification into <see cref="OnDragOver"/>.</summary>
  internal void RaiseDragOver(DragEventArgs e) => this.OnDragOver(e);

  /// <summary>Routes the drag engine's leave notification into <see cref="OnDragLeave"/>.</summary>
  internal void RaiseDragLeave() => this.OnDragLeave(EventArgs.Empty);

  /// <summary>Routes the drag engine's drop notification into <see cref="OnDragDrop"/>.</summary>
  internal void RaiseDragDrop(DragEventArgs e) => this.OnDragDrop(e);

  /// <summary>
  /// Starts a drag with this control as the source. The call returns immediately — unlike WinForms
  /// there is no nested message loop — and the drag then follows the source's captured mouse stream:
  /// targets with <see cref="AllowDrop"/> receive <see cref="DragEnter"/>/<see cref="DragOver"/>/
  /// <see cref="DragLeave"/>, and releasing the button raises <see cref="DragDrop"/> on the target that
  /// accepted an effect. The source must be a realized <see cref="OwnerDrawnControl"/> (only those own
  /// a mouse stream).
  /// </summary>
  /// <remarks>
  /// A <c>string[]</c> whose entries are all fully qualified paths of existing files or directories is
  /// a file list. It is dragged in process like any payload while the pointer stays over this
  /// control's window; when the pointer leaves the window with the button held, and the source's peer
  /// implements <see cref="IFileDragSourcePeer"/>, the drag is handed to the operating system, so the
  /// files can be dropped onto the platform's file manager or any other application. Every other
  /// payload stays in process. On Win32 the handover needs the UI thread to be a single-threaded
  /// apartment (<c>[STAThread]</c> on <c>Main</c>, which Windows Forms demands too); without it the
  /// drag simply stays in process.
  /// <para>
  /// A non-empty <c>VirtualFile[]</c> is handed over the same way, as files whose content is produced
  /// only when the drop target asks for it (<see cref="VirtualFile"/>), and in-process targets receive
  /// that same array. The target's own storage is written directly: Explorer pulls each file's stream
  /// into the destination itself, and on GTK (direct save) and macOS (file promises) the content is
  /// written into the destination folder under a temporary name and renamed once complete. A backend
  /// that can only drag existing paths gets the files written into a private temporary folder when
  /// the pointer leaves the window, and drags those paths instead.
  /// </para>
  /// </remarks>
  /// <param name="data">The payload; a <c>string[]</c> of existing absolute paths is a file list, a <c>VirtualFile[]</c> a list of files produced on demand.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  public void DoDragDrop(object data, DragDropEffects allowedEffects) => this.DoDragDrop(data, allowedEffects, null);

  /// <summary>
  /// Starts a drag with this control as the source, as <see cref="DoDragDrop(object, DragDropEffects)"/>
  /// does, and reports how it ended.
  /// </summary>
  /// <remarks>
  /// This is where Windows Forms' <c>DoDragDrop</c> return value arrives. Its drag is modal and returns
  /// the effect; here the drag outlives the call, so the effect is delivered to
  /// <paramref name="completed"/> instead — exactly once, on the UI thread: the effect an in-process
  /// target accepted, the effect the operating-system target performed after a handover, or
  /// <see cref="DragDropEffects.None"/> when the drag was refused, cancelled or abandoned for another.
  /// </remarks>
  /// <param name="data">The payload; a <c>string[]</c> of existing absolute paths is a file list, a <c>VirtualFile[]</c> a list of files produced on demand.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  /// <param name="completed">Receives the final effect, or <see langword="null"/> to ignore it.</param>
  public void DoDragDrop(object data, DragDropEffects allowedEffects, Action<DragDropEffects>? completed) {
    ArgumentNullException.ThrowIfNull(data);
    DragDropSession.Begin(this, data, allowedEffects, completed);
  }

  /// <summary>Programmatically triggers the <see cref="Click"/> event — a no-op while the control
  /// is not effectively <see cref="Enabled"/> and <see cref="Visible"/>, the Windows Forms
  /// contract a disabled dialog button relies on. A <see cref="Button"/> or <see cref="RadioButton"/>
  /// whose <see cref="CausesValidation"/> is set first validates the form's active control, as in
  /// Windows Forms: Enter on a form whose field is not valid does not press the accept button, unless
  /// the field's container lets the focus go (<see cref="AutoValidate.EnableAllowFocusChange"/>).</summary>
  public void PerformClick() {
    if (!this.Enabled || !this.Visible)
      return;

    if (this.ValidatesBeforeClick && this.CausesValidation && this.FindForm() is { } form && !form.ValidateActiveControlFor(this))
      return;

    this.OnClick(EventArgs.Empty);
  }

  /// <summary>
  /// Whether the caller must marshal through <see cref="Invoke"/>/<see cref="BeginInvoke"/> to
  /// touch this control: <see langword="true"/> only while a message loop is running on another
  /// thread. <see langword="false"/> outside <see cref="Application.Run(Form)"/>, matching the
  /// WinForms convention for a control without a created handle.
  /// </summary>
  public bool InvokeRequired => Application.InvokeRequired;

  /// <summary>
  /// Executes <paramref name="action"/> on the UI thread and blocks until it completed. On the UI
  /// thread (or with no loop running) it runs inline; from any other thread it is queued onto the
  /// loop and awaited. Exceptions propagate to the caller either way.
  /// </summary>
  public void Invoke(Action action) {
    ArgumentNullException.ThrowIfNull(action);
    if (!this.InvokeRequired) {
      action();
      return;
    }

    NativeFormsSynchronizationContext.SendBlocking(this.ResolveInvokeBackend(), action);
  }

  /// <summary>
  /// Queues <paramref name="action"/> for execution on the UI thread and returns immediately.
  /// Callable from any thread. The result completes when the action ran; <see cref="EndInvoke"/> waits for it.
  /// </summary>
  /// <exception cref="InvalidOperationException">
  /// No message loop is running and the control is not realized, so there is nothing to queue onto.
  /// </exception>
  public IAsyncResult BeginInvoke(Action action) {
    ArgumentNullException.ThrowIfNull(action);
    var result = new InvokeResult(action);
    this.ResolveInvokeBackend().Post(result.Run);
    return result;
  }

  /// <summary>The backend to marshal through: the realized one, else the running application's.</summary>
  private IPlatformBackend ResolveInvokeBackend()
      => _backend ?? Application.Current ?? throw new InvalidOperationException(
          "Control.Invoke/BeginInvoke need a message loop — call them while Application.Run is active or after the control is realized.");

  /// <summary>
  /// Maps a point from this control's client space to screen coordinates. Only the native widget
  /// knows where it sits on screen, so the control must be realized first.
  /// </summary>
  /// <exception cref="InvalidOperationException">The control has not been realized yet.</exception>
  public Point PointToScreen(Point clientPoint)
      => _peer is not null
          ? _peer.PointToScreen(clientPoint)
          : throw new InvalidOperationException("The control must be realized before client coordinates can be mapped to the screen.");

  /// <summary>
  /// Maps a point from screen coordinates — such as <see cref="DragEventArgs.X"/>/<see cref="DragEventArgs.Y"/>
  /// — into this control's client space; the inverse of <see cref="PointToScreen"/>.
  /// </summary>
  /// <exception cref="InvalidOperationException">The control has not been realized yet.</exception>
  public Point PointToClient(Point screenPoint) {
    var origin = this.PointToScreen(Point.Empty);
    return new(screenPoint.X - origin.X, screenPoint.Y - origin.Y);
  }

  /// <summary>Maps a client rectangle to screen coordinates; the size is kept.</summary>
  /// <exception cref="InvalidOperationException">The control has not been realized yet.</exception>
  public Rectangle RectangleToScreen(Rectangle clientRectangle)
      => new(this.PointToScreen(clientRectangle.Location), clientRectangle.Size);

  /// <summary>Maps a screen rectangle into client coordinates; the size is kept.</summary>
  /// <exception cref="InvalidOperationException">The control has not been realized yet.</exception>
  public Rectangle RectangleToClient(Rectangle screenRectangle)
      => new(this.PointToClient(screenRectangle.Location), screenRectangle.Size);

  /// <summary>The dots per inch the control is drawn at: 96 times the backend's display scale (96 before the control
  /// is shown), as Windows Forms' <c>DeviceDpi</c>.</summary>
  [DesignerBrowsable(false)]
  public int DeviceDpi => _backend is { } backend ? (int)Math.Round(96 * backend.GetDpiScale()) : 96;

  /// <summary>
  /// Scales a logical (96-DPI) pixel length to device pixels using the backend's current DPI
  /// scale, rounding to the nearest pixel. Identity before realization — an unrealized control
  /// has no monitor to scale for.
  /// </summary>
  public int LogicalToDevice(int value)
      => _backend is { } backend ? (int)Math.Round(value * backend.GetDpiScale()) : value;

  /// <summary>Scales a logical size to device pixels, component-wise.</summary>
  public Size LogicalToDevice(Size size) => new(this.LogicalToDevice(size.Width), this.LogicalToDevice(size.Height));

  /// <summary>
  /// Scales this control and every descendant by <paramref name="factor"/>: locations, sizes,
  /// margins and paddings, each through <see cref="ScaleControl(SizeF, BoundsSpecified)"/>. Layout is suspended meanwhile and
  /// the anchor engine's reference rectangle scales along, so anchored and docked children end up
  /// where the scaled design puts them rather than being moved a second time.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A component is not a positive finite number.</exception>
  public void Scale(SizeF factor) {
    if (!(float.IsFinite(factor.Width) && factor.Width > 0 && float.IsFinite(factor.Height) && factor.Height > 0))
      throw new ArgumentOutOfRangeException(nameof(factor), factor, "Both scale factors must be positive finite numbers.");

    this.ScaleTree(factor);
  }

  /// <summary>Scales this control, its anchor reference and then its children, under one layout suspension.</summary>
  private void ScaleTree(SizeF factor) {
    // The children scale from where the unscrolled content has them; the scroll position scales along after.
    var scrolled = this.Scroller?.Offset ?? default;
    if (scrolled != default)
      this.Scroller!.ScrollTo(0, 0);

    this.SuspendLayout();
    try {
      this.ScaleControl(factor, BoundsSpecified.All);
      if (_controls is { } children && this.ScaleChildren)
        for (var i = 0; i < children.Count; ++i)
          children[i].ScaleTree(factor);
    } finally {
      // The scaling put every child where it belongs. The anchor engine's baseline restarts from
      // the display rectangle as it is now rather than from a scaled copy of the old one: insets
      // such as a border or a measured caption do not scale with the factor, and the difference
      // would read as an edge having moved and shift the anchored children a second time.
      if (_layoutBounds != default)
        _layoutBounds = this.DisplayRectangle;

      this.ResumeLayout();
    }

    if (scrolled != default)
      this.Scroller!.ScrollTo(ScaleLength(scrolled.X, factor.Width), ScaleLength(scrolled.Y, factor.Height));
  }

  /// <summary>
  /// Scales this control's own pixel state — by default its <see cref="Bounds"/>, <see cref="Margin"/>
  /// and <see cref="Padding"/>. Override to scale pixel state of your own as well (call the base), or
  /// to keep a size the control computes itself (an auto-sized label keeps its measured size).
  /// Children are scaled separately, after this returns.
  /// </summary>
  /// <param name="factor">The horizontal and vertical scale factors.</param>
  protected virtual void ScaleControl(SizeF factor) {
    // The bounds are scaled from their old value but written after the limits, so neither the old
    // floor nor the old cap clips the scaled size.
    var bounds = this.GetScaledBounds(this.Bounds, factor, BoundsSpecified.All);
    if (this.MinimumSize is { IsEmpty: false } minimum)
      this.MinimumSize = new(ScaleLength(minimum.Width, factor.Width), ScaleLength(minimum.Height, factor.Height));
    if (this.MaximumSize is { IsEmpty: false } maximum)
      this.MaximumSize = new(ScaleLength(maximum.Width, factor.Width), ScaleLength(maximum.Height, factor.Height));

    this.Bounds = bounds;
    if (this.Margin is var margin && margin != default)
      this.Margin = ScalePadding(margin, factor);
    this.Padding = ScalePadding(this.Padding, factor);
  }

  /// <summary>
  /// Scales this control's own pixel state for <see cref="Scale(SizeF)"/>, as Windows Forms'
  /// two-argument <c>ScaleControl</c>; <paramref name="specified"/> is always
  /// <see cref="BoundsSpecified.All"/> here. Calls <see cref="ScaleControl(SizeF)"/> by default, so
  /// an override of either overload takes part.
  /// </summary>
  /// <param name="factor">The horizontal and vertical scale factors.</param>
  /// <param name="specified">The parts of the bounds to scale.</param>
  protected virtual void ScaleControl(SizeF factor, BoundsSpecified specified) => this.ScaleControl(factor);

  /// <summary>
  /// The bounds <paramref name="bounds"/> become when scaled by <paramref name="factor"/>: each part
  /// named in <paramref name="specified"/> is multiplied and rounded half to even, the others are
  /// kept. <see cref="ScaleControl(SizeF)"/> asks this for the new bounds, so an override can keep a
  /// size the control computes itself.
  /// </summary>
  /// <param name="bounds">The bounds to scale.</param>
  /// <param name="factor">The horizontal and vertical scale factors.</param>
  /// <param name="specified">The parts of the bounds to scale.</param>
  protected virtual Rectangle GetScaledBounds(Rectangle bounds, SizeF factor, BoundsSpecified specified)
      => new(
          (specified & BoundsSpecified.X) != 0 ? ScaleLength(bounds.X, factor.Width) : bounds.X,
          (specified & BoundsSpecified.Y) != 0 ? ScaleLength(bounds.Y, factor.Height) : bounds.Y,
          (specified & BoundsSpecified.Width) != 0 ? ScaleLength(bounds.Width, factor.Width) : bounds.Width,
          (specified & BoundsSpecified.Height) != 0 ? ScaleLength(bounds.Height, factor.Height) : bounds.Height);

  /// <summary>
  /// Scales a length as Windows Forms does (<c>Control.GetScaledBounds</c>, <c>ScaleControl</c>):
  /// <c>(int)Math.Round(value * factor)</c>, the product in single precision and rounded half to even,
  /// so an imported layout lands on the pixels it has in Windows Forms.
  /// </summary>
  private protected static int ScaleLength(int value, float factor) => (int)Math.Round(value * factor);

  /// <summary>
  /// Scales a rectangle the Windows Forms way: its location and its size, each component rounded on
  /// its own.
  /// </summary>
  private protected static Rectangle ScaleRectangle(Rectangle bounds, SizeF factor)
      => new(ScaleLength(bounds.X, factor.Width), ScaleLength(bounds.Y, factor.Height),
          ScaleLength(bounds.Width, factor.Width), ScaleLength(bounds.Height, factor.Height));

  /// <summary>Scales each side of a padding.</summary>
  private protected static Padding ScalePadding(Padding padding, SizeF factor)
      => padding == default
          ? padding
          : new(ScaleLength(padding.Left, factor.Width), ScaleLength(padding.Top, factor.Height),
              ScaleLength(padding.Right, factor.Width), ScaleLength(padding.Bottom, factor.Height));

  /// <summary>The realized native peer, or <see langword="null"/> before realization.</summary>
  internal IControlPeer? Peer => _peer;
  private protected virtual string PeerCaption => this.Text;

  /// <summary>Whether the control has a live peer. Containers that lay their children out on add can
  /// skip that pass while unrealized — construction ends with one layout on <c>OnRealized</c>, so a
  /// per-add pass during a bulk build would only be thrown-away quadratic work.</summary>
  private protected bool IsRealized => _peer is not null;

  /// <summary>The backend this control is realized on, or <see langword="null"/> before realization.</summary>
  internal IPlatformBackend? Backend => _backend;

  /// <summary>
  /// The realized window peer of the form this control sits on, or <see langword="null"/> while it
  /// is unparented or its form is not realized yet. This is the owner every popup this control puts
  /// up belongs to — see <see cref="Backends.IPlatformBackend.CreatePopup"/>. A form with no window of its own
  /// (an MDI child, one that is not <see cref="Form.TopLevel"/>) hands it on to the window it sits in.
  /// </summary>
  internal IWindowPeer? OwnerWindowPeer {
    get {
      for (var control = this; control is not null; control = control.Parent)
        if ((control is Form form ? form.WindowPeer : (control as DropDownSurface)?.OwnerWindow) is { } window)
          return window;

      return null;
    }
  }

  /// <summary>
  /// Creates a floating surface owned by this control's top-level window — the kind the toolkit's
  /// own drop-downs, menus and tooltips use — for an application completion list, fly-out panel or
  /// tip. Being owned, it stays with its form, does not grey the form out while it is up, and lands
  /// where <see cref="IPopupPeer.ShowAt"/> puts it; with <see cref="IPopupPeer.LightDismiss"/> on (the
  /// default) a click outside, a lost grab or Escape closes it and raises
  /// <see cref="IPopupPeer.Dismissed"/>. Turn light dismiss off for a passive surface such as a tip.
  /// The caller owns the surface: paint it through its <c>Paint</c> event and dispose it when done.
  /// </summary>
  /// <exception cref="InvalidOperationException">The control is not on a form that has been shown.</exception>
  public IPopupPeer CreatePopup() {
    var form = this.FindForm();
    if (this.OwnerWindowPeer is not { } owner || (_backend ?? form?.Backend) is not { } backend)
      throw new InvalidOperationException("The control must be on a form that has been shown before it can own a popup.");

    return backend.CreatePopup(owner);
  }

  /// <summary>
  /// The peer's pointer events (and the size events), relayed to core listeners. Lazily allocated, so a control nothing
  /// ever hovers pays a single null reference rather than two delegate slots — the same shape the
  /// appearance state uses.
  /// </summary>
  private sealed partial class PointerRelay {
    public EventHandler<MouseEventArgs>? Move;
    public EventHandler? Leave;
    public EventHandler? Enter;
    public EventHandler<MouseEventArgs>? Down;
    public EventHandler<MouseEventArgs>? Up;
    public EventHandler<MouseEventArgs>? Wheel;
    public EventHandler<MouseEventArgs>? DoubleClickArgs;
    public EventHandler? DoubleClick;

    // Not pointer events, but riding the same lazy holder keeps a control nobody listens to at a
    // single null reference for all of them.
    public EventHandler? Resize;
    public EventHandler? SizeChanged;
    public EventHandler<PreviewKeyDownEventArgs>? PreviewKeyDown;
    public EventHandler? Moved;
    public EventHandler? LocationChanged;
    public EventHandler<KeyEventArgs>? KeyDown;
    public EventHandler<KeyEventArgs>? KeyUp;
    public EventHandler<KeyPressEventArgs>? KeyPress;
    public EventHandler<HelpEventArgs>? HelpRequested;
    public EventHandler? HandleCreated;
    public EventHandler? HandleDestroyed;
    public EventHandler? VisibleChanged;
    public EventHandler? ParentChanged;

    /// <summary>Every other event's handlers, keyed per event: one slot per subscribed event rather than a field per event.</summary>
    public SparseEventList? Events;
    public bool Hooked;

    /// <summary><see cref="MouseHover"/> was raised since the pointer entered, so it waits for the next entry.</summary>
    public bool Hovered;

    /// <summary>The press just completed a double-click, so its release is no <see cref="MouseClick"/>.</summary>
    public bool DoubleClicked;
    public bool Inside;
    public long LastPressTicks;
    public Point LastPressLocation;
  }

  /// <summary>The double-click window in milliseconds and the pixel slop — a second left press
  /// within both of the previous one is a double-click, mirroring the classic control.</summary>
  private const int _DoubleClickMs = 500;

  /// <summary>The longest gap between two presses that still makes them a double click, in milliseconds.</summary>
  internal const int DoubleClickTime = _DoubleClickMs;
  private const int _DoubleClickSlop = 4;

  /// <summary>How far apart in pixels the presses of a double-click may be.</summary>
  internal const int DoubleClickSlop = _DoubleClickSlop;

  private PointerRelay? _pointer;

  /// <summary>Raised whenever the control's size changes — programmatically, by the Anchor/Dock
  /// layout, or by a native resize — after the control's own layout pass has run.</summary>
  public event EventHandler? Resize {
    add => (_pointer ??= new()).Resize += value;
    remove { if (_pointer is { } relay) relay.Resize -= value; }
  }

  /// <summary>Raised after <see cref="Resize"/> whenever the control's size changes.</summary>
  public event EventHandler? SizeChanged {
    add => (_pointer ??= new()).SizeChanged += value;
    remove { if (_pointer is { } relay) relay.SizeChanged -= value; }
  }

  /// <summary>Raised whenever the control's location changes — programmatically, by the layout, or for
  /// a <see cref="Form"/> when the user drags the window — just before <see cref="LocationChanged"/>.</summary>
  public event EventHandler? Move {
    add => (_pointer ??= new()).Moved += value;
    remove { if (_pointer is { } relay) relay.Moved -= value; }
  }

  /// <summary>Raised after <see cref="Move"/> whenever <see cref="Location"/> changes. A change of both
  /// location and size raises the location events first, then <see cref="Resize"/>/<see cref="SizeChanged"/>.</summary>
  public event EventHandler? LocationChanged {
    add => (_pointer ??= new()).LocationChanged += value;
    remove { if (_pointer is { } relay) relay.LocationChanged -= value; }
  }

  /// <summary>
  /// The native object behind this control, for platform interop the toolkit does not cover: the
  /// HWND on Windows, the <c>GtkWidget*</c> on GTK and the <c>NSView*</c> on macOS — for a
  /// <see cref="Form"/> the top-level window (HWND, <c>GtkWindow*</c>, <c>NSWindow*</c>).
  /// </summary>
  /// <remarks>
  /// 0 until the control is realized — when its form is shown, or when it is added to a shown form
  /// while visible — and again after its peer is disposed. Unlike Windows Forms, reading it does not
  /// create the handle: realization stays lazy and owned by the form, so subscribe to
  /// <see cref="HandleCreated"/> to act as soon as it exists. A control can change handles over its
  /// life (a property that moves it between the native widget and the owner-drawn canvas re-creates
  /// its peer), so do not cache the value past <see cref="HandleDestroyed"/>. An owner-drawn
  /// control's handle is its canvas; 0 also where a backend has no native object for the control.
  /// </remarks>
  public nint Handle => _peer?.NativeHandle ?? 0;

  /// <summary>Whether the control currently has its native peer (see <see cref="Handle"/>).</summary>
  public bool IsHandleCreated => _peer is not null;

  /// <summary>
  /// Whether the control has been created: its native peer exists and <see cref="OnCreateControl"/> has run,
  /// as <c>System.Windows.Forms.Control.Created</c>. A bit of the packed state, so it costs no field.
  /// </summary>
  public bool Created => (_state & State.Created) != 0 && _peer is not null;

  /// <summary>
  /// Runs once in the control's life, the first time it gets its native peer: after <see cref="OnHandleCreated"/>,
  /// with its children's peers in place, as Windows Forms' <c>Control.OnCreateControl</c>. A later re-creation (a
  /// peer swap, or removal from a form and adding again) does not run it again. <see cref="Created"/> is already
  /// <see langword="true"/> here. <see cref="UserControl"/> raises its <c>Load</c> from it.
  /// </summary>
  protected virtual void OnCreateControl() { }

  /// <summary>
  /// Raised once the control's native peer exists and its state is flushed into it — after its
  /// children's, so a handler sees the child handles too. Raised again after a peer re-creation.
  /// </summary>
  public event EventHandler? HandleCreated {
    add => (_pointer ??= new()).HandleCreated += value;
    remove { if (_pointer is { } relay) relay.HandleCreated -= value; }
  }

  /// <summary>
  /// Raised just before the control's native peer is disposed, while <see cref="Handle"/> is still
  /// valid — after its children's. Undo any native registration made against the handle here.
  /// </summary>
  public event EventHandler? HandleDestroyed {
    add => (_pointer ??= new()).HandleDestroyed += value;
    remove { if (_pointer is { } relay) relay.HandleDestroyed -= value; }
  }

  /// <summary>Raised after this control's own <see cref="Visible"/> flag changed — the toolkit's
  /// hook for companions drawn beside it (<see cref="ErrorProvider"/>).</summary>
  internal event EventHandler? VisibleFlagChanged {
    add => (_pointer ??= new()).VisibleChanged += value;
    remove { if (_pointer is { } relay) relay.VisibleChanged -= value; }
  }

  /// <summary>
  /// Raised after this control joined or left a <see cref="ControlCollection"/>, once the collection is
  /// consistent again and before the ambient properties it now inherits report their changes — the
  /// Windows Forms order. The new <see cref="Parent"/> is set by then (<see langword="null"/> after a
  /// removal).
  /// </summary>
  public event EventHandler? ParentChanged {
    add => (_pointer ??= new()).ParentChanged += value;
    remove { if (_pointer is { } relay) relay.ParentChanged -= value; }
  }

  /// <summary>Raises <see cref="ParentChanged"/>.</summary>
  protected virtual void OnParentChanged(EventArgs e) => _pointer?.ParentChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="ParentChanged"/>; called by <see cref="ControlCollection"/>.</summary>
  internal void RaiseParentChanged() {
    this.OnParentChanged(EventArgs.Empty);
    this.OnParentChangedForBindings();
  }

  /// <summary>
  /// Whether the parent's layout leaves this control where it is: no docking, no anchoring, no flow
  /// or table cell. For a companion the toolkit places itself beside another control — an
  /// <see cref="ErrorProvider"/> icon — which would otherwise take a cell of a layout panel.
  /// </summary>
  internal virtual bool IsLayoutExempt => false;

  /// <summary>Raises <see cref="HandleCreated"/>.</summary>
  protected virtual void OnHandleCreated(EventArgs e) => _pointer?.HandleCreated?.Invoke(this, e);

  /// <summary>Raises <see cref="HandleDestroyed"/>.</summary>
  protected virtual void OnHandleDestroyed(EventArgs e) => _pointer?.HandleDestroyed?.Invoke(this, e);

  /// <summary>Raises <see cref="Resize"/>. Override to re-measure content (scroll ranges, wrapped
  /// text) when the control is resized; the new size and the child layout are already applied.</summary>
  protected virtual void OnResize(EventArgs e) => _pointer?.Resize?.Invoke(this, e);

  /// <summary>Raises <see cref="SizeChanged"/>.</summary>
  protected virtual void OnSizeChanged(EventArgs e) => _pointer?.SizeChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="Move"/>.</summary>
  protected virtual void OnMove(EventArgs e) => _pointer?.Moved?.Invoke(this, e);

  /// <summary>Raises <see cref="Move"/> (through <see cref="OnMove"/>), then <see cref="LocationChanged"/>.</summary>
  protected virtual void OnLocationChanged(EventArgs e) {
    this.OnMove(EventArgs.Empty);
    _pointer?.LocationChanged?.Invoke(this, e);
  }

  /// <summary>The size part of the bounds changed: <see cref="OnResize"/>, <see cref="OnSizeChanged"/>,
  /// then <see cref="OnClientSizeChanged"/> — the Windows Forms order. The client area is the whole
  /// control here (a <see cref="Form"/>'s frame belongs to the window peer), so it changes with the size.</summary>
  private protected void RaiseSizeEvents() {
    this.OnResize(EventArgs.Empty);
    this.OnSizeChanged(EventArgs.Empty);
    this.OnClientSizeChanged(EventArgs.Empty);
  }

  /// <summary>
  /// Raised when a key goes down while this control has the keyboard focus, after the form's
  /// dialog-key chain (Tab, Enter → <see cref="Form.AcceptButton"/>, Escape →
  /// <see cref="Form.CancelButton"/>, shortcuts, mnemonics) passed on it. As on a native control the
  /// event fires before the control acts on the key; a handler that sets
  /// <see cref="KeyEventArgs.Handled"/> keeps the key from the control. Owner-drawn controls and the
  /// composites hosting an editor raise it for every key, and so does a native widget before it
  /// acts on the key; only a <see cref="WebView"/> keeps its keys.
  /// </summary>
  public event EventHandler<KeyEventArgs>? KeyDown {
    add => (_pointer ??= new()).KeyDown += value;
    remove { if (_pointer is { } relay) relay.KeyDown -= value; }
  }

  /// <summary>
  /// Raised for a key going down while this control has the keyboard focus, before the form's
  /// dialog-key chain (Tab, Enter → <see cref="Form.AcceptButton"/>, Escape →
  /// <see cref="Form.CancelButton"/>, shortcuts, mnemonics) sees it. A handler that sets
  /// <see cref="PreviewKeyDownEventArgs.IsInputKey"/> claims the key, so it reaches
  /// <see cref="KeyDown"/> instead — how a popup the app shows beside an editor takes
  /// Up/Down/Enter/Tab/Escape while the editor keeps focus. Owner-drawn controls and native
  /// widgets raise it while they sit on a form or in a drop-down.
  /// </summary>
  public event EventHandler<PreviewKeyDownEventArgs>? PreviewKeyDown {
    add => (_pointer ??= new()).PreviewKeyDown += value;
    remove { if (_pointer is { } relay) relay.PreviewKeyDown -= value; }
  }

  /// <summary>Raised when a key is released while this control has the keyboard focus; a handler
  /// that sets <see cref="KeyEventArgs.Handled"/> keeps the release from the control. Owner-drawn
  /// controls raise it; native widgets keep their releases.</summary>
  public event EventHandler<KeyEventArgs>? KeyUp {
    add => (_pointer ??= new()).KeyUp += value;
    remove { if (_pointer is { } relay) relay.KeyUp -= value; }
  }

  /// <summary>Raised for a typed character while this control has the keyboard focus; a handler that
  /// sets <see cref="KeyPressEventArgs.Handled"/> keeps the character from the control (type-ahead,
  /// text entry). Owner-drawn controls raise it; native widgets keep their characters.</summary>
  public event EventHandler<KeyPressEventArgs>? KeyPress {
    add => (_pointer ??= new()).KeyPress += value;
    remove { if (_pointer is { } relay) relay.KeyPress -= value; }
  }

  /// <summary>
  /// Raised when the user asks for help on this control — F1 while it, or a child that did not take
  /// the request, has the focus. A handler takes the request, so it goes no further; one nobody here
  /// takes moves on to the <see cref="Parent"/>. <see cref="HelpProvider"/> answers through this event.
  /// </summary>
  public event EventHandler<HelpEventArgs>? HelpRequested {
    add => (_pointer ??= new()).HelpRequested += value;
    remove { if (_pointer is { } relay) relay.HelpRequested -= value; }
  }

  /// <summary>
  /// Raises <see cref="HelpRequested"/>, marking the request handled when a handler ran (as Windows
  /// Forms does), and hands an untaken request to the <see cref="Parent"/>.
  /// </summary>
  protected virtual void OnHelpRequested(HelpEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    if (_pointer?.HelpRequested is { } handler) {
      handler(this, e);
      e.Handled = true;
    }

    if (!e.Handled)
      this.Parent?.OnHelpRequested(e);
  }

  /// <summary>Starts a help request at this control; the form's F1 handling calls it.</summary>
  internal void RaiseHelpRequested(HelpEventArgs e) => this.OnHelpRequested(e);

  /// <summary>The control's own handling of a key going down. <see cref="KeyDown"/> has already been
  /// raised and left the key unhandled; set <see cref="KeyEventArgs.Handled"/> to keep it from the
  /// native widget behind a hosted editor.</summary>
  protected virtual void OnKeyDown(KeyEventArgs e) { }

  /// <summary>The control's own handling of a key release, after an unhandled <see cref="KeyUp"/>.</summary>
  protected virtual void OnKeyUp(KeyEventArgs e) { }

  /// <summary>The control's own handling of a typed character, after an unhandled <see cref="KeyPress"/>.</summary>
  protected virtual void OnKeyPress(KeyPressEventArgs e) { }

  /// <summary>Delivers a key that went down: to the form first when it previews keys
  /// (<see cref="Form.KeyPreview"/>), then <see cref="KeyDown"/>, then — unless a handler claimed it —
  /// <see cref="OnKeyDown"/>.</summary>
  private protected void DispatchKeyDown(KeyEventArgs e) {
    if (Form.PreviewFormOf(this) is { } form) {
      form.DispatchKeyDown(e);
      if (e.Handled)
        return;
    }

    _pointer?.KeyDown?.Invoke(this, e);
    if (!e.Handled)
      this.OnKeyDown(e);
  }

  /// <summary>
  /// The one route for a key that goes down on a platform widget with the focus, taken before the widget sees it: the
  /// dialog keys of the form or the drop-down (<see cref="ProcessCmdKey"/>, menu shortcuts, Alt+mnemonics, Tab, Enter
  /// and Escape), then the form's preview and <see cref="KeyDown"/>. Returns whether the key was consumed and must not
  /// reach the widget; anything else is the widget's. F1 was offered at the top level already
  /// (<see cref="Form.ProcessHelpKey"/>).
  /// </summary>
  internal bool OfferWidgetKey(KeyEventArgs e) {
    if (!this.Enabled || e.KeyData == Keys.F1)
      return false;

    e.IsWidgetKey = true;
    NoteModifiers(e);
    if (DragDropSession.RouteKey(this, e, down: true) || DropDownSurface.OfferDialogKey(this, e)) {
      e.SuppressKeyPress = true; // a key the core took types nothing either
      return true;
    }

    this.DispatchKeyDown(e);
    return e.Handled;
  }

  /// <summary>
  /// The character a key typed on a platform widget with the focus, after <see cref="OfferWidgetKey"/> and before the
  /// widget sees it: the mnemonics when the control takes no characters, the form's preview, then <see cref="KeyPress"/>. A backend leaves it out when the key set
  /// <see cref="KeyEventArgs.SuppressKeyPress"/>, and not for one that was only handled, as in Windows Forms. Returns
  /// whether the character was consumed; a handler may have put another one in its place.
  /// </summary>
  internal bool OfferWidgetCharacter(ref char character) {
    if (!this.Enabled)
      return false;

    if (this.OfferDialogCharacter(character))
      return true;

    var e = new KeyPressEventArgs(character) { IsWidgetKey = true };
    this.DispatchKeyPress(e);
    character = e.KeyChar;
    return e.Handled;
  }

  /// <summary>
  /// A key that went up on a platform widget with the focus, before the widget sees it: the form's preview, then
  /// <see cref="KeyUp"/>. It has no dialog keys, so the release of a Tab is raised on the control the Tab went to, as in
  /// Windows Forms. Returns whether it was consumed and must not reach the widget. A button clicks between the two
  /// (<see cref="ISpaceClickPeer"/>), unless the preview took the release.
  /// </summary>
  internal bool OfferWidgetKeyUp(KeyEventArgs e) {
    if (!this.Enabled)
      return false;

    e.IsWidgetKey = true;
    if (!DragDropSession.RouteKey(this, e, down: false))
      this.DispatchKeyUp(e);
    return e.Handled;
  }

  /// <summary>Whether the release of <paramref name="key"/> clicks this painted control, which then comes before its <see cref="KeyUp"/>.</summary>
  private protected virtual bool ClicksOnRelease(Keys key) => false;

  /// <summary>
  /// Delivers a key release: <see cref="KeyUp"/>, then <see cref="OnKeyUp"/> if unhandled. A button clicks on Space
  /// before its <see cref="KeyUp"/>, as in Windows Forms, so there <see cref="OnKeyUp"/> goes first.
  /// </summary>
  private protected void DispatchKeyUp(KeyEventArgs e) {
    if (Form.PreviewFormOf(this) is { } form) {
      form.DispatchKeyUp(e);
      if (e.Handled)
        return;
    }

    var clicks = false;
    if (e.IsWidgetKey) {
      if (e.KeyCode == Keys.Space && !e.Alt)
        (_peer as ISpaceClickPeer)?.ClickOnSpaceRelease();
    } else if (this.ClicksOnRelease(e.KeyCode)) {
      clicks = true;
      this.OnKeyUp(e);
    }

    _pointer?.KeyUp?.Invoke(this, e);
    if (!clicks && !e.Handled)
      this.OnKeyUp(e);
  }

  /// <summary>Delivers a typed character: <see cref="KeyPress"/>, then <see cref="OnKeyPress"/> if unhandled.</summary>
  private protected void DispatchKeyPress(KeyPressEventArgs e) {
    if (Form.PreviewFormOf(this) is { } form) {
      form.DispatchKeyPress(e);
      if (e.Handled)
        return;
    }

    _pointer?.KeyPress?.Invoke(this, e);
    if (!e.Handled)
      this.OnKeyPress(e);
  }

  /// <summary>Raised when the pointer enters this control's bounds (the first move after a leave).</summary>
  public event EventHandler? MouseEnter {
    add { (_pointer ??= new()).Enter += value; this.HookPeerPointer(); }
    remove { if (_pointer is { } relay) relay.Enter -= value; }
  }

  /// <summary>Raised while the pointer moves over this control — native widgets and owner-drawn surfaces alike.</summary>
  public event EventHandler<MouseEventArgs>? MouseMove {
    add { (_pointer ??= new()).Move += value; this.HookPeerPointer(); }
    remove { if (_pointer is { } relay) relay.Move -= value; }
  }

  /// <summary>Raised when the pointer leaves this control — the counterpart of <see cref="MouseEnter"/>.</summary>
  public event EventHandler? MouseLeave {
    add { (_pointer ??= new()).Leave += value; this.HookPeerPointer(); }
    remove { if (_pointer is { } relay) relay.Leave -= value; }
  }

  /// <summary>
  /// Raised when a mouse button goes down over this control. Delivered for owner-drawn controls
  /// (buttons, lists, custom surfaces); native widgets consume their own presses, so the button
  /// press does not surface for them — the same platform limit documented for native key preview.
  /// </summary>
  public event EventHandler<MouseEventArgs>? MouseDown {
    add => (_pointer ??= new()).Down += value;
    remove { if (_pointer is { } relay) relay.Down -= value; }
  }

  /// <summary>Raised when a mouse button is released over this control (owner-drawn controls).</summary>
  public event EventHandler<MouseEventArgs>? MouseUp {
    add => (_pointer ??= new()).Up += value;
    remove { if (_pointer is { } relay) relay.Up -= value; }
  }

  /// <summary>Raised when the mouse wheel turns over this control (owner-drawn controls).</summary>
  public event EventHandler<MouseEventArgs>? MouseWheel {
    add => (_pointer ??= new()).Wheel += value;
    remove { if (_pointer is { } relay) relay.Wheel -= value; }
  }

  /// <summary>Raised on a double-click over this control, carrying the pointer location (owner-drawn controls).</summary>
  public event EventHandler<MouseEventArgs>? MouseDoubleClick {
    add => (_pointer ??= new()).DoubleClickArgs += value;
    remove { if (_pointer is { } relay) relay.DoubleClickArgs -= value; }
  }

  /// <summary>Raised on a double-click over this control (owner-drawn controls).</summary>
  public event EventHandler? DoubleClick {
    add => (_pointer ??= new()).DoubleClick += value;
    remove { if (_pointer is { } relay) relay.DoubleClick -= value; }
  }

  /// <summary>
  /// Raises <see cref="MouseDown"/> from the owner-drawn input path and folds in double-click
  /// recognition — the timing state rides the lazy relay, so a control nobody subscribed to keeps
  /// its per-instance footprint. A second left press close in time and place to the first raises
  /// <see cref="MouseDoubleClick"/>/<see cref="DoubleClick"/>.
  /// </summary>
  internal void RaiseMouseDown(MouseEventArgs e) {
    ComponentModel.CommandRouting.ProcessClick(this, e);
    if (_pointer is not { } relay)
      return;

    relay.Down?.Invoke(this, e);
    if (e.Button != MouseButtons.Left)
      return;

    var now = Environment.TickCount64;
    if (now - relay.LastPressTicks <= _DoubleClickMs
        && Math.Abs(e.X - relay.LastPressLocation.X) <= _DoubleClickSlop
        && Math.Abs(e.Y - relay.LastPressLocation.Y) <= _DoubleClickSlop) {
      relay.LastPressTicks = 0; // consumed; a third press begins a fresh pair
      relay.DoubleClicked = true;
      this.RaiseMouseDoubleClick(e);
      return;
    }

    relay.LastPressTicks = now;
    relay.LastPressLocation = e.Location;
  }

  /// <summary>Raises <see cref="MouseUp"/> from the owner-drawn input path.</summary>
  internal void RaiseMouseUp(MouseEventArgs e) => _pointer?.Up?.Invoke(this, e);

  /// <summary>Raises <see cref="MouseWheel"/> from the owner-drawn input path.</summary>
  internal void RaiseMouseWheel(MouseEventArgs e) => _pointer?.Wheel?.Invoke(this, e);

  /// <summary>Raises <see cref="MouseDoubleClick"/> and <see cref="DoubleClick"/> from the owner-drawn input path.</summary>
  internal void RaiseMouseDoubleClick(MouseEventArgs e) {
    _pointer?.DoubleClickArgs?.Invoke(this, e);
    _pointer?.DoubleClick?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// Raised while the pointer moves over this control, wherever the control is realized — the
  /// peer's own hover channel, so this works for native widgets and owner-drawn surfaces alike.
  /// Subscribing before realization is fine: the peer is hooked as soon as it exists.
  /// </summary>
  internal event EventHandler<MouseEventArgs>? PointerMove {
    add {
      (_pointer ??= new()).Move += value;
      this.HookPeerPointer();
    }

    remove {
      if (_pointer is { } relay)
        relay.Move -= value;
    }
  }

  /// <summary>Raised when the pointer leaves this control — the counterpart of <see cref="PointerMove"/>.</summary>
  internal event EventHandler? PointerLeave {
    add {
      (_pointer ??= new()).Leave += value;
      this.HookPeerPointer();
    }

    remove {
      if (_pointer is { } relay)
        relay.Leave -= value;
    }
  }

  /// <summary>Subscribes to the peer's pointer events once, as soon as both a listener and a peer exist.</summary>
  private void HookPeerPointer() {
    if (_pointer is not { Hooked: false } relay || _peer is not { } peer)
      return;

    relay.Hooked = true;
    peer.PointerMove += this.OnPeerPointerMove;
    peer.PointerLeave += this.OnPeerPointerLeave;
  }

  private void OnPeerPointerMove(object? sender, MouseEventArgs e) {
    if (_pointer is not { } relay)
      return;

    if (!relay.Inside) {
      relay.Inside = true;
      relay.Enter?.Invoke(this, EventArgs.Empty);
    }

    relay.Move?.Invoke(this, e);
    this.TrackHover();
  }

  private void OnPeerPointerLeave(object? sender, EventArgs e) {
    if (_pointer is not { } relay)
      return;

    relay.Inside = false;
    this.EndHover();
    relay.Leave?.Invoke(this, e);
  }

  /// <summary>Creates the backend peer specific to this control kind (button, label, window …).</summary>
  private protected abstract IControlPeer CreatePeer(IPlatformBackend backend);

  /// <summary>The theme the ambient appearance defaults resolve against; the neutral fallback until realized.</summary>
  private ITheme AmbientTheme => _backend is { } backend ? this.ThemeFor(backend) : this.InheritedThemeOverride ?? Application.Theme ?? DefaultTheme.Instance;

  /// <summary>
  /// A theme for this control and everything inside it, in place of <see cref="Application.Theme"/> and
  /// the desktop's: owner-drawn controls paint with it and native widgets take its colours. Like
  /// <see cref="Font"/> it is ambient: children inherit it unless they set their own.
  /// <see langword="null"/> (the default) inherits from the parent, else follows the application.
  /// </summary>
  /// <remarks>
  /// A designer previews a form in light or dark this way while its own chrome follows another theme.
  /// Setting it repaints the subtree at once; <see cref="Application.ThemeChanged"/> is not raised.
  /// </remarks>
  public ITheme? ThemeOverride {
    get => _appearance?.Theme;
    set {
      if (ReferenceEquals(_appearance?.Theme, value))
        return;

      (_appearance ??= new()).Theme = value;
      this.PushTheme();
    }
  }

  /// <summary>The nearest <see cref="ThemeOverride"/> up the parent chain, or <see langword="null"/>.</summary>
  internal ITheme? InheritedThemeOverride {
    get {
      for (var c = this; c is not null; c = c.Parent)
        if (c._appearance?.Theme is { } theme)
          return theme;

      return null;
    }
  }

  /// <summary>The theme this control paints with on a backend: the inherited override, else the application's, else the backend's.</summary>
  internal ITheme ThemeFor(IPlatformBackend backend) => this.InheritedThemeOverride ?? Application.ThemeFor(backend);

  /// <summary>A realized control moved under a <see cref="ThemeOverride"/>: take its theme.</summary>
  internal void AdoptInheritedTheme() {
    if (_backend is not null && this.InheritedThemeOverride is not null)
      this.PushTheme();
  }

  /// <summary>Re-resolves the theme of this subtree after an override changed, then re-pushes the colours.</summary>
  private void PushTheme() {
    this.RefreshTheme();
    this.PushAmbientColors();
  }

  private void RefreshTheme() {
    this.OnInheritedThemeChanged();
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].RefreshTheme();
  }

  /// <summary>The theme this control inherits may have changed (<see cref="ThemeOverride"/> set here or above).</summary>
  private protected virtual void OnInheritedThemeChanged() { }

  /// <summary>The theme text color an unset <see cref="ForeColor"/> resolves to.</summary>
  private protected virtual Color FallbackForeColor => this.AmbientTheme.ControlText;

  /// <summary>The theme surface color an unset <see cref="BackColor"/> resolves to. Field-like
  /// controls (lists, grids) override with the theme's field background, like Windows Forms
  /// per-control default colors.</summary>
  private protected virtual Color FallbackBackColor => this.AmbientTheme.ControlBackground;

  /// <summary>Whether a native widget of this kind is an editor or a list, which an application theme
  /// colours as a field rather than as a caption or a surface.</summary>
  private protected virtual bool UsesFieldColors => false;

  /// <summary>
  /// The colour pair pushed into the peer: the ambient one, and — only on a native widget while an
  /// application theme is set, where the backend cannot dress the widget in it — the theme's colours in
  /// place of the unset halves. With the backend's own theme both halves stay empty when unset, so the
  /// widget keeps the system's look exactly.
  /// </summary>
  private (Color Fore, Color Back) GetPeerColors(IControlPeer peer) {
    var fore = this.GetAmbientForeColor();
    var back = this.GetAmbientBackColor();
    // While a control is being realized, only the peer tells: a button learns that it is native later.
    var theme = this.IsNativeWidget || peer is not ICanvasPeer ? this.InheritedThemeOverride ?? Application.Theme : null;
    if (peer.SetTheme(theme) || theme is null)
      return (fore, back);

    if (fore.IsEmpty)
      fore = theme.ControlText;

    if (back.IsEmpty)
      back = this.UsesFieldColors ? theme.FieldBackground : theme.ControlBackground;

    return (fore, back);
  }

  /// <summary>Re-pushes the colours of this control and its subtree, after the application theme changed.</summary>
  private protected void ReapplyThemeColors() => this.PushAmbientColors();

  /// <summary>The nearest explicitly set font up the parent chain, or <see langword="null"/>.</summary>
  private Font? GetAmbientFont() {
    for (var control = this; control is not null; control = control.Parent)
      if (control._appearance?.Font is { } font)
        return font;

    return null;
  }

  /// <summary>The nearest explicitly set text color up the parent chain, or <see cref="Color.Empty"/>.</summary>
  private Color GetAmbientForeColor() {
    for (var control = this; control is not null; control = control.Parent)
      if (control._appearance is { } state && !state.ForeColor.IsEmpty)
        return state.ForeColor;

    return Color.Empty;
  }

  /// <summary>The nearest explicitly set background color up the parent chain, or <see cref="Color.Empty"/>.</summary>
  /// <summary>The background colour assigned to this control itself, or <see cref="Color.Empty"/> when it inherits.</summary>
  internal Color ExplicitBackColor => _appearance?.BackColor ?? Color.Empty;

  /// <summary>The text colour assigned to this control itself, or <see cref="Color.Empty"/> when it inherits.</summary>
  internal Color ExplicitForeColor => _appearance?.ForeColor ?? Color.Empty;

  private Color GetAmbientBackColor() {
    for (var control = this; control is not null; control = control.Parent)
      if (control._appearance is { } state && !state.BackColor.IsEmpty)
        return state.BackColor;

    return Color.Empty;
  }

  /// <summary>The nearest explicitly set cursor up the parent chain, or <see langword="null"/>.</summary>
  private Cursor? GetAmbientCursor() {
    for (var control = this; control is not null; control = control.Parent) {
      if (control._appearance?.Cursor is { } cursor)
        return cursor;
      if (control.DefaultCursor is var kind && !ReferenceEquals(kind, Cursors.Default))
        return kind;
    }

    return null;
  }

  /// <summary>
  /// Forwards a font change to this control's peer and to every descendant that inherits it
  /// (children with their own font keep theirs, cutting off that subtree's inheritance).
  /// </summary>
  private void PushAmbientFont(Font font) {
    _peer?.SetFont(this.FindScaledHost() is { } host ? host.ScaleFont(font) : font);
    this.OnAppearanceChanged();
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      if (child._appearance?.Font is null)
        child.PushAmbientFont(font);
    }
  }

  /// <summary>
  /// Forwards a color change down the tree, re-resolving the ambient pair per control so a child
  /// with only one own color still combines it with the inherited other.
  /// </summary>
  private void PushAmbientColors() {
    if (_peer is { } peer) {
      var (fore, back) = this.GetPeerColors(peer);
      peer.SetColors(fore, back);
    }

    this.OnAppearanceChanged();
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].PushAmbientColors();
  }

  /// <summary>
  /// Pushes a cursor for a sub-region of this control's own surface, bypassing the ambient
  /// <see cref="Cursor"/> bookkeeping: <see cref="Cursor"/> itself keeps its value and nothing is
  /// forwarded to children, so a control that owns several hot zones — the splitter band inside a
  /// <see cref="SplitContainer"/> — can swap the shape as the pointer crosses them. Passing
  /// <see langword="null"/> restores the ambient cursor. Allocation-free, so it is safe to call
  /// from a mouse-move handler; callers are expected to filter out no-op transitions themselves.
  /// </summary>
  private protected void SetRegionCursor(Cursor? cursor) => _peer?.SetCursor(cursor ?? this.Cursor);

  /// <summary>
  /// Forwards a cursor change to this control's peer and to every descendant that inherits it.
  /// </summary>
  private void PushAmbientCursor(Cursor cursor) {
    _peer?.SetCursor(cursor);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      if (child._appearance?.Cursor is null)
        child.PushAmbientCursor(cursor);
    }
  }

  /// <summary>
  /// Hook for subclasses that render their own appearance: the effective font, colors or padding
  /// changed (on this control directly or inherited from an ancestor). Owner-drawn controls
  /// repaint here.
  /// </summary>
  private protected virtual void OnAppearanceChanged() { }

  /// <summary>Hook for subclasses to wire native events once the peer exists.</summary>
  private protected virtual void OnRealized(IControlPeer peer) { }

  /// <summary>Hook for subclasses to drop their typed peer references when the peer tree is torn down.</summary>
  private protected virtual void OnUnrealized() { }

  /// <summary>Hook for subclasses that lay out children whenever their own bounds change. The
  /// base schedules a layout pass, so plain containers reflow their Anchor/Dock children.</summary>
  private protected virtual void OnBoundsChanged() => this.PerformLayout(this, nameof(this.Bounds));

  /// <summary>Called before <paramref name="child"/> joins <see cref="Controls"/>: a container that cannot take
  /// it throws here, while nothing has changed yet.</summary>
  private protected virtual void OnChildAdding(Control child) { }

  /// <summary>
  /// Hook for layout containers: a child joined <see cref="Controls"/>. The base lays out only when
  /// the new child <see cref="Dock"/>s — a docked child claims edge space and shifts its siblings, so
  /// the whole container must re-flow. An absolutely-placed or merely anchored child sits at its own
  /// bounds and moves nobody, so no layout is due; skipping it keeps building a form of N children
  /// linear instead of the quadratic a full pass per add would cost. Anchoring still applies on the
  /// next resize, and a scrolling panel re-derives its content extent on the next paint.
  /// </summary>
  private protected virtual void OnChildAdded(Control child) {
    if (child.Dock != DockStyle.None)
      this.PerformLayout(child, nameof(this.Parent));
  }

  /// <summary>Hook for layout containers: a child left <see cref="Controls"/>. The base
  /// schedules a layout pass so the remaining docked children reclaim its edge.</summary>
  private protected virtual void OnChildRemoved(Control child) => this.PerformLayout(child, nameof(this.Parent));

  /// <summary>
  /// Hook for layout containers: a child's <see cref="Bounds"/> or <see cref="Margin"/> changed —
  /// including by the container's own layout pass; <see cref="PerformLayout()"/> swallows that
  /// re-entry, so overrides that call it (the base does) need no guard of their own.
  /// </summary>
  private protected virtual void OnChildLayoutChanged(Control child) => this.PerformLayout(child, nameof(this.Bounds));

  /// <summary>A docked child releases or reclaims its edge when its own visibility changes.</summary>
  private protected virtual void OnChildVisibilityChanged(Control child) {
    if (child.Dock != DockStyle.None)
      this.PerformLayout(child, nameof(this.Visible));
  }

  /// <summary>
  /// Suspends the layout engine on this container until a matching <see cref="ResumeLayout()"/>,
  /// so bulk changes (adding many children, resizing several of them) coalesce into one pass.
  /// Calls nest; each needs its own resume.
  /// </summary>
  public void SuspendLayout() {
    if (_layoutSuspend < byte.MaxValue)
      ++_layoutSuspend;
  }

  /// <summary>Resumes the layout engine and runs the pass the suspension held back, if any.</summary>
  public void ResumeLayout() => this.ResumeLayout(performLayout: true);

  /// <summary>
  /// Resumes the layout engine after a <see cref="SuspendLayout"/>. With
  /// <paramref name="performLayout"/> the held-back pass runs now; without it the request is
  /// dropped and the children keep their current bounds until the next layout trigger or an
  /// explicit <see cref="PerformLayout()"/>.
  /// </summary>
  public void ResumeLayout(bool performLayout) {
    if (_layoutSuspend > 0)
      --_layoutSuspend;

    if (_layoutSuspend > 0)
      return;

    var pending = (_state & State.LayoutPending) != 0;
    _state &= ~State.LayoutPending;
    if (performLayout && pending)
      this.PerformLayout();
  }

  /// <summary>
  /// Runs this container's layout pass — the Anchor/Dock engine, or the specialized layout of a
  /// flow, table, tab or splitter container. Deferred while suspended, swallowed while a pass is
  /// already running (the bounds writes of a pass re-enter here through the child hooks).
  /// </summary>
  public void PerformLayout() => this.PerformLayout(null, null);

  /// <summary>
  /// Runs the layout pass as <see cref="PerformLayout()"/> does, naming its cause: the control that
  /// changed and the property that changed, handed to <see cref="Layout"/> handlers in the
  /// <see cref="LayoutEventArgs"/>. The cause of a pass deferred by <see cref="SuspendLayout"/> is not
  /// kept; the resumed pass reports none.
  /// </summary>
  /// <param name="affectedControl">The control whose change asks for the pass, or <see langword="null"/>.</param>
  /// <param name="affectedProperty">The name of the property that changed, or <see langword="null"/>.</param>
  public void PerformLayout(Control? affectedControl, string? affectedProperty) {
    if (_layoutSuspend > 0) {
      _state |= State.LayoutPending;
      return;
    }

    if ((_state & State.LayoutInProgress) != 0)
      return;

    _state |= State.LayoutInProgress;
    try {
      // Windows Forms raises Layout ahead of its layout engine, so a handler can still move children
      // the pass then arranges.
      LayoutEventArgs? args = null;
      if (this.GetHandler(_layoutEvent) is EventHandler<LayoutEventArgs> handler)
        handler(this, args = new LayoutEventArgs(affectedControl, affectedProperty));

      // The built-in engine runs the container's own pass directly; a subclass's engine gets the arguments.
      var engine = this.LayoutEngine;
      if (ReferenceEquals(engine, BuiltInLayoutEngine.Instance))
        this.OnLayout();
      else if (engine.Layout(this, args ?? new LayoutEventArgs(affectedControl, affectedProperty)) && this.Parent is { } parent)
        parent.PerformLayout(this, nameof(this.PreferredSize));
    } finally {
      _state &= ~State.LayoutInProgress;
    }

    // An auto-sized container's preferred size follows its children, so a pass that did not start
    // from its own bounds moving asks for the auto-size pass of its container (Windows Forms'
    // DefaultLayout returns AutoSize for exactly this). A pass caused by its own bounds is the
    // result of that pass, or already reported to the container by the bounds setter.
    if ((_state & State.AutoSize) != 0 && !(ReferenceEquals(affectedControl, this) && affectedProperty == nameof(this.Bounds)))
      this.RequestAutoSize(nameof(this.PreferredSize));
  }

  /// <summary>
  /// The size the control would like to be when offered <paramref name="proposedSize"/>, as in
  /// Windows Forms. A zero component proposes no limit on that axis. The proposal is first fitted
  /// into <see cref="MaximumSize"/>/<see cref="MinimumSize"/>, the answer of
  /// <see cref="GetPreferredSizeCore"/> is fitted again, so the result always respects both limits.
  /// The base answers the current <see cref="Size"/>; controls that size themselves measure their
  /// content (an auto-sized <see cref="Label"/> or <see cref="Button"/> its caption, a
  /// <see cref="Panel"/> its children plus its padding).
  /// </summary>
  public virtual Size GetPreferredSize(Size proposedSize)
      => this.ApplySizeConstraints(this.GetPreferredSizeCore(this.ConstrainProposedSize(proposedSize)));

  /// <summary>
  /// The preferred size before the limits are applied — the Windows Forms
  /// <c>GetPreferredSizeCore</c>. <paramref name="proposedSize"/> is already fitted into the limits;
  /// a zero component still means no limit. The base answers the current <see cref="Size"/>.
  /// </summary>
  private protected virtual Size GetPreferredSizeCore(Size proposedSize) => this.Size;

  /// <summary><see cref="GetPreferredSize"/> with no limit proposed on either axis.</summary>
  [DesignerBrowsable(false)]
  public Size PreferredSize => this.GetPreferredSize(Size.Empty);

  /// <summary>Fits a proposal into the limits: a bounded axis never proposes more than
  /// <see cref="MaximumSize"/> (an unlimited one becomes it), a limited one never less than
  /// <see cref="MinimumSize"/>.</summary>
  private Size ConstrainProposedSize(Size proposed) {
    if (_appearance is not { } state || (state.MaximumSize.IsEmpty && state.MinimumSize.IsEmpty))
      return proposed;

    return new(Constrain(proposed.Width, state.MinimumSize.Width, state.MaximumSize.Width),
        Constrain(proposed.Height, state.MinimumSize.Height, state.MaximumSize.Height));

    static int Constrain(int value, int minimum, int maximum) {
      if (maximum > 0)
        value = value <= 0 ? maximum : Math.Min(value, maximum);

      return value > 0 ? Math.Max(value, minimum) : value;
    }
  }

  /// <summary>
  /// Whether the control resizes itself to its preferred size, as in Windows Forms. Off by default.
  /// The container the control sits in applies it in its layout pass — growing an anchored control
  /// towards the edges it is not anchored to, or giving a docked one its preferred height or width —
  /// and a <see cref="Form"/> does it for itself; an unparented control waits for its container. How far it follows its
  /// content is <see cref="GetAutoSizeMode"/>: <see cref="AutoSizeMode.GrowOnly"/> (the default) never
  /// shrinks, <see cref="AutoSizeMode.GrowAndShrink"/> fits exactly. <see cref="MinimumSize"/> and
  /// <see cref="MaximumSize"/> bound the result. The base hides it from the designer, as Windows
  /// Forms does; the controls that size themselves offer it again. Kept in a flag bit, so it costs no
  /// field.
  /// </summary>
  [DesignerBrowsable(false)]
  public virtual bool AutoSize {
    get => (_state & State.AutoSize) != 0;
    set {
      if (this.AutoSize == value)
        return;

      _state = value ? _state | State.AutoSize : _state & ~State.AutoSize;
      this.OnAutoSizeSwitched();
      this.OnAutoSizeChanged(EventArgs.Empty);
    }
  }

  /// <summary>Hook: <see cref="AutoSize"/> was just switched, before <see cref="AutoSizeChanged"/> is
  /// raised. The base asks for the auto-size pass.</summary>
  private protected virtual void OnAutoSizeSwitched() => this.RequestAutoSize(nameof(this.AutoSize));

  /// <summary>Raised after <see cref="AutoSize"/> changed.</summary>
  [DesignerBrowsable(false)]
  public event EventHandler? AutoSizeChanged {
    add => this.AddHandler(_autoSizeChangedEvent, value);
    remove => this.RemoveHandler(_autoSizeChangedEvent, value);
  }

  /// <summary>Raises <see cref="AutoSizeChanged"/>.</summary>
  protected virtual void OnAutoSizeChanged(EventArgs e) => this.RaiseEvent(_autoSizeChangedEvent, e);

  /// <summary>How an auto-sized control follows its content; <see cref="AutoSizeMode.GrowOnly"/>
  /// unless <see cref="SetAutoSizeMode"/> chose otherwise — the Windows Forms protected pair the
  /// public <c>AutoSizeMode</c> properties are built on.</summary>
  protected AutoSizeMode GetAutoSizeMode() => (_state & State.GrowAndShrink) != 0 ? AutoSizeMode.GrowAndShrink : AutoSizeMode.GrowOnly;

  /// <summary>Chooses how an auto-sized control follows its content. Stores the mode only; the
  /// public <c>AutoSizeMode</c> properties also ask for a layout pass.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined value.</exception>
  protected void SetAutoSizeMode(AutoSizeMode mode) {
    if (mode is not (AutoSizeMode.GrowAndShrink or AutoSizeMode.GrowOnly))
      throw new ArgumentOutOfRangeException(nameof(mode), mode, "Not an AutoSizeMode value.");

    _state = mode == AutoSizeMode.GrowAndShrink ? _state | State.GrowAndShrink : _state & ~State.GrowAndShrink;
  }

  /// <summary>The shared setter of the public <c>AutoSizeMode</c> properties: stores the mode and,
  /// when it changed, lets an auto-sized control re-fit.</summary>
  private protected void SetAutoSizeModeAndRelayout(AutoSizeMode mode) {
    if (this.GetAutoSizeMode() == mode)
      return;

    this.SetAutoSizeMode(mode);
    this.RequestAutoSize(nameof(this.AutoSize));
  }

  /// <summary>
  /// Whether the control applies <see cref="AutoSize"/> itself rather than through its container's
  /// pass — a <see cref="Label"/>, which measures and resizes on every change of its own (the
  /// Windows Forms "self auto-sizing" controls). The container's pass leaves such a child alone.
  /// </summary>
  internal virtual bool SizesItself => false;

  /// <summary>
  /// Asks for the auto-size pass after something the preferred size depends on changed (the text,
  /// the font, the image, a child): the container runs its layout, which re-fits this control; an
  /// unparented <see cref="Form"/> re-fits itself. A no-op unless <see cref="AutoSize"/> is on.
  /// </summary>
  private protected void RequestAutoSize(string property) {
    if ((_state & State.AutoSize) == 0 || this.SizesItself)
      return;

    // An unparented control waits for the container that will size it, as in Windows Forms; only a
    // top-level form sizes itself.
    if (this.Parent is { } parent)
      parent.PerformLayout(this, property);
    else if (this is Form)
      this.Size = this.AutoSizedSize(this.Size, Size.Empty);
  }

  /// <summary>The size auto-sizing gives a control that has <paramref name="current"/>, offered
  /// <paramref name="proposed"/>: the preferred size exactly under
  /// <see cref="AutoSizeMode.GrowAndShrink"/>; under <see cref="AutoSizeMode.GrowOnly"/> the larger of
  /// the two on each axis, and the current size untouched when nothing has to grow.</summary>
  private Size AutoSizedSize(Size current, Size proposed) {
    var preferred = this.GetPreferredSize(proposed);
    if (this.GetAutoSizeMode() == AutoSizeMode.GrowAndShrink)
      return preferred;

    return current.Width < preferred.Width || current.Height < preferred.Height
        ? new(Math.Max(current.Width, preferred.Width), Math.Max(current.Height, preferred.Height))
        : current;
  }

  /// <summary>The size a layout container that places <paramref name="child"/> itself (a flow or a
  /// table) gives it when the child is auto-sized and has <paramref name="current"/>, offered no limit.</summary>
  private protected static Size AutoSizedSizeOf(Control child, Size current) => child.AutoSizedSize(current, Size.Empty);

  /// <summary>As <see cref="AutoSizedSizeOf(Control, Size)"/>, offered <paramref name="proposed"/> (0 for no limit).</summary>
  private protected static Size AutoSizedSizeOf(Control child, Size current, Size proposed) => child.AutoSizedSize(current, proposed);

  /// <summary>Whether the container's pass auto-sizes <paramref name="child"/>.</summary>
  internal static bool IsAutoSizedByParent(Control child) => (child._state & State.AutoSize) != 0 && !child.SizesItself;

  /// <summary>
  /// How much larger the control is than its <see cref="DisplayRectangle"/> — the padding, plus any
  /// frame or caption a container draws around its content — whatever the control's current size:
  /// what a container's preferred size adds to its children's extent (the Windows Forms
  /// <c>SizeFromClientSize(Size.Empty) + Padding.Size</c>).
  /// </summary>
  private protected virtual Size ChromeSize => new(this.Padding.Horizontal, this.Padding.Vertical);

  /// <summary>
  /// The preferred size of a container laid out by the anchor/dock engine — the Windows Forms
  /// <c>DefaultLayout</c> measure: docked children add their height (Top, Bottom) or width (Left,
  /// Right), an auto-sized Fill child its preferred size; an anchored child needs its far edge plus its
  /// <see cref="Margin"/> on each axis it is not stretched along (a child anchored Right or Bottom keeps
  /// its distance to that edge). Measured from the <see cref="DisplayRectangle"/>, then the chrome
  /// around it — padding, border, caption — is added back.
  /// </summary>
  private protected Size MeasureChildren() {
    var display = this.DisplayRectangle;
    var chrome = this.ChromeSize;
    if (_controls is not { Count: > 0 } children)
      return chrome;

    var docked = Size.Empty;
    var anchored = Size.Empty;
    for (var i = children.Count - 1; i >= 0; --i) {
      var child = children[i];
      if (!child.IsVisibleLocal || child.IsLayoutExempt)
        continue;

      var bounds = child.Bounds;
      var autoSized = IsAutoSizedByParent(child);
      switch (child.Dock) {
        case DockStyle.Top:
        case DockStyle.Bottom:
          docked.Height += autoSized ? child.GetPreferredSize(Size.Empty).Height : bounds.Height;
          continue;
        case DockStyle.Left:
        case DockStyle.Right:
          docked.Width += autoSized ? child.GetPreferredSize(Size.Empty).Width : bounds.Width;
          continue;
        case DockStyle.Fill:
          if (autoSized)
            docked += child.GetPreferredSize(Size.Empty);
          continue;
        case DockStyle.None:
        default:
          break;
      }

      var anchor = child.Anchor;
      var margin = child.Margin;
      if ((anchor & AnchorStyles.Right) != 0)
        anchored.Width = Math.Max(anchored.Width, display.Width);
      else if ((anchor & AnchorStyles.Left) != 0)
        anchored.Width = Math.Max(anchored.Width, bounds.Right + margin.Right - display.X);

      if ((anchor & AnchorStyles.Bottom) != 0)
        anchored.Height = Math.Max(anchored.Height, display.Height);
      else
        anchored.Height = Math.Max(anchored.Height, bounds.Bottom + margin.Bottom - this.MeasuredFrom(display));
    }

    return new(Math.Max(docked.Width, anchored.Width) + chrome.Width, Math.Max(docked.Height, anchored.Height) + chrome.Height);
  }

  /// <summary>Where <see cref="MeasureChildren"/> counts the undocked children's height from: the top of <paramref name="display"/>.</summary>
  private protected virtual int MeasuredFrom(Rectangle display) => display.Y;

  /// <summary>
  /// Whether the control's height follows the width it is given — an auto-sized label that word-wraps.
  /// The layout engine then asks <see cref="GetPreferredSize"/> for the height at the width a Top or
  /// Bottom dock, or a Left+Right anchor, gives it, in the same pass, so nothing re-enters the layout.
  /// </summary>
  internal virtual bool HeightFollowsWidth => false;

  /// <summary>The height <paramref name="child"/> takes at <paramref name="width"/>: its preferred
  /// height when it follows the width or is auto-sized by this pass, else <paramref name="height"/>,
  /// the one it has.</summary>
  private static int HeightAt(Control child, int width, int height)
      => child.HeightFollowsWidth || IsAutoSizedByParent(child) ? child.GetPreferredSize(new(Math.Max(1, width), 0)).Height : height;

  /// <summary>The width a Left or Right docked <paramref name="child"/> takes: its preferred width at
  /// <paramref name="height"/> when this pass auto-sizes it, else <paramref name="width"/>.</summary>
  private static int WidthAt(Control child, int height, int width)
      => IsAutoSizedByParent(child) ? child.GetPreferredSize(new(0, Math.Max(1, height))).Width : width;

  /// <summary>
  /// The engine that arranges this control's children, as in Windows Forms. Every NativeForms container reports its
  /// built-in engine (dock and anchor, or the flow, the grid … of the container); override it to arrange the children
  /// yourself — <see cref="PerformLayout()"/> then calls <see cref="NativeForms.LayoutEngine.Layout"/> on it, and a
  /// <see langword="true"/> result lays the parent out again.
  /// </summary>
  [DesignerBrowsable(false)]
  public virtual LayoutEngine LayoutEngine => BuiltInLayoutEngine.Instance;

  /// <summary>
  /// Called as the control joins a container, before the container lays out: hands the control to the container's
  /// <see cref="LayoutEngine"/> (<see cref="NativeForms.LayoutEngine.InitLayout"/>) with all of its bounds given.
  /// </summary>
  protected virtual void InitLayout() {
    if (this.Parent is { } parent && parent.LayoutEngine is var engine && !ReferenceEquals(engine, BuiltInLayoutEngine.Instance))
      engine.InitLayout(this, BoundsSpecified.All);
  }

  /// <summary>The container's own pass, as the built-in engine runs it.</summary>
  internal void RunBuiltInLayout() => this.OnLayout();

  /// <summary>
  /// The layout pass. The base is the Windows Forms default engine: docked children claim edges
  /// of the <see cref="DisplayRectangle"/> in <em>reverse</em> <see cref="Controls"/> order — the
  /// last-added child docks first, so designer-style <c>Add(fill); Add(toolbar); Add(menu)</c>
  /// stacks the menu topmost, exactly like Windows Forms — with <see cref="DockStyle.Fill"/>
  /// children taking the final remainder (at their turn with <see cref="ContainerChildOrder.WindowsForms"/>). Then every undocked child repositions per its
  /// <see cref="Anchor"/> against how each display-rectangle edge moved since the previous pass —
  /// anchored edges hold their distance, opposing anchors stretch, unanchored axes drift by half.
  /// The engine keeps one rectangle per container (the display rectangle it last laid out) and
  /// derives every child's anchor distance from its current bounds, instead of the per-child
  /// offset cache Windows Forms carries; the standard flows behave identically. Containers that
  /// own their children's bounds (flow, table, tabs, splitter) override this wholesale and
  /// thereby ignore Anchor/Dock, exactly like their WinForms counterparts.
  /// </summary>
  private protected virtual void OnLayout() {
    var display = this.DisplayRectangle;
    var previous = _layoutBounds;
    // A container that still has only its default size has not been sized yet: a designer file adds
    // the children first and sets the container's size after, and that first size must not read as
    // an edge that moved. The same holds inside such a container (a tab page a default-sized tab
    // control sized). The baseline starts with the first real size (or the realization).
    if (previous != default || this.HasLayoutSize)
      _layoutBounds = display;
    if (_controls is not { Count: > 0 } children)
      return;

    var count = children.Count;
    var remaining = display;
    var fills = false;
    for (var i = count - 1; i >= 0; --i) {
      var child = children[i];
      // A hidden dock gives up its edge. A hidden ancestor (e.g. another tab)
      // must still lay out its children ready for when it comes into view.
      if (!child.IsVisibleLocal)
        continue;

      var size = child.Bounds.Size;
      switch (child.Dock) {
        case DockStyle.Top:
          size.Height = HeightAt(child, remaining.Width, size.Height);
          child.Bounds = new(remaining.X, remaining.Y, remaining.Width, size.Height);
          remaining.Y += size.Height;
          remaining.Height = Math.Max(0, remaining.Height - size.Height);
          break;
        case DockStyle.Bottom:
          size.Height = HeightAt(child, remaining.Width, size.Height);
          child.Bounds = new(remaining.X, remaining.Bottom - size.Height, remaining.Width, size.Height);
          remaining.Height = Math.Max(0, remaining.Height - size.Height);
          break;
        case DockStyle.Left:
          size.Width = WidthAt(child, remaining.Height, size.Width);
          child.Bounds = new(remaining.X, remaining.Y, size.Width, remaining.Height);
          remaining.X += size.Width;
          remaining.Width = Math.Max(0, remaining.Width - size.Width);
          break;
        case DockStyle.Right:
          size.Width = WidthAt(child, remaining.Height, size.Width);
          child.Bounds = new(remaining.Right - size.Width, remaining.Y, size.Width, remaining.Height);
          remaining.Width = Math.Max(0, remaining.Width - size.Width);
          break;
        case DockStyle.Fill when this.FirstChildOnTop:
          child.Bounds = remaining; // as in Windows Forms, at its turn: the children docked after it lie over it
          break;
        case DockStyle.Fill:
          fills = true;
          break;
        case DockStyle.None:
        default:
          break;
      }
    }

    if (fills)
      for (var i = 0; i < count; ++i) {
        var child = children[i];
        if (child.Dock == DockStyle.Fill && child.IsVisibleLocal)
          child.Bounds = remaining;
      }

    // Per-edge deltas, so an inset shift (padding, a group box growing its caption) moves only
    // the children anchored to the edge that actually moved.
    var deltaLeft = display.X - previous.X;
    var deltaRight = display.Right - previous.Right;
    var deltaTop = display.Y - previous.Y;
    var deltaBottom = display.Bottom - previous.Bottom;
    if (previous != default && (deltaLeft != 0 || deltaRight != 0 || deltaTop != 0 || deltaBottom != 0))
      this.LayoutAnchoredChildren(children, deltaLeft, deltaTop, deltaRight, deltaBottom);

    LayoutAutoSizedChildren(children);
  }

  /// <summary>Moves and stretches every undocked child by how each display-rectangle edge moved.</summary>
  private void LayoutAnchoredChildren(ControlCollection children, int deltaLeft, int deltaTop, int deltaRight, int deltaBottom) {
    var count = children.Count;
    for (var i = 0; i < count; ++i) {
      var child = children[i];
      if (child.Dock != DockStyle.None || child.IsLayoutExempt)
        continue;

      var anchor = child.Anchor;
      var bounds = child.Bounds;
      var x = bounds.X;
      var width = bounds.Width;
      if ((anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right)) {
        x += deltaLeft;
        width = Math.Max(0, width + deltaRight - deltaLeft);
      } else if ((anchor & AnchorStyles.Right) != 0)
        x += deltaRight;
      else if ((anchor & AnchorStyles.Left) != 0)
        x += deltaLeft;
      else
        x += (deltaLeft + deltaRight) / 2;

      var y = bounds.Y;
      var height = bounds.Height;
      if ((anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == (AnchorStyles.Top | AnchorStyles.Bottom)) {
        y += deltaTop;
        height = Math.Max(0, height + deltaBottom - deltaTop);
      } else if ((anchor & AnchorStyles.Bottom) != 0)
        y += deltaBottom;
      else if ((anchor & AnchorStyles.Top) != 0)
        y += deltaTop;
      else
        y += (deltaTop + deltaBottom) / 2;

      // A wrapping auto-sized child stretched sideways takes the height its new width needs.
      if (width != bounds.Width && (anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right)
          && (anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) != (AnchorStyles.Top | AnchorStyles.Bottom))
        height = HeightAt(child, width, height);

      child.Bounds = new(x, y, width, height);
    }
  }

  /// <summary>
  /// Whether this control has the size it is laid out at: it is realized, or neither it nor a
  /// container around it still has only its non-empty <see cref="DefaultSize"/> without having been
  /// given a size (<see cref="_layoutBounds"/> records that).
  /// </summary>
  private bool HasLayoutSize {
    get {
      for (var control = this; control is not null; control = control.Parent) {
        if (control._peer is not null)
          return true;

        if (control._layoutBounds == default && control._bounds.Size == control.DefaultSize && !control._bounds.Size.IsEmpty)
          return false;
      }

      return true;
    }
  }

  /// <summary>Routes <see cref="ControlCollection.Add"/> to the <see cref="OnChildAdding"/> hook.</summary>
  internal void NotifyChildAdding(Control child) => this.OnChildAdding(child);

  /// <summary>
  /// Gives every undocked auto-sized child its preferred size — the Windows Forms
  /// <c>LayoutAutoSizedControls</c>. An axis the child is stretched along (anchored to both edges)
  /// proposes its current extent, the other proposes no limit. The child grows towards the edges it
  /// is not anchored to: one anchored Right but not Left grows leftwards, one anchored Bottom but not
  /// Top upwards. Runs last, after docking and anchoring, so the size it sets is final for the pass.
  /// </summary>
  private static void LayoutAutoSizedChildren(ControlCollection children) {
    for (var i = children.Count - 1; i >= 0; --i) {
      var child = children[i];
      if (child.Dock != DockStyle.None || !IsAutoSizedByParent(child) || child.IsLayoutExempt || !child.IsVisibleLocal)
        continue;

      var bounds = child.Bounds;
      var anchor = child.Anchor;
      var proposed = new Size(
          (anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right) ? bounds.Width : 0,
          (anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == (AnchorStyles.Top | AnchorStyles.Bottom) ? bounds.Height : 0);
      var size = child.AutoSizedSize(bounds.Size, proposed);
      if (size == bounds.Size)
        continue;

      var x = (anchor & (AnchorStyles.Left | AnchorStyles.Right)) == AnchorStyles.Right ? bounds.Right - size.Width : bounds.X;
      var y = (anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == AnchorStyles.Bottom ? bounds.Bottom - size.Height : bounds.Y;
      child.Bounds = new(x, y, size.Width, size.Height);
    }
  }

  /// <summary>Routes <see cref="ControlCollection.Add"/> to the <see cref="OnChildAdded"/> hook.</summary>
  internal void NotifyChildAdded(Control child) {
    child.InitLayout();
    this.OnChildAdded(child);
    if (TableLayoutPanel.HasAnySharedSizeGroups)
      TableLayoutPanel.OnHierarchyChanged(this, child);
  }

  /// <summary>Routes <see cref="ControlCollection.Remove"/> to the <see cref="OnChildRemoved"/> hook.</summary>
  internal void NotifyChildRemoved(Control child) {
    this.OnChildRemoved(child);
    if (TableLayoutPanel.HasAnySharedSizeGroups)
      TableLayoutPanel.OnHierarchyChanged(this, child);
  }

  /// <summary>Whether this control's layout pass is running — a scrolling container then defers its
  /// scroll refresh to the end of the pass instead of re-deriving the extent once per moved child.</summary>
  internal bool IsLayingOut => (_state & State.LayoutInProgress) != 0;

  /// <summary>The auto-scroll engine of a scrolling container (<see cref="Panel"/>, <see cref="Form"/>),
  /// or <see langword="null"/> while it has none.</summary>
  internal virtual ScrollState? Scroller => null;

  /// <summary>The <see cref="AutoScrollOffset"/> values, kept off the controls that never set one.</summary>
  private static readonly AttachedProperty<Point> _autoScrollOffset = new();

  /// <summary>
  /// Where this control sits once a scrolling container brings it into view
  /// (<see cref="Panel.ScrollControlIntoView"/>, or a focus move onto it): added to the position the
  /// container would scroll to. Windows Forms' <c>Control.AutoScrollOffset</c>.
  /// </summary>
  [DesignerBrowsable(false)]
  public virtual Point AutoScrollOffset {
    get => _autoScrollOffset.Get(this);
    set {
      if (value == this.AutoScrollOffset)
        return;

      if (value.IsEmpty)
        _autoScrollOffset.Clear(this);
      else
        _autoScrollOffset.Set(this, value);
    }
  }

  /// <summary>Whether this container realizes its children itself inside <see cref="OnChildrenRealized"/>.</summary>
  private protected virtual bool RealizesChildrenItself => false;

  /// <summary>Hook for containers with <see cref="RealizesChildrenItself"/>: a child was added while realized.</summary>
  private protected virtual void OnAddedChildRealized(Control child) { }

  /// <summary>Hook for containers with <see cref="RealizesChildrenItself"/>: a child is being unrealized.</summary>
  private protected virtual void OnChildPeerUnrealizing(Control child) { }

  /// <summary>Hook for owner-drawn controls virtually hosted by a <see cref="Viewbox"/> without an OS peer.</summary>
  private protected virtual void OnVirtualBackendAttached(IPlatformBackend backend) { }

  /// <summary>Hook for owner-drawn controls detaching from virtual <see cref="Viewbox"/> hosting.</summary>
  private protected virtual void OnVirtualBackendDetached() { }

  /// <summary>The nearest enclosing <see cref="Viewbox"/>, or <see langword="null"/> when not inside one.</summary>
  internal Viewbox? FindScaledHost() {
    for (var control = this.Parent; control is not null; control = control.Parent)
      if (control is Viewbox viewbox)
        return viewbox;

    return null;
  }

  /// <summary>Attaches <paramref name="backend"/> without creating a native peer, for children painted scaled by a <see cref="Viewbox"/>.</summary>
  internal void AttachVirtualBackend(IPlatformBackend backend) {
    _backend = backend;
    this.OnVirtualBackendAttached(backend);
    if ((_state & State.Created) == 0) {
      _state |= State.Created;
      this.OnCreateControl();
    }

    this.RequestAutoSize(nameof(this.Peer));
  }

  /// <summary>Detaches the virtual backend previously attached by <see cref="AttachVirtualBackend"/>.</summary>
  internal void DetachVirtualBackend() {
    if (_peer is not null || _backend is null)
      return;

    AnimationClock.Instance.Unregister(this);
    _backend = null;
    this.OnVirtualBackendDetached();
  }

  /// <summary>Hook for containers with peers outside <see cref="Controls"/> (a form's scroll bars):
  /// the children have just been realized into <paramref name="container"/>.</summary>
  private protected virtual void OnChildrenRealized(IContainerPeer container, IPlatformBackend backend) { }

  /// <summary>Hook for containers with peers outside <see cref="Controls"/>: the children's peers have
  /// just been disposed, and this control's own peer is next.</summary>
  private protected virtual void OnChildrenUnrealized() { }

  /// <summary>
  /// Maps a child's logical <see cref="Bounds"/> to the rectangle its peer occupies inside this
  /// container. The default is the identity; scrolling containers trim the result to their viewport
  /// so a native child never covers their bars.
  /// </summary>
  private protected virtual Rectangle GetChildPeerBounds(Control child) => child.Bounds;

  /// <summary>
  /// A turn of the wheel arrived from a control inside this one that has no use for it, as an unhandled
  /// <c>WM_MOUSEWHEEL</c> climbs the windows in Windows Forms: this control's <see cref="MouseWheel"/> handlers see
  /// it, then the container around it, until one takes it.
  /// </summary>
  internal virtual void ReceiveWheel(MouseEventArgs e) {
    if (this.Enabled) {
      var args = new HandledMouseEventArgs(e, e.X);
      this.RaiseMouseWheel(args);
      if (args.Handled)
        return;
    }

    this.PassWheelOn(e);
  }

  /// <summary>Hands a turn of the wheel to the container, at the same point in its client area.</summary>
  private protected void PassWheelOn(MouseEventArgs e) {
    if (this.Parent is not { } parent)
      return;

    var at = parent.GetChildPeerBounds(this).Location;
    parent.ReceiveWheel(new(MouseButtons.None, e.X + at.X, e.Y + at.Y, e.Delta, e.Modifiers));
  }

  /// <summary>
  /// Moves every child by a scroll step, as Windows Forms does: a scrolled child's <see cref="Bounds"/> are where it
  /// sits in the client area. The layout baseline moves along, so no pass reads the step as an edge that moved, and
  /// no layout runs. The caller places the peers and then raises
  /// <see cref="LocationChanged"/> through <see cref="RaiseChildrenMoved"/>.
  /// </summary>
  internal void MoveChildrenWithContent(int deltaX, int deltaY) {
    if (_layoutBounds != default)
      _layoutBounds.Offset(deltaX, deltaY);

    if (_controls is { } children)
      for (var i = 0; i < children.Count; ++i)
        children[i]._bounds.Offset(deltaX, deltaY);
  }

  /// <summary>Raises <see cref="LocationChanged"/> for every child after <see cref="MoveChildrenWithContent"/>, once their peers are in place.</summary>
  internal void RaiseChildrenMoved() {
    if (_controls is { } children)
      for (var i = 0; i < children.Count; ++i)
        children[i].OnLocationChanged(EventArgs.Empty);
  }

  /// <summary>
  /// Whether a child's peer should currently be shown. The default honors the child's own local
  /// <see cref="Visible"/> flag (native nesting hides children with a hidden ancestor already);
  /// containers that hide their content wholesale (a collapsed expander) veto it without
  /// clobbering the child's logical visibility.
  /// </summary>
  private protected virtual bool GetChildPeerVisible(Control child) => child._visible;

  /// <summary>
  /// Adopts bounds the native peer reports (a user resize or move) without echoing them back into
  /// the widget — the write-back half of the two-way sync, guarded by value comparison exactly
  /// like the <see cref="TextBox"/> text sync.
  /// </summary>
  internal void SetBoundsFromPeer(Rectangle bounds) {
    if (_bounds == bounds)
      return;

    var resized = _bounds.Size != bounds.Size;
    var moved = _bounds.Location != bounds.Location;
    _bounds = bounds;
    this.OnBoundsChanged();
    if (moved)
      this.OnLocationChanged(EventArgs.Empty);
    if (resized)
      this.RaiseSizeEvents();
  }

  /// <summary>Re-applies this control's effective bounds to its peer through the parent's mapping.</summary>
  internal void PushPeerBounds() {
    if (_peer is null)
      return;

    if (this.Parent is not { } parent) {
      _peer.SetBounds(this.Bounds);
      return;
    }

    if (this.FindScaledHost() is { } host) {
      _peer.SetBounds(host.MapDescendantPeerBounds(this));
      return;
    }

    var bounds = parent.GetChildPeerBounds(this);

    // A mirrored container (right to left, with RightToLeftLayout on up the chain) mirrors where its
    // children physically sit: the logical Bounds stay as set (so app code reads the same coordinates
    // either way), only the peer placement flips across the container's client width — the way a
    // Windows Forms form with RightToLeftLayout mirrors its client area.
    if (parent.IsMirrored)
      bounds = parent.MirrorChildHorizontally(bounds);

    _peer.SetBounds(bounds);
  }

  /// <summary>Re-applies this control's local visibility to its peer through the parent's veto.</summary>
  internal void PushPeerVisible()
      => _peer?.SetVisible(this.IsVisibleInParent);

  /// <summary>
  /// Re-applies visibility to this control's peer and, depth-first, to every descendant's — each
  /// through its own parent's veto.
  ///
  /// Pushing only the direct children is not enough: a veto is asked per level
  /// (<see cref="GetChildPeerVisible"/>), so a grandchild inside a collapsed
  /// <see cref="Expander"/> — or inside a collapsed <see cref="SplitContainer"/> panel — has an
  /// answer of its own that nothing else recomputes. The native backends hide a widget subtree
  /// along with its parent and so happen to paper over a missed descendant; that is exactly why
  /// the whole subtree has to be re-pushed here rather than relying on it.
  /// </summary>
  internal void PushPeerVisibleTree() {
    this.PushPeerVisibleSubtree();

    // A hide may have pulled the mapped widget out from under keyboard focus; let the form move
    // focus to the next tab stop before anyone reads a stranded ActiveControl.
    this.FindForm()?.ReconcileActiveControlVisibility();
  }

  /// <summary>Pushes effective visibility across the whole subtree without reconciling focus — the recursion body.</summary>
  private void PushPeerVisibleSubtree() {
    this.PushPeerVisible();
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].PushPeerVisibleSubtree();
  }

  /// <summary>
  /// Creates this control's peer and pushes its buffered state into it. When the peer can host
  /// children (<see cref="IContainerPeer"/>), the entire subtree is realized depth-first and each
  /// child peer is parented into this one — any control is a potential parent, exactly like
  /// Windows Forms.
  /// </summary>
  internal IControlPeer RealizeSelf(IPlatformBackend backend) {
    var peer = this.CreatePeer(backend);
    _peer = peer;
    _backend = backend;
    peer.GotFocus += this.OnPeerGotFocus;
    peer.LostFocus += this.OnPeerLostFocus;
    peer.ContextMenuRequested += this.OnPeerContextMenuRequested;
    this.PushPeerBounds();
    peer.SetText(this.PeerCaption);
    peer.SetEnabled(_enabled);
    peer.AttachAccessible(this);
    this.RegisterMessageTarget(backend, peer);
    this.PushAccessibility();
    this.PushPeerVisible();

    // Appearance is only flushed when set somewhere up the chain, so the overwhelmingly common
    // all-default control leaves the native widget's own font, colors and cursor untouched.
    if ((this.GetAmbientFont() ?? Application.DefaultFontOverride) is { } font)
      peer.SetFont(this.FindScaledHost() is { } host ? host.ScaleFont(font) : font);

    var (foreColor, backColor) = this.GetPeerColors(peer);
    if (!foreColor.IsEmpty || !backColor.IsEmpty)
      peer.SetColors(foreColor, backColor);

    if (this.GetAmbientCursor() is { } cursor)
      peer.SetCursor(cursor);

    this.HookPeerPointer();
    this.OnRealized(peer);

    // Until now the display rectangle could only be guessed — a group box measures its caption
    // through the backend it has just been given — so the anchor engine's baseline restarts from
    // the real one, and the first layout after this does not mistake the measured insets for an
    // edge that moved.
    if (_layoutBounds != default)
      _layoutBounds = this.DisplayRectangle;

    if (peer is IContainerPeer container) {
      if (!this.RealizesChildrenItself && _controls is { } children)
        for (var i = 0; i < children.Count; ++i) {
          var child = children[this.FirstChildOnTop ? children.Count - 1 - i : i];
          container.AddChild(child.RealizeSelf(backend));
          child.RegisterMessageTargets(backend);
        }

      this.OnChildrenRealized(container, backend);
    }

    this.OnHandleCreated(EventArgs.Empty);
    if ((_state & State.Created) == 0) {
      _state |= State.Created;
      this.OnCreateControl();
    }

    // Only now can an auto-sized control measure its content: the backend that measures it exists.
    this.RequestAutoSize(nameof(this.Peer));
    return peer;
  }

  /// <summary>
  /// Realizes a child that was added after this control was already realized as a container. A
  /// no-op before realization — the child is picked up by the normal depth-first walk later.
  /// </summary>
  internal void RealizeAddedChild(Control child) {
    if (this.RealizesChildrenItself) {
      this.OnAddedChildRealized(child);
      return;
    }

    if (_peer is IContainerPeer container && _backend is not null) {
      container.AddChild(child.RealizeSelf(_backend));
      child.RegisterMessageTargets(_backend);
      return;
    }

    if (this.FindScaledHost() is { } host)
      host.RealizeScaledSubtree(child);
  }

  /// <summary>
  /// Tells this container's peer to forget a child it hosts, before the child's peer tree is
  /// disposed. A no-op when unrealized or when the child has no peer to drop.
  /// </summary>
  internal void UnrealizeChildPeer(Control child) {
    if (this.RealizesChildrenItself) {
      this.OnChildPeerUnrealizing(child);
      return;
    }

    if (_peer is IContainerPeer container && child._peer is { } childPeer) {
      container.RemoveChild(childPeer);
      return;
    }

    if (this.FindScaledHost() is { } host)
      host.UnrealizeScaledSubtree(child);
  }

  /// <summary>
  /// Rebuilds this control's peer in place, re-running its <see cref="CreatePeer"/> decision. A control
  /// whose native-widget gate depends on a property (PRD §12) calls this when that property changes, so
  /// it can move between the platform widget and the owner-drawn canvas mid-use instead of silently
  /// ignoring the change.
  /// </summary>
  /// <remarks>
  /// A no-op before realization — the gate is simply evaluated on the first realize — and for a control
  /// with no parent to re-parent into. The swap is state-transparent: the managed state is untouched, so
  /// the rebuilt peer is flushed with the same bounds, text, colours and enabled/visible flags the old
  /// one had, and keyboard focus is re-established on the new widget when the old one held it.
  /// </remarks>
  private protected void RerealizePeer() {
    this.RealizeOnTop();
    if (this.Parent is { FirstChildOnTop: true } parent)
      parent.RaiseSiblingsOver(this);
  }

  /// <summary>The swap itself: the new peer is the topmost native child.</summary>
  private void RealizeOnTop() {
    if (_peer is null || this.Parent is not { } parent)
      return;

    // The swap must be invisible to the app, so the keyboard goes back where it was: disposing the
    // old peer drops the focus flag, and the new widget has to be told to take it again.
    var hadFocus = this.Focused;

    parent.UnrealizeChildPeer(this);
    this.DisposePeerTree();
    parent.RealizeAddedChild(this);

    if (!hadFocus)
      return;

    // Putting the keyboard back is not the user moving it, and a control that reacts to gaining
    // focus must be able to tell the two apart — a radio button selects itself on focus, which
    // would hand it a selection the swap was supposed to leave alone.
    _restoringFocus = true;
    try {
      this.Focus();
    } finally {
      _restoringFocus = false;
    }
  }

  /// <summary>
  /// Disposes this control's peer and every descendant peer, children first. The managed state
  /// (text, bounds, children …) stays intact, so the control is back to its unrealized shape and
  /// can be realized again — for example after being re-added to a live container.
  /// </summary>
  internal void DisposePeerTree() {
    if (_controls is { } children)
      for (var i = 0; i < children.Count; ++i)
        children[i].DisposePeerTree();

    if (_peer is not null)
      this.OnChildrenUnrealized();

    if (_peer is null) {
      this.DetachVirtualBackend();
      return;
    }

    this.OnHandleDestroyed(EventArgs.Empty);
    if (_peer is null)
      return; // a handler re-entered and tore the peer down already

    NativeWindow.Forget(_peer.NativeHandle);

    _peer.GotFocus -= this.OnPeerGotFocus;
    _peer.LostFocus -= this.OnPeerLostFocus;
    _peer.ContextMenuRequested -= this.OnPeerContextMenuRequested;

    // The popup bit goes with the peer: unrealizing tears every owned surface down, and leaving it
    // set would have the control swallow every focus loss it is ever told about again.
    _state &= ~(State.Focused | State.PopupOpen);

    // Any animation subscription goes with the peer, for native-widget and owner-drawn controls
    // alike, so the shared clock never ticks a control whose backend is gone.
    AnimationClock.Instance.Unregister(this);

    this.UnregisterMessageTarget(_peer);
    _peer.Dispose();
    _peer = null;
    _backend = null;
    this.OnUnrealized();
  }
}
