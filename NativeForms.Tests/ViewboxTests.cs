using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Viewbox"/> lays its child out at the size the child wants and scales it to fit its own
/// bounds according to <see cref="Stretch"/> and <see cref="StretchDirection"/>, centred, with
/// inversely mapped pointer input and scaled peer bounds/font for native-only children (#1189).
/// </summary>
[TestFixture]
internal sealed class ViewboxTests {
  private sealed class MarkerBox : OwnerDrawnControl {
    public Color FillColor { get; set; } = Color.FromArgb(255, 220, 40, 40);
    public List<Point> DownPoints { get; } = [];
    public List<Point> UpPoints { get; } = [];
    public List<Point> MovePoints { get; } = [];
    public int LeaveCount { get; private set; }
    public List<(Point Location, int Delta)> WheelEvents { get; } = [];

    protected override void OnPaint(PaintEventArgs e)
        => e.Graphics.FillRectangle(this.FillColor, new(0, 0, this.Width, this.Height));

    protected override void OnMouseDown(MouseEventArgs e) => this.DownPoints.Add(e.Location);
    protected override void OnMouseUp(MouseEventArgs e) => this.UpPoints.Add(e.Location);
    protected override void OnMouseMove(MouseEventArgs e) => this.MovePoints.Add(e.Location);
    protected override void OnMouseLeave(EventArgs e) => ++this.LeaveCount;
    protected override void OnMouseWheel(MouseEventArgs e) => this.WheelEvents.Add((e.Location, e.Delta));
  }

