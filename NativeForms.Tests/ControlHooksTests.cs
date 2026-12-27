using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #770: the overridable hooks WinForms code overrides — the parent-changed notifications, the client-size
/// pair, the directed select, the mnemonic hook, the two-argument scaling pair, the DPI constants, the
/// bounds adoption and <c>CreateControl</c>.
/// </summary>
[TestFixture]
internal sealed class ControlHooksTests {
  private static (Form Form, HeadlessBackend Backend) Show(params Control[] children) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    foreach (var child in children)
      form.Controls.Add(child);

    Application.Run(form, backend);
    return (form, backend);
  }

  private sealed class Hooked : OwnerDrawnControl {
    public readonly List<string> Calls = [];
    public bool SwallowFont;
    public char Mnemonic;
    public bool KeepWidth;

    protected override bool Focusable => true;

    protected override void OnParentBackColorChanged(EventArgs e) {
      this.Calls.Add("back");
      base.OnParentBackColorChanged(e);
    }

    protected override void OnParentForeColorChanged(EventArgs e) {
      this.Calls.Add("fore");
      base.OnParentForeColorChanged(e);
    }

    protected override void OnParentFontChanged(EventArgs e) {
      this.Calls.Add("font");
      if (!this.SwallowFont)
        base.OnParentFontChanged(e);
    }

    protected override void OnParentEnabledChanged(EventArgs e) {
      this.Calls.Add("enabled");
      base.OnParentEnabledChanged(e);
    }

    protected override void OnParentCursorChanged(EventArgs e) {
      this.Calls.Add("cursor");
      base.OnParentCursorChanged(e);
    }

    protected override void OnParentVisibleChanged(EventArgs e) {
      this.Calls.Add("visible");
      base.OnParentVisibleChanged(e);
    }

    protected override void OnParentRightToLeftChanged(EventArgs e) {
      this.Calls.Add("rtl");
      base.OnParentRightToLeftChanged(e);
    }

    protected override void OnParentBackgroundImageChanged(EventArgs e) {
      this.Calls.Add("image");
      base.OnParentBackgroundImageChanged(e);
    }

    protected override void OnParentBindingContextChanged(EventArgs e) {
      this.Calls.Add("binding");
      base.OnParentBindingContextChanged(e);
    }

    protected override void OnParentDataContextChanged(EventArgs e) {
      this.Calls.Add("data");
      base.OnParentDataContextChanged(e);
    }

    protected override void SetClientSizeCore(int x, int y) {
      this.Calls.Add($"client {x}x{y}");
      base.SetClientSizeCore(x, y);
    }

    protected override Size SizeFromClientSize(Size clientSize) => clientSize + new Size(6, 4);

    protected override void Select(bool directed, bool forward) {
      this.Calls.Add($"select {directed} {forward}");
      base.Select(directed, forward);
    }

    protected internal override bool ProcessMnemonic(char charCode) {
      if (charCode != this.Mnemonic)
        return false;

      this.Calls.Add($"mnemonic {charCode}");
      return true;
    }

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) {
      this.Calls.Add($"scale {factor.Width} {specified}");
      base.ScaleControl(factor, specified);
    }

    protected override Rectangle GetScaledBounds(Rectangle bounds, SizeF factor, BoundsSpecified specified)
        => base.GetScaledBounds(bounds, factor, this.KeepWidth ? specified & ~BoundsSpecified.Width : specified);

    protected override void RescaleConstantsForDpi(int deviceDpiOld, int deviceDpiNew)
        => this.Calls.Add($"dpi {deviceDpiOld}->{deviceDpiNew}");

    public void Adopt(int x, int y, int width, int height) => this.UpdateBounds(x, y, width, height);
    public void Adopt(int x, int y, int width, int height, int clientWidth, int clientHeight)
        => this.UpdateBounds(x, y, width, height, clientWidth, clientHeight);
    public void Reread() => this.UpdateBounds();
    public Rectangle Scaled(Rectangle bounds, SizeF factor, BoundsSpecified specified) => this.GetScaledBounds(bounds, factor, specified);
  }

  [Test]
  public void Given_AChild_When_TheParentsAmbientPropertiesChange_Then_EachParentHookRuns() {
    var panel = new Panel();
    var child = new Hooked();
    panel.Controls.Add(child);
    Show(panel);
    child.Calls.Clear();

    panel.BackColor = Color.Red;
    panel.ForeColor = Color.Blue;
    panel.Font = new("Sans", 14);
    panel.Cursor = Cursors.Hand;
    panel.Enabled = false;
    panel.RightToLeft = RightToLeft.Yes;
    panel.BackgroundImage = new HeadlessImage(4, 4);
    panel.DataContext = new object();
    panel.BindingContext = new();

    Assert.That(child.Calls, Is.EqualTo(new[] { "back", "fore", "font", "cursor", "enabled", "rtl", "image", "data", "binding" }));
  }

  [Test]
  public void Given_AChildThatHasItsOwnColour_When_TheParentsChanges_Then_TheHookRunsButNoChangedEvent() {
    var panel = new Panel();
    var child = new Hooked { BackColor = Color.Green };
    panel.Controls.Add(child);
    var raised = 0;
    child.BackColorChanged += (_, _) => ++raised;

    panel.BackColor = Color.Red;

    Assert.Multiple(() => {
      Assert.That(child.Calls, Is.EqualTo(new[] { "back" }));
      Assert.That(raised, Is.Zero);
    });
  }

  [Test]
  public void Given_AnOverrideThatSkipsTheBase_When_TheParentsFontChanges_Then_NoFontChangedIsRaised() {
    var panel = new Panel();
    var child = new Hooked { SwallowFont = true };
    var grandchild = new Hooked();
    child.Controls.Add(grandchild);
    panel.Controls.Add(child);
    var raised = 0;
    child.FontChanged += (_, _) => ++raised;

    panel.Font = new("Sans", 14);

    Assert.Multiple(() => {
      Assert.That(raised, Is.Zero);
      Assert.That(grandchild.Calls, Is.Empty, "the swallowed notification does not reach further down");
    });
  }

  [Test]
  public void Given_AParentWithABackgroundImage_When_ItChanges_Then_TheChildRaisesBackgroundImageChanged() {
    var panel = new Panel();
    var child = new Button();
    panel.Controls.Add(child);
    var raised = 0;
    child.BackgroundImageChanged += (_, _) => ++raised;

    panel.BackgroundImage = new HeadlessImage(4, 4);

    Assert.That(raised, Is.EqualTo(1));
  }

  [Test]
  public void Given_AHiddenParent_When_ItIsShown_Then_TheChildsVisibleHookRuns() {
    var panel = new Panel { Visible = false };
    var child = new Hooked();
    panel.Controls.Add(child);

    panel.Visible = true;

    Assert.That(child.Calls, Is.EqualTo(new[] { "visible" }));
  }

  [Test]
  public void Given_ClientSize_When_Assigned_Then_SetClientSizeCoreAndSizeFromClientSizeDecideTheSize() {
    var control = new Hooked();

    control.ClientSize = new(100, 50);

    Assert.Multiple(() => {
      Assert.That(control.Calls, Is.EqualTo(new[] { "client 100x50" }));
      Assert.That(control.Size, Is.EqualTo(new Size(106, 54)));
    });
  }

  [Test]
  public void Given_APlainControl_When_ClientSizeIsAssigned_Then_TheSizeAddsWhatSurroundsTheClientArea() {
    var group = new GroupBox { Size = new(200, 100) };
    var around = group.Size - group.ClientSize;

    group.ClientSize = new(150, 80);

    Assert.That(group.Size, Is.EqualTo(new Size(150, 80) + around));
  }

  [Test]
  public void Given_Select_When_CalledDirectlyOrByTheTabWalk_Then_TheDirectedOverloadTellsThemApart() {
    var first = new Hooked { TabIndex = 0 };
    var second = new Hooked { TabIndex = 1 };
    var (form, _) = Show(first, second);
    first.Calls.Clear();
    second.Calls.Clear();

    first.Select();
    form.SelectNextControl(first, forward: true, tabStopOnly: false, nested: true, wrap: true);
    form.SelectNextControl(second, forward: false, tabStopOnly: false, nested: true, wrap: true);

    Assert.Multiple(() => {
      Assert.That(first.Calls, Is.EqualTo(new[] { "select False False", "select True False" }));
      Assert.That(second.Calls, Is.EqualTo(new[] { "select True True" }));
      Assert.That(first.Focused, Is.True);
    });
  }

  [Test]
  public void Given_AControlThatHandlesAMnemonic_When_AltAndItsLetterArePressed_Then_ItHandlesItBeforeAButton() {
    var source = new TextBox { TabIndex = 0 };
    var hooked = new Hooked { Mnemonic = 'K', TabIndex = 1 };
    var button = new Button { Text = "&Keep", TabIndex = 2 };
    var clicks = 0;
    button.Click += (_, _) => ++clicks;
    Show(source, hooked, button);

    var handled = source.FindForm()!.ProcessMnemonic(Keys.K);

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(hooked.Calls, Is.EqualTo(new[] { "mnemonic K" }));
      Assert.That(clicks, Is.Zero);
    });
  }

  [Test]
  public void Given_AControlThatDoesNotHandleTheMnemonic_When_Pressed_Then_TheButtonStillClicks() {
    var hooked = new Hooked { Mnemonic = 'Q', TabIndex = 0 };
    var button = new Button { Text = "&Keep", TabIndex = 1 };
    var clicks = 0;
    button.Click += (_, _) => ++clicks;
    var (form, _) = Show(hooked, button);

    form.ProcessMnemonic(Keys.K);

    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void Given_Scale_When_Applied_Then_TheTwoArgumentScaleControlRunsWithAllBounds() {
    var control = new Hooked { Bounds = new(10, 20, 30, 40) };

    control.Scale(new SizeF(2, 2));

    Assert.Multiple(() => {
      Assert.That(control.Calls, Is.EqualTo(new[] { "scale 2 All" }));
      Assert.That(control.Bounds, Is.EqualTo(new Rectangle(20, 40, 60, 80)));
    });
  }

  [Test]
  public void Given_GetScaledBounds_When_OverriddenToKeepTheWidth_Then_ScaleKeepsIt() {
    var control = new Hooked { Bounds = new(10, 20, 30, 40), KeepWidth = true };

    control.Scale(new SizeF(2, 2));

    Assert.That(control.Bounds, Is.EqualTo(new Rectangle(20, 40, 30, 80)));
  }

  [Test]
  public void Given_GetScaledBounds_When_OnlyTheLocationIsSpecified_Then_TheSizeIsKeptAndHalvesRoundToEven() {
    var control = new Hooked();

    var scaled = control.Scaled(new(5, 7, 30, 40), new SizeF(1.5f, 0.5f), BoundsSpecified.Location);

    Assert.That(scaled, Is.EqualTo(new Rectangle(8, 4, 30, 40)));
  }

  [Test]
  public void Given_ADisplayScaleChange_Then_RescaleConstantsForDpiGetsTheOldAndNewDpi() {
    var panel = new Panel();
    var child = new Hooked();
    panel.Controls.Add(child);
    var (_, backend) = Show(panel);
    child.Calls.Clear();

    backend.DpiScale = 1.5;
    backend.FireThemeChanged();

    Assert.That(child.Calls, Is.EqualTo(new[] { "dpi 96->144" }));
  }

  [Test]
  public void Given_UpdateBounds_When_Called_Then_TheBoundsAreAdoptedWithTheMoveAndResizeEvents() {
    var control = new Hooked { Bounds = new(0, 0, 10, 10) };
    var events = new List<string>();
    control.LocationChanged += (_, _) => events.Add("moved");
    control.SizeChanged += (_, _) => events.Add("resized");

    control.Adopt(5, 6, 70, 80);
    control.Adopt(5, 6, 70, 90, 60, 70);
    control.Reread();

    Assert.Multiple(() => {
      Assert.That(control.Bounds, Is.EqualTo(new Rectangle(5, 6, 70, 90)));
      Assert.That(events, Is.EqualTo(new[] { "moved", "resized", "resized" }));
    });
  }

  [Test]
  public void Given_CreateControl_When_TheParentIsNotRealized_Then_NothingIsRealizedYet() {
    var panel = new Panel();
    var child = new Button();
    panel.Controls.Add(child);

    child.CreateControl();
    var before = child.IsHandleCreated;
    Show(panel);
    child.CreateControl();

    Assert.Multiple(() => {
      Assert.That(before, Is.False);
      Assert.That(child.IsHandleCreated, Is.True);
    });
  }
}
