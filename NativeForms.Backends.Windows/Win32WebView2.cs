using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Finds the WebView2 runtime and creates the one environment every <see cref="WebViewPeer"/> on the UI thread
/// shares (#134). Nothing here runs until the first <see cref="WebView"/> asks, so an application that never
/// shows one never loads a byte of the engine.
/// </summary>
/// <remarks>
/// <para>
/// Two ways in, tried in order. An application that ships Microsoft's <c>WebView2Loader.dll</c> next to itself
/// gets it, through its exported <c>CreateCoreWebView2EnvironmentWithOptions</c>. Without it, the installed
/// Evergreen runtime is found the way that loader finds it: EdgeUpdate records the runtime folder under
/// <see cref="NativeMethods.WebView2ClientStateKey"/> (value <c>EBWebView</c>, machine-wide first, then per
/// user), whose <c>EBWebView\&lt;arch&gt;\EmbeddedBrowserWebView.dll</c> exports
/// <c>CreateWebViewEnvironmentWithOptionsInternal</c>. That lookup and the entry's signature are taken from the
/// built-in loader of the MIT-licensed webview library (THIRD-PARTY-NOTICE.webview.txt), which has shipped it for
/// years; the SDK's own loader is a closed binary.
/// </para>
/// <para>
/// Both libraries are resolved with <see cref="NativeLibrary.TryLoad(string, out IntPtr)"/> and called through
/// unmanaged function pointers rather than <c>[LibraryImport]</c>: neither sits on the DLL search path under a
/// fixed name (the runtime's folder carries its version), and a missing one must answer "not available" rather
/// than fail the call.
/// </para>
/// <para>
/// WebView2 is apartment-threaded and binds its objects to the creating thread, so the state is per thread and
/// the thread must be an STA — the same demand OLE drag and drop makes (<see cref="Win32Ole"/>).
/// </para>
/// </remarks>
internal static unsafe partial class Win32WebView2 {
  /// <summary><c>RPC_E_CHANGED_MODE</c>: the thread is a multithreaded apartment, which WebView2 cannot run in.
  /// Reported as the failure's native status so a host can tell "no runtime" from "wrong thread".</summary>
  private const int _RpcChangedMode = unchecked((int)0x80010106);

  /// <summary>Whether an entry point was found: 0 not yet looked, 1 yes, -1 no.</summary>
  private static int _probe;

  /// <summary><c>WebView2Loader.dll!CreateCoreWebView2EnvironmentWithOptions(browserFolder, userDataFolder, options, handler)</c>.</summary>
  private static delegate* unmanaged[Stdcall]<char*, char*, nint, nint, int> _createWithLoader;

  /// <summary><c>EmbeddedBrowserWebView.dll!CreateWebViewEnvironmentWithOptionsInternal(checkRunningInstance, runtimeType, userDataFolder, options, handler)</c>.</summary>
  private static delegate* unmanaged[Stdcall]<int, int, char*, nint, nint, int> _createInternal;

  /// <summary>The handler vtable for <c>ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler</c>.</summary>
  private static void** _completedVtable;

  [ThreadStatic] private static nint _environment;

  /// <summary>This thread's environment once it has started, else zero; owned here, not by the caller.</summary>
  internal static nint Environment => _environment;
  [ThreadStatic] private static bool _creating;
  [ThreadStatic] private static bool _failed;
  [ThreadStatic] private static List<WebViewPeer>? _waiting;

  /// <summary>Whether a WebView2 runtime (or a shipped loader) is present.</summary>
  internal static bool IsAvailable {
    get {
      if (_probe == 0)
        _probe = OperatingSystem.IsWindows() && Probe() ? 1 : -1;

      return _probe > 0;
    }
  }

  private static bool Probe() {
    if (NativeLibrary.TryLoad("WebView2Loader.dll", typeof(Win32WebView2).Assembly, DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.AssemblyDirectory, out var loader)
        && NativeLibrary.TryGetExport(loader, "CreateCoreWebView2EnvironmentWithOptions", out var create)) {
      _createWithLoader = (delegate* unmanaged[Stdcall]<char*, char*, nint, nint, int>)create;
      // The loader itself is not the runtime: a loader without an installed runtime fails every creation,
      // so ask it whether there is one, the way its own documentation recommends.
      return !NativeLibrary.TryGetExport(loader, "GetAvailableCoreWebView2BrowserVersionString", out var version) || HasBrowserVersion(version);
    }

    if (FindRuntimeClient() is not { } client
        || !NativeLibrary.TryLoad(client, out var library)
        || !NativeLibrary.TryGetExport(library, "CreateWebViewEnvironmentWithOptionsInternal", out var entry))
      return false;

    _createInternal = (delegate* unmanaged[Stdcall]<int, int, char*, nint, nint, int>)entry;
    return true;
  }

  private static bool HasBrowserVersion(nint export) {
    char* version = null;
    var hr = ((delegate* unmanaged[Stdcall]<char*, char**, int>)export)(null, &version);
    if (version != null) {
      _version = new string(version);
      NativeMethods.CoTaskMemFree((nint)version);
    }

    return hr >= 0 && version != null;
  }

  private static string? _version;

