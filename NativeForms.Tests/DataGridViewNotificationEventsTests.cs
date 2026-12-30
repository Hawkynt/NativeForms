using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The grid's notification events of WinForms (#450): the current cell's Enter/Leave pairs, the context menu and the
/// tooltip a handler gives a cell, and the <c>…Changed</c> events of the grid's and the columns' settings.
/// </summary>
[TestFixture]
internal sealed class DataGridViewNotificationEventsTests {
  private sealed class Person(string name, int age) {
    public string Name { get; } = name;
    public int Age { get; } = age;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  // A 22px header over 22px rows; Name 0..100 and Age 100..160.
  private static DataGridView MakeGrid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name) { TooltipSelector = static o => "own " + ((Person)o!).Name });
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) { Width = 60 });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25)]);
    return grid;
  }

  [Test]
  public void Moving_the_current_cell_leaves_the_old_cell_and_row_and_enters_the_new_ones() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    var log = new List<string>();
    grid.CellEnter += (_, e) => log.Add($"cell enter {e.ColumnIndex},{e.RowIndex}");
    grid.CellLeave += (_, e) => log.Add($"cell leave {e.ColumnIndex},{e.RowIndex}");
    grid.RowEnter += (_, e) => log.Add($"row enter {e.RowIndex}");
    grid.RowLeave += (_, e) => log.Add($"row leave {e.RowIndex}");

    canvas.RaiseMouseDown(10, 30);
    canvas.RaiseMouseUp(10, 30);
    canvas.RaiseMouseDown(110, 30);
    canvas.RaiseMouseUp(110, 30);
    canvas.RaiseMouseDown(110, 50);
    canvas.RaiseMouseUp(110, 50);

    Assert.That(log, Is.EqualTo(new[] {
      "row enter 0", "cell enter 0,0",
      "cell leave 0,0", "cell enter 1,0",
      "cell leave 1,0", "row leave 0", "row enter 1", "cell enter 1,1",
    }));
  }

  [Test]
  public void CellToolTipTextNeeded_gives_a_cell_its_tooltip() {
    var grid = MakeGrid();
    var asked = new List<string?>();
    grid.CellToolTipTextNeeded += (_, e) => {
      asked.Add(e.ToolTipText);
      if (e.ColumnIndex == 1)
        e.ToolTipText = $"age of {e.RowIndex}";
    };

    Assert.Multiple(() => {
      Assert.That(grid.GetCellTooltip(1, 1), Is.EqualTo("age of 1"));
      Assert.That(grid.GetCellTooltip(0, 0), Is.EqualTo("own Alice"), "left as it is, the column's own tip stays");
      Assert.That(asked, Is.EqualTo(new[] { "", "own Alice" }), "the handler sees the tip the cell has");
    });
  }

  [Test]
  public void A_right_click_shows_the_menu_a_handler_gives_the_cell_else_the_columns_else_the_grids() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    var opened = new List<string>();
    ContextMenuStrip Menu(string name) {
      var menu = new ContextMenuStrip();
      menu.Items.Add(new ToolStripMenuItem(name));
      menu.Opening += (_, _) => opened.Add(name);
      return menu;
    }

    var cellMenu = Menu("cell");
    var rowMenu = Menu("row");
    grid.ContextMenuStrip = Menu("grid");
    grid.Columns[1].ContextMenuStrip = Menu("column");
    grid.CellContextMenuStripNeeded += (_, e) => {
      if (e.ColumnIndex == 0 && e.RowIndex == 0)
        e.ContextMenuStrip = cellMenu;
    };
    grid.RowContextMenuStripNeeded += (_, e) => {
      if (e.RowIndex == 1)
        e.ContextMenuStrip = rowMenu;
    };

    canvas.RaiseMouseDown(10, 30, MouseButtons.Right);   // cell 0,0
    canvas.RaiseMouseUp(10, 30, MouseButtons.Right);
    canvas.RaiseMouseDown(10, 50, MouseButtons.Right);   // row 1
    canvas.RaiseMouseUp(10, 50, MouseButtons.Right);
    canvas.RaiseMouseDown(110, 30, MouseButtons.Right);  // the Age column
    canvas.RaiseMouseUp(110, 30, MouseButtons.Right);
    canvas.RaiseMouseDown(250, 30, MouseButtons.Right);  // past the columns
    canvas.RaiseMouseUp(250, 30, MouseButtons.Right);

    Assert.That(opened, Is.EqualTo(new[] { "cell", "row", "column", "grid" }));
  }

  [Test]
  public void Changing_a_grid_setting_raises_its_Changed_event_once() {
    var grid = MakeGrid();
    var raised = new List<string>();
    grid.AllowUserToAddRowsChanged += (_, _) => raised.Add("AllowUserToAddRows");
    grid.AllowUserToDeleteRowsChanged += (_, _) => raised.Add("AllowUserToDeleteRows");
    grid.AllowUserToOrderColumnsChanged += (_, _) => raised.Add("AllowUserToOrderColumns");
    grid.AllowUserToResizeColumnsChanged += (_, _) => raised.Add("AllowUserToResizeColumns");
    grid.AllowUserToResizeRowsChanged += (_, _) => raised.Add("AllowUserToResizeRows");
    grid.AutoSizeColumnsModeChanged += (_, _) => raised.Add("AutoSizeColumnsMode");
    grid.AutoSizeRowsModeChanged += (_, _) => raised.Add("AutoSizeRowsMode");
    grid.EditModeChanged += (_, _) => raised.Add("EditMode");
    grid.MultiSelectChanged += (_, _) => raised.Add("MultiSelect");
    grid.ReadOnlyChanged += (_, _) => raised.Add("ReadOnly");
    grid.DataSourceChanged += (_, _) => raised.Add("DataSource");

    for (var i = 0; i < 2; ++i) {
      grid.AllowUserToAddRows = true;
      grid.AllowUserToDeleteRows = false;
      grid.AllowUserToOrderColumns = true;
      grid.AllowUserToResizeColumns = false;
      grid.AllowUserToResizeRows = false;
      grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnMode.AllCells;
      grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
      grid.EditMode = DataGridViewEditMode.EditOnEnter;
      grid.MultiSelect = true;
      grid.ReadOnly = true;
    }

    var list = new List<Person>();
    grid.DataSource = list;
    grid.DataSource = list;

    Assert.That(raised, Is.EqualTo(new[] {
      "AllowUserToAddRows", "AllowUserToDeleteRows", "AllowUserToOrderColumns", "AllowUserToResizeColumns", "AllowUserToResizeRows",
      "AutoSizeColumnsMode", "AutoSizeRowsMode", "EditMode", "MultiSelect", "ReadOnly", "DataSource",
    }));
  }

  [Test]
  public void Adding_removing_and_changing_a_column_raise_the_column_events() {
    var grid = MakeGrid();
    var raised = new List<string>();
    grid.ColumnAdded += (_, e) => raised.Add("added " + e.Column.HeaderText);
    grid.ColumnRemoved += (_, e) => raised.Add("removed " + e.Column.HeaderText);
    grid.ColumnWidthChanged += (_, e) => raised.Add($"width {e.Column.HeaderText} {e.Column.Width}");
    grid.ColumnNameChanged += (_, e) => raised.Add($"name {e.Column.Name}");
    grid.ColumnDisplayIndexChanged += (_, e) => raised.Add($"display {e.Column.HeaderText} {e.Column.DisplayIndex}");

    var city = new DataGridViewColumn("City");
    grid.Columns.Add(city);
    city.Width = 70;
    city.Width = 70;
    city.Name = "city";
    city.DisplayIndex = 0;
    grid.Columns.Remove(city);
    city.Width = 80;

    Assert.That(raised, Is.EqualTo(new[] { "added City", "width City 70", "name city", "display City 0", "removed City" }));
  }

  [Test]
  public void Scrolling_raises_Scroll_with_the_old_and_the_new_position() {
    var grid = MakeGrid();
    for (var i = 0; i < 20; ++i)
      grid.Items.Add(new Person("P" + i, i));
    Realize(grid);
    var scrolls = new List<string>();
    grid.Scroll += (_, e) => scrolls.Add($"{e.ScrollOrientation} {e.OldValue}->{e.NewValue}");

    grid.TopRow = 3;
    grid.TopRow = 3;
    grid.HorizontalOffset = 0;

    Assert.That(scrolls, Is.EqualTo(new[] { "VerticalScroll 0->3" }));
  }

  [Test]
  public void A_column_reports_a_changed_header_text_and_alignment_to_its_grid() {
    var grid = MakeGrid();
    var log = new List<string>();
    grid.ColumnHeaderTextChanged += (_, e) => log.Add("text " + e.Column.HeaderText);
    grid.ColumnAlignmentChanged += (_, e) => log.Add("align " + e.Column.Alignment);

    grid.Columns[0].HeaderText = "Name";
    grid.Columns[0].HeaderText = "Who";
    grid.Columns[1].Alignment = Drawing.ContentAlignment.MiddleLeft;
    grid.Columns[1].Alignment = Drawing.ContentAlignment.MiddleRight;

    Assert.That(log, Is.EqualTo(new[] { "text Who", "align MiddleRight" }), "only a different value");
  }

  [Test]
  public void The_columns_report_each_change_once() {
    var grid = MakeGrid();
    var log = new List<string>();
    void Changed(object? sender, System.ComponentModel.CollectionChangeEventArgs e)
      => log.Add($"{ReferenceEquals(sender, grid.Columns)} {e.Action} {(e.Element as DataGridViewColumn)?.HeaderText}".TrimEnd());
    grid.Columns.CollectionChanged += Changed;

    grid.Columns.Add(new DataGridViewColumn("City"));
    grid.Columns.Insert(0, new DataGridViewColumn("Id"));
    grid.Columns.RemoveAt(1);
    grid.Columns.AddRange(new DataGridViewColumn("A"), new DataGridViewColumn("B"));
    grid.Columns[0] = new DataGridViewColumn("Key");
    grid.Columns.Clear();
    grid.Columns.Clear();
    grid.Columns.CollectionChanged -= Changed;
    grid.Columns.Add(new DataGridViewColumn("C"));

    Assert.That(log, Is.EqualTo(new[] { "True Add City", "True Add Id", "True Remove Name", "True Refresh", "True Refresh", "True Refresh" }));
  }
}
