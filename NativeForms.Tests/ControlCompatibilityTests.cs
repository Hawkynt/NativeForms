using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #770: the smaller Control members WinForms code reaches for — default colours, the mnemonic test, version
/// strings, right-to-left translations, raising another control's handlers, the font height, the hover reset,
/// the default spacing and cursor of a control kind, and the child-aware invalidation.
/// </summary>
[TestFixture]
internal sealed class ControlCompatibilityTests {
  private static (Form Form, HeadlessBackend Backend) Show(params Control[] children) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    foreach (var child in children)
      form.Controls.Add(child);

    Application.Run(form, backend);
    return (form, backend);
  }

  private sealed class Probe : OwnerDrawnControl {
    public readonly List<string> Calls = [];

    protected override void OnPaint(PaintEventArgs e) => this.Calls.Add("paint");
    protected override void OnPaintBackground(PaintEventArgs e) => this.Calls.Add("background");
    protected override void OnClick(EventArgs e) {
      this.Calls.Add("click");
      base.OnClick(e);
    }
    protected override void OnGotFocus(EventArgs e) => this.Calls.Add("got");
    protected override void OnLostFocus(EventArgs e) => this.Calls.Add("lost");

    public void Relay(Control target, PaintEventArgs e) {
      this.InvokePaintBackground(target, e);
      this.InvokePaint(target, e);
      this.InvokeOnClick(target, EventArgs.Empty);
      this.InvokeGotFocus(target, EventArgs.Empty);
      this.InvokeLostFocus(target, EventArgs.Empty);
      this.InvokeOnClick(null, EventArgs.Empty);
    }

    public int Line { get => this.FontHeight; set => this.FontHeight = value; }
    public void ResetHover() => this.ResetMouseEventArgs();
    public void Notify(Rectangle area) => this.NotifyInvalidate(area);
    public ContentAlignment Content(ContentAlignment align) => this.RtlTranslateContent(align);
    public ContentAlignment Horizontal(ContentAlignment align) => this.RtlTranslateHorizontal(align);
    public LeftRightAlignment LeftRight(LeftRightAlignment align) => this.RtlTranslateLeftRight(align);
    public ContentAlignment Alignment(ContentAlignment align) => this.RtlTranslateAlignment(align);
  }

  private sealed class Spaced : OwnerDrawnControl {
    protected override Size DefaultSize => new(10, 10);
    protected override Padding DefaultMargin => new(5);
    protected override Padding DefaultPadding => new(2, 3, 4, 5);
    protected override Size DefaultMinimumSize => new(20, 15);
    protected override Size DefaultMaximumSize => new(200, 100);
    protected override Cursor DefaultCursor => Cursors.Hand;
  }

  private sealed class Fixed : Panel {
    protected override bool ScaleChildren => false;
  }

  [Test]
  public void Given_TheDefaultColours_Then_TheyAreTheThemesControlColours() {
    var theme = Application.Theme ?? Application.SystemTheme;

    Assert.Multiple(() => {
      Assert.That(Control.DefaultBackColor, Is.EqualTo(theme.ControlBackground));
      Assert.That(Control.DefaultForeColor, Is.EqualTo(theme.ControlText));
    });
  }

  [Test]
  public void Given_IsMnemonic_Then_AnAmpersandMarksTheNextLetterWithoutCase_AndADoubleOneIsLiteral() {
    Assert.Multiple(() => {
      Assert.That(Control.IsMnemonic('o', "&Open"), Is.True);
      Assert.That(Control.IsMnemonic('O', "&open"), Is.True);
      Assert.That(Control.IsMnemonic('p', "&Open"), Is.False, "only the marked letter");
      Assert.That(Control.IsMnemonic('b', "Fish && &Bread"), Is.True, "&& is a literal ampersand");
      Assert.That(Control.IsMnemonic('&', "A && B"), Is.False);
      Assert.That(Control.IsMnemonic('o', "Open"), Is.False);
      Assert.That(Control.IsMnemonic('o', null), Is.False);
      Assert.That(Control.IsMnemonic('x', "Trailing&"), Is.False);
    });
  }

  [Test]
  public void Given_TheVersionStrings_Then_TheyAreTheApplications() {
    var button = new Button();

    Assert.Multiple(() => {
      Assert.That(button.CompanyName, Is.EqualTo(Application.CompanyName));
      Assert.That(button.ProductName, Is.EqualTo(Application.ProductName));
      Assert.That(button.ProductVersion, Is.EqualTo(Application.ProductVersion));
    });
  }

  [Test]
  public void Given_CanSelect_Then_ItNeedsAFocusableVisibleEnabledControlButNoPeer() {
    var panel = new Panel();
    var button = new Button();
    panel.Controls.Add(button);

    Assert.Multiple(() => {
      Assert.That(button.CanSelect, Is.True, "no peer needed");
      Assert.That(button.CanFocus, Is.False);
      Assert.That(new Label().CanSelect, Is.False, "a label takes no focus");
    });
    panel.Enabled = false;
    Assert.That(button.CanSelect, Is.False, "a disabled parent");
    panel.Enabled = true;
    panel.Visible = false;
    Assert.That(button.CanSelect, Is.False, "a hidden parent");
  }

  [Test]
  public void Given_ResetBindingsAndResetRightToLeft_Then_TheBindingsGoAndTheDirectionIsInheritedAgain() {
    var box = new TextBox { RightToLeft = RightToLeft.Yes };
    box.DataBindings.Add("Text", new BoundCustomer { Name = "x" }, "Name");

    box.ResetBindings();
    box.ResetRightToLeft();

    Assert.Multiple(() => {
      Assert.That(box.DataBindings, Is.Empty);
      Assert.That(box.RightToLeft, Is.EqualTo(RightToLeft.Inherit));
    });
  }

  [Test]
  public void Given_TheRtlTranslations_Then_TheyMirrorOnlyWhileTheControlIsRightToLeft() {
    var panel = new Panel();
    var probe = new Probe();
    panel.Controls.Add(probe);

    Assert.Multiple(() => {
      Assert.That(probe.Content(ContentAlignment.TopLeft), Is.EqualTo(ContentAlignment.TopLeft));
      Assert.That(probe.LeftRight(LeftRightAlignment.Left), Is.EqualTo(LeftRightAlignment.Left));
    });

    panel.RightToLeft = RightToLeft.Yes;
    Assert.Multiple(() => {
      Assert.That(probe.Content(ContentAlignment.TopLeft), Is.EqualTo(ContentAlignment.TopRight), "inherited direction");
      Assert.That(probe.Content(ContentAlignment.BottomRight), Is.EqualTo(ContentAlignment.BottomLeft));
      Assert.That(probe.Content(ContentAlignment.MiddleCenter), Is.EqualTo(ContentAlignment.MiddleCenter));
      Assert.That(probe.Horizontal(ContentAlignment.MiddleLeft), Is.EqualTo(ContentAlignment.MiddleRight));
      Assert.That(probe.Alignment(ContentAlignment.MiddleRight), Is.EqualTo(ContentAlignment.MiddleLeft));
      Assert.That(probe.LeftRight(LeftRightAlignment.Left), Is.EqualTo(LeftRightAlignment.Right));
      Assert.That(probe.IsMirrored, Is.False, "mirroring needs RightToLeftLayout");
    });
  }

  [Test]
  public void Given_TheInvokeHelpers_Then_TheyRunTheOtherControlsHandlers() {
    var relay = new Probe();
    var target = new Probe();
    var painted = 0;
    var clicked = 0;
    target.Paint += (_, _) => ++painted;
    target.Click += (_, _) => ++clicked;

    relay.Relay(target, new PaintEventArgs(new RecordingGraphics(), new Rectangle(0, 0, 5, 5)));

    Assert.Multiple(() => {
      Assert.That(target.Calls, Is.EqualTo(new[] { "background", "paint", "click", "got", "lost" }));
      Assert.That(painted, Is.EqualTo(1), "InvokePaint raises Paint too");
      Assert.That(clicked, Is.EqualTo(1));
      Assert.That(relay.Calls, Is.Empty);
    });
  }

  [Test]
  public void Given_FontHeight_Then_ItIsTheMeasuredLineUntilAssigned_AndANewFontForgetsTheAssignment() {
    var probe = new Probe();
    var (_, backend) = Show(probe);
    var measured = backend.MeasureText("Ag", probe.Font).Height;

    Assert.That(probe.Line, Is.EqualTo(measured));
    probe.Line = 42;
    Assert.That(probe.Line, Is.EqualTo(42));
    probe.Font = new Font(probe.Font.Family, probe.Font.SizeInPoints + 4);
    Assert.That(probe.Line, Is.EqualTo(backend.MeasureText("Ag", probe.Font).Height));
  }

  [Test]
  public void Given_ResetMouseEventArgs_When_ThePointerStays_Then_MouseHoverFiresAgain() {
    var probe = new Probe { Bounds = new(0, 0, 80, 24) };
    var (_, backend) = Show(probe);
    var peer = (HeadlessCanvasPeer)probe.Peer!;
    var hovers = 0;
    probe.MouseHover += (_, _) => ++hovers;

    peer.RaisePointerMove(5, 5);
    var timer = backend.Timers.Last();
    timer.FireTick();
    peer.RaisePointerMove(6, 6);
    timer.FireTick();
    Assert.That(hovers, Is.EqualTo(1), "once per entry");

    probe.ResetHover();
    timer.FireTick();
    Assert.That(hovers, Is.EqualTo(2), "the reset arms the hover again");
  }

  [Test]
  public void Given_NotifyInvalidate_Then_InvalidatedIsRaisedForTheArea() {
    var probe = new Probe();
    Rectangle? seen = null;
    probe.Invalidated += (_, e) => seen = e.InvalidRect;

    probe.Notify(new Rectangle(1, 2, 3, 4));

    Assert.That(seen, Is.EqualTo(new Rectangle(1, 2, 3, 4)));
  }

  [Test]
  public void Given_AKindWithDefaultSpacingAndCursor_Then_ItStartsWithThem_AndItsCursorGoesBeforeTheParents() {
    var spaced = new Spaced();
    var panel = new Panel { Cursor = Cursors.IBeam };
    panel.Controls.Add(spaced);

    Assert.Multiple(() => {
      Assert.That(spaced.Margin, Is.EqualTo(new Padding(5)));
      Assert.That(spaced.Padding, Is.EqualTo(new Padding(2, 3, 4, 5)));
      Assert.That(spaced.MinimumSize, Is.EqualTo(new Size(20, 15)));
      Assert.That(spaced.MaximumSize, Is.EqualTo(new Size(200, 100)));
      Assert.That(spaced.Size, Is.EqualTo(new Size(20, 15)), "the default size is held to the default minimum");
      Assert.That(spaced.Cursor, Is.SameAs(Cursors.Hand), "the kind's cursor goes before the parent's");
      Assert.That(new Button().Margin, Is.EqualTo(default(Padding)), "a kind without defaults is unchanged");
    });

    spaced.Cursor = Cursors.Wait;
    Assert.That(spaced.Cursor, Is.SameAs(Cursors.Wait), "an assigned cursor goes first");
  }

  [Test]
  public void Given_InvalidateWithChildren_Then_EachChildUnderTheAreaIsInvalidatedInItsOwnCoordinates() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100) };
    var inside = new Probe { Bounds = new(10, 10, 20, 20) };
    var outside = new Probe { Bounds = new(80, 80, 10, 10) };
    panel.Controls.Add(inside);
    panel.Controls.Add(outside);
    Rectangle? insideArea = null, outsideArea = null;
    inside.Invalidated += (_, e) => insideArea = e.InvalidRect;
    outside.Invalidated += (_, e) => outsideArea = e.InvalidRect;

    panel.Invalidate(new Rectangle(0, 0, 25, 25), invalidateChildren: false);
    Assert.That(insideArea, Is.Null);

    panel.Invalidate(new Rectangle(0, 0, 25, 25), invalidateChildren: true);
    Assert.Multiple(() => {
      Assert.That(insideArea, Is.EqualTo(new Rectangle(0, 0, 15, 15)));
      Assert.That(outsideArea, Is.Null);
    });
  }

  [Test]
  public void Given_ScaleWithTwoFactors_AndAContainerThatScalesNoChildren_Then_OnlyItIsScaled() {
    var holder = new Fixed { Bounds = new(0, 0, 100, 50) };
    var child = new Button { Bounds = new(10, 10, 20, 10) };
    holder.Controls.Add(child);

    holder.Scale(2f, 3f);

    Assert.Multiple(() => {
      Assert.That(holder.Bounds, Is.EqualTo(new Rectangle(0, 0, 200, 150)));
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(10, 10, 20, 10)));
    });
  }
}
