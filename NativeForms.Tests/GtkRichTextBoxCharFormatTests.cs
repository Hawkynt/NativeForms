using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Text;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The rich text box's font family, highlight and baseline offset (#766) on real GTK, where they live as
/// <c>family</c>, <c>background</c> and <c>rise</c> tags: set, read back and carried into the RTF and out of it again.
/// Without a display the fixture reports itself ignored.
/// </summary>
[TestFixture]
public sealed class GtkRichTextBoxCharFormatTests {
  private static Observations? _observed;
  private static string? _skipReason;

  private sealed class Observations {
    public string? Failure;
    public Font Font;
    public Font Mixed;
    public int Back;
    public int Offset;
    public string?[] RtfFamilies = [];
    public int[] RtfOffsets = [];
    public Font Reloaded;
    public int ReloadedBack;
    public string Text = "";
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
    var form = new Form { Text = "gtk rich character formats", Width = 400, Height = 300 };
    var rich = new RichTextBox { Bounds = new Rectangle(10, 10, 360, 240), Text = "plain mono x2" };
    form.Controls.Add(rich);

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Application.DoEvents();
        rich.Select(6, 4);
        rich.SelectionFont = new Font("Monospace", 14, FontStyle.Bold);
        rich.SelectionBackColor = Color.Yellow;
        observations.Font = rich.SelectionFont;
        observations.Back = rich.SelectionBackColor.ToArgb();
        rich.Select(12, 1);
        rich.SelectionCharOffset = 4;
        observations.Offset = rich.SelectionCharOffset;
        rich.Select(0, 10);
        observations.Mixed = rich.SelectionFont;

        var runs = RtfSerializer.Parse(rich.Rtf).Paragraphs[0].Runs;
        observations.RtfFamilies = runs.Select(r => r.FontFamily).ToArray();
        observations.RtfOffsets = runs.Select(r => r.Offset).ToArray();

        rich.Rtf = rich.Rtf;
        rich.Select(6, 4);
        observations.Reloaded = rich.SelectionFont;
        observations.ReloadedBack = rich.SelectionBackColor.ToArgb();
        observations.Text = rich.Text;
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
  public void The_formats_read_back_from_the_selection_they_were_set_on() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.Font, Is.EqualTo(new Font("Monospace", 14, FontStyle.Bold)));
      Assert.That(observed.Back, Is.EqualTo(Color.Yellow.ToArgb()));
      Assert.That(observed.Offset, Is.EqualTo(4));
      Assert.That(observed.Mixed.Family, Is.Not.EqualTo("Monospace"), "a mixed selection reads its first character's family");
    });
  }

  [Test]
  public void The_formats_travel_through_the_RTF() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.RtfFamilies, Is.EqualTo(new string?[] { null, "Monospace", null, null }));
      Assert.That(observed.RtfOffsets, Is.EqualTo(new[] { 0, 0, 0, 4 }));
      Assert.That(observed.Reloaded, Is.EqualTo(new Font("Monospace", 14, FontStyle.Bold)));
      Assert.That(observed.ReloadedBack, Is.EqualTo(Color.Yellow.ToArgb()));
      Assert.That(observed.Text, Is.EqualTo("plain mono x2"));
    });
  }
}
