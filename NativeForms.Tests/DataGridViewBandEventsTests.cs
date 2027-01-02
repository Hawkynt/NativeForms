using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <c>…Changed</c> events of a column's and a row's own settings (#450): each is raised once per change, with the
/// column or the row it belongs to, and not again for a value the band already has.
/// </summary>
[TestFixture]
internal sealed class DataGridViewBandEventsTests {
  private sealed class Row(string name) {
    public string Name = name;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  // 22px header + rows at 22px: Carol 22..44, Alice 44..66, Bob 66..88. Name 0..100.
  private static DataGridView MakeGrid() {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 132) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name));
    grid.Items.AddRange([new Row("Carol"), new Row("Alice"), new Row("Bob")]);
    return grid;
  }

  [Test]
  public void Changing_a_columns_setting_raises_its_Changed_event_once() {
    var grid = MakeGrid();
    var column = grid.Columns[0];
    var raised = new List<string>();
    void Log(string name, DataGridViewColumn of) => raised.Add(ReferenceEquals(of, column) ? name : name + " of another column");
    grid.ColumnContextMenuStripChanged += (_, e) => Log("ContextMenuStrip", e.Column);
    grid.ColumnDataPropertyNameChanged += (_, e) => Log("DataPropertyName", e.Column);
    grid.ColumnDefaultCellStyleChanged += (_, e) => Log("DefaultCellStyle", e.Column);
    grid.ColumnMinimumWidthChanged += (_, e) => Log("MinimumWidth", e.Column);
    grid.ColumnSortModeChanged += (_, e) => Log("SortMode", e.Column);
    grid.ColumnToolTipTextChanged += (_, e) => Log("ToolTipText", e.Column);
    grid.AutoSizeColumnModeChanged += (_, e) => Log("AutoSizeMode from " + e.PreviousMode, e.Column);
    var menu = new ContextMenuStrip();
    var style = new DataGridViewCellStyle { BackColor = System.Drawing.Color.Red };

    for (var i = 0; i < 2; ++i) {
      column.ContextMenuStrip = menu;
      column.DataPropertyName = "Name";
      column.DefaultCellStyle = style;
      column.MinimumWidth = 20;
      column.SortMode = DataGridViewColumnSortMode.Automatic;
      column.ToolTipText = "the name";
      column.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
    }

    Assert.That(raised, Is.EqualTo(new[] {
      "ContextMenuStrip", "DataPropertyName", "DefaultCellStyle", "MinimumWidth", "SortMode", "ToolTipText", "AutoSizeMode from None",
    }), "a value the column already has raises nothing");
  }

  [Test]
  public void Changing_a_columns_state_raises_ColumnStateChanged_with_the_state() {
    var grid = MakeGrid();
    var column = grid.Columns[0];
    var states = new List<DataGridViewElementStates>();
    grid.ColumnStateChanged += (_, e) => {
      Assert.That(e.Column, Is.SameAs(column));
      states.Add(e.StateChanged);
    };

    for (var i = 0; i < 2; ++i) {
      column.Frozen = true;
      column.ReadOnly = true;
      column.Resizable = DataGridViewTriState.False;
      column.Visible = false;
    }

    Assert.That(states, Is.EqualTo(new[] {
      DataGridViewElementStates.Frozen, DataGridViewElementStates.ReadOnly, DataGridViewElementStates.Resizable, DataGridViewElementStates.Visible,
    }));
  }

  [Test]
  public void A_column_outside_a_grid_raises_nothing_and_does_not_throw() {
    var column = new DataGridViewColumn("Loose", static o => o);

    Assert.DoesNotThrow(() => {
      column.Frozen = true;
      column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
      column.ToolTipText = "tip";
    });
  }

  [Test]
  public void Changing_a_rows_setting_raises_its_Changed_event_with_the_row() {
    var grid = MakeGrid();
    var raised = new List<string>();
    grid.RowDefaultCellStyleChanged += (_, e) => raised.Add($"DefaultCellStyle {e.RowIndex} {((Row)e.Item!).Name}");
    grid.RowErrorTextChanged += (_, e) => raised.Add($"ErrorText {e.RowIndex} {((Row)e.Item!).Name}");
    grid.RowHeightChanged += (_, e) => raised.Add($"Height {e.RowIndex} {((Row)e.Item!).Name}");

    for (var i = 0; i < 2; ++i) {
      grid.Rows[1].DefaultCellStyle = new() { BackColor = System.Drawing.Color.Red };
      grid.Rows[1].ErrorText = "wrong";
      grid.Rows[2].Height = 40;
    }

    Assert.That(raised, Is.EqualTo(new[] { "DefaultCellStyle 1 Alice", "ErrorText 1 Alice", "Height 2 Bob" }));
  }

  [Test]
  public void Dragging_a_rows_edge_raises_RowHeightChanged_for_that_row() {
    var grid = MakeGrid();
    grid.ShowRowHeaders = true;
    grid.AllowUserToResizeRows = true;
    var canvas = Realize(grid);
    var heights = new List<string>();
    grid.RowHeightChanged += (_, e) => heights.Add($"{e.RowIndex}: {grid.Rows[e.RowIndex].Height}");

    canvas.RaiseMouseDown(10, 43); // Carol's bottom edge in the row header
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 10, 53, 0));
    canvas.RaiseMouseUp(10, 53);

    Assert.That(heights, Is.EqualTo(new[] { "0: 32" }));
  }

  [Test]
  public void Changing_a_rows_state_raises_RowStateChanged_and_freezing_reports_every_row_it_freezes() {
    var grid = MakeGrid();
    var states = new List<string>();
    grid.RowStateChanged += (_, e) => states.Add($"{e.Row.Index} {e.StateChanged}");

    grid.Rows[1].ReadOnly = true;
    grid.Rows[1].ReadOnly = true;
    grid.Rows[0].Resizable = DataGridViewTriState.False;
    grid.Rows[2].Visible = false;
    grid.Rows[1].Frozen = true;  // freezes Carol and Alice
    grid.Rows[0].Frozen = false; // thaws both again

    Assert.That(states, Is.EqualTo(new[] {
      "1 ReadOnly", "0 Resizable", "2 Visible", "0 Frozen", "1 Frozen", "0 Frozen", "1 Frozen",
    }));
  }
}
