using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The current-generation file and folder dialogs: <c>IFileOpenDialog</c> and <c>IFileSaveDialog</c>
/// from <c>CLSID_FileOpenDialog</c>/<c>CLSID_FileSaveDialog</c>, the shell items they answer with,
/// and the <c>FOS_*</c> options behind <see cref="FileDialogFlags"/>.
/// </summary>
/// <remarks>
/// COM without COM interop, as the Direct2D surface and the drag source do it: each method is called
/// through the object's vtable by slot number. The one interface implemented here,
/// <c>IFileDialogEvents</c>, is a <see cref="Win32ComObject"/>, so no managed delegate reaches
/// native code. Slot numbers count the three <c>IUnknown</c> slots, then <c>IModalWindow::Show</c>,
/// then <c>IFileDialog</c>'s own methods in header order.
/// </remarks>
internal static unsafe partial class NativeMethods {
  /// <summary><c>CLSID_FileOpenDialog</c>.</summary>
  internal static readonly Guid CLSID_FileOpenDialog = new("dc1c5a9c-e88a-4dde-a5a1-60f82a20aef7");

  /// <summary><c>CLSID_FileSaveDialog</c>.</summary>
  internal static readonly Guid CLSID_FileSaveDialog = new("c0b4e2f3-ba21-4773-8dba-335ec946eb8b");

  /// <summary><c>IID_IFileOpenDialog</c>.</summary>
  internal static readonly Guid IID_IFileOpenDialog = new("d57c7288-d4ad-4768-be02-9d969532d960");

  /// <summary><c>IID_IFileSaveDialog</c>.</summary>
  internal static readonly Guid IID_IFileSaveDialog = new("84bccd23-5fde-4cdb-aea4-af64b83d78ab");

  /// <summary><c>IID_IFileDialogEvents</c>.</summary>
  internal static readonly Guid IID_IFileDialogEvents = new("973510db-7d7f-452b-8975-74a85828d354");

  /// <summary><c>IID_IShellItem</c>.</summary>
  internal static readonly Guid IID_IShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

  /// <summary><c>CLSCTX_INPROC_SERVER</c>.</summary>
  internal const uint CLSCTX_INPROC_SERVER = 0x1;

  /// <summary><c>HRESULT_FROM_WIN32(ERROR_CANCELLED)</c>: the user closed the dialog without confirming.</summary>
  internal const int HRESULT_CANCELLED = unchecked((int)0x800704C7);

  /// <summary><c>SIGDN_FILESYSPATH</c>: a shell item's file-system path.</summary>
  internal const uint SIGDN_FILESYSPATH = 0x80058000;

  // --- FILEOPENDIALOGOPTIONS ---

  /// <summary>Asks before overwriting.</summary>
  internal const uint FOS_OVERWRITEPROMPT = 0x00000002;

  /// <summary>Leaves the current directory alone.</summary>
  internal const uint FOS_NOCHANGEDIR = 0x00000008;

  /// <summary>Picks folders instead of files.</summary>
  internal const uint FOS_PICKFOLDERS = 0x00000020;

  /// <summary>Answers file-system items only.</summary>
  internal const uint FOS_FORCEFILESYSTEM = 0x00000040;

  /// <summary>Accepts names with characters a path cannot hold.</summary>
  internal const uint FOS_NOVALIDATE = 0x00000100;

  /// <summary>Lets the user pick several items.</summary>
  internal const uint FOS_ALLOWMULTISELECT = 0x00000200;

  /// <summary>The folder must exist.</summary>
  internal const uint FOS_PATHMUSTEXIST = 0x00000800;

  /// <summary>The file must exist.</summary>
  internal const uint FOS_FILEMUSTEXIST = 0x00001000;

  /// <summary>Asks before creating a file.</summary>
  internal const uint FOS_CREATEPROMPT = 0x00002000;

  /// <summary>Refuses read-only items.</summary>
  internal const uint FOS_NOREADONLYRETURN = 0x00008000;

  /// <summary>Does not test that the file can be created.</summary>
  internal const uint FOS_NOTESTFILECREATE = 0x00010000;

  /// <summary>Hides the pinned places of the navigation pane.</summary>
  internal const uint FOS_HIDEPINNEDPLACES = 0x00040000;

  /// <summary>Answers a shortcut itself rather than its target.</summary>
  internal const uint FOS_NODEREFERENCELINKS = 0x00100000;

  /// <summary>OK stays disabled until the user interacts with the view.</summary>
  internal const uint FOS_OKBUTTONNEEDSINTERACTION = 0x00200000;

  /// <summary>Keeps the item out of the recent documents.</summary>
  internal const uint FOS_DONTADDTORECENT = 0x02000000;

  /// <summary>Lists hidden and system items.</summary>
  internal const uint FOS_FORCESHOWHIDDEN = 0x10000000;

  /// <summary>A save dialog opens expanded.</summary>
  internal const uint FOS_DEFAULTNOMINIMODE = 0x20000000;

  /// <summary>Opens with the preview pane shown.</summary>
  internal const uint FOS_FORCEPREVIEWPANEON = 0x40000000;

  /// <summary>One entry of <c>IFileDialog::SetFileTypes</c>: a display name and its <c>';'</c>-separated patterns.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct COMDLG_FILTERSPEC {
    /// <summary>The display name.</summary>
    public char* pszName;

