using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: a GDI+ linear gradient shaped by a <c>Blend</c> or made of several colours, filled through a <see cref="PixelPattern"/>.</summary>
[TestFixture]
internal sealed class WinFormsLinearGradientBlendTests {
  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics();
    return (recorder, new G.Graphics(recorder));
  }

  /// <summary>Black to white across 0..20, left to right.</summary>
  private static G.LinearGradientBrush Across(float angle = 0) => new(new RectangleF(0, 0, 20, 20), Color.Black, Color.White, angle);

  private static Color Pixel((int[] Argb, int Width, int Height, Matrix3x2 Transform, PatternWrap Wrap) pattern, int x, int y)
      => Color.FromArgb(pattern.Argb[((y - (int)pattern.Transform.M32) * pattern.Width) + x - (int)pattern.Transform.M31]);

  [Test]
  public void Given_AGradientOfTwoColours_Then_ItStillFillsAsAGradientWithoutAPattern() {
    var (recorder, g) = Surface();
    using var brush = Across();

    g.FillRectangle(brush, 0, 0, 20, 20);

    Assert.Multiple(() => {
      Assert.That(recorder.FilledPatterns, Is.Empty);
      Assert.That(brush.Blend, Is.Not.Null, "GDI+ reads a default blend of one factor");
      Assert.That((brush.Blend!.Factors, brush.Blend.Positions), Is.EqualTo((new[] { 1f }, new[] { 1f })));
    });
  }

  [Test]
  public void Given_ABlend_Then_ItShapesHowMuchOfTheEndColourEachPositionHas() {
    var (recorder, g) = Surface();
    using var brush = Across();
    brush.Blend = new G.Blend(3) { Factors = [0, 1, 0], Positions = [0, 0.5f, 1] };

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That(Pixel(pattern, 0, 10).R, Is.LessThan(20), "the start colour at the start");
      Assert.That(Pixel(pattern, 10, 10).R, Is.GreaterThan(235), "all of the end colour in the middle");
      Assert.That(Pixel(pattern, 19, 10).R, Is.LessThan(20), "back to the start colour at the end");
      Assert.That(Pixel(pattern, 5, 3).R, Is.InRange(115, 140), "halfway up the ramp, on every row");
    });
  }

  [Test]
  public void Given_InterpolationColours_Then_TheyReplaceTheTwoColours() {
    var (recorder, g) = Surface();
    using var brush = Across();
    brush.InterpolationColors = new G.ColorBlend(3) { Colors = [Color.Red, Color.Lime, Color.Blue], Positions = [0, 0.5f, 1] };

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That(Pixel(pattern, 0, 0).R, Is.GreaterThan(220), "red at the start");
      Assert.That(Pixel(pattern, 10, 0).G, Is.GreaterThan(220), "green in the middle");
      Assert.That(Pixel(pattern, 19, 0).B, Is.GreaterThan(220), "blue at the end");
    });
  }

  [Test]
  public void Given_AVerticalGradientWithColours_Then_TheyRunDownTheRectangle() {
    var (recorder, g) = Surface();
    using var brush = Across(90);
    brush.InterpolationColors = new G.ColorBlend(2) { Colors = [Color.Red, Color.Blue], Positions = [0, 1] };

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That(Pixel(pattern, 10, 0).R, Is.GreaterThan(220), "red at the top");
      Assert.That(Pixel(pattern, 10, 19).B, Is.GreaterThan(220), "blue at the bottom");
      Assert.That(Pixel(pattern, 0, 0), Is.EqualTo(Pixel(pattern, 19, 0)), "the same across a row");
    });
  }

  [Test]
  public void Given_TheTriangleAndBellShapes_Then_TheyPeakAtTheFocusAndDropTheColours() {
    using var brush = Across();
    brush.InterpolationColors = new G.ColorBlend(2) { Colors = [Color.Red, Color.Blue], Positions = [0, 1] };

    brush.SetBlendTriangularShape(0.25f);
    var triangle = brush.Blend!;
    var coloursAfterTriangle = brush.InterpolationColors;
    brush.SetSigmaBellShape(0.5f, 0.8f);
    var bell = brush.Blend!;

    Assert.Multiple(() => {
      Assert.That((triangle.Factors, triangle.Positions), Is.EqualTo((new[] { 0f, 1f, 0f }, new[] { 0f, 0.25f, 1f })));
      Assert.That(coloursAfterTriangle, Is.Null, "a shape replaces the colours");
      Assert.That(bell.Factors.Max(), Is.EqualTo(0.8f));
      Assert.That(bell.Positions[Array.IndexOf(bell.Factors, 0.8f)], Is.EqualTo(0.5f));
      Assert.That(bell.Factors, Has.Length.EqualTo(33));
    });
  }

  [Test]
  public void Given_AShapedGradientUnderATransform_Then_ItIsComputedInDevicePixels() {
    var (recorder, g) = Surface();
    using var brush = Across();
    brush.SetBlendTriangularShape(0.5f);
    g.TranslateTransform(100, 50);

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That(pattern.Transform, Is.EqualTo(Matrix3x2.CreateTranslation(100, 50)));
      Assert.That(Pixel(pattern, 110, 60).R, Is.GreaterThan(235));
      Assert.That(Pixel(pattern, 100, 60).R, Is.LessThan(20));
    });
  }

  [Test]
  public void Given_AClone_Then_ItKeepsItsOwnCopyOfTheBlend() {
    using var brush = Across();
    brush.SetBlendTriangularShape(0.5f);

    using var clone = (G.LinearGradientBrush)brush.Clone();
    clone.Blend!.Factors[1] = 0.25f;

    Assert.That(brush.Blend!.Factors[1], Is.EqualTo(1f));
  }

  [Test]
  public void Given_WarmRepaintsWithAShapedGradient_Then_NothingIsAllocated() {
    var g = new G.Graphics(new NullGraphics());
    using var brush = Across();
    brush.SetSigmaBellShape(0.5f);

    g.FillRectangle(brush, 0, 0, 20, 20);
    g.FillEllipse(brush, 0, 0, 20, 20);
    var before = GC.GetAllocatedBytesForCurrentThread();
    g.FillRectangle(brush, 0, 0, 20, 20);
    g.FillEllipse(brush, 0, 0, 20, 20);

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }
}
