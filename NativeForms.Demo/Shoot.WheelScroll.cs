using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Demo;

// The wheel over a platform push button scrolls the panel or form around it (#549). The turn is handed to the button
// itself, so what is checked is the platform's own way up from a control with no use for it: DefWindowProc on
// Windows, the responder chain on macOS.
internal static partial class Shoot {
  [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
  private static partial nint SendWheel(nint window, uint message, nint keysAndDelta, nint screenPoint);

  /// <summary>Turns the wheel over a button in a form and over one in a panel of it, notes what scrolled and counts the failures.</summary>
  public static void WheelScroll(Form owner, Action<string> note, ref int failures) {
    using var form = new Form { Text = "NativeForms - wheel", Bounds = new(140, 140, 400, 300), AutoScroll = true };
    var button = new Button { Text = "in the form", Bounds = new(10, 10, 110, 30), UseNativeWidget = true };
    var panel = new Panel { Bounds = new(150, 10, 200, 200), AutoScroll = true };
    var nested = new Button { Text = "in the panel", Bounds = new(10, 10, 110, 30), UseNativeWidget = true };
    panel.Controls.AddRange(nested, new Label { Bounds = new(0, 1500, 20, 20) });
    form.Controls.AddRange(button, panel, new Label { Bounds = new(0, 1500, 20, 20) });
    form.Show(owner);

    TurnWheel(button);
    var first = (Form: form.AutoScrollPosition.Y, Panel: panel.AutoScrollPosition.Y);
    TurnWheel(nested);
    var second = (Form: form.AutoScrollPosition.Y, Panel: panel.AutoScrollPosition.Y);
    var native = button.IsNativeWidget && nested.IsNativeWidget;
    form.Close();

    var passed = native && first is { Form: < 0, Panel: 0 } && second.Form == first.Form && second.Panel < 0;
    if (!passed)
      ++failures;

    note($"  wheel over a button: {(passed ? "scrolls the form, and in a panel the panel" : "FAILED")} (native {native}, {first}, then {second})");
  }

  /// <summary>One notch towards the user, delivered to the control's own window or view.</summary>
  private static void TurnWheel(Control control) {
    if (OperatingSystem.IsWindows()) {
      var at = control.PointToScreen(new(5, 5));
      SendWheel(control.Handle, 0x020A, -120 << 16, (at.Y << 16) | (at.X & 0xFFFF)); // WM_MOUSEWHEEL
      return;
    }

    ShootInputMac.Scroll(control.Handle);
  }
}
