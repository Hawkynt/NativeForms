using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

public sealed partial class Win32Backend {
  /// <inheritdoc/>
  /// <remarks><c>LoadIconW</c> with the <c>IDI_*</c> resource the icon names, as <c>System.Drawing.SystemIcons</c> loads it.</remarks>
  public IImage? GetSystemIcon(SystemIcon icon, int size) {
    var id = icon switch {
      SystemIcon.Application => NativeMethods.IDI_APPLICATION,
      SystemIcon.Error => NativeMethods.IDI_HAND,
      SystemIcon.Question => NativeMethods.IDI_QUESTION,
      SystemIcon.Warning => NativeMethods.IDI_EXCLAMATION,
      SystemIcon.Information => NativeMethods.IDI_ASTERISK,
      SystemIcon.WinLogo => NativeMethods.IDI_WINLOGO,
      SystemIcon.Shield => NativeMethods.IDI_SHIELD,
      _ => 0,
    };
    // A shared icon from LoadIcon is owned by the system and is not destroyed.
    var handle = id == 0 ? 0 : NativeMethods.LoadIconW(0, id);
    return handle == 0 ? null : IconImage(handle, size);
  }

  /// <inheritdoc/>
  /// <remarks><c>ExtractAssociatedIconW</c>, as <c>System.Drawing.Icon.ExtractAssociatedIcon</c> calls it: the path copied
  /// into a buffer of at least <c>MAX_PATH</c> characters, which the call may write back into.</remarks>
  public unsafe IImage? GetFileIcon(string path, int size) {
    var buffer = new char[Math.Max(NativeMethods.MAX_PATH, path.Length + 1)];
    path.CopyTo(0, buffer, 0, path.Length);
    ushort index = 0;
    nint icon;
    fixed (char* text = buffer)
      icon = NativeMethods.ExtractAssociatedIconW(0, text, &index);
    if (icon == 0)
      return null;
    try {
      return IconImage(icon, size);
    } finally {
      NativeMethods.DestroyIcon(icon);
    }
  }

  /// <summary>
  /// The pixels of the icon <paramref name="icon"/> at <paramref name="size"/> pixels square: drawn with <c>DrawIconEx</c>
  /// once over black and once over white, so an alpha icon and a masked one both come back with their transparency.
  /// </summary>
  internal static IImage IconImage(nint icon, int size) {
    var onBlack = new int[size * size];
    var onWhite = new int[size * size];
    Draw(icon, size, Color.Black, onBlack);
    Draw(icon, size, Color.White, onWhite);
    var argb = new int[size * size];
    for (var i = 0; i < argb.Length; ++i)
      argb[i] = Drawing.SystemIcons.Matte(onBlack[i], onWhite[i]);
    return new Win32Image(size, size, argb);

    static void Draw(nint icon, int size, Color background, Span<int> pixels) {
      using var surface = new Win32BitmapSurface(size, size, background);
      NativeMethods.DrawIconEx(surface.Hdc, 0, 0, icon, size, size, 0, 0, NativeMethods.DI_NORMAL);
      surface.CopyPixels(pixels);
    }
  }
}
