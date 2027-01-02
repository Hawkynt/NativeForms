using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

// The rest of WinForms' SystemInformation (#769): the window, menu and icon metrics, the SPI_GET* desktop settings, the
// DPI-specific metrics and the power state. Each asks the backend on every access, as the members above do; what a
// platform has no value for is the Windows 10 default at 96 DPI (docs/backends.md lists what each backend reports).
public static partial class SystemInformation {
  /// <summary>How long the pointer rests on a window before active window tracking activates it, in milliseconds.</summary>
  public static int ActiveWindowTrackingDelay => Metric(SystemMetric.ActiveWindowTrackingDelay);

  /// <summary>The direction minimized windows are arranged in.</summary>
  public static ArrangeDirection ArrangeDirection => (ArrangeDirection)(Metric(SystemMetric.Arrange) & 4);

  /// <summary>The corner minimized windows are arranged from.</summary>
  public static ArrangeStartingPosition ArrangeStartingPosition => (ArrangeStartingPosition)(Metric(SystemMetric.Arrange) & 0b1011);

  /// <summary>How the system was started.</summary>
  public static BootMode BootMode => (BootMode)Metric(SystemMetric.BootMode);

  /// <summary>The multiplier of a sizable window's border width.</summary>
  public static int BorderMultiplierFactor => Metric(SystemMetric.BorderMultiplierFactor);

  /// <summary>The size of a caption button.</summary>
  public static Size CaptionButtonSize => Pair(SystemMetric.CaptionButtonWidth, SystemMetric.CaptionButtonHeight);

  /// <summary>The caret's width, in pixels.</summary>
  public static int CaretWidth => Metric(SystemMetric.CaretWidth);

  /// <summary>Whether the system handles double-byte character sets.</summary>
  public static bool DbcsEnabled => Metric(SystemMetric.DbcsEnabled) != 0;

  /// <summary>Whether the system is a debug build.</summary>
  public static bool DebugOS => Metric(SystemMetric.DebugOS) != 0;

  /// <summary>The ClearType contrast, 1000 to 2200.</summary>
  public static int FontSmoothingContrast => Metric(SystemMetric.FontSmoothingContrast);

  /// <summary>The font smoothing kind: 1 standard, 2 ClearType.</summary>
  public static int FontSmoothingType => Metric(SystemMetric.FontSmoothingType);

  /// <summary>The width of the left and right edges of the focus rectangle.</summary>
  public static int HorizontalFocusThickness => Metric(SystemMetric.FocusBorderWidth);

  /// <summary>The height of the top and bottom edges of the focus rectangle.</summary>
  public static int VerticalFocusThickness => Metric(SystemMetric.FocusBorderHeight);

  /// <summary>The width of a sizable window's left and right border.</summary>
  public static int HorizontalResizeBorderThickness => Metric(SystemMetric.FrameBorderWidth);

  /// <summary>The height of a sizable window's top and bottom border.</summary>
  public static int VerticalResizeBorderThickness => Metric(SystemMetric.FrameBorderHeight);

  /// <summary>The width of a horizontal scroll bar's thumb.</summary>
  public static int HorizontalScrollBarThumbWidth => Metric(SystemMetric.HorizontalScrollBarThumbWidth);

  /// <summary>The height of a vertical scroll bar's thumb.</summary>
  public static int VerticalScrollBarThumbHeight => Metric(SystemMetric.VerticalScrollBarThumbHeight);

  /// <summary>The width of an icon's cell in a large icon view.</summary>
  public static int IconHorizontalSpacing => Metric(SystemMetric.IconHorizontalSpacing);

  /// <summary>The height of an icon's cell in a large icon view.</summary>
  public static int IconVerticalSpacing => Metric(SystemMetric.IconVerticalSpacing);

  /// <summary>The size of the grid cell icons are arranged in.</summary>
  public static Size IconSpacingSize => Pair(SystemMetric.IconSpacingWidth, SystemMetric.IconSpacingHeight);

  /// <summary>Whether a window activates when the pointer rests on it.</summary>
  public static bool IsActiveWindowTrackingEnabled => Metric(SystemMetric.ActiveWindowTracking) != 0;

  /// <summary>Whether drop-down lists slide open.</summary>
  public static bool IsComboBoxAnimationEnabled => Metric(SystemMetric.ComboBoxAnimation) != 0;

