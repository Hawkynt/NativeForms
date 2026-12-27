using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A strip item's accessible element (<see cref="ToolStripItem.AccessibilityObject"/>, made by
/// <see cref="ToolStripItem.CreateAccessibilityInstance"/>) as a child of its strip's,
/// <see cref="ToolStripItem.AccessibleDefaultActionDescription"/>, and <see cref="ToolStripItem.OnRequestCommandExecute"/>,
/// which runs the command after a click.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemAccessibilityTests {
  private sealed class CustomElement(ToolStripItem item) : ToolStripItem.ToolStripItemAccessibleObject(item) {
    public override string? Name => "custom";
  }

  private sealed class CustomItem : ToolStripButton {
    protected override AccessibleObject CreateAccessibilityInstance() => new CustomElement(this);
  }

  private sealed class GatedItem : ToolStripButton {
    public bool Allow { get; set; }

    protected override void OnRequestCommandExecute(EventArgs e) {
      if (this.Allow)
        base.OnRequestCommandExecute(e);
    }
  }

  [Test]
  public void Given_a_strip_Then_its_element_has_one_child_per_item_and_each_child_knows_its_parent() {
    var (save, open) = (new ToolStripButton("&Save"), new ToolStripMenuItem("Open"));
    var strip = new ToolStrip();
    strip.Items.AddRange(save, open);
    var root = strip.AccessibilityObject;

    Assert.Multiple(() => {
      Assert.That(root.GetChildCount(), Is.EqualTo(2));
      Assert.That(root.GetChild(0), Is.SameAs(save.AccessibilityObject), "made once, kept");
      Assert.That(root.GetChild(2), Is.Null);
      Assert.That(save.AccessibilityObject.Parent, Is.SameAs(root));
      Assert.That(save.AccessibilityObject.IndexInParent, Is.EqualTo(0));
      Assert.That(save.AccessibilityObject.Owner, Is.SameAs(strip));
      Assert.That((save.AccessibilityObject.Name, save.AccessibilityObject.Role), Is.EqualTo(("Save", AccessibleRole.PushButton)));
      Assert.That(open.AccessibilityObject.Role, Is.EqualTo(AccessibleRole.MenuItem));
      Assert.That(new ToolStripButton("x").AccessibilityObject.Parent, Is.Null, "an item on no strip has none");
    });
  }

  [Test]
  public void Given_separators_and_hosted_controls_Then_the_strip_element_leaves_them_out() {
    var (save, open) = (new ToolStripButton("Save"), new ToolStripButton("Open"));
    var strip = new ToolStrip();
    strip.Items.AddRange(save, new ToolStripSeparator(), new ToolStripControlHost(new TextBox()), open);
    var root = strip.AccessibilityObject;

    Assert.Multiple(() => {
      Assert.That(root.GetChildCount(), Is.EqualTo(2), "a separator acts on nothing; a hosted control is its own element");
      Assert.That(root.GetChild(1), Is.SameAs(open.AccessibilityObject));
      Assert.That(open.AccessibilityObject.IndexInParent, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_an_icon_only_item_Then_its_element_is_named_by_its_tooltip() {
    var icon = new ToolStripButton { ToolTipText = "New" };
    var named = new ToolStripButton { ToolTipText = "New", AccessibleName = "Create" };
    var captioned = new ToolStripButton("&Save") { ToolTipText = "Save the file" };

    Assert.That(
        (icon.AccessibilityObject.Name, named.AccessibilityObject.Name, captioned.AccessibilityObject.Name),
        Is.EqualTo(("New", "Create", "Save")));
  }

  [Test]
  public void Given_an_item_Then_its_element_reports_its_state_and_its_default_action() {
    var item = new ToolStripButton("Bold") { CheckOnClick = true, Checked = true, Enabled = false, AccessibleDescription = "Bold text" };
    var menu = new ToolStripMenuItem("File");
    menu.DropDownItems.Add(new ToolStripMenuItem("Exit"));

    Assert.Multiple(() => {
      Assert.That(item.AccessibilityObject.State, Is.EqualTo(AccessibleStates.Unavailable | AccessibleStates.Checked));
      Assert.That(item.AccessibilityObject.Description, Is.EqualTo("Bold text"));
      Assert.That(item.AccessibilityObject.Role, Is.EqualTo(AccessibleRole.CheckButton));
      Assert.That(item.AccessibilityObject.DefaultAction, Is.EqualTo("Press"));
      Assert.That(menu.AccessibilityObject.DefaultAction, Is.EqualTo("Open"));
    });

    item.AccessibleDefaultActionDescription = "Toggle";
    Assert.That(item.AccessibilityObject.DefaultAction, Is.EqualTo("Toggle"));
  }

  [Test]
  public void Given_an_items_element_When_its_default_action_runs_Then_the_item_is_clicked() {
    var clicks = 0;
    var item = new ToolStripButton("Go");
    item.Click += (_, _) => ++clicks;

    item.AccessibilityObject.DoDefaultAction();

    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void Given_an_override_of_CreateAccessibilityInstance_Then_the_item_answers_with_its_element() {
    var item = new CustomItem();

    Assert.That((item.AccessibilityObject, item.AccessibilityObject.Name), Is.EqualTo((item.AccessibilityObject, "custom")));
    Assert.That(item.AccessibilityObject, Is.InstanceOf<CustomElement>());
  }

  [Test]
  public void Given_a_command_When_the_item_is_clicked_Then_OnRequestCommandExecute_decides_whether_it_runs() {
    var runs = 0;
    var item = new GatedItem { Command = new RelayCommand(() => ++runs) };

    item.PerformClick();
    item.Allow = true;
    item.PerformClick();

    Assert.That(runs, Is.EqualTo(1));
  }
}
