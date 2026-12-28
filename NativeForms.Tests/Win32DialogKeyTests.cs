using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The dialog keys and clicks of the native controls on real Win32 windows (#1061): the messages of a key or a click are
/// posted to the window with the focus, and the toolkit's own loop delivers them.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class Win32DialogKeyTests {
  private NativeDialogKeyScenario? _scenario;

  [OneTimeSetUp]
  public void RunTheFormOnce() {
    if (!OperatingSystem.IsWindows())
      return;

    _scenario = new() {
      Press = Press,
      Click = Click,
      OpenList = static combo => ((ComboBox)combo).DroppedDown = true,
      ShowsChecked = static control => NativeMethods.SendMessageW(control.Handle, NativeMethods.BM_GETCHECK, 0, 0) != NativeMethods.BST_UNCHECKED,
    };
    var thread = new Thread(() => _scenario.Run(static form => Application.Run(form, new Win32Backend()))) { IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join(TimeSpan.FromSeconds(60));
  }

  /// <summary>
  /// Posts the key to the window with the focus, and its release, once the character the loop makes of it was handled, to
  /// the window that has the focus then, as typed keys come. A modifier is held through the thread's key state for as long as the
  /// messages are on their way, which is until the next step.
  /// </summary>
  private static void Press(Keys key) {
    var alt = (key & Keys.Alt) != 0;
    Hold((key & Keys.Shift) != 0);
    var focus = GetFocus();
    var code = (nint)(int)(key & Keys.KeyCode);
    nint context = alt ? 1 << 29 : 0;
    NativeMethods.PostMessageW(focus, alt ? 0x0104u : NativeMethods.WM_KEYDOWN, code, 1 | context);
    var release = new Timer { Interval = 1 }; // the queue hands out a timer only when no posted message is left, so behind the character
    release.Tick += (_, _) => {
      release.Dispose();
      NativeMethods.PostMessageW(GetFocus(), alt ? 0x0105u : NativeMethods.WM_KEYUP, code, 1 | context | unchecked((nint)(int)0xC0000000));
    };
    release.Start();
  }

  private static unsafe void Hold(bool shift) {
    var keys = stackalloc byte[256];
    GetKeyboardState(keys);
    keys[0x10] = shift ? (byte)0x80 : (byte)0;
    SetKeyboardState(keys);
  }

  private static void Click(Control control) {
    Hold(false);
    var middle = (nint)(((control.Height / 2) << 16) | 12);
    NativeMethods.PostMessageW(control.Handle, NativeMethods.WM_LBUTTONDOWN, 1, middle);
    NativeMethods.PostMessageW(control.Handle, NativeMethods.WM_LBUTTONUP, 0, middle);
  }

  private static IEnumerable<TestCaseData> Cases()
    => NativeDialogKeyScenario.Expected.Select(static e => new TestCaseData(e.Step, e.Expected).SetArgDisplayNames(e.Step));

  [TestCaseSource(nameof(Cases))]
  public void A_native_control_does_what_Windows_Forms_does(string step, string expected) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Works in real Win32 windows.");

    Assert.That(_scenario!.Seen(step), Is.EqualTo(expected));
  }

  [LibraryImport("user32.dll")]
  private static partial nint GetFocus();

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static unsafe partial bool GetKeyboardState(byte* keys);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static unsafe partial bool SetKeyboardState(byte* keys);
}
