using Hawkynt.NativeForms;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The choices of a combo box column as WinForms names them (#449): <see cref="DataGridViewColumn.Items"/> and
/// <see cref="DataGridViewColumn.DataSource"/> when no <see cref="DataGridViewColumn.ItemsSelector"/> is set, and
/// <see cref="DataGridViewColumn.ItemValueSelector"/> (or <see cref="DataGridViewColumn.ValueMember"/> and
/// <see cref="DataGridViewColumn.DisplayMember"/> by name) for a cell value that is a member of the choice.
/// </summary>
[TestFixture]
internal sealed class DataGridViewComboBoxColumnChoicesTests {
  private sealed class Row {
    public int StatusId { get; set; }
    public string Color { get; set; } = string.Empty;
  }

  private sealed record Status(int Id, string Name);

  private static readonly Status[] Statuses = [new(1, "New"), new(2, "Active"), new(3, "Done")];

  private static (HeadlessBackend Backend, HeadlessCanvasPeer Canvas) Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return (backend, backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer));
  }

  // 22px header + rows at 22px; one 100px combo column.
  private static DataGridView MakeGrid(DataGridViewColumn column, params Row[] rows) {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    column.Kind = DataGridViewColumnKind.ComboBox;
    column.Width = 100;
    grid.Columns.Add(column);
    grid.Items.AddRange(rows);
    return grid;
  }

  private static DataGridViewColumn StatusColumn() => new("Status", static o => ((Row)o!).StatusId) {
    ValueSetter = static (o, value) => ((Row)o!).StatusId = (int)value!,
  };

  [Test]
  public void A_column_has_no_items_data_source_or_members_by_default() {
    var column = new DataGridViewColumn("Status");
    Assert.Multiple(() => {
      Assert.That(column.Items, Is.Empty);
      Assert.That(column.DataSource, Is.Null);
      Assert.That(column.DisplayMember, Is.Empty);
      Assert.That(column.ValueMember, Is.Empty);
      Assert.That(column.ItemValueSelector, Is.Null);
    });
  }

  [Test]
  public void Items_are_the_choices_when_no_selector_is_set() {
    var row = new Row { Color = "Red" };
    var column = new DataGridViewColumn("Color", static o => ((Row)o!).Color) { ValueSetter = static (o, value) => ((Row)o!).Color = (string)value! };
    column.Items.AddRange(["Red", "Green", "Blue"]);
    var grid = MakeGrid(column, row);
    var (backend, _) = Realize(grid);

    Assert.That(grid.BeginEdit(0, 0), Is.True, "the items make the cell editable");
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    var g = popup.RaisePaint();
    popup.RaiseMouseDown(10, 27); // choice row 1

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Blue"), Is.True);
      Assert.That(row.Color, Is.EqualTo("Green"));
    });
  }

  [Test]
  public void A_data_source_is_the_choices_and_the_value_selector_names_what_the_cell_stores() {
    var row = new Row { StatusId = 3 };
    var column = StatusColumn();
    column.DataSource = Statuses;
    column.ItemDisplaySelector = static s => ((Status)s!).Name;
    column.ItemValueSelector = static s => ((Status)s!).Id;
    var grid = MakeGrid(column, row);
    var (backend, canvas) = Realize(grid);

    var closed = canvas.RaisePaint();
    grid.BeginEdit(0, 0);
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    popup.RaiseMouseDown(10, 27); // "Active"

    Assert.Multiple(() => {
      Assert.That(closed.DrewText("Done"), Is.True, "the closed cell shows the display text of the choice whose value it holds");
      Assert.That(row.StatusId, Is.EqualTo(2), "the pick stores the choice's value");
    });
  }

  [Test]
  public void The_current_choice_is_found_by_its_value() {
    var row = new Row { StatusId = 2 };
    var column = StatusColumn();
    column.DataSource = Statuses;
    column.ItemValueSelector = static s => ((Status)s!).Id;
    var grid = MakeGrid(column, row);
    var (_, canvas) = Realize(grid);

    grid.BeginEdit(0, 0);
    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(row.StatusId, Is.EqualTo(3), "the hover starts on Active, one down is Done");
  }

  [Test]
  public void A_live_list_data_source_shows_its_current_items() {
    var row = new Row { StatusId = 4 };
    var list = new ObservableList<object?>([.. Statuses]);
    var column = StatusColumn();
    column.DataSource = list;
    column.ItemValueSelector = static s => ((Status)s!).Id;
    column.ItemDisplaySelector = static s => ((Status)s!).Name;
    var grid = MakeGrid(column, row);
    var (_, canvas) = Realize(grid);

    list.Add(new Status(4, "Archived"));
    grid.Invalidate();
    grid.Columns[0].ItemDisplaySelector = column.ItemDisplaySelector; // drops the cached text

    Assert.That(canvas.RaisePaint().DrewText("Archived"), Is.True);
  }

  [Test]
  public void Members_by_name_resolve_through_the_bindable_lookup_and_stand_in_for_each_other() {
    var row = new Row { StatusId = 2 };
    var column = StatusColumn();
    column.DataSource = new[] { new BoundStatus(1, "New"), new BoundStatus(2, "Active") };
    column.DisplayMember = "Name";
    column.ValueMember = "Id";
    var grid = MakeGrid(column, row);
    var (_, canvas) = Realize(grid);

    var onlyDisplay = new DataGridViewColumn("Name") { DisplayMember = "Name" };
    var onlyValue = new DataGridViewColumn("Id") { ValueMember = "Id" };
    var choice = new BoundStatus(7, "Seven");

    Assert.Multiple(() => {
      Assert.That(canvas.RaisePaint().DrewText("Active"), Is.True);
      Assert.That(onlyDisplay.ItemValueSelector!(choice), Is.EqualTo("Seven"), "the display member is the value without a value member");
      Assert.That(onlyValue.ItemDisplaySelector!(choice), Is.EqualTo("7"), "the value member is the text without a display member");
    });
  }

  [Test]
  public void Clearing_the_members_by_name_clears_their_selectors() {
    var column = new DataGridViewColumn("Status") { DisplayMember = "Name", ValueMember = "Id" };
    column.DisplayMember = "";
    column.ValueMember = "";

    Assert.Multiple(() => {
      Assert.That(column.ItemDisplaySelector, Is.Null);
      Assert.That(column.ItemValueSelector, Is.Null);
    });
  }

  // --- How the list shows ----------------------------------------------------------------------

  [Test]
  public void The_list_shows_as_in_WinForms_by_default() {
    var column = new DataGridViewColumn("Color");
    Assert.Multiple(() => {
      Assert.That(column.Sorted, Is.False);
      Assert.That(column.MaxDropDownItems, Is.EqualTo(8));
      Assert.That(column.DropDownWidth, Is.EqualTo(1));
      Assert.That(column.DisplayStyle, Is.EqualTo(DataGridViewComboBoxDisplayStyle.DropDownButton));
      Assert.That(column.DisplayStyleForCurrentCellOnly, Is.False);
    });
  }

  [Test]
  public void Sorted_items_are_offered_in_text_order_and_follow_later_additions() {
    var row = new Row { Color = "Red" };
    var column = new DataGridViewColumn("Color", static o => ((Row)o!).Color) { ValueSetter = static (o, value) => ((Row)o!).Color = (string)value!, Sorted = true };
    column.Items.AddRange(["Red", "Blue"]);
    column.Items.Add("Green");
    var grid = MakeGrid(column, row);
    var (backend, _) = Realize(grid);

    grid.BeginEdit(0, 0);
    backend.Created.OfType<HeadlessPopupPeer>().Single().RaiseMouseDown(10, 27); // choice row 1

    Assert.That(row.Color, Is.EqualTo("Green"), "Blue, Green, Red");
  }

  [Test]
  public void The_popup_is_as_tall_as_MaxDropDownItems_and_as_wide_as_DropDownWidth() {
    var column = StatusColumn();
    column.DataSource = Statuses;
    column.MaxDropDownItems = 2;
    column.DropDownWidth = 150;
    var grid = MakeGrid(column, new Row { StatusId = 1 });
    var (backend, _) = Realize(grid);

    grid.BeginEdit(0, 0);

    Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().ShowCalls[0].Size, Is.EqualTo(new System.Drawing.Size(150, 44)), "two rows, wider than the 100px cell");
  }

  [Test]
  public void DisplayStyle_Nothing_draws_no_arrow_and_ForCurrentCellOnly_draws_it_in_the_current_cell() {
    static bool Arrow(RecordingGraphics g) => g.Operations.Exists(static o => o.StartsWith("line ", StringComparison.Ordinal) && o.Contains(",30-", StringComparison.Ordinal));
    var column = StatusColumn();
    column.DataSource = Statuses;
    var grid = MakeGrid(column, new Row { StatusId = 1 }, new Row { StatusId = 2 });
    var (_, canvas) = Realize(grid);

    var shown = Arrow(canvas.RaisePaint());
    column.DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing;
    var nothing = Arrow(canvas.RaisePaint());
    column.DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton;
    column.DisplayStyleForCurrentCellOnly = true;
    grid.SelectedRowIndex = 1;
    var onlyCurrent = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(shown, Is.True);
      Assert.That(nothing, Is.False);
      Assert.That(Arrow(onlyCurrent), Is.False, "row 0 (y 22..44) is not current");
      Assert.That(onlyCurrent.Operations.Exists(static o => o.StartsWith("line ", StringComparison.Ordinal) && o.Contains(",52-", StringComparison.Ordinal)), Is.True, "row 1 is");
    });
  }

  [Test]
  public void An_unbound_combo_cell_stores_the_picked_choice_in_its_row() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.Columns.Add("Color", "Color");
    grid.Columns[0].Kind = DataGridViewColumnKind.ComboBox;
    grid.Columns[0].Items.AddRange(["Red", "Green", "Blue"]);
    grid.Rows.Add("Blue");
    var (_, canvas) = Realize(grid);

    var began = grid.BeginEdit(0, 0);
    canvas.RaiseKeyDown(Keys.Up); // from Blue, the cell's value
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(began, Is.True);
      Assert.That(grid[0, 0].Value, Is.EqualTo("Green"));
    });
  }
}

[Bindable]
internal sealed partial class BoundStatus(int id, string name) {
  public int Id { get; } = id;

  public string Name { get; } = name;
}
