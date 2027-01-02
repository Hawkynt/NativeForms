using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn slider: a themed groove with an accent-filled portion and thumb, plus optional tick
/// marks every <see cref="TickFrequency"/> values. Clicking the track pages toward the click, dragging
/// the thumb scrubs with live <see cref="ValueChanged"/> notifications, and the keyboard follows the
/// native trackbar: arrows step by <see cref="SmallChange"/> (Left/Up toward the minimum),
/// PageUp/PageDown by <see cref="LargeChange"/>, Home/End jump to the ends.
/// </summary>
[DesignerCategory("Selectors")]
public class TrackBar : OwnerDrawnControl {
  /// <summary>The Windows Forms default of 104×45 — 45 being the height of a horizontal track bar at 96 DPI.</summary>
  protected override Size DefaultSize => new(104, 45);

  /// <summary>
  /// Whether the control mirrors its layout when <see cref="Control.RightToLeft"/> resolves to
  /// <see cref="NativeForms.RightToLeft.Yes"/>: the minimum sits at the right end and the thumb moves leftward as the value grows (a vertical slider moves its ticks to the other side). Painting, mouse coordinates and hosted children
  /// are mirrored together, so the control's own coordinates run from the right. Off by default, as in
  /// Windows Forms; without it only the text direction changes.
  /// </summary>
  public bool RightToLeftLayout {
    get => this.RightToLeftLayoutValue;
    set => this.SetRightToLeftLayout(value);
  }

  /// <summary>Raised after <see cref="RightToLeftLayout"/> changed.</summary>
  public event EventHandler? RightToLeftLayoutChanged {
    add => this.AddHandler(RightToLeftLayoutChangedEvent, value);
    remove => this.RemoveHandler(RightToLeftLayoutChangedEvent, value);
  }

  /// <summary>Raises <see cref="RightToLeftLayoutChanged"/>.</summary>
  protected virtual void OnRightToLeftLayoutChanged(EventArgs e) => this.RaiseEvent(RightToLeftLayoutChangedEvent, e);

  /// <inheritdoc/>
  private protected override bool SupportsRightToLeftLayout => true;

  /// <inheritdoc/>
  private protected override void RaiseRightToLeftLayoutChanged() => this.OnRightToLeftLayoutChanged(EventArgs.Empty);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Slider;

  internal override AccessibleRange? AccessibleRange => new(_minimum, _maximum, _value, true);

  internal override void StepAccessible(int direction) {
    if (this.Enabled)
      this.SetValueFromGesture(_value + Math.Sign(direction) * this.SmallChange);
  }

  private ITrackBarPeer? _native;
  private bool? _nativeOffered;

  /// <summary>Whether the control is currently backed by a real platform slider.</summary>
  public override bool IsNativeWidget => _native is not null;

  /// <summary>
  /// The range, value, steps and orientation all have native counterparts. Tick marks are checked
  /// separately because not every platform slider can reproduce every requested layout exactly.
  /// </summary>
  private static bool IsNativeEligible => true;

  /// <summary>Which path this control would take if it were realized right now.</summary>
  private bool WouldBeNative
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && IsNativeEligible && (_nativeOffered ?? true);

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>On, the thickness across the track — the height of a horizontal bar, the width of a vertical one — is fixed at the platform's slider thickness (the scroll-bar size × 8 / 3, the Windows Forms rule, 45 px at 96 dpi on Windows), whatever size is assigned; the length along the track stays free. Off by default here, so a bar keeps the size it is given (Windows Forms defaults to on, and its designer writes that thickness into the size anyway).</remarks>
  [DesignerBrowsable(true)]
  public override bool AutoSize {
    get => base.AutoSize;
    set => base.AutoSize = value;
  }

  /// <inheritdoc cref="Control.AutoSizeChanged"/>
  public new event EventHandler? AutoSizeChanged {
    add => base.AutoSizeChanged += value;
    remove => base.AutoSizeChanged -= value;
  }

  /// <summary>The thickness an auto-sized bar takes across its track: the platform's scroll-bar
  /// size × 8 / 3, Windows Forms' <c>TrackBar.PreferredDimension</c>.</summary>
  private int PreferredDimension => this.Theme.ScrollBarSize * 8 / 3;

