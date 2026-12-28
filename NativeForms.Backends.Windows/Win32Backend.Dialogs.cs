using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The native common dialogs: <c>MessageBoxW</c>, the shell's <c>IFileDialog</c> and the classic
/// COMDLG32/SHELL32 pickers. Each call is application-modal and blocks on the calling thread; the
/// dialogs pump their own message loop, so no managed loop nesting is involved. The
/// <see cref="Font"/>/<see cref="Color"/> conversions live here too, keeping the core seam purely
/// managed.
/// </summary>
/// <remarks>
/// <para>
/// File and folder dialogs follow Windows Forms' choice of generation: the shell's
/// <c>IFileOpenDialog</c>/<c>IFileSaveDialog</c> while <see cref="FileDialogFlags.AutoUpgrade"/> is
/// set, except that a Help button or a read-only box — which only the classic dialog has — keeps
/// the classic <c>GetOpenFileNameW</c> family, and so does a thread without an apartment (no
/// <c>[STAThread]</c>). Either way the dialog itself performs the existence checks, the prompts and
/// the name validation, and the core's <see cref="FileDialogOptions.Validate"/> runs inside it
/// (<c>IFileDialogEvents::OnFileOk</c>, the hook's <c>CDN_FILEOK</c>), so a refusal keeps it open.
/// </para>
/// <para>
/// The hooks are <see cref="UnmanagedCallersOnlyAttribute"/> statics that find the dialog's state in
/// a thread-static slot: a common dialog is modal on its thread, so a thread has one at a time.
/// </para>
/// </remarks>
public sealed partial class Win32Backend {
  /// <summary>The state of the hooked dialog open on this thread, if any.</summary>
  [ThreadStatic]
  private static DialogHook? _hook;

  /// <summary>The window a message box asked for while a hooked dialog is open is owned by.</summary>
  [ThreadStatic]
  private static nint _dialogWindow;

  /// <summary>The checks the Win32 file dialogs perform themselves, whichever generation shows.</summary>
  private const FileDialogFlags NativeChecks = FileDialogFlags.CheckFileExists | FileDialogFlags.CheckPathExists
      | FileDialogFlags.OverwritePrompt | FileDialogFlags.CreatePrompt | FileDialogFlags.ValidateNames
      | FileDialogFlags.DereferenceLinks | FileDialogFlags.CheckWriteAccess | FileDialogFlags.SelectReadOnly;

