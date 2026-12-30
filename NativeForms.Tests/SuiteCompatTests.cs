using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1030: what the sources of control suites call that the compatibility package or the toolkit serves in WinForms' shape.</summary>
[TestFixture]
internal sealed class SuiteCompatTests {
  private static IEnumerable<string> Drawn(Action<G.Graphics>? before, params Point[] corners) {
    var recorder = new RecordingGraphics();
    using var graphics = new G.Graphics(recorder);
    before?.Invoke(graphics);
    graphics.DrawImage(new HeadlessImage(2, 2), corners);
    return recorder.Operations;
  }

  [Test]
  public void Given_TheCornersOfAnUprightRectangle_Then_TheImageIsScaledIntoIt()
    => Assert.That(Drawn(null, new(1, 2), new(5, 2), new(1, 9)), Is.EqualTo(new[] { "image 2x2 @1,2,4,7" }));

  [Test]
  public void Given_TheCornersOfARectangleTurnedRight_Then_TheImageIsTurnedWithThem()
    => Assert.That(Drawn(null, new(10, 0), new(10, 10), new(0, 0)), Is.EqualTo(new[] { "image 2x2 @0,0,2,2 0,5,-5,0,10,0" }));

  [Test]
  public void Given_AWorldTransform_Then_TheCornersAreInItsCoordinates()
    => Assert.That(Drawn(static g => g.TranslateTransform(100, 50), new(10, 0), new(10, 10), new(0, 0)), Is.EqualTo(new[] { "image 2x2 @0,0,2,2 0,5,-5,0,110,50" }));

  [Test]
  public void Given_NoneOrFourPoints_Then_TheyAreRejectedAsGdiPlusDoes() {
    var graphics = new G.Graphics(new RecordingGraphics());

    using (Assert.EnterMultipleScope()) {
      Assert.That(() => graphics.DrawImage(new HeadlessImage(1, 1), Array.Empty<Point>()), Throws.ArgumentException);
      Assert.That(() => graphics.DrawImage(new HeadlessImage(1, 1), new PointF[4]), Throws.InstanceOf<NotImplementedException>());
    }
  }

  [Test]
  public void Given_AControlWhoseParentIsADropDown_Then_TheLinkIsKeptAndItsParentStaysItsOwn() {
    using var list = new Label();
    using var menu = new ToolStripDropDown();

    list.DropDownParent = menu;

    using (Assert.EnterMultipleScope()) {
      Assert.That(list.DropDownParent, Is.SameAs(menu));
      Assert.That(list.Parent, Is.Null);
      Assert.That(new Label().DropDownParent, Is.Null);
    }
  }

  [Test]
  public void Given_AHostedControl_When_TheDropDownOpened_Then_ItIsItsDropDownParent() {
    var form = new Form();
    Application.Run(form, new HeadlessBackend());
    var button = new Button();
    var panel = new Panel { Size = new(80, 40), Controls = { button } };
    var menu = new ToolStripDropDown();
    menu.Items.Add(new ToolStripControlHost(panel));

    menu.Show(form, 0, 0);

    using (Assert.EnterMultipleScope()) {
      Assert.That(panel.DropDownParent, Is.SameAs(menu));
      Assert.That(button.DropDownParent, Is.Null, "its parent is the panel");
    }

    form.Close();
  }

  [Test]
  public void Given_DraggedText_Then_ItReadsAsADataObject() {
    var data = new DataObject("format", "value");
    var given = new DragEventArgs(data, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None);

    Assert.That(given.DataObject, Is.SameAs(data));
  }

  [Test]
  public void Given_AMouseEventInWinFormsOrder_Then_TheClicksComeSecond() {
    var e = new MouseEventArgs(MouseButtons.Left, 2, 10, 20, -120);

    using (Assert.EnterMultipleScope()) {
      Assert.That((e.Clicks, e.X, e.Y, e.Delta), Is.EqualTo((2, 10, 20, -120)));
      Assert.That(e.Modifiers, Is.EqualTo(KeyModifiers.None));
    }
  }
}
