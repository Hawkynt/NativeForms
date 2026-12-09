using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #150: a painted label with <see cref="Label.AutoSize"/> off word-wraps its caption into its box,
/// as a Windows Forms label (and a native static) does, instead of cutting it at the right edge.
/// The headless text engine is 7 px per character and 16 px per line.
/// </summary>
[TestFixture]
internal sealed class LabelWrapTests {
  private static RecordingGraphics Paint(Label label) {
    label.UseNativeWidget = false;
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(label);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, label.Peer));
    return canvas.RaisePaint();
  }

  private static List<(string Text, Rectangle Bounds)> Lines(RecordingGraphics g) => g.TextRects.ToList();

  [Test]
  public void A_sentence_too_long_for_one_line_wraps_into_lines_that_fit() {
    var g = Paint(new Label { AutoSize = false, Bounds = new(0, 0, 100, 80), Text = "the quick brown fox jumps over the lazy dog" });
    var lines = Lines(g);

    Assert.Multiple(() => {
      Assert.That(lines, Has.Count.GreaterThan(1));
      Assert.That(lines.Select(l => l.Text.Length * 7), Has.All.LessThanOrEqualTo(100));
      Assert.That(string.Join(" ", lines.Select(l => l.Text)), Is.EqualTo("the quick brown fox jumps over the lazy dog"), "nothing is lost");
      Assert.That(lines.Select(l => l.Bounds.Y), Is.Ordered.Ascending.And.Unique);
    });
  }

  [Test]
  public void Explicit_line_breaks_start_new_lines() {
    var g = Paint(new Label { AutoSize = false, Bounds = new(0, 0, 300, 80), Text = "one\ntwo" });

    Assert.That(Lines(g).Select(l => l.Text), Is.EqualTo(new[] { "one", "two" }));
  }

  [Test]
  public void A_word_wider_than_the_label_is_broken_by_character_not_lost() {
    var g = Paint(new Label { AutoSize = false, Bounds = new(0, 0, 35, 80), Text = "abcdefghijkl" }); // 5 characters fit

    var lines = Lines(g).Select(l => l.Text).ToList();
    Assert.Multiple(() => {
      Assert.That(string.Concat(lines), Is.EqualTo("abcdefghijkl"));
      Assert.That(lines.Select(l => l.Length * 7), Has.All.LessThanOrEqualTo(35));
    });
  }

  [Test]
  public void A_short_caption_stays_one_draw_call_as_before() {
    var g = Paint(new Label { AutoSize = false, Bounds = new(0, 0, 300, 23), Text = "short" });

    Assert.That(Lines(g).Select(l => l.Text), Is.EqualTo(new[] { "short" }));
  }

  [Test]
  public void An_auto_sized_label_is_not_wrapped() {
    var g = Paint(new Label { AutoSize = true, Text = "the quick brown fox jumps over the lazy dog" });

    Assert.That(Lines(g), Has.Count.EqualTo(1));
  }

  [Test]
  public void A_middle_aligned_block_is_centred_vertically() {
    var g = Paint(new Label { AutoSize = false, Bounds = new(0, 0, 100, 100), TextAlign = ContentAlignment.MiddleCenter, Text = "one\ntwo" });
    var lines = Lines(g);

    // Two 16-px lines in 100 px: the block starts at (100 - 32) / 2 = 34.
    Assert.Multiple(() => {
      Assert.That(lines[0].Bounds.Y, Is.EqualTo(34));
      Assert.That(lines[1].Bounds.Y, Is.EqualTo(50));
    });
  }

  [Test]
  public void A_bottom_aligned_block_ends_at_the_bottom() {
    var g = Paint(new Label { AutoSize = false, Bounds = new(0, 0, 100, 100), TextAlign = ContentAlignment.BottomLeft, Text = "one\ntwo" });

    Assert.That(Lines(g)[^1].Bounds.Bottom, Is.EqualTo(100));
  }

  [Test]
  public void The_mnemonic_is_underlined_on_the_wrapped_line_that_holds_it() {
    // "&Mnemonic" lands on the second line; its underline must sit under that line, at its start.
    var g = Paint(new Label { AutoSize = false, Bounds = new(0, 0, 100, 80), Text = "first words &Mnemonic" });
    var lines = Lines(g);
    var second = lines.Single(l => l.Text.StartsWith("Mnemonic", StringComparison.Ordinal));
    var underline = g.Operations.Single(o => o.StartsWith("line ", StringComparison.Ordinal));

    // "line #AARRGGBB x1,y1-x2,y2": x from the line's left edge, y on the line's last pixel row.
    var from = underline.Split(' ')[2].Split('-')[0].Split(',').Select(int.Parse).ToArray();
    Assert.Multiple(() => {
      Assert.That(from[0], Is.EqualTo(second.Bounds.X));
      Assert.That(from[1], Is.EqualTo(second.Bounds.Y + 16 - 1));
    });
  }

  [Test]
  public void Repainting_an_unchanged_wrapped_label_reuses_its_lines() {
    var label = new Label { AutoSize = false, Bounds = new(0, 0, 100, 80), Text = "the quick brown fox jumps over the lazy dog" };
    var g = Paint(label);
    var canvas = (HeadlessCanvasPeer)label.Peer!;
    var first = g.TextRects.Select(t => t.Text).ToList();

    var again = canvas.RaisePaint();

    Assert.That(again.TextRects.Select(t => t.Text).Select((t, i) => ReferenceEquals(t, first[i])), Has.All.True, "the cached line strings are drawn again");
  }
}
