using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#403: the selected control's margin, border, padding, anchors and dock on the surface.</summary>
[TestFixture]
internal sealed class DesignBoxModelTests {
  // panel1 (200,20 150x120), button1 (20,20 75x23) and label1 (40,100 50x20) on a 400x300 form.
  private const string Boxed = "this.panel1.Margin = new Padding(6); this.panel1.Padding = new Padding(4, 5, 6, 7); this.panel1.BorderStyle = BorderStyle.FixedSingle; this.panel1.Size";

  private static DesignSurface Selected(string name, string text = SurfaceSamples.Editor) {
    var surface = SurfaceSamples.Surface(text);
    surface.Selection.Set(name);
    return surface;
  }

  private static Rectangle InView(Rectangle surface) => new(surface.X + DesignSurfaceView.FormOffset.X, surface.Y + DesignSurfaceView.FormOffset.Y, surface.Width, surface.Height);

  [Test]
  public void The_selected_control_reports_its_margin_border_padding_and_boxes() {
    var model = Selected("panel1", SurfaceSamples.Editor.Replace("this.panel1.Size", Boxed)).BoxModel!.Value;
    Assert.Multiple(() => {
      Assert.That(model.Name, Is.EqualTo("panel1"));
      Assert.That(model.Bounds, Is.EqualTo(new Rectangle(200, 20, 150, 120)));
      Assert.That(model.Margin, Is.EqualTo(new Padding(6)));
      Assert.That(model.Border, Is.EqualTo(1));
      Assert.That(model.Padding, Is.EqualTo(new Padding(4, 5, 6, 7)));
      Assert.That(model.MarginBounds, Is.EqualTo(Rectangle.FromLTRB(194, 14, 356, 146)));
      Assert.That(model.ContentBounds, Is.EqualTo(Rectangle.FromLTRB(205, 26, 343, 132)));
    });
  }

  [Test]
  public void Border_widths_follow_the_border_style() {
    Assert.Multiple(() => {
      Assert.That(DesignSurface.BorderOf(new Panel { BorderStyle = BorderStyle.None }), Is.Zero);
      Assert.That(DesignSurface.BorderOf(new Label { BorderStyle = BorderStyle.FixedSingle }), Is.EqualTo(1));
      Assert.That(DesignSurface.BorderOf(new PictureBox { BorderStyle = BorderStyle.Fixed3D }), Is.EqualTo(2));
      Assert.That(DesignSurface.BorderOf(new Button()), Is.Zero);
    });
  }

  [Test]
  public void Anchored_edges_get_a_line_to_the_padded_client_area_with_its_length() {
    var model = Selected("button1").BoxModel!.Value;
    Assert.That(model.AnchorLines, Is.EquivalentTo(new[] {
      new SnapLine(false, 31, 0, 20, SnapLineKind.Edge, "20"),
      new SnapLine(true, 57, 0, 20, SnapLineKind.Edge, "20"),
    }));

    var both = Selected("button1", SurfaceSamples.Editor.Replace("this.button1.Size", "this.button1.Anchor = AnchorStyles.Right | AnchorStyles.Bottom; this.button1.Size")).BoxModel!.Value;
    Assert.That(both.AnchorLines, Is.EquivalentTo(new[] {
      new SnapLine(false, 31, 95, 400, SnapLineKind.Edge, "305"),
      new SnapLine(true, 57, 43, 300, SnapLineKind.Edge, "257"),
    }));

    var padded = SurfaceSamples.Editor
      .Replace("this.Controls.Add(this.button1);", "this.panel1.Controls.Add(this.button1);")
      .Replace("this.panel1.Size", "this.panel1.Padding = new Padding(5); this.panel1.Size");
    var nested = Selected("button1", padded).BoxModel!.Value;
    Assert.That(nested.AnchorLines.Select(l => l.Label), Is.EquivalentTo(new[] { "15", "15" }), "measured inside the container's padding");
    Assert.That(nested.AnchorLines.Single(l => !l.Vertical), Is.EqualTo(new SnapLine(false, 51, 205, 220, SnapLineKind.Edge, "15")));
  }

  [Test]
  public void A_docked_control_has_no_anchor_lines_but_its_dock() {
    var model = Selected("panel1", SurfaceSamples.Editor.Replace("this.panel1.Size", "this.panel1.Dock = DockStyle.Left; this.panel1.Size")).BoxModel!.Value;
    Assert.Multiple(() => {
      Assert.That(model.Dock, Is.EqualTo(DockStyle.Left));
      Assert.That(model.AnchorLines, Is.Empty);
    });
  }