  /// <summary>The bar fixes its own thickness in <see cref="ConstrainSize"/>; the container's
  /// auto-size pass leaves it alone.</summary>
  internal override bool SizesItself => true;

  /// <inheritdoc/>
  private protected override void OnAutoSizeSwitched() => this.Size = this.Size;

  /// <inheritdoc/>
  /// <remarks>An auto-sized bar's thickness across the track is <see cref="PreferredDimension"/>.</remarks>
  private protected override Size ConstrainSize(Size size) {
    if (this.AutoSize)
      size = this.Orientation == Orientation.Vertical ? new(this.PreferredDimension, size.Height) : new(size.Width, this.PreferredDimension);

    return base.ConstrainSize(size);
  }

  /// <inheritdoc/>
  /// <remarks>The current length along the track, and the auto-sized thickness across it.</remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize)
      => this.Orientation == Orientation.Vertical ? new(this.PreferredDimension, this.Height) : new(this.Width, this.PreferredDimension);

  /// <summary>Track inset at both ends, leaving room for the thumb to center over the extremes.</summary>
  private const int _EndMargin = 8;

  /// <summary>The thumb's extent along the track axis.</summary>
  private const int _ThumbLength = 10;

  /// <summary>The groove's extent across the track axis.</summary>
  private const int _GrooveThickness = 4;

  /// <summary>The length of a painted tick mark.</summary>
  private const int _TickLength = 3;

  /// <summary>The inset of a tick painted on the top/left side.</summary>
  private const int _NearTickStart = 2;

  private int _minimum;
  private int _maximum = 10;
  private int _value;
  private bool _dragging;
  private bool _initializing;
  private int _dragOffset;

  /// <summary>The value at the start of the track. A value below it moves along, with <see cref="ControlBehavior.WindowsForms"/> without <see cref="ValueChanged"/>.</summary>
  public int Minimum {
    get => _minimum;
    set {
      if (_minimum == value)
        return;

      _minimum = value;
      if (_maximum < _minimum && !_initializing)
        _maximum = _minimum;

      this.PushNativeRangeAndTicks();
      this.ClampValue();
      this.Invalidate();
    }
  }

  /// <summary>The value at the end of the track. A value above it moves along, with <see cref="ControlBehavior.WindowsForms"/> without <see cref="ValueChanged"/>.</summary>
  public int Maximum {
    get => _maximum;
    set {
      if (_maximum == value)
        return;

      _maximum = value;
      if (_minimum > _maximum && !_initializing)
        _minimum = _maximum;

      this.PushNativeRangeAndTicks();
      this.ClampValue();
      this.Invalidate();
    }
  }

