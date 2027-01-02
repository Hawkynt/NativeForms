using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

/// <summary>
/// The capture both corpus hosts share (#477), so the original WinForms form and its conversion are
/// photographed the same way: the client area of the window, through PrintWindow with
/// PW_RENDERFULLCONTENT, or the window's DC when that gives a blank picture. A test tool that never ships;
/// .NET Framework 4.8 has no LibraryImport, so the toolkit's interop rules do not reach it.
/// </summary>
internal static class Capture {
  private static readonly List<string> _notes = new List<string>();

  /// <summary>What happened on the way to the screen: dismissed message boxes, exceptions the form survived.</summary>
  public static IReadOnlyList<string> Notes {
    get {
      lock (_notes)
        return _notes.ToArray();
    }
  }

  public static void Note(string note) {
    lock (_notes)
      _notes.Add(note);
  }

  public static int CurrentThread => GetCurrentThreadId();

  /// <summary>
  /// Closes every dialog (<c>#32770</c>: a message box, a common dialog) the thread shows, four times a
  /// second from a background timer, so a form that reports a database it cannot reach still opens.
  /// </summary>
  public static Timer DismissDialogs(int thread) => new Timer(_ => Dismiss(thread), null, 250, 250);

  /// <summary>The largest visible top-level window of the thread that is no dialog: the form.</summary>
  public static IntPtr MainWindow(int thread) {
    var best = IntPtr.Zero;
    long area = 0;
    EnumThreadWindows(thread, (window, _) => {
      if (IsWindowVisible(window) && ClassName(window) != "#32770" && GetWindowRect(window, out var r)) {
        var size = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
        if (size > area) {
          area = size;
          best = window;
        }
      }

      return true;
    }, IntPtr.Zero);
    return best;
  }

  /// <summary>The window's client area as row-major opaque 0xAARRGGBB pixels.</summary>
  public static int[] Client(IntPtr window, out int width, out int height) {
    if (!GetWindowRect(window, out var outer) || !GetClientRect(window, out var client))
      throw new InvalidOperationException("the window has no rectangle");

    var origin = new POINT();
    ClientToScreen(window, ref origin);
    var outerWidth = outer.Right - outer.Left;
    var outerHeight = outer.Bottom - outer.Top;
    width = client.Right - client.Left;
    height = client.Bottom - client.Top;
    if (width <= 0 || height <= 0 || outerWidth <= 0 || outerHeight <= 0)
      throw new InvalidOperationException("the window has no client area");

    var whole = new int[outerWidth * outerHeight];
    var screen = GetDC(IntPtr.Zero);
    var memory = CreateCompatibleDC(screen);
    var info = new BITMAPINFO { biSize = Marshal.SizeOf(typeof(BITMAPINFO)), biWidth = outerWidth, biHeight = -outerHeight, biPlanes = 1, biBitCount = 32 };
    var bitmap = CreateDIBSection(screen, ref info, 0, out var bits, IntPtr.Zero, 0);
    var previous = SelectObject(memory, bitmap);
    try {
      var printed = PrintWindow(window, memory, PW_RENDERFULLCONTENT);
      Marshal.Copy(bits, whole, 0, whole.Length);
      if (!printed || IsBlank(whole)) {
        var dc = GetWindowDC(window);
        BitBlt(memory, 0, 0, outerWidth, outerHeight, dc, 0, 0, SRCCOPY);
        ReleaseDC(window, dc);
        Marshal.Copy(bits, whole, 0, whole.Length);
        Note("captured through the window DC: PrintWindow gave nothing");
      }
    } finally {
      SelectObject(memory, previous);
      DeleteObject(bitmap);
      DeleteDC(memory);
      ReleaseDC(IntPtr.Zero, screen);
    }

    var left = origin.X - outer.Left;
    var top = origin.Y - outer.Top;
    var pixels = new int[width * height];
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x) {
        var sx = left + x;
        var sy = top + y;
        pixels[y * width + x] = unchecked((int)0xFF000000) | (sx < outerWidth && sy < outerHeight ? whole[sy * outerWidth + sx] : 0);
      }