  /// <inheritdoc/>
  /// <remarks>
  /// <see cref="MessageBoxButtons"/> and <see cref="MessageBoxIcon"/> reuse the <c>MB_*</c> flag
  /// values and <see cref="DialogResult"/> the <c>ID*</c> return ids, so both directions map by cast.
  /// A box asked for without an owner while a common dialog is open is owned by that dialog.
  /// </remarks>
  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner = null) {
    var ownerHandle = (owner as Win32ControlPeer)?.Handle ?? _dialogWindow;
    var pressed = NativeMethods.MessageBoxW(ownerHandle, text, caption, (uint)buttons | (uint)icon);
    return pressed <= 0 ? DialogResult.None : (DialogResult)pressed;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>TaskDialogIndirect</c> comes with ComCtl32 version 6, which the backend binds on its thread; a
  /// Windows without it (or a process that kept version 5) gets the composed dialog.
  /// </remarks>
  public ITaskDialogPeer? CreateTaskDialog() {
    Win32CommonControls.Activate();
    return Win32TaskDialogPeer.IsAvailable ? new Win32TaskDialogPeer() : null;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Both generations check existence, prompt and validate names themselves, and the shell dialog's
  /// <c>SetDefaultExtension</c> (the classic one's <c>lpstrDefExt</c>) adds the extension when there
  /// is a default one — following the file type the user picks. Without one the core adds the
  /// filter's extension after the dialog answers.
  /// </remarks>
  public FileDialogFlags HandledFileDialogFlags(in FileDialogOptions options) {
    if (options.Kind == FileDialogKind.SelectFolder)
      return FileDialogFlags.None;

    var handled = NativeChecks;
    if (options.Has(FileDialogFlags.AddExtension) && !string.IsNullOrEmpty(options.DefaultExtension))
      handled |= FileDialogFlags.AddExtension;

    return handled;
  }

  /// <inheritdoc/>
  public unsafe string[]? ShowFileDialog(in FileDialogOptions options) {
    var folders = options.Kind == FileDialogKind.SelectFolder;
    var shell = options.Has(FileDialogFlags.AutoUpgrade)
        && (folders || !(options.Has(FileDialogFlags.ShowHelp) || options.Has(FileDialogFlags.ShowReadOnly)));

    if (shell && Win32Ole.EnsureInitialized() && TryShowShellDialog(in options, out var chosen))
      return chosen;

    return folders ? ShowFolderBrowser(in options) : ShowClassicFileDialog(in options);
  }

  /// <summary>
  /// Adds the custom places to the shell dialog's navigation pane, in order, above its own: a path through
  /// <c>SHCreateItemFromParsingName</c>, a known folder through <c>SHGetKnownFolderItem</c>. One that does not
  /// resolve is left out, as Windows Forms does.
  /// </summary>
  private static void AddPlaces(nint dialog, FileDialogCustomPlace[]? places) {
    if (places is null)
      return;

    // FDAP_TOP puts each above the one before, so the last goes first to keep the collection's order.
    for (var i = places.Length - 1; i >= 0; --i) {
      var place = places[i];
      nint item = 0;
      var found = place.KnownFolderGuid != Guid.Empty
          ? NativeMethods.SHGetKnownFolderItem(place.KnownFolderGuid, 0, 0, NativeMethods.IID_IShellItem, out item)
          : place.Path.Length > 0 ? NativeMethods.SHCreateItemFromParsingName(place.Path, 0, NativeMethods.IID_IShellItem, out item) : -1;
      if (found < 0 || item == 0)
        continue;

      NativeMethods.FileDialogAddPlace(dialog, item, NativeMethods.FDAP_TOP);
      NativeMethods.Release(item);
    }
  }

  /// <summary>The window a dialog opens over and blocks: the given owner's, or none.</summary>
  internal static nint OwnerHandle(IWindowPeer? owner) => (owner as Win32ControlPeer)?.Handle ?? 0;

  // --- The shell's IFileDialog ---------------------------------------------------------------------

  /// <summary>
  /// Shows <c>IFileOpenDialog</c> (also for folders) or <c>IFileSaveDialog</c>; answers false when the
  /// dialog cannot be created, so the classic one stands in.
  /// </summary>
  private static unsafe bool TryShowShellDialog(in FileDialogOptions options, out string[]? chosen) {
    chosen = null;
    var saving = options.Kind == FileDialogKind.Save;
    if (NativeMethods.CoCreateInstance(
            saving ? NativeMethods.CLSID_FileSaveDialog : NativeMethods.CLSID_FileOpenDialog,
            0,
            NativeMethods.CLSCTX_INPROC_SERVER,
            saving ? NativeMethods.IID_IFileSaveDialog : NativeMethods.IID_IFileOpenDialog,
            out var dialog) < 0 || dialog == 0)
      return false;

    var filters = options.Filters ?? [];
    var strings = new List<nint>(filters.Length * 2);
    nint events = 0;
    uint cookie = 0;
    try {
      NativeMethods.FileDialogSetOptions(dialog, ShellOptions(in options));

      if (!string.IsNullOrEmpty(options.Title))
        NativeMethods.FileDialogSetTitle(dialog, options.Title);

      if (options.ClientGuid is { } client)
        NativeMethods.FileDialogSetClientGuid(dialog, client);

      AddPlaces(dialog, options.CustomPlaces);

      if (!string.IsNullOrEmpty(options.FileName))
        NativeMethods.FileDialogSetFileName(dialog, options.FileName);

      if (!string.IsNullOrEmpty(options.InitialDirectory)
          && NativeMethods.SHCreateItemFromParsingName(options.InitialDirectory, 0, NativeMethods.IID_IShellItem, out var folder) >= 0
          && folder != 0) {
        NativeMethods.FileDialogSetFolder(dialog, folder);
        NativeMethods.Release(folder);
      }

      if (filters.Length > 0) {
        var specs = stackalloc NativeMethods.COMDLG_FILTERSPEC[filters.Length];
        for (var i = 0; i < filters.Length; ++i) {
          var name = Marshal.StringToCoTaskMemUni(filters[i].Name);
          var spec = Marshal.StringToCoTaskMemUni(filters[i].Patterns);
          strings.Add(name);
          strings.Add(spec);
          specs[i] = new() { pszName = (char*)name, pszSpec = (char*)spec };
        }

        NativeMethods.FileDialogSetFileTypes(dialog, (uint)filters.Length, specs);
        NativeMethods.FileDialogSetFileTypeIndex(dialog, (uint)Math.Clamp(options.FilterIndex, 1, filters.Length));
      }

      if (options.Kind != FileDialogKind.SelectFolder && options.Has(FileDialogFlags.AddExtension) && !string.IsNullOrEmpty(options.DefaultExtension))
        NativeMethods.FileDialogSetDefaultExtension(dialog, options.DefaultExtension);

      var sink = options.Validate is { } validate ? new FileDialogEvents(validate, MultipleResults(in options)) : null;
      if (sink is not null) {
        events = Win32ComObject.Create(FileDialogEvents.Vtable, sink);
        if (NativeMethods.FileDialogAdvise(dialog, events, out cookie) < 0)
          cookie = 0;
      }

      var shown = NativeMethods.FileDialogShow(dialog, OwnerHandle(options.Owner));
      if (sink?.Error is { } error)
        error.Throw();

      if (shown < 0)
        return true;

      chosen = sink?.Accepted ?? ReadShellResults(dialog, MultipleResults(in options));
      return true;
    } finally {
      if (cookie != 0)
        NativeMethods.FileDialogUnadvise(dialog, cookie);

      NativeMethods.Release(events);
      NativeMethods.Release(dialog);
      foreach (var text in strings)
        Marshal.FreeCoTaskMem(text);
    }
  }

  /// <summary>Whether the dialog answers through <c>IFileOpenDialog::GetResults</c> (every open and folder dialog).</summary>
  private static bool MultipleResults(in FileDialogOptions options) => options.Kind != FileDialogKind.Save;

  /// <summary>The <c>FOS_*</c> set for the options, replacing the dialog's defaults as Windows Forms does.</summary>
  private static uint ShellOptions(in FileDialogOptions options) {
    var result = NativeMethods.FOS_FORCEFILESYSTEM;
    switch (options.Kind) {
      case FileDialogKind.SelectFolder:
        result |= NativeMethods.FOS_PICKFOLDERS | NativeMethods.FOS_FILEMUSTEXIST;
        if (options.Multiselect)
          result |= NativeMethods.FOS_ALLOWMULTISELECT;
        break;
      case FileDialogKind.Save:
        if (options.Has(FileDialogFlags.OverwritePrompt))
          result |= NativeMethods.FOS_OVERWRITEPROMPT;
        if (options.Has(FileDialogFlags.CreatePrompt))
          result |= NativeMethods.FOS_CREATEPROMPT;
        if (!options.Has(FileDialogFlags.CheckWriteAccess))
          result |= NativeMethods.FOS_NOTESTFILECREATE;
        if (options.Has(FileDialogFlags.ExpandedMode))
          result |= NativeMethods.FOS_DEFAULTNOMINIMODE;
        break;
      default:
        if (options.Multiselect)
          result |= NativeMethods.FOS_ALLOWMULTISELECT;
        if (!options.Has(FileDialogFlags.SelectReadOnly))
          result |= NativeMethods.FOS_NOREADONLYRETURN;
        if (options.Has(FileDialogFlags.ShowPreview))
          result |= NativeMethods.FOS_FORCEPREVIEWPANEON;
        break;
    }

    if (options.Kind != FileDialogKind.SelectFolder) {
      if (options.Has(FileDialogFlags.CheckFileExists))
        result |= NativeMethods.FOS_FILEMUSTEXIST;
      if (options.Has(FileDialogFlags.CheckPathExists))
        result |= NativeMethods.FOS_PATHMUSTEXIST;
      if (!options.Has(FileDialogFlags.ValidateNames))
        result |= NativeMethods.FOS_NOVALIDATE;
      if (!options.Has(FileDialogFlags.DereferenceLinks))
        result |= NativeMethods.FOS_NODEREFERENCELINKS;
    }

    if (!options.Has(FileDialogFlags.AddToRecent))
      result |= NativeMethods.FOS_DONTADDTORECENT;
    if (options.Has(FileDialogFlags.ShowHiddenFiles))
      result |= NativeMethods.FOS_FORCESHOWHIDDEN;
    if (options.Has(FileDialogFlags.OkRequiresInteraction))
      result |= NativeMethods.FOS_OKBUTTONNEEDSINTERACTION;
    if (!options.Has(FileDialogFlags.ShowPinnedPlaces))
      result |= NativeMethods.FOS_HIDEPINNEDPLACES;

    return result;
  }

  /// <summary>The confirmed items' file-system paths, or null when there are none.</summary>
  private static unsafe string[]? ReadShellResults(nint dialog, bool multiple) {
    if (!multiple) {
      if (NativeMethods.FileDialogGetResult(dialog, out var item) < 0 || item == 0)
        return null;

      try {
        return PathOf(item) is { } path ? [path] : null;
      } finally {
        NativeMethods.Release(item);
      }
    }

    if (NativeMethods.FileOpenDialogGetResults(dialog, out var items) < 0 || items == 0)
      return null;

    try {
      if (NativeMethods.ShellItemArrayGetCount(items, out var count) < 0 || count == 0)
        return null;

      var paths = new List<string>((int)count);
      for (var i = 0u; i < count; ++i) {
        if (NativeMethods.ShellItemArrayGetItemAt(items, i, out var item) < 0 || item == 0)
          continue;

        try {
          if (PathOf(item) is { } path)
            paths.Add(path);
        } finally {
          NativeMethods.Release(item);
        }
      }

      return paths.Count > 0 ? [.. paths] : null;
    } finally {
      NativeMethods.Release(items);
    }
  }

  /// <summary>A shell item's file-system path, or null when it has none.</summary>
  private static unsafe string? PathOf(nint item) {
    if (NativeMethods.ShellItemGetDisplayName(item, NativeMethods.SIGDN_FILESYSPATH, out var name) < 0 || name == null)
      return null;

    try {
      return new string(name);
    } finally {
      NativeMethods.CoTaskMemFree((nint)name);
    }
  }

  /// <summary>
  /// The <c>IFileDialogEvents</c> sink that runs the core's check when the user confirms: a refusal
  /// answers <c>S_FALSE</c>, which keeps the dialog open.
  /// </summary>
  private sealed unsafe class FileDialogEvents(Func<string[], string[]?> validate, bool multiple) : IWin32ComCallable {
    /// <summary>The vtable every sink shares: IUnknown, then the seven event methods.</summary>
    internal static void** Vtable => field != null ? field : field = CreateVtable();

    /// <summary>What the check answered for the choice the dialog closed on.</summary>
    public string[]? Accepted { get; private set; }

    /// <summary>An exception the check threw, rethrown once the dialog is down.</summary>
    public ExceptionDispatchInfo? Error { get; private set; }

    /// <inheritdoc/>
    public bool Supports(in Guid iid) => iid == NativeMethods.IID_IFileDialogEvents;

    private static void** CreateVtable() {
      var vtable = Win32ComObject.CreateVtable(10);
      vtable[3] = (delegate* unmanaged<nint, nint, int>)&OnFileOk;
      vtable[4] = (delegate* unmanaged<nint, nint, nint, int>)&OnFolderChanging;
      vtable[5] = (delegate* unmanaged<nint, nint, int>)&OnNotify;
      vtable[6] = (delegate* unmanaged<nint, nint, int>)&OnNotify;
      vtable[7] = (delegate* unmanaged<nint, nint, nint, int*, int>)&OnResponse;
      vtable[8] = (delegate* unmanaged<nint, nint, int>)&OnNotify;
      vtable[9] = (delegate* unmanaged<nint, nint, nint, int*, int>)&OnResponse;
      return vtable;
    }

    [UnmanagedCallersOnly]
    private static int OnFileOk(nint self, nint dialog) {
      if (Win32ComObject.Target<FileDialogEvents>(self) is not { } sink)
        return NativeMethods.S_OK;

      try {
        if (ReadShellResults(dialog, sink._multiple) is not { } paths)
          return NativeMethods.S_OK;

        sink.Accepted = sink._validate(paths);
        return sink.Accepted is null ? NativeMethods.S_FALSE : NativeMethods.S_OK;
      } catch (Exception e) {
        sink.Error = ExceptionDispatchInfo.Capture(e);
        return NativeMethods.S_OK;
      }
    }

    private readonly Func<string[], string[]?> _validate = validate;
    private readonly bool _multiple = multiple;

    [UnmanagedCallersOnly]
    private static int OnFolderChanging(nint self, nint dialog, nint folder) => NativeMethods.S_OK;

    [UnmanagedCallersOnly]
    private static int OnNotify(nint self, nint dialog) => NativeMethods.S_OK;

    /// <summary>Share violations and overwrites: the dialog's own default response.</summary>
    [UnmanagedCallersOnly]
    private static int OnResponse(nint self, nint dialog, nint item, int* response) => NativeMethods.E_NOTIMPL;
  }

  // --- The classic dialogs -------------------------------------------------------------------------

  /// <summary>
  /// The state a hooked classic dialog shares with its hook: the callbacks, the file buffer the
  /// confirmed names are read from, and what the check accepted.
  /// </summary>
  private sealed class DialogHook {
    public Func<string[], string[]?>? Validate { get; init; }
    public Action? Help { get; init; }
    public Action<FontDialogResult>? Apply { get; init; }
    public char[]? Buffer { get; init; }
    public Font Fallback { get; init; }
    public int Dpi { get; init; } = 96;
    public string[]? Accepted { get; set; }
    public ExceptionDispatchInfo? Error { get; set; }
  }

  /// <summary>Runs <paramref name="show"/> with <paramref name="hook"/> installed for this thread.</summary>
  /// <remarks>
  /// COMDLG32 settles on the ComCtl32 of its first dialog: a font dialog asked for from a timer, whose callback Windows
  /// runs without the thread's activation context, failed after one shown with version 6 (#1026).
  /// </remarks>
  private static T WithHook<T>(DialogHook? hook, Func<T> show) {
    var (previous, window) = (_hook, _dialogWindow);
    _hook = hook;
    var cookie = Win32CommonControls.Enter();
    try {
      var result = show();
      hook?.Error?.Throw();
      return result;
    } finally {
      Win32CommonControls.Leave(cookie);
      (_hook, _dialogWindow) = (previous, window);
    }
  }

  /// <summary>Shows the classic Explorer-style open or save dialog.</summary>
  private static unsafe string[]? ShowClassicFileDialog(in FileDialogOptions options) {
    // Explorer-style multiselect returns "dir NUL name NUL name NUL NUL", so the buffer must be
    // generous; 32k characters is the documented practical maximum for the dialog.
    const int BufferChars = 32768;
    var file = new char[BufferChars];
    var seed = options.FileName;
    if (!string.IsNullOrEmpty(seed) && seed.Length < BufferChars)
      seed.CopyTo(file);

    var saving = options.Kind == FileDialogKind.Save;
    var help = options.Has(FileDialogFlags.ShowHelp) ? options.HelpRequested : null;
    var hook = options.Validate is not null || help is not null
        ? new DialogHook { Validate = options.Validate, Help = help, Buffer = file }
        : null;

    var flags = NativeMethods.OFN_EXPLORER | NativeMethods.OFN_ENABLESIZING;
    if (!options.Has(FileDialogFlags.ShowReadOnly) || saving)
      flags |= NativeMethods.OFN_HIDEREADONLY;
    else if (options.Has(FileDialogFlags.ReadOnlyChecked))
      flags |= NativeMethods.OFN_READONLY;
    if (options.Has(FileDialogFlags.CheckFileExists))
      flags |= NativeMethods.OFN_FILEMUSTEXIST;
    if (options.Has(FileDialogFlags.CheckPathExists))
      flags |= NativeMethods.OFN_PATHMUSTEXIST;
    if (!options.Has(FileDialogFlags.ValidateNames))
      flags |= NativeMethods.OFN_NOVALIDATE;
    if (!options.Has(FileDialogFlags.DereferenceLinks))
      flags |= NativeMethods.OFN_NODEREFERENCELINKS;
    if (!options.Has(FileDialogFlags.AddToRecent))
      flags |= NativeMethods.OFN_DONTADDTORECENT;
    if (options.Has(FileDialogFlags.ShowHiddenFiles))
      flags |= NativeMethods.OFN_FORCESHOWHIDDEN;
    if (help is not null)
      flags |= NativeMethods.OFN_SHOWHELP;
    if (hook is not null)
      flags |= NativeMethods.OFN_ENABLEHOOK;

    if (saving) {
      if (options.Has(FileDialogFlags.OverwritePrompt))
        flags |= NativeMethods.OFN_OVERWRITEPROMPT;
      if (options.Has(FileDialogFlags.CreatePrompt))
        flags |= NativeMethods.OFN_CREATEPROMPT;
      if (!options.Has(FileDialogFlags.CheckWriteAccess))
        flags |= NativeMethods.OFN_NOTESTFILECREATE;
    } else {
      if (options.Multiselect)
        flags |= NativeMethods.OFN_ALLOWMULTISELECT;
      if (!options.Has(FileDialogFlags.SelectReadOnly))
        flags |= NativeMethods.OFN_NOREADONLYRETURN;
    }

    var filter = BuildFilterString(options.Filters ?? []);
    var extension = options.Has(FileDialogFlags.AddExtension) ? NullIfEmpty(options.DefaultExtension ?? string.Empty) : null;
    var readOnlyChanged = options.ReadOnlyCheckedChanged;
    var showReadOnly = options.Has(FileDialogFlags.ShowReadOnly);
    var request = (
        FilterIndex: (uint)Math.Max(1, options.FilterIndex),
        InitialDirectory: NullIfEmpty(options.InitialDirectory ?? string.Empty),
        Title: NullIfEmpty(options.Title ?? string.Empty),
        FlagsEx: options.Has(FileDialogFlags.ShowPinnedPlaces) ? 0u : NativeMethods.OFN_EX_NOPLACESBAR);

    var owner = OwnerHandle(options.Owner);
    return WithHook(hook, () => {
      fixed (char* filterPtr = filter)
      fixed (char* filePtr = file)
      fixed (char* dirPtr = request.InitialDirectory)
      fixed (char* titlePtr = request.Title)
      fixed (char* extPtr = extension) {
        var ofn = new NativeMethods.OPENFILENAMEW {
          lStructSize = (uint)sizeof(NativeMethods.OPENFILENAMEW),
          hwndOwner = owner,
          lpstrFilter = (nint)filterPtr,
          nFilterIndex = request.FilterIndex,
          lpstrFile = (nint)filePtr,
          nMaxFile = BufferChars,
          lpstrInitialDir = (nint)dirPtr,
          lpstrTitle = (nint)titlePtr,
          lpstrDefExt = (nint)extPtr,
          Flags = flags,
          FlagsEx = request.FlagsEx,
          lpfnHook = hook is null ? 0 : (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&FileDialogHook,
        };

        var confirmed = saving
            ? NativeMethods.GetSaveFileNameW(ref ofn)
            : NativeMethods.GetOpenFileNameW(ref ofn);
        if (!confirmed)
          return null;

        if (showReadOnly)
          readOnlyChanged?.Invoke((ofn.Flags & NativeMethods.OFN_READONLY) != 0);

        return hook?.Accepted ?? ParseFileBuffer(file);
      }
    });
  }

  /// <summary>
  /// The classic open/save dialog's hook (<c>LPOFNHOOKPROC</c>): Help raises the help callback, and a
  /// confirmed choice goes through the core's check, a refusal answering nonzero in
  /// <see cref="NativeMethods.DWLP_MSGRESULT"/> to keep the dialog open.
  /// </summary>
  [UnmanagedCallersOnly]
  private static unsafe nint FileDialogHook(nint hookDialog, uint message, nint wParam, nint lParam) {
    if (message != NativeMethods.WM_NOTIFY || lParam == 0 || _hook is not { } hook)
      return 0;

    try {
      _dialogWindow = NativeMethods.GetAncestor(hookDialog, 2 /* GA_ROOT */);
      switch ((int)((NativeMethods.OFNOTIFYW*)lParam)->hdr.code) {
        case NativeMethods.CDN_HELP:
          hook.Help?.Invoke();
          return 0;
        case NativeMethods.CDN_FILEOK when hook.Validate is { } validate && hook.Buffer is { } buffer:
          hook.Accepted = validate(ParseFileBuffer(buffer));
          if (hook.Accepted is not null)
            return 0;

          NativeMethods.SetWindowLongPtrW(hookDialog, NativeMethods.DWLP_MSGRESULT, 1);
          return 1;
        default:
          return 0;
      }
    } catch (Exception e) {
      hook.Error = ExceptionDispatchInfo.Capture(e);
      return 0;
    }
  }

  /// <summary>
  /// Shows the shell folder browser, seeded with the start folder through its <c>BFFM_INITIALIZED</c>
  /// callback and rooted at <see cref="FileDialogOptions.RootFolder"/>. It picks one folder.
  /// </summary>
  private static unsafe string[]? ShowFolderBrowser(in FileDialogOptions options) {
    const int MaxPath = 260;
    var display = stackalloc char[MaxPath];

    nint root = 0;
    if (!string.IsNullOrEmpty(options.RootFolder) && NativeMethods.SHParseDisplayName(options.RootFolder, 0, out root, 0, out _) < 0)
      root = 0;

    var flags = NativeMethods.BIF_RETURNONLYFSDIRS | NativeMethods.BIF_NEWDIALOGSTYLE;
    if (!options.Has(FileDialogFlags.ShowNewFolderButton))
      flags |= NativeMethods.BIF_NONEWFOLDERBUTTON;

    try {
      fixed (char* titlePtr = NullIfEmpty(options.Title ?? string.Empty))
      fixed (char* startPtr = NullIfEmpty(options.InitialDirectory ?? string.Empty)) {
        var bi = new NativeMethods.BROWSEINFOW {
          hwndOwner = OwnerHandle(options.Owner),
          pidlRoot = root,
          pszDisplayName = (nint)display,
          lpszTitle = (nint)titlePtr,
          ulFlags = flags,
          lpfn = (nint)(delegate* unmanaged<nint, uint, nint, nint, int>)&FolderBrowserCallback,
          lParam = (nint)startPtr,
        };

        var pidl = NativeMethods.SHBrowseForFolderW(ref bi);
        if (pidl == 0)
          return null;

        try {
          var path = stackalloc char[MaxPath];
          return NativeMethods.SHGetPathFromIDListW(pidl, path) ? [new string(path)] : null;
        } finally {
          NativeMethods.CoTaskMemFree(pidl);
        }
      }
    } finally {
      if (root != 0)
        NativeMethods.ILFree(root);
    }
  }

  /// <summary>The folder browser's <c>BFFCALLBACK</c>: selects the start folder once the browser is up.</summary>
  [UnmanagedCallersOnly]
  private static int FolderBrowserCallback(nint window, uint message, nint lParam, nint data) {
    if (message == NativeMethods.BFFM_INITIALIZED && data != 0)
      NativeMethods.SendMessageW(window, NativeMethods.BFFM_SETSELECTIONW, 1, data);

    return 0;
  }

  // --- Colour and font -----------------------------------------------------------------------------

  /// <inheritdoc/>
  public Color? ShowColorDialog(Color color)
      => this.ShowColorDialog(new ColorDialogOptions { Color = color, Flags = ColorDialogFlags.AllowFullOpen | ColorDialogFlags.FullOpen });

  /// <inheritdoc/>
  /// <remarks>Every option is a <c>CC_*</c> flag; Help needs the hook, which raises the callback on the button's <c>WM_COMMAND</c>.</remarks>
  public unsafe Color? ShowColorDialog(in ColorDialogOptions options) {
    var flags = NativeMethods.CC_RGBINIT;
    if (options.Has(ColorDialogFlags.FullOpen))
      flags |= NativeMethods.CC_FULLOPEN;
    if (!options.Has(ColorDialogFlags.AllowFullOpen))
      flags |= NativeMethods.CC_PREVENTFULLOPEN;
    if (options.Has(ColorDialogFlags.AnyColor))
      flags |= NativeMethods.CC_ANYCOLOR;
    if (options.Has(ColorDialogFlags.SolidColorOnly))
      flags |= NativeMethods.CC_SOLIDCOLOR;

    var help = options.Has(ColorDialogFlags.ShowHelp) ? options.HelpRequested : null;
    if (help is not null)
      flags |= NativeMethods.CC_SHOWHELP | NativeMethods.CC_ENABLEHOOK;

    var color = options.Color;
    var slots = options.CustomColors;
    var owner = OwnerHandle(options.Owner);
    var hook = help is null ? null : new DialogHook { Help = help };
    return WithHook<Color?>(hook, () => {
      // The dialog insists on writable custom-color slots even when the caller ignores them.
      var custom = stackalloc uint[16];
      for (var i = 0; slots is not null && i < 16 && i < slots.Length; ++i)
        custom[i] = (uint)slots[i];

      var cc = new NativeMethods.CHOOSECOLORW {
        lStructSize = (uint)sizeof(NativeMethods.CHOOSECOLORW),
        hwndOwner = owner,
        rgbResult = ToColorRef(color),
        lpCustColors = (nint)custom,
        Flags = flags,
        lpfnHook = hook is null ? 0 : (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&PickerHook,
      };

      if (!NativeMethods.ChooseColorW(ref cc))
        return null;

      for (var i = 0; slots is not null && i < 16 && i < slots.Length; ++i)
        slots[i] = (int)custom[i];
      return FromColorRef(cc.rgbResult);
    });
  }

  /// <inheritdoc/>
  public Font? ShowFontDialog(Font font)
      => this.ShowFontDialog(new FontDialogOptions {
        Font = font,
        Color = Color.Black,
        Flags = FontDialogFlags.AllowScriptChange | FontDialogFlags.AllowSimulations | FontDialogFlags.AllowVectorFonts
            | FontDialogFlags.AllowVerticalFonts | FontDialogFlags.ShowEffects,
      }) is { } chosen ? chosen.Font : null;

  /// <inheritdoc/>
  /// <remarks>
  /// Every option is a <c>CF_*</c> flag; the size limits are <c>CF_LIMITSIZE</c>. Apply and Help need
  /// the hook: Apply reads the dialog's current choice with <c>WM_CHOOSEFONT_GETLOGFONT</c> and the
  /// colour combo box, as Windows Forms does.
  /// </remarks>
  public unsafe FontDialogResult? ShowFontDialog(in FontDialogOptions options) {
    var font = options.Font;
    var dpi = ScreenDpi();

    var flags = NativeMethods.CF_SCREENFONTS | NativeMethods.CF_INITTOLOGFONTSTRUCT;
    if (options.Has(FontDialogFlags.ShowEffects))
      flags |= NativeMethods.CF_EFFECTS;
    if (!options.Has(FontDialogFlags.AllowScriptChange))
      flags |= NativeMethods.CF_NOSCRIPTSEL;
    if (!options.Has(FontDialogFlags.AllowSimulations))
      flags |= NativeMethods.CF_NOSIMULATIONS;
    if (!options.Has(FontDialogFlags.AllowVectorFonts))
      flags |= NativeMethods.CF_NOVECTORFONTS;
    if (!options.Has(FontDialogFlags.AllowVerticalFonts))
      flags |= NativeMethods.CF_NOVERTFONTS;
    if (options.Has(FontDialogFlags.FixedPitchOnly))
      flags |= NativeMethods.CF_FIXEDPITCHONLY;
    if (options.Has(FontDialogFlags.FontMustExist))
      flags |= NativeMethods.CF_FORCEFONTEXIST;
    if (options.Has(FontDialogFlags.ScriptsOnly))
      flags |= NativeMethods.CF_SCRIPTSONLY;
    if (options.MinSize > 0 || options.MaxSize > 0)
      flags |= NativeMethods.CF_LIMITSIZE;

    var help = options.Has(FontDialogFlags.ShowHelp) ? options.HelpRequested : null;
    var apply = options.Has(FontDialogFlags.ShowApply) ? options.Apply : null;
    if (help is not null)
      flags |= NativeMethods.CF_SHOWHELP;
    if (apply is not null)
      flags |= NativeMethods.CF_APPLY;

    var hook = help is null && apply is null ? null : new DialogHook { Help = help, Apply = apply, Fallback = font, Dpi = dpi };
    if (hook is not null)
      flags |= NativeMethods.CF_ENABLEHOOK;

    var (minSize, maxSize, color) = (options.MinSize, options.MaxSize > 0 ? options.MaxSize : 1638, options.Color);
    var owner = OwnerHandle(options.Owner);
    return WithHook<FontDialogResult?>(hook, () => {
      var lf = ToLogFont(font, dpi);
      var cf = new NativeMethods.CHOOSEFONTW {
        lStructSize = (uint)sizeof(NativeMethods.CHOOSEFONTW),
        hwndOwner = owner,
        lpLogFont = (nint)(&lf),
        Flags = flags,
        rgbColors = ToColorRef(color),
        nSizeMin = minSize,
        nSizeMax = maxSize,
        lpfnHook = hook is null ? 0 : (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&PickerHook,
      };

      if (!NativeMethods.ChooseFontW(ref cf))
        return null;

      return new FontDialogResult(FromLogFont(in lf, cf.iPointSize, font, dpi), FromColorRef(cf.rgbColors));
    });
  }

  /// <summary>
  /// The colour and font dialogs' hook (<c>LPCCHOOKPROC</c>/<c>LPCFHOOKPROC</c>): the Help button
  /// raises the help callback, the font dialog's Apply button the apply callback with the current
  /// choice. Everything else is left to the dialog.
  /// </summary>
  [UnmanagedCallersOnly]
  private static unsafe nint PickerHook(nint dialog, uint message, nint wParam, nint lParam) {
    if (message != NativeMethods.WM_COMMAND || _hook is not { } hook)
      return 0;

    try {
      _dialogWindow = dialog;
      switch ((int)(wParam & 0xFFFF)) {
        case NativeMethods.pshHelp when hook.Help is { } help:
          help();
          return 1;
        case NativeMethods.psh3 when hook.Apply is { } apply: {
          var lf = default(NativeMethods.LOGFONTW);
          NativeMethods.SendMessageW(dialog, NativeMethods.WM_CHOOSEFONT_GETLOGFONT, 0, (nint)(&lf));
          var size = -lf.lfHeight * 72.0 / hook.Dpi;
          var font = FromLogFont(in lf, (int)Math.Round(size * 10), hook.Fallback, hook.Dpi);

          var color = Color.Black;
          var combo = NativeMethods.GetDlgItem(dialog, NativeMethods.cmb4);
          if (combo != 0) {
            var index = NativeMethods.SendMessageW(combo, NativeMethods.CB_GETCURSEL, 0, 0);
            if (index >= 0)
              color = FromColorRef((uint)NativeMethods.SendMessageW(combo, NativeMethods.CB_GETITEMDATA, index, 0));
          }

          apply(new FontDialogResult(font, color));
          return 1;
        }
        default:
          return 0;
      }
    } catch (Exception e) {
      hook.Error = ExceptionDispatchInfo.Capture(e);
      return 0;
    }
  }

  /// <summary>The screen's vertical DPI, the unit <c>lfHeight</c> is measured in; 96 when it cannot be asked.</summary>
  private static int ScreenDpi() {
    var hdc = NativeMethods.GetDC(0);
    if (hdc == 0)
      return 96;

    var queried = NativeMethods.GetDeviceCaps(hdc, NativeMethods.LOGPIXELSY);
    NativeMethods.ReleaseDC(0, hdc);
    return queried > 0 ? queried : 96;
  }

  /// <summary>A font as the <see cref="NativeMethods.LOGFONTW"/> the font dialog preselects.</summary>
  private static unsafe NativeMethods.LOGFONTW ToLogFont(Font font, int dpi) {
    var lf = new NativeMethods.LOGFONTW {
      lfHeight = -(int)Math.Round(font.SizeInPoints * dpi / 72.0),
      lfWeight = (font.Style & FontStyle.Bold) != 0 ? NativeMethods.FW_BOLD : NativeMethods.FW_NORMAL,
      lfItalic = (font.Style & FontStyle.Italic) != 0 ? (byte)1 : (byte)0,
      lfUnderline = (font.Style & FontStyle.Underline) != 0 ? (byte)1 : (byte)0,
      lfStrikeOut = (font.Style & FontStyle.Strikeout) != 0 ? (byte)1 : (byte)0,
    };
    var face = font.Family.AsSpan(0, Math.Min(font.Family.Length, 31));
    face.CopyTo(new Span<char>(lf.lfFaceName, 31));
    return lf;
  }

  /// <summary>The font a <see cref="NativeMethods.LOGFONTW"/> and a size in tenths of a point describe.</summary>
  private static unsafe Font FromLogFont(in NativeMethods.LOGFONTW lf, int pointSizeTenths, Font fallback, int dpi) {
    var style = FontStyle.Regular;
    if (lf.lfWeight >= NativeMethods.FW_BOLD)
      style |= FontStyle.Bold;
    if (lf.lfItalic != 0)
      style |= FontStyle.Italic;
    if (lf.lfUnderline != 0)
      style |= FontStyle.Underline;
    if (lf.lfStrikeOut != 0)
      style |= FontStyle.Strikeout;

    string family;
    fixed (char* face = lf.lfFaceName)
      family = new string(face);

    return new Font(
        family.Length == 0 ? fallback.Family : family,
        pointSizeTenths > 0 ? pointSizeTenths / 10f : fallback.SizeInPoints,
        style);
  }

  /// <summary>A colour as a COLORREF (<c>0x00BBGGRR</c>).</summary>
  private static uint ToColorRef(Color color) => (uint)(color.R | color.G << 8 | color.B << 16);

  /// <summary>A COLORREF (<c>0x00BBGGRR</c>) as a colour.</summary>
  private static Color FromColorRef(uint value) => Color.FromArgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));

  /// <summary>
  /// Encodes filter pairs into the COMDLG32 wire format — <c>name\0patterns\0…\0\0</c> — as a
  /// pinnable char array, or <see langword="null"/> for no filter.
  /// </summary>
  private static char[]? BuildFilterString(FileDialogFilter[] filters) {
    if (filters is not { Length: > 0 })
      return null;

    var length = 1; // trailing second NUL
    foreach (var filter in filters)
      length += filter.Name.Length + filter.Patterns.Length + 2;

    var result = new char[length];
    var offset = 0;
    foreach (var filter in filters) {
      filter.Name.CopyTo(result.AsSpan(offset));
      offset += filter.Name.Length + 1;
      filter.Patterns.CopyTo(result.AsSpan(offset));
      offset += filter.Patterns.Length + 1;
    }

    return result;
  }

  /// <summary>
  /// Decodes the dialog's out buffer: a single NUL-terminated path, or — for a multiselect —
  /// the directory followed by NUL-separated file names, ending in a double NUL.
  /// </summary>
  private static string[] ParseFileBuffer(char[] buffer) {
    var parts = new List<string>();
    var start = 0;
    for (var i = 0; i < buffer.Length; ++i) {
      if (buffer[i] != '\0')
        continue;

      if (i == start)
        break;

      parts.Add(new string(buffer, start, i - start));
      start = i + 1;
    }

    if (parts.Count <= 1)
      return [.. parts];

    var directory = parts[0];
    var result = new string[parts.Count - 1];
    for (var i = 1; i < parts.Count; ++i)
      result[i - 1] = Path.Combine(directory, parts[i]);

    return result;
  }

  /// <summary>Maps an empty option string to <see langword="null"/> so pinning yields a NULL pointer.</summary>
  private static string? NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;
}
