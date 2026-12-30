using Hawkynt.NativeForms.Charting;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The 3-D settings of a chart area, with the defaults and ranges of DataVisualization (#1096).</summary>
[TestFixture]
internal sealed class ChartArea3DStyleTests {
  [Test]
  public void Given_an_area_Then_the_settings_have_the_defaults_of_DataVisualization() {
    var style = new ChartArea().Area3DStyle;
    Assert.Multiple(() => {
      Assert.That(style.Enable3D, Is.False);
      Assert.That(style.IsRightAngleAxes, Is.True);
      Assert.That(style.IsClustered, Is.False);
      Assert.That(style.LightStyle, Is.EqualTo(ChartLightStyle.Simplistic));
      Assert.That((style.Perspective, style.Inclination, style.Rotation), Is.EqualTo((0, 30, 30)));
      Assert.That((style.WallWidth, style.PointDepth, style.PointGapDepth), Is.EqualTo((7, 100, 100)));
    });
  }

  [Test]
  public void Given_an_area_nobody_asked_for_3D_Then_it_holds_no_settings() {
    var area = new ChartArea();
    Assert.That(area.Style3D, Is.Null);
    var style = area.Area3DStyle;
    Assert.That(area.Style3D, Is.SameAs(style));
  }

  [Test]
  public void When_a_perspective_is_set_Then_the_axes_lose_their_right_angle_and_back() {
    var style = new ChartArea3DStyle { Perspective = 20 };
    Assert.That(style.IsRightAngleAxes, Is.False);
    style.IsRightAngleAxes = true;
    Assert.That(style.Perspective, Is.Zero);
  }

  [Test]
  public void When_a_value_is_out_of_range_Then_the_nearest_one_is_taken() {
    var style = new ChartArea3DStyle { Perspective = 200, Inclination = -120, Rotation = 400, WallWidth = 99, PointDepth = -1, PointGapDepth = 5000 };
    Assert.That((style.Perspective, style.Inclination, style.Rotation, style.WallWidth, style.PointDepth, style.PointGapDepth),
      Is.EqualTo((100, -90, 180, 30, 0, 1000)));
  }

  [Test]
  public void When_a_style_is_assigned_Then_the_area_takes_it_over() {
    var chart = new Chart();
    var area = new ChartArea("Default");
    chart.ChartAreas.Add(area);
    var style = new ChartArea3DStyle { Enable3D = true };
    area.Area3DStyle = style;
    Assert.That(area.Area3DStyle, Is.SameAs(style));
    Assert.That(style.Chart, Is.SameAs(chart));
  }
}
