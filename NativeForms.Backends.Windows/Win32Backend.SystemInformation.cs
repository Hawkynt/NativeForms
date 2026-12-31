namespace Hawkynt.NativeForms.Backends.Windows;

// The SystemInformation metrics and settings of #769: GetSystemMetrics indices (SM_*), SystemParametersInfoW actions
// (SPI_GET*), the display orientation and GetSystemPowerStatus.
public sealed partial class Win32Backend {
  /// <summary>The <c>GetSystemMetrics</c> index of a metric of #769, or -1.</summary>
  private static int SystemMetricIndex(SystemMetric metric) => metric switch {
    SystemMetric.Arrange => 56,
    SystemMetric.BootMode => 67,
    SystemMetric.CaptionButtonWidth => 30,
    SystemMetric.CaptionButtonHeight => 31,
    SystemMetric.DbcsEnabled => 42,
    SystemMetric.DebugOS => 22,
    SystemMetric.FocusBorderWidth => 83,
    SystemMetric.FocusBorderHeight => 84,
    SystemMetric.HorizontalScrollBarThumbWidth => 10,
    SystemMetric.VerticalScrollBarThumbHeight => 9,
    SystemMetric.IconSpacingWidth => 38,
    SystemMetric.IconSpacingHeight => 39,
    SystemMetric.KanjiWindowHeight => 18,
    SystemMetric.MaxTrackWidth => 59,
    SystemMetric.MaxTrackHeight => 60,
    SystemMetric.MenuButtonWidth => 54,
    SystemMetric.MenuButtonHeight => 55,
    SystemMetric.MenuCheckWidth => 71,
    SystemMetric.MenuCheckHeight => 72,
    SystemMetric.MidEastEnabled => 74,
    SystemMetric.MinTrackWidth => 34,
    SystemMetric.MinTrackHeight => 35,
    SystemMetric.MinimizedWidth => 57,
    SystemMetric.MinimizedHeight => 58,
    SystemMetric.MinimizedSpacingWidth => 47,
    SystemMetric.MinimizedSpacingHeight => 48,
    SystemMetric.MinimumWindowWidth => 28,
    SystemMetric.MinimumWindowHeight => 29,
    SystemMetric.NativeMouseWheel => 75,
    SystemMetric.PenWindows => 41,
    SystemMetric.Secure => 44,
    SystemMetric.ShowSounds => 70,
    SystemMetric.SmallCaptionButtonWidth => 52,
    SystemMetric.SmallCaptionButtonHeight => 53,
    _ => -1,
  };

  /// <summary>The <c>SystemParametersInfoW</c> action of a setting read as one integer or BOOL, or 0.</summary>
  private static uint SystemParameterAction(SystemMetric metric) => metric switch {
    SystemMetric.ActiveWindowTrackingDelay => 0x2002,
    SystemMetric.BorderMultiplierFactor => 0x0005,
    SystemMetric.CaretWidth => 0x2006,
    SystemMetric.FontSmoothingContrast => 0x200C,
    SystemMetric.FontSmoothingType => 0x200A,
    SystemMetric.IconHorizontalSpacing => 0x000D,
    SystemMetric.IconVerticalSpacing => 0x0018,
    SystemMetric.ActiveWindowTracking => 0x1000,
    SystemMetric.ComboBoxAnimation => 0x1004,
    SystemMetric.DropShadow => 0x1024,
    SystemMetric.FlatMenu => 0x1022,
    SystemMetric.FontSmoothing => 0x004A,
    SystemMetric.HotTracking => 0x100E,
    SystemMetric.IconTitleWrap => 0x0019,
    SystemMetric.KeyboardPreferred => 0x0044,
    SystemMetric.ListBoxSmoothScrolling => 0x1006,
    SystemMetric.MenuAnimation => 0x1002,
    SystemMetric.MenuFade => 0x1012,
    SystemMetric.SelectionFade => 0x1014,
    SystemMetric.SnapToDefaultButton => 0x005F,
    SystemMetric.GradientCaptions => 0x1008,
    SystemMetric.ToolTipAnimation => 0x1016,
    SystemMetric.KeyboardCues => 0x100A,
    SystemMetric.UIEffects => 0x103E,
    SystemMetric.MouseSpeed => 0x0070,
    SystemMetric.MenuDropAlignment => 0x001B,
    _ => 0,
  };