  /// <summary>
  /// The runtime's version, <c>major.minor.build.patch</c>: what the loader reported, else what EdgeUpdate records
  /// for the Evergreen runtime (its <c>pv</c>, or the name of the versioned folder it is installed in); <see langword="null"/>
  /// without a runtime.
  /// </summary>
  internal static string? Version {
    get {
      if (!IsAvailable)
        return null;
      if (_version is not null)
        return _version;

      foreach (var root in (ReadOnlySpan<nint>)[NativeMethods.HKEY_LOCAL_MACHINE, NativeMethods.HKEY_CURRENT_USER]) {
        if (ReadRegistryString(root, NativeMethods.WebView2ClientsKey, "pv") is { Length: > 0 } pv && pv != "0.0.0.0")
          return _version = pv;
        if (ReadRegistryString(root, NativeMethods.WebView2ClientStateKey, "EBWebView") is { Length: > 0 } folder
            && Path.GetFileName(folder.TrimEnd('\\', '/')) is { Length: > 0 } name && char.IsAsciiDigit(name[0]))
          return _version = name;
      }

      return null;
    }
  }

  /// <summary>The installed Evergreen runtime's <c>EmbeddedBrowserWebView.dll</c>, or <see langword="null"/>.</summary>
  private static string? FindRuntimeClient() {
    var arch = RuntimeInformation.ProcessArchitecture switch {
      Architecture.X64 => "x64",
      Architecture.X86 => "x86",
      Architecture.Arm64 => "arm64",
      _ => null,
    };
    if (arch is null)
      return null;

    foreach (var root in (ReadOnlySpan<nint>)[NativeMethods.HKEY_LOCAL_MACHINE, NativeMethods.HKEY_CURRENT_USER]) {
      if (ReadRegistryString(root, NativeMethods.WebView2ClientStateKey, "EBWebView") is not { Length: > 0 } folder)
        continue;

      var client = Path.Combine(folder, "EBWebView", arch, "EmbeddedBrowserWebView.dll");
      if (File.Exists(client))
        return client;
    }

    return null;
  }

  private static string? ReadRegistryString(nint root, string key, string value) {
    uint size = 0;
    if (NativeMethods.RegGetValueW(root, key, value, NativeMethods.RRF_RT_REG_SZ | NativeMethods.RRF_SUBKEY_WOW6432KEY, out _, null, ref size) != 0 || size < sizeof(char))
      return null;

    var buffer = new char[(size / sizeof(char)) + 1];
    fixed (char* data = buffer)
      if (NativeMethods.RegGetValueW(root, key, value, NativeMethods.RRF_RT_REG_SZ | NativeMethods.RRF_SUBKEY_WOW6432KEY, out _, data, ref size) != 0)
        return null;

    return new string(buffer, 0, Array.IndexOf(buffer, '\0') is var end and >= 0 ? end : buffer.Length);
  }

  /// <summary>
  /// Hands <paramref name="peer"/> the thread's environment — at once when it exists, otherwise once its
  /// asynchronous creation completes — or tells it the engine could not start.
  /// </summary>
  internal static void RequestEnvironment(WebViewPeer peer) {
    if (_environment != 0) {
      peer.OnEnvironmentReady(_environment);
      return;
    }

    if (_failed || !IsAvailable) {
      peer.OnEngineFailed(0);
      return;
    }

    (_waiting ??= []).Add(peer);
    if (_creating)
      return;

    _creating = true;
    if (!Win32Ole.EnsureInitialized()) {
      System.Diagnostics.Trace.WriteLine(
          "NativeForms: WebView2 needs a single-threaded apartment; add [STAThread] to Main. Until then every WebView shows its placeholder.");
      Complete(_RpcChangedMode, 0);
      return;
    }

    if (_completedVtable == null) {
      var vtable = Win32ComObject.CreateVtable(4);
      vtable[3] = (delegate* unmanaged[Stdcall]<nint, int, nint, int>)EnvironmentCompletedPointer;
      _completedVtable = vtable;
    }

    var handler = Win32ComObject.Create(_completedVtable, EnvironmentHandler.Instance);
    int hr;
    fixed (char* folder = WebViewEnvironment.UserDataFolder)
      hr = _createWithLoader != null
          ? _createWithLoader(null, folder, 0, handler)
          : _createInternal(1, 0, folder, 0, handler);

    // WebView2 took its own reference to the handler if it accepted it; ours goes now.
    NativeMethods.Release(handler);
    if (hr < 0)
      Complete(hr, 0);
  }

  /// <summary>A peer that no longer wants the environment (it was disposed while waiting).</summary>
  internal static void Forget(WebViewPeer peer) => _waiting?.Remove(peer);

  [UnmanagedCallersOnly]
  private static int EnvironmentCompleted(nint self, int hr, nint environment) {
    Complete(hr, environment);
    return NativeMethods.S_OK;
  }

  private static void Complete(int hr, nint environment) {
    _creating = false;
    if (hr >= 0 && environment != 0) {
      NativeMethods.ComAddRef(environment);
      _environment = environment;
    } else {
      _failed = true;
    }

    var waiting = _waiting;
    _waiting = null;
    if (waiting is null)
      return;

    foreach (var peer in waiting)
      if (_environment != 0)
        peer.OnEnvironmentReady(_environment);
      else
        peer.OnEngineFailed(hr);
  }

  /// <summary>The managed side of the environment-completed handler; it carries no state of its own.</summary>
  private sealed partial class EnvironmentHandler : IWin32ComCallable {
    internal static readonly EnvironmentHandler Instance = new();

    public bool Supports(in Guid iid) => iid == NativeMethods.IID_ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler;
  }
}
