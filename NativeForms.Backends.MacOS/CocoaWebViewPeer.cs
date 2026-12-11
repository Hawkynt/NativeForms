using System.Collections.Concurrent;
using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The macOS peer for a <see cref="WebView"/> (#134): a <c>WKWebView</c>, which is an <c>NSView</c> and so sits in
/// its parent like every other native child.
/// </summary>
/// <remarks>
/// <para>
/// WebKit.framework is loaded on first use (<see cref="IsAvailable"/>); everything is Objective-C messaging, like
/// the rest of this backend. One navigation delegate, a class built at run time with <c>class_addMethod</c> and
/// <see cref="UnmanagedCallersOnlyAttribute"/> methods, serves every view and finds the peer by the view it is
/// told about: <c>decidePolicyForNavigationAction</c> → Navigating (main frame only; cancelled through the
/// decision block), <c>didFinishNavigation</c> → Navigated, <c>didFailNavigation</c> /
/// <c>didFailProvisionalNavigation</c> → NavigationFailed. The title is observed through key-value observing on
/// <c>title</c>, so a script that changes it is reported too.
/// </para>
/// <para>
/// <c>file:</c> addresses go through <c>loadFileURL:allowingReadAccessToURL:</c> with read access to the file's
/// folder, because <c>loadRequest:</c> may not read local files. Printing is
/// <c>printOperationWithPrintInfo:</c> (macOS 11) run as a sheet on the window; the zoom is <c>pageZoom</c>
/// (macOS 11), else <c>magnification</c>. A script is <c>evaluateJavaScript:completionHandler:</c>: the completion
/// is a C block whose literal carries the call's number as its one captured value — WebKit copies it to the heap,
/// which for a block without copy helpers is a plain copy — and the result object is serialized with
/// <c>NSJSONSerialization</c>.
/// </para>
/// </remarks>
internal sealed unsafe partial class CocoaWebViewPeer : CocoaControlPeer, IWebViewPeer {
  private const string _WebKitPath = "/System/Library/Frameworks/WebKit.framework/WebKit";
  private const string _ObjC = "/usr/lib/libobjc.A.dylib";

  /// <summary><c>WKNavigationActionPolicyCancel</c> / <c>WKNavigationActionPolicyAllow</c>.</summary>
  private const nint _PolicyCancel = 0;
  private const nint _PolicyAllow = 1;

  /// <summary><c>NSKeyValueObservingOptionNew</c>.</summary>
  private const nint _ObserveNew = 1;

  /// <summary><c>WebKitErrorFrameLoadInterruptedByPolicyChange</c> — what a navigation the core cancelled may produce.</summary>
  private const nint _FrameLoadInterrupted = 102;

  private static int _probe;
  private static nint _delegateClass;
  private static nint _delegate;
  private static nint _titleKey;
  private static nint _stackBlockClass;
  private static BlockDescriptor* _scriptDescriptor;
  private static long _lastScript;

  /// <summary>Live views by <c>WKWebView</c> pointer, so the shared delegate can find the one it is told about.</summary>
  private static readonly ConcurrentDictionary<nint, CocoaWebViewPeer> _views = new();

  /// <summary>Scripts waiting for their completion block, by the number the block carries.</summary>
  private static readonly ConcurrentDictionary<long, (CocoaWebViewPeer Peer, Action<string?, Exception?> Completed)> _scripts = new();

  private string _title = string.Empty;
  private string _loadingUrl = string.Empty;
  private bool _observing;
  private bool _disposed;

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
  private static partial nint SendFrameAndObject(nint receiver, nint selector, CocoaRuntime.CGRect frame, nint argument);

  /// <summary>The C block literal layout (<c>Block_literal_1</c>) followed by one captured pointer-sized value.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct BlockLiteral {
    public nint Isa;
    public int Flags;
    public int Reserved;
    public nint Invoke;
    public nint Descriptor;
    public long Captured;
  }

  /// <summary>The C block descriptor (<c>Block_descriptor_1</c>): reserved, and the literal's size.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct BlockDescriptor {
    public nuint Reserved;
    public nuint Size;
  }

  public CocoaWebViewPeer()
      : base(Create()) {
    if (this.Handle == 0)
      return;

    _views[this.Handle] = this;
    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("setNavigationDelegate:"), _delegate);
    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("addObserver:forKeyPath:options:context:"), _delegate, _titleKey, _ObserveNew, 0);
    _observing = true;
  }

  public event EventHandler<WebViewNavigatingEventArgs>? Navigating;
  public event EventHandler<WebViewNavigatedEventArgs>? Navigated;
  public event EventHandler<WebViewNavigationFailedEventArgs>? NavigationFailed;
  public event EventHandler? DocumentTitleChanged;

  /// <summary>Whether WebKit.framework loaded, <c>WKWebView</c> exists and the delegate class could be built.</summary>
  internal static bool IsAvailable {
    get {
      if (_probe == 0)
        _probe = Probe() ? 1 : -1;

      return _probe > 0;
    }
  }

  private static bool Probe() {
    if (!OperatingSystem.IsMacOS() || !CocoaRuntime.Available || !NativeLibrary.TryLoad(_WebKitPath, out _))
      return false;

    if (CocoaRuntime.objc_getClass("WKWebView") == 0 || CocoaRuntime.objc_getClass("WKWebViewConfiguration") == 0)
      return false;

    if (NativeLibrary.TryLoad("/usr/lib/libSystem.B.dylib", out var system)
        && NativeLibrary.TryGetExport(system, "_NSConcreteStackBlock", out var stackBlock))
      _stackBlockClass = stackBlock;

    _titleKey = CocoaRuntime.NSString("title"); // kept for the process
    return _titleKey != 0 && EnsureDelegate() != 0;
  }

  private static nint Create() {
    if (!IsAvailable)
      return 0;

    var configuration = CocoaRuntime.Allocate("WKWebViewConfiguration");
    configuration = configuration == 0 ? 0 : CocoaRuntime.SendPointer(configuration, CocoaRuntime.sel_registerName("init"));
    if (configuration == 0)
      return 0;

    var allocated = CocoaRuntime.Allocate("WKWebView");
    var view = allocated == 0
        ? 0
        : SendFrameAndObject(allocated, CocoaRuntime.sel_registerName("initWithFrame:configuration:"), new(0, 0, 1, 1), configuration);

    // The view copied the configuration.
    CocoaRuntime.SendVoid(configuration, CocoaRuntime.sel_registerName("release"));
    return view;
  }

  /// <summary>The one delegate instance, building its class on first use; the view holds its delegate weakly, so it lives forever.</summary>
  private static nint EnsureDelegate() {
    if (_delegate != 0)
      return _delegate;

    if (_delegateClass == 0) {
      var superclass = CocoaRuntime.objc_getClass("NSObject");
      var created = superclass == 0 ? 0 : CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsWebViewDelegate", 0);
      if (created == 0)
        return 0;

      if (CocoaRuntime.objc_getProtocol("WKNavigationDelegate") is var protocol and not 0)
        CocoaRuntime.class_addProtocol(created, protocol);

      // "v@:@@@?": the view, the navigation action and the decision block.
      CocoaRuntime.class_addMethod(
          created,
          CocoaRuntime.sel_registerName("webView:decidePolicyForNavigationAction:decisionHandler:"),
          (nint)(delegate* unmanaged<nint, nint, nint, nint, nint, void>)&DecidePolicy,
          "v@:@@@?");

      // "v@:@@": the view and the WKNavigation.
      CocoaRuntime.class_addMethod(
          created,
          CocoaRuntime.sel_registerName("webView:didStartProvisionalNavigation:"),
          (nint)(delegate* unmanaged<nint, nint, nint, nint, void>)&DidStart,
          "v@:@@");
      CocoaRuntime.class_addMethod(
          created,
          CocoaRuntime.sel_registerName("webView:didFinishNavigation:"),
          (nint)(delegate* unmanaged<nint, nint, nint, nint, void>)&DidFinish,
          "v@:@@");

      // "v@:@@@": the view, the WKNavigation and the NSError.
      CocoaRuntime.class_addMethod(
          created,
          CocoaRuntime.sel_registerName("webView:didFailNavigation:withError:"),
          (nint)(delegate* unmanaged<nint, nint, nint, nint, nint, void>)&DidFail,
          "v@:@@@");
      CocoaRuntime.class_addMethod(
          created,
          CocoaRuntime.sel_registerName("webView:didFailProvisionalNavigation:withError:"),
          (nint)(delegate* unmanaged<nint, nint, nint, nint, nint, void>)&DidFail,
          "v@:@@@");

      // "v@:@@@^v": the key path, the observed object, the change dictionary and the context.
      CocoaRuntime.class_addMethod(
          created,
          CocoaRuntime.sel_registerName("observeValueForKeyPath:ofObject:change:context:"),
          (nint)(delegate* unmanaged<nint, nint, nint, nint, nint, nint, void>)&ObserveValue,
          "v@:@@@^v");

      CocoaRuntime.objc_registerClassPair(created);
      _delegateClass = created;
    }

    var allocated = CocoaRuntime.SendPointer(_delegateClass, CocoaRuntime.sel_registerName("alloc"));
    _delegate = allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
    return _delegate;
  }

  /// <inheritdoc/>
  public string DocumentTitle => _title;

  /// <inheritdoc/>
  public bool CanGoBack => this.Handle != 0 && CocoaRuntime.SendBool(this.Handle, CocoaRuntime.sel_registerName("canGoBack"));

  /// <inheritdoc/>
  public bool CanGoForward => this.Handle != 0 && CocoaRuntime.SendBool(this.Handle, CocoaRuntime.sel_registerName("canGoForward"));

  /// <inheritdoc/>
  public void Navigate(string url) {
    if (this.Handle == 0)
      return;

    var text = CocoaRuntime.NSString(url);
    var address = text == 0 ? 0 : CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSURL"), CocoaRuntime.sel_registerName("URLWithString:"), text);
    if (text != 0)
      CocoaNative.CFRelease(text);

    if (address == 0) {
      NavigationFailed?.Invoke(this, new(url, WebViewError.Unknown));
      return;
    }

    if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) {
      var folder = CocoaRuntime.SendPointer(address, CocoaRuntime.sel_registerName("URLByDeletingLastPathComponent"));
      CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("loadFileURL:allowingReadAccessToURL:"), address, folder == 0 ? address : folder);
      return;
    }

    var request = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSURLRequest"), CocoaRuntime.sel_registerName("requestWithURL:"), address);
    if (request != 0)
      CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("loadRequest:"), request);
  }

  /// <inheritdoc/>
  public void NavigateToString(string html) {
    if (this.Handle == 0)
      return;

    var text = CocoaRuntime.NSString(html);
    if (text == 0)
      return;

    CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("loadHTMLString:baseURL:"), text, 0);
    CocoaNative.CFRelease(text);
  }

  /// <inheritdoc/>
  public void GoBack() {
    if (this.Handle != 0)
      CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("goBack"));
  }

  /// <inheritdoc/>
  public void GoForward() {
    if (this.Handle != 0)
      CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("goForward"));
  }

  /// <inheritdoc/>
  public void Reload() {
    if (this.Handle != 0)
      CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("reload"));
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The print operation's view is given the web view's bounds: without a frame WebKit lays the document out into
  /// nothing and prints blank pages. A sheet on the window when there is one; an application-modal panel otherwise.
  /// </remarks>
  public void Print() {
    if (this.Handle == 0 || !CocoaRuntime.Responds(this.Handle, "printOperationWithPrintInfo:"))
      return;

    var info = CocoaRuntime.SendToClass("NSPrintInfo", "sharedPrintInfo");
    var operation = info == 0 ? 0 : CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("printOperationWithPrintInfo:"), info);
    if (operation == 0)
      return;

    CocoaRuntime.SendVoid(operation, CocoaRuntime.sel_registerName("setShowsPrintPanel:"), true);
    CocoaRuntime.SendVoid(operation, CocoaRuntime.sel_registerName("setShowsProgressPanel:"), true);
    var printed = CocoaRuntime.SendPointer(operation, CocoaRuntime.sel_registerName("view"));
    if (printed != 0)
      CocoaRuntime.SendRectVoidOnly(printed, CocoaRuntime.sel_registerName("setFrame:"), CocoaRuntime.SendRect(this.Handle, CocoaRuntime.sel_registerName("bounds")));

    var window = CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("window"));
    if (window != 0)
      CocoaRuntime.SendVoid(operation, CocoaRuntime.sel_registerName("runOperationModalForWindow:delegate:didRunSelector:contextInfo:"), window, 0, 0, 0);
    else
      CocoaRuntime.SendBool(operation, CocoaRuntime.sel_registerName("runOperation"));
  }

  /// <inheritdoc/>
  public void SetZoomFactor(double factor) {
    if (this.Handle == 0)
      return;

    if (CocoaRuntime.Responds(this.Handle, "setPageZoom:"))
      CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("setPageZoom:"), factor);
    else if (CocoaRuntime.Responds(this.Handle, "setMagnification:"))
      CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("setMagnification:"), factor);
  }

  /// <inheritdoc/>
  public void ExecuteScript(string script, Action<string?, Exception?> completed) {
    if (this.Handle == 0 || _stackBlockClass == 0) {
      completed(null, new NotSupportedException("This WKWebView cannot run scripts."));
      return;
    }

    if (_scriptDescriptor == null) {
      var descriptor = (BlockDescriptor*)NativeMemory.AllocZeroed((nuint)sizeof(BlockDescriptor));
      descriptor->Size = (nuint)sizeof(BlockLiteral);
      _scriptDescriptor = descriptor;
    }

    var id = Interlocked.Increment(ref _lastScript);
    _scripts[id] = (this, completed);

    // A stack block: WebKit copies it before this call returns, and the copy carries the number along.
    var block = new BlockLiteral {
      Isa = _stackBlockClass,
      Invoke = (nint)(delegate* unmanaged<nint, nint, nint, void>)&ScriptCompleted,
      Descriptor = (nint)_scriptDescriptor,
      Captured = id,
    };

    var text = CocoaRuntime.NSString(script);
    if (text == 0) {
      _scripts.TryRemove(id, out _);
      completed(null, new WebViewScriptException("The script could not be handed to WebKit."));
      return;
    }

    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("evaluateJavaScript:completionHandler:"), text, (nint)(&block));
    CocoaNative.CFRelease(text);
  }

  /// <summary>The completion block's body, <c>void (^)(id result, NSError *error)</c>, on the main thread.</summary>
  [UnmanagedCallersOnly]
  private static void ScriptCompleted(nint block, nint result, nint error) {
    try {
      if (!_scripts.TryRemove(((BlockLiteral*)block)->Captured, out var call) || call.Peer._disposed)
        return;

      if (error != 0)
        call.Completed(null, ScriptError(error));
      else
        call.Completed(Json(result), null);
    } catch {
      // An exception must not unwind into WebKit's frames.
    }
  }

  /// <summary>
  /// The JSON of a script's result object, or <see langword="null"/> (read as <c>null</c> by the core) for
  /// nothing or something JSON cannot express. The object is wrapped in an array first: that makes
  /// <c>isValidJSONObject:</c> check it all the way down — a check that must come first, because an invalid
  /// object makes <c>dataWithJSONObject:</c> raise rather than fail — and lets a bare string or number through.
  /// </summary>
  private static string? Json(nint result) {
    if (result == 0)
      return null;

    var serializer = CocoaRuntime.objc_getClass("NSJSONSerialization");
    var array = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSArray"), CocoaRuntime.sel_registerName("arrayWithObject:"), result);
    if (serializer == 0 || array == 0 || !CocoaRuntime.SendBool(serializer, CocoaRuntime.sel_registerName("isValidJSONObject:"), array))
      return null;

    var data = CocoaRuntime.SendPointer(serializer, CocoaRuntime.sel_registerName("dataWithJSONObject:options:error:"), array, 0, 0);
    if (data == 0)
      return null;

    var bytes = CocoaRuntime.SendPointer(data, CocoaRuntime.sel_registerName("bytes"));
    var length = (int)CocoaRuntime.SendInteger(data, CocoaRuntime.sel_registerName("length"));
    if (bytes == 0 || length < 2)
      return null;

    // "[…]": the value is what the brackets hold.
    var json = System.Text.Encoding.UTF8.GetString((byte*)bytes, length);
    return json[1..^1];
  }

  /// <summary>A failed script as an exception: the page's own exception message when WebKit passed one on.</summary>
  private static WebViewScriptException ScriptError(nint error) {
    var code = (int)CocoaRuntime.SendInteger(error, CocoaRuntime.sel_registerName("code"));
    var message = string.Empty;
    var info = CocoaRuntime.SendPointer(error, CocoaRuntime.sel_registerName("userInfo"));
    var key = CocoaRuntime.NSString("WKJavaScriptExceptionMessage");
    if (info != 0 && key != 0)
      message = CocoaNative.ReadString(CocoaRuntime.SendPointer(info, CocoaRuntime.sel_registerName("objectForKey:"), key));

    if (key != 0)
      CocoaNative.CFRelease(key);

    if (message.Length == 0)
      message = CocoaNative.ReadString(CocoaRuntime.SendPointer(error, CocoaRuntime.sel_registerName("localizedDescription")));

    return new WebViewScriptException(message, code);
  }

  private static CocoaWebViewPeer? From(nint view)
      => view != 0 && _views.TryGetValue(view, out var peer) && !peer._disposed ? peer : null;

  /// <summary>The address of an <c>NSURL</c>, or empty.</summary>
  private static string Address(nint url)
      => url == 0 ? string.Empty : CocoaNative.ReadString(CocoaRuntime.SendPointer(url, CocoaRuntime.sel_registerName("absoluteString")));

  [UnmanagedCallersOnly]
  private static void DecidePolicy(nint self, nint selector, nint view, nint action, nint decision) {
    var policy = _PolicyAllow;
    try {
      var frame = CocoaRuntime.SendPointer(action, CocoaRuntime.sel_registerName("targetFrame"));
      var mainFrame = frame != 0 && CocoaRuntime.SendBool(frame, CocoaRuntime.sel_registerName("isMainFrame"));
      if (mainFrame && From(view) is { } peer && peer.Navigating is { } handler) {
        var request = CocoaRuntime.SendPointer(action, CocoaRuntime.sel_registerName("request"));
        var url = request == 0 ? string.Empty : Address(CocoaRuntime.SendPointer(request, CocoaRuntime.sel_registerName("URL")));
        var e = new WebViewNavigatingEventArgs(url);
        handler(peer, e);
        if (e.Cancel)
          policy = _PolicyCancel;
      }
    } catch {
      // An exception must not unwind into WebKit's frames; the navigation goes ahead.
    }

    // The decision block must be called exactly once: void (^)(WKNavigationActionPolicy).
    if (decision != 0)
      ((delegate* unmanaged<nint, nint, void>)((BlockLiteral*)decision)->Invoke)(decision, policy);
  }

  [UnmanagedCallersOnly]
  private static void DidStart(nint self, nint selector, nint view, nint navigation) {
    if (From(view) is { } peer)
      peer._loadingUrl = Address(CocoaRuntime.SendPointer(view, CocoaRuntime.sel_registerName("URL")));
  }

  [UnmanagedCallersOnly]
  private static void DidFinish(nint self, nint selector, nint view, nint navigation) {
    try {
      if (From(view) is not { } peer)
        return;

      peer.Navigated?.Invoke(peer, new(Address(CocoaRuntime.SendPointer(view, CocoaRuntime.sel_registerName("URL")))));
      peer.ReadTitle();
    } catch {
      // An exception must not unwind into WebKit's frames.
    }
  }

  [UnmanagedCallersOnly]
  private static void DidFail(nint self, nint selector, nint view, nint navigation, nint error) {
    try {
      if (From(view) is not { } peer || error == 0)
        return;

      var domain = CocoaNative.ReadString(CocoaRuntime.SendPointer(error, CocoaRuntime.sel_registerName("domain")));
      var code = CocoaRuntime.SendInteger(error, CocoaRuntime.sel_registerName("code"));
      if (domain == "WebKitErrorDomain" && code == _FrameLoadInterrupted)
        return; // a navigation the core cancelled — the contract is silence

      var info = CocoaRuntime.SendPointer(error, CocoaRuntime.sel_registerName("userInfo"));
      var key = CocoaRuntime.NSString("NSErrorFailingURLStringKey");
      var url = info == 0 || key == 0 ? string.Empty : CocoaNative.ReadString(CocoaRuntime.SendPointer(info, CocoaRuntime.sel_registerName("objectForKey:"), key));
      if (key != 0)
        CocoaNative.CFRelease(key);

      peer.NavigationFailed?.Invoke(peer, new(url.Length > 0 ? url : peer._loadingUrl, MapError(domain, (int)code), (int)code));
    } catch {
      // An exception must not unwind into WebKit's frames.
    }
  }

  [UnmanagedCallersOnly]
  private static void ObserveValue(nint self, nint selector, nint keyPath, nint target, nint change, nint context) {
    try {
      From(target)?.ReadTitle();
    } catch {
      // An exception must not unwind into Foundation's frames.
    }
  }

  private void ReadTitle() {
    var title = CocoaNative.ReadString(CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("title")));
    if (string.Equals(title, _title, StringComparison.Ordinal))
      return;

    _title = title;
    DocumentTitleChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Folds an <c>NSError</c> domain and code into the toolkit's coarser kinds.</summary>
  internal static WebViewError MapError(string domain, int code) => domain != "NSURLErrorDomain"
      ? WebViewError.Unknown
      : code switch {
        -999 => WebViewError.Aborted,                       // NSURLErrorCancelled
        -1001 => WebViewError.Timeout,                      // NSURLErrorTimedOut
        -1003 => WebViewError.HostNotFound,                 // NSURLErrorCannotFindHost
        -1004 or -1009 => WebViewError.CannotConnect,       // NSURLErrorCannotConnectToHost, NSURLErrorNotConnectedToInternet
        -1005 => WebViewError.ConnectionLost,               // NSURLErrorNetworkConnectionLost
        <= -1200 and >= -1206 => WebViewError.Certificate,  // NSURLErrorSecureConnectionFailed … NSURLErrorClientCertificateRequired
        _ => WebViewError.Unknown,
      };

  /// <inheritdoc cref="CocoaWebViewPeer"/>
  /// <remarks>A <c>WKWebView</c> is an <c>NSView</c>, not an <c>NSControl</c>: it has no caption.</remarks>
  public override void SetText(string text) { }

  /// <inheritdoc/>
  /// <remarks>An <c>NSView</c> has no <c>setEnabled:</c>, and sending it would end the process.</remarks>
  public override void SetEnabled(bool enabled) { }

  /// <summary>Stops observing, forgets the view and its scripts, and takes the view out of its window.</summary>
  public override void Dispose() {
    if (!_disposed) {
      _disposed = true;
      var view = this.Handle;
      if (view != 0) {
        _views.TryRemove(view, out _);
        foreach (var (id, call) in _scripts)
          if (call.Peer == this)
            _scripts.TryRemove(id, out _);

        if (_observing)
          CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("removeObserver:forKeyPath:"), _delegate, _titleKey);

        CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("setNavigationDelegate:"), 0);
        CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("stopLoading"));
        CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("removeFromSuperview"));
      }

      base.Dispose();
      if (view != 0)
        CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("release"));
    }
  }
}
