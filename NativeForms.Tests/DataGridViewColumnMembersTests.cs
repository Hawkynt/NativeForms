using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms column members the toolkit column holds itself (#449): <see cref="DataGridViewColumn.Visible"/>,
/// <see cref="DataGridViewColumn.ToolTipText"/>, <see cref="DataGridViewColumn.Tag"/>, the check column's values
/// (<see cref="DataGridViewColumn.TrueValue"/>, <see cref="DataGridViewColumn.FalseValue"/>,
/// <see cref="DataGridViewColumn.IndeterminateValue"/>, <see cref="DataGridViewColumn.ThreeState"/>) and the fixed
/// caption of button and link columns (<see cref="DataGridViewColumn.Text"/>,
/// <see cref="DataGridViewColumn.UseColumnTextForValue"/>).
/// </summary>
[TestFixture]
internal sealed class DataGridViewColumnMembersTests {
  private sealed record Person(string Name, int Age);

  private static (HeadlessBackend Backend, HeadlessCanvasPeer Canvas) Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return (backend, backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer));
  }

  // 22px header + rows at 22px; columns Name 0..100, Age 100..160, City 160..220.
  private static DataGridView MakeGrid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) { Width = 60 });
    grid.Columns.Add(new DataGridViewColumn("City", static _ => "Berlin") { Width = 60 });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25)]);
    return grid;
  }

  // --- Visible ---------------------------------------------------------------------------------

  [Test]
  public void A_column_is_visible_by_default() => Assert.That(new DataGridViewColumn("Name").Visible, Is.True);

  [Test]
  public void A_hidden_column_takes_no_space_paints_nothing_and_copies_nothing() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var clicked = -1;
    grid.CellClick += (_, e) => clicked = e.ColumnIndex;

    grid.Columns[1].Visible = false;
    var g = canvas.RaisePaint();
    canvas.RaiseMouseDown(110, 30); // where Age was: now City
    canvas.RaiseMouseUp(110, 30);

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Age"), Is.False, "no header");
      Assert.That(g.Operations.Exists(static o => o.StartsWith("text \"30\"", StringComparison.Ordinal)), Is.False, "no cells");
      Assert.That(g.DrewText("City"), Is.True);
      Assert.That(clicked, Is.EqualTo(2), "the next column moves up");
      Assert.That(grid.GetClipboardContent(), Is.EqualTo("Alice\tBerlin"));
    });

    grid.Columns[1].Visible = true;
    Assert.That(canvas.RaisePaint().DrewText("Age"), Is.True, "shown again");
  }

  [Test]
  public void Hiding_the_current_column_moves_the_current_cell_to_a_visible_one() {
    var grid = MakeGrid();
    Realize(grid);
    grid.SelectedRowIndex = 0;
    grid.CurrentColumnIndex = 1;

    grid.Columns[1].Visible = false;

    Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(0, 0)));
  }

  // --- ToolTipText and Tag ---------------------------------------------------------------------

  [Test]
  public void A_column_header_shows_its_ToolTipText_on_hover() {
    var grid = MakeGrid();
    grid.ShowCellToolTips = true;
    grid.Columns[1].ToolTipText = "Years";
    var (backend, canvas) = Realize(grid);

    canvas.RaiseMouseMove(110, 5); // the Age header
    backend.Timers.Single().FireTick();

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.RaisePaint().DrewText("Years"), Is.True);
    });
  }

  [Test]
  public void A_column_keeps_its_Tag() {
    var tag = new object();
    var column = new DataGridViewColumn("Name") { Tag = tag };

    Assert.Multiple(() => {
      Assert.That(column.Tag, Is.SameAs(tag));
      Assert.That(column.ToolTipText, Is.Empty);
    });
  }

  // --- Check column values ---------------------------------------------------------------------

  private static DataGridView MakeUnboundCheckGrid(DataGridViewColumn check) {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(check);
    return grid;
  }

  [Test]
  public void An_unbound_check_cell_reads_and_toggles_its_TrueValue_and_FalseValue() {
    var grid = MakeUnboundCheckGrid(new DataGridViewColumn("Done") { Kind = DataGridViewColumnKind.Check, TrueValue = "Y", FalseValue = "N" });
    grid.Rows.Add("N");
    var (_, canvas) = Realize(grid);

    canvas.RaiseMouseDown(50, 30);
    canvas.RaiseMouseUp(50, 30);
    Assert.That(grid[0, 0].Value, Is.EqualTo("Y"), "checked stores TrueValue");

    canvas.RaiseMouseDown(50, 30);
    canvas.RaiseMouseUp(50, 30);
    Assert.That(grid[0, 0].Value, Is.EqualTo("N"), "unchecked stores FalseValue");
  }

  [Test]
  public void A_check_cell_without_values_stores_bools() {
    var grid = MakeUnboundCheckGrid(new DataGridViewColumn("Done") { Kind = DataGridViewColumnKind.Check });
    grid.Rows.Add(false);
    var (_, canvas) = Realize(grid);

    canvas.RaiseMouseDown(50, 30);
    canvas.RaiseMouseUp(50, 30);

    Assert.That(grid[0, 0].Value, Is.EqualTo(true));
  }

  [Test]
  public void A_ThreeState_check_cell_cycles_unchecked_checked_indeterminate() {
    var grid = MakeUnboundCheckGrid(new DataGridViewColumn("Done") { Kind = DataGridViewColumnKind.Check, ThreeState = true });
    grid.Rows.Add(CheckState.Unchecked);
    var (_, canvas) = Realize(grid);
    var states = new List<object?>();

    for (var i = 0; i < 3; ++i) {
      canvas.RaiseMouseDown(50, 30 + (i % 2)); // a little apart, so no press makes a double-click
      canvas.RaiseMouseUp(50, 30 + (i % 2));
      states.Add(grid[0, 0].Value);
    }

    Assert.That(states, Is.EqualTo(new object?[] { CheckState.Checked, CheckState.Indeterminate, CheckState.Unchecked }));
  }

  [Test]
  public void A_check_cell_paints_the_state_its_value_stands_for() {
    var grid = MakeUnboundCheckGrid(new DataGridViewColumn("Done") {
      Kind = DataGridViewColumnKind.Check, ThreeState = true, TrueValue = 1, FalseValue = 0, IndeterminateValue = -1,
    });
    grid.Rows.Add([1]); // a lone int would be Add(count)
    grid.Rows.Add([-1]);
    grid.Rows.Add([0]);
    var (_, canvas) = Realize(grid);
    var reference = MakeUnboundCheckGrid(new DataGridViewColumn("Done") { Kind = DataGridViewColumnKind.Check, ThreeState = true });
    reference.Rows.Add(CheckState.Checked);
    reference.Rows.Add(CheckState.Indeterminate);
    reference.Rows.Add(CheckState.Unchecked);
    var (_, referenceCanvas) = Realize(reference);

    Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(referenceCanvas.RaisePaint().Operations));
  }

  // --- Button and link captions ----------------------------------------------------------------

  [TestCase(DataGridViewColumnKind.Button)]
  [TestCase(DataGridViewColumnKind.Link)]
  public void UseColumnTextForValue_shows_the_columns_Text_in_every_cell(DataGridViewColumnKind kind) {
    var grid = MakeGrid();
    grid.Columns[2].Kind = kind;
    grid.Columns[2].Text = "Open";
    var (_, canvas) = Realize(grid);
    Assert.That(canvas.RaisePaint().DrewText("Open"), Is.False, "the cell's own value until asked");

    grid.Columns[2].UseColumnTextForValue = true;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Open"), Is.True);
      Assert.That(g.DrewText("Berlin"), Is.False);
    });
  }

  // --- DataPropertyName ------------------------------------------------------------------------

  [Test]
  public void A_column_names_no_member_by_default() => Assert.That(new DataGridViewColumn("Name").DataPropertyName, Is.Empty);

  [Test]
  public void A_named_member_of_a_bindable_item_is_shown_and_an_edit_is_parsed_into_its_type() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    var age = new DataGridViewColumn("Age") { DataPropertyName = "Age" };
    grid.Columns.Add(new DataGridViewColumn("Name") { DataPropertyName = "Name" });
    grid.Columns.Add(age);
    var row = new BoundColumnRow { Name = "Alice", Age = 30 };
    grid.Items.Add(row);
    var (_, canvas) = Realize(grid);

    var g = canvas.RaisePaint();
    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "31";
    var committed = grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Alice"), Is.True);
      Assert.That(g.Operations.Exists(static o => o.StartsWith("text \"30\"", StringComparison.Ordinal)), Is.True);
      Assert.That(committed, Is.True);
      Assert.That(row.Age, Is.EqualTo(31), "parsed into int");
      Assert.That(age.DataPropertyName, Is.EqualTo("Age"));
    });
  }

  [Test]
  public void A_named_member_an_item_does_not_have_shows_nothing_and_takes_no_edit() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.Columns.Add(new DataGridViewColumn("Total") { DataPropertyName = "Total" });
    grid.Columns.Add(new DataGridViewColumn("Label") { DataPropertyName = "Label" });
    var row = new BoundColumnRow { Name = "Alice", Age = 30 };
    grid.Items.Add(row);
    Realize(grid);

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "changed";
    grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].Cells[0].Value, Is.Null, "no such member");
      Assert.That(grid.Rows[0].Cells[1].Value, Is.EqualTo("Alice (30)"), "read-only member reads");
      Assert.That(row.Label, Is.EqualTo("Alice (30)"), "read-only member is left alone");
    });
  }

  [Test]
  public void A_selector_set_after_the_member_name_wins() {
    var column = new DataGridViewColumn("Name") { DataPropertyName = "Name" };
    column.ValueSelector = static _ => "fixed";

    Assert.That(column.ValueSelector(new BoundColumnRow { Name = "Alice" }), Is.EqualTo("fixed"));
  }

  [Test]
  public void Clearing_the_member_name_makes_the_column_unbound_again() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Name") { DataPropertyName = "Name" });
    grid.Columns[0].DataPropertyName = "";
    grid.Rows.Add(["cell"]);

    Assert.That(grid.Rows[0].Cells[0].Value, Is.EqualTo("cell"));
  }
}

[Bindable]
internal sealed partial class BoundColumnRow {
  public string Name { get; set; } = string.Empty;

  public int Age { get; set; }

  public string Label => $"{this.Name} ({this.Age})";
}
