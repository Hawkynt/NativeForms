using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Row management (#449): the new-row placeholder (<see cref="DataGridView.AllowUserToAddRows"/> with
/// <see cref="DataGridView.NewItemFactory"/>, <see cref="DataGridView.DefaultValuesNeeded"/>,
/// <see cref="DataGridView.UserAddedRow"/>, <see cref="DataGridView.CancelRowEdit"/>), deleting rows with the
/// Delete key, resizing rows from the row headers, <see cref="DataGridView.RowCount"/>, the
/// <see cref="DataGridView.RowsAdded"/>/<see cref="DataGridView.RowsRemoved"/> pair,
/// <see cref="DataGridView.DataMember"/> and <see cref="DataGridView.DataBindingComplete"/>.
/// </summary>
[TestFixture]
internal sealed class DataGridViewRowManagementTests {
  private sealed class Row {
    public string Name = string.Empty;
    public int Age;
  }

  private static HeadlessBackend RealizeBackend(OwnerDrawnControl control) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend)
      => backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);

  // 22px header + rows at 22px: Alice 22..44, Bob 44..66, the new row 66..88. Name 0..100, Age 100..160.
  private static DataGridView MakeGrid(out List<Row> rows, bool factory = true) {
    rows = [new() { Name = "Alice", Age = 30 }, new() { Name = "Bob", Age = 25 }];
    var grid = new DataGridView { Bounds = new(0, 0, 200, 132) }.Classic();
    grid.AllowUserToAddRows = true;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) {
      TextSetter = static (o, value) => ((Row)o!).Name = value,
    });
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Row)o!).Age) { Width = 60 });
    if (factory)
      grid.NewItemFactory = static () => new Row();
    grid.DataSource = rows;
    return grid;
  }

  // --- The new row -----------------------------------------------------------------------------

  [Test]
  public void The_new_row_keeps_its_own_settings_and_hands_them_to_the_row_typed_into_it() {
    var grid = MakeGrid(out _);
    var canvas = CanvasOf(RealizeBackend(grid));
    var newRow = grid.Rows[grid.NewRowIndex];

    // WinForms code walks every row, the new one included: foreach (DataGridViewRow row in grid.Rows) …
    newRow.DefaultCellStyle = newRow.DefaultCellStyle with { ForeColor = System.Drawing.Color.Blue };
    newRow.Tag = "fresh";
    var kept = (newRow.DefaultCellStyle.ForeColor, newRow.Tag);

    canvas.RaiseMouseDown(10, 74); // the new row, Name
    canvas.RaiseMouseUp(10, 74);
    canvas.RaiseKeyPress('Z');
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(kept, Is.EqualTo((System.Drawing.Color.Blue, (object)"fresh")));
      Assert.That(grid.Rows[2].DefaultCellStyle.ForeColor, Is.EqualTo(System.Drawing.Color.Blue), "the row typed into keeps them");
      Assert.That(grid.Rows[2].Tag, Is.EqualTo("fresh"));
      Assert.That(grid.Rows[grid.NewRowIndex].Tag, Is.Null, "the fresh new row starts without them");
    });
  }

  [Test]
  public void The_new_row_shows_while_rows_can_be_added_and_made() {
    var grid = MakeGrid(out _);

    Assert.Multiple(() => {
      Assert.That(grid.AllowUserToAddRows, Is.True, "the WinForms default");
      Assert.That(grid.NewRowIndex, Is.EqualTo(2), "one past the last item");
      Assert.That(grid.RowCount, Is.EqualTo(2), "the new row is no data row");
    });

    grid.AllowUserToAddRows = false;
    Assert.That(grid.NewRowIndex, Is.EqualTo(-1));
    grid.AllowUserToAddRows = true;
    grid.ReadOnly = true;
    Assert.That(grid.NewRowIndex, Is.EqualTo(-1), "a read-only grid adds nothing");
    grid.ReadOnly = false;
    grid.NewItemFactory = null;
    Assert.That(grid.NewRowIndex, Is.EqualTo(-1), "without a factory there is nothing to add");
  }

  [Test]
  public void The_new_row_paints_below_the_last_row_with_its_glyph() {
    var grid = MakeGrid(out _);
    grid.ShowRowHeaders = true;
    var backend = RealizeBackend(grid);

    var g = CanvasOf(backend).RaisePaint();
    grid.AllowUserToAddRows = false;
    var without = CanvasOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.GetCellBounds(2, 0), Is.EqualTo(Rectangle.Empty), "the new row is no cell of the model");
      Assert.That(g.Operations.Count(static o => o.StartsWith("line ")), Is.GreaterThan(without.Operations.Count(static o => o.StartsWith("line "))),
          "the asterisk and the new row's grid line");
    });
  }

  [Test]
  public void Given_AllowUserToAddRows_When_a_value_is_typed_into_the_new_row_Then_a_row_is_added_and_UserAddedRow_fires() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    var canvas = CanvasOf(backend);
    DataGridViewRowEventArgs? added = null;
    DataGridViewRowEventArgs? defaults = null;
    grid.DefaultValuesNeeded += (_, e) => {
      defaults = e;
      ((Row)e.Item!).Age = 18;
    };
    grid.UserAddedRow += (_, e) => added = e;

    canvas.RaiseMouseDown(10, 74); // the new row, Name
    Assert.That(grid.SelectedRowIndex, Is.EqualTo(2), "the new row became current");
    Assert.That(grid.Items, Has.Count.EqualTo(2), "nothing added by selecting it");

    canvas.RaiseKeyPress('Z');
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(grid.Items, Has.Count.EqualTo(3));
      Assert.That(((Row)grid.Items[2]!).Name, Is.EqualTo("Z"));
      Assert.That(((Row)grid.Items[2]!).Age, Is.EqualTo(18), "DefaultValuesNeeded filled the new item");
      Assert.That(added, Is.Not.Null);
      Assert.That(added!.RowIndex, Is.EqualTo(2));
      Assert.That(added.Item, Is.SameAs(grid.Items[2]));
      Assert.That(defaults!.Item, Is.SameAs(grid.Items[2]));
      Assert.That(grid.NewRowIndex, Is.EqualTo(3), "a fresh new row follows");
    });
  }

  [Test]
  public void Given_an_unbound_grid_without_a_factory_When_a_value_is_typed_into_the_new_row_Then_a_cell_array_row_is_added() {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 132) }.Classic();
    grid.AllowUserToAddRows = true;
    grid.Columns.Add(new DataGridViewColumn("A", static o => ((object?[])o!)[0]) {
      TextSetter = static (o, value) => ((object?[])o!)[0] = value,
    });
    grid.Columns.Add(new DataGridViewColumn("B", static o => ((object?[])o!)[1]) { Width = 60 });
    var canvas = CanvasOf(RealizeBackend(grid));

    Assert.That(grid.NewRowIndex, Is.EqualTo(0), "an unbound grid shows the new row without a factory");
    canvas.RaiseMouseDown(10, 30); // the new row, A
    canvas.RaiseKeyPress('Z');
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(grid.Items, Has.Count.EqualTo(1));
      Assert.That(grid.Items[0], Is.InstanceOf<object?[]>().And.Length.EqualTo(2));
      Assert.That(((object?[])grid.Items[0]!)[0], Is.EqualTo("Z"));
    });
  }

  [Test]
  public void A_bound_grid_without_a_factory_shows_the_new_row_only_for_a_list_that_adds() {
    var grid = MakeGrid(out _, factory: false);
    Assert.That(grid.NewRowIndex, Is.EqualTo(-1), "a plain list cannot add items");

    grid.DataSource = new System.ComponentModel.BindingList<Row>([new() { Name = "Alice" }]);
    Assert.That(grid.NewRowIndex, Is.EqualTo(1), "a binding list that allows new items can");
  }

  [Test]
  public void Escape_on_a_freshly_added_row_removes_it_and_raises_CancelRowEdit() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    var canvas = CanvasOf(backend);
    var cancelled = 0;
    grid.CancelRowEdit += (_, _) => ++cancelled;

    grid.SelectedRowIndex = grid.NewRowIndex;
    canvas.RaiseKeyPress('Z');
    Assert.That(grid.Items, Has.Count.EqualTo(3));
    canvas.RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(grid.Items, Has.Count.EqualTo(2), "nothing was committed, so the row goes again");
      Assert.That(cancelled, Is.EqualTo(1));
      Assert.That(grid.IsEditing, Is.False);
    });
  }

  [Test]
  public void A_committed_new_row_survives_a_later_escape() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    var canvas = CanvasOf(backend);

    grid.SelectedRowIndex = grid.NewRowIndex;
    canvas.RaiseKeyPress('Z');
    grid.CommitEdit();
    grid.BeginEdit(2, 0);
    canvas.RaiseKeyDown(Keys.Escape);

    Assert.That(grid.Items, Has.Count.EqualTo(3));
  }

  [Test]
  public void Down_from_the_last_row_reaches_the_new_row_and_Up_comes_back() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.SelectedRowIndex = 1;

    CanvasOf(backend).RaiseKeyDown(Keys.Down);
    Assert.That(grid.SelectedRowIndex, Is.EqualTo(2));
    Assert.That(grid.SelectedItem, Is.Null, "the new row has no item yet");

    CanvasOf(backend).RaiseKeyDown(Keys.Up);
    Assert.That(grid.SelectedRowIndex, Is.EqualTo(1));
  }

  // --- Deleting rows ---------------------------------------------------------------------------

  [Test]
  public void Delete_removes_the_selected_rows_raising_UserDeletingRow_and_UserDeletedRow() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    var deleting = new List<int>();
    var deleted = new List<object?>();
    grid.UserDeletingRow += (_, e) => deleting.Add(e.RowIndex);
    grid.UserDeletedRow += (_, e) => deleted.Add(e.Item);
    var bob = grid.Items[1];
    grid.SelectedRowIndex = 1;

    CanvasOf(backend).RaiseKeyDown(Keys.Delete);

    Assert.Multiple(() => {
      Assert.That(grid.AllowUserToDeleteRows, Is.True, "the WinForms default");
      Assert.That(grid.Items, Has.Count.EqualTo(1));
      Assert.That(deleting, Is.EqualTo(new[] { 1 }));
      Assert.That(deleted, Is.EqualTo(new[] { bob }));
    });
  }

  [Test]
  public void UserDeletingRow_can_veto_and_AllowUserToDeleteRows_and_ReadOnly_keep_the_rows() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.SelectedRowIndex = 0;

    grid.UserDeletingRow += Veto;
    CanvasOf(backend).RaiseKeyDown(Keys.Delete);
    Assert.That(grid.Items, Has.Count.EqualTo(2), "vetoed");
    grid.UserDeletingRow -= Veto;

    grid.AllowUserToDeleteRows = false;
    CanvasOf(backend).RaiseKeyDown(Keys.Delete);
    Assert.That(grid.Items, Has.Count.EqualTo(2), "not allowed");

    grid.AllowUserToDeleteRows = true;
    grid.ReadOnly = true;
    CanvasOf(backend).RaiseKeyDown(Keys.Delete);
    Assert.That(grid.Items, Has.Count.EqualTo(2), "read-only");

    static void Veto(object? sender, DataGridViewRowCancelEventArgs e) => e.Cancel = true;
  }

  [Test]
  public void Delete_with_a_multi_selection_removes_every_selected_row() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.Items.Add(new Row { Name = "Carol" });
    grid.MultiSelect = true;
    var canvas = CanvasOf(backend);
    canvas.RaiseMouseDown(10, 30);                         // Alice
    canvas.RaiseMouseDown(10, 74, modifiers: KeyModifiers.Control); // Carol

    canvas.RaiseKeyDown(Keys.Delete);

    Assert.That(grid.Items.Cast<Row>().Select(static r => r.Name), Is.EqualTo(new[] { "Bob" }));
  }

  // --- Resizing rows ---------------------------------------------------------------------------

  [Test]
  public void Dragging_a_row_header_edge_resizes_that_row_only() {
    var grid = MakeGrid(out _);
    grid.ShowRowHeaders = true;
    var backend = RealizeBackend(grid);
    var canvas = CanvasOf(backend);

    canvas.RaiseMouseDown(10, 43); // Alice's bottom edge in the row header
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 10, 53, 0));
    canvas.RaiseMouseUp(10, 53);

    Assert.Multiple(() => {
      Assert.That(grid.AllowUserToResizeRows, Is.True, "the WinForms default");
      Assert.That(grid.GetCellBounds(0, 0).Height, Is.EqualTo(32));
      Assert.That(grid.GetCellBounds(1, 0).Height, Is.EqualTo(22));
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(-1), "the edge press selects nothing");
    });
  }

  [Test]
  public void Without_AllowUserToResizeRows_the_row_header_edge_selects_the_row() {
    var grid = MakeGrid(out _);
    grid.ShowRowHeaders = true;
    grid.AllowUserToResizeRows = false;
    var backend = RealizeBackend(grid);
    var canvas = CanvasOf(backend);

    canvas.RaiseMouseDown(10, 43);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 10, 53, 0));
    canvas.RaiseMouseUp(10, 53);

    Assert.That(grid.GetCellBounds(0, 0).Height, Is.EqualTo(22));
  }

  // --- RowCount, RowsAdded, RowsRemoved --------------------------------------------------------

  [Test]
  public void RowCount_grows_and_shrinks_the_items_through_the_factory() {
    var grid = MakeGrid(out _);

    grid.RowCount = 4;
    Assert.That(grid.Items, Has.Count.EqualTo(4));
    Assert.That(grid.Items[3], Is.InstanceOf<Row>());

    grid.RowCount = 1;
    Assert.That(grid.Items.Cast<Row>().Select(static r => r.Name), Is.EqualTo(new[] { "Alice" }));
  }

  [Test]
  public void RowCount_without_a_factory_adds_unbound_rows_as_cell_arrays() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("A", static o => ((object?[])o!)[0]));
    grid.Columns.Add(new DataGridViewColumn("B", static o => ((object?[])o!)[1]));

    grid.RowCount = 2;

    Assert.That(grid.Items[1], Is.InstanceOf<object?[]>().And.Length.EqualTo(2));
  }

  [Test]
  public void RowCount_in_virtual_mode_is_the_virtual_row_count() {
    var grid = new DataGridView { VirtualMode = true };

    grid.RowCount = 1000;

    Assert.Multiple(() => {
      Assert.That(grid.VirtualRowCount, Is.EqualTo(1000));
      Assert.That(grid.RowCount, Is.EqualTo(1000));
      Assert.That(grid.Items, Is.Empty);
    });
  }

  [Test]
  public void RowsAdded_and_RowsRemoved_report_every_change_of_the_rows() {
    var grid = MakeGrid(out _, factory: false);
    var log = new List<string>();
    grid.RowsAdded += (_, e) => log.Add($"+{e.RowIndex}x{e.RowCount}");
    grid.RowsRemoved += (_, e) => log.Add($"-{e.RowIndex}x{e.RowCount}");

    grid.Items.Add(new Row());
    grid.Items.RemoveAt(0);
    grid.DataSource = new List<Row> { new(), new(), new() };
    grid.VirtualMode = true;
    grid.VirtualRowCount = 10;
    grid.VirtualRowCount = 4;

    Assert.That(log, Is.EqualTo(new[] { "+2x1", "-0x1", "-0x2", "+0x3", "+0x10", "-4x6" }));
  }

  // --- DataMember, DataBindingComplete ---------------------------------------------------------

  [Test]
  public void DataMember_shows_the_list_valued_member_of_the_data_source() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => o is GridOrder order ? order.Name : null));
    var model = new GridCustomer { Orders = [new() { Name = "first" }, new() { Name = "second" }] };

    grid.DataMember = "Orders";
    grid.DataSource = model;

    Assert.Multiple(() => {
      Assert.That(grid.Items, Has.Count.EqualTo(2));
      Assert.That(grid.DataMember, Is.EqualTo("Orders"));
      Assert.That(grid.DataSource, Is.SameAs(model));
    });

    grid.DataMember = "";
    Assert.That(grid.Items, Is.EqualTo(new object[] { model }), "the data source itself, one row");
  }

  [Test]
  public void DataBindingComplete_fires_after_every_fill_from_the_data_source() {
    var grid = MakeGrid(out _);
    var count = -1;
    var completes = 0;
    grid.DataBindingComplete += (_, e) => {
      ++completes;
      count = grid.Items.Count;
      Assert.That(e.ListChangedType, Is.EqualTo(System.ComponentModel.ListChangedType.Reset));
    };

    grid.DataSource = new List<Row> { new(), new(), new() };

    Assert.Multiple(() => {
      Assert.That(completes, Is.EqualTo(1));
      Assert.That(count, Is.EqualTo(3));
    });
  }
}

/// <summary>A model with a list-valued member, for <see cref="DataGridView.DataMember"/>.</summary>
[Bindable]
internal sealed partial class GridCustomer {
  public List<GridOrder> Orders { get; set; } = [];
}

/// <summary>A row of <see cref="GridCustomer.Orders"/>.</summary>
internal sealed class GridOrder {
  public string Name = string.Empty;
}
