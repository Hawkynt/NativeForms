using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The drag image of a drag handed to the shell (#764): what Windows Forms' <c>DragDropHelper.SetDragImage</c> does
/// (MIT, converted). The source's image becomes a 32-bit DIB section, which <c>IDragSourceHelper2::InitializeFromBitmap</c>
/// takes into the data object with the pointer at the cursor offset — the shell premultiplies it, so the pixels go in
/// straight. <c>SetFlags(DSH_ALLOWDROPDESCRIPTIONTEXT)</c> keeps a target's drop description showing, and the shell's
/// <c>InShellDragLoop</c>, <c>IsShowingText</c> and <c>UsingDefaultDragImage</c> flags go onto the data object.
/// </summary>
internal static unsafe class Win32DragImage {
  private static readonly Guid IID_IDragSourceHelper2 = new("83e07d0d-0c5f-4163-bf1a-60b274051e40");

  /// <summary><c>DSH_ALLOWDROPDESCRIPTIONTEXT</c>.</summary>
  private const uint AllowDropDescriptionText = 1;

  /// <summary><c>COLOR_WINDOW</c>, the colour key Windows Forms passes.</summary>
  private const int ColorWindow = 5;

  /// <summary><c>SHDRAGIMAGE</c>.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct SHDRAGIMAGE {
    public NativeMethods.SIZE sizeDragImage;
    public NativeMethods.POINT ptOffset;
    public nint hbmpDragImage;
    public uint crColorKey;
  }

  /// <summary>Sets <paramref name="image"/> as the drag image of <paramref name="dataObject"/>; nothing where the shell or the image cannot.</summary>
  internal static void Apply(nint dataObject, DragImage image) {
    if (dataObject == 0 || image.Image is not Win32Image { Width: > 0, Height: > 0 } source)
      return;

    var helper = Win32DropDescription.CreateHelper(IID_IDragSourceHelper2);
    if (helper == 0)
      return;

    try {
      Win32DropDescription.SetFlag(dataObject, "InShellDragLoop", true);
      var bitmap = CreateBitmap(source);
      if (bitmap == 0)
        return;

      var drag = new SHDRAGIMAGE {
        sizeDragImage = new() { cx = source.Width, cy = source.Height },
        ptOffset = new() { x = image.CursorOffset.X, y = image.CursorOffset.Y },
        hbmpDragImage = bitmap,
        crColorKey = NativeMethods.GetSysColor(ColorWindow),
      };

      // IDragSourceHelper2: SetFlags is slot 5, InitializeFromBitmap slot 3; the helper owns the bitmap once it took it.
      ((delegate* unmanaged[Stdcall]<nint, uint, int>)Win32DropDescription.Slot(helper, 5))(helper, AllowDropDescriptionText);
      if (((delegate* unmanaged[Stdcall]<nint, SHDRAGIMAGE*, nint, int>)Win32DropDescription.Slot(helper, 3))(helper, &drag, dataObject) < 0) {
        NativeMethods.DeleteObject(bitmap);
        return;
      }

      Win32DropDescription.SetFlag(dataObject, "IsShowingText", true);
      Win32DropDescription.SetFlag(dataObject, "UsingDefaultDragImage", image.UseDefault);
    } finally {
      NativeMethods.Release(helper);
    }
  }

  /// <summary>A top-down 32-bit DIB section of <paramref name="source"/>'s straight-alpha pixels, or 0.</summary>
  private static nint CreateBitmap(Win32Image source) {
    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = (uint)sizeof(NativeMethods.BITMAPINFOHEADER),
        biWidth = source.Width,
        biHeight = -source.Height,
        biPlanes = 1,
        biBitCount = 32,
        biCompression = NativeMethods.BI_RGB,
      },
    };
    var bitmap = NativeMethods.CreateDIBSection(0, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
    if (bitmap == 0 || bits == 0)
      return bitmap;

    // Straight-alpha ARGB words are the BGRA bytes of a 32-bit DIB on a little-endian machine.
    MemoryMarshal.Cast<int, uint>(source.ToArgb()).CopyTo(new Span<uint>((void*)bits, source.Width * source.Height));
    return bitmap;
  }
}
