using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #436: the property-changed, lifecycle and input events of <c>System.Windows.Forms.Control</c> — raised
/// once per real change, never for a value that stays, in the Windows Forms order, and fanned out to the
/// descendants that inherit an ambient value.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ControlChangedEventsTests {
  [TearDown]
  public void Restore() => Application.Theme = null;

  private static (Form Form, HeadlessBackend Backend) Show(params Control[] children) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    foreach (var child in children)
      form.Controls.Add(child);

    Application.Run(form, backend);
    return (form, backend);
  }

  private static Func<int> Count(Action<EventHandler> subscribe) {
    var count = 0;
    subscribe((_, _) => ++count);
    return () => count;
  }

  [Test]
  public void Given_AHandlerOnEnabledChanged_When_EnabledFlips_Then_ItRunsOnce_And_TheSameValueRaisesNothing() {
    var button = new Button();
    var raised = Count(h => button.EnabledChanged += h);

    button.Enabled = false;
    button.Enabled = false;

    Assert.That(raised(), Is.EqualTo(1));
  }

  [Test]
  public void Given_AContainer_When_ItIsDisabled_Then_EnabledChildrenHearIt_But_DisabledOnesDoNot() {
    var panel = new Panel();
    var enabled = new Button();
    var disabled = new Button { Enabled = false };
    panel.Controls.Add(enabled);
    panel.Controls.Add(disabled);
    var onEnabled = Count(h => enabled.EnabledChanged += h);
    var onDisabled = Count(h => disabled.EnabledChanged += h);

    panel.Enabled = false;
    disabled.Enabled = true; // still disabled through the parent: nothing changes

    Assert.Multiple(() => {
      Assert.That(onEnabled(), Is.EqualTo(1));
      Assert.That(onDisabled(), Is.Zero);
    });
  }

  [Test]
  public void Given_AContainer_When_ItIsHiddenThenShown_Then_ChildrenHearOnlyTheShow() {
    var panel = new Panel();
    var child = new Button();
    panel.Controls.Add(child);
    var onPanel = Count(h => panel.VisibleChanged += h);
    var onChild = Count(h => child.VisibleChanged += h);

    panel.Visible = false;
    Assert.That((onPanel(), onChild()), Is.EqualTo((1, 0)), "hiding raises on the container only, as in Windows Forms");

    panel.Visible = true;
    Assert.That((onPanel(), onChild()), Is.EqualTo((2, 1)));

    panel.Visible = true;
    Assert.That(onPanel(), Is.EqualTo(2));
  }

  [Test]
  public void Given_AmbientColours_When_SetOnAParent_Then_InheritingChildrenHearIt_And_OnesWithTheirOwnDoNot() {
    var panel = new Panel();
    var inheriting = new Button();
    var own = new Button { BackColor = Color.Blue };
    panel.Controls.Add(inheriting);
    panel.Controls.Add(own);
    var onPanel = Count(h => panel.BackColorChanged += h);
    var onInheriting = Count(h => inheriting.BackColorChanged += h);
    var onOwn = Count(h => own.BackColorChanged += h);

    panel.BackColor = Color.Red;
    panel.BackColor = Color.Red;
    panel.ResetBackColor();

    Assert.Multiple(() => {
      Assert.That(onPanel(), Is.EqualTo(2));
      Assert.That(onInheriting(), Is.EqualTo(2));
      Assert.That(onOwn(), Is.Zero);
    });
  }

  [Test]
  public void Given_FontForeColorAndCursor_When_SetAndReset_Then_EachRaisesPerChange() {
    var panel = new Panel();
    var child = new Label();
    panel.Controls.Add(child);
    var font = Count(h => child.FontChanged += h);
    var fore = Count(h => child.ForeColorChanged += h);
    var cursor = Count(h => child.CursorChanged += h);

    panel.Font = new Font("Serif", 20);
    panel.Font = new Font("Serif", 20);
    panel.ForeColor = Color.Green;
    panel.Cursor = Cursors.Hand;
    panel.Cursor = Cursors.Hand;
    panel.ResetFont();
    panel.ResetCursor();

    Assert.That((font(), fore(), cursor()), Is.EqualTo((2, 1, 2)));
  }

  [Test]
  public void Given_RightToLeft_When_OnlyTheResolvedDirectionCounts_Then_InheritToNoRaisesNothing() {
    var panel = new Panel();
    var child = new Button();
    panel.Controls.Add(child);
    var onPanel = Count(h => panel.RightToLeftChanged += h);
    var onChild = Count(h => child.RightToLeftChanged += h);

    panel.RightToLeft = RightToLeft.No;   // resolves to left-to-right as before
    panel.RightToLeft = RightToLeft.Yes;

    Assert.That((onPanel(), onChild()), Is.EqualTo((1, 1)));
  }

  [Test]
  public void Given_LayoutProperties_When_Changed_Then_EachRaisesOnce_And_RepeatsRaiseNothing() {
    var button = new Button();
    var dock = Count(h => button.DockChanged += h);
    var margin = Count(h => button.MarginChanged += h);
    var padding = Count(h => button.PaddingChanged += h);
    var tabIndex = Count(h => button.TabIndexChanged += h);
    var tabStop = Count(h => button.TabStopChanged += h);
    var menu = Count(h => button.ContextMenuStripChanged += h);
    var strip = new ContextMenuStrip();

    for (var i = 0; i < 2; ++i) {
      button.Dock = DockStyle.Top;
      button.Margin = new(4);
      button.Padding = new(2);
      button.TabIndex = 3;
      button.TabStop = false;
      button.ContextMenuStrip = strip;
    }

    button.TabStop = false;

    Assert.That(new[] { dock(), margin(), padding(), tabIndex(), tabStop(), menu() }, Is.All.EqualTo(1));
  }

  [Test]
  public void Given_ATabStopDefault_When_AssignedExplicitly_Then_NothingIsRaised() {
    var button = new Button(); // focusable, so a tab stop by default
    var raised = Count(h => button.TabStopChanged += h);

    button.TabStop = true;

    Assert.That(raised(), Is.Zero);
  }

  [Test]
  public void Given_AResize_Then_ClientSizeChangedFollowsResizeAndSizeChanged() {
    var panel = new Panel();
    var order = new List<string>();
    panel.Resize += (_, _) => order.Add("Resize");
    panel.SizeChanged += (_, _) => order.Add("SizeChanged");
    panel.ClientSizeChanged += (_, _) => order.Add("ClientSizeChanged");

    panel.Size = new(50, 40);
    panel.Location = new(5, 5);

    Assert.That(order, Is.EqualTo(new[] { "Resize", "SizeChanged", "ClientSizeChanged" }));
  }

  [Test]
  public void Given_ControlAdded_Then_ItRunsAfterTheChildIsParentedAndHeardParentChanged() {
    var panel = new Panel();
    var child = new Button();
    var order = new List<string>();
    child.ParentChanged += (_, _) => order.Add("ParentChanged");
    panel.ControlAdded += (_, e) => order.Add($"ControlAdded:{ReferenceEquals(e.Control, child)}:{ReferenceEquals(e.Control?.Parent, panel)}:{panel.Controls.Contains(child)}");

    panel.Controls.Add(child);

    Assert.That(order, Is.EqualTo(new[] { "ParentChanged", "ControlAdded:True:True:True" }));
  }

  [Test]
  public void Given_ControlRemoved_Then_ItRunsWithTheParentCleared_ForRemoveAndClear() {
    var panel = new Panel();
    var first = new Button();
    var second = new Button();
    panel.Controls.AddRange(first, second);
    var removed = new List<(Control? Control, Control? Parent)>();
    panel.ControlRemoved += (_, e) => removed.Add((e.Control, e.Control?.Parent));

    panel.Controls.Remove(first);
    panel.Controls.Clear();

    Assert.That(removed, Is.EqualTo(new (Control?, Control?)[] { (first, null), (second, null) }));
  }

  [Test]
  public void Given_AParentWithAmbientValues_When_AChildIsAdded_Then_TheChildHearsWhatItNowInherits() {
    var panel = new Panel { BackColor = Color.Red, Enabled = false };
    var child = new Button();
    var back = Count(h => child.BackColorChanged += h);
    var enabled = Count(h => child.EnabledChanged += h);
    var fore = Count(h => child.ForeColorChanged += h);

    panel.Controls.Add(child);
    panel.Controls.Remove(child);

    Assert.That((back(), enabled(), fore()), Is.EqualTo((2, 2, 0)));
  }

  [Test]
  public void Given_AShownForm_When_AChildIsAdded_Then_RealizingItIsNoColourOrFontChange() {
    var (form, _) = Show();
    var child = new CheckBox();
    var raised = 0;
    child.BackColorChanged += (_, _) => ++raised;
    child.ForeColorChanged += (_, _) => ++raised;
    child.FontChanged += (_, _) => ++raised;
    child.VisibleChanged += (_, _) => ++raised;

    form.Controls.Add(child);
    form.Controls.Remove(child);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void Given_AParentWithDataContext_When_AChildIsAdded_Then_ItInheritsIt_And_DataContextChangedFires() {
    var model = new object();
    var panel = new Panel { DataContext = model };
    var child = new Button();
    var raised = Count(h => child.DataContextChanged += h);

    panel.Controls.Add(child);

    Assert.Multiple(() => {
      Assert.That(child.DataContext, Is.SameAs(model));
      Assert.That(raised(), Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_DataContext_When_ChangedAboveOrOverridden_Then_OnlyInheritingDescendantsHearIt() {
    var form = new Form();
    var panel = new Panel();
    var inheriting = new Button();
    var own = new Button { DataContext = "own" };
    form.Controls.Add(panel);
    panel.Controls.Add(inheriting);
    panel.Controls.Add(own);
    var onInheriting = Count(h => inheriting.DataContextChanged += h);
    var onOwn = Count(h => own.DataContextChanged += h);

    form.DataContext = "first";
    form.DataContext = "first";
    own.DataContext = null; // clears the own value: inherits "first" now

    Assert.Multiple(() => {
      Assert.That(inheriting.DataContext, Is.EqualTo("first"));
      Assert.That(own.DataContext, Is.EqualTo("first"));
      Assert.That(onInheriting(), Is.EqualTo(1));
      Assert.That(onOwn(), Is.EqualTo(1));
    });
  }

  private sealed class Person : ObservableObject {
    public string Name {
      get => field;
      set => this.SetProperty(ref field, value);
    } = string.Empty;
  }

  [Test]
  public void Given_BindDataContext_When_TheContextIsReplaced_Then_TheBindingFollowsIt() {
    var panel = new Panel();
    var label = new Label();
    panel.Controls.Add(label);
    using var binding = label.BindDataContext<Label, Person, string>(nameof(Person.Name), p => p.Name, (l, text) => l.Text = text);
    var ada = new Person { Name = "Ada" };
    var grace = new Person { Name = "Grace" };

    panel.DataContext = ada;
    Assert.That(label.Text, Is.EqualTo("Ada"));

    panel.DataContext = grace;
    ada.Name = "Lovelace"; // the old context no longer feeds the label
    Assert.That(label.Text, Is.EqualTo("Grace"));

    grace.Name = "Hopper";
    Assert.That(label.Text, Is.EqualTo("Hopper"));
  }

  [Test]
  public void Given_AnOwnerDrawnClick_Then_ClickMouseClickAndMouseUpFollowTheWinFormsOrder() {
    var box = new CheckBox { Bounds = new(0, 0, 80, 24) };
    Show(box);
    var canvas = (HeadlessCanvasPeer)box.Peer!;
    var order = new List<string>();
    box.Click += (_, _) => order.Add("Click");
    box.MouseClick += (_, e) => order.Add($"MouseClick@{e.X},{e.Y}");
    box.MouseUp += (_, _) => order.Add("MouseUp");

    canvas.RaiseMouseDown(10, 5);
    canvas.RaiseMouseUp(12, 6);

    Assert.That(order, Is.EqualTo(new[] { "Click", "MouseClick@12,6", "MouseUp" }));
  }

  [Test]
  public void Given_MouseClick_Then_AnyButtonCounts_But_AReleaseOutsideOrAfterADoubleClickDoesNot() {
    var box = new CheckBox { Bounds = new(0, 0, 80, 24) };
    Show(box);
    var canvas = (HeadlessCanvasPeer)box.Peer!;
    var clicks = new List<MouseButtons>();
    box.MouseClick += (_, e) => clicks.Add(e.Button);

    canvas.RaiseMouseDown(10, 5, MouseButtons.Middle);
    canvas.RaiseMouseUp(10, 5, MouseButtons.Middle);
    canvas.RaiseMouseDown(10, 5, MouseButtons.Right);
    canvas.RaiseMouseUp(200, 5, MouseButtons.Right); // released off the control
    canvas.RaiseMouseDown(30, 5);
    canvas.RaiseMouseUp(30, 5);
    canvas.RaiseMouseDown(30, 5);                    // completes a double-click
    canvas.RaiseMouseUp(30, 5);

    Assert.That(clicks, Is.EqualTo(new[] { MouseButtons.Middle, MouseButtons.Left }));
  }

  [Test]
  public void Given_MouseHover_When_ThePointerRests_Then_ItFiresOncePerEntry() {
    var button = new Button { Bounds = new(0, 0, 80, 24) };
    var (_, backend) = Show(button);
    var peer = (HeadlessPeer)button.Peer!;
    var hovers = Count(h => button.MouseHover += h);

    peer.RaisePointerMove(5, 5);
    var timer = backend.Timers.Last();
    Assert.That(timer.StartedIntervals.Last(), Is.EqualTo(Control.MouseHoverTime));
    timer.FireTick();
    peer.RaisePointerMove(6, 6);
    timer.FireTick();
    Assert.That(hovers(), Is.EqualTo(1), "once per entry");

    peer.RaisePointerLeave();
    timer.FireTick();
    Assert.That(hovers(), Is.EqualTo(1), "a pending hover dies with the leave");

    peer.RaisePointerMove(7, 7);
    timer.FireTick();
    Assert.That(hovers(), Is.EqualTo(2));
  }

  [Test]
  public void Given_Layout_Then_ItCarriesTheCause_And_RunsBeforeTheEngine() {
    var panel = new Panel { Bounds = new(0, 0, 200, 100) };
    var docked = new Button { Height = 20, Dock = DockStyle.Top };
    LayoutEventArgs? last = null;
    var dockedWidthSeen = -1;
    panel.Layout += (_, e) => {
      last = e;
      dockedWidthSeen = docked.Width;
    };

    panel.Controls.Add(docked);

    Assert.Multiple(() => {
      Assert.That(last?.AffectedControl, Is.SameAs(docked));
      Assert.That(last?.AffectedProperty, Is.EqualTo("Parent"));
      Assert.That(dockedWidthSeen, Is.Not.EqualTo(200), "the handler runs before the dock engine stretches the child");
      Assert.That(docked.Width, Is.EqualTo(200));
    });

    panel.PerformLayout(panel, "Custom");
    Assert.That((last?.AffectedControl, last?.AffectedProperty), Is.EqualTo(((Control?)panel, (string?)"Custom")));
  }

  [Test]
  public void Given_SuspendedLayout_Then_LayoutIsRaisedOnceOnResume() {
    var panel = new Panel { Bounds = new(0, 0, 200, 100) };
    var raised = 0;
    panel.Layout += (_, _) => ++raised;

    panel.SuspendLayout();
    panel.Padding = new(3);
    panel.Size = new(210, 110);
    panel.ResumeLayout();

    Assert.That(raised, Is.EqualTo(1));
  }

  private sealed class Recorder : OwnerDrawnControl {
    public List<string> Order { get; } = [];

    protected override void OnPaint(PaintEventArgs e) => this.Order.Add("OnPaint");
  }

  [Test]
  public void Given_APaintHandler_Then_ItDrawsAfterOnPaint_OnTheSameSurface_AlsoInDrawTo() {
    var control = new Recorder { Bounds = new(0, 0, 50, 50) };
    Show(control);
    var canvas = (HeadlessCanvasPeer)control.Peer!;
    IGraphics? seen = null;
    control.Paint += (_, e) => {
      control.Order.Add("Paint");
      seen = e.Graphics;
    };

    var graphics = canvas.RaisePaint();
    control.DrawTo(new RecordingGraphics());

    Assert.Multiple(() => {
      Assert.That(control.Order, Is.EqualTo(new[] { "OnPaint", "Paint", "OnPaint", "Paint" }));
      Assert.That(seen, Is.Not.Null);
      Assert.That(graphics, Is.Not.Null);
    });
  }

  [Test]
  public void Given_ADesktopColourChange_Then_EveryControlHearsSystemColorsChanged_AndNoDpiEvent() {
    var panel = new Panel();
    var child = new Button();
    panel.Controls.Add(child);
    var (form, backend) = Show(panel);
    var onForm = Count(h => form.SystemColorsChanged += h);
    var onChild = Count(h => child.SystemColorsChanged += h);
    var dpi = Count(h => child.DpiChangedAfterParent += h);

    backend.FireThemeChanged();
    Application.Theme = new StubTheme();

    Assert.That((onForm(), onChild(), dpi()), Is.EqualTo((2, 2, 0)));
  }

  [Test]
  public void Given_ADisplayScaleChange_Then_DpiChangedBeforeParentReachesEveryControlBeforeAnyAfterParent() {
    var panel = new Panel();
    var child = new Button();
    panel.Controls.Add(child);
    var (form, backend) = Show(panel);
    var order = new List<string>();
    panel.DpiChangedBeforeParent += (_, _) => order.Add("panel:before");
    child.DpiChangedBeforeParent += (_, _) => order.Add("child:before");
    panel.DpiChangedAfterParent += (_, _) => order.Add("panel:after");
    child.DpiChangedAfterParent += (_, _) => order.Add("child:after");
    form.DpiChangedBeforeParent += (_, _) => order.Add("form");
    var colours = Count(h => child.SystemColorsChanged += h);

    backend.DpiScale = 1.5;
    backend.FireThemeChanged();

    Assert.Multiple(() => {
      Assert.That(order, Is.EqualTo(new[] { "panel:before", "child:before", "panel:after", "child:after" }));
      Assert.That(colours(), Is.Zero);
    });
  }

  [Test]
  public void Given_AnUnsubscribedControl_When_ItsChangedPropertiesFlip_Then_NoEventStorageIsAllocated() {
    var controls = new Button[10_000];
    for (var i = 0; i < controls.Length; ++i)
      controls[i] = new Button();

    void Flip() {
      foreach (var control in controls) {
        control.Enabled = !control.Enabled;
        control.Visible = !control.Visible;
        control.TabIndex = control.TabIndex + 1;
        control.Dock = control.Dock == DockStyle.None ? DockStyle.Top : DockStyle.None;
        control.PerformLayout();
      }
    }

    Flip();
    var before = GC.GetAllocatedBytesForCurrentThread();
    Flip();
    var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(bytes, Is.Zero);
  }
}
