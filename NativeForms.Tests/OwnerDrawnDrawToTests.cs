using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="OwnerDrawnControl.DrawTo"/>: an owner-drawn control paints into any graphics, realized or
/// not, clipped to its own size, exactly as its paint handler does on screen.
/// </summary>
[TestFixture]
internal sealed class OwnerDrawnDrawToTests {
  private sealed class Swatch : OwnerDrawnControl {
    protected override void OnPaint(PaintEventArgs e) {
      e.Graphics.FillRectangle(Color.Red, e.ClipRectangle);
      e.Graphics.DrawLine(Color.Blue, 0, 0, 100, 100);
    }
  }

  [Test]
  public void Given_AnUnrealizedControl_When_DrawnTo_Then_ItPaintsClippedToItsSize() {
    var g = new RecordingGraphics { Surface = new Rectangle(0, 0, 200, 200) };
    new Swatch { Size = new(30, 20) }.DrawTo(g);

    Assert.Multiple(() => {
      Assert.That(g.Operations[0], Is.EqualTo("clip 0,0,30,20"));
      Assert.That(g.Operations, Does.Contain("fill #FFFF0000 0,0,30,20"));
      Assert.That(g.Operations[^1], Is.EqualTo("unclip"));
      Assert.That(g.CurrentClip, Is.EqualTo(new Rectangle(0, 0, 200, 200)));
    });
  }

  [Test]
  public void Given_APaintThatThrows_When_DrawnTo_Then_TheClipIsStillPopped() {
    var g = new RecordingGraphics { Surface = new Rectangle(0, 0, 50, 50) };
    Assert.Throws<InvalidOperationException>(() => new Throwing { Size = new(5, 5) }.DrawTo(g));
    Assert.That(g.Operations[^1], Is.EqualTo("unclip"));
  }

  [Test]
  public void Given_NoGraphics_Then_DrawToIsRefused()
    => Assert.Throws<ArgumentNullException>(() => new Swatch().DrawTo(null!));

  private sealed class Throwing : OwnerDrawnControl {
    protected override void OnPaint(PaintEventArgs e) => throw new InvalidOperationException("paint failed");
  }
}
