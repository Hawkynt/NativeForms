using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#403: Alt+hover distance measurements and exact distance entry.</summary>
[TestFixture]
internal sealed class DesignMeasurementTests {
  // button1 (20,20 75x23), label1 (40,100 50x20) and panel1 (200,20 150x120) on a 400x300 form.
  private static DesignSurface Hovering(string selected, Point at, string text = SurfaceSamples.Editor) {
    var surface = SurfaceSamples.Surface(text);
    surface.Selection.Set(selected);
    surface.MouseMove(at, KeyModifiers.Alt);
    return surface;
  }

  private static string Nested => SurfaceSamples.Editor.Replace("this.Controls.Add(this.button1);", "this.panel1.Controls.Add(this.button1);");

  private static (AnchorStyles Side, int Distance)[] Of(DesignSurface surface, bool toParent)
    => [.. surface.Measurements.Where(m => m.ToParent == toParent).Select(m => (m.Side, m.Distance))];

  private static DesignMeasurement Find(DesignSurface surface, AnchorStyles side, bool toParent)
    => surface.Measurements.Single(m => m.Side == side && m.ToParent == toParent);

  [Test]
  public void A_sibling_beside_the_selection_shows_the_gap_and_the_unaligned_edge_offset() {
    var surface = Hovering("button1", new(250, 50));
    Assert.That(Of(surface, false), Is.EquivalentTo(new[] { (AnchorStyles.Right, 105), (AnchorStyles.Bottom, 97) }));
    Assert.That(surface.Measurements.Where(m => !m.ToParent).Select(m => m.Reference), Is.All.EqualTo("panel1"));
    var gap = Find(surface, AnchorStyles.Right, false).Line;
    Assert.That(gap, Is.EqualTo(new SnapLine(false, 31, 95, 200, SnapLineKind.Margin, "105")));
  }

  [Test]
  public void Parent_edges_are_measured_to_the_padded_client_area() {
    var surface = Hovering("button1", new(250, 50));
    Assert.That(Of(surface, true), Is.EquivalentTo(new[] { (AnchorStyles.Left, 20), (AnchorStyles.Top, 20), (AnchorStyles.Right, 305), (AnchorStyles.Bottom, 257) }));

    var nested = Hovering("button1", new(210, 130), Nested.Replace("this.panel1.Size", "this.panel1.Padding = new Padding(5); this.panel1.Size"));
    Assert.That(nested.Measurements.All(m => m.ToParent), Is.True, "hovering the parent measures to it only once");
    Assert.That(Of(nested, true), Is.EquivalentTo(new[] { (AnchorStyles.Left, 15), (AnchorStyles.Top, 15), (AnchorStyles.Right, 50), (AnchorStyles.Bottom, 72) }));
    Assert.That(Find(nested, AnchorStyles.Left, true).Line, Is.EqualTo(new SnapLine(false, 51, 205, 220, SnapLineKind.Margin, "15")));
  }

  [Test]
  public void Overlapping_extents_show_edge_offsets_and_nested_ancestors_inner_distances() {
    var overlap = Hovering("button1", new(60, 110));
    Assert.That(Of(overlap, false), Is.EquivalentTo(new[] { (AnchorStyles.Left, 20), (AnchorStyles.Right, 5), (AnchorStyles.Bottom, 57) }));

    var nested = Hovering("button1", new(10, 250), Nested);
    Assert.That(Of(nested, false), Is.EquivalentTo(new[] { (AnchorStyles.Left, 220), (AnchorStyles.Top, 40), (AnchorStyles.Right, 105), (AnchorStyles.Bottom, 237) }));
  }

  [Test]
  public void Measurements_need_alt_a_selected_control_and_another_component_under_the_pointer() {
    var surface = Hovering("button1", new(250, 50));
    surface.MouseMove(new(250, 50), KeyModifiers.None);
    Assert.That(surface.Measurements, Is.Empty, "moving without Alt hides them");

    surface.MouseMove(new(250, 50), KeyModifiers.Alt);
    surface.KeyUp(Keys.Menu, KeyModifiers.None);
    Assert.That(surface.Measurements, Is.Empty, "releasing Alt hides them");

    surface.KeyDown(Keys.Menu, KeyModifiers.Alt);
    Assert.That(surface.Measurements, Is.Not.Empty, "pressing Alt over a component shows them");
    surface.KeyUp(Keys.Right, KeyModifiers.Alt);
    Assert.That(surface.Measurements, Is.Not.Empty, "another key going up keeps them while Alt is held");
    surface.KeyUp(Keys.None, KeyModifiers.Alt);
    Assert.That(surface.Measurements, Is.Empty, "an unnamed modifier release, as GTK reports Alt, hides them");
    surface.KeyDown(Keys.Menu, KeyModifiers.Alt);

    surface.MouseMove(new(-10, -10), KeyModifiers.Alt);
    Assert.That(surface.Measurements, Is.Empty, "leaving the form hides them");

    surface.MouseMove(new(30, 30), KeyModifiers.Alt);
    Assert.That(Of(surface, false), Is.Empty, "the selection itself has no sibling distances");
    Assert.That(Of(surface, true), Has.Length.EqualTo(4));

    Assert.That(Hovering(DesignDocument.RootName, new(250, 50)).Measurements, Is.Empty);
  }