  /// <summary>Whether menus and tool tips cast a shadow.</summary>
  public static bool IsDropShadowEnabled => Metric(SystemMetric.DropShadow) != 0;

  /// <summary>Whether menus are drawn flat.</summary>
  public static bool IsFlatMenuEnabled => Metric(SystemMetric.FlatMenu) != 0;

  /// <summary>Whether fonts are smoothed.</summary>
  public static bool IsFontSmoothingEnabled => Metric(SystemMetric.FontSmoothing) != 0;

  /// <summary>Whether items under the pointer are highlighted.</summary>
  public static bool IsHotTrackingEnabled => Metric(SystemMetric.HotTracking) != 0;

  /// <summary>Whether icon titles wrap.</summary>
  public static bool IsIconTitleWrappingEnabled => Metric(SystemMetric.IconTitleWrap) != 0;

  /// <summary>Whether the user relies on the keyboard rather than the mouse.</summary>
  public static bool IsKeyboardPreferred => Metric(SystemMetric.KeyboardPreferred) != 0;

  /// <summary>Whether list boxes scroll smoothly.</summary>
  public static bool IsListBoxSmoothScrollingEnabled => Metric(SystemMetric.ListBoxSmoothScrolling) != 0;

  /// <summary>Whether menus animate as they open.</summary>
  public static bool IsMenuAnimationEnabled => Metric(SystemMetric.MenuAnimation) != 0;

  /// <summary>Whether menus fade in rather than slide.</summary>
  public static bool IsMenuFadeEnabled => Metric(SystemMetric.MenuFade) != 0;

  /// <summary>Whether windows animate as they minimize and restore.</summary>
  public static bool IsMinimizeRestoreAnimationEnabled => Metric(SystemMetric.MinimizeRestoreAnimation) != 0;

  /// <summary>Whether a chosen menu item fades out.</summary>
  public static bool IsSelectionFadeEnabled => Metric(SystemMetric.SelectionFade) != 0;

  /// <summary>Whether the pointer moves to a dialog's default button.</summary>
  public static bool IsSnapToDefaultEnabled => Metric(SystemMetric.SnapToDefaultButton) != 0;

  /// <summary>Whether captions are drawn with a gradient.</summary>
  public static bool IsTitleBarGradientEnabled => Metric(SystemMetric.GradientCaptions) != 0;

  /// <summary>Whether tool tips animate.</summary>
  public static bool IsToolTipAnimationEnabled => Metric(SystemMetric.ToolTipAnimation) != 0;

  /// <summary>Whether access keys are always underlined, not only once Alt is pressed.</summary>
  public static bool MenuAccessKeysUnderlined => Metric(SystemMetric.KeyboardCues) != 0;

  /// <summary>Whether the user-interface effects are on.</summary>
  public static bool UIEffectsEnabled => Metric(SystemMetric.UIEffects) != 0;

  /// <summary>The height of the Kanji window at the screen's bottom.</summary>
  public static int KanjiWindowHeight => Metric(SystemMetric.KanjiWindowHeight);

  /// <summary>The largest a window can be dragged: the virtual screen with a sizable frame around it where the platform does not tell.</summary>
  public static Size MaxWindowTrackSize {
    get {
      if (Backend is { } backend && backend.GetSystemMetric(SystemMetric.MaxTrackWidth) is { } width && backend.GetSystemMetric(SystemMetric.MaxTrackHeight) is { } height)
        return new(width, height);

      var screen = VirtualScreen.Size;
      var frame = FrameBorderSize;
      return new(screen.Width + (2 * frame.Width), screen.Height + (2 * frame.Height));
    }
  }

  /// <summary>The size of a menu bar button.</summary>
  public static Size MenuBarButtonSize => Pair(SystemMetric.MenuButtonWidth, SystemMetric.MenuButtonHeight);

  /// <summary>The size of a menu bar button (WinForms reads the same metric as <see cref="MenuBarButtonSize"/>).</summary>
  public static Size MenuButtonSize => Pair(SystemMetric.MenuButtonWidth, SystemMetric.MenuButtonHeight);

  /// <summary>The size of a menu check mark.</summary>
  public static Size MenuCheckSize => Pair(SystemMetric.MenuCheckWidth, SystemMetric.MenuCheckHeight);

  /// <summary>Whether Hebrew and Arabic are enabled.</summary>
  public static bool MidEastEnabled => Metric(SystemMetric.MidEastEnabled) != 0;

