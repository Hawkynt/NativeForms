using System.Drawing;
using System.Text.Json;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// Hosts the platform's own browser engine as a child control — WebView2 on Windows, WebKitGTK on GTK, WKWebView on macOS —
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
/// <see cref="Navigate(string)"/> shows up in <see cref="Url"/> only when <see cref="Navigated"/> is raised.
/// </para>
/// <para>
/// Only absolute <c>http</c>, <c>https</c> and <c>file</c> addresses are accepted; anything else
/// (relative paths, <c>javascript:</c>, <c>data:</c>, …) throws <see cref="ArgumentException"/>. Use
/// <see cref="NavigateToString"/> for generated HTML.
/// </para>
/// <para>
/// <see cref="Print"/>, <see cref="ExecuteScriptAsync(string, CancellationToken)"/> and <see cref="ZoomFactor"/>
/// may be used before the control is realized: a print waits for the first loaded document, a script runs once
/// the engine is attached, and the zoom is applied as it attaches.
/// </para>
/// </remarks>
[DesignerCategory("Data and visualization")]
public class WebView : OwnerDrawnControl {
  private static readonly object _documentCompletedEvent = new();
  private static readonly object _newWindowEvent = new();
  private static readonly object _progressChangedEvent = new();
  private static readonly object _downloadStartingEvent = new();
  private static readonly object _webMessageReceivedEvent = new();
  private static readonly object _statusTextChangedEvent = new();

  /// <summary>The prefix of the messages the view's own page scripts send; a page's other messages go to <see cref="WebMessageReceived"/>.</summary>
  private const string _OwnMessage = "\u0001nf:";

  /// <summary>What the view's script bridge carries; each part adds its script to every document.</summary>
  [Flags]
  private enum Bridge : byte {
    None = 0,

    /// <summary><see cref="WebMessageReceived"/> has a handler: <c>window.nativeForms.postMessage</c>.</summary>
    Messages = 1,

    /// <summary><see cref="StatusText"/> is followed: the link under the pointer and <c>window.status</c>.</summary>
    Status = 2,

    /// <summary><see cref="ObjectForScripting"/> is set: <c>window.external</c>.</summary>
    External = 4,
  }
  private static readonly object _canGoBackChangedEvent = new();
  private static readonly object _canGoForwardChangedEvent = new();

  /// <summary>What the page may not do; none by default, as in the Windows Forms <c>WebBrowser</c>.</summary>
  [Flags]
  private enum Restrictions : byte {
    None = 0,
    Navigation = 1,
    ExternalDrop = 2,
    ContextMenu = 4,
    ScriptDialogs = 8,
    ScrollBars = 16,
    Shortcuts = 32,

    /// <summary>The ones the document script enforces; navigation is the core's own.</summary>
    Document = ExternalDrop | ContextMenu | ScriptDialogs | ScrollBars | Shortcuts,
  }

  private IWebViewPeer? _web;
  private string? _url;
  private string? _html;
  private string _title = string.Empty;
  private bool _engineFailed;
  private bool _reportedUnavailable;
  private bool _documentLoaded;
  private bool _printPending;
  private bool _hostNavigation;
  private bool _busy;
  private bool _canGoBack;
  private bool _canGoForward;
  private Restrictions _restrictions;
  private Bridge _bridge;
  private bool _messagesOpen;
  private string _status = string.Empty;
  private object? _objectForScripting;
  private Dictionary<string, Action<string>>? _channels;
  private double _zoom = 1.0;
  private List<ScriptRequest>? _scripts;
  private (byte[]? PostData, string? Headers)? _request;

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

