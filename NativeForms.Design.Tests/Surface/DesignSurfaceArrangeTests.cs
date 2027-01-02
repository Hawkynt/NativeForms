using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#202: the Home tab's Align and Size commands and the Dock buttons, as surface operations.</summary>
[TestFixture]
internal sealed class DesignSurfaceArrangeTests {
  // button1 (20,20 75x23) is primary, label1 (40,100 50x20) follows; panel1 is not selected.
  private static DesignSurface Selected(params string[] names) {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set(names);
    return surface;
  }

  private static Rectangle Bounds(DesignSurface surface, string name) => surface.Scene.Find(name)!.Bounds;

  [Test]
  public void Form_alignment_accounts_for_container_origin_and_retains_the_parent() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("200, 20", "125, 20").Replace(
      "this.Controls.Add(this.button1);", "this.panel1.Controls.Add(this.button1);"));
    surface.Selection.Set("button1");
    Assert.That(surface.Align(DesignAlignment.Centers, AlignmentTarget.Form), Is.True);
    Assert.That(Bounds(surface, "button1").Left, Is.EqualTo(37));
    Assert.That(surface.Scene.BoundsOf("button1").Left, Is.EqualTo(162));
    Assert.That(surface.Scene.ParentOf("button1"), Is.EqualTo("panel1"));
  }

  [Test]
  public void Swapping_locations_leaves_sizes_handlers_and_other_controls_alone() {
    var surface = Selected("label1", "button1");
    var before = surface.History.Text;
    Assert.That(surface.SwapPositions(), Is.True);
    Assert.That(Bounds(surface, "button1"), Is.EqualTo(new Rectangle(40, 100, 75, 23)));
    Assert.That(Bounds(surface, "label1"), Is.EqualTo(new Rectangle(20, 20, 50, 20)));
    Assert.That(Bounds(surface, "panel1").Left, Is.EqualTo(200));
    surface.Undo();
    Assert.That(surface.History.Text, Is.EqualTo(before));
    surface.Selection.Set(["button1", "label1", "panel1"]);
    Assert.That(surface.SwapPositions(), Is.False);
  }

  [Test]
  public void Pack_preserves_margins_and_orthogonal_positions_and_undo_restores_the_original() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("this.button1.Text", "this.button1.Margin = new Padding(3); this.button1.Text")
      .Replace("this.label1.Text", "this.label1.Margin = new Padding(2); this.label1.Text"));
    surface.Selection.Set(["panel1", "label1", "button1"]);
    var before = surface.History.Text;
    Assert.That(surface.Pack(horizontal: true), Is.True);
    Assert.That(Bounds(surface, "label1").Location, Is.EqualTo(new Point(100, 100)));
    Assert.That(Bounds(surface, "panel1").Location, Is.EqualTo(new Point(152, 20)));
    Assert.That(surface.Pack(horizontal: true), Is.False);
    surface.Undo();
    Assert.That(surface.History.Text, Is.EqualTo(before));
    Assert.That(surface.Pack(horizontal: false), Is.True);
    Assert.That(Bounds(surface, "label1").Top, Is.EqualTo(168));
  }

  [TestCase(FlowDirection.LeftToRight, FlowDirection.RightToLeft)]
  [TestCase(FlowDirection.BottomUp, FlowDirection.TopDown)]
  public void Reversing_a_flow_panel_changes_only_its_direction(FlowDirection from, FlowDirection to) {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("new Panel()", "new FlowLayoutPanel()")
      .Replace("private Panel panel1", "private FlowLayoutPanel panel1")
      .Replace("this.panel1.Name", $"this.panel1.FlowDirection = FlowDirection.{from}; this.panel1.Name")
      .Replace("this.Controls.Add(this.button1);", "this.panel1.Controls.Add(this.button1);"));
    surface.Selection.Set("panel1");
    var before = surface.History.Text;
    Assert.That(surface.ReverseFlow(), Is.True);
    Assert.That(((FlowLayoutPanel)surface.Scene.Find("panel1")!).FlowDirection, Is.EqualTo(to));
    Assert.That(surface.Scene.Find("button1")!.Text, Is.EqualTo("OK"));
    surface.Undo();
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void Selection_bounds_include_the_primary_and_move_it_in_one_step() {
    var surface = Selected("button1", "label1", "panel1");
    var before = surface.History.Text;
    Assert.That(surface.Align(DesignAlignment.Rights, AlignmentTarget.Selection), Is.True);
    foreach (var name in surface.Selection.Names)
      Assert.That(Bounds(surface, name).Right, Is.EqualTo(350));
    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void Parent_alignment_uses_the_padded_display_area_for_one_control() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("this.Controls.Add(this.button1);",
      "this.panel1.Padding = new Padding(3, 5, 7, 9); this.panel1.Controls.Add(this.button1);"));
    surface.Selection.Set("button1");
    Assert.That(surface.Align(DesignAlignment.Rights, AlignmentTarget.Parent), Is.True);
    Assert.That(Bounds(surface, "button1").Right, Is.EqualTo(143));
    Assert.That(surface.Align(DesignAlignment.Bottoms, AlignmentTarget.Parent), Is.True);
    Assert.That(Bounds(surface, "button1").Bottom, Is.EqualTo(111));
    Assert.That(surface.Align(DesignAlignment.Bottoms, AlignmentTarget.Parent), Is.False);
  }

  [TestCase(true, 123)]
  [TestCase(false, 141)]
  public void Distribution_keeps_endpoints_and_rounds_once_per_control(bool gaps, int x) {
    var surface = Selected("panel1", "label1", "button1");
    Assert.That(surface.Distribute(horizontal: true, equalGaps: gaps), Is.True);
    Assert.That(Bounds(surface, "label1").Location, Is.EqualTo(new Point(x, 100)));
    Assert.That(Bounds(surface, "button1").Left, Is.EqualTo(20));
    Assert.That(Bounds(surface, "panel1").Left, Is.EqualTo(200));
    Assert.That(surface.Distribute(horizontal: true, equalGaps: gaps), Is.False);
  }

  [Test]
  public void Distribution_in_a_column_ignores_the_order_of_selection() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("200, 20", "200, 170"));
    surface.Selection.Set(["panel1", "button1", "label1"]);
    Assert.That(surface.Distribute(horizontal: false, equalGaps: true), Is.True);
    Assert.That(Bounds(surface, "label1").Top, Is.EqualTo(97));
  }

  [Test]
  public void A_flip_is_reversible_and_a_quarter_turn_swaps_the_box_dimensions() {
    var surface = Selected("button1", "label1");
    var before = surface.History.Text;
    Assert.That(surface.Transform(LayoutTransform.FlipVertical), Is.True);
    Assert.That(Bounds(surface, "button1").Bottom, Is.EqualTo(120));
    Assert.That(Bounds(surface, "label1").Top, Is.EqualTo(20));
    surface.Undo();
    Assert.That(surface.Transform(LayoutTransform.RotateClockwise), Is.True);
    Assert.That(Bounds(surface, "button1"), Is.EqualTo(new Rectangle(97, 20, 23, 75)));
    Assert.That(Bounds(surface, "label1"), Is.EqualTo(new Rectangle(20, 40, 20, 50)));
    surface.Undo();
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void Mirrored_layout_aligns_visible_left_edges_and_preserves_logical_coordinates() {
    var surface = Selected("button1", "label1");
    surface.Scene.Root.RightToLeft = RightToLeft.Yes;
    ((DesignRootPanel)surface.Scene.Root).RightToLeftLayout = true;
    Assert.That(surface.Align(DesignAlignment.Lefts), Is.True);
    Assert.That(Bounds(surface, "label1").Right, Is.EqualTo(Bounds(surface, "button1").Right));
  }

  [Test]
  public void A_full_turn_restores_each_rectangle() {
    var surface = Selected("panel1", "button1", "label1");
    var before = surface.Selection.Names.Select(name => Bounds(surface, name)).ToArray();
    for (var i = 0; i < 4; ++i)
      Assert.That(surface.Transform(LayoutTransform.RotateClockwise), Is.True);
    Assert.That(surface.Selection.Names.Select(name => Bounds(surface, name)), Is.EqualTo(before));
  }

  [Test]
  public void Docked_controls_and_controls_in_other_containers_are_not_arranged() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Docked);
    surface.Selection.Set(["top", "fill", "ok"]);
    Assert.That(surface.Align(DesignAlignment.Lefts, AlignmentTarget.Parent), Is.False);
    Assert.That(surface.Transform(LayoutTransform.FlipHorizontal), Is.False);
    Assert.That(surface.History.CanUndo, Is.False);
  }

  [TestCase(DesignAlignment.Lefts, 20, 100)]
  [TestCase(DesignAlignment.Centers, 32, 100)]
  [TestCase(DesignAlignment.Rights, 45, 100)]
  [TestCase(DesignAlignment.Tops, 40, 20)]
  [TestCase(DesignAlignment.Middles, 40, 21)]
  [TestCase(DesignAlignment.Bottoms, 40, 23)]
  public void Given_Two_selected_controls_When_aligned_Then_the_others_line_up_on_the_primary(DesignAlignment alignment, int x, int y) {
    var surface = Selected("button1", "label1");

    Assert.That(surface.Align(alignment), Is.True);
    Assert.Multiple(() => {
      Assert.That(Bounds(surface, "label1").Location, Is.EqualTo(new Point(x, y)));
      Assert.That(Bounds(surface, "button1").Location, Is.EqualTo(new Point(20, 20)), "the primary stays");
      Assert.That(surface.History.CanUndo, Is.True);
    });

    surface.Undo();
    Assert.That(Bounds(surface, "label1").Location, Is.EqualTo(new Point(40, 100)), "one undo step");
  }

  [Test]
  public void Given_One_selected_control_Then_there_is_nothing_to_align() {
    var surface = Selected("button1");

    Assert.Multiple(() => {
      Assert.That(surface.Align(DesignAlignment.Lefts), Is.False);
      Assert.That(surface.MakeSameSize(true, true), Is.False);
      Assert.That(surface.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_The_form_as_primary_Then_nothing_aligns() {
    var surface = Selected(DesignDocument.RootName, "button1");

    Assert.That(surface.Align(DesignAlignment.Lefts), Is.False);
  }

  [TestCase(true, false, 75, 20)]
  [TestCase(false, true, 50, 23)]
  [TestCase(true, true, 75, 23)]
  public void Given_Two_selected_controls_When_made_the_same_size_Then_the_others_take_the_primarys(bool width, bool height, int w, int h) {
    var surface = Selected("button1", "label1");

    Assert.That(surface.MakeSameSize(width, height), Is.True);
    Assert.That(Bounds(surface, "label1").Size, Is.EqualTo(new Size(w, h)));
  }

  [Test]
  public void Given_A_selection_When_docked_Then_every_selected_control_but_the_form_takes_the_value() {
    var surface = Selected(DesignDocument.RootName, "button1", "label1");

    Assert.That(surface.SetSelectionProperty("Dock", "Top"), Is.True);
    Assert.Multiple(() => {
      Assert.That(surface.Scene.Find("button1")!.Dock, Is.EqualTo(DockStyle.Top));
      Assert.That(surface.Scene.Find("label1")!.Dock, Is.EqualTo(DockStyle.Top));
    });

    surface.Undo();
    Assert.That(surface.Scene.Find("button1")!.Dock, Is.EqualTo(DockStyle.None), "one undo step");
  }

  [Test]
  public void Given_A_bad_value_Then_the_refusal_is_reported() {
    var surface = Selected("button1");

    Assert.Multiple(() => {
      Assert.That(surface.SetSelectionProperty("Dock", "Sideways"), Is.False);
      Assert.That(surface.LastError, Is.Not.Null.And.Not.Empty);
    });
  }
}
