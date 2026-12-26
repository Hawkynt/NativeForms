using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// On a real GTK loop, a form shown beside the main form closes alone, as in Windows Forms: only the main
/// form <see cref="Application.Run(Form)"/> was given ends the loop. Without a display the fixture reports
/// itself ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class GtkSecondaryFormCloseTests {
  [Test]
  public void Given_a_second_form_on_a_GTK_loop_When_it_closes_Then_the_loop_runs_on_until_the_main_form_closes() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: this needs a real GTK display.");

    BackendRegistry.Register(new GtkBackend());
    var events = new List<string>();
    var main = new Form { Text = "gtk main", Width = 240, Height = 120 };
    var other = new Form { Text = "gtk other", Width = 240, Height = 120 };
    other.FormClosed += (_, _) => events.Add("other closed");
    main.FormClosed += (_, _) => events.Add("main closed");

    var step = 0;
    var timer = new Timer { Interval = 200 };
    timer.Tick += (_, _) => {
      switch (step++) {
        case 0:
          other.Show();
          break;
        case 1:
          other.Close();
          break;
        case 2:
          events.Add("loop still running");
          timer.Stop();
          main.Close();
          break;
      }
    };
    main.Load += (_, _) => timer.Start();

    Application.Run(main);
    timer.Dispose();
    if (main.WindowPeer is not null)
      main.Close();

    Assert.That(events, Is.EqualTo((string[])["other closed", "loop still running", "main closed"]));
  }
}
