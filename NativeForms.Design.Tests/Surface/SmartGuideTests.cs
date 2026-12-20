using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class SmartGuideTests {
  [Test]
  public void Centers_snap_independently_of_edges_and_show_both_axes() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.SnapFeatures = SnapFeatures.Centers;
    surface.SnapSpacing = surface.SnapBaselines = false;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(258, 76)); // label at (253,71), panel centred at (275,80)
    Assert.That(surface.Scene.Find("label1")!.Location, Is.EqualTo(new Point(250, 70)));
    Assert.That(surface.SnapLines.Where(line => line.Kind == SnapLineKind.Center).Select(line => line.Position), Is.EquivalentTo(new[] { 275, 80 }));
    surface.Cancel();
    surface.SnapFeatures = SnapFeatures.None;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseUp(new(258, 76));
    Assert.That(surface.Scene.Find("label1")!.Location, Is.EqualTo(new Point(253, 71)));
  }

  [Test]
  public void Matching_control_edges_do_not_draw_a_redundant_center_line_through_text() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("50, 20", "50, 23"));
    surface.SnapFeatures = SnapFeatures.All;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(143, 25));
    Assert.That(surface.SnapLines.Any(l => !l.Vertical && l.Kind == SnapLineKind.Edge), Is.True);
    Assert.That(surface.SnapLines.Any(l => !l.Vertical && l.Kind == SnapLineKind.Center), Is.False);
  }

  [Test]
  public void An_edge_drag_matches_a_siblings_width_and_labels_the_dimension() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.SnapFeatures = SnapFeatures.Dimensions;
    surface.Selection.Set("label1");
    surface.MouseDown(new(90, 110), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(113, 110));
    Assert.That(surface.Scene.Find("label1")!.Bounds, Is.EqualTo(new Rectangle(40, 100, 75, 20)));
    Assert.That(surface.SnapLines, Has.Some.Matches<SnapLine>(line => line.Kind == SnapLineKind.Dimension && line.Label == "75"));
    surface.MouseUp(new(113, 110));
    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.History.Text, Is.EqualTo(SurfaceSamples.Editor));
  }

  [TestCase(106, 108, 13)]
  [TestCase(285, 287, 76)]
  public void An_item_between_neighbors_or_after_a_pair_repeats_the_gap(int x, int expected, int gap) {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("200, 20", "171, 20").Replace("150, 120", "40, 40"));
    surface.SnapFeatures = SnapFeatures.EqualGaps;
    surface.SnapSpacing = surface.SnapBaselines = false;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(x + 5, 28));
    Assert.That(surface.Scene.Find("label1")!.Left, Is.EqualTo(expected));
    Assert.That(surface.SnapLines.Count(l => l.Kind == SnapLineKind.Margin && l.Label == gap.ToString()), Is.EqualTo(2));
  }

  // button1 (20,20 75x23), panel1 (110,20 75x23) and button2 (200,20 75x23): a row with two equal
  // 15 px gaps, and label1 (50x20) dragged in from below.
  private static string Row(int secondGap = 15) => SurfaceSamples.Editor
    .Replace("this.panel1.Location = new Point(200, 20);", "this.panel1.Location = new Point(110, 20);")
    .Replace("this.panel1.Size = new Size(150, 120);", $"this.panel1.Size = new Size(75, 23); this.button2 = new Button(); this.button2.Location = new Point({185 + secondGap}, 20); this.button2.Name = \"button2\"; this.button2.Size = new Size(75, 23); this.Controls.Add(this.button2);")
    .Replace("private Button button1;", "private Button button1; private Button button2;");

  [Test]
  public void Equal_gaps_mark_every_pair_of_the_row_that_shares_the_snapped_gap() {
    var surface = SurfaceSamples.Surface(Row());
    surface.SnapFeatures = SnapFeatures.EqualGaps;
    surface.SnapSpacing = surface.SnapBaselines = false;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(298, 28)); // label at (293,23): 18 px after button2, the row's gap is 15
    Assert.That(surface.Scene.Find("label1")!.Left, Is.EqualTo(290));
    var arrows = surface.SnapLines.Where(l => l.Kind == SnapLineKind.Margin && l.Label == "15").Select(l => (l.Start, l.End)).ToArray();
    Assert.That(arrows, Is.EquivalentTo(new[] { (95, 110), (185, 200), (275, 290) }), "all three gaps of the row, not only the moved control's pair");
  }

  [Test]
  public void Equal_gaps_repeat_any_gap_of_the_row_not_only_the_nearest_pair() {
    // button1-panel1 15 px, panel1-button2 30 px: the label after button2 still finds the 15.
    var surface = SurfaceSamples.Surface(Row(secondGap: 30));
    surface.SnapFeatures = SnapFeatures.EqualGaps;
    surface.SnapSpacing = surface.SnapBaselines = false;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(310, 28)); // label at (305,23): 15 px after button2 ends at 290
    Assert.That(surface.Scene.Find("label1")!.Left, Is.EqualTo(305));
    Assert.That(surface.SnapLines.Where(l => l.Kind == SnapLineKind.Margin && l.Label == "15").Select(l => (l.Start, l.End)),
      Is.EquivalentTo(new[] { (95, 110), (290, 305) }));
  }

  [Test]
  public void A_guide_holds_until_the_release_distance_then_lets_the_next_guide_win() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.SnapFeatures = SnapFeatures.Guides;
    surface.VerticalGuides.Add(120);
    surface.VerticalGuides.Add(128);
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    foreach (var (x, expected) in new[] { (117, 120), (125, 120), (127, 128), (123, 128) }) {
      surface.MouseMove(new(x + 5, 105));
      Assert.That(surface.Scene.Find("label1")!.Left, Is.EqualTo(expected), $"x={x}");
    }

    surface.MouseMove(new(128, 105), KeyModifiers.Control);
    Assert.That(surface.SnapLines, Is.Empty);
    surface.MouseUp(new(128, 105), KeyModifiers.None);
    Assert.That(surface.Scene.Find("label1")!.Left, Is.EqualTo(120));
  }

  [Test]
  public void Container_and_control_edges_can_be_switched_independently() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.SnapSpacing = surface.SnapBaselines = false;
    surface.SnapFeatures = SnapFeatures.ContainerEdges;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(27, 287));
    Assert.That(surface.Scene.Find("label1")!.Location, Is.EqualTo(new Point(22, 280)));
    surface.Cancel();
    surface.SnapFeatures = SnapFeatures.ControlEdges;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseUp(new(27, 287));
    Assert.That(surface.Scene.Find("label1")!.Location, Is.EqualTo(new Point(20, 282)));
  }

  [Test]
  public void A_vertical_stack_repeats_a_real_gap_above_two_siblings() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("200, 20", "20, 105").Replace("20, 20", "20, 60"));
    surface.SnapFeatures = SnapFeatures.EqualGaps;
    surface.SnapBaselines = surface.SnapSpacing = false;
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(45, 26));
    Assert.That(surface.Scene.Find("label1")!.Top, Is.EqualTo(18));
    Assert.That(surface.SnapLines.Count(l => l.Vertical && l.Label == "22"), Is.EqualTo(2));
  }
}
