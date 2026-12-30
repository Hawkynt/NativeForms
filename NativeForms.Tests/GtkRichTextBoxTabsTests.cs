using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The rich text box's tab stops (#766) on real GTK, where they live as a <c>tabs</c> tag per paragraph: set, read
/// back, kept per paragraph and carried into the RTF and out of it again.
/// Without a display the fixture reports itself ignored.
/// </summary>
[TestFixture]
public sealed class GtkRichTextBoxTabsTests {
  private static Observations? _observed;
  private static string? _skipReason;

  private sealed class Observations {
    public string? Failure;
    public int[] Second = [];
    public int[] First = [];
    public int[][] RtfTabs = [];
    public int[] Reloaded = [];
  }

  [OneTimeSetUp]
  public void RunTheFormOnce() {
    if (!OperatingSystem.IsLinux()) {
      _skipReason = "GTK is only exercised on Linux.";
      return;
    }

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))) {
      _skipReason = "No DISPLAY: these assertions need a real GTK display.";
      return;
    }

    BackendRegistry.Register(new GtkBackend());
    var observations = new Observations();
    var form = new Form { Text = "gtk rich tabs", Width = 400, Height = 300 };
    var rich = new RichTextBox { Bounds = new Rectangle(10, 10, 360, 240), Text = "a\tb\nc\td\ne" };
    form.Controls.Add(rich);

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Application.DoEvents();
        rich.Select(4, 0);
        rich.SelectionTabs = [120, 40];
        observations.Second = rich.SelectionTabs;
        rich.Select(0, 0);
        observations.First = rich.SelectionTabs;
        observations.RtfTabs = RtfSerializer.Parse(rich.Rtf).Paragraphs.Select(p => p.Tabs).ToArray();
        rich.Rtf = rich.Rtf;
        rich.Select(4, 0);
        observations.Reloaded = rich.SelectionTabs;
      } catch (Exception exception) {
        observations.Failure = exception.ToString();
      } finally {
        form.Close();
      }
    };
    timer.Start();

    var watchdog = new Timer { Interval = 20_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      observations.Failure ??= "The GTK loop never reached the exercise tick.";
      form.Close();
    };
    watchdog.Start();

    Application.Run(form);
    watchdog.Stop();
    _observed = observations;
  }

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop produced no observations");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    return _observed;
  }

  [Test]
  public void The_tab_stops_read_back_sorted_from_the_paragraph_they_were_set_on() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.Second, Is.EqualTo(new[] { 40, 120 }));
      Assert.That(observed.First, Is.Empty, "the other paragraphs keep none");
    });
  }

  [Test]
  public void The_tab_stops_travel_through_the_RTF() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.RtfTabs.Select(t => t.Length), Is.EqualTo(new[] { 0, 2, 0 }));
      Assert.That(observed.Reloaded, Is.EqualTo(new[] { 40, 120 }));
    });
  }
}
