using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Responsive breakpoints (<see cref="Form.Breakpoints"/>): named width thresholds in logical pixels that
/// switch overridden properties at run time inside one layout pass, with hysteresis against flapping.
/// </summary>
[TestFixture]
internal sealed class BreakpointTests {
  private sealed class Shell : Form {
    public readonly Panel Sidebar = new() { Bounds = new(0, 0, 200, 400), Dock = DockStyle.Left };
    public readonly Panel Content = new() { Dock = DockStyle.Fill };
    public readonly List<string?> Applied = [];

    public Shell() {
      this.Bounds = new(0, 0, 900, 500);
      this.Controls.Add(this.Content);
      this.Controls.Add(this.Sidebar);
      this.Breakpoints.Add(new Breakpoint("Narrow", 0));
      this.Breakpoints.Add(new Breakpoint("Wide", 800));
      this.AddBreakpointOverride("Narrow", this.Sidebar, "Visible", static c => c.Visible, static (c, v) => c.Visible = v, false);
      this.AddBreakpointOverride("Narrow", this.Sidebar, "Dock", static c => c.Dock, static (c, v) => c.Dock = v, DockStyle.Top);
    }

    protected override void ApplyBreakpoint(Breakpoint? breakpoint) => this.Applied.Add(breakpoint?.Name);
  }

  private static (Shell Form, HeadlessBackend Backend) Run(double scale = 1.0) {
    var form = new Shell();
    var backend = new HeadlessBackend { DpiScale = scale };
    Application.Run(form, backend);
    return (form, backend);
  }

  [Test]
  public void Resizing_from_900_to_700_switches_to_narrow_once_and_applies_its_overrides() {
    var (form, _) = Run();
    Assume.That(form.ActiveBreakpoint?.Name, Is.EqualTo("Wide"));
    var changes = new List<(string? From, string? To)>();
    form.BreakpointChanged += (_, e) => changes.Add((e.Previous?.Name, e.Current?.Name));

    form.ClientSize = new Size(700, 500);

    Assert.Multiple(() => {
      Assert.That(changes, Is.EqualTo(new[] { ((string?)"Wide", (string?)"Narrow") }));
      Assert.That(form.ActiveBreakpoint?.Name, Is.EqualTo("Narrow"));
      Assert.That(form.Sidebar.Visible, Is.False);
      Assert.That(form.Sidebar.Dock, Is.EqualTo(DockStyle.Top));
      Assert.That(form.Applied[^1], Is.EqualTo("Narrow"), "the designer hook runs for the new breakpoint");
    });
  }

  [Test]
  public void Going_back_restores_the_values_outside_the_breakpoint() {
    var (form, _) = Run();
    form.ClientSize = new Size(700, 500);

    form.ClientSize = new Size(900, 500);

    Assert.Multiple(() => {
      Assert.That(form.ActiveBreakpoint?.Name, Is.EqualTo("Wide"));
      Assert.That(form.Sidebar.Visible, Is.True);
      Assert.That(form.Sidebar.Dock, Is.EqualTo(DockStyle.Left));
    });
  }

  [TestCase(900)]
  [TestCase(700)]
  public void A_width_oscillating_at_the_threshold_does_not_flap(int start) {
    var (form, _) = Run();
    form.ClientSize = new Size(start, 500);
    var settled = form.ActiveBreakpoint;
    var changes = 0;
    form.BreakpointChanged += (_, _) => ++changes;

    foreach (var width in new[] { 802, 798, 801, 799, 802, 798, 800 })
      form.ClientSize = new Size(width, 500);

    Assert.Multiple(() => {
      Assert.That(changes, Is.Zero);
      Assert.That(form.ActiveBreakpoint, Is.SameAs(settled));
    });
  }

  [Test]
  public void Past_the_band_the_switch_happens() {
    var (form, _) = Run();
    form.ClientSize = new Size(700, 500);

    form.ClientSize = new Size(803, 500);
    var inside = form.ActiveBreakpoint?.Name;
    form.ClientSize = new Size(804, 500);

    Assert.Multiple(() => {
      Assert.That(inside, Is.EqualTo("Narrow"), "still inside the 4 px band");
      Assert.That(form.ActiveBreakpoint?.Name, Is.EqualTo("Wide"));
    });
  }

  [Test]
  public void Widths_are_logical_pixels() {
    var (form, _) = Run(scale: 1.5);

    form.ClientSize = new Size(1100, 600); // 733 logical pixels

    Assert.That(form.ActiveBreakpoint?.Name, Is.EqualTo("Narrow"));

    form.ClientSize = new Size(1260, 600); // 840 logical pixels

    Assert.That(form.ActiveBreakpoint?.Name, Is.EqualTo("Wide"));
  }

