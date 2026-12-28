using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Per-control hover text, the moral equivalent of <c>System.Windows.Forms.ToolTip</c>. Register a
/// text per control via <see cref="SetToolTip"/>; when the pointer rests on a control for
/// <see cref="InitialDelay"/> milliseconds a small themed popup appears near the cursor, and it
/// hides again when the pointer leaves, a button goes down, or <see cref="AutoPopDelay"/> elapses.
/// </summary>
/// <remarks>
/// Every control is observed the same way, so the tip, its delays and <see cref="Active"/> behave
/// identically whether the target owns a native widget or paints itself. Owner-drawn controls are
/// watched through their canvas mouse pipeline, which also lets a press dismiss the tip; native
/// widgets are watched through their peer's pointer channel
/// (<see cref="Backends.IControlPeer.PointerMove"/>), which every backend delivers — GTK via
/// <c>motion-notify-event</c>, Win32 via a subclassed <c>WM_MOUSEMOVE</c>. Registering a tip on a
/// control therefore always has an effect; the one behavioral difference is that a native widget's
/// tip is dismissed by the pointer leaving rather than by a button press.
/// </remarks>
[DesignerProvideProperty("ToolTip", typeof(Control))]
public sealed class ToolTip : Component {
  /// <summary>The offset from the cursor to the popup's top-left corner, in logical pixels —
  /// scaled through <see cref="Control.LogicalToDevice(int)"/> when the tip is shown.</summary>
  internal const int CursorOffset = 18;

  /// <summary>The padding between the popup border and its text.</summary>
  internal const int TextPadding = 4;

  /// <summary>How long a fading tip takes to become opaque.</summary>
  public const int FadeMilliseconds = 150;

  /// <summary>The opacity of a tip that is fading in, 0…1.</summary>
  private double _opacity = 1;
  private bool _fading;

  /// <summary>Creates a tool tip component.</summary>
  public ToolTip() { }

