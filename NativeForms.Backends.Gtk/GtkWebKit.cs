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
/// The entry points behind printing, zooming and scripts are optional: a WebKitGTK without one still hosts pages,
/// and the member it serves does nothing (or, for a script, reports that it cannot run). Scripts prefer
/// <c>webkit_web_view_evaluate_javascript</c> (WebKitGTK 2.40) and fall back to the older
/// <c>webkit_web_view_run_javascript</c>; both hand back a <c>JSCValue</c> that <c>jsc_value_to_json</c> serializes.
/// </para>
/// <para>All strings are UTF-8; strings WebKit returns are owned by the object they came from.</para>
/// </remarks>
internal static unsafe class GtkWebKit {
  /// <summary><c>WEBKIT_POLICY_DECISION_TYPE_NAVIGATION_ACTION</c>.</summary>
  internal const int PolicyNavigationAction = 0;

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

    // JavaScriptCore is the engine's own dependency; dlsym on WebKit's handle searches it too, but ask it by
    // name when that does not answer.
    var toJson = Export("jsc_value_to_json");
    if (toJson == 0
        && (NativeLibrary.TryLoad("libjavascriptcoregtk-4.1.so.0", out var jsc) || NativeLibrary.TryLoad("libjavascriptcoregtk-4.0.so.18", out jsc)))
      NativeLibrary.TryGetExport(jsc, "jsc_value_to_json", out toJson);

    jsc_value_to_json = (delegate* unmanaged[Cdecl]<nint, uint, nint>)toJson;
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
