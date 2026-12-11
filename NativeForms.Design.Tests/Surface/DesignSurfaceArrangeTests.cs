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