    /// <summary>The patterns.</summary>
    public char* pszSpec;
  }

  /// <summary>Creates a COM object; the file dialogs need an apartment (<see cref="Win32Ole.EnsureInitialized"/>).</summary>
  [LibraryImport("ole32.dll")]
  internal static partial int CoCreateInstance(in Guid rclsid, nint pUnkOuter, uint dwClsContext, in Guid riid, out nint ppv);

  /// <summary>A shell item for a file-system path.</summary>
  [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial int SHCreateItemFromParsingName(string pszPath, nint pbc, in Guid riid, out nint ppv);

  /// <summary>A shell item for a known folder (<c>FOLDERID_*</c>).</summary>
  [LibraryImport("shell32.dll")]
  internal static partial int SHGetKnownFolderItem(in Guid rfid, uint flags, nint token, in Guid riid, out nint ppv);

  /// <summary><c>FDAP_TOP</c>: a custom place goes above the pane's own.</summary>
  internal const int FDAP_TOP = 1;

  /// <summary><c>IModalWindow::Show</c> — slot 3.</summary>
  internal static int FileDialogShow(nint dialog, nint owner)
      => ((delegate* unmanaged[Stdcall]<nint, nint, int>)Slot(dialog, 3))(dialog, owner);

  /// <summary><c>IFileDialog::SetFileTypes</c> — slot 4.</summary>
  internal static int FileDialogSetFileTypes(nint dialog, uint count, COMDLG_FILTERSPEC* types)
      => ((delegate* unmanaged[Stdcall]<nint, uint, COMDLG_FILTERSPEC*, int>)Slot(dialog, 4))(dialog, count, types);

  /// <summary><c>IFileDialog::SetFileTypeIndex</c> — slot 5 (1-based).</summary>
  internal static int FileDialogSetFileTypeIndex(nint dialog, uint index)
      => ((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(dialog, 5))(dialog, index);

  /// <summary><c>IFileDialog::Advise</c> — slot 7.</summary>
  internal static int FileDialogAdvise(nint dialog, nint events, out uint cookie) {
    fixed (uint* c = &cookie)
      return ((delegate* unmanaged[Stdcall]<nint, nint, uint*, int>)Slot(dialog, 7))(dialog, events, c);
  }

  /// <summary><c>IFileDialog::Unadvise</c> — slot 8.</summary>
  internal static int FileDialogUnadvise(nint dialog, uint cookie)
      => ((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(dialog, 8))(dialog, cookie);

  /// <summary><c>IFileDialog::SetOptions</c> — slot 9.</summary>
  internal static int FileDialogSetOptions(nint dialog, uint options)
      => ((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(dialog, 9))(dialog, options);

  /// <summary><c>IFileDialog::SetFolder</c> — slot 12.</summary>
  internal static int FileDialogSetFolder(nint dialog, nint item)
      => ((delegate* unmanaged[Stdcall]<nint, nint, int>)Slot(dialog, 12))(dialog, item);

  /// <summary><c>IFileDialog::SetFileName</c> — slot 15.</summary>
  internal static int FileDialogSetFileName(nint dialog, string name) {
    fixed (char* n = name)
      return ((delegate* unmanaged[Stdcall]<nint, char*, int>)Slot(dialog, 15))(dialog, n);
  }

  /// <summary><c>IFileDialog::SetTitle</c> — slot 17.</summary>
  internal static int FileDialogSetTitle(nint dialog, string title) {
    fixed (char* t = title)
      return ((delegate* unmanaged[Stdcall]<nint, char*, int>)Slot(dialog, 17))(dialog, t);
  }

  /// <summary><c>IFileDialog::GetResult</c> — slot 20: the single confirmed item, to release.</summary>
  internal static int FileDialogGetResult(nint dialog, out nint item) {
    fixed (nint* i = &item)
      return ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(dialog, 20))(dialog, i);
  }

  /// <summary><c>IFileDialog::AddPlace</c> — slot 21.</summary>
  internal static int FileDialogAddPlace(nint dialog, nint item, int place)
      => ((delegate* unmanaged[Stdcall]<nint, nint, int, int>)Slot(dialog, 21))(dialog, item, place);

  /// <summary><c>IFileDialog::SetClientGuid</c> — slot 24.</summary>
  internal static int FileDialogSetClientGuid(nint dialog, in Guid guid) {
    fixed (Guid* g = &guid)
      return ((delegate* unmanaged[Stdcall]<nint, Guid*, int>)Slot(dialog, 24))(dialog, g);
  }

  /// <summary><c>IFileDialog::SetDefaultExtension</c> — slot 22 (no dot).</summary>
  internal static int FileDialogSetDefaultExtension(nint dialog, string extension) {
    fixed (char* e = extension)
      return ((delegate* unmanaged[Stdcall]<nint, char*, int>)Slot(dialog, 22))(dialog, e);
  }

  /// <summary><c>IFileOpenDialog::GetResults</c> — slot 27: every confirmed item as an <c>IShellItemArray</c>, to release.</summary>
  internal static int FileOpenDialogGetResults(nint dialog, out nint items) {
    fixed (nint* i = &items)
      return ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(dialog, 27))(dialog, i);
  }

  /// <summary><c>IShellItem::GetDisplayName</c> — slot 5: a <c>CoTaskMemAlloc</c>ed string.</summary>
  internal static int ShellItemGetDisplayName(nint item, uint sigdn, out char* name) {
    fixed (char** n = &name)
      return ((delegate* unmanaged[Stdcall]<nint, uint, char**, int>)Slot(item, 5))(item, sigdn, n);
  }

  /// <summary><c>IShellItemArray::GetCount</c> — slot 7.</summary>
  internal static int ShellItemArrayGetCount(nint items, out uint count) {
    fixed (uint* c = &count)
      return ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Slot(items, 7))(items, c);
  }

  /// <summary><c>IShellItemArray::GetItemAt</c> — slot 8: an item to release.</summary>
  internal static int ShellItemArrayGetItemAt(nint items, uint index, out nint item) {
    fixed (nint* i = &item)
      return ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Slot(items, 8))(items, index, i);
  }
}
