using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The rest of WinForms' SystemInformation (#769) on the headless backend: the metrics and settings ask the backend and
/// fall back to the Windows defaults, the ForDpi members scale, and the power status, OSFeature and the Linux power
/// supply reader answer as WinForms does.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class SystemInformationSettingsTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static HeadlessBackend Register() {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);
    return backend;
  }

  [Test]
  public void Settings_ask_the_backend() {
    var backend = Register();
    backend.Metrics[SystemMetric.DropShadow] = 0;
    backend.Metrics[SystemMetric.CaretWidth] = 3;
    backend.Metrics[SystemMetric.KeyboardCues] = 1;
    backend.Metrics[SystemMetric.MenuDropAlignment] = 1;
    backend.Metrics[SystemMetric.Arrange] = 2 | 4;
    backend.Metrics[SystemMetric.CaptionButtonWidth] = 40;
    backend.Metrics[SystemMetric.ScreenOrientation] = 1;
    backend.Metrics[SystemMetric.BootMode] = 2;

    Assert.Multiple(() => {
      Assert.That(SystemInformation.IsDropShadowEnabled, Is.False);
      Assert.That(SystemInformation.CaretWidth, Is.EqualTo(3));
      Assert.That(SystemInformation.MenuAccessKeysUnderlined, Is.True);
      Assert.That(SystemInformation.PopupMenuAlignment, Is.EqualTo(LeftRightAlignment.Left));
      Assert.That(SystemInformation.ArrangeStartingPosition, Is.EqualTo(ArrangeStartingPosition.TopLeft));
      Assert.That(SystemInformation.ArrangeDirection, Is.EqualTo(ArrangeDirection.Up));
      Assert.That(SystemInformation.CaptionButtonSize, Is.EqualTo(new Size(40, 22)));
      Assert.That(SystemInformation.ScreenOrientation, Is.EqualTo(ScreenOrientation.Angle90));
      Assert.That(SystemInformation.BootMode, Is.EqualTo(BootMode.FailSafeWithNetwork));
    });
  }

  [Test]
  public void Unreported_settings_are_the_Windows_defaults() {
    Register();

    Assert.Multiple(() => {
      Assert.That(SystemInformation.IsDropShadowEnabled, Is.True);
      Assert.That(SystemInformation.IsMenuAnimationEnabled, Is.True);
      Assert.That(SystemInformation.IsKeyboardPreferred, Is.False);
      Assert.That(SystemInformation.MenuAccessKeysUnderlined, Is.False);
      Assert.That(SystemInformation.FontSmoothingContrast, Is.EqualTo(1200));
      Assert.That(SystemInformation.FontSmoothingType, Is.EqualTo(2));
      Assert.That(SystemInformation.MinimumWindowSize, Is.EqualTo(new Size(136, 39)));
      Assert.That(SystemInformation.MenuCheckSize, Is.EqualTo(new Size(15, 15)));
      Assert.That(SystemInformation.IconSpacingSize, Is.EqualTo(new Size(75, 75)));
      Assert.That(SystemInformation.MouseSpeed, Is.EqualTo(10));
      Assert.That(SystemInformation.MouseWheelScrollDelta, Is.EqualTo(120));
      Assert.That(SystemInformation.ArrangeStartingPosition, Is.EqualTo(ArrangeStartingPosition.Hide));
      Assert.That(SystemInformation.PopupMenuAlignment, Is.EqualTo(LeftRightAlignment.Right));
      Assert.That(SystemInformation.ScreenOrientation, Is.EqualTo(ScreenOrientation.Angle0));
      Assert.That(SystemInformation.Network, Is.True);
      Assert.That(SystemInformation.HorizontalResizeBorderThickness, Is.EqualTo(SystemInformation.FrameBorderSize.Width));
      Assert.That(SystemInformation.ToolWindowCaptionButtonSize, Is.EqualTo(SystemInformation.SmallCaptionButtonSize));
      Assert.That(SystemInformation.UserInteractive, Is.EqualTo(Environment.UserInteractive));
      Assert.That(SystemInformation.MaxWindowTrackSize.Width, Is.EqualTo(SystemInformation.VirtualScreen.Width + (2 * SystemInformation.FrameBorderSize.Width)));
    });
  }

  [Test]
  public void The_ForDpi_members_scale_the_value_at_the_displays_dpi() {
    var backend = Register();
    backend.DpiScale = 2;
    backend.Metrics[SystemMetric.VerticalScrollBarWidth] = 34;

    Assert.Multiple(() => {
      Assert.That(SystemInformation.GetVerticalScrollBarWidthForDpi(96), Is.EqualTo(17));
      Assert.That(SystemInformation.GetVerticalScrollBarWidthForDpi(144), Is.EqualTo(26));
      Assert.That(SystemInformation.GetHorizontalScrollBarHeightForDpi(192), Is.EqualTo(34), "the 96-DPI default scaled");
      Assert.That(SystemInformation.GetBorderSizeForDpi(192), Is.EqualTo(new Size(2, 2)));
      Assert.That(SystemInformation.GetMenuFontForDpi(192), Is.EqualTo(SystemInformation.MenuFont));
    });
  }

  [Test]
  public void PowerStatus_reads_the_backend_or_reports_unknown() {
    var backend = Register();

    Assert.Multiple(() => {
      Assert.That(SystemInformation.PowerStatus.PowerLineStatus, Is.EqualTo(PowerLineStatus.Unknown));
      Assert.That(SystemInformation.PowerStatus.BatteryChargeStatus, Is.EqualTo(BatteryChargeStatus.Unknown));
      Assert.That(SystemInformation.PowerStatus.BatteryLifeRemaining, Is.EqualTo(-1));
    });

    backend.Metrics[SystemMetric.PowerLineStatus] = 0;
    backend.Metrics[SystemMetric.BatteryChargeStatus] = 2;
    backend.Metrics[SystemMetric.BatteryLifePercent] = 25;
    backend.Metrics[SystemMetric.BatteryLifeRemaining] = 3600;

    Assert.Multiple(() => {
      Assert.That(SystemInformation.PowerStatus.PowerLineStatus, Is.EqualTo(PowerLineStatus.Offline));
      Assert.That(SystemInformation.PowerStatus.BatteryChargeStatus, Is.EqualTo(BatteryChargeStatus.Low));
      Assert.That(SystemInformation.PowerStatus.BatteryLifePercent, Is.EqualTo(0.25f));
      Assert.That(SystemInformation.PowerStatus.BatteryLifeRemaining, Is.EqualTo(3600));
    });
  }

  [Test]
  public void OSFeature_answers_by_object_by_name_and_by_system_parameter() {
    var backend = Register();
    backend.Metrics[SystemMetric.DropShadow] = 1;

    Assert.Multiple(() => {
      Assert.That(OSFeature.Feature.IsPresent(OSFeature.LayeredWindows), Is.True);
      Assert.That(OSFeature.Feature.GetVersionPresent(OSFeature.Themes), Is.EqualTo(new Version(0, 0, 0, 0)));
      Assert.That(OSFeature.Feature.IsPresent(new object()), Is.False);
      Assert.That(OSFeature.Feature.IsPresent(OSFeature.Themes, new Version(1, 0)), Is.False);
      Assert.That(FeatureSupport.IsPresent("System.Windows.Forms.OSFeature", "LayeredWindows"), Is.True);
      Assert.That(FeatureSupport.IsPresent("System.Windows.Forms.OSFeature, System.Windows.Forms", "Themes", new Version(0, 0)), Is.True);
      Assert.That(FeatureSupport.GetVersionPresent("Some.Other", "Feature"), Is.Null);
      Assert.That(OSFeature.IsPresent(SystemParameter.DropShadow), Is.True);
      Assert.That(OSFeature.IsPresent(SystemParameter.FlatMenu), Is.False, "the headless backend does not report it");
    });
  }

  [Test]
  public void The_enums_carry_the_windows_forms_values() => Assert.Multiple(() => {
    Assert.That((int)ArrangeStartingPosition.Hide, Is.EqualTo(8));
    Assert.That((int)ArrangeDirection.Down, Is.EqualTo(4));
    Assert.That((int)BatteryChargeStatus.NoSystemBattery, Is.EqualTo(128));
    Assert.That((int)PowerLineStatus.Unknown, Is.EqualTo(255));
    Assert.That((int)SystemParameter.HorizontalFocusThicknessMetric, Is.EqualTo(10));
    Assert.That((int)SecurityIDType.Computer, Is.EqualTo(9));
    Assert.That((int)ScreenOrientation.Angle270, Is.EqualTo(3));
  });

  // --- The Linux power supplies -----------------------------------------------------------------

  private string _root = "";

  private void Supply(string name, params (string File, string Text)[] files) {
    var folder = Path.Combine(_root, name);
    Directory.CreateDirectory(folder);
    foreach (var (file, text) in files)
      File.WriteAllText(Path.Combine(folder, file), text + "\n");
  }

  [SetUp]
  public void MakeRoot() => Directory.CreateDirectory(_root = Path.Combine(TestContext.CurrentContext.WorkDirectory, "power-" + Guid.NewGuid().ToString("N")));

  [TearDown]
  public void DropRoot() => Directory.Delete(_root, recursive: true);

  [Test]
  public void A_discharging_laptop_battery_reads_as_on_battery_with_its_charge_and_time() {
    Supply("AC", ("type", "Mains"), ("online", "0"));
    Supply("BAT0", ("type", "Battery"), ("present", "1"), ("status", "Discharging"), ("capacity", "20"), ("energy_now", "20000000"), ("power_now", "10000000"));

    Assert.Multiple(() => {
      Assert.That(LinuxPowerSupply.Read(SystemMetric.PowerLineStatus, _root), Is.EqualTo(0));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryChargeStatus, _root), Is.EqualTo(2));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryLifePercent, _root), Is.EqualTo(20));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryLifeRemaining, _root), Is.EqualTo(7200));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryFullLifetime, _root), Is.EqualTo(-1));
    });
  }

  [Test]
  public void A_charging_battery_on_mains_reads_online_and_charging() {
    Supply("AC", ("type", "Mains"), ("online", "1"));
    Supply("BAT0", ("type", "Battery"), ("status", "Charging"), ("capacity", "80"));

    Assert.Multiple(() => {
      Assert.That(LinuxPowerSupply.Read(SystemMetric.PowerLineStatus, _root), Is.EqualTo(1));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryChargeStatus, _root), Is.EqualTo(1 | 8));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryLifeRemaining, _root), Is.EqualTo(-1));
    });
  }

  [Test]
  public void A_desktop_without_a_battery_reports_no_system_battery() {
    Supply("AC", ("type", "Mains"), ("online", "1"));

    Assert.Multiple(() => {
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryChargeStatus, _root), Is.EqualTo(128));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.BatteryLifePercent, _root), Is.EqualTo(255));
      Assert.That(LinuxPowerSupply.Read(SystemMetric.PowerLineStatus, Path.Combine(_root, "missing")), Is.Null);
    });
  }
}
