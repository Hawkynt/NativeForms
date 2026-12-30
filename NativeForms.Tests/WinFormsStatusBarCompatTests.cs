using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1020: <c>StatusBar.ShowPanels</c> on the status strip a removed status bar becomes.</summary>
[TestFixture]
internal sealed class WinFormsStatusBarCompatTests {
  private static StatusStrip Realize(out HeadlessCanvasPeer canvas) {
    var backend = new HeadlessBackend();
    var form = new Form();
    var bar = new StatusStrip { Text = "Ready", Bounds = new(0, 0, 200, 22) };
    bar.Items.Add(new ToolStripStatusLabel("One"));
    form.Controls.Add(bar);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return bar;
  }

  [Test]
  public void Given_AStatusStrip_When_ShowPanelsWasNeverSet_Then_ItShowsItsPanelsAndNotItsText() {
    var bar = Realize(out var canvas);

    var texts = canvas.RaisePaint().TextDraws.Select(t => t.Text).ToList();
    Assert.That(bar.ShowPanels, Is.True);
    Assert.That(texts, Does.Contain("One").And.Not.Contain("Ready"));
  }

  [Test]
  public void Given_ShowPanelsIsOff_When_TheBarIsPainted_Then_ItShowsItsTextInPlaceOfThePanels() {
    var bar = Realize(out var canvas);
    bar.ShowPanels = false;
    bar.Items.Add(new ToolStripStatusLabel("Two"));

    Assert.That(canvas.RaisePaint().TextDraws.Select(t => t.Text), Is.EqualTo(new[] { "Ready" }), "an item added meanwhile stays hidden too");

    bar.Text = "Saving";
    Assert.That(canvas.RaisePaint().TextDraws.Select(t => t.Text), Is.EqualTo(new[] { "Saving" }));

    bar.ShowPanels = true;
    Assert.That(canvas.RaisePaint().TextDraws.Select(t => t.Text), Is.EqualTo(new[] { "One", "Two" }));
  }

  [Test]
  public void Given_ABarWhoseTextALabelShows_When_ShowPanelsIsSet_Then_TheLabelAndThePanelsTakeTurns() {
    var bar = new StatusStrip();
    var text = new ToolStripStatusLabel("Ready");
    var panel = new ToolStripStatusLabel("One");
    bar.Items.AddRange(text, panel);

    StatusBarCompat.SetShowPanels(bar, text, true);
    Assert.That((text.Available, panel.Available), Is.EqualTo((false, true)));
    StatusBarCompat.SetShowPanels(bar, text, false);
    Assert.That((text.Available, panel.Available), Is.EqualTo((true, false)));
  }

  [Test]
  public void Given_APanelClickHandler_When_AnyButtonClicksAPanel_Then_ItGetsThePanelTheButtonAndThePlace() {
    var bar = Realize(out var canvas);
    List<(string, MouseButtons, int, int, int)> clicks = [];
    StatusBarPanelClickEventHandler handler = (_, e) => clicks.Add((e.StatusBarPanel.Text, e.Button, e.Clicks, e.X, e.Y));
    StatusBarCompat.AddPanelClick(bar, handler);
    canvas.RaisePaint();
    var x = bar.Items[0].Bounds.X + 3;

    canvas.RaiseMouseDown(x, 8, MouseButtons.Right);
    canvas.RaiseMouseUp(x, 8, MouseButtons.Right);
    canvas.RaiseMouseDown(x, 9);
    canvas.RaiseMouseUp(x, 9);
    Assert.That(clicks, Is.EqualTo(new[] { ("One", MouseButtons.Right, 1, x, 8), ("One", MouseButtons.Left, 1, x, 9) }));

    canvas.RaiseMouseDown(x, 9);
    canvas.RaiseMouseUp(190, 9);
    StatusBarCompat.RemovePanelClick(bar, handler);
    canvas.RaiseMouseDown(x, 9);
    canvas.RaiseMouseUp(x, 9);
    Assert.That(clicks, Has.Count.EqualTo(2), "a press released elsewhere and a removed handler do nothing");
  }

  [Test]
  public void Given_TheLabelThatShowsTheBarsText_When_ItIsClicked_Then_NoPanelWas() {
    var bar = Realize(out var canvas);
    var clicks = 0;
    StatusBarCompat.AddPanelClick(bar, (_, _) => ++clicks, (ToolStripStatusLabel)bar.Items[0]);
    canvas.RaisePaint();
    canvas.RaiseMouseDown(bar.Items[0].Bounds.X + 3, 8);
    canvas.RaiseMouseUp(bar.Items[0].Bounds.X + 3, 8);
    Assert.That(clicks, Is.Zero);
  }
}
