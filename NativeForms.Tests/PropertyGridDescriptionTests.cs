using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The description strip along the bottom of a <see cref="PropertyGrid"/>: tall enough for the
/// selected row's name and two wrapped lines of its description, scaled with the DPI, and never
/// painting a line it cannot fit.
/// </summary>
[TestFixture]
internal sealed class PropertyGridDescriptionTests {
  private const int _Width = 300;
  private const int _Height = 300;

  // 7 px per character and 16 px per line in the recording measurement.
  private const string _Long = "Connects through the named server instance using the credentials below unless integrated security is on";

  private static (PropertyGrid Grid, HeadlessCanvasPeer Canvas) Show(string? description, double dpiScale = 1.0) {
    var grid = new PropertyGrid { Bounds = new(0, 0, _Width, _Height) };
    grid.AddRow(new PropertyGridRow("Server", () => "db01", _ => { }) { Category = "Connection", Description = description });
    var backend = new HeadlessBackend { DpiScale = dpiScale };
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.RaiseMouseDown(20, 22 + 5); // the "Server" name cell selects the row without editing it
    return (grid, canvas);
  }

  /// <summary>The description strip's fill: the full-width fill that reaches the grid's bottom edge.</summary>
  private static System.Drawing.Rectangle StripOf(RecordingGraphics g) {
    var fill = g.Operations.Last(o => o.StartsWith("fill ") && o.EndsWith($",{_Width},{_Height - int.Parse(o.Split(' ')[2].Split(',')[1])}"));
    var parts = fill.Split(' ')[2].Split(',').Select(int.Parse).ToArray();
    return new(parts[0], parts[1], parts[2], parts[3]);
  }

  [Test]
  public void At_100_percent_the_strip_fits_the_name_and_two_description_lines() {
    var (_, canvas) = Show("short");

    var strip = StripOf(canvas.RaisePaint());

    Assert.That(strip.Height, Is.GreaterThanOrEqualTo(46).And.GreaterThanOrEqualTo(3 * 16), "title line + two description lines");
  }

  [Test]
  public void At_150_percent_the_strip_is_scaled_with_the_DPI() {
    var (grid, canvas) = Show("short", dpiScale: 1.5);

    var strip = StripOf(canvas.RaisePaint());

    Assert.That(strip.Height, Is.GreaterThanOrEqualTo(grid.LogicalToDevice(46)));
  }

  [Test]
  public void A_long_description_wraps_into_lines_that_each_fit_the_width() {
    var (_, canvas) = Show(_Long);

    var g = canvas.RaisePaint();
    var strip = StripOf(g);
    var lines = g.TextRects.Where(t => t.Bounds.Top > strip.Top + 16 && t.Text != "Server").ToList();

    Assert.Multiple(() => {
      Assert.That(lines, Has.Count.EqualTo(2), "two lines fit below the name");
      Assert.That(lines.Select(l => l.Text.Length * 7), Has.All.LessThanOrEqualTo(_Width - 8), "each fits the strip width");
      Assert.That(lines[0].Text, Does.StartWith("Connects through"));
      Assert.That(lines[1].Bounds.Top, Is.GreaterThan(lines[0].Bounds.Top), "stacked, not overprinted");
      Assert.That(lines.Select(l => l.Bounds.Top + 16), Has.All.LessThanOrEqualTo(strip.Bottom), "no line is painted past the strip");
    });
  }

  [Test]
  public void A_description_that_fits_one_line_paints_as_one_line() {
    var (_, canvas) = Show("The host name.");

    var g = canvas.RaisePaint();

    Assert.That(g.TextRects.Count(t => t.Text == "The host name."), Is.EqualTo(1));
  }

  [Test]
  public void Explicit_line_breaks_in_a_description_are_kept() {
    var (_, canvas) = Show("first\nsecond");

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextRects.Any(t => t.Text == "first"), Is.True);
      Assert.That(g.TextRects.Any(t => t.Text == "second"), Is.True);
    });
  }

  [Test]
  public void A_word_longer_than_the_strip_is_painted_alone_on_its_line_rather_than_dropped() {
    var word = new string('x', 60); // 420 px, wider than the 292 px text width
    var (_, canvas) = Show(word);

    var g = canvas.RaisePaint();

    Assert.That(g.TextRects.Count(t => t.Text == word), Is.EqualTo(1));
  }

  [TestCase(null, TestName = "no description")]
  [TestCase("", TestName = "an empty description")]
  public void Without_a_description_only_the_name_is_painted(string? description) {
    var (_, canvas) = Show(description);

    var g = canvas.RaisePaint();
    var strip = StripOf(g);

    Assert.That(g.TextRects.Where(t => t.Bounds.Top >= strip.Top).Select(t => t.Text), Is.EqualTo(new[] { "Server" }));
  }

  [Test]
  public void Repainting_reuses_the_wrapped_lines_while_text_and_width_are_unchanged() {
    var (_, canvas) = Show(_Long);
    var first = canvas.RaisePaint().TextRects.Where(t => t.Text != "Server").Select(t => t.Text).ToList();

    var again = canvas.RaisePaint().TextRects.Where(t => t.Text != "Server").Select(t => t.Text).ToList();

    Assert.That(again, Is.EqualTo(first));
  }
}
