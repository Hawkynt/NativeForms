using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1130: letters typed quickly on a list view or a tree search for the text they form. Items, expected rows and the timeout
/// are those of a run of the real Windows Forms controls.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class LetterSearchTests {
  private static readonly string[] _Names = [.. ListBoxLetterSearchTests.Names, "b c", "b d"];
  private Func<long> _clock = null!;
  private long _now;
  private HeadlessCanvasPeer _canvas = null!;

  [SetUp]
  public void DriveTheClock() {
    _clock = LetterSearch.Clock;
    _now = 1_000_000;
    LetterSearch.Clock = () => _now;
  }

  [TearDown]
  public void RestoreTheClock() => LetterSearch.Clock = _clock;

  private T Show<T>(T control) where T : Control {
    control.Bounds = new(0, 0, 200, 80);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);
    control.Focus();
    _canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(p => ReferenceEquals(p.AccessibleOwner, control));
    return control;
  }

  private ListView List(bool multi = false) {
    var list = new ListView { View = ListViewView.Details, MultiSelect = multi };
    list.Columns.Add("a", 150);
    foreach (var name in _Names)
      list.Items.Add(new ListViewItem(name));
    return this.Show(list);
  }

  /// <summary>Every node has a child "bx…"; only the one of gamma is visible.</summary>
  private static void Fill(TreeNodeCollection nodes) {
    foreach (var name in _Names) {
      var node = new TreeNode(name);
      node.Nodes.Add(new TreeNode("bx child"));
      nodes.Add(node);
    }

    nodes[5].Expand();
  }

  private string Type(string typed, int gap, Func<string> at) {
    var result = new List<string>();
    foreach (var character in typed) {
      _canvas.RaiseKeyPress(character);
      _now += gap;
      result.Add(at());
    }

    return string.Join(' ', result);
  }

  [TestCase("bro", 100, 0, "1 2 3")]
  [TestCase("bro", 686, 0, "1 2 3")]
  [TestCase("bro", 999, 0, "1 2 3")]
  [TestCase("bro", 1000, 0, "1 6 6")]
  [TestCase("bbbb", 100, 0, "1 2 3 4")]
  [TestCase("bbb", 2500, 0, "1 2 3")]
  [TestCase("bbq", 100, 0, "1 2 4")]
  [TestCase("bbr", 100, 0, "1 2 2")]
  [TestCase("brb", 100, 0, "1 2 2")]
  [TestCase("bxr", 100, 0, "1 1 1")]
  [TestCase("xb", 100, 0, "0 0")]
  [TestCase("bro", 100, 6, "12 2 3")]
  [TestCase("BR", 100, 0, "1 2")]
  [TestCase("\u00e4r", 100, 0, "10 10")]
  [TestCase("b d", 100, 0, "1 13 14")]
  [TestCase("b  ", 100, 0, "1 13 13")]
  [TestCase(" b", 100, 0, "0 1")]
  public void Given_a_list_view_When_letters_are_typed_Then_it_selects_what_the_native_one_does(string typed, int gap, int start, string expected) {
    foreach (var multi in new[] { false, true }) {
      var list = this.List(multi);
      list.Items[start].Selected = true;
      list.FocusedItem = list.Items[start];

      Assert.That(this.Type(typed, gap, () => string.Join('+', list.SelectedIndices)), Is.EqualTo(expected), $"MultiSelect {multi}");
      Assert.That(list.FocusedItem!.Selected, Is.True);
    }
  }

  [TestCase("bro", 100, 0, "beta bravo brown")]
  [TestCase("bro", 1000, 0, "beta red red")]
  [TestCase("bbq", 100, 0, "beta bravo bbq")]
  [TestCase("bbbbbbb", 100, 0, "beta bravo brown bbq bx child b b c")]
  [TestCase("bxr", 100, 0, "beta bx child bx child")]
  [TestCase("b d", 100, 0, "beta beta beta")]
  [TestCase(" b", 100, 0, "alpha beta")]
  [TestCase("bb", 100, 5, "bx child b")]
  [TestCase("bb", 100, -1, "beta bravo")]
  [TestCase("bro", 100, 6, "b bravo brown")]
  public void Given_a_tree_When_letters_are_typed_Then_it_selects_the_visible_node_the_native_one_does(string typed, int gap, int start, string expected) {
    var tree = this.Show(new TreeView());
    Fill(tree.Nodes);
    tree.SelectedNode = start < 0 ? null : tree.Nodes[start];
    var actions = new HashSet<TreeViewAction>();
    tree.AfterSelect += (_, e) => actions.Add(e.Action);

    Assert.Multiple(() => {
      Assert.That(this.Type(typed, gap, () => tree.SelectedNode!.Text), Is.EqualTo(expected));
      Assert.That(actions, Is.EqualTo(new[] { TreeViewAction.ByKeyboard }));
    });

    var hybrid = this.Show(new TreeListView());
    Fill(hybrid.Nodes);
    hybrid.SelectedNode = start < 0 ? null : hybrid.Nodes[start];
    Assert.That(this.Type(typed, gap, () => hybrid.SelectedNode!.Text), Is.EqualTo(expected), "TreeListView");
  }

  [Test]
  public void Given_a_virtual_list_When_letters_are_typed_Then_the_application_is_asked() {
    var list = new ListView { View = ListViewView.Details, VirtualMode = true, VirtualListSize = _Names.Length };
    var asked = new List<string>();
    list.RetrieveVirtualItem += (_, e) => e.Item = new ListViewItem(_Names[e.ItemIndex]);
    list.SearchForVirtualItem += (_, e) => {
      asked.Add($"{e.Text} {e.StartIndex} {e.IsTextSearch} {e.IsPrefixSearch} {e.IncludeSubItemsInSearch} {e.Direction}");
      e.Index = Enumerable.Range(0, _Names.Length).Select(i => (e.StartIndex + i) % _Names.Length)
          .Where(i => _Names[i].StartsWith(e.Text!, StringComparison.OrdinalIgnoreCase)).DefaultIfEmpty(-1).First();
    };
    this.Show(list);
    _canvas.RaiseKeyDown(Keys.Home);

    Assert.Multiple(() => {
      Assert.That(this.Type("brox", 100, () => string.Join('+', list.SelectedIndices)), Is.EqualTo("1 2 3 3"));
      Assert.That(asked, Is.EqualTo(new[] { "b 1 True False False Down", "br 1 True False False Down", "bro 2 True False False Down", "brox 3 True False False Down" }));
    });
  }

  [Test]
  public void Given_a_search_going_on_When_Space_is_pressed_Then_it_is_text_and_otherwise_it_toggles() {
    var list = this.List(multi: true);
    list.CheckBoxes = true;
    _canvas.RaiseKeyPress('b');

    _canvas.RaiseKeyDown(Keys.Space);
    _canvas.RaiseKeyPress(' ');
    var typed = (string.Join('+', list.SelectedIndices), list.Items[13].Checked);
    _now += 1000;
    _canvas.RaiseKeyDown(Keys.Space);
    _canvas.RaiseKeyPress(' ');

    Assert.Multiple(() => {
      Assert.That(typed, Is.EqualTo(("13", false)));
      Assert.That(list.Items[13].Checked, Is.True);
      Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 13 }));
    });
  }

  [Test]
  public void Given_letters_typed_on_one_control_When_another_gets_the_next_Then_it_starts_over() {
    var first = this.List();
    _canvas.RaiseKeyPress('b');
    var second = this.List();

    _canvas.RaiseKeyPress('r');

    Assert.Multiple(() => {
      Assert.That(first.SelectedIndices, Is.EqualTo(new[] { 1 }));
      Assert.That(second.SelectedIndices, Is.EqualTo(new[] { 6 }));
    });
  }

  [Test]
  public void Given_a_label_being_edited_When_a_letter_is_typed_Then_nothing_is_searched() {
    var list = this.List();
    list.LabelEdit = true;
    list.BeginEdit(0);
    _canvas.RaiseKeyPress('b');
    var editing = (list.IsEditing, list.SelectedIndices.Count);

    var tree = this.Show(new TreeView { LabelEdit = true });
    Fill(tree.Nodes);
    tree.SelectedNode = tree.Nodes[0];
    tree.BeginEdit(tree.Nodes[0]);
    _canvas.RaiseKeyPress('b');

    Assert.Multiple(() => {
      Assert.That(editing, Is.EqualTo((true, 0)));
      Assert.That(tree.SelectedNode, Is.SameAs(tree.Nodes[0]));
    });
  }

  [Test]
  public void Given_a_collapsed_group_When_a_letter_is_typed_Then_its_items_are_passed_over() {
    var list = this.List();
    var (open, closed) = (new ListViewGroup("open"), new ListViewGroup("closed") { CollapsedState = ListViewGroupCollapsedState.Collapsed });
    list.Groups.Add(open);
    list.Groups.Add(closed);
    foreach (var item in list.Items)
      item.Group = item.Text == "beta" ? closed : open;
    list.ShowGroups = true;

    _canvas.RaiseKeyPress('b');

    Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 2 }));
  }

  [Test]
  public void Given_a_KeyPress_handler_When_it_takes_the_letter_Then_nothing_is_searched() {
    var list = this.List();
    list.KeyPress += (_, e) => e.Handled = true;

    _canvas.RaiseKeyPress('b');

    Assert.That(list.SelectedIndices, Is.Empty);
  }
}
