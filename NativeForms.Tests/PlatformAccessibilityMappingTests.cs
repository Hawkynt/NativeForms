using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// PRD §8 / #269: every Windows Forms role and state an accessible object can report reaches the platform's own
/// vocabulary — an ATK role and state on GTK, a UIA control type on Windows — instead of falling back to "unknown".
/// The numbers are each platform's ABI (ATK checked with <c>atk_role_get_name</c>/<c>atk_state_type_get_name</c>,
/// UIA from <c>UIAutomationClient.h</c>).
/// </summary>
[TestFixture]
public sealed partial class PlatformAccessibilityMappingTests {
  [TestCase(AccessibleRole.Alert, 2)]
  [TestCase(AccessibleRole.Animation, 3)]
  [TestCase(AccessibleRole.Application, 73)]
  [TestCase(AccessibleRole.Chart, 78)]
  [TestCase(AccessibleRole.Clock, 28)]
  [TestCase(AccessibleRole.Dial, 15)]
  [TestCase(AccessibleRole.Dialog, 16)]
  [TestCase(AccessibleRole.Document, 80)]
  [TestCase(AccessibleRole.Equation, 111)]
  [TestCase(AccessibleRole.ToolTip, 63)]
  [TestCase(AccessibleRole.MenuPopup, 32)]
  [TestCase(AccessibleRole.PropertyPage, 82)]
  [TestCase(AccessibleRole.Separator, 49)]
  [TestCase(AccessibleRole.SpinButton, 52)]
  [TestCase(AccessibleRole.StatusBar, 53)]
  [TestCase(AccessibleRole.TitleBar, 102)]
  [TestCase(AccessibleRole.WhiteSpace, 20)]
  public void A_role_reaches_ATK_as_its_counterpart(AccessibleRole role, int atkRole)
      => Assert.That(GtkControlPeer.AtkRoleOf(role), Is.EqualTo(atkRole));

  [TestCase(AccessibleRole.Animation, 50006)]
  [TestCase(AccessibleRole.Dialog, 50032)]
  [TestCase(AccessibleRole.Document, 50030)]
  [TestCase(AccessibleRole.Grip, 50027)]
  [TestCase(AccessibleRole.ToolTip, 50022)]
  [TestCase(AccessibleRole.MenuPopup, 50009)]
  [TestCase(AccessibleRole.Separator, 50038)]
  [TestCase(AccessibleRole.SpinButton, 50016)]
  [TestCase(AccessibleRole.StatusBar, 50017)]
  [TestCase(AccessibleRole.TitleBar, 50037)]
  [TestCase(AccessibleRole.Dial, 50015)]
  public void A_role_reaches_UIA_as_its_control_type(AccessibleRole role, int controlType)
      => Assert.That(Win32UiaProvider.ControlTypeOf(role, isRoot: false), Is.EqualTo(controlType));

  [Test]
  public void A_role_without_a_counterpart_stays_a_custom_part_or_a_pane()
      => Assert.Multiple(() => {
        Assert.That(Win32UiaProvider.ControlTypeOf(AccessibleRole.Sound, isRoot: false), Is.EqualTo(50025));
        Assert.That(Win32UiaProvider.ControlTypeOf(AccessibleRole.Sound, isRoot: true), Is.EqualTo(50033));
      });

  [TestCase(AccessibleEvent.Focus, true)]
  [TestCase(AccessibleEvent.ValueChange, true)]
  [TestCase(AccessibleEvent.SelectionAdd, true)]
  [TestCase(AccessibleEvent.AcceleratorChange, true)]
  [TestCase(AccessibleEvent.Show, false)]
  [TestCase(AccessibleEvent.SystemAlert, false)]
  public void An_event_UIA_has_is_raised_through_UIA_the_rest_as_a_WinEvent(AccessibleEvent kind, bool raisedAsUia)
      => Assert.That(Win32UiaProvider.RaisesAsUia(kind), Is.EqualTo(raisedAsUia));

  [TestCase(AccessibleStates.Busy, 3)]
  [TestCase(AccessibleStates.Pressed, 18)]
  [TestCase(AccessibleStates.Sizeable, 19)]
  [TestCase(AccessibleStates.Default, 36)]
  [TestCase(AccessibleStates.Animated, 37)]
  [TestCase(AccessibleStates.Traversed, 38)]
  [TestCase(AccessibleStates.HasPopup, 40)]
  public void A_state_reaches_ATK(AccessibleStates state, int atkState) {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("ATK is only exercised on Linux.");

    nint set;
    try {
      set = atk_state_set_new();
    } catch (DllNotFoundException) {
      Assert.Ignore("ATK is not installed.");
      return;
    }

    try {
      GtkAccessibility.AddStates(set, state, element: false);
      Assert.That(atk_state_set_contains_state(set, atkState), Is.Not.Zero);
    } finally {
      g_object_unref(set);
    }
  }

  private const string Atk = "libatk-1.0.so.0";
  [LibraryImport(Atk)] private static partial nint atk_state_set_new();
  [LibraryImport(Atk)] private static partial int atk_state_set_contains_state(nint set, int type);
  [LibraryImport("libgobject-2.0.so.0")] private static partial void g_object_unref(nint @object);
}
