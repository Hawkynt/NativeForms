using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: grips, resize maths and grid steps, without a display.</summary>
[TestFixture]
internal sealed class DesignGeometryTests {
  private static readonly Rectangle _Box = new(10, 20, 100, 50);

  [Test]
  public void Given_Bounds_When_GripsAreComputed_Then_EightGripsCentredOnCornersAndMidpoints() {
    var grips = DesignGeometry.Grips(_Box, DockStyle.None, isRoot: false);
    var centres = grips.ToDictionary(g => g.Kind, g => new Point(g.Bounds.X + DesignGeometry.GripSize / 2, g.Bounds.Y + DesignGeometry.GripSize / 2));

    Assert.Multiple(() => {
      Assert.That(grips, Has.Length.EqualTo(8));
      Assert.That(grips.All(g => g.Bounds.Size == new Size(DesignGeometry.GripSize, DesignGeometry.GripSize)), Is.True);
      Assert.That(centres[GripKind.TopLeft], Is.EqualTo(new Point(10, 20)));
      Assert.That(centres[GripKind.Top], Is.EqualTo(new Point(60, 20)));
      Assert.That(centres[GripKind.TopRight], Is.EqualTo(new Point(110, 20)));
      Assert.That(centres[GripKind.Right], Is.EqualTo(new Point(110, 45)));
      Assert.That(centres[GripKind.BottomRight], Is.EqualTo(new Point(110, 70)));
      Assert.That(centres[GripKind.Bottom], Is.EqualTo(new Point(60, 70)));
      Assert.That(centres[GripKind.BottomLeft], Is.EqualTo(new Point(10, 70)));
      Assert.That(centres[GripKind.Left], Is.EqualTo(new Point(10, 45)));
    });
  }

  [TestCase(DockStyle.None, new[] { GripKind.TopLeft, GripKind.Top, GripKind.TopRight, GripKind.Right, GripKind.BottomRight, GripKind.Bottom, GripKind.BottomLeft, GripKind.Left })]
  [TestCase(DockStyle.Top, new[] { GripKind.Bottom })]
  [TestCase(DockStyle.Bottom, new[] { GripKind.Top })]
  [TestCase(DockStyle.Left, new[] { GripKind.Right })]
  [TestCase(DockStyle.Right, new[] { GripKind.Left })]
  [TestCase(DockStyle.Fill, new GripKind[0])]
  public void Given_Dock_When_GripsAreComputed_Then_OnlyTheGripsThatDoNotFightTheDockAreEnabled(DockStyle dock, GripKind[] enabled)
    => Assert.That(DesignGeometry.Grips(_Box, dock, isRoot: false).Where(g => g.Enabled).Select(g => g.Kind), Is.EquivalentTo(enabled));

  [Test]
  public void Given_Root_When_GripsAreComputed_Then_OnlyRightBottomAndTheCornerBetween()
    => Assert.That(DesignGeometry.Grips(_Box, DockStyle.None, isRoot: true).Where(g => g.Enabled).Select(g => g.Kind),
      Is.EquivalentTo(new[] { GripKind.Right, GripKind.Bottom, GripKind.BottomRight }));

  [Test]
  public void Given_NoGrip_When_Asked_Then_NeverEnabled()
    => Assert.That(DesignGeometry.IsGripEnabled(GripKind.None, DockStyle.None, false), Is.False);

  [Test]
  public void Given_PointOnAGrip_When_HitTested_Then_ThatGrip() {
    var grips = DesignGeometry.Grips(_Box, DockStyle.None, false);
    Assert.Multiple(() => {
      Assert.That(DesignGeometry.GripAt(grips, new(110, 70)), Is.EqualTo(GripKind.BottomRight));
      Assert.That(DesignGeometry.GripAt(grips, new(113, 73)), Is.EqualTo(GripKind.BottomRight), "the grip's far corner");
      Assert.That(DesignGeometry.GripAt(grips, new(114, 74)), Is.EqualTo(GripKind.None), "just outside");
      Assert.That(DesignGeometry.GripAt(grips, new(50, 40)), Is.EqualTo(GripKind.None), "inside the control");
    });
  }

