using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #607: a grid that sets nothing looks like a WinForms <c>DataGridView</c> that sets nothing — the row
/// header column with the current-row marker, the new row with its star, the first cell current and
/// highlighted on its own, the control-dark background outside the rows, a single frame in the text
/// colour, a 23 px header row that grows for wrapped captions, and the window-frame grid colour.
/// </summary>
[TestFixture]
internal sealed class DataGridViewDefaultLookTests {
  private sealed record Row(string Name);

  private const int _Width = 300;
  private const int _Height = 200;
  private const int _ColumnWidth = 100;

  private static DataGridView Grid(int rows) {
    var grid = new DataGridView { Bounds = new(0, 0, _Width, _Height) };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => (o as Row)?.Name) { Width = _ColumnWidth });
    for (var i = 0; i < rows; ++i)
      grid.Items.Add(new Row($"R{i}"));
    return grid;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static string Hex(Color color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

  private static string Fill(Color color, Rectangle r) => $"fill {Hex(color)} {r.X},{r.Y},{r.Width},{r.Height}";

  /// <summary>The line operations whose both ends lie inside <paramref name="area"/>.</summary>
  private static List<string> LinesIn(RecordingGraphics g, Rectangle area) {
    var found = new List<string>();
    foreach (var op in g.Operations) {
      if (!op.StartsWith("line ", StringComparison.Ordinal))
        continue;
      var ends = op[(op.LastIndexOf(' ') + 1)..].Split('-');
      var a = ends[0].Split(',');
      var b = ends[1].Split(',');
      var p = new Point(int.Parse(a[0]), int.Parse(a[1]));
      var q = new Point(int.Parse(b[0]), int.Parse(b[1]));
      if (area.Contains(p) && area.Contains(q))
        found.Add(op);
    }
    return found;
  }

  [Test]
  public void The_defaults_are_WinForms_defaults() {
    var grid = new DataGridView();
    Assert.Multiple(() => {
      Assert.That(grid.ShowRowHeaders, Is.True, "RowHeadersVisible");
      Assert.That(grid.RowHeaderWidth, Is.EqualTo(41), "RowHeadersWidth");
      Assert.That(grid.AllowUserToAddRows, Is.True, "AllowUserToAddRows");
      Assert.That(grid.SelectionMode, Is.EqualTo(DataGridViewSelectionMode.RowHeaderSelect), "SelectionMode");
      Assert.That(grid.ColumnHeaderHeight, Is.EqualTo(23), "ColumnHeadersHeight");
      Assert.That(grid.BorderStyle, Is.EqualTo(BorderStyle.FixedSingle), "BorderStyle");
    });
  }

  [Test]
  public void A_realized_grid_sizes_its_rows_like_WinForms_from_the_default_font() {
    var grid = Grid(rows: 1);
    var theme = grid.Theme.RowHeight;
    Realize(grid);

    Assert.Multiple(() => {
      Assert.That(theme, Is.EqualTo(22), "before realizing, the theme row height");
      Assert.That(grid.RowHeight, Is.EqualTo(16 + 9), "a 16 px line of the default font plus 9, as DataGridViewRow's default height");
    });
  }

  [Test]
  public void The_default_colours_come_from_the_theme_where_WinForms_uses_system_colours() {
    var grid = new DataGridView();
    var theme = grid.Theme;
    Assert.Multiple(() => {
      Assert.That(grid.BackgroundColor, Is.EqualTo(theme.Border), "BackgroundColor: SystemColors.ControlDark");
      Assert.That(grid.GridColor, Is.EqualTo(theme.WindowFrame), "GridColor: SystemColors.WindowFrame");
    });
  }

  [Test]
  public void Given_an_empty_grid_with_one_column_then_it_paints_the_WinForms_look() {
    var grid = Grid(rows: 0);
    var peer = Realize(grid);
    var g = peer.RaisePaint();
    var theme = grid.Theme;
    var header = grid.ColumnHeaderHeight;
    var rowHeight = grid.RowHeight;
    var rowHeaderWidth = grid.RowHeaderWidth;
    var newRow = new Rectangle(0, header, rowHeaderWidth, rowHeight);
    var firstCell = new Rectangle(rowHeaderWidth, header, _ColumnWidth, rowHeight);

    Assert.Multiple(() => {
      Assert.That(grid.NewRowIndex, Is.EqualTo(0), "the new row is the only row");
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(grid.NewRowIndex), "the new row is current");
      Assert.That(grid.CurrentColumnIndex, Is.Zero);
      Assert.That(g.Operations, Does.Contain(Fill(grid.BackgroundColor, new(0, 0, _Width, _Height))), "the background fills the control first");
      Assert.That(g.Operations, Does.Contain(Fill(theme.SelectionBackground, firstCell)), "the current cell is highlighted");
      Assert.That(LinesIn(g, newRow), Has.Count.GreaterThanOrEqualTo(4 + 3), "the marker and the star in the new row's header");
      Assert.That(g.Operations, Does.Contain($"rect {Hex(theme.ControlText)} 0,0,{_Width - 1},{_Height - 1}"), "FixedSingle frames in the text colour");
      Assert.That(g.Operations.Exists(o => o.StartsWith($"fill {Hex(theme.FieldBackground)} 0,{header},{_Width},", StringComparison.Ordinal)), Is.False,
          "no row spans the whole width");
      Assert.That(g.Operations.Exists(o => o.StartsWith("line ", StringComparison.Ordinal) && o.EndsWith($"-{rowHeaderWidth + _ColumnWidth - 1},{_Height}", StringComparison.Ordinal)),
          Is.False, "the column line stops at the last row");
    });
  }

  [Test]
  public void Given_rows_then_the_first_cell_is_current_and_highlighted_alone() {
    var grid = Grid(rows: 3);
    grid.Columns.Add(new DataGridViewColumn("Second", static o => (o as Row)?.Name) { Width = 60 });
    var g = Realize(grid).RaisePaint();
    var theme = grid.Theme;
    var header = grid.ColumnHeaderHeight;
    var rowHeight = grid.RowHeight;
    var left = grid.RowHeaderWidth;

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRowIndex, Is.Zero);
      Assert.That(grid.NewRowIndex, Is.EqualTo(3));
      Assert.That(g.Operations, Does.Contain(Fill(theme.SelectionBackground, new(left, header, _ColumnWidth, rowHeight))), "the current cell");
      Assert.That(g.Operations.Exists(o => o.StartsWith($"fill {Hex(theme.SelectionBackground)} {left + _ColumnWidth},{header},", StringComparison.Ordinal)), Is.False,
          "the second cell of the current row is not highlighted");
      Assert.That(LinesIn(g, new(0, header + (3 * rowHeight), left, rowHeight)), Has.Count.GreaterThanOrEqualTo(3), "the star of the new row");
      Assert.That(LinesIn(g, new(0, header, left, rowHeight)), Has.Count.GreaterThanOrEqualTo(4), "the marker of the current row");
    });
  }

  [Test]
  public void Under_FullRowSelect_the_current_row_is_highlighted_across_its_columns() {
    var grid = Grid(rows: 3);
    grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    var g = Realize(grid).RaisePaint();
    var header = grid.ColumnHeaderHeight;
    var rowHeight = grid.RowHeight;

    Assert.That(g.Operations, Does.Contain(Fill(grid.Theme.SelectionBackground, new(0, header, grid.RowHeaderWidth + _ColumnWidth, rowHeight))));
  }

  [Test]
  public void A_row_header_click_selects_the_whole_row_under_RowHeaderSelect() {
    var grid = Grid(rows: 3);
    grid.Columns.Add(new DataGridViewColumn("Second", static o => (o as Row)?.Name) { Width = 60 });
    var peer = Realize(grid);
    var header = grid.ColumnHeaderHeight;
    var rowHeight = grid.RowHeight;
    // Mid-row: near the row's top or bottom edge the press grabs the edge to resize, as in WinForms.
    peer.RaiseMouseDown(5, header + rowHeight + (rowHeight / 2));
    peer.RaiseMouseUp(5, header + rowHeight + (rowHeight / 2));
    var g = peer.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(1));
      Assert.That(g.Operations, Does.Contain(Fill(grid.Theme.SelectionBackground, new(0, header + rowHeight, grid.RowHeaderWidth + _ColumnWidth + 60, rowHeight))));
    });
  }

  [Test]
  public void Down_from_the_last_row_reaches_the_new_row_which_has_no_item_and_does_not_edit() {
    var grid = Grid(rows: 2);
    var peer = Realize(grid);
    peer.RaiseKeyDown(Keys.Down);
    peer.RaiseKeyDown(Keys.Down);

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(grid.NewRowIndex));
      Assert.That(grid.SelectedItem, Is.Null);
      Assert.That(grid.SelectedItems, Is.Empty);
      Assert.That(grid.BeginEdit(grid.NewRowIndex, 0), Is.False);
    });

    peer.RaiseKeyDown(Keys.Up);
    Assert.That(grid.SelectedRowIndex, Is.EqualTo(1));
  }

  [Test]
  public void A_click_on_the_new_row_makes_it_current() {
    var grid = Grid(rows: 2);
    var peer = Realize(grid);
    var y = grid.ColumnHeaderHeight + (2 * grid.RowHeight) + 2;
    peer.RaiseMouseDown(grid.RowHeaderWidth + 10, y);
    peer.RaiseMouseUp(grid.RowHeaderWidth + 10, y);

    Assert.That(grid.SelectedRowIndex, Is.EqualTo(grid.NewRowIndex));
  }

  [Test]
  public void Without_AllowUserToAddRows_there_is_no_new_row() {
    var grid = Grid(rows: 0);
    grid.AllowUserToAddRows = false;
    Realize(grid);

    Assert.Multiple(() => {
      Assert.That(grid.NewRowIndex, Is.EqualTo(-1));
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(-1));
    });
  }

  [Test]
  public void Given_header_text_wider_than_its_column_under_AutoSize_then_the_header_row_grows_to_the_wrapped_text() {
    var grid = Grid(rows: 1);
    grid.Columns[0].HeaderText = "Mask Column Header";
    grid.Columns[0].Width = 60;
    grid.ColumnHeaderHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
    var single = Grid(rows: 1);
    single.ColumnHeaderHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
    Realize(grid).RaisePaint();
    Realize(single).RaisePaint();

    Assert.That(grid.ColumnHeaderHeight, Is.GreaterThan(single.ColumnHeaderHeight), "captions wrap by default, as WinForms' header style does");
  }
}
