using System.Drawing;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Application.RenderingMode"/>: Lite mode paints without gradients, shadows and animations,
/// keeps smaller caches, tells the backend to drop decorative anti-aliasing, and can be chosen
/// automatically for remote sessions and reduced-motion desktops.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed partial class LiteModeTests {
  [TearDown]
  public void Reset() {
    Application.RenderingMode = RenderingMode.Full;
    Application.AutoRenderingMode = false;
    Application.LiteModeTriggers = LiteModeTriggers.RemoteSession | LiteModeTriggers.ReducedMotion;
    FrameClock.Reset();
  }

  /// <summary>An application's own control: a gradient band and a drop shadow.</summary>
  private sealed class Decorated : OwnerDrawnControl {
    protected override void OnPaint(PaintEventArgs e) {
      e.Graphics.DrawShadow(new Rectangle(10, 10, 40, 20), 4, new Point(2, 2), 4, Color.FromArgb(80, 0, 0, 0));
      e.Graphics.FillGradient(Color.FromArgb(255, 0, 0, 0), Color.FromArgb(255, 200, 100, 50), new Rectangle(0, 0, 60, 30), GradientDirection.Vertical);
    }
  }

  /// <summary>Counts the decorative calls that reach the surface and records the rest.</summary>
  private sealed partial class Counting(RecordingGraphics inner) : IGraphics {
    public int Gradients;
    public int Shadows;
    public RecordingGraphics Inner { get; } = inner;

    public void FillRectangle(Color color, Rectangle bounds) => this.Inner.FillRectangle(color, bounds);
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => this.Inner.DrawRectangle(color, bounds, thickness);
    public void FillEllipse(Color color, Rectangle bounds) => this.Inner.FillEllipse(color, bounds);
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => this.Inner.DrawEllipse(color, bounds, thickness);
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => this.Inner.FillRoundedRectangle(color, bounds, radius);
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => this.Inner.DrawRoundedRectangle(color, bounds, radius, thickness);
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.Inner.DrawLine(color, x1, y1, x2, y2, thickness);
    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) => this.Inner.DrawText(text, font, color, bounds, alignment);
    public Size MeasureText(string text, Font font) => this.Inner.MeasureText(text, font);
    public void DrawImage(IImage image, Rectangle bounds) => this.Inner.DrawImage(image, bounds);
    public void PushClip(Rectangle bounds) => this.Inner.PushClip(bounds);
    public void PopClip() => this.Inner.PopClip();

    public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0) {
      ++this.Gradients;
      ((IGraphics)this.Inner).FillGradient(start, end, bounds, direction, radius);
    }

    public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color) {
      ++this.Shadows;
      ((IGraphics)this.Inner).DrawShadow(shape, radius, offset, blur, color);
    }
  }

  private static (T Control, HeadlessBackend Backend, HeadlessCanvasPeer Canvas) Realize<T>(T control, HeadlessBackend? backend = null) where T : Control {
    backend ??= new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 400) };
    form.Controls.Add(control);
    Application.Run(form, backend);
    return (control, backend, backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == control.Bounds));
  }

  [Test]
  public void In_lite_mode_a_gradient_is_one_flat_fill_and_a_shadow_is_not_drawn() {
    var (_, _, canvas) = Realize(new Decorated { Bounds = new(0, 0, 100, 50) });
    var full = new Counting(new RecordingGraphics());
    canvas.RaisePaint(full);

    Application.RenderingMode = RenderingMode.Lite;
    var lite = new Counting(new RecordingGraphics());
    canvas.RaisePaint(lite);

    Assert.Multiple(() => {
      Assert.That((full.Gradients, full.Shadows), Is.EqualTo((1, 1)), "full mode passes both through");
      Assert.That((lite.Gradients, lite.Shadows), Is.EqualTo((0, 0)), "lite mode issues neither");
      Assert.That(lite.Inner.Operations.Where(o => !o.StartsWith("clip ") && o != "unclip"),
          Is.EqualTo(new[] { "fill #FF643219 0,0,60,30" }), "one fill in the blend of the two colours");
    });
  }

  [Test]
  public void A_lite_ribbon_paint_issues_no_gradient_or_shadow_calls() {
    Application.RenderingMode = RenderingMode.Lite;
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 140) };
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Clipboard");
    group.Items.Add(new RibbonButton("Paste"));
    group.Items.Add(new RibbonToggleButton("Bold", RibbonItemSize.Small));
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    var (_, _, canvas) = Realize(ribbon);
    var g = new Counting(new RecordingGraphics());

    canvas.RaisePaint(g);

    Assert.Multiple(() => {
      Assert.That((g.Gradients, g.Shadows), Is.EqualTo((0, 0)));
      Assert.That(g.Inner.DrewText("Paste"), "the ribbon still paints its content");
    });
  }

  [Test]
  public void In_lite_mode_no_animation_clock_runs_and_an_animated_image_holds_its_first_frame() {
    var frames = new[] { new ImageFrame(new int[16 * 16], 50), new ImageFrame(Enumerable.Repeat(-1, 16 * 16).ToArray(), 50) };
    var image = new AnimatedImage(new DecodedImage(16, 16, frames, 0));
    Application.RenderingMode = RenderingMode.Lite;

    var (box, _, canvas) = Realize(new PictureBox { Bounds = new(0, 0, 16, 16), Image = image });
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(AnimationClock.Instance.IsTicking, Is.False, "the clock is held");
      Assert.That(FrameClock.IsRunning, Is.False);
      Assert.That(image.CurrentFrameIndex(Environment.TickCount64 + 75), Is.Zero, "the first frame stands for the image");
    });

    Application.RenderingMode = RenderingMode.Full;

    Assert.That(AnimationClock.Instance.IsTicking, "back in full mode the image animates again");
    box.Image = null;
  }

  [Test]
  public void A_held_animation_clock_paints_the_first_frame_in_full_mode_too() {
    var frames = new[] { new ImageFrame(new int[16 * 16], 50), new ImageFrame(Enumerable.Repeat(-1, 16 * 16).ToArray(), 50) };
    var image = new AnimatedImage(new DecodedImage(16, 16, frames, 0));
    AnimationClock.Instance.Suspended = true;
    try {
      Assert.That(image.CurrentFrameIndex(Environment.TickCount64 + 75), Is.Zero, "a picture taken while the clock is held never catches a frame");
    } finally {
      AnimationClock.Instance.Suspended = false;
    }

    Assert.That(image.CurrentFrameIndex(image.StartTick + 75), Is.EqualTo(1), "released, the image moves on");
  }

  [Test]
  public void In_lite_mode_a_tooltip_appears_at_once_without_the_frame_clock() {
    Application.RenderingMode = RenderingMode.Lite;
    var backend = new HeadlessBackend { ClientAreaAnimation = true };
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    Realize(panel, backend);
    using var tip = new ToolTip { UseFading = true };
    tip.SetToolTip(panel, "hint");
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == panel.Bounds);

    canvas.RaiseMouseMove(20, 30);
    backend.Timers[0].FireTick();

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().IsShown);
      Assert.That(FrameClock.IsRunning, Is.False, "no fade");
    });
  }

  [Test]
  public void In_lite_mode_an_overlay_pane_opens_without_sliding() {
    Application.RenderingMode = RenderingMode.Lite;
    var nav = new NavigationView { Bounds = new(0, 0, 200, 400), PaneDisplayMode = NavigationViewPaneDisplayMode.CompactOverlay };
    nav.AddItem("Home");
    var (_, backend, _) = Realize(nav, new HeadlessBackend { ClientAreaAnimation = true });

    nav.IsPaneOpen = true;

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().IsShown);
      Assert.That(nav.OverlayWidth, Is.EqualTo(nav.OpenPaneLength), "fully open at once");
      Assert.That(FrameClock.IsRunning, Is.False, "no slide");
    });

    nav.IsPaneOpen = false;
  }

  [Test]
  public void Lite_mode_keeps_a_smaller_tint_cache() {
    Application.RenderingMode = RenderingMode.Lite;
    var backend = new HeadlessBackend();
    var list = new ImageList(16);
    for (var i = 0; i < 20; ++i) {
      var index = list.Add(Enumerable.Repeat(unchecked((int)0xFF000000), 16 * 16).ToArray());
      list.SetTemplate(index, true);
    }

    for (var i = 0; i < 20; ++i)
      list.GetImage(i, backend, new Size(16, 16), DefaultTheme.Instance, ImageDrawState.Normal);

    Assert.That(list.TintCacheCount, Is.EqualTo(ImageList.LiteTintCacheCapacity));
  }

  [Test]
  public void Switching_modes_announces_it_once_repaints_and_tells_the_backend() {
    var (_, backend, canvas) = Realize(new Decorated { Bounds = new(0, 0, 100, 50) });
    var announced = 0;
    Application.RenderingModeChanged += Count;
    void Count(object? s, EventArgs e) => ++announced;
    var before = canvas.InvalidateCount;

    Application.RenderingMode = RenderingMode.Lite;
    Application.RenderingMode = RenderingMode.Lite;
    Application.RenderingModeChanged -= Count;

    Assert.Multiple(() => {
      Assert.That(announced, Is.EqualTo(1));
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(before), "every owner-drawn control repaints");
      // The headless loop has returned, so only the start of the loop reached this backend; a running
      // loop's backend hears every switch (Application.Current).
      Assert.That(backend.LiteRenderingCalls, Is.EqualTo(new[] { false }), "the backend heard the mode the loop started in");
    });
  }

  [Test]
  public void The_backend_hears_lite_mode_when_the_loop_starts_in_it() {
    Application.RenderingMode = RenderingMode.Lite;

    var (_, backend, _) = Realize(new Decorated { Bounds = new(0, 0, 100, 50) });

    Assert.That(backend.LiteRenderingCalls, Is.EqualTo(new[] { true }));
  }

  [TestCase(true, null, LiteModeTriggers.RemoteSession, RenderingMode.Lite)]
  [TestCase(false, null, LiteModeTriggers.RemoteSession, RenderingMode.Full)]
  [TestCase(null, false, LiteModeTriggers.ReducedMotion, RenderingMode.Lite)]
  [TestCase(null, false, LiteModeTriggers.RemoteSession, RenderingMode.Full)]
  [TestCase(true, false, LiteModeTriggers.None, RenderingMode.Full)]
  public void Automatic_mode_chooses_lite_for_its_triggers(bool? remote, bool? animation, LiteModeTriggers triggers, RenderingMode expected) {
    Application.AutoRenderingMode = true;
    Application.LiteModeTriggers = triggers;

    var (_, backend, _) = Realize(new Decorated { Bounds = new(0, 0, 100, 50) }, new HeadlessBackend { IsRemoteSession = remote, ClientAreaAnimation = animation });

    Assert.Multiple(() => {
      Assert.That(Application.RenderingMode, Is.EqualTo(expected));
      Assert.That(backend.LiteRenderingCalls, Is.EqualTo(new[] { expected == RenderingMode.Lite }));
    });
  }

  [Test]
  public void Assigning_a_mode_turns_automatic_mode_off() {
    Application.AutoRenderingMode = true;

    Application.RenderingMode = RenderingMode.Lite;

    Assert.That(Application.AutoRenderingMode, Is.False);
  }

  [Test]
  public void A_lite_repaint_allocates_nothing() {
    var (_, _, canvas) = Realize(new Decorated { Bounds = new(0, 0, 100, 50) });
    Application.RenderingMode = RenderingMode.Lite;
    var graphics = new NullGraphics();
    for (var i = 0; i < 3; ++i)
      canvas.RaisePaint(graphics);

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 100; ++i)
      canvas.RaisePaint(graphics);

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }

  [TestCase("SSH_CONNECTION=10.0.0.2 51234 10.0.0.1 22", true)]
  [TestCase("SSH_CLIENT=10.0.0.2 51234 22", true)]
  [TestCase("DISPLAY=:0", false)]
  [TestCase("DISPLAY=unix:0", false)]
  [TestCase("DISPLAY=/tmp/launch-abc/org.xquartz:0", false)]
  [TestCase("DISPLAY=build-host:10.0", true)]
  [TestCase("DISPLAY=build-host:10.0;WAYLAND_DISPLAY=wayland-0", false)]
  [TestCase("", false)]
  public void The_gtk_backend_detects_a_remote_session_from_the_environment(string variables, bool remote) {
    var environment = variables.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(v => v.Split('=', 2))
        .ToDictionary(p => p[0], p => p[1]);

    Assert.That(GtkBackend.DetectRemoteSession(name => environment.GetValueOrDefault(name)), Is.EqualTo(remote));
  }
}
