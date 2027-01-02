using System.Drawing;
using System.Text;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Ribbon.ApplicationButton"/>, the <see cref="Backstage"/> it opens over the window, the
/// lighter <see cref="ApplicationMenu"/> alternative, and the <see cref="RecentItems"/> list both show.
/// </summary>
[TestFixture]
internal sealed class RibbonBackstageTests {
  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private sealed class Window {
    public required Form Form;
    public required Ribbon Ribbon;
    public required Panel Document;
    public required HeadlessBackend Backend;

    public HeadlessCanvasPeer RibbonCanvas => this.Backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == this.Ribbon.Bounds);

    public HeadlessCanvasPeer CanvasOf(Control control) => this.Backend.Created.OfType<HeadlessCanvasPeer>().Last(c => c.Bounds == control.Bounds);
  }

  private static Window Create(RibbonApplicationButton? button, double scale = 1.0) {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120), ApplicationButton = button };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    ribbon.Tabs.Add(new RibbonTab("View"));
    var document = new Panel { Bounds = new(0, 120, 600, 280) };
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    form.Controls.Add(ribbon);
    form.Controls.Add(document);
    var backend = new HeadlessBackend { DpiScale = scale, ScalesText = true };
    Application.Run(form, backend);
    return new() { Form = form, Ribbon = ribbon, Document = document, Backend = backend };
  }

  private static (Backstage Backstage, BackstagePage Info, BackstagePage Settings, BackstageCommand Save, Panel SettingsContent) CreateBackstage() {
    var settingsContent = new Panel();
    var info = new BackstagePage("Info", new Panel());
    var settings = new BackstagePage("Settings", settingsContent);
    var save = new BackstageCommand("Save");
    var backstage = new Backstage();
    backstage.Items.Add(info);
    backstage.Items.Add(save);
    backstage.Items.Add(settings);
    return (backstage, info, settings, save, settingsContent);
  }

  // --- the application button -------------------------------------------------------------------

  [Test]
  public void The_application_button_is_an_accent_tab_at_the_left_and_the_tabs_move_right() {
    var window = Create(new RibbonApplicationButton("File"));
    var strip = window.Ribbon.TabStripHeight;

    var g = window.RibbonCanvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(window.Ribbon.Theme.Accent)} 0,0,52,{strip}"), "\"File\" (28 px) plus the tab padding");
      Assert.That(g.DrewText("File"));
      Assert.That(g.Operations.Single(o => o.StartsWith("text \"Home\"")), Does.EndWith($"@64,0"), "the first tab starts after the button");
    });
  }

  [Test]
  public void A_press_on_the_application_button_clicks_it_and_a_press_beside_it_still_selects_tabs() {
    var button = new RibbonApplicationButton();
    var window = Create(button);
    var clicks = 0;
    button.Click += (_, _) => ++clicks;

    window.RibbonCanvas.RaiseMouseDown(10, 5);
    var selectedAfterButton = window.Ribbon.SelectedIndex;
    window.RibbonCanvas.RaiseMouseDown(52 + 52 + 5, 5); // past the button (52) and "Home" (28 + 24): "View"

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(selectedAfterButton, Is.EqualTo(0), "the button is not a tab");
      Assert.That(window.Ribbon.SelectedIndex, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_disabled_application_button_does_nothing() {
    var (backstage, _, _, _, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage, Enabled = false });

    window.RibbonCanvas.RaiseMouseDown(10, 5);

    Assert.That(backstage.IsOpen, Is.False);
  }

  // --- the backstage ----------------------------------------------------------------------------

  [Test]
  public void The_backstage_covers_the_client_area_hiding_the_tabs_and_escape_restores_them() {
    var (backstage, info, _, _, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });

    window.RibbonCanvas.RaiseMouseDown(10, 5);

    Assert.Multiple(() => {
      Assert.That(backstage.IsOpen);
      Assert.That(window.Ribbon.IsBackstageOpen);
      Assert.That(backstage.Bounds, Is.EqualTo(new Rectangle(Point.Empty, window.Form.ClientSize)), "the whole client area, below the title bar");
      Assert.That(window.Form.Controls[^1], Is.SameAs(backstage), "on top of the ribbon and the document");
      Assert.That(backstage.Visible);
      Assert.That(backstage.SelectedPage, Is.SameAs(info), "the first page shows");
    });

    window.CanvasOf(backstage).RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(backstage.IsOpen, Is.False);
      Assert.That(window.Ribbon.IsBackstageOpen, Is.False);
      Assert.That(backstage.Visible, Is.False, "the ribbon tabs show again");
      Assert.That(window.Ribbon.Visible);
    });
  }

  [Test]
  public void The_back_arrow_closes_the_backstage() {
    var (backstage, _, _, _, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });
    window.RibbonCanvas.RaiseMouseDown(10, 5);
    var closed = 0;
    backstage.Closed += (_, _) => ++closed;

    window.CanvasOf(backstage).RaiseMouseDown(10, backstage.RowHeight / 2);

    Assert.Multiple(() => {
      Assert.That(backstage.IsOpen, Is.False);
      Assert.That(closed, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_page_realizes_its_content_only_on_first_show() {
    var (backstage, _, settings, _, content) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });
    window.RibbonCanvas.RaiseMouseDown(10, 5);
    var before = (content.Parent, content.Backend);
    var selected = new List<BackstagePage>();
    backstage.PageSelected += (_, e) => selected.Add(e.Page);

    window.CanvasOf(backstage).RaiseMouseDown(10, (3 * backstage.RowHeight) + 5); // back, Info, Save, Settings

    Assert.Multiple(() => {
      Assert.That(before.Parent, Is.Null, "not part of the backstage before it was shown");
      Assert.That(before.Backend, Is.Null, "and so not realized");
      Assert.That(content.Parent, Is.SameAs(backstage));
      Assert.That(content.Backend, Is.SameAs(window.Backend), "realized on first show");
      Assert.That(content.Bounds, Is.EqualTo(backstage.ContentBounds), "beside the command list");
      Assert.That(selected, Is.EqualTo(new[] { settings }));
    });
  }

  [Test]
  public void A_command_raises_click_and_closes_the_backstage() {
    var (backstage, _, _, save, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });
    window.RibbonCanvas.RaiseMouseDown(10, 5);
    var clicks = 0;
    save.Click += (_, _) => ++clicks;

    window.CanvasOf(backstage).RaiseMouseDown(10, (2 * backstage.RowHeight) + 5);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(backstage.IsOpen, Is.False);
    });
  }

  [Test]
  public void Arrows_and_enter_walk_and_choose_the_list() {
    var (backstage, _, settings, save, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });
    window.RibbonCanvas.RaiseMouseDown(10, 5);
    var canvas = window.CanvasOf(backstage);
    save.Enabled = false;

    canvas.RaiseKeyDown(Keys.Down); // Info → (Save is disabled) → Settings
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(backstage.SelectedPage, Is.SameAs(settings));

    canvas.RaiseKeyDown(Keys.Up);
    canvas.RaiseKeyDown(Keys.Up);
    canvas.RaiseKeyDown(Keys.Enter); // the back arrow

    Assert.That(backstage.IsOpen, Is.False);
  }

  [Test]
  public void Closing_returns_the_keyboard_to_where_it_was() {
    var (backstage, _, _, _, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });
    window.RibbonCanvas.RaiseMouseDown(10, 5); // the press focuses the ribbon first

    Assume.That(backstage.Focused);
    window.CanvasOf(backstage).RaiseKeyDown(Keys.Escape);

    Assert.That(window.Ribbon.Focused);
  }

  [Test]
  public void The_backstage_follows_the_form_size_while_open() {
    var (backstage, _, _, _, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });
    window.RibbonCanvas.RaiseMouseDown(10, 5);

    window.Form.Size = new Size(800, 500);

    Assert.That(backstage.Bounds, Is.EqualTo(new Rectangle(Point.Empty, window.Form.ClientSize)));
  }

  [Test]
  public void An_application_button_shortcut_opens_the_backstage_from_anywhere() {
    var (backstage, _, _, _, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage, ShortcutKeys = Keys.Alt | Keys.F });

    var handled = window.Form.ProcessDialogKey(window.Document, new KeyEventArgs(Keys.F, KeyModifiers.Alt));

    Assert.Multiple(() => {
      Assert.That(handled);
      Assert.That(backstage.IsOpen);
    });
  }

  [Test]
  public void The_backstage_paints_its_list_and_the_page_heading() {
    var (backstage, _, _, _, _) = CreateBackstage();
    var window = Create(new RibbonApplicationButton { Backstage = backstage });
    window.RibbonCanvas.RaiseMouseDown(10, 5);

    var g = window.CanvasOf(backstage).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(backstage.Theme.Accent)} 0,0,{backstage.ListWidth},{backstage.Height}"), "the accent command column");
      Assert.That(g.DrewText("Save"));
      Assert.That(g.DrewText("Settings"));
      Assert.That(g.Operations.Count(o => o.StartsWith("line ")), Is.EqualTo(3), "the back arrow");
      Assert.That(g.TextDraws.Count(t => t.Text == "Info"), Is.EqualTo(2), "the list entry and the page heading");
      Assert.That(g.TextDraws.Single(t => t.Text == "Info" && t.Font.SizeInPoints > backstage.Theme.DefaultFont.SizeInPoints), Is.Not.Null);
    });
  }

  // --- the application menu ---------------------------------------------------------------------

  [Test]
  public void Without_a_backstage_the_button_drops_its_menu_with_the_recent_items_pinned_first() {
    var recent = new RecentItems();
    recent.Add("/docs/old.txt", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    recent.Add("/docs/new.txt", new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
    recent.Add("/docs/kept.txt", new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    recent.SetPinned("/docs/kept.txt", true);
    var menu = new ApplicationMenu { RecentItems = recent };
    menu.Items.Add(new ToolStripMenuItem("New"));
    var window = Create(new RibbonApplicationButton { Menu = menu });
    RecentItem? chosen = null;
    menu.RecentItemClicked += (_, e) => chosen = e.Item;

    window.RibbonCanvas.RaiseMouseDown(10, 5);
    var captions = menu.Items.Select(i => i is ToolStripSeparator ? "-" : i.Text).ToArray();
    menu.Items.Last().PerformClick();

    Assert.Multiple(() => {
      Assert.That(menu.IsOpen);
      Assert.That(captions, Is.EqualTo(new[] { "New", "-", "Recent", "kept.txt", "-", "new.txt", "old.txt" }));
      Assert.That(menu.Items.First(i => i.Text == "kept.txt").ToolTipText, Is.EqualTo("/docs/kept.txt"));
      Assert.That(chosen?.Path, Is.EqualTo("/docs/old.txt"));
    });
  }

  [Test]
  public void The_recent_section_is_rebuilt_on_every_open() {
    var recent = new RecentItems();
    var menu = new ApplicationMenu { RecentItems = recent };
    menu.Items.Add(new ToolStripMenuItem("New"));
    recent.Add("/a.txt");
    menu.RebuildRecentSection();
    recent.Remove("/a.txt");
    recent.Add("/b.txt");

    menu.RebuildRecentSection();

    Assert.That(menu.Items.Select(i => i.Text), Is.EqualTo(new[] { "New", "", "Recent", "b.txt" }));
  }

  // --- recent items -----------------------------------------------------------------------------

  [Test]
  public void A_pinned_recent_item_sorts_above_unpinned_ones() {
    var recent = new RecentItems();
    recent.Add("/a", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    recent.Add("/b", new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));
    recent.Add("/c", new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));

    recent.SetPinned("/a", true);

    Assert.That(recent.Select(r => r.Path), Is.EqualTo(new[] { "/a", "/b", "/c" }));
  }

  [Test]
  public void Using_an_item_again_moves_it_up_and_keeps_its_pin() {
    var recent = new RecentItems();
    recent.Add("/a", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    recent.Add("/b", new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));

    recent.Add("/A", new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));

    Assert.Multiple(() => {
      Assert.That(recent.Select(r => r.Path), Is.EqualTo(new[] { "/a", "/b" }), "one entry per path, compared ignoring case");
      Assert.That(recent.Count, Is.EqualTo(2));
    });
  }

  [Test]
  public void Only_unpinned_items_are_trimmed_to_the_maximum() {
    var recent = new RecentItems { MaxCount = 2 };
    recent.Add("/pinned", new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    recent.SetPinned("/pinned", true);
    for (var day = 1; day <= 4; ++day)
      recent.Add($"/{day}", new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc));

    Assert.That(recent.Select(r => r.Path), Is.EqualTo(new[] { "/pinned", "/4", "/3" }));
  }

  [Test]
  public void The_list_saves_and_loads_without_loss_and_skips_damaged_lines() {
    var recent = new RecentItems();
    recent.Add("/docs/a file.txt", new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc));
    recent.Add(@"C:\work\b.txt", new DateTime(2026, 5, 7, 0, 0, 0, DateTimeKind.Utc));
    recent.SetPinned("/docs/a file.txt", true);
    var text = new StringBuilder();
    using (var writer = new StringWriter(text))
      recent.Save(writer);

    var copy = new RecentItems();
    copy.Load(new StringReader(text + "garbage\n2\t2026-01-01T00:00:00Z\t/x\n0\tnot-a-date\t/y\n"));

    Assert.Multiple(() => {
      Assert.That(copy.Select(r => (r.Path, r.Pinned, r.LastUsed)), Is.EqualTo(recent.Select(r => (r.Path, r.Pinned, r.LastUsed))));
      Assert.That(copy[1].DisplayName, Is.EqualTo(OperatingSystem.IsWindows() ? "b.txt" : @"C:\work\b.txt"));
    });
  }
}
