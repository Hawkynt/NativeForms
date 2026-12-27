using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #746 on real Win32: the owner's window owns each dialog shown with it, and is disabled while the dialog is up. A
/// timer that ticks inside the dialog's own loop looks and then cancels it. On an STA thread, which the print dialogs
/// need: <c>PrintDlgW</c> and <c>PrintDlgExW</c> end the process with an access violation on an MTA one.
/// </summary>
[TestFixture]
[NonParallelizable]
[Platform(Include = "Win", Reason = "Shows real Win32 dialogs.")]
[Apartment(ApartmentState.STA)]
internal sealed partial class Win32DialogOwnerTests {
  private const string _DialogClass = "#32770";
  private const uint _WM_COMMAND = 0x0111;
  private const nint _IDCANCEL = 2;
  private const uint _GW_OWNER = 4;

  [TestCase("colour")]
  [TestCase("font")]
  [TestCase("print")]
  [TestCase("print, Windows 2000 and later")]
  [TestCase("page setup")]
  [TestCase("open")]
  public void Given_an_owner_Then_its_window_owns_the_dialog_and_is_blocked(string name) {
    var backend = new Win32Backend();
    if (name.StartsWith("p", StringComparison.Ordinal) && backend.Printing?.DefaultPrinterName is null)
      Assert.Ignore("Windows shows no print dialog without a printer.");

    var form = new Form { Text = "win32 dialog owner", Width = 400, Height = 300 };
    nint window = 0, owner = 0;
    var blocked = false;
    string? failure = null;

    var look = new Timer { Interval = 100 };
    look.Tick += (_, _) => {
      if (OwnDialog() is not (var shown and not 0))
        return;

      look.Stop();
      owner = GetWindow(shown, _GW_OWNER);
      blocked = !IsWindowEnabled(window);
      PostMessageW(shown, _WM_COMMAND, _IDCANCEL, 0);
    };
    var start = new Timer { Interval = 100 };
    start.Tick += (_, _) => {
      start.Stop();
      try {
        window = form.Handle;
        using CommonDialog dialog = name switch {
          "colour" => new ColorDialog(),
          "font" => new FontDialog(),
          "print" => new PrintDialog(),
          "page setup" => new PageSetupDialog { Document = new PrintDocument(backend) },
          "open" => new OpenFileDialog(),
          _ => new PrintDialog { UseEXDialog = true },
        };
        look.Start();
        dialog.ShowDialog(form);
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
      Assert.That(window, Is.Not.EqualTo(nint.Zero));
      Assert.That(owner, Is.EqualTo(window));
      Assert.That(blocked, Is.True, "the owner takes no input while the dialog is up");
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