    return pixels;
  }

  /// <summary>
  /// Writes 8-bit RGB PNG (ISO/IEC 15948): filter None per row, zlib (RFC 1950) around a raw deflate
  /// stream, CRC-32 per chunk.
  /// </summary>
  public static void WritePng(string path, int width, int height, int[] argb) {
    var raw = new byte[height * (1 + width * 3)];
    var k = 0;
    for (var y = 0; y < height; ++y) {
      raw[k++] = 0;
      for (var x = 0; x < width; ++x) {
        var p = argb[y * width + x];
        raw[k++] = (byte)(p >> 16);
        raw[k++] = (byte)(p >> 8);
        raw[k++] = (byte)p;
      }
    }

    byte[] compressed;
    using (var stream = new MemoryStream()) {
      stream.WriteByte(0x78);
      stream.WriteByte(0x9C);
      using (var deflate = new DeflateStream(stream, CompressionLevel.Optimal, leaveOpen: true))
        deflate.Write(raw, 0, raw.Length);
      uint a = 1, b = 0;
      foreach (var value in raw) {
        a = (a + value) % 65521;
        b = (b + a) % 65521;
      }

      var adler = (b << 16) | a;
      stream.WriteByte((byte)(adler >> 24));
      stream.WriteByte((byte)(adler >> 16));
      stream.WriteByte((byte)(adler >> 8));
      stream.WriteByte((byte)adler);
      compressed = stream.ToArray();
    }

    using (var file = File.Create(path)) {
      file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
      var header = new byte[13];
      BigEndian(header, 0, (uint)width);
      BigEndian(header, 4, (uint)height);
      header[8] = 8;
      header[9] = 2;
      Chunk(file, "IHDR", header);
      Chunk(file, "IDAT", compressed);
      Chunk(file, "IEND", new byte[0]);
    }
  }

  /// <summary>An exception's type and first line, unwrapped from reflection's wrapper.</summary>
  public static string Describe(Exception e) {
    while (e is System.Reflection.TargetInvocationException && e.InnerException != null)
      e = e.InnerException;
    return e.GetType().Name + ": " + e.Message.Split('\n')[0].Trim();
  }

  private static void Chunk(Stream file, string type, byte[] data) {
    var length = new byte[4];
    BigEndian(length, 0, (uint)data.Length);
    file.Write(length, 0, 4);
    var body = new byte[4 + data.Length];
    Encoding.ASCII.GetBytes(type, 0, 4, body, 0);
    Array.Copy(data, 0, body, 4, data.Length);
    file.Write(body, 0, body.Length);
    var crc = new byte[4];
    BigEndian(crc, 0, Crc32(body));
    file.Write(crc, 0, 4);
  }

  private static uint Crc32(byte[] data) {
    var crc = 0xFFFFFFFFu;
    foreach (var value in data) {
      crc ^= value;
      for (var bit = 0; bit < 8; ++bit)
        crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
    }

    return ~crc;
  }

  private static void BigEndian(byte[] target, int at, uint value) {
    target[at] = (byte)(value >> 24);
    target[at + 1] = (byte)(value >> 16);
    target[at + 2] = (byte)(value >> 8);
    target[at + 3] = (byte)value;
  }

  private static bool IsBlank(int[] pixels) {
    for (var i = 1; i < pixels.Length; i += 7)
      if ((pixels[i] & 0xFFFFFF) != (pixels[0] & 0xFFFFFF))
        return false;

    return true;
  }

  private static void Dismiss(int thread) {
    EnumThreadWindows(thread, (window, _) => {
      if (ClassName(window) == "#32770" && IsWindowVisible(window)) {
        var title = new StringBuilder(256);
        GetWindowText(window, title, title.Capacity);
        var text = new StringBuilder(512);
        var label = GetDlgItem(window, 0xFFFF);
        if (label != IntPtr.Zero)
          GetWindowText(label, text, text.Capacity);
        Note("dismissed the dialog \"" + title + "\": " + text.ToString().Replace("\r", " ").Replace("\n", " ").Trim());
        PostMessage(window, WM_COMMAND, new IntPtr(IDCANCEL), IntPtr.Zero);
        PostMessage(window, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
      }

      return true;
    }, IntPtr.Zero);
  }

  private static string ClassName(IntPtr window) {
    var name = new StringBuilder(64);
    GetClassName(window, name, name.Capacity);
    return name.ToString();
  }

  private const uint PW_RENDERFULLCONTENT = 2;
  private const uint SRCCOPY = 0x00CC0020;
  private const int WM_CLOSE = 0x0010;
  private const int WM_COMMAND = 0x0111;
  private const int IDCANCEL = 2;

  private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

  [StructLayout(LayoutKind.Sequential)]
  private struct RECT {
    public int Left, Top, Right, Bottom;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct POINT {
    public int X, Y;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct BITMAPINFO {
    public int biSize, biWidth, biHeight;
    public short biPlanes, biBitCount;
    public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    public int bmiColors;
  }

  [DllImport("kernel32.dll")]
  private static extern int GetCurrentThreadId();

  [DllImport("user32.dll")]
  private static extern bool EnumThreadWindows(int thread, EnumWindowsProc callback, IntPtr parameter);

  [DllImport("user32.dll", CharSet = CharSet.Unicode)]
  private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

  [DllImport("user32.dll", CharSet = CharSet.Unicode)]
  private static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);

  [DllImport("user32.dll")]
  private static extern IntPtr GetDlgItem(IntPtr dialog, int id);

  [DllImport("user32.dll")]
  private static extern bool IsWindowVisible(IntPtr window);

  [DllImport("user32.dll")]
  private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

  [DllImport("user32.dll")]
  private static extern bool GetWindowRect(IntPtr window, out RECT rect);

  [DllImport("user32.dll")]
  private static extern bool GetClientRect(IntPtr window, out RECT rect);

  [DllImport("user32.dll")]
  private static extern bool ClientToScreen(IntPtr window, ref POINT point);

  [DllImport("user32.dll")]
  private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);

  [DllImport("user32.dll")]
  private static extern IntPtr GetDC(IntPtr window);

  [DllImport("user32.dll")]
  private static extern IntPtr GetWindowDC(IntPtr window);

  [DllImport("user32.dll")]
  private static extern int ReleaseDC(IntPtr window, IntPtr dc);

  [DllImport("gdi32.dll")]
  private static extern IntPtr CreateCompatibleDC(IntPtr dc);

  [DllImport("gdi32.dll")]
  private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO info, uint usage, out IntPtr bits, IntPtr section, uint offset);

  [DllImport("gdi32.dll")]
  private static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);

  [DllImport("gdi32.dll")]
  private static extern bool DeleteObject(IntPtr handle);

  [DllImport("gdi32.dll")]
  private static extern bool DeleteDC(IntPtr dc);

  [DllImport("gdi32.dll")]
  private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, uint rop);
}
