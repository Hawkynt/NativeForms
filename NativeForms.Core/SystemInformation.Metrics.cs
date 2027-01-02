using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

// The WinForms SystemInformation members code-behind reads (#471). Each asks the running backend, or the
// registered one before Application.Run, on every access; what a platform has no value for is the Windows
// default at 96 DPI, so layout code written against those numbers keeps working.
public static partial class SystemInformation {
  /// <summary>Whether the primary and secondary mouse buttons are swapped (a left-handed mouse).</summary>
  public static bool MouseButtonsSwapped => Metric(SystemMetric.MouseButtonsSwapped) != 0;

  /// <summary>The number of mouse buttons.</summary>
  public static int MouseButtons => Metric(SystemMetric.MouseButtons);

  /// <summary>Whether a mouse is installed. Always <see langword="true"/> on a desktop.</summary>
  public static bool MousePresent => true;

  /// <summary>Whether the mouse has a wheel.</summary>
  public static bool MouseWheelPresent => true;

  /// <summary>The lines one wheel notch scrolls.</summary>
  public static int MouseWheelScrollLines => Metric(SystemMetric.MouseWheelScrollLines);

  /// <summary>The longest time between the clicks of a double click, in milliseconds.</summary>
  public static int DoubleClickTime => Metric(SystemMetric.DoubleClickTime);

  /// <summary>The area the second click of a double click must land in.</summary>
  public static Size DoubleClickSize => Pair(SystemMetric.DoubleClickWidth, SystemMetric.DoubleClickHeight);

  /// <summary>The area the pointer may move in after a press before a drag starts.</summary>
  public static Size DragSize => Pair(SystemMetric.DragWidth, SystemMetric.DragHeight);

  /// <summary>The font menus are drawn with: the theme's font, which the toolkit's menus use.</summary>
  public static Drawing.Font MenuFont => (Application.Theme ?? Application.SystemTheme).DefaultFont;

  /// <summary>Whether a dragged window shows its content while it moves.</summary>
  public static bool DragFullWindows => true;

  /// <summary>How long the pointer rests before a hover, in milliseconds.</summary>
  public static int MouseHoverTime => Metric(SystemMetric.MouseHoverTime);

  /// <summary>The area the pointer may move in and still hover.</summary>
  public static Size MouseHoverSize => Pair(SystemMetric.MouseHoverWidth, SystemMetric.MouseHoverHeight);

  /// <summary>How long a submenu waits before it opens, in milliseconds.</summary>
  public static int MenuShowDelay => Metric(SystemMetric.MenuShowDelay);

  /// <summary>The caret's blink half-period, in milliseconds.</summary>
  public static int CaretBlinkTime => Metric(SystemMetric.CaretBlinkTime);

  /// <summary>The keyboard repeat delay, 0 (shortest) to 3.</summary>
  public static int KeyboardDelay => Metric(SystemMetric.KeyboardDelay);

  /// <summary>The keyboard repeat speed, 0 (slowest) to 31.</summary>
  public static int KeyboardSpeed => Metric(SystemMetric.KeyboardSpeed);

  /// <summary>The thickness of a thin window border.</summary>
  public static Size BorderSize => Pair(SystemMetric.BorderWidth, SystemMetric.BorderHeight);

  /// <summary>The thickness of a three-dimensional border.</summary>
  public static Size Border3DSize => Pair(SystemMetric.Border3DWidth, SystemMetric.Border3DHeight);

  /// <summary>The thickness of a fixed (not sizable) window frame.</summary>
  public static Size FixedFrameBorderSize => Pair(SystemMetric.FixedFrameBorderWidth, SystemMetric.FixedFrameBorderHeight);

  /// <summary>The thickness of a sizable window frame.</summary>
  public static Size FrameBorderSize => Pair(SystemMetric.FrameBorderWidth, SystemMetric.FrameBorderHeight);

  /// <summary>The height of a window caption.</summary>
  public static int CaptionHeight => Metric(SystemMetric.CaptionHeight);

  /// <summary>The height of a tool window's caption.</summary>
  public static int ToolWindowCaptionHeight => Metric(SystemMetric.ToolWindowCaptionHeight);

  /// <summary>The height of one menu bar line.</summary>
  public static int MenuHeight => Metric(SystemMetric.MenuHeight);

  /// <summary>The width of a vertical scroll bar.</summary>
  public static int VerticalScrollBarWidth => Metric(SystemMetric.VerticalScrollBarWidth);

  /// <summary>The height of a horizontal scroll bar.</summary>
  public static int HorizontalScrollBarHeight => Metric(SystemMetric.HorizontalScrollBarHeight);

  /// <summary>The height of a vertical scroll bar's arrow.</summary>
  public static int VerticalScrollBarArrowHeight => Metric(SystemMetric.VerticalScrollBarArrowHeight);

  /// <summary>The width of a horizontal scroll bar's arrow.</summary>
  public static int HorizontalScrollBarArrowWidth => Metric(SystemMetric.HorizontalScrollBarArrowWidth);

