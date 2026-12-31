using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>Control.CreateGraphics</c> (#470, #578): a surface outside the paint that measures everywhere. It draws at once
/// where the backend can (Win32's window device context), and elsewhere replays the drawing over an owner-drawn
/// control's painting until the control is next invalidated.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed partial class CreateGraphicsTests {
  private static readonly Font _Font = new("Sans", 9);

  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  /// <summary>Paints a grey background, so a test can tell its own painting from what was drawn over it.</summary>
  private sealed class Probe : OwnerDrawnControl {
    protected override void OnPaint(PaintEventArgs e) => e.Graphics.FillRectangle(Color.Gray, new Rectangle(0, 0, this.Width, this.Height));
  }

  /// <summary>A window surface as a backend that draws outside a paint hands it out.</summary>
  private sealed partial class WindowSurface : IGraphics, IDisposable {
    public readonly RecordingGraphics Recording = new();
    public bool Disposed;

    public void Dispose() => this.Disposed = true;

    public void FillRectangle(Color color, Rectangle bounds) => this.Recording.FillRectangle(color, bounds);

    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => this.Recording.DrawRectangle(color, bounds, thickness);

    public void FillEllipse(Color color, Rectangle bounds) => this.Recording.FillEllipse(color, bounds);

    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => this.Recording.DrawEllipse(color, bounds, thickness);

    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => this.Recording.FillRoundedRectangle(color, bounds, radius);

    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => this.Recording.DrawRoundedRectangle(color, bounds, radius, thickness);

    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.Recording.DrawLine(color, x1, y1, x2, y2, thickness);

    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
        => this.Recording.DrawText(text, font, color, bounds, alignment);

    public Size MeasureText(string text, Font font) => new(42, 17);

    public void DrawImage(IImage image, Rectangle bounds) => this.Recording.DrawImage(image, bounds);

    public void PushClip(Rectangle bounds) => this.Recording.PushClip(bounds);

    public void PopClip() => this.Recording.PopClip();
  }

  private static (Probe Probe, HeadlessCanvasPeer Canvas, HeadlessBackend Backend) Realize(Func<IControlPeer, IGraphics?>? window = null) {
    var backend = new HeadlessBackend { WindowGraphics = window };
    BackendRegistry.Register(backend);
    var probe = new Probe { Bounds = new(10, 10, 100, 80) };
    var form = new Form();
    form.Controls.Add(probe);
    form.RealizeWindow(backend);
    return (probe, (HeadlessCanvasPeer)probe.Peer!, backend);
  }

  [Test]
  public void Given_an_unrealized_control_when_it_measures_then_the_backend_measures_as_the_paint_surface_does() {
    var backend = new HeadlessBackend { TextMeasure = (text, _) => new(text.Length * 10, 20) };
    BackendRegistry.Register(backend);

    using var graphics = new Probe().CreateGraphics();

    Assert.That(graphics.MeasureText("abcd", _Font), Is.EqualTo(new Size(40, 20)));
    Assert.That(graphics.DrawsImmediately, Is.False);
  }

  [Test]
  public void Given_a_backend_that_cannot_draw_outside_a_paint_when_a_control_draws_then_its_next_repaint_shows_it_over_its_own_painting() {
    var (probe, canvas, _) = Realize();
    var before = canvas.InvalidateCount;

    using (var graphics = probe.CreateGraphics())
      graphics.FillRectangle(Color.Red, new Rectangle(1, 2, 3, 4));

    Assert.That(canvas.InvalidateCount, Is.GreaterThan(before), "the drawing asks for the repaint that shows it");
    var paint = canvas.RaisePaint();
    Assert.That(paint.Operations, Is.EqualTo(new[] { "clip 0,0,100,80", "fill #FF808080 0,0,100,80", "fill #FFFF0000 1,2,3,4", "unclip" }));
  }

  [Test]
  public void Given_drawing_replayed_over_a_control_then_it_lasts_through_repaints_until_the_control_is_invalidated() {
    var (probe, canvas, _) = Realize();
    using (var graphics = probe.CreateGraphics())
      graphics.DrawLine(Color.Blue, 0, 0, 9, 9);

    Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith("line #FF0000FF"));
    Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith("line #FF0000FF"), "an expose repaints it again");

    probe.Invalidate();

    Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(new[] { "clip 0,0,100,80", "fill #FF808080 0,0,100,80", "unclip" }));
  }

  [Test]
  public void Given_drawing_after_the_replay_was_painted_then_it_asks_for_another_repaint() {
    var (probe, canvas, _) = Realize();
    var graphics = probe.CreateGraphics();
    graphics.FillRectangle(Color.Red, new Rectangle(1, 1, 1, 1));
    canvas.RaisePaint();
    var before = canvas.InvalidateCount;

    graphics.FillRectangle(Color.Blue, new Rectangle(2, 2, 2, 2));
    graphics.FillRectangle(Color.Blue, new Rectangle(3, 3, 3, 3));

    Assert.That(canvas.InvalidateCount, Is.EqualTo(before + 1), "one repaint for the drawing since the last one");
    Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(new[] {
      "clip 0,0,100,80", "fill #FF808080 0,0,100,80", "fill #FFFF0000 1,1,1,1", "fill #FF0000FF 2,2,2,2", "fill #FF0000FF 3,3,3,3", "unclip",
    }));
  }

  [Test]
  public void Given_a_graphics_that_is_never_disposed_then_its_drawing_still_shows() {
    var (probe, canvas, _) = Realize();

    probe.CreateGraphics().FillEllipse(Color.Green, new Rectangle(5, 5, 10, 10));

    Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith("ellipse #FF008000").Or.Some.StartsWith("fillellipse #FF008000"));
  }

  [Test]
  public void Given_drawing_after_an_invalidate_then_only_the_new_drawing_is_replayed() {
    var (probe, canvas, _) = Realize();
    var graphics = probe.CreateGraphics();
    graphics.FillRectangle(Color.Red, new Rectangle(1, 1, 1, 1));
    probe.Invalidate();

    graphics.FillRectangle(Color.Blue, new Rectangle(2, 2, 2, 2));

    Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(new[] { "clip 0,0,100,80", "fill #FF808080 0,0,100,80", "fill #FF0000FF 2,2,2,2", "unclip" }));
  }

  [Test]
  public void Given_a_clip_left_open_then_the_replay_closes_it_and_the_paint_stays_balanced() {
    var (probe, canvas, _) = Realize();
    using (var graphics = probe.CreateGraphics()) {
      graphics.PushClip(new Rectangle(0, 0, 5, 5));
      graphics.FillRectangle(Color.Red, new Rectangle(0, 0, 50, 50));
    }

    var paint = canvas.RaisePaint();

    Assert.That(paint.ClippedOperations, Has.Some.StartsWith("fill #FFFF0000 0,0,5,5").Or.Some.StartsWith("fill #FFFF0000"));
    Assert.That(paint.CurrentClip, Is.EqualTo(paint.Surface), "every clip pushed was popped");
  }

  [Test]
  public void Given_a_backend_that_draws_outside_a_paint_then_the_drawing_goes_to_the_window_at_once_and_dispose_releases_it() {
    WindowSurface? surface = null;
    IControlPeer? asked = null;
    var (probe, canvas, _) = Realize(peer => {
      asked = peer;
      return surface = new WindowSurface();
    });
    var before = canvas.InvalidateCount;

    var graphics = probe.CreateGraphics();
    graphics.FillRectangle(Color.Red, new Rectangle(1, 2, 3, 4));

    Assert.That(graphics.DrawsImmediately, Is.True);
    Assert.That(asked, Is.SameAs(probe.Peer));
    Assert.That(surface!.Recording.Operations, Is.EqualTo(new[] { "fill #FFFF0000 1,2,3,4" }));
    Assert.That(graphics.MeasureText("x", _Font), Is.EqualTo(new Size(42, 17)), "it measures on the window's surface");
    Assert.That(canvas.InvalidateCount, Is.EqualTo(before), "nothing is replayed");
    Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(new[] { "clip 0,0,100,80", "fill #FF808080 0,0,100,80", "unclip" }), "the next paint erases it");

    graphics.Dispose();

    Assert.That(surface.Disposed, Is.True);
  }

  [Test]
  public void Given_a_native_control_on_a_backend_that_cannot_draw_outside_a_paint_then_drawing_is_dropped_and_measuring_works() {
    var backend = new HeadlessBackend { TextMeasure = (text, _) => new(text.Length * 3, 11) };
    BackendRegistry.Register(backend);
    var box = new TextBox { Bounds = new(0, 0, 50, 20) };
    var form = new Form();
    form.Controls.Add(box);
    form.RealizeWindow(backend);

    using var graphics = box.CreateGraphics();
    graphics.FillRectangle(Color.Red, new Rectangle(0, 0, 5, 5));

    Assert.That(graphics.MeasureText("ab", _Font), Is.EqualTo(new Size(6, 11)));
  }

  [Test]
  public void Given_a_disposed_graphics_when_it_draws_then_it_throws() {
    var (probe, _, _) = Realize();
    var graphics = probe.CreateGraphics();
    graphics.Dispose();

    Assert.That(() => graphics.FillRectangle(Color.Red, new Rectangle(0, 0, 1, 1)), Throws.TypeOf<ObjectDisposedException>());
    Assert.DoesNotThrow(graphics.Dispose, "disposing twice is harmless");
  }

  [Test]
  public void Given_replayed_drawing_then_a_warm_repaint_allocates_nothing() {
    var (probe, canvas, _) = Realize();
    using (var graphics = probe.CreateGraphics()) {
      graphics.FillRectangle(Color.Red, new Rectangle(1, 1, 5, 5));
      graphics.DrawText("hi", _Font, Color.Black, new Rectangle(0, 0, 40, 20));
      graphics.DrawPolyline(Color.Blue, [new(0, 0), new(5, 5), new(9, 0)]);
    }

    var surface = new NullGraphics();
    canvas.RaisePaint(surface);
    var allocated = AllocationMeter.Measure(() => canvas.RaisePaint(surface), 1, warmups: 0);

    Assert.That(allocated, Is.Zero);
    Assert.That(surface.Calls, Is.GreaterThan(0));
  }

  /// <summary>A surface that only counts, so the allocation measured is the replay's own.</summary>
  private sealed partial class NullGraphics : IGraphics {
    public int Calls;

    public void FillRectangle(Color color, Rectangle bounds) => ++this.Calls;

    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => ++this.Calls;

    public void FillEllipse(Color color, Rectangle bounds) => ++this.Calls;

    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => ++this.Calls;

    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => ++this.Calls;

    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => ++this.Calls;

    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => ++this.Calls;

    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) => ++this.Calls;

    public Size MeasureText(string text, Font font) => new(text.Length, 1);

    public void DrawImage(IImage image, Rectangle bounds) => ++this.Calls;

    public void PushClip(Rectangle bounds) => ++this.Calls;

    public void PopClip() => ++this.Calls;
  }
}
