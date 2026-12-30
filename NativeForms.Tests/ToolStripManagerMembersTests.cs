using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The strip and manager members converted WinForms code reaches for (#761): <see cref="ToolStripBase.Orientation"/>,
/// <see cref="ToolStripManager.FindToolStrip"/> and the by-name merges, the shortcut rules and
/// <see cref="ToolStripManager.VisualStylesEnabled"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ToolStripManagerMembersTests {
  private static Form Show(params Control[] controls) {
    var form = new Form();
    foreach (var control in controls)
      form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend());
    return form;
  }

  [TearDown]
  public void CloseForms() {
    foreach (var form in Form.OpenWindows().ToArray())
      form.Close();
  }

  [Test]
  public void Orientation_follows_the_layout() {
    var strip = new ToolStrip();
    var menu = new MenuStrip();

    Assert.Multiple(() => {
      Assert.That(strip.Orientation, Is.EqualTo(Orientation.Horizontal));
      strip.LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow;
      Assert.That(strip.Orientation, Is.EqualTo(Orientation.Vertical));
      strip.LayoutStyle = ToolStripLayoutStyle.StackWithOverflow;
      strip.Dock = DockStyle.Left;
      Assert.That(strip.Orientation, Is.EqualTo(Orientation.Vertical));
      Assert.That(menu.Orientation, Is.EqualTo(Orientation.Horizontal));
    });
  }

  [Test]
  public void FindToolStrip_finds_a_strip_by_name_on_an_open_form_even_inside_a_panel() {
    var panel = new Panel();
    var tools = new ToolStrip { Name = "find-tools-761" };
    panel.Controls.Add(tools);
    var menu = new MenuStrip { Name = "find-main-761" };
    Show(menu, panel);

    Assert.Multiple(() => {
      Assert.That(ToolStripManager.FindToolStrip("find-tools-761"), Is.SameAs(tools));
      Assert.That(ToolStripManager.FindToolStrip("find-main-761"), Is.SameAs(menu));
      Assert.That(ToolStripManager.FindToolStrip("find-nowhere-761"), Is.Null);
    });
  }

  [Test]
  public void Merge_and_RevertMerge_by_name_go_through_the_found_strip() {
    var target = new MenuStrip { Name = "find-main-761" };
    target.Items.Add(new ToolStripMenuItem("File"));
    Show(target);
    var source = new MenuStrip();
    source.Items.Add(new ToolStripMenuItem("Window"));

    var merged = ToolStripManager.Merge(source, "find-main-761");
    var count = target.Items.Count;
    var reverted = ToolStripManager.RevertMerge("find-main-761");

    Assert.Multiple(() => {
      Assert.That((merged, count), Is.EqualTo((true, 2)));
      Assert.That((reverted, target.Items.Count, source.Items.Count), Is.EqualTo((true, 1, 1)));
      Assert.That(ToolStripManager.Merge(source, "find-nowhere-761"), Is.False);
      Assert.That(ToolStripManager.RevertMerge("find-nowhere-761"), Is.False);
    });
  }

  [TestCase(Keys.None, false)]
  [TestCase(Keys.Delete, true)]
  [TestCase(Keys.Insert, true)]
  [TestCase(Keys.F5, true)]
  [TestCase(Keys.F24, true)]
  [TestCase(Keys.A, false)]
  [TestCase(Keys.Shift | Keys.A, false)]
  [TestCase(Keys.Control | Keys.A, true)]
  [TestCase(Keys.Alt | Keys.X, true)]
  [TestCase(Keys.Control | Keys.ControlKey, false)]
  [TestCase(Keys.Control | Keys.Shift | Keys.S, true)]
  public void IsValidShortcut_follows_the_WinForms_rule(Keys keys, bool valid)
    => Assert.That(ToolStripManager.IsValidShortcut(keys), Is.EqualTo(valid));

  [Test]
  public void IsShortcutDefined_looks_through_the_menus_of_open_forms() {
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.Add(new ToolStripMenuItem("Save") { ShortcutKeys = Keys.Control | Keys.Alt | Keys.Shift | Keys.F13 });
    var menu = new MenuStrip();
    menu.Items.Add(file);
    Show(menu);

    Assert.Multiple(() => {
      Assert.That(ToolStripManager.IsShortcutDefined(Keys.Control | Keys.Alt | Keys.Shift | Keys.F13), Is.True);
      Assert.That(ToolStripManager.IsShortcutDefined(Keys.Control | Keys.Alt | Keys.Shift | Keys.F14), Is.False);
      Assert.That(ToolStripManager.IsShortcutDefined(Keys.None), Is.False);
    });
  }

  [Test]
  public void VisualStylesEnabled_is_on_and_announces_a_change() {
    var raised = 0;
    void Count(object? sender, EventArgs e) => ++raised;
    ToolStripManager.RendererChanged += Count;
    try {
      var initially = ToolStripManager.VisualStylesEnabled;
      ToolStripManager.VisualStylesEnabled = false;
      ToolStripManager.VisualStylesEnabled = false;
      ToolStripManager.VisualStylesEnabled = true;

      Assert.That((initially, raised), Is.EqualTo((true, 2)));
    } finally {
      ToolStripManager.RendererChanged -= Count;
      ToolStripManager.VisualStylesEnabled = true;
    }
  }
}
