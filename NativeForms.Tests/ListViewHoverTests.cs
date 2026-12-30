using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The pointer over <see cref="ListView"/> items (#451): <see cref="ListView.HotTracking"/>,
/// <see cref="ListView.HoverSelection"/>, <see cref="ListView.Activation"/>, <see cref="ListView.ItemMouseHover"/>,
/// <see cref="ListView.ShowItemToolTips"/>, and the per-item <see cref="ListView.ItemSelectionChanged"/>
/// with its virtual-mode range form. Details rows are 22 px under a 22 px header.
/// </summary>
[TestFixture]
internal sealed class ListViewHoverTests {
  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ListView Make(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var list = new ListView { Bounds = new(0, 0, 300, 200), HideSelection = false };
    list.Columns.Add(new ColumnHeader("Name", 200));
    list.Items.AddRange([new ListViewItem("One"), new ListViewItem("Two"), new ListViewItem("Three")]);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  private static ListView Make(out HeadlessCanvasPeer canvas) => Make(out canvas, out _);

  // --- hot tracking ------------------------------------------------------------------------------

  [Test]
  public void The_defaults_follow_WinForms() {
    var list = new ListView();

    Assert.Multiple(() => {
      Assert.That(list.HotTracking, Is.False);
      Assert.That(list.HoverSelection, Is.False);
      Assert.That(list.Activation, Is.EqualTo(ItemActivation.Standard));
      Assert.That(list.ShowItemToolTips, Is.False);
    });
  }

  [Test]
  public void HotTracking_turns_on_hover_selection_and_one_click_activation() {
    var list = new ListView { HotTracking = true };

    Assert.Multiple(() => {
      Assert.That(list.HoverSelection, Is.True);
      Assert.That(list.Activation, Is.EqualTo(ItemActivation.OneClick));
    });
  }

  [Test]
  public void Given_HotTracking_the_item_under_the_pointer_is_highlighted_and_underlined() {
    var list = Make(out var canvas);
    list.HotTracking = true;

    canvas.RaiseMouseMove(20, 50); // "Two"
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Any(o => o.StartsWith("fill ") && o.EndsWith(" 0,44,300,22") && !o.Contains(Hex(list.Theme.SelectionBackground))), Is.True, "hot wash over the row");
      Assert.That(g.Operations.Any(o => o.StartsWith($"line {Hex(list.ForeColor)}") && o.EndsWith(",63")), Is.True, "label underlined at the foot of the text in row 2 (y 44..66)");
      Assert.That(canvas.Cursor, Is.SameAs(Cursors.Hand), "one-click items show the hand");
    });

    canvas.RaiseMouseLeave();
    Assert.That(canvas.Cursor, Is.Not.SameAs(Cursors.Hand));
  }

  [Test]
  public void Without_hot_visuals_the_pointer_paints_nothing_extra() {
    var list = Make(out var canvas);
    var before = canvas.InvalidateCount;

    canvas.RaiseMouseMove(20, 50);

    Assert.That(canvas.InvalidateCount, Is.EqualTo(before));
  }

  // --- hover -------------------------------------------------------------------------------------

  [Test]
  public void Given_HoverSelection_when_the_pointer_rests_on_an_item_then_it_is_selected_and_ItemMouseHover_fires() {
    var list = Make(out var canvas, out var backend);
    list.HoverSelection = true;
    var hovered = new List<string>();
    list.ItemMouseHover += (_, e) => hovered.Add(e.Item.Text);

    canvas.RaiseMouseMove(20, 50);
    var timer = backend.Timers.Single();
    Assert.That(timer.IsRunning, Is.True);
    timer.FireTick();

    Assert.Multiple(() => {
      Assert.That(list.SelectedIndex, Is.EqualTo(1));
      Assert.That(hovered, Is.EqualTo(new[] { "Two" }));
      Assert.That(timer.IsRunning, Is.False, "once per item entered");
    });
  }

  [Test]
  public void Moving_within_the_same_item_does_not_restart_the_hover() {
    var list = Make(out var canvas, out var backend);
    list.ItemMouseHover += (_, _) => { };

    canvas.RaiseMouseMove(20, 50);
    var timer = backend.Timers.Single();
    var starts = timer.StartedIntervals.Count;
    canvas.RaiseMouseMove(40, 52);

    Assert.That(timer.StartedIntervals, Has.Count.EqualTo(starts));
  }

  [Test]
  public void Leaving_the_list_cancels_a_pending_hover() {
    var list = Make(out var canvas, out var backend);
    list.HoverSelection = true;

    canvas.RaiseMouseMove(20, 50);
    canvas.RaiseMouseLeave();

    Assert.That(backend.Timers.Single().IsRunning, Is.False);
  }

  // --- activation --------------------------------------------------------------------------------

  [Test]
  public void OneClick_activates_on_a_single_click() {
    var list = Make(out var canvas);
    list.Activation = ItemActivation.OneClick;
    var activations = 0;
    list.ItemActivate += (_, _) => ++activations;

    canvas.RaiseMouseDown(20, 50);

    Assert.Multiple(() => {
      Assert.That(activations, Is.EqualTo(1));
      Assert.That(list.SelectedIndex, Is.EqualTo(1));
    });
  }

  [Test]
  public void TwoClick_activates_a_click_on_the_selected_item() {
    var list = Make(out var canvas);
    list.Activation = ItemActivation.TwoClick;
    var activations = 0;
    list.ItemActivate += (_, _) => ++activations;

    canvas.RaiseMouseDown(20, 50);
    canvas.RaiseMouseUp(20, 50);
    Assert.That(activations, Is.Zero, "the first click selects");

    canvas.RaiseMouseDown(20, 50);
    Assert.That(activations, Is.EqualTo(1), "the second activates");
  }

  [Test]
  public void Standard_activation_needs_a_double_click() {
    var list = Make(out var canvas);
    var activations = 0;
    list.ItemActivate += (_, _) => ++activations;

    canvas.RaiseMouseDown(20, 50);
    Assert.That(activations, Is.Zero);
    canvas.RaiseMouseUp(20, 50);
    canvas.RaiseMouseDown(20, 50);

    Assert.That(activations, Is.EqualTo(1));
  }

  // --- tooltips ----------------------------------------------------------------------------------

  [Test]
  public void Given_ShowItemToolTips_when_the_pointer_rests_on_an_item_then_its_tip_shows() {
    var list = Make(out var canvas, out var backend);
    list.ShowItemToolTips = true;
    list.Items[1].ToolTipText = "the second";

    canvas.RaiseMouseMove(20, 50);
    var timer = backend.Timers.Single();
    timer.FireTick();
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();

    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.RaisePaint().DrewText("the second"), Is.True);
    });
  }

  [Test]
  public void An_item_without_tip_text_shows_no_tip() {
    var list = Make(out var canvas, out var backend);
    list.ShowItemToolTips = true;

    canvas.RaiseMouseMove(20, 50);

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty);
      Assert.That(new ListViewItem { ToolTipText = null! }.ToolTipText, Is.Empty);
    });
  }

  // --- ItemSelectionChanged ----------------------------------------------------------------------

  [Test]
  public void ItemSelectionChanged_reports_each_item_before_SelectedIndexChanged() {
    var list = Make(out var canvas);
    var log = new List<string>();
    list.ItemSelectionChanged += (_, e) => log.Add($"{e.ItemIndex} {e.Item.Text} {e.IsSelected} {list.SelectedIndices.Contains(e.ItemIndex)}");
    list.SelectedIndexChanged += (_, _) => log.Add("changed");

    canvas.RaiseMouseDown(20, 30);   // One
    canvas.RaiseMouseUp(20, 30);
    canvas.RaiseMouseDown(20, 50);   // Two, deselecting One

    Assert.That(log, Is.EqualTo(new[] {
      "0 One True True", "changed",
      "0 One False False", "1 Two True True", "changed",
    }));
  }

  [Test]
  public void A_shift_range_reports_every_item() {
    var list = Make(out var canvas);
    var selected = new List<int>();
    list.ItemSelectionChanged += (_, e) => { if (e.IsSelected) selected.Add(e.ItemIndex); };

    canvas.RaiseMouseDown(20, 30);
    canvas.RaiseMouseUp(20, 30);
    canvas.RaiseMouseDown(20, 70, modifiers: KeyModifiers.Shift);

    Assert.That(selected, Is.EqualTo(new[] { 0, 0, 1, 2 }));
  }

  [Test]
  public void In_virtual_mode_a_shift_range_raises_one_VirtualItemsSelectionRangeChanged() {
    var list = new ListView { Bounds = new(0, 0, 300, 200), VirtualMode = true, VirtualListSize = 1000 };
    list.Columns.Add(new ColumnHeader("Name", 200));
    list.RetrieveVirtualItem += (_, e) => e.Item = new ListViewItem("Row" + e.ItemIndex);
    var ranges = new List<string>();
    var items = new List<string>();
    list.VirtualItemsSelectionRangeChanged += (_, e) => ranges.Add($"{e.StartIndex}-{e.EndIndex} {e.IsSelected}");
    list.ItemSelectionChanged += (_, e) => items.Add($"{e.Item.Text} {e.IsSelected}");

    list.SelectedIndex = 2;
    var form = new Form();
    form.Controls.Add(list);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.RaiseMouseDown(20, 22 + (4 * 22) + 5, modifiers: KeyModifiers.Shift); // row 2 is the anchor; row 4
    canvas.RaiseMouseUp(20, 22 + (4 * 22) + 5);
    list.SelectedIndex = -1;

    Assert.Multiple(() => {
      Assert.That(items, Is.EqualTo(new[] { "Row2 True", "Row2 False" }), "single rows are items");
      Assert.That(ranges, Is.EqualTo(new[] { "2-4 True", "2-4 False" }), "runs are ranges");
    });
  }
}