  /// <summary>The current position, clamped to [<see cref="Minimum"/>, <see cref="Maximum"/>].</summary>
  public int Value {
    get => _value;
    set {
      var clamped = _initializing ? value : Math.Clamp(value, _minimum, _maximum);
      if (_value == clamped)
        return;

      _value = clamped;
      _native?.SetValue(clamped); // silent: the peer must not re-raise what we are about to raise
      this.Invalidate();
      this.NotifyAccessible(AccessibleEvent.ValueChange);
      this.OnValueChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// Sets <see cref="Minimum"/> and <see cref="Maximum"/> at once, as Windows Forms' <c>TrackBar.SetRange</c>; a maximum
  /// below the minimum becomes the minimum. The value is clamped into the new range.
  /// </summary>
  /// <param name="minValue">The value at the start of the track.</param>
  /// <param name="maxValue">The value at the end of the track.</param>
  public void SetRange(int minValue, int maxValue) {
    if (maxValue < minValue)
      maxValue = minValue;

    var initializing = _initializing;
    _initializing = true; // no clamping in between: the new pair may not overlap the old one
    this.Minimum = minValue;
    this.Maximum = maxValue;
    _initializing = initializing;
    this.ClampValue();
  }

  /// <summary>Takes the value into the range; with <see cref="ControlBehavior.WindowsForms"/> without an event.</summary>
  private void ClampValue() {
    if (_initializing)
      return;

    if (!Application.FollowsWindowsForms) {
      this.Value = _value;
      return;
    }

    var clamped = Math.Clamp(_value, _minimum, _maximum);
    if (_value == clamped)
      return;

    _value = clamped;
    _native?.SetValue(clamped);
    this.Invalidate();
    this.TellBindings(nameof(this.Value));
  }

  /// <summary>
  /// Starts setting the track bar up, as Windows Forms' <c>TrackBar.BeginInit</c>: until <see cref="EndInit"/>,
  /// <see cref="Value"/>, <see cref="Minimum"/> and <see cref="Maximum"/> take any order without clamping each other.
  /// </summary>
  public void BeginInit() => _initializing = true;

  /// <summary>Ends <see cref="BeginInit"/>: a maximum below the minimum becomes the minimum, and the value is clamped into the range.</summary>
  public void EndInit() {
    if (_maximum < _minimum)
      this.Maximum = _minimum;

    _initializing = false;
    this.ClampValue();
  }

  /// <summary>The step an arrow key changes the value by. At least 1.</summary>
  public int SmallChange {
    get => field;
    set => field = Math.Max(1, value);
  } = 1;

  /// <summary>The step a track click or PageUp/PageDown changes the value by. At least 1.</summary>
  public int LargeChange {
    get => field;
    set => field = Math.Max(1, value);
  } = 5;

  /// <summary>The value spacing between tick marks. At least 1.</summary>
  public int TickFrequency {
    get => field;
    set {
      value = Math.Max(1, value);
      if (field == value)
        return;

      field = value;
      this.OnTickPresentationChanged();
    }
  } = 1;

  /// <summary>Where tick marks are displayed relative to the track.</summary>
  public TickStyle TickStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.OnTickPresentationChanged();
    }
  } = TickStyle.BottomRight;

  /// <summary>The axis the track runs along.</summary>
  public Orientation Orientation {
    get => field;
    set {
      if (field == value)
        return;

      field = value;

      // An auto-sized bar turns on the spot, as in Windows Forms: the length stays the length and the
      // fixed thickness moves to the other axis.
      if (this.AutoSize)
        this.Size = new(this.Height, this.Width);

      // GTK fixes a scale's orientation at construction, so a live turn rebuilds the widget rather
      // than leaving a horizontal one drawn sideways.
      if (this.IsNativeWidget)
        this.RerealizePeer();

      this.Invalidate();
    }
  }

  /// <summary>Raised for every user gesture that moves the value — thumb drag, arrow and page
  /// keys, Home/End and track clicks — but never for programmatic <see cref="Value"/> writes,
  /// mirroring the <see cref="ScrollBar.Scroll"/>/<see cref="ScrollBar.ValueChanged"/> split.</summary>
  public event EventHandler? Scroll;

  /// <summary>Raised when <see cref="Value"/> changes — live while the thumb is dragged.</summary>
  public event EventHandler? ValueChanged;

  /// <summary>Raises <see cref="Scroll"/>.</summary>
  protected virtual void OnScroll(EventArgs e) => this.Scroll?.Invoke(this, e);

  /// <summary>Raises <see cref="ValueChanged"/>.</summary>
  protected virtual void OnValueChanged(EventArgs e) => this.ValueChanged?.Invoke(this, e);

  /// <summary>Applies a user-gestured value: clamps, repaints, and raises <see cref="Scroll"/>
  /// then <see cref="ValueChanged"/> — only when the value actually moved.</summary>
  private void SetValueFromGesture(int value) {
    var clamped = Math.Clamp(value, _minimum, _maximum);
    if (_value == clamped)
      return;

    _value = clamped;
    this.Invalidate();
    this.OnScroll(EventArgs.Empty);
    this.OnValueChanged(EventArgs.Empty);
  }

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>It is not typed into: a plain letter goes to the mnemonics.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <summary>Whether the track runs top to bottom.</summary>
  private bool IsVertical => this.Orientation == Orientation.Vertical;

  /// <summary>The control's extent along the track axis.</summary>
  private int AxisExtent => this.IsVertical ? this.Height : this.Width;