  /// <summary>Creates a tool tip component that <paramref name="container"/> disposes along with itself.</summary>
  /// <param name="container">The owner, such as a form's <c>components</c>.</param>
  public ToolTip(IContainer container) : this() {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  private readonly Dictionary<Control, string> _texts = [];
  private Timer? _timer;
  private IPopupPeer? _popup;
  private IPlatformBackend? _backend;

  /// <summary>The window the cached surface was created for. One tip component can serve controls
  /// on several forms, and a surface belongs to exactly one of them, so a tip that moves to another
  /// form needs a new surface rather than one still anchored to the form it left.</summary>
  private IWindowPeer? _popupOwner;

  private Control? _hoverControl;
  private Point _hoverPoint;
  private Control? _shownControl;
  private Size _shownSize;
  private string _shownText = string.Empty;
  private bool _shown;
  private bool _autoPopPhase;

  /// <summary>Until when (<see cref="Environment.TickCount64"/>) a tip that just went away lets the next
  /// control's tip come up after <see cref="ReshowDelay"/> instead of <see cref="InitialDelay"/>.</summary>
  private long _reshowUntil;

  /// <summary>Milliseconds the pointer must rest on a control before its tip appears. Defaults to 500.</summary>
  public int InitialDelay {
    get => field;
    set => field = Math.Max(1, value);
  } = 500;

  /// <summary>Milliseconds a visible tip stays up before hiding on its own. Defaults to 5000.</summary>
  public int AutoPopDelay {
    get => field;
    set => field = Math.Max(1, value);
  } = 5000;

  /// <summary>
  /// Milliseconds before the next control's tip comes up when the pointer moves to it from a control
  /// whose tip was just showing. Defaults to 100.
  /// </summary>
  public int ReshowDelay {
    get => field;
    set => field = Math.Max(1, value);
  } = 100;

  /// <summary>
  /// Sets all three delays from one value, as WinForms does: <see cref="InitialDelay"/> to it,
  /// <see cref="AutoPopDelay"/> to ten times it and <see cref="ReshowDelay"/> to a fifth of it. Reads back
  /// the last value set. Defaults to 500.
  /// </summary>
  public int AutomaticDelay {
    get => field;
    set {
      field = Math.Max(1, value);
      this.InitialDelay = field;
      this.AutoPopDelay = field * 10;
      this.ReshowDelay = field / 5;
    }
  } = 500;

  /// <summary>
  /// Whether tips show at all. Off hides a tip that is up and keeps any from showing until it is turned
  /// on again; the registrations stay. Defaults to <see langword="true"/>. This is WinForms'
  /// <c>ToolTip.Active</c>.
  /// </summary>
  public bool Enabled {
    get => field;
    set {
      field = value;
      if (!value)
        this.Hide();
    }
  } = true;

  /// <summary>
  /// The title shown in bold above the text, after <see cref="ToolTipIcon"/>. Empty (the default) shows
  /// no title row. A titled tip is drawn on the toolkit's own tip surface, on native widgets too.
  /// </summary>
  public string ToolTipTitle {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>
  /// The icon in the title row: information, warning or error, drawn as the theme's status disc.
  /// <see cref="NativeForms.ToolTipIcon.None"/> (the default) shows none. A tip with an icon is drawn on
  /// the toolkit's own tip surface, on native widgets too.
  /// </summary>
  public ToolTipIcon ToolTipIcon { get; set; }

  /// <summary>
  /// Whether the tip is a balloon: a rounded frame with a stem pointing up at the pointer, placed just
  /// below it. Drawn on the toolkit's own tip surface, which stays rectangular. Defaults to
  /// <see langword="false"/>.
  /// </summary>
  public bool IsBalloon { get; set; }

  /// <summary>
  /// The tip's background, or <see cref="Color.Empty"/> (the default) for the theme's. A coloured tip is
  /// drawn on the toolkit's own tip surface, on native widgets too.
  /// </summary>
  public Color BackColor { get; set; }

  /// <summary>The tip's text colour, or <see cref="Color.Empty"/> (the default) for the theme's.</summary>
  public Color ForeColor { get; set; }

  /// <summary>
  /// Whether ampersands are read as mnemonic prefixes, as a menu would: a single <c>&amp;</c> is left
  /// out and <c>&amp;&amp;</c> shows as one. Defaults to <see langword="false"/>, which shows the text
  /// as registered.
  /// </summary>
  public bool StripAmpersands { get; set; }

  /// <summary>
  /// Whether the tip may animate at all. Off shows it at once whatever <see cref="UseFading"/> says.
  /// Defaults to <see langword="true"/>.
  /// </summary>
  public bool UseAnimation { get; set; } = true;

  /// <summary>Whether the tip needs the toolkit's own surface for a title, an icon, a balloon or colours.</summary>
  private bool IsStyled
      => this.ToolTipTitle.Length > 0 || this.ToolTipIcon != ToolTipIcon.None || this.IsBalloon || !this.BackColor.IsEmpty || !this.ForeColor.IsEmpty;

  /// <summary>
  /// Whether a tip is currently up. For an owner-drawn control this is the toolkit popup's own
  /// visibility. For a native widget it means the platform tooltip has been raised for it and not
  /// yet taken down — the final say on painting the tip belongs to the platform, so treat this as
  /// "a tip was raised" rather than a promise about pixels.
  /// </summary>
  public bool Active => _shown;

  /// <summary>
  /// Whether <see cref="Draw"/> paints the tip instead of the standard background, border and text.
  /// An owner-drawn tip always uses the toolkit's own tip surface — on a native widget too, whose
  /// platform tip cannot be custom-painted. Size it from <see cref="Popup"/>. Without a
  /// <see cref="Draw"/> handler the standard tip is painted.
  /// </summary>
  public bool OwnerDraw { get; set; }

  /// <summary>
  /// Whether a tip on the toolkit's own surface fades in over <see cref="FadeMilliseconds"/> instead of
  /// appearing at once. Honours the reduced-motion preference
  /// (<see cref="SystemInformation.ClientAreaAnimation"/>): with animations off the tip appears at once.
  /// A platform tip over a native widget animates the way the platform does. Defaults to
  /// <see langword="true"/>.
  /// </summary>
  public bool UseFading { get; set; } = true;

  /// <summary>
  /// Raised just before a tip shows, with its default size: set
  /// <see cref="PopupEventArgs.ToolTipSize"/> for an owner-drawn tip, or
  /// <see cref="PopupEventArgs.Cancel"/> to keep it from showing.
  /// </summary>
  public event EventHandler<PopupEventArgs>? Popup;

  /// <summary>Raised to paint the tip when <see cref="OwnerDraw"/> is set.</summary>
  public event EventHandler<DrawToolTipEventArgs>? Draw;

  /// <summary>
  /// Registers (or, with an empty text, removes) the hover text for a control. Every control is
  /// hooked immediately through <see cref="Control.PointerMove"/>, which every peer feeds — a canvas
  /// as well as a widget — so a registration never silently does nothing, and a control that moves
  /// between the two halves (PRD §12) keeps its tip across the swap. An owner-drawn surface is hooked
  /// for its clicks as well, which is the one channel a canvas has and a widget does not.
  /// </summary>
  public void SetToolTip(Control control, string? text) {
    ArgumentNullException.ThrowIfNull(control);
    var hooked = _texts.ContainsKey(control);
    if (string.IsNullOrEmpty(text)) {
      if (!hooked)
        return;

      _texts.Remove(control);
      this.Unhook(control);
      return;
    }

    _texts[control] = text;
    if (hooked)
      return;

    control.PointerMove += this.OnControlMouseMove;
    control.PointerLeave += this.OnControlMouseLeave;
    if (control is OwnerDrawnControl target)
      target.CanvasMouseDown += this.OnControlMouseDown;
  }

  /// <summary>The registered hover text for <paramref name="control"/>, or an empty string.</summary>
  public string GetToolTip(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return _texts.TryGetValue(control, out var text) ? text : string.Empty;
  }

  /// <summary>Hides the tip and stops any pending delay.</summary>
  public void Hide() {
    this.StopFading();
    _timer?.Stop();
    var control = _hoverControl;
    _hoverControl = null;
    if (!_shown)
      return;

    _shown = false;
    _reshowUntil = Environment.TickCount64 + this.InitialDelay;
    if (control is { IsNativeWidget: true })
      control.Peer?.ShowToolTip(null);

    _popup?.Hide();
  }

  /// <summary>
  /// Shows <paramref name="text"/> for <paramref name="window"/> until <see cref="Hide(IWin32Window)"/>: under the
  /// pointer while it is over the window, else at the window's centre. Nothing shows while the window's form is not
  /// the active one, as in WinForms.
  /// </summary>
  public void Show(string? text, IWin32Window window) => this.ShowNear(text, window, 0);

  /// <summary>Shows <paramref name="text"/> for <paramref name="window"/> as <see cref="Show(string?, IWin32Window)"/> does, for <paramref name="duration"/> milliseconds.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is negative.</exception>
  public void Show(string? text, IWin32Window window, int duration) {
    ArgumentOutOfRangeException.ThrowIfNegative(duration);
    this.ShowNear(text, window, duration);
  }

  /// <summary>Shows <paramref name="text"/> at <paramref name="point"/>, relative to <paramref name="window"/>'s top-left corner, until <see cref="Hide(IWin32Window)"/>.</summary>
  public void Show(string? text, IWin32Window window, Point point) => this.ShowAt(text, window, point, 0);

  /// <summary>Shows <paramref name="text"/> at <paramref name="point"/>, relative to <paramref name="window"/>, for <paramref name="duration"/> milliseconds.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is negative.</exception>
  public void Show(string? text, IWin32Window window, Point point, int duration) {
    ArgumentOutOfRangeException.ThrowIfNegative(duration);
    this.ShowAt(text, window, point, duration);
  }

  /// <summary>Shows <paramref name="text"/> at (<paramref name="x"/>, <paramref name="y"/>), relative to <paramref name="window"/>, until <see cref="Hide(IWin32Window)"/>.</summary>
  public void Show(string? text, IWin32Window window, int x, int y) => this.ShowAt(text, window, new(x, y), 0);

  /// <summary>Shows <paramref name="text"/> at (<paramref name="x"/>, <paramref name="y"/>), relative to <paramref name="window"/>, for <paramref name="duration"/> milliseconds.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is negative.</exception>
  public void Show(string? text, IWin32Window window, int x, int y, int duration) {
    ArgumentOutOfRangeException.ThrowIfNegative(duration);
    this.ShowAt(text, window, new(x, y), duration);
  }

  /// <summary>Takes down the tip shown for <paramref name="window"/>; a tip of another window stays.</summary>
  public void Hide(IWin32Window window) {
    ArgumentNullException.ThrowIfNull(window);
    if (_shown && ReferenceEquals(_shownControl, TargetOf(window)))
      this.Hide();
  }

  /// <summary>Forgets every control's tip, as if each were set to an empty text, and takes down the one showing.</summary>
  public void RemoveAll() {
    foreach (var control in _texts.Keys)
      this.Unhook(control);

    _texts.Clear();
    this.Hide();
  }

  /// <summary>Stops the timer that takes a tip shown for a duration down, so it stays up.</summary>
  public void StopTimer() => _timer?.Stop();

  /// <summary>Whether the component gives <paramref name="target"/> a tip: every <see cref="Control"/>.</summary>
  public bool CanExtend(object target) => target is Control;

  /// <summary>The control a window argument names: the control itself, or the open form with its handle.</summary>
  private static Control? TargetOf(IWin32Window window) => window as Control ?? window.OwnerForm();

  /// <summary>The tip of <see cref="Show(string?, IWin32Window)"/>: under the pointer when it is over the window, else at the window's centre.</summary>
  private void ShowNear(string? text, IWin32Window window, int duration) {
    ArgumentNullException.ThrowIfNull(window);
    if (TargetOf(window) is not { Backend: { } backend } control || !IsActive(control))
      return;

    var origin = Origin(control);
    var bounds = new Rectangle(origin, control.Size);
    var location = backend.GetCursorPosition() is { } pointer && bounds.Contains(pointer)
        ? new Point(pointer.X, pointer.Y + control.LogicalToDevice(CursorOffset))
        : new Point(bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));
    this.ShowFor(backend, control, text, location, duration);
  }

  /// <summary>The tip of the overloads with a position, relative to the window's top-left corner.</summary>
  private void ShowAt(string? text, IWin32Window window, Point point, int duration) {
    ArgumentNullException.ThrowIfNull(window);
    if (TargetOf(window) is not { Backend: { } backend } control || !IsActive(control))
      return;

    var origin = Origin(control);
    this.ShowFor(backend, control, text, new(origin.X + point.X, origin.Y + point.Y), duration);
  }

  /// <summary>Whether the window's form is the active one, which WinForms asks before it shows a tip from code.</summary>
  private static bool IsActive(Control control) => control.FindForm() is { } form && ReferenceEquals(Form.ActiveForm, form);

  /// <summary>The window's top-left corner on the screen: a form's frame, any other control's client origin.</summary>
  private static Point Origin(Control control) => control is Form form ? form.Location : control.PointToScreen(Point.Empty);

  /// <summary>Puts a tip shown from code up through the toolkit surface and, for a duration, arms the timer that takes it down.</summary>
  private void ShowFor(IPlatformBackend backend, Control control, string? text, Point location, int duration) {
    this.Hide();
    text ??= string.Empty;
    if (this.StripAmpersands)
      text = StripMnemonics(text);

    var size = this.IsStyled ? this.MeasureStyled(backend, text) : MeasureTip(backend, text);
    if (this.Popup is { } popupHandler) {
      var args = new PopupEventArgs(control, control, this.IsBalloon, size);
      popupHandler(this, args);
      if (args.Cancel)
        return;

      size = new(Math.Max(1, args.ToolTipSize.Width), Math.Max(1, args.ToolTipSize.Height));
    }

    this.ShowPopup(backend, control, location, text, size);
    if (duration <= 0)
      return;

    _autoPopPhase = true;
    var timer = this.TimerFor(backend);
    timer.Stop();
    timer.Interval = duration;
    timer.Start();
  }

  /// <summary>Hides the tip, detaches every observed control and releases the native popup and timer.</summary>
  protected override void Dispose(bool disposing) {
    this.Hide();
    _timer?.Dispose();
    _timer = null;
    _popup?.Dispose();
    _popup = null;
    _popupOwner = null;
    _backend = null;
    foreach (var control in _texts.Keys)
      this.Unhook(control);

    _texts.Clear();
  }

  /// <summary>Pointer movement over a registered control: (re)arms the show delay, or re-anchors nothing while shown.</summary>
  private void OnControlMouseMove(object? sender, MouseEventArgs e) {
    if (sender is not Control control || control.Backend is null)
      return;

    _hoverControl = control;
    _hoverPoint = e.Location;
    if (_shown || !this.Enabled)
      return;

    _autoPopPhase = false;
    var timer = this.TimerFor(control.Backend);
    timer.Stop();
    timer.Interval = Environment.TickCount64 <= _reshowUntil ? this.ReshowDelay : this.InitialDelay;
    timer.Start();
  }

  /// <summary>Pointer left the control: the tip (and any pending delay) goes away.</summary>
  private void OnControlMouseLeave(object? sender, EventArgs e) => this.Hide();

  /// <summary>A button went down on the control: the tip goes away.</summary>
  private void OnControlMouseDown(object? sender, MouseEventArgs e) => this.Hide();

  /// <summary>The delay elapsed: show the tip, or hide it again after the auto-pop phase.</summary>
  private void OnTimerTick(object? sender, EventArgs e) {
    _timer?.Stop();
    if (_autoPopPhase) {
      this.Hide();
      return;
    }

    var control = _hoverControl;
    if (!this.Enabled || control?.Backend is not { } backend || !_texts.TryGetValue(control, out var text))
      return;

    if (this.StripAmpersands)
      text = StripMnemonics(text);

    var usePlatformTip = control.IsNativeWidget && !this.OwnerDraw && !this.IsStyled;
    var size = this.IsStyled ? this.MeasureStyled(backend, text) : MeasureTip(backend, text);
    if (this.Popup is { } popupHandler) {
      var args = new PopupEventArgs(control, control, this.IsBalloon, size);
      popupHandler(this, args);
      if (args.Cancel)
        return;

      size = new(Math.Max(1, args.ToolTipSize.Width), Math.Max(1, args.ToolTipSize.Height));
    }

    // A native widget gets the platform's own tip; only an owner-drawn surface, which has no
    // platform tip of its own, is worth floating a toolkit popup for. The question is which half
    // the control is on right now, not which type it is: a promoted CheckBox, ComboBox, Label or
    // Button is an OwnerDrawnControl wearing a real widget, and asking the type would float a
    // grabbing popup over a control that has a platform tip going spare. See ShowNativeTip.
    // An owner-drawn tip needs the toolkit surface whichever half the control is on.
    // A balloon's stem points up at the pointer, so the balloon sits right under it.
    var below = this.IsBalloon ? BalloonGap : control.LogicalToDevice(CursorOffset);
    var left = this.IsBalloon ? -BalloonStemOffset : 0;
    if (!usePlatformTip)
      this.ShowPopup(backend, control, control.PointToScreen(new(_hoverPoint.X + left, _hoverPoint.Y + below)), text, size);
    else if (!this.ShowNativeTip(control, text))
      return;

    _autoPopPhase = true;
    var timer = this.TimerFor(backend);
    timer.Interval = this.AutoPopDelay;
    timer.Start();
  }

  /// <summary>
  /// Asks a native widget's peer to raise the platform tooltip, reporting whether a peer was there
  /// to ask. A widget that has a platform tip gets it, so the tip carries the desktop's own shape,
  /// shadow and animation; only a surface with no tip of its own is worth floating a toolkit popup
  /// for (see <see cref="ShowPopup"/>, which shows that popup passively).
  /// </summary>
  private bool ShowNativeTip(Control control, string text) {
    if (control.Peer is not { } peer)
      return false;

    peer.ShowToolTip(text);
    _shownText = text;
    _shown = true;
    return true;
  }

  /// <summary>Shows (creating on first use) the popup with the given text at a screen position.</summary>
  /// <param name="backend">The backend that owns the display connection the popup is put up on.</param>
  /// <param name="screenLocation">Where the popup's top-left corner goes, in screen coordinates.</param>
  /// <param name="text">The tip's text.</param>
  /// <param name="size">The tip's size, as <see cref="Popup"/> left it.</param>
  /// <param name="owner">The control being tipped; its form owns the surface, so the tip is
  /// anchored to that window and does not make it look inactive while it floats.</param>
  private void ShowPopup(IPlatformBackend backend, Control owner, Point screenLocation, string text, Size size) {
    var popup = _popup;
    var ownerWindow = owner.OwnerWindowPeer;
    if (popup is null || !ReferenceEquals(_backend, backend) || !ReferenceEquals(_popupOwner, ownerWindow)) {
      _popup?.Dispose();
      _backend = backend;
      _popupOwner = ownerWindow;
      _popup = popup = backend.CreatePopup(ownerWindow);

      // A tip is passive: it must never take the grab that arms light dismiss, or the next
      // click would be spent closing the tip instead of reaching the control it was aimed at.
      // The tip is taken down by the pointer leaving, by a press on the control, or by the
      // auto-pop delay — never by a grab it holds over the rest of the application.
      popup.LightDismiss = false;
      popup.Paint += this.OnPopupPaint;
      popup.Dismissed += (_, _) => _shown = false;
    }

    _shownText = text;
    _shownControl = owner;
    _shownSize = size;
    _shown = true;

    // Fade only where the user lets applications animate and Lite mode is off; otherwise the tip
    // appears whole at once.
    var fade = this.UseAnimation && this.UseFading && Application.AnimationsAllowed(backend);
    _opacity = fade ? 0 : 1;
    popup.SetOpacity(_opacity);
    popup.ShowAt(screenLocation, size);
    if (fade && !_fading) {
      _fading = true;
      FrameClock.Frame += this.OnFadeFrame;
    }
  }

  /// <summary>Advances the fade by the frame's elapsed time and leaves the clock once opaque.</summary>
  private void OnFadeFrame(object? sender, FrameEventArgs e) {
    _opacity = Math.Min(1, _opacity + (e.Elapsed.TotalMilliseconds / FadeMilliseconds));
    _popup?.SetOpacity(_opacity);
    if (_opacity >= 1)
      this.StopFading();
  }

  /// <summary>Leaves the frame clock, if a fade is running.</summary>
  private void StopFading() {
    if (!_fading)
      return;

    _fading = false;
    FrameClock.Frame -= this.OnFadeFrame;
  }

  /// <summary>Paints the tip: themed background, border and the registered text.</summary>
  private void OnPopupPaint(object? sender, PaintEventArgs e) {
    if (_backend is not { } backend)
      return;

    var theme = Application.ThemeFor(backend);

    if (this.OwnerDraw && this.Draw is { } draw && _shownControl is { } control)
      draw(this, new DrawToolTipEventArgs(e.Graphics, control, new(Point.Empty, _shownSize), _shownText, theme) {
        BackColor = this.BackColor.IsEmpty ? theme.FieldBackground : this.BackColor,
        ForeColor = this.ForeColor.IsEmpty ? theme.ControlText : this.ForeColor,
      });
    else if (this.IsStyled)
      this.PaintStyled(e.Graphics, theme, _shownText, _shownSize);
    else
      PaintTip(e.Graphics, theme, _shownText);
  }

  /// <summary>The edge of the title row's icon.</summary>
  internal const int IconSize = 16;

  /// <summary>The height of a balloon's stem.</summary>
  internal const int BalloonStem = 8;

  /// <summary>How far right of the balloon's left edge the stem's tip sits.</summary>
  internal const int BalloonStemOffset = 12;

  /// <summary>The gap between the pointer and the tip of a balloon's stem.</summary>
  internal const int BalloonGap = 2;

  /// <summary>The corner radius of a balloon.</summary>
  internal const int BalloonRadius = 6;

  /// <summary>The colour of a title icon's disc.</summary>
  internal static Color IconColor(ITheme theme, ToolTipIcon icon) => icon switch {
    ToolTipIcon.Warning => Color.FromArgb(0xE8, 0x8A, 0x00),
    ToolTipIcon.Error => GlyphRenderer.Warning,
    _ => theme.Accent,
  };

  /// <summary>The glyph on a title icon's disc.</summary>
  internal static string IconGlyph(ToolTipIcon icon) => icon switch {
    ToolTipIcon.Warning => "!",
    ToolTipIcon.Error => "×",
    _ => "i",
  };

  /// <summary>The text as a menu shows it: a single ampersand left out, a double one shown once.</summary>
  internal static string StripMnemonics(string text) {
    if (!text.Contains('&', StringComparison.Ordinal))
      return text;

    var result = new System.Text.StringBuilder(text.Length);
    for (var i = 0; i < text.Length; ++i) {
      if (text[i] != '&') {
        result.Append(text[i]);
        continue;
      }

      if (i + 1 < text.Length && text[i + 1] == '&') {
        result.Append('&');
        ++i;
      }
    }

    return result.ToString();
  }

  /// <summary>The bold title font for <paramref name="font"/>.</summary>
  private static Font TitleFont(Font font) => font.WithStyle(FontStyle.Bold);

  /// <summary>The title row's size from the measured title: the icon, a gap and the bold title,
  /// whichever are there.</summary>
  private Size HeaderSize(Size title) {
    if (this.ToolTipTitle.Length == 0 && this.ToolTipIcon == ToolTipIcon.None)
      return Size.Empty;

    var icon = this.ToolTipIcon == ToolTipIcon.None ? 0 : IconSize;
    var gap = icon > 0 && title.Width > 0 ? TextPadding : 0;
    return new(icon + gap + title.Width, Math.Max(icon, title.Height));
  }

  /// <summary>The size of a styled tip: the title row over the text, padded, with a balloon's stem.</summary>
  private Size MeasureStyled(IPlatformBackend backend, string text) {
    var font = Application.ThemeFor(backend).DefaultFont;
    var header = this.HeaderSize(this.ToolTipTitle.Length == 0 ? Size.Empty : backend.MeasureText(this.ToolTipTitle, TitleFont(font)));
    var body = backend.MeasureText(text, font);
    var gap = header.Height > 0 ? TextPadding : 0;
    var stem = this.IsBalloon ? BalloonStem : 0;
    return new(Math.Max(header.Width, body.Width) + (2 * TextPadding), header.Height + gap + body.Height + (2 * TextPadding) + stem);
  }

  /// <summary>Paints a styled tip: its colours, a box or balloon frame, the title row and the text.</summary>
  private void PaintStyled(IGraphics g, ITheme theme, string text, Size size) {
    var back = this.BackColor.IsEmpty ? theme.FieldBackground : this.BackColor;
    var fore = this.ForeColor.IsEmpty ? theme.ControlText : this.ForeColor;
    var font = theme.DefaultFont;
    var stem = this.IsBalloon ? BalloonStem : 0;
    g.FillRectangle(back, new(0, 0, size.Width, size.Height));
    if (this.IsBalloon) {
      g.DrawRoundedRectangle(theme.Border, new(0, stem, size.Width - 1, size.Height - stem - 1), BalloonRadius);

      // The stem: its base cut out of the frame's top edge, its two sides meeting at the pointer.
      ReadOnlySpan<Point> cut = [new(BalloonStemOffset, 0), new(BalloonStemOffset, stem + 1), new(BalloonStemOffset + stem, stem + 1)];
      g.FillPolygon(back, cut);
      g.DrawLine(theme.Border, BalloonStemOffset, 0, BalloonStemOffset, stem);
      g.DrawLine(theme.Border, BalloonStemOffset, 0, BalloonStemOffset + stem, stem);
    } else
      g.DrawRectangle(theme.Border, new(0, 0, size.Width - 1, size.Height - 1));

    var top = stem + TextPadding;
    var title = this.ToolTipTitle.Length == 0 ? Size.Empty : g.MeasureText(this.ToolTipTitle, TitleFont(font));
    var header = this.HeaderSize(title);
    if (header.Height > 0) {
      var x = TextPadding;
      if (this.ToolTipIcon != ToolTipIcon.None) {
        var disc = new Rectangle(x, top + ((header.Height - IconSize) / 2), IconSize, IconSize);
        g.FillEllipse(IconColor(theme, this.ToolTipIcon), disc);
        g.DrawText(IconGlyph(this.ToolTipIcon), font, Color.White, disc, ContentAlignment.MiddleCenter);
        x += IconSize + TextPadding;
      }

      if (this.ToolTipTitle.Length > 0)
        g.DrawText(this.ToolTipTitle, TitleFont(font), fore, new(x, top + ((header.Height - title.Height) / 2), title.Width, title.Height));

      top += header.Height + TextPadding;
    }

    var body = g.MeasureText(text, font);
    g.DrawText(text, font, fore, new(TextPadding, top, body.Width, body.Height));
  }

  /// <summary>The popup size a tip text needs: the measured text plus border padding — shared with
  /// hosts that float their own tips (a grid's per-cell tooltips).</summary>
  internal static Size MeasureTip(IPlatformBackend backend, string text) {
    var textSize = backend.MeasureText(text, Application.ThemeFor(backend).DefaultFont);
    return new(textSize.Width + (2 * TextPadding), textSize.Height + (2 * TextPadding));
  }

  /// <summary>Paints a tip surface — themed background, border and text — shared with hosts that
  /// float their own tips.</summary>
  internal static void PaintTip(IGraphics g, ITheme theme, string text) {
    var textSize = g.MeasureText(text, theme.DefaultFont);
    var size = new Size(textSize.Width + (2 * TextPadding), textSize.Height + (2 * TextPadding));
    g.FillRectangle(theme.FieldBackground, new(0, 0, size.Width, size.Height));
    g.DrawRectangle(theme.Border, new(0, 0, size.Width - 1, size.Height - 1));
    g.DrawText(text, theme.DefaultFont, theme.ControlText, new(TextPadding, TextPadding, textSize.Width, textSize.Height));
  }

  /// <summary>The shared delay timer, created against the first backend that needs it.</summary>
  private Timer TimerFor(IPlatformBackend backend) {
    var timer = _timer;
    if (timer is null) {
      _timer = timer = new(backend);
      timer.Tick += this.OnTimerTick;
    }

    return timer;
  }

  /// <summary>Detaches the pointer observers from a control whose registration was removed,
  /// mirroring whichever channel <see cref="SetToolTip"/> hooked it through.</summary>
  private void Unhook(Control control) {
    control.PointerMove -= this.OnControlMouseMove;
    control.PointerLeave -= this.OnControlMouseLeave;
    if (control is OwnerDrawnControl ownerDrawn)
      ownerDrawn.CanvasMouseDown -= this.OnControlMouseDown;

    if (ReferenceEquals(_hoverControl, control))
      this.Hide();
  }
}
