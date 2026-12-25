using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #572: <c>ExcludeClip</c> (the clip with rectangles cut out, pushed as an even-odd path through
/// <see cref="IGraphics.PushClip(ReadOnlySpan{Point}, ReadOnlySpan{int}, FillMode)"/>), <c>Graphics.FromImage</c>
/// over an off-screen bitmap, and <c>MeasureCharacterRanges</c> on the lines <c>DrawString</c> lays out.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsClipAndMeasureTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics();
    return (recorder, new G.Graphics(recorder));
  }

  private static Font Font => new("Sans", 9f);

  // ---- ExcludeClip --------------------------------------------------------------------------------

  [Test]
  public void Given_ARectangleCutOutOfTheClip_Then_TheSurfaceIsClippedToTheClipWithAHole() {
    var (recorder, g) = Surface();
    g.SetClip(new Rectangle(0, 0, 100, 50));

    g.ExcludeClip(new Rectangle(10, 10, 5, 5));

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[^1], Is.EqualTo("clippath 0,0 100,0 100,50 0,50 | 10,10 15,10 15,15 10,15 Alternate"));
      Assert.That(recorder.Operations[^2], Is.EqualTo("unclip"), "the plain clip is popped first");
      Assert.That(g.IsVisible(12, 12), Is.False);
      Assert.That(g.IsVisible(20, 12), Is.True);
      Assert.That(g.IsVisible(new Rectangle(11, 11, 2, 2)), Is.False, "a rectangle inside the hole");
      Assert.That(g.IsVisible(new Rectangle(11, 11, 20, 2)), Is.True);
    });
  }

  [Test]
  public void Given_NoClip_When_ARectangleIsCutOut_Then_TheOuterFigureReachesFarBeyondTheSurface() {
    var (recorder, g) = Surface();

    g.ExcludeClip(new Rectangle(1, 2, 3, 4));

    Assert.That(recorder.Operations[^1], Is.EqualTo("clippath -4194304,-4194304 4194304,-4194304 4194304,4194304 -4194304,4194304 | 1,2 4,2 4,6 1,6 Alternate"));
  }

  [Test]
  public void Given_OverlappingCutOuts_Then_TheyAreKeptDisjointSoTheOverlapStaysCut() {
    var (recorder, g) = Surface();
    g.SetClip(new Rectangle(0, 0, 40, 40));

    g.ExcludeClip(new Rectangle(0, 0, 10, 10));
    g.ExcludeClip(new Rectangle(5, 5, 10, 10));

    var figures = recorder.Operations[^1].Split('|');
    Assert.Multiple(() => {
      Assert.That(figures, Has.Length.EqualTo(4), "the first hole minus the second is two pieces, plus the second and the outer");
      Assert.That(g.IsVisible(7, 7), Is.False, "the overlap");
      Assert.That(g.IsVisible(2, 2), Is.False);
      Assert.That(g.IsVisible(12, 12), Is.False);
      Assert.That(g.IsVisible(12, 2), Is.True);
      Assert.That(g.IsClipEmpty, Is.False);
    });
  }

  [Test]
  public void Given_TheWholeClipCutOut_Then_TheClipIsEmpty() {
    var (_, g) = Surface();
    g.SetClip(new Rectangle(0, 0, 20, 10));

    g.ExcludeClip(new Rectangle(0, 0, 10, 10));
    g.ExcludeClip(new Rectangle(5, 0, 20, 10));

    Assert.That(g.IsClipEmpty, Is.True);
  }

  [Test]
  public void Given_ACutOut_When_TheClipIsNarrowedWidenedMovedOrReset_Then_TheHoleFollows() {
    var (recorder, g) = Surface();
    g.SetClip(new Rectangle(0, 0, 100, 100));
    g.ExcludeClip(new Rectangle(10, 10, 20, 20));

    g.IntersectClip(new Rectangle(20, 0, 80, 100));
    var narrowed = recorder.Operations[^1];
    g.SetClip(new Rectangle(15, 15, 5, 5), G.CombineMode.Union);
    var widened = g.IsVisible(17, 17);
    g.TranslateClip(1, 0);
    var moved = recorder.Operations[^1];
    g.ResetClip();

    Assert.Multiple(() => {
      Assert.That(narrowed, Is.EqualTo("clippath 20,0 100,0 100,100 20,100 | 20,10 30,10 30,30 20,30 Alternate"));
      Assert.That(widened, Is.True, "a union gives the rectangle back");
      Assert.That(moved, Does.Contain("| 21,10 31,10 31,30 21,30"));
      Assert.That(recorder.Operations[^1], Is.EqualTo("unclip"));
      Assert.That(g.IsVisible(25, 20), Is.True);
    });
  }

  [Test]
  public void Given_ACutOut_When_TheStateIsRestored_Then_TheHoleComesBack() {
    var (recorder, g) = Surface();
    g.ExcludeClip(new Rectangle(0, 0, 4, 4));
    var state = g.Save();
    g.ResetClip();
    g.SetClip(new Rectangle(0, 0, 9, 9), G.CombineMode.Exclude);

    g.Restore(state);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[^1], Does.EndWith("| 0,0 4,0 4,4 0,4 Alternate"));
      Assert.That(g.IsVisible(6, 6), Is.True);
    });
  }

  [Test]
  public void Given_AnInfiniteRegionCutOut_Then_NothingIsLeft() {
    var (_, g) = Surface();

    g.ExcludeClip(new G.Region());

    Assert.That(g.IsClipEmpty, Is.True);
  }

  [Test]
  public void Given_AGraphicsWithACutOut_When_AnotherTakesItsClip_Then_ItTakesTheHoleToo() {
    var (_, source) = Surface();
    source.ExcludeClip(new Rectangle(0, 0, 4, 4));
    var (recorder, g) = Surface();

    g.SetClip(source);

    Assert.That(recorder.Operations[^1], Does.EndWith("| 0,0 4,0 4,4 0,4 Alternate"));
  }

  [Test]
  public void Given_APathClipOnAPlainSurface_Then_TheDefaultClipsToItsBox() {
    var plain = new PlainClip();
    IGraphics g = plain;

    g.PushClip([new(2, 3), new(9, 3), new(5, 8)], [3]);

    Assert.That(plain.Pushed, Is.EqualTo(Rectangle.FromLTRB(2, 3, 9, 8)));
  }

  [Test]
  public void Given_APathClipThroughTheWrappers_Then_TheyForwardItMapped() {
    var recorder = new RecordingGraphics();
    IGraphics mirrored = new MirroredGraphics().Bind(recorder, 20);
    IGraphics lite = new LiteGraphics().Bind(recorder);

    mirrored.PushClip([new(0, 0), new(5, 0), new(5, 5), new(0, 5)], [4]);
    lite.PushClip([new(1, 1), new(2, 1), new(2, 2)], [3], FillMode.Winding);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[0], Is.EqualTo("clippath 20,0 15,0 15,5 20,5 Alternate"));
      Assert.That(recorder.Operations[1], Is.EqualTo("clippath 1,1 2,1 2,2 Winding"));
    });
  }

  [Test]
  public void Given_AWarmRepaintWithACutOut_Then_ItAllocatesNothing() {
    var quiet = new G.Graphics(new NullGraphics());
    void Paint() {
      quiet.SetClip(new Rectangle(0, 0, 50, 50));
      quiet.ExcludeClip(new Rectangle(5, 5, 10, 10));
      quiet.FillRectangle(G.Brushes.Red, 0, 0, 50, 50);
      quiet.ResetClip();
    }

    Paint();
    Paint();
    var before = GC.GetAllocatedBytesForCurrentThread();
    Paint();

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }

  // ---- FromImage ----------------------------------------------------------------------------------

  [Test]
  public void Given_AnOffScreenBitmap_When_DrawnOnFromImage_Then_ItsSurfaceGetsTheDrawing() {
    BackendRegistry.Register(new HeadlessBackend());
    using var bitmap = G.Bitmaps.Create(20, 10);

    using (var g = G.Graphics.FromImage(bitmap))
      g.FillRectangle(G.Brushes.Red, 1, 2, 3, 4);

    var surface = (HeadlessBitmapSurface)bitmap;
    Assert.Multiple(() => {
      Assert.That(surface.Background.ToArgb(), Is.EqualTo(Color.White.ToArgb()), "opaque white, not transparent");
      Assert.That(surface.Recording.Operations, Has.Some.StartsWith("fill ").And.Contains("1,2,3,4"));
      Assert.That(surface.IsDisposed, Is.False, "disposing the graphics leaves the bitmap alone");
    });
  }

  [Test]
  public void Given_ALoadedPicture_When_DrawnOnFromImage_Then_ItIsRefused() {
    var picture = new HeadlessBackend().CreateImage(1, 1, [unchecked((int)0xFF000000)]);

    Assert.Multiple(() => {
      Assert.Throws<ArgumentException>(() => G.Graphics.FromImage(picture));
      Assert.Throws<ArgumentOutOfRangeException>(() => G.Bitmaps.Create(0, 3));
      Assert.Throws<PlatformNotSupportedException>(() => G.Bitmaps.Create(1, 1), "no backend registered");
    });
  }

  // ---- MeasureCharacterRanges ---------------------------------------------------------------------

  private static G.StringFormat Ranges(params G.CharacterRange[] ranges) {
    var format = new G.StringFormat();
    format.SetMeasurableCharacterRanges(ranges);
    return format;
  }

  [Test]
  public void Given_RangesOnOneLine_Then_EachRunsFromThePrefixWidthToTheEnd() {
    var (_, g) = Surface();

    var regions = g.MeasureCharacterRanges("Hello world", Font, new RectangleF(10, 20, 200, 40), Ranges(new(0, 5), new(6, 5), new(3, 0)));

    Assert.Multiple(() => {
      Assert.That(regions, Has.Length.EqualTo(3));
      Assert.That(regions[0].GetBounds(g), Is.EqualTo(new RectangleF(10, 20, 35, 16)));
      Assert.That(regions[1].GetBounds(g), Is.EqualTo(new RectangleF(52, 20, 35, 16)));
      Assert.That(regions[2].IsEmpty(g), Is.True, "an empty range");
    });
  }

  [Test]
  public void Given_ACentredFormat_Then_TheRangesMoveWithTheLine() {
    var (_, g) = Surface();
    var format = Ranges(new G.CharacterRange(1, 2));
    format.Alignment = G.StringAlignment.Center;
    format.LineAlignment = G.StringAlignment.Far;

    var box = g.MeasureCharacterRanges("abcd", Font, new RectangleF(0, 0, 100, 40), format)[0].GetBounds(g);

    // "abcd" is 28 wide, so it starts at 36; one line of 16 sits at the bottom of 40.
    Assert.That(box, Is.EqualTo(new RectangleF(43, 24, 14, 16)));
  }

  [Test]
  public void Given_WrappedText_Then_ARangeOnTheSecondLineIsMeasuredThere() {
    var (_, g) = Surface();

    // Each line holds two words of three: "aaa bbb" is 49 wide, "aaa bbb ccc" 77, wider than 60.
    var regions = g.MeasureCharacterRanges("aaa bbb ccc ddd", Font, new RectangleF(0, 0, 60, 100), Ranges(new(8, 3), new(4, 6)));

    Assert.Multiple(() => {
      Assert.That(regions[0].GetBounds(g), Is.EqualTo(new RectangleF(0, 16, 21, 16)), "ccc starts the second line");
      Assert.That(regions[1].GetBounds(g), Is.EqualTo(new RectangleF(0, 0, 49, 32)), "bbb c over two lines gives the box around both parts");
    });
  }

  [Test]
  public void Given_AHiddenHotkeyPrefix_Then_TheRangesIndexTheOriginalText() {
    var (_, g) = Surface();
    var format = Ranges(new G.CharacterRange(3, 2));
    format.HotkeyPrefix = G.HotkeyPrefix.Hide;

    // "&File" is drawn "File"; "le" is its third and fourth drawn letters.
    var box = g.MeasureCharacterRanges("&File", Font, new RectangleF(0, 0, 100, 20), format)[0].GetBounds(g);

    Assert.That(box, Is.EqualTo(new RectangleF(14, 0, 14, 16)));
  }

  [Test]
  public void Given_HardBreaks_Then_EachLineIsMeasuredOnItsOwn() {
    var (_, g) = Surface();

    var box = g.MeasureCharacterRanges("ab\r\ncd\nef", Font, new RectangleF(0, 0, 100, 100), Ranges(new G.CharacterRange(4, 1)))[0].GetBounds(g);

    Assert.That(box, Is.EqualTo(new RectangleF(0, 16, 7, 16)));
  }

  [Test]
  public void Given_BadRanges_Then_TheyAreRefused() {
    var (_, g) = Surface();

    Assert.Multiple(() => {
      Assert.Throws<ArgumentException>(() => g.MeasureCharacterRanges("ab", Font, new RectangleF(0, 0, 9, 9), Ranges(new G.CharacterRange(1, 2))));
      Assert.Throws<OverflowException>(() => new G.StringFormat().SetMeasurableCharacterRanges(new G.CharacterRange[33]));
      Assert.That(g.MeasureCharacterRanges("ab", Font, new RectangleF(0, 0, 9, 9), null), Is.Empty);
      Assert.That(new G.CharacterRange(1, 2), Is.EqualTo(new G.CharacterRange(1, 2)));
      Assert.That(new G.CharacterRange(1, 2) != new G.CharacterRange(2, 1), Is.True);
    });
  }

  /// <summary>An <see cref="IGraphics"/> with only the members it must have, to reach the default path clip.</summary>
  private sealed class PlainClip : IGraphics {
    public Rectangle? Pushed;
    public void FillRectangle(Color color, Rectangle bounds) { }
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) { }
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) { }
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) { }
    public void FillEllipse(Color color, Rectangle bounds) { }
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) { }
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) { }
    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment) { }
    public Size MeasureText(string text, Font font) => Size.Empty;
    public void DrawImage(IImage image, Rectangle bounds) { }
    public void PushClip(Rectangle bounds) => this.Pushed = bounds;
    public void PopClip() { }
  }
}
