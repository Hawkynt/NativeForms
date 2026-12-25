using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Win32 task dialog: the <c>TASKDIALOGCONFIG</c> layout <c>commctrl.h</c> packs to one byte, the common
/// button flags, and on Windows a real <c>TaskDialogIndirect</c> driven through a page's whole life.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class Win32TaskDialogTests {
  [Test]
  public void The_config_and_button_structures_have_the_packed_sizes_of_commctrl_h() {
    if (IntPtr.Size != 8)
      Assert.Ignore("The sizes are the 64-bit ones.");

    Assert.Multiple(() => {
      Assert.That(Unsafe.SizeOf<NativeMethods.TASKDIALOGCONFIG>(), Is.EqualTo(160));
      Assert.That(Unsafe.SizeOf<NativeMethods.TASKDIALOG_BUTTON>(), Is.EqualTo(12));
    });
  }

  [TestCase(1, 0x0001)]
  [TestCase(2, 0x0008)]
  [TestCase(3, 0x00010000)]
  [TestCase(4, 0x0010)]
  [TestCase(5, 0x00020000)]
  [TestCase(6, 0x0002)]
  [TestCase(7, 0x0004)]
  [TestCase(8, 0x0020)]
  [TestCase(9, 0x00100000)]
  [TestCase(10, 0x00040000)]
  [TestCase(11, 0x00080000)]
  public void Each_standard_result_has_its_common_button_flag(int result, int flag)
      => Assert.That(Win32TaskDialogPeer.CommonButtonFlag(result), Is.EqualTo(flag));

  [Test]
  public void A_real_task_dialog_shows_updates_navigates_and_returns_the_pressed_button() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Shows a real Win32 task dialog.");

    var log = new List<string>();
    string? failure = null;
    TaskDialogButton? result = null;
    var usedNative = false;
    var binding = "";

    var next = new TaskDialogCommandLinkButton("&Next", "Shows the second page") { AllowCloseDialog = true };
    var two = new TaskDialogRadioButton("Two");
    var first = new TaskDialogPage {
      Caption = "Task dialog test",
      Heading = "First",
      Text = "Text",
      Icon = TaskDialogIcon.Information,
      Buttons = { next, TaskDialogButton.Cancel },
      RadioButtons = { new TaskDialogRadioButton("One") { Checked = true }, two },
      Verification = "Remember",
      ProgressBar = new TaskDialogProgressBar(TaskDialogProgressBarState.Marquee),
      Expander = new TaskDialogExpander("Details"),
      Footnote = "Foot",
    };
    var close = TaskDialogButton.Close;
    var second = new TaskDialogPage { Heading = "Second", Buttons = { close } };
    next.Click += (_, _) => {
      log.Add("next Click");
      first.Navigate(second);
    };
    two.CheckedChanged += (_, _) => log.Add($"two {two.Checked}");
    first.Verification.CheckedChanged += (_, _) => log.Add($"verification {first.Verification.Checked}");
    first.Created += (_, _) => {
      log.Add("first Created");
      usedNative = Win32TaskDialogPeer.IsAvailable;
      binding = $"activation context {Win32CommonControls.IsAvailable}, ComCtl32 {Win32VisualStyles.ComCtlMajorVersion()}, "
        + $"export {NativeMethods.GetProcAddress(NativeMethods.LoadLibraryW("comctl32.dll"), "TaskDialogIndirect") != 0}";
      first.Heading = "First, updated";
      first.Text = "Text, updated";
      first.ProgressBar!.State = TaskDialogProgressBarState.Normal;
      first.ProgressBar.Value = 50;
      two.Checked = true;
      first.Verification!.Checked = true;
      next.ShowShieldIcon = true;
      next.PerformClick();
    };
    first.Destroyed += (_, _) => log.Add("first Destroyed");
    second.Created += (_, _) => {
      log.Add("second Created");
      close.PerformClick();
    };
    second.Destroyed += (_, _) => log.Add("second Destroyed");

    var form = new Form { Text = "owner", Size = new(400, 300) };
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        TaskDialog.UseOwnerDrawn = false;
        result = TaskDialog.ShowDialog(form, first);
      } catch (Exception e) {
        failure = e.ToString();
      } finally {
        TaskDialog.UseOwnerDrawn = null;
      }

      form.Close();
    };
    timer.Start();
    Application.Run(form, new Win32Backend());

    Assert.That(failure, Is.Null);
    TestContext.Out.WriteLine(string.Join(", ", log));
    Assert.Multiple(() => {
      Assert.That(usedNative, $"TaskDialogIndirect is available once ComCtl32 version 6 is bound ({binding})");
      Assert.That(result, Is.SameAs(close));
      Assert.That(log, Is.EqualTo(new[] {
        "first Created", "two True", "verification True", "next Click", "first Destroyed", "second Created", "second Destroyed",
      }));
    });
  }
}