  /// <summary>The size of a large icon.</summary>
  public static Size IconSize => Pair(SystemMetric.IconWidth, SystemMetric.IconHeight);

  /// <summary>The size of a small icon.</summary>
  public static Size SmallIconSize => Pair(SystemMetric.SmallIconWidth, SystemMetric.SmallIconHeight);

  /// <summary>The size of a cursor.</summary>
  public static Size CursorSize => Pair(SystemMetric.CursorWidth, SystemMetric.CursorHeight);

  /// <summary>The number of display monitors.</summary>
  public static int MonitorCount => Screen.AllScreens.Length;

  /// <summary>Whether every monitor uses the same colour depth.</summary>
  public static bool MonitorsSameDisplayFormat {
    get {
      var screens = Screen.AllScreens;
      foreach (var screen in screens)
        if (screen.BitsPerPixel != screens[0].BitsPerPixel)
          return false;
      return true;
    }
  }

  /// <summary>The size of the primary monitor.</summary>
  public static Size PrimaryMonitorSize => Screen.PrimaryScreen.Bounds.Size;

  /// <summary>The size of the primary monitor's working area.</summary>
  public static Size PrimaryMonitorMaximizedWindowSize => Screen.PrimaryScreen.WorkingArea.Size;

  /// <summary>The primary monitor's working area: the desktop without task bars, docks and panels.</summary>
  public static Rectangle WorkingArea => Screen.PrimaryScreen.WorkingArea;

  /// <summary>The bounds of all monitors together.</summary>
  public static Rectangle VirtualScreen => Screen.VirtualScreen;

  /// <summary>The computer's name.</summary>
  public static string ComputerName => Environment.MachineName;

  /// <summary>The name of the user the application runs as.</summary>
  public static string UserName => Environment.UserName;

  /// <summary>The user's domain, or the computer's name outside one.</summary>
  public static string UserDomainName => Environment.UserDomainName;

  /// <summary>Whether the desktop runs a high-contrast theme.</summary>
  public static bool HighContrast => Application.SystemTheme.IsHighContrast;

  /// <summary>Whether the application runs in a remote session.</summary>
  public static bool TerminalServerSession => Backend?.IsRemoteSession ?? false;

  /// <summary>Whether the user interface is right to left: the current UI culture reads right to left.</summary>
  public static bool RightAlignedMenus => System.Globalization.CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;

  private static IPlatformBackend? Backend => Application.Current ?? BackendRegistry.TryResolve();

  private static Size Pair(SystemMetric width, SystemMetric height) => new(Metric(width), Metric(height));

  /// <summary>The backend's value of <paramref name="metric"/>, else its Windows default at 96 DPI.</summary>
  internal static int Metric(SystemMetric metric) => Backend?.GetSystemMetric(metric) ?? Default(metric);

  /// <summary>The Windows default of <paramref name="metric"/> at 96 DPI.</summary>
  internal static int Default(SystemMetric metric) => metric switch {
    SystemMetric.MouseButtonsSwapped => 0,
    SystemMetric.MouseButtons => 3,
    SystemMetric.MouseWheelScrollLines => 3,
    SystemMetric.DoubleClickTime => 500,
    SystemMetric.DoubleClickWidth => 4,
    SystemMetric.DoubleClickHeight => 4,
    SystemMetric.DragWidth => 4,
    SystemMetric.DragHeight => 4,
    SystemMetric.MouseHoverTime => 400,
    SystemMetric.MouseHoverWidth => 4,
    SystemMetric.MouseHoverHeight => 4,
    SystemMetric.MenuShowDelay => 400,
    SystemMetric.CaretBlinkTime => 530,
    SystemMetric.KeyboardDelay => 1,
    SystemMetric.KeyboardSpeed => 31,
    SystemMetric.BorderWidth => 1,
    SystemMetric.BorderHeight => 1,
    SystemMetric.Border3DWidth => 2,
    SystemMetric.Border3DHeight => 2,
    SystemMetric.FixedFrameBorderWidth => 3,
    SystemMetric.FixedFrameBorderHeight => 3,
    SystemMetric.FrameBorderWidth => 4,
    SystemMetric.FrameBorderHeight => 4,
    SystemMetric.CaptionHeight => 23,
    SystemMetric.ToolWindowCaptionHeight => 23,
    SystemMetric.MenuHeight => 20,
    SystemMetric.VerticalScrollBarWidth => 17,
    SystemMetric.HorizontalScrollBarHeight => 17,
    SystemMetric.VerticalScrollBarArrowHeight => 17,
    SystemMetric.HorizontalScrollBarArrowWidth => 17,
    SystemMetric.IconWidth => 32,
    SystemMetric.IconHeight => 32,
    SystemMetric.SmallIconWidth => 16,
    SystemMetric.SmallIconHeight => 16,
    SystemMetric.CursorWidth => 32,
    SystemMetric.CursorHeight => 32,
    _ => SettingDefault(metric),
  };
}
