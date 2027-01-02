using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The rich text box's paragraph indents (#766) on real GTK, where they live as <c>left-margin</c>, <c>indent</c> and
/// <c>right-margin</c> tags: set, read back, kept per paragraph and carried into the RTF. Without a display the fixture
/// reports itself ignored.
/// </summary>
[TestFixture]
public sealed class GtkRichTextBoxIndentTests {
  private static Observations? _observed;
  private static string? _skipReason;

  private sealed class Observations {
    public string? Failure;
    public (int, int, int) Second;
    public (int, int, int) First;
    public (int, int, int) AfterIndentOnly;
    public int[] RtfIndents = [];
    public int[] RtfHanging = [];
    public (int, int, int) Reloaded;
    public (int First, int Next) Lines;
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
    var form = new Form { Text = "gtk rich indents", Width = 400, Height = 300 };
    var rich = new RichTextBox { Bounds = new Rectangle(10, 10, 360, 240), Text = "first\nsecond\nthird" };
    form.Controls.Add(rich);

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Application.DoEvents();
        rich.Select(8, 0);
        rich.SelectionIndent = 30;
        rich.SelectionHangingIndent = 12;
        rich.SelectionRightIndent = 6;
        observations.Second = (rich.SelectionIndent, rich.SelectionHangingIndent, rich.SelectionRightIndent);
        rich.SelectionIndent = 18;
        observations.AfterIndentOnly = (rich.SelectionIndent, rich.SelectionHangingIndent, rich.SelectionRightIndent);
        rich.Select(1, 0);
        observations.First = (rich.SelectionIndent, rich.SelectionHangingIndent, rich.SelectionRightIndent);

        var paragraphs = RtfSerializer.Parse(rich.Rtf).Paragraphs;
        observations.RtfIndents = paragraphs.Select(p => p.Indent).ToArray();
        observations.RtfHanging = paragraphs.Select(p => p.HangingIndent).ToArray();

        rich.Rtf = rich.Rtf;
        rich.Select(8, 0);
        observations.Reloaded = (rich.SelectionIndent, rich.SelectionHangingIndent, rich.SelectionRightIndent);

        rich.Text = "plain\n" + string.Concat(Enumerable.Repeat("words ", 30));
        rich.Select(8, 0);
        rich.SelectionIndent = 20;
        rich.SelectionHangingIndent = 15;
        Application.DoEvents();
        var plain = rich.GetPositionFromCharIndex(0).X;
        var next = Enumerable.Range(7, 150).First(i => rich.GetLineFromCharIndex(i) > rich.GetLineFromCharIndex(6));
        observations.Lines = (rich.GetPositionFromCharIndex(6).X - plain, rich.GetPositionFromCharIndex(next).X - plain);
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
  public void The_indents_read_back_from_the_paragraph_they_were_set_on() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.Second, Is.EqualTo((30, 12, 6)));
      Assert.That(observed.AfterIndentOnly, Is.EqualTo((18, 12, 6)), "setting one indent keeps the others");
      Assert.That(observed.First, Is.EqualTo((0, 0, 0)), "the other paragraphs keep none");
    });
  }

  /// <summary>A negative <c>indent</c> of GTK moves the other lines to the right and leaves the first at the margin.</summary>
  [Test]
  public void A_hanging_indent_moves_only_the_lines_after_the_first() => Assert.That(Result().Lines, Is.EqualTo((20, 35)));

  [Test]
  public void The_indents_travel_through_the_RTF() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.RtfIndents, Is.EqualTo(new[] { 0, 18, 0 }));
      Assert.That(observed.RtfHanging, Is.EqualTo(new[] { 0, 12, 0 }));
      Assert.That(observed.Reloaded, Is.EqualTo((18, 12, 6)));
    });
  }
}
