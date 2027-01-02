using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;
using Win32 = Hawkynt.NativeForms.Backends.Windows.NativeMethods;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// What the window peers make of the caption and taskbar settings (#455), read back from the real window: the
/// headless fake only records what the core asks for, so whether Win32 drops the window menu or GTK sets the
/// skip-taskbar hint can only be seen on the platform. Each part reports itself ignored elsewhere.
/// </summary>
[TestFixture]
public sealed partial class NativeFormChromeTests {
  [LibraryImport("user32.dll")]
  private static partial nint GetWindowLongPtrW(nint hWnd, int nIndex);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool GetLayeredWindowAttributes(nint hwnd, out uint key, out byte alpha, out uint flags);

  [LibraryImport("libgtk-3.so.0")]
  private static partial int gtk_window_get_skip_taskbar_hint(nint window);

  [LibraryImport("libgtk-3.so.0")]
  private static partial int gtk_window_get_deletable(nint window);

  private const int GWL_STYLE = -16;
  private const int GWL_EXSTYLE = -20;
  private const int GWLP_HWNDPARENT = -8;

  private static WindowPeer Win32Window() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Reads a real Win32 window.");

    var window = new WindowPeer();
    window.SetQuitsOnClose(false); // disposing it must not post WM_QUIT to the test thread
    window.SetBorderStyle(FormBorderStyle.Sizable);
    return window;
  }

  private static IWindowPeer GtkWindow() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
      Assert.Ignore("No display: these assertions need a real GTK display.");

    var window = new GtkBackend().CreateWindow();
    window.SetQuitsOnClose(false); // destroying it must not quit a main loop that is not running
    return window;
  }

  [Test]
  public void Given_ControlBoxOff_When_AppliedOnWin32_Then_TheWindowHasNoSystemMenuAndSoNoCloseButton() {
    using var window = Win32Window();

    window.SetControlBox(false);
    var off = (uint)GetWindowLongPtrW(window.Handle, GWL_STYLE);
    window.SetControlBox(true);
    var on = (uint)GetWindowLongPtrW(window.Handle, GWL_STYLE);

    Assert.Multiple(() => {
      Assert.That(off & Win32.WS_SYSMENU, Is.Zero, "no window menu, and with it no close, minimize or maximize button");
      Assert.That(off & Win32.WS_MINIMIZEBOX, Is.Zero);
      Assert.That(on & Win32.WS_SYSMENU, Is.Not.Zero);
    });
  }

  [Test]
  public void Given_ShowInTaskbarOff_When_AppliedOnWin32_Then_AnUnownedWindowIsOwnedByAHiddenWindow() {
    using var window = Win32Window();

    window.SetShowInTaskbar(false);
    var hidden = GetWindowLongPtrW(window.Handle, GWLP_HWNDPARENT);
    window.SetShowInTaskbar(true);

    Assert.Multiple(() => {
      Assert.That(hidden, Is.Not.EqualTo(IntPtr.Zero), "the taskbar lists unowned windows only");
      Assert.That(GetWindowLongPtrW(window.Handle, GWLP_HWNDPARENT), Is.EqualTo(IntPtr.Zero));
    });
  }

  [Test]
  public void Given_HelpButtonAndNoIcon_When_AppliedOnWin32_Then_TheExtendedStylesSayIt() {
    using var window = Win32Window();
    window.SetMinimizeBox(false);
    window.SetMaximizeBox(false);

    window.SetHelpButton(true);
    window.SetShowIcon(false);
    var exStyle = (uint)GetWindowLongPtrW(window.Handle, GWL_EXSTYLE);

    Assert.Multiple(() => {
      Assert.That(exStyle & Win32.WS_EX_CONTEXTHELP, Is.Not.Zero);
      Assert.That(exStyle & Win32.WS_EX_DLGMODALFRAME, Is.Not.Zero, "the frame that drops the caption icon");
    });
  }

  [Test]
  public void Given_ATransparencyKey_When_AppliedOnWin32_Then_TheWindowIsLayeredWithThatColourKey() {
    using var window = Win32Window();

    window.SetTransparencyKey(Color.FromArgb(255, 0x12, 0x34, 0x56));
    var layered = GetLayeredWindowAttributes(window.Handle, out var key, out _, out var flags);

    Assert.Multiple(() => {
      Assert.That(layered, Is.True);
      Assert.That(flags & Win32.LWA_COLORKEY, Is.Not.Zero);
      Assert.That(key, Is.EqualTo(0x563412u), "a COLORREF is 0x00BBGGRR");
    });

    window.SetTransparencyKey(Color.Empty);
    Assert.That((uint)GetWindowLongPtrW(window.Handle, GWL_EXSTYLE) & Win32.WS_EX_LAYERED, Is.Zero, "back on the unlayered path");
  }

  [Test]
  public void Given_ShowInTaskbarOff_When_AppliedOnGtk_Then_TheSkipTaskbarHintIsSet() {
    using var window = GtkWindow();

    window.SetShowInTaskbar(false);
    var skipped = gtk_window_get_skip_taskbar_hint(window.NativeHandle);
    window.SetShowInTaskbar(true);

    Assert.Multiple(() => {
      Assert.That(skipped, Is.Not.Zero);
      Assert.That(gtk_window_get_skip_taskbar_hint(window.NativeHandle), Is.Zero);
    });
  }

  [Test]
  public void Given_ControlBoxOff_When_AppliedOnGtk_Then_TheWindowIsNotDeletable() {
    using var window = GtkWindow();

    window.SetControlBox(false);

    Assert.That(gtk_window_get_deletable(window.NativeHandle), Is.Zero, "the window manager draws no close button");
  }
}
