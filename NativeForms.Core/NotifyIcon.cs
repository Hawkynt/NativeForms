using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A system-tray icon, the moral equivalent of <c>System.Windows.Forms.NotifyIcon</c>. Icon pixels
/// and hover text are buffered in managed state until the icon first becomes <see cref="Visible"/>
/// while an application loop is running; from then on changes forward straight to the shell. The
/// icon is set decoder-free from raw ARGB pixels, matching the <see cref="ImageList"/> pipeline.
/// </summary>
/// <remarks>
/// <para>
/// Backed by <c>Shell_NotifyIconW</c> on Windows and an <c>NSStatusItem</c> on macOS. Linux has no
/// supported tray surface in this toolkit yet (<c>GtkStatusIcon</c> is deprecated; StatusNotifier/D-Bus
/// is tracked in <c>docs/PRD.md</c> §7.7), so showing the icon there throws
/// <see cref="NotSupportedException"/>.
/// </para>
/// <para>
/// <see cref="ShowBalloonTip(int)"/> shows the platform's notification: the shell balloon (a toast on
/// Windows 10 and later) for an icon in the tray on Windows, a desktop notification through
/// <c>org.freedesktop.Notifications</c> on Linux (no tray icon needed), and a user notification on macOS.
/// </para>
/// </remarks>
public sealed class NotifyIcon : Component {
  private readonly IPlatformBackend? _backend;
  private INotifyIconPeer? _peer;
  private int[]? _iconPixels;
  private int _iconWidth;
  private int _iconHeight;
  private string _text = string.Empty;
  private bool _visible;
  private IImage? _icon;

  /// <summary>Creates a tray icon bound to whatever backend the application runs on.</summary>
  public NotifyIcon() { }