  /// <summary>The control's extent across the track axis.</summary>
  private int CrossExtent => this.IsVertical ? this.Width : this.Height;

  /// <summary>The track's pixel length between the end margins.</summary>
  private int TrackLength => Math.Max(0, this.AxisExtent - 2 * _EndMargin);

  /// <summary>The thumb's center along the axis for the current value.</summary>
  private int ThumbCenter => _EndMargin + this.PositionOf(_value);

  /// <summary>Maps a value to its pixel offset from the track start.</summary>
  private int PositionOf(int value) {
    var range = _maximum - _minimum;
    return range > 0 ? (int)((long)this.TrackLength * (value - _minimum) / range) : 0;
  }

  /// <summary>Maps an axis pixel position to the nearest value, clamped to the range.</summary>
  private int ValueAt(int position) {
    var trackLength = this.TrackLength;
    var range = _maximum - _minimum;
    if (trackLength <= 0 || range <= 0)
      return _minimum;

    var value = _minimum + (int)(((long)(position - _EndMargin) * range + trackLength / 2) / trackLength);
    return Math.Clamp(value, _minimum, _maximum);
  }

  /// <summary>The thumb's bounds: an accent block straddling the groove at the value's position.</summary>
  private Rectangle ThumbRect {
    get {
      var breadth = Math.Max(8, this.CrossExtent - 10);
      var axisStart = this.ThumbCenter - _ThumbLength / 2;
      var crossStart = (this.CrossExtent - breadth) / 2;
      return this.IsVertical
          ? new(crossStart, axisStart, breadth, _ThumbLength)
          : new(axisStart, crossStart, _ThumbLength, breadth);
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The promotion point (PRD §12): on a willing backend the slider becomes a real platform slider, so
  /// the desktop's groove, thumb and input conventions apply. A visible tick configuration additionally
  /// requires <see cref="ITrackBarTickPeer"/> support; otherwise the exact owner-drawn twin is used.
  /// </remarks>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if ((this.UseNativeWidget ?? Application.PreferNativeWidgets) && IsNativeEligible) {
      var offered = backend.CreateTrackBar(this.Orientation == Orientation.Vertical);
      _nativeOffered = offered is not null;
      if (offered is { } peer) {
        var tickPeer = peer as ITrackBarTickPeer;
        var ticksSupported = this.TickStyle == TickStyle.None
            || tickPeer?.SupportsTicks(_minimum, _maximum, this.TickFrequency, this.TickStyle) == true;

        if (ticksSupported) {
          tickPeer?.SetTicks(_minimum, _maximum, this.TickFrequency, this.TickStyle);
          _native = peer;
          peer.SetRange(_minimum, _maximum);
          peer.SetSteps(this.SmallChange, this.LargeChange);
          peer.SetValue(_value);
          peer.ValueChanged += this.OnNativeValueChanged;
          return peer;
        }

        peer.Dispose();
      }
    }

    return base.CreatePeer(backend);
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    if (_native is { } peer) {
      peer.ValueChanged -= this.OnNativeValueChanged;
      _native = null;
    }

    base.OnUnrealized();
  }

  /// <summary>The widget moved; mirror it into the managed state, which raises the public event once.</summary>
  private void OnNativeValueChanged(object? sender, EventArgs e) {
    if (_native is not { } peer)
      return;

    this.Value = peer.GetValue();
    this.OnScroll(EventArgs.Empty);
  }

  /// <summary>Updates a live native range and regenerates its marks when supported.</summary>
  private void PushNativeRangeAndTicks() {
    if (_native is not { } peer)
      return;

    peer.SetRange(_minimum, _maximum);
    if (peer is ITrackBarTickPeer tickPeer)
      tickPeer.SetTicks(_minimum, _maximum, this.TickFrequency, this.TickStyle);
  }

