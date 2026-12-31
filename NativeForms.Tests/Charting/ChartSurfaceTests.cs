using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Gradients, shadows and border skins of a chart, as in DataVisualization (#1096).</summary>
[TestFixture]
internal sealed class ChartSurfaceTests {
  private static readonly Color Near = Color.FromArgb(255, 16, 32, 48);
  private static readonly Color Far = Color.FromArgb(255, 160, 176, 192);

  private static Chart Columns() {
    var chart = new Chart { Bounds = new(0, 0, 400, 300), ShowLegend = false, ChartType = ChartType.Column, BackColor = Color.FromArgb(255, 250, 250, 250) };
    chart.ChartAreas.Add("Default");
    var series = new ChartSeries("Sales");
    for (var i = 0; i < 4; ++i)
      series.Points.AddXY($"Q{i}", i + 1);
    chart.Series.Add(series);
    return chart;
  }

  private static HeadlessCanvasPeer Realize(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  /// <summary>What the chart paints, but for the clip of its window.</summary>
  private static string[] Paint(Chart chart) => [.. Opaque(Realize(chart).RaisePaint().Operations.Skip(1))];

  /// <summary>Opaque colours without their alpha.</summary>
  private static IEnumerable<string> Opaque(IEnumerable<string> operations) => operations.Select(static o => o.Replace("#FF", "#", StringComparison.Ordinal).Replace("#FFFF ", "#FFFFFF ", StringComparison.Ordinal));

  private static string At(Rectangle r) => $"{r.X},{r.Y},{r.Width},{r.Height}";

  [Test]
  public void Given_an_element_nobody_styled_Then_it_holds_no_surface() {
    ChartSurfaceElement[] elements = [new ChartArea(), new ChartLegend(), new ChartTitle()];
    foreach (var element in elements) {
      Assert.That((element.BackGradientStyle, element.BackSecondaryColor, element.ShadowColor, element.ShadowOffset, element.BorderDashStyle),
        Is.EqualTo((ChartGradientStyle.None, Color.Empty, Color.FromArgb(128, 0, 0, 0), 0, ChartLineStyle.Solid)));
      element.ShadowOffset = 0;
      Assert.That(element.Surface, Is.Null);
      element.ShadowOffset = 3;
      Assert.That(element.Surface, Is.Not.Null);
    }
  }

  [Test]
  public void When_the_chart_has_a_gradient_Then_it_runs_from_the_back_colour_to_the_secondary_one() {
    var chart = Columns();
    chart.BackColor = Near;
    chart.BackSecondaryColor = Far;
    chart.BackGradientStyle = ChartGradientStyle.TopBottom;
    var operations = Paint(chart);
    Assert.That(operations.First(static o => o.StartsWith("fill ")), Is.EqualTo("fill #102030 0,0,400,1"));
    Assert.That(operations, Has.Some.EqualTo("fill #A0B0C0 0,299,400,1"));
  }

  [Test]
  public void When_a_gradient_has_no_secondary_colour_Then_it_runs_to_white() {
    var chart = Columns();
    chart.BackColor = Near;
    chart.BackGradientStyle = ChartGradientStyle.LeftRight;
    Assert.That(Paint(chart), Has.Some.EqualTo("fill #FFFFFF 399,0,1,300"));
  }

  [TestCase(ChartGradientStyle.HorizontalCenter, "0,0,400,1", "0,150,400,1", "0,299,400,1")]
  [TestCase(ChartGradientStyle.VerticalCenter, "0,0,1,300", "200,0,1,300", "399,0,1,300")]
  public void When_a_gradient_turns_at_the_centre_Then_both_ends_have_the_back_colour(ChartGradientStyle style, string first, string middle, string last) {
    var chart = Columns();
    chart.BackColor = Near;
    chart.BackSecondaryColor = Far;
    chart.BackGradientStyle = style;
    var operations = Paint(chart);
    Assert.That(operations, Has.Some.EqualTo("fill #102030 " + first).And.Some.EqualTo("fill #A0B0C0 " + middle).And.Some.EqualTo("fill #102030 " + last));
  }

  [Test]
  public void When_a_gradient_starts_in_the_centre_Then_the_edge_has_the_secondary_colour_and_no_pixel_is_painted_twice() {
    var graphics = new RecordingGraphics();
    SurfacePainter.Fill(graphics, new(5, 7, 41, 30), Near, ChartGradientStyle.Center, Far);
    var area = 0;
    var painted = new bool[41, 30];
    var operations = Opaque(graphics.Operations).ToArray();
    foreach (var operation in operations) {
      var numbers = operation.Split(' ')[2].Split(',').Select(int.Parse).ToArray();
      area += numbers[2] * numbers[3];
      for (var x = 0; x < numbers[2]; ++x)
        for (var y = 0; y < numbers[3]; ++y)
          painted[numbers[0] - 5 + x, numbers[1] - 7 + y] = true;
    }

    Assert.That(area, Is.EqualTo(41 * 30));
    Assert.That(painted.Cast<bool>(), Is.All.True);
    Assert.That(operations[0], Does.StartWith("fill #A0B0C0 5,7,41"));
    Assert.That(operations[^1], Does.StartWith("fill #102030 "));
  }

  [TestCase(ChartGradientStyle.DiagonalLeft, 0, 0, 200, 100)]
  [TestCase(ChartGradientStyle.DiagonalRight, 200, 0, 0, 100)]
  public void When_a_gradient_is_diagonal_Then_it_runs_from_corner_to_corner(ChartGradientStyle style, int startX, int startY, int endX, int endY) {
    var graphics = new RecordingGraphics();
    SurfacePainter.Fill(graphics, new(0, 0, 200, 100), Near, style, Far);
    var (argb, width, _, transform, _) = graphics.FilledPatterns.Single();
    Assert.That((argb[0], argb[^1]), Is.EqualTo((Near.ToArgb(), Far.ToArgb())));
    Assert.That(System.Numerics.Matrix3x2.Invert(transform, out var back));
    float Along(int x, int y) => System.Numerics.Vector2.Transform(new(x, y), back).X;
    Assert.Multiple(() => {
      Assert.That(Along(startX, startY), Is.EqualTo(0).Within(0.01));
      Assert.That(Along(endX, endY), Is.EqualTo(width).Within(0.01));
      Assert.That(Along(endX, startY), Is.EqualTo(width / 2f).Within(0.01), "the corners beside the start lie half way");
      Assert.That(Along(startX, endY), Is.EqualTo(width / 2f).Within(0.01));
    });
  }

  [Test]
  public void When_an_area_has_a_shadow_Then_it_is_painted_before_the_area() {
    var chart = Columns();
    var area = chart.ChartAreas[0];
    area.BackColor = Near;
    var plain = Paint(chart).Length;
    area.ShadowOffset = 5;
    area.ShadowColor = Color.FromArgb(255, 1, 2, 3);
    var operations = Paint(chart);
    var shadow = Array.FindIndex(operations, static o => o.Contains("010203", StringComparison.Ordinal));
    var surface = Array.IndexOf(operations, "fill #102030 " + At(area.Context.PlotArea));
    Assert.That(operations, Has.Length.GreaterThan(plain));
    Assert.That(shadow, Is.GreaterThanOrEqualTo(0).And.LessThan(surface));
  }

  [Test]
  public void When_a_transparent_area_has_a_shadow_Then_none_is_painted() {
    var chart = Columns();
    var plain = Paint(chart);
    chart.ChartAreas[0].ShadowOffset = 5;
    Assert.That(Paint(chart), Is.EqualTo(plain));
  }

  [Test]
  public void When_a_title_without_a_surface_has_a_shadow_Then_its_letters_cast_it() {
    var chart = Columns();
    var title = new ChartTitle("Sales") { ShadowOffset = 3 };
    chart.Titles.Add(title);
    var texts = Realize(chart).RaisePaint().TextRects.Where(static t => t.Text == "Sales").Select(static t => t.Bounds).ToArray();
    Assert.That(texts, Is.EqualTo(new[] { title.Bounds with { X = title.Bounds.X + 3, Y = title.Bounds.Y + 3 }, title.Bounds }));
  }

  [Test]
  public void When_a_surface_has_a_dashed_line_Then_it_is_broken() {
    var chart = Columns();
    var area = chart.ChartAreas[0];
    area.BorderColor = Near;
    area.BorderWidth = 1;
    area.BorderDashStyle = ChartLineStyle.Dash;
    Assert.That(Paint(chart), Has.Some.StartsWith("polygon #102030").And.Some.Contains("Dash"));
  }

  [Test]
  public void Given_a_chart_nobody_framed_Then_the_skin_has_the_defaults_of_DataVisualization() {
    var skin = new Chart().BorderSkin;
    Assert.That((skin.SkinStyle, skin.PageColor, skin.BackColor, skin.BorderColor, skin.BorderWidth),
      Is.EqualTo((ChartBorderSkinStyle.None, Color.White, Color.Gray, Color.Black, 0)));
  }

  [Test]
  public void When_a_skin_is_asked_for_but_not_turned_on_Then_nothing_changes() {
    var chart = Columns();
    var plain = Paint(chart);
    chart.BorderSkin.BackColor = Near;
    Assert.That(Paint(chart), Is.EqualTo(plain));
  }

  [Test]
  public void When_a_skin_is_turned_on_Then_the_chart_moves_inside_and_the_page_shows_around(
      [Values(ChartBorderSkinStyle.Emboss, ChartBorderSkinStyle.Raised, ChartBorderSkinStyle.Sunken, ChartBorderSkinStyle.FrameThin1, ChartBorderSkinStyle.FrameThin2,
        ChartBorderSkinStyle.FrameThin3, ChartBorderSkinStyle.FrameThin4, ChartBorderSkinStyle.FrameThin5, ChartBorderSkinStyle.FrameThin6, ChartBorderSkinStyle.FrameTitle1,
        ChartBorderSkinStyle.FrameTitle7, ChartBorderSkinStyle.FrameTitle8)] ChartBorderSkinStyle style) {
    var chart = Columns();
    Paint(chart);
    var before = chart.ChartAreas[0].Context.PlotArea;
    chart.BorderSkin.PageColor = Near;
    chart.BorderSkin.SkinStyle = style;
    var operations = Paint(chart);
    var after = chart.ChartAreas[0].Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(operations[0], Is.EqualTo("fill #102030 0,0,400,300"));
      Assert.That(before.Contains(after) && after.Width < before.Width && after.Height < before.Height, $"{before} -> {after}");
    });
  }

  [Test]
  public void When_the_skin_has_a_title_band_Then_the_first_title_goes_there() {
    var chart = Columns();
    var title = new ChartTitle("Sales");
    chart.Titles.Add(title);
    chart.BorderSkin.SkinStyle = ChartBorderSkinStyle.FrameTitle1;
    Paint(chart);
    Assert.That(title.Bounds.Bottom, Is.LessThanOrEqualTo(30), "in the frame, above the sheet");
    Assert.That(title.Bounds.Width, Is.GreaterThan(380));
  }

  [Test]
  public void When_a_chart_is_too_small_for_its_skin_Then_it_still_paints() {
    foreach (var style in Enum.GetValues<ChartBorderSkinStyle>())
      foreach (var size in new[] { 1, 3, 20 }) {
        var chart = Columns();
        chart.Bounds = new(0, 0, size, size);
        chart.BorderSkin.SkinStyle = style;
        Assert.DoesNotThrow(() => Paint(chart), $"{style} {size}");
      }
  }

  [Test]
  public void When_a_styled_chart_paints_Then_it_allocates_nothing() {
    var bounds = new Rectangle(0, 0, 300, 200);
    var graphics = new NullGraphics();
    var skin = new Chart().BorderSkin;
    foreach (var skinStyle in Enum.GetValues<ChartBorderSkinStyle>())
      foreach (var gradient in Enum.GetValues<ChartGradientStyle>()) {
        skin.SkinStyle = skinStyle;
        var surface = new ChartSurfaceStyle { Gradient = gradient, Secondary = Far };
        var allocated = AllocationMeter.Measure(() => BorderSkinPainter.Paint(graphics, skin, bounds, 15, 1, Near, surface, Color.Black, 1), 3);
        Assert.That(allocated, Is.Zero, $"{skinStyle} {gradient}");
      }
  }
}