  private static HeadlessCanvasPeer Realize(Viewbox box, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form { ClientSize = new(Math.Max(400, box.Right), Math.Max(400, box.Bottom)) };
    form.Controls.Add(box);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  [Test]
  public void Given_A100x50ChildInA300x300Viewbox_When_PaintedWithDefaults_Then_Drawn300x150CentredAndChildKeepsSize() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300) };
    var child = new MarkerBox { Size = new(100, 50) };
    box.Controls.Add(child);
    var canvas = Realize(box, out var backend);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(box.Stretch, Is.EqualTo(Stretch.Uniform));
      Assert.That(box.StretchDirection, Is.EqualTo(StretchDirection.Both));
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(0, 0, 100, 50)), "child keeps its natural unscaled size");
      Assert.That(child.Visible, Is.True, "peer suppression must not make Visible report false");
      Assert.That(backend.Created.OfType<HeadlessCanvasPeer>().Count(), Is.EqualTo(1), "painted child creates no OS canvas peer");
      Assert.That(g.Operations, Does.Contain("fill #FFDC2828 0,75,300,150"));
    });
  }

  [Test]
  public void Given_A100x50ButtonInA300x300Viewbox_When_ClickedInsideAndOutsideScaledRegion_Then_ClickReachesMappedPointOnlyInside() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300) };
    var button = new Button { Text = "Go", Size = new(100, 50) };
    var clicks = 0;
    var downLocations = new List<Point>();
    button.Click += (_, _) => ++clicks;
    button.MouseDown += (_, e) => downLocations.Add(e.Location);
    box.Controls.Add(button);
    var canvas = Realize(box, out var backend);

    // Click in the top letterbox band (y = 20 < 75): must not hit the button.
    canvas.RaiseMouseDown(150, 20);
    canvas.RaiseMouseUp(150, 20);
    Assert.That(clicks, Is.EqualTo(0));
    Assert.That(downLocations, Is.Empty);

    // Click at (90, 135) -> scaled content point ((90 - 0) / 3, (135 - 75) / 3) = (30, 20).
    canvas.RaiseMouseDown(90, 135);
    canvas.RaiseMouseUp(90, 135);

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessButtonPeer>(), Is.Empty, "promotable button paints scaled owner-drawn by default");
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(downLocations, Is.EqualTo(new[] { new Point(30, 20) }));
    });
  }

  [Test]
  public void Given_NestedPanelWithButtonInViewbox_When_ClickedAndHovered_Then_InputReachesChildInLocalCoordinates() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300) };
    var panel = new Panel { Size = new(100, 50) };
    var target = new MarkerBox { Bounds = new(20, 10, 40, 20) };
    panel.Controls.Add(target);
    box.Controls.Add(panel);
    var canvas = Realize(box, out _);

    // Target occupies content [20..60, 10..30], which maps to view [60..180, 105..165].
    canvas.RaiseMouseMove(90, 120); // content (30, 15) -> target local (10, 5)
    canvas.RaiseMouseDown(90, 120);
    canvas.RaiseMouseUp(90, 120);
    canvas.RaiseMouseWheel(120, 90, 120);
    canvas.RaiseMouseLeave();

    Assert.Multiple(() => {
      Assert.That(target.MovePoints, Is.EqualTo(new[] { new Point(10, 5) }));
      Assert.That(target.DownPoints, Is.EqualTo(new[] { new Point(10, 5) }));
      Assert.That(target.UpPoints, Is.EqualTo(new[] { new Point(10, 5) }));
      Assert.That(target.WheelEvents, Is.EqualTo(new[] { (new Point(10, 5), 120) }));
      Assert.That(target.LeaveCount, Is.EqualTo(1));
    });
  }

  [TestCase(Stretch.Fill, "fill #FFDC2828 0,0,300,300")]
  [TestCase(Stretch.UniformToFill, "fill #FFDC2828 -150,0,600,300")]
  [TestCase(Stretch.None, "fill #FFDC2828 100,125,100,50")]
  [TestCase(Stretch.Uniform, "fill #FFDC2828 0,75,300,150")]
  public void Given_A100x50ChildInA300x300Viewbox_When_StretchChanges_Then_DrawnBoundsMatchMode(Stretch stretch, string expectedFill) {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300), Stretch = stretch };
    var child = new MarkerBox { Size = new(100, 50) };
    box.Controls.Add(child);
    var canvas = Realize(box, out _);

    var g = canvas.RaisePaint();

    Assert.That(g.Operations, Does.Contain(expectedFill));
    if (stretch == Stretch.UniformToFill)
      Assert.That(g.ClippedOperations, Does.Contain(expectedFill), "overflowing UniformToFill still renders inside clip");
  }

  [Test]
  public void Given_StretchDirectionDownOnlyAndUpOnly_When_ContainerIsLargerOrSmaller_Then_ScaleIsClamped() {
    var downOnly = new Viewbox { Bounds = new(0, 0, 300, 300), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
    downOnly.Controls.Add(new MarkerBox { Size = new(100, 50) });
    var downCanvas = Realize(downOnly, out _);
    var downGraphics = downCanvas.RaisePaint();

    var upOnly = new Viewbox { Bounds = new(0, 0, 50, 50), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.UpOnly };
    upOnly.Controls.Add(new MarkerBox { Size = new(100, 50) });
    var upCanvas = Realize(upOnly, out _);
    var upGraphics = upCanvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(downGraphics.Operations, Does.Contain("fill #FFDC2828 100,125,100,50"), "DownOnly never enlarges above 1x");
      Assert.That(upGraphics.Operations, Does.Contain("fill #FFDC2828 -25,0,100,50"), "UpOnly never shrinks below 1x");
    });
  }

  [Test]
  public void Given_NativeOnlyTextBoxInA300x300Viewbox_When_Realized_Then_PeerBoundsAndFontAreScaled() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300), Stretch = Stretch.Uniform };
    var textBox = new TextBox { Size = new(100, 25), Font = new("Segoe UI", 10f) };
    box.Controls.Add(textBox);
    Realize(box, out var backend);

    var peer = backend.Created.OfType<HeadlessTextBoxPeer>().Single();

    Assert.Multiple(() => {
      Assert.That(textBox.Size, Is.EqualTo(new Size(100, 25)), "logical size stays unscaled");
      Assert.That(peer.Bounds, Is.EqualTo(new Rectangle(0, 112, 300, 75)), "native peer sits at scaled centred rectangle");
      Assert.That(peer.Font?.SizeInPoints, Is.EqualTo(30f).Within(0.01f), "native peer receives scaled font");
    });
  }

  [Test]
  public void Given_ExplicitUseNativeWidgetTrueButtonInViewbox_When_Realized_Then_NativePeerIsScaled() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300), Stretch = Stretch.Uniform };
    var button = new Button { Size = new(100, 50), Font = new("Segoe UI", 10f), UseNativeWidget = true };
    box.Controls.Add(button);
    Realize(box, out var backend);

    var peer = backend.Created.OfType<HeadlessButtonPeer>().Single();

    Assert.Multiple(() => {
      Assert.That(peer.Bounds, Is.EqualTo(new Rectangle(0, 75, 300, 150)));
      Assert.That(peer.Font?.SizeInPoints, Is.EqualTo(30f).Within(0.01f));
    });
  }

  [Test]
  public void Given_ScaledChildInViewbox_When_ChildInvalidatesOrResizes_Then_ViewboxRepaintsAndRecomputesTransform() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300) };
    var child = new MarkerBox { Size = new(100, 50) };
    box.Controls.Add(child);
    var canvas = Realize(box, out _);
    var beforeInvalidations = canvas.InvalidateCount;

    child.Invalidate();
    Assert.That(canvas.InvalidateCount, Is.GreaterThan(beforeInvalidations), "child invalidation must repaint Viewbox");

    child.Size = new(100, 100);
    var g = canvas.RaisePaint();
    Assert.That(g.Operations, Does.Contain("fill #FFDC2828 0,0,300,300"), "resizing child updates scale transform");
  }

  [Test]
  public void Given_AutoSizedViewbox_When_Measured_Then_PreferredSizeMatchesContentPlusPadding() {
    var box = new Viewbox { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new(10, 5, 10, 5) };
    box.Controls.Add(new MarkerBox { Size = new(100, 50) });

    Assert.Multiple(() => {
      Assert.That(box.GetPreferredSize(Size.Empty), Is.EqualTo(new Size(120, 60)));
      Assert.That(box.GetPreferredSize(new(220, 0)), Is.EqualTo(new Size(220, 110)));
    });
  }

  [Test]
  public void Given_ScaledButtonInViewbox_When_Painted_Then_TextUsesScaleMatrix() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300) };
    var button = new Button { Text = "Go", Size = new(100, 50) };
    box.Controls.Add(button);
    var canvas = Realize(box, out _);

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Any(static op => op.StartsWith("text \"Go\"", StringComparison.Ordinal) && op.Contains("3,0,0,3,0,75", StringComparison.Ordinal)), Is.True,
        "text inside Viewbox must forward the 3x scale + (0, 75) translation matrix");
  }

  [Test]
  public void Given_ViewboxWithPadding_When_PaintedAndClicked_Then_TransformRespectsDisplayRectangle() {
    var box = new Viewbox { Bounds = new(0, 0, 220, 220), Padding = new(10) };
    var child = new MarkerBox { Size = new(100, 50) };
    box.Controls.Add(child);
    var canvas = Realize(box, out _);

    // DisplayRectangle is (10, 10, 200, 200) -> 2x scale -> 200x100 centred at (10, 60).
    var g = canvas.RaisePaint();
    canvas.RaiseMouseDown(50, 100); // content ((50 - 10) / 2, (100 - 60) / 2) = (20, 20)
    canvas.RaiseMouseUp(50, 100);

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("fill #FFDC2828 10,60,200,100"));
      Assert.That(child.DownPoints, Is.EqualTo(new[] { new Point(20, 20) }));
    });
  }

  [Test]
  public void Given_NestedTextBoxInsidePanelInViewbox_When_RealizedAndResized_Then_NativePeerTracksComposedBoundsAndFont() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300), Stretch = Stretch.Uniform };
    var panel = new Panel { Size = new(100, 50) };
    var textBox = new TextBox { Bounds = new(10, 10, 40, 20), Font = new("Segoe UI", 10f) };
    panel.Controls.Add(textBox);
    box.Controls.Add(panel);
    Realize(box, out var backend);

    var peer = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    Assert.Multiple(() => {
      // 3x scale, offset (0, 75): (10, 10, 40, 20) -> (30, 105, 120, 60)
      Assert.That(peer.Bounds, Is.EqualTo(new Rectangle(30, 105, 120, 60)));
      Assert.That(peer.Font?.SizeInPoints, Is.EqualTo(30f).Within(0.01f));
    });

    box.Size = new(200, 200); // 2x scale, offset (0, 50): (20, 70, 80, 40)
    Assert.Multiple(() => {
      Assert.That(peer.Bounds, Is.EqualTo(new Rectangle(20, 70, 80, 40)));
      Assert.That(peer.Font?.SizeInPoints, Is.EqualTo(20f).Within(0.01f));
    });
  }

  [Test]
  public void Given_NestedViewboxInsideViewbox_When_Painted_Then_TransformsComposeWithoutOverflow() {
    var outer = new Viewbox { Bounds = new(0, 0, 400, 400) };
    var inner = new Viewbox { Size = new(100, 100) };
    var child = new MarkerBox { Size = new(50, 25) };
    inner.Controls.Add(child);
    outer.Controls.Add(inner);
    var canvas = Realize(outer, out _);

    // inner scales 50x25 -> 100x50 at (0, 25); outer scales 100x100 -> 400x400 at (0, 0) => (0, 100, 400, 200).
    var g = canvas.RaisePaint();
    Assert.That(g.Operations, Does.Contain("fill #FFDC2828 0,100,400,200"));
  }

  [Test]
  public void Given_ChildAddedAfterRealization_When_Painted_Then_ScaledImmediately() {
    var box = new Viewbox { Bounds = new(0, 0, 300, 300) };
    var canvas = Realize(box, out var backend);

    var child = new MarkerBox { Size = new(100, 50) };
    box.Controls.Add(child);
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessCanvasPeer>().Count(), Is.EqualTo(1));
      Assert.That(g.Operations, Does.Contain("fill #FFDC2828 0,75,300,150"));
    });
  }
}