  [Test]
  public void Dpi_and_orientation_conditions_limit_a_breakpoint() {
    var (form, _) = Run(scale: 1.0);
    form.Breakpoints.Add(new Breakpoint("Dense", 600) { MinDpiScale = 1.5 });
    form.Breakpoints.Add(new Breakpoint("Tall", 300) { Orientation = BreakpointOrientation.Portrait });

    form.ClientSize = new Size(700, 500);
    var landscape = form.ActiveBreakpoint?.Name;
    form.ClientSize = new Size(500, 900);
    var portrait = form.ActiveBreakpoint?.Name;

    Assert.Multiple(() => {
      Assert.That(landscape, Is.EqualTo("Narrow"), "Dense needs 150 %, Tall needs portrait");
      Assert.That(portrait, Is.EqualTo("Tall"));
    });
  }

  [Test]
  public void The_typical_switches_apply_in_one_layout_pass() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 900, 120) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    var table = new TableLayoutPanel { Bounds = new(0, 120, 900, 300), ColumnCount = 2 };
    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
    var details = new Panel { Bounds = new(0, 0, 300, 200) };
    var fill = new Panel { Dock = DockStyle.Fill };
    var form = new Form { Bounds = new(0, 0, 900, 500) };
    form.Controls.Add(fill);
    form.Controls.Add(ribbon);
    form.Controls.Add(table);
    form.Controls.Add(details);
    form.Breakpoints.Add(new Breakpoint("Narrow", 0));
    form.Breakpoints.Add(new Breakpoint("Wide", 800));
    form.AddBreakpointOverride("Narrow", ribbon, "Minimized", static c => c.Minimized, static (c, v) => c.Minimized = v, true);
    form.AddBreakpointOverride("Narrow", table.ColumnStyles[1], "Width", static c => c.Width, static (c, v) => c.Width = v, 0f);
    form.AddBreakpointOverride("Narrow", details, "Size", static c => c.Size, static (c, v) => c.Size = v, new Size(120, 80));
    Application.Run(form, new HeadlessBackend());
    var fillResizes = 0;
    fill.SizeChanged += (_, _) => ++fillResizes;

    form.ClientSize = new Size(700, 500);

    Assert.Multiple(() => {
      Assert.That(ribbon.Minimized);
      Assert.That(table.ColumnStyles[1].Width, Is.Zero);
      Assert.That(details.Size, Is.EqualTo(new Size(120, 80)));
      Assert.That(fillResizes, Is.EqualTo(1), "the switch and the resize share one layout pass");
    });

    form.ClientSize = new Size(900, 500);

    Assert.Multiple(() => {
      Assert.That(ribbon.Minimized, Is.False);
      Assert.That(table.ColumnStyles[1].Width, Is.EqualTo(50f));
      Assert.That(details.Size, Is.EqualTo(new Size(300, 200)));
    });
  }

  [Test]
  public void A_narrow_window_turns_the_navigation_pane_into_a_hamburger() {
    var nav = new NavigationView { Bounds = new(0, 0, 200, 400) };
    nav.AddItem("Home");
    var form = new Form { Bounds = new(0, 0, 900, 400) };
    form.Controls.Add(nav);
    form.Breakpoints.Add(new Breakpoint("Narrow", 0));
    form.Breakpoints.Add(new Breakpoint("Wide", 800));
    form.AddBreakpointOverride("Narrow", nav, "PaneDisplayMode", static c => c.PaneDisplayMode, static (c, v) => c.PaneDisplayMode = v, NavigationViewPaneDisplayMode.Minimal);
    Application.Run(form, new HeadlessBackend { ClientAreaAnimation = false });
    var wide = nav.PaneDisplayMode;

    form.ClientSize = new Size(700, 400);
    var narrow = nav.PaneDisplayMode;
    form.ClientSize = new Size(900, 400);

    Assert.Multiple(() => {
      Assert.That(wide, Is.EqualTo(NavigationViewPaneDisplayMode.Inline));
      Assert.That(narrow, Is.EqualTo(NavigationViewPaneDisplayMode.Minimal));
      Assert.That(nav.PaneDisplayMode, Is.EqualTo(NavigationViewPaneDisplayMode.Inline));
    });
  }

  [Test]
  public void An_override_added_for_the_active_breakpoint_applies_at_once() {
    var (form, _) = Run();
    var extra = new Label { Text = "wide" };
    form.Controls.Add(extra);

    form.AddBreakpointOverride("Wide", extra, "Text", static c => c.Text, static (c, v) => c.Text = v, "WIDE");

    Assert.That(extra.Text, Is.EqualTo("WIDE"));
  }

  [Test]
  public void Below_every_threshold_no_breakpoint_holds() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    form.Breakpoints.Add(new Breakpoint("Wide", 800));

    Assert.That(form.ActiveBreakpoint, Is.Null);
  }

  [Test]
  public void Breakpoint_names_are_unique() {
    var form = new Form();
    form.Breakpoints.Add(new Breakpoint("Narrow", 0));

    Assert.Throws<ArgumentException>(() => form.Breakpoints.Add(new Breakpoint("Narrow", 10)));
  }
}
