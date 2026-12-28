using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The dialog keys and clicks of the native controls on real GTK widgets (#1061): keys go through the GDK queue as typed
/// ones do. Without a display the fixture reports itself as ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkDialogKeyTests {
  private static NativeDialogKeyScenario? _scenario;

  private static bool Applies => OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"));

  [OneTimeSetUp]
  public void RunTheFormOnce() {
    if (!Applies)
      return;

    _scenario = new() {
      Press = Press,
      Click = control => GtkDropDownHostedControlTests.Press(control, new(12, control.Height / 2)),
      ClicksAtOnce = true,
      ShowsChecked = control => gtk_toggle_button_get_active(control.Handle) != 0,
    };
    _scenario.Run(static form => Application.Run(form, new GtkBackend()));
  }

  private static void Press(Keys key) {
    var strokes = new List<KeyStroke>();
    if ((key & Keys.Shift) != 0)
      strokes.Add(new(Keys.ShiftKey, true));
    if ((key & Keys.Alt) != 0)
      strokes.Add(new(Keys.Menu, true));
    strokes.Add(new(key & Keys.KeyCode, true));
    strokes.Add(new(key & Keys.KeyCode, false));
    if ((key & Keys.Alt) != 0)
      strokes.Add(new(Keys.Menu, false));
    if ((key & Keys.Shift) != 0)
      strokes.Add(new(Keys.ShiftKey, false));
    Assert.That(Application.Current!.SendKeys(CollectionsMarshal.AsSpan(strokes)), Is.True, $"{key} was not sent");
  }

  private static IEnumerable<TestCaseData> Cases()
    => NativeDialogKeyScenario.Expected.Select(static e => new TestCaseData(e.Step, e.Expected).SetArgDisplayNames(e.Step));

  [TestCaseSource(nameof(Cases))]
  public void A_native_control_does_what_Windows_Forms_does(string step, string expected) {
    if (!Applies)
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    Assert.That(_scenario!.Seen(step), Is.EqualTo(expected));
  }

  [LibraryImport("libgtk-3.so.0")]
  private static partial int gtk_toggle_button_get_active(nint button);
}
