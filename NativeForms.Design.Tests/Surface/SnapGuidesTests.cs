using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#203: guides, text baselines and the recommended spacing attract edges too, and each shows its own kind of line.</summary>
[TestFixture]
internal sealed class SnapGuidesTests {
  private static readonly SnapTarget _Container = new(new(0, 0, 400, 300), SnapTargetRole.Container);

  [TestCase(117)]
  [TestCase(120)]
  [TestCase(124)]
  public void Given_A_guide_at_x_120_When_a_left_edge_comes_within_4_px_Then_it_snaps_onto_the_guide(int left) {
    var result = SnapEngine.SnapTo(new(left, 200, 30, 10), [SnapTarget.VerticalGuide(120, 0, 300)], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Left, Is.EqualTo(120));
      Assert.That(result.Lines, Has.Some.EqualTo(new SnapLine(true, 120, 0, 300, SnapLineKind.Guide)));
    });
  }

  [Test]
  public void Given_A_guide_When_the_edge_is_5_px_away_Then_nothing_snaps() {
    var result = SnapEngine.SnapTo(new(125, 200, 30, 10), [SnapTarget.VerticalGuide(120, 0, 300)], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Left, Is.EqualTo(125));
      Assert.That(result.Lines, Is.Empty);
    });
  }

  [Test]
  public void Given_A_horizontal_guide_When_resizing_the_bottom_near_it_Then_the_bottom_snaps() {
    var result = SnapEngine.SnapTo(new(10, 10, 30, 48), [SnapTarget.HorizontalGuide(60, 0, 400)], SnapEdges.Bottom);
    Assert.Multiple(() => {
      Assert.That(result.Bounds, Is.EqualTo(new Rectangle(10, 10, 30, 50)));
      Assert.That(result.Lines.Single().Kind, Is.EqualTo(SnapLineKind.Guide));
    });
  }

  [Test]
  public void Given_A_guide_When_another_edge_is_nearer_Then_the_nearer_wins() {
    SnapTarget[] targets = [SnapTarget.VerticalGuide(120, 0, 300), new(new(118, 0, 10, 10))];
    Assert.That(SnapEngine.SnapTo(new(117, 200, 30, 10), targets, SnapEdges.All).Bounds.Left, Is.EqualTo(118));
  }

  [Test]
  public void Given_A_siblings_baseline_When_a_moving_baseline_comes_near_Then_the_baselines_line_up() {
    var sibling = new SnapTarget(new(10, 40, 60, 20)) { Baseline = 54 };
    var result = SnapEngine.SnapTo(new(100, 36, 60, 30), [sibling], SnapEdges.All, baseline: 20);
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Top + 20, Is.EqualTo(54));
      Assert.That(result.Lines, Has.Some.EqualTo(new SnapLine(false, 54, 10, 160, SnapLineKind.Baseline)));
    });
  }

  [Test]
  public void Given_A_resize_When_the_top_moves_Then_baselines_do_not_pull() {
    var sibling = new SnapTarget(new(10, 45, 60, 20)) { Baseline = 54 };
    var result = SnapEngine.SnapTo(new(100, 36, 60, 30), [sibling], SnapEdges.Top, baseline: 20);
    Assert.That(result.Bounds.Top, Is.EqualTo(36));
  }

  [Test]
  public void Given_Margins_of_3_When_a_control_comes_near_a_sibling_Then_it_stops_6_px_away_with_a_labelled_line() {
    var sibling = new SnapTarget(new(100, 100, 50, 20)) { Spacing = new(3) };
    var result = SnapEngine.SnapTo(new(56, 100, 40, 20), [sibling], SnapEdges.All, margin: new(3));
    var spacing = result.Lines.Where(l => l.Kind == SnapLineKind.Margin).ToList();
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Right, Is.EqualTo(94));
      Assert.That(spacing, Has.Count.EqualTo(1));
      Assert.That(spacing[0], Is.EqualTo(new SnapLine(false, 110, 94, 100, SnapLineKind.Margin, "6")));
    });
  }

  [Test]
  public void Given_A_sibling_below_When_moving_above_it_Then_the_vertical_gap_snaps_to_the_margins() {
    var sibling = new SnapTarget(new(10, 100, 50, 20)) { Spacing = new(4) };
    var result = SnapEngine.SnapTo(new(10, 60, 50, 30), [sibling], SnapEdges.All, margin: new(4));
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Bottom, Is.EqualTo(92));
      Assert.That(result.Lines, Has.Some.Matches<SnapLine>(l => l.Kind == SnapLineKind.Margin && l.Vertical && l.Label == "8"));
    });
  }

  [Test]
  public void Given_A_sibling_far_off_across_the_axis_When_moving_Then_its_spacing_does_not_pull() {
    var sibling = new SnapTarget(new(100, 100, 50, 20)) { Spacing = new(3) };
    var result = SnapEngine.SnapTo(new(56, 200, 40, 20), [sibling], SnapEdges.All, margin: new(3));
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Right, Is.EqualTo(100), "the plain edge still pulls");
      Assert.That(result.Lines.Any(l => l.Kind == SnapLineKind.Margin), Is.False);
    });
  }

  [Test]
  public void Given_Container_padding_When_moving_near_its_edge_Then_padding_plus_margin_keeps_the_control_inset() {
    var padded = _Container with { Spacing = new(9) };
    var result = SnapEngine.SnapTo(new(14, 150, 40, 20), [padded], SnapEdges.All, margin: new(3));
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Left, Is.EqualTo(12));
      Assert.That(result.Lines, Has.Some.EqualTo(new SnapLine(false, 160, 0, 12, SnapLineKind.Margin, "12")));
    });
  }

  [Test]
  public void Given_No_spacing_When_snapping_Then_no_margin_lines_appear() {
    var result = SnapEngine.SnapTo(new(3, 2, 30, 10), [_Container], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(result.Bounds.Location, Is.EqualTo(Point.Empty));
      Assert.That(result.Lines.All(l => l.Kind == SnapLineKind.Edge), Is.True);
    });
  }

  [Test]
  public void Given_The_rectangle_overload_When_snapping_Then_it_behaves_as_plain_siblings() {
    Rectangle[] plain = [new(100, 100, 50, 20)];
    var a = SnapEngine.Snap(new(103, 300, 30, 10), plain, SnapEdges.All);
    var b = SnapEngine.SnapTo(new(103, 300, 30, 10), [new SnapTarget(plain[0])], SnapEdges.All);
    Assert.Multiple(() => {
      Assert.That(a.Bounds, Is.EqualTo(b.Bounds));
      Assert.That(a.Lines, Is.EqualTo(b.Lines));
    });
  }

  [Test]
  public void Given_Top_aligned_text_Then_the_baseline_sits_one_ascent_below_the_padding() {
    var font = new Font("Sans", 9);
    Assert.Multiple(() => {
      Assert.That(DesignBaseline.Offset(font, ContentAlignment.TopLeft, 40), Is.EqualTo(11));
      Assert.That(DesignBaseline.Offset(font, ContentAlignment.TopLeft, 40, new(0, 5, 0, 0)), Is.EqualTo(16));
    });
  }

  [Test]
  public void Given_Middle_and_bottom_text_Then_the_baseline_follows_the_alignment() {
    var font = new Font("Sans", 9);
    var middle = DesignBaseline.Offset(font, ContentAlignment.MiddleLeft, 40);
    var bottom = DesignBaseline.Offset(font, ContentAlignment.BottomRight, 40);
    Assert.Multiple(() => {
      Assert.That(middle, Is.EqualTo(24));
      Assert.That(bottom, Is.EqualTo(37));
    });
  }

  [Test]
  public void Given_Controls_Then_text_controls_have_a_baseline_and_containers_none() {
    Assert.Multiple(() => {
      Assert.That(DesignBaseline.Of(new Label { Text = "a", Height = 20 }), Is.Not.Null);
      Assert.That(DesignBaseline.Of(new Button { Height = 23 }), Is.Not.Null);
      Assert.That(DesignBaseline.Of(new TextBox { Height = 23 }), Is.Not.Null);
      Assert.That(DesignBaseline.Of(new TextBox { Multiline = true, Height = 60 }), Is.Null);
      Assert.That(DesignBaseline.Of(new Panel()), Is.Null);
    });
  }
}
