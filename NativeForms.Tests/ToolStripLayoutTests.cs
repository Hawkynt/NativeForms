using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The strip-level members of #458: layout styles, overflow, grip, image scaling, renderers,
/// item reordering, events and merging.</summary>
[TestFixture]
internal sealed class ToolStripLayoutTests {
  private static ToolStrip CreateStrip(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, int width = 300, int height = 28) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, height) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(50, 80);
    return strip;
  }

  /// <summary>"B1".."Bn": each caption is two characters, so every button is 14 + 8 = 22 wide.</summary>
  private static ToolStripButton[] AddButtons(ToolStrip strip, int count) {
    var buttons = new ToolStripButton[count];
    for (var i = 0; i < count; ++i)
      strip.Items.Add(buttons[i] = new ToolStripButton("B" + (i + 1)));

    return buttons;
  }

  private static int CountPlaced(IEnumerable<ToolStripItem> items, ToolStripItemPlacement placement)
      => items.Count(i => i.Placement == placement);

  [Test]
  public void Five_buttons_on_a_strip_that_fits_three_send_two_to_the_overflow() {
    // Three buttons (66) plus the chevron (16) fit 84; a fourth would not.
    var strip = CreateStrip(out _, out _, width: 84);
    var buttons = AddButtons(strip, 5);

    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.True);
      Assert.That(buttons.Take(3).All(b => b.Placement == ToolStripItemPlacement.Main), Is.True);
      Assert.That(buttons.Skip(3).All(b => b.Placement == ToolStripItemPlacement.Overflow), Is.True);
      Assert.That(strip.OverflowButtonBounds.Right, Is.EqualTo(84));
    });
  }

  [Test]
  public void Overflowed_items_open_in_the_chevron_drop_down() {
    var strip = CreateStrip(out var canvas, out var backend, width: 84);
    AddButtons(strip, 5);
    var chevron = strip.OverflowButtonBounds;

    canvas.RaiseMouseDown(chevron.X + 4, 5);
    canvas.RaiseMouseUp(chevron.X + 4, 5);

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    var g = popup.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.DrewText("B4"), Is.True);
      Assert.That(g.DrewText("B5"), Is.True);
      Assert.That(g.DrewText("B1"), Is.False);
    });
  }

  [Test]
  public void CanOverflow_false_clips_the_last_partial_item_and_drops_the_rest() {
    var strip = CreateStrip(out _, out _, width: 84);
    strip.CanOverflow = false;
    var buttons = AddButtons(strip, 5);

    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.False);
      // As in Windows Forms an item that starts inside the strip stays on it, clipped: B4 at 66..88.
      Assert.That(CountPlaced(buttons, ToolStripItemPlacement.Main), Is.EqualTo(4));
      Assert.That(buttons[4].Placement, Is.EqualTo(ToolStripItemPlacement.None));
    });
  }

  [Test]
  public void Overflow_Always_and_Never_pin_an_item() {
    var strip = CreateStrip(out _, out _, width: 84);
    var buttons = AddButtons(strip, 5);
    buttons[0].Overflow = ToolStripItemOverflow.Always;
    buttons[4].Overflow = ToolStripItemOverflow.Never;

    Assert.Multiple(() => {
      Assert.That(buttons[0].Placement, Is.EqualTo(ToolStripItemPlacement.Overflow));
      Assert.That(buttons[4].Placement, Is.EqualTo(ToolStripItemPlacement.Main));
    });
  }

  [Test]
  public void Overflow_paints_the_chevron_through_the_renderer() {
    var strip = CreateStrip(out var canvas, out _, width: 84);
    AddButtons(strip, 5);

    var g = canvas.RaisePaint();

    Assert.That(g.DrewText("B5"), Is.False, "overflowed items are not painted on the strip");
  }

  [Test]
  public void VerticalStackWithOverflow_stacks_the_items_down_a_column() {
    var strip = CreateStrip(out _, out _, width: 40, height: 200);
    strip.LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow;
    var buttons = AddButtons(strip, 3);

    Assert.Multiple(() => {
      Assert.That(strip.IsVertical, Is.True);
      Assert.That(buttons.Select(b => b.Bounds.X).Distinct(), Is.EqualTo(new[] { 0 }));
      Assert.That(buttons[1].Bounds.Y, Is.EqualTo(buttons[0].Bounds.Bottom));
      Assert.That(buttons[2].Bounds.Y, Is.EqualTo(buttons[1].Bounds.Bottom));
      Assert.That(buttons[0].Bounds.Width, Is.EqualTo(40), "a column item spans the strip");
    });
  }

  [Test]
  public void StackWithOverflow_turns_vertical_when_docked_left() {
    var strip = new ToolStrip { Dock = DockStyle.Left };

    Assert.That(strip.IsVertical, Is.True);
  }

  [Test]
  public void Flow_wraps_items_onto_the_next_row() {
    var strip = CreateStrip(out _, out _, width: 50, height: 80);
    strip.LayoutStyle = ToolStripLayoutStyle.Flow;
    var buttons = AddButtons(strip, 3);

    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.False);
      Assert.That(buttons[0].Bounds.Location, Is.EqualTo(Point.Empty));
      Assert.That(buttons[1].Bounds.X, Is.EqualTo(22));
      Assert.That(buttons[2].Bounds.X, Is.Zero);
      Assert.That(buttons[2].Bounds.Y, Is.EqualTo(buttons[0].Bounds.Bottom));
    });
  }

  [Test]
  public void Table_lays_items_out_in_a_single_column() {
    var strip = CreateStrip(out _, out _, width: 60, height: 120);
    strip.LayoutStyle = ToolStripLayoutStyle.Table;
    var buttons = AddButtons(strip, 3);

    Assert.Multiple(() => {
      Assert.That(buttons.Select(b => b.Bounds.X).Distinct(), Is.EqualTo(new[] { 0 }));
      Assert.That(buttons[1].Bounds.Y, Is.EqualTo(buttons[0].Bounds.Bottom));
    });
  }

  [Test]
  public void LayoutStyle_change_raises_its_event_and_relays_out() {
    var strip = CreateStrip(out _, out _);
    var raised = 0;
    var completed = 0;
    strip.LayoutStyleChanged += (_, _) => ++raised;
    strip.LayoutCompleted += (_, _) => ++completed;

    strip.LayoutStyle = ToolStripLayoutStyle.Flow;

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(completed, Is.GreaterThanOrEqualTo(1));
    });
  }

  [Test]
  public void Visible_grip_paints_and_pushes_the_items_along() {
    var strip = CreateStrip(out var canvas, out _);
    var button = AddButtons(strip, 1)[0];
    var before = button.Bounds.X;
    var gripPaints = 0;
    strip.PaintGrip += (_, _) => ++gripPaints;

    strip.GripStyle = ToolStripGripStyle.Visible;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(strip.GripRectangle.IsEmpty, Is.False);
      Assert.That(button.Bounds.X, Is.GreaterThan(before));
      Assert.That(button.Bounds.X, Is.GreaterThanOrEqualTo(strip.GripRectangle.Right + strip.GripMargin.Right));
      Assert.That(gripPaints, Is.EqualTo(1));
      Assert.That(g.Operations.Count(o => o.StartsWith("fill ")), Is.GreaterThan(2), "the grip dots");
    });
  }

  [Test]
  public void Hidden_grip_has_no_rectangle_and_no_paint() {
    var strip = CreateStrip(out var canvas, out _);
    var gripPaints = 0;
    strip.PaintGrip += (_, _) => ++gripPaints;

    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(strip.GripStyle, Is.EqualTo(ToolStripGripStyle.Hidden));
      Assert.That(strip.GripRectangle.IsEmpty, Is.True);
      Assert.That(gripPaints, Is.Zero);
    });
  }

  [Test]
  public void ImageScalingSize_scales_the_icons_by_whole_factors() {
    var strip = CreateStrip(out var canvas, out var backend, height: 48);
    strip.ImageScalingSize = new Size(32, 32);
    strip.Items.Add(new ToolStripButton("Run") { Image = backend.CreateImage(16, 16, new int[256]), DisplayStyle = ToolStripItemDisplayStyle.Image });

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("image 16x16 @") && o.EndsWith(",32,32")), Is.True);
  }

  [Test]
  public void RenderMode_picks_the_stock_renderers_and_Custom_is_refused() {
    var strip = new ToolStrip();

    Assert.Multiple(() => {
      Assert.That(strip.RenderMode, Is.EqualTo(ToolStripRenderMode.ManagerRenderMode));
      Assert.That(strip.Renderer, Is.SameAs(ToolStripManager.Renderer));
      strip.RenderMode = ToolStripRenderMode.System;
      Assert.That(strip.Renderer, Is.InstanceOf<ToolStripSystemRenderer>());
      strip.RenderMode = ToolStripRenderMode.Professional;
      Assert.That(strip.Renderer, Is.InstanceOf<ToolStripProfessionalRenderer>());
      Assert.That(() => strip.RenderMode = ToolStripRenderMode.Custom, Throws.TypeOf<NotSupportedException>());
    });
  }

  private sealed class TracingRenderer : ToolStripProfessionalRenderer {
    public readonly List<string> Calls = [];

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) {
      this.Calls.Add("button " + e.Item!.Text);
      base.OnRenderButtonBackground(e);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
      this.Calls.Add("text " + e.Text);
      e.Graphics.DrawText(e.Text.ToUpperInvariant(), e.TextFont, e.TextColor, e.TextRectangle, ContentAlignment.MiddleLeft);
    }
  }

  [Test]
  public void A_custom_renderer_paints_the_parts_and_sets_RenderMode_Custom() {
    var strip = CreateStrip(out var canvas, out _);
    strip.Items.Add(new ToolStripButton("Run"));
    var changes = 0;
    strip.RendererChanged += (_, _) => ++changes;
    var renderer = new TracingRenderer();

    strip.Renderer = renderer;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(changes, Is.EqualTo(1));
      Assert.That(strip.RenderMode, Is.EqualTo(ToolStripRenderMode.Custom));
      Assert.That(renderer.Calls, Is.EqualTo(new[] { "button Run", "text Run" }));
      Assert.That(g.DrewText("RUN"), Is.True);
    });

    strip.Renderer = null!;
    Assert.That(strip.RenderMode, Is.EqualTo(ToolStripRenderMode.ManagerRenderMode));
  }

  [Test]
  public void Alt_drag_reorders_items_when_AllowItemReorder_is_set() {
    var strip = CreateStrip(out var canvas, out _);
    strip.AllowItemReorder = true;
    var buttons = AddButtons(strip, 3);
    var log = new List<string>();
    strip.BeginDrag += (_, _) => log.Add("begin");
    strip.EndDrag += (_, _) => log.Add("end");

    canvas.RaiseMouseDown(5, 5, modifiers: KeyModifiers.Alt);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 60, 5, 0));
    canvas.RaiseMouseUp(60, 5, modifiers: KeyModifiers.Alt);

    Assert.Multiple(() => {
      Assert.That(strip.Items.IndexOf(buttons[0]), Is.EqualTo(2));
      Assert.That(log, Is.EqualTo(new[] { "begin", "end" }));
    });
  }

  [Test]
  public void A_plain_drag_does_not_reorder() {
    var strip = CreateStrip(out var canvas, out _);
    strip.AllowItemReorder = true;
    var buttons = AddButtons(strip, 3);

    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 60, 5, 0));
    canvas.RaiseMouseUp(60, 5);

    Assert.That(strip.Items.IndexOf(buttons[0]), Is.Zero);
  }

  [Test]
  public void ItemAdded_ItemRemoved_and_ItemClicked_report_the_item() {
    var strip = CreateStrip(out var canvas, out _);
    var log = new List<string>();
    strip.ItemAdded += (_, e) => log.Add("added " + e.Item.Text);
    strip.ItemRemoved += (_, e) => log.Add("removed " + e.Item.Text);
    strip.ItemClicked += (_, e) => log.Add("clicked " + e.ClickedItem.Text);
    var button = new ToolStripButton("Run");
    button.Click += (_, _) => log.Add("click");

    strip.Items.Add(button);
    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseMouseUp(5, 5);
    strip.Items.Remove(button);

    Assert.That(log, Is.EqualTo(new[] { "added Run", "clicked Run", "click", "removed Run" }));
  }

  [Test]
  public void ShowItemToolTips_false_never_shows_a_tooltip() {
    var strip = CreateStrip(out var canvas, out var backend);
    strip.ShowItemToolTips = false;
    strip.Items.Add(new ToolStripButton("Run") { ToolTipText = "Runs" });

    canvas.RaiseMouseMove(5, 5);

    Assert.That(backend.Timers, Is.Empty, "no tooltip delay is armed");
  }

  [Test]
  public void Stretch_defaults_follow_the_strip_kind() {
    Assert.Multiple(() => {
      Assert.That(new ToolStrip().Stretch, Is.False);
      Assert.That(new MenuStrip().Stretch, Is.True);
      Assert.That(new StatusStrip().Stretch, Is.True);
      Assert.That(new StatusStrip().LayoutStyle, Is.EqualTo(ToolStripLayoutStyle.Table));
      Assert.That(new ToolStrip().CanOverflow, Is.True);
      Assert.That(new MenuStrip().CanOverflow, Is.False);
    });
  }

  // --- Merging ------------------------------------------------------------------------------------

  [Test]
  public void Merge_Insert_puts_the_child_item_at_its_MergeIndex() {
    var parent = new ToolStrip();
    parent.Items.AddRange(new ToolStripButton("New"), new ToolStripButton("Open"), new ToolStripButton("Save"));
    var child = new ToolStrip();
    var print = new ToolStripButton("Print") { MergeAction = MergeAction.Insert, MergeIndex = 1 };
    child.Items.Add(print);

    var merged = ToolStripManager.Merge(child, parent);

    Assert.Multiple(() => {
      Assert.That(merged, Is.True);
      Assert.That(parent.Items[1], Is.SameAs(print));
      Assert.That(child.Items, Is.Empty);
    });
  }

  [Test]
  public void RevertMerge_restores_both_strips() {
    var parent = new ToolStrip();
    var newButton = new ToolStripButton("New");
    var saveButton = new ToolStripButton("Save");
    parent.Items.AddRange(newButton, saveButton);
    var child = new ToolStrip();
    var print = new ToolStripButton("Print") { MergeAction = MergeAction.Insert, MergeIndex = 1 };
    var help = new ToolStripButton("Help");
    var drop = new ToolStripButton("Save") { MergeAction = MergeAction.Remove };
    child.Items.AddRange(print, help, drop);
    ToolStripManager.Merge(child, parent);
    Assert.That(parent.Items.Select(i => i.Text), Is.EqualTo(new[] { "New", "Print", "Help" }));

    var reverted = ToolStripManager.RevertMerge(parent);

    Assert.Multiple(() => {
      Assert.That(reverted, Is.True);
      Assert.That(parent.Items, Is.EqualTo(new ToolStripItem[] { newButton, saveButton }));
      Assert.That(child.Items, Is.EqualTo(new ToolStripItem[] { print, help, drop }));
    });
  }

  [Test]
  public void Merge_Replace_and_MatchOnly_merge_sub_menus() {
    var parent = new MenuStrip();
    var file = new ToolStripMenuItem("&File");
    var open = new ToolStripMenuItem("Open");
    var exit = new ToolStripMenuItem("Exit");
    file.DropDownItems.AddRange(open, exit);
    parent.Items.Add(file);

    var child = new MenuStrip();
    var childFile = new ToolStripMenuItem("&File") { MergeAction = MergeAction.MatchOnly };
    var close = new ToolStripMenuItem("Close") { MergeAction = MergeAction.Insert, MergeIndex = 1 };
    var newExit = new ToolStripMenuItem("Exit") { MergeAction = MergeAction.Replace };
    childFile.DropDownItems.AddRange(close, newExit);
    child.Items.Add(childFile);

    ToolStripManager.Merge(child, parent);

    Assert.Multiple(() => {
      Assert.That(parent.Items, Has.Count.EqualTo(1));
      Assert.That(file.DropDownItems, Is.EqualTo(new ToolStripItem[] { open, close, newExit }));
    });

    ToolStripManager.RevertMerge(parent);

    Assert.Multiple(() => {
      Assert.That(file.DropDownItems, Is.EqualTo(new ToolStripItem[] { open, exit }));
      Assert.That(childFile.DropDownItems, Is.EqualTo(new ToolStripItem[] { close, newExit }));
    });
  }

  [Test]
  public void Merge_is_refused_when_either_strip_disallows_it() {
    var parent = new ToolStrip { AllowMerge = false };
    var child = new ToolStrip();
    child.Items.Add(new ToolStripButton("Print"));

    Assert.Multiple(() => {
      Assert.That(ToolStripManager.Merge(child, parent), Is.False);
      Assert.That(parent.Items, Is.Empty);
      Assert.That(ToolStripManager.RevertMerge(parent), Is.False);
    });
  }

  [Test]
  public void RevertMerge_of_one_source_keeps_the_others_merged() {
    var parent = new ToolStrip();
    parent.Items.Add(new ToolStripButton("New"));
    var first = new ToolStrip();
    first.Items.Add(new ToolStripButton("A"));
    var second = new ToolStrip();
    second.Items.Add(new ToolStripButton("B"));
    ToolStripManager.Merge(first, parent);
    ToolStripManager.Merge(second, parent);

    ToolStripManager.RevertMerge(parent, first);

    Assert.Multiple(() => {
      Assert.That(parent.Items.Select(i => i.Text), Is.EqualTo(new[] { "New", "B" }));
      Assert.That(first.Items.Select(i => i.Text), Is.EqualTo(new[] { "A" }));
      Assert.That(second.Items, Is.Empty);
    });
  }
}
