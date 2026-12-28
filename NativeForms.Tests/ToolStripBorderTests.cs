using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#762: a tool strip's <see cref="ToolStrip.BorderStyle"/> and the hook before a button's drop-down opens.</summary>
[TestFixture]
internal sealed class ToolStripBorderTests {
  private sealed class HookedStrip : ToolStrip {
    public readonly List<string> Log = [];

    protected override void OnItemDropDownOpening(ToolStripItemClickedEventArgs e) {
      this.Log.Add("strip " + e.ClickedItem.Text);
      base.OnItemDropDownOpening(e);
    }
  }

  private static HeadlessCanvasPeer Show(ToolStrip strip, HeadlessBackend? backend = null) {
    var form = new Form { ClientSize = new(400, 200) };
    form.Controls.Add(strip);
    backend ??= new();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  [TestCase(BorderStyle.None, 0)]
  [TestCase(BorderStyle.FixedSingle, 1)]
  [TestCase(BorderStyle.Fixed3D, 2)]
  public void The_items_and_the_grip_keep_inside_the_border(BorderStyle border, int width) {
    var button = new ToolStripButton("Open");
    var strip = new ToolStrip { AutoSize = false, Bounds = new(0, 0, 300, 40), GripStyle = ToolStripGripStyle.Visible };
    strip.Items.Add(button);
    Show(strip);
    var plain = button.Bounds;
    var grip = strip.GripRectangle;

    strip.BorderStyle = border;

    Assert.Multiple(() => {
      Assert.That(button.Bounds, Is.EqualTo(new Rectangle(plain.X + width, plain.Y + width, plain.Width, plain.Height - (2 * width))));
      Assert.That(strip.GripRectangle, Is.EqualTo(new Rectangle(grip.X + width, grip.Y + width, grip.Width, grip.Height - (2 * width))));
    });
  }

  [Test]
  public void An_auto_sized_bar_grows_by_its_border() {
    var plain = new ToolStrip { Bounds = new(0, 0, 5, 5) };
    plain.Items.Add(new ToolStripButton("Open"));
    Show(plain);
    var edged = new ToolStrip { Bounds = new(0, 0, 5, 5), BorderStyle = BorderStyle.Fixed3D };
    edged.Items.Add(new ToolStripButton("Open"));
    Show(edged);

    Assert.Multiple(() => {
      Assert.That(edged.Height, Is.EqualTo(plain.Height + 4));
      Assert.That(edged.PanelSize().Width, Is.EqualTo(plain.PanelSize().Width + 4));
    });
  }

  [Test]
  public void The_overflow_button_keeps_inside_the_border() {
    var strip = new ToolStrip { AutoSize = false, Bounds = new(0, 0, 80, 40), BorderStyle = BorderStyle.Fixed3D };
    for (var i = 0; i < 6; ++i)
      strip.Items.Add(new ToolStripButton("Item " + i));
    Show(strip);

    Assert.That(strip.OverflowButton.Bounds, Is.EqualTo(new Rectangle(80 - 2 - ToolStrip.ChevronWidth, 2, ToolStrip.ChevronWidth, 36)));
  }

  [Test]
  public void The_border_is_painted_last_and_only_when_asked_for() {
    var strip = new ToolStrip { AutoSize = false, Bounds = new(0, 0, 100, 30) };
    var canvas = Show(strip);
    var none = canvas.RaisePaint().Operations.Count;
    strip.BorderStyle = BorderStyle.FixedSingle;
    var single = canvas.RaisePaint().Operations.Count;
    strip.BorderStyle = BorderStyle.Fixed3D;
    var sunken = canvas.RaisePaint().Operations.Count;

    Assert.Multiple(() => {
      Assert.That(single, Is.EqualTo(none + 4), "one line on each side");
      Assert.That(sunken, Is.EqualTo(none + 8), "two");
      Assert.That(() => strip.BorderStyle = (BorderStyle)9, Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void The_strip_hears_of_an_opening_drop_down_before_the_item_does() {
    var strip = new HookedStrip { AutoSize = false, Bounds = new(0, 0, 300, 30) };
    var view = new ToolStripDropDownButton("View");
    view.DropDownItems.Add(new ToolStripMenuItem("Zoom"));
    view.DropDownOpening += (_, _) => strip.Log.Add("item");
    strip.ItemDropDownOpening += (sender, e) => strip.Log.Add(ReferenceEquals(sender, strip) ? "event " + e.ClickedItem.Text : "?");
    strip.Items.Add(view);
    var canvas = Show(strip);

    canvas.RaiseMouseDown(view.Bounds.X + 3, 10);

    Assert.That(strip.Log, Is.EqualTo(new[] { "strip View", "event View", "item" }));
  }

  [Test]
  public void A_drop_down_the_hook_fills_opens_at_once_and_an_empty_one_stays_closed() {
    var backend = new HeadlessBackend();
    var strip = new HookedStrip { AutoSize = false, Bounds = new(0, 0, 300, 30) };
    var recent = new ToolStripDropDownButton("Recent");
    strip.Items.Add(recent);
    var canvas = Show(strip, backend);

    canvas.RaiseMouseDown(recent.Bounds.X + 3, 10);
    var popups = backend.Created.OfType<HeadlessPopupPeer>().Count(static p => p.IsShown);
    strip.ItemDropDownOpening += (_, e) => ((ToolStripDropDownItem)e.ClickedItem).DropDownItems.Add(new ToolStripMenuItem("a.txt"));
    canvas.RaiseMouseDown(recent.Bounds.X + 3, 10);

    Assert.Multiple(() => {
      Assert.That(popups, Is.Zero);
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Count(static p => p.IsShown), Is.EqualTo(1));
      Assert.That(strip.Log, Has.Count.EqualTo(2));
    });
  }
}
