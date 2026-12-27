using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#771: <c>Border3DSide</c> and the <c>ControlPaint.DrawBorder3D</c> overloads that draw only some sides.</summary>
[TestFixture]
internal sealed class Border3DSideTests {
  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics { Surface = new Rectangle(0, 0, 40, 40) };
    return (recorder, new G.Graphics(recorder));
  }

  [Test]
  public void Border3DSide_has_WinForms_values() {
    // WinForms' Border3DSide carries Win32's BF_ flags: BF_LEFT, BF_TOP, BF_RIGHT, BF_BOTTOM, BF_MIDDLE.
    Assert.Multiple(() => {
      Assert.That((int)G.Border3DSide.Left, Is.EqualTo(1));
      Assert.That((int)G.Border3DSide.Top, Is.EqualTo(2));
      Assert.That((int)G.Border3DSide.Right, Is.EqualTo(4));
      Assert.That((int)G.Border3DSide.Bottom, Is.EqualTo(8));
      Assert.That((int)G.Border3DSide.Middle, Is.EqualTo(2048));
      Assert.That((int)G.Border3DSide.All, Is.EqualTo(2063));
    });
  }

  [Test]
  public void All_sides_draw_what_the_overload_without_sides_draws() {
    var (all, g) = Surface();
    G.ControlPaint.DrawBorder3D(g, new Rectangle(0, 0, 10, 6), Border3DStyle.Flat, G.Border3DSide.Left | G.Border3DSide.Top | G.Border3DSide.Right | G.Border3DSide.Bottom);
    var (plain, h) = Surface();
    G.ControlPaint.DrawBorder3D(h, new Rectangle(0, 0, 10, 6), Border3DStyle.Flat);

    Assert.That(all.Operations.Where(o => o.StartsWith("line")), Is.EqualTo(plain.Operations.Where(o => o.StartsWith("line"))));
  }

  [Test]
  public void Only_the_named_sides_are_drawn() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawBorder3D(g, 0, 0, 10, 6, Border3DStyle.RaisedInner, G.Border3DSide.Top | G.Border3DSide.Right);

    var lines = recorder.Operations.Where(o => o.StartsWith("line")).ToList();
    Assert.Multiple(() => {
      Assert.That(lines, Has.Count.EqualTo(2));
      Assert.That(lines[0], Does.EndWith(" 0,0-9,0"), "the top");
      Assert.That(lines[1], Does.EndWith(" 9,0-9,5"), "the right");
      Assert.That(recorder.Operations, Has.None.StartsWith("fill"));
    });
  }

  [Test]
  public void Middle_fills_the_inside_of_the_border() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawBorder3D(g, new Rectangle(0, 0, 10, 8), Border3DStyle.Sunken, G.Border3DSide.All);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations.Count(o => o.StartsWith("line")), Is.EqualTo(8), "two frames of four sides");
      Assert.That(recorder.Operations, Has.Some.Matches<string>(o => o.StartsWith("fill") && o.EndsWith(" 2,2,6,4")), "inside the two-pixel border");
    });
  }
}
