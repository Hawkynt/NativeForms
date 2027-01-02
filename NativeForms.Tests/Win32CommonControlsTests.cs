using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #602 on a real desktop: the test host ships no Common-Controls manifest, exactly like a converted
/// application, and still the backend's stock controls are the themed ComCtl32 version 6 ones. Off
/// Windows the fixture reports itself as ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe partial class Win32CommonControlsTests {
  /// <summary>Asks a button for the size that fits its content; only the version 6 button answers.</summary>
  private const uint BCM_GETIDEALSIZE = 0x1601;

  [LibraryImport("user32.dll")]
  private static partial nint SendMessageW(nint hwnd, uint msg, nint wParam, NativeMethods.SIZE* lParam);

  [SetUp]
  public void RequireWindows() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts real Win32 controls.");
  }

  [Test]
  public void Given_no_application_manifest_when_a_button_is_created_then_it_is_the_themed_common_control() {
    var form = new Form { Text = "common controls", Size = new Size(240, 120) };
    var button = new Button { Bounds = new Rectangle(10, 10, 120, 28), Text = "themed" };
    form.Controls.Add(button);

    nint answer = 0;
    NativeMethods.SIZE ideal = default;
    string? failure = null;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        var size = new NativeMethods.SIZE();
        answer = SendMessageW(((Win32ControlPeer)button.Peer!).Handle, BCM_GETIDEALSIZE, 0, &size);
        ideal = size;
      } catch (Exception ex) {
        failure = ex.ToString();
      } finally {
        form.Close();
      }
    };
    timer.Start();
    Application.Run(form, new Win32Backend());

    Assert.Multiple(() => {
      Assert.That(failure, Is.Null);
      Assert.That(Win32CommonControls.IsAvailable, Is.True, "the activation context over shell32's manifest");
      Assert.That(answer, Is.Not.EqualTo((nint)0), "BCM_GETIDEALSIZE: a ComCtl32 version 6 button");
      Assert.That(ideal.cx, Is.GreaterThan(0));
      Assert.That(Win32VisualStyles.ComCtlMajorVersion(), Is.EqualTo(6));
    });
  }

  [Test]
  public void Given_a_second_ui_thread_when_it_builds_a_backend_then_that_thread_is_bound_too() {
    nint answer = 0;
    string? failure = null;
    var thread = new Thread(() => {
      try {
        _ = new Win32Backend();
        var hwnd = NativeMethods.CreateWindowExW(0, "BUTTON", "probe", 0, 0, 0, 100, 30, 0, 0, 0, 0);
        try {
          var size = new NativeMethods.SIZE();
          answer = SendMessageW(hwnd, BCM_GETIDEALSIZE, 0, &size);
        } finally {
          NativeMethods.DestroyWindow(hwnd);
        }
      } catch (Exception ex) {
        failure = ex.ToString();
      }
    });
    if (OperatingSystem.IsWindows())
      thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    Assert.Multiple(() => {
      Assert.That(failure, Is.Null);
      Assert.That(answer, Is.Not.EqualTo((nint)0), "the new thread's BUTTON is the version 6 one");
    });
  }
}
