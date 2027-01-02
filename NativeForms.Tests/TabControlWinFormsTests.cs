using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #453: the Windows Forms surface of <see cref="TabControl"/> and <see cref="TabPage"/> — the
/// cancelable selection events in their WinForms order, <see cref="TabControl.Multiline"/> rows,
/// <see cref="TabControl.SizeMode"/> with <see cref="TabControl.ItemSize"/>, caption padding,
/// button appearances, owner drawing, hot tracking and tab tooltips.
/// </summary>
[TestFixture]
internal sealed class TabControlWinFormsTests {
  // DefaultTheme row height 22 + 2×3 px caption padding; RecordingGraphics measures 7 px per character.
  private const int _Row = 28;
  private const string _Accent = "#FF0078D4";

  private static HeadlessCanvasPeer Realize(TabControl tabs, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    return Realize(tabs, backend);
  }

  private static HeadlessCanvasPeer Realize(TabControl tabs, HeadlessBackend backend) {
    var form = new Form();
    form.Controls.Add(tabs);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  private static TabControl Pages(int width, params string[] captions) {
    var tabs = new TabControl { Bounds = new(0, 0, width, 200) };
    foreach (var caption in captions)
      tabs.TabPages.Add(new TabPage(caption));

    return tabs;
  }

  // --- Selection events --------------------------------------------------------------------------

  [Test]
  public void A_click_raises_the_selection_events_in_WinForms_order() {
    var tabs = Pages(300, "One", "Two");
    var log = new List<string>();
    tabs.Deselecting += (_, e) => log.Add($"Deselecting {e.TabPage?.Text} {e.TabPageIndex} {e.Action}");
    tabs.Selecting += (_, e) => log.Add($"Selecting {e.TabPage?.Text} {e.TabPageIndex} {e.Action} {tabs.SelectedIndex}");
    tabs.Deselected += (_, e) => log.Add($"Deselected {e.TabPage?.Text} {e.TabPageIndex} {e.Action} {tabs.SelectedIndex}");
    tabs.Selected += (_, e) => log.Add($"Selected {e.TabPage?.Text} {e.TabPageIndex} {e.Action}");
    tabs.SelectedIndexChanged += (_, _) => log.Add("SelectedIndexChanged");
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    canvas.RaiseMouseDown(45, _Row / 2);

    Assert.That(log, Is.EqualTo(new[] {
      "Deselecting One 0 Deselecting",
      "Deselected One 0 Deselected 0",
      "Selecting Two 1 Selecting 1",
      "Selected Two 1 Selected",
      "SelectedIndexChanged",
    }));
  }

  [Test]
  public void Given_Selecting_cancels_for_page_2_when_page_2_is_clicked_then_page_1_stays_and_no_selection_is_told() {
    var tabs = Pages(300, "One", "Two");
    var later = new List<string>();
    tabs.Selecting += (_, e) => e.Cancel = e.TabPageIndex == 1;
    tabs.Deselected += (_, _) => later.Add("Deselected");
    tabs.Selected += (_, _) => later.Add("Selected");
    tabs.SelectedIndexChanged += (_, _) => later.Add("SelectedIndexChanged");
    var canvas = Realize(tabs, out var backend);
    var pageCanvases = backend.Created.OfType<HeadlessCanvasPeer>().Skip(1).ToArray();
    canvas.RaisePaint();

    canvas.RaiseMouseDown(45, _Row / 2);

    Assert.Multiple(() => {
      Assert.That(tabs.SelectedIndex, Is.Zero);
      Assert.That(later, Is.EqualTo(new[] { "Deselected" }), "WinForms has told of leaving page 1 by then");
      Assert.That(pageCanvases[0].Visible, Is.True);
      Assert.That(pageCanvases[1].Visible, Is.False);
    });
  }

  [Test]
  public void A_canceled_Deselecting_stops_the_switch_before_Selecting() {
    var tabs = Pages(300, "One", "Two");
    var selecting = 0;
    tabs.Deselecting += (_, e) => e.Cancel = true;
    tabs.Selecting += (_, _) => ++selecting;
    var canvas = Realize(tabs, out _);

    canvas.RaiseKeyDown(Keys.Right);

    Assert.Multiple(() => {
      Assert.That(tabs.SelectedIndex, Is.Zero);
      Assert.That(selecting, Is.Zero);
    });
  }

  [Test]
  public void Before_the_control_is_shown_only_SelectedIndexChanged_fires() {
    var tabs = Pages(300, "One", "Two");
    var log = new List<string>();
    tabs.Selecting += (_, _) => log.Add("Selecting");
    tabs.Selected += (_, _) => log.Add("Selected");
    tabs.SelectedIndexChanged += (_, _) => log.Add("SelectedIndexChanged");

    tabs.SelectedIndex = 1;

    Assert.That(log, Is.EqualTo(new[] { "SelectedIndexChanged" }));
  }

  // --- Multiline ---------------------------------------------------------------------------------

  [Test]
  public void Given_Multiline_with_more_tabs_than_fit_then_they_wrap_into_rows_instead_of_scrolling() {
    // Alpha 55, Beta 48, Gamma 55, Delta 55 px in a 120 px strip: two rows.
    var tabs = Pages(120, "Alpha", "Beta", "Gamma", "Delta");
    tabs.Multiline = true;
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.ShowsOverflowArrows, Is.False);
      Assert.That(tabs.RowCount, Is.EqualTo(2));
      Assert.That(tabs.TabPages[0].Bounds.Y, Is.EqualTo(2 * _Row), "the page sits below both rows");
      Assert.That(tabs.GetTabRect(0), Is.EqualTo(new Rectangle(0, _Row, 55, _Row)), "the selected row is next to the page");
      Assert.That(tabs.GetTabRect(1), Is.EqualTo(new Rectangle(55, _Row, 48, _Row)));
      Assert.That(tabs.GetTabRect(2), Is.EqualTo(new Rectangle(0, 0, 55, _Row)));
      Assert.That(tabs.GetTabRect(3), Is.EqualTo(new Rectangle(55, 0, 55, _Row)));
    });
  }

  [Test]
  public void Selecting_a_tab_in_another_row_moves_that_row_next_to_the_page() {
    var tabs = Pages(120, "Alpha", "Beta", "Gamma", "Delta");
    tabs.Multiline = true;
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    canvas.RaiseMouseDown(10, 10); // Gamma, in the outer row

    Assert.Multiple(() => {
      Assert.That(tabs.SelectedIndex, Is.EqualTo(2));
      Assert.That(tabs.GetTabRect(2), Is.EqualTo(new Rectangle(0, _Row, 55, _Row)));
      Assert.That(tabs.GetTabRect(0), Is.EqualTo(new Rectangle(0, 0, 55, _Row)));
    });
  }

  [Test]
  public void Turning_Multiline_on_and_off_moves_the_page_with_the_strip() {
    var tabs = Pages(120, "Alpha", "Beta", "Gamma", "Delta");
    Realize(tabs, out _);

    tabs.Multiline = true;
    var wrapped = tabs.TabPages[0].Bounds.Y;
    tabs.Multiline = false;

    Assert.Multiple(() => {
      Assert.That(wrapped, Is.EqualTo(2 * _Row));
      Assert.That(tabs.TabPages[0].Bounds.Y, Is.EqualTo(_Row));
    });
  }

  [Test]
  public void Multiline_on_a_bottom_strip_keeps_the_selected_row_on_top_next_to_the_page() {
    var tabs = Pages(120, "Alpha", "Beta", "Gamma", "Delta");
    tabs.Multiline = true;
    tabs.Alignment = TabAlignment.Bottom;
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.GetTabRect(0), Is.EqualTo(new Rectangle(0, 200 - (2 * _Row), 55, _Row)));
      Assert.That(tabs.GetTabRect(2), Is.EqualTo(new Rectangle(0, 200 - _Row, 55, _Row)));
    });
  }

  // --- SizeMode, ItemSize, ItemPadding -----------------------------------------------------------

  [Test]
  public void Given_SizeMode_Fixed_and_ItemSize_80x24_then_every_tab_is_80x24() {
    var tabs = Pages(300, "One", "Two", "Three");
    tabs.SizeMode = TabSizeMode.Fixed;
    tabs.ItemSize = new(80, 24);
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.GetTabRect(0), Is.EqualTo(new Rectangle(0, 0, 80, 24)));
      Assert.That(tabs.GetTabRect(1), Is.EqualTo(new Rectangle(80, 0, 80, 24)));
      Assert.That(tabs.GetTabRect(2), Is.EqualTo(new Rectangle(160, 0, 80, 24)));
      Assert.That(tabs.TabPages[0].Bounds.Y, Is.EqualTo(24));
    });
  }

  [Test]
  public void ItemSize_is_DPI_scaled() {
    var tabs = Pages(400, "One", "Two");
    tabs.SizeMode = TabSizeMode.Fixed;
    tabs.ItemSize = new(80, 24);
    var canvas = Realize(tabs, new HeadlessBackend { DpiScale = 1.5 });
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.GetTabRect(1), Is.EqualTo(new Rectangle(120, 0, 120, 36)));
      Assert.That(tabs.TabPages[0].Bounds.Y, Is.EqualTo(36));
    });
  }

  [Test]
  public void Fixed_without_an_item_width_gives_every_tab_the_widest_caption() {
    var tabs = Pages(300, "A", "Three");
    tabs.SizeMode = TabSizeMode.Fixed;
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.That(tabs.GetTabRect(0).Width, Is.EqualTo(20 + (5 * 7)));
  }

  [Test]
  public void An_item_height_alone_sets_the_row_height_in_Normal_mode() {
    var tabs = Pages(300, "One", "Two");
    tabs.ItemSize = new(500, 40);
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.GetTabRect(1), Is.EqualTo(new Rectangle(41, 0, 41, 40)), "the width stays measured");
      Assert.That(tabs.HeaderHeight, Is.EqualTo(40));
    });
  }

  [Test]
  public void FillToRight_stretches_every_row_of_a_multiline_strip_to_the_full_width() {
    var tabs = Pages(120, "Alpha", "Beta", "Gamma", "Delta");
    tabs.Multiline = true;
    tabs.SizeMode = TabSizeMode.FillToRight;
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.GetTabRect(1).Right, Is.EqualTo(120));
      Assert.That(tabs.GetTabRect(3).Right, Is.EqualTo(120));
      Assert.That(tabs.GetTabRect(0).Width + tabs.GetTabRect(1).Width, Is.EqualTo(120));
    });
  }

  [Test]
  public void FillToRight_leaves_a_single_row_alone() {
    var tabs = Pages(300, "One", "Two");
    tabs.SizeMode = TabSizeMode.FillToRight;
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.That(tabs.GetTabRect(1), Is.EqualTo(new Rectangle(41, 0, 41, _Row)));
  }

  [Test]
  public void ItemPadding_defaults_to_the_current_caption_spacing()
      => Assert.That(new TabControl().ItemPadding, Is.EqualTo(new Point(10, 3)));

  [Test]
  public void ItemPadding_spaces_the_caption_horizontally_and_vertically() {
    var tabs = Pages(300, "One", "Two");
    tabs.ItemPadding = new(6, 5);
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.GetTabRect(1), Is.EqualTo(new Rectangle(12 + 21, 0, 12 + 21, 22 + 10)));
      Assert.That(tabs.TabPages[0].Bounds.Y, Is.EqualTo(22 + 10));
    });
  }

  // --- Appearance --------------------------------------------------------------------------------

  [Test]
  public void Appearance_defaults_to_Normal_tabs_with_the_accent_underline() {
    var tabs = Pages(300, "One", "Two");
    var canvas = Realize(tabs, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(tabs.Appearance, Is.EqualTo(TabAppearance.Normal));
      Assert.That(g.Operations, Has.Some.StartsWith($"fill {_Accent} 0,{_Row - 2},41,2"));
    });
  }

  [Test]
  public void Buttons_paint_each_tab_as_a_button_face_with_the_selected_one_pressed() {
    var tabs = Pages(300, "One", "Two");
    tabs.Appearance = TabAppearance.Buttons;
    var canvas = Realize(tabs, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.None.StartsWith($"fill {_Accent} 0,{_Row - 2},41,2"), "no tab underline");
      Assert.That(g.Operations, Has.Some.EqualTo($"fill {_Accent} 1,1,38,25"), "the selected button is pressed");
      Assert.That(g.Operations, Has.Some.EqualTo("rect #FFC8C8C8 42,1,38,25"), "the other is a raised button face");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"One\" #FFFFFFFF"), "pressed caption in the selection text");
    });
  }

  [Test]
  public void FlatButtons_divide_the_tabs_and_frame_only_the_selected_one() {
    var tabs = Pages(300, "One", "Two", "Tri");
    tabs.Appearance = TabAppearance.FlatButtons;
    var canvas = Realize(tabs, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.EqualTo($"fill {_Accent} 1,1,38,25"));
      Assert.That(g.Operations, Has.None.EqualTo("rect #FFC8C8C8 42,1,38,25"), "an idle flat button has no frame");
      Assert.That(g.Operations, Has.Some.StartsWith("line #FFC8C8C8 81,"), "a divider after the second tab");
      Assert.That(g.Operations, Has.None.StartsWith("line #FFC8C8C8 122,"), "no divider after the last tab");
    });
  }

  [Test]
  public void A_hovered_flat_button_gets_a_frame() {
    var tabs = Pages(300, "One", "Two");
    tabs.Appearance = TabAppearance.FlatButtons;
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();

    canvas.RaiseMouseMove(50, 10);
    var g = canvas.RaisePaint();

    Assert.That(g.Operations, Has.Some.EqualTo("rect #FFC8C8C8 42,1,38,25"));
  }

  // --- HotTrack ----------------------------------------------------------------------------------

  [Test]
  public void HotTrack_paints_the_hovered_caption_in_the_hot_track_colour() {
    var tabs = Pages(300, "One", "Two");
    var canvas = Realize(tabs, out _);
    canvas.RaisePaint();
    canvas.RaiseMouseMove(50, 10);
    var plain = canvas.RaisePaint();

    tabs.HotTrack = true;
    var tracked = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(plain.Operations, Has.None.StartsWith($"text \"Two\" {_Accent}"));
      Assert.That(tracked.Operations, Has.Some.StartsWith($"text \"Two\" {_Accent}"));
    });
  }

  // --- Owner draw --------------------------------------------------------------------------------

  [Test]
  public void OwnerDrawFixed_hands_each_tab_to_DrawItem_instead_of_painting_the_caption() {
    var tabs = Pages(300, "One", "Two");
    tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
    var drawn = new List<(int Index, Rectangle Bounds, DrawItemState State)>();
    tabs.DrawItem += (_, e) => {
      drawn.Add((e.Index, e.Bounds, e.State));
      e.Graphics.DrawText($"custom {e.Index}", e.Font, e.ForeColor, e.Bounds, Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleCenter);
    };
    var canvas = Realize(tabs, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(drawn, Is.EqualTo(new[] {
        (0, new Rectangle(0, 0, 41, _Row), DrawItemState.Selected | DrawItemState.Focus), // the control holds the focus
        (1, new Rectangle(41, 0, 41, _Row), DrawItemState.None),
      }));
      Assert.That(g.DrewText("custom 1"), Is.True);
      Assert.That(g.DrewText("One"), Is.False, "the control leaves the content to the handler");
      Assert.That(g.Operations, Has.Some.StartsWith("line #FFC8C8C8"), "the tab frame is still the control's");
    });
  }

  [Test]
  public void OwnerDrawFixed_reports_the_selected_tab_as_only_Selected_while_the_window_hides_focus_cues() {
    // The shape of the docs sample (TabControl.RightAlignedTabs) that tests e.State == DrawItemState.Selected:
    // Windows sets ODS_FOCUS only once the keyboard has been used, not merely because the control has the focus.
    var tabs = Pages(300, "One", "Two");
    tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
    var states = new List<DrawItemState>();
    tabs.DrawItem += (_, e) => states.Add(e.State);
    var canvas = Realize(tabs, out var backend);
    backend.Created.OfType<HeadlessWindowPeer>().First().UICues = UICues.None;

    canvas.RaisePaint();

    Assert.That(states, Is.EqualTo(new[] { DrawItemState.Selected, DrawItemState.None }));
  }

  [Test]
  public void OwnerDrawFixed_frames_each_tab_after_its_handler_so_a_filled_background_keeps_the_frame() {
    // Windows draws the tab border after WM_DRAWITEM: e.DrawBackground() never paints over it.
    var tabs = Pages(300, "One", "Two");
    tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
    tabs.DrawItem += (_, e) => e.Graphics.FillRectangle(Color.Gray, e.Bounds);
    var canvas = Realize(tabs, out _);

    var operations = canvas.RaisePaint().Operations;

    var lastFill = operations.FindLastIndex(o => o.StartsWith("fill #FF808080"));
    var lastFrame = operations.FindLastIndex(o => o.StartsWith("line #FFC8C8C8"));
    Assert.Multiple(() => {
      Assert.That(lastFill, Is.GreaterThanOrEqualTo(0), "the handler filled its tab");
      Assert.That(lastFrame, Is.GreaterThan(lastFill), "the frame is drawn over the handler's fill");
    });
  }

  [Test]
  public void DrawItem_is_not_raised_in_Normal_mode() {
    var tabs = Pages(300, "One");
    var raised = 0;
    tabs.DrawItem += (_, _) => ++raised;
    var canvas = Realize(tabs, out _);

    canvas.RaisePaint();

    Assert.That(raised, Is.Zero);
  }

  /// <summary>
  /// #632: the selected tab carries <see cref="DrawItemState.Focus"/> only while the window shows focus
  /// rectangles, which Windows hides until the keyboard is used; when they appear the strip draws again.
  /// </summary>
  [Test]
  public void OwnerDrawFixed_repaints_with_Focus_when_the_window_starts_showing_focus_cues() {
    var tabs = Pages(300, "One", "Two");
    tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
    var states = new List<DrawItemState>();
    tabs.DrawItem += (_, e) => states.Add(e.State);
    var canvas = Realize(tabs, out var backend);
    var window = backend.Created.OfType<HeadlessWindowPeer>().First();
    window.UICues = UICues.None;
    canvas.RaisePaint();
    var hidden = states.ToArray();
    var invalidated = canvas.InvalidateCount;
    states.Clear();

    window.FireUICuesChanged(UICues.ShowFocus);
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(hidden, Is.EqualTo(new[] { DrawItemState.Selected, DrawItemState.None }), "hidden cues: selected only");
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(invalidated), "the change asks for a repaint");
      Assert.That(states, Is.EqualTo(new[] { DrawItemState.Selected | DrawItemState.Focus, DrawItemState.None }));
    });
  }

  // --- Tooltips ----------------------------------------------------------------------------------

  [Test]
  public void Given_ShowToolTips_when_the_pointer_rests_on_a_tab_then_its_tip_shows() {
    var tabs = Pages(300, "One", "Two");
    tabs.ShowToolTips = true;
    tabs.TabPages[1].ToolTipText = "the second page";
    var canvas = Realize(tabs, out var backend);
    canvas.RaisePaint();

    canvas.RaiseMouseMove(50, 10);
    backend.Timers.Single().FireTick();

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.RaisePaint().DrewText("the second page"), Is.True);
    });
  }

  [Test]
  public void Without_ShowToolTips_a_tab_tip_never_arms() {
    var tabs = Pages(300, "One", "Two");
    tabs.TabPages[1].ToolTipText = "the second page";
    var canvas = Realize(tabs, out var backend);
    canvas.RaisePaint();

    canvas.RaiseMouseMove(50, 10);

    Assert.That(backend.Timers, Is.Empty);
  }

  [Test]
  public void Pressing_or_leaving_hides_the_tab_tip() {
    var tabs = Pages(300, "One", "Two");
    tabs.ShowToolTips = true;
    tabs.TabPages[1].ToolTipText = "the second page";
    var canvas = Realize(tabs, out var backend);
    canvas.RaisePaint();
    canvas.RaiseMouseMove(50, 10);
    backend.Timers.Single().FireTick();
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();

    canvas.RaiseMouseLeave();

    Assert.That(popup.IsShown, Is.False);
  }

  [Test]
  public void Defaults_match_Windows_Forms() {
    var tabs = new TabControl();
    Assert.Multiple(() => {
      Assert.That(tabs.Multiline, Is.False);
      Assert.That(tabs.HotTrack, Is.False);
      Assert.That(tabs.ShowToolTips, Is.False);
      Assert.That(tabs.SizeMode, Is.EqualTo(TabSizeMode.Normal));
      Assert.That(tabs.DrawMode, Is.EqualTo(TabDrawMode.Normal));
      Assert.That(tabs.ItemSize, Is.EqualTo(Size.Empty));
      Assert.That(new TabPage().ToolTipText, Is.Empty);
    });
  }

  [Test]
  public void Given_pages_added_and_removed_Then_TabCount_follows_TabPages() {
    var tabs = new TabControl();
    Assert.That(tabs.TabCount, Is.Zero);
    tabs.TabPages.Add(new TabPage("One"));
    tabs.TabPages.Add(new TabPage("Two"));
    Assert.That(tabs.TabCount, Is.EqualTo(2));
    tabs.TabPages.Remove(tabs.TabPages[0]);
    Assert.That(tabs.TabCount, Is.EqualTo(1));
  }
}
