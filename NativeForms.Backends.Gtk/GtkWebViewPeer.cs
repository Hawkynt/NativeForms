using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for a <see cref="WebView"/> (#134): a <c>WebKitWebView</c>, which is a <c>GtkWidget</c> and so
/// sits in the parent's <c>GtkFixed</c> like every other child.
/// </summary>
/// <remarks>
/// <para>
/// WebKitGTK creates its view synchronously, so unlike WebView2 nothing has to wait: a navigation requested
/// before the widget exists is buffered and issued as the widget is created. The signals map one to one:
/// <c>decide-policy</c> (a navigation action) → Navigating, cancelled through
/// <c>webkit_policy_decision_ignore</c>; <c>load-changed</c> reaching <c>WEBKIT_LOAD_FINISHED</c> → Navigated
/// unless <c>load-failed</c> came first → NavigationFailed; <c>notify::title</c> → DocumentTitleChanged;
/// <c>create</c> → NewWindowRequested (answered with no view); <c>notify::estimated-load-progress</c>, between the
/// load's start and finish → ProgressChanged; a response decision for a type WebKit cannot show → DownloadStarting.
/// The document script is a top-frame user script injected at document start.
/// </para>
/// <para>
/// WebKit asks <c>decide-policy</c> for sub-frame navigations too and offers no main-frame test on the decision,
/// so Navigating is also raised for an <c>&lt;iframe&gt;</c> load here; cancelling it keeps the frame empty.
/// </para>
/// <para>
/// Print opens GTK's print dialog through <c>webkit_print_operation_run_dialog</c>, parented to the toplevel
/// window. The zoom is <c>webkit_web_view_set_zoom_level</c>; WebKit already draws at the widget's scale factor,
/// so 1 is the right size for the display. A script's answer arrives on the main loop through a
/// <c>GAsyncReadyCallback</c> whose user data is a handle to the pending call; a call whose peer was disposed in
/// the meantime frees the handle and reports nothing.
/// </para>
/// </remarks>
internal sealed unsafe class GtkWebViewPeer : GtkControlPeer, IWebViewPeer {
  private string? _pendingUrl;
  private string? _pendingHtml;
  private (byte[]? PostData, string? Headers)? _pendingRequest;
  private bool _posting;
  private double _zoom = 1.0;
  private List<(string Script, Action<string?, Exception?> Completed)>? _pendingScripts;
  private string _title = string.Empty;
  private string _loadingUrl = string.Empty;
  private string? _documentScript;
  private long _progress = -1;
  private bool _loadFailed;
  private bool _disposed;
  private bool _messages;
  private bool _messagesConnected;

  public event EventHandler<WebViewNavigatingEventArgs>? Navigating;
  public event EventHandler<WebViewNavigatedEventArgs>? Navigated;
  public event EventHandler<WebViewNavigationFailedEventArgs>? NavigationFailed;
  public event EventHandler? DocumentTitleChanged;
  public event EventHandler<WebViewNewWindowEventArgs>? NewWindowRequested;
  public event EventHandler<WebViewProgressChangedEventArgs>? ProgressChanged;
  public event EventHandler<WebViewDownloadStartingEventArgs>? DownloadStarting;
  public event EventHandler<WebViewMessageReceivedEventArgs>? MessageReceived;

  /// <inheritdoc/>
  public string DocumentTitle => _title;

  /// <inheritdoc/>
  public bool CanGoBack => _widget != 0 && GtkWebKit.can_go_back(_widget) != 0;

  /// <inheritdoc/>
  public bool CanGoForward => _widget != 0 && GtkWebKit.can_go_forward(_widget) != 0;

  /// <inheritdoc />
  private protected override bool OffersKeys => false;

  /// <inheritdoc />
  private protected override bool WearsTheme => false;

  /// <inheritdoc/>
  protected override nint CreateWidget() => GtkWebKit.web_view_new();

  /// <inheritdoc/>
  protected override void OnWidgetRealized() {
    var self = this.PinSelf();
    NativeMethods.g_signal_connect_data(_widget, "decide-policy", (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, nint, int>)&OnDecidePolicy, self, 0, 0);
    NativeMethods.g_signal_connect_data(_widget, "load-changed", (nint)(delegate* unmanaged[Cdecl]<nint, int, nint, void>)&OnLoadChanged, self, 0, 0);
    NativeMethods.g_signal_connect_data(_widget, "load-failed", (nint)(delegate* unmanaged[Cdecl]<nint, int, nint, nint, nint, int>)&OnLoadFailed, self, 0, 0);
    NativeMethods.g_signal_connect_data(_widget, "notify::title", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnTitle, self, 0, 0);
    NativeMethods.g_signal_connect_data(_widget, "create", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, nint>)&OnCreate, self, 0, 0);
    if (GtkWebKit.get_estimated_load_progress != null)
      NativeMethods.g_signal_connect_data(_widget, "notify::estimated-load-progress", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnProgress, self, 0, 0);

    if (_messages)
      this.ConnectMessages();

    if (_documentScript is { } documentScript)
      this.InstallDocumentScript(documentScript);

    if (_zoom != 1.0 && GtkWebKit.set_zoom_level != null)
      GtkWebKit.set_zoom_level(_widget, _zoom);

    if (_pendingHtml is { } html)
      this.LoadHtml(html);
    else if (_pendingUrl is { } url && _pendingRequest is { } request)
      this.LoadRequest(url, request.PostData, request.Headers);
    else if (_pendingUrl is { } plain)
      this.LoadUri(plain);

    (_pendingUrl, _pendingHtml, _pendingRequest) = (null, null, null);

    var scripts = _pendingScripts;
    _pendingScripts = null;
    if (scripts is not null)
      foreach (var (script, completed) in scripts)
        this.ExecuteScript(script, completed);
  }

  /// <inheritdoc/>
  public void Stop() {
    if (_widget != 0 && GtkWebKit.stop_loading != null)
      GtkWebKit.stop_loading(_widget);
  }

  /// <inheritdoc/>
  /// <remarks>A top-frame user script injected at document start, in the view's own user content manager.</remarks>
  public void SetDocumentScript(string? script) {
    _documentScript = script;
    if (_widget != 0)
      this.InstallDocumentScript(script);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// A script message handler named <c>nativeForms</c> on the view's user content manager, which gives pages
  /// <c>window.webkit.messageHandlers.nativeForms.postMessage</c>; its <c>script-message-received::nativeForms</c>
  /// signal raises <see cref="MessageReceived"/>.
  /// </remarks>
  public void EnableMessages() {
    _messages = true;
    if (_widget != 0)
      this.ConnectMessages();
  }

  private void ConnectMessages() {
    if (_messagesConnected || !GtkWebKit.CanReceiveMessages)
      return;

    var manager = GtkWebKit.get_user_content_manager(_widget);
    if (manager == 0)
      return;

    _messagesConnected = true;
    NativeMethods.g_signal_connect_data(manager, "script-message-received::nativeForms", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnScriptMessage, this.PinSelf(), 0, 0);
    fixed (byte* name = GtkWebKit.Utf8("nativeForms"))
      GtkWebKit.user_content_manager_register_script_message_handler(manager, name);
  }

  /// <summary><c>void script-message-received(WebKitUserContentManager*, WebKitJavascriptResult*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnScriptMessage(nint manager, nint result, nint userData) {
    try {
      if (From(userData) is not { } peer || result == 0)
        return;

      var value = GtkWebKit.javascript_result_get_js_value(result);
      if (value == 0)
        return;

      var text = GtkWebKit.jsc_value_to_string(value);
      var message = GtkWebKit.Text(text);
      if (text != 0)
        NativeMethods.g_free(text);

      peer.MessageReceived?.Invoke(peer, new(message));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  private void InstallDocumentScript(string? script) {
    if (!GtkWebKit.CanSetDocumentScripts)
      return;

    var manager = GtkWebKit.get_user_content_manager(_widget);
    if (manager == 0)
      return;

    GtkWebKit.user_content_manager_remove_all_scripts(manager);
    if (script is null)
      return;

    nint userScript;
    fixed (byte* text = GtkWebKit.Utf8(script))
      userScript = GtkWebKit.user_script_new(text, GtkWebKit.InjectTopFrame, GtkWebKit.InjectAtDocumentStart, 0, 0);

    if (userScript == 0)
      return;

    GtkWebKit.user_content_manager_add_script(manager, userScript);
    GtkWebKit.user_script_unref(userScript);
  }

  /// <summary>Reports the load's progress out of 100, once per step.</summary>
  private void ReportProgress(long progress) {
    if (progress == _progress)
      return;

    _progress = progress;
    ProgressChanged?.Invoke(this, new(progress, 100));
  }

  /// <inheritdoc/>
  public void Print() {
    if (_widget == 0 || GtkWebKit.print_operation_new == null || GtkWebKit.print_operation_run_dialog == null)
      return;

    var operation = GtkWebKit.print_operation_new(_widget);
    if (operation == 0)
      return;

    var toplevel = NativeMethods.gtk_widget_get_toplevel(_widget);
    var parent = toplevel != 0 && NativeMethods.gtk_widget_is_toplevel(toplevel) != 0 ? toplevel : 0;

    // Modal: GTK runs the dialog's own loop; WebKit keeps the operation alive while it prints.
    GtkWebKit.print_operation_run_dialog(operation, parent);
    NativeMethods.g_object_unref(operation);
  }

  /// <inheritdoc/>
  public void SetZoomFactor(double factor) {
    _zoom = factor;
    if (_widget != 0 && GtkWebKit.set_zoom_level != null)
      GtkWebKit.set_zoom_level(_widget, factor);
  }

  /// <inheritdoc/>
  public void ExecuteScript(string script, Action<string?, Exception?> completed) {
    if (!GtkWebKit.CanRunScripts) {
      completed(null, new NotSupportedException("This WebKitGTK cannot run scripts."));
      return;
    }

    if (_widget == 0) {
      (_pendingScripts ??= []).Add((script, completed));
      return;
    }

    var call = GCHandle.ToIntPtr(GCHandle.Alloc(new ScriptCall(this, completed)));
    fixed (byte* text = GtkWebKit.Utf8(script))
      if (GtkWebKit.evaluate_javascript != null)
        GtkWebKit.evaluate_javascript(_widget, text, -1, null, null, 0, (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnScriptEvaluated, call);
      else
        GtkWebKit.run_javascript(_widget, text, 0, (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnScriptRun, call);
  }

  /// <summary><c>GAsyncReadyCallback</c> for <c>webkit_web_view_evaluate_javascript</c>: the answer is a <c>JSCValue</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnScriptEvaluated(nint view, nint result, nint userData) {
    try {
      nint error = 0;
      var value = GtkWebKit.evaluate_javascript_finish(view, result, &error);
      Complete(userData, value, error);
      if (value != 0)
        NativeMethods.g_object_unref(value);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary><c>GAsyncReadyCallback</c> for <c>webkit_web_view_run_javascript</c>: the answer wraps a <c>JSCValue</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnScriptRun(nint view, nint result, nint userData) {
    try {
      nint error = 0;
      var wrapped = GtkWebKit.run_javascript_finish(view, result, &error);
      Complete(userData, wrapped == 0 ? 0 : GtkWebKit.javascript_result_get_js_value(wrapped), error);
      if (wrapped != 0)
        GtkWebKit.javascript_result_unref(wrapped);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Reports one script's answer — JSON of <paramref name="value"/>, or the <paramref name="error"/> — and frees the call.</summary>
  private static void Complete(nint userData, nint value, nint error) {
    var handle = GCHandle.FromIntPtr(userData);
    var call = handle.Target as ScriptCall;
    handle.Free();

    string? json = null;
    Exception? failure = null;
    if (error != 0) {
      var (code, message) = GtkWebKit.ErrorOf(error);
      GtkWebKit.g_error_free(error);
      failure = new WebViewScriptException(message, code);
    } else if (value != 0) {
      // NULL for undefined and for values JSON cannot express: the core reads that as "null".
      var text = GtkWebKit.jsc_value_to_json(value, 0);
      if (text != 0) {
        json = GtkWebKit.Text(text);
        NativeMethods.g_free(text);
      }
    }

    if (call is { Peer._disposed: false })
      call.Completed(json, failure);
  }

  /// <inheritdoc/>
  public void Navigate(string url) {
    if (_widget == 0)
      (_pendingUrl, _pendingHtml, _pendingRequest) = (url, null, null);
    else
      this.LoadUri(url);
  }

  /// <inheritdoc/>
  public void NavigateToString(string html) {
    if (_widget == 0)
      (_pendingUrl, _pendingHtml, _pendingRequest) = (null, html, null);
    else
      this.LoadHtml(html);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Headers go on a <c>WebKitURIRequest</c> through <c>webkit_uri_request_get_http_headers</c>. WebKitGTK gives a
  /// navigation no body, so a body is posted by a form: a page of hidden fields, decoded from the body as
  /// <c>application/x-www-form-urlencoded</c>, submits itself to the address. That page's own load is not reported,
  /// and stepping back onto it steps back once more instead of posting again.
  /// </remarks>
  public void Navigate(string url, byte[]? postData, string? headers) {
    if (_widget == 0)
      (_pendingUrl, _pendingHtml, _pendingRequest) = (url, null, (postData, headers));
    else
      this.LoadRequest(url, postData, headers);
  }

  private void LoadRequest(string url, byte[]? postData, string? headers) {
    if (postData is not null) {
      _posting = true;
      this.LoadHtml(PostPage(url, postData));
      return;
    }

    if (!GtkWebKit.CanLoadRequests) {
      this.LoadUri(url);
      return;
    }

    nint request;
    fixed (byte* text = GtkWebKit.Utf8(url))
      request = GtkWebKit.uri_request_new(text);
    if (request == 0) {
      this.LoadUri(url);
      return;
    }

    var fields = GtkWebKit.uri_request_get_http_headers(request);
    if (fields != 0)
      foreach (var (name, value) in WebViewRequest.Headers(headers))
        fixed (byte* n = GtkWebKit.Utf8(name), v = GtkWebKit.Utf8(value))
          GtkWebKit.soup_message_headers_append(fields, n, v);

    GtkWebKit.load_request(_widget, request);
    NativeMethods.g_object_unref(request);
  }

  /// <summary>The page that posts <paramref name="body"/>'s fields to <paramref name="url"/> as it loads, once.</summary>
  internal static string PostPage(string url, byte[] body) {
    var page = new System.Text.StringBuilder("<!DOCTYPE html><html><body><form method=\"post\" enctype=\"application/x-www-form-urlencoded\" accept-charset=\"utf-8\" action=\"")
      .Append(System.Net.WebUtility.HtmlEncode(url)).Append("\">");
    foreach (var (name, value) in WebViewRequest.FormFields(body))
      page.Append("<input type=\"hidden\" name=\"").Append(System.Net.WebUtility.HtmlEncode(name))
        .Append("\" value=\"").Append(System.Net.WebUtility.HtmlEncode(value)).Append("\">");
    return page.Append("</form><script>if(history.state&&history.state.nativeFormsPost)history.back();")
      .Append("else{history.replaceState({nativeFormsPost:1},'');document.forms[0].submit();}</script></body></html>").ToString();
  }

  /// <inheritdoc/>
  public void GoBack() {
    if (_widget != 0)
      GtkWebKit.go_back(_widget);
  }

  /// <inheritdoc/>
  public void GoForward() {
    if (_widget != 0)
      GtkWebKit.go_forward(_widget);
  }

  /// <inheritdoc/>
  public void Reload() {
    if (_widget != 0)
      GtkWebKit.reload(_widget);
  }

  private void LoadUri(string url) {
    fixed (byte* text = GtkWebKit.Utf8(url))
      GtkWebKit.load_uri(_widget, text);
  }

  private void LoadHtml(string html) {
    fixed (byte* text = GtkWebKit.Utf8(html))
      GtkWebKit.load_html(_widget, text, null);
  }

  private static GtkWebViewPeer? From(nint userData)
      => userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkWebViewPeer { _disposed: false } peer ? peer : null;

  /// <summary>
  /// <c>gboolean decide-policy(WebKitWebView*, WebKitPolicyDecision*, WebKitPolicyDecisionType, gpointer)</c>: a
  /// navigation action → Navigating; a response WebKit cannot show, which it would download → DownloadStarting.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnDecidePolicy(nint view, nint decision, int type, nint userData) {
    try {
      if (From(userData) is not { } peer)
        return 0;

      if (type == GtkWebKit.PolicyResponse)
        return peer.DecideResponse(decision);

      if (type != GtkWebKit.PolicyNavigationAction || peer.Navigating is not { } handler)
        return 0;

      var action = GtkWebKit.navigation_policy_decision_get_navigation_action(decision);
      var request = action == 0 ? 0 : GtkWebKit.navigation_action_get_request(action);
      var url = request == 0 ? string.Empty : GtkWebKit.Text(GtkWebKit.uri_request_get_uri(request));
      if (peer._posting && url == "about:blank")
        return 0; // the page that posts a request body: not a navigation of the caller's
      var frame = GtkWebKit.navigation_policy_decision_get_frame_name == null ? string.Empty : GtkWebKit.Text(GtkWebKit.navigation_policy_decision_get_frame_name(decision));
      var e = new WebViewNavigatingEventArgs(url, frame);
      handler(peer, e);
      if (!e.Cancel)
        return 0; // WebKit's default: go ahead

      GtkWebKit.policy_decision_ignore(decision);
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>A response decision: WebKit downloads what it cannot show, so that is announced first, and refused when cancelled.</summary>
  private int DecideResponse(nint decision) {
    if (DownloadStarting is not { } handler || !GtkWebKit.CanSeeDownloads || GtkWebKit.response_policy_decision_is_mime_type_supported(decision) != 0)
      return 0;

    var request = GtkWebKit.response_policy_decision_get_request(decision);
    var url = request == 0 ? string.Empty : GtkWebKit.Text(GtkWebKit.uri_request_get_uri(request));
    var response = GtkWebKit.response_policy_decision_get_response == null ? 0 : GtkWebKit.response_policy_decision_get_response(decision);
    var name = response == 0 || GtkWebKit.uri_response_get_suggested_filename == null ? string.Empty : GtkWebKit.Text(GtkWebKit.uri_response_get_suggested_filename(response));
    var e = new WebViewDownloadStartingEventArgs(url, name);
    handler(this, e);
    if (!e.Cancel)
      return 0; // WebKit's default: download it

    GtkWebKit.policy_decision_ignore(decision);
    return 1;
  }

  /// <summary><c>GtkWidget* create(WebKitWebView*, WebKitNavigationAction*, gpointer)</c>: no new view, ever — the core decides.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint OnCreate(nint view, nint action, nint userData) {
    try {
      if (From(userData) is not { } peer || peer.NewWindowRequested is not { } handler)
        return 0;

      var request = action == 0 ? 0 : GtkWebKit.navigation_action_get_request(action);
      handler(peer, new(request == 0 ? string.Empty : GtkWebKit.Text(GtkWebKit.uri_request_get_uri(request))));
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary><c>void notify::estimated-load-progress(GObject*, GParamSpec*, gpointer)</c>, between a load's start and finish.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnProgress(nint view, nint spec, nint userData) {
    try {
      if (From(userData) is { _progress: >= 0 } peer)
        peer.ReportProgress((long)Math.Round(Math.Clamp(GtkWebKit.get_estimated_load_progress(view), 0, 1) * 100));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary><c>void load-changed(WebKitWebView*, WebKitLoadEvent, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnLoadChanged(nint view, int loadEvent, nint userData) {
    try {
      if (From(userData) is not { } peer)
        return;

      // The page that posts a request body loads unreported; the post it submits is the navigation.
      if (peer._posting) {
        if (GtkWebKit.Text(GtkWebKit.get_uri(view)) == "about:blank") {
          if (loadEvent == GtkWebKit.LoadFinished)
            peer._posting = false;
          return;
        }

        peer._posting = false;
      }

      if (loadEvent == GtkWebKit.LoadStarted) {
        peer._loadFailed = false;
        peer._loadingUrl = GtkWebKit.Text(GtkWebKit.get_uri(view));
        peer._progress = -1;
        peer.ReportProgress(0);
        return;
      }

      if (loadEvent != GtkWebKit.LoadFinished)
        return;

      if (peer._progress >= 0)
        peer.ReportProgress(100);

      peer._progress = -1;
      if (!peer._loadFailed)
        peer.Navigated?.Invoke(peer, new(GtkWebKit.Text(GtkWebKit.get_uri(view))));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary><c>gboolean load-failed(WebKitWebView*, WebKitLoadEvent, gchar* failing_uri, GError*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnLoadFailed(nint view, int loadEvent, nint failingUri, nint error, nint userData) {
    try {
      if (From(userData) is not { } peer)
        return 0;

      if (peer._posting && (failingUri == 0 || GtkWebKit.Text(failingUri) == "about:blank"))
        return 0; // the posting page, cut short by its own post

      peer._loadFailed = true;

      // GError: { GQuark domain; gint code; gchar* message; }.
      var domain = error == 0 ? string.Empty : GtkWebKit.Text(NativeMethods.g_quark_to_string(*(uint*)error));
      var code = error == 0 ? 0 : *(int*)(error + sizeof(uint));
      if (domain == "WebKitPolicyError" && code == GtkWebKit.PolicyErrorInterrupted)
        return 0; // a navigation the core cancelled — the contract is silence

      var url = failingUri != 0 ? GtkWebKit.Text(failingUri) : peer._loadingUrl;
      peer.NavigationFailed?.Invoke(peer, new(url, MapError(domain, code), code));
      return 0; // let WebKit show its own error page, as WebView2 does
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Folds a <c>GError</c> domain and code into the toolkit's coarser kinds.</summary>
  internal static WebViewError MapError(string domain, int code) => domain switch {
    "WebKitNetworkError" when code == GtkWebKit.NetworkErrorCancelled => WebViewError.Aborted,
    _ when domain.Contains("resolver", StringComparison.OrdinalIgnoreCase) => WebViewError.HostNotFound,
    _ when domain.Contains("tls", StringComparison.OrdinalIgnoreCase) => WebViewError.Certificate,
    _ => WebViewError.Unknown,
  };

  /// <summary><c>void notify::title(GObject*, GParamSpec*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnTitle(nint view, nint spec, nint userData) {
    try {
      if (From(userData) is not { } peer)
        return;

      peer._title = GtkWebKit.Text(GtkWebKit.get_title(view));
      peer.DocumentTitleChanged?.Invoke(peer, EventArgs.Empty);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <inheritdoc/>
  public override void Dispose() {
    _disposed = true; // destroying emits signals; none may reach the core any more
    _pendingScripts = null;
    base.Dispose();
  }

  /// <summary>One script on its way through WebKit: the peer that asked, and whom to tell.</summary>
  private sealed class ScriptCall(GtkWebViewPeer peer, Action<string?, Exception?> completed) {
    public readonly GtkWebViewPeer Peer = peer;
    public readonly Action<string?, Exception?> Completed = completed;
  }
}
