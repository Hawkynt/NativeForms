using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: <see cref="DataGridViewColumn.HeaderCell"/> and <see cref="DataGridViewRow.HeaderCell"/>, WinForms' header cells
/// as views over the column and the row.
/// </summary>
[TestFixture]
internal sealed class DataGridViewHeaderCellTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
  }

  private static readonly Color _Red = Color.FromArgb(255, 200, 0, 0);

  private static DataGridView Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200), MakesFirstCellCurrent = false }.Classic();
    grid.ShowRowHeaders = true;
    grid.RowHeaderWidth = 50;
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) { Width = 100 });
    grid.Columns.Add(new DataGridViewColumn("Other", static o => ((Row)o!).Name) { Width = 100 });
    grid.Items.Add(new Row { Name = "Alice" });
    grid.Items.Add(new Row { Name = "Bob" });
    return grid;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  [Test]
  public void A_column_header_cell_is_a_view_over_the_column() {
    var grid = Grid();
    var column = grid.Columns[0];

    column.HeaderCell.Value = "Full name";
    column.HeaderCell.ToolTipText = "Who";

    Assert.Multiple(() => {
      Assert.That(column.HeaderText, Is.EqualTo("Full name"));
      Assert.That(column.ToolTipText, Is.EqualTo("Who"));
      Assert.That(column.HeaderCell, Is.EqualTo(column.HeaderCell), "two views of one header are equal");
      Assert.That(column.HeaderCell.OwningColumn, Is.SameAs(column));
      Assert.That(column.HeaderCell.ColumnIndex, Is.Zero);
      Assert.That(column.HeaderCell.RowIndex, Is.EqualTo(-1));
      Assert.That(column.HeaderCell.FormattedValue, Is.EqualTo("Full name"));
    });
  }

  [Test]
  public void A_column_headers_own_style_paints_over_the_grids_header_style() {
    var grid = Grid();
    grid.EnableHeadersVisualStyles = false;
    var canvas = Realize(grid);

    grid.Columns[1].HeaderCell.Style = new DataGridViewCellStyle { BackColor = _Red };
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.Columns[1].HeaderCell.Style.BackColor, Is.EqualTo(_Red));
      Assert.That(g.Operations, Has.Some.StartsWith("fill #FFC80000 150,0,"), "the second column's header");
      Assert.That(g.Operations, Has.None.StartsWith("fill #FFC80000 50,0,"), "not the first's");
    });
  }

  [Test]
  public void SortGlyphDirection_follows_the_sort_unless_code_sets_it_and_a_sort_clears_what_code_set() {
    var grid = Grid();
    var name = grid.Columns[0];
    var other = grid.Columns[1];

    grid.Sort(name, SortOrder.Descending);
    var sorted = name.HeaderCell.SortGlyphDirection;
    other.HeaderCell.SortGlyphDirection = SortOrder.Ascending;
    var set = other.HeaderCell.SortGlyphDirection;
    grid.Sort(name, SortOrder.Ascending);

    Assert.Multiple(() => {
      Assert.That(sorted, Is.EqualTo(SortOrder.Descending));
      Assert.That(set, Is.EqualTo(SortOrder.Ascending), "code may show an arrow on a column the grid did not sort");
      Assert.That(other.HeaderCell.SortGlyphDirection, Is.EqualTo(SortOrder.None), "the next sort clears it");
      Assert.That(name.HeaderCell.SortGlyphDirection, Is.EqualTo(SortOrder.Ascending));
    });
  }

  [Test]
  public void A_header_cell_made_on_its_own_hands_its_settings_to_the_column_it_is_assigned_to() {
    var grid = Grid();
    var raised = new List<string>();
    grid.ColumnHeaderCellChanged += (_, e) => raised.Add(e.Column.HeaderText);

    grid.Columns[1].HeaderCell = new DataGridViewColumnHeaderCell { Value = "Notes", ToolTipText = "Free text" };

    Assert.Multiple(() => {
      Assert.That(grid.Columns[1].HeaderText, Is.EqualTo("Notes"));
      Assert.That(grid.Columns[1].ToolTipText, Is.EqualTo("Free text"));
      Assert.That(raised, Is.EqualTo(new[] { "Notes" }));
    });
  }

  [Test]
  public void A_row_headers_value_paints_beside_the_marker_and_follows_its_row() {
    var grid = Grid();
    var canvas = Realize(grid);

    grid.Rows[0].HeaderCell.Value = 1;
    grid.Rows[1].HeaderCell.Value = "2";
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].HeaderCell.Value, Is.EqualTo(1));
      Assert.That(grid.Rows[0].HeaderCell.FormattedValue, Is.EqualTo("1"));
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"1\"")), Is.True, g.Operations.Count.ToString());
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"2\"")), Is.True);
      Assert.That(grid.Rows[0].HeaderCell.OwningRow, Is.EqualTo(grid.Rows[0]));
      Assert.That(grid.Rows[0].HeaderCell.ColumnIndex, Is.EqualTo(-1));
    });

    grid.Sort(grid.Columns[0], SortOrder.Descending);
    Assert.That(grid.Rows[0].HeaderCell.Value, Is.EqualTo(1), "kept with Alice, model row 0");
  }

  [Test]
  public void A_row_header_shows_its_tip_and_its_error_text_is_the_rows() {
    var grid = Grid();
    grid.Rows[1].HeaderCell.ToolTipText = "second";
    grid.Rows[0].HeaderCell.ErrorText = "broken";
    var raised = 0;
    grid.RowHeaderCellChanged += (_, _) => ++raised;
    grid.Rows[1].HeaderCell = new DataGridViewRowHeaderCell { Value = "B", ToolTipText = "bee" };

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].ErrorText, Is.EqualTo("broken"));
      Assert.That(grid.Rows[1].HeaderCell.Value, Is.EqualTo("B"));
      Assert.That(grid.Rows[1].HeaderCell.ToolTipText, Is.EqualTo("bee"));
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_row_header_shows_its_ToolTipText_on_hover() {
    var grid = Grid();
    grid.ShowCellToolTips = true;
    grid.Rows[1].HeaderCell.ToolTipText = "second row";
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);

    canvas.RaiseMouseMove(20, 55); // Bob's row header
    backend.Timers.Single().FireTick();

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.RaisePaint().DrewText("second row"), Is.True);
    });
  }

  [Test]
  public void Header_cells_are_read_only_and_keep_a_menu_and_a_tag_of_their_own() {
    var grid = Grid();
    using var menu = new ContextMenuStrip();
    var tag = new object();

    grid.Columns[0].HeaderCell.ContextMenuStrip = menu;
    grid.Rows[1].HeaderCell.Tag = tag;

    Assert.Multiple(() => {
      Assert.That(grid.Columns[0].HeaderCell.ReadOnly, Is.True);
      Assert.That(grid.Rows[0].HeaderCell.ReadOnly, Is.True);
      Assert.That(() => grid.Columns[0].HeaderCell.ReadOnly = false, Throws.InvalidOperationException);
      Assert.That(grid.Columns[0].HeaderCell.ContextMenuStrip, Is.SameAs(menu));
      Assert.That(grid.Columns[1].HeaderCell.ContextMenuStrip, Is.Null);
      Assert.That(grid.Rows[1].HeaderCell.Tag, Is.SameAs(tag));
      Assert.That(grid.Columns[0].HeaderCell.OwningRow, Is.Null);
      Assert.That(grid.Rows[0].HeaderCell.OwningColumn, Is.Null);
    });
  }

  [Test]
  public void A_right_click_on_a_header_starts_from_its_own_menu() {
    var grid = Grid();
    using var header = new ContextMenuStrip();
    using var rowHeader = new ContextMenuStrip();
    grid.Columns[0].HeaderCell.ContextMenuStrip = header;
    grid.Rows[0].HeaderCell.ContextMenuStrip = rowHeader;
    var asked = new List<string>();
    grid.CellContextMenuStripNeeded += (_, e) => asked.Add($"{e.ColumnIndex},{e.RowIndex}:{(e.ContextMenuStrip == header ? "header" : e.ContextMenuStrip == rowHeader ? "row header" : "none")}");
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);

    canvas.RaiseMouseDown(60, 10, MouseButtons.Right);  // the Name header
    canvas.RaiseMouseUp(60, 10, MouseButtons.Right);
    canvas.RaiseMouseDown(10, 30, MouseButtons.Right);  // Alice's row header
    canvas.RaiseMouseUp(10, 30, MouseButtons.Right);

    Assert.That(asked, Is.EqualTo(new[] { "0,-1:header", "-1,0:row header" }));
  }

  [Test]
  public void A_row_headers_own_style_colours_its_text() {
    var grid = Grid();
    grid.EnableHeadersVisualStyles = false;
    var canvas = Realize(grid);
    grid.Rows[1].HeaderCell.Value = "B";
    grid.Rows[1].HeaderCell.Style = new DataGridViewCellStyle { ForeColor = _Red };

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("text \"B\"") && o.Contains("#FFC80000")), Is.True);
  }

  [Test]
  public void A_header_cells_inherited_style_walks_its_own_the_header_default_and_the_grid_default() {
    var grid = Grid();
    var blue = Color.FromArgb(255, 0, 0, 200);
    grid.DefaultCellStyle = new DataGridViewCellStyle { ForeColor = blue, Format = "N2" };
    grid.ColumnHeaderDefaultCellStyle = new DataGridViewCellStyle { BackColor = _Red };
    grid.RowHeaderDefaultCellStyle = new DataGridViewCellStyle { BackColor = blue };
    grid.Columns[0].HeaderCell.Style = new DataGridViewCellStyle { ForeColor = _Red };
    grid.Rows[1].HeaderCell.Style = new DataGridViewCellStyle { Format = "D" };

    Assert.Multiple(() => {
      Assert.That(grid.Columns[0].HeaderCell.InheritedStyle.ForeColor, Is.EqualTo(_Red), "own style first");
      Assert.That(grid.Columns[0].HeaderCell.InheritedStyle.BackColor, Is.EqualTo(_Red), "then the column header default");
      Assert.That(grid.Columns[0].HeaderCell.InheritedStyle.Format, Is.EqualTo("N2"), "then the grid default");
      Assert.That(grid.Columns[1].HeaderCell.InheritedStyle.ForeColor, Is.EqualTo(blue));
      Assert.That(grid.Rows[1].HeaderCell.InheritedStyle.Format, Is.EqualTo("D"));
      Assert.That(grid.Rows[1].HeaderCell.InheritedStyle.BackColor, Is.EqualTo(blue));
      Assert.That(grid.Rows[0].HeaderCell.InheritedStyle.ForeColor, Is.EqualTo(blue));
      Assert.That(new DataGridViewColumnHeaderCell { Style = new DataGridViewCellStyle { ForeColor = _Red } }.InheritedStyle.ForeColor, Is.EqualTo(_Red), "a header of no grid inherits nothing");
    });
  }

  [Test]
  public void A_row_headers_value_leads_its_line_on_the_clipboard() {
    var grid = Grid();
    grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    grid.MultiSelect = true;
    grid.Rows[0].HeaderCell.Value = 1;
    grid.Rows[1].HeaderCell.Value = 2;
    Realize(grid);

    grid.SelectAll();
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("\tName\tOther\r\n1\tAlice\tAlice\r\n2\tBob\tBob"));

    grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
    grid.SelectAll();
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("\tName\tOther\r\n1\tAlice\tAlice\r\n2\tBob\tBob"), "a cell mode copies the header value too");
  }

  [Test]
  public void Repainting_numbered_row_headers_allocates_nothing() {
    var grid = Grid();
    var canvas = Realize(grid);
    grid.Rows[0].HeaderCell.Value = 1;
    grid.Rows[1].HeaderCell.Value = 2;
    grid.Columns[0].HeaderCell.Style = new DataGridViewCellStyle { BackColor = _Red };
    var graphics = new NullGraphics();
    canvas.RaisePaint(graphics);
    canvas.RaisePaint(graphics);

    var before = GC.GetAllocatedBytesForCurrentThread();
    canvas.RaisePaint(graphics);
    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(allocated, Is.Zero);
  }
}
