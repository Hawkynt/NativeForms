using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

// The runtime API seams (#471): DoEvents and Idle on the message loop, the message box's default button and
// options, monitors, system metrics, the keyboard and mouse state, clipboard images and SendInput.
public sealed partial class Win32Backend {
  /// <summary>The <see cref="Application.Idle"/> callback the loop raises before it waits, or <see langword="null"/>.</summary>
  private static Action? _idle;

  /// <inheritdoc/>
  /// <remarks>
  /// <c>PeekMessageW(PM_REMOVE)</c> until the queue is empty, with the main loop's message filters and its cue,
  /// mnemonic and help routing. A <c>WM_QUIT</c> found on the way is posted again, so the outer loop still ends.
  /// </remarks>
  public void DoEvents() {
    while (RuntimeNative.PeekMessageW(out var msg, 0, 0, 0, RuntimeNative.PM_REMOVE)) {
      if (msg.message == RuntimeNative.WM_QUIT) {
        NativeMethods.PostQuitMessage((int)msg.wParam);
        return;
      }

      if (WindowPeer.PreDispatch(in msg))
        continue;
      NativeMethods.TranslateMessage(in msg);
      NativeMethods.DispatchMessageW(in msg);
    }
  }

  /// <inheritdoc/>
  /// <remarks>The loop in <see cref="Run"/> calls it whenever the queue is empty, right before <c>GetMessageW</c> blocks: WinForms' own rule.</remarks>
  public bool SetIdleHandler(Action? handler) {
    _idle = handler;
    return true;
  }

  /// <summary>Raises the idle callback when one is set and nothing is waiting in the queue.</summary>
  private static void RaiseIdleIfEmpty() {
    if (_idle is { } idle && !RuntimeNative.PeekMessageW(out _, 0, 0, 0, RuntimeNative.PM_NOREMOVE))
      idle();
  }

