using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The caption, taskbar, chrome and activation members (#455). Their state is rarely set, so it lives in one
// lazily created WindowExtras holder plus a byte of flags: a form that never touches them pays a null
// reference and a byte.
public partial class Form {
  /// <summary>The boolean window settings, packed; each bit is the non-default value.</summary>
  [Flags]
  private enum FormFlags : byte {
    None = 0,
    NoControlBox = 1 << 0,
    HelpButton = 1 << 1,
    NoShowIcon = 1 << 2,
    NoShowInTaskbar = 1 << 3,
    KeyPreview = 1 << 4,
    ShownRaised = 1 << 5,
  }

  private FormFlags _flags;
  private WindowExtras? _extras;

  /// <summary>The rarely set window state and the handlers of the rarely used window events.</summary>
  private sealed class WindowExtras {
    public IImage? Icon;
    public SizeGripStyle SizeGripStyle;
    public Color TransparencyKey;
    public ScreenCaptureMode ScreenCaptureMode;
    public Rectangle MaximizedBounds;
    public Color BorderColor;
    public Color CaptionBackColor;
    public Color CaptionTextColor;
    public FormCornerPreference CornerPreference;
    public MenuStrip? MainMenuStrip;

    public EventHandler? Activated;
    public EventHandler? Deactivate;
    public EventHandler? Shown;
    public EventHandler<CancelEventArgs>? HelpButtonClicked;
    public EventHandler<DpiChangedEventArgs>? DpiChanged;
    public EventHandler<InputLanguageChangingEventArgs>? InputLanguageChanging;
    public EventHandler<InputLanguageChangedEventArgs>? InputLanguageChanged;
    public EventHandler? MaximizedBoundsChanged;
    public EventHandler? MinimumSizeChanged;
    public EventHandler? MaximumSizeChanged;
    public EventHandler? FormBorderColorChanged;
    public EventHandler? FormCaptionBackColorChanged;
    public EventHandler? FormCaptionTextColorChanged;
    public EventHandler? FormCornerPreferenceChanged;
  }

  private WindowExtras Extras => _extras ??= new();

  private bool Has(FormFlags flag) => (_flags & flag) != 0;

  /// <summary>Sets or clears <paramref name="flag"/>; returns whether that changed anything.</summary>
  private bool Set(FormFlags flag, bool on) {
    var flags = on ? _flags | flag : _flags & ~flag;
    if (flags == _flags)
      return false;

    _flags = flags;
    return true;
  }

  /// <summary>The form that is the active window of the application, or <see langword="null"/> when none of its windows is.</summary>
  public static Form? ActiveForm { get; private set; }

  // --- Caption ---------------------------------------------------------------------------------------

  /// <summary>
  /// Whether the caption carries the window menu and its buttons. Off, the title bar has no system menu and no
  /// close, minimize, maximize or help button; the form still closes through <see cref="Close"/> and Alt+F4.
  /// GTK hides the close button through the window manager (<c>gtk_window_set_deletable</c>); macOS removes the
  /// caption's buttons.
  /// </summary>
  public bool ControlBox {
    get => !this.Has(FormFlags.NoControlBox);
    set {
      if (this.Set(FormFlags.NoControlBox, !value))
        _window?.SetControlBox(value);
    }
  }

  /// <summary>
  /// Whether the caption shows a help button. As in Windows Forms it appears only while <see cref="MinimizeBox"/>
  /// and <see cref="MaximizeBox"/> are both off; clicking it raises <see cref="HelpButtonClicked"/> and, unless
  /// a handler cancels, enters the platform's context-help mode, where the next click raises
  /// <see cref="Control.HelpRequested"/> on the control under the pointer. Win32 only: GTK and macOS window
  /// managers have no help button (docs/backends.md).
  /// </summary>
  public bool HelpButton {
    get => this.Has(FormFlags.HelpButton);
    set {
      if (this.Set(FormFlags.HelpButton, value))
        _window?.SetHelpButton(this.ShowsHelpButton);
    }
  }

  /// <summary>Whether the help button is asked of the peer: only without the minimize and maximize boxes.</summary>
  private bool ShowsHelpButton => this.HelpButton && !this.MinimizeBox && !this.MaximizeBox;

  /// <summary>Raised when the user clicks the caption's help button; cancel it to keep the platform out of context-help mode.</summary>
  public event EventHandler<CancelEventArgs>? HelpButtonClicked {
    add => this.Extras.HelpButtonClicked += value;
    remove { if (_extras is { } extras) extras.HelpButtonClicked -= value; }
  }

  /// <summary>Raises <see cref="HelpButtonClicked"/>.</summary>
  protected virtual void OnHelpButtonClicked(CancelEventArgs e) => _extras?.HelpButtonClicked?.Invoke(this, e);

  /// <summary>
  /// The caption and taskbar icon, or <see langword="null"/> for the platform's default. A decoded image
  /// (<see cref="AnimatedImage"/>, what a resource or <see cref="AnimatedImage.Decode"/> gives) shows its first
  /// frame; <see cref="SetIcon"/> sets it from raw pixels. macOS has no per-window icon (docs/backends.md).
  /// </summary>
  /// <remarks>Clearing it on a shown form keeps the icon the window has until it is shown again.</remarks>
  public IImage? Icon {
    get => _extras?.Icon;
    set {
      if (ReferenceEquals(_extras?.Icon, value))
        return;

      this.Extras.Icon = value;
      if (_window is { } window)
        PushIcon(window, value);
    }
  }

  /// <summary>Hands a decoded icon's first frame to the peer; an image the core holds no pixels of is left to the platform.</summary>
  private static void PushIcon(IWindowPeer window, IImage? icon) {
    if (icon is AnimatedImage { Width: > 0, Height: > 0 } decoded)
      window.SetIcon(decoded.Width, decoded.Height, decoded.FramePixels(0));
  }

  /// <summary>
  /// Whether the caption shows the <see cref="Icon"/>. Off, Win32 drops it from the caption (and gives the frame
  /// a dialog's edge, as Windows Forms does) while the taskbar keeps it; GTK and macOS window managers draw no
  /// caption icon to hide.
  /// </summary>
  public bool ShowIcon {
    get => !this.Has(FormFlags.NoShowIcon);
    set {
      if (this.Set(FormFlags.NoShowIcon, !value))
        _window?.SetShowIcon(value);
    }
  }

  /// <summary>
  /// Whether the window has an entry of its own in the taskbar. Off, Win32 takes an unowned form's button away
  /// through a hidden owner, GTK sets the skip-taskbar hint (which the window manager honours), and macOS leaves the
  /// window out of the Window menu. An owned form (<see cref="Owner"/>) has no button of its own either way.
  /// </summary>
  public bool ShowInTaskbar {
    get => !this.Has(FormFlags.NoShowInTaskbar);
    set {
      if (this.Set(FormFlags.NoShowInTaskbar, !value))
        _window?.SetShowInTaskbar(value);
    }
  }

  /// <summary>
  /// Whether a size grip sits in the lower-right corner of a resizable form: <see cref="SizeGripStyle.Auto"/>
  /// (the default) shows it while the form is shown modally, as Windows Forms does. Win32 draws the native grip;
  /// GTK 3 and macOS have none, their windows resize from every edge (docs/backends.md).
  /// </summary>
  /// <exception cref="InvalidEnumArgumentException">The value is not a defined style.</exception>
  public SizeGripStyle SizeGripStyle {
    get => _extras?.SizeGripStyle ?? SizeGripStyle.Auto;
    set {
      if (!Enum.IsDefined(value))
        throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(SizeGripStyle));
      if (this.SizeGripStyle == value)
        return;

      this.Extras.SizeGripStyle = value;
      this.UpdateSizeGrip();
    }
  }

  /// <summary>Whether the grip shows: by the style, on a resizable frame.</summary>
  private bool ShowsSizeGrip => this.FormBorderStyle == FormBorderStyle.Sizable
      && this.SizeGripStyle switch {
        SizeGripStyle.Show => true,
        SizeGripStyle.Auto => this.Modal,
        _ => false,
      };

  private void UpdateSizeGrip() => _window?.SetSizeGrip(this.ShowsSizeGrip);

  // --- Appearance of the window ----------------------------------------------------------------------

  /// <summary>
  /// The colour drawn transparent: the form's pixels of exactly this colour show what is behind the window and
  /// let clicks through, the classic way to shape a splash screen. <see cref="Color.Empty"/> (the default) for
  /// none. Win32 uses a layered window's colour key; GTK and macOS cannot key a colour out of a window
  /// (docs/backends.md).
  /// </summary>
  public Color TransparencyKey {
    get => _extras?.TransparencyKey ?? Color.Empty;
    set {
      if (this.TransparencyKey == value)
        return;

      this.Extras.TransparencyKey = value;
      _window?.SetTransparencyKey(value);
    }
  }

  /// <summary>
  /// What screen captures and recordings see of the window. Win32 uses <c>SetWindowDisplayAffinity</c>
  /// (<see cref="ScreenCaptureMode.HideWindow"/> needs Windows 10 2004, older versions black it out instead);
  /// macOS sets the window's sharing type, which hides it either way; GTK has no such control.
  /// </summary>
  /// <exception cref="InvalidEnumArgumentException">The value is not a defined mode.</exception>
  public ScreenCaptureMode FormScreenCaptureMode {
    get => _extras?.ScreenCaptureMode ?? ScreenCaptureMode.Allow;
    set {
      if (!Enum.IsDefined(value))
        throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(ScreenCaptureMode));
      if (this.FormScreenCaptureMode == value)
        return;

      this.Extras.ScreenCaptureMode = value;
      _window?.SetScreenCaptureMode(value);
    }
  }

  /// <summary>
  /// The colour of the window's border, or <see cref="Color.Empty"/> (the default) for the platform's. Win32 sets
  /// <c>DWMWA_BORDER_COLOR</c> (Windows 11); elsewhere the window manager draws the frame (docs/backends.md).
  /// </summary>
  public Color FormBorderColor {
    get => _extras?.BorderColor ?? Color.Empty;
    set {
      if (this.FormBorderColor == value)
        return;

      this.Extras.BorderColor = value;
      this.PushChromeColors();
      this.OnFormBorderColorChanged(EventArgs.Empty);
    }
  }

  /// <summary>The colour of the caption bar, or <see cref="Color.Empty"/> for the platform's. Win32 sets <c>DWMWA_CAPTION_COLOR</c> (Windows 11).</summary>
  public Color FormCaptionBackColor {
    get => _extras?.CaptionBackColor ?? Color.Empty;
    set {
      if (this.FormCaptionBackColor == value)
        return;

      this.Extras.CaptionBackColor = value;
      this.PushChromeColors();
      this.OnFormCaptionBackColorChanged(EventArgs.Empty);
    }
  }

  /// <summary>The colour of the caption's text, or <see cref="Color.Empty"/> for the platform's. Win32 sets <c>DWMWA_TEXT_COLOR</c> (Windows 11).</summary>
  public Color FormCaptionTextColor {
    get => _extras?.CaptionTextColor ?? Color.Empty;
    set {
      if (this.FormCaptionTextColor == value)
        return;

      this.Extras.CaptionTextColor = value;
      this.PushChromeColors();
      this.OnFormCaptionTextColorChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// How the frame's corners are drawn. Win32 sets <c>DWMWA_WINDOW_CORNER_PREFERENCE</c> (Windows 11; earlier
  /// versions have square corners); GTK and macOS window managers choose their own.
  /// </summary>
  /// <exception cref="InvalidEnumArgumentException">The value is not a defined preference.</exception>
  public FormCornerPreference FormCornerPreference {
    get => _extras?.CornerPreference ?? FormCornerPreference.Default;
    set {
      if (!Enum.IsDefined(value))
        throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(FormCornerPreference));
      if (this.FormCornerPreference == value)
        return;

      this.Extras.CornerPreference = value;
      _window?.SetCornerPreference(value);
      this.OnFormCornerPreferenceChanged(EventArgs.Empty);
    }
  }

  private void PushChromeColors() => _window?.SetChromeColors(this.FormBorderColor, this.FormCaptionBackColor, this.FormCaptionTextColor);

  /// <summary>Raised when <see cref="FormBorderColor"/> changed.</summary>
  public event EventHandler? FormBorderColorChanged {
    add => this.Extras.FormBorderColorChanged += value;
    remove { if (_extras is { } extras) extras.FormBorderColorChanged -= value; }
  }

  /// <summary>Raised when <see cref="FormCaptionBackColor"/> changed.</summary>
  public event EventHandler? FormCaptionBackColorChanged {
    add => this.Extras.FormCaptionBackColorChanged += value;
    remove { if (_extras is { } extras) extras.FormCaptionBackColorChanged -= value; }
  }

  /// <summary>Raised when <see cref="FormCaptionTextColor"/> changed.</summary>
  public event EventHandler? FormCaptionTextColorChanged {
    add => this.Extras.FormCaptionTextColorChanged += value;
    remove { if (_extras is { } extras) extras.FormCaptionTextColorChanged -= value; }
  }

  /// <summary>Raised when <see cref="FormCornerPreference"/> changed.</summary>
  public event EventHandler? FormCornerPreferenceChanged {
    add => this.Extras.FormCornerPreferenceChanged += value;
    remove { if (_extras is { } extras) extras.FormCornerPreferenceChanged -= value; }
  }

  /// <summary>Raises <see cref="FormBorderColorChanged"/>.</summary>
  protected virtual void OnFormBorderColorChanged(EventArgs e) => _extras?.FormBorderColorChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="FormCaptionBackColorChanged"/>.</summary>
  protected virtual void OnFormCaptionBackColorChanged(EventArgs e) => _extras?.FormCaptionBackColorChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="FormCaptionTextColorChanged"/>.</summary>
  protected virtual void OnFormCaptionTextColorChanged(EventArgs e) => _extras?.FormCaptionTextColorChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="FormCornerPreferenceChanged"/>.</summary>
  protected virtual void OnFormCornerPreferenceChanged(EventArgs e) => _extras?.FormCornerPreferenceChanged?.Invoke(this, e);

  // --- Size ------------------------------------------------------------------------------------------

  /// <summary>
  /// Where a maximized form goes and how large it gets, in screen coordinates; <see cref="Rectangle.Empty"/>
  /// (the default) for the working area. Win32 answers <c>WM_GETMINMAXINFO</c> with it; GTK and macOS window
  /// managers maximize to the working area (docs/backends.md).
  /// </summary>
  [DesignerBrowsable(false)]
  public Rectangle MaximizedBounds {
    get => _extras?.MaximizedBounds ?? Rectangle.Empty;
    set {
      if (this.MaximizedBounds == value)
        return;

      this.Extras.MaximizedBounds = value;
      _window?.SetMaximizedBounds(value);
      this.OnMaximizedBoundsChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised when <see cref="MaximizedBounds"/> changed.</summary>
  public event EventHandler? MaximizedBoundsChanged {
    add => this.Extras.MaximizedBoundsChanged += value;
    remove { if (_extras is { } extras) extras.MaximizedBoundsChanged -= value; }
  }

  /// <summary>Raised when <see cref="Control.MinimumSize"/> changed.</summary>
  public event EventHandler? MinimumSizeChanged {
    add => this.Extras.MinimumSizeChanged += value;
    remove { if (_extras is { } extras) extras.MinimumSizeChanged -= value; }
  }

  /// <summary>Raised when <see cref="Control.MaximumSize"/> changed.</summary>
  public event EventHandler? MaximumSizeChanged {
    add => this.Extras.MaximumSizeChanged += value;
    remove { if (_extras is { } extras) extras.MaximumSizeChanged -= value; }
  }

  /// <summary>Raises <see cref="MaximizedBoundsChanged"/>.</summary>
  protected virtual void OnMaximizedBoundsChanged(EventArgs e) => _extras?.MaximizedBoundsChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="MinimumSizeChanged"/>.</summary>
  protected virtual void OnMinimumSizeChanged(EventArgs e) => _extras?.MinimumSizeChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="MaximumSizeChanged"/>.</summary>
  protected virtual void OnMaximumSizeChanged(EventArgs e) => _extras?.MaximumSizeChanged?.Invoke(this, e);

  // --- Keyboard and menu -----------------------------------------------------------------------------

  /// <summary>
  /// Whether the form sees a key before the focused control does: its <see cref="Control.KeyDown"/>,
  /// <see cref="Control.KeyPress"/> and <see cref="Control.KeyUp"/> are raised first, and a handler that sets
  /// <c>Handled</c> keeps the key from the control — a native text box included. As in Windows Forms the
  /// dialog keys (menu shortcuts, mnemonics, Tab, Enter, Escape) are processed before the preview.
  /// </summary>
  public bool KeyPreview {
    get => this.Has(FormFlags.KeyPreview);
    set => this.Set(FormFlags.KeyPreview, value);
  }

  /// <summary>
  /// The menu strip that is the form's main menu: its shortcuts and Alt+mnemonics are tried before those of any
  /// other strip on the form, and F10 opens its first menu. <see langword="null"/> (the default) leaves the
  /// strips in the order they are on the form, and F10 opens the first one's.
  /// </summary>
  public MenuStrip? MainMenuStrip {
    get => _extras?.MainMenuStrip;
    set {
      if (!ReferenceEquals(_extras?.MainMenuStrip, value))
        this.Extras.MainMenuStrip = value;
    }
  }

  /// <summary>F10: opens the main menu, or the first menu strip's when no main menu is designated.</summary>
  private bool OpenMainMenu() => (this.MainMenuStrip ?? FindMenuStrip(this))?.OpenFirstMenu() == true;

  /// <summary>The first menu strip in the tree, depth first.</summary>
  private static MenuStrip? FindMenuStrip(Control parent) {
    if (parent.ChildrenOrNull is not { } children)
      return null;

    for (var i = 0; i < children.Count; ++i) {
      if (children[i] is MenuStrip strip)
        return strip;

      if (FindMenuStrip(children[i]) is { } found)
        return found;
    }

    return null;
  }

  /// <summary>The form that previews <paramref name="source"/>'s keys (<see cref="KeyPreview"/>), or <see langword="null"/>.</summary>
  internal static Form? PreviewFormOf(Control source)
      => source is Form ? null : source.FindForm() is { KeyPreview: true } form ? form : null;

  // --- Activation, showing, DPI and input language ---------------------------------------------------

  /// <summary>Raised when the form becomes the active window, by the user or by code.</summary>
  public event EventHandler? Activated {
    add => this.Extras.Activated += value;
    remove { if (_extras is { } extras) extras.Activated -= value; }
  }

  /// <summary>Raised when the form stops being the active window.</summary>
  public event EventHandler? Deactivate {
    add => this.Extras.Deactivate += value;
    remove { if (_extras is { } extras) extras.Deactivate -= value; }
  }

  /// <summary>
  /// Raised once, the first time the form is shown: after <see cref="Load"/> and after the window first painted
  /// (Win32 paints as it shows, GTK after its first frame; macOS as soon as the window is ordered in). Unlike
  /// <see cref="Load"/> it is not raised again when the form is shown a second time.
  /// </summary>
  public event EventHandler? Shown {
    add => this.Extras.Shown += value;
    remove { if (_extras is { } extras) extras.Shown -= value; }
  }

  /// <summary>
  /// Raised when the window moved to a display of another DPI, before it is resized to keep its physical size;
  /// cancel to keep the bounds. Win32 (<c>WM_DPICHANGED</c>), GTK (the window's scale factor) and macOS (its
  /// backing scale) report it.
  /// </summary>
  public event EventHandler<DpiChangedEventArgs>? DpiChanged {
    add => this.Extras.DpiChanged += value;
    remove { if (_extras is { } extras) extras.DpiChanged -= value; }
  }

  /// <summary>Raised when the user asks to switch the keyboard language while the form is active; cancel to refuse. Win32 only.</summary>
  public event EventHandler<InputLanguageChangingEventArgs>? InputLanguageChanging {
    add => this.Extras.InputLanguageChanging += value;
    remove { if (_extras is { } extras) extras.InputLanguageChanging -= value; }
  }

  /// <summary>Raised after the form's keyboard language changed (Win32 <c>WM_INPUTLANGCHANGE</c>, GTK's keymap).</summary>
  public event EventHandler<InputLanguageChangedEventArgs>? InputLanguageChanged {
    add => this.Extras.InputLanguageChanged += value;
    remove { if (_extras is { } extras) extras.InputLanguageChanged -= value; }
  }

  /// <summary>Raises <see cref="Activated"/>.</summary>
  protected virtual void OnActivated(EventArgs e) => _extras?.Activated?.Invoke(this, e);

  /// <summary>Raises <see cref="Deactivate"/>.</summary>
  protected virtual void OnDeactivate(EventArgs e) => _extras?.Deactivate?.Invoke(this, e);

  /// <summary>Raises <see cref="Shown"/>.</summary>
  protected virtual void OnShown(EventArgs e) => _extras?.Shown?.Invoke(this, e);

  /// <summary>Raises <see cref="DpiChanged"/>.</summary>
  protected virtual void OnDpiChanged(DpiChangedEventArgs e) => _extras?.DpiChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="InputLanguageChanging"/>.</summary>
  protected virtual void OnInputLanguageChanging(InputLanguageChangingEventArgs e) => _extras?.InputLanguageChanging?.Invoke(this, e);

  /// <summary>Raises <see cref="InputLanguageChanged"/>.</summary>
  protected virtual void OnInputLanguageChanged(InputLanguageChangedEventArgs e) => _extras?.InputLanguageChanged?.Invoke(this, e);

  /// <summary>
  /// Arranges <see cref="Shown"/> for the first show: once the window painted, and only while it is still open.
  /// </summary>
  private void ScheduleShown(IWindowPeer window, IPlatformBackend backend) {
    if (!this.Set(FormFlags.ShownRaised, true))
      return;

    // A window that has painted already runs the callback inside the call, at the end of the show: raise
    // there. One that paints later calls back from its paint handler: post, so Shown never runs inside it.
    var later = false;
    window.InvokeWhenPainted(() => {
      if (later)
        backend.Post(() => this.RaiseShown(window));
      else
        this.RaiseShown(window);
    });
    later = true;
  }

  /// <summary>Raises <see cref="Shown"/> unless <paramref name="window"/> closed in the meantime; an
  /// exception a handler throws goes to <see cref="Application.OnThreadException(Exception)"/>, as from Load.</summary>
  private void RaiseShown(IWindowPeer window) {
    if (!ReferenceEquals(_window, window))
      return;

    try {
      this.OnShown(EventArgs.Empty);
    } catch (Exception exception) when (Application.CatchesThreadExceptions) {
      Application.OnThreadException(exception, this.Backend);
    }
  }

  /// <summary>Pushes the window settings that differ from a new window's into the freshly created peer.</summary>
  private void FlushWindowSettings(IWindowPeer window) {
    if (!this.ControlBox)
      window.SetControlBox(false);
    if (this.ShowsHelpButton)
      window.SetHelpButton(true);
    if (!this.ShowIcon)
      window.SetShowIcon(false);
    if (!this.ShowInTaskbar)
      window.SetShowInTaskbar(false);
    if (this.ShowsSizeGrip)
      window.SetSizeGrip(true);

    if (_extras is not { } extras)
      return;

    PushIcon(window, extras.Icon);
    if (!extras.TransparencyKey.IsEmpty)
      window.SetTransparencyKey(extras.TransparencyKey);
    if (extras.ScreenCaptureMode != ScreenCaptureMode.Allow)
      window.SetScreenCaptureMode(extras.ScreenCaptureMode);
    if (!extras.MaximizedBounds.IsEmpty)
      window.SetMaximizedBounds(extras.MaximizedBounds);
    if (!extras.BorderColor.IsEmpty || !extras.CaptionBackColor.IsEmpty || !extras.CaptionTextColor.IsEmpty)
      window.SetChromeColors(extras.BorderColor, extras.CaptionBackColor, extras.CaptionTextColor);
    if (extras.CornerPreference != FormCornerPreference.Default)
      window.SetCornerPreference(extras.CornerPreference);
  }

  /// <summary>Subscribes to (or leaves) the peer's activation, help, DPI and input-language notices.</summary>
  private void HookWindowNotices(IWindowPeer window, bool attach) {
    if (attach) {
      window.Activated += this.OnPeerActivated;
      window.Deactivated += this.OnPeerDeactivated;
      window.HelpButtonClicked += this.OnPeerHelpButtonClicked;
      window.DpiChanged += this.OnPeerDpiChanged;
      window.InputLanguageChanging += this.OnPeerInputLanguageChanging;
      window.InputLanguageChanged += this.OnPeerInputLanguageChanged;
      return;
    }

    window.Activated -= this.OnPeerActivated;
    window.Deactivated -= this.OnPeerDeactivated;
    window.HelpButtonClicked -= this.OnPeerHelpButtonClicked;
    window.DpiChanged -= this.OnPeerDpiChanged;
    window.InputLanguageChanging -= this.OnPeerInputLanguageChanging;
    window.InputLanguageChanged -= this.OnPeerInputLanguageChanged;
    if (ReferenceEquals(ActiveForm, this))
      ActiveForm = null;
  }

  private void OnPeerActivated(object? sender, EventArgs e) {
    if (ReferenceEquals(ActiveForm, this))
      return;

    ActiveForm = this;
    this.OnActivated(EventArgs.Empty);
  }

  private void OnPeerDeactivated(object? sender, EventArgs e) {
    if (!ReferenceEquals(ActiveForm, this))
      return;

    ActiveForm = null;
    this.OnDeactivate(EventArgs.Empty);
  }

  private void OnPeerHelpButtonClicked(object? sender, CancelEventArgs e) => this.OnHelpButtonClicked(e);

  private void OnPeerDpiChanged(object? sender, DpiChangedEventArgs e) => this.OnDpiChanged(e);

  private void OnPeerInputLanguageChanging(object? sender, InputLanguageChangingEventArgs e) => this.OnInputLanguageChanging(e);

  private void OnPeerInputLanguageChanged(object? sender, InputLanguageChangedEventArgs e) => this.OnInputLanguageChanged(e);

  /// <summary>
  /// The click that ends the platform's context-help mode (after the caption's help button): raises
  /// <see cref="Control.HelpRequested"/> on the control whose native handle is <paramref name="handle"/>, or
  /// on the form when no control has it. Returns whether a handler took the request.
  /// </summary>
  internal bool ProcessContextHelp(nint handle, Point screen) {
    var target = handle == 0 ? null : FindByHandle(this, handle);
    var e = new HelpEventArgs(screen);
    (target ?? this).RaiseHelpRequested(e);
    return e.Handled;
  }

  /// <summary>The control in <paramref name="parent"/>'s tree whose peer has <paramref name="handle"/>.</summary>
  private static Control? FindByHandle(Control parent, nint handle) {
    if (parent.ChildrenOrNull is not { } children)
      return null;

    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      if (child.Handle == handle)
        return child;

      if (FindByHandle(child, handle) is { } found)
        return found;
    }

    return null;
  }
}
