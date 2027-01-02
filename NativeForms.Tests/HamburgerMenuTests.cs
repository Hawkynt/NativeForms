using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The hamburger <see cref="MenuButton"/> and the overlay modes of <see cref="NavigationView"/>
/// (<see cref="NavigationViewPaneDisplayMode"/>).
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class HamburgerMenuTests {
  private Func<TimeSpan> _previousNow = null!;
  private NavigationView? _nav;

  [SetUp]
  public void RememberClock() {
    _previousNow = FrameClock.Now;
    FrameClock.Reset(); // a clock left running elsewhere would carry its own backend's timer
  }

  [TearDown]
  public void Restore() {
    _nav?.Parent?.Controls.Remove(_nav); // unrealizing stops a slide still running, so the shared clock is left
    _nav = null;
    FrameClock.Now = _previousNow;
  }

  private static ContextMenuStrip Menu() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("New"));
    var recent = new ToolStripMenuItem("Recent");
    recent.DropDownItems.Add(new ToolStripMenuItem("a.txt"));
    menu.Items.Add(recent);
    menu.Items.Add(new ToolStripMenuItem("Exit"));
    return menu;
  }

  private static (MenuButton Button, HeadlessBackend Backend, HeadlessCanvasPeer Canvas, Form Form) CreateButton() {
    var button = new MenuButton { Bounds = new(10, 10, 32, 32), Menu = Menu() };
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(button);
    form.Controls.Add(new TextBox { Bounds = new(10, 60, 100, 24) });
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return (button, backend, canvas, form);
  }

  private static HeadlessPopupPeer MenuPopup(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().First();

  [Test]
  public void The_menu_opens_on_the_press_and_stays_open_on_the_release_of_the_same_click() {
    var (button, backend, canvas, _) = CreateButton();

    canvas.RaiseMouseDown(16, 16);
    var openAfterPress = button.IsMenuOpen;
    canvas.RaiseMouseUp(16, 16);

    Assert.Multiple(() => {
      Assert.That(openAfterPress, Is.True, "opened on the press");
      Assert.That(button.IsMenuOpen, Is.True, "still open after the release (#56)");
      Assert.That(MenuPopup(backend).ShowCalls.Single().Location, Is.EqualTo(button.PointToScreen(new Point(0, 32))), "anchored below the button");
    });
  }

  [Test]
  public void A_second_press_closes_the_menu() {
    var (button, _, canvas, _) = CreateButton();
    canvas.RaiseMouseDown(16, 16);
    canvas.RaiseMouseUp(16, 16);

    canvas.RaiseMouseDown(16, 16);

    Assert.That(button.IsMenuOpen, Is.False);
  }

  [Test]
  public void Beside_opens_to_the_right() {
    var (button, backend, canvas, _) = CreateButton();
    button.DropDirection = MenuButtonDropDirection.Beside;

    canvas.RaiseMouseDown(16, 16);

    Assert.That(MenuPopup(backend).ShowCalls.Single().Location, Is.EqualTo(button.PointToScreen(new Point(32, 0))));
  }

  [Test]
  public void Alt_F_opens_from_anywhere_on_the_form_and_Escape_returns_the_focus_to_the_button() {
    var (button, backend, canvas, form) = CreateButton();
    var handled = form.ProcessDialogKey(button, new KeyEventArgs(Keys.F, KeyModifiers.Alt));
    var open = button.IsMenuOpen;
    var popup = MenuPopup(backend);
    popup.RaiseKeyDown(Keys.Down);
    popup.RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(open, Is.True, "Alt+F opened it");
      Assert.That(button.IsMenuOpen, Is.False, "Escape closed it");
      Assert.That(button.Focused, Is.True, "the focus is back on the button");
    });
  }

  [TestCase(Keys.Space)]
  [TestCase(Keys.Enter)]
  [TestCase(Keys.Down)]
  public void Space_Enter_and_Down_open_the_menu(Keys key) {
    var (button, _, canvas, _) = CreateButton();

    canvas.RaiseKeyDown(key);

    Assert.That(button.IsMenuOpen, Is.True);
  }

  [Test]
  public void The_default_glyph_is_three_vector_bars() {
    var (_, _, canvas, _) = CreateButton();

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Count(o => o.StartsWith("line ", StringComparison.Ordinal)), Is.EqualTo(3));
      Assert.That(g.TextDraws, Is.Empty, "no font glyph");
    });
  }

  [Test]
  public void A_menu_button_works_hosted_on_a_tool_strip() {
    var button = new MenuButton { Size = new(24, 24), Menu = Menu() };
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 30) };
    strip.Items.Add(new ToolStripControlHost(button));
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    Application.Run(form, backend);
    backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == strip.Bounds).RaisePaint(); // placement runs in the paint pass

    var handled = form.ProcessDialogKey(strip, new KeyEventArgs(Keys.F, KeyModifiers.Alt));

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(button.IsMenuOpen, Is.True);
    });
  }

  [Test]
  public void A_quick_access_button_with_a_menu_is_a_hamburger_that_opens_on_the_press() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 500, 120) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    var hamburger = new RibbonButton { DropDownMenu = Menu() };
    ribbon.QuickAccessItems.Add(hamburger);
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == ribbon.Bounds);
    var clicks = 0;
    hamburger.Click += (_, _) => ++clicks;

    var glyph = canvas.RaisePaint().Operations.Count(o => o.StartsWith("line ", StringComparison.Ordinal));
    canvas.RaiseMouseDown(495, 5);
    canvas.RaiseMouseUp(495, 5);

    Assert.Multiple(() => {
      Assert.That(glyph, Is.GreaterThanOrEqualTo(3), "the three bars");
      Assert.That(hamburger.DropDownMenu!.IsOpen, Is.True);
      Assert.That(clicks, Is.Zero, "the menu replaces Click");
    });
  }

  [Test]
  public void A_group_button_with_a_menu_is_a_drop_down_that_opens_on_the_click() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 500, 120) };
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("View");
    var theme = new RibbonButton("Theme") { DropDownMenu = Menu() };
    group.Items.Add(theme);
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == ribbon.Bounds);
    var clicks = 0;
    theme.Click += (_, _) => ++clicks;
    canvas.RaisePaint();

    canvas.RaiseMouseDown(10, 50);
    canvas.RaiseMouseUp(10, 50);
    Assert.Multiple(() => {
      Assert.That(theme.DropDownMenu!.IsOpen, Is.True);
      Assert.That(clicks, Is.Zero, "the menu replaces Click");
    });

    canvas.RaiseMouseDown(10, 50);
    canvas.RaiseMouseUp(10, 50);
    Assert.That(theme.DropDownMenu!.IsOpen, Is.False, "a second click closes it");
  }

  // ---- NavigationView overlay modes -------------------------------------------------------------

  private (NavigationView Nav, Panel Content, HeadlessBackend Backend, Form Form) CreateNav(NavigationViewPaneDisplayMode mode, bool animate = false) {
    var nav = new NavigationView { Bounds = new(0, 0, 200, 400) };
    nav.AddItem("Home");
    nav.AddItem("Files");
    nav.AddItem("Settings");
    nav.PaneDisplayMode = mode;
    var content = new Panel { Bounds = new(nav.Width, 0, 600 - nav.Width, 400) };
    var backend = new HeadlessBackend { ClientAreaAnimation = animate };
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    form.Controls.Add(nav);
    form.Controls.Add(content);
    Application.Run(form, backend);
    _nav = nav;
    return (nav, content, backend, form);
  }

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend, Control control)
      => backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == control.Bounds);

  private static HeadlessPopupPeer PanePopup(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Single();

  [Test]
  public void CompactOverlay_floats_the_expanded_pane_over_the_content_without_moving_it() {
    var (nav, content, backend, _) = CreateNav(NavigationViewPaneDisplayMode.CompactOverlay);
    var before = content.Bounds;

    CanvasOf(backend, nav).RaiseMouseDown(20, 10); // the hamburger
    var pane = PanePopup(backend);

    Assert.Multiple(() => {
      Assert.That(nav.Width, Is.EqualTo(44), "the rail stays an icon strip");
      Assert.That(nav.IsPaneOpen, Is.True);
      Assert.That(content.Bounds, Is.EqualTo(before), "the content does not move");
      Assert.That(pane.IsShown, Is.True);
      Assert.That(pane.ShowCalls.Single(), Is.EqualTo((nav.PointToScreen(Point.Empty), new Size(240, 400))), "the pane floats over the rail and the content");
    });
  }

  [Test]
  public void A_click_outside_closes_the_overlay_pane() {
    var (nav, _, backend, _) = CreateNav(NavigationViewPaneDisplayMode.CompactOverlay);
    nav.IsPaneOpen = true;
    var closed = 0;
    nav.PaneClosed += (_, _) => ++closed;

    PanePopup(backend).FireDismiss(); // the light dismiss a press outside triggers

    Assert.Multiple(() => {
      Assert.That(nav.IsPaneOpen, Is.False);
      Assert.That(closed, Is.EqualTo(1));
    });
  }

  [Test]
  public void Choosing_an_item_in_the_overlay_selects_it_and_closes_the_pane() {
    var (nav, _, backend, _) = CreateNav(NavigationViewPaneDisplayMode.CompactOverlay);
    nav.IsPaneOpen = true;

    PanePopup(backend).RaiseMouseDown(100, 34 + (2 * 34) + 5); // "Settings"

    Assert.Multiple(() => {
      Assert.That(nav.SelectedIndex, Is.EqualTo(2));
      Assert.That(nav.IsPaneOpen, Is.False);
    });
  }

  [Test]
  public void The_overlay_pane_paints_captions_the_rail_does_not() {
    var (nav, _, backend, _) = CreateNav(NavigationViewPaneDisplayMode.CompactOverlay);
    var rail = CanvasOf(backend, nav).RaisePaint();
    nav.IsPaneOpen = true;
    var pane = PanePopup(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(rail.TextDraws, Is.Empty);
      Assert.That(pane.TextDraws.Select(t => t.Text), Is.EqualTo(new[] { "Home", "Files", "Settings" }));
    });
  }

  [Test]
  public void Minimal_shows_only_the_button_and_the_pane_overlays_the_content() {
    var (nav, content, backend, _) = CreateNav(NavigationViewPaneDisplayMode.Minimal);
    var before = content.Bounds;
    var button = CanvasOf(backend, nav).RaisePaint();

    CanvasOf(backend, nav).RaiseMouseDown(20, 10);
    var pane = PanePopup(backend);

    Assert.Multiple(() => {
      Assert.That(nav.Size, Is.EqualTo(new Size(44, 34)), "only the hamburger button");
      Assert.That(button.Operations.Count(o => o.StartsWith("line ", StringComparison.Ordinal)), Is.EqualTo(3), "the three bars and nothing else");
      Assert.That(button.TextDraws, Is.Empty);
      Assert.That(pane.ShowCalls.Single().Size, Is.EqualTo(new Size(240, 400)), "the pane runs down the form over the content");
      Assert.That(content.Bounds, Is.EqualTo(before));
    });
  }

  [Test]
  public void Returning_to_Inline_restores_the_rail() {
    var (nav, _, _, _) = CreateNav(NavigationViewPaneDisplayMode.Minimal);

    nav.PaneDisplayMode = NavigationViewPaneDisplayMode.Inline;

    Assert.That(nav.Size, Is.EqualTo(new Size(200, 400)));
  }

  [Test]
  public void Escape_closes_the_overlay_pane_and_returns_the_focus() {
    var (nav, _, backend, _) = CreateNav(NavigationViewPaneDisplayMode.CompactOverlay);
    nav.IsPaneOpen = true;

    PanePopup(backend).RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(nav.IsPaneOpen, Is.False);
      Assert.That(nav.Focused, Is.True);
    });
  }

  [Test]
  public void With_animation_the_pane_slides_open_on_the_frame_clock() {
    var now = TimeSpan.Zero;
    FrameClock.Now = () => now;
    var (nav, _, backend, _) = CreateNav(NavigationViewPaneDisplayMode.CompactOverlay, animate: true);

    nav.IsPaneOpen = true;
    var pane = PanePopup(backend);
    var startWidth = pane.ShowCalls.Single().Size.Width;
    Application.Run(new Form(), backend); // the next loop start arms the frame timer, as a running app's loop would
    var clock = backend.Timers.Single(t => t.StartedIntervals.Contains(FrameClock.FrameIntervalMilliseconds));
    now = TimeSpan.FromMilliseconds(75);
    clock.FireTick();
    var halfway = pane.ResizeCalls.Last().Width;
    now = TimeSpan.FromMilliseconds(200);
    clock.FireTick();

    Assert.Multiple(() => {
      Assert.That(startWidth, Is.EqualTo(44), "starts at the rail's width");
      Assert.That(halfway, Is.InRange(130, 150), "half-way after half the time");
      Assert.That(pane.ResizeCalls.Last().Width, Is.EqualTo(240));
      Assert.That(FrameClock.IsRunning, Is.False, "the clock stops once the pane has settled");
    });
  }

  [Test]
  public void With_reduced_motion_the_pane_opens_at_once_without_the_clock() {
    var (nav, _, backend, _) = CreateNav(NavigationViewPaneDisplayMode.CompactOverlay, animate: false);

    nav.IsPaneOpen = true;

    Assert.Multiple(() => {
      Assert.That(PanePopup(backend).ShowCalls.Single().Size.Width, Is.EqualTo(240));
      Assert.That(FrameClock.IsRunning, Is.False);
    });
  }
}
