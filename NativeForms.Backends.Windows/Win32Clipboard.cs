using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 side of <see cref="ClipboardContent"/> (#764): every part becomes one <c>SetClipboardData</c> call inside a
/// single <c>OpenClipboard</c>/<c>EmptyClipboard</c>. Text is <c>CF_UNICODETEXT</c>, the image a 32-bit <c>CF_DIB</c>,
/// files a wide <c>DROPFILES</c> block under <c>CF_HDROP</c>, and every further format a global block of its bytes under
/// the id <see cref="DataFormats.GetFormat(string)"/> gives its name (a standard id or a registered one). The text formats
/// Windows Forms writes zero-terminated (rich text, HTML, CSV, OEM text) get their terminator, which reading strips again.
/// </summary>
internal static class Win32Clipboard {
  /// <summary>Standard formats whose data is a GDI handle, not a global block: never written or read as bytes.</summary>
  private static bool IsHandleFormat(int id) => id is 2 /* CF_BITMAP */ or 3 /* CF_METAFILEPICT */ or 9 /* CF_PALETTE */ or 14 /* CF_ENHMETAFILE */;

  /// <summary>The text formats written with a terminating zero byte.</summary>
  internal static bool IsTerminatedText(string format)
      => format.Equals(DataFormats.Rtf, StringComparison.OrdinalIgnoreCase)
         || format.Equals(DataFormats.Html, StringComparison.OrdinalIgnoreCase)
         || format.Equals(DataFormats.CommaSeparatedValue, StringComparison.OrdinalIgnoreCase)
         || format.Equals(DataFormats.OemText, StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// A <c>DROPFILES</c> block: the 20-byte header (<c>pFiles</c> = 20, no point, <c>fNC</c> = 0, <c>fWide</c> = 1), then
  /// the paths as zero-terminated UTF-16 and one more zero.
  /// </summary>
  internal static byte[] EncodeDropFiles(IReadOnlyList<string> paths) {
    const int header = 20;
    var characters = 1;
    foreach (var path in paths)
      characters += path.Length + 1;

    var block = new byte[header + (characters * sizeof(char))];
    BitConverter.TryWriteBytes(block.AsSpan(0, 4), header);
    BitConverter.TryWriteBytes(block.AsSpan(16, 4), 1);
    var text = MemoryMarshal.Cast<byte, char>(block.AsSpan(header));
    var at = 0;
    foreach (var path in paths) {
      path.AsSpan().CopyTo(text[at..]);
      at += path.Length + 1;
    }

    return block;
  }

  /// <summary>The bytes of a further format as written: text formats in UTF-8 with their terminator, the others as they are.</summary>
  internal static byte[] Prepare(string format, byte[] bytes) {
    if (!IsTerminatedText(format) || bytes is [.., 0])
      return bytes;

    var terminated = new byte[bytes.Length + 1];
    bytes.CopyTo(terminated, 0);
    return terminated;
  }

  /// <summary>The bytes of a further format as read: text formats up to their first zero, the others whole.</summary>
  internal static byte[] Trim(string format, ReadOnlySpan<byte> bytes) {
    if (IsTerminatedText(format) && bytes.IndexOf((byte)0) is >= 0 and var end)
      bytes = bytes[..end];
    return bytes.ToArray();
  }

  /// <summary>Places <paramref name="content"/>; <see langword="false"/> while another application holds the clipboard.</summary>
  internal static unsafe bool Set(ClipboardContent content) {
    // Formats are numbered before the clipboard opens: registering one may not run while it is held.
    var formats = new List<(uint Id, byte[] Bytes)>(content.Formats.Count + 1);
    foreach (var (name, bytes) in content.Formats)
      if (DataFormats.GetFormat(name).Id is > 0 and var id && !IsHandleFormat(id))
        formats.Add(((uint)id, Prepare(name, bytes)));
    if (content.Files is { Length: > 0 } files)
      formats.Add((NativeMethods.CF_HDROP, EncodeDropFiles(files)));

    var dib = content.Image is Win32Image image ? Win32Backend.AllocateDib(image) : 0;
    if (NativeMethods.OpenClipboard(0) == 0) {
      if (dib != 0)
        NativeMethods.GlobalFree(dib);
      return false;
    }

    try {
      NativeMethods.EmptyClipboard();
      if (content.Text is { } text) {
        var bytes = new byte[(text.Length + 1) * sizeof(char)];
        MemoryMarshal.AsBytes(text.AsSpan()).CopyTo(bytes);
        Place(NativeMethods.CF_UNICODETEXT, Global(bytes));
      }
      if (dib != 0)
        Place(RuntimeNative.CF_DIB, dib);
      foreach (var (id, bytes) in formats)
        Place(id, Global(bytes));
      return true;
    } finally {
      NativeMethods.CloseClipboard();
    }
  }

  /// <summary>The bytes the clipboard holds under <paramref name="format"/>, or <see langword="null"/>.</summary>
  internal static unsafe byte[]? Get(string format) {
    var id = DataFormats.GetFormat(format).Id;
    if (id <= 0 || IsHandleFormat(id) || NativeMethods.OpenClipboard(0) == 0)
      return null;

    try {
      var handle = NativeMethods.GetClipboardData((uint)id);
      var data = handle == 0 ? null : (byte*)NativeMethods.GlobalLock(handle);
      if (data == null)
        return null;
      try {
        var size = (int)Math.Min(NativeMethods.GlobalSize(handle), int.MaxValue);
        return Trim(format, new ReadOnlySpan<byte>(data, size));
      } finally {
        NativeMethods.GlobalUnlock(handle);
      }
    } finally {
      NativeMethods.CloseClipboard();
    }
  }

  /// <summary>The paths of the <c>CF_HDROP</c> the clipboard holds, or <see langword="null"/>.</summary>
  internal static string[]? GetFiles() {
    if (NativeMethods.OpenClipboard(0) == 0)
      return null;
    try {
      var handle = NativeMethods.GetClipboardData(NativeMethods.CF_HDROP);
      return handle == 0 ? null : Win32DroppedData.ReadDropFiles(handle);
    } finally {
      NativeMethods.CloseClipboard();
    }
  }

  /// <summary>A movable global block holding <paramref name="bytes"/>, or 0.</summary>
  private static unsafe nint Global(ReadOnlySpan<byte> bytes) {
    var handle = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)Math.Max(bytes.Length, 1));
    if (handle == 0)
      return 0;
    var target = (byte*)NativeMethods.GlobalLock(handle);
    if (target == null) {
      NativeMethods.GlobalFree(handle);
      return 0;
    }

    bytes.CopyTo(new Span<byte>(target, bytes.Length));
    NativeMethods.GlobalUnlock(handle);
    return handle;
  }

  /// <summary>Hands <paramref name="handle"/> to the clipboard, which owns it once accepted; frees it otherwise.</summary>
  private static void Place(uint format, nint handle) {
    if (handle != 0 && NativeMethods.SetClipboardData(format, handle) == 0)
      NativeMethods.GlobalFree(handle);
  }
}