  [Test]
  public void The_form_shows_its_padding_only() {
    var model = Selected(DesignDocument.RootName, SurfaceSamples.Editor.Replace("this.ClientSize", "this.Padding = new Padding(9); this.ClientSize")).BoxModel!.Value;
    Assert.Multiple(() => {
      Assert.That(model.Bounds.Location, Is.EqualTo(Point.Empty));
      Assert.That(model.Padding, Is.EqualTo(new Padding(9)));
      Assert.That(model.Margin, Is.EqualTo(default(Padding)));
      Assert.That(model.AnchorLines, Is.Empty);
    });
  }

  [Test]
  public void It_is_hidden_without_a_single_selection_in_tab_order_mode_or_when_switched_off() {
    var surface = Selected("button1");
    var raised = 0;
    surface.AdornersChanged += (_, _) => ++raised;
    Assert.That(surface.BoxModel, Is.Not.Null);

    surface.ShowBoxModel = false;
    Assert.That(surface.BoxModel, Is.Null);
    Assert.That(raised, Is.EqualTo(1), "the surface redraws when it is switched");
    surface.ShowBoxModel = true;

    surface.Selection.Set(["button1", "label1"]);
    Assert.That(surface.BoxModel, Is.Null, "several selected");

    surface.Selection.Set((string?)null);
    Assert.That(surface.BoxModel, Is.Null, "nothing selected");

    surface.Selection.Set("button1");
    surface.TabOrderMode = true;
    Assert.That(surface.BoxModel, Is.Null, "tab order mode");
  }

  [Test]
  public void The_view_draws_the_bands_around_and_inside_the_selection_beneath_its_frame() {
    var view = new DesignSurfaceView(Selected("panel1", SurfaceSamples.Editor.Replace("this.panel1.Size", Boxed)));
    var adorners = view.Adorners.ToList();
    Rectangle[] Of(AdornerKind kind) => [.. adorners.Where(a => a.Kind == kind).Select(a => a.Bounds)];
    Assert.Multiple(() => {
      Assert.That(Of(AdornerKind.MarginBand), Is.EquivalentTo(new[] {
        InView(new(194, 14, 162, 6)), InView(new(194, 140, 162, 6)), InView(new(194, 20, 6, 120)), InView(new(350, 20, 6, 120)),
      }));
      Assert.That(Of(AdornerKind.BorderBand), Has.Length.EqualTo(4));
      Assert.That(Of(AdornerKind.PaddingBand), Is.EquivalentTo(new[] {
        InView(new(201, 21, 148, 5)), InView(new(201, 132, 148, 7)), InView(new(201, 26, 4, 106)), InView(new(343, 26, 6, 106)),
      }));
      var bands = adorners.FindLastIndex(a => a.Kind is AdornerKind.MarginBand or AdornerKind.BorderBand or AdornerKind.PaddingBand);
      Assert.That(bands, Is.LessThan(adorners.FindIndex(a => a.Kind == AdornerKind.Frame)), "the frame and the grips stay on top");
      Assert.That(Of(AdornerKind.AnchorLine), Has.Length.EqualTo(4), "two lines with a pin each");
      Assert.That(Of(AdornerKind.AnchorDistance), Has.Length.EqualTo(2));
    });

    view.Surface.ShowBoxModel = false;
    Assert.That(view.Adorners.Any(a => a.Kind is AdornerKind.MarginBand or AdornerKind.PaddingBand or AdornerKind.AnchorLine), Is.False);
  }

  [Test]
  public void The_view_marks_the_docked_edges() {
    var view = new DesignSurfaceView(Selected("panel1", SurfaceSamples.Editor.Replace("this.panel1.Size", "this.panel1.Dock = DockStyle.Top; this.panel1.Size")));
    var edges = view.Adorners.Where(a => a.Kind == AdornerKind.DockEdge).ToList();
    Assert.That(edges, Has.Count.EqualTo(1));
    Assert.That(edges[0].Bounds.Height, Is.EqualTo(3));
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.AnchorLine), Is.False);
  }

  [Test]
  public void Alt_distances_replace_the_anchor_lines() {
    var surface = Selected("button1");
    var view = new DesignSurfaceView(surface);
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.AnchorLine), Is.True);
    surface.MouseMove(new(250, 50), KeyModifiers.Alt);
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.AnchorLine), Is.False);
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.Measurement), Is.True);
  }
}
