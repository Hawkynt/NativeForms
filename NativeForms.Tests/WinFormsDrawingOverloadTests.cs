using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: the overloads of GDI+'s drawing calls: containers, images by parts, points, effects and with a callback, texts
/// that tell what fits, curves by segments, and spans. The numbers are those GDI+ 10.0.26100 gave on Windows Server 2025
/// for the same calls; where that capture drew with <c>PixelOffsetMode.Half</c>, its half pixel is taken off.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsDrawingOverloadTests {
  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics();
    return (recorder, new G.Graphics(recorder));
  }

  private static Font Font => new("Sans", 9f);

  /// <summary>The 6 × 4 picture of the captures.</summary>
  private static IImage Picture()
    => BackendRegistry.Resolve().CreateImage(6, 4, [.. Enumerable.Range(0, 24).Select(static i => (i % 6, i / 6) is var (x, y) ? unchecked((int)0xFF000000) | ((x * 40) + 20) << 16 | ((y * 60) + 20) << 8 | (x * y * 10) : 0)]);

  private static PointF Device(G.Graphics g, float x, float y) {
    PointF[] p = [new(x, y)];
    g.TransformPoints(G.CoordinateSpace.Device, G.CoordinateSpace.World, p);
    return p[0];
  }

  // ---- containers ---------------------------------------------------------------------------------

  private static void Prepare(G.Graphics g) {
    g.TranslateTransform(5, 7);
    g.ScaleTransform(2, 3);
    g.SmoothingMode = G.SmoothingMode.AntiAlias;
    g.TextContrast = 7;
    g.SetClip(new Rectangle(2, 2, 20, 10));
  }

  [Test]
  public void Given_AContainer_Then_ItStartsAfreshInsideTheTransformAndTheClipSoFar() {
    var (recorder, g) = Surface();
    Prepare(g);

    var container = g.BeginContainer();
    Assert.Multiple(() => {
      Assert.That(g.Transform.IsIdentity, Is.True);
      Assert.That(g.Clip.IsInfinite(g), Is.True);
      Assert.That((g.SmoothingMode, g.TextContrast, g.InterpolationMode), Is.EqualTo((G.SmoothingMode.None, 4, G.InterpolationMode.Bilinear)));
      Assert.That(g.VisibleClipBounds, Is.EqualTo(new RectangleF(2, 2, 20, 10)));
      Assert.That(Device(g, 1, 1), Is.EqualTo(new PointF(7, 10)));
      Assert.That((g.IsVisible(1, 1), g.IsVisible(3, 3), g.IsVisible(new Rectangle(0, 0, 3, 3)), g.IsVisible(new Rectangle(0, 0, 2, 2))), Is.EqualTo((false, true, true, false)));
    });

    g.TranslateTransform(1, 1);
    Assert.That((g.VisibleClipBounds, Device(g, 1, 1)), Is.EqualTo((new RectangleF(1, 1, 20, 10), new PointF(9, 13))));

    g.SetClip(new Rectangle(0, 0, 5, 50));
    Assert.That((Rectangle.Round(g.ClipBounds), Rectangle.Round(g.VisibleClipBounds)), Is.EqualTo((new Rectangle(0, 0, 5, 50), new Rectangle(1, 1, 4, 10))));
    g.FillRectangle(G.Brushes.Red, -50, -50, 200, 200);
    Assert.That(recorder.CurrentClip, Is.EqualTo(new Rectangle(9, 13, 8, 30)));

    g.ResetClip();
    Assert.That(recorder.CurrentClip, Is.EqualTo(new Rectangle(9, 13, 40, 30)));

    g.EndContainer(container);
    Assert.Multiple(() => {
      Assert.That(g.Transform.Elements, Is.EqualTo(new float[] { 2, 0, 0, 3, 5, 7 }));
      Assert.That((g.ClipBounds, g.SmoothingMode, g.TextContrast), Is.EqualTo((new RectangleF(2, 2, 20, 10), G.SmoothingMode.AntiAlias, 7)));
    });

    g.Dispose();
    Assert.That(recorder.Operations.Count(static o => o == "unclip"), Is.EqualTo(recorder.Operations.Count(static o => o.StartsWith("clip"))));
  }

  [TestCase(G.GraphicsUnit.Pixel, 24, 49)]
  [TestCase(G.GraphicsUnit.Point, 23.75f, 47.5f)]
  public void Given_AContainerWithRectangles_Then_TheSourceIsMappedToTheDestination(G.GraphicsUnit unit, float x, float y) {
    var (_, g) = Surface();
    Prepare(g);
    var container = g.BeginContainer(new RectangleF(10, 20, 50, 40), new RectangleF(2, 4, 100, 20), unit);
    Assert.Multiple(() => {
      Assert.That(g.Transform.IsIdentity, Is.True);
      Assert.That((Device(g, 1, 1).X, Device(g, 1, 1).Y), Is.EqualTo((x, y)).Within(1e-4));
      Assert.That(() => g.BeginContainer(new Rectangle(0, 0, 1, 1), new Rectangle(0, 0, 1, 1), G.GraphicsUnit.World), Throws.ArgumentException);
      Assert.That(() => g.BeginContainer(new Rectangle(0, 0, 1, 1), new Rectangle(0, 0, 1, 1), G.GraphicsUnit.Display), Throws.ArgumentException);
    });

    // An outer transform appended inside a container stays inside.
    g.ScaleTransform(2, 2);
    g.TranslateTransform(1, 1, G.MatrixOrder.Append);
    Assert.That(g.Transform.Elements, Is.EqualTo(new float[] { 2, 0, 0, 2, 1, 1 }));
    g.EndContainer(container);

    var empty = g.BeginContainer(new RectangleF(10, 20, 50, 40), new RectangleF(2, 4, 0, 20), G.GraphicsUnit.Pixel);
    Assert.That(g.Transform.Elements, Is.EqualTo(new float[] { 2, 0, 0, 3, 5, 7 }), "an empty source changes nothing");
    g.EndContainer(empty);
  }

  [Test]
  public void Given_NestedContainers_When_TheOuterOneEnds_Then_TheInnerOneIsLeftToo() {
    var (recorder, g) = Surface();
    Prepare(g);
    var outer = g.BeginContainer();
    g.ScaleTransform(2, 2);
    g.SetClip(new Rectangle(1, 1, 3, 3));
    g.BeginContainer(new RectangleF(1, 1, 2, 2), new RectangleF(0, 0, 1, 1), G.GraphicsUnit.Pixel);
    Assert.That(Device(g, 1, 1), Is.EqualTo(new PointF(17, 25)));
    g.SetClip(new Rectangle(0, 0, 1, 1));

    var state = g.Save();
    g.ResetTransform();
    g.Restore(state);

    g.EndContainer(outer);
    Assert.Multiple(() => {
      Assert.That(g.Transform.Elements, Is.EqualTo(new float[] { 2, 0, 0, 3, 5, 7 }));
      Assert.That(recorder.CurrentClip, Is.EqualTo(new Rectangle(9, 13, 40, 30)));
    });
  }

  // ---- images -------------------------------------------------------------------------------------

  [Test]
  public void Given_APartOfAnImageAndThreePoints_Then_ThePartFillsTheParallelogram() {
    var (recorder, g) = Surface();
    g.DrawImage(Picture(), new PointF[] { new(16, 2), new(16, 14), new(4, 2) }, new RectangleF(1, 1, 3, 2), G.GraphicsUnit.Pixel);
    Assert.That(recorder.Operations, Is.EqualTo(new[] { "clippath 16,2 16,14 4,14 4,2 Alternate", "image 6x4 @0,0,6,4 0,4,-6,0,22,-2", "unclip" }));

    recorder.Operations.Clear();
    g.DrawImage(Picture(), new Point[] { new(2, 3), new(14, 3), new(2, 11) }, new Rectangle(1, 1, 3, 2), G.GraphicsUnit.Pixel);
    Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 2,3,12,8", "image 6x4 @-2,-1,24,16", "unclip" }));
  }

  [Test]
  public void Given_TheWrongNumberOfPoints_Then_ItThrowsAsGdiPlusDoes() {
    var (_, g) = Surface();
    Assert.Multiple(() => {
      Assert.Throws<NotImplementedException>(() => g.DrawImage(Picture(), new PointF[4]));
      Assert.Throws<ArgumentException>(() => g.DrawImage(Picture(), new PointF[2], new RectangleF(0, 0, 1, 1), G.GraphicsUnit.Pixel));
      Assert.Throws<ArgumentNullException>(() => g.DrawImage(Picture(), (Point[])null!));
    });
  }

  [TestCase(G.GraphicsUnit.Pixel, "clip 2,2,12,8", "image 6x4 @2,2,24,16")]
  [TestCase(G.GraphicsUnit.Point, "clip 2,2,12,8", "image 6x4 @2,2,18,12")]
  public void Given_ASourceUnit_Then_ThePartIsMeasuredInIt(G.GraphicsUnit unit, string clip, string image) {
    var (recorder, g) = Surface();
    g.DrawImage(Picture(), new RectangleF(2, 2, 12, 8), new RectangleF(0, 0, 3, 2), unit);
    Assert.That(recorder.Operations, Is.EqualTo(new[] { clip, image, "unclip" }));
  }

  [TestCase(G.GraphicsUnit.World)]
  [TestCase(G.GraphicsUnit.Display)]
  public void Given_AUnitThatIsNoLength_Then_ItThrowsAsGdiPlusDoes(G.GraphicsUnit unit) {
    var (_, g) = Surface();
    Assert.Multiple(() => {
      Assert.Throws<ArgumentException>(() => g.DrawImage(Picture(), new RectangleF(2, 2, 12, 8), new RectangleF(0, 0, 3, 2), unit));
      Assert.Throws<ArgumentException>(() => g.DrawImage(Picture(), 3f, 2f, new RectangleF(1, 1, 3, 2), unit));
      Assert.Throws<ArgumentException>(() => g.DrawImage(Picture(), new G.InvertEffect(), new RectangleF(1, 1, 3, 2), null, unit));
    });
  }

  [Test]
  public void Given_APartAndAPoint_Then_ThePartIsDrawnAtItsOwnSize() {
    var (recorder, g) = Surface();
    g.DrawImage(Picture(), 3, 2, new Rectangle(1, 1, 3, 2), G.GraphicsUnit.Pixel);
    g.DrawImageUnscaled(Picture(), 2, 3, 2, 2);
    Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 3,2,3,2", "image 6x4 @2,1,6,4", "unclip", "image 6x4 @2,3,6,4" }));
  }

  [Test]
  public void Given_ACallback_Then_ItIsAskedOnceAndMayStopTheDrawing() {
    var (recorder, g) = Surface();
    var asked = new List<nint>();
    var stops = false;
    G.DrawImageAbort callback = data => {
      asked.Add(data);
      return stops;
    };
    void Draw() {
      g.DrawImage(Picture(), new Rectangle(2, 2, 12, 8), 0, 0, 6, 4, G.GraphicsUnit.Pixel, null, callback);
      g.DrawImage(Picture(), new Rectangle(2, 2, 12, 8), 0f, 0f, 6f, 4f, G.GraphicsUnit.Pixel, null, callback, 42);
      g.DrawImage(Picture(), new Point[] { new(16, 2), new(16, 14), new(4, 2) }, new Rectangle(0, 0, 6, 4), G.GraphicsUnit.Pixel, null, callback, 43);
    }

    Draw();
    Assert.That(asked, Is.EqualTo(new nint[] { 0, 42, 43 }));
    Assert.That(recorder.DrawnImages, Has.Count.EqualTo(3));

    stops = true;
    Assert.Throws<ExternalException>(Draw);
    Assert.That((asked.Count, recorder.DrawnImages.Count), Is.EqualTo((4, 3)));
  }

  private static IEnumerable<TestCaseData> Effects() {
    yield return new TestCaseData(new G.InvertEffect(), new uint[] { 0xFFC3AFF5, 0xFF9BAFEB, 0xFF73AFE1 }).SetArgDisplayNames("invert");
    yield return new TestCaseData(new G.BlurEffect(2, true), new uint[] { 0xF13D4C0A, 0xFF645014, 0xF1804C1B, 0xF13D8415, 0xFF648C28, 0xF1808435 }).SetArgDisplayNames("blur");
    yield return new TestCaseData(new G.BlurEffect(2, false), new uint[] { 0xFF40500B, 0xFF645014, 0xFF88501D, 0xFF408C16, 0xFF648C28, 0xFF888C3A }).SetArgDisplayNames("blur within");
    yield return new TestCaseData(new G.LevelsEffect(80, 0, 10), new uint[] { 0xFF314E00, 0xFF6A4E00, 0xFFA44E06, 0xFF31A400, 0xFF6AA415, 0xFFA4A431 }).SetArgDisplayNames("levels");
  }

  [TestCaseSource(nameof(Effects))]
  public void Given_AnEffect_Then_ThePartIsDrawnWithGdiPlusPixels(G.Effect effect, uint[] expected) {
    var (recorder, g) = Surface();
    g.DrawImage(Picture(), effect, new RectangleF(1, 1, 3, 2));

    var drawn = (HeadlessImage)recorder.DrawnImages[0];
    Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 1,1,3,2", "image 5x4 @0,0,5,4", "unclip" }));
    for (var i = 0; i < expected.Length; ++i)
      for (var shift = 0; shift < 32; shift += 8) {
        // GDI+ drew the capture on a transparent canvas, which rounds a translucent pixel's colours once more.
        var tolerance = expected[i] >> 24 == 0xFF ? 0 : 1;
        Assert.That((drawn.Pixels![((1 + (i / 3)) * 5) + 1 + (i % 3)] >> shift) & 0xFF, Is.EqualTo((expected[i] >> shift) & 0xFF).Within(tolerance), $"pixel {i}");
      }
  }

  [Test]
  public void Given_AnEffectATransformAndAttributes_Then_TheImageIsRecolouredAndMoved() {
    var (recorder, g) = Surface();
    using var attributes = new G.ImageAttributes();
    attributes.SetColorMatrix(new G.ColorMatrix { Matrix00 = 0, Matrix02 = 1, Matrix20 = 1, Matrix22 = 0 });
    using var matrix = new G.Matrix(2, 0, 0, 3, 5, 4);
    g.TranslateTransform(100, 200);
    g.DrawImage(Picture(), new G.InvertEffect(), new RectangleF(1, 1, 3, 2), matrix, G.GraphicsUnit.Pixel, attributes);
    g.DrawImage(Picture(), (G.Effect?)null);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 107,207,6,6", "image 5x4 @105,204,10,12", "unclip", "clip 100,200,6,4", "image 6x4 @100,200,6,4", "unclip" }));
      Assert.That((uint)((HeadlessImage)recorder.DrawnImages[0]).Pixels![0], Is.EqualTo(0xFFFFEBEB));
      Assert.That(g.Transform.OffsetX, Is.EqualTo(100));
      Assert.Throws<ObjectDisposedException>(() => {
        var gone = new G.InvertEffect();
        gone.Dispose();
        g.DrawImage(Picture(), gone);
      });
    });
  }

  [Test]
  public void Given_ATextureWithAttributes_Then_ItIsRecolouredAndDoesNotRepeatUnlessTheySay() {
    using var attributes = new G.ImageAttributes();
    attributes.SetColorMatrix(new G.ColorMatrix { Matrix00 = 0, Matrix02 = 1, Matrix20 = 1, Matrix22 = 0 });
    using var part = new G.TextureBrush(Picture(), new Rectangle(1, 1, 3, 2), attributes);
    using var plain = new G.TextureBrush(Picture(), new RectangleF(1, 1, 3, 2), null);
    Assert.Multiple(() => {
      Assert.That((part.WrapMode, plain.WrapMode), Is.EqualTo((G.WrapMode.Clamp, G.WrapMode.Tile)));
      Assert.That((uint)part.Solid.ToArgb(), Is.EqualTo(0xFF0A503C));
      Assert.That((uint)plain.Solid.ToArgb(), Is.EqualTo(0xFF3C500A));
    });
  }

  // ---- text ---------------------------------------------------------------------------------------

  // The headless font is 7 pixels a character and 16 a line; the counts are those of the capture's lines.
  [TestCase("The quick brown fox jumps", 100, 20, 0, 20, 2, 63, 20)]
  [TestCase("The quick brown fox jumps", 100, 19, 0, 10, 1, 63, 16)]
  [TestCase("The quick brown fox jumps", 100, 47, StringFormatFlags_LineLimit, 20, 2, 63, 32)]
  [TestCase("The quick brown fox jumps", 100, 500, 0, 25, 3, 63, 48)]
  [TestCase("The quick brown fox jumps", 100, 3, 0, 0, 0, 0, 0)]
  [TestCase("The quick brown fox jumps", 0, 0, 0, 25, 1, 175, 16)]
  [TestCase("The quick brown fox jumps", 100, 500, StringFormatFlags_NoWrap, 14, 1, 98, 16)]
  [TestCase("one\ntwo\r\nthree\n", 100, 20, 0, 9, 2, 21, 20)]
  [TestCase("one\ntwo\r\nthree\n", 100, 500, 0, 15, 3, 35, 48)]
  [TestCase("short", 100, 3, 0, 5, 1, 35, 3)]
  [TestCase("", 100, 30, 0, 0, 0, 0, 0)]
  public void Given_AnArea_Then_TheTextTellsWhatFits(string text, int width, int height, int flags, int characters, int lines, int measuredWidth, int measuredHeight) {
    var (_, g) = Surface();
    using var format = new G.StringFormat((G.StringFormatFlags)flags);
    var size = g.MeasureString(text, Font, new SizeF(width, height), format, out var fitted, out var filled);
    Assert.That((fitted, filled, size), Is.EqualTo((characters, lines, new SizeF(measuredWidth, measuredHeight))));

    size = g.MeasureString(text.AsSpan(), Font, new SizeF(width, height), format, out fitted, out filled);
    Assert.That((fitted, filled, size), Is.EqualTo((characters, lines, new SizeF(measuredWidth, measuredHeight))));
  }

  private const int StringFormatFlags_LineLimit = (int)G.StringFormatFlags.LineLimit;
  private const int StringFormatFlags_NoWrap = (int)G.StringFormatFlags.NoWrap;

  [Test]
  public void Given_Hotkeys_Then_TheirAmpersandsCountAsFitted() {
    var (_, g) = Surface();
    using var format = new G.StringFormat { HotkeyPrefix = G.HotkeyPrefix.Show };
    _ = g.MeasureString("&File &Edit && more", Font, new SizeF(100, 19), format, out var fitted, out var lines);
    Assert.That((fitted, lines), Is.EqualTo((15, 1)));
  }

  [Test]
  public void Given_ATextOverPages_When_EachGoesOnAfterWhatFitted_Then_EveryWordIsDrawnOnce() {
    var (recorder, g) = Surface();
    var rest = "one two three four five six seven eight nine ten eleven twelve";
    var pages = 0;
    for (; rest.Length > 0; ++pages) {
      _ = g.MeasureString(rest, Font, new SizeF(60, 40), null, out var fitted, out _);
      g.DrawString(rest[..fitted], Font, G.Brushes.Black, new RectangleF(0, 0, 60, 40));
      rest = rest[fitted..];
    }

    Assert.That(pages, Is.EqualTo(3));
    Assert.That(string.Join(' ', recorder.TextDraws.Select(static d => d.Text.Trim())).Split(' ', StringSplitOptions.RemoveEmptyEntries), Has.Length.EqualTo(12));
  }

  // ---- curves -------------------------------------------------------------------------------------

  private static readonly PointF[] _Points = [new(10, 10), new(30, 60), new(60, 20), new(90, 70), new(110, 30)];

  [Test]
  public void Given_SomeSegmentsOfACurve_Then_TheyAreThoseOfTheWholeOne() {
    static string Points(Action<G.Graphics> draw) {
      var (recorder, g) = Surface();
      draw(g);
      return string.Join('\n', recorder.Operations);
    }

    var whole = Points(static g => g.DrawCurve(G.Pens.Black, _Points));
    Assert.Multiple(() => {
      Assert.That(Points(static g => g.DrawCurve(G.Pens.Black, _Points, 0, 4)), Is.EqualTo(whole));
      var middle = Points(static g => g.DrawCurve(G.Pens.Black, _Points, 1, 2));
      Assert.That(middle, Does.Contain("30,60").And.Contain("90,70").And.Not.Contain("10,10").And.Not.Contain("110,30"));
      foreach (var (offset, count) in new[] { (0, 0), (0, 5), (4, 1), (-1, 2) })
        Assert.Throws<ArgumentException>(() => Points(g => g.DrawCurve(G.Pens.Black, _Points, offset, count)));
    });
  }

  // ---- spans --------------------------------------------------------------------------------------

  [Test]
  public void Given_Spans_Then_TheyDrawWhatArraysDraw() {
    Point[] points = [.. _Points.Select(Point.Round)];
    Point[] seven = [.. points, new(120, 60), new(130, 10)];
    var floats = Array.ConvertAll(seven, static p => (PointF)p);
    Rectangle[] boxes = [new(1, 2, 3, 4), new(5, 6, 7, 8)];
    var boxesF = Array.ConvertAll(boxes, static r => (RectangleF)r);
    var (pen, brush, font) = (G.Pens.Black, G.Brushes.Red, Font);
    var calls = new (string Name, Action<G.Graphics> Array, Action<G.Graphics> Span, Action<G.Graphics> Floats)[] {
      ("lines", g => g.DrawLines(pen, points), g => g.DrawLines(pen, points.AsSpan()), g => g.DrawLines(pen, _Points.AsSpan())),
      ("polygon", g => g.DrawPolygon(pen, points), g => g.DrawPolygon(pen, points.AsSpan()), g => g.DrawPolygon(pen, _Points.AsSpan())),
      ("fill polygon", g => g.FillPolygon(brush, points), g => g.FillPolygon(brush, points.AsSpan()), g => g.FillPolygon(brush, _Points.AsSpan())),
      ("rectangles", g => g.DrawRectangles(pen, boxes), g => g.DrawRectangles(pen, boxes.AsSpan()), g => g.DrawRectangles(pen, boxesF.AsSpan())),
      ("fill rectangles", g => g.FillRectangles(brush, boxes), g => g.FillRectangles(brush, boxes.AsSpan()), g => g.FillRectangles(brush, boxesF.AsSpan())),
      ("beziers", g => g.DrawBeziers(pen, seven), g => g.DrawBeziers(pen, seven.AsSpan()), g => g.DrawBeziers(pen, floats.AsSpan())),
      ("curve", g => g.DrawCurve(pen, points), g => g.DrawCurve(pen, points.AsSpan()), g => g.DrawCurve(pen, _Points.AsSpan())),
      ("curve part", g => g.DrawCurve(pen, points, 1, 2, 0.7f), g => g.DrawCurve(pen, points.AsSpan(), 1, 2, 0.7f), g => g.DrawCurve(pen, _Points.AsSpan(), 1, 2, 0.7f)),
      ("closed curve", g => g.DrawClosedCurve(pen, points), g => g.DrawClosedCurve(pen, points.AsSpan()), g => g.DrawClosedCurve(pen, _Points.AsSpan())),
      ("tense curve", g => g.DrawClosedCurve(pen, points, 1, FillMode.Winding), g => g.DrawClosedCurve(pen, points.AsSpan(), 1, FillMode.Winding), g => g.DrawClosedCurve(pen, _Points.AsSpan(), 1, FillMode.Alternate)),
      ("fill curve", g => g.FillClosedCurve(brush, points, FillMode.Winding, 0.3f), g => g.FillClosedCurve(brush, points.AsSpan(), FillMode.Winding, 0.3f), g => g.FillClosedCurve(brush, _Points.AsSpan(), FillMode.Winding, 0.3f)),
      ("text", g => g.DrawString("one two", font, brush, 3, 4), g => g.DrawString("one two".AsSpan(), font, brush, 3, 4), g => g.DrawString("one two".AsSpan(), font, brush, new PointF(3, 4))),
      ("text in a box", g => g.DrawString("one two", font, brush, new RectangleF(3, 4, 30, 40)), g => g.DrawString("one two".AsSpan(), font, brush, new RectangleF(3, 4, 30, 40)), g => g.DrawString("one two".AsSpan(), font, brush, new RectangleF(3, 4, 30, 40), null)),
    };
    Assert.Multiple(() => {
      foreach (var (name, array, span, fractions) in calls) {
        var (expected, first) = Surface();
        var (actual, second) = Surface();
        var (fractional, third) = Surface();
        array(first);
        span(second);
        fractions(third);
        Assert.That(expected.Operations, Is.Not.Empty, name);
        Assert.That(actual.Operations, Is.EqualTo(expected.Operations), name);
        Assert.That(fractional.Operations, Is.EqualTo(expected.Operations), name + " of fractions");
      }
    });
  }

  [Test]
  public void Given_SpansOfAPathAndABrush_Then_TheyMakeWhatArraysMake() {
    PointF[] fractions = [.. _Points];
    Point[] points = [.. _Points.Select(Point.Round)];
    using var array = new G.GraphicsPath();
    array.AddLines(points);
    array.AddPolygon(points);
    array.AddRectangles(new Rectangle[] { new(1, 2, 3, 4) });
    array.AddCurve(points);
    array.AddClosedCurve(points, 0.7f);
    using var span = new G.GraphicsPath();
    span.AddLines(points.AsSpan());
    span.AddPolygon(points.AsSpan());
    span.AddRectangles(new Rectangle[] { new(1, 2, 3, 4) }.AsSpan());
    span.AddCurve(points.AsSpan());
    span.AddClosedCurve(fractions.AsSpan(), 0.7f);
    Assert.That(span.PathPoints, Is.EqualTo(array.PathPoints));
    Assert.That(span.PathTypes, Is.EqualTo(array.PathTypes));

    using var brush = new G.PathGradientBrush(points);
    using var other = new G.PathGradientBrush(fractions.AsSpan());
    Assert.That(other.Rectangle, Is.EqualTo(brush.Rectangle));

    using var matrix = new G.Matrix(2, 0, 0, 3, 5, 7);
    matrix.TransformPoints(points.AsSpan()[..1]);
    matrix.TransformVectors(points.AsSpan()[1..2]);
    Assert.That((points[0], points[1], points[2]), Is.EqualTo((new Point(25, 37), new Point(60, 180), new Point(60, 20))));
  }

  [Test]
  public void Given_ARegionOrAPathAndAGraphics_Then_TheTransformDoesNotMoveTheRegion() {
    var (_, g) = Surface();
    g.TranslateTransform(100, 100);
    using var region = new G.Region(new Rectangle(2, 2, 5, 5));
    using var path = new G.GraphicsPath();
    path.AddRectangle(new Rectangle(2, 2, 5, 5));
    Assert.Multiple(() => {
      Assert.That((region.IsVisible(3, 3, g), region.IsVisible(3f, 3f, g), region.IsVisible(new Rectangle(0, 0, 2, 2), g)), Is.EqualTo((true, true, false)));
      Assert.That((region.IsVisible(0f, 0f, 3f, 3f, g), region.IsVisible(6, 6, 2, 2), region.IsVisible(new PointF(7, 7), null)), Is.EqualTo((true, true, false)));
      Assert.That((path.IsVisible(3, 3, g), path.IsVisible(new PointF(103, 103), g), path.IsVisible(3f, 3f, null)), Is.EqualTo((true, false, true)));
    });
  }
}
