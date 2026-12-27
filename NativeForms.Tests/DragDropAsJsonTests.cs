using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Windows Forms' <c>Control.DoDragDropAsJson&lt;T&gt;</c> (#770): the payload travels in a <see cref="DataObject"/>
/// under the full name of <typeparamref name="T"/>, as <see cref="DataObject.SetDataAsJson{T}(T)"/> stores it, and the
/// drop target reads it back with <see cref="DataObject.TryGetData{T}(out T)"/>. A source at (0,0,50,50) and a target
/// at (100,0,50,50) in a 300 × 200 window.
/// </summary>
[TestFixture]
internal sealed class DragDropAsJsonTests {
  private sealed class TestSurface : OwnerDrawnControl;

  private sealed record Pet(string Name, int Legs);

  private static (TestSurface Source, TestSurface Target) CreateScene() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var source = new TestSurface { Bounds = new(0, 0, 50, 50) };
    var target = new TestSurface { Bounds = new(100, 0, 50, 50), AllowDrop = true };
    form.Controls.Add(source);
    form.Controls.Add(target);
    form.RealizeWindow(new HeadlessBackend());
    ((HeadlessPeer)source.Peer!).ScreenOrigin = new Point(0, 0);
    ((HeadlessPeer)target.Peer!).ScreenOrigin = new Point(100, 0);
    target.DragEnter += (_, e) => e.Effect = DragDropEffects.Copy;
    return (source, target);
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  private static Pet? DropOnTarget(TestSurface source, TestSurface target) {
    Pet? dropped = null;
    target.DragDrop += (_, e) => {
      if (e.Data is DataObject data && data.TryGetData<Pet>(out var pet))
        dropped = pet;
    };
    CanvasOf(source).RaiseMouseMove(20, 10);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseMouseUp(110, 10);
    return dropped;
  }

  [Test]
  public void Given_a_typed_payload_when_dropped_then_the_target_reads_it_under_its_type_name() {
    var (source, target) = CreateScene();
    var pet = new Pet("Tom", 4);

    source.DoDragDropAsJson(pet, DragDropEffects.Copy);

    Assert.That(DropOnTarget(source, target), Is.SameAs(pet));
  }

  [Test]
  public void Given_a_typed_payload_with_an_image_when_dragged_then_the_feedback_carries_the_image_and_the_target_the_payload() {
    var (source, target) = CreateScene();
    var image = new HeadlessBackend().CreateImage(8, 8, new int[64]);
    GiveFeedbackEventArgs? feedback = null;
    source.GiveFeedback += (_, e) => feedback ??= e;
    var pet = new Pet("Rex", 3);

    source.DoDragDropAsJson(pet, DragDropEffects.Copy, image, new Point(4, 2), false);

    Assert.Multiple(() => {
      Assert.That(DropOnTarget(source, target), Is.SameAs(pet));
      Assert.That((feedback!.DragImage, feedback.CursorOffset, feedback.UseDefaultDragImage), Is.EqualTo(((IImage?)image, new Point(4, 2), false)));
    });
  }

  [Test]
  public void Given_no_payload_when_a_drag_starts_then_it_throws()
    => Assert.That(() => new TestSurface().DoDragDropAsJson<Pet>(null!, DragDropEffects.Copy), Throws.ArgumentNullException);
}
