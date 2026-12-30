using System.Runtime.InteropServices;
using System.Text;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The WebKitGTK entry points behind <see cref="GtkWebViewPeer"/> (#134), resolved on first use.
/// </summary>
/// <remarks>
/// <para>
/// WebKitGTK is optional: a desktop without it must still run every other control. The library is loaded
/// with <see cref="NativeLibrary.TryLoad(string, out IntPtr)"/> — <c>libwebkit2gtk-4.1</c> (libsoup 3), falling
/// back to <c>libwebkit2gtk-4.0</c> (libsoup 2); both are the GTK 3 builds — and its exports are called through
/// unmanaged function pointers. <c>[LibraryImport]</c> cannot name a library with two possible sonames, and a
/// missing library must answer "not available" instead of throwing on the first call; function pointers resolved
/// once are as trim- and AOT-safe as the generated stubs.
/// </para>
/// <para>
/// The entry points behind printing, zooming, scripts, document scripts, progress, downloads and stopping are optional: a WebKitGTK without one still hosts pages,
/// and the member it serves does nothing (or, for a script, reports that it cannot run). Scripts prefer
/// <c>webkit_web_view_evaluate_javascript</c> (WebKitGTK 2.40) and fall back to the older
/// <c>webkit_web_view_run_javascript</c>; both hand back a <c>JSCValue</c> that <c>jsc_value_to_json</c> serializes.
/// </para>
/// <para>All strings are UTF-8; strings WebKit returns are owned by the object they came from.</para>
/// </remarks>
internal static unsafe partial class GtkWebKit {
  /// <summary><c>WEBKIT_POLICY_DECISION_TYPE_NAVIGATION_ACTION</c>.</summary>
  internal const int PolicyNavigationAction = 0;

  /// <summary><c>WEBKIT_POLICY_DECISION_TYPE_RESPONSE</c>.</summary>
  internal const int PolicyResponse = 2;

  /// <summary><c>WEBKIT_USER_CONTENT_INJECT_TOP_FRAME</c>.</summary>
  internal const int InjectTopFrame = 1;

  /// <summary><c>WEBKIT_USER_SCRIPT_INJECT_AT_DOCUMENT_START</c>.</summary>
  internal const int InjectAtDocumentStart = 0;

  /// <summary><c>WEBKIT_LOAD_STARTED</c>.</summary>
  internal const int LoadStarted = 0;

  /// <summary><c>WEBKIT_LOAD_FINISHED</c>.</summary>
  internal const int LoadFinished = 3;

  /// <summary><c>WEBKIT_NETWORK_ERROR_CANCELLED</c> in the <c>WebKitNetworkError</c> domain.</summary>
  internal const int NetworkErrorCancelled = 302;

  /// <summary><c>WEBKIT_POLICY_ERROR_FRAME_LOAD_INTERRUPTED_BY_POLICY_CHANGE</c> — what a cancelled navigation produces.</summary>
  internal const int PolicyErrorInterrupted = 102;

  private static int _probe;

  internal static delegate* unmanaged[Cdecl]<nint> web_view_new;
  internal static delegate* unmanaged[Cdecl]<nint, byte*, void> load_uri;
  internal static delegate* unmanaged[Cdecl]<nint, byte*, byte*, void> load_html;
  internal static delegate* unmanaged[Cdecl]<nint, void> go_back;
  internal static delegate* unmanaged[Cdecl]<nint, void> go_forward;
  internal static delegate* unmanaged[Cdecl]<nint, void> reload;
  internal static delegate* unmanaged[Cdecl]<nint, int> can_go_back;
  internal static delegate* unmanaged[Cdecl]<nint, int> can_go_forward;
  internal static delegate* unmanaged[Cdecl]<nint, nint> get_title;
  internal static delegate* unmanaged[Cdecl]<nint, nint> get_uri;
  internal static delegate* unmanaged[Cdecl]<nint, nint> navigation_policy_decision_get_navigation_action;
  internal static delegate* unmanaged[Cdecl]<nint, nint> navigation_action_get_request;
  internal static delegate* unmanaged[Cdecl]<nint, nint> uri_request_get_uri;
  internal static delegate* unmanaged[Cdecl]<nint, void> policy_decision_ignore;

  // Optional: zero when this WebKitGTK lacks them.
  internal static delegate* unmanaged[Cdecl]<nint, double, void> set_zoom_level;
  internal static delegate* unmanaged[Cdecl]<nint, nint> print_operation_new;
  internal static delegate* unmanaged[Cdecl]<nint, nint, int> print_operation_run_dialog;
  internal static delegate* unmanaged[Cdecl]<nint, byte*, nint, byte*, byte*, nint, nint, nint, void> evaluate_javascript;
  internal static delegate* unmanaged[Cdecl]<nint, nint, nint*, nint> evaluate_javascript_finish;
  internal static delegate* unmanaged[Cdecl]<nint, byte*, nint, nint, nint, void> run_javascript;
  internal static delegate* unmanaged[Cdecl]<nint, nint, nint*, nint> run_javascript_finish;
  internal static delegate* unmanaged[Cdecl]<nint, nint> javascript_result_get_js_value;
  internal static delegate* unmanaged[Cdecl]<nint, void> javascript_result_unref;
  internal static delegate* unmanaged[Cdecl]<nint, uint, nint> jsc_value_to_json;
  internal static delegate* unmanaged[Cdecl]<nint, void> g_error_free;
  internal static delegate* unmanaged[Cdecl]<nint, void> stop_loading;
  internal static delegate* unmanaged[Cdecl]<nint, double> get_estimated_load_progress;
  internal static delegate* unmanaged[Cdecl]<nint, nint> navigation_policy_decision_get_frame_name;
  internal static delegate* unmanaged[Cdecl]<nint, int> response_policy_decision_is_mime_type_supported;
  internal static delegate* unmanaged[Cdecl]<nint, nint> response_policy_decision_get_request;
  internal static delegate* unmanaged[Cdecl]<nint, nint> response_policy_decision_get_response;
  internal static delegate* unmanaged[Cdecl]<nint, nint> uri_response_get_suggested_filename;
  internal static delegate* unmanaged[Cdecl]<nint, nint> get_user_content_manager;
  internal static delegate* unmanaged[Cdecl]<nint, void> user_content_manager_remove_all_scripts;
  internal static delegate* unmanaged[Cdecl]<nint, nint, void> user_content_manager_add_script;
  internal static delegate* unmanaged[Cdecl]<byte*, int, int, nint, nint, nint> user_script_new;
  internal static delegate* unmanaged[Cdecl]<nint, void> user_script_unref;
  internal static delegate* unmanaged[Cdecl]<byte*, nint> uri_request_new;
  internal static delegate* unmanaged[Cdecl]<nint, nint> uri_request_get_http_headers;
  internal static delegate* unmanaged[Cdecl]<nint, nint, void> load_request;
  internal static delegate* unmanaged[Cdecl]<nint, byte*, byte*, void> soup_message_headers_append;
  internal static delegate* unmanaged[Cdecl]<nint, byte*, int> user_content_manager_register_script_message_handler;
  internal static delegate* unmanaged[Cdecl]<nint, nint> jsc_value_to_string;
  internal static delegate* unmanaged[Cdecl]<uint> get_major_version;
  internal static delegate* unmanaged[Cdecl]<uint> get_minor_version;
  internal static delegate* unmanaged[Cdecl]<uint> get_micro_version;

  /// <summary>Whether a navigation can carry headers of the caller's: a request object, its headers and libsoup's append.</summary>
  internal static bool CanLoadRequests
      => uri_request_new != null && uri_request_get_http_headers != null && load_request != null && soup_message_headers_append != null;

  /// <summary>
  /// Whether pages can post messages to the host: a script message handler on the user content manager, whose
  /// <c>WebKitJavascriptResult</c> carries a <c>JSCValue</c> read as a string.
  /// </summary>
  internal static bool CanReceiveMessages
      => get_user_content_manager != null && user_content_manager_register_script_message_handler != null
      && javascript_result_get_js_value != null && jsc_value_to_string != null;

  /// <summary>WebKitGTK's version, <c>major.minor.micro</c>, or <see langword="null"/> where it cannot tell.</summary>
  internal static string? Version
      => IsAvailable && get_major_version != null && get_minor_version != null && get_micro_version != null
        ? $"{get_major_version()}.{get_minor_version()}.{get_micro_version()}"
        : null;

  /// <summary>Whether document scripts can be installed: the user content manager and user scripts.</summary>
  internal static bool CanSetDocumentScripts
      => get_user_content_manager != null && user_content_manager_remove_all_scripts != null
      && user_content_manager_add_script != null && user_script_new != null && user_script_unref != null;

  /// <summary>Whether downloads can be told from responses: the response decision's MIME test and request.</summary>
  internal static bool CanSeeDownloads
      => response_policy_decision_is_mime_type_supported != null && response_policy_decision_get_request != null;

  /// <summary>Whether scripts can run: one of the two script entry points, its result reader and the serializer.</summary>
  internal static bool CanRunScripts
      => jsc_value_to_json != null && g_error_free != null
      && (evaluate_javascript != null && evaluate_javascript_finish != null
          || run_javascript != null && run_javascript_finish != null && javascript_result_get_js_value != null && javascript_result_unref != null);

  /// <summary>Whether WebKitGTK is installed and every entry point the peer calls was found.</summary>
  internal static bool IsAvailable {
    get {
      if (_probe == 0)
        _probe = OperatingSystem.IsLinux() && Probe() ? 1 : -1;

      return _probe > 0;
    }
  }

  private static bool Probe() {
    if (!NativeLibrary.TryLoad("libwebkit2gtk-4.1.so.0", out var library)
        && !NativeLibrary.TryLoad("libwebkit2gtk-4.0.so.37", out library))
      return false;

    nint Export(string name) => NativeLibrary.TryGetExport(library, name, out var symbol) ? symbol : 0;

    var all = new[] {
      Export("webkit_web_view_new"),
      Export("webkit_web_view_load_uri"),
      Export("webkit_web_view_load_html"),
      Export("webkit_web_view_go_back"),
      Export("webkit_web_view_go_forward"),
      Export("webkit_web_view_reload"),
      Export("webkit_web_view_can_go_back"),
      Export("webkit_web_view_can_go_forward"),
      Export("webkit_web_view_get_title"),
      Export("webkit_web_view_get_uri"),
      Export("webkit_navigation_policy_decision_get_navigation_action"),
      Export("webkit_navigation_action_get_request"),
      Export("webkit_uri_request_get_uri"),
      Export("webkit_policy_decision_ignore"),
    };
    if (Array.IndexOf(all, (nint)0) >= 0)
      return false;

    web_view_new = (delegate* unmanaged[Cdecl]<nint>)all[0];
    load_uri = (delegate* unmanaged[Cdecl]<nint, byte*, void>)all[1];
    load_html = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, void>)all[2];
    go_back = (delegate* unmanaged[Cdecl]<nint, void>)all[3];
    go_forward = (delegate* unmanaged[Cdecl]<nint, void>)all[4];
    reload = (delegate* unmanaged[Cdecl]<nint, void>)all[5];
    can_go_back = (delegate* unmanaged[Cdecl]<nint, int>)all[6];
    can_go_forward = (delegate* unmanaged[Cdecl]<nint, int>)all[7];
    get_title = (delegate* unmanaged[Cdecl]<nint, nint>)all[8];
    get_uri = (delegate* unmanaged[Cdecl]<nint, nint>)all[9];
    navigation_policy_decision_get_navigation_action = (delegate* unmanaged[Cdecl]<nint, nint>)all[10];
    navigation_action_get_request = (delegate* unmanaged[Cdecl]<nint, nint>)all[11];
    uri_request_get_uri = (delegate* unmanaged[Cdecl]<nint, nint>)all[12];
    policy_decision_ignore = (delegate* unmanaged[Cdecl]<nint, void>)all[13];

    set_zoom_level = (delegate* unmanaged[Cdecl]<nint, double, void>)Export("webkit_web_view_set_zoom_level");
    print_operation_new = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_print_operation_new");
    print_operation_run_dialog = (delegate* unmanaged[Cdecl]<nint, nint, int>)Export("webkit_print_operation_run_dialog");
    evaluate_javascript = (delegate* unmanaged[Cdecl]<nint, byte*, nint, byte*, byte*, nint, nint, nint, void>)Export("webkit_web_view_evaluate_javascript");
    evaluate_javascript_finish = (delegate* unmanaged[Cdecl]<nint, nint, nint*, nint>)Export("webkit_web_view_evaluate_javascript_finish");
    run_javascript = (delegate* unmanaged[Cdecl]<nint, byte*, nint, nint, nint, void>)Export("webkit_web_view_run_javascript");
    run_javascript_finish = (delegate* unmanaged[Cdecl]<nint, nint, nint*, nint>)Export("webkit_web_view_run_javascript_finish");
    javascript_result_get_js_value = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_javascript_result_get_js_value");
    javascript_result_unref = (delegate* unmanaged[Cdecl]<nint, void>)Export("webkit_javascript_result_unref");
    g_error_free = (delegate* unmanaged[Cdecl]<nint, void>)Export("g_error_free");
    stop_loading = (delegate* unmanaged[Cdecl]<nint, void>)Export("webkit_web_view_stop_loading");
    get_estimated_load_progress = (delegate* unmanaged[Cdecl]<nint, double>)Export("webkit_web_view_get_estimated_load_progress");
    navigation_policy_decision_get_frame_name = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_navigation_policy_decision_get_frame_name");
    response_policy_decision_is_mime_type_supported = (delegate* unmanaged[Cdecl]<nint, int>)Export("webkit_response_policy_decision_is_mime_type_supported");
    response_policy_decision_get_request = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_response_policy_decision_get_request");
    response_policy_decision_get_response = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_response_policy_decision_get_response");
    uri_response_get_suggested_filename = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_uri_response_get_suggested_filename");
    get_user_content_manager = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_web_view_get_user_content_manager");
    user_content_manager_remove_all_scripts = (delegate* unmanaged[Cdecl]<nint, void>)Export("webkit_user_content_manager_remove_all_scripts");
    user_content_manager_add_script = (delegate* unmanaged[Cdecl]<nint, nint, void>)Export("webkit_user_content_manager_add_script");
    user_script_new = (delegate* unmanaged[Cdecl]<byte*, int, int, nint, nint, nint>)Export("webkit_user_script_new");
    user_script_unref = (delegate* unmanaged[Cdecl]<nint, void>)Export("webkit_user_script_unref");

    uri_request_new = (delegate* unmanaged[Cdecl]<byte*, nint>)Export("webkit_uri_request_new");
    uri_request_get_http_headers = (delegate* unmanaged[Cdecl]<nint, nint>)Export("webkit_uri_request_get_http_headers");
    load_request = (delegate* unmanaged[Cdecl]<nint, nint, void>)Export("webkit_web_view_load_request");

    user_content_manager_register_script_message_handler = (delegate* unmanaged[Cdecl]<nint, byte*, int>)Export("webkit_user_content_manager_register_script_message_handler");
    get_major_version = (delegate* unmanaged[Cdecl]<uint>)Export("webkit_get_major_version");
    get_minor_version = (delegate* unmanaged[Cdecl]<uint>)Export("webkit_get_minor_version");
    get_micro_version = (delegate* unmanaged[Cdecl]<uint>)Export("webkit_get_micro_version");

    // libsoup is WebKit's own dependency too (libsoup 3 behind 4.1, libsoup 2.4 behind 4.0), searched the same way.
    var append = Export("soup_message_headers_append");
    if (append == 0
        && (NativeLibrary.TryLoad("libsoup-3.0.so.0", out var soup) || NativeLibrary.TryLoad("libsoup-2.4.so.1", out soup)))
      NativeLibrary.TryGetExport(soup, "soup_message_headers_append", out append);
    soup_message_headers_append = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, void>)append;

    // JavaScriptCore is the engine's own dependency; dlsym on WebKit's handle searches it too, but ask it by
    // name when that does not answer.
    var toJson = Export("jsc_value_to_json");
    var toString = Export("jsc_value_to_string");
    if ((toJson == 0 || toString == 0)
        && (NativeLibrary.TryLoad("libjavascriptcoregtk-4.1.so.0", out var jsc) || NativeLibrary.TryLoad("libjavascriptcoregtk-4.0.so.18", out jsc))) {
      if (toJson == 0)
        NativeLibrary.TryGetExport(jsc, "jsc_value_to_json", out toJson);
      if (toString == 0)
        NativeLibrary.TryGetExport(jsc, "jsc_value_to_string", out toString);
    }

    jsc_value_to_json = (delegate* unmanaged[Cdecl]<nint, uint, nint>)toJson;
    jsc_value_to_string = (delegate* unmanaged[Cdecl]<nint, nint>)toString;
    return true;
  }

  /// <summary>A null-terminated UTF-8 copy of <paramref name="text"/> for a <c>const gchar*</c> argument.</summary>
  internal static byte[] Utf8(string text) {
    var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
    Encoding.UTF8.GetBytes(text, bytes);
#else
    Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
#endif
    return bytes;
  }

  /// <summary>A <c>GError</c>'s code and message — <c>{ GQuark domain; gint code; gchar* message; }</c>.</summary>
  internal static (int Code, string Message) ErrorOf(nint error)
      => error == 0 ? (0, string.Empty) : (*(int*)(error + sizeof(uint)), Text(*(nint*)(error + 8)));

  /// <summary>A borrowed <c>const gchar*</c> as a string; empty for null.</summary>
  internal static string Text(nint utf8) => Marshal.PtrToStringUTF8(utf8) ?? string.Empty;
}
