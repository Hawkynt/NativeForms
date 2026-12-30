using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #448: cell styles with WinForms' inheritance order, header styles and the grid's own appearance
/// (background, grid lines, borders, header sizes).
/// </summary>
[TestFixture]
internal sealed class DataGridViewCellStyleTests {
  private sealed record Row(string Name, double? Value);

  private static readonly Color _Grey = Color.LightGray;
  private static readonly Color _Red = Color.FromArgb(0xFF, 0xFF, 0x00, 0x00);
  private static readonly Color _Green = Color.FromArgb(0xFF, 0x00, 0xFF, 0x00);
  private static readonly Color _Blue = Color.FromArgb(0xFF, 0x00, 0x00, 0xFF);

  private static DataGridView Grid(int rows = 6) {
    // 22 px header + 22 px rows: row r spans y = 22 + 22·r.
    var grid = new DataGridView { Bounds = new(0, 0, 200, 22 + (22 * rows)) }.Classic();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Value", static o => ((Row)o!).Value) { Width = 80 });
    for (var i = 0; i < rows; ++i)
      grid.Items.Add(new Row($"R{i}", i == 2 ? null : 3.14159));
    return grid;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  // Rows end with the last column (100 + 80 px), the background shows right of it (#607).
  private static string Fill(Color color, int y, int width = 180, int x = 0, int height = 22)
    => $"fill #{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2} {x},{y},{width},{height}";

  private static int RowTop(int row) => 22 + (22 * row);

  [Test]
  public void Given_an_alternating_back_colour_then_rows_1_3_5_paint_it_and_0_2_4_do_not() {
    var grid = Grid();
    grid.AlternatingRowsDefaultCellStyle = new() { BackColor = _Grey };
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      foreach (var row in new[] { 1, 3, 5 })
        Assert.That(g.Operations, Does.Contain(Fill(_Grey, RowTop(row))), $"row {row}");
      foreach (var row in new[] { 0, 2, 4 })
        Assert.That(g.Operations.Exists(o => o.StartsWith($"fill #FFD3D3D3 0,{RowTop(row)},", StringComparison.Ordinal)), Is.False, $"row {row}");
    });
  }

  [Test]
  public void Given_a_column_format_N2_then_pi_shows_as_3_14() {
    var grid = Grid();
    grid.Columns[1].DefaultCellStyle = new() { Format = "N2", FormatProvider = CultureInfo.InvariantCulture };
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("3.14"), Is.True);
      Assert.That(g.DrewText("3.14159"), Is.False);
    });
  }

  [Test]
  public void The_format_provider_decides_the_decimal_separator() {
    var grid = Grid();
    var comma = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
    grid.DefaultCellStyle = new() { Format = "N2", FormatProvider = comma };
    var g = Realize(grid).RaisePaint();

    Assert.That(g.DrewText("3,14"), Is.True);
  }

  [Test]
  public void A_null_value_shows_the_null_value_of_its_style() {
    var grid = Grid();
    grid.Columns[1].DefaultCellStyle = new() { NullValue = "n/a" };
    var g = Realize(grid).RaisePaint();

    Assert.That(g.TextRects.Exists(t => t.Text == "n/a" && t.Bounds.Y == RowTop(2)), Is.True);
  }

  [Test]
  public void Given_hidden_column_headers_then_the_first_row_starts_at_the_top() {
    var grid = Grid();
    grid.ShowColumnHeaders = false;
    var g = Realize(grid).RaisePaint();

    Assert.That(g.TextRects.Single(t => t.Text == "R0").Bounds.Y, Is.Zero);
  }

  [Test]
  public void The_first_level_that_sets_a_member_wins_in_WinForms_order() {
    // cell → row → alternating (odd rows) → rows default → column → grid default.
    var grid = Grid();
    grid.DefaultCellStyle = new() { BackColor = _Red, ForeColor = _Red, Format = "F1", FormatProvider = CultureInfo.InvariantCulture };
    grid.Columns[1].DefaultCellStyle = new() { ForeColor = _Green, Format = "F2" };
    grid.RowsDefaultCellStyle = new() { Format = "F3" };
    grid.AlternatingRowsDefaultCellStyle = new() { Format = "F4" };
    grid.RowStyleSelector = static o => ((Row)o!).Name == "R3" ? new() { Format = "F0" } : default;
    grid.Columns[1].CellStyleSelector = static o => ((Row)o!).Name == "R4" ? new() { Format = "E1", ForeColor = _Blue } : default;
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextRects.Single(t => t.Bounds.Y == RowTop(0) && t.Bounds.X > 100).Text, Is.EqualTo("3.142"), "rows default beats column and grid");
      Assert.That(g.TextRects.Single(t => t.Bounds.Y == RowTop(1) && t.Bounds.X > 100).Text, Is.EqualTo("3.1416"), "alternating beats rows default on odd rows");
      Assert.That(g.TextRects.Single(t => t.Bounds.Y == RowTop(3) && t.Bounds.X > 100).Text, Is.EqualTo("3"), "the row beats alternating");
      Assert.That(g.TextRects.Single(t => t.Bounds.Y == RowTop(4) && t.Bounds.X > 100).Text, Is.EqualTo("3.1E+000"), "the cell beats the row");
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"3.142\" #FF00FF00", StringComparison.Ordinal)), Is.True, "the column's colour beats the grid's");
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"R0\" #FFFF0000", StringComparison.Ordinal)), Is.True, "the grid's colour reaches columns without one");
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"3.1E+000\" #FF0000FF", StringComparison.Ordinal)), Is.True);
      Assert.That(g.Operations, Does.Contain(Fill(_Red, RowTop(0))), "the grid's background fills the row");
    });
  }

  [Test]
  public void A_selected_cell_uses_the_selection_colours_of_its_style() {
    var grid = Grid();
    grid.DefaultCellStyle = new() { SelectionBackColor = _Green, SelectionForeColor = _Blue, ForeColor = _Red };
    grid.SelectedRowIndex = 1;
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain(Fill(_Green, RowTop(1))));
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"R1\" #FF0000FF", StringComparison.Ordinal)), Is.True);
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"R0\" #FFFF0000", StringComparison.Ordinal)), Is.True);
    });
  }

  [Test]
  public void The_style_font_alignment_and_padding_reach_the_text() {
    var grid = Grid();
    var bold = new Font("Serif", 12, FontStyle.Bold);
    grid.Columns[0].DefaultCellStyle = new() { Font = bold, Alignment = ContentAlignment.MiddleRight, Padding = new(10, 0, 0, 0) };
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewTextWithFont("R0", bold), Is.True);
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"R0\"", StringComparison.Ordinal) && o.Contains("MiddleRight", StringComparison.Ordinal)), Is.True);
      Assert.That(g.TextRects.First(t => t.Text == "R0").Bounds.X, Is.EqualTo(14), "4 px cell padding plus 10 px style padding");
    });
  }

  [Test]
  public void A_wrapping_style_breaks_the_text_into_lines() {
    var grid = Grid(1);
    grid.Bounds = new(0, 0, 200, 120);
    grid.Items[0] = new Row("alpha beta gamma delta", 1);
    grid.RowHeight = 60;
    grid.Columns[0].Width = 60;
    grid.DefaultCellStyle = new() { WrapMode = DataGridViewTriState.True };
    var g = Realize(grid).RaisePaint();

    Assert.That(g.DrewText("alpha"), Is.True);
    Assert.That(g.DrewText("alpha beta gamma delta"), Is.False);
  }

  [Test]
  public void The_row_template_holds_the_row_height_and_a_style_for_every_row() {
    var grid = Grid();
    grid.ColumnHeaderHeight = 22;
    grid.RowTemplate.Height = 30;
    grid.RowTemplate.DefaultCellStyle = new() { BackColor = _Green, ForeColor = _Blue };
    grid.RowStyleSelector = static o => ((Row)o!).Name == "R1" ? new() { BackColor = _Red } : default;
    grid.AlternatingRowsDefaultCellStyle = new() { BackColor = _Grey };
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.RowHeight, Is.EqualTo(30));
      Assert.That(g.Operations, Does.Contain(Fill(_Green, 22, height: 30)), "the template beats nothing at row 0");
      Assert.That(g.Operations, Does.Contain(Fill(_Red, 52, height: 30)), "the row's own style beats the template");
      Assert.That(g.Operations, Does.Contain(Fill(_Green, 112, height: 30)), "the template is a row level: it beats alternating");
    });
  }

  [Test]
  public void Two_templates_with_the_same_height_and_style_are_equal() {
    var grid = new DataGridView().Classic();
    Assert.Multiple(() => {
      Assert.That(grid.RowTemplate, Is.EqualTo(new DataGridView().Classic().RowTemplate), "an untouched template is not written by the designer");
      Assert.That(new DataGridViewRowTemplate { Height = 22 }, Is.EqualTo(grid.RowTemplate));
      Assert.That(new DataGridViewRowTemplate { Height = 22, DefaultCellStyle = new() { BackColor = _Red } }, Is.Not.EqualTo(grid.RowTemplate));
    });
  }

  [Test]
  public void A_style_property_raises_its_changed_event_only_for_a_new_value() {
    var grid = Grid();
    var raised = 0;
    grid.DefaultCellStyleChanged += (_, _) => ++raised;

    grid.DefaultCellStyle = new() { BackColor = _Red };
    grid.DefaultCellStyle = new() { BackColor = _Red };
    grid.DefaultCellStyle = grid.DefaultCellStyle with { ForeColor = _Blue };

    Assert.That(raised, Is.EqualTo(2));
  }

  [Test]
  public void Every_appearance_setting_raises_its_changed_event() {
    var grid = Grid();
    var raised = new List<string>();
    grid.AlternatingRowsDefaultCellStyleChanged += (_, _) => raised.Add("alternating");
    grid.RowsDefaultCellStyleChanged += (_, _) => raised.Add("rows");
    grid.ColumnHeaderDefaultCellStyleChanged += (_, _) => raised.Add("column header");
    grid.RowHeaderDefaultCellStyleChanged += (_, _) => raised.Add("row header");
    grid.BackgroundColorChanged += (_, _) => raised.Add("background");
    grid.GridColorChanged += (_, _) => raised.Add("grid");
    grid.BorderStyleChanged += (_, _) => raised.Add("border");
    grid.CellBorderStyleChanged += (_, _) => raised.Add("cell border");
    grid.ColumnHeaderBorderStyleChanged += (_, _) => raised.Add("column header border");
    grid.RowHeaderBorderStyleChanged += (_, _) => raised.Add("row header border");
    grid.ColumnHeaderHeightChanged += (_, _) => raised.Add("header height");
    grid.ColumnHeaderHeightSizeModeChanged += (_, _) => raised.Add("header height mode");
    grid.RowHeaderWidthChanged += (_, _) => raised.Add("row header width");
    grid.RowHeaderWidthSizeModeChanged += (_, _) => raised.Add("row header width mode");

    grid.AlternatingRowsDefaultCellStyle = new() { BackColor = _Grey };
    grid.RowsDefaultCellStyle = new() { BackColor = _Grey };
    grid.ColumnHeaderDefaultCellStyle = new() { BackColor = _Grey };
    grid.RowHeaderDefaultCellStyle = new() { BackColor = _Grey };
    grid.BackgroundColor = _Grey;
    grid.GridColor = _Grey;
    grid.BorderStyle = BorderStyle.Fixed3D;
    grid.ShowGridLines = false;
    grid.ColumnHeaderBorderStyle = DataGridViewHeaderBorderStyle.Single;
    grid.RowHeaderBorderStyle = DataGridViewHeaderBorderStyle.Single;
    grid.ColumnHeaderHeight = 40;
    grid.ColumnHeaderHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
    grid.RowHeaderWidth = 40;
    grid.RowHeaderWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
    grid.BorderStyle = BorderStyle.Fixed3D;

    Assert.That(raised, Is.EqualTo(new[] {
      "alternating", "rows", "column header", "row header", "background", "grid", "border", "cell border",
      "column header border", "row header border", "header height", "header height mode", "row header width", "row header width mode",
    }));
  }

  [Test]
  public void The_header_styles_padding_moves_the_sort_arrow_with_the_caption() {
    var grid = Grid();
    grid.ColumnHeaderHeight = 60;
    grid.ColumnHeaderDefaultCellStyle = new() { Padding = new(0, 40, 0, 0) };
    var canvas = Realize(grid);
    var plain = canvas.RaisePaint().Operations.FindAll(o => o.StartsWith("line ", StringComparison.Ordinal));

    grid.Sort(grid.Columns[0], SortOrder.Ascending);
    var arrow = canvas.RaisePaint().Operations.FindAll(o => o.StartsWith("line ", StringComparison.Ordinal)).FindAll(o => !plain.Contains(o));
    Assert.That(arrow.ConvertAll(o => int.Parse(o.Split(',')[^1], System.Globalization.CultureInfo.InvariantCulture)), Is.EqualTo(new[] { 48, 49, 50, 51 }));
  }

  [Test]
  public void Header_style_colours_apply_only_without_visual_styles() {
    var grid = Grid();
    grid.ColumnHeaderDefaultCellStyle = new() { BackColor = _Blue, ForeColor = _Green };
    var canvas = Realize(grid);

    var visual = new RecordingGraphics { AcceptsThemeParts = true };
    canvas.RaisePaint(visual);
    grid.EnableHeadersVisualStyles = false;
    var own = new RecordingGraphics { AcceptsThemeParts = true };
    canvas.RaisePaint(own);

    Assert.Multiple(() => {
      Assert.That(visual.Operations.Exists(o => o.StartsWith("part HeaderItem", StringComparison.Ordinal)), Is.True);
      Assert.That(visual.Operations.Exists(o => o.StartsWith("text \"Name\" #FF00FF00", StringComparison.Ordinal)), Is.False);
      Assert.That(own.Operations.Exists(o => o.StartsWith("part HeaderItem", StringComparison.Ordinal)), Is.False, "no platform part");
      Assert.That(own.Operations, Does.Contain(Fill(_Blue, 0, width: 100, height: 22)), "the header cell is filled from the style");
      Assert.That(own.Operations.Exists(o => o.StartsWith("text \"Name\" #FF00FF00", StringComparison.Ordinal)), Is.True);
    });
  }

  [Test]
  public void Row_header_style_colours_apply_only_without_visual_styles() {
    var grid = Grid();
    grid.ShowRowHeaders = true;
    grid.EnableHeadersVisualStyles = false;
    grid.RowHeaderDefaultCellStyle = new() { BackColor = _Blue };
    var g = Realize(grid).RaisePaint();

    Assert.That(g.Operations, Does.Contain($"fill #FF0000FF 0,0,24,{grid.Height}"));
  }

  [Test]
  public void Grid_lines_follow_the_cell_border_style_and_the_grid_colour() {
    var grid = Grid();
    grid.GridColor = _Red;
    grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleVertical;
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"line #FFFF0000 99,22-99,{grid.Height}"), "the column divider");
      Assert.That(g.Operations.Exists(o => o.StartsWith("line #FFFF0000 0,", StringComparison.Ordinal) && !o.StartsWith("line #FFFF0000 0,21-", StringComparison.Ordinal)),
          Is.False, "no row lines, only the header's bottom edge");
      Assert.That(grid.ShowGridLines, Is.True);
    });
  }

  [Test]
  public void No_border_style_draws_no_frame_and_the_background_colour_fills_the_rest() {
    var grid = Grid(1);
    grid.BorderStyle = BorderStyle.None;
    grid.BackgroundColor = _Grey;
    var g = Realize(grid).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("rect ", StringComparison.Ordinal)), Is.False);
      Assert.That(g.Operations, Does.Contain($"fill #FFD3D3D3 0,0,200,{grid.Height}"));
      Assert.That(g.Operations, Does.Contain(Fill(grid.Theme.FieldBackground, 22)), "a row keeps the field background");
    });
  }

  [Test]
  public void An_auto_sized_header_row_fits_its_wrapped_captions() {
    var grid = Grid();
    grid.Columns[0].HeaderText = "a long caption that wraps";
    grid.ColumnHeaderDefaultCellStyle = new() { WrapMode = DataGridViewTriState.True };
    grid.ColumnHeaderHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
    var canvas = Realize(grid);

    canvas.RaisePaint();
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.ColumnHeaderHeight, Is.GreaterThanOrEqualTo((2 * 16) + 8), "two lines at least");
      Assert.That(g.TextRects.Single(t => t.Text == "R0").Bounds.Y, Is.EqualTo(grid.ColumnHeaderHeight));
    });
  }

  [Test]
  public void Dragging_the_header_rows_bottom_edge_resizes_it_unless_resizing_is_disabled() {
    var grid = Grid();
    var raised = 0;
    grid.ColumnHeaderHeightChanged += (_, _) => ++raised;
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(50, 21);
    canvas.RaiseMouseMove(50, 41);
    canvas.RaiseMouseUp(50, 41);
    var dragged = grid.ColumnHeaderHeight;

    grid.ColumnHeaderHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
    canvas.RaiseMouseDown(50, dragged - 1);
    canvas.RaiseMouseMove(50, dragged + 20);
    canvas.RaiseMouseUp(50, dragged + 20);

    Assert.Multiple(() => {
      Assert.That(dragged, Is.EqualTo(42));
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(grid.ColumnHeaderHeight, Is.EqualTo(42));
    });
  }

  [Test]
  public void Dragging_the_row_headers_edge_resizes_them_and_auto_modes_fit_the_marker() {
    var grid = Grid();
    grid.ShowRowHeaders = true;
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(23, 60);
    canvas.RaiseMouseMove(53, 60);
    canvas.RaiseMouseUp(53, 60);
    var dragged = grid.RowHeaderWidth;
    grid.RowHeaderDefaultCellStyle = new() { Padding = new(2, 0, 2, 0) };
    grid.RowHeaderWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.AutoSizeToAllHeaders;

    Assert.Multiple(() => {
      Assert.That(dragged, Is.EqualTo(54));
      Assert.That(grid.RowHeaderWidth, Is.EqualTo(20));
    });
  }

  [Test]
  public void InheritFrom_takes_only_unset_members() {
    var near = new DataGridViewCellStyle { BackColor = _Red, NullValue = null };
    var far = new DataGridViewCellStyle { BackColor = _Blue, ForeColor = _Green, NullValue = "-", Format = "N1", WrapMode = DataGridViewTriState.False };

    var resolved = near.InheritFrom(far);

    Assert.Multiple(() => {
      Assert.That(resolved.BackColor, Is.EqualTo(_Red));
      Assert.That(resolved.ForeColor, Is.EqualTo(_Green));
      Assert.That(resolved.NullValue, Is.Null, "an explicit null is set");
      Assert.That(resolved.Format, Is.EqualTo("N1"));
      Assert.That(resolved.WrapMode, Is.EqualTo(DataGridViewTriState.False));
      Assert.That(new DataGridViewCellStyle { NullValue = "" }.IsNullValueDefault, Is.True, "the empty string is the default");
      Assert.That(default(DataGridViewCellStyle).IsEmpty, Is.True);
      Assert.That(resolved.IsEmpty, Is.False);
    });
  }

  [Test]
  public void A_sort_moves_the_alternating_format_with_the_rows() {
    var grid = Grid(2);
    grid.Items[0] = new Row("B", 1);
    grid.Items[1] = new Row("A", 2);
    grid.Columns[0].SortMode = DataGridViewColumnSortMode.Automatic;
    grid.AlternatingRowsDefaultCellStyle = new() { Format = "F2", FormatProvider = CultureInfo.InvariantCulture };
    var canvas = Realize(grid);

    var before = canvas.RaisePaint();
    grid.Sort(grid.Columns[0], SortOrder.Ascending);
    var after = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(before.DrewText("2.00"), Is.True);
      Assert.That(after.DrewText("1.00"), Is.True, "B moved to the second row");
      Assert.That(after.DrewText("2.00"), Is.False);
    });
  }
}
