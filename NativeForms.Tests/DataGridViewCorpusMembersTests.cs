using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: the DataGridView members the import corpus calls that were still missing — the editing control interface's
/// style, key and cursor members, <c>IsCurrentCellInEditMode</c>, <c>NotifyCurrentCellDirty</c>, <c>SharedRow</c>,
/// <c>DataGridViewRowCancelEventArgs.Row</c>, <c>AutoResizeRowHeadersWidth</c> and a cell's <c>EditType</c>.
/// </summary>
[TestFixture]
internal sealed class DataGridViewCorpusMembersTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
  }

  private static (DataGridView Grid, HeadlessBackend Backend) Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200), ShowRowHeaders = true, ColumnHeaderHeight = 22, RowHeight = 22, MakesFirstCellCurrent = false };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) { TextSetter = static (o, v) => ((Row)o!).Name = v });
    grid.Items.AddRange([new Row { Name = "Alice" }, new Row { Name = "Bob" }]);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return (grid, backend);
  }

  [Test]
  public void IsCurrentCellInEditMode_and_a_cells_IsInEditMode_follow_the_edit() {
    var (grid, _) = Grid();
    Assert.That(grid.IsCurrentCellInEditMode, Is.False);

    grid.BeginEdit(1, 0);

    Assert.Multiple(() => {
      Assert.That(grid.IsCurrentCellInEditMode, Is.True);
      Assert.That(grid.Rows[1].Cells[0].IsInEditMode, Is.True);
      Assert.That(grid.Rows[0].Cells[0].IsInEditMode, Is.False);
    });
  }

  [Test]
  public void NotifyCurrentCellDirty_flips_IsCurrentCellDirty_and_raises_the_event_once_per_flip() {
    var (grid, _) = Grid();
    var raised = 0;
    grid.CurrentCellDirtyStateChanged += (_, _) => ++raised;
    grid.NotifyCurrentCellDirty(true);
    Assert.That(raised, Is.Zero, "nothing edits");

    grid.BeginEdit(0, 0);
    grid.NotifyCurrentCellDirty(true);
    grid.NotifyCurrentCellDirty(true);
    var dirty = grid.IsCurrentCellDirty;
    grid.NotifyCurrentCellDirty(false);

    Assert.Multiple(() => {
      Assert.That(dirty, Is.True);
      Assert.That(grid.IsCurrentCellDirty, Is.False);
      Assert.That(raised, Is.EqualTo(2));
    });
  }

  [Test]
  public void SharedRow_is_the_row_view() {
    var (grid, _) = Grid();
    Assert.That(grid.Rows.SharedRow(1), Is.EqualTo(grid.Rows[1]));
  }

  [Test]
  public void UserDeletingRow_hands_out_the_row() {
    var (grid, backend) = Grid();
    grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    grid.SelectedRowIndex = 1;
    DataGridViewRow? row = null;
    grid.UserDeletingRow += (_, e) => {
      row = e.Row;
      e.Cancel = true;
    };

    backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer).RaiseKeyDown(Keys.Delete);

    Assert.Multiple(() => {
      Assert.That(row, Is.Not.Null);
      Assert.That(row!.Index, Is.EqualTo(1));
      Assert.That(row.DataBoundItem, Is.SameAs(grid.Items[1]));
      Assert.That(new DataGridViewRowCancelEventArgs(grid.Rows[0]).Row, Is.EqualTo(grid.Rows[0]));
    });
  }

  [Test]
  public void AutoResizeRowHeadersWidth_fits_the_widest_header_value() {
    var (grid, _) = Grid();
    grid.Rows[0].HeaderCell.Value = "1";
    grid.Rows[1].HeaderCell.Value = "Row 10";
    var marker = grid.RowHeaderWidth;

    grid.AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode.AutoSizeToAllHeaders);
    var all = grid.RowHeaderWidth;
    grid.AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode.AutoSizeToFirstHeader);
    var first = grid.RowHeaderWidth;

    Assert.Multiple(() => {
      Assert.That(all, Is.EqualTo(7 + 4 + 4 + 6 * 7 + 4), "marker zone, the text, the padding");
      Assert.That(first, Is.LessThan(all).And.LessThan(marker + 1), "the first header is narrow");
      Assert.That(() => grid.AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode.EnableResizing), Throws.ArgumentException);
    });
  }

  [Test]
  public void A_cells_EditType_names_its_editing_control() {
    var (grid, _) = Grid();
    grid.Columns.Add(new DataGridViewColumn("Pick") { Kind = DataGridViewColumnKind.ComboBox });
    grid.Columns.Add(new DataGridViewColumn("Done") { Kind = DataGridViewColumnKind.Check });

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].Cells[0].EditType, Is.EqualTo(typeof(DataGridViewTextBoxEditingControl)));
      Assert.That(grid.Rows[0].Cells[1].EditType, Is.EqualTo(typeof(DataGridViewComboBoxEditingControl)));
      Assert.That(grid.Rows[0].Cells[2].EditType, Is.Null, "a check box cell edits in place");
    });
  }

  [Test]
  public void The_text_editing_control_takes_the_cell_style_and_keeps_the_caret_keys_it_can_use() {
    var (grid, _) = Grid();
    var bold = new Font("Serif", 20);
    grid.EditingControlShowing += (_, e) => e.CellStyle.Font = bold;
    grid.BeginEdit(0, 0);
    var editor = (DataGridViewTextBoxEditingControl)grid.EditingControl!;

    editor.Select(0, 0);
    var leftAtStart = editor.EditingControlWantsInputKey(Keys.Left, dataGridViewWantsInputKey: true);
    var rightAtStart = editor.EditingControlWantsInputKey(Keys.Right, dataGridViewWantsInputKey: true);

    Assert.Multiple(() => {
      Assert.That(editor.Font, Is.EqualTo(bold), "ApplyCellStyleToEditingControl took the handler's style");
      Assert.That(leftAtStart, Is.False, "the grid moves to the previous cell");
      Assert.That(rightAtStart, Is.True);
      Assert.That(editor.EditingControlWantsInputKey(Keys.Tab, dataGridViewWantsInputKey: true), Is.False);
      Assert.That(editor.EditingPanelCursor, Is.SameAs(Cursors.IBeam));
      Assert.That(editor.RepositionEditingControlOnValueChange, Is.False);
    });
  }

  [Test]
  public void The_combo_editing_control_keeps_the_keys_that_move_its_selection() {
    var editor = new DataGridViewComboBoxEditingControl();
    Assert.Multiple(() => {
      Assert.That(editor.EditingControlWantsInputKey(Keys.Down, dataGridViewWantsInputKey: true), Is.True);
      Assert.That(editor.EditingControlWantsInputKey(Keys.Tab, dataGridViewWantsInputKey: true), Is.False);
      Assert.That(editor.EditingPanelCursor, Is.SameAs(Cursors.Default));
    });
  }
}
