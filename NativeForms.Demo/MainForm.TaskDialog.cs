namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  /// <summary>
  /// The Basics page's task dialog: command links, a verification box, details behind the expander and a
  /// footnote; the first link moves to a second page with a marquee progress bar that a timer completes.
  /// </summary>
  private static string ShowTaskDialog(Form owner) {
    var now = new TaskDialogCommandLinkButton("&Rebuild now", "Stops the gallery until every thumbnail is new.");
    var later = new TaskDialogCommandLinkButton("Rebuild in the &background", "Keeps the gallery usable; thumbnails appear as they are done.");
    var page = new TaskDialogPage {
      Caption = "NativeForms",
      Heading = "Rebuild the gallery's thumbnails?",
      Text = "1 284 images changed since the thumbnails were made.",
      Icon = TaskDialogIcon.Warning,
      Buttons = { now, later, TaskDialogButton.Cancel },
      Verification = "Do not ask again",
      Expander = new TaskDialogExpander("The thumbnails live next to the images, in a hidden folder per directory."),
      Footnote = new TaskDialogFootnote("A rebuild takes about a minute per thousand images.") { Icon = TaskDialogIcon.Information },
      AllowCancel = true,
    };
    page.DefaultButton = later;

    var progress = new TaskDialogProgressBar(TaskDialogProgressBarState.Marquee);
    var done = TaskDialogButton.Close;
    done.Enabled = false;
    var working = new TaskDialogPage {
      Caption = "NativeForms",
      Heading = "Rebuilding thumbnails…",
      Text = "Starting.",
      Icon = TaskDialogIcon.Information,
      ProgressBar = progress,
      Buttons = { done },
    };

    var timer = new Timer { Interval = 60 };
    timer.Tick += (_, _) => {
      if (progress.State == TaskDialogProgressBarState.Marquee) {
        progress.State = TaskDialogProgressBarState.Normal;
        return;
      }

      progress.Value = Math.Min(100, progress.Value + 4);
      working.Text = $"{progress.Value * 1284 / 100} of 1 284 images.";
      if (progress.Value < 100)
        return;

      timer.Stop();
      working.Heading = "The thumbnails are new.";
      done.Enabled = true;
    };
    working.Created += (_, _) => timer.Start();
    working.Destroyed += (_, _) => timer.Stop();
    now.AllowCloseDialog = false;
    now.Click += (_, _) => page.Navigate(working);

    var result = TaskDialog.ShowDialog(owner, page);
    timer.Dispose();
    return result.ToString() + (page.Verification.Checked ? ", do not ask again" : string.Empty);
  }
}