  /// <inheritdoc/>
  /// <remarks>The <c>MB_DEFBUTTON*</c> and option flags share the WinForms values, so they are or-ed into <c>MessageBoxW</c>'s type.</remarks>
  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options, IWindowPeer? owner) {
    // The desktop options forbid an owner window.
    var desktop = (options & (MessageBoxOptions.DefaultDesktopOnly | MessageBoxOptions.ServiceNotification)) != 0;
    var ownerHandle = desktop ? 0 : (owner as Win32ControlPeer)?.Handle ?? _dialogWindow;
    var pressed = NativeMethods.MessageBoxW(ownerHandle, text, caption, (uint)buttons | (uint)icon | (uint)defaultButton | (uint)options);
    return pressed <= 0 ? DialogResult.None : (DialogResult)pressed;
  }

  [ThreadStatic]
  private static List<ScreenInfo>? _enumerated;

  /// <inheritdoc/>
  /// <remarks><c>EnumDisplayMonitors</c> and <c>GetMonitorInfoW</c>: each monitor's rectangle, work area, primary flag and device name.</remarks>
  public unsafe IReadOnlyList<ScreenInfo>? GetScreens() {
    var screens = _enumerated = [];
    try {
      if (!RuntimeNative.EnumDisplayMonitors(0, 0, (delegate* unmanaged[Stdcall]<nint, nint, NativeMethods.RECT*, nint, int>)OnMonitorPointer, 0) || screens.Count == 0)
        return null;
      return screens;
    } finally {
      _enumerated = null;
    }
  }

  [UnmanagedCallersOnly]
  private static unsafe int OnMonitor(nint monitor, nint dc, NativeMethods.RECT* clip, nint data) {
    var info = new RuntimeNative.MONITORINFOEXW { cbSize = (uint)sizeof(RuntimeNative.MONITORINFOEXW) };
    if (RuntimeNative.GetMonitorInfoW(monitor, ref info) && _enumerated is { } screens) {
      var name = new string((char*)info.szDevice);
      screens.Add(new(Rect(info.rcMonitor), Rect(info.rcWork), (info.dwFlags & RuntimeNative.MONITORINFOF_PRIMARY) != 0, name));
    }

    return 1;
  }

  private static Rectangle Rect(NativeMethods.RECT r) => Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);

  /// <inheritdoc/>
  /// <remarks><c>GetSystemMetrics</c> for the lengths, <c>SystemParametersInfoW</c> and the timing calls for the settings.</remarks>
  public int? GetSystemMetric(SystemMetric metric) => metric switch {
    SystemMetric.MouseButtonsSwapped => NativeMethods.GetSystemMetrics(23),
    SystemMetric.MouseButtons => NativeMethods.GetSystemMetrics(43),
    SystemMetric.MouseWheelScrollLines => Parameter(0x68),
    SystemMetric.DoubleClickTime => (int)RuntimeNative.GetDoubleClickTime(),
    SystemMetric.DoubleClickWidth => NativeMethods.GetSystemMetrics(36),
    SystemMetric.DoubleClickHeight => NativeMethods.GetSystemMetrics(37),
    SystemMetric.DragWidth => NativeMethods.GetSystemMetrics(68),
    SystemMetric.DragHeight => NativeMethods.GetSystemMetrics(69),
    SystemMetric.MouseHoverTime => Parameter(0x66),
    SystemMetric.MouseHoverWidth => Parameter(0x62),
    SystemMetric.MouseHoverHeight => Parameter(0x64),
    SystemMetric.MenuShowDelay => Parameter(0x6A),
    SystemMetric.CaretBlinkTime => (int)RuntimeNative.GetCaretBlinkTime(),
    SystemMetric.KeyboardDelay => Parameter(0x16),
    SystemMetric.KeyboardSpeed => Parameter(0x0A),
    SystemMetric.BorderWidth => NativeMethods.GetSystemMetrics(5),
    SystemMetric.BorderHeight => NativeMethods.GetSystemMetrics(6),
    SystemMetric.Border3DWidth => NativeMethods.GetSystemMetrics(45),
    SystemMetric.Border3DHeight => NativeMethods.GetSystemMetrics(46),
    SystemMetric.FixedFrameBorderWidth => NativeMethods.GetSystemMetrics(7),
    SystemMetric.FixedFrameBorderHeight => NativeMethods.GetSystemMetrics(8),
    SystemMetric.FrameBorderWidth => NativeMethods.GetSystemMetrics(32),
    SystemMetric.FrameBorderHeight => NativeMethods.GetSystemMetrics(33),
    SystemMetric.CaptionHeight => NativeMethods.GetSystemMetrics(4),
    SystemMetric.ToolWindowCaptionHeight => NativeMethods.GetSystemMetrics(51),
    SystemMetric.MenuHeight => NativeMethods.GetSystemMetrics(15),
    SystemMetric.VerticalScrollBarWidth => NativeMethods.GetSystemMetrics(2),
    SystemMetric.HorizontalScrollBarHeight => NativeMethods.GetSystemMetrics(3),
    SystemMetric.VerticalScrollBarArrowHeight => NativeMethods.GetSystemMetrics(20),
    SystemMetric.HorizontalScrollBarArrowWidth => NativeMethods.GetSystemMetrics(21),
    SystemMetric.IconWidth => NativeMethods.GetSystemMetrics(11),
    SystemMetric.IconHeight => NativeMethods.GetSystemMetrics(12),
    SystemMetric.SmallIconWidth => NativeMethods.GetSystemMetrics(49),
    SystemMetric.SmallIconHeight => NativeMethods.GetSystemMetrics(50),
    SystemMetric.CursorWidth => NativeMethods.GetSystemMetrics(13),
    SystemMetric.CursorHeight => NativeMethods.GetSystemMetrics(14),
    _ => Setting(metric),
  };

  private static int? Parameter(uint action) => RuntimeNative.SystemParametersInfoW(action, 0, out var value, 0) ? value : null;

  /// <inheritdoc/>
  /// <remarks><c>GetKeyboardLayout</c> of the calling thread, or <c>SPI_GETDEFAULTINPUTLANG</c> for the default (#578).</remarks>
  public unsafe InputLanguage? GetInputLanguage(bool systemDefault) {
    nint hkl = 0;
    if (systemDefault)
      return RuntimeNative.SystemParametersInfoW(RuntimeNative.SPI_GETDEFAULTINPUTLANG, 0, &hkl, 0) && hkl != 0 ? Win32InputLanguage.FromHkl(hkl) : null;
    hkl = RuntimeNative.GetKeyboardLayout(0);
    return hkl == 0 ? null : Win32InputLanguage.FromHkl(hkl);
  }

  /// <inheritdoc/>
  /// <remarks><c>GetKeyboardLayoutList</c>, in the system's order.</remarks>
  public unsafe IReadOnlyList<InputLanguage>? GetInputLanguages() {
    var count = RuntimeNative.GetKeyboardLayoutList(0, null);
    if (count <= 0)
      return null;
    var layouts = new nint[count];
    fixed (nint* list = layouts)
      count = RuntimeNative.GetKeyboardLayoutList(count, list);
    var languages = new InputLanguage[Math.Max(0, count)];
    for (var i = 0; i < languages.Length; ++i)
      languages[i] = Win32InputLanguage.FromHkl(layouts[i]);
    return languages;
  }

  /// <inheritdoc/>
  /// <remarks><c>ActivateKeyboardLayout</c> of the language's <c>HKL</c>; one without a handle is not a Win32 layout and is ignored.</remarks>
  public void SetInputLanguage(InputLanguage language) {
    if (language.Handle != 0)
      RuntimeNative.ActivateKeyboardLayout(language.Handle, 0);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  /// <remarks>The toggle bit (bit 0) of <c>GetKeyState</c>, as WinForms reads it.</remarks>
  public bool IsKeyLocked(Keys key) => (NativeMethods.GetKeyState((int)key) & 1) != 0;

  /// <inheritdoc/>
  public Keys GetModifierKeys()
      => (NativeMethods.GetKeyState(0x10) < 0 ? Keys.Shift : Keys.None)
         | (NativeMethods.GetKeyState(0x11) < 0 ? Keys.Control : Keys.None)
         | (NativeMethods.GetKeyState(0x12) < 0 ? Keys.Alt : Keys.None);

  /// <inheritdoc/>
  /// <remarks><c>GetKeyState</c> of the button keys, which reports the logical buttons (a swapped mouse already swapped), as WinForms reads them.</remarks>
  public MouseButtons GetMouseButtons()
      => (NativeMethods.GetKeyState(0x01) < 0 ? MouseButtons.Left : MouseButtons.None)
         | (NativeMethods.GetKeyState(0x02) < 0 ? MouseButtons.Right : MouseButtons.None)
         | (NativeMethods.GetKeyState(0x04) < 0 ? MouseButtons.Middle : MouseButtons.None)
         | (NativeMethods.GetKeyState(0x05) < 0 ? MouseButtons.XButton1 : MouseButtons.None)
         | (NativeMethods.GetKeyState(0x06) < 0 ? MouseButtons.XButton2 : MouseButtons.None);

  /// <inheritdoc/>
  public int RegisterClipboardFormat(string format) => (int)NativeMethods.RegisterClipboardFormatW(format);

  /// <inheritdoc/>
  public unsafe string? GetClipboardFormatName(int id) {
    // An atom name, so at most 255 characters and the terminator.
    var buffer = stackalloc char[256];
    var length = NativeMethods.GetClipboardFormatNameW((uint)id, buffer, 256);
    return length > 0 ? new string(buffer, 0, length) : null;
  }

  /// <inheritdoc/>
  public void ClearClipboard() {
    if (NativeMethods.OpenClipboard(0) == 0)
      return;
    try {
      NativeMethods.EmptyClipboard();
    } finally {
      NativeMethods.CloseClipboard();
    }
  }

  /// <inheritdoc/>
  /// <remarks>A 32-bit <c>CF_DIB</c> (bottom-up, straight alpha in the fourth byte), which every Windows application reads.</remarks>
  public bool SetClipboardImage(IImage image) {
    if (image is not Win32Image source)
      return false;
    var handle = AllocateDib(source);
    if (handle == 0)
      return false;

    if (NativeMethods.OpenClipboard(0) == 0) {
      NativeMethods.GlobalFree(handle);
      return false;
    }
    try {
      NativeMethods.EmptyClipboard();
      if (NativeMethods.SetClipboardData(RuntimeNative.CF_DIB, handle) != 0)
        return true;
      NativeMethods.GlobalFree(handle);
      return false;
    } finally {
      NativeMethods.CloseClipboard();
    }
  }

  /// <summary>A movable global block holding <paramref name="source"/> as a 32-bit bottom-up <c>CF_DIB</c>, or 0.</summary>
  internal static unsafe nint AllocateDib(Win32Image source) {
    if (source.Width <= 0 || source.Height <= 0)
      return 0;

    var (width, height) = (source.Width, source.Height);
    var argb = source.ToArgb();
    var header = sizeof(NativeMethods.BITMAPINFOHEADER);
    var size = header + (width * height * 4);
    var handle = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)size);
    if (handle == 0)
      return 0;

    var target = (byte*)NativeMethods.GlobalLock(handle);
    if (target == null) {
      NativeMethods.GlobalFree(handle);
      return 0;
    }

    *(NativeMethods.BITMAPINFOHEADER*)target = new() {
      biSize = (uint)header, biWidth = width, biHeight = height, biPlanes = 1, biBitCount = 32,
      biCompression = NativeMethods.BI_RGB, biSizeImage = (uint)(width * height * 4),
    };
    var pixels = new Span<int>(target + header, width * height);
    for (var y = 0; y < height; ++y)
      argb.AsSpan(y * width, width).CopyTo(pixels.Slice((height - 1 - y) * width, width));
    NativeMethods.GlobalUnlock(handle);
    return handle;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// One <c>OpenClipboard</c> for every part (see <see cref="Win32Clipboard"/>); <see langword="false"/> while another
  /// application holds the clipboard, so the caller retries.
  /// </remarks>
  public bool? SetClipboardContent(ClipboardContent content) => Win32Clipboard.Set(content);

  /// <inheritdoc/>
  public byte[]? GetClipboardFormat(string format) => Win32Clipboard.Get(format);

  /// <inheritdoc/>
  public string[]? GetClipboardFiles() => Win32Clipboard.GetFiles();

  /// <inheritdoc/>
  /// <remarks>Reads <c>CF_DIB</c> (Windows synthesizes it from a <c>CF_BITMAP</c>): 24- and 32-bit, bottom-up or top-down, plain or bit-field masks.</remarks>
  public unsafe IImage? GetClipboardImage() {
    if (NativeMethods.OpenClipboard(0) == 0)
      return null;
    try {
      var handle = NativeMethods.GetClipboardData(RuntimeNative.CF_DIB);
      var data = handle == 0 ? null : (byte*)NativeMethods.GlobalLock(handle);
      if (data == null)
        return null;
      try {
        var info = *(NativeMethods.BITMAPINFOHEADER*)data;
        if (info.biWidth <= 0 || info.biHeight == 0 || info.biBitCount is not (24 or 32) || info.biCompression is not (0 or 3))
          return null;

        var (width, height, topDown) = (info.biWidth, Math.Abs(info.biHeight), info.biHeight < 0);
        var offset = (int)info.biSize + (info.biCompression == 3 && info.biSize == 40 ? 12 : 0);
        var stride = ((width * info.biBitCount) + 31) / 32 * 4;
        var opaque = info.biBitCount == 24;
        var argb = new int[width * height];
        var anyAlpha = false;
        for (var y = 0; y < height; ++y) {
          var row = data + offset + ((topDown ? y : height - 1 - y) * stride);
          for (var x = 0; x < width; ++x) {
            var p = row + (x * (info.biBitCount / 8));
            var a = opaque ? 0xFF : p[3];
            anyAlpha |= a != 0;
            argb[(y * width) + x] = (a << 24) | (p[2] << 16) | (p[1] << 8) | p[0];
          }
        }

        // Most 32-bit DIBs leave the fourth byte zero: an image with no alpha anywhere is opaque.
        if (!opaque && !anyAlpha)
          for (var i = 0; i < argb.Length; ++i)
            argb[i] |= unchecked((int)0xFF000000);
        return new Win32Image(width, height, argb);
      } finally {
        NativeMethods.GlobalUnlock(handle);
      }
    } finally {
      NativeMethods.CloseClipboard();
    }
  }

  /// <inheritdoc/>
  /// <remarks><c>SendInput</c>: virtual keys as they are, characters as <c>KEYEVENTF_UNICODE</c> scan codes.</remarks>
  public unsafe bool SendKeys(ReadOnlySpan<KeyStroke> strokes) {
    var inputs = new RuntimeNative.INPUT[strokes.Length];
    for (var i = 0; i < strokes.Length; ++i) {
      var stroke = strokes[i];
      inputs[i].type = RuntimeNative.INPUT_KEYBOARD;
      inputs[i].ki = stroke.Key == Keys.None
        ? new() { wScan = stroke.Character, dwFlags = RuntimeNative.KEYEVENTF_UNICODE | (stroke.Down ? 0 : RuntimeNative.KEYEVENTF_KEYUP) }
        : new() { wVk = (ushort)stroke.Key, dwFlags = stroke.Down ? 0 : RuntimeNative.KEYEVENTF_KEYUP };
    }

    fixed (RuntimeNative.INPUT* first = inputs)
      return RuntimeNative.SendInput((uint)inputs.Length, first, sizeof(RuntimeNative.INPUT)) == inputs.Length;
  }
}