  [Test]
  public void Given_DisabledGrip_When_HitTested_Then_NotHit()
    => Assert.That(DesignGeometry.GripAt(DesignGeometry.Grips(_Box, DockStyle.Fill, false), new(110, 70)), Is.EqualTo(GripKind.None));

  [TestCase(GripKind.Right, 10, 99, 10, 20, 110, 50)]
  [TestCase(GripKind.Bottom, 99, 10, 10, 20, 100, 60)]
  [TestCase(GripKind.BottomRight, 5, 5, 10, 20, 105, 55)]
  [TestCase(GripKind.Left, 10, 0, 20, 20, 90, 50)]
  [TestCase(GripKind.Top, 0, -10, 10, 10, 100, 60)]
  [TestCase(GripKind.TopLeft, -5, -5, 5, 15, 105, 55)]
  [TestCase(GripKind.TopRight, 5, 5, 10, 25, 105, 45)]
  [TestCase(GripKind.BottomLeft, 5, 5, 15, 20, 95, 55)]
  [TestCase(GripKind.None, 5, 5, 10, 20, 100, 50)]
  public void Given_GripDrag_When_Resized_Then_OnlyItsEdgesMove(GripKind grip, int dx, int dy, int x, int y, int w, int h)
    => Assert.That(DesignGeometry.Resize(_Box, grip, dx, dy, new(1, 1)), Is.EqualTo(new Rectangle(x, y, w, h)));

  [Test]
  public void Given_LeftEdgeDraggedPastTheRight_When_Resized_Then_ItStopsAtTheMinimumAndTheRightEdgeStays() {
    var resized = DesignGeometry.Resize(_Box, GripKind.Left, 500, 0, new(8, 8));
    Assert.That(resized, Is.EqualTo(new Rectangle(102, 20, 8, 50)));
  }

  [Test]
  public void Given_BottomDraggedAboveTheTop_When_Resized_Then_ItStopsAtTheMinimum()
    => Assert.That(DesignGeometry.Resize(_Box, GripKind.Bottom, 0, -500, new(1, 1)), Is.EqualTo(new Rectangle(10, 20, 100, 1)));

  [Test]
  public void Given_ExactlyTheMinimum_When_Resized_Then_Allowed()
    => Assert.That(DesignGeometry.Resize(_Box, GripKind.Right, -99, 0, new(1, 1)).Width, Is.EqualTo(1));

  [Test]
  public void Given_ZeroOrNegativeMinimum_When_Resized_Then_OnePixelIsTheFloor()
    => Assert.That(DesignGeometry.Resize(_Box, GripKind.Right, -500, 0, new(0, -3)).Width, Is.EqualTo(1));

  [TestCase(13, 1, 8, 16)]
  [TestCase(13, -1, 8, 8)]
  [TestCase(16, 1, 8, 24)]
  [TestCase(16, -1, 8, 8)]
  [TestCase(0, -1, 8, -8)]
  [TestCase(-3, -1, 8, -8)]
  [TestCase(-3, 1, 8, 0)]
  [TestCase(5, 1, 0, 6)]
  public void Given_Value_When_SteppedToTheNextGridLine_Then_TheLineOnThatSide(int value, int direction, int grid, int expected)
    => Assert.That(DesignGeometry.NextGridLine(value, direction, grid), Is.EqualTo(expected));

  [TestCase(11, 8, 8)]
  [TestCase(12, 8, 16)]
  [TestCase(13, 8, 16)]
  [TestCase(-5, 8, -8)]
  [TestCase(16, 8, 16)]
  [TestCase(7, 1, 7)]
  public void Given_Value_When_RoundedToTheGrid_Then_TheNearestLine(int value, int grid, int expected)
    => Assert.That(DesignGeometry.ToGrid(value, grid), Is.EqualTo(expected));

  [Test]
  public void Given_Bounds_When_TheContainerGlyphIsPlaced_Then_ItSitsAboveTheTopLeftClearOfTheGrips() {
    var glyph = DesignGeometry.ContainerGlyph(_Box);
    var grips = DesignGeometry.Grips(_Box, DockStyle.None, false);
    Assert.Multiple(() => {
      Assert.That(glyph.Bottom, Is.LessThanOrEqualTo(_Box.Top));
      Assert.That(grips.Any(g => g.Bounds.IntersectsWith(glyph)), Is.False);
    });
  }
}