  /// <summary>
  /// The address shown, or <see langword="null"/> for none. Before realization (and on the placeholder) it is
  /// the requested address; with an engine attached it is the address last reported by
  /// <see cref="Navigated"/>. Setting it is <see cref="Navigate(string)"/>.
  /// </summary>
  /// <exception cref="ArgumentException">The address is not an absolute http, https or file address.</exception>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public string? Url {
    get => _url;
    set => this.Navigate(value!);
  }

  /// <summary>The loaded document's title, or an empty string.</summary>
  public string DocumentTitle => _title;

  /// <summary>
  /// How much larger than the engine's own size the page's content is drawn: 1 (the default) is the size the
  /// engine picks for the display, so the content already follows the display's DPI by itself. Engines clamp to
  /// their own range (WebView2 0.25–5). The form's <see cref="Form.AutoScaleMode"/> scaling multiplies it, except
  /// for <see cref="AutoScaleMode.Dpi"/>, which every engine already follows.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a positive finite number.</exception>
  public double ZoomFactor {
    get => _zoom;
    set {
      if (!(double.IsFinite(value) && value > 0))
        throw new ArgumentOutOfRangeException(nameof(value), value, "The zoom factor must be a positive finite number.");

      if (value == _zoom)
        return;

      _zoom = value;
      _web?.SetZoomFactor(value);
    }
  }

  /// <summary>
  /// Whether the page may navigate on its own — a clicked link, a form, a script, a redirect it starts later —
  /// and open new windows. When <see langword="false"/>, only the navigations this control starts
  /// (<see cref="Navigate(string)"/>, <see cref="NavigateToString"/>, the history and <see cref="Reload"/>) go ahead;
  /// the page's own are cancelled without raising <see cref="Navigating"/>, and <see cref="NewWindow"/> is not raised.
  /// </summary>
  public bool AllowNavigation {
    get => (_restrictions & Restrictions.Navigation) == 0;
    set => this.Restrict(Restrictions.Navigation, !value);
  }

  /// <summary>
  /// Whether a file dragged onto the view from outside may be dropped: when <see langword="false"/>, dropping a
  /// file neither opens it nor reaches the page. Drags inside the page are not affected.
  /// </summary>
  public bool AllowExternalDrop {
    get => (_restrictions & Restrictions.ExternalDrop) == 0;
    set => this.Restrict(Restrictions.ExternalDrop, !value);
  }

  /// <summary>Whether a right-click (or the menu key) opens the engine's own context menu.</summary>
  public bool ContextMenuEnabled {
    get => (_restrictions & Restrictions.ContextMenu) == 0;
    set => this.Restrict(Restrictions.ContextMenu, !value);
  }

  /// <summary>
  /// Whether the page's <c>alert</c>, <c>confirm</c> and <c>prompt</c> show dialogs. When <see langword="false"/>
  /// they return at once — <c>confirm</c> with <see langword="false"/>, <c>prompt</c> with <see langword="null"/>.
  /// </summary>
  public bool ScriptDialogsEnabled {
    get => (_restrictions & Restrictions.ScriptDialogs) == 0;
    set => this.Restrict(Restrictions.ScriptDialogs, !value);
  }

  /// <summary>Whether the page shows scroll bars and can be scrolled when it is larger than the view.</summary>
  public bool ScrollBarsEnabled {
    get => (_restrictions & Restrictions.ScrollBars) == 0;
    set => this.Restrict(Restrictions.ScrollBars, !value);
  }

  /// <summary>
  /// Whether the engine's browser shortcuts work — reload (F5, Ctrl+R), print (Ctrl+P), find (Ctrl+F, F3), zoom
  /// (Ctrl+plus, Ctrl+minus, Ctrl+0), history (Alt+Left, Alt+Right) and the developer tools. Editing keys such as
  /// Ctrl+C and Ctrl+V always work, and the page still sees every key.
  /// </summary>
  public bool ShortcutsEnabled {
    get => (_restrictions & Restrictions.Shortcuts) == 0;
    set => this.Restrict(Restrictions.Shortcuts, !value);
  }

  /// <summary>Whether there is a history entry behind the current one; <see langword="false"/> without an engine.</summary>
  public bool CanGoBack => _web?.CanGoBack == true;

  /// <summary>Whether there is a history entry ahead of the current one; <see langword="false"/> without an engine.</summary>
  public bool CanGoForward => _web?.CanGoForward == true;

  /// <summary>
  /// Whether a document has loaded in the attached engine, so scripts and <see cref="Print"/> see it: from the
  /// first <see cref="Navigated"/> on. Always <see langword="false"/> without an engine.
  /// </summary>
  public bool IsDocumentLoaded => _documentLoaded && _web is not null;

  /// <summary>
  /// Whether a document is loading: from the moment a navigation is requested or the page starts one until it
  /// loaded, failed or was stopped. Always <see langword="false"/> without an engine.
  /// </summary>
  public bool IsBusy => _busy && _web is not null;

  /// <summary>
  /// The version of the browser engine a view hosts — WebView2's browser version on Windows, WebKitGTK's on GTK,
  /// WebKit.framework's on macOS — or <see langword="null"/> without an engine or when it cannot tell.
  /// </summary>
  public static string? EngineVersion => (Application.Current ?? BackendRegistry.TryResolve())?.WebViewVersion;

  /// <summary>
  /// What the page shows as its status: the address of the link under the pointer, or the text a script put in
  /// <c>window.status</c>; empty when there is none. Reading it (or subscribing to <see cref="StatusTextChanged"/>)
  /// starts following it, so the first read may come before the page reported anything.
  /// </summary>
  public string StatusText {
    get {
      this.Open(Bridge.Status);
      return _status;
    }
  }

  /// <summary>Raised when <see cref="StatusText"/> changed.</summary>
  public event EventHandler? StatusTextChanged {
    add {
      this.AddHandler(_statusTextChangedEvent, value);
      this.Open(Bridge.Status);
    }
    remove => this.RemoveHandler(_statusTextChangedEvent, value);
  }

  /// <summary>
  /// Raised with every message a page sends with <c>window.nativeForms.postMessage(text)</c>. Pages get that function
  /// once a handler is attached; any page the view shows can call it, so treat a message as input from the page.
  /// </summary>
  public event EventHandler<WebViewMessageReceivedEventArgs>? WebMessageReceived {
    add {
      this.AddHandler(_webMessageReceivedEvent, value);
      this.Open(Bridge.Messages);
    }
    remove => this.RemoveHandler(_webMessageReceivedEvent, value);
  }

  /// <summary>
  /// Hands the page's messages on the channel <paramref name="name"/> to <paramref name="receiver"/>, or stops when it
  /// is <see langword="null"/>. Pages send them with <c>window.nativeForms.postChannel(name, text)</c>, which they get
  /// once a channel is set; such messages never reach <see cref="WebMessageReceived"/>. A component that talks to
  /// its own page scripts (the compatibility package's HTML document) keeps its messages apart this way; any page
  /// the view shows can send on any channel, so treat a message as input from the page.
  /// </summary>
  public void SetMessageChannel(string name, Action<string>? receiver) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    if (receiver is null) {
      _channels?.Remove(name);
      return;
    }

    (_channels ??= new(StringComparer.Ordinal))[name] = receiver;
    this.Open(Bridge.Messages);
  }

  /// <summary>
  /// The object a page reaches as <c>window.external</c>, or <see langword="null"/> for none. A call
  /// <c>window.external.Name(arguments)</c> runs the object's <see cref="IScriptObject.InvokeScriptMember"/> on the UI
  /// thread and returns a promise of the result; it is rejected with the error's message when the object is no
  /// <see cref="IScriptObject"/> or the method throws. Mark the class <see cref="ScriptObjectAttribute"/> to have its
  /// public methods callable. Every page the view shows can call it.
  /// </summary>
  public object? ObjectForScripting {
    get => _objectForScripting;
    set {
      _objectForScripting = value;
      if (value is not null)
        this.Open(Bridge.External);
    }
  }

  /// <summary>Raised when <see cref="CanGoBack"/> changed, after the navigation that changed it.</summary>
  public event EventHandler? CanGoBackChanged {
    add => this.AddHandler(_canGoBackChangedEvent, value);
    remove => this.RemoveHandler(_canGoBackChangedEvent, value);
  }

  /// <summary>Raised when <see cref="CanGoForward"/> changed, after the navigation that changed it.</summary>
  public event EventHandler? CanGoForwardChanged {
    add => this.AddHandler(_canGoForwardChangedEvent, value);
    remove => this.RemoveHandler(_canGoForwardChangedEvent, value);
  }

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

  /// <summary>
  /// Raised once per top-level document that finished loading, with its address, right after
  /// <see cref="Navigated"/>: <see cref="Url"/> holds the address, and scripts and <see cref="Print"/> see the document.
  /// </summary>
  public event EventHandler<WebViewNavigatedEventArgs>? DocumentCompleted {
    add => this.AddHandler(_documentCompletedEvent, value);
    remove => this.RemoveHandler(_documentCompletedEvent, value);
  }

  /// <summary>
  /// Raised when the page asks for a new window (<c>target="_blank"</c>, <c>window.open</c>). No window opens:
  /// unless a handler sets <see cref="System.ComponentModel.CancelEventArgs.Cancel"/>, the address loads in this
  /// view. Not raised while <see cref="AllowNavigation"/> is <see langword="false"/>, which drops the request.
  /// </summary>
  public event EventHandler<WebViewNewWindowEventArgs>? NewWindow {
    add => this.AddHandler(_newWindowEvent, value);
    remove => this.RemoveHandler(_newWindowEvent, value);
  }

  /// <summary>
  /// Raised as a top-level load progresses, out of a maximum of 100: 0 as it starts and 100 as it ends. WebKitGTK
  /// and WKWebView report the steps in between as well; WebView2 reports only the two ends.
  /// </summary>
  public event EventHandler<WebViewProgressChangedEventArgs>? ProgressChanged {
    add => this.AddHandler(_progressChangedEvent, value);
    remove => this.RemoveHandler(_progressChangedEvent, value);
  }

  /// <summary>
  /// Raised before the engine downloads a file instead of showing it: a response of a type it cannot show (and on
  /// WebView2 also one the server marked as an attachment). Set <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to refuse it; otherwise the engine
  /// downloads it as it does by itself (WebView2 and WebKitGTK into the user's download folder; WKWebView stops at
  /// the response, as it does without a download delegate).
  /// </summary>
  public event EventHandler<WebViewDownloadStartingEventArgs>? DownloadStarting {
    add => this.AddHandler(_downloadStartingEvent, value);
    remove => this.RemoveHandler(_downloadStartingEvent, value);
  }

  /// <summary>Loads <paramref name="url"/>, an absolute http, https or file address.</summary>
  /// <exception cref="ArgumentException">The address is empty, relative, or of another scheme.</exception>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void Navigate(string url) {
    this.ThrowIfDisposed();
    Validate(url);
    _html = null;
    _request = null;
    if (_web is { } web) {
      _hostNavigation = _busy = true;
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

  /// <summary>
  /// Loads <paramref name="url"/>, an absolute http, https or file address, with a request of the caller's: a POST of
  /// <paramref name="postData"/> when it is not <see langword="null"/>, else a GET, carrying
  /// <paramref name="additionalHeaders"/> — <c>Name: value</c> lines separated by CR LF, as in an HTTP request — when
  /// it is not <see langword="null"/>. Without either it is <see cref="Navigate(string)"/>.
  /// </summary>
  /// <remarks>
  /// WebView2 and WKWebView send the request as it is. WebKitGTK has no way to give a navigation a body: there the
  /// body is posted as the fields of a form (<c>application/x-www-form-urlencoded</c>, the form encoding Windows Forms
  /// applications post), and the headers go along with a GET only.
  /// </remarks>
  /// <exception cref="ArgumentException">The address is empty, relative, or of another scheme.</exception>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void Navigate(string url, byte[]? postData, string? additionalHeaders) {
    if (postData is null && string.IsNullOrEmpty(additionalHeaders)) {
      this.Navigate(url);
      return;
    }

    this.ThrowIfDisposed();
    Validate(url);
    _html = null;
    if (_web is { } web) {
      _request = null;
      _hostNavigation = _busy = true;
      web.Navigate(url, postData, additionalHeaders);
      return;
    }

    _url = url;
    _request = new(postData, additionalHeaders);
    if (!this.IsRealized)
      return;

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
    _request = null;
    if (_web is { } web) {
      _hostNavigation = _busy = true;
      web.NavigateToString(html);
    } else if (this.IsRealized)
      this.OnNavigationFailed(new(string.Empty, WebViewError.EngineUnavailable));
  }

  /// <summary>Moves one entry back in the history; a no-op when <see cref="CanGoBack"/> is <see langword="false"/>.</summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void GoBack() {
    this.ThrowIfDisposed();
    if (_web is { CanGoBack: true } web) {
      _hostNavigation = _busy = true;
      web.GoBack();
    }
  }

  /// <summary>Moves one entry forward in the history; a no-op when <see cref="CanGoForward"/> is <see langword="false"/>.</summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void GoForward() {
    this.ThrowIfDisposed();
    if (_web is { CanGoForward: true } web) {
      _hostNavigation = _busy = true;
      web.GoForward();
    }
  }

  /// <summary>Reloads the current document; a no-op without an engine.</summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void Reload() {
    this.ThrowIfDisposed();
    if (_web is not { } web)
      return;

    _hostNavigation = _busy = true;
    web.Reload();
  }

  /// <summary>Stops the load in progress; a no-op without an engine or when nothing is loading.</summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void Stop() {
    this.ThrowIfDisposed();
    _busy = false;
    _web?.Stop();
  }

  /// <summary>
  /// Opens the engine's own print UI for the current document. Before a document has loaded — and before the
  /// control is realized — the request waits and the UI opens once the next document has loaded. A no-op on the
  /// placeholder.
  /// </summary>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public void Print() {
    this.ThrowIfDisposed();
    if (this.IsRealized && _web is null)
      return;

    if (_web is { } web && _documentLoaded) {
      web.Print();
      return;
    }

    _printPending = true;
  }

  /// <summary>
  /// Runs <paramref name="script"/> in the current document and returns its completion value as JSON —
  /// <c>"null"</c> for <c>undefined</c> and for values JSON cannot express. A script requested before the
  /// control is realized runs once the engine is attached. The task completes on the UI thread.
  /// </summary>
  /// <param name="script">The JavaScript to run, e.g. <c>"document.title"</c>.</param>
  /// <param name="cancellationToken">Cancels the wait for the result; the engine may still run the script.</param>
  /// <returns>
  /// The result as JSON. The task faults with <see cref="WebViewScriptException"/> when the script throws or the
  /// engine cannot run it, with <see cref="InvalidOperationException"/> on the placeholder (no engine), and is
  /// cancelled when the control is disposed or loses its engine before the result arrives.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="script"/> is <see langword="null"/>.</exception>
  /// <exception cref="ObjectDisposedException">The control was disposed.</exception>
  public Task<string> ExecuteScriptAsync(string script, CancellationToken cancellationToken = default) {
    this.ThrowIfDisposed();
    ArgumentNullException.ThrowIfNull(script);
    if (cancellationToken.IsCancellationRequested)
      return Task.FromCanceled<string>(cancellationToken);

    if (this.IsRealized && _web is null)
      return Task.FromException<string>(new InvalidOperationException(Strings.WebViewUnavailable));

    var request = new ScriptRequest(script);
    if (cancellationToken.CanBeCanceled)
      request.Registration = cancellationToken.Register(static (state, token) => ((ScriptRequest)state!).Completion.TrySetCanceled(token), request);

    (_scripts ??= []).Add(request);
    if (_web is { } web)
      this.Send(web, request);

#if NETFRAMEWORK && !NET46_OR_GREATER
    // .NET Framework 4.5 cannot ask the completion source to run continuations asynchronously, so the
    // caller is handed a task that completes on the thread pool rather than on the platform's thread.
    return request.Completion.Task.ContinueWith(static t => t, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
#else
    return request.Completion.Task;
#endif
  }

  /// <summary>Hands a script to the engine; its answer comes back through the backend's queue, on the UI thread.</summary>
  private void Send(IWebViewPeer web, ScriptRequest request) {
    request.Sent = true;
    if (request.Completion.Task.IsCompleted) {
      this.Forget(request);
      return;
    }

    var backend = this.Backend;
    web.ExecuteScript(request.Script, (json, error) => {
      if (backend is null)
        this.Finish(request, json, error);
      else
        backend.Post(() => this.Finish(request, json, error));
    });
  }

  private void Finish(ScriptRequest request, string? json, Exception? error) {
    this.Forget(request);
    if (error is not null)
      request.Completion.TrySetException(error);
    else
      request.Completion.TrySetResult(string.IsNullOrEmpty(json) ? "null" : json);
  }

  private void Forget(ScriptRequest request) {
    _scripts?.Remove(request);
    request.Registration.Dispose();
  }

  /// <summary>Ends every script that is waiting — those already with the engine, or all of them.</summary>
  private void CancelScripts(bool sentOnly) {
    if (_scripts is not { Count: > 0 } scripts)
      return;

    for (var i = scripts.Count - 1; i >= 0; --i) {
      var request = scripts[i];
      if (sentOnly && !request.Sent)
        continue;

      scripts.RemoveAt(i);
      request.Registration.Dispose();
      request.Completion.TrySetCanceled();
    }
  }

  /// <summary>Faults every waiting script: there is no engine to run it.</summary>
  private void FailScripts() {
    if (_scripts is not { Count: > 0 } scripts)
      return;

    _scripts = null;
    foreach (var request in scripts) {
      request.Registration.Dispose();
      request.Completion.TrySetException(new InvalidOperationException(Strings.WebViewUnavailable));
    }
  }

  /// <inheritdoc/>
  /// <remarks>Scales the zoom along with the layout, except for <see cref="AutoScaleMode.Dpi"/>: every engine
  /// already draws at the display's DPI, so zooming as well would scale the content twice.</remarks>
  protected override void ScaleControl(SizeF factor) {
    base.ScaleControl(factor);
    if (this.FindForm() is not { AutoScaleMode: AutoScaleMode.Dpi })
      this.ZoomFactor = _zoom * factor.Height;
  }

  /// <summary>Raises <see cref="Navigating"/>.</summary>
  protected virtual void OnNavigating(WebViewNavigatingEventArgs e) => this.Navigating?.Invoke(this, e);

  /// <summary>Raises <see cref="Navigated"/>.</summary>
  protected virtual void OnNavigated(WebViewNavigatedEventArgs e) => this.Navigated?.Invoke(this, e);

  /// <summary>Raises <see cref="NavigationFailed"/>.</summary>
  protected virtual void OnNavigationFailed(WebViewNavigationFailedEventArgs e) => this.NavigationFailed?.Invoke(this, e);

  /// <summary>Raises <see cref="DocumentTitleChanged"/>.</summary>
  protected virtual void OnDocumentTitleChanged(EventArgs e) => this.DocumentTitleChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="DocumentCompleted"/>.</summary>
  protected virtual void OnDocumentCompleted(WebViewNavigatedEventArgs e)
      => (this.GetHandler(_documentCompletedEvent) as EventHandler<WebViewNavigatedEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="NewWindow"/>.</summary>
  protected virtual void OnNewWindow(WebViewNewWindowEventArgs e)
      => (this.GetHandler(_newWindowEvent) as EventHandler<WebViewNewWindowEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="ProgressChanged"/>.</summary>
  protected virtual void OnProgressChanged(WebViewProgressChangedEventArgs e)
      => (this.GetHandler(_progressChangedEvent) as EventHandler<WebViewProgressChangedEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="DownloadStarting"/>.</summary>
  protected virtual void OnDownloadStarting(WebViewDownloadStartingEventArgs e)
      => (this.GetHandler(_downloadStartingEvent) as EventHandler<WebViewDownloadStartingEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="StatusTextChanged"/>.</summary>
  protected virtual void OnStatusTextChanged(EventArgs e) => (this.GetHandler(_statusTextChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raises <see cref="WebMessageReceived"/>.</summary>
  protected virtual void OnWebMessageReceived(WebViewMessageReceivedEventArgs e)
      => (this.GetHandler(_webMessageReceivedEvent) as EventHandler<WebViewMessageReceivedEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CanGoBackChanged"/>.</summary>
  protected virtual void OnCanGoBackChanged(EventArgs e) => (this.GetHandler(_canGoBackChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raises <see cref="CanGoForwardChanged"/>.</summary>
  protected virtual void OnCanGoForwardChanged(EventArgs e) => (this.GetHandler(_canGoForwardChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raises the history events for whichever of <see cref="CanGoBack"/> and <see cref="CanGoForward"/> changed since last time.</summary>
  private void ReportHistory() {
    var back = this.CanGoBack;
    var forward = this.CanGoForward;
    var backChanged = back != _canGoBack;
    var forwardChanged = forward != _canGoForward;
    (_canGoBack, _canGoForward) = (back, forward);
    if (backChanged)
      this.OnCanGoBackChanged(EventArgs.Empty);
    if (forwardChanged && !this.IsDisposed)
      this.OnCanGoForwardChanged(EventArgs.Empty);
  }

  /// <summary>Turns one restriction on or off, and brings an attached engine's documents in line.</summary>
  private void Restrict(Restrictions restriction, bool on) {
    var restrictions = on ? _restrictions | restriction : _restrictions & ~restriction;
    if (restrictions == _restrictions)
      return;

    _restrictions = restrictions;
    if ((restriction & Restrictions.Document) != 0 && _web is { } web)
      this.ApplyDocumentScript(web, _documentLoaded, restrictionsChanged: true);
  }

  /// <summary>Adds a part to the script bridge, once, and brings an attached engine's documents in line.</summary>
  private void Open(Bridge part) {
    if ((_bridge & part) != 0)
      return;

    _bridge |= part;
    if (_web is not { } web)
      return;

    this.OpenMessages(web);
    this.ApplyDocumentScript(web, _documentLoaded);
  }

  /// <summary>Opens the engine's message channel, the first time the bridge needs it.</summary>
  private void OpenMessages(IWebViewPeer web) {
    if (_messagesOpen || _bridge == Bridge.None)
      return;

    _messagesOpen = true;
    web.EnableMessages();
  }

  /// <summary>
  /// Hands the engine the script every document starts with — the document restrictions and the script bridge's
  /// parts — and runs it in the current document. Each part is safe to run twice; when the restrictions changed,
  /// the current document gets their script even with none left, which lifts the last one.
  /// </summary>
  private void ApplyDocumentScript(IWebViewPeer web, bool inCurrentDocument, bool restrictionsChanged = false) {
    var restrictions = _restrictions & Restrictions.Document;
    var script = restrictions == Restrictions.None ? string.Empty : DocumentScript(restrictions);
    var current = restrictions == Restrictions.None && restrictionsChanged ? DocumentScript(restrictions) : script;
    var bridge = string.Empty;
    if (_bridge != Bridge.None)
      bridge += BridgeScript;
    if ((_bridge & Bridge.Status) != 0)
      bridge += StatusScript;
    if ((_bridge & Bridge.External) != 0)
      bridge += ExternalScript;

    script += bridge;
    current += bridge;
    web.SetDocumentScript(script.Length == 0 ? null : script);
    if (inCurrentDocument && current.Length > 0)
      web.ExecuteScript(current, static (_, _) => { });
  }

  /// <summary><c>window.nativeForms.postMessage(text)</c> over the engine's own channel: WebView2's or WebKit's.</summary>
  private const string BridgeScript = "(function(w){if(w.nativeForms&&w.nativeForms.postMessage)return;"
    + "w.nativeForms={postMessage:function(m){m=String(m);var c=w.chrome&&w.chrome.webview,k=w.webkit&&w.webkit.messageHandlers&&w.webkit.messageHandlers.nativeForms;"
    + "if(c)c.postMessage(m);else if(k)k.postMessage(m);},"
    + "postChannel:function(n,m){this.postMessage('" + _OwnMessage + "c:'+String(n).replace(/\\n/g,' ')+'\\n'+String(m));}};})(window);";

  /// <summary>Reports the link under the pointer and what a script writes to <c>window.status</c>.</summary>
  private const string StatusScript = "(function(w){var n=w.nativeForms;if(n._status)return;n._status=1;var d=w.document,l='';"
    + "function s(t){t=t==null?'':String(t);if(t!==l){l=t;n.postMessage('" + _OwnMessage + "s:'+t);}}"
    + "function link(t){for(;t&&t!==d;t=t.parentNode)if((t.tagName==='A'||t.tagName==='AREA')&&t.href)return String(t.href);return '';}"
    + "d.addEventListener('mouseover',function(e){s(link(e.target));},true);"
    + "d.addEventListener('mouseout',function(e){if(!link(e.relatedTarget))s('');},true);"
    + "try{Object.defineProperty(w,'status',{configurable:true,get:function(){return l;},set:function(v){s(v);}});}catch(x){}})(window);";

  /// <summary>
  /// <c>window.external</c>: any member is a function that sends the call to the host and returns a promise its
  /// answer settles.
  /// </summary>
  private const string ExternalScript = "(function(w){var n=w.nativeForms;if(n._settle)return;var p={},i=0;"
    + "n._settle=function(id,ok,v){var c=p[id];if(!c)return;delete p[id];if(ok)c[0](v);else c[1](new Error(v));};"
    + "var x=new Proxy({},{get:function(t,k){if(typeof k!=='string'||k==='then'||k==='toJSON')return undefined;"
    + "return function(){var a=Array.prototype.slice.call(arguments),id=++i;return new Promise(function(r,j){p[id]=[r,j];"
    + "n.postMessage('" + _OwnMessage + "x:'+JSON.stringify([id,k,a]));});};}});"
    + "try{Object.defineProperty(w,'external',{configurable:true,get:function(){return x;}});}catch(e){try{w.external=x;}catch(f){}}})(window);";

  /// <summary>
  /// The script behind the document restrictions. Run once, it installs listeners that read the current set from
  /// <c>window.__nativeForms</c>; run again, it only swaps the set, so it is safe at document start and on change.
  /// </summary>
  private static string DocumentScript(Restrictions restrictions) {
    static string Flag(Restrictions all, Restrictions one) => (all & one) != 0 ? "true" : "false";
    return "(function(o){var w=window,d=document,s=w.__nativeForms;"
      + "function files(e){var t=e.dataTransfer&&e.dataTransfer.types;return !!t&&Array.prototype.indexOf.call(t,'Files')>=0;}"
      + "function scroll(){var e=d.getElementById('__nativeFormsNoScroll');"
      + "if(s.o.s){if(!e&&d.documentElement){e=d.createElement('style');e.id='__nativeFormsNoScroll';e.textContent='html,body{overflow:hidden!important}';d.documentElement.appendChild(e);}}"
      + "else if(e)e.parentNode.removeChild(e);}"
      + "if(!s){s=w.__nativeForms={a:w.alert,c:w.confirm,p:w.prompt,o:o};"
      + "w.addEventListener('contextmenu',function(e){if(s.o.m)e.preventDefault();},true);"
      + "w.addEventListener('dragover',function(e){if(s.o.d&&files(e))e.preventDefault();});"
      + "w.addEventListener('drop',function(e){if(s.o.d&&files(e))e.preventDefault();});"
      + "w.addEventListener('keydown',function(e){if(!s.o.k)return;var k=e.key||'',c=e.ctrlKey||e.metaKey;"
      + "if(/^(F3|F5|F12|BrowserBack|BrowserForward|BrowserRefresh|BrowserHome|BrowserSearch)$/.test(k)||c&&/^[rpfgu=+0-]$/i.test(k)"
      + "||c&&e.shiftKey&&/^[ijr]$/i.test(k)||e.altKey&&/^(ArrowLeft|ArrowRight|Home)$/.test(k))e.preventDefault();},true);"
      + "d.addEventListener('DOMContentLoaded',scroll);}"
      + "s.o=o;"
      + "w.alert=o.j?function(){}:s.a;w.confirm=o.j?function(){return false;}:s.c;w.prompt=o.j?function(){return null;}:s.p;"
      + "scroll();})({"
      + "m:" + Flag(restrictions, Restrictions.ContextMenu)
      + ",d:" + Flag(restrictions, Restrictions.ExternalDrop)
      + ",j:" + Flag(restrictions, Restrictions.ScriptDialogs)
      + ",s:" + Flag(restrictions, Restrictions.ScrollBars)
      + ",k:" + Flag(restrictions, Restrictions.Shortcuts)
      + "});";
  }

  /// <summary>Whether <paramref name="url"/> is an address <see cref="Navigate(string)"/> accepts.</summary>
  private static bool IsNavigable(string url) {
    try {
      Validate(url);
      return true;
    } catch (ArgumentException) {
      return false;
    }
  }

  /// <summary>Tears the engine down and removes the control from its parent; every later command throws
  /// <see cref="ObjectDisposedException"/>.</summary>
  protected override void Dispose(bool disposing) {
    if (disposing && !this.IsDisposed) {
      _printPending = false;
      this.CancelScripts(sentOnly: false);
    }

    base.Dispose(disposing);
  }

  private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(this.IsDisposed || this.Disposing, this);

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
      web.NewWindowRequested += this.OnPeerNewWindowRequested;
      web.ProgressChanged += this.OnPeerProgressChanged;
      web.DownloadStarting += this.OnPeerDownloadStarting;
      web.MessageReceived += this.OnPeerMessageReceived;
      return web;
    }

    return base.CreatePeer(backend);
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    if (_web is { } web) {
      if (_zoom != 1.0)
        web.SetZoomFactor(_zoom);

      this.OpenMessages(web);
      if ((_restrictions & Restrictions.Document) != 0 || _bridge != Bridge.None)
        this.ApplyDocumentScript(web, inCurrentDocument: false);

      // The buffered request, html first because it is always the later of the two (Navigate clears it).
      _hostNavigation = _html is not null || _url is not null;
      if (_html is { } html)
        web.NavigateToString(html);
      else if (_url is { } url && _request is { } request)
        web.Navigate(url, request.PostData, request.Headers);
      else if (_url is { } plain)
        web.Navigate(plain);
      _request = null;

      if (_scripts is { } scripts)
        foreach (var request in scripts.ToArray())
          if (!request.Sent)
            this.Send(web, request);

      return;
    }

    // The placeholder: nothing will ever be printed or run.
    _printPending = false;
    this.FailScripts();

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
      web.NewWindowRequested -= this.OnPeerNewWindowRequested;
      web.ProgressChanged -= this.OnPeerProgressChanged;
      web.DownloadStarting -= this.OnPeerDownloadStarting;
      web.MessageReceived -= this.OnPeerMessageReceived;
      _web = null;
    }

    // The engine's answers die with it; a script still queued runs on the next engine.
    _documentLoaded = false;
    _hostNavigation = _busy = _messagesOpen = false;
    (_canGoBack, _canGoForward) = (false, false);
    this.CancelScripts(sentOnly: true);

    base.OnUnrealized();
  }

  private void OnPeerNavigating(object? sender, WebViewNavigatingEventArgs e) {
    // The page's own navigation while it may not navigate: refused before anyone hears of it.
    if (!_hostNavigation && (_restrictions & Restrictions.Navigation) != 0) {
      e.Cancel = true;
      return;
    }

    this.OnNavigating(e);
    if (e.Cancel) {
      _hostNavigation = false;
      return;
    }

    _busy = true;
    this.SetStatus(string.Empty);
  }

  /// <summary>A message from the page: the view's own (status, <c>window.external</c>) or one for <see cref="WebMessageReceived"/>.</summary>
  private void OnPeerMessageReceived(object? sender, WebViewMessageReceivedEventArgs e) {
    var message = e.Message;
    if (!message.StartsWith(_OwnMessage, StringComparison.Ordinal)) {
      this.OnWebMessageReceived(e);
      return;
    }

    var kind = message.AsSpan(_OwnMessage.Length);
    if (kind.StartsWith("s:"))
      this.SetStatus(kind[2..].ToString());
    else if (kind.StartsWith("x:"))
      this.CallExternal(kind[2..].ToString());
    else if (kind.StartsWith("c:") && kind.IndexOf('\n') is var end and > 2
        && _channels is { } channels && channels.TryGetValue(kind[2..end].ToString(), out var receiver))
      receiver(kind[(end + 1)..].ToString());
  }

  private void SetStatus(string status) {
    if (string.Equals(status, _status, StringComparison.Ordinal))
      return;

    _status = status;
    this.OnStatusTextChanged(EventArgs.Empty);
  }

  /// <summary>Runs a page's <c>window.external</c> call — <c>[id, name, [arguments]]</c> — and settles its promise with the answer.</summary>
  private void CallExternal(string call) {
    long id;
    string name;
    string[] arguments;
    try {
      using var document = JsonDocument.Parse(call);
      var root = document.RootElement;
      id = root[0].GetInt64();
      name = root[1].GetString() ?? string.Empty;
      arguments = [.. root[2].EnumerateArray().Select(static a => a.GetRawText())];
    } catch (Exception exception) when (exception is JsonException or InvalidOperationException or IndexOutOfRangeException or FormatException) {
      return; // not a call the bridge sent
    }

    string answer;
    try {
      answer = _objectForScripting is IScriptObject target
        ? "true," + target.InvokeScriptMember(name, arguments)
        : "false," + ScriptValue.FromString(_objectForScripting is null ? "The host offers no object for scripting." : "The host's object for scripting has no members a page can call.");
    } catch (Exception exception) {
      // The page's call fails as it did under Internet Explorer: the caller sees the error.
      answer = "false," + ScriptValue.FromString(exception.Message);
    }

    _web?.ExecuteScript("window.nativeForms&&window.nativeForms._settle&&window.nativeForms._settle(" + id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + answer + ");", static (_, _) => { });
  }

  private void OnPeerNavigated(object? sender, WebViewNavigatedEventArgs e) {
    _url = e.Url;
    _html = null;
    _documentLoaded = true;
    _hostNavigation = _busy = false;
    this.OnNavigated(e);
    if (this.IsDisposed)
      return;

    this.ReportHistory();
    if (this.IsDisposed)
      return;

    this.OnDocumentCompleted(e);
    if (!_printPending || this.Backend is not { } backend)
      return;

    // Not from inside the engine's own load callback: a print UI may run a nested loop.
    _printPending = false;
    backend.Post(this.PrintLoadedDocument);
  }

  private void PrintLoadedDocument() {
    if (!this.IsDisposed && _documentLoaded)
      _web?.Print();
  }

  private void OnPeerNewWindowRequested(object? sender, WebViewNewWindowEventArgs e) {
    if ((_restrictions & Restrictions.Navigation) != 0)
      return;

    this.OnNewWindow(e);
    var url = e.Url;
    if (e.Cancel || !IsNavigable(url) || this.Backend is not { } backend)
      return;

    // Not from inside the engine's own callback, which is still deciding about the window.
    backend.Post(() => {
      if (!this.IsDisposed && _web is not null)
        this.Navigate(url);
    });
  }

  private void OnPeerProgressChanged(object? sender, WebViewProgressChangedEventArgs e) => this.OnProgressChanged(e);

  private void OnPeerDownloadStarting(object? sender, WebViewDownloadStartingEventArgs e) => this.OnDownloadStarting(e);

  private void OnPeerNavigationFailed(object? sender, WebViewNavigationFailedEventArgs e) {
    _hostNavigation = _busy = false;
    if (e.Error != WebViewError.EngineUnavailable) {
      this.OnNavigationFailed(e);
      if (!this.IsDisposed)
        this.ReportHistory();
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
    g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));

    var font = this.Font;
    var half = this.Height / 2;
    g.DrawText(Strings.WebViewUnavailable, font, this.ForeColor, new Rectangle(0, 0, this.Width, half), ContentAlignment.BottomCenter);
    if (_url is { Length: > 0 } url)
      g.DrawText(url, font, theme.DisabledText, new Rectangle(0, half, this.Width, this.Height - half), ContentAlignment.TopCenter);
  }

  /// <summary>One <see cref="ExecuteScriptAsync(string, CancellationToken)"/> call, from request to result.</summary>
  private sealed class ScriptRequest(string script) {
    public readonly string Script = script;
#if NETFRAMEWORK && !NET46_OR_GREATER
    public readonly TaskCompletionSource<string> Completion = new();
#else
    public readonly TaskCompletionSource<string> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
#endif
    public CancellationTokenRegistration Registration;
    public bool Sent;
  }
}
