using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>Region</c> as a set of disjoint rectangles, combined exactly, and clipping and filling with it.</summary>
[TestFixture]
internal sealed class WinFormsRegionTests {
  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics();
    return (recorder, new G.Graphics(recorder));
  }

  private static float Area(G.Region region) => region.GetRegionScans(new G.Matrix()).Sum(r => r.Width * r.Height);

  [Test]
  public void Given_ARectangleExcluded_Then_TheHoleIsOutsideAndTheRestInside() {
    using var region = new G.Region(new Rectangle(0, 0, 10, 10));

    region.Exclude(new Rectangle(2, 2, 3, 3));

    Assert.Multiple(() => {
      Assert.That(region.IsVisible(3, 3), Is.False, "in the hole");
      Assert.That(region.IsVisible(8, 8), Is.True);
      Assert.That(region.IsVisible(new Rectangle(2, 2, 3, 3)), Is.False, "the hole itself");
      Assert.That(region.GetBounds(null!), Is.EqualTo(new RectangleF(0, 0, 10, 10)));
      Assert.That(Area(region), Is.EqualTo(91), "100 less the 9 of the hole");
      Assert.That(region.GetRegionScans(new G.Matrix()).Select(r => r.Width * r.Height), Has.All.GreaterThan(0));
    });
  }

  [Test]
  public void Given_TwoApartRectanglesUnited_Then_TheGapBetweenStaysOutside() {
    using var region = new G.Region(new Rectangle(0, 0, 4, 4));

    region.Union(new Rectangle(10, 0, 4, 4));

    Assert.Multiple(() => {
      Assert.That(region.IsVisible(7, 2), Is.False);
      Assert.That(region.IsVisible(12, 2), Is.True);
      Assert.That(region.GetBounds(null!), Is.EqualTo(new RectangleF(0, 0, 14, 4)));
      Assert.That(Area(region), Is.EqualTo(32));
    });
  }

  [Test]
  public void Given_OverlappingRectanglesUnited_Then_TheOverlapCountsOnce() {
    using var region = new G.Region(new Rectangle(0, 0, 10, 10));

    region.Union(new Rectangle(5, 5, 10, 10));

    Assert.That(Area(region), Is.EqualTo(175));
  }

  [Test]
  public void Given_AnXor_Then_OnlyWhatOneOfThemCoversIsInside() {
    using var region = new G.Region(new Rectangle(0, 0, 10, 10));

    region.Xor(new Rectangle(5, 0, 10, 10));

    Assert.Multiple(() => {
      Assert.That(region.IsVisible(2, 5), Is.True);
      Assert.That(region.IsVisible(7, 5), Is.False, "both cover it");
      Assert.That(region.IsVisible(12, 5), Is.True);
      Assert.That(Area(region), Is.EqualTo(100));
    });
  }

  [Test]
  public void Given_AComplement_Then_ItIsThePartOfTheOtherOutsideTheRegion() {
    using var region = new G.Region(new Rectangle(0, 0, 10, 10));

    region.Complement(new Rectangle(5, 0, 10, 10));

    Assert.Multiple(() => {
      Assert.That(region.IsVisible(2, 5), Is.False);
      Assert.That(region.IsVisible(12, 5), Is.True);
      Assert.That(region.GetBounds(null!), Is.EqualTo(new RectangleF(10, 0, 5, 10)));
    });
  }

  [Test]
  public void Given_ARegionOfTwoParts_When_Intersected_Then_EachPartIsCut() {
    using var region = new G.Region(new Rectangle(0, 0, 4, 4));
    region.Union(new Rectangle(10, 0, 4, 4));
    using var band = new G.Region(new Rectangle(2, 1, 10, 2));

    region.Intersect(band);

    Assert.Multiple(() => {
      Assert.That(Area(region), Is.EqualTo(8), "2 × 2 from each part");
      Assert.That(region.IsVisible(7, 2), Is.False);
    });
  }

  [Test]
  public void Given_AHoleInAnInfiniteRegion_Then_ItIsNoLongerInfiniteYetCoversFarAway() {
    using var region = new G.Region();

    region.Exclude(new Rectangle(0, 0, 5, 5));

    Assert.Multiple(() => {
      Assert.That(region.IsInfinite(null!), Is.False);
      Assert.That(region.IsVisible(2, 2), Is.False);
      Assert.That(region.IsVisible(100000, -100000), Is.True);
    });
  }

  [Test]
  public void Given_ARegionMoved_Then_EveryPartMoves() {
    using var region = new G.Region(new Rectangle(0, 0, 4, 4));
    region.Union(new Rectangle(10, 0, 4, 4));

    region.Translate(1, 2);

    Assert.That(region.GetRegionScans(new G.Matrix()), Is.EquivalentTo(new[] { new RectangleF(1, 2, 4, 4), new RectangleF(11, 2, 4, 4) }));
  }

  [Test]
  public void Given_ARegionScaled_Then_ItsScansAreScaledToo() {
    using var region = new G.Region(new Rectangle(1, 1, 2, 2));
    using var scale = new G.Matrix(2, 0, 0, 3, 0, 0);

    region.Transform(scale);

    Assert.That(region.GetRegionScans(new G.Matrix()), Is.EqualTo(new[] { new RectangleF(2, 3, 4, 6) }));
  }

  [Test]
  public void Given_AClipToARegionWithAHole_Then_TheSurfaceIsClippedWithTheHole() {
    var (recorder, g) = Surface();
    using var region = new G.Region(new Rectangle(0, 0, 20, 20));
    region.Exclude(new Rectangle(5, 5, 5, 5));

    g.SetClip(region, G.CombineMode.Replace);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[^1], Does.StartWith("clippath 0,0 20,0 20,20 0,20 | "), recorder.Operations[^1]);
      Assert.That(g.IsVisible(7, 7), Is.False);
      Assert.That(g.IsVisible(15, 15), Is.True);
      Assert.That(g.Clip.IsVisible(7, 7), Is.False, "the clip reads back with its hole");
    });
  }

  [Test]
  public void Given_ARegionOfTwoPartsFilled_Then_EachPartIsFilled() {
    var (recorder, g) = Surface();
    using var region = new G.Region(new Rectangle(0, 0, 4, 4));
    region.Union(new Rectangle(10, 0, 4, 4));

    g.FillRegion(G.Brushes.Red, region);

    Assert.That(recorder.Operations.Where(o => o.StartsWith("fill ", StringComparison.Ordinal)), Has.Exactly(2).Items, string.Join("\n", recorder.Operations));
  }

  [Test]
  public void Given_AClone_Then_ItIsCombinedOnItsOwn() {
    using var region = new G.Region(new Rectangle(0, 0, 10, 10));
    using var clone = (G.Region)region.Clone();

    clone.Exclude(new Rectangle(0, 0, 5, 10));

    Assert.That((Area(region), Area(clone)), Is.EqualTo((100f, 50f)));
  }
}
