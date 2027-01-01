using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for a <see cref="WebView"/> (#134): a plain child window that hosts a WebView2 controller.
/// </summary>
/// <remarks>
/// <para>
/// The host is an ordinary <c>STATIC</c> child, so bounds, visibility, enabling and z-order work exactly as for
/// every other native child; WebView2 puts its own window inside it and is sized to its client area. The host
/// clips its children so it never paints over the browser.
/// </para>
/// <para>
/// Creation is asynchronous: the shared environment (<see cref="Win32WebView2"/>) and then this view's
/// controller arrive on callbacks while the message loop runs. Until then the requested navigation is
/// buffered. If either step fails the peer raises <see cref="IWebViewPeer.NavigationFailed"/> once with
/// <see cref="WebViewError.EngineUnavailable"/> and stays inert; the control swaps in its placeholder.
/// </para>
/// <para>
/// A new-window request is always marked handled, so WebView2 never opens its own popup; downloads come from
/// <c>ICoreWebView2_4::DownloadStarting</c> where the runtime has it; the document script is
/// <c>AddScriptToExecuteOnDocumentCreated</c>. WebView2 has no load progress, so progress is reported at a
/// navigation's start (0) and end (100).
/// </para>
/// <para>
/// Every handler WebView2 calls is a <see cref="Win32ComObject"/> over a small sink that points back here; the
/// sinks are cut loose on <see cref="Dispose"/>, so a late callback finds no peer and does nothing.
/// </para>
/// <para>
/// WebView2 delivers nothing while one of its callbacks is on the stack, not even a script's answer to a nested
/// message loop. So the events that only tell (a finished navigation, the title, a page's message) are raised
/// from the message loop, in order; the ones the page waits on (a starting navigation, a new window, a download)
/// are raised inside the callback.
/// </para>
/// <para>
/// Scripts run through <c>ICoreWebView2_21::ExecuteScriptWithResult</c> where the runtime has it, which tells a
/// thrown exception from a <c>null</c> result; an older runtime falls back to <c>ExecuteScript</c>, where an
/// exception reads as <c>null</c>. Printing opens the runtime's own print preview
/// (<c>ICoreWebView2_16::ShowPrintUI</c>), or <c>window.print()</c> on a runtime without it.
/// </para>
/// </remarks>
internal sealed unsafe partial class WebViewPeer : Win32ChildPeer, IWebViewPeer {
  private const int _Starting = 0;
  private const int _Completed = 1;
  private const int _Title = 2;
  private const int _NewWindow = 3;
  private const int _Download = 4;
  private const int _Message = 5;

  private static void** _eventVtable;
  private static void** _controllerVtable;
  private static void** _scriptVtable;
  private static void** _scriptWithResultVtable;
  private static void** _documentScriptVtable;

  private nint _controller;
  private nint _core;
  private nint _core4;
  private readonly long[] _tokens = new long[6];
  private Sink? _sink;
  private Queue<Action>? _deferred;
  private bool _requested;
  private bool _dead;
  private bool _disposed;
  private bool _messages;
  private bool _messagesAdded;
  private string? _pendingUrl;
  private string? _pendingHtml;
  private (byte[]? PostData, string? Headers)? _pendingRequest;
  private double _zoom = 1.0;
  private List<(string Script, Action<string?, Exception?> Completed)>? _pendingScripts;
  private string _title = string.Empty;
  private string _startingUrl = string.Empty;
  private ulong _cancelledNavigation = ulong.MaxValue;
  private string? _documentScript;
  private string? _documentScriptId;
  private int _documentScriptGeneration;

  /// <inheritdoc/>
  protected override string WindowClass => "STATIC";

  /// <inheritdoc/>
  /// <remarks>The page has its own keys.</remarks>
  private protected override bool OnKeyDownMessage(nint virtualKey) => false;

  /// <inheritdoc/>
  private protected override bool OnCharMessage(ref nint character) => true;

  /// <inheritdoc/>
  private protected override bool OnKeyUpMessage(nint virtualKey) => false;

  /// <inheritdoc/>
  protected override uint ExtraStyle => NativeMethods.WS_CLIPCHILDREN | NativeMethods.WS_TABSTOP;

  public event EventHandler<WebViewNavigatingEventArgs>? Navigating;
  public event EventHandler<WebViewNavigatedEventArgs>? Navigated;
  public event EventHandler<WebViewNavigationFailedEventArgs>? NavigationFailed;
  public event EventHandler? DocumentTitleChanged;
  public event EventHandler<WebViewNewWindowEventArgs>? NewWindowRequested;
  public event EventHandler<WebViewProgressChangedEventArgs>? ProgressChanged;
  public event EventHandler<WebViewDownloadStartingEventArgs>? DownloadStarting;
  public event EventHandler<WebViewMessageReceivedEventArgs>? MessageReceived;

  /// <inheritdoc/>
  /// <remarks><c>add_WebMessageReceived</c>, which pages reach through <c>window.chrome.webview.postMessage</c>.</remarks>
  public void EnableMessages() {
    _messages = true;
    if (_core != 0)
      this.AddMessageHandler();
  }

  private void AddMessageHandler() {
    if (_messagesAdded)
      return;

    _messagesAdded = true;
    _tokens[_Message] = this.AddHandler(NativeMethods.WV2_add_WebMessageReceived, _Message, NativeMethods.IID_ICoreWebView2WebMessageReceivedEventHandler);
  }

  /// <summary>A page's message: its text when it posted a string, else the JSON of what it posted.</summary>
  private void OnWebMessageReceived(nint args) {
    if (MessageReceived is not { } handler)
      return;

    var message = NativeMethods.ComTryGetString(args, NativeMethods.WV2_Message_TryGetWebMessageAsString)
      ?? NativeMethods.ComGetString(args, NativeMethods.WV2_Message_get_WebMessageAsJson);
    this.Defer(() => handler(this, new(message)));
  }

  /// <summary>Raises an event from the message loop, once WebView2's callback has returned.</summary>
  private void Defer(Action raise) {
    (_deferred ??= new()).Enqueue(raise);
    Win32Dispatcher.Post(this.RaiseDeferred);
  }

  private void RaiseDeferred() {
    while (!_disposed && _deferred is not null && _deferred.TryDequeue(out var raise))
      raise();
  }

  /// <summary>Whether the controller is attached — for tests that wait for the engine.</summary>
  internal bool IsEngineReady => _core != 0;

  /// <inheritdoc/>
  public string DocumentTitle => _title;

  /// <inheritdoc/>
  public bool CanGoBack => _core != 0 && NativeMethods.ComGetInt(_core, NativeMethods.WV2_get_CanGoBack, out var value) >= 0 && value != 0;

  /// <inheritdoc/>
  public bool CanGoForward => _core != 0 && NativeMethods.ComGetInt(_core, NativeMethods.WV2_get_CanGoForward, out var value) >= 0 && value != 0;

  /// <inheritdoc/>
  internal override void CreateChildHandle(nint parent, int controlId) {
    base.CreateChildHandle(parent, controlId);
    Win32Dispatcher.EnsureCreated(); // the deferred events need it, also under a loop other than Run's
    if (_requested || _dead)
      return;

    _requested = true;
    Win32WebView2.RequestEnvironment(this);
  }

  /// <inheritdoc/>
  public override void SetBounds(Rectangle bounds) {
    base.SetBounds(bounds);
    this.FitController();
  }

  /// <inheritdoc/>
  public override void SetVisible(bool visible) {
    base.SetVisible(visible);
    if (_controller != 0)
      NativeMethods.ComCallInt(_controller, NativeMethods.WV2_Controller_put_IsVisible, visible ? 1 : 0);
  }

  /// <inheritdoc/>
  public override void Focus() {
    if (_controller != 0)
      NativeMethods.ComCallInt(_controller, NativeMethods.WV2_Controller_MoveFocus, NativeMethods.COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC);
    else
      base.Focus();
  }

  /// <inheritdoc/>
  public void Navigate(string url) {
    if (_core == 0) {
      (_pendingUrl, _pendingHtml, _pendingRequest) = (url, null, null);
      return;
    }

    NativeMethods.ComCallString(_core, NativeMethods.WV2_Navigate, url);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>ICoreWebView2Environment2::CreateWebResourceRequest</c> with the body as an <c>IStream</c>, loaded by
  /// <c>ICoreWebView2_2::NavigateWithWebResourceRequest</c>; a runtime without either loads the address alone.
  /// </remarks>
  public void Navigate(string url, byte[]? postData, string? headers) {
    if (_core == 0) {
      (_pendingUrl, _pendingHtml, _pendingRequest) = (url, null, (postData, headers));
      return;
    }

    LoadRequest(_core, url, postData, headers);
  }

  private static void LoadRequest(nint core, string url, byte[]? postData, string? headers) {
    var environment = Win32WebView2.Environment;
    nint environment2 = 0, core2 = 0, stream = 0, request = 0;
    try {
      if (environment != 0 && NativeMethods.QueryInterface(environment, NativeMethods.IID_ICoreWebView2Environment2, out environment2) >= 0 && environment2 != 0
          && NativeMethods.QueryInterface(core, NativeMethods.IID_ICoreWebView2_2, out core2) >= 0 && core2 != 0) {
        if (postData is { Length: > 0 })
          fixed (byte* body = postData)
            stream = NativeMethods.SHCreateMemStream(body, (uint)postData.Length);

        request = NativeMethods.ComCreateWebResourceRequest(environment2, url, postData is null ? "GET" : "POST", stream, headers ?? string.Empty);
        if (request != 0 && NativeMethods.ComCall(core2, NativeMethods.WV2_2_NavigateWithWebResourceRequest, request) >= 0)
          return;
      }

      NativeMethods.ComCallString(core, NativeMethods.WV2_Navigate, url);
    } finally {
      foreach (var owned in (ReadOnlySpan<nint>)[request, stream, core2, environment2])
        if (owned != 0)
          NativeMethods.Release(owned);
    }
  }

  /// <inheritdoc/>
  public void NavigateToString(string html) {
    if (_core == 0) {
      (_pendingUrl, _pendingHtml, _pendingRequest) = (null, html, null);
      return;
    }

    NativeMethods.ComCallString(_core, NativeMethods.WV2_NavigateToString, html);
  }

  /// <inheritdoc/>
  public void GoBack() {
    if (_core != 0)
      NativeMethods.ComCall(_core, NativeMethods.WV2_GoBack);
  }

  /// <inheritdoc/>
  public void GoForward() {
    if (_core != 0)
      NativeMethods.ComCall(_core, NativeMethods.WV2_GoForward);
  }

  /// <inheritdoc/>
  public void Reload() {
    if (_core != 0)
      NativeMethods.ComCall(_core, NativeMethods.WV2_Reload);
  }

  /// <inheritdoc/>
  public void Stop() {
    if (_core != 0)
      NativeMethods.ComCall(_core, NativeMethods.WV2_Stop);
  }

  /// <inheritdoc/>
  /// <remarks><c>AddScriptToExecuteOnDocumentCreated</c>; the one added before is removed by the id its completion reported.</remarks>
  public void SetDocumentScript(string? script) {
    _documentScript = script;
    if (_core != 0)
      this.InstallDocumentScript();
  }

  private void InstallDocumentScript() {
    ++_documentScriptGeneration;
    if (_documentScriptId is { } id) {
      NativeMethods.ComCallString(_core, NativeMethods.WV2_RemoveScriptToExecuteOnDocumentCreated, id);
      _documentScriptId = null;
    }

    if (_documentScript is not { } script)
      return;

    if (_documentScriptVtable == null) {
      var vtable = Win32ComObject.CreateVtable(4);
      vtable[3] = (delegate* unmanaged[Stdcall]<nint, int, char*, int>)DocumentScriptAddedPointer;
      _documentScriptVtable = vtable;
    }

    var handler = Win32ComObject.Create(_documentScriptVtable, new DocumentScriptSink(this, _documentScriptGeneration));
    NativeMethods.ComCallString(_core, NativeMethods.WV2_AddScriptToExecuteOnDocumentCreated, script, handler);
    NativeMethods.Release(handler);
  }

  /// <summary><c>ICoreWebView2AddScriptToExecuteOnDocumentCreatedCompletedHandler::Invoke(HRESULT, LPCWSTR id)</c>.</summary>
  [UnmanagedCallersOnly]
  private static int DocumentScriptAdded(nint self, int hr, char* id) {
    try {
      if (hr < 0 || id == null || Win32ComObject.Target<DocumentScriptSink>(self) is not { Peer: { _disposed: false, _core: not 0 } peer } sink)
        return NativeMethods.S_OK;

      // Replaced again before WebView2 answered: this one is no longer wanted.
      if (sink.Generation != peer._documentScriptGeneration)
        NativeMethods.ComCall(peer._core, NativeMethods.WV2_RemoveScriptToExecuteOnDocumentCreated, (nint)id);
      else
        peer._documentScriptId = new string(id);

      return NativeMethods.S_OK;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <inheritdoc/>
  public void Print() {
    if (_core == 0)
      return;

    if (NativeMethods.QueryInterface(_core, NativeMethods.IID_ICoreWebView2_16, out var core16) >= 0 && core16 != 0) {
      var hr = NativeMethods.ComCallInt(core16, NativeMethods.WV2_16_ShowPrintUI, NativeMethods.COREWEBVIEW2_PRINT_DIALOG_KIND_BROWSER);
      NativeMethods.Release(core16);
      if (hr >= 0)
        return;
    }

    this.ExecuteScript("window.print()", static (_, _) => { });
  }

  /// <inheritdoc/>
  public void SetZoomFactor(double factor) {
    _zoom = factor;
    if (_controller != 0)
      NativeMethods.ComCallDouble(_controller, NativeMethods.WV2_Controller_put_ZoomFactor, factor);
  }

  /// <inheritdoc/>
  public void ExecuteScript(string script, Action<string?, Exception?> completed) {
    if (_dead || _disposed) {
      completed(null, new WebViewScriptException(Strings.WebViewUnavailable));
      return;
    }

    if (_core == 0) {
      (_pendingScripts ??= []).Add((script, completed));
      return;
    }

    int hr;
    if (NativeMethods.QueryInterface(_core, NativeMethods.IID_ICoreWebView2_21, out var core21) >= 0 && core21 != 0) {
      if (_scriptWithResultVtable == null) {
        var vtable = Win32ComObject.CreateVtable(4);
        vtable[3] = (delegate* unmanaged[Stdcall]<nint, int, nint, int>)ScriptWithResultCompletedPointer;
        _scriptWithResultVtable = vtable;
      }

      var handler = Win32ComObject.Create(_scriptWithResultVtable, new ScriptSink(this, completed, NativeMethods.IID_ICoreWebView2ExecuteScriptWithResultCompletedHandler));
      hr = NativeMethods.ComCallString(core21, NativeMethods.WV2_21_ExecuteScriptWithResult, script, handler);
      NativeMethods.Release(handler);
      NativeMethods.Release(core21);
    } else {
      if (_scriptVtable == null) {
        var vtable = Win32ComObject.CreateVtable(4);
        vtable[3] = (delegate* unmanaged[Stdcall]<nint, int, char*, int>)ScriptCompletedPointer;
        _scriptVtable = vtable;
      }

      var handler = Win32ComObject.Create(_scriptVtable, new ScriptSink(this, completed, NativeMethods.IID_ICoreWebView2ExecuteScriptCompletedHandler));
      hr = NativeMethods.ComCallString(_core, NativeMethods.WV2_ExecuteScript, script, handler);
      NativeMethods.Release(handler);
    }

    if (hr < 0)
      completed(null, new WebViewScriptException($"WebView2 refused the script (0x{hr:X8}).", hr));
  }

  /// <summary><c>ICoreWebView2ExecuteScriptCompletedHandler::Invoke(HRESULT, LPCWSTR resultObjectAsJson)</c>.</summary>
  [UnmanagedCallersOnly]
  private static int ScriptCompleted(nint self, int hr, char* json) {
    try {
      if (Win32ComObject.Target<ScriptSink>(self) is not { Peer._disposed: false } sink)
        return NativeMethods.S_OK;

      if (hr < 0)
        sink.Completed(null, new WebViewScriptException($"WebView2 could not run the script (0x{hr:X8}).", hr));
      else
        sink.Completed(json == null ? null : new string(json), null);

      return NativeMethods.S_OK;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary><c>ICoreWebView2ExecuteScriptWithResultCompletedHandler::Invoke(HRESULT, ICoreWebView2ExecuteScriptResult*)</c>.</summary>
  [UnmanagedCallersOnly]
  private static int ScriptWithResultCompleted(nint self, int hr, nint result) {
    try {
      if (Win32ComObject.Target<ScriptSink>(self) is not { Peer._disposed: false } sink)
        return NativeMethods.S_OK;

      if (hr < 0 || result == 0) {
        sink.Completed(null, new WebViewScriptException($"WebView2 could not run the script (0x{hr:X8}).", hr));
        return NativeMethods.S_OK;
      }

      NativeMethods.ComGetInt(result, NativeMethods.WV2_ScriptResult_get_Succeeded, out var succeeded);
      if (succeeded != 0) {
        sink.Completed(NativeMethods.ComGetString(result, NativeMethods.WV2_ScriptResult_get_ResultAsJson), null);
        return NativeMethods.S_OK;
      }

      var exception = NativeMethods.ComGetPointer(result, NativeMethods.WV2_ScriptResult_get_Exception);
      var name = exception == 0 ? string.Empty : NativeMethods.ComGetString(exception, NativeMethods.WV2_ScriptException_get_Name);
      var message = exception == 0 ? string.Empty : NativeMethods.ComGetString(exception, NativeMethods.WV2_ScriptException_get_Message);
      NativeMethods.Release(exception);
      sink.Completed(null, new WebViewScriptException(name.Length == 0 ? message : message.Length == 0 ? name : $"{name}: {message}"));
      return NativeMethods.S_OK;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>The shared environment exists: ask it for this view's controller, hosted in our window.</summary>
  internal void OnEnvironmentReady(nint environment) {
    if (_disposed || _dead || this.Handle == 0)
      return;

    if (_controllerVtable == null) {
      var vtable = Win32ComObject.CreateVtable(4);
      vtable[3] = (delegate* unmanaged[Stdcall]<nint, int, nint, int>)ControllerCompletedPointer;
      _controllerVtable = vtable;
    }

    _sink = new Sink(this, NativeMethods.IID_ICoreWebView2CreateCoreWebView2ControllerCompletedHandler);
    var handler = Win32ComObject.Create(_controllerVtable, _sink);
    var hr = NativeMethods.ComCall(environment, NativeMethods.WV2_Environment_CreateCoreWebView2Controller, this.Handle, handler);
    NativeMethods.Release(handler);
    if (hr < 0)
      this.OnEngineFailed(hr);
  }

  /// <summary>The engine cannot be used: report it once and stay inert.</summary>
  internal void OnEngineFailed(int hr) {
    if (_disposed || _dead)
      return;

    _dead = true;
    var scripts = _pendingScripts;
    _pendingScripts = null;
    if (scripts is not null)
      foreach (var (_, completed) in scripts)
        completed(null, new WebViewScriptException(Strings.WebViewUnavailable, hr));

    NavigationFailed?.Invoke(this, new(_pendingUrl ?? string.Empty, WebViewError.EngineUnavailable, hr));
  }

  [UnmanagedCallersOnly]
  private static int ControllerCompleted(nint self, int hr, nint controller) {
    try {
      var peer = Win32ComObject.Target<Sink>(self)?.Peer;
      if (peer is null || peer._disposed) {
        // Nobody wants it any more; WebView2 still expects its controller closed.
        if (hr >= 0 && controller != 0)
          NativeMethods.ComCall(controller, NativeMethods.WV2_Controller_Close);

        return NativeMethods.S_OK;
      }

      if (hr < 0 || controller == 0) {
        peer.OnEngineFailed(hr);
        return NativeMethods.S_OK;
      }

      peer.Attach(controller);
      return NativeMethods.S_OK;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  private void Attach(nint controller) {
    NativeMethods.ComAddRef(controller);
    _controller = controller;
    nint core = 0;
    if (NativeMethods.ComCall(controller, NativeMethods.WV2_Controller_get_CoreWebView2, (nint)(&core)) < 0 || core == 0) {
      this.OnEngineFailed(NativeMethods.E_FAIL);
      return;
    }

    _core = core;
    if (_eventVtable == null) {
      var vtable = Win32ComObject.CreateVtable(4);
      vtable[3] = (delegate* unmanaged[Stdcall]<nint, nint, nint, int>)EventRaisedPointer;
      _eventVtable = vtable;
    }

    _tokens[_Starting] = this.AddHandler(NativeMethods.WV2_add_NavigationStarting, _Starting, NativeMethods.IID_ICoreWebView2NavigationStartingEventHandler);
    _tokens[_Completed] = this.AddHandler(NativeMethods.WV2_add_NavigationCompleted, _Completed, NativeMethods.IID_ICoreWebView2NavigationCompletedEventHandler);
    _tokens[_Title] = this.AddHandler(NativeMethods.WV2_add_DocumentTitleChanged, _Title, NativeMethods.IID_ICoreWebView2DocumentTitleChangedEventHandler);
    _tokens[_NewWindow] = this.AddHandler(NativeMethods.WV2_add_NewWindowRequested, _NewWindow, NativeMethods.IID_ICoreWebView2NewWindowRequestedEventHandler);
    if (NativeMethods.QueryInterface(core, NativeMethods.IID_ICoreWebView2_4, out var core4) >= 0 && core4 != 0) {
      _core4 = core4;
      var handler = Win32ComObject.Create(_eventVtable, new EventSink(this, _Download, NativeMethods.IID_ICoreWebView2DownloadStartingEventHandler));
      _tokens[_Download] = NativeMethods.ComAddHandler(core4, NativeMethods.WV2_4_add_DownloadStarting, handler);
      NativeMethods.Release(handler);
    }

    if (_messages)
      this.AddMessageHandler();

    if (_documentScript is not null)
      this.InstallDocumentScript();

    this.FitController();
    NativeMethods.ComCallInt(controller, NativeMethods.WV2_Controller_put_IsVisible, NativeMethods.IsWindowVisible(this.Handle) ? 1 : 0);
    if (_zoom != 1.0)
      NativeMethods.ComCallDouble(controller, NativeMethods.WV2_Controller_put_ZoomFactor, _zoom);

    if (_pendingHtml is { } html)
      NativeMethods.ComCallString(core, NativeMethods.WV2_NavigateToString, html);
    else if (_pendingUrl is { } url && _pendingRequest is { } pending)
      LoadRequest(core, url, pending.PostData, pending.Headers);
    else if (_pendingUrl is { } plain)
      NativeMethods.ComCallString(core, NativeMethods.WV2_Navigate, plain);

    (_pendingUrl, _pendingHtml, _pendingRequest) = (null, null, null);

    // Scripts asked for while the controller was starting run on the document just requested.
    var scripts = _pendingScripts;
    _pendingScripts = null;
    if (scripts is not null)
      foreach (var (script, completed) in scripts)
        this.ExecuteScript(script, completed);
  }

  private long AddHandler(int slot, int kind, Guid iid) {
    var handler = Win32ComObject.Create(_eventVtable, new EventSink(this, kind, iid));
    var token = NativeMethods.ComAddHandler(_core, slot, handler);
    NativeMethods.Release(handler);
    return token;
  }

  /// <summary>Sizes the browser to the host's client area — WebView2 positions relative to its parent window.</summary>
  private void FitController() {
    if (_controller == 0)
      return;

    NativeMethods.ComPutBounds(_controller, new NativeMethods.RECT { left = 0, top = 0, right = _bounds.Width, bottom = _bounds.Height });
  }

  [UnmanagedCallersOnly]
  private static int EventRaised(nint self, nint sender, nint args) {
    try {
      if (Win32ComObject.Target<EventSink>(self) is not { Peer: { _disposed: false } peer } sink)
        return NativeMethods.S_OK;

      switch (sink.Kind) {
        case _Starting:
          peer.OnNavigationStarting(args);
          break;
        case _Completed:
          peer.OnNavigationCompleted(args);
          break;
        case _Title:
          peer.OnTitleChanged();
          break;
        case _NewWindow:
          peer.OnNewWindowRequested(args);
          break;
        case _Download:
          peer.OnDownloadStarting(args);
          break;
        case _Message:
          peer.OnWebMessageReceived(args);
          break;
      }

      return NativeMethods.S_OK;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  private void OnNavigationStarting(nint args) {
    // What is still waiting belongs to the document before this navigation.
    this.RaiseDeferred();
    if (_disposed)
      return;

    var url = NativeMethods.ComGetString(args, NativeMethods.WV2_Starting_get_Uri);
    NativeMethods.ComGetUInt64(args, NativeMethods.WV2_Starting_get_NavigationId, out var id);
    _startingUrl = url;
    var e = new WebViewNavigatingEventArgs(url);
    Navigating?.Invoke(this, e);
    if (!e.Cancel) {
      ProgressChanged?.Invoke(this, new(0, 100));
      return;
    }

    _cancelledNavigation = id;
    NativeMethods.ComCallInt(args, NativeMethods.WV2_Starting_put_Cancel, 1);
  }

  private void OnNavigationCompleted(nint args) {
    NativeMethods.ComGetUInt64(args, NativeMethods.WV2_Completed_get_NavigationId, out var id);
    if (id == _cancelledNavigation)
      return; // the core cancelled it; the contract is silence

    // The arguments live only as long as the callback: read them now, raise afterwards.
    this.Defer(() => ProgressChanged?.Invoke(this, new(100, 100)));
    NativeMethods.ComGetInt(args, NativeMethods.WV2_Completed_get_IsSuccess, out var success);
    if (success != 0) {
      var source = NativeMethods.ComGetString(_core, NativeMethods.WV2_get_Source);
      this.Defer(() => Navigated?.Invoke(this, new(source)));
      return;
    }

    NativeMethods.ComGetInt(args, NativeMethods.WV2_Completed_get_WebErrorStatus, out var status);
    var url = _startingUrl;
    this.Defer(() => NavigationFailed?.Invoke(this, new(url, MapStatus(status), status)));
  }

  /// <summary>The page wants a window: never WebView2's own popup (Handled), the core decides about the address.</summary>
  private void OnNewWindowRequested(nint args) {
    NativeMethods.ComCallInt(args, NativeMethods.WV2_NewWindow_put_Handled, 1);
    NewWindowRequested?.Invoke(this, new(NativeMethods.ComGetString(args, NativeMethods.WV2_NewWindow_get_Uri)));
  }

  private void OnDownloadStarting(nint args) {
    if (DownloadStarting is not { } handler)
      return;

    var operation = NativeMethods.ComGetPointer(args, NativeMethods.WV2_Download_get_DownloadOperation);
    var url = operation == 0 ? string.Empty : NativeMethods.ComGetString(operation, NativeMethods.WV2_DownloadOperation_get_Uri);
    NativeMethods.Release(operation);
    var e = new WebViewDownloadStartingEventArgs(url, Path.GetFileName(NativeMethods.ComGetString(args, NativeMethods.WV2_Download_get_ResultFilePath)));
    handler(this, e);
    if (e.Cancel)
      NativeMethods.ComCallInt(args, NativeMethods.WV2_Download_put_Cancel, 1);
  }

  private void OnTitleChanged() {
    _title = NativeMethods.ComGetString(_core, NativeMethods.WV2_get_DocumentTitle);
    this.Defer(() => DocumentTitleChanged?.Invoke(this, EventArgs.Empty));
  }

  /// <summary>Folds a <c>COREWEBVIEW2_WEB_ERROR_STATUS</c> into the toolkit's coarser kinds.</summary>
  internal static WebViewError MapStatus(int status) => status switch {
    >= 1 and <= 5 => WebViewError.Certificate,          // the CERTIFICATE_* statuses
    6 or 12 => WebViewError.CannotConnect,              // SERVER_UNREACHABLE, CANNOT_CONNECT
    7 => WebViewError.Timeout,
    9 or 10 or 11 => WebViewError.ConnectionLost,       // CONNECTION_ABORTED, CONNECTION_RESET, DISCONNECTED
    13 => WebViewError.HostNotFound,                    // HOST_NAME_NOT_RESOLVED
    14 => WebViewError.Aborted,                         // OPERATION_CANCELED
    _ => WebViewError.Unknown,
  };

  /// <summary>Detaches every handler, closes the controller and destroys the host window.</summary>
  public override void Dispose() {
    if (!_disposed) {
      _disposed = true;
      _pendingScripts = null;
      Win32WebView2.Forget(this);
      if (_sink is { } sink)
        sink.Peer = null;

      if (_core != 0) {
        NativeMethods.ComRemoveHandler(_core, NativeMethods.WV2_remove_NavigationStarting, _tokens[_Starting]);
        NativeMethods.ComRemoveHandler(_core, NativeMethods.WV2_remove_NavigationCompleted, _tokens[_Completed]);
        NativeMethods.ComRemoveHandler(_core, NativeMethods.WV2_remove_DocumentTitleChanged, _tokens[_Title]);
        NativeMethods.ComRemoveHandler(_core, NativeMethods.WV2_remove_NewWindowRequested, _tokens[_NewWindow]);
        if (_messagesAdded)
          NativeMethods.ComRemoveHandler(_core, NativeMethods.WV2_remove_WebMessageReceived, _tokens[_Message]);
        if (_core4 != 0) {
          NativeMethods.ComRemoveHandler(_core4, NativeMethods.WV2_4_remove_DownloadStarting, _tokens[_Download]);
          NativeMethods.Release(_core4);
          _core4 = 0;
        }

        NativeMethods.Release(_core);
        _core = 0;
      }

      if (_controller != 0) {
        NativeMethods.ComCall(_controller, NativeMethods.WV2_Controller_Close);
        NativeMethods.Release(_controller);
        _controller = 0;
      }
    }

    base.Dispose();
  }

  /// <summary>The managed side of the controller-completed handler; <see cref="Peer"/> is cut on dispose.</summary>
  private sealed partial class Sink(WebViewPeer peer, Guid iid) : IWin32ComCallable {
    public WebViewPeer? Peer = peer;

    public bool Supports(in Guid id) => id == iid;
  }

  /// <summary>The managed side of one script's completion handler: the peer, and whom to tell.</summary>
  private sealed partial class ScriptSink(WebViewPeer peer, Action<string?, Exception?> completed, Guid iid) : IWin32ComCallable {
    public readonly WebViewPeer Peer = peer;
    public readonly Action<string?, Exception?> Completed = completed;

    public bool Supports(in Guid id) => id == iid;
  }

  /// <summary>The managed side of one document script's completion handler: which replacement it belongs to.</summary>
  private sealed partial class DocumentScriptSink(WebViewPeer peer, int generation) : IWin32ComCallable {
    public readonly WebViewPeer Peer = peer;
    public readonly int Generation = generation;

    public bool Supports(in Guid id) => id == NativeMethods.IID_ICoreWebView2AddScriptToExecuteOnDocumentCreatedCompletedHandler;
  }

  /// <summary>The managed side of one event handler: which event, and the peer it reports to.</summary>
  private sealed partial class EventSink(WebViewPeer peer, int kind, Guid iid) : IWin32ComCallable {
    public readonly WebViewPeer Peer = peer;
    public readonly int Kind = kind;

    public bool Supports(in Guid id) => id == iid;
  }
}
