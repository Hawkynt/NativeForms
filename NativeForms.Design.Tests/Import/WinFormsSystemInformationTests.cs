namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The SystemInformation members of #769, PowerStatus and OSFeature convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsSystemInformationTests {
  [Test]
  public void SystemInformation_settings_PowerStatus_and_OSFeature_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Main : Form {
          void Go() {
            int width = SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi) + SystemInformation.VerticalScrollBarArrowHeightForDpi(144);
            Size border = SystemInformation.GetBorderSizeForDpi(96);
            Font font = SystemInformation.GetMenuFontForDpi(120);
            bool effects = SystemInformation.UIEffectsEnabled && SystemInformation.IsDropShadowEnabled && SystemInformation.MenuAccessKeysUnderlined
              && SystemInformation.IsFontSmoothingEnabled && SystemInformation.IsMenuAnimationEnabled && SystemInformation.Network && SystemInformation.UserInteractive;
            Size caption = SystemInformation.CaptionButtonSize + SystemInformation.MinWindowTrackSize + SystemInformation.MaxWindowTrackSize;
            int focus = SystemInformation.HorizontalFocusThickness + SystemInformation.VerticalResizeBorderThickness + SystemInformation.CaretWidth + SystemInformation.MouseWheelScrollDelta;
            LeftRightAlignment popup = SystemInformation.PopupMenuAlignment;
            ArrangeStartingPosition start = SystemInformation.ArrangeStartingPosition;
            ArrangeDirection direction = SystemInformation.ArrangeDirection;
            BootMode boot = SystemInformation.BootMode;
            ScreenOrientation orientation = SystemInformation.ScreenOrientation;
            PowerStatus power = SystemInformation.PowerStatus;
            if (power.PowerLineStatus == PowerLineStatus.Offline && (power.BatteryChargeStatus & BatteryChargeStatus.Low) != 0)
              Text = power.BatteryLifePercent.ToString() + power.BatteryLifeRemaining + power.BatteryFullLifetime;
            bool layered = OSFeature.Feature.IsPresent(OSFeature.LayeredWindows) && OSFeature.IsPresent(SystemParameter.DropShadow)
              && FeatureSupport.IsPresent("System.Windows.Forms.OSFeature", "Themes") && OSFeature.Feature.GetVersionPresent(OSFeature.Themes) != null;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("SystemInformation.PowerStatus"), result.Files["Main.cs"]);
  }
}
