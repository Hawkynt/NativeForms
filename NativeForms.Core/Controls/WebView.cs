using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Hosts the platform's own browser engine as a child control — WebView2 on Windows, WebKitGTK on GTK —
/// for showing http(s) or local <c>file:///</c> pages inside a form.
/// </summary>
/// <remarks>
/// <para>
/// The engine is optional. When the backend has none — the WebView2 runtime or WebKitGTK is not installed,
/// or the platform has no binding yet — the control realizes as a themed placeholder that names the
/// requested address, never throws, and raises <see cref="NavigationFailed"/> with
/// <see cref="WebViewError.EngineUnavailable"/>. Ask <see cref="IsAvailable"/> up front, or read
/// <see cref="Control.IsNativeWidget"/> once the control is shown: it is <see langword="true"/> only while
/// a real engine is attached.
/// </para>
/// <para>
/// Navigation is asynchronous. Before the control is realized, <see cref="Url"/> simply holds the address
/// that will be loaded; afterwards it is the address the engine last finished loading, so a
/// <see cref="Navigate"/> shows up in <see cref="Url"/> only when <see cref="Navigated"/> is raised.
/// </para>
/// <para>
/// Only absolute <c>http</c>, <c>https</c> and <c>file</c> addresses are accepted; anything else
/// (relative paths, <c>javascript:</c>, <c>data:</c>, …) throws <see cref="ArgumentException"/>. Use
/// <see cref="NavigateToString"/> for generated HTML.
/// </para>
/// </remarks>
public class WebView : OwnerDrawnControl, IDisposable {
  private IWebViewPeer? _web;
  private string? _url;
  private string? _html;
  private string _title = string.Empty;
  private bool _engineFailed;
  private bool _reportedUnavailable;

  /// <summary>
  /// Whether a browser engine can be hosted: the running (or else the registered) backend has an engine and
  /// its runtime is installed. <see langword="false"/> without a backend, on a backend without an engine, and
  /// when the engine's runtime is missing.
  /// </summary>
  public static bool IsAvailable => (Application.Current ?? BackendRegistry.TryResolve())?.IsWebViewAvailable == true;

  /// <summary>A browser takes keyboard focus like any input control.</summary>
  protected override bool Focusable => true;

  /// <summary>The Windows Forms <c>WebBrowser</c> default of 250×250.</summary>
  protected override Size DefaultSize => new(250, 250);

  /// <summary>Whether a real browser engine is attached right now (rather than the placeholder).</summary>
  public override bool IsNativeWidget => _web is not null;

  /// <summary>Whether <see cref="Dispose()"/> has been called.</summary>
  public bool IsDisposed { get; private set; }

