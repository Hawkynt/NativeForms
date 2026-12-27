using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The item, host and drop-down members converted WinForms code calls at runtime (#761):
/// <see cref="ToolStripItem.Invalidate()"/>, <see cref="ToolStripItem.Select"/>,
/// <see cref="ToolStripItem.GetPreferredSize"/>, <see cref="ToolStripControlHost.Focused"/> and its
/// subscribe hooks, <see cref="ToolStripDropDownItem.HasDropDown"/> and
/// <c>CreateDefaultDropDown</c>, a settable <see cref="ToolStripDropDown.OwnerItem"/>, the settable arrow
/// arguments and <see cref="StatusStrip.SizeGripBounds"/>.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemMembersTests {
  private static HeadlessCanvasPeer Realize(Control control) {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(control);
    form.RealizeWindow(new HeadlessBackend());
    return (HeadlessCanvasPeer)control.Peer!;
  }

  [Test]
  public void Invalidate_repaints_the_item_slot_on_its_strip() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    strip.Items.Add(new ToolStripButton("One"));
    var second = new ToolStripButton("Two");
    strip.Items.Add(second);
    var canvas = Realize(strip);
    canvas.InvalidatedRegions.Clear();

    second.Invalidate();
    second.Invalidate(new Rectangle(1, 2, 3, 4));

    var slot = second.Bounds;
    Assert.That(canvas.InvalidatedRegions, Is.EqualTo(new[] { slot, new Rectangle(slot.X + 1, slot.Y + 2, 3, 4) }));
  }

  [Test]
  public void Invalidate_on_a_detached_item_does_nothing() {
    Assert.DoesNotThrow(() => new ToolStripButton("x").Invalidate());
  }

  [Test]
  public void Select_highlights_the_item_and_raises_SelectedChanged() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    var first = new ToolStripButton("One");
    var second = new ToolStripButton("Two");
    strip.Items.Add(first);
    strip.Items.Add(second);
    Realize(strip);
    var changes = new List<string>();
    first.SelectedChanged += (_, _) => changes.Add("first");
    second.SelectedChanged += (_, _) => changes.Add("second");

    first.Select();
    second.Select();

    Assert.Multiple(() => {
      Assert.That(second.Selected, Is.True);
      Assert.That(first.Selected, Is.False);
      Assert.That(changes, Is.EqualTo(new[] { "first", "first", "second" }), "on, then off as the next one turns on");
    });
  }

  [Test]
  public void GetPreferredSize_is_the_measured_size_on_a_strip_and_the_designed_one_off_it() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    var button = new ToolStripButton("Measure me");
    strip.Items.Add(button);
    Realize(strip);
    var detached = new ToolStripButton("x") { Size = new(40, 20) };

    Assert.Multiple(() => {
      Assert.That(button.GetPreferredSize(Size.Empty).Width, Is.EqualTo(strip.MeasureItemWidth(0)));
      Assert.That(detached.GetPreferredSize(Size.Empty), Is.EqualTo(new Size(40, 20)));
    });
  }

  private sealed class CountingHost(Control control) : ToolStripControlHost(control) {
    private List<string>? _calls;
    public List<string> Calls => _calls ??= [];
    protected override void OnSubscribeControlEvents(Control? control) {
      this.Calls.Add("subscribe");
      base.OnSubscribeControlEvents(control);
    }

    protected override void OnUnsubscribeControlEvents(Control? control) {
      this.Calls.Add("unsubscribe");
      base.OnUnsubscribeControlEvents(control);
    }
  }

  [Test]
  public void A_derived_host_subscribes_on_creation_and_unsubscribes_on_Dispose() {
    var box = new TextBox();
    var host = new CountingHost(box);

    host.Dispose();
    host.Dispose();

    Assert.Multiple(() => {
      Assert.That(host.Calls, Is.EqualTo(new[] { "subscribe", "unsubscribe" }));
      Assert.That(box.IsDisposed, Is.True);
    });
  }

  [Test]
  public void Focused_follows_the_hosted_control() {
    var box = new TextBox();
    var host = new ToolStripControlHost(box);
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    strip.Items.Add(host);
    Realize(strip);

    var other = new Button();
    strip.FindForm()!.Controls.Add(other);
    other.Focus();
    Assert.That(host.Focused, Is.False, "focus elsewhere");

    host.Focus();
    Assert.That(host.Focused, Is.EqualTo(box.Focused).And.True);
  }

  private sealed class OwnDropDownItem : ToolStripMenuItem {
    public ContextMenuStrip? Made { get; private set; }
    protected override ToolStripDropDown CreateDefaultDropDown() => this.Made = new ContextMenuStrip();
  }

  [Test]
  public void HasDropDown_turns_true_once_the_default_drop_down_is_created() {
    var item = new OwnDropDownItem();

    Assert.That(item.HasDropDown, Is.False);
    var dropDown = item.DropDown;

    Assert.Multiple(() => {
      Assert.That(item.HasDropDown, Is.True);
      Assert.That(dropDown, Is.SameAs(item.Made), "CreateDefaultDropDown made it");
      Assert.That(dropDown.OwnerItem, Is.SameAs(item));
    });
  }

  [Test]
  public void OwnerItem_can_be_set_without_changing_the_item_drop_down() {
    var item = new ToolStripMenuItem("File");
    var dropDown = item.DropDown;
    var other = new ToolStripMenuItem("Edit");

    dropDown.OwnerItem = null;
    dropDown.OwnerItem = other;

    Assert.Multiple(() => {
      Assert.That(dropDown.OwnerItem, Is.SameAs(other));
      Assert.That(item.DropDown, Is.SameAs(dropDown));
    });
  }

  private sealed class BiggerArrowRenderer : ToolStripRenderer {
    public Rectangle Seen { get; private set; }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
      e.ArrowRectangle = new(e.ArrowRectangle.X - 1, e.ArrowRectangle.Y, e.ArrowRectangle.Width + 2, e.ArrowRectangle.Height);
      e.Direction = ArrowDirection.Up;
      this.Seen = e.ArrowRectangle;
      base.OnRenderArrow(e);
    }
  }

  [Test]
  public void A_renderer_can_move_and_turn_the_arrow_before_painting_it() {
    var renderer = new BiggerArrowRenderer();
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25), Renderer = renderer };
    var button = new ToolStripDropDownButton("Pick");
    button.DropDownItems.Add("a");
    strip.Items.Add(button);
    var canvas = Realize(strip);

    canvas.RaisePaint();

    Assert.That(renderer.Seen.Width, Is.GreaterThan(2));
  }

  [Test]
  public void SizeGripBounds_is_the_grip_square_at_the_right_end_or_empty_without_a_grip() {
    var status = new StatusStrip { Bounds = new(0, 0, 300, 22) };

    status.SizingGrip = true;
    var withGrip = status.SizeGripBounds;
    status.SizingGrip = false;

    Assert.Multiple(() => {
      Assert.That(withGrip, Is.EqualTo(new Rectangle(300 - StatusStrip.GripSize, 0, StatusStrip.GripSize, 22)));
      Assert.That(status.SizeGripBounds, Is.EqualTo(Rectangle.Empty));
    });
  }
}
