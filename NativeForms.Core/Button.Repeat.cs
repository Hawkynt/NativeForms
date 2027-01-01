using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <content>The click that repeats while the button is held (#1195), WPF's <c>RepeatButton</c>.</content>
public partial class Button {
  private const int _DefaultRepeatDelay = 500;

  /// <summary>What a repeating button keeps, made on the first write of <see cref="RepeatDelay"/> or <see cref="RepeatInterval"/>.</summary>
  internal sealed class Repeater {
    public int Delay = _DefaultRepeatDelay;
    public int Interval;
    public AutoRepeat? Engine;

    /// <summary>Whether a press that began on the button is still down, on its face or not.</summary>
    public bool MouseHeld;

    public bool SpaceHeld;

    public bool Clicking;
  }

  /// <summary>
  /// The milliseconds between two clicks while the button is held; 0, the default, clicks once, when it is released.
  /// </summary>
  /// <remarks>
  /// With an interval the button clicks as soon as it is pressed, with the mouse or Space, again after
  /// <see cref="RepeatDelay"/> and then at every interval; the release is no click. The repeat rests while the pointer is off
  /// the button, and it ends when the button is disabled or hidden. No platform button repeats, so it is painted (PRD §12).
  /// </remarks>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int RepeatInterval {
    get => this.StateOrNull?.Repeater?.Interval ?? 0;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (this.RepeatInterval == value)
        return;

      (this.State.Repeater ??= new()).Interval = value;
      if (value == 0)
        this.EndRepeat();

      this.ReconsiderPromotion();
    }
  }

  /// <summary>The milliseconds the button is held before its click repeats. Without effect while <see cref="RepeatInterval"/> is 0.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int RepeatDelay {
    get => this.StateOrNull?.Repeater?.Delay ?? _DefaultRepeatDelay;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (this.RepeatDelay != value)
        (this.State.Repeater ??= new()).Delay = value;
    }
  }

  /// <inheritdoc/>
  private protected override bool ClicksOnPress => this.RepeatInterval > 0;

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (e.Button != MouseButtons.Left || !this.ClicksOnPress || this.SuppressesUserClick())
      return;

    this.StateOrNull!.Repeater!.MouseHeld = true;
    this.ClickAndRepeat();
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    if (e.Button == MouseButtons.Left)
      this.EndRepeat();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (this.StateOrNull?.Repeater is not { MouseHeld: true } repeater)
      return;

    var over = HitTest.ClientContains(this, e.Location);
    if (over == this.IsPressed)
      return;

    this.SetPressed(over);
    if (over)
      this.StartRepeat(repeater);
    else
      repeater.Engine?.Stop();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    if (this.StateOrNull?.Repeater is { MouseHeld: true } repeater)
      repeater.Engine?.Stop();
  }

  /// <inheritdoc/>
  protected override void OnMouseCaptureChanged(EventArgs e) {
    base.OnMouseCaptureChanged(e);
    this.EndRepeat();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    base.OnKeyDown(e);
    if (e.KeyCode != Keys.Space || e.IsWidgetKey || !this.ClicksOnPress)
      return;

    e.Handled = true;
    var repeater = this.StateOrNull!.Repeater!;
    if (repeater.SpaceHeld || repeater.MouseHeld) // the keyboard repeats the key by itself
      return;

    repeater.SpaceHeld = true;
    this.SetPressed(true);
    this.ClickAndRepeat();
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    if (this.StateOrNull?.Repeater is { SpaceHeld: true })
      this.EndRepeat();
  }

  private void ClickAndRepeat() {
    var repeater = this.StateOrNull!.Repeater!;
    if (this.ClickHeld(repeater))
      this.StartRepeat(repeater);
  }

  /// <summary>Clicks, and tells whether the button is still held: a handler may have taken it away, or run a dialog the release went to.</summary>
  private bool ClickHeld(Repeater repeater) {
    var loops = Application.ModalLoops;
    repeater.Clicking = true;
    try {
      this.OnClick(EventArgs.Empty);
    } finally {
      repeater.Clicking = false;
    }

    if (loops != Application.ModalLoops || !this.CanRepeat)
      this.EndRepeat();

    return repeater.MouseHeld || repeater.SpaceHeld;
  }

  private void StartRepeat(Repeater repeater) {
    if (this.Backend is { } backend && this.CanRepeat)
      (repeater.Engine ??= new(this.OnRepeat)).Start(backend, repeater.Delay, repeater.Interval);
    else
      this.EndRepeat();
  }

  private bool CanRepeat => this.ClicksOnPress && this.Enabled && this.Visible;

  private void OnRepeat() {
    // A tick while a click still runs comes from the loop of a dialog it opened.
    if (this.StateOrNull?.Repeater is not { Clicking: false } repeater || !this.CanRepeat)
      this.EndRepeat();
    else
      this.ClickHeld(repeater);
  }

  /// <summary>Ends the press; <paramref name="release"/> gives the timer back as well.</summary>
  private void EndRepeat(bool release = false) {
    if (this.StateOrNull?.Repeater is not { } repeater)
      return;

    if (repeater.MouseHeld || repeater.SpaceHeld) {
      repeater.MouseHeld = repeater.SpaceHeld = false;
      this.SetPressed(false);
    }

    repeater.Engine?.Stop();
    if (!release)
      return;

    repeater.Engine?.Dispose();
    repeater.Engine = null;
  }
}
