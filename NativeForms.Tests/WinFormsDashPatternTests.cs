using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: GDI+'s custom dash patterns on the compatibility package's <c>Pen</c> (<c>DashPattern</c>, <c>DashStyle.Custom</c>,
/// <c>DashOffset</c>): the stroke is cut into solid dashes in multiples of the width, the phase running on across corners.
/// </summary>
[TestFixture]
internal sealed class WinFormsDashPatternTests {
  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics();
    return (recorder, new G.Graphics(recorder));
  }

  private static List<string> Lines(RecordingGraphics recorder) => [.. recorder.Operations.Where(o => o.StartsWith("line ", StringComparison.Ordinal)).Select(o => o[(o.IndexOf(' ', 5) + 1)..])];

  [Test]
  public void Given_ADashPattern_When_ALineIsDrawn_Then_ItIsCutIntoDashesInMultiplesOfTheWidth() {
    var (recorder, g) = Surface();
    using var pen = new G.Pen(Color.Black, 2) { DashPattern = [2f, 1f] };

    g.DrawLine(pen, 0, 0, 14, 0);

    Assert.Multiple(() => {
      Assert.That(pen.DashStyle, Is.EqualTo(DashStyle.Custom), "setting a pattern makes the style custom");
      Assert.That(Lines(recorder), Is.EqualTo(new[] { "0,0-4,0", "6,0-10,0", "12,0-14,0" }), "4 on, 2 off at a width of 2");
    });
  }

  [Test]
  public void Given_ADashPatternAndAnOffset_When_ACornerIsTurned_Then_ThePhaseRunsOn() {
    var (recorder, g) = Surface();
    using var pen = new G.Pen(Color.Black) { DashPattern = [3f, 2f], DashOffset = 1f };

    g.DrawLines(pen, [new Point(0, 0), new Point(4, 0), new Point(4, 6)]);

    Assert.That(Lines(recorder), Is.EqualTo(new[] { "0,0-2,0", "4,0-4,3", "4,5-4,6" }),
      "the first dash starts 1 in, so 2 long; after the gap the next dash begins at the corner and goes on down");
  }

  [Test]
  public void Given_ADashPattern_When_ShapesAreStroked_Then_EveryOutlineIsDashedThroughSolidLines() {
    var (recorder, g) = Surface();
    using var pen = new G.Pen(Color.Black) { DashPattern = [1f, 1f] };

    g.DrawRectangle(pen, 0, 0, 4, 4);
    g.DrawEllipse(pen, 0, 0, 10, 10);
    g.DrawBezier(pen, new Point(0, 0), new Point(5, 10), new Point(10, 10), new Point(15, 0));

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Has.None.StartsWith("polygon").And.None.StartsWith("polyline").And.None.StartsWith("bezier"));
      Assert.That(Lines(recorder), Has.Count.GreaterThan(20));
    });
  }

  [Test]
  public void Given_APen_Then_ItsDashPatternReadsAsGdiPlusGivesIt() {
    using var pen = new G.Pen(Color.Black) { DashStyle = DashStyle.DashDot };
    using var custom = new G.Pen(Color.Black) { DashPattern = [5f, 1f] };
    var copy = (G.Pen)custom.Clone();
    custom.DashPattern = [1f];

    Assert.Multiple(() => {
      Assert.That(pen.DashPattern, Is.EqualTo(new[] { 3f, 1f, 1f, 1f }));
      Assert.That(new G.Pen(Color.Black).DashPattern, Is.Empty, "a solid pen has none");
      Assert.That(copy.DashPattern, Is.EqualTo(new[] { 5f, 1f }), "a clone keeps its own pattern");
      Assert.Throws<ArgumentException>(() => custom.DashPattern = []);
      Assert.Throws<ArgumentException>(() => custom.DashPattern = [1f, 0f]);
    });
  }

  [Test]
  public void Given_APredefinedStyle_When_ALineIsDrawn_Then_TheSurfaceDashesIt() {
    var (recorder, g) = Surface();
    using var pen = new G.Pen(Color.Black) { DashStyle = DashStyle.Dash };

    g.DrawLines(pen, [new Point(0, 0), new Point(9, 0), new Point(9, 9)]);

    Assert.That(recorder.Operations, Has.Some.StartsWith("polyline"));
  }
}