  /// <summary>
  /// The address shown, or <see langword="null"/> for none. Before realization (and on the placeholder) it is
  /// the requested address; with an engine attached it is the address last reported by
  /// <see cref="Navigated"/>. Setting it is <see cref="Navigate"/>.
  /// </summary>
  /// <exception cref="ArgumentException">The address is not an absolute http, https or file address.</exception>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public string? Url {
    get => _url;
    set => this.Navigate(value!);
  }

  /// <summary>The loaded document's title, or an empty string.</summary>
  public string DocumentTitle => _title;

  /// <summary>Whether there is a history entry behind the current one; <see langword="false"/> without an engine.</summary>
  public bool CanGoBack => _web?.CanGoBack == true;

  /// <summary>Whether there is a history entry ahead of the current one; <see langword="false"/> without an engine.</summary>
  public bool CanGoForward => _web?.CanGoForward == true;

  /// <summary>
  /// Raised before every top-level navigation — one this control started and one the page started (a clicked
  /// link, a redirect, a script). Set <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to stay on
  /// the current page; a cancelled navigation raises neither <see cref="Navigated"/> nor <see cref="NavigationFailed"/>.
  /// </summary>
  public event EventHandler<WebViewNavigatingEventArgs>? Navigating;

  /// <summary>Raised when a top-level navigation finished loading; <see cref="Url"/> already holds its address.</summary>
  public event EventHandler<WebViewNavigatedEventArgs>? Navigated;

  /// <summary>
  /// Raised when a navigation failed — and with <see cref="WebViewError.EngineUnavailable"/> when there is no
  /// engine to navigate with: once when the placeholder is realized, and again for each later navigation request.
  /// </summary>
  public event EventHandler<WebViewNavigationFailedEventArgs>? NavigationFailed;

  /// <summary>Raised when <see cref="DocumentTitle"/> changed.</summary>
  public event EventHandler? DocumentTitleChanged;

  /// <summary>Loads <paramref name="url"/>, an absolute http, https or file address.</summary>
  /// <exception cref="ArgumentException">The address is empty, relative, or of another scheme.</exception>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void Navigate(string url) {
    this.ThrowIfDisposed();
    Validate(url);
    _html = null;
    if (_web is { } web) {
      web.Navigate(url);
      return;
    }

    _url = url;
    if (!this.IsRealized)
      return;

    // The placeholder: it names the address, so it repaints, and the host learns the load cannot happen.
    this.Invalidate();
    this.OnNavigationFailed(new(url, WebViewError.EngineUnavailable));
  }

  /// <summary>Shows a document built from <paramref name="html"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="html"/> is <see langword="null"/>.</exception>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void NavigateToString(string html) {
    this.ThrowIfDisposed();
    ArgumentNullException.ThrowIfNull(html);
    _html = html;
    if (_web is { } web)
      web.NavigateToString(html);
    else if (this.IsRealized)
      this.OnNavigationFailed(new(string.Empty, WebViewError.EngineUnavailable));
  }

  /// <summary>Moves one entry back in the history; a no-op when <see cref="CanGoBack"/> is <see langword="false"/>.</summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void GoBack() {
    this.ThrowIfDisposed();
    if (_web is { CanGoBack: true } web)
      web.GoBack();
  }

  /// <summary>Moves one entry forward in the history; a no-op when <see cref="CanGoForward"/> is <see langword="false"/>.</summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void GoForward() {
    this.ThrowIfDisposed();
    if (_web is { CanGoForward: true } web)
      web.GoForward();
  }

  /// <summary>Reloads the current document; a no-op without an engine.</summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void Reload() {
    this.ThrowIfDisposed();
    _web?.Reload();
  }

  /// <summary>Raises <see cref="Navigating"/>.</summary>
  protected virtual void OnNavigating(WebViewNavigatingEventArgs e) => this.Navigating?.Invoke(this, e);

  /// <summary>Raises <see cref="Navigated"/>.</summary>
  protected virtual void OnNavigated(WebViewNavigatedEventArgs e) => this.Navigated?.Invoke(this, e);

  /// <summary>Raises <see cref="NavigationFailed"/>.</summary>
  protected virtual void OnNavigationFailed(WebViewNavigationFailedEventArgs e) => this.NavigationFailed?.Invoke(this, e);

  /// <summary>Raises <see cref="DocumentTitleChanged"/>.</summary>
  protected virtual void OnDocumentTitleChanged(EventArgs e) => this.DocumentTitleChanged?.Invoke(this, e);

  /// <summary>Tears the engine down and removes the control from its parent. Every later command throws
  /// <see cref="ObjectDisposedException"/>; calling this again does nothing.</summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>Releases the engine; <paramref name="disposing"/> is <see langword="false"/> only from a finalizer,
  /// which this class does not declare.</summary>
  protected virtual void Dispose(bool disposing) {
    if (this.IsDisposed)
      return;

    this.IsDisposed = true;
    if (!disposing)
      return;

    if (this.Parent is { } parent)
      parent.Controls.Remove(this);
    else
      this.DisposePeerTree();
  }

  private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(this.IsDisposed, this);

  /// <summary>Accepts exactly the absolute http, https and file addresses; anything else is an argument error.</summary>
  private static void Validate(string url) {
    ArgumentNullException.ThrowIfNull(url);

    // The string itself must start with the scheme: Uri also turns "/var/page.htm" or "C:\page.htm" into
    // implicit file addresses, which would make a relative-looking path silently absolute.
    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
        || !(uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeFile)
        || !url.StartsWith(uri.Scheme + ":", StringComparison.OrdinalIgnoreCase)
        || (uri.Scheme != Uri.UriSchemeFile && uri.Host.Length == 0))
      throw new ArgumentException($"'{url}' is not an absolute http, https or file address.", nameof(url));
  }

  /// <inheritdoc/>
  /// <remarks>An engine when the backend has one that has not already failed; the placeholder canvas otherwise.</remarks>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if (!_engineFailed && backend.CreateWebView() is { } web) {
      _web = web;
      web.Navigating += this.OnPeerNavigating;
      web.Navigated += this.OnPeerNavigated;
      web.NavigationFailed += this.OnPeerNavigationFailed;
      web.DocumentTitleChanged += this.OnPeerDocumentTitleChanged;
      return web;
    }

    return base.CreatePeer(backend);
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    if (_web is { } web) {
      // The buffered request, html first because it is always the later of the two (Navigate clears it).
      if (_html is { } html)
        web.NavigateToString(html);
      else if (_url is { } url)
        web.Navigate(url);

      return;
    }

    if (_reportedUnavailable)
      return;

    _reportedUnavailable = true;
    this.OnNavigationFailed(new(_url ?? string.Empty, WebViewError.EngineUnavailable));
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    if (_web is { } web) {
      web.Navigating -= this.OnPeerNavigating;
      web.Navigated -= this.OnPeerNavigated;
      web.NavigationFailed -= this.OnPeerNavigationFailed;
      web.DocumentTitleChanged -= this.OnPeerDocumentTitleChanged;
      _web = null;
    }

    base.OnUnrealized();
  }

  private void OnPeerNavigating(object? sender, WebViewNavigatingEventArgs e) => this.OnNavigating(e);

  private void OnPeerNavigated(object? sender, WebViewNavigatedEventArgs e) {
    _url = e.Url;
    _html = null;
    this.OnNavigated(e);
  }

  private void OnPeerNavigationFailed(object? sender, WebViewNavigationFailedEventArgs e) {
    if (e.Error != WebViewError.EngineUnavailable) {
      this.OnNavigationFailed(e);
      return;
    }

    // The engine could not start after all. Swap in the placeholder — which reports the failure once as it
    // realizes — but not from inside the dying peer's own callback: the swap disposes it.
    _engineFailed = true;
    if (this.Backend is { } backend)
      backend.Post(this.FallBackToPlaceholder);
  }

  private void FallBackToPlaceholder() {
    if (_web is not null)
      this.RerealizePeer();
  }

  private void OnPeerDocumentTitleChanged(object? sender, EventArgs e) {
    var title = _web?.DocumentTitle ?? string.Empty;
    if (string.Equals(title, _title, StringComparison.Ordinal))
      return;

    _title = title;
    this.OnDocumentTitleChanged(EventArgs.Empty);
  }

  /// <inheritdoc/>
  /// <remarks>The placeholder: a field-coloured panel with the unavailable notice above the requested address.</remarks>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var bounds = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(this.BackColor, bounds);
    g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width - 1, this.Height - 1));

    var font = this.Font;
    var half = this.Height / 2;
    g.DrawText(Strings.WebViewUnavailable, font, this.ForeColor, new Rectangle(0, 0, this.Width, half), ContentAlignment.BottomCenter);
    if (_url is { Length: > 0 } url)
      g.DrawText(url, font, theme.DisabledText, new Rectangle(0, half, this.Width, this.Height - half), ContentAlignment.TopCenter);
  }
}