  [Test]
  public void Exact_entry_moves_the_selection_in_one_undo_step() {
    var surface = Hovering("button1", new(250, 50));
    var before = surface.History.Text;
    Assert.That(surface.SetMeasurement(Find(surface, AnchorStyles.Right, false), 50), Is.True);
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(75, 20)));
    Assert.That(Find(surface, AnchorStyles.Right, false).Distance, Is.EqualTo(50), "the measurements follow the move");

    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.History.Text, Is.EqualTo(before));
    Assert.That(surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Exact_entry_keeps_the_side_of_an_edge_offset_and_works_for_parent_edges() {
    var surface = Hovering("button1", new(60, 110));
    Assert.That(surface.SetMeasurement(Find(surface, AnchorStyles.Left, false), 10), Is.True);
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(30, 20)));

    Assert.That(surface.SetMeasurement(Find(surface, AnchorStyles.Bottom, true), 7), Is.True);
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(30, 270)));

    var nested = Hovering("button1", new(210, 130), Nested);
    Assert.That(nested.SetMeasurement(Find(nested, AnchorStyles.Right, true), 5), Is.True);
    Assert.That(nested.Scene.Find("button1")!.Location, Is.EqualTo(new Point(70, 20)));
  }

  [Test]
  public void A_docked_control_is_measured_but_refuses_exact_entry() {
    var surface = Hovering("top", new(100, 100), SurfaceSamples.Docked);
    var before = surface.History.Text;
    Assert.That(surface.Measurements, Is.Not.Empty);
    Assert.That(surface.SetMeasurement(surface.Measurements[0], 3), Is.False);
    Assert.That(surface.History.Text, Is.EqualTo(before));
    Assert.That(surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Alt_arrows_still_resize_while_measurements_show() {
    var surface = Hovering("button1", new(250, 50));
    Assert.That(surface.KeyDown(Keys.Right, KeyModifiers.Alt), Is.True);
    Assert.That(surface.Scene.Find("button1")!.Size, Is.EqualTo(new Size(76, 23)));
    Assert.That(Find(surface, AnchorStyles.Right, false).Distance, Is.EqualTo(104));
  }

  [Test]
  public void The_view_shows_measurement_lines_and_labels_and_hides_them_without_alt() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    view.Surface.Selection.Set("button1");
    view.Surface.MouseMove(new(250, 50), KeyModifiers.Alt);
    Assert.That(view.Adorners.Count(a => a.Kind == AdornerKind.Measurement), Is.EqualTo(6));
    Assert.That(view.DistanceLabels.Select(l => l.Text), Is.EquivalentTo(new[] { "105", "97", "20", "20", "305", "257" }));
    var line = view.Adorners.First(a => a.Kind == AdornerKind.Measurement && a.Bounds.Height == 1 && a.Bounds.Width == 105);
    Assert.That(line.Bounds.Location, Is.EqualTo(new Point(95 + DesignSurfaceView.FormOffset.X, 31 + DesignSurfaceView.FormOffset.Y)));

    view.Surface.MouseMove(new(250, 50), KeyModifiers.None);
    Assert.Multiple(() => {
      Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.Measurement), Is.False);
      Assert.That(view.DistanceLabels, Is.Empty);
    });
  }

  [Test]
  public void Editing_a_label_commits_on_enter_and_cancels_on_escape() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    var surface = view.Surface;
    surface.Selection.Set("button1");
    surface.MouseMove(new(250, 50), KeyModifiers.Alt);
    var before = surface.History.Text;
    var gap = surface.Measurements.ToList().FindIndex(m => m is { ToParent: false, Side: AnchorStyles.Right });

    Assert.That(view.EditMeasurement(gap), Is.True);
    Assert.That(view.MeasurementEditor!.Text, Is.EqualTo("105"));
    view.MeasurementEditor.Text = "50";
    Assert.That(view.MeasurementEditKey(Keys.Escape), Is.True);
    Assert.That(view.MeasurementEditor, Is.Null);
    Assert.That(surface.History.Text, Is.EqualTo(before));

    Assert.That(view.EditMeasurement(gap), Is.True);
    view.MeasurementEditor!.Text = "50";
    Assert.That(view.MeasurementEditKey(Keys.Enter), Is.True);
    Assert.That(view.MeasurementEditor, Is.Null);
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(75, 20)));
    surface.Undo();
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void Unparseable_entry_leaves_the_editor_open_and_the_document_alone() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    view.Surface.Selection.Set("button1");
    view.Surface.MouseMove(new(250, 50), KeyModifiers.Alt);
    var before = view.Surface.History.Text;
    Assert.That(view.EditMeasurement(0), Is.True);
    view.MeasurementEditor!.Text = "wide";
    view.MeasurementEditKey(Keys.Enter);
    Assert.That(view.MeasurementEditor, Is.Not.Null);
    Assert.That(view.Surface.History.Text, Is.EqualTo(before));
    Assert.That(view.EditMeasurement(99), Is.False);
  }
}