  /// <summary>
  /// Tick style can decide whether a peer is eligible at all, while placement is a creation-time Win32
  /// style. Re-realizing is therefore the one operation that is correct for every backend.
  /// </summary>
  private void OnTickPresentationChanged() {
    if (this.IsRealized)
      this.RerealizePeer();
    else
      this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    g.FillRectangle(theme.ControlBackground, new Rectangle(0, 0, this.Width, this.Height));

    var trackLength = this.TrackLength;
    if (trackLength <= 0)
      return;

    var vertical = this.IsVertical;
    var grooveCross = this.CrossExtent / 2 - _GrooveThickness / 2;
    var groove = vertical
        ? new Rectangle(grooveCross, _EndMargin, _GrooveThickness, trackLength)
        : new Rectangle(_EndMargin, grooveCross, trackLength, _GrooveThickness);
    g.FillRectangle(theme.FieldBackground, groove);
    g.DrawRectangle(theme.Border, groove);

    // The accent portion covers the range already traveled, from the track start to the thumb.
    var filled = this.ThumbCenter - _EndMargin;
    if (filled > 0)
      g.FillRectangle(
          theme.Accent,
          vertical
              ? new Rectangle(grooveCross, _EndMargin, _GrooveThickness, filled)
              : new Rectangle(_EndMargin, grooveCross, filled, _GrooveThickness));

    this.PaintTicks(g);

    var thumb = this.ThumbRect;
    g.FillRectangle(theme.Accent, thumb);
    g.DrawRectangle(theme.Border, thumb);
  }

  /// <summary>Paints one tick per <see cref="TickFrequency"/> step, plus one at the maximum.</summary>
  private void PaintTicks(IGraphics g) {
    if (this.TickStyle == TickStyle.None)
      return;

    var color = this.Theme.ControlText;
    var frequency = (long)this.TickFrequency;
    for (long value = _minimum; value <= (long)_maximum; value += frequency)
      this.PaintTickOnRequestedSides(g, color, (int)value);

    var span = (long)_maximum - (long)_minimum;
    if (span > 0 && span % frequency != 0)
      this.PaintTickOnRequestedSides(g, color, _maximum);
  }

  /// <summary>Paints one logical tick on each side selected by <see cref="TickStyle"/>.</summary>
  private void PaintTickOnRequestedSides(IGraphics g, Color color, int value) {
    if (this.TickStyle is TickStyle.TopLeft or TickStyle.Both)
      this.PaintTick(g, color, value, _NearTickStart);
    if (this.TickStyle is TickStyle.BottomRight or TickStyle.Both)
      this.PaintTick(g, color, value, this.CrossExtent - 6);
  }

  /// <summary>Paints a single tick mark at the supplied cross-axis position.</summary>
  private void PaintTick(IGraphics g, Color color, int value, int tickStart) {
    var axis = _EndMargin + this.PositionOf(value);
    if (this.IsVertical)
      g.DrawLine(color, tickStart, axis, tickStart + _TickLength, axis);
    else
      g.DrawLine(color, axis, tickStart, axis, tickStart + _TickLength);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    var position = this.IsVertical ? e.Y : e.X;
    if (this.ThumbRect.Contains(e.Location)) {
      _dragging = true;
      _dragOffset = position - this.ThumbCenter;
      return;
    }

    // A click on the track pages toward the click, like the native control.
    this.SetValueFromGesture(_value + (position > this.ThumbCenter ? this.LargeChange : -this.LargeChange));
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (!_dragging)
      return;

    var position = this.IsVertical ? e.Y : e.X;
    this.SetValueFromGesture(this.ValueAt(position - _dragOffset));
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) => _dragging = false;

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.IsWidgetKey)
      return; // the platform widget moves its own thumb

    switch (e.KeyCode) {
      case Keys.Left:
      case Keys.Up:
        this.SetValueFromGesture(_value - this.SmallChange);
        break;

      case Keys.Right:
      case Keys.Down:
        this.SetValueFromGesture(_value + this.SmallChange);
        break;

      case Keys.PageUp:
        this.SetValueFromGesture(_value - this.LargeChange);
        break;

      case Keys.PageDown:
        this.SetValueFromGesture(_value + this.LargeChange);
        break;

      case Keys.Home:
        this.SetValueFromGesture(_minimum);
        break;

      case Keys.End:
        this.SetValueFromGesture(_maximum);
        break;

      default:
        return;
    }

    e.Handled = true;
  }
}