  /// <summary>A metric or setting of #769, or <see langword="null"/> when Windows does not report it.</summary>
  private static int? Setting(SystemMetric metric) {
    if (SystemMetricIndex(metric) is >= 0 and var index)
      return NativeMethods.GetSystemMetrics(index);
    if (SystemParameterAction(metric) is not 0 and var action)
      return Parameter(action);

    return metric switch {
      // SM_NETWORK: bit 0 tells whether a network is present.
      SystemMetric.Network => NativeMethods.GetSystemMetrics(63) & 1,
      SystemMetric.MinimizeRestoreAnimation => MinimizeAnimation(),
      SystemMetric.SizingBorderWidth => SizingBorder(),
      SystemMetric.ScreenOrientation => DisplayOrientation(),
      SystemMetric.PowerLineStatus or SystemMetric.BatteryChargeStatus or SystemMetric.BatteryLifePercent
        or SystemMetric.BatteryLifeRemaining or SystemMetric.BatteryFullLifetime => Power(metric),
      _ => null,
    };
  }

  /// <inheritdoc/>
  /// <remarks><c>GetSystemMetricsForDpi</c> of the border and scroll bar lengths.</remarks>
  public int? GetSystemMetricForDpi(SystemMetric metric, int dpi) {
    var index = metric switch {
      SystemMetric.BorderWidth => 5,
      SystemMetric.BorderHeight => 6,
      SystemMetric.VerticalScrollBarWidth => 2,
      SystemMetric.HorizontalScrollBarHeight => 3,
      SystemMetric.VerticalScrollBarArrowHeight => 20,
      SystemMetric.HorizontalScrollBarArrowWidth => 21,
      _ => -1,
    };
    return index < 0 ? null : NativeMethods.GetSystemMetricsForDpi(index, (uint)dpi);
  }

  /// <summary><c>SPI_GETANIMATION</c>: the <c>iMinAnimate</c> of an <c>ANIMATIONINFO</c>.</summary>
  private static unsafe int? MinimizeAnimation() {
    var info = stackalloc int[2];
    info[0] = 8;
    info[1] = 0;
    return RuntimeNative.SystemParametersInfoW(0x0048, 8, (nint*)info, 0) ? info[1] : null;
  }

  /// <summary><c>SPI_GETNONCLIENTMETRICS</c>: the <c>iBorderWidth</c>.</summary>
  private static unsafe int? SizingBorder() {
    var metrics = default(NativeMethods.NONCLIENTMETRICSW);
    metrics.cbSize = (uint)sizeof(NativeMethods.NONCLIENTMETRICSW);
    return NativeMethods.SystemParametersInfoW(NativeMethods.SPI_GETNONCLIENTMETRICS, metrics.cbSize, ref metrics, 0) ? metrics.iBorderWidth : null;
  }

  /// <summary>The <c>dmDisplayOrientation</c> of the primary display's current <c>DEVMODEW</c>.</summary>
  private static unsafe int? DisplayOrientation() {
    // DEVMODEW is 220 bytes: dmSize at offset 68, dmFields at 72, the display union's dmDisplayOrientation at 84.
    var mode = stackalloc byte[220];
    new Span<byte>(mode, 220).Clear();
    *(ushort*)(mode + 68) = 220;
    return SystemInformationNative.EnumDisplaySettingsW(null, unchecked((uint)-1), mode) ? *(int*)(mode + 84) : null;
  }

  /// <summary>One field of <c>GetSystemPowerStatus</c>'s <c>SYSTEM_POWER_STATUS</c>.</summary>
  private static int? Power(SystemMetric metric) {
    if (!SystemInformationNative.GetSystemPowerStatus(out var status))
      return null;

    return metric switch {
      SystemMetric.PowerLineStatus => status.ACLineStatus,
      SystemMetric.BatteryChargeStatus => status.BatteryFlag,
      SystemMetric.BatteryLifePercent => status.BatteryLifePercent,
      // 0xFFFFFFFF means unknown, which WinForms reports as -1.
      SystemMetric.BatteryLifeRemaining => unchecked((int)status.BatteryLifeTime),
      _ => unchecked((int)status.BatteryFullLifeTime),
    };
  }
}

/// <summary>The USER32 and KERNEL32 calls behind SystemInformation's display and power members.</summary>
internal static unsafe partial class SystemInformationNative {
  internal partial struct SYSTEM_POWER_STATUS {
    public byte ACLineStatus;
    public byte BatteryFlag;
    public byte BatteryLifePercent;
    public byte SystemStatusFlag;
    public uint BatteryLifeTime;
    public uint BatteryFullLifeTime;
  }

  [System.Runtime.InteropServices.LibraryImport("kernel32.dll")]
  [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
  internal static partial bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

  [System.Runtime.InteropServices.LibraryImport("user32.dll", StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf16)]
  [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
  internal static partial bool EnumDisplaySettingsW(string? deviceName, uint modeNum, byte* devMode);
}
