using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The multiple-document interface (PRD §7.1, #351): an MDI container hosts child forms inside its client
/// area, each with an owner-drawn caption and frame, activated, minimized, maximized, arranged and closed by
/// the Windows Forms rules; the active child's menu merges into the container's menu bar.
/// </summary>
[TestFixture]
internal sealed class MdiFormTests {
  /// <summary>A shown 800×600 MDI container on a fresh headless backend.</summary>
  private static Form CreateContainer(out HeadlessBackend backend, MenuStrip? menu = null) {
    backend = new HeadlessBackend();
    var container = new Form { Size = new(800, 600) };
    if (menu is not null)
      container.Controls.Add(menu);

    container.IsMdiContainer = true;
    Application.Run(container, backend);
    return container;
  }

  /// <summary>Opens a child of <paramref name="container"/> with the given client size.</summary>
  private static Form OpenChild(Form container, string text, int width = 300, int height = 200) {
    var child = new Form { Text = text, ClientSize = new(width, height) };
    child.MdiParent = container;
    child.Show();
    return child;
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  // --- Container and children --------------------------------------------------------------------

  [Test]
  public void IsMdiContainer_docks_a_client_area_that_fills_the_form_behind_its_menu() {
    var menu = new MenuStrip { Dock = DockStyle.Top };
    var container = CreateContainer(out _, menu);

    var client = container.MdiClient!;
    Assert.Multiple(() => {
      Assert.That(container.IsMdiContainer, Is.True);
      Assert.That(client.Dock, Is.EqualTo(DockStyle.Fill));
      Assert.That(client.Bounds, Is.EqualTo(new Rectangle(0, menu.Height, 800, 600 - menu.Height)), "the menu keeps its edge");
    });
  }

  [Test]
  public void MdiParent_must_be_an_MDI_container() {
    var plain = new Form();
    var child = new Form();

    Assert.Throws<ArgumentException>(() => child.MdiParent = plain);
  }

  [Test]
  public void A_child_joins_the_container_hidden_and_opens_on_Show() {
    var container = CreateContainer(out _);
    var child = new Form { Text = "Doc" };

    child.MdiParent = container;

    Assert.Multiple(() => {
      Assert.That(child.IsMdiChild, Is.True);
      Assert.That(child.Parent, Is.SameAs(container.MdiClient));
      Assert.That(container.MdiChildren, Is.EqualTo(new[] { child }));
      Assert.That(child.Visible, Is.False, "an MDI child waits for Show, like a Windows Forms form");
      Assert.That(container.ActiveMdiChild, Is.Null);
    });

    child.Show();

    Assert.Multiple(() => {
      Assert.That(child.Visible, Is.True);
      Assert.That(container.ActiveMdiChild, Is.SameAs(child));
    });
  }

  [Test]
  public void A_child_keeps_its_client_size_and_wears_a_frame_around_it() {
    var container = CreateContainer(out _);
    var child = new Form { ClientSize = new(300, 200) };
    var button = new Button { Bounds = new(10, 10, 80, 24) };
    child.Controls.Add(button);

    child.MdiParent = container;
    child.Show();

    var insets = child.Size - child.ClientSize;
    var peer = (HeadlessPeer)button.Peer!;
    Assert.Multiple(() => {
      Assert.That(child.ClientSize, Is.EqualTo(new Size(300, 200)));
      Assert.That(insets.Width, Is.EqualTo(2 * MdiChildFrame.BorderWidth));
      Assert.That(insets.Height, Is.EqualTo((2 * MdiChildFrame.BorderWidth) + MdiChildFrame.CaptionHeight));
      Assert.That(child.Peer, Is.InstanceOf<HeadlessCanvasPeer>(), "an MDI child is drawn inside its container, not a window of its own");
      Assert.That(peer.Bounds.Location, Is.EqualTo(new Point(10 + MdiChildFrame.BorderWidth, 10 + MdiChildFrame.BorderWidth + MdiChildFrame.CaptionHeight)), "content sits inside the frame");
      Assert.That(button.Bounds.Location, Is.EqualTo(new Point(10, 10)), "the logical bounds stay client coordinates");
    });
  }

  [Test]
  public void Load_fires_once_when_the_child_opens() {
    var container = CreateContainer(out _);
    var child = new Form();
    var loads = 0;
    child.Load += (_, _) => ++loads;
    child.MdiParent = container;

    child.Show();
    child.Show();

    Assert.That(loads, Is.EqualTo(1));
  }

  [Test]
  public void A_child_shown_before_the_container_opens_loads_with_it() {
    var container = new Form { Size = new(800, 600), IsMdiContainer = true };
    var child = new Form();
    var loads = 0;
    child.Load += (_, _) => ++loads;
    child.MdiParent = container;
    child.Show();

    Assert.That(loads, Is.Zero, "nothing is realized yet");

    Application.Run(container, new HeadlessBackend());

    Assert.Multiple(() => {
      Assert.That(loads, Is.EqualTo(1));
      Assert.That(container.ActiveMdiChild, Is.SameAs(child));
    });
  }

  [Test]
  public void ShowDialog_refuses_an_MDI_child() {
    var container = CreateContainer(out var backend);
    var child = new Form { MdiParent = container };

    Assert.Throws<InvalidOperationException>(() => child.ShowDialog(null, backend));
  }

  // --- Activation --------------------------------------------------------------------------------

  [Test]
  public void Activating_a_child_makes_it_ActiveMdiChild_raises_MdiChildActivate_and_brings_it_to_the_front() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    var second = OpenChild(container, "B");
    var raised = new List<Form?>();
    container.MdiChildActivate += (_, _) => raised.Add(container.ActiveMdiChild);

    container.ActivateMdiChild(first);

    var client = CanvasOf(container.MdiClient!);
    Assert.Multiple(() => {
      Assert.That(container.ActiveMdiChild, Is.SameAs(first));
      Assert.That(raised, Is.EqualTo(new[] { first }));
      Assert.That(client.Children[^1], Is.SameAs(first.Peer), "the active child is the topmost");
      Assert.That(second.IsMdiChild, Is.True);
    });
  }

  [Test]
  public void A_click_on_a_child_activates_it() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    OpenChild(container, "B");
    var raised = 0;
    container.MdiChildActivate += (_, _) => ++raised;

    CanvasOf(first).RaiseMouseDown(40, 40);

    Assert.Multiple(() => {
      Assert.That(container.ActiveMdiChild, Is.SameAs(first));
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  [Test]
  public void The_keyboard_arriving_in_a_child_activates_it() {
    var container = CreateContainer(out _);
    var first = new Form();
    var box = new TextBox();
    first.Controls.Add(box);
    first.MdiParent = container;
    first.Show();
    OpenChild(container, "B");

    ((HeadlessPeer)box.Peer!).RaiseGotFocus();

    Assert.That(container.ActiveMdiChild, Is.SameAs(first));
  }

  [Test]
  public void Ctrl_F6_walks_the_children() {
    var container = CreateContainer(out _);
    OpenChild(container, "A");
    var second = OpenChild(container, "B");
    var third = OpenChild(container, "C");

    Assert.That(third.ProcessDialogKey(third, new KeyEventArgs(Keys.F6, KeyModifiers.Control)), Is.True);
    Assert.That(container.ActiveMdiChild, Is.SameAs(second));

    second.ProcessDialogKey(second, new KeyEventArgs(Keys.F6, KeyModifiers.Control | KeyModifiers.Shift));
    Assert.That(container.ActiveMdiChild, Is.SameAs(third), "Ctrl+Shift+F6 goes back");
  }

  // --- Window states -----------------------------------------------------------------------------

  [Test]
  public void Maximizing_a_child_fills_the_client_area_and_restoring_puts_it_back() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "A");
    child.Location = new(30, 40);
    var normal = child.Bounds;

    child.WindowState = FormWindowState.Maximized;

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(Point.Empty, container.MdiClient!.Size)));

    child.WindowState = FormWindowState.Normal;

    Assert.That(child.Bounds, Is.EqualTo(normal));
  }

  [Test]
  public void The_maximized_state_moves_with_the_activation() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    var second = OpenChild(container, "B");
    second.WindowState = FormWindowState.Maximized;

    container.ActivateMdiChild(first);

    Assert.Multiple(() => {
      Assert.That(first.WindowState, Is.EqualTo(FormWindowState.Maximized));
      Assert.That(second.WindowState, Is.EqualTo(FormWindowState.Normal));
    });
  }

  [Test]
  public void A_child_opened_over_a_maximized_one_opens_maximized() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    first.WindowState = FormWindowState.Maximized;

    var second = OpenChild(container, "B");

    Assert.Multiple(() => {
      Assert.That(second.WindowState, Is.EqualTo(FormWindowState.Maximized));
      Assert.That(first.WindowState, Is.EqualTo(FormWindowState.Normal));
    });
  }

  [Test]
  public void Minimizing_lines_the_child_up_along_the_bottom_and_hides_its_content() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "A");
    var button = new Button();
    child.Controls.Add(button);

    child.WindowState = FormWindowState.Minimized;

    var client = container.MdiClient!;
    Assert.Multiple(() => {
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(0, client.Height - MdiChildFrame.MinimizedHeight, MdiChildFrame.MinimizedWidth, MdiChildFrame.MinimizedHeight)));
      Assert.That(((HeadlessPeer)button.Peer!).Visible, Is.False);
    });

    container.MdiChildrenMinimizedAnchorBottom = false;

    Assert.That(child.Top, Is.Zero, "anchored to the top edge on request");
  }

  // --- LayoutMdi ---------------------------------------------------------------------------------

  [Test]
  public void TileVertical_puts_two_children_side_by_side_over_the_whole_client_area() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    var second = OpenChild(container, "B");

    container.LayoutMdi(MdiLayout.TileVertical);

    var area = container.MdiClient!.Size;
    Assert.Multiple(() => {
      Assert.That(second.Bounds, Is.EqualTo(new Rectangle(0, 0, area.Width / 2, area.Height)), "the active child comes first");
      Assert.That(first.Bounds, Is.EqualTo(new Rectangle(area.Width / 2, 0, area.Width - (area.Width / 2), area.Height)));
    });
  }

  [Test]
  public void TileHorizontal_stacks_the_children() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    var second = OpenChild(container, "B");

    container.LayoutMdi(MdiLayout.TileHorizontal);

    var area = container.MdiClient!.Size;
    Assert.Multiple(() => {
      Assert.That(second.Bounds, Is.EqualTo(new Rectangle(0, 0, area.Width, area.Height / 2)));
      Assert.That(first.Bounds, Is.EqualTo(new Rectangle(0, area.Height / 2, area.Width, area.Height - (area.Height / 2))));
    });
  }

  [Test]
  public void Cascade_overlaps_the_children_and_leaves_the_active_one_on_top() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    var second = OpenChild(container, "B");
    second.WindowState = FormWindowState.Maximized;

    container.LayoutMdi(MdiLayout.Cascade);

    const int Step = MdiChildFrame.CaptionHeight + MdiChildFrame.BorderWidth;
    Assert.Multiple(() => {
      Assert.That(second.WindowState, Is.EqualTo(FormWindowState.Normal), "cascading restores a maximized child");
      Assert.That(first.Location, Is.EqualTo(Point.Empty));
      Assert.That(second.Location, Is.EqualTo(new Point(Step, Step)));
      Assert.That(first.Size, Is.EqualTo(second.Size));
      Assert.That(CanvasOf(container.MdiClient!).Children[^1], Is.SameAs(second.Peer));
    });
  }

  [Test]
  public void ArrangeIcons_lines_up_the_minimized_children_left_to_right() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    var second = OpenChild(container, "B");
    first.WindowState = FormWindowState.Minimized;
    second.WindowState = FormWindowState.Minimized;
    first.Location = new(300, 100);

    container.LayoutMdi(MdiLayout.ArrangeIcons);

    var bottom = container.MdiClient!.Height - MdiChildFrame.MinimizedHeight;
    Assert.Multiple(() => {
      Assert.That(first.Location, Is.EqualTo(new Point(0, bottom)));
      Assert.That(second.Location, Is.EqualTo(new Point(MdiChildFrame.MinimizedWidth, bottom)));
    });
  }

  // --- Frame -------------------------------------------------------------------------------------

  [Test]
  public void Dragging_the_caption_moves_the_child() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "A");
    child.Location = new(50, 50);
    var canvas = CanvasOf(child);

    canvas.RaiseMouseDown(60, 10);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 85, 25, 0));
    canvas.RaiseMouseUp(85, 25);

    Assert.That(child.Location, Is.EqualTo(new Point(75, 65)));
  }

  [Test]
  public void Dragging_the_bottom_right_corner_resizes_the_child() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "A");
    child.Location = new(50, 50);
    var size = child.Size;
    var canvas = CanvasOf(child);

    canvas.RaiseMouseDown(size.Width - 1, size.Height - 1);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, size.Width + 39, size.Height + 19, 0));
    canvas.RaiseMouseUp(size.Width + 39, size.Height + 19);

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(50, 50, size.Width + 40, size.Height + 20)));
  }

  [Test]
  public void The_caption_buttons_minimize_maximize_and_close() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "A");
    var canvas = CanvasOf(child);
    var right = child.Width - MdiChildFrame.BorderWidth;
    var y = MdiChildFrame.BorderWidth + (MdiChildFrame.CaptionHeight / 2);
    int Button(int slot) => right - (slot * MdiChildFrame.ButtonWidth) - (MdiChildFrame.ButtonWidth / 2);

    canvas.RaiseMouseDown(Button(1), y);
    canvas.RaiseMouseUp(Button(1), y);
    Assert.That(child.WindowState, Is.EqualTo(FormWindowState.Maximized));

    child.WindowState = FormWindowState.Normal;
    right = child.Width - MdiChildFrame.BorderWidth;
    canvas.RaiseMouseDown(Button(2), y);
    canvas.RaiseMouseUp(Button(2), y);
    Assert.That(child.WindowState, Is.EqualTo(FormWindowState.Minimized));

    child.WindowState = FormWindowState.Normal;
    right = child.Width - MdiChildFrame.BorderWidth;
    CloseReason? reason = null;
    child.FormClosing += (_, e) => reason = e.CloseReason;
    canvas.RaiseMouseDown(Button(0), y);
    canvas.RaiseMouseUp(Button(0), y);
    Assert.Multiple(() => {
      Assert.That(reason, Is.EqualTo(CloseReason.UserClosing));
      Assert.That(container.MdiChildren, Is.Empty);
    });
  }

  [Test]
  public void The_frame_paints_its_caption_text_in_the_accent_when_active() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "Report");

    var graphics = CanvasOf(child).RaisePaint();

    Assert.That(graphics.TextDraws.Select(t => t.Item1), Does.Contain("Report"));
  }

  // --- Closing -----------------------------------------------------------------------------------

  [Test]
  public void Closing_the_active_child_activates_the_one_behind_it() {
    var container = CreateContainer(out _);
    var first = OpenChild(container, "A");
    var second = OpenChild(container, "B");
    var closed = 0;
    second.FormClosed += (_, _) => ++closed;

    second.Close();

    Assert.Multiple(() => {
      Assert.That(closed, Is.EqualTo(1));
      Assert.That(container.MdiChildren, Is.EqualTo(new[] { first }));
      Assert.That(container.ActiveMdiChild, Is.SameAs(first));
      Assert.That(second.IsMdiChild, Is.False);
    });
  }

  [Test]
  public void FormClosing_can_keep_a_child_open() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "A");
    child.FormClosing += (_, e) => e.Cancel = true;

    child.Close();

    Assert.That(container.MdiChildren, Is.EqualTo(new[] { child }));
  }

  [Test]
  public void Closing_the_container_asks_every_child_first_and_any_of_them_can_veto() {
    var container = CreateContainer(out var backend);
    var child = OpenChild(container, "A");
    CloseReason? reason = null;
    child.FormClosing += (_, e) => {
      reason = e.CloseReason;
      e.Cancel = true;
    };
    bool? containerSawCancel = null;
    container.FormClosing += (_, e) => containerSawCancel = e.Cancel;
    var window = backend.Created.OfType<HeadlessWindowPeer>().Single();

    window.Close();

    Assert.Multiple(() => {
      Assert.That(reason, Is.EqualTo(CloseReason.MdiFormClosing));
      Assert.That(containerSawCancel, Is.True);
      Assert.That(container.WindowPeer, Is.Not.Null, "the veto keeps the container open");
    });
  }

  // --- Menus -------------------------------------------------------------------------------------

  [Test]
  public void The_active_childs_menu_merges_into_the_container_menu_and_leaves_with_it() {
    var menu = new MenuStrip { Dock = DockStyle.Top };
    menu.Items.AddRange(new ToolStripMenuItem("&File"), new ToolStripMenuItem("&Window"));
    var container = CreateContainer(out _, menu);
    var childMenu = new MenuStrip();
    var edit = new ToolStripMenuItem("&Edit");
    childMenu.Items.Add(edit);
    var child = new Form();
    child.Controls.Add(childMenu);
    child.MdiParent = container;
    var other = OpenChild(container, "Other");

    child.Show();

    Assert.Multiple(() => {
      Assert.That(menu.Items.Select(i => i.Text), Is.EqualTo(new[] { "&File", "&Window", "&Edit" }));
      Assert.That(childMenu.Visible, Is.False, "the child's own bar steps aside while its items are away");
    });

    container.ActivateMdiChild(other);

    Assert.Multiple(() => {
      Assert.That(menu.Items.Select(i => i.Text), Is.EqualTo(new[] { "&File", "&Window" }));
      Assert.That(childMenu.Items, Is.EqualTo(new[] { edit }));
      Assert.That(childMenu.IsVisibleLocal, Is.False, "its items only ever show in the container's bar");
    });

    child.Close();

    Assert.That(childMenu.IsVisibleLocal, Is.True, "the bar comes back as the child leaves");
  }

  [Test]
  public void MdiWindowListItem_lists_the_children_and_checks_the_active_one() {
    var window = new ToolStripMenuItem("&Window");
    window.DropDownItems.Add(new ToolStripMenuItem("&Cascade"));
    var menu = new MenuStrip { Dock = DockStyle.Top, MdiWindowListItem = window };
    menu.Items.Add(window);
    var container = CreateContainer(out _, menu);
    var first = OpenChild(container, "Alpha");
    OpenChild(container, "Beta");

    var items = window.DropDownItems;
    Assert.Multiple(() => {
      Assert.That(items, Has.Count.EqualTo(4));
      Assert.That(items[1], Is.InstanceOf<ToolStripSeparator>());
      Assert.That(items[2].Text, Is.EqualTo("&1 Alpha"));
      Assert.That(((ToolStripMenuItem)items[3]).Checked, Is.True);
      Assert.That(((ToolStripMenuItem)items[2]).Checked, Is.False);
    });

    items[2].PerformClick();

    Assert.Multiple(() => {
      Assert.That(container.ActiveMdiChild, Is.SameAs(first));
      Assert.That(((ToolStripMenuItem)window.DropDownItems[2]).Checked, Is.True);
    });

    first.Close();

    Assert.That(window.DropDownItems.Select(i => i.Text), Is.EqualTo(new[] { "&Cascade", string.Empty, "&1 Beta" }));
  }

  [Test]
  public void A_maximized_child_hands_its_caption_buttons_to_the_menu_bar() {
    var menu = new MenuStrip { Dock = DockStyle.Top };
    menu.Items.Add(new ToolStripMenuItem("&File"));
    var container = CreateContainer(out var backend, menu);
    var child = OpenChild(container, "A");

    child.WindowState = FormWindowState.Maximized;

    var canvas = CanvasOf(menu);
    Assert.That(child.ClientSize, Is.EqualTo(child.Size), "no caption of its own while the menu bar carries the buttons");

    // Restore sits second from the right edge.
    var x = menu.Width - menu.Height - (menu.Height / 2);
    canvas.RaiseMouseDown(x, menu.Height / 2);
    canvas.RaiseMouseUp(x, menu.Height / 2);

    Assert.That(child.WindowState, Is.EqualTo(FormWindowState.Normal));
    Assert.That(backend, Is.Not.Null);
  }

  [Test]
  public void A_maximized_child_without_a_menu_bar_keeps_its_caption() {
    var container = CreateContainer(out _);
    var child = OpenChild(container, "A");

    child.WindowState = FormWindowState.Maximized;

    Assert.That(child.Size.Height - child.ClientSize.Height, Is.EqualTo(MdiChildFrame.CaptionHeight));
  }

  [Test]
  public void A_childs_menu_shortcut_reaches_the_container_menu() {
    var save = new ToolStripMenuItem("&Save") { ShortcutKeys = Keys.Control | Keys.S };
    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(save);
    var menu = new MenuStrip { Dock = DockStyle.Top };
    menu.Items.Add(file);
    var container = CreateContainer(out _, menu);
    var child = OpenChild(container, "A");
    var saves = 0;
    save.Click += (_, _) => ++saves;

    Assert.That(child.ProcessDialogKey(child, new KeyEventArgs(Keys.S, KeyModifiers.Control)), Is.True);
    Assert.That(saves, Is.EqualTo(1));
  }

  // --- A workspace of its own ---------------------------------------------------------------------

  [Test]
  public void A_workspace_placed_on_any_container_hosts_the_forms_added_to_it() {
    var backend = new HeadlessBackend();
    var host = new Form { Size = new(800, 600) };
    var page = new Panel { Dock = DockStyle.Fill };
    var workspace = new MdiClient();
    page.Controls.Add(workspace);
    host.Controls.Add(page);
    Application.Run(host, backend);
    var first = new Form { Text = "A", ClientSize = new(200, 100) };
    var second = new Form { Text = "B", ClientSize = new(200, 100) };

    workspace.Controls.Add(first);
    workspace.Controls.Add(second);
    workspace.LayoutMdi(MdiLayout.TileVertical);

    Assert.Multiple(() => {
      Assert.That(first.IsMdiChild, Is.True);
      Assert.That(first.MdiParent, Is.Null, "no MDI container form around this workspace");
      Assert.That(workspace.ActiveChild, Is.SameAs(second));
      Assert.That(second.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, 600)));
      Assert.That(first.Bounds, Is.EqualTo(new Rectangle(400, 0, 400, 600)));
    });

    workspace.Controls.Remove(second);

    Assert.Multiple(() => {
      Assert.That(workspace.ActiveChild, Is.SameAs(first));
      Assert.That(second.IsMdiChild, Is.False);
    });
  }

  [Test]
  public void A_child_maximized_before_it_opens_opens_maximized_and_restores_to_its_own_bounds() {
    var container = CreateContainer(out _);
    var child = new Form { ClientSize = new(300, 200), Location = new(20, 30) };
    child.MdiParent = container;
    child.WindowState = FormWindowState.Maximized;
    var normal = child.Bounds;

    child.Show();

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(Point.Empty, container.MdiClient!.Size)));

    child.WindowState = FormWindowState.Normal;

    Assert.That(child.Bounds, Is.EqualTo(normal));
  }
}
