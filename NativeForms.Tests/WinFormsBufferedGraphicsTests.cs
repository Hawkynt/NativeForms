using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;
#if !NETFRAMEWORK // there for every file
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>BufferedGraphics</c>, drawing into an off-screen buffer and rendering it onto a surface.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsBufferedGraphicsTests {
  private HeadlessBackend _backend = null!;

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    _backend = new HeadlessBackend();
    BackendRegistry.Register(_backend);
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  [Test]
  public void Given_ABufferForATarget_When_ItIsDrawnOnAndRendered_Then_TheTargetGetsTheBufferAtTheRectangle() {
    var target = new RecordingGraphics();
    var graphics = new Graphics(target);

    using var buffer = BufferedGraphicsManager.Current.Allocate(graphics, new Rectangle(10, 20, 30, 40));
    buffer.Graphics.FillRectangle(Brushes.Red, 10, 20, 5, 5);
    var drawnBefore = target.Operations.Count;
    buffer.Render();

    var bitmap = _backend.LastBitmapSurface!;
    Assert.Multiple(() => {
      Assert.That((bitmap.Width, bitmap.Height), Is.EqualTo((30, 40)), "a buffer the size of the rectangle");
      Assert.That(bitmap.Recording.Operations, Has.Some.EndsWith(" 0,0,5,5"), "drawn at the target's coordinates, shifted into the buffer");
      Assert.That(drawnBefore, Is.Zero, "nothing reaches the target before Render");
      Assert.That(target.DrawnImages, Is.EqualTo(new[] { bitmap }));
      Assert.That(target.Operations.Last(), Does.StartWith("image 30x40 @10,20,30,40"));
    });
  }

  [Test]
  public void Given_ABuffer_When_ItIsRenderedOntoAnotherSurfaceAndDisposed_Then_ThatSurfaceGetsItAndTheBitmapIsReleased() {
    var target = new RecordingGraphics();
    var other = new RecordingGraphics();
    var context = new BufferedGraphicsContext { MaximumBuffer = new Size(100, 100) };

    var buffer = context.Allocate(new Graphics(target), new Rectangle(0, 0, 8, 8));
    buffer.Render(new Graphics(other));
    buffer.Dispose();
    context.Invalidate();
    context.Dispose();

    Assert.Multiple(() => {
      Assert.That(other.DrawnImages, Has.Count.EqualTo(1));
      Assert.That(target.DrawnImages, Is.Empty);
      Assert.That(_backend.LastBitmapSurface!.IsDisposed, Is.True);
      Assert.That(context.MaximumBuffer, Is.EqualTo(new Size(100, 100)));
      Assert.That(BufferedGraphicsManager.Current, Is.SameAs(BufferedGraphicsManager.Current));
    });
  }
}
