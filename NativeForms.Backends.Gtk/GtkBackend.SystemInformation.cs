using System.Globalization;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// The SystemInformation settings of #769 GTK has: gtk-enable-animations for the animation switches, gtk-xft-antialias
// for font smoothing, GIO's network monitor, and the kernel's power supplies.
public sealed partial class GtkBackend {
  /// <summary>The GtkSettings property behind a setting of #769, or <see langword="null"/>.</summary>
  private static string? Setting(SystemMetric metric) => metric switch {
    SystemMetric.ComboBoxAnimation or SystemMetric.MenuAnimation or SystemMetric.ToolTipAnimation or SystemMetric.MinimizeRestoreAnimation
      or SystemMetric.ListBoxSmoothScrolling or SystemMetric.UIEffects => "gtk-enable-animations",
    SystemMetric.FontSmoothing => "gtk-xft-antialias",
    _ => null,
  };

  /// <summary>What the backend knows of a setting without GtkSettings, or <see langword="null"/>.</summary>
  private static int? Reported(SystemMetric metric) => metric switch {
    SystemMetric.Network => NetworkAvailable(),
    SystemMetric.PowerLineStatus or SystemMetric.BatteryChargeStatus or SystemMetric.BatteryLifePercent
      or SystemMetric.BatteryLifeRemaining or SystemMetric.BatteryFullLifetime => LinuxPowerSupply.Read(metric),
    _ => null,
  };

  /// <summary><c>g_network_monitor_get_network_available</c> of the default monitor: 1 or 0.</summary>
  private static int? NetworkAvailable() {
    var monitor = GtkSystemInformationNative.g_network_monitor_get_default();
    return monitor == 0 ? null : GtkSystemInformationNative.g_network_monitor_get_network_available(monitor) ? 1 : 0;
  }
}

/// <summary>
/// The power state from the Linux kernel's <c>/sys/class/power_supply</c>: a <c>Mains</c> (or <c>USB</c>) supply's
/// <c>online</c>, a <c>Battery</c>'s <c>status</c>, <c>capacity</c> and <c>energy_now</c>/<c>power_now</c> (or
/// <c>charge_now</c>/<c>current_now</c>). Answers <see langword="null"/> where the folder is missing (not Linux).
/// </summary>
internal static partial class LinuxPowerSupply {
  internal const string Root = "/sys/class/power_supply";

  /// <summary>One SystemInformation power value read from <paramref name="root"/>.</summary>
  internal static int? Read(SystemMetric metric, string root = Root) {
    if (!Directory.Exists(root))
      return null;

    bool? online = null;
    var batteries = 0;
    var charging = false;
    var discharging = false;
    var capacity = -1;
    var remaining = -1;
    foreach (var supply in Directory.EnumerateDirectories(root)) {
      switch (Text(supply, "type")) {
        case "Mains" or "USB":
          if (Number(supply, "online") is { } on)
            online = online is true || on != 0;
          break;
        case "Battery":
          if (Number(supply, "present") is 0)
            break;
          ++batteries;
          var status = Text(supply, "status");
          charging |= status == "Charging";
          discharging |= status == "Discharging";
          if (capacity < 0 && Number(supply, "capacity") is { } percent)
            capacity = Math.Clamp(percent, 0, 100);
          if (remaining < 0 && status == "Discharging")
            remaining = Hours(supply, "energy_now", "power_now") ?? Hours(supply, "charge_now", "current_now") ?? -1;
          break;
      }
    }

    return metric switch {
      SystemMetric.PowerLineStatus => online is { } mains ? (mains ? 1 : 0) : discharging ? 0 : 255,
      SystemMetric.BatteryChargeStatus => batteries == 0 ? 128 : capacity < 0 ? 255 : Charge(capacity) | (charging ? 8 : 0),
      SystemMetric.BatteryLifePercent => batteries == 0 || capacity < 0 ? 255 : capacity,
      SystemMetric.BatteryLifeRemaining => remaining,
      _ => -1,
    };
  }

  /// <summary>The Windows charge bits of a percentage: High above 66, Low below 33, Critical below 5 as well.</summary>
  private static int Charge(int percent) => percent > 66 ? 1 : percent < 5 ? 2 | 4 : percent < 33 ? 2 : 0;

  /// <summary>An amount over a rate, both in the kernel's micro units, as seconds.</summary>
  private static int? Hours(string supply, string amount, string rate)
      => Number(supply, amount) is { } now && Number(supply, rate) is { } per && per > 0 ? (int)(now * 3600L / per) : null;

  private static string? Text(string supply, string name) {
    try {
      var path = Path.Combine(supply, name);
      return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    } catch (IOException) {
      return null;
    } catch (UnauthorizedAccessException) {
      return null;
    }
  }

  private static int? Number(string supply, string name)
      => long.TryParse(Text(supply, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? (int)Math.Clamp(value, int.MinValue, int.MaxValue) : null;
}

internal static partial class GtkSystemInformationNative {
  private const string Gio = "libgio-2.0.so.0";

  [LibraryImport(Gio)]
  internal static partial nint g_network_monitor_get_default();

  [LibraryImport(Gio)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool g_network_monitor_get_network_available(nint monitor);
}
