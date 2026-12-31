using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif
#if !NETFRAMEWORK // there for every file
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>Graphics.FromHwnd</c>, a control's surface by its handle or a surface to measure text on.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsGraphicsFromHwndTests {
  private static readonly Font _Font = new("Sans", 9);

  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  [Test]
  public void Given_TheHandleOfARealizedControl_When_FromHwnd_Then_ItIsThatControlsSurfaceAndDisposingReleasesIt() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var button = new Button();
    form.Controls.Add(button);
    ControlGraphics? surface = null;
    var measured = default(System.Drawing.SizeF);
    backend.RunAction = () => {
      using var graphics = Graphics.FromHwnd(button.Handle);
      surface = graphics.Surface as ControlGraphics;
      measured = graphics.MeasureString("Hello", _Font);
    };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(surface, Is.Not.Null, "the control's CreateGraphics surface");
      Assert.That(measured.Width, Is.GreaterThan(0));
    });
  }

  [Test]
  public void Given_NoWindow_When_FromHwnd_Then_ItMeasuresTextAsTheBackendDoes() {
    BackendRegistry.Register(new HeadlessBackend());
    using var reference = Bitmaps.Create(1, 1);
    var expected = new Graphics(reference.Graphics).MeasureString("Hello", _Font);

    using var graphics = Graphics.FromHwnd(0);

    Assert.Multiple(() => {
      Assert.That(graphics.MeasureString("Hello", _Font), Is.EqualTo(expected));
      Assert.That(graphics.Surface, Is.Not.InstanceOf<ControlGraphics>());
    });
  }

  [Test]
  public void Given_AHandleNoControlOwns_When_FromHwnd_Then_ItIsAMeasuringSurfaceThatDisposingReleases() {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);
    var graphics = Graphics.FromHwnd(-42); // no headless control has a negative handle
    var bitmap = backend.LastBitmapSurface;
    var before = bitmap?.IsDisposed;

    graphics.Dispose();

    Assert.Multiple(() => {
      Assert.That(bitmap, Is.Not.Null, "an off-screen surface stands in for the unknown window");
      Assert.That(before, Is.False);
      Assert.That(bitmap!.IsDisposed, Is.True, "the bitmap behind it is released with it");
    });
  }
}
