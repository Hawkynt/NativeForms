using System.Drawing;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s path points and types, paths built from them, reversal and the outline hit test.</summary>
[TestFixture]
internal sealed class WinFormsPathTests {
  private const byte Start = 0, Line = 1, Bezier = 3, Close = 0x80;

  private static G.GraphicsPath TwoFigures() {
    var path = new G.GraphicsPath();
    path.AddLines(new PointF[] { new(0, 0), new(10, 0), new(10, 10) });
    path.CloseFigure();
    path.AddLine(20, 0, 30, 0);
    return path;
  }

  [Test]
  public void Given_AClosedAndAnOpenFigure_Then_PathTypesMarkStartsLinesAndTheClose() {
    using var path = TwoFigures();
    var span = new byte[3];

    var copied = path.GetPathTypes(span);
    var data = path.PathData;

    Assert.Multiple(() => {
      Assert.That(path.PathTypes, Is.EqualTo(new[] { Start, Line, (byte)(Line | Close), Start, Line }));
      Assert.That((copied, span), Is.EqualTo((3, new[] { Start, Line, (byte)(Line | Close) })));
      Assert.That(data.Points, Is.EqualTo(path.PathPoints));
      Assert.That(data.Types, Is.EqualTo(path.PathTypes));
      Assert.That((int)G.PathPointType.CloseSubpath, Is.EqualTo(0x80));
      Assert.That((int)G.PathPointType.PathMarker, Is.EqualTo(0x20));
    });
  }

  [Test]
  public void Given_ASpanLargerThanThePath_When_GetPathPoints_Then_EveryPointIsCopied() {
    using var path = TwoFigures();
    var span = new PointF[8];

    Assert.Multiple(() => {
      Assert.That(path.GetPathPoints(span), Is.EqualTo(5));
      Assert.That(span[..5], Is.EqualTo(path.PathPoints));
    });
  }

  [Test]
  public void Given_PointsAndTypes_When_APathIsBuiltFromThem_Then_ItHasTheirFiguresAndFlattensTheBeziers() {
    using var lines = new G.GraphicsPath(
      new PointF[] { new(0, 0), new(10, 0), new(10, 10), new(20, 0), new(30, 0) },
      new[] { Start, Line, (byte)(Line | Close), Start, Line }, Hawkynt.NativeForms.Drawing.FillMode.Winding);
    using var curve = new G.GraphicsPath(new Point[] { new(0, 0), new(0, 10), new(10, 10), new(10, 0) }, new[] { Start, Bezier, Bezier, Bezier });

    Assert.Multiple(() => {
      Assert.That(lines.PathPoints, Is.EqualTo(TwoFigures().PathPoints));
      Assert.That(lines.PathTypes, Is.EqualTo(TwoFigures().PathTypes));
      Assert.That(lines.FillMode, Is.EqualTo(Hawkynt.NativeForms.Drawing.FillMode.Winding));
      Assert.That(curve.PointCount, Is.GreaterThan(4), "the curve is flattened");
      Assert.That((curve.PathPoints[0], curve.PathPoints[^1]), Is.EqualTo((new PointF(0, 0), new PointF(10, 0))));
      Assert.That(curve.GetBounds().Bottom, Is.EqualTo(7.5f).Within(0.1f), "a cubic reaches three quarters of its control points' height");
    });
  }

  [Test]
  public void Given_PointsAndTypesOfDifferentLengths_Then_BuildingAPathThrows()
    => Assert.That(() => new G.GraphicsPath(new PointF[] { new(0, 0), new(1, 1) }, new[] { Start }), Throws.ArgumentException);

  [Test]
  public void Given_TwoFigures_When_Reversed_Then_ThePointsRunBackAndTheFiguresKeepTheirClosing() {
    using var path = TwoFigures();
    var points = path.PathPoints;

    path.Reverse();

    Assert.Multiple(() => {
      Assert.That(path.PathPoints, Is.EqualTo(points.Reverse().ToArray()));
      Assert.That(path.PathTypes, Is.EqualTo(new[] { Start, Line, Start, Line, (byte)(Line | Close) }));
    });
  }

  [TestCase(5f, 1f, 3f, true)]
  [TestCase(5f, 2f, 3f, false)]
  [TestCase(5f, 5f, 3f, true)]
  [TestCase(5f, 5f, 1f, true)]
  [TestCase(7f, 5f, 1f, false)]
  [TestCase(25f, 1f, 3f, true)]
  [TestCase(15f, 0f, 3f, false)]
  public void Given_APen_When_IsOutlineVisible_Then_PointsWithinHalfTheStrokeOfASegmentAreOnIt(float x, float y, float width, bool expected) {
    using var path = TwoFigures();
    using var pen = new G.Pen(Color.Black, width);

    Assert.That(path.IsOutlineVisible(x, y, pen), Is.EqualTo(expected));
  }
}
