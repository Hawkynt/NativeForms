using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>#470: GDI+'s drawing model on top of <see cref="IGraphics"/>, as the importer's converted paint handlers use it.</summary>
[TestFixture]
internal sealed partial class WinFormsDrawingCompatTests {
  private static readonly Font _Font = new("Sans", 9);

  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics();
    return (recorder, new G.Graphics(recorder));
  }

  [Test]
  public void Given_FillRectangleWithANamedBrush_Then_TheSurfaceFillsWithThatColour() {
    var (recorder, g) = Surface();

    g.FillRectangle(G.Brushes.Red, new Rectangle(1, 2, 30, 40));

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "fill #FFFF0000 1,2,30,40" }));
  }

  [Test]
  public void Given_APenOfWidthTwo_When_DrawingALine_Then_ItIsATwoPixelLineInThePensColour() {
    var (recorder, g) = Surface();
    using var pen = new G.Pen(Color.Blue, 2);

    g.DrawLine(pen, 0, 5, 20, 5);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "line #FF0000FF 0,5-20,5" }));
      Assert.That(recorder.StrokeWidths, Is.EqualTo(new[] { 2 }));
    });
  }

  [TestCase(TextFormatFlags.Default, ContentAlignment.TopLeft)]
  [TestCase(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, ContentAlignment.MiddleCenter)]
  [TestCase(TextFormatFlags.Right | TextFormatFlags.Bottom, ContentAlignment.BottomRight)]
  [TestCase(TextFormatFlags.Right | TextFormatFlags.VerticalCenter, ContentAlignment.MiddleRight)]
  public void Given_TextRendererFlags_Then_TheTextIsAlignedAsTheyAsk(TextFormatFlags flags, ContentAlignment expected) {
    var (recorder, g) = Surface();

    G.TextRenderer.DrawText(g, "&Save", _Font, new Rectangle(0, 0, 200, 40), Color.Black, flags);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { $"text \"Save\" #FF000000 {expected} @0,0" }), "the hotkey ampersand is not drawn");
  }

  [Test]
  public void Given_TextRendererWithoutFlags_Then_ARectangleCentresAndNoPrefixKeepsTheAmpersand() {
    var (recorder, g) = Surface();

    G.TextRenderer.DrawText(g, "A&B", _Font, new Rectangle(0, 0, 200, 40), Color.Black);
    G.TextRenderer.DrawText(g, "A&B", _Font, new Rectangle(0, 0, 200, 40), Color.Black, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "text \"AB\" #FF000000 MiddleCenter @0,0", "text \"A&B\" #FF000000 TopLeft @0,0" }));
  }

  [Test]
  public void Given_DrawStringWithACentredFormat_Then_TheTextIsCentredInTheLayoutRectangle() {
    var (recorder, g) = Surface();
    using var format = new G.StringFormat { Alignment = G.StringAlignment.Center, LineAlignment = G.StringAlignment.Center };
    using var brush = new G.SolidBrush(Color.Green);

    g.DrawString("January", _Font, brush, new RectangleF(10, 20, 100, 30), format);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "text \"January\" #FF008000 MiddleCenter @10,20" }));
      Assert.That(recorder.TextRects.Single().Bounds, Is.EqualTo(new Rectangle(10, 20, 100, 30)));
    });
  }

  [Test]
  public void Given_DrawStringWiderThanItsRectangle_Then_ItWrapsBetweenWordsLineByLine() {
    var (recorder, g) = Surface();

    // The recorder measures 7 pixels a character and 16 a line: "one two" is 49 wide.
    g.DrawString("one two three", _Font, G.Brushes.Black, new RectangleF(0, 0, 60, 100));

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "text \"one two\" #FF000000 TopLeft @0,0", "text \"three\" #FF000000 TopLeft @0,16" }));
  }

  [Test]
  public void Given_DrawStringAtAPoint_Then_TheTextBoxIsItsMeasuredSize() {
    var (recorder, g) = Surface();

    g.DrawString("abc", _Font, G.Brushes.Black, 5, 6);
    var size = g.MeasureString("abc", _Font);

    Assert.Multiple(() => {
      Assert.That(recorder.TextRects.Single().Bounds, Is.EqualTo(new Rectangle(5, 6, 21, 16)));
      Assert.That(size, Is.EqualTo(new SizeF(21, 16)));
    });
  }

  [Test]
  public void Given_ARectangleOutline_Then_ItCoversOneMorePixelEachWayAsInGdiPlus() {
    var (recorder, g) = Surface();

    g.DrawRectangle(G.Pens.Black, 2, 3, 10, 5);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "rect #FF000000 2,3,11,6" }));
  }

  [TestCase(2, "rect #FF000000 1,2,12,7")]
  [TestCase(3, "rect #FF000000 1,2,13,8")]
  [TestCase(4, "rect #FF000000 0,1,14,9")]
  public void Given_AWidePen_Then_TheRectangleOutlineIsCentredOnIt(int width, string expected) {
    var (recorder, g) = Surface();

    g.DrawRectangle(new G.Pen(Color.Black, width), 2, 3, 10, 5);

    Assert.That((recorder.Operations.Single(), recorder.StrokeWidths.Single()), Is.EqualTo((expected, width)));
  }

  [Test]
  public void Given_ATranslateAndScaleTransform_Then_ShapesMoveAndGrowAndPensWiden() {
    var (recorder, g) = Surface();
    using var pen = new G.Pen(Color.Black, 1);

    g.TranslateTransform(10, 5);
    g.ScaleTransform(2, 2);
    g.FillRectangle(G.Brushes.Red, 1, 1, 4, 3);
    g.DrawLine(pen, 0, 0, 5, 0);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "fill #FFFF0000 12,7,8,6", "line #FF000000 10,5-20,5" }));
      Assert.That(recorder.StrokeWidths, Is.EqualTo(new[] { 2 }), "the scale widens the pen");
    });
  }

  [Test]
  public void Given_ARotation_Then_ARectangleBecomesAPolygonThroughItsTurnedCorners() {
    var (recorder, g) = Surface();

    g.RotateTransform(90);
    g.FillRectangle(G.Brushes.Red, 0, 0, 10, 5);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "fillpolygon #FFFF0000 0,0 0,10 -5,10 -5,0" }));
  }

  [Test]
  public void Given_TransformsWithAppendOrder_Then_TheyApplyAfterTheExistingOnes() {
    var (recorder, g) = Surface();

    g.ScaleTransform(2, 2);
    g.TranslateTransform(10, 0, G.MatrixOrder.Append);
    g.FillRectangle(G.Brushes.Red, 1, 0, 1, 1);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "fill #FFFF0000 12,0,2,2" }));
  }

  [Test]
  public void Given_SetClipResetClipAndDispose_Then_TheSurfaceClipStackIsBalanced() {
    var (recorder, g) = Surface();

    g.SetClip(new Rectangle(0, 0, 50, 20));
    g.IntersectClip(new Rectangle(10, 0, 100, 100));
    g.ResetClip();
    g.SetClip(new Rectangle(1, 1, 2, 2));
    g.Dispose();

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 0,0,50,20", "unclip", "clip 10,0,40,20", "unclip", "clip 1,1,2,2", "unclip" }));
  }

  [Test]
  public void Given_SaveAndRestore_Then_TheTransformAndClipComeBack() {
    var (recorder, g) = Surface();
    g.TranslateTransform(5, 5);
    var state = g.Save();
    g.TranslateTransform(100, 100);
    g.SetClip(new Rectangle(0, 0, 10, 10));

    g.Restore(state);
    g.FillRectangle(G.Brushes.Red, 0, 0, 1, 1);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 105,105,10,10", "unclip", "fill #FFFF0000 5,5,1,1" }));
      Assert.That(g.Transform.OffsetX, Is.EqualTo(5));
      Assert.That(g.ClipBounds.Width, Is.GreaterThan(1e6), "no clip after the restore");
    });
  }

  [Test]
  public void Given_APathOfTwoRectangles_Then_ItFillsAsOneShapeWithAHoleAndStrokesEachFigure() {
    var (recorder, g) = Surface();
    using var path = new G.GraphicsPath();
    path.AddRectangle(new Rectangle(0, 0, 10, 10));
    path.AddRectangle(new Rectangle(3, 3, 4, 4));

    g.FillPath(G.Brushes.Black, path);
    g.DrawPath(G.Pens.Black, path);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[0], Is.EqualTo("fillpath #FF000000 0,0 10,0 10,10 0,10 | 3,3 7,3 7,7 3,7 Alternate"));
      Assert.That(recorder.Operations.Skip(1), Is.EqualTo(new[] { "polygon #FF000000 0,0 10,0 10,10 0,10 t1", "polygon #FF000000 3,3 7,3 7,7 3,7 t1" }));
      Assert.That(path.IsVisible(1, 1), Is.True);
      Assert.That(path.IsVisible(5, 5), Is.False, "the alternate rule makes the inner rectangle a hole");
    });
  }

  [Test]
  public void Given_ARoundedRectangleBuiltFromArcs_Then_ItIsOneClosedFigureInsideItsBox() {
    using var path = new G.GraphicsPath();
    path.AddArc(0, 0, 10, 10, 180, 90);
    path.AddArc(30, 0, 10, 10, 270, 90);
    path.AddArc(30, 20, 10, 10, 0, 90);
    path.AddArc(0, 20, 10, 10, 90, 90);
    path.CloseFigure();

    var bounds = path.GetBounds();
    var (recorder, g) = Surface();
    g.FillPath(G.Brushes.Black, path);
    Assert.Multiple(() => {
      Assert.That(recorder.Operations.Single(), Does.Not.Contain("|"), "one figure");
      Assert.That(bounds.Left, Is.EqualTo(0).Within(0.01));
      Assert.That(bounds.Right, Is.EqualTo(40).Within(0.01));
      Assert.That(bounds.Bottom, Is.EqualTo(30).Within(0.01));
      Assert.That(path.IsVisible(20, 15), Is.True);
      Assert.That(path.IsVisible(0.2f, 0.2f), Is.False, "the corner is rounded off");
    });
  }

  [Test]
  public void Given_RoundedRectangleCalls_Then_TheyMatchTheShapeBuiltFromArcs() {
    using var path = new G.GraphicsPath();
    path.AddRoundedRectangle(new Rectangle(0, 0, 40, 30), new Size(5, 5));
    var (recorder, g) = Surface();
    using var pen = new G.Pen(Color.Blue);
    pen.SetLineCap(G.LineCap.Round, G.LineCap.Square, G.DashCap.Flat);

    g.FillRoundedRectangle(G.Brushes.Black, new Rectangle(0, 0, 40, 30), new Size(5, 5));
    g.DrawRoundedRectangle(pen, new Rectangle(0, 0, 40, 30), new Size(5, 5));
    Assert.Multiple(() => {
      Assert.That(path.IsVisible(20, 15), Is.True);
      Assert.That(path.IsVisible(0.2f, 0.2f), Is.False, "the corner is rounded off");
      Assert.That(path.GetLastPoint(), Is.EqualTo(new PointF(2.5f, 0)).Using<PointF>(static (a, b) => MathF.Abs(a.X - b.X) + MathF.Abs(a.Y - b.Y) < 0.01f), "the last arc ends on the top edge");
      Assert.That(recorder.Operations, Has.Count.EqualTo(2));
      Assert.That(recorder.Operations[0], Does.StartWith("fillpolygon "));
      Assert.That(recorder.Operations[1], Does.StartWith("polygon "));
      Assert.That((pen.StartCap, pen.EndCap), Is.EqualTo((G.LineCap.Round, G.LineCap.Square)));
    });
  }

  [Test]
  public void Given_AVerticalGradientBrush_Then_TheRectangleIsFilledFromTheFirstColourToTheSecond() {
    var (recorder, g) = Surface();
    using var brush = new G.LinearGradientBrush(new Rectangle(0, 0, 10, 4), Color.Black, Color.White, G.LinearGradientMode.Vertical);

    g.FillRectangle(brush, new Rectangle(0, 0, 10, 4));

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[0], Is.EqualTo("fill #FF000000 0,0,10,1"));
      Assert.That(recorder.Operations[^1], Is.EqualTo("fill #FFFFFFFF 0,3,10,1"));
    });
  }

  [Test]
  public void Given_ControlPaintShades_Then_TheyFollowWinFormsLuminosityRules() {
    Assert.Multiple(() => {
      Assert.That(G.ControlPaint.LightLight(Color.Blue).ToArgb(), Is.EqualTo(Color.FromArgb(128, 128, 255).ToArgb()));
      Assert.That(G.ControlPaint.DarkDark(Color.Blue).ToArgb(), Is.EqualTo(Color.Black.ToArgb()));
      Assert.That(G.ControlPaint.Light(Color.Gray).GetBrightness(), Is.GreaterThan(Color.Gray.GetBrightness()));
      Assert.That(G.ControlPaint.Dark(Color.Gray).GetBrightness(), Is.LessThan(Color.Gray.GetBrightness()));
    });
  }

  [Test]
  public void Given_SystemBrushesAndPens_Then_TheyCarryTheThemeColours() {
    var theme = Application.Theme ?? Application.SystemTheme;

    Assert.Multiple(() => {
      Assert.That(((G.SolidBrush)G.SystemBrushes.Control).Color, Is.EqualTo(theme.ControlBackground));
      Assert.That(G.SystemPens.Highlight.Color, Is.EqualTo(theme.SelectionBackground));
      Assert.That(G.SystemColors.WindowText, Is.EqualTo(theme.ControlText));
      Assert.That(() => ((G.SolidBrush)G.Brushes.Red).Color = Color.Blue, Throws.ArgumentException, "shared brushes cannot be changed");
    });
  }

  [Test]
  public void Given_SystemFonts_Then_EachRoleIsTheThemesFontAndOnlyTheirNamesAreFound() {
    var font = (Application.Theme ?? Application.SystemTheme).DefaultFont;

    Assert.Multiple(() => {
      Assert.That(new[] { G.SystemFonts.CaptionFont, G.SystemFonts.SmallCaptionFont, G.SystemFonts.MenuFont, G.SystemFonts.StatusFont,
        G.SystemFonts.MessageBoxFont, G.SystemFonts.IconTitleFont, G.SystemFonts.DefaultFont, G.SystemFonts.DialogFont }, Is.All.EqualTo(font));
      Assert.That(G.SystemFonts.GetFontByName("MenuFont"), Is.EqualTo(font));
      Assert.That(G.SystemFonts.GetFontByName("menuFont"), Is.Null, "the name is matched as GDI+ matches it, case and all");
      Assert.That(G.SystemFonts.GetFontByName("Nonsense"), Is.Null);
    });
  }

  [Test]
  public void Given_ControlPaintBordersAndFocus_Then_TheyAreLinesInsideTheRectangle() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawBorder(g, new Rectangle(0, 0, 10, 5), Color.Red, G.ButtonBorderStyle.Solid);
    G.ControlPaint.DrawFocusRectangle(g, new Rectangle(0, 0, 10, 5));

    Assert.Multiple(() => {
      Assert.That(recorder.Operations.Take(4), Is.EqualTo(new[] {
        "line #FFFF0000 0,0-9,0", "line #FFFF0000 0,0-0,4", "line #FFFF0000 0,4-9,4", "line #FFFF0000 9,0-9,4",
      }));
      Assert.That(recorder.Operations.Skip(4), Has.All.EndsWith("Dot"));
      Assert.That(recorder.StayedInBounds, Is.True);
    });
  }

  [Test]
  public void Given_DrawImageOfASourcePart_Then_TheWholeImageIsScaledToMatchAndClippedToTheDestination() {
    var (recorder, g) = Surface();
    var image = new TestImage(20, 10);

    g.DrawImage(image, new Rectangle(100, 100, 20, 20), new Rectangle(10, 0, 10, 10), G.GraphicsUnit.Pixel);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 100,100,20,20", "image 20x10 @80,100,40,20", "unclip" }));
  }

  [Test]
  public void The_converted_paint_calls_allocate_nothing_once_warm() {
    var g = new G.Graphics(new NullGraphics());
    using var pen = new G.Pen(Color.Blue, 2);
    var points = new[] { new Point(0, 0), new Point(10, 0), new Point(5, 8) };
    using var format = new G.StringFormat { Alignment = G.StringAlignment.Center };

    void Paint() {
      g.FillRectangle(G.Brushes.Red, new Rectangle(1, 2, 3, 4));
      g.DrawLine(pen, 0, 0, 10, 10);
      g.DrawRectangle(pen, 1, 1, 5, 5);
      g.FillPolygon(G.Brushes.Red, points);
      g.DrawEllipse(pen, 0, 0, 10, 10);
      g.DrawString("x", _Font, G.Brushes.Black, new RectangleF(0, 0, 50, 20), format);
      g.SetClip(new Rectangle(0, 0, 5, 5));
      g.ResetClip();
    }

    Paint();
    var allocated = AllocationMeter.Measure(() => Paint(), 1, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }

  private sealed partial class TestImage(int width, int height) : IImage {
    public int Width => width;
    public int Height => height;
    public void Dispose() { }
  }

  [Test]
  public void Right_to_left_text_starts_at_the_right_edge() {
    var surface = new RecordingGraphics();
    using var g = new G.Graphics(surface);
    var format = new G.StringFormat(G.StringFormatFlags.DirectionRightToLeft);

    g.DrawString("12", DefaultTheme.Instance.DefaultFont, G.Brushes.Black, new RectangleF(10, 0, 100, 20), format);
    g.DrawString("12", DefaultTheme.Instance.DefaultFont, G.Brushes.Black, 50, 0, format);

    var draws = surface.Operations.Where(static o => o.StartsWith("text", StringComparison.Ordinal)).ToArray();
    Assert.That(draws[0], Does.Contain("TopRight @10,0"));
    Assert.That(draws[1], Does.Contain("TopRight @36,0"), "the text ends at the point");
  }

  [Test]
  public void A_picture_from_the_resources_is_drawn_as_its_current_frame() {
    var (recorder, g) = Surface();
    var backend = new HeadlessBackend();
    BackendRegistry.Clear();
    BackendRegistry.Register(backend);
    try {
      using var picture = new AnimatedImage(new DecodedImage(2, 1, [new ImageFrame([-1, -1], 0)], 0));

      g.DrawImage(picture, new Rectangle(1, 2, 4, 2));
      g.DrawImage(picture, new[] { new Point(0, 0), new Point(0, 2), new Point(-1, 0) });

      Assert.That(recorder.DrawnImages, Has.Count.EqualTo(2).And.None.InstanceOf<AnimatedImage>());
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Text_under_a_scale_of_its_own_for_each_axis_is_squeezed_not_shrunk() {
    var (recorder, g) = Surface();
    g.TranslateTransform(20, 0);
    g.ScaleTransform(0.5f, 1);

    g.DrawString("W", _Font, G.Brushes.Black, 0, 0);

    Assert.That(recorder.Operations.Single(o => o.StartsWith("text", StringComparison.Ordinal)), Does.EndWith(" 0.5,0,0,1,20,0"));
  }
}
