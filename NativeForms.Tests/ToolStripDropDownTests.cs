using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// ToolStripDropDown and its events (#461): lazy filling in DropDownOpening/Opening, cancelable
/// opening and closing with close reasons, AutoClose, ItemClicked, the check and image margins, the
/// submenu direction, the drop shadow, and the menu bar's MenuActivate/MenuDeactivate.
/// </summary>
[TestFixture]
internal sealed class ToolStripDropDownTests {
  private static MenuStrip CreateMenu(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, params ToolStripItem[] items) {
    var strip = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    strip.Items.AddRange(items);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(100, 200);
    return strip;
  }

  private static Panel CreatePanel(ContextMenuStrip menu, out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var panel = new Panel { Bounds = new(10, 10, 200, 150), ContextMenuStrip = menu };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(400, 300);
    return panel;
  }

  private static HeadlessPopupPeer Popup(HeadlessBackend backend, int index = 0)
      => backend.Created.OfType<HeadlessPopupPeer>().ElementAt(index);

  /// <summary>The y of the middle of row <paramref name="row"/> (0-based) of a level.</summary>
  private static int RowY(HeadlessBackend backend, int row) => 1 + (row * backend.Theme.RowHeight) + (backend.Theme.RowHeight / 2);

  // --- Lazy filling -----------------------------------------------------------------------------

