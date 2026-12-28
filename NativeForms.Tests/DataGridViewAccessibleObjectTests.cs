using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// PRD §8, #269: the grid's parts as WinForms' accessible types — <c>DataGridViewAccessibleObject</c>, the row's,
/// the cell classes' and the header cells' — so a port's code that reads, derives or constructs them works, and the
/// tree the platform reads is made of them.
/// </summary>
[TestFixture]
internal sealed class DataGridViewAccessibleObjectTests {
  private sealed class Task {
    public string Name = "";
    public bool Done;
  }

  private sealed class NotifyingGrid : DataGridView {
    public void NotifyCurrentCell(Point address) => this.AccessibilityNotifyCurrentCellChanged(address);
  }

  private static T Realize<T>(T grid) where T : DataGridView {
    var form = new Form { Width = 400, Height = 300 };
    grid.Bounds = new(0, 0, 360, 240);
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  private static T Tasks<T>(T grid) where T : DataGridView {
    grid.Columns.Add(new DataGridViewColumn("Task", static o => ((Task)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Done") {
      Kind = DataGridViewColumnKind.Check,
      CheckedSelector = static o => ((Task)o!).Done,
      CheckedSetter = static (o, value) => ((Task)o!).Done = value,
    });
    grid.Columns.Add(new DataGridViewColumn("Open", static _ => "Open") { Kind = DataGridViewColumnKind.Button });
    grid.Items.AddRange([new Task { Name = "write" }, new Task { Name = "test", Done = true }]);
    return grid;
  }

  [Test]
  public void The_grids_element_is_a_DataGridViewAccessibleObject() {
    var grid = Realize(Tasks(new DataGridView()));
    Assert.That(grid.AccessibilityObject, Is.InstanceOf<DataGridView.DataGridViewAccessibleObject>());
  }

  [Test]
  public void A_row_and_a_cell_hand_out_the_element_the_tree_holds() {
    var grid = Realize(Tasks(new DataGridView()));
    var row = grid.Rows[1].AccessibilityObject;
    Assert.Multiple(() => {
      Assert.That(row, Is.InstanceOf<DataGridViewRow.DataGridViewRowAccessibleObject>());
      Assert.That(((DataGridViewRow.DataGridViewRowAccessibleObject)row).Owner, Is.EqualTo(grid.Rows[1]));
      Assert.That(row.Parent, Is.SameAs(grid.AccessibilityObject));
      Assert.That(grid.AccessibilityObject.GetChild(3 + 1), Is.SameAs(row), "after three headers, the second row");
      Assert.That(grid[0, 1].AccessibilityObject, Is.SameAs(row.GetChild(0)));
      Assert.That(grid[0, 1].AccessibilityObject.Parent, Is.SameAs(row));
    });
  }

  [Test]
  public void Each_cell_class_has_its_own_element() {
    var grid = Realize(Tasks(new DataGridView()));
    Assert.Multiple(() => {
      Assert.That(grid[0, 0].AccessibilityObject, Is.InstanceOf<DataGridViewTextBoxCell.DataGridViewTextBoxCellAccessibleObject>());
      Assert.That(grid[0, 0].AccessibilityObject.Role, Is.EqualTo(AccessibleRole.Cell));
      Assert.That(grid[1, 0].AccessibilityObject, Is.InstanceOf<DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject>());
      Assert.That(grid[1, 0].AccessibilityObject.Role, Is.EqualTo(AccessibleRole.CheckButton));
      Assert.That(grid[2, 0].AccessibilityObject, Is.InstanceOf<DataGridViewButtonCell.DataGridViewButtonCellAccessibleObject>());
      Assert.That(grid[2, 0].AccessibilityObject.Role, Is.EqualTo(AccessibleRole.PushButton));
      Assert.That(grid[2, 0].AccessibilityObject.DefaultAction, Is.EqualTo("Press"));
    });
  }

  [Test]
  public void A_check_cell_reports_its_state_and_toggles_through_its_default_action() {
    var grid = Realize(Tasks(new DataGridView()));
    var first = grid[1, 0].AccessibilityObject;
    var second = grid[1, 1].AccessibilityObject;
    Assert.Multiple(() => {
      Assert.That(first.State.HasFlag(AccessibleStates.Checked), Is.False);
      Assert.That(first.DefaultAction, Is.EqualTo("Check"));
      Assert.That(second.State.HasFlag(AccessibleStates.Checked), Is.True);
      Assert.That(second.DefaultAction, Is.EqualTo("Uncheck"));
    });

    first.DoDefaultAction();
    Assert.That(((Task)grid.Items[0]!).Done, Is.True);
    Assert.That(first.State.HasFlag(AccessibleStates.Checked), Is.True);
  }

  [Test]
  public void A_button_cells_default_action_raises_the_content_click() {
    var grid = Realize(Tasks(new DataGridView()));
    DataGridViewCellEventArgs? clicked = null;
    grid.CellContentClick += (_, e) => clicked = e;

    grid[2, 1].AccessibilityObject.DoDefaultAction();

    Assert.That(clicked, Is.Not.Null);
    Assert.That((clicked!.ColumnIndex, clicked.RowIndex), Is.EqualTo((2, 1)));
  }

  [Test]
  public void A_link_cell_is_a_link_while_it_shows_text_and_a_plain_cell_while_it_is_empty() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Site", static o => ((Task)o!).Name) { Kind = DataGridViewColumnKind.Link });
    grid.Items.AddRange([new Task { Name = "example.org" }, new Task()]);
    Realize(grid);
    Assert.Multiple(() => {
      Assert.That(grid[0, 0].AccessibilityObject.Role, Is.EqualTo(AccessibleRole.Link));
      Assert.That(grid[0, 0].AccessibilityObject.Name, Is.EqualTo("example.org"));
      Assert.That(grid[0, 1].AccessibilityObject.Role, Is.EqualTo(AccessibleRole.Cell), "nothing to follow: an unnamed link would be announced");
    });
  }

  [Test]
  public void Selecting_a_cells_element_selects_the_cell() {
    var grid = Realize(Tasks(new DataGridView { SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = true }));
    grid[0, 0].AccessibilityObject.Select(AccessibleSelection.TakeFocus | AccessibleSelection.TakeSelection);
    grid[0, 1].AccessibilityObject.Select(AccessibleSelection.AddSelection);

    Assert.Multiple(() => {
      Assert.That(grid[0, 0].Selected && grid[0, 1].Selected, Is.True);
      Assert.That((grid.CurrentColumnIndex, grid.SelectedRowIndex), Is.EqualTo((0, 0)));
    });

    grid[0, 0].AccessibilityObject.Select(AccessibleSelection.RemoveSelection);
    Assert.That(grid[0, 0].Selected, Is.False);
  }

  [Test]
  public void Setting_a_cells_value_through_its_element_stores_it() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Name"));
    grid.Rows.Add("old");
    Realize(grid);

    grid[0, 0].AccessibilityObject.Value = "new";
    Assert.That(grid[0, 0].Value, Is.EqualTo("new"));
  }

