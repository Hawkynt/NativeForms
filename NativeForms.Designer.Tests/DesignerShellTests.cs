using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#202: the shell built from the toolkit's own controls: ribbon, backstage, hamburger menu, dock panes, status bar.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerShellTests {
  private sealed class Prompts : IDesignerPrompts {
    public SaveChoice AskSaveChanges(string documentName) => SaveChoice.Discard;
    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;
    public string? AskOpenFile() => null;
    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;
    public string? AskSaveAsFile(string current) => null;
    public void ShowError(string message) => this.Errors.Add(message);
    public List<string> Errors { get; } = [];
  }

  [TearDown]
  public void Restore() {
    Application.StopFollowingSystemTheme();
    Application.Theme = null;
  }

  private static DesignerWindow Window(DesignerSettings? settings = null, string? path = null)
    => new(new Prompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false, settings, path);

  /// <summary>Every menu item of a menu, sub-menus included.</summary>
  private static List<ToolStripItem> AllItems(IEnumerable<ToolStripItem> items) {
    List<ToolStripItem> all = [];
    foreach (var item in items) {
      all.Add(item);
      if (item is ToolStripMenuItem menu)
        all.AddRange(AllItems(menu.DropDownItems.Cast<ToolStripItem>()));
    }

    return all;
  }

  private static IEnumerable<ToolStripItem> RibbonItems(RibbonTab tab) => tab.Groups.SelectMany(g => g.Items.Cast<ToolStripItem>());

  #region Acceptance

  [Test]
  public void Given_A_fresh_profile_Then_the_toolbox_is_left_outline_and_properties_right_and_errors_bottom() {
    var window = Window();

    Assert.Multiple(() => {
      Assert.That((window.ToolboxPane.DockState, window.ToolboxPane.DockEdge), Is.EqualTo((DockState.Docked, DockEdge.Left)));
      Assert.That((window.OutlinePane.DockState, window.OutlinePane.DockEdge), Is.EqualTo((DockState.Docked, DockEdge.Right)));
      Assert.That((window.PropertiesPane.DockState, window.PropertiesPane.DockEdge), Is.EqualTo((DockState.Docked, DockEdge.Right)));
      Assert.That((window.ErrorsPane.DockState, window.ErrorsPane.DockEdge), Is.EqualTo((DockState.Docked, DockEdge.Bottom)));
      Assert.That(window.DocumentPane.DockState, Is.EqualTo(DockState.Document));
      Assert.That(window.Panes.Contents, Has.Count.EqualTo(5));
    });
  }

  [Test]
  public void Given_Panes_rearranged_and_the_app_restarted_Then_the_layout_is_restored() {
    using var scratch = new ScratchFolder();
    var path = scratch.File("settings.json");
    var first = Window(DesignerSettings.Load(path), path);
    first.Panes.DockToEdge(first.OutlinePane, DockEdge.Left);
    first.ErrorsPane.DockState = DockState.Hidden;
    first.SaveLayout();

    var second = Window(DesignerSettings.Load(path), path);
    Assert.Multiple(() => {
      Assert.That(second.OutlinePane.DockEdge, Is.EqualTo(DockEdge.Left));
      Assert.That(second.ErrorsPane.DockState, Is.EqualTo(DockState.Hidden));
      Assert.That(second.PropertiesPane.DockEdge, Is.EqualTo(DockEdge.Right));
      Assert.That(second.DocumentPane.DockState, Is.EqualTo(DockState.Document));
    });

    second.ResetLayout();
    var third = Window(DesignerSettings.Load(path), path);
    Assert.Multiple(() => {
      Assert.That(second.OutlinePane.DockEdge, Is.EqualTo(DockEdge.Right), "Reset layout");
      Assert.That(second.ErrorsPane.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(DesignerSettings.Load(path).Layout, Is.Null, "the saved layout is forgotten");
      Assert.That(third.OutlinePane.DockEdge, Is.EqualTo(DockEdge.Right));
    });
  }

  [Test]
  public void Given_A_damaged_saved_layout_Then_the_default_one_is_used() {
    var window = Window(new DesignerSettings { Layout = "not a layout" });

    Assert.Multiple(() => {
      Assert.That(window.DocumentPane.DockState, Is.EqualTo(DockState.Document));
      Assert.That(window.ToolboxPane.DockEdge, Is.EqualTo(DockEdge.Left));
    });
  }

  [Test]
  public void Given_A_window_narrower_than_the_ribbons_minimum_Then_the_ribbon_minimizes_and_the_hamburger_offers_the_same_commands() {
    var window = Window();
    Assert.Multiple(() => {
      Assert.That(window.IsNarrow, Is.False);
      Assert.That(window.Ribbon.Minimized, Is.False);
      Assert.That(window.Ribbon.QuickAccessItems, Does.Not.Contain(window.HamburgerButton));
    });

    window.ClientSize = new(DesignerWindow.MinimumRibbonWidth - 40, 600);
    var menu = AllItems(window.HamburgerMenu.Items.Cast<ToolStripItem>());
    var missing = window.Ribbon.Tabs
      .Where(t => !ReferenceEquals(t, window.ControlTab))
      .SelectMany(RibbonItems)
      .Select(i => (string)i.Tag!)
      .Where(id => !window.Commands[id].Views.OfType<ToolStripMenuItem>().Any(menu.Contains))
      .ToList();
    Assert.Multiple(() => {
      Assert.That(window.IsNarrow, Is.True);
      Assert.That(window.Ribbon.Minimized, Is.True);
      Assert.That(window.Ribbon.QuickAccessItems, Does.Contain(window.HamburgerButton));
      Assert.That(window.HamburgerButton.DropDownMenu, Is.SameAs(window.HamburgerMenu));
      Assert.That(missing, Is.Empty, "ribbon commands the hamburger menu lacks");
      Assert.That(menu.Select(i => i.Text), Is.SupersetOf(new[] { "&New", "&Open", "&Recent", "&Save", "Save &As", "E&xit", "&Rules" }), "and the backstage's");
    });

    window.ClientSize = new(1000, 600);
    Assert.Multiple(() => {
      Assert.That(window.Ribbon.Minimized, Is.False, "a wide window gets the ribbon back");
      Assert.That(window.Ribbon.QuickAccessItems, Does.Not.Contain(window.HamburgerButton));
    });
  }

  [Test]
  public void Given_The_insert_tab_Then_clicking_a_gallery_item_adds_that_control_like_a_toolbox_double_click() {
    using var scratch = new ScratchFolder();
    var file = scratch.MainForm();
    var byRibbon = Window();
    var byToolbox = Window();
    Assert.That(byRibbon.Open(file) && byToolbox.Open(file), Is.True);
    byRibbon.Surface!.Selection.Set("panel1");
    byToolbox.Surface!.Selection.Set("panel1");

    var button = RibbonItems(byRibbon.InsertTab).Single(i => (string?)i.Tag == "insert.Button");
    button.PerformClick();
    byToolbox.AddFromToolbox("Button");

    Assert.Multiple(() => {
      Assert.That(byRibbon.Surface.Selection.Primary, Is.EqualTo("button1"));
      Assert.That(byRibbon.Surface.Scene.ParentOf("button1"), Is.EqualTo("panel1"), "into the selected container");
      Assert.That(byRibbon.Session!.History.Text, Is.EqualTo(byToolbox.Session!.History.Text));
    });
  }

  #endregion

  [Test]
  public void The_insert_tab_has_the_toolbox_categories_in_groups_short_enough_for_a_flyout() {
    var window = Window();
    var groups = ToolboxView.Groups(ToolkitCatalog.Catalog);

    var categoryOfGroup = window.InsertTab.Groups.Select(g => groups.Single(c => g.Text == c.Category || g.Text.StartsWith(c.Category + " ", StringComparison.Ordinal)).Category);
    Assert.Multiple(() => {
      Assert.That(categoryOfGroup.Distinct(), Is.EqualTo(groups.Select(g => g.Category)));
      Assert.That(window.InsertTab.Groups.All(g => g.Items.Count <= DesignerWindow.InsertGroupSize), Is.True);
      Assert.That(window.InsertTab.Groups.Count, Is.GreaterThan(groups.Count), "the toolkit has a category too big for one group");
      Assert.That(RibbonItems(window.InsertTab).Select(i => i.Text), Is.EqualTo(groups.SelectMany(g => g.Types).Select(t => t.Name)), "every control, in toolbox order");
      Assert.That(RibbonItems(window.InsertTab).All(i => !i.Enabled), Is.True, "nothing to insert into without a form");
    });
  }

  [Test]
  public void The_pane_commands_carry_the_shortcuts_and_their_tooltips_show_them() {
    var window = Window();

    Assert.Multiple(() => {
      Assert.That(window.Commands["view.properties"].ShortcutKeys, Is.EqualTo(Keys.F4));
      Assert.That(window.Commands["view.toolbox"].ShortcutKeys, Is.EqualTo(Keys.Control | Keys.Alt | Keys.X));
      Assert.That(window.Commands["file.save"].Views.OfType<RibbonItem>().All(i => i.ShortcutKeys == (Keys.Control | Keys.S)), Is.True);
      Assert.That(window.Commands["view.toolbox"].ToolTip, Is.EqualTo("Toolbox (Ctrl+Alt+X)"));
      Assert.That(window.Commands["edit.delete"].ToolTip, Is.EqualTo("Delete (Del)"));
      Assert.That(window.Commands["view.properties"].Views.All(v => v.ToolTipText == "Properties (F4)"), Is.True);
    });
  }

  [Test]
  public void A_closed_tool_pane_hides_and_its_view_command_brings_it_back() {
    var window = Window();

    Assert.That(window.Panes.Close(window.ToolboxPane), Is.False, "closing only hides");
    Assert.That(window.ToolboxPane.DockState, Is.EqualTo(DockState.Hidden));

    window.Commands["view.toolbox"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.ToolboxPane.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(window.ToolboxPane.DockEdge, Is.EqualTo(DockEdge.Left));
    });
  }

  [Test]
  public void Position_tools_are_enabled_for_the_selection_they_can_act_on() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    window.Surface!.Selection.Set("okButton");
    Assert.That(window.Commands["position.swap"].Enabled, Is.False);
    window.Commands["target.form"].Execute();
    Assert.That(window.Commands["align.centers"].Enabled, Is.True);
    window.Surface.Selection.Set(["okButton", "panel1"]);
    Assert.That(window.Commands["position.swap"].Enabled, Is.True);
    Assert.That(window.Commands["pack.horizontal"].Enabled, Is.True);
    Assert.That(window.Commands["flow.reverse"].Enabled, Is.False);
    window.Commands["position.swap"].Execute();
    Assert.That(window.Surface.Scene.Find("okButton")!.Top, Is.EqualTo(60));
  }

  [Test]
  public void The_alignment_target_changes_what_one_control_can_do() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    window.Surface!.Selection.Set("okButton");
    Assert.That(window.Commands["align.tops"].Enabled, Is.False);
    window.Commands["target.parent"].Execute();
    Assert.That(window.Commands["align.tops"].Enabled, Is.True);
    window.Commands["align.tops"].Execute();
    Assert.That(window.Surface.Scene.Find("okButton")!.Top, Is.Zero);
    window.Commands["edit.undo"].Execute();
    Assert.That(window.Surface.Scene.Find("okButton")!.Top, Is.EqualTo(12));
    window.Commands["target.selection"].Execute();
    Assert.That(window.Commands["align.tops"].Enabled, Is.False);
    Assert.That(window.Commands["gaps.horizontal"].Enabled, Is.False);
  }

  [Test]
  public void Given_Two_selected_controls_Then_the_align_and_size_commands_work_on_them() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    Assert.That(window.Commands["align.tops"].Enabled, Is.False);

    window.Surface!.Selection.Set(["okButton", "panel1"]);
    Assert.That(window.Commands["align.tops"].Enabled, Is.True);
    window.Commands["align.tops"].Execute();

    Assert.Multiple(() => {
      Assert.That(window.Surface.Scene.Find("panel1")!.Top, Is.EqualTo(12));
      Assert.That(window.Session!.History.UndoDescription, Is.EqualTo("Move"));
      Assert.That(window.Commands["edit.undo"].ToolTip, Does.Contain("Move"));
    });
  }

  [Test]
  public void Given_A_selected_control_Then_its_contextual_tab_shows_with_its_type_and_the_status_bar_its_bounds() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    var tools = window.Ribbon.ContextualTabGroups.Single();
    Assert.That(tools.Visible, Is.False);

    window.Surface!.Selection.Set("panel1");
    Assert.Multiple(() => {
      Assert.That(tools.Visible, Is.True);
      Assert.That(window.ControlTab.Text, Is.EqualTo("Panel"));
      Assert.That(window.SelectionText, Is.EqualTo("panel1  12, 60  200 × 120"));
    });

    window.Commands["dock.Fill"].Execute();
    Assert.That(window.Surface.Scene.Find("panel1")!.Dock, Is.EqualTo(DockStyle.Fill));

    window.Surface.Selection.Set(DesignDocument.RootName);
    Assert.That(tools.Visible, Is.False, "the form has no contextual tab");
  }

  [Test]
  public void Smart_guide_switches_apply_to_the_current_and_next_document() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    window.Commands["snap.centers"].Execute();
    Assert.That(window.Surface!.SnapFeatures.HasFlag(SnapFeatures.Centers), Is.False);
    window.Commands["snap.controlEdges"].Execute();
    window.Open(scratch.MainForm());
    Assert.That(window.Surface!.SnapFeatures.HasFlag(SnapFeatures.ControlEdges), Is.False);
    Assert.That(window.Surface.SnapFeatures.HasFlag(SnapFeatures.ContainerEdges), Is.True);
    Assert.That(window.Surface.SnapFeatures.HasFlag(SnapFeatures.Centers), Is.False);
  }

  [Test]
  public void The_snap_commands_switch_the_layout_mode_and_check_the_current_one() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());

    window.Commands["snap.grid"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.Surface!.LayoutMode, Is.EqualTo(DesignLayoutMode.SnapToGrid));
      Assert.That(window.Commands["snap.grid"].Views.OfType<RibbonToggleButton>().All(b => b.Checked), Is.True);
      Assert.That(window.Commands["snap.lines"].Views.OfType<RibbonToggleButton>().Any(b => b.Checked), Is.False);
    });

    window.Open(scratch.MainForm());
    Assert.That(window.Surface!.LayoutMode, Is.EqualTo(DesignLayoutMode.SnapToGrid), "the next document keeps it");
  }

  [Test]
  public void An_opened_form_joins_the_recent_list_which_is_saved_and_offered_in_the_menu() {
    using var scratch = new ScratchFolder();
    var path = scratch.File("settings.json");
    var file = scratch.MainForm();
    var window = Window(DesignerSettings.Load(path), path);
    window.Open(file);
    window.Recent.SetPinned(Path.GetFullPath(file), true);

    var reloaded = Window(DesignerSettings.Load(path), path);
    var recentMenu = AllItems(reloaded.HamburgerMenu.Items.Cast<ToolStripItem>()).OfType<ToolStripMenuItem>().Single(i => i.Text == "&Recent");
    Assert.Multiple(() => {
      Assert.That(reloaded.Recent.Select(r => r.Path), Is.EqualTo(new[] { Path.GetFullPath(file) }));
      Assert.That(reloaded.Recent[0].Pinned, Is.True);
      Assert.That(recentMenu.DropDownItems[0].Text, Is.EqualTo(reloaded.Recent[0].DisplayName));
      Assert.That(reloaded.Backstage.Items.Select(i => i.Text), Is.EqualTo(new[] { "New", "Open", "Import project", "Save", "Save As", "Recent", "Settings", "About", "Exit" }));
    });

    recentMenu.DropDownItems[0].PerformClick();
    Assert.That(reloaded.Session?.Paths.DesignerFile, Is.EqualTo(Path.GetFullPath(file)));
  }

  [Test]
  public void The_errors_pane_lists_the_findings() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    Assert.That(window.ErrorList.Items, Is.Empty);

    window.Surface!.Commands.Execute("component.resize", """{ "changes": [ { "component": "okButton", "x": 390, "y": 12, "width": 75, "height": 23 } ] }""");
    var row = window.ErrorList.Items.Cast<ErrorRow>().Single();
    Assert.Multiple(() => {
      Assert.That(row.Severity, Is.EqualTo("Warning"));
      Assert.That((row.Code, row.Component, row.Message), Is.EqualTo(("NFD2001", "okButton", window.Rules!.Findings[0].Message)));
      Assert.That(window.ErrorsPane.Title, Is.EqualTo("Errors (1)"));
    });
  }

  [Test]
  public void The_save_command_follows_the_dirty_flag_everywhere_it_shows() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    var save = window.Commands["file.save"];
    Assert.That(save.Views.Any(v => v.Enabled), Is.False);

    window.Surface!.History.Execute("Text", d => d.SetProperty("okButton", "Text", DesignValue.String("Save")));
    Assert.Multiple(() => {
      Assert.That(save.Views, Has.Count.GreaterThanOrEqualTo(2), "the ribbon's quick access button and the menu item");
      Assert.That(save.Views.All(v => v.Enabled), Is.True);
      Assert.That(window.Backstage.Items.Single(i => i.Text == "Save").Enabled, Is.True);
    });
  }
}
