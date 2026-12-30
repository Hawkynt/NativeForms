using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The WebView2 surface behind <see cref="WebViewPeer"/> (#134): the interface ids and vtable slots of the
/// handful of <c>ICoreWebView2*</c> interfaces the peer calls, and the registry read that finds the
/// installed Evergreen runtime.
/// </summary>
/// <remarks>
/// No WebView2 SDK and no COM interop: the SDK's managed wrapper is neither trim- nor AOT-safe, so foreign
/// objects are called by indexing their vtable, exactly like the DirectWrite and OLE bindings, and the
/// handlers WebView2 calls back are built by <see cref="Win32ComObject"/>. The ids, slot numbers and status
/// values are the SDK's own (<c>WebView2.h</c>, BSD-licensed, see THIRD-PARTY-NOTICE.WebView2.txt): the slot
/// of a method is its position in the interface's C vtable, IUnknown's three first.
/// </remarks>
internal static unsafe partial class NativeMethods {
  internal static readonly Guid IID_ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler = new("4e8a3389-c9d8-4bd2-b6b5-124fee6cc14d");
  internal static readonly Guid IID_ICoreWebView2CreateCoreWebView2ControllerCompletedHandler = new("6c4819f3-c9b7-4260-8127-c9f5bde7f68c");
  internal static readonly Guid IID_ICoreWebView2NavigationStartingEventHandler = new("9adbe429-f36d-432b-9ddc-f8881fbd76e3");
  internal static readonly Guid IID_ICoreWebView2NavigationCompletedEventHandler = new("d33a35bf-1c49-4f98-93ab-006e0533fe1c");
  internal static readonly Guid IID_ICoreWebView2DocumentTitleChangedEventHandler = new("f5f2b923-953e-4042-9f95-f3a118e1afd4");
  internal static readonly Guid IID_ICoreWebView2ExecuteScriptCompletedHandler = new("49511172-cc67-4bca-9923-137112f4c4cc");
  internal static readonly Guid IID_ICoreWebView2ExecuteScriptWithResultCompletedHandler = new("1bb5317b-8238-4c67-a7ff-baf6558f289d");
  internal static readonly Guid IID_ICoreWebView2WebMessageReceivedEventHandler = new("57213f19-00e6-49fa-8e07-898ea01ecbd2");
  internal static readonly Guid IID_ICoreWebView2NewWindowRequestedEventHandler = new("d4c185fe-c81c-4989-97af-2d3fa7ab5651");
  internal static readonly Guid IID_ICoreWebView2AddScriptToExecuteOnDocumentCreatedCompletedHandler = new("b99369f3-9b11-47b5-bc6f-8e7895fcea17");
  internal static readonly Guid IID_ICoreWebView2DownloadStartingEventHandler = new("efedc989-c396-41ca-83f7-07f845a55724");
  internal static readonly Guid IID_ICoreWebView2_4 = new("20d02d59-6df2-42dc-bd06-f98a694b1302");
  internal static readonly Guid IID_ICoreWebView2_16 = new("0eb34dc9-9f91-41e1-8639-95cd5943906b");
  internal static readonly Guid IID_ICoreWebView2_21 = new("c4980dea-587b-43b9-8143-3ef3bf552d95");
  internal static readonly Guid IID_ICoreWebView2_2 = new("9e8f0cf8-e670-4b5e-b2bc-73e061e3184c");
  internal static readonly Guid IID_ICoreWebView2Environment2 = new("41f3632b-5ef4-404f-ad82-2d606c5a9a21");

  // --- ICoreWebView2Environment ---
  internal const int WV2_Environment_CreateCoreWebView2Controller = 3;

  // --- ICoreWebView2Controller ---
  internal const int WV2_Controller_put_IsVisible = 4;
  internal const int WV2_Controller_put_Bounds = 6;
  internal const int WV2_Controller_put_ZoomFactor = 8;
  internal const int WV2_Controller_MoveFocus = 12;
  internal const int WV2_Controller_Close = 24;
  internal const int WV2_Controller_get_CoreWebView2 = 25;

  // --- ICoreWebView2 ---
  internal const int WV2_get_Source = 4;
  internal const int WV2_Navigate = 5;
  internal const int WV2_NavigateToString = 6;
  internal const int WV2_add_NavigationStarting = 7;
  internal const int WV2_remove_NavigationStarting = 8;
  internal const int WV2_add_NavigationCompleted = 15;
  internal const int WV2_remove_NavigationCompleted = 16;
  internal const int WV2_AddScriptToExecuteOnDocumentCreated = 27;
  internal const int WV2_RemoveScriptToExecuteOnDocumentCreated = 28;
  internal const int WV2_ExecuteScript = 29;
  internal const int WV2_Reload = 31;
  internal const int WV2_get_CanGoBack = 38;
  internal const int WV2_get_CanGoForward = 39;
  internal const int WV2_GoBack = 40;
  internal const int WV2_GoForward = 41;
  internal const int WV2_Stop = 43;
  internal const int WV2_add_WebMessageReceived = 34;
  internal const int WV2_remove_WebMessageReceived = 35;
  internal const int WV2_add_NewWindowRequested = 44;
  internal const int WV2_remove_NewWindowRequested = 45;
  internal const int WV2_add_DocumentTitleChanged = 46;
  internal const int WV2_remove_DocumentTitleChanged = 47;
  internal const int WV2_get_DocumentTitle = 48;

  // --- ICoreWebView2_2 (the same vtable, extended) ---
  internal const int WV2_2_NavigateWithWebResourceRequest = 63;

  // --- ICoreWebView2Environment2 (the environment's vtable, extended) ---
  internal const int WV2_Environment2_CreateWebResourceRequest = 8;

  // --- ICoreWebView2_4 (the same vtable, extended) ---
  internal const int WV2_4_add_DownloadStarting = 75;
  internal const int WV2_4_remove_DownloadStarting = 76;

  // --- ICoreWebView2_16 / ICoreWebView2_21 (the same vtable, extended) ---
  internal const int WV2_16_ShowPrintUI = 114;
  internal const int WV2_21_ExecuteScriptWithResult = 122;

  // --- ICoreWebView2ExecuteScriptResult ---
  internal const int WV2_ScriptResult_get_Succeeded = 3;
  internal const int WV2_ScriptResult_get_ResultAsJson = 4;
  internal const int WV2_ScriptResult_get_Exception = 6;

  // --- ICoreWebView2ScriptException ---
  internal const int WV2_ScriptException_get_Name = 5;
  internal const int WV2_ScriptException_get_Message = 6;

  // --- ICoreWebView2NavigationStartingEventArgs ---
  internal const int WV2_Starting_get_Uri = 3;
  internal const int WV2_Starting_put_Cancel = 8;
  internal const int WV2_Starting_get_NavigationId = 9;

  // --- ICoreWebView2NewWindowRequestedEventArgs ---
  internal const int WV2_NewWindow_get_Uri = 3;

  // ICoreWebView2WebMessageReceivedEventArgs: IUnknown 0-2, get_Source, get_WebMessageAsJson, TryGetWebMessageAsString.
  internal const int WV2_Message_get_WebMessageAsJson = 4;
  internal const int WV2_Message_TryGetWebMessageAsString = 5;
  internal const int WV2_NewWindow_put_Handled = 6;

  // --- ICoreWebView2DownloadStartingEventArgs / ICoreWebView2DownloadOperation ---
  internal const int WV2_Download_get_DownloadOperation = 3;
  internal const int WV2_Download_put_Cancel = 5;
  internal const int WV2_Download_get_ResultFilePath = 6;
  internal const int WV2_DownloadOperation_get_Uri = 9;

  // --- ICoreWebView2NavigationCompletedEventArgs ---
  internal const int WV2_Completed_get_IsSuccess = 3;
  internal const int WV2_Completed_get_WebErrorStatus = 4;
  internal const int WV2_Completed_get_NavigationId = 5;

  /// <summary><c>COREWEBVIEW2_PRINT_DIALOG_KIND_BROWSER</c>: the engine's own print preview dialog.</summary>
  internal const int COREWEBVIEW2_PRINT_DIALOG_KIND_BROWSER = 0;

  /// <summary><c>COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC</c>.</summary>
  internal const int COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC = 0;

  /// <summary>The Evergreen runtime's release channel, under which EdgeUpdate records the installed version (<c>pv</c>).</summary>
  internal const string WebView2ClientsKey = @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";

  /// <summary>The Evergreen runtime's release channel, under which EdgeUpdate records where it is installed.</summary>
  internal const string WebView2ClientStateKey = @"SOFTWARE\Microsoft\EdgeUpdate\ClientState\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";

  internal static readonly nint HKEY_CURRENT_USER = unchecked((nint)(int)0x80000001);
  internal static readonly nint HKEY_LOCAL_MACHINE = unchecked((nint)(int)0x80000002);

  /// <summary>Restricts <see cref="RegGetValueW"/> to string values.</summary>
  internal const uint RRF_RT_REG_SZ = 0x00000002;

  /// <summary>Reads the 32-bit registry view, where EdgeUpdate keeps its state on 64-bit Windows.</summary>
  internal const uint RRF_SUBKEY_WOW6432KEY = 0x00020000;

  /// <summary>An <c>IStream</c> over a copy of <paramref name="size"/> bytes; released by the caller.</summary>
  [LibraryImport("shlwapi.dll")]
  internal static partial nint SHCreateMemStream(byte* data, uint size);

  /// <summary>
  /// <c>ICoreWebView2Environment2::CreateWebResourceRequest(uri, method, postData, headers, out request)</c>: the
  /// request, owned by the caller, or zero.
  /// </summary>
  internal static nint ComCreateWebResourceRequest(nint environment2, string uri, string method, nint postData, string headers) {
    nint request = 0;
    fixed (char* u = uri, m = method, h = headers) {
      var hr = ((delegate* unmanaged[Stdcall]<nint, char*, char*, nint, char*, nint*, int>)Slot(environment2, WV2_Environment2_CreateWebResourceRequest))(environment2, u, m, postData, h, &request);
      return hr >= 0 ? request : 0;
    }
  }

  /// <summary>Reads one registry value; <paramref name="size"/> is in bytes, in and out.</summary>
  [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial int RegGetValueW(nint hkey, string subKey, string value, uint flags, out uint type, char* data, ref uint size);

  // Every call below indexes the vtable through the DirectWrite binding's Slot.

  /// <summary>Calls a no-argument method returning an HRESULT.</summary>
  internal static int ComCall(nint self, int slot)
      => ((delegate* unmanaged[Stdcall]<nint, int>)Slot(self, slot))(self);

  /// <summary>Calls a method taking one pointer-sized argument.</summary>
  internal static int ComCall(nint self, int slot, nint arg)
      => ((delegate* unmanaged[Stdcall]<nint, nint, int>)Slot(self, slot))(self, arg);

  /// <summary>Calls a method taking two pointer-sized arguments.</summary>
  internal static int ComCall(nint self, int slot, nint arg1, nint arg2)
      => ((delegate* unmanaged[Stdcall]<nint, nint, nint, int>)Slot(self, slot))(self, arg1, arg2);

  /// <summary>Calls a method taking one 32-bit argument (a BOOL or an enum).</summary>
  internal static int ComCallInt(nint self, int slot, int arg)
      => ((delegate* unmanaged[Stdcall]<nint, int, int>)Slot(self, slot))(self, arg);

  /// <summary>Calls a method taking one <c>double</c>.</summary>
  internal static int ComCallDouble(nint self, int slot, double arg)
      => ((delegate* unmanaged[Stdcall]<nint, double, int>)Slot(self, slot))(self, arg);

  /// <summary>Calls a method taking one string and one interface pointer.</summary>
  internal static int ComCallString(nint self, int slot, string text, nint arg) {
    fixed (char* chars = text)
      return ((delegate* unmanaged[Stdcall]<nint, char*, nint, int>)Slot(self, slot))(self, chars, arg);
  }

  /// <summary>Calls a property getter returning an interface pointer, owned by the caller; zero on failure.</summary>
  internal static nint ComGetPointer(nint self, int slot) {
    nint result = 0;
    return ComCall(self, slot, (nint)(&result)) >= 0 ? result : 0;
  }

  /// <summary>Calls a property getter returning a 32-bit value (a BOOL or an enum).</summary>
  internal static int ComGetInt(nint self, int slot, out int value) {
    int result;
    var hr = ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(self, slot))(self, &result);
    value = hr >= 0 ? result : 0;
    return hr;
  }

  /// <summary>Calls a property getter returning a <c>UINT64</c>.</summary>
  internal static int ComGetUInt64(nint self, int slot, out ulong value) {
    ulong result;
    var hr = ((delegate* unmanaged[Stdcall]<nint, ulong*, int>)Slot(self, slot))(self, &result);
    value = hr >= 0 ? result : 0;
    return hr;
  }

  /// <summary>Calls a property getter returning a <c>CoTaskMemAlloc</c>'d string, and frees it.</summary>
  internal static string ComGetString(nint self, int slot) {
    char* text = null;
    var hr = ((delegate* unmanaged[Stdcall]<nint, char**, int>)Slot(self, slot))(self, &text);
    if (hr < 0 || text == null)
      return string.Empty;

    try {
      return new string(text);
    } finally {
      CoTaskMemFree((nint)text);
    }
  }

  /// <summary>Reads an <c>LPWSTR*</c> out-parameter that may fail, as <c>TryGet…</c> methods do; <see langword="null"/> when it did.</summary>
  internal static string? ComTryGetString(nint self, int slot) {
    char* text = null;
    var hr = ((delegate* unmanaged[Stdcall]<nint, char**, int>)Slot(self, slot))(self, &text);
    if (text == null)
      return null;

    try {
      return hr >= 0 ? new string(text) : null;
    } finally {
      CoTaskMemFree((nint)text);
    }
  }

  /// <summary>Calls a method taking one string.</summary>
  internal static int ComCallString(nint self, int slot, string text) {
    fixed (char* chars = text)
      return ((delegate* unmanaged[Stdcall]<nint, char*, int>)Slot(self, slot))(self, chars);
  }

  /// <summary>Calls an <c>add_*</c> event registration: the handler in, the <c>EventRegistrationToken</c> out.</summary>
  internal static long ComAddHandler(nint self, int slot, nint handler) {
    long token = 0;
    var hr = ((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)Slot(self, slot))(self, handler, &token);
    return hr >= 0 ? token : 0;
  }

  /// <summary>Calls a <c>remove_*</c> event registration with the token <c>add_*</c> returned.</summary>
  internal static void ComRemoveHandler(nint self, int slot, long token)
      => ((delegate* unmanaged[Stdcall]<nint, long, int>)Slot(self, slot))(self, token);

  /// <summary>Calls <c>ICoreWebView2Controller::put_Bounds</c>, which takes the RECT by value.</summary>
  internal static int ComPutBounds(nint controller, RECT bounds)
      => ((delegate* unmanaged[Stdcall]<nint, RECT, int>)Slot(controller, WV2_Controller_put_Bounds))(controller, bounds);

  /// <summary><c>IUnknown::AddRef</c>; release with <see cref="Release"/>.</summary>
  internal static void ComAddRef(nint self) => ((delegate* unmanaged[Stdcall]<nint, uint>)Slot(self, 1))(self);
}
