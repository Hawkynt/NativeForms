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
/// unless <c>load-failed</c> came first → NavigationFailed; <c>notify::title</c> → DocumentTitleChanged.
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
  private double _zoom = 1.0;
  private List<(string Script, Action<string?, Exception?> Completed)>? _pendingScripts;
  private string _title = string.Empty;
  private string _loadingUrl = string.Empty;
  private bool _loadFailed;
  private bool _disposed;

  public event EventHandler<WebViewNavigatingEventArgs>? Navigating;
  public event EventHandler<WebViewNavigatedEventArgs>? Navigated;
  public event EventHandler<WebViewNavigationFailedEventArgs>? NavigationFailed;
  public event EventHandler? DocumentTitleChanged;

  /// <inheritdoc/>
  public string DocumentTitle => _title;

  /// <inheritdoc/>
  public bool CanGoBack => _widget != 0 && GtkWebKit.can_go_back(_widget) != 0;

  /// <inheritdoc/>
  public bool CanGoForward => _widget != 0 && GtkWebKit.can_go_forward(_widget) != 0;

  /// <inheritdoc/>
  protected override nint CreateWidget() => GtkWebKit.web_view_new();

  /// <inheritdoc/>
  protected override void OnWidgetRealized() {
    var self = this.PinSelf();
    NativeMethods.g_signal_connect_data(_widget, "decide-policy", (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, nint, int>)&OnDecidePolicy, self, 0, 0);
    NativeMethods.g_signal_connect_data(_widget, "load-changed", (nint)(delegate* unmanaged[Cdecl]<nint, int, nint, void>)&OnLoadChanged, self, 0, 0);
    NativeMethods.g_signal_connect_data(_widget, "load-failed", (nint)(delegate* unmanaged[Cdecl]<nint, int, nint, nint, nint, int>)&OnLoadFailed, self, 0, 0);
    NativeMethods.g_signal_connect_data(_widget, "notify::title", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnTitle, self, 0, 0);

    if (_zoom != 1.0 && GtkWebKit.set_zoom_level != null)
      GtkWebKit.set_zoom_level(_widget, _zoom);

    if (_pendingHtml is { } html)
      this.LoadHtml(html);
    else if (_pendingUrl is { } url)
      this.LoadUri(url);

    (_pendingUrl, _pendingHtml) = (null, null);

    var scripts = _pendingScripts;
    _pendingScripts = null;
    if (scripts is not null)
      foreach (var (script, completed) in scripts)
        this.ExecuteScript(script, completed);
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
    nint error = 0;
    var value = GtkWebKit.evaluate_javascript_finish(view, result, &error);
    Complete(userData, value, error);
    if (value != 0)
      NativeMethods.g_object_unref(value);
  }

  /// <summary><c>GAsyncReadyCallback</c> for <c>webkit_web_view_run_javascript</c>: the answer wraps a <c>JSCValue</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnScriptRun(nint view, nint result, nint userData) {
    nint error = 0;
    var wrapped = GtkWebKit.run_javascript_finish(view, result, &error);
    Complete(userData, wrapped == 0 ? 0 : GtkWebKit.javascript_result_get_js_value(wrapped), error);
    if (wrapped != 0)
      GtkWebKit.javascript_result_unref(wrapped);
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
      (_pendingUrl, _pendingHtml) = (url, null);
    else
      this.LoadUri(url);
  }

  /// <inheritdoc/>
  public void NavigateToString(string html) {
    if (_widget == 0)
      (_pendingUrl, _pendingHtml) = (null, html);
    else
      this.LoadHtml(html);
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

  /// <summary><c>gboolean decide-policy(WebKitWebView*, WebKitPolicyDecision*, WebKitPolicyDecisionType, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnDecidePolicy(nint view, nint decision, int type, nint userData) {
    if (type != GtkWebKit.PolicyNavigationAction || From(userData) is not { } peer || peer.Navigating is not { } handler)
      return 0;

    var action = GtkWebKit.navigation_policy_decision_get_navigation_action(decision);
    var request = action == 0 ? 0 : GtkWebKit.navigation_action_get_request(action);
    var url = request == 0 ? string.Empty : GtkWebKit.Text(GtkWebKit.uri_request_get_uri(request));
    var e = new WebViewNavigatingEventArgs(url);
    handler(peer, e);
    if (!e.Cancel)
      return 0; // WebKit's default: go ahead

    GtkWebKit.policy_decision_ignore(decision);
    return 1;
  }

  /// <summary><c>void load-changed(WebKitWebView*, WebKitLoadEvent, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnLoadChanged(nint view, int loadEvent, nint userData) {
    if (From(userData) is not { } peer)
      return;

    if (loadEvent == GtkWebKit.LoadStarted) {
      peer._loadFailed = false;
      peer._loadingUrl = GtkWebKit.Text(GtkWebKit.get_uri(view));
      return;
    }

    if (loadEvent == GtkWebKit.LoadFinished && !peer._loadFailed)
      peer.Navigated?.Invoke(peer, new(GtkWebKit.Text(GtkWebKit.get_uri(view))));
  }

  /// <summary><c>gboolean load-failed(WebKitWebView*, WebKitLoadEvent, gchar* failing_uri, GError*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnLoadFailed(nint view, int loadEvent, nint failingUri, nint error, nint userData) {
    if (From(userData) is not { } peer)
      return 0;

    peer._loadFailed = true;

    // GError: { GQuark domain; gint code; gchar* message; }.
    var domain = error == 0 ? string.Empty : GtkWebKit.Text(NativeMethods.g_quark_to_string(*(uint*)error));
    var code = error == 0 ? 0 : *(int*)(error + sizeof(uint));
    if (domain == "WebKitPolicyError" && code == GtkWebKit.PolicyErrorInterrupted)
      return 0; // a navigation the core cancelled — the contract is silence

    var url = failingUri != 0 ? GtkWebKit.Text(failingUri) : peer._loadingUrl;
    peer.NavigationFailed?.Invoke(peer, new(url, MapError(domain, code), code));
    return 0; // let WebKit show its own error page, as WebView2 does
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
    if (From(userData) is not { } peer)
      return;

    peer._title = GtkWebKit.Text(GtkWebKit.get_title(view));
    peer.DocumentTitleChanged?.Invoke(peer, EventArgs.Empty);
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
