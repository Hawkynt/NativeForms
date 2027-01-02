using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: a cell is the WinForms cell class its column's kind stands for, reading its kind settings from the column, and a
/// combo box cell can list choices of its own.
/// </summary>
[TestFixture]
internal sealed class DataGridViewCellTypesTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
  }

  private static DataGridView Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 400, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) { MaxInputLength = 12 });
    grid.Columns.Add(new DataGridViewColumn("Done") { Kind = DataGridViewColumnKind.Check, ThreeState = true, TrueValue = "yes" });
    grid.Columns.Add(new DataGridViewColumn("Key", static o => ((Row)o!).Key) {
      Kind = DataGridViewColumnKind.ComboBox,
      ValueSetter = static (o, value) => ((Row)o!).Key = (string)value!,
      MaxDropDownItems = 5,
    });
    grid.Columns.Add(new DataGridViewColumn("Go") { Kind = DataGridViewColumnKind.Button, UseColumnTextForValue = true });
    grid.Columns.Add(new DataGridViewColumn("Web") { Kind = DataGridViewColumnKind.Link });
    grid.Columns.Add(new DataGridViewColumn("Icon") { Kind = DataGridViewColumnKind.Image, Description = "state" });
    grid.Columns.Add(new DataGridViewColumn("Amount") { Kind = DataGridViewColumnKind.NumericUpDown });
    grid.Items.AddRange([new Row { Name = "Alice" }, new Row { Name = "Bob" }]);
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  [Test]
  public void A_cell_is_the_cell_class_of_its_columns_kind_and_reads_its_settings_from_the_column() {
    var grid = Grid();
    var cells = grid.Rows[0].Cells;

    Assert.Multiple(() => {
      Assert.That(cells[0], Is.TypeOf<DataGridViewTextBoxCell>().And.Property(nameof(DataGridViewTextBoxCell.MaxInputLength)).EqualTo(12));
      Assert.That(cells[1], Is.TypeOf<DataGridViewCheckBoxCell>());
      Assert.That(((DataGridViewCheckBoxCell)cells[1]).ThreeState, Is.True);
      Assert.That(((DataGridViewCheckBoxCell)cells[1]).TrueValue, Is.EqualTo("yes"));
      Assert.That(grid[2, 1] as DataGridViewComboBoxCell, Is.Not.Null.And.Property(nameof(DataGridViewComboBoxCell.MaxDropDownItems)).EqualTo(5));
      Assert.That(((DataGridViewButtonCell)cells[3]).UseColumnTextForButtonValue, Is.True);
      Assert.That(cells[4], Is.TypeOf<DataGridViewLinkCell>());
      Assert.That(((DataGridViewImageCell)cells[5]).Description, Is.EqualTo("state"));
      Assert.That(cells[6].GetType(), Is.EqualTo(typeof(DataGridViewCell)), "WinForms has no cell class for it");
      Assert.That(cells[2], Is.EqualTo(grid[2, 0]), "views of one cell are equal");
    });
  }

  [Test]
  public void A_combo_box_cells_own_Items_are_its_choices() {
    var grid = Grid();
    var cell = (DataGridViewComboBoxCell)grid[2, 0];
    var empty = cell.Items.Count;
    cell.Items.Add("Ctrl");
    cell.Items.Add("Alt");

    var edits = grid.BeginEdit(0, 2);
    var editor = grid.EditingControl as DataGridViewComboBoxEditingControl;
    var choices = editor?.Items.Cast<object?>().ToArray();
    grid.CancelEdit();

    Assert.Multiple(() => {
      Assert.That(empty, Is.Zero);
      Assert.That(edits, Is.True);
      Assert.That(choices, Is.EqualTo(new object?[] { "Ctrl", "Alt" }));
      Assert.That(((DataGridViewComboBoxCell)grid[2, 1]).Items, Is.Empty, "each cell lists its own");
      Assert.That(grid.BeginEdit(1, 2), Is.False, "a cell with no choices at all does not edit");
    });
  }
}
