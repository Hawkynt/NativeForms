using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// PRD §8, #269: the Windows Forms members of <see cref="AccessibleObject"/> a port's own accessibility code
/// uses — screen bounds, hit testing, navigation, selection, keyboard shortcuts, notifications and live
/// regions — asserted on the headless backend.
/// </summary>
[TestFixture]
internal sealed class AccessibleObjectMembersTests {
  private static readonly Point Origin = new(100, 50);

  private static HeadlessPeer Realize(Control control, Rectangle? bounds = null) {
    var form = new Form { Width = 400, Height = 300 };
    control.Bounds = bounds ?? new(10, 20, 360, 240);
    form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend());
    ((HeadlessPeer)form.Peer!).ScreenOrigin = Origin;
    return (HeadlessPeer)control.Peer!;
  }

  private static ListView List(params string[] items) {
    var list = new ListView { MultiSelect = true };
    foreach (var item in items)
      list.Items.Add(new ListViewItem(item));

    return list;
  }

  private static TreeView Tree() {
    var tree = new TreeView();
    var root = tree.Nodes.Add("Root");
    root.Nodes.Add("One");
    root.Nodes.Add("Two");
    root.Nodes.Add("Three");
    root.Expand();
    tree.Nodes.Add("Last");
    return tree;
  }

  [Test]
  public void Given_A_shown_list_Then_an_items_bounds_are_on_screen() {
    var list = List("a", "b");
    Realize(list);
    var item = list.AccessibilityObject.GetChild(1)!;
    var client = list.GetItemBounds(1);
    Assert.That(item.Bounds, Is.EqualTo(new Rectangle(Origin.X + 10 + client.X, Origin.Y + 20 + client.Y, client.Width, client.Height)));
    Assert.That(list.AccessibilityObject.Bounds, Is.EqualTo(new Rectangle(Origin.X + 10, Origin.Y + 20, 360, 240)));
  }

  [Test]
  public void Given_A_list_not_shown_Then_its_items_have_no_bounds() {
    var list = List("a");
    Assert.That(list.AccessibilityObject.GetChild(0)!.Bounds, Is.EqualTo(Rectangle.Empty));
  }

  [Test]
  public void Given_A_screen_point_on_an_item_When_hit_tested_Then_the_item_answers() {
    var list = List("a", "b", "c");
    Realize(list);
    var element = list.AccessibilityObject;
    var second = element.GetChild(1)!.Bounds;

    Assert.That(element.HitTest(second.X + 2, second.Y + 2), Is.SameAs(element.GetChild(1)));
    Assert.That(element.HitTest(Origin.X + 10 + 300, Origin.Y + 20 + 230), Is.SameAs(element), "on the list, off its items");
    Assert.That(element.HitTest(0, 0), Is.Null, "outside the list");
  }

  [Test]
  public void Given_A_tree_When_a_point_on_a_nested_node_is_hit_tested_Then_that_node_answers() {
    var tree = Tree();
    Realize(tree);
    var root = tree.AccessibilityObject;
    var two = root.GetChild(0)!.GetChild(1)!;
    var bounds = two.Bounds;
    Assert.That(root.HitTest(bounds.X + 30, bounds.Y + 1), Is.SameAs(two));
  }

  [Test]
  public void Given_A_custom_element_without_a_hit_test_Then_the_default_finds_its_child_by_bounds() {
    var strip = new TabStrip();
    Realize(strip);
    var element = strip.AccessibilityObject;
    var tab = element.GetChild(1)!;
    Assert.That(element.HitTest(tab.Bounds.X + 1, tab.Bounds.Y + 1), Is.SameAs(tab));
    Assert.That(tab.HitTest(tab.Bounds.X + 1, tab.Bounds.Y + 1), Is.SameAs(tab));
  }

  [Test]
  public void Given_Tree_nodes_When_navigated_Then_children_and_siblings_follow_the_tree() {
    var tree = Tree();
    Realize(tree);
    var root = tree.AccessibilityObject.GetChild(0)!;
    Assert.That(root.Navigate(AccessibleNavigation.FirstChild)!.Name, Is.EqualTo("One"));
    Assert.That(root.Navigate(AccessibleNavigation.LastChild)!.Name, Is.EqualTo("Three"));
    Assert.That(root.GetChild(0)!.Navigate(AccessibleNavigation.Next)!.Name, Is.EqualTo("Two"));
    Assert.That(root.GetChild(1)!.Navigate(AccessibleNavigation.Previous)!.Name, Is.EqualTo("One"));
    Assert.That(root.GetChild(0)!.Navigate(AccessibleNavigation.Previous), Is.Null);
    Assert.That(root.Navigate(AccessibleNavigation.Next)!.Name, Is.EqualTo("Last"));
  }

  [Test]
  public void Given_Tabs_side_by_side_When_navigated_left_and_right_Then_the_nearest_tab_answers() {
    var strip = new TabStrip();
    Realize(strip);
    var middle = strip.AccessibilityObject.GetChild(1)!;
    Assert.That(middle.Navigate(AccessibleNavigation.Right)!.Name, Is.EqualTo("Third"));
    Assert.That(middle.Navigate(AccessibleNavigation.Left)!.Name, Is.EqualTo("First"));
    Assert.That(middle.Navigate(AccessibleNavigation.Up), Is.Null);
  }

  [Test]
  public void Given_Controls_in_a_form_When_their_elements_are_navigated_Then_they_walk_the_control_tree() {
    var first = new Button { Text = "First" };
    var second = new Button { Text = "Second" };
    var form = new Form();
    form.Controls.Add(first);
    form.Controls.Add(second);
    Application.Run(form, new HeadlessBackend());

    Assert.That(first.AccessibilityObject.Parent, Is.SameAs(form.AccessibilityObject));
    Assert.That(first.AccessibilityObject.Navigate(AccessibleNavigation.Next), Is.SameAs(second.AccessibilityObject));
    Assert.That(second.AccessibilityObject.Navigate(AccessibleNavigation.Previous), Is.SameAs(first.AccessibilityObject));
    Assert.That(form.AccessibilityObject.Navigate(AccessibleNavigation.FirstChild), Is.SameAs(first.AccessibilityObject));
    Assert.That(form.AccessibilityObject.Parent, Is.Null);
  }

  [Test]
  public void Given_A_multi_select_list_When_items_are_selected_through_their_elements_Then_the_selection_follows() {
    var list = List("a", "b", "c");
    Realize(list);
    var items = list.AccessibilityObject;

    items.GetChild(0)!.Select(AccessibleSelection.TakeSelection);
    items.GetChild(2)!.Select(AccessibleSelection.AddSelection);
    Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 0, 2 }));
    Assert.That(items.GetSelected(), Is.SameAs(items.GetChild(0)));

    items.GetChild(0)!.Select(AccessibleSelection.RemoveSelection);
    Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 2 }));

    items.GetChild(1)!.Select(AccessibleSelection.TakeSelection | AccessibleSelection.TakeFocus);
    Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 1 }));
    Assert.That(items.GetFocused(), Is.SameAs(items.GetChild(1)));
  }

  [Test]
  public void Given_A_tree_When_a_node_takes_the_selection_Then_it_is_the_selected_node() {
    var tree = Tree();
    Realize(tree);
    var node = tree.AccessibilityObject.GetChild(0)!.GetChild(2)!;
    node.Select(AccessibleSelection.TakeSelection);
    Assert.That(tree.SelectedNode!.Text, Is.EqualTo("Three"));
    Assert.That(tree.AccessibilityObject.GetSelected(), Is.SameAs(node));
  }

  [Test]
  public void Given_A_button_with_a_mnemonic_Then_its_shortcut_is_Alt_and_the_letter() {
    var button = new Button { Text = "&Save" };
    Assert.That(button.AccessibilityObject.KeyboardShortcut, Is.EqualTo("Alt+S"));
    Assert.That(new Button { Text = "Plain" }.AccessibilityObject.KeyboardShortcut, Is.Null);
  }

  private static IEnumerable<TestCaseData> Captions() {
    yield return new(new Label { Text = "&Name" }, "Name");
    yield return new(new Button { Text = "&Save && close" }, "Save & close");
    yield return new(new CheckBox { Text = "Remember &me" }, "Remember me");
    yield return new(new RadioButton { Text = "S&mall", UseNativeWidget = false }, "Small");
    yield return new(new GroupBox { Text = "Si&ze" }, "Size");
    yield return new(new Label { Text = "&Literal", UseMnemonic = false }, "&Literal");
    yield return new(new Button { Text = "&Literal", UseMnemonic = false }, "&Literal");
    yield return new(new Label { Text = "&Name", AccessibleName = "R&D" }, "R&D");
    yield return new(new TextBox { Text = "R&D" }, "R&D");
  }

  [TestCaseSource(nameof(Captions))]
  public void Given_A_caption_with_an_ampersand_Then_the_name_is_what_the_user_sees(Control control, string name) {
    var form = new Form();
    form.Controls.Add(control);
    Assert.That(control.AccessibilityObject.Name, Is.EqualTo(name));
  }

  [Test]
  public void Given_A_shown_label_When_its_ampersand_becomes_a_mnemonic_Then_the_platform_gets_the_name_anew() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var label = new Label { Text = "&Name", UseMnemonic = false };
    form.Controls.Add(label);
    Application.Run(form, backend);
    var peer = (HeadlessPeer)label.Peer!;
    Assert.That(peer.AccessibleName, Is.EqualTo("&Name"));
    label.UseMnemonic = true;
    Assert.That(peer.AccessibleName, Is.EqualTo("Name"));
  }

  [Test]
  public void Given_A_text_box_after_a_label_with_a_mnemonic_Then_the_box_takes_the_labels_shortcut() {
    var form = new Form();
    var label = new Label { Text = "&Name:", TabIndex = 0 };
    var box = new TextBox { TabIndex = 1 };
    form.Controls.Add(label);
    form.Controls.Add(box);
    Assert.That(box.AccessibilityObject.KeyboardShortcut, Is.EqualTo("Alt+N"));
  }

  [Test]
  public void Given_A_controls_element_When_its_name_is_set_Then_the_control_is_renamed_for_assistive_technology() {
    var button = new Button { Text = "OK" };
    button.AccessibilityObject.Name = "Confirm order";
    Assert.That(button.AccessibleName, Is.EqualTo("Confirm order"));
    Assert.That(button.AccessibilityObject.Name, Is.EqualTo("Confirm order"));
  }

  [Test]
  public void Given_A_control_with_its_own_element_When_it_notifies_clients_by_child_id_Then_the_child_is_raised() {
    var strip = new TabStrip();
    var peer = Realize(strip);
    var element = strip.AccessibilityObject;

    strip.Notify(AccessibleEvent.Focus, 2);
    strip.Notify(AccessibleEvent.NameChange, -1);
    ((ControlAccessibleObject)element).NotifyClients(AccessibleEvent.Selection, 0);
    ((ControlAccessibleObject)element).NotifyClients(AccessibleEvent.LocationChange, -4, 1);
    strip.NotifyById(AccessibleEvent.StateChange, 7);

    Assert.That(peer.AccessibleEvents, Is.EqualTo(new (AccessibleEvent, AccessibleObject)[] {
      (AccessibleEvent.Focus, element.GetChild(2)!),
      (AccessibleEvent.NameChange, element),
      (AccessibleEvent.Selection, element.GetChild(0)!),
      (AccessibleEvent.LocationChange, element.GetChild(1)!),
      (AccessibleEvent.StateChange, strip.Extra),
    }));
  }

  [Test]
  public void Given_No_client_asked_When_a_control_notifies_clients_Then_nothing_is_raised_or_made() {
    var strip = new TabStrip();
    var peer = Realize(strip);
    strip.Notify(AccessibleEvent.Focus, 1);
    Assert.That(peer.AccessibleEvents, Is.Null);
    Assert.That(strip.HasAccessibilityObject, Is.False);
  }

  [Test]
  public void Given_A_custom_element_that_is_not_a_control_element_Then_its_owner_is_the_control() {
    var strip = new TabStrip();
    Realize(strip);
    Assert.That(strip.AccessibilityObject.Owner, Is.SameAs(strip));
    Assert.That(strip.AccessibilityObject.GetChild(0)!.Owner, Is.SameAs(strip));
  }

  [Test]
  public void Given_A_live_label_When_its_element_raises_a_live_region_change_Then_its_text_is_announced() {
    var label = new Label { Text = "Saved", LiveSetting = AutomationLiveSetting.Polite };
    var peer = Realize(label);
    Assert.That(label.AccessibilityObject.RaiseLiveRegionChanged(), Is.True);
    Assert.That(peer.LiveRegions, Does.Contain(("Saved", AutomationLiveSetting.Polite)));
  }

  [Test]
  public void Given_A_control_that_is_no_live_region_When_its_element_raises_a_live_region_change_Then_it_throws()
      => Assert.That(() => new Button().AccessibilityObject.RaiseLiveRegionChanged(), Throws.InvalidOperationException);

  [Test]
  public void Given_A_shown_control_When_an_automation_notification_is_raised_Then_it_is_announced_by_its_importance() {
    var button = new Button { Text = "Upload" };
    var peer = Realize(button);
    Assert.That(button.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantAll, "Upload finished"), Is.True);
    Assert.That(button.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, "3 of 5"), Is.True);
    Assert.That(peer.LiveRegions, Is.EqualTo(new[] { ("Upload finished", AutomationLiveSetting.Assertive), ("3 of 5", AutomationLiveSetting.Polite) }));
  }

  [Test]
  public void Given_A_control_not_shown_When_an_automation_notification_is_raised_Then_nothing_is_told()
      => Assert.That(new Button().AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other, AutomationNotificationProcessing.All, "x"), Is.False);

  [Test]
  public void Given_A_tool_strip_item_element_When_a_state_is_added_Then_it_reports_it() {
    var element = new ToolStripButton("Bold").AccessibilityObject;
    ((ToolStripItem.ToolStripItemAccessibleObject)element).AddState(AccessibleStates.HasPopup);
    Assert.That(element.State.HasFlag(AccessibleStates.HasPopup));
  }

  [Test]
  public void Given_A_domain_item_element_Then_it_is_a_named_list_item_under_its_parent() {
    var parent = new DomainUpDown().AccessibilityObject;
    var item = new DomainUpDown.DomainItemAccessibleObject("Medium", parent);
    Assert.That((item.Name, item.Value, item.Role, item.Parent), Is.EqualTo(("Medium", "Medium", AccessibleRole.ListItem, parent)));
    item.Name = "Large";
    Assert.That(item.Value, Is.EqualTo("Large"));
  }

  [Test]
  public void Given_A_hosted_controls_element_Then_its_parent_is_the_hosting_items() {
    var box = new ComboBox();
    var host = new ToolStripControlHost(box);
    var element = new ToolStripControlHost.ToolStripHostedControlAccessibleObject(box, host);
    Assert.That(element.Owner, Is.SameAs(box));
    Assert.That(element.Parent, Is.SameAs(host.AccessibilityObject));
  }

  [Test]
  public void Given_A_controls_element_Then_its_handle_is_the_controls_until_one_is_set() {
    var button = new Button();
    var peer = Realize(button);
    var element = (ControlAccessibleObject)button.AccessibilityObject;
    Assert.That(element.Handle, Is.EqualTo(button.Handle));
    element.Handle = 42;
    Assert.That(element.Handle, Is.EqualTo((nint)42));
    Assert.That(peer, Is.Not.Null);
  }

  /// <summary>
  /// A custom control written the Windows Forms way: three tabs it paints itself, published as plain
  /// <see cref="AccessibleObject"/> parts of a <see cref="ControlAccessibleObject"/> subclass, with screen
  /// bounds — the shape of DockPanelSuite's tab strips.
  /// </summary>
  private sealed class TabStrip : OwnerDrawnControl {
    private static readonly string[] Names = ["First", "Second", "Third"];

    public AccessibleObject Extra { get; } = new();

    public void Notify(AccessibleEvent kind, int child) => this.AccessibilityNotifyClients(kind, child);

    public void NotifyById(AccessibleEvent kind, int objectId) => this.AccessibilityNotifyClients(kind, objectId, 0);

    protected override AccessibleObject? GetAccessibilityObjectById(int objectId) => objectId == 7 ? this.Extra : null;

    protected override AccessibleObject CreateAccessibilityInstance() => new StripObject(this);

    private sealed class StripObject(TabStrip strip) : ControlAccessibleObject(strip) {
      private readonly TabObject[] _tabs = [new(strip, 0), new(strip, 1), new(strip, 2)];

      public override AccessibleRole Role => AccessibleRole.PageTabList;

      public override int GetChildCount() => 3;

      public override AccessibleObject? GetChild(int index) => (uint)index < 3 ? _tabs[index] : null;
    }

    private sealed class TabObject(TabStrip strip, int index) : AccessibleObject {
      public override string Name => Names[index];

      public override AccessibleRole Role => AccessibleRole.PageTab;

      public override AccessibleObject Parent => strip.AccessibilityObject;

      public override Rectangle Bounds => strip.RectangleToScreen(new(index * 60, 0, 60, 20));
    }
  }
}