  [Test]
  public void Items_added_in_DropDownOpening_show_in_the_same_opening() {
    var recent = new ToolStripMenuItem("&Recent");
    recent.DropDownOpening += (_, _) => {
      recent.DropDownItems.Clear();
      recent.DropDownItems.Add(new ToolStripMenuItem("a.txt"));
      recent.DropDownItems.Add(new ToolStripMenuItem("b.txt"));
    };
    var strip = CreateMenu(out var canvas, out var backend, recent);

    canvas.RaiseMouseDown(5, 5);

    var popup = Popup(backend);
    var g = popup.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(strip.OpenIndex, Is.Zero, "an item waiting to be filled is a menu, not a command");
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.ShowCalls.Single().Size.Height, Is.EqualTo(2 + (2 * backend.Theme.RowHeight)), "measured after the handler ran");
      Assert.That(g.DrewText("a.txt") && g.DrewText("b.txt"), Is.True);
    });
  }

  [Test]
  public void A_submenu_filled_in_its_Opening_offers_its_arrow_and_opens_on_hover() {
    var more = new ToolStripMenuItem("More");
    more.DropDown.Opening += (_, _) => {
      if (more.DropDownItems.Count == 0)
        more.DropDownItems.Add(new ToolStripMenuItem("Child"));
    };
    var root = new ToolStripMenuItem("Root");
    root.DropDownItems.Add(more);
    CreateMenu(out var canvas, out var backend, root);
    canvas.RaiseMouseDown(5, 5);
    var parent = Popup(backend);
    var arrow = parent.RaisePaint().Operations.Exists(static o => o.StartsWith("fill #FF1A1A1A") && o.EndsWith(",1,7"));

    parent.RaiseMouseMove(20, RowY(backend, 0));

    Assert.Multiple(() => {
      Assert.That(arrow, Is.True, "the submenu arrow, though no child exists yet");
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Count(static p => p.IsShown), Is.EqualTo(2));
      Assert.That(Popup(backend, 1).RaisePaint().DrewText("Child"), Is.True);
    });
  }

  [Test]
  public void A_cancelled_Opening_keeps_the_drop_down_closed() {
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.Add(new ToolStripMenuItem("Open"));
    file.DropDown.Opening += (_, e) => e.Cancel = true;
    var strip = CreateMenu(out var canvas, out var backend, file);

    canvas.RaiseMouseDown(5, 5);

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty);
      Assert.That(strip.OpenIndex, Is.EqualTo(-1));
      Assert.That(file.DropDown.IsOpen, Is.False);
    });
  }

  [Test]
  public void A_drop_down_left_empty_by_its_handlers_does_not_open() {
    var menu = new ContextMenuStrip();
    var openings = 0;
    menu.Opening += (_, _) => ++openings;
    CreatePanel(menu, out var canvas, out var backend);

    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(openings, Is.EqualTo(1));
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty);
    });
  }

  // --- Event order and close reasons ------------------------------------------------------------

  [Test]
  public void Opening_and_committing_an_item_raise_the_events_in_WinForms_order() {
    var log = new List<string>();
    var file = new ToolStripMenuItem("File");
    var open = new ToolStripMenuItem("Open");
    file.DropDownItems.Add(open);
    file.DropDownOpening += (_, _) => log.Add("DropDownOpening");
    file.DropDown.Opening += (_, _) => log.Add("Opening");
    file.DropDown.Opened += (_, _) => log.Add("Opened");
    file.DropDownOpened += (_, _) => log.Add("DropDownOpened");
    file.DropDown.ItemClicked += (_, e) => log.Add($"ItemClicked {e.ClickedItem.Text}");
    file.DropDownItemClicked += (_, e) => log.Add($"DropDownItemClicked {e.ClickedItem.Text}");
    file.DropDown.Closing += (_, e) => log.Add($"Closing {e.CloseReason}");
    file.DropDown.Closed += (_, e) => log.Add($"Closed {e.CloseReason}");
    file.DropDownClosed += (_, _) => log.Add("DropDownClosed");
    open.Click += (_, _) => log.Add("Click");
    CreateMenu(out var canvas, out var backend, file);

    canvas.RaiseMouseDown(5, 5);
    var isOpen = file.DropDown.IsOpen;
    Popup(backend).RaiseMouseDown(30, RowY(backend, 0));

    Assert.Multiple(() => {
      Assert.That(isOpen, Is.True);
      Assert.That(file.DropDown.IsOpen, Is.False);
      Assert.That(log, Is.EqualTo(new[] {
        "DropDownOpening", "Opening", "Opened", "DropDownOpened",
        "ItemClicked Open", "DropDownItemClicked Open", "Closing ItemClicked", "Closed ItemClicked", "DropDownClosed", "Click",
      }));
    });
  }

  [Test]
  public void ContextMenuStrip_Closed_reports_why_it_closed() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy"));
    var reasons = new List<ToolStripDropDownCloseReason>();
    menu.Closed += (_, e) => reasons.Add(e.CloseReason);
    var panel = CreatePanel(menu, out var canvas, out var backend);

    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);
    Popup(backend, 0).RaiseKeyDown(Keys.Escape);
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);
    Popup(backend, 1).FireDismiss();
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);
    Popup(backend, 2).RaiseMouseDown(20, RowY(backend, 0));
    menu.Show(panel, new(5, 5));
    menu.Close();

    Assert.That(reasons, Is.EqualTo(new[] {
      ToolStripDropDownCloseReason.Keyboard,
      ToolStripDropDownCloseReason.AppClicked,
      ToolStripDropDownCloseReason.ItemClicked,
      ToolStripDropDownCloseReason.CloseCalled,
    }));
  }

  [Test]
  public void Cancelling_an_ItemClicked_close_keeps_the_menu_open_and_still_runs_the_item() {
    var menu = new ContextMenuStrip();
    var bold = new ToolStripMenuItem("Bold") { CheckOnClick = true };
    menu.Items.Add(bold);
    menu.Closing += (_, e) => e.Cancel = e.CloseReason == ToolStripDropDownCloseReason.ItemClicked;
    CreatePanel(menu, out var canvas, out var backend);
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);
    var popup = Popup(backend);

    popup.RaiseMouseDown(20, RowY(backend, 0));

    Assert.Multiple(() => {
      Assert.That(bold.Checked, Is.True);
      Assert.That(menu.IsOpen, Is.True);
      Assert.That(popup.IsShown, Is.True);
    });
  }

  [Test]
  public void A_cancelled_light_dismiss_shows_the_menu_again_where_it_was() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy"));
    menu.Closing += (_, e) => e.Cancel = e.CloseReason == ToolStripDropDownCloseReason.AppClicked;
    CreatePanel(menu, out var canvas, out var backend);
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);
    var popup = Popup(backend);

    popup.FireDismiss();

    Assert.Multiple(() => {
      Assert.That(menu.IsOpen, Is.True);
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.ShowCalls.Select(static c => c.Location).Distinct().Single(), Is.EqualTo(new Point(430, 340)));
    });
  }

  [Test]
  public void Without_AutoClose_the_menu_takes_no_grab_survives_item_clicks_and_closes_on_Close() {
    var menu = new ContextMenuStrip { AutoClose = false };
    var clicks = 0;
    var item = new ToolStripMenuItem("Step");
    item.Click += (_, _) => ++clicks;
    menu.Items.Add(item);
    ToolStripDropDownCloseReason? reason = null;
    menu.Closed += (_, e) => reason = e.CloseReason;
    CreatePanel(menu, out var canvas, out var backend);
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);
    var popup = Popup(backend);

    popup.RaiseMouseDown(20, RowY(backend, 0));
    popup.RaiseKeyDown(Keys.Escape);
    var stillOpen = menu.IsOpen;
    menu.Close();

    Assert.Multiple(() => {
      Assert.That(popup.LightDismiss, Is.False);
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(stillOpen, Is.True);
      Assert.That(menu.IsOpen, Is.False);
      Assert.That(reason, Is.EqualTo(ToolStripDropDownCloseReason.CloseCalled));
    });
  }

  // --- Layout -----------------------------------------------------------------------------------

  [TestCase(false, true, 24)]
  [TestCase(true, true, 48)]
  [TestCase(true, false, 24)]
  [TestCase(false, false, 6)]
  public void The_margins_set_the_leading_width(bool check, bool image, int leading) {
    var menu = new ContextMenuStrip { ShowCheckMargin = check, ShowImageMargin = image };
    menu.Items.Add(new ToolStripMenuItem("Copy") { Checked = true }); // 28 px of text
    CreatePanel(menu, out var canvas, out var backend);
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);

    var popup = Popup(backend);
    var g = popup.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls.Single().Size.Width, Is.EqualTo(2 + leading + 28 + 16));
      Assert.That(g.Operations, Has.Some.Contains("text \"Copy\"").And.Contains($"@{1 + leading},1"), "the caption starts after the margins");
      Assert.That(g.Operations.Exists(static o => o.StartsWith("line #FF1A1A1A 9,")), Is.EqualTo(check || image), "the check mark shows only in a margin");
    });
  }

  [Test]
  public void With_both_margins_a_checked_item_shows_its_mark_and_its_icon() {
    var menu = new ContextMenuStrip { ShowCheckMargin = true };
    var backendForImage = new HeadlessBackend();
    menu.Items.Add(new ToolStripMenuItem("Copy") { Checked = true, Image = backendForImage.CreateImage(16, 16, new int[256]) });
    CreatePanel(menu, out var canvas, out var backend);
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right);

    var g = Popup(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(static o => o.StartsWith("line #FF1A1A1A 9,")), Is.True, "mark in the check column");
      Assert.That(g.Operations.Exists(static o => o.StartsWith("image 16x16 @29,")), Is.True, "icon in the image column");
    });
  }

  [Test]
  public void DefaultDropDownDirection_Left_opens_submenus_on_the_left() {
    var menu = new ContextMenuStrip { DefaultDropDownDirection = ToolStripDropDownDirection.Left };
    var more = new ToolStripMenuItem("More");
    more.DropDownItems.Add(new ToolStripMenuItem("Child")); // 2 + 24 + 35 + 16 = 77 wide
    menu.Items.Add(more);
    CreatePanel(menu, out var canvas, out var backend);
    canvas.RaiseMouseDown(30, 40, MouseButtons.Right); // the menu at (430, 340)

    Popup(backend).RaiseMouseMove(20, RowY(backend, 0));

    Assert.That(Popup(backend, 1).ShowCalls.Single().Location, Is.EqualTo(new Point(430 - 77, 341)));
  }

  [Test]
  public void Show_with_a_direction_extends_the_menu_from_the_point() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy")); // 70 × 24
    var panel = CreatePanel(menu, out _, out var backend);

    menu.Show(panel, new(100, 100), ToolStripDropDownDirection.AboveLeft);

    Assert.That(Popup(backend).ShowCalls.Single().Location, Is.EqualTo(new Point(500 - 70, 400 - (2 + backend.Theme.RowHeight))));
  }

  [Test]
  public void DropShadowEnabled_asks_the_popup_for_a_shadow() {
    var shadowed = new ContextMenuStrip();
    shadowed.Items.Add(new ToolStripMenuItem("Copy"));
    var flat = new ContextMenuStrip { DropShadowEnabled = false };
    flat.Items.Add(new ToolStripMenuItem("Copy"));
    var panel = CreatePanel(shadowed, out _, out var backend);

    shadowed.Show(panel, new(5, 5));
    flat.Show(panel, new(5, 5));

    Assert.Multiple(() => {
      Assert.That(Popup(backend, 0).DropShadow, Is.True);
      Assert.That(Popup(backend, 1).DropShadow, Is.False);
    });
  }

  // --- Drop-down property and menu mode ---------------------------------------------------------

  [Test]
  public void A_context_menu_assigned_as_DropDown_opens_from_its_button() {
    var shared = new ContextMenuStrip();
    shared.Items.Add(new ToolStripMenuItem("Shared"));
    var button = new ToolStripDropDownButton("Menu") { DropDown = shared };
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 28) };
    strip.Items.Add(button);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);

    backend.Created.OfType<HeadlessCanvasPeer>().Single().RaiseMouseDown(5, 5);

    Assert.Multiple(() => {
      Assert.That(button.DropDownItems, Is.SameAs(shared.Items));
      Assert.That(shared.OwnerItem, Is.SameAs(button));
      Assert.That(shared.IsOpen, Is.True);
      Assert.That(Popup(backend).RaisePaint().DrewText("Shared"), Is.True);
    });
  }

  [Test]
  public void MenuActivate_and_MenuDeactivate_bracket_the_menu_mode_across_a_switch() {
    var file = new ToolStripMenuItem("File"); // 8 + 28 + 8 = 44 wide
    file.DropDownItems.Add(new ToolStripMenuItem("Open"));
    var edit = new ToolStripMenuItem("Edit");
    edit.DropDownItems.Add(new ToolStripMenuItem("Undo"));
    var strip = CreateMenu(out var canvas, out _, file, edit);
    var log = new List<string>();
    strip.MenuActivate += (_, _) => log.Add("activate");
    strip.MenuDeactivate += (_, _) => log.Add("deactivate");

    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseMouseMove(50, 5); // slide onto Edit: the open menu switches
    var whileOpen = log.ToArray();
    strip.CloseDropDown();

    Assert.Multiple(() => {
      Assert.That(whileOpen, Is.EqualTo(new[] { "activate" }));
      Assert.That(log, Is.EqualTo(new[] { "activate", "deactivate" }));
      Assert.That(strip.OpenIndex, Is.EqualTo(-1));
    });
  }
}
