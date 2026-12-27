using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The text boxes' line and position lookups (#766) on real GTK: display lines of a wrapping <c>GtkTextView</c>, its
/// character cells, and the Pango layout of a <c>GtkEntry</c> — questions only a laid-out widget answers. Without a
/// display the fixture reports itself ignored.
/// </summary>
[TestFixture]
public sealed class GtkTextBoxPositionTests {
  private const string Wrapping = "one two three four five six seven eight nine ten eleven twelve";

  private static Observations? _observed;
  private static string? _skipReason;

  private sealed class Observations {
    public string? Failure;
    public int LastLineOfWrapped = -1;
    public int SecondLineStart = -1;
    public int LineOfSecondLineStart = -1;
    public int PastLastLine;
    public int LastLineOfBroken = -1;
    public Point EntryFirst;
    public Point EntrySecond;
    public int EntryRoundTrip = -1;
    public Point ViewFirst;
    public Point ViewSecondLine;
    public int ViewRoundTrip = -1;
    public int RichRoundTrip = -1;
    public int RichEndIndex = -1;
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

    var form = new Form { Text = "gtk text positions", Width = 640, Height = 360 };
    var wrapped = new TextBox { Multiline = true, Bounds = new Rectangle(10, 10, 120, 140), Text = Wrapping };
    var broken = new TextBox { Multiline = true, WordWrap = false, Bounds = new Rectangle(140, 10, 200, 140), Text = "ab\ncd\n\nef" };
    var entry = new TextBox { Bounds = new Rectangle(10, 160, 200, 30), Text = "hello world" };
    var rich = new RichTextBox { Bounds = new Rectangle(350, 10, 260, 140), Text = "first\nsecond" };
    form.Controls.AddRange([wrapped, broken, entry, rich]);

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Application.DoEvents();
        Exercise(observations, wrapped, broken, entry, rich);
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

  private static void Exercise(Observations observations, TextBox wrapped, TextBox broken, TextBox entry, RichTextBox rich) {
    observations.LastLineOfWrapped = wrapped.GetLineFromCharIndex(Wrapping.Length - 1);
    observations.SecondLineStart = wrapped.GetFirstCharIndexFromLine(1);
    observations.LineOfSecondLineStart = wrapped.GetLineFromCharIndex(observations.SecondLineStart);
    observations.PastLastLine = wrapped.GetFirstCharIndexFromLine(100);
    observations.LastLineOfBroken = broken.GetLineFromCharIndex(8);

    observations.EntryFirst = entry.GetPositionFromCharIndex(0);
    observations.EntrySecond = entry.GetPositionFromCharIndex(6);
    observations.EntryRoundTrip = entry.GetCharIndexFromPosition(observations.EntrySecond + new Size(1, 2));

    observations.ViewFirst = broken.GetPositionFromCharIndex(0);
    observations.ViewSecondLine = broken.GetPositionFromCharIndex(3);
    observations.ViewRoundTrip = broken.GetCharIndexFromPosition(observations.ViewSecondLine + new Size(1, 2));

    observations.RichRoundTrip = rich.GetCharIndexFromPosition(rich.GetPositionFromCharIndex(8) + new Size(1, 2));
    observations.RichEndIndex = rich.GetCharIndexFromPosition(new Point(250, 130));
  }

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop produced no observations");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    return _observed;
  }

  [Test]
  public void A_wrapped_line_counts_as_the_lines_it_is_shown_as() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.LastLineOfWrapped, Is.GreaterThan(0), "the text has no line break, only wrapping");
      Assert.That(observed.SecondLineStart, Is.GreaterThan(0));
      Assert.That(observed.LineOfSecondLineStart, Is.EqualTo(1));
      Assert.That(observed.PastLastLine, Is.EqualTo(-1));
    });
  }

  [Test]
  public void Without_wrapping_the_line_breaks_count() => Assert.That(Result().LastLineOfBroken, Is.EqualTo(3));

  [Test]
  public void An_entry_places_its_characters_left_to_right_and_finds_them_back() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.EntrySecond.X, Is.GreaterThan(observed.EntryFirst.X));
      Assert.That(observed.EntrySecond.Y, Is.EqualTo(observed.EntryFirst.Y));
      Assert.That(observed.EntryRoundTrip, Is.EqualTo(6));
    });
  }

  [Test]
  public void A_view_places_a_later_line_lower_and_finds_its_characters_back() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.ViewSecondLine.Y, Is.GreaterThan(observed.ViewFirst.Y));
      Assert.That(observed.ViewRoundTrip, Is.EqualTo(3));
    });
  }

  [Test]
  public void A_rich_box_finds_its_characters_back_and_answers_the_end_below_the_text() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.RichRoundTrip, Is.EqualTo(8));
      Assert.That(observed.RichEndIndex, Is.EqualTo("first\nsecond".Length));
    });
  }
}
