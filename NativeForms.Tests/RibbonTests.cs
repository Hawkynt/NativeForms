using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Ribbon"/> must lay its <see cref="RibbonGroup"/>s out side by side under the tab strip —
/// large items filling the group height, small ones stacked three to a column — collapse groups into
/// drop-down buttons once the width runs out, fold the whole group area away when
/// <see cref="Ribbon.Minimized"/>, and host real controls whose peers follow the selected tab.
/// </summary>
[TestFixture]
internal sealed class RibbonTests {
  // DefaultTheme row height 22 + 4px tab chrome; RecordingGraphics measures 7px per character.
  private const int _TabStrip = 26;
  private const int _GroupTop = _TabStrip;
  private const int _ContentHeight = 70;  // 94 group area - 16 caption strip - 2*4 padding
  private const int _RowHeight = 23;      // 70 / 3 stacked rows

  private static HeadlessCanvasPeer Realize(Ribbon ribbon, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 400) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  /// <summary>A Home tab with a Clipboard group (one large + three small) and a Font group (two small).</summary>
  private static Ribbon HomeAndInsert(out RibbonGroup clipboard, out RibbonGroup font, out RibbonTab insert) {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    clipboard = new RibbonGroup("Clipboard");
    clipboard.Items.AddRange(
        new RibbonButton("Paste"),
        new RibbonButton("Cut", RibbonItemSize.Small),
        new RibbonButton("Copy", RibbonItemSize.Small),
        new RibbonButton("Format", RibbonItemSize.Small));
    font = new RibbonGroup("Font");
    font.Items.AddRange(
        new RibbonToggleButton("Bold", RibbonItemSize.Small),
        new RibbonToggleButton("Italic", RibbonItemSize.Small));
    home.Groups.AddRange(clipboard, font);

    insert = new RibbonTab("Insert");
    var tables = new RibbonGroup("Tables");
    tables.Items.Add(new RibbonButton("Table"));
    insert.Groups.Add(tables);

    ribbon.Tabs.AddRange(home, insert);
    return ribbon;
  }

  [Test]
  public void The_first_tab_added_becomes_the_selected_one() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    Realize(ribbon, out _);

