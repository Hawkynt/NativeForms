using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Text that does not fit its rectangle: <see cref="IGraphics.Ellipsize"/> shortens it to the longest
/// prefix plus "…", and the <see cref="TextTrimming.Ellipsis"/> overload of
/// <see cref="IGraphics.DrawText(string, Font, Color, Rectangle, ContentAlignment, TextTrimming)"/>
/// draws that. Implemented once on the interface, so every backend agrees.
/// </summary>
[TestFixture]
internal sealed class TextTrimmingTests {
  // The recording measurement: 7 px per character, so "…" is 7 px and "Amount" is 42 px.
  private static readonly Font _Font = new("Arial", 9f);

  private static IGraphics Graphics() => new RecordingGraphics();

  [TestCase(42, "Amount", TestName = "text that fits exactly is unchanged")]
  [TestCase(100, "Amount", TestName = "text with room to spare is unchanged")]
  [TestCase(41, "Amou…", TestName = "one pixel short drops enough for the ellipsis")]
  [TestCase(20, "A…", TestName = "the longest prefix plus ellipsis that fits")]
  [TestCase(14, "A…", TestName = "a prefix of one character")]
  [TestCase(13, "…", TestName = "only the ellipsis fits")]
  [TestCase(7, "…", TestName = "exactly the ellipsis")]
  [TestCase(6, "", TestName = "narrower than the ellipsis shows nothing")]
  [TestCase(0, "", TestName = "a zero width shows nothing")]
  [TestCase(-5, "", TestName = "a negative width shows nothing")]
  public void Ellipsize_follows_the_contract(int width, string expected)
      => Assert.That(Graphics().Ellipsize("Amount", _Font, width), Is.EqualTo(expected));

  [Test]
  public void Ellipsize_of_empty_text_is_empty()
      => Assert.That(Graphics().Ellipsize(string.Empty, _Font, 50), Is.Empty);

  [Test]
  public void Ellipsize_hands_back_the_same_string_when_it_fits() {
    const string Text = "fits";

    Assert.That(Graphics().Ellipsize(Text, _Font, 100), Is.SameAs(Text));
  }

  [TestCase(ContentAlignment.TopLeft)]
  [TestCase(ContentAlignment.MiddleCenter)]
  [TestCase(ContentAlignment.MiddleRight)]
  [TestCase(ContentAlignment.BottomRight)]
  public void DrawText_with_ellipsis_draws_the_shortened_text_in_any_alignment(ContentAlignment alignment) {
    var g = new RecordingGraphics();

    ((IGraphics)g).DrawText("Amount", _Font, Color.Black, new Rectangle(60, 0, 20, 18), alignment, TextTrimming.Ellipsis);

    Assert.That(g.TextRects.Single(), Is.EqualTo(("A…", new Rectangle(60, 0, 20, 18))));
  }

  [Test]
  public void DrawText_without_trimming_draws_the_text_as_given() {
    var g = new RecordingGraphics();

    ((IGraphics)g).DrawText("Amount", _Font, Color.Black, new Rectangle(0, 0, 20, 18), ContentAlignment.TopLeft, TextTrimming.None);

    Assert.That(g.TextRects.Single().Text, Is.EqualTo("Amount"));
  }

  [Test]
  public void DrawText_with_ellipsis_into_a_zero_width_draws_nothing() {
    var g = new RecordingGraphics();

    ((IGraphics)g).DrawText("Amount", _Font, Color.Black, new Rectangle(0, 0, 0, 18), ContentAlignment.TopLeft, TextTrimming.Ellipsis);

    Assert.That(g.TextRects, Is.Empty);
  }
}