  [Test]
  public void A_cells_element_made_on_its_own_reads_its_cell() {
    var grid = Realize(Tasks(new DataGridView()));
    var element = new DataGridViewCell.DataGridViewCellAccessibleObject { Owner = grid[0, 1] };
    Assert.Multiple(() => {
      Assert.That(element.Name, Is.EqualTo("test"));
      Assert.That(element.Description, Is.EqualTo("Task"));
      Assert.That(element.Parent, Is.SameAs(grid.Rows[1].AccessibilityObject));
      Assert.That(() => element.Owner = grid[0, 0], Throws.InvalidOperationException, "the owner is set once");
    });
  }

  [Test]
  public void The_header_cells_and_the_top_row_have_their_elements() {
    var grid = Realize(Tasks(new DataGridView()));
    var header = grid.AccessibilityObject.GetChild(0)!;
    var top = new DataGridView.DataGridViewTopRowAccessibleObject(grid);
    var rowHeader = new DataGridViewRowHeaderCell.DataGridViewRowHeaderCellAccessibleObject(grid.Rows[0].HeaderCell);
    Assert.Multiple(() => {
      Assert.That(header, Is.InstanceOf<DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject>());
      Assert.That(header.Name, Is.EqualTo("Task"));
      Assert.That(top.Role, Is.EqualTo(AccessibleRole.Row));
      Assert.That(top.GetChildCount(), Is.EqualTo(3));
      Assert.That(top.GetChild(1)!.Name, Is.EqualTo("Done"));
      Assert.That(rowHeader.Role, Is.EqualTo(AccessibleRole.RowHeader));
      Assert.That(rowHeader.Parent, Is.SameAs(grid.Rows[0].AccessibilityObject));
    });
  }

  [Test]
  public void AccessibilityNotifyCurrentCellChanged_focuses_the_cells_element() {
    var grid = Realize(Tasks(new NotifyingGrid()));
    var peer = (HeadlessPeer)grid.Peer!;
    var cell = grid[1, 1].AccessibilityObject;

    grid.NotifyCurrentCell(new(1, 1));

    Assert.That(peer.AccessibleEvents, Does.Contain((AccessibleEvent.Focus, cell)));
    Assert.That(() => grid.NotifyCurrentCell(new(3, 0)), Throws.InstanceOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void Hit_testing_the_grid_finds_the_cell_under_the_point() {
    var grid = Realize(Tasks(new DataGridView()));
    var bounds = grid[0, 1].AccessibilityObject.Bounds;
    Assume.That(bounds.IsEmpty, Is.False);

    Assert.That(grid.AccessibilityObject.HitTest(bounds.X + 2, bounds.Y + 2), Is.SameAs(grid[0, 1].AccessibilityObject));
  }
}