    Assert.Multiple(() => {
      Assert.That(ribbon.SelectedIndex, Is.Zero);
      Assert.That(ribbon.SelectedTab!.Text, Is.EqualTo("Home"));
      Assert.That(ribbon.TabStripHeight, Is.EqualTo(_TabStrip));
    });
  }

  [Test]
  public void Groups_are_laid_out_side_by_side_under_the_tab_strip() {
    var ribbon = HomeAndInsert(out var clipboard, out var font, out _);
    Realize(ribbon, out _);

    // Clipboard: a 44px large column plus a 70px small column = 114 content + 8 padding.
    // Font: a single 70px small column + 8 padding = 78, starting after a 2px gap.
    Assert.Multiple(() => {
      Assert.That(clipboard.Bounds, Is.EqualTo(new Rectangle(0, _GroupTop, 122, 94)));
      Assert.That(font.Bounds, Is.EqualTo(new Rectangle(124, _GroupTop, 78, 94)));
      Assert.That(clipboard.IsCollapsed, Is.False);
      Assert.That(font.IsCollapsed, Is.False);
    });
  }

  [Test]
  public void A_large_item_fills_the_group_height_and_small_items_stack_three_per_column() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var canvas = Realize(ribbon, out _);
    var clicked = new List<string>();
    for (var i = 0; i < clipboard.Items.Count; ++i) {
      var item = clipboard.Items[i];
      item.Click += (_, _) => clicked.Add(item.Text);
    }

    // The large column spans x 4..48 over the full 70px content height.
    canvas.RaiseMouseDown(20, _GroupTop + 4 + (_ContentHeight / 2));
    canvas.RaiseMouseUp(20, _GroupTop + 4 + (_ContentHeight / 2));

    // The small column starts at x 48; its three rows are 23px each from y 30.
    canvas.RaiseMouseDown(60, _GroupTop + 4 + (_RowHeight / 2));
    canvas.RaiseMouseUp(60, _GroupTop + 4 + (_RowHeight / 2));
    canvas.RaiseMouseDown(60, _GroupTop + 4 + _RowHeight + (_RowHeight / 2));
    canvas.RaiseMouseUp(60, _GroupTop + 4 + _RowHeight + (_RowHeight / 2));
    canvas.RaiseMouseDown(60, _GroupTop + 4 + (2 * _RowHeight) + (_RowHeight / 2));
    canvas.RaiseMouseUp(60, _GroupTop + 4 + (2 * _RowHeight) + (_RowHeight / 2));

    Assert.That(clicked, Is.EqualTo(new[] { "Paste", "Cut", "Copy", "Format" }));
  }

  // --- Shortcut keys -----------------------------------------------------------------------------

  /// <summary>A form with a ribbon and a focusable check box, realized, with the box focused.</summary>
  private static (Form Form, CheckBox Box, HeadlessBackend Backend) FormWith(Ribbon ribbon) {
    var form = new Form { Bounds = new(0, 0, 800, 400) };
    var box = new CheckBox { Bounds = new(0, 200, 100, 20) };
    form.Controls.Add(ribbon);
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    box.Focus();
    return (form, box, backend);
  }

  private static void Press(HeadlessBackend backend, Control focused, Keys key, KeyModifiers modifiers)
    => ((HeadlessCanvasPeer)focused.Peer!).RaiseKeyDown(key, modifiers);

  [Test]
  public void A_shortcut_clicks_its_ribbon_item_form_wide_from_the_focused_control() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var clicks = 0;
    var paste = (RibbonItem)clipboard.Items[0];
    paste.ShortcutKeys = Keys.Control | Keys.V;
    paste.Click += (_, _) => ++clicks;
    var (_, box, backend) = FormWith(ribbon);

    Press(backend, box, Keys.V, KeyModifiers.Control);

    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void A_shortcut_on_a_tab_that_is_not_showing_still_fires() {
    var ribbon = HomeAndInsert(out _, out _, out var insert);
    var picture = new RibbonButton("Picture") { ShortcutKeys = Keys.Control | Keys.Shift | Keys.P };
    var clicks = 0;
    picture.Click += (_, _) => ++clicks;
    var group = new RibbonGroup("Illustrations");
    group.Items.Add(picture);
    insert.Groups.Add(group);
    var (_, box, backend) = FormWith(ribbon);

    Press(backend, box, Keys.P, KeyModifiers.Control | KeyModifiers.Shift);

    Assert.That(ribbon.SelectedTab?.Text, Is.EqualTo("Home"), "precondition: Insert is not the tab on show");
    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void A_quick_access_shortcut_fires() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var back = new RibbonButton("Back") { ShortcutKeys = Keys.Alt | Keys.Left };
    var clicks = 0;
    back.Click += (_, _) => ++clicks;
    ribbon.QuickAccessItems.Add(back);
    var (_, box, backend) = FormWith(ribbon);

    Press(backend, box, Keys.Left, KeyModifiers.Alt);

    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void A_disabled_or_hidden_item_does_not_take_its_shortcut() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var clicks = 0;
    var cut = (RibbonItem)clipboard.Items[1];
    cut.ShortcutKeys = Keys.Control | Keys.X;
    cut.Enabled = false;
    cut.Click += (_, _) => ++clicks;
    var copy = (RibbonItem)clipboard.Items[2];
    copy.ShortcutKeys = Keys.Control | Keys.C;
    copy.Visible = false;
    copy.Click += (_, _) => ++clicks;
    var (_, box, backend) = FormWith(ribbon);

    Press(backend, box, Keys.X, KeyModifiers.Control);
    Press(backend, box, Keys.C, KeyModifiers.Control);

    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void A_shortcut_on_a_hidden_contextual_tab_does_not_fire_until_the_tab_shows() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var tools = new RibbonContextualTabGroup("Picture Tools", Color.Orange) { Visible = false };
    var format = new RibbonTab("Format");
    var crop = new RibbonButton("Crop") { ShortcutKeys = Keys.Control | Keys.K };
    var clicks = 0;
    crop.Click += (_, _) => ++clicks;
    var group = new RibbonGroup("Size");
    group.Items.Add(crop);
    format.Groups.Add(group);
    ribbon.Tabs.Add(format);
    tools.Add(format);
    ribbon.ContextualTabGroups.Add(tools);
    var (_, box, backend) = FormWith(ribbon);

    Press(backend, box, Keys.K, KeyModifiers.Control);
    Assert.That(clicks, Is.Zero, "the contextual tab is not on show");

    tools.Visible = true;
    Press(backend, box, Keys.K, KeyModifiers.Control);
    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void A_toggle_shortcut_flips_the_toggle() {
    var ribbon = HomeAndInsert(out _, out var font, out _);
    var bold = new RibbonToggleButton("Bold", RibbonItemSize.Small) { ShortcutKeys = Keys.Control | Keys.B };
    font.Items.Add(bold);
    var (_, box, backend) = FormWith(ribbon);

    Press(backend, box, Keys.B, KeyModifiers.Control);

    Assert.That(bold.Checked, Is.True);
  }

  [Test]
  public void A_caption_change_keeps_the_shortcut() {
    // The chord shares a lazily allocated slot with the caption-wrap cache; re-measuring must not drop it.
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var paste = (RibbonItem)clipboard.Items[0];
    paste.ShortcutKeys = Keys.Control | Keys.V;
    var clicks = 0;
    paste.Click += (_, _) => ++clicks;
    var (_, box, backend) = FormWith(ribbon);

    paste.Text = "Paste special with a much longer caption";
    Press(backend, box, Keys.V, KeyModifiers.Control);

    Assert.That((paste.ShortcutKeys, clicks), Is.EqualTo((Keys.Control | Keys.V, 1)));
  }

  [Test]
  public void An_unregistered_chord_is_left_alone() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var clicks = 0;
    ((RibbonItem)clipboard.Items[0]).Click += (_, _) => ++clicks;
    var (_, box, backend) = FormWith(ribbon);

    Press(backend, box, Keys.Q, KeyModifiers.Control);

    Assert.That(clicks, Is.Zero, "Keys.None on every item registers nothing");
  }

  [Test]
  public void A_ribbon_button_runs_its_command() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var canvas = Realize(ribbon, out _);
    var runs = 0;
    clipboard.Items[0].Command = new RelayCommand(() => ++runs);

    canvas.RaiseMouseDown(20, _GroupTop + 4 + (_ContentHeight / 2));
    canvas.RaiseMouseUp(20, _GroupTop + 4 + (_ContentHeight / 2));

    Assert.That(runs, Is.EqualTo(1));
  }

  [Test]
  public void A_command_that_cannot_execute_greys_its_item_out_and_swallows_the_click() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var canvas = Realize(ribbon, out _);
    var runs = 0;
    clipboard.Items[0].Command = new RelayCommand(() => ++runs, () => false);

    canvas.RaiseMouseDown(20, _GroupTop + 4 + (_ContentHeight / 2));
    canvas.RaiseMouseUp(20, _GroupTop + 4 + (_ContentHeight / 2));

    Assert.Multiple(() => {
      Assert.That(clipboard.Items[0].Enabled, Is.False);
      Assert.That(runs, Is.Zero);
    });
  }

  [Test]
  public void A_toggle_button_latches_and_reports_the_change() {
    var ribbon = HomeAndInsert(out _, out var font, out _);
    var canvas = Realize(ribbon, out _);
    var bold = (RibbonToggleButton)font.Items[0];
    var changes = 0;
    bold.CheckedChanged += (_, _) => ++changes;

    // Font's first small row sits at x 124..202, y 30..53.
    canvas.RaiseMouseDown(150, _GroupTop + 4 + (_RowHeight / 2));
    canvas.RaiseMouseUp(150, _GroupTop + 4 + (_RowHeight / 2));

    Assert.Multiple(() => {
      Assert.That(bold.Checked, Is.True);
      Assert.That(changes, Is.EqualTo(1));
    });

    canvas.RaiseMouseDown(150, _GroupTop + 4 + (_RowHeight / 2));
    canvas.RaiseMouseUp(150, _GroupTop + 4 + (_RowHeight / 2));

    Assert.That(bold.Checked, Is.False);
  }

  [Test]
  public void Clicking_a_tab_header_switches_tabs_and_raises_the_event_once() {
    var ribbon = HomeAndInsert(out _, out _, out var insert);
    var canvas = Realize(ribbon, out _);
    var changes = 0;
    ribbon.SelectedIndexChanged += (_, _) => ++changes;

    // "Home" is 4 chars → 28 + 24 padding = 52px wide, so x = 60 lands on "Insert".
    canvas.RaiseMouseDown(60, _TabStrip / 2);

    Assert.Multiple(() => {
      Assert.That(ribbon.SelectedIndex, Is.EqualTo(1));
      Assert.That(ribbon.SelectedTab, Is.SameAs(insert));
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void Arrow_keys_and_control_tab_switch_tabs() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out _);

    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(ribbon.SelectedIndex, Is.EqualTo(1));

    canvas.RaiseKeyDown(Keys.Left);
    Assert.That(ribbon.SelectedIndex, Is.Zero);

    canvas.RaiseKeyDown(Keys.Tab, KeyModifiers.Control);
    Assert.That(ribbon.SelectedIndex, Is.EqualTo(1), "Ctrl+Tab wraps forward");

    canvas.RaiseKeyDown(Keys.Tab, KeyModifiers.Control);
    Assert.That(ribbon.SelectedIndex, Is.Zero, "and wraps around the end");
  }

  [Test]
  public void A_group_that_no_longer_fits_collapses_into_its_drop_down_button() {
    var ribbon = HomeAndInsert(out var clipboard, out var font, out _);
    Realize(ribbon, out _);

    // 122 + 2 + 78 + 2 = 204px of groups; 200 forces exactly the rightmost one to fold.
    ribbon.Width = 200;

    Assert.Multiple(() => {
      Assert.That(font.IsCollapsed, Is.True, "Office folds the rightmost group first");
      Assert.That(font.Bounds.Width, Is.EqualTo(68));
      Assert.That(clipboard.IsCollapsed, Is.False, "the leading group still fits");
    });
  }

  [Test]
  public void A_collapsed_group_keeps_room_for_a_caption_wider_than_its_button() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    var first = new RibbonGroup("Clipboard");
    first.Items.Add(new RibbonButton("Paste"));
    var wide = new RibbonGroup("Controls A to K"); // 15 chars at 7 px: wider than the 68 px button
    wide.Items.AddRange(Enumerable.Range(0, 12).Select(i => (ToolStripItem)new RibbonButton("Item " + i, RibbonItemSize.Small)).ToArray());
    home.Groups.AddRange(first, wide);
    ribbon.Tabs.Add(home);
    Realize(ribbon, out _);

    ribbon.Width = 200;

    Assert.Multiple(() => {
      Assert.That(wide.IsCollapsed, Is.True);
      Assert.That(wide.Bounds.Width, Is.EqualTo((15 * 7) + (2 * 4)), "the caption plus the group padding");
    });
  }

  [Test]
  public void Widening_the_ribbon_again_unfolds_the_collapsed_group() {
    var ribbon = HomeAndInsert(out _, out var font, out _);
    Realize(ribbon, out _);
    ribbon.Width = 200;
    Assert.That(font.IsCollapsed, Is.True);

    ribbon.Width = 600;

    Assert.Multiple(() => {
      Assert.That(font.IsCollapsed, Is.False);
      Assert.That(font.Bounds.Width, Is.EqualTo(78));
    });
  }

  [Test]
  public void Minimizing_folds_the_group_area_away_and_leaves_the_tabs() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out _);
    var changes = 0;
    ribbon.MinimizedChanged += (_, _) => ++changes;

    ribbon.Minimized = true;

    Assert.Multiple(() => {
      Assert.That(ribbon.GroupAreaHeight, Is.Zero);
      Assert.That(changes, Is.EqualTo(1));
    });

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.DrewText("Home"), Is.True, "the tab strip survives");
      Assert.That(g.DrewText("Paste"), Is.False, "the group area does not paint while minimized");
    });
  }

  [Test]
  public void A_hosted_control_is_parented_positioned_and_shown_with_its_tab() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var combo = new ComboBox();
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Styles");
    group.Items.Add(new RibbonHostItem(combo) { HostWidth = 120 });
    home.Groups.Add(group);
    var other = new RibbonTab("Insert");
    other.Groups.Add(new RibbonGroup("Tables"));
    ribbon.Tabs.AddRange(home, other);

    Realize(ribbon, out _);

    Assert.Multiple(() => {
      Assert.That(combo.Parent, Is.SameAs(ribbon), "the ribbon adopts the hosted control");
      Assert.That(combo.Bounds.Width, Is.EqualTo(120));
      Assert.That(combo.Bounds.Y, Is.EqualTo(_GroupTop + 4));
      Assert.That(combo.Visible, Is.True);
    });

    ribbon.SelectedIndex = 1;
    Assert.That(combo.Visible, Is.False, "its tab is no longer selected");

    ribbon.SelectedIndex = 0;
    Assert.That(combo.Visible, Is.True, "and it comes back with its tab");
  }

  [Test]
  public void Minimizing_takes_the_hosted_controls_with_it() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var combo = new ComboBox();
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Styles");
    group.Items.Add(new RibbonHostItem(combo) { HostWidth = 120 });
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    Realize(ribbon, out _);

    ribbon.Minimized = true;
    Assert.That(combo.Visible, Is.False);

    ribbon.Minimized = false;
    Assert.That(combo.Visible, Is.True);
  }

  [Test]
  public void The_minimized_flyout_does_not_re_parent_a_hosted_control() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var combo = new ComboBox();
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Styles");
    group.Items.Add(new RibbonHostItem(combo) { HostWidth = 120 });
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    var canvas = Realize(ribbon, out _);

    ribbon.Minimized = true;
    Assert.That(combo.Visible, Is.False);

    // Clicking the Home tab while minimized floats the flyout; the hosted control stays hidden —
    // the flyout paints a placeholder glyph rather than moving the live control into the popup.
    canvas.RaiseMouseDown(20, _TabStrip / 2);

    Assert.That(combo.Visible, Is.False);
  }

  [Test]
  public void A_resize_that_collapses_a_group_takes_its_hosted_control_off_screen() {
    // The regression this guards was invisible to a property assertion: Visible asks the veto
    // live and so reported false the moment the group collapsed, while the peer was never told
    // and the widget stayed painted at its old place, spilling outside the narrowed ribbon. The
    // peer's own flag is the only witness that agrees with the pixels.
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var combo = new ComboBox();
    var home = new RibbonTab("Home");
    var clipboard = new RibbonGroup("Clipboard");
    clipboard.Items.AddRange(
        new RibbonButton("Paste"),
        new RibbonButton("Cut", RibbonItemSize.Small),
        new RibbonButton("Copy", RibbonItemSize.Small),
        new RibbonButton("Format", RibbonItemSize.Small));
    var styles = new RibbonGroup("Styles");
    styles.Items.Add(new RibbonHostItem(combo) { HostWidth = 120 });
    home.Groups.AddRange(clipboard, styles);
    ribbon.Tabs.Add(home);

    Realize(ribbon, out var backend);
    var comboPeer = backend.Created.OfType<HeadlessCanvasPeer>().Last();
    Assert.That(comboPeer.Visible, Is.True, "the hosted combo starts on screen");

    ribbon.Width = 200; // forces the Styles group to fold into its drop-down button

    Assert.Multiple(() => {
      Assert.That(styles.IsCollapsed, Is.True);
      Assert.That(comboPeer.Visible, Is.False, "the peer, not just the property, must go down");
      Assert.That(combo.Visible, Is.False);
    });

    ribbon.Width = 600;

    Assert.Multiple(() => {
      Assert.That(styles.IsCollapsed, Is.False);
      Assert.That(comboPeer.Visible, Is.True, "and must come back with the width");
    });
  }

  [Test]
  public void Item_width_cache_refreshes_when_a_caption_changes() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    var canvas = Realize(ribbon, out _);
    var clicked = new List<string>();
    for (var i = 0; i < clipboard.Items.Count; ++i) {
      var item = clipboard.Items[i];
      item.Click += (_, _) => clicked.Add(item.Text);
    }

    // The large "Paste" column is 44px wide, so x = 50 lands in the small column beside it.
    canvas.RaiseMouseDown(50, _GroupTop + 4 + (_RowHeight / 2));
    canvas.RaiseMouseUp(50, _GroupTop + 4 + (_RowHeight / 2));
    Assert.That(clicked, Is.EqualTo(new[] { "Cut" }));

    // Widening the large caption to 12 chars pushes that column out to 92px, so the same x now
    // falls inside the large item — which only happens if the cached width was dropped.
    clipboard.Items[0].Text = "Paste Special";
    canvas.RaiseMouseDown(50, _GroupTop + 4 + (_RowHeight / 2));
    canvas.RaiseMouseUp(50, _GroupTop + 4 + (_RowHeight / 2));

    Assert.That(clicked, Is.EqualTo(new[] { "Cut", "Paste Special" }));
  }

  [Test]
  public void Groups_and_items_paint_their_captions() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Home"), Is.True);
      Assert.That(g.DrewText("Insert"), Is.True);
      Assert.That(g.DrewText("Clipboard"), Is.True, "the group caption strip");
      Assert.That(g.DrewText("Paste"), Is.True);
      Assert.That(g.DrewText("Format"), Is.True);
      Assert.That(g.DrewText("Table"), Is.False, "the unselected tab's items stay unpainted");
    });
  }

  [Test]
  public void Minimizing_shrinks_the_control_to_the_tab_strip_and_restores_it() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    Realize(ribbon, out _);
    var heights = new List<int>();
    ribbon.PreferredHeightChanged += (_, _) => heights.Add(ribbon.PreferredHeight);

    ribbon.Minimized = true;
    Assert.Multiple(() => {
      Assert.That(ribbon.Height, Is.EqualTo(_TabStrip), "the control collapses onto its strip");
      Assert.That(ribbon.PreferredHeight, Is.EqualTo(_TabStrip));
    });

    ribbon.Minimized = false;
    Assert.Multiple(() => {
      Assert.That(ribbon.Height, Is.EqualTo(120), "and grows back to the height it was minimized from");
      Assert.That(ribbon.PreferredHeight, Is.EqualTo(120));
      Assert.That(heights, Is.EqualTo(new[] { _TabStrip, 120 }), "each toggle announces the new preferred height");
    });
  }

  [Test]
  public void Double_clicking_a_tab_toggles_minimized() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out _);

    // Two quick presses on the same tab header read as a double-click.
    canvas.RaiseMouseDown(20, _TabStrip / 2);
    canvas.RaiseMouseDown(20, _TabStrip / 2);

    Assert.Multiple(() => {
      Assert.That(ribbon.Minimized, Is.True);
      Assert.That(ribbon.Height, Is.EqualTo(_TabStrip));
    });
  }

  [Test]
  public void Double_clicking_a_tab_while_minimized_restores_it() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out _);
    ribbon.Minimized = true;

    canvas.RaiseMouseDown(20, _TabStrip / 2);
    canvas.RaiseMouseDown(20, _TabStrip / 2);

    Assert.Multiple(() => {
      Assert.That(ribbon.Minimized, Is.False);
      Assert.That(ribbon.Height, Is.EqualTo(120));
    });
  }

  [Test]
  public void A_tab_click_while_minimized_opens_a_flyout_under_the_strip() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out var backend);
    ribbon.Minimized = true;

    // A single press on the Insert header selects it and floats its groups under the strip.
    canvas.RaiseMouseDown(60, _TabStrip / 2);

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    Assert.Multiple(() => {
      Assert.That(ribbon.SelectedIndex, Is.EqualTo(1));
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.ShowCalls.Single().Location, Is.EqualTo(new Point(0, _TabStrip)), "anchored right under the strip");
      Assert.That(popup.ShowCalls.Single().Size, Is.EqualTo(new Size(600, 120 - _TabStrip)), "full width, a whole group area tall");
    });
  }

  [Test]
  public void Activating_an_item_in_the_flyout_fires_it_and_closes_the_flyout() {
    var ribbon = HomeAndInsert(out _, out _, out var insert);
    var canvas = Realize(ribbon, out var backend);
    var fired = 0;
    insert.Groups[0].Items[0].Click += (_, _) => ++fired;

    ribbon.Minimized = true;
    canvas.RaiseMouseDown(60, _TabStrip / 2); // select Insert, open its flyout
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();

    // The large "Table" item fills the first column of the only group.
    popup.RaiseMouseDown(20, _ContentHeight / 2);

    Assert.Multiple(() => {
      Assert.That(fired, Is.EqualTo(1), "the flyout item runs");
      Assert.That(popup.IsShown, Is.False, "and the flyout closes behind it");
    });
  }

  [Test]
  public void A_dismissed_flyout_closes_without_firing_anything() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out var backend);
    ribbon.Minimized = true;
    canvas.RaiseMouseDown(60, _TabStrip / 2);
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();

    popup.FireDismiss();

    Assert.That(popup.IsShown, Is.False);
  }

  [Test]
  public void A_ribbon_grid_button_opens_a_picker_and_reports_the_chosen_size() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Tables");
    var table = new RibbonGridButton("Table") { MaxColumns = 10, MaxRows = 8 };
    group.Items.Add(table);
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    var canvas = Realize(ribbon, out var backend);
    var committed = default((int Rows, int Columns)?);
    table.RangeSelected += (_, e) => committed = (e.Rows, e.Columns);

    // Click the large Table button; a grid popup opens under its group.
    canvas.RaiseMouseDown(20, _GroupTop + 4 + (_ContentHeight / 2));
    canvas.RaiseMouseUp(20, _GroupTop + 4 + (_ContentHeight / 2));
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    Assert.That(popup.IsShown, Is.True);

    // Grid cell (column 2, row 1): centres at 6 + (n-1)*18 + 9.
    popup.RaiseMouseDown(6 + 18 + 9, 6 + 9);

    Assert.That(committed, Is.EqualTo((1, 2)));
  }

  [Test]
  public void Removing_a_tab_drops_its_hosted_controls_and_moves_the_selection() {
    var ribbon = HomeAndInsert(out _, out _, out var insert);
    Realize(ribbon, out _);
    ribbon.SelectedIndex = 1;

    ribbon.Tabs.Remove(insert);

    Assert.Multiple(() => {
      Assert.That(ribbon.Tabs, Has.Count.EqualTo(1));
      Assert.That(ribbon.SelectedIndex, Is.Zero);
    });
  }

  // --- Quick Access Toolbar ----------------------------------------------------------------------

  [Test]
  public void Clicking_a_quick_access_button_at_the_right_of_the_strip_runs_it() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    var save = new RibbonButton("Save");
    var undo = new RibbonButton("Undo");
    var saves = 0;
    var undos = 0;
    save.Click += (_, _) => ++saves;
    undo.Click += (_, _) => ++undos;
    ribbon.QuickAccessItems.AddRange(save, undo);
    var canvas = Realize(ribbon, out _);
    canvas.RaisePaint();

    // Two 22 px buttons right-aligned in a 600 px strip: Save at [556,578), Undo at [578,600).
    canvas.RaiseMouseDown(567, _TabStrip / 2);
    canvas.RaiseMouseDown(589, _TabStrip / 2);

    Assert.Multiple(() => {
      Assert.That(saves, Is.EqualTo(1));
      Assert.That(undos, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_quick_access_button_paints_its_icon() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    using var images = new ImageList(16);
    var save = new RibbonButton("Save") { ImageList = images, ImageIndex = images.Add(new int[256]) };
    ribbon.QuickAccessItems.Add(save);
    var canvas = Realize(ribbon, out _);

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("image 16x16")), Is.True);
  }

  // --- Two-line large captions -------------------------------------------------------------------

  [Test]
  public void A_long_large_caption_wraps_onto_two_balanced_lines_and_stays_compact() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Edit");
    var wide = new RibbonButton("Paste Special Formatting"); // 24 chars — far past the wrap cap
    group.Items.Add(wide);
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    var canvas = Realize(ribbon, out var backend);
    canvas.RaisePaint();

    var font = backend.Theme.DefaultFont;
    var (line1, line2, width) = wide.WrapLarge(backend, font, 60);

    Assert.Multiple(() => {
      Assert.That(line2, Is.Not.Null, "the long caption wrapped");
      Assert.That($"{line1} {line2}", Is.EqualTo("Paste Special Formatting"), "no words are lost");
      Assert.That(width, Is.LessThan(wide.TextWidth(backend, font)), "the wrapped column is narrower than one line");
    });
  }

  [Test]
  public void A_short_large_caption_stays_on_one_line() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Edit");
    var paste = new RibbonButton("Paste");
    group.Items.Add(paste);
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    var canvas = Realize(ribbon, out var backend);
    canvas.RaisePaint();

    var (line1, line2, _) = paste.WrapLarge(backend, backend.Theme.DefaultFont, 60);

    Assert.Multiple(() => {
      Assert.That(line1, Is.EqualTo("Paste"));
      Assert.That(line2, Is.Null, "a caption within the cap is not wrapped");
    });
  }

  // --- Contextual tab groups ---------------------------------------------------------------------

  private static Ribbon WithContextualTools(out RibbonContextualTabGroup tools, out RibbonTab design) {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    design = new RibbonTab("Design");
    ribbon.Tabs.Add(design);
    tools = new RibbonContextualTabGroup("Table Tools", Color.FromArgb(0xFF, 0x00, 0x80, 0x00));
    ribbon.ContextualTabGroups.Add(tools);
    tools.Add(design);
    return ribbon;
  }

  [Test]
  public void A_hidden_contextual_tab_is_not_hit_tested_in_the_strip() {
    var ribbon = WithContextualTools(out var tools, out _);
    var canvas = Realize(ribbon, out _);
    canvas.RaisePaint();
    Assert.That(tools.Visible, Is.False, "contextual groups start hidden");

    // "Home" is 4 chars: 2*12 padding + 4*7 = 52 px; x=60 is past it, where "Design" would sit.
    canvas.RaiseMouseDown(60, _TabStrip / 2);

    Assert.That(ribbon.SelectedIndex, Is.Zero, "the hidden Design tab cannot be selected by a click");
  }

  [Test]
  public void Showing_a_contextual_group_reveals_its_tab_for_selection() {
    var ribbon = WithContextualTools(out var tools, out var design);
    var canvas = Realize(ribbon, out _);

    tools.Visible = true;
    canvas.RaisePaint();
    canvas.RaiseMouseDown(60, _TabStrip / 2);

    Assert.Multiple(() => {
      Assert.That(ribbon.SelectedTab, Is.SameAs(design));
      Assert.That(design.IsStripVisible, Is.True);
    });
  }

  [Test]
  public void Hiding_a_contextual_group_that_holds_the_selection_falls_back_to_a_visible_tab() {
    var ribbon = WithContextualTools(out var tools, out var design);
    Realize(ribbon, out _);
    tools.Visible = true;
    ribbon.SelectedTab = design;
    Assert.That(ribbon.SelectedTab, Is.SameAs(design));

    tools.Visible = false;

    Assert.That(ribbon.SelectedIndex, Is.Zero, "selection falls back to the Home tab");
  }

  [Test]
  public void A_visible_contextual_tab_paints_its_group_colour_marker() {
    var ribbon = WithContextualTools(out var tools, out _);
    tools.Visible = true;
    var canvas = Realize(ribbon, out _);

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("fill #FF008000")), Is.True, "the Design tab wears the green marker");
  }

  [Test]
  public void A_disabled_quick_access_button_ignores_a_click() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    var save = new RibbonButton("Save") { Enabled = false };
    var clicks = 0;
    save.Click += (_, _) => ++clicks;
    ribbon.QuickAccessItems.Add(save);
    var canvas = Realize(ribbon, out _);
    canvas.RaisePaint();

    canvas.RaiseMouseDown(600 - 11, _TabStrip / 2); // the single button, right-aligned

    Assert.That(clicks, Is.Zero);
  }

  // --- Natural height ---------------------------------------------------------------------------

  /// <summary>A group whose large item wraps onto two caption lines, beside three stacked small items.</summary>
  private static Ribbon TallestContent(int height) {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, height) };
    var home = new RibbonTab("Home");
    var organize = new RibbonGroup("Organize");
    organize.Items.AddRange(
        new RibbonButton("New Folder"), // 70px of text against a 60px caption: wraps onto two lines
        new RibbonButton("Rename", RibbonItemSize.Small),
        new RibbonButton("Delete", RibbonItemSize.Small),
        new RibbonButton("Invert", RibbonItemSize.Small));
    home.Groups.Add(organize);
    ribbon.Tabs.Add(home);
    return ribbon;
  }

  [Test]
  public void The_natural_height_is_the_strip_the_group_padding_the_caption_and_the_tallest_column() {
    var ribbon = TallestContent(50);
    Realize(ribbon, out _);

    // Headless: row 22, text line 16. Three small rows need 66; a large item needs its 32px icon
    // with a 2px inset above and a 2px gap below (36), two 16px caption lines and a 2px foot: 70.
    // Caption strip 16.
    Assert.That(ribbon.NaturalHeight, Is.EqualTo(_TabStrip + (2 * 4) + 16 + 70));
  }

  [Test]
  public void At_its_natural_height_no_item_text_runs_into_the_group_captions() {
    var ribbon = TallestContent(50);
    var canvas = Realize(ribbon, out _);
    ribbon.Height = ribbon.NaturalHeight;

    var g = canvas.RaisePaint();

    var group = ribbon.SelectedTab!.Groups[0].Bounds;
    var captionTop = group.Bottom - 16 - 1;
    var items = g.TextRects.Where(t => t.Text is "New" or "Folder" or "Rename" or "Delete" or "Invert").ToList();
    Assert.Multiple(() => {
      Assert.That(items.Select(t => t.Text), Is.EquivalentTo(new[] { "New", "Folder", "Rename", "Delete", "Invert" }));
      foreach (var (text, bounds) in items)
        Assert.That(bounds.Y + Math.Min(bounds.Height, 16) <= captionTop && bounds.Height >= 16, Is.True,
            $"\"{text}\" at {bounds} has no room for a 16px line above the caption strip at {captionTop}");
      var caption = g.TextRects.Single(t => t.Text == "Organize").Bounds;
      Assert.That(caption.Height, Is.GreaterThanOrEqualTo(16), "the group caption holds a whole line");
      Assert.That(caption.Bottom, Is.LessThanOrEqualTo(ribbon.Height));
    });
  }

  [Test]
  public void A_theme_with_taller_rows_asks_for_a_taller_ribbon() {
    var ribbon = TallestContent(50);
    var backend = new HeadlessBackend { Theme = new StubTheme { RowHeight = 33 } }; // ~150% scaling
    var form = new Form { Bounds = new(0, 0, 800, 400) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);

    // Strip 33+4, three 33px rows (99) outgrow the large item (70), caption 33-6.
    Assert.That(ribbon.NaturalHeight, Is.EqualTo(37 + (2 * 4) + 27 + 99));
  }

  [Test]
  public void Without_a_backend_the_natural_height_still_leaves_room_for_the_rows() {
    var ribbon = TallestContent(50);

    Assert.That(ribbon.NaturalHeight, Is.GreaterThanOrEqualTo(_TabStrip + (3 * 22) + (2 * 4) + 16));
  }

  [Test]
  public void Realizing_announces_the_natural_height_so_a_host_can_size_to_it() {
    var ribbon = TallestContent(50);
    var announced = 0;
    ribbon.PreferredHeightChanged += (_, _) => ++announced;

    Realize(ribbon, out _);

    Assert.That(announced, Is.EqualTo(1), "before realization there is no font to measure with; afterwards there is");
  }

  [Test]
  public void A_theme_change_that_alters_the_metrics_announces_the_new_natural_height() {
    var ribbon = TallestContent(50);
    Realize(ribbon, out var backend);
    var announced = 0;
    ribbon.PreferredHeightChanged += (_, _) => ++announced;

    backend.Theme = new StubTheme { RowHeight = 33 };
    backend.FireThemeChanged();

    Assert.Multiple(() => {
      Assert.That(announced, Is.EqualTo(1));
      Assert.That(ribbon.NaturalHeight, Is.EqualTo(37 + (2 * 4) + 27 + 99));
    });
  }

  [Test]
  public void A_theme_change_that_keeps_the_metrics_announces_nothing() {
    var ribbon = TallestContent(50);
    Realize(ribbon, out var backend);
    var announced = 0;
    ribbon.PreferredHeightChanged += (_, _) => ++announced;

    backend.Theme = new StubTheme(); // new colours, same row height and font
    backend.FireThemeChanged();

    Assert.That(announced, Is.Zero);
  }

  // --- Insert at a position (#65) ------------------------------------------------------------

  [Test]
  public void Inserting_a_tab_before_the_selected_one_keeps_that_tab_selected() {
    var ribbon = new Ribbon();
    var a = new RibbonTab("A");
    var b = new RibbonTab("B");
    var c = new RibbonTab("C");
    ribbon.Tabs.AddRange(a, b);
    ribbon.SelectedTab = b;
    var changes = 0;
    ribbon.SelectedIndexChanged += (_, _) => ++changes;

    ribbon.Tabs.Insert(0, c);

    Assert.Multiple(() => {
      Assert.That(ribbon.Tabs, Is.EqualTo(new[] { c, a, b }));
      Assert.That(ribbon.SelectedTab, Is.SameAs(b));
      Assert.That(ribbon.SelectedIndex, Is.EqualTo(2));
      Assert.That(changes, Is.Zero);
      Assert.That(c.Owner, Is.SameAs(ribbon));
    });
  }

  [Test]
  public void Inserting_a_tab_after_the_selected_one_leaves_the_index_alone() {
    var ribbon = new Ribbon();
    var a = new RibbonTab("A");
    var b = new RibbonTab("B");
    var c = new RibbonTab("C");
    ribbon.Tabs.AddRange(a, b);

    ribbon.Tabs.Insert(2, c);

    Assert.Multiple(() => {
      Assert.That(ribbon.Tabs, Is.EqualTo(new[] { a, b, c }));
      Assert.That(ribbon.SelectedTab, Is.SameAs(a));
    });
  }

  [Test]
  public void Inserting_into_an_empty_ribbon_selects_the_tab() {
    var ribbon = new Ribbon();
    var a = new RibbonTab("A");

    ribbon.Tabs.Insert(0, a);

    Assert.That(ribbon.SelectedTab, Is.SameAs(a));
  }

  [TestCase(-1)]
  [TestCase(3)]
  public void Inserting_a_tab_outside_zero_to_count_throws(int index) {
    var ribbon = new Ribbon();
    ribbon.Tabs.AddRange(new RibbonTab("A"), new RibbonTab("B"));
    var c = new RibbonTab("C");

    Assert.Throws<ArgumentOutOfRangeException>(() => ribbon.Tabs.Insert(index, c));
    Assert.Multiple(() => {
      Assert.That(ribbon.Tabs, Has.Count.EqualTo(2));
      Assert.That(c.Owner, Is.Null);
    });
  }

  [Test]
  public void Inserting_null_throws() {
    var ribbon = new Ribbon();
    var tab = new RibbonTab("A");
    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => ribbon.Tabs.Insert(0, null!));
      Assert.Throws<ArgumentNullException>(() => tab.Groups.Insert(0, null!));
    });
  }

  [Test]
  public void Inserting_a_group_places_it_at_the_index() {
    var tab = new RibbonTab("A");
    var first = new RibbonGroup("First");
    var last = new RibbonGroup("Last");
    var middle = new RibbonGroup("Middle");
    tab.Groups.AddRange(first, last);

    tab.Groups.Insert(1, middle);

    Assert.Multiple(() => {
      Assert.That(tab.Groups, Is.EqualTo(new[] { first, middle, last }));
      Assert.That(middle.Owner, Is.SameAs(tab));
    });
  }

  [TestCase(-1)]
  [TestCase(2)]
  public void Inserting_a_group_outside_zero_to_count_throws(int index) {
    var tab = new RibbonTab("A");
    tab.Groups.Add(new RibbonGroup("First"));
    var group = new RibbonGroup("G");

    Assert.Throws<ArgumentOutOfRangeException>(() => tab.Groups.Insert(index, group));
    Assert.Multiple(() => {
      Assert.That(tab.Groups, Has.Count.EqualTo(1));
      Assert.That(group.Owner, Is.Null);
    });
  }

  // --- Hover tips -------------------------------------------------------------------------------

  private static HeadlessPopupPeer TipOf(HeadlessBackend backend)
    => backend.Created.OfType<HeadlessPopupPeer>().Single();

  [Test]
  public void A_quick_access_button_shows_its_tip_after_the_hover_delay() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    ribbon.QuickAccessItems.AddRange(new RibbonButton("Save") { ToolTipText = "Save (Ctrl+S)" }, new RibbonButton("&Undo"));
    var canvas = Realize(ribbon, out var backend);
    canvas.RaisePaint();

    canvas.RaiseMouseMove(567, _TabStrip / 2);
    var timer = backend.Timers.Single();
    Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { 500 }));
    timer.FireTick();
    Assert.That(TipOf(backend).RaisePaint().DrewText("Save (Ctrl+S)"), Is.True);

    canvas.RaiseMouseMove(589, _TabStrip / 2);
    Assert.That(TipOf(backend).IsShown, Is.False, "the previous tip goes with the hover");
    backend.Timers.Single().FireTick();
    Assert.That(TipOf(backend).RaisePaint().DrewText("Undo"), Is.True, "an icon-only button without a tip shows its caption");
  }

  [Test]
  public void A_group_items_tip_hides_when_the_pointer_leaves_or_presses() {
    var ribbon = HomeAndInsert(out var clipboard, out _, out _);
    clipboard.Items[0].ToolTipText = "Paste from the clipboard";
    var canvas = Realize(ribbon, out var backend);
    canvas.RaisePaint();

    canvas.RaiseMouseMove(10, _GroupTop + 20);
    backend.Timers.Single().FireTick();
    var tip = TipOf(backend);
    Assert.That(tip.RaisePaint().DrewText("Paste from the clipboard"), Is.True);

    canvas.RaiseMouseLeave();
    Assert.That(tip.IsShown, Is.False, "leaving hides the tip");

    canvas.RaiseMouseMove(10, _GroupTop + 20);
    backend.Timers.Single().FireTick();
    Assert.That(tip.IsShown, Is.True);
    canvas.RaiseMouseDown(10, _GroupTop + 20);
    Assert.That(tip.IsShown, Is.False, "a press hides the tip");
  }

  [Test]
  public void A_group_item_without_tip_text_never_arms_the_delay() {
    var ribbon = HomeAndInsert(out _, out _, out _);
    var canvas = Realize(ribbon, out var backend);
    canvas.RaisePaint();

    canvas.RaiseMouseMove(10, _GroupTop + 20);

    Assert.That(backend.Timers.Where(t => t.StartedIntervals.Contains(500)), Is.Empty);
  }
}
