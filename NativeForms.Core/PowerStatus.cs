namespace Hawkynt.NativeForms;

/// <summary>
/// The system's power state, as WinForms' <c>PowerStatus</c> (<see cref="SystemInformation.PowerStatus"/>): each
/// property asks the backend when it is read — <c>GetSystemPowerStatus</c> on Win32, the kernel's
/// <c>/sys/class/power_supply</c> on Linux, <c>IOPSGetTimeRemainingEstimate</c> on macOS — and reports
/// <see cref="PowerLineStatus.Unknown"/>, <see cref="BatteryChargeStatus.Unknown"/> or -1 where the platform does not tell.
/// </summary>
public sealed class PowerStatus {
  internal static readonly PowerStatus Instance = new();

  private PowerStatus() { }

  /// <summary>Whether the system runs on mains power.</summary>
  public PowerLineStatus PowerLineStatus => (PowerLineStatus)SystemInformation.Metric(SystemMetric.PowerLineStatus);

  /// <summary>The battery's charge.</summary>
  public BatteryChargeStatus BatteryChargeStatus => (BatteryChargeStatus)SystemInformation.Metric(SystemMetric.BatteryChargeStatus);

  /// <summary>The battery's run time when full, in seconds, or -1 when unknown.</summary>
  public int BatteryFullLifetime => SystemInformation.Metric(SystemMetric.BatteryFullLifetime);

  /// <summary>The battery's charge as a fraction, 0 to 1; 2.55 when unknown, as WinForms reports it.</summary>
  public float BatteryLifePercent => SystemInformation.Metric(SystemMetric.BatteryLifePercent) / 100f;

  /// <summary>The battery's remaining run time, in seconds, or -1 when unknown.</summary>
  public int BatteryLifeRemaining => SystemInformation.Metric(SystemMetric.BatteryLifeRemaining);
}