/// <summary>The USER32 calls of the runtime API seams.</summary>
internal static unsafe partial class RuntimeNative {
  internal const uint SPI_GETDEFAULTINPUTLANG = 0x0059;

  [LibraryImport("user32.dll")]
  internal static partial nint GetKeyboardLayout(uint idThread);

  [LibraryImport("user32.dll")]
  internal static partial int GetKeyboardLayoutList(int nBuff, nint* lpList);

  [LibraryImport("user32.dll")]
  internal static partial nint ActivateKeyboardLayout(nint hkl, uint flags);

  [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool SystemParametersInfoW(uint uiAction, uint uiParam, nint* pvParam, uint fWinIni);

  internal const uint PM_NOREMOVE = 0;
  internal const uint PM_REMOVE = 1;
  internal const uint WM_QUIT = 0x0012;
  internal const uint MONITORINFOF_PRIMARY = 1;
  internal const uint CF_DIB = 8;
  internal const uint INPUT_KEYBOARD = 1;
  internal const uint KEYEVENTF_KEYUP = 2;
  internal const uint KEYEVENTF_UNICODE = 4;

  internal partial struct MONITORINFOEXW {
    public uint cbSize;
    public NativeMethods.RECT rcMonitor;
    public NativeMethods.RECT rcWork;
    public uint dwFlags;
    public fixed ushort szDevice[32];
  }

  internal partial struct KEYBDINPUT {
    public ushort wVk;
    public ushort wScan;
    public uint dwFlags;
    public uint time;
    public nuint dwExtraInfo;
  }

  /// <summary>An <c>INPUT</c> of the keyboard kind, padded to the union's size (the mouse input).</summary>
  internal partial struct INPUT {
    public uint type;
    public KEYBDINPUT ki;
    private readonly ulong _pad;
  }

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool PeekMessageW(out NativeMethods.MSG lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool EnumDisplayMonitors(nint hdc, nint lprcClip, delegate* unmanaged[Stdcall]<nint, nint, NativeMethods.RECT*, nint, int> lpfnEnum, nint dwData);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GetMonitorInfoW(nint hMonitor, ref MONITORINFOEXW lpmi);

  [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool SystemParametersInfoW(uint uiAction, uint uiParam, out int pvParam, uint fWinIni);

  [LibraryImport("user32.dll")]
  internal static partial uint GetDoubleClickTime();

  [LibraryImport("user32.dll")]
  internal static partial uint GetCaretBlinkTime();

  [LibraryImport("user32.dll")]
  internal static partial uint SendInput(uint cInputs, INPUT* pInputs, int cbSize);
}
