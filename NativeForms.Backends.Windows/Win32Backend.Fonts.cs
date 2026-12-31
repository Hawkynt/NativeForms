using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

public sealed unsafe partial class Win32Backend {
  private const uint TrueTypeFont = 4; // TRUETYPE_FONTTYPE
  private const byte DefaultCharSet = 1; // DEFAULT_CHARSET

  /// <inheritdoc/>
  /// <remarks>GDI's outline families, OpenType ones with PostScript outlines and those written sideways (<c>@</c>) left out, as in GDI+.</remarks>
  public IReadOnlyList<string> GetFontFamilies() {
    var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    var hdc = NativeMethods.GetDC(0);
    if (hdc == 0)
      return [];

    var handle = GCHandle.Alloc(names);
    try {
      // Every character set: a family comes once for each it has.
      var all = new NativeMethods.LOGFONTW { lfCharSet = DefaultCharSet };
      EnumFontFamiliesExW(hdc, &all, (delegate* unmanaged[Stdcall]<NativeMethods.LOGFONTW*, void*, uint, nint, int>)OnFontFamilyPointer, GCHandle.ToIntPtr(handle), 0);
    } finally {
      handle.Free();
      NativeMethods.ReleaseDC(0, hdc);
    }

    return [.. names];
  }

  /// <inheritdoc/>
  /// <remarks>GDI keeps a copy that ends with the process and lists its faces to nobody (<c>AddFontMemResourceEx</c>).</remarks>
  public bool AddFont(byte[] file, string? path) => file.Length > 0 && AddFontMemResourceEx(file, (uint)file.Length, 0, out var faces) != 0 && faces > 0;

  /// <summary>Collects a family. The face name lies behind the five numbers and eight bytes a LOGFONTW starts with.</summary>
  [UnmanagedCallersOnly]
  private static int OnFontFamily(NativeMethods.LOGFONTW* font, void* metrics, uint type, nint state) {
    var name = MemoryMarshal.CreateReadOnlySpanFromNullTerminated((char*)((byte*)font + 28));
    if ((type & TrueTypeFont) != 0 && name.Length > 0 && name[0] != '@' && GCHandle.FromIntPtr(state).Target is SortedSet<string> names)
      names.Add(name.ToString());
    return 1;
  }

  [LibraryImport("gdi32.dll")]
  private static partial int EnumFontFamiliesExW(nint hdc, NativeMethods.LOGFONTW* logfont, delegate* unmanaged[Stdcall]<NativeMethods.LOGFONTW*, void*, uint, nint, int> callback, nint state, uint flags);

  [LibraryImport("gdi32.dll")]
  private static partial nint AddFontMemResourceEx(byte[] file, uint size, nint reserved, out uint faces);
}
