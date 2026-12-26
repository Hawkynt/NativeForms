using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <see cref="LayoutEventArgs.AffectedComponent"/> and a disposable <see cref="PaintEventArgs"/>.</summary>
[TestFixture]
internal sealed class EventArgsMembersTests {
  [Test]
  public void Given_a_layout_caused_by_a_child_Then_the_affected_component_is_that_child() {
    var panel = new Panel();
    var child = new Button();
    panel.Controls.Add(child);
    object? affected = null;
    panel.Layout += (_, e) => affected = e.AffectedComponent;

    panel.PerformLayout(child, "Bounds");

    Assert.That(affected, Is.SameAs(child));
  }

  [Test]
  public void Given_a_layout_without_a_cause_Then_the_affected_component_is_null()
      => Assert.That(new LayoutEventArgs(null, null).AffectedComponent, Is.Null);

  [Test]
  public void Given_paint_arguments_When_disposed_Then_the_graphics_stays_usable() {
    var graphics = new RecordingGraphics();
    var e = new PaintEventArgs(graphics, new Rectangle(0, 0, 10, 10));

    using (e) { }
    e.Graphics.FillRectangle(Color.Red, new Rectangle(0, 0, 2, 2));

    Assert.Multiple(() => {
      Assert.That(e.Graphics, Is.SameAs(graphics));
      Assert.That(graphics.Operations, Has.Count.EqualTo(1));
    });
  }
}