  /// <summary>Creates a hidden icon that <paramref name="container"/> disposes along with itself.</summary>
  /// <param name="container">The owner, such as a form's <c>components</c>.</param>
  public NotifyIcon(IContainer container) : this() {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  /// <summary>Creates a tray icon against an explicit backend. Intended for tests.</summary>
  internal NotifyIcon(IPlatformBackend backend) {
    ArgumentNullException.ThrowIfNull(backend);
    _backend = backend;
  }

  /// <summary>Raised when the user clicks the icon with the primary button.</summary>
  public event EventHandler? Click;

  /// <summary>Raised when the user double-clicks the icon with the primary button.</summary>
  public event EventHandler? DoubleClick;

  /// <summary>Raised when a mouse button goes down on the icon. <see cref="MouseEventArgs.Location"/> is the
  /// pointer's screen position (WinForms passes 0, 0); a shell that does not report presses raises it
  /// together with <see cref="MouseUp"/>.</summary>
  public event EventHandler<MouseEventArgs>? MouseDown;

  /// <summary>Raised when the pointer moves over the icon, with its screen position. The macOS menu bar
  /// does not report movement.</summary>
  public event EventHandler<MouseEventArgs>? MouseMove;

  /// <summary>Raised when a mouse button is released over the icon, with the pointer's screen position.
  /// A right-button release opens <see cref="ContextMenuStrip"/>.</summary>
  public event EventHandler<MouseEventArgs>? MouseUp;

  /// <summary>Raised when a notification <see cref="ShowBalloonTip(int)"/> asked for is on screen.</summary>
  public event EventHandler? BalloonTipShown;

  /// <summary>Raised when the user clicks the notification.</summary>
  public event EventHandler? BalloonTipClicked;

  /// <summary>Raised when the notification goes away without a click: timed out, closed by the user or
  /// replaced by the next one.</summary>
  public event EventHandler? BalloonTipClosed;

  /// <summary>The text of the notification <see cref="ShowBalloonTip(int)"/> shows.</summary>
  public string BalloonTipText {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The title of the notification <see cref="ShowBalloonTip(int)"/> shows; empty for none.</summary>
  public string BalloonTipTitle {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The icon of the notification <see cref="ShowBalloonTip(int)"/> shows.</summary>
  public ToolTipIcon BalloonTipIcon { get; set; }

  /// <summary>The menu a right-click on the icon opens at the pointer, or <see langword="null"/> for none.</summary>
  public ContextMenuStrip? ContextMenuStrip { get; set; }

  /// <summary>
  /// The icon image, or <see langword="null"/>. Takes an <see cref="AnimatedImage"/> (what
  /// <see cref="AnimatedImage.Decode"/> and the importer make) and shows its first frame, the same as
  /// <see cref="SetIcon"/> with its pixels.
  /// </summary>
  /// <exception cref="ArgumentException">The image is not an <see cref="AnimatedImage"/>, so there are no
  /// pixels to hand the shell.</exception>
  public IImage? Icon {
    get => _icon;
    set {
      if (value is not null and not AnimatedImage)
        throw new ArgumentException("A tray icon needs pixels; pass an AnimatedImage (AnimatedImage.Decode) or call SetIcon.", nameof(value));

      if (value is AnimatedImage { Decoded: { Frames.Count: > 0 } decoded })
        this.SetIcon(decoded.Width, decoded.Height, decoded.Frames[0].Argb);

      _icon = value;
    }
  }

  /// <summary>
  /// Shows a notification with <see cref="BalloonTipTitle"/>, <see cref="BalloonTipText"/> and
  /// <see cref="BalloonTipIcon"/>: a tray balloon on Windows (only while the icon is
  /// <see cref="Visible"/>, as in WinForms), a desktop notification on Linux and a user notification on
  /// macOS. <paramref name="timeout"/> is a hint in milliseconds the platforms may ignore, as Windows
  /// does since Vista.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
  /// <exception cref="InvalidOperationException"><see cref="BalloonTipText"/> is empty.</exception>
  public void ShowBalloonTip(int timeout) {
    ArgumentOutOfRangeException.ThrowIfNegative(timeout);
    if (this.BalloonTipText.Length == 0)
      throw new InvalidOperationException("ShowBalloonTip needs a BalloonTipText.");

    (_peer ?? this.RealizePeer())?.ShowBalloonTip(this.BalloonTipTitle, this.BalloonTipText, this.BalloonTipIcon, timeout);
  }

  /// <summary>Shows a notification with the given title, text and icon, leaving the balloon properties
  /// as they are; see <see cref="ShowBalloonTip(int)"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
  /// <exception cref="ArgumentException"><paramref name="tipText"/> is empty.</exception>
  public void ShowBalloonTip(int timeout, string? tipTitle, string tipText, ToolTipIcon tipIcon) {
    ArgumentOutOfRangeException.ThrowIfNegative(timeout);
    ArgumentException.ThrowIfNullOrEmpty(tipText);
    (_peer ?? this.RealizePeer())?.ShowBalloonTip(tipTitle ?? string.Empty, tipText, tipIcon, timeout);
  }

  /// <summary>The hover text the shell shows next to the icon.</summary>
  public string Text {
    get => _text;
    set {
      value ??= string.Empty;
      if (_text == value)
        return;

      _text = value;
      _peer?.SetToolTip(value);
    }
  }

  /// <summary>
  /// Whether the icon sits in the tray. The first show creates the native peer and flushes the
  /// buffered icon and text into it; without a running application loop the wish is kept until the
  /// property is touched while one runs.
  /// </summary>
  public bool Visible {
    get => _visible;
    set {
      _visible = value;
      if (!value) {
        _peer?.SetVisible(false);
        return;
      }

      var peer = _peer ?? this.RealizePeer();
      peer?.SetVisible(true);
    }
  }

  /// <summary>Replaces the icon from 32-bit ARGB pixels (row-major, length = width * height).</summary>
  /// <exception cref="ArgumentException">The pixel count does not match the dimensions.</exception>
  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) {
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(width, 0);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(height, 0);
    if (argb.Length != width * height)
      throw new ArgumentException($"Expected {width * height} pixels ({width}×{height}), got {argb.Length}.", nameof(argb));

    _iconWidth = width;
    _iconHeight = height;
    _iconPixels = argb.ToArray();
    _icon = null;
    _peer?.SetIcon(width, height, _iconPixels);
  }

  /// <summary>Removes the icon from the tray and releases the native peer.</summary>
  protected override void Dispose(bool disposing) {
    _visible = false;
    var peer = _peer;
    if (peer is null)
      return;

    _peer = null;
    peer.Click -= this.OnPeerClick;
    peer.DoubleClick -= this.OnPeerDoubleClick;
    peer.MouseDown -= this.OnPeerMouseDown;
    peer.MouseMove -= this.OnPeerMouseMove;
    peer.MouseUp -= this.OnPeerMouseUp;
    peer.BalloonTipShown -= this.OnPeerBalloonTipShown;
    peer.BalloonTipClicked -= this.OnPeerBalloonTipClicked;
    peer.BalloonTipClosed -= this.OnPeerBalloonTipClosed;
    peer.Dispose();
  }

  /// <summary>Creates the peer against the bound (or running) backend and flushes the buffered state.</summary>
  private INotifyIconPeer? RealizePeer() {
    var backend = _backend ?? Application.Current;
    if (backend is null)
      return null;

    var peer = backend.CreateNotifyIcon();
    _peer = peer;
    peer.Click += this.OnPeerClick;
    peer.DoubleClick += this.OnPeerDoubleClick;
    peer.MouseDown += this.OnPeerMouseDown;
    peer.MouseMove += this.OnPeerMouseMove;
    peer.MouseUp += this.OnPeerMouseUp;
    peer.BalloonTipShown += this.OnPeerBalloonTipShown;
    peer.BalloonTipClicked += this.OnPeerBalloonTipClicked;
    peer.BalloonTipClosed += this.OnPeerBalloonTipClosed;
    if (_iconPixels is { } pixels)
      peer.SetIcon(_iconWidth, _iconHeight, pixels);

    if (_text.Length > 0)
      peer.SetToolTip(_text);

    return peer;
  }

  /// <summary>Forwards a native primary-button click to <see cref="Click"/>.</summary>
  private void OnPeerClick(object? sender, EventArgs e) => this.Click?.Invoke(this, EventArgs.Empty);

  /// <summary>Forwards a native primary-button double-click to <see cref="DoubleClick"/>.</summary>
  private void OnPeerDoubleClick(object? sender, EventArgs e) => this.DoubleClick?.Invoke(this, EventArgs.Empty);

  private void OnPeerMouseDown(object? sender, MouseEventArgs e) => this.MouseDown?.Invoke(this, e);

  private void OnPeerMouseMove(object? sender, MouseEventArgs e) => this.MouseMove?.Invoke(this, e);

  /// <summary>Forwards a release to <see cref="MouseUp"/>; a right-button one then opens the menu at the
  /// pointer, as the shell's tray menus open.</summary>
  private void OnPeerMouseUp(object? sender, MouseEventArgs e) {
    this.MouseUp?.Invoke(this, e);
    if (e.Button == MouseButtons.Right && this.ContextMenuStrip is { } menu && (_backend ?? Application.Current) is { } backend)
      menu.ShowAt(backend, e.Location, null);
  }

  private void OnPeerBalloonTipShown(object? sender, EventArgs e) => this.BalloonTipShown?.Invoke(this, EventArgs.Empty);

  private void OnPeerBalloonTipClicked(object? sender, EventArgs e) => this.BalloonTipClicked?.Invoke(this, EventArgs.Empty);

  private void OnPeerBalloonTipClosed(object? sender, EventArgs e) => this.BalloonTipClosed?.Invoke(this, EventArgs.Empty);
}