  /// <summary>The smallest a window can be dragged.</summary>
  public static Size MinWindowTrackSize => Pair(SystemMetric.MinTrackWidth, SystemMetric.MinTrackHeight);

  /// <summary>The size of a minimized window.</summary>
  public static Size MinimizedWindowSize => Pair(SystemMetric.MinimizedWidth, SystemMetric.MinimizedHeight);

  /// <summary>The size of the grid cell minimized windows are arranged in.</summary>
  public static Size MinimizedWindowSpacingSize => Pair(SystemMetric.MinimizedSpacingWidth, SystemMetric.MinimizedSpacingHeight);

  /// <summary>The smallest a window can be.</summary>
  public static Size MinimumWindowSize => Pair(SystemMetric.MinimumWindowWidth, SystemMetric.MinimumWindowHeight);

  /// <summary>The pointer speed, 1 (slowest) to 20.</summary>
  public static int MouseSpeed => Metric(SystemMetric.MouseSpeed);

  /// <summary>The wheel delta of one notch: 120 on every platform, as WinForms' <c>WHEEL_DELTA</c>.</summary>
  public static int MouseWheelScrollDelta => 120;

  /// <summary>Whether a wheel mouse is installed.</summary>
  public static bool NativeMouseWheelSupport => Metric(SystemMetric.NativeMouseWheel) != 0;

  /// <summary>Whether a network is present.</summary>
  public static bool Network => Metric(SystemMetric.Network) != 0;

  /// <summary>Whether pen extensions are installed.</summary>
  public static bool PenWindows => Metric(SystemMetric.PenWindows) != 0;

  /// <summary>Which side of their item pop-up menus open on.</summary>
  public static LeftRightAlignment PopupMenuAlignment => Metric(SystemMetric.MenuDropAlignment) != 0 ? LeftRightAlignment.Left : LeftRightAlignment.Right;

  /// <summary>The system's power state.</summary>
  public static PowerStatus PowerStatus => PowerStatus.Instance;

  /// <summary>The primary display's rotation.</summary>
  public static ScreenOrientation ScreenOrientation => (ScreenOrientation)Metric(SystemMetric.ScreenOrientation);

  /// <summary>Whether a security manager is present.</summary>
  public static bool Secure => Metric(SystemMetric.Secure) != 0;

  /// <summary>Whether the user wants sounds shown visually.</summary>
  public static bool ShowSounds => Metric(SystemMetric.ShowSounds) != 0;

  /// <summary>The width of a sizable window's border.</summary>
  public static int SizingBorderWidth => Metric(SystemMetric.SizingBorderWidth);

  /// <summary>The size of a small (tool window) caption button.</summary>
  public static Size SmallCaptionButtonSize => Pair(SystemMetric.SmallCaptionButtonWidth, SystemMetric.SmallCaptionButtonHeight);

  /// <summary>The size of a tool window's caption button (WinForms reads the same metric as <see cref="SmallCaptionButtonSize"/>).</summary>
  public static Size ToolWindowCaptionButtonSize => Pair(SystemMetric.SmallCaptionButtonWidth, SystemMetric.SmallCaptionButtonHeight);

  /// <summary>Whether the process runs in an interactive session that can show windows (<see cref="Environment.UserInteractive"/>).</summary>
  public static bool UserInteractive => Environment.UserInteractive;

  /// <summary>The thickness of a thin window border at <paramref name="dpi"/>.</summary>
  public static Size GetBorderSizeForDpi(int dpi) => new(ForDpi(SystemMetric.BorderWidth, dpi), ForDpi(SystemMetric.BorderHeight, dpi));

  /// <summary>The width of a horizontal scroll bar's arrow at <paramref name="dpi"/>.</summary>
  public static int GetHorizontalScrollBarArrowWidthForDpi(int dpi) => ForDpi(SystemMetric.HorizontalScrollBarArrowWidth, dpi);

  /// <summary>The height of a horizontal scroll bar at <paramref name="dpi"/>.</summary>
  public static int GetHorizontalScrollBarHeightForDpi(int dpi) => ForDpi(SystemMetric.HorizontalScrollBarHeight, dpi);

  /// <summary>The width of a vertical scroll bar at <paramref name="dpi"/>.</summary>
  public static int GetVerticalScrollBarWidthForDpi(int dpi) => ForDpi(SystemMetric.VerticalScrollBarWidth, dpi);

