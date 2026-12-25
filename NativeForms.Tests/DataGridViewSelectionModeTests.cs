using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="DataGridView.SelectionMode"/> and <see cref="DataGridView.ClipboardCopyMode"/> (#449): what a press,
/// a header press and the keyboard select in every mode, how the selection paints, and the clipboard text and its
/// header line, driven through the headless canvas.
/// </summary>
[TestFixture]
internal sealed class DataGridViewSelectionModeTests {
  private sealed record Person(string Name, int Age);

  private static readonly Color _Selection = Color.FromArgb(1, 2, 3);

  private static (HeadlessCanvasPeer Canvas, HeadlessBackend Backend) Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return (backend.Created.OfType<HeadlessCanvasPeer>().Single(), backend);
  }

  private static DataGridView MakeGrid(DataGridViewSelectionMode mode, bool multi = false) {
    // 22px header + rows at 22px; columns at x 0..100 and 100..160.
    var grid = new DataGridView { Bounds = new(0, 0, 200, 110) }.Classic();
    grid.SelectionMode = mode;
    grid.MultiSelect = multi;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) { Width = 60 });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25), new Person("Carol", 40)]);
    grid.DefaultCellStyle = grid.DefaultCellStyle with { SelectionBackColor = _Selection };
    return grid;
  }

  [Test]
  public void RowHeaderSelect_is_the_default() {
    Assert.That(new DataGridView().SelectionMode, Is.EqualTo(DataGridViewSelectionMode.RowHeaderSelect), "the WinForms default");
  }

  [Test]
  public void FullRowSelect_click_selects_the_whole_row() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    var (canvas, _) = Realize(grid);

    canvas.RaiseMouseDown(110, 50); // Bob's age

    Assert.Multiple(() => {
      Assert.That(grid.IsCellSelected(0, 1), Is.True, "the row's other cell too");
      Assert.That(grid.IsCellSelected(1, 1), Is.True);
      Assert.That(grid.IsCellSelected(1, 0), Is.False);
      Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(0, 1), new Point(1, 1) }));
    });
  }

  [Test]
  public void CellSelect_click_selects_only_that_cell() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    var (canvas, _) = Realize(grid);

    canvas.RaiseMouseDown(110, 50);

    Assert.Multiple(() => {
      Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 1) }));
      Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(1, 1)));
      Assert.That(grid.SelectedItems, Is.EqualTo(new object?[] { grid.Items[1] }), "no row is selected as a whole, so the current row stands in");
      Assert.That(grid.SelectedItem, Is.EqualTo(grid.Items[1]), "the current row stays reachable");
    });
  }

  [Test]
  public void CellSelect_paints_the_selected_cell_not_the_row() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(110, 50);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("fill #FF010203 100,44,60,22"));
      Assert.That(g.Operations, Has.None.StartsWith("fill #FF010203 0,44,"));
    });
  }

  [Test]
  public void CellSelect_ctrl_toggles_and_shift_selects_the_rectangle() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect, multi: true);
    var (canvas, _) = Realize(grid);

    canvas.RaiseMouseDown(10, 30);                                 // Alice's name
    canvas.RaiseMouseDown(110, 50, modifiers: KeyModifiers.Shift);  // rectangle to Bob's age
    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(0, 0), new Point(1, 0), new Point(0, 1), new Point(1, 1) }));

    canvas.RaiseMouseDown(110, 72, modifiers: KeyModifiers.Control); // + Carol's age
    canvas.RaiseMouseDown(10, 30, modifiers: KeyModifiers.Control);  // - Alice's name
    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 0), new Point(0, 1), new Point(1, 1), new Point(1, 2) }));

    canvas.RaiseMouseDown(10, 72, modifiers: KeyModifiers.Shift);   // the Ctrl press moved the anchor to Alice's name
    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(0, 0), new Point(0, 1), new Point(0, 2) }));
  }

  [Test]
  public void Without_MultiSelect_modifiers_select_one_cell() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    var (canvas, _) = Realize(grid);

    canvas.RaiseMouseDown(10, 30);
    canvas.RaiseMouseDown(110, 72, modifiers: KeyModifiers.Control);

    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 2) }));
  }

  [Test]
  public void FullColumnSelect_click_selects_the_whole_column() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullColumnSelect);
    var (canvas, _) = Realize(grid);

    canvas.RaiseMouseDown(110, 50);

    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 0), new Point(1, 1), new Point(1, 2) }));
  }

  [Test]
  public void Column_modes_select_from_the_header_instead_of_sorting() {
    var grid = MakeGrid(DataGridViewSelectionMode.ColumnHeaderSelect);
    grid.Columns[1].SortMode = DataGridViewColumnSortMode.Automatic;
    var (canvas, _) = Realize(grid);

    canvas.RaiseMouseDown(110, 5);

    Assert.Multiple(() => {
      Assert.That(grid.SortOrder, Is.EqualTo(SortOrder.None));
      Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 0), new Point(1, 1), new Point(1, 2) }));
      Assert.That(grid.CurrentColumnIndex, Is.EqualTo(1));
    });

    canvas.RaiseMouseDown(10, 30); // a cell press still selects the cell alone
    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(0, 0) }));
  }

  [Test]
  public void RowHeaderSelect_selects_the_row_from_its_header_and_the_cell_elsewhere() {
    var grid = MakeGrid(DataGridViewSelectionMode.RowHeaderSelect);
    grid.ShowRowHeaders = true;
    var (canvas, _) = Realize(grid);
    var headerWidth = grid.RowHeaderWidth;

    canvas.RaiseMouseDown(headerWidth / 2, 50);
    Assert.Multiple(() => {
      Assert.That(grid.SelectedItems, Is.EqualTo(new[] { grid.Items[1] }));
      Assert.That(grid.IsCellSelected(0, 1) && grid.IsCellSelected(1, 1), Is.True);
    });

    canvas.RaiseMouseDown(headerWidth + 10, 30);
    Assert.Multiple(() => {
      Assert.That(grid.SelectedItems, Is.EqualTo(new[] { grid.Items[0] }), "no header row left, so the current row stands in");
      Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(0, 0) }));
    });
  }

  [Test]
  public void Arrow_keys_move_the_selected_cell() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect, multi: true);
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(10, 30);

    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 0) }));

    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 1) }));

    canvas.RaiseKeyDown(Keys.Left, KeyModifiers.Shift);
    Assert.Multiple(() => {
      Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(0, 1), new Point(1, 1) }));
      Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(0, 1)));
    });
  }

  [Test]
  public void Ctrl_A_selects_all_and_ClearSelection_clears() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect, multi: true);
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(10, 30);

    canvas.RaiseKeyDown(Keys.A, KeyModifiers.Control);
    Assert.That(grid.SelectedCellAddresses.Count(), Is.EqualTo(6));

    grid.ClearSelection();
    Assert.Multiple(() => {
      Assert.That(grid.SelectedCellAddresses, Is.Empty);
      Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(0, 0)), "the current cell stays");
    });
  }

  [Test]
  public void Changing_the_mode_collapses_the_selection_to_the_current_cell() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(110, 50);

    grid.SelectionMode = DataGridViewSelectionMode.CellSelect;

    Assert.That(grid.SelectedCellAddresses, Is.EqualTo(new[] { new Point(1, 1) }));
  }

  [Test]
  public void Delete_in_RowHeaderSelect_removes_only_header_selected_rows() {
    var grid = MakeGrid(DataGridViewSelectionMode.RowHeaderSelect);
    grid.ShowRowHeaders = true;
    var (canvas, _) = Realize(grid);

    canvas.RaiseMouseDown(grid.RowHeaderWidth + 10, 50); // a cell: nothing to delete
    canvas.RaiseKeyDown(Keys.Delete);
    Assert.That(grid.Items, Has.Count.EqualTo(3));

    canvas.RaiseMouseDown(grid.RowHeaderWidth / 2, 50);
    canvas.RaiseKeyDown(Keys.Delete);
    Assert.That(grid.Items.Cast<Person>().Select(static p => p.Name), Is.EqualTo(new[] { "Alice", "Carol" }));
  }

  // --- Clipboard ---------------------------------------------------------------------------------

  [Test]
  public void ClipboardCopyMode_defaults_to_auto_header_text() =>
      Assert.That(new DataGridView().ClipboardCopyMode, Is.EqualTo(DataGridViewClipboardCopyMode.EnableWithAutoHeaderText));

  [Test]
  public void Ctrl_C_with_auto_header_text_copies_selected_columns_with_their_headers() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullColumnSelect);
    var (canvas, backend) = Realize(grid);
    canvas.RaiseMouseDown(110, 50);

    canvas.RaiseKeyDown(Keys.C, KeyModifiers.Control);

    Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "Age\r\n30\r\n25\r\n40" }));
  }

  [Test]
  public void Auto_header_text_leads_full_rows_once_every_row_is_selected() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect, multi: true);
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(10, 30);
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("Alice\t30"), "one row of three: no header");

    canvas.RaiseKeyDown(Keys.A, KeyModifiers.Control);

    Assert.That(grid.GetClipboardContent(), Is.EqualTo("Name\tAge\r\nAlice\t30\r\nBob\t25\r\nCarol\t40"));
  }

  [Test]
  public void Cells_copy_their_rectangle_with_unselected_cells_empty() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect, multi: true);
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(10, 30);
    canvas.RaiseMouseDown(110, 50, modifiers: KeyModifiers.Control);

    Assert.That(grid.GetClipboardContent(), Is.EqualTo("Alice\t\r\n\t25"));
  }

  [Test]
  public void Header_text_follows_the_copy_mode() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(110, 50);

    Assert.That(grid.GetClipboardContent(), Is.EqualTo("25"), "auto: a lone cell has no header");

    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("Age\r\n25"));

    grid.ShowColumnHeaders = false;
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("25"), "hidden headers are never copied");

    grid.ShowColumnHeaders = true;
    grid.SelectionMode = DataGridViewSelectionMode.FullColumnSelect;
    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("30\r\n25\r\n40"));
  }

  [Test]
  public void Full_rows_copy_a_leading_row_header_cell_while_row_headers_show() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect, multi: true);
    grid.ShowRowHeaders = true;
    Realize(grid);
    grid.Rows[0].Selected = true;

    Assert.That(grid.GetClipboardContent(), Is.EqualTo("\tAlice\t30"), "auto: the row header leads every full row");

    grid.SelectAll();
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("\tName\tAge\r\n\tAlice\t30\r\n\tBob\t25\r\n\tCarol\t40"),
        "the top-left header cell leads the header line");

    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("Alice\t30\r\nBob\t25\r\nCarol\t40"));

    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithAutoHeaderText;
    grid.ShowRowHeaders = false;
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("Name\tAge\r\nAlice\t30\r\nBob\t25\r\nCarol\t40"), "hidden row headers are never copied");
  }

  [Test]
  public void Cells_copy_a_row_header_cell_as_WinForms_does_per_mode() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    grid.ShowRowHeaders = true;
    var (canvas, _) = Realize(grid);
    canvas.RaiseMouseDown(grid.RowHeaderWidth + 110, 50); // Bob's age

    Assert.That(grid.GetClipboardContent(), Is.EqualTo("25"), "CellSelect, auto: no headers");

    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("\tAge\r\n\t25"));

    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithAutoHeaderText;
    grid.SelectionMode = DataGridViewSelectionMode.RowHeaderSelect;
    grid.Rows[1].Selected = true;
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("\tBob\t25"), "RowHeaderSelect, auto: a selected row brings its header");

    grid.SelectionMode = DataGridViewSelectionMode.ColumnHeaderSelect;
    canvas.RaiseMouseDown(grid.RowHeaderWidth + 110, 5); // the Age header
    Assert.That(grid.GetClipboardContent(), Is.EqualTo("Age\r\n30\r\n25\r\n40"), "ColumnHeaderSelect, auto: column headers only");
  }

  [Test]
  public void Disable_copies_nothing() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable;
    var (canvas, backend) = Realize(grid);
    canvas.RaiseMouseDown(10, 30);

    canvas.RaiseKeyDown(Keys.C, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.Empty);
      Assert.That(() => grid.GetClipboardContent(), Throws.TypeOf<NotSupportedException>());
    });
  }
}
