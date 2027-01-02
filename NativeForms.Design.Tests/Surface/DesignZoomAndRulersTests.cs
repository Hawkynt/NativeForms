using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#203: rulers, guides, grid dots, baseline and spacing snap lines, and zoom on the design surface.</summary>
[TestFixture]
internal sealed class DesignZoomAndRulersTests {
  /// <summary>A 9 pt label at (20, 40) and a 14 pt label at (120, 100), both top-aligned.</summary>
  private const string TwoFonts = """
    namespace Sample;

    partial class Fonts
    {
        private void InitializeComponent()
        {
            this.small = new Label();
            this.large = new Label();
            this.SuspendLayout();
            this.small.AutoSize = false;
            this.small.Font = new Font("Sans", 9F);
            this.small.Location = new Point(20, 40);
            this.small.Name = "small";
            this.small.Size = new Size(60, 20);
            this.small.Text = "Name";
            this.large.AutoSize = false;
            this.large.Font = new Font("Sans", 14F, FontStyle.Bold);
            this.large.Location = new Point(120, 100);
            this.large.Name = "large";
            this.large.Size = new Size(80, 30);
            this.large.Text = "Title";
            this.ClientSize = new Size(400, 300);
            this.Controls.Add(this.small);
            this.Controls.Add(this.large);
            this.ResumeLayout(false);
        }

        private Label small;
        private Label large;
    }
    """;

  /// <summary>Two buttons with margins of 3 on a form padded by 9.</summary>
  private const string Spaced = """
    namespace Sample;

    partial class Spaced
    {
        private void InitializeComponent()
        {
            this.first = new Button();
            this.second = new Button();
            this.SuspendLayout();
            this.first.Location = new Point(100, 100);
            this.first.Margin = new Padding(3);
            this.first.Name = "first";
            this.first.Size = new Size(75, 23);
            this.second.Location = new Point(20, 200);
            this.second.Margin = new Padding(3);
            this.second.Name = "second";
            this.second.Size = new Size(75, 23);
            this.ClientSize = new Size(400, 300);
            this.Padding = new Padding(9);
            this.Controls.Add(this.first);
            this.Controls.Add(this.second);
            this.ResumeLayout(false);
        }

        private Button first;
        private Button second;
    }
    """;

  private static DesignSurfaceView View(string text = SurfaceSamples.Editor) => new(SurfaceSamples.Surface(text)) { Size = new(600, 500) };

  private static void Drag(DesignSurface surface, Point from, Point to, bool release = true) {
    surface.MouseDown(from, MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(to);
    if (release)
      surface.MouseUp(to);
  }

  #region Acceptance

  [Test]
  public void Given_Two_labels_with_different_fonts_When_one_is_dragged_near_the_other_Then_their_baselines_align_with_a_baseline_snap_line() {
    var view = View(TwoFonts);
    var surface = view.Surface;
    var small = surface.Scene.Find("small")!;
    var large = surface.Scene.Find("large")!;
    var smallBaseline = small.Top + DesignBaseline.Of(small)!.Value;

    Drag(surface, new(130, 110), new(130, 46), release: false);
    Assert.Multiple(() => {
      Assert.That(large.Top + DesignBaseline.Of(large)!.Value, Is.EqualTo(smallBaseline));
      Assert.That(surface.SnapLines, Has.Some.Matches<SnapLine>(l => l.Kind == SnapLineKind.Baseline && l.Position == smallBaseline));
      Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.BaselineSnapLine), Is.True);
    });