  /// <summary>The height of a vertical scroll bar's arrow at <paramref name="dpi"/>.</summary>
  public static int VerticalScrollBarArrowHeightForDpi(int dpi) => ForDpi(SystemMetric.VerticalScrollBarArrowHeight, dpi);

  /// <summary>
  /// The font menus are drawn with at <paramref name="dpi"/>: <see cref="MenuFont"/>, whose size is in points and so the
  /// same at every DPI; each backend renders it at the display's resolution.
  /// </summary>
  public static Drawing.Font GetMenuFontForDpi(int dpi) => MenuFont;

  /// <summary>
  /// <paramref name="metric"/> at <paramref name="dpi"/>: the backend's own value for that DPI (<c>GetSystemMetricsForDpi</c>
  /// on Win32), else its value at the display's DPI, or the 96-DPI default, scaled to it.
  /// </summary>
  internal static int ForDpi(SystemMetric metric, int dpi) {
    if (dpi <= 0)
      dpi = 96;

    var backend = Backend;
    if (backend?.GetSystemMetricForDpi(metric, dpi) is { } exact)
      return exact;

    if (backend?.GetSystemMetric(metric) is { } current) {
      var scale = backend.GetDpiScale();
      return (int)Math.Round(current * dpi / (96 * (scale > 0 ? scale : 1)));
    }

    return (int)Math.Round(Default(metric) * dpi / 96.0);
  }

  /// <summary>Whether the running (or registered) backend reports <paramref name="metric"/> itself.</summary>
  internal static bool Reports(SystemMetric metric) => Backend?.GetSystemMetric(metric) is not null;

  /// <summary>The Windows 10 default at 96 DPI of the settings and metrics of this part.</summary>
  private static int SettingDefault(SystemMetric metric) => metric switch {
    SystemMetric.Arrange => 8,
    SystemMetric.BorderMultiplierFactor => 1,
    SystemMetric.CaptionButtonWidth => 36,
    SystemMetric.CaptionButtonHeight => 22,
    SystemMetric.CaretWidth => 1,
    SystemMetric.FontSmoothingContrast => 1200,
    SystemMetric.FontSmoothingType => 2,
    SystemMetric.FocusBorderWidth or SystemMetric.FocusBorderHeight => 1,
    SystemMetric.HorizontalScrollBarThumbWidth or SystemMetric.VerticalScrollBarThumbHeight => 17,
    SystemMetric.IconHorizontalSpacing or SystemMetric.IconVerticalSpacing or SystemMetric.IconSpacingWidth or SystemMetric.IconSpacingHeight => 75,
    SystemMetric.ComboBoxAnimation or SystemMetric.DropShadow or SystemMetric.FlatMenu or SystemMetric.FontSmoothing or SystemMetric.HotTracking
      or SystemMetric.IconTitleWrap or SystemMetric.ListBoxSmoothScrolling or SystemMetric.MenuAnimation or SystemMetric.MenuFade
      or SystemMetric.MinimizeRestoreAnimation or SystemMetric.SelectionFade or SystemMetric.GradientCaptions or SystemMetric.ToolTipAnimation
      or SystemMetric.UIEffects or SystemMetric.NativeMouseWheel or SystemMetric.Network => 1,
    SystemMetric.MenuButtonWidth or SystemMetric.MenuButtonHeight => 19,
    SystemMetric.MenuCheckWidth or SystemMetric.MenuCheckHeight => 15,
    SystemMetric.MinTrackWidth or SystemMetric.MinimumWindowWidth => 136,
    SystemMetric.MinTrackHeight or SystemMetric.MinimumWindowHeight => 39,
    SystemMetric.MinimizedWidth or SystemMetric.MinimizedSpacingWidth => 160,
    SystemMetric.MinimizedHeight or SystemMetric.MinimizedSpacingHeight => 28,
    SystemMetric.MouseSpeed => 10,
    SystemMetric.SizingBorderWidth => 1,
    SystemMetric.SmallCaptionButtonWidth or SystemMetric.SmallCaptionButtonHeight => 22,
    SystemMetric.PowerLineStatus or SystemMetric.BatteryChargeStatus or SystemMetric.BatteryLifePercent => 255,
    SystemMetric.BatteryLifeRemaining or SystemMetric.BatteryFullLifetime => -1,
    _ => 0,
  };
}
