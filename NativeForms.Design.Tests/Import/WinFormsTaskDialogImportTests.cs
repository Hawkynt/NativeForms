namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The WinForms task dialog API keeps its shape, so code using it converts by namespace alone (#589).</summary>
[TestFixture]
internal sealed class WinFormsTaskDialogImportTests {
  [Test]
  public void Task_dialog_pages_buttons_and_events_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Prompts.cs"] = """
        using System;
        using System.Windows.Forms;
        class Prompts : Form {
          void Confirm() {
            var page = new TaskDialogPage {
              Caption = "Database",
              Heading = "Are you sure you want to stop?",
              Text = "Stopping might leave the database corrupted.",
              Icon = TaskDialogIcon.Warning,
              AllowCancel = true,
              Verification = new TaskDialogVerificationCheckBox { Text = "Do not show again" },
              Buttons = { TaskDialogButton.Yes, TaskDialogButton.No },
              DefaultButton = TaskDialogButton.No,
            };
            if (TaskDialog.ShowDialog(this, page) == TaskDialogButton.Yes && page.Verification.Checked)
              Console.WriteLine("stop");
          }

          void Difficulty() {
            var page = new TaskDialogPage {
              Heading = "Which level?",
              Footnote = new TaskDialogFootnote { Text = "Change it later under Options." },
              Buttons = {
                new TaskDialogCommandLinkButton("&Beginner", "10 mines") { Tag = 10 },
                new TaskDialogCommandLinkButton("&Expert", allowCloseDialog: false),
              },
            };
            if (TaskDialog.ShowDialog(page, TaskDialogStartupLocation.CenterScreen).Tag is int mines)
              Console.WriteLine(mines);
          }

          void Progress() {
            var close = TaskDialogButton.Close;
            close.Enabled = false;
            var working = new TaskDialogPage {
              Heading = "Working",
              Icon = TaskDialogIcon.ShieldSuccessGreenBar,
              ProgressBar = new TaskDialogProgressBar { State = TaskDialogProgressBarState.Marquee },
              Expander = new TaskDialogExpander { Text = "Starting", Position = TaskDialogExpanderPosition.AfterFootnote },
              Buttons = { close },
            };
            var start = new TaskDialogPage { Heading = "Start?", Buttons = { TaskDialogButton.OK, TaskDialogButton.Help } };
            start.Buttons[0].AllowCloseDialog = false;
            start.Buttons[0].Click += (s, e) => start.Navigate(working);
            start.HelpRequest += (s, e) => Console.WriteLine("help");
            working.Created += (s, e) => {
              working.ProgressBar.State = TaskDialogProgressBarState.Normal;
              working.ProgressBar.Value = 50;
              working.Expander.Text = "Half way";
              close.Enabled = true;
              close.ShowShieldIcon = true;
            };
            working.Expander.ExpandedChanged += (s, e) => Console.WriteLine(working.Expander.Expanded);
            var radio = working.RadioButtons.Add("Again");
            radio.CheckedChanged += (s, e) => Console.WriteLine(radio.Checked);
            TaskDialog.ShowDialog(this, start).PerformClick();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);

    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Prompts.cs"];
    Assert.That(code, Does.Contain("TaskDialog.ShowDialog(this, page)").And.Contain("TaskDialogProgressBarState.Marquee").And.Not.Contain("#if WINFORMS_ORIGINAL"));
  }
}
