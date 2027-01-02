using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: edges within 4 px of a sibling's or the container's edge snap, and the alignment shows as a line.</summary>
[TestFixture]
internal sealed class SnapEngineTests {
  private static readonly Rectangle _Sibling = new(100, 100, 50, 20);

  [TestCase(0)]
  [TestCase(1)]
  [TestCase(4)]
  [TestCase(-4)]
  public void Given_LeftEdgeWithinTheThreshold_When_Moved_Then_ItSnapsToTheSiblingsLeft(int offset) {
    var result = SnapEngine.Snap(new(100 + offset, 300, 30, 10), [_Sibling], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(result.Bounds, Is.EqualTo(new Rectangle(100, 300, 30, 10)));
      Assert.That(result.Lines, Has.Some.EqualTo(new SnapLine(true, 100, 100, 310)));
    });
  }

  [TestCase(5)]
  [TestCase(-5)]
  public void Given_LeftEdgeJustOutsideTheThreshold_When_Moved_Then_NothingSnaps(int offset) {
    var moving = new Rectangle(100 + offset, 300, 30, 10);
    var result = SnapEngine.Snap(moving, [_Sibling], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(result.Bounds, Is.EqualTo(moving));
      Assert.That(result.Lines, Is.Empty);
    });
  }

  [Test]
  public void Given_RightEdgeNearTheSiblingsLeft_When_Moved_Then_TheyAbut() {
    var result = SnapEngine.Snap(new(68, 300, 30, 10), [_Sibling], SnapEdges.All);
    Assert.That(result.Bounds.Right, Is.EqualTo(100));
  }

  [Test]
  public void Given_TopNearTheSiblingsBottom_When_Moved_Then_ItSnapsVertically() {
    var result = SnapEngine.Snap(new(300, 122, 30, 10), [_Sibling], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Top, Is.EqualTo(120));
      Assert.That(result.Lines, Has.Some.EqualTo(new SnapLine(false, 120, 100, 330)));
    });
  }

  [Test]
  public void Given_TwoCandidates_When_Moved_Then_TheNearerWins() {
    Rectangle[] targets = [new(100, 0, 10, 10), new(103, 50, 10, 10)];
    Assert.That(SnapEngine.Snap(new(104, 200, 10, 10), targets, SnapEdges.All).Bounds.X, Is.EqualTo(103));
  }

  [Test]
  public void Given_ContainerClientArea_When_MovedNearItsEdge_Then_ItSnapsToIt() {
    Rectangle[] targets = [new(0, 0, 400, 300)];
    Assert.That(SnapEngine.Snap(new(3, 2, 30, 10), targets, SnapEdges.All).Bounds.Location, Is.EqualTo(Point.Empty));
  }

  [Test]
  public void Given_Resize_When_TheMovingEdgeNears_Then_OnlyThatEdgeSnapsAndTheSizeChanges() {
    var result = SnapEngine.Snap(new(10, 10, 87, 10), [_Sibling], SnapEdges.Right);
    Assert.That(result.Bounds, Is.EqualTo(new Rectangle(10, 10, 90, 10)));
  }

  [Test]
  public void Given_Resize_When_AFixedEdgeIsNearATarget_Then_ItDoesNotMove() {
    var moving = new Rectangle(98, 300, 30, 10);
    Assert.That(SnapEngine.Snap(moving, [_Sibling], SnapEdges.Right).Bounds, Is.EqualTo(moving));
  }

  [Test]
  public void Given_ZeroThreshold_When_NotAligned_Then_NoSnapButExactAlignmentsStillShow() {
    var result = SnapEngine.Snap(new(100, 300, 30, 10), [_Sibling], SnapEdges.All, threshold: 0);
    Assert.That(result.Lines, Has.Count.EqualTo(1));
    Assert.That(SnapEngine.Snap(new(101, 300, 30, 10), [_Sibling], SnapEdges.All, threshold: 0).Bounds.X, Is.EqualTo(101));
  }

  [Test]
  public void Given_NoTargets_When_Snapped_Then_Unchanged() {
    var moving = new Rectangle(1, 2, 3, 4);
    var result = SnapEngine.Snap(moving, [], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(result.Bounds, Is.EqualTo(moving));
      Assert.That(result.Lines, Is.Empty);
    });
  }

  [Test]
  public void Given_NullTargets_When_Snapped_Then_Refused()
    => Assert.Throws<ArgumentNullException>(() => SnapEngine.Snap(Rectangle.Empty, null!, SnapEdges.All));
}
