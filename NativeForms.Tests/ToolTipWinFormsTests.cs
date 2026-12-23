using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#463: the WinForms ToolTip options — title and icon, balloon, colours, delays, ampersands,
/// animation and the on/off switch WinForms calls <c>Active</c>.</summary>
[TestFixture]
internal sealed class ToolTipWinFormsTests {
  private static Panel CreatePanel(ToolTip toolTip, out HeadlessCanvasPeer canvas, out HeadlessBackend backend, string text = "hint") {
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(50, 60);
    toolTip.SetToolTip(panel, text);
    return panel;
  }

  private static HeadlessPopupPeer Show(HeadlessCanvasPeer canvas, HeadlessBackend backend) {
    canvas.RaiseMouseMove(20, 30);
    backend.Timers[0].FireTick();
    return backend.Created.OfType<HeadlessPopupPeer>().Single();
  }

  [Test]
  public void Given_ATitleAndTheWarningIcon_Then_TheTipShowsATitleRowWithTheWarningIcon() {
    using var toolTip = new ToolTip { ToolTipTitle = "Careful", ToolTipIcon = ToolTipIcon.Warning };
    CreatePanel(toolTip, out var canvas, out var backend);

    var popup = Show(canvas, backend);
    var g = popup.RaisePaint();

    Assert.Multiple(() => {
      // Header: 16 px icon + 4 px gap + "Careful" (49×16); body "hint" (28×16) 4 px below; 4 px padding.
      Assert.That(popup.ShowCalls.Single().Size, Is.EqualTo(new Size(77, 44)));
      Assert.That(g.Operations, Does.Contain("fillellipse #FFE88A00 4,4,16,16"), "the warning disc");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"!\" #FFFFFFFF MiddleCenter @4,4"));
      Assert.That(g.Operations, Has.Some.StartsWith("text \"Careful\"").And.Contains("@24,4"), "the title after the icon");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"hint\"").And.Contains("@4,24"), "the text under the title row");
    });
  }

  [Test]
  public void Given_TheInfoAndErrorIcons_Then_EachHasItsOwnDisc() {
    using var info = new ToolTip { ToolTipIcon = ToolTipIcon.Info };
    CreatePanel(info, out var canvas, out var backend);
    var infoOps = Show(canvas, backend).RaisePaint().Operations;
    var accent = Application.ThemeFor(backend).Accent;

    using var error = new ToolTip { ToolTipIcon = ToolTipIcon.Error };
    CreatePanel(error, out canvas, out backend);
    var errorOps = Show(canvas, backend).RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(infoOps, Has.Some.StartsWith($"fillellipse #{accent.ToArgb():X8}"));
      Assert.That(infoOps, Has.Some.StartsWith("text \"i\""));
      Assert.That(errorOps, Has.Some.StartsWith("fillellipse #FFE81123"));
      Assert.That(errorOps, Has.Some.StartsWith("text \"×\""));
    });
  }

  [Test]
  public void Given_AStyledTipOnANativeWidget_Then_TheToolkitSurfaceShowsIt() {
    var button = new Button { Bounds = new(10, 10, 80, 24), Text = "Go" };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(button);
    Application.Run(form, backend);
    var peer = backend.Created.OfType<HeadlessButtonPeer>().Single();
    using var toolTip = new ToolTip { ToolTipTitle = "Go" };
    toolTip.SetToolTip(button, "native hint");

    peer.RaisePointerMove(20, 12);
    backend.Timers[0].FireTick();

    Assert.Multiple(() => {
      Assert.That(peer.ToolTipText, Is.Null.Or.Empty, "the platform tip has no title row");
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().IsShown, Is.True);
    });
  }

  [Test]
  public void Given_IsBalloon_Then_ARoundedFrameWithAStemSitsUnderThePointer() {
    using var toolTip = new ToolTip { IsBalloon = true };
    CreatePanel(toolTip, out var canvas, out var backend);

    var popup = Show(canvas, backend);
    var g = popup.RaisePaint();

    Assert.Multiple(() => {
      // Pointer at screen (70, 90): the stem's tip 12 px in from the left, 2 px under the pointer.
      Assert.That(popup.ShowCalls.Single(), Is.EqualTo((new Point(58, 92), new Size(36, 32))));
      Assert.That(g.Operations, Has.Some.StartsWith("round ").And.Contains("0,8,35,23 r6"));
      Assert.That(g.Operations, Has.Some.StartsWith("text \"hint\"").And.Contains("@4,12"));
    });
  }

  [Test]
  public void Given_BackAndForeColors_Then_TheTipPaintsInThem() {
    using var toolTip = new ToolTip { BackColor = Color.Navy, ForeColor = Color.Yellow };
    CreatePanel(toolTip, out var canvas, out var backend);

    var g = Show(canvas, backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill #{Color.Navy.ToArgb():X8} 0,0,36,24"));
      Assert.That(g.Operations, Has.Some.StartsWith($"text \"hint\" #{Color.Yellow.ToArgb():X8}"));
    });
  }

  [Test]
  public void Given_ColorsAndOwnerDraw_Then_TheDrawHelpersUseThem() {
    using var toolTip = new ToolTip { OwnerDraw = true, BackColor = Color.Navy, ForeColor = Color.Yellow };
    toolTip.Draw += (_, e) => {
      e.DrawBackground();
      e.DrawText();
    };
    CreatePanel(toolTip, out var canvas, out var backend);

    var g = Show(canvas, backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith($"fill #{Color.Navy.ToArgb():X8}"));
      Assert.That(g.Operations, Has.Some.StartsWith($"text \"hint\" #{Color.Yellow.ToArgb():X8}"));
    });
  }

  [Test]
  public void Given_StripAmpersands_Then_MnemonicPrefixesAreLeftOut() {
    using var toolTip = new ToolTip { StripAmpersands = true };
    CreatePanel(toolTip, out var canvas, out var backend, "&Save && close");

    var g = Show(canvas, backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Save & close"), Is.True);
      Assert.That(ToolTip.StripMnemonics("plain"), Is.EqualTo("plain"));
      Assert.That(ToolTip.StripMnemonics("end&"), Is.EqualTo("end"));
    });
  }

  [Test]
  public void Given_NoStripAmpersands_Then_TheTextShowsAsRegistered() {
    using var toolTip = new ToolTip();
    CreatePanel(toolTip, out var canvas, out var backend, "&Save");

    Assert.That(Show(canvas, backend).RaisePaint().DrewText("&Save"), Is.True);
  }

  [Test]
  public void Given_AutomaticDelay_Then_ItSetsTheOtherDelaysAsWinFormsDoes() {
    using var toolTip = new ToolTip { AutomaticDelay = 1000 };

    Assert.Multiple(() => {
      Assert.That(toolTip.AutomaticDelay, Is.EqualTo(1000));
      Assert.That(toolTip.InitialDelay, Is.EqualTo(1000));
      Assert.That(toolTip.AutoPopDelay, Is.EqualTo(10000));
      Assert.That(toolTip.ReshowDelay, Is.EqualTo(200));
      Assert.That(new ToolTip().ReshowDelay, Is.EqualTo(100), "the WinForms default");
    });
  }

  [Test]
  public void Given_ATipThatJustWentAway_When_ThePointerMovesToAnotherControl_Then_ReshowDelayApplies() {
    var first = new Panel { Bounds = new(10, 10, 100, 100) };
    var second = new Panel { Bounds = new(120, 10, 100, 100) };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(first);
    form.Controls.Add(second);
    Application.Run(form, backend);
    var canvases = backend.Created.OfType<HeadlessCanvasPeer>().ToList();
    using var toolTip = new ToolTip { ReshowDelay = 50 };
    toolTip.SetToolTip(first, "one");
    toolTip.SetToolTip(second, "two");

    canvases[0].RaiseMouseMove(5, 5);
    backend.Timers[0].FireTick();
    canvases[0].RaiseMouseLeave();
    canvases[1].RaiseMouseMove(5, 5);

    Assert.That(backend.Timers[0].StartedIntervals, Is.EqualTo(new[] { 500, 5000, 50 }), "initial, auto-pop, then the reshow delay");
  }

  [Test]
  public void Given_EnabledOff_Then_NoTipShowsAndAShownOneHides() {
    using var toolTip = new ToolTip();
    var panel = CreatePanel(toolTip, out var canvas, out var backend);
    var popup = Show(canvas, backend);

    toolTip.Enabled = false;
    canvas.RaiseMouseMove(25, 35);

    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.False, "the shown tip went away");
      Assert.That(toolTip.Active, Is.False);
      Assert.That(backend.Timers[0].StartedIntervals, Has.Count.EqualTo(2), "no delay was armed again");
      Assert.That(toolTip.GetToolTip(panel), Is.EqualTo("hint"), "the registration stays");
    });
  }

  [Test]
  public void Given_UseAnimationOff_Then_TheTipAppearsAtOnce() {
    using var toolTip = new ToolTip { UseAnimation = false };
    var backend0 = new HeadlessBackend { ClientAreaAnimation = true };
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend0);
    var canvas = backend0.Created.OfType<HeadlessCanvasPeer>().Single();
    toolTip.SetToolTip(panel, "hint");

    var popup = Show(canvas, backend0);

    Assert.That(popup.OpacityCalls, Is.EqualTo(new[] { 1.0 }), "no fade although fading is on");
  }
}
