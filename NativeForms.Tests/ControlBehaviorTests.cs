using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

[Bindable]
internal partial class BehaviorModel : ObservableObject {
  private int _index = 1;
  private int _value = 50;
  private object? _node;

  public int Index { get => _index; set => this.SetProperty(ref _index, value); }
  public int Value { get => _value; set => this.SetProperty(ref _value, value); }
  public object? Node { get => _node; set => this.SetProperty(ref _node, value); }
}

/// <summary>
/// #1177: <see cref="Application.ControlBehavior"/> switches the peculiarities of Windows Forms on. The events themselves are
/// compared by <see cref="SelectionEventTests"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ControlBehaviorTests {
  [TearDown]
  public void Restore() => Application.ResetControlBehavior();

  private static void Show(Control control) {
    var form = new Form();
    form.Controls.Add(control);
    form.RealizeWindow(new HeadlessBackend());
  }

  private static T Filled<T>() where T : Control, new() {
    var control = new T();
    foreach (var text in (ReadOnlySpan<string>)["a", "b", "c"])
      switch (control) {
        case ComboBox combo: combo.Items.Add(text); break;
        case ListBox list: list.Items.Add(text); break;
        case ListView view: view.Items.Add(new ListViewItem(text)); break;
        case TabControl tabs: tabs.TabPages.Add(new TabPage(text)); break;
      }
    return control;
  }

  private static void Bind(Control control, string property, object source, string member)
    => control.DataBindings.Add(property, source, member, false, DataSourceUpdateMode.OnPropertyChanged);

  // --- the switch ------------------------------------------------------------------------------------

  [Test]
  public void The_toolkits_own_behaviour_is_the_default()
    => Assert.That(Application.ControlBehavior, Is.EqualTo(ControlBehavior.NativeForms));

  [Test]
  public void A_library_sets_the_default_and_the_application_has_the_last_word() {
    Application.SetDefaultControlBehavior(ControlBehavior.WindowsForms);
    var asked = Application.ControlBehavior;

    Application.ControlBehavior = ControlBehavior.NativeForms;
    Application.SetDefaultControlBehavior(ControlBehavior.WindowsForms);

    Assert.Multiple(() => {
      Assert.That(asked, Is.EqualTo(ControlBehavior.WindowsForms));
      Assert.That(Application.ControlBehavior, Is.EqualTo(ControlBehavior.NativeForms));
    });
  }

  // --- what it switches ------------------------------------------------------------------------------

  [TestCase(ControlBehavior.NativeForms, 1, 1)]
  [TestCase(ControlBehavior.WindowsForms, 0, 0)]
  public void Removing_the_selected_page_selects_the_neighbour_or_the_first(ControlBehavior behavior, int expected, int events) {
    Application.ControlBehavior = behavior;
    var tabs = Filled<TabControl>();
    tabs.SelectedIndex = 1;
    var raised = 0;
    tabs.SelectedIndexChanged += (_, _) => ++raised;

    tabs.TabPages.RemoveAt(1);

    Assert.Multiple(() => {
      Assert.That(tabs.SelectedIndex, Is.EqualTo(expected));
      Assert.That(raised, Is.EqualTo(events));
    });
  }

  [TestCase(ControlBehavior.NativeForms, 1)]
  [TestCase(ControlBehavior.WindowsForms, -1)]
  public void Removing_the_selected_list_item_selects_the_neighbour_or_none(ControlBehavior behavior, int expected) {
    Application.ControlBehavior = behavior;
    var list = Filled<ListBox>();
    list.SelectedIndex = 1;

    list.Items.RemoveAt(1);

    Assert.That(list.SelectedIndex, Is.EqualTo(expected));
  }

  [TestCase(ControlBehavior.NativeForms, CheckState.Checked)]
  [TestCase(ControlBehavior.WindowsForms, CheckState.Indeterminate)]
  public void Checking_an_indeterminate_box(ControlBehavior behavior, CheckState expected) {
    Application.ControlBehavior = behavior;

    var box = new CheckBox { ThreeState = true, CheckState = CheckState.Indeterminate, Checked = true };

    Assert.That(box.CheckState, Is.EqualTo(expected));
  }

  [TestCase(ControlBehavior.NativeForms, 0)]
  [TestCase(ControlBehavior.WindowsForms, 2)]
  public void What_a_tree_was_given_before_it_is_shown_is_told_when_it_is(ControlBehavior behavior, int told) {
    Application.ControlBehavior = behavior;
    var tree = new TreeView();
    tree.Nodes.Add(new TreeNode("root"));
    tree.Nodes[0].Nodes.Add(new TreeNode("child"));
    tree.Nodes[0].Expand();
    tree.SelectedNode = tree.Nodes[0];
    var log = new List<string>();
    tree.BeforeExpand += (_, e) => { log.Add("expand"); e.Cancel = true; };
    tree.BeforeSelect += (_, e) => { log.Add("select"); e.Cancel = true; };

    Show(tree);

    Assert.Multiple(() => {
      Assert.That(log, Is.EqualTo(new[] { "expand", "select" }.Take(told)));
      Assert.That(tree.Nodes[0].IsExpanded, Is.EqualTo(told == 0));
      Assert.That(tree.SelectedNode, told == 0 ? Is.Not.Null : Is.Null);
    });
  }

  // --- bindings --------------------------------------------------------------------------------------

  [Test]
  public void A_two_way_binding_follows_the_control_before_and_after_it_is_shown([Values] ControlBehavior behavior, [Values] bool shown) {
    Application.ControlBehavior = behavior;
    var tabs = Filled<TabControl>();
    var combo = Filled<ComboBox>();
    var list = Filled<ListBox>();
    var track = new TrackBar { Maximum = 100, Value = 50 };
    var form = new Form();
    form.Controls.AddRange(tabs, combo, list, track);
    BehaviorModel ofTabs = new(), ofCombo = new(), ofList = new(), ofTrack = new();
    Bind(tabs, nameof(TabControl.SelectedIndex), ofTabs, nameof(BehaviorModel.Index));
    Bind(combo, nameof(ComboBox.SelectedIndex), ofCombo, nameof(BehaviorModel.Index));
    Bind(list, nameof(ListBox.SelectedIndex), ofList, nameof(BehaviorModel.Index));
    Bind(track, nameof(TrackBar.Value), ofTrack, nameof(BehaviorModel.Value));
    if (shown)
      form.RealizeWindow(new HeadlessBackend());

    var toControl = (tabs.SelectedIndex, combo.SelectedIndex, list.SelectedIndex, track.Value);
    tabs.SelectedIndex = 2;
    combo.SelectedIndex = 2;
    list.SelectedIndex = 2;
    track.Maximum = 20;
    var toSource = (ofTabs.Index, ofCombo.Index, ofList.Index, ofTrack.Value);
    combo.Items.RemoveAt(2);
    list.Items.Clear();
    tabs.TabPages.RemoveAt(2);

    Assert.Multiple(() => {
      Assert.That(toControl, Is.EqualTo((1, 1, 1, 50)));
      Assert.That(toSource, Is.EqualTo((2, 2, 2, 20)));
      Assert.That(ofCombo.Index, Is.EqualTo(-1), "the selected item is gone");
      Assert.That(ofList.Index, Is.EqualTo(-1), "the list is empty");
      Assert.That(ofTabs.Index, Is.EqualTo(tabs.SelectedIndex), "the selected page is gone");
    });

    ofTabs.Index = 1;
    var last = tabs.SelectedIndex;
    foreach (var control in (ReadOnlySpan<Control>)[tabs, combo, list, track])
      control.DataBindings.Clear(); // the toolkit counts the listeners process-wide

    Assert.That(last, Is.EqualTo(1));
  }

  [Test]
  public void A_two_way_binding_of_delegates_follows_the_control_before_it_is_shown([Values] ControlBehavior behavior) {
    Application.ControlBehavior = behavior;
    var tabs = Filled<TabControl>();
    var model = new BehaviorModel();
    var binding = tabs.Bind(model, nameof(BehaviorModel.Index), m => m.Index, (c, v) => c.SelectedIndex = v, (m, v) => m.Index = v, c => c.SelectedIndex,
      (c, h) => c.SelectedIndexChanged += h, (c, h) => c.SelectedIndexChanged -= h);

    var toControl = tabs.SelectedIndex;
    tabs.SelectedIndex = 2;
    var toSource = model.Index;
    binding.Dispose();
    tabs.SelectedIndex = 0;

    Assert.Multiple(() => {
      Assert.That(toControl, Is.EqualTo(1));
      Assert.That(toSource, Is.EqualTo(2));
      Assert.That(model.Index, Is.EqualTo(2), "disposed");
    });
  }

  [Test]
  public void A_two_way_binding_follows_the_node_of_a_tree_before_it_is_shown([Values] ControlBehavior behavior) {
    Application.ControlBehavior = behavior;
    var tree = new TreeView();
    tree.Nodes.Add(new TreeNode("root"));
    var model = new BehaviorModel();
    tree.Bind(model, nameof(BehaviorModel.Node), m => m.Node, (c, v) => c.SelectedNode = (TreeNode?)v, (m, v) => m.Node = v, c => c.SelectedNode,
      (c, h) => c.AfterSelect += (_, e) => h(c, e), (_, _) => { });

    tree.SelectedNode = tree.Nodes[0];

    Assert.That(model.Node, Is.SameAs(tree.Nodes[0]));
  }
}