    surface.MouseUp(new(130, 46));
    Assert.That(surface.Scene.Find("large")!.Top + DesignBaseline.Of(large)!.Value, Is.EqualTo(smallBaseline), "the drop keeps the alignment");
  }

  [Test]
  public void Given_Zoom_200_When_nudged_by_1_px_Then_the_control_moves_1_design_px_which_is_2_screen_px_and_the_rulers_count_design_units() {
    var view = View();
    var frame = new DesignRulerFrame(view) { Size = new(700, 600) };
    var surface = view.Surface;
    view.Zoom = 2;
    surface.Selection.Set("button1");
    var before = view.Adorners.Where(a => a.Kind == AdornerKind.Frame).Min(a => a.Bounds.X);

    Assert.That(surface.KeyDown(Keys.Right, KeyModifiers.None), Is.True);
    var after = view.Adorners.Where(a => a.Kind == AdornerKind.Frame).Min(a => a.Bounds.X);
    var ruler = frame.HorizontalRuler;
    Assert.Multiple(() => {
      Assert.That(surface.Scene.Find("button1")!.Left, Is.EqualTo(21));
      Assert.That(after - before, Is.EqualTo(2));
      Assert.That(ruler.Zoom, Is.EqualTo(2));
      Assert.That(ruler.Units, Is.EqualTo(RulerUnit.Pixel));
      Assert.That(ruler.SurfaceToRuler(21) - ruler.SurfaceToRuler(20), Is.EqualTo(2));
      Assert.That(ruler.RulerToSurface(view.SurfaceToView(new Point(21, 0)).X), Is.EqualTo(21).Within(1e-9), "the ruler reads design pixels at the control's edge");
      Assert.That(ruler.HighlightStart, Is.EqualTo(21));
      Assert.That(ruler.HighlightLength, Is.EqualTo(75));
    });
  }

  [Test]
  public void Given_A_guide_at_x_120_When_a_control_is_dragged_with_its_left_edge_within_4_px_Then_it_snaps_onto_the_guide() {
    var view = View();
    var surface = view.Surface;
    surface.VerticalGuides.Add(120);

    Drag(surface, new(30, 30), new(127, 30), release: false);
    Assert.Multiple(() => {
      Assert.That(surface.Scene.Find("button1")!.Left, Is.EqualTo(120));
      Assert.That(surface.SnapLines, Has.Some.Matches<SnapLine>(l => l.Kind == SnapLineKind.Guide && l.Position == 120));
    });

    surface.MouseUp(new(127, 30));
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(120, 20)));
  }

  #endregion

  #region Zoom

  [Test]
  public void Given_Zoom_200_Then_the_form_is_a_picture_twice_the_size_and_points_map_through_the_zoom() {
    var view = View();
    view.Zoom = 2;
    var root = view.Surface.Scene.Root;
    Assert.Multiple(() => {
      Assert.That(view.Controls.Contains(root), Is.False, "the live form is not shown");
      Assert.That(view.FormControl, Is.Not.SameAs(root));
      Assert.That(view.FormControl.Size, Is.EqualTo(new Size(800, 600)));
      Assert.That(view.ViewToSurface(new Point(24 + 40, 24 + 40)), Is.EqualTo(new Point(20, 20)));
      Assert.That(view.SurfaceToView(new Rectangle(20, 20, 75, 23)), Is.EqualTo(new Rectangle(64, 64, 150, 46)));
    });
  }

  [Test]
  public void Given_A_zoom_back_to_100_Then_the_live_form_returns() {
    var view = View();
    view.Zoom = 0.5;
    view.Zoom = 1;
    Assert.Multiple(() => {
      Assert.That(view.Controls.Contains(view.Surface.Scene.Root), Is.True);
      Assert.That(view.FormControl, Is.SameAs(view.Surface.Scene.Root));
      Assert.That(view.Surface.Scene.Root.Location, Is.EqualTo(DesignSurfaceView.FormOffset));
    });
  }

  [TestCase(0.1, 0.25)]
  [TestCase(9.0, 4.0)]
  [TestCase(1.5, 1.5)]
  public void Given_A_zoom_out_of_range_Then_it_is_clamped(double asked, double expected) {
    var view = View();
    view.Zoom = asked;
    Assert.Multiple(() => {
      Assert.That(view.Zoom, Is.EqualTo(expected));
      Assert.That(view.Surface.Zoom, Is.EqualTo(expected));
    });
  }

  [Test]
  public void Given_Zoom_in_and_out_Then_the_steps_walk_the_zoom_levels() {
    var view = View();
    view.ZoomIn();
    Assert.That(view.Zoom, Is.EqualTo(1.25));
    view.ZoomOut();
    view.ZoomOut();
    Assert.That(view.Zoom, Is.EqualTo(0.75));
  }

  [Test]
  public void Given_Ctrl_wheel_over_a_point_Then_it_zooms_and_the_point_stays_under_the_pointer() {
    var view = View();
    view.Size = new(300, 250);
    var at = view.SurfaceToView(new Point(100, 100));
    view.Wheel(at, 120, KeyModifiers.Control);
    Assert.Multiple(() => {
      Assert.That(view.Zoom, Is.EqualTo(1.25));
      Assert.That(view.ViewToSurface(at), Is.EqualTo(new Point(100, 100)));
    });

    view.Wheel(at, -120, KeyModifiers.Control);
    Assert.That(view.Zoom, Is.EqualTo(1));
  }

  [Test]
  public void Given_A_zoomed_form_bigger_than_the_view_When_the_wheel_turns_Then_it_scrolls_and_mapping_follows() {
    var view = View();
    view.Zoom = 4;
    view.ScrollOffset = Point.Empty;
    view.Wheel(new(10, 10), -120, KeyModifiers.None);
    var scrolled = view.ScrollOffset.Y;
    view.Wheel(new(10, 10), -120, KeyModifiers.Shift);
    Assert.Multiple(() => {
      Assert.That(scrolled, Is.GreaterThan(0));
      Assert.That(view.ScrollOffset.X, Is.GreaterThan(0));
      Assert.That(view.ViewToSurface(view.SurfaceToView(new Point(50, 60))), Is.EqualTo(new Point(50, 60)));
      Assert.That(view.FormControl.Location, Is.EqualTo(view.Origin));
    });
  }

  [Test]
  public void Given_Zoom_25_Then_grips_keep_their_size_on_screen() {
    var view = View();
    view.Surface.Selection.Set("panel1");
    var atOne = view.Adorners.First(a => a.Kind == AdornerKind.PrimaryGrip).Bounds.Size;
    view.Zoom = 0.25;
    var atQuarter = view.Adorners.First(a => a.Kind == AdornerKind.PrimaryGrip).Bounds.Size;
    Assert.Multiple(() => {
      Assert.That(atOne, Is.EqualTo(new Size(7, 7)));
      Assert.That(atQuarter.Width, Is.InRange(6, 8));
    });
  }

  [Test]
  public void Given_Zoom_200_When_dragging_a_grip_Then_the_resize_is_in_design_pixels() {
    var view = View();
    var surface = view.Surface;
    view.Zoom = 2;
    surface.Selection.Set("button1");
    var grip = surface.GripsOf("button1").Single(g => g.Kind == GripKind.Right).Bounds;
    var center = new Point(grip.X + grip.Width / 2, grip.Y + grip.Height / 2);
    Drag(surface, center, new(center.X + 10, center.Y));
    Assert.That(surface.Scene.Find("button1")!.Width, Is.EqualTo(85));
  }

  #endregion

  #region Grid

  [Test]
  public void Given_ShowGrid_Then_dots_are_drawn_unless_the_zoomed_pitch_is_under_4_px() {
    var view = View();
    view.ShowGrid = true;
    Assert.That(view.IsGridDrawn, Is.True);
    view.Zoom = 0.5;
    Assert.That(view.IsGridDrawn, Is.True, "8 px at 50% is 4 px");
    view.Zoom = 0.33;
    Assert.That(view.IsGridDrawn, Is.False);
    view.Surface.GridSize = new(16, 16);
    view.Zoom = 0.5;
    view.Zoom = 0.33;
    Assert.That(view.IsGridDrawn, Is.True);
  }

  [Test]
  public void Given_The_grid_shown_When_the_form_is_rendered_for_a_picture_Then_no_dots_are_in_it() {
    var plain = View();
    var gridded = View();
    gridded.ShowGrid = true;
    var a = DesignRenderer.Render(plain.Surface.Scene, 1, (w, h, c) => new SoftwareBitmapSurface(w, h, c));
    var b = DesignRenderer.Render(gridded.Surface.Scene, 1, (w, h, c) => new SoftwareBitmapSurface(w, h, c));
    Assert.That(b.Argb, Is.EqualTo(a.Argb));
  }

  [Test]
  public void Given_The_grid_shown_When_painted_Then_dots_land_on_the_grid_crossings() {
    var view = View();
    view.ShowGrid = true;
    var root = view.Surface.Scene.Root;
    using var bitmap = new SoftwareBitmapSurface(root.Width, root.Height, root.BackColor);
    DesignRenderer.Paint(bitmap.Graphics, root, Point.Empty, 1, view.Surface.GridSize);
    var pixels = new int[root.Width * root.Height];
    bitmap.CopyPixels(pixels);
    var back = pixels[(5 * root.Width) + 5];
    Assert.Multiple(() => {
      Assert.That(pixels[(16 * root.Width) + 296], Is.Not.EqualTo(back), "a dot at (296, 16)");
      Assert.That(pixels[(17 * root.Width) + 296], Is.EqualTo(back));
    });
  }

  #endregion

  #region Spacing and guides

  [Test]
  public void Given_Margins_When_dragged_next_to_a_sibling_Then_it_stops_at_the_margins_and_a_distance_label_shows() {
    var view = View(Spaced);
    var surface = view.Surface;
    // second (20,200) dragged so its right edge lands 8 px left of first's left (100) and level with it.
    Drag(surface, new(30, 210), new(27, 110), release: false);
    var second = surface.Scene.Find("second")!;
    Assert.Multiple(() => {
      Assert.That(second.Left + second.Width, Is.EqualTo(94));
      Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.SpacingSnapLine), Is.True);
      Assert.That(view.DistanceLabels.Select(l => l.Text), Has.Member("6"));
    });
  }

  [Test]
  public void Given_Form_padding_When_dragged_near_the_form_edge_Then_padding_plus_margin_insets_it() {
    var view = View(Spaced);
    var surface = view.Surface;
    Drag(surface, new(30, 210), new(23, 210), release: false);
    Assert.That(surface.Scene.Find("second")!.Left, Is.EqualTo(12));
  }

  [Test]
  public void Given_Guides_Then_they_show_across_the_view() {
    var view = View();
    view.Surface.VerticalGuides.Add(120);
    view.Surface.HorizontalGuides.Add(50);
    var guides = view.Adorners.Where(a => a.Kind == AdornerKind.Guide).Select(a => a.Bounds).ToList();
    Assert.That(guides, Is.EquivalentTo(new[] { new Rectangle(144, 0, 1, 500), new Rectangle(0, 74, 600, 1) }));
  }

  [Test]
  public void Given_A_drag_out_of_the_top_ruler_onto_the_form_When_dropped_Then_a_vertical_guide_is_added_and_marked() {
    var view = View();
    var frame = new DesignRulerFrame(view) { Size = new(700, 600) };
    var thickness = frame.HorizontalRuler.Height;
    frame.PreviewGuide(true, new(150, new(10, thickness + 20), -1));
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.GuidePreview), Is.True);

    frame.DropGuide(true, new(150.4, new(10, thickness + 20), -1));
    Assert.Multiple(() => {
      Assert.That(view.Surface.VerticalGuides, Is.EqualTo(new[] { 150 }));
      Assert.That(frame.HorizontalRuler.Markers, Is.EqualTo(new[] { 150.0 }));
      Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.GuidePreview), Is.False);
    });
  }

  [Test]
  public void Given_A_new_guide_dropped_back_on_the_ruler_Then_nothing_is_added() {
    var view = View();
    var frame = new DesignRulerFrame(view) { Size = new(700, 600) };
    frame.DropGuide(false, new(80, new(5, 80), -1));
    Assert.That(view.Surface.HorizontalGuides, Is.Empty);
  }

  [Test]
  public void Given_A_guide_marker_When_dragged_along_and_then_off_the_ruler_Then_it_moves_and_is_removed() {
    var view = View();
    var frame = new DesignRulerFrame(view) { Size = new(700, 600) };
    view.Surface.HorizontalGuides.Add(80);
    Assert.That(frame.VerticalRuler.Markers, Is.EqualTo(new[] { 80.0 }));

    frame.DropGuide(false, new(90, new(5, 120), 0));
    Assert.That(view.Surface.HorizontalGuides, Is.EqualTo(new[] { 90 }));

    frame.DropGuide(false, new(90, new(-15, 120), 0));
    Assert.Multiple(() => {
      Assert.That(view.Surface.HorizontalGuides, Is.Empty);
      Assert.That(frame.VerticalRuler.Markers, Is.Empty);
    });
  }

  [Test]
  public void Given_The_frame_Then_rulers_track_the_pointer_and_the_scroll_offset() {
    var view = View();
    var frame = new DesignRulerFrame(view) { Size = new(400, 300) };
    view.Zoom = 2;
    view.ScrollOffset = new(100, 40);
    Assert.Multiple(() => {
      Assert.That(frame.HorizontalRuler.RulerToSurface(view.SurfaceToView(new Point(37, 0)).X), Is.EqualTo(37).Within(1e-9));
      Assert.That(frame.VerticalRuler.RulerToSurface(view.SurfaceToView(new Point(0, 59)).Y), Is.EqualTo(59).Within(1e-9));
      Assert.That(view.Bounds.Location, Is.EqualTo(new Point(frame.HorizontalRuler.Height, frame.HorizontalRuler.Height)));
    });
  }

  [Test]
  public void Given_A_zoom_that_overflows_the_frame_Then_scroll_bars_show_and_scroll_the_view() {
    var view = View();
    var frame = new DesignRulerFrame(view) { Size = new(600, 450) };
    Assert.That(frame.HorizontalBar.Visible || frame.VerticalBar.Visible, Is.False, "the form and its tray fit at 100%");

    view.Zoom = 2;
    Assert.Multiple(() => {
      Assert.That(frame.HorizontalBar.Visible, Is.True);
      Assert.That(frame.VerticalBar.Visible, Is.True);
      Assert.That(frame.HorizontalBar.Bounds.IntersectsWith(view.Bounds), Is.False);
      Assert.That(frame.HorizontalBar.Width, Is.EqualTo(view.Width));
      Assert.That(frame.VerticalBar.Height, Is.EqualTo(view.Height));
    });

    frame.VerticalBar.Value = 50;
    Assert.That(view.ScrollOffset.Y, Is.EqualTo(50));
    view.ScrollOffset = new(30, 60);
    Assert.That((frame.HorizontalBar.Value, frame.VerticalBar.Value), Is.EqualTo((30, 60)));
  }

  [Test]
  public void Given_Rulers_hidden_Then_the_view_fills_the_frame_corner() {
    var view = View();
    var frame = new DesignRulerFrame(view) { Size = new(900, 800), ShowRulers = false };
    Assert.Multiple(() => {
      Assert.That(frame.HorizontalRuler.Visible, Is.False);
      Assert.That(view.Location, Is.EqualTo(Point.Empty));
    });
  }

  #endregion
}
