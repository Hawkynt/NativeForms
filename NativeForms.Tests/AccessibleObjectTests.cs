using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// PRD §8, #269: the accessible-object model — a control's element and the virtual children of the
/// item-based controls — asserted on the headless backend. The platform read-back of the same trees is
/// <c>AccessibilityTreeTests</c>.
/// </summary>
[TestFixture]
internal sealed class AccessibleObjectTests {
  private static HeadlessPeer Realize(Control control) {
    var form = new Form { Width = 400, Height = 300 };
    control.Bounds = new(0, 0, 360, 240);
    form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend());
    return (HeadlessPeer)control.Peer!;
  }

  private sealed record Row(string A, string B, string C);

  private static DataGridView Grid3x3() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("A", static o => ((Row)o!).A));
    grid.Columns.Add(new DataGridViewColumn("B", static o => ((Row)o!).B));
    grid.Columns.Add(new DataGridViewColumn("C", static o => ((Row)o!).C));
    grid.Items.AddRange([new Row("a1", "b1", "c1"), new Row("a2", "b2", "c2"), new Row("a3", "b3", "c3")]);
    return grid;
  }

  private static List<AccessibleObject> Children(AccessibleObject parent) {
    var children = new List<AccessibleObject>();
    for (var i = 0; i < parent.GetChildCount(); ++i)
      children.Add(parent.GetChild(i)!);

    return children;
  }

  [Test]
  public void The_peer_gets_the_control_but_no_accessible_object_is_made_until_asked() {
    var grid = Grid3x3();
    var peer = Realize(grid);
    Assert.That(peer.AccessibleOwner, Is.SameAs(grid));
    Assert.That(grid.HasAccessibilityObject, Is.False, "nobody asked, so nothing may be allocated");

    grid.SelectedRowIndex = 1;
    Assert.That(peer.AccessibleEvents, Is.Null, "no client has asked, so no notification is raised");
  }

  [Test]
  public void A_3x3_grid_is_a_table_with_three_rows_of_cells_named_by_their_values() {
    var grid = Grid3x3();
    Realize(grid);
    var table = grid.AccessibilityObject;
    Assert.That(table.Role, Is.EqualTo(AccessibleRole.Table));

    var children = Children(table);
    Assert.That(children.Where(static c => c.Role == AccessibleRole.ColumnHeader).Select(static c => c.Name), Is.EqualTo(new[] { "A", "B", "C" }));
    var rows = children.Where(static c => c.Role == AccessibleRole.Row).ToList();
    Assert.That(rows, Has.Count.EqualTo(3));
    Assert.That(rows.Select(r => Children(r).Select(static c => c.Name)), Is.EqualTo(new[] {
      new[] { "a1", "b1", "c1" },
      new[] { "a2", "b2", "c2" },
      new[] { "a3", "b3", "c3" },
    }));
    Assert.That(Children(rows[1]).All(c => c.Role == AccessibleRole.Cell && ReferenceEquals(c.Parent, rows[1])));
    Assert.That(rows[1].Parent, Is.SameAs(table));
    Assert.That(rows[2].IndexInParent, Is.EqualTo(5), "three headers, then the third row");
  }

  [Test]
  public void Asking_twice_returns_the_same_elements() {
    var grid = Grid3x3();
    Realize(grid);
    var table = grid.AccessibilityObject;
    Assert.That(table.GetChild(4), Is.SameAs(table.GetChild(4)));
    Assert.That(table.GetChild(4)!.GetChild(2), Is.SameAs(table.GetChild(4)!.GetChild(2)));
  }

  [Test]
  public void Moving_to_row_two_raises_a_focus_notification_for_its_current_cell() {
    var grid = Grid3x3();
    var peer = Realize(grid);
    var table = grid.AccessibilityObject;

    grid.SelectedRowIndex = 1;

    var cell = table.GetChild(4)!.GetChild(0)!;
    Assert.That(peer.AccessibleEvents, Does.Contain((AccessibleEvent.Focus, cell)));
    Assert.That(peer.AccessibleEvents, Does.Contain((AccessibleEvent.Selection, table.GetChild(4)!)));
    Assert.That(cell.State.HasFlag(AccessibleStates.Selected), "RowHeaderSelect selects the current cell");
    Assert.That(table.GetChild(4)!.State.HasFlag(AccessibleStates.Selected), Is.False, "and not its row");
    Assert.That(table.GetFocused(), Is.SameAs(cell));
  }

  [Test]
  public void Given_a_grid_shown_with_the_WinForms_defaults_Then_only_its_first_cell_is_selected() {
    var grid = Grid3x3();
    Realize(grid);

    var rows = Children(grid.AccessibilityObject).Where(static c => c.Role == AccessibleRole.Row).ToList();
    var selected = rows.Prepend(grid.AccessibilityObject).Concat(rows.SelectMany(Children))
        .Where(static o => o.State.HasFlag(AccessibleStates.Selected)).Select(static o => o.Name);
    Assert.That(selected, Is.EqualTo(new[] { "a1" }), "RowHeaderSelect: the current cell, as WinForms selects it on first show");
  }

  [Test]
  public void Given_FullRowSelect_When_row_two_is_current_Then_the_row_and_all_its_cells_are_selected() {
    var grid = Grid3x3();
    grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    Realize(grid);
    grid.SelectedRowIndex = 1;

    var row = grid.AccessibilityObject.GetChild(4)!;
    Assert.That(row.State.HasFlag(AccessibleStates.Selected));
    Assert.That(Children(row).Select(static c => c.State.HasFlag(AccessibleStates.Selected)), Is.All.True);
  }

  [Test]
  public void A_sorted_grid_lists_its_rows_in_the_order_they_are_painted() {
    var grid = Grid3x3();
    Realize(grid);
    grid.Sort(grid.Columns[0], SortOrder.Descending);
    var rows = Children(grid.AccessibilityObject).Where(static c => c.Role == AccessibleRole.Row).ToList();
    Assert.That(rows.Select(r => r.GetChild(0)!.Name), Is.EqualTo(new[] { "a3", "a2", "a1" }));
    Assert.That(rows.Select(static r => r.Name), Is.EqualTo(new[] { "Row 1", "Row 2", "Row 3" }));
  }

  [Test]
  public void Adding_an_item_raises_reorder_and_shows_the_new_row() {
    var grid = Grid3x3();
    var peer = Realize(grid);
    var table = grid.AccessibilityObject;
    grid.Items.Add(new Row("a4", "b4", "c4"));
    Assert.That(peer.AccessibleEvents, Does.Contain((AccessibleEvent.Reorder, table)));
    Assert.That(table.GetChildCount(), Is.EqualTo(3 + 4));
  }

  [Test]
  public void A_tree_exposes_nodes_and_the_children_of_expanded_ones_only() {
    var tree = new TreeView();
    var root = tree.Nodes.Add("Root");
    root.Nodes.Add("Child one");
    root.Nodes.Add("Child two");
    var closed = tree.Nodes.Add("Closed");
    closed.Nodes.Add("Hidden");
    root.Expand();
    var peer = Realize(tree);

    var top = Children(tree.AccessibilityObject);
    Assert.That(top.Select(static n => n.Name), Is.EqualTo(new[] { "Root", "Closed" }));
    Assert.That(top[0].State.HasFlag(AccessibleStates.Expanded));
    Assert.That(top[1].State.HasFlag(AccessibleStates.Collapsed));
    Assert.That(Children(top[0]).Select(static n => n.Name), Is.EqualTo(new[] { "Child one", "Child two" }));
    Assert.That(top[1].GetChildCount(), Is.Zero);
    Assert.That(top[0].GetChild(1)!.Parent, Is.SameAs(top[0]));
    Assert.That(top[0].GetChild(1)!.IndexInParent, Is.EqualTo(1));

    top[1].DoDefaultAction();
    Assert.That(closed.IsExpanded);
    Assert.That(peer.AccessibleEvents, Does.Contain((AccessibleEvent.StateChange, top[1])));

    tree.SelectedNode = root.Nodes[1];
    Assert.That(peer.AccessibleEvents, Does.Contain((AccessibleEvent.Selection, top[0].GetChild(1)!)));
  }

  [Test]
  public void A_list_view_exposes_its_items_with_selection() {
    var list = new ListView();
    list.Items.Add(new ListViewItem("readme.md"));
    list.Items.Add(new ListViewItem("build.sh"));
    Realize(list);
    var items = Children(list.AccessibilityObject);
    Assert.That(items.Select(static i => (i.Role, i.Name)), Is.EqualTo(new[] { (AccessibleRole.ListItem, "readme.md"), (AccessibleRole.ListItem, "build.sh") }));

    list.Items[1].Selected = true;
    Assert.That(items[1].State.HasFlag(AccessibleStates.Selected));
    Assert.That(items[0].State.HasFlag(AccessibleStates.Selected), Is.False);
  }

  [Test]
  public void A_check_box_reports_its_mark_and_raises_a_state_change() {
    var box = new CheckBox { Text = "Remember me", UseNativeWidget = false };
    var peer = Realize(box);
    var element = box.AccessibilityObject;
    Assert.That(element.State.HasFlag(AccessibleStates.Checked), Is.False);

    box.Checked = true;
    Assert.That(element.State.HasFlag(AccessibleStates.Checked));
    Assert.That(peer.AccessibleEvents, Does.Contain((AccessibleEvent.StateChange, element)));

    box.CheckState = CheckState.Indeterminate;
    Assert.That(element.State.HasFlag(AccessibleStates.Mixed));
  }

  [Test]
  public void A_controls_element_follows_its_name_role_and_enabled_state() {
    var button = new Button { Text = "OK" };
    Realize(button);
    var element = button.AccessibilityObject;
    Assert.That((element.Name, element.Role), Is.EqualTo(("OK", AccessibleRole.PushButton)));
    button.AccessibleName = "Confirm";
    button.Enabled = false;
    Assert.That(element.Name, Is.EqualTo("Confirm"));
    Assert.That(element.State.HasFlag(AccessibleStates.Unavailable));
  }
}
