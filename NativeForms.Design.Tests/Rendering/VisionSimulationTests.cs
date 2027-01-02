using System.Text.Json.Nodes;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #273: colour-vision and low-vision simulation. The reference values come from libDaltonLens (C,
/// Viénot 1999 and Brettel 1997) and DaltonLens-Python (Machado 2009) run on the same colours; both
/// round slightly differently, so channels may be one off. DaltonLens-Python weights the two table rows
/// around a severity between the 0.1 steps by a tenth of the distance, so it is compared on the steps only,
/// and the interpolation in between is checked by itself.
/// </summary>
[TestFixture]
public sealed class VisionSimulationTests {
  private const int StatusRed = unchecked((int)0xFFD13438);   // 209, 52, 56
  private const int StatusGreen = unchecked((int)0xFF107C10); // 16, 124, 16

  private static int Rgb(int r, int g, int b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;

  private static (int R, int G, int B) Split(int argb) => ((argb >> 16) & 0xFF, (argb >> 8) & 0xFF, argb & 0xFF);

  private static void AssertNear(int actual, (int R, int G, int B) expected, string what) {
    var (r, g, b) = Split(actual);
    Assert.That(new[] { r, g, b }, Is.EqualTo(new[] { expected.R, expected.G, expected.B }).Within(1), what);
  }

  private static double Hue(int argb) {
    var (r, g, b) = Split(argb);
    return System.Drawing.Color.FromArgb(r, g, b).GetHue();
  }

  [Test]
  public void Given_a_red_green_status_pair_then_deuteranopia_renders_them_with_near_equal_hue() {
    var red = VisionSimulation.Apply(StatusRed, VisionMode.Deuteranopia);
    var green = VisionSimulation.Apply(StatusGreen, VisionMode.Deuteranopia);
    Assert.Multiple(() => {
      AssertNear(red, (126, 126, 44), "red");
      AssertNear(green, (105, 105, 24), "green");
      Assert.That(Math.Abs(Hue(red) - Hue(green)), Is.LessThan(5), "both turn olive");
      Assert.That(Math.Abs(Hue(StatusRed) - Hue(StatusGreen)), Is.GreaterThan(100), "they are far apart in normal vision");
    });
  }

  [TestCase(VisionMode.Protanopia, 209, 52, 56, 89, 89, 57)]
  [TestCase(VisionMode.Protanopia, 16, 124, 16, 117, 117, 14)]
  [TestCase(VisionMode.Protanopia, 0, 120, 215, 113, 113, 214)]
  [TestCase(VisionMode.Protanopia, 255, 185, 0, 194, 194, 7)]
  [TestCase(VisionMode.Deuteranopia, 0, 120, 215, 101, 101, 215)]
  [TestCase(VisionMode.Deuteranopia, 255, 185, 0, 208, 208, 0)]
  [TestCase(VisionMode.Tritanopia, 209, 52, 56, 210, 46, 80)]
  [TestCase(VisionMode.Tritanopia, 16, 124, 16, 58, 113, 130)]
  [TestCase(VisionMode.Tritanopia, 0, 120, 215, 0, 133, 165)]
  [TestCase(VisionMode.Tritanopia, 255, 185, 0, 255, 171, 181)]
  public void Dichromacy_matches_libDaltonLens(VisionMode mode, int r, int g, int b, int er, int eg, int eb)
    => AssertNear(VisionSimulation.Apply(Rgb(r, g, b), mode), (er, eg, eb), mode.ToString());

  [TestCase(VisionMode.Protanomaly, 0.6, 209, 52, 56, 140, 87, 52)]
  [TestCase(VisionMode.Protanomaly, 0.3, 209, 52, 56, 172, 78, 53)]
  [TestCase(VisionMode.Protanomaly, 0.4, 209, 52, 56, 161, 82, 52)]
  [TestCase(VisionMode.Deuteranomaly, 0.6, 16, 124, 16, 103, 109, 27)]
  [TestCase(VisionMode.Deuteranomaly, 0.8, 16, 124, 16, 110, 106, 29)]
  [TestCase(VisionMode.Tritanomaly, 0.5, 209, 52, 56, 209, 49, 69)]
  public void Anomalous_trichromacy_matches_the_reference_by_severity(VisionMode mode, double severity, int r, int g, int b, int er, int eg, int eb)
    => AssertNear(VisionSimulation.Apply(Rgb(r, g, b), mode, severity), (er, eg, eb), $"{mode} {severity}");

  [Test]
  public void A_severity_between_two_table_steps_is_halfway_between_them_in_linear_light() {
    var low = Split(VisionSimulation.Apply(StatusRed, VisionMode.Protanomaly, 0.3));
    var high = Split(VisionSimulation.Apply(StatusRed, VisionMode.Protanomaly, 0.4));
    var mid = Split(VisionSimulation.Apply(StatusRed, VisionMode.Protanomaly, 0.35));
    static int Halfway(int a, int b) => VisionSimulation.ToSrgb((VisionSimulation.ToLinear(a) + VisionSimulation.ToLinear(b)) / 2);
    Assert.That(new[] { mid.R, mid.G, mid.B }, Is.EqualTo(new[] { Halfway(low.R, high.R), Halfway(low.G, high.G), Halfway(low.B, high.B) }).Within(1));
  }

  [Test]
  public void Severity_0_is_normal_vision_and_severity_1_of_an_anomaly_is_close_to_the_dichromacy() {
    foreach (var mode in new[] { VisionMode.Protanomaly, VisionMode.Deuteranomaly, VisionMode.Tritanomaly })
      AssertNear(VisionSimulation.Apply(StatusRed, mode, 0), Split(StatusRed), mode.ToString());

    // Machado at full severity and Viénot model the same loss with different cone data.
    var (r1, g1, _) = Split(VisionSimulation.Apply(StatusRed, VisionMode.Deuteranomaly, 1));
    var (r2, g2, _) = Split(VisionSimulation.Apply(StatusRed, VisionMode.Deuteranopia));
    Assert.That(Math.Abs(r1 - r2) + Math.Abs(g1 - g2), Is.LessThan(30));
  }

  [Test]
  public void Given_achromatopsia_then_every_pixel_is_grey_with_its_relative_luminance() {
    int[] pixels = [StatusRed, StatusGreen, Rgb(0, 120, 215), Rgb(255, 185, 0), Rgb(255, 255, 255), Rgb(0, 0, 0), Rgb(128, 64, 200), Rgb(3, 2, 1)];
    var grey = VisionSimulation.Apply(pixels, pixels.Length, 1, VisionMode.Achromatopsia);
    Assert.Multiple(() => {
      for (var i = 0; i < pixels.Length; ++i) {
        var (r, g, b) = Split(grey[i]);
        Assert.That((g, b), Is.EqualTo((r, r)), $"pixel {i} is grey");
        // One sRGB step is the most the luminance can be off after rounding.
        var step = VisionSimulation.ToLinear(Math.Min(255, r + 1)) - VisionSimulation.ToLinear(r);
        Assert.That(VisionSimulation.RelativeLuminance(grey[i]), Is.EqualTo(VisionSimulation.RelativeLuminance(pixels[i])).Within(step), $"pixel {i} keeps its luminance");
      }

      Assert.That(Split(grey[0]), Is.EqualTo((112, 112, 112)), "status red: Y = 0.163");
    });
  }

  [Test]
  public void Reduced_contrast_pulls_black_and_white_towards_mid_grey() {
    int[] pixels = [Rgb(0, 0, 0), Rgb(255, 255, 255), Rgb(128, 128, 128)];
    var mild = VisionSimulation.Apply(pixels, 3, 1, VisionMode.ReducedContrast, 0.3);
    var strong = VisionSimulation.Apply(pixels, 3, 1, VisionMode.ReducedContrast, 1);
    Assert.Multiple(() => {
      Assert.That(Split(mild[0]).R, Is.GreaterThan(0).And.LessThan(Split(strong[0]).R));
      Assert.That(Split(mild[1]).R, Is.LessThan(255).And.GreaterThan(Split(strong[1]).R));
      Assert.That(Split(strong[2]), Is.EqualTo((128, 128, 128)), "mid-grey stays");
      var contrast = (VisionSimulation.RelativeLuminance(strong[1]) + 0.05) / (VisionSimulation.RelativeLuminance(strong[0]) + 0.05);
      Assert.That(contrast, Is.LessThan(2), "black on white falls far below 4.5:1");
    });
  }

  [Test]
  public void Low_acuity_blurs_an_edge_in_proportion_to_severity_and_keeps_flat_areas() {
    const int width = 40;
    var pixels = new int[width * 3];
    for (var i = 0; i < pixels.Length; ++i)
      pixels[i] = i % width < width / 2 ? Rgb(0, 0, 0) : Rgb(255, 255, 255);

    var mild = VisionSimulation.Apply(pixels, width, 3, VisionMode.LowAcuity, 0.1);
    var strong = VisionSimulation.Apply(pixels, width, 3, VisionMode.LowAcuity, 1);
    var none = VisionSimulation.Apply(pixels, width, 3, VisionMode.LowAcuity, 0);
    Assert.Multiple(() => {
      Assert.That(none, Is.EqualTo(pixels));
      Assert.That(Split(mild[width + 19]).R, Is.GreaterThan(0), "the dark side of the edge lightens");
      Assert.That(Split(mild[width + 15]).R, Is.EqualTo(0), "a mild blur does not reach 5 px away");
      Assert.That(Split(strong[width + 15]).R, Is.GreaterThan(0), "a strong one does");
      Assert.That(Split(strong[width]).R, Is.LessThan(Split(strong[width + 19]).R));
      Assert.That(Split(mild[width + 1]), Is.EqualTo((0, 0, 0)), "flat areas stay");
    });
  }

  [Test]
  public void Alpha_is_kept_and_normal_vision_changes_nothing() {
    var half = unchecked((int)0x80D13438);
    Assert.Multiple(() => {
      Assert.That((uint)VisionSimulation.Apply(half, VisionMode.Deuteranopia) >> 24, Is.EqualTo(0x80u));
      Assert.That(VisionSimulation.Apply(half, VisionMode.Normal), Is.EqualTo(half));
      Assert.That(() => VisionSimulation.Apply(half, VisionMode.LowAcuity), Throws.ArgumentException);
      Assert.That(Enum.GetValues<VisionMode>().Where(VisionSimulation.HasSeverity), Is.EqualTo(new[] {
        VisionMode.Protanomaly, VisionMode.Deuteranomaly, VisionMode.Tritanomaly, VisionMode.LowAcuity, VisionMode.ReducedContrast,
      }));
    });
  }

  [Test]
  public void Side_by_side_puts_both_pictures_next_to_each_other_with_a_gap() {
    var left = new DesignRendering(2, 1, [StatusRed, StatusRed], []);
    var right = new DesignRendering(1, 2, [StatusGreen, StatusGreen], []);
    var both = VisionSimulation.SideBySide(left, right, gap: 1);
    var (width, height, argb) = ImageDecoder.DecodePng(both.Png);
    Assert.Multiple(() => {
      Assert.That((both.Width, both.Height, width, height), Is.EqualTo((4, 2, 4, 2)));
      Assert.That(argb, Is.EqualTo(both.Argb));
      Assert.That(both.Argb, Is.EqualTo(new[] { StatusRed, StatusRed, -1, StatusGreen, -1, -1, -1, StatusGreen }));
    });
  }

  [Test]
  public void Form_render_takes_a_vision_mode_and_a_severity() {
    var session = DesignSession.Open(InspectorSamples.Editor, InspectorSamples.EditorCode, designerFileName: "Editor.Designer.cs");
    var normal = (byte[])session.Commands.Execute("form.render").Value!;
    var result = session.Commands.Execute("form.render", new JsonObject { ["vision"] = "achromatopsia" });
    var blurred = session.Commands.Execute("form.render", new JsonObject { ["vision"] = "lowAcuity", ["severity"] = 0.5 });
    var (_, _, original) = ImageDecoder.DecodePng(normal);
    var (_, _, grey) = ImageDecoder.DecodePng((byte[])result.Value!);
    Assert.Multiple(() => {
      Assert.That(result.Error, Is.Null);
      Assert.That(grey.All(p => Split(p).R == Split(p).G && Split(p).G == Split(p).B), Is.True, "every pixel grey");
      Assert.That(grey, Is.EqualTo(VisionSimulation.Apply(original, original.Length, 1, VisionMode.Achromatopsia)), "the simulation of the normal rendering");
      Assert.That(blurred.Error, Is.Null);
      Assert.That(() => session.Commands.Execute("form.render", new JsonObject { ["vision"] = "colourblind" }),
        Throws.InstanceOf<DesignerCommandException>().With.Message.Contains("deuteranopia"));
      Assert.That(session.History.CanUndo, Is.False);
    });
  }
}
