namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Binds the UI thread to ComCtl32 version 6, the themed common controls, whether or not the application
/// ships a manifest that asks for them.
/// </summary>
/// <remarks>
/// <para>
/// Which <c>BUTTON</c>, <c>EDIT</c> or <c>STATIC</c> a <c>CreateWindowEx</c> gets is decided by the
/// activation context active on the calling thread: the process manifest's by default, and with no
/// Common-Controls dependency in it the Windows 2000 implementations. Windows Forms' own
/// <c>Application.EnableVisualStyles</c> (MIT, dotnet/winforms) solves the same thing with
/// <c>CreateActCtx</c> over a manifest resource and <c>ActivateActCtx</c>; this does the same, with two
/// differences.
/// </para>
/// <para>
/// The manifest is the one <c>shell32.dll</c> carries as resource 124, which declares exactly the
/// Common-Controls 6.0 dependency and has done so in every Windows since XP. Windows Forms points at a
/// resource of its own assembly, which a single-file NativeAOT executable does not have as a module, and
/// falls back to writing the manifest into the temporary directory; a system file needs neither.
/// </para>
/// <para>
/// The context is activated once per thread and stays active, rather than around every
/// <c>CreateWindowEx</c>: the binding is per window class, made at creation, so a frame that is never
/// popped costs nothing per widget. A process whose own manifest already binds version 6 gets the same
/// assembly again, so the activation changes nothing there. If the resource cannot be used, the thread
/// keeps the process default, which is what every version before this did.
/// </para>
/// </remarks>
internal static unsafe class Win32CommonControls {
  /// <summary>The resource id of <c>shell32.dll</c>'s Common-Controls 6.0 manifest.</summary>
  private const int Shell32ManifestId = 124;

  /// <summary>The process-wide context; 0 before the first attempt, -1 when it could not be created.</summary>
  private static nint _context;

  /// <summary>Whether this thread has run <see cref="Activate"/> already.</summary>
  [ThreadStatic]
  private static bool _activatedOnThread;

  /// <summary>Whether the context was created (and so is active on every thread that asked).</summary>
  internal static bool IsAvailable => _context is not 0 and not -1;

  /// <summary>
  /// Activates the version 6 context on the calling thread, once; later calls on the same thread return
  /// at once. Call it before the thread creates a window or first calls into <c>comctl32</c>.
  /// </summary>
  internal static void Activate() {
    if (_activatedOnThread)
      return;

    _activatedOnThread = true;
    try {
      if (_context == 0)
        _context = Create();

      if (IsAvailable)
        NativeMethods.ActivateActCtx(_context, out _);
    } catch (DllNotFoundException) {
      // Not Windows: the backend was registered but will not be the one chosen.
    } catch (EntryPointNotFoundException) {
      // A Windows without side-by-side assemblies keeps its only ComCtl32.
    }
  }

  /// <summary>
  /// Pushes the version 6 context for a call that must see ComCtl32 version 6 whatever the calling thread has
  /// active, as Windows Forms' <c>ThemingScope</c> does around its own <c>TaskDialogIndirect</c>; pass the
  /// result to <see cref="Leave"/>. 0 when there is no context to push.
  /// </summary>
  internal static nuint Enter() {
    Activate();
    try {
      return IsAvailable && NativeMethods.ActivateActCtx(_context, out var cookie) ? cookie : 0;
    } catch (EntryPointNotFoundException) {
      return 0;
    }
  }

  /// <summary>Pops what <see cref="Enter"/> pushed.</summary>
  internal static void Leave(nuint cookie) {
    if (cookie != 0)
      NativeMethods.DeactivateActCtx(0, cookie);
  }

  /// <summary>Creates the context over shell32's manifest, or returns -1.</summary>
  private static nint Create() {
    var directory = stackalloc char[NativeMethods.MAX_PATH];
    var length = NativeMethods.GetSystemDirectoryW(directory, NativeMethods.MAX_PATH);
    if (length == 0 || length >= NativeMethods.MAX_PATH - 12)
      return -1;

    // The full path, so a shell32.dll next to the application cannot stand in for the system's.
    var source = stackalloc char[NativeMethods.MAX_PATH];
    var path = new Span<char>(source, NativeMethods.MAX_PATH);
    new ReadOnlySpan<char>(directory, (int)length).CopyTo(path);
    "\\shell32.dll\0".CopyTo(path[(int)length..]);

    var request = new NativeMethods.ACTCTXW {
      cbSize = (uint)sizeof(NativeMethods.ACTCTXW),
      dwFlags = NativeMethods.ACTCTX_FLAG_RESOURCE_NAME_VALID | NativeMethods.ACTCTX_FLAG_ASSEMBLY_DIRECTORY_VALID,
      lpSource = source,
      lpAssemblyDirectory = directory,
      lpResourceName = (char*)Shell32ManifestId,
    };
    return NativeMethods.CreateActCtxW(&request);
  }
}
