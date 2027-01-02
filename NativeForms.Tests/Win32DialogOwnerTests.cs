using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #746 on real Win32: the owner's window owns each dialog shown with it, and is disabled while the dialog is up. A
/// timer that ticks inside the dialog's own loop looks and then cancels it. The print dialogs do the same on a thread
/// that is no STA (#1026), where <c>PrintDlgW</c> and <c>PrintDlgExW</c> called directly end the process.
/// </summary>
[TestFixture]
[NonParallelizable]
[Platform(Include = "Win", Reason = "Shows real Win32 dialogs.")]
[Apartment(ApartmentState.STA)]
internal sealed partial class Win32DialogOwnerTests {
  private const string _DialogClass = "#32770";
  private const uint _WM_COMMAND = 0x0111;
  private const int _IDOK = 1;
  private const int _IDCANCEL = 2;
  private const int _Quit = 0;
  private const uint _GW_OWNER = 4;

  [TestCase("colour")]
  [TestCase("font")]
  [TestCase("print")]
  [TestCase("print, Windows 2000 and later")]
  [TestCase("page setup")]
  [TestCase("open")]
  public void Given_an_owner_Then_its_window_owns_the_dialog_and_is_blocked(string name) => ShowAndClose(name, _IDCANCEL);

  [TestCase("print", _IDCANCEL)]
  [TestCase("print, Windows 2000 and later", _IDCANCEL)]
  [TestCase("page setup", _IDCANCEL)]
  [TestCase("print", _IDOK)]
  [TestCase("page setup", _IDOK)]
  [TestCase("print", _Quit)]
  [TestCase("print, Windows 2000 and later", _Quit)]
  [TestCase("page setup", _Quit)]
  [Apartment(ApartmentState.MTA)]
  public void Given_a_thread_that_is_no_STA_Then_the_dialog_opens_over_its_owner_and_answers(string name, int answer) => ShowAndClose(name, answer);

  [TestCase("print")]
  [TestCase("print, Windows 2000 and later")]
  [TestCase("page setup")]
  [Apartment(ApartmentState.MTA)]
  public void Given_a_thread_that_is_no_STA_and_no_owner_Then_the_dialog_opens_and_answers(string name) => ShowAndClose(name, _IDCANCEL, owned: false);

  /// <summary>COMDLG32 settles on a ComCtl32 with the first dialog of the process, here the print dialog's on its own thread.</summary>
  [Test]
  [Order(-1)]
  [Apartment(ApartmentState.MTA)]
  public void Given_a_print_dialog_was_the_first_on_a_thread_that_is_no_STA_Then_the_font_dialog_still_opens() {
    ShowAndClose("print", _IDCANCEL);
    ShowAndClose("font", _IDCANCEL);
  }

  private static CommonDialog Dialog(string name, IPlatformBackend backend) => name switch {
    "colour" => new ColorDialog(),
    "font" => new FontDialog(),
    "print" => new PrintDialog(),
    "page setup" => new PageSetupDialog { Document = new PrintDocument(backend) },
    "open" => new OpenFileDialog(),
    _ => new PrintDialog { UseEXDialog = true },
  };

  /// <summary>Shows the dialog over a form, looks at it from the form's thread and answers it with a button, or quits the application under it.</summary>
  private static void ShowAndClose(string name, int answer, bool owned = true) {
    var backend = new Win32Backend();
    if (name.StartsWith("p", StringComparison.Ordinal) && backend.Printing?.DefaultPrinterName is null)
      Assert.Ignore("Windows shows no print dialog without a printer.");

    var form = new Form { Text = "win32 dialog owner", Width = 400, Height = 300 };
    nint window = 0, owner = 0;
    var blocked = false;
    var enabled = false;
    var seen = false;
    var result = DialogResult.None;
    string? failure = null;

    var look = new Timer { Interval = 100 };
    look.Tick += (_, _) => {
      if (OwnDialog() is not (var shown and not 0))
        return;

      look.Stop();
      seen = true;
      owner = GetWindow(shown, _GW_OWNER);
      blocked = !IsWindowEnabled(window);
      if (answer == _Quit)
        backend.Quit();
      else
        PostMessageW(shown, _WM_COMMAND, answer, 0);
    };
    var start = new Timer { Interval = 100 };
    start.Tick += (_, _) => {
      start.Stop();
      try {
        window = form.Handle;
        using var dialog = Dialog(name, backend);
        look.Start();
        result = owned ? dialog.ShowDialog(form) : dialog.ShowDialog();
        enabled = IsWindowEnabled(window);
      } catch (Exception exception) {
        failure = exception.ToString();
      } finally {
        look.Stop();
        form.Close();
      }
    };
    start.Start();
    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(failure, Is.Null);
      Assert.That(seen, Is.True);
      Assert.That(window, Is.Not.EqualTo(IntPtr.Zero));
      if (owned) {
        Assert.That(owner, Is.EqualTo(window));
        Assert.That(blocked, Is.True, "the owner takes no input while the dialog is up");
      }

      Assert.That(enabled, Is.True, "the owner takes input again afterwards");
      Assert.That(result, Is.EqualTo(answer == _IDOK ? DialogResult.OK : DialogResult.Cancel));
      Assert.That(OwnDialog(), Is.EqualTo(IntPtr.Zero), "the dialog is gone");
    });
  }

  /// <summary>The visible dialog window of this process that no other dialog owns.</summary>
  private static nint OwnDialog() {
    for (nint dialog = 0; (dialog = FindWindowExW(0, dialog, _DialogClass, null)) != 0;) {
      _ = GetWindowThreadProcessId(dialog, out var process);
      if (process == (uint)Environment.ProcessId && IsWindowVisible(dialog))
        return dialog;
    }

    return 0;
  }

  [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
  private static partial nint FindWindowExW(nint parent, nint after, string className, string? title);

  [LibraryImport("user32.dll")]
  private static partial uint GetWindowThreadProcessId(nint window, out uint process);

  [LibraryImport("user32.dll")]
  private static partial nint GetWindow(nint window, uint relation);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool IsWindowVisible(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool IsWindowEnabled(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);
}
