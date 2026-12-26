using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: a combo box cell's edit hands out a <see cref="DataGridViewComboBoxEditingControl"/>, WinForms'
/// <see cref="IDataGridViewEditingControl"/> over a <see cref="ComboBox"/>, while the choices pick in the grid's popup.
/// </summary>
[TestFixture]
internal sealed class DataGridViewComboBoxEditingControlTests {
  private sealed class Row {
    public string Color { get; set; } = string.Empty;
  }

  private static (DataGridView Grid, HeadlessBackend Backend, HeadlessCanvasPeer Canvas, Row[] Rows) Grid() {
    var rows = new[] { new Row { Color = "Red" }, new Row { Color = "Blue" } };
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    var column = new DataGridViewColumn("Color", static o => ((Row)o!).Color) {
      ValueSetter = static (o, value) => ((Row)o!).Color = (string)value!,
      Kind = DataGridViewColumnKind.ComboBox,
      Width = 100,
    };
    column.Items.AddRange(["Red", "Green", "Blue"]);
    grid.Columns.Add(column);
    grid.Items.AddRange(rows);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return (grid, backend, backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer), rows);
  }

  [Test]
  public void A_combo_cell_edit_hands_out_the_combo_box_editing_control() {
    var (grid, _, _, _) = Grid();
    Control? shown = null;
    grid.EditingControlShowing += (_, e) => shown = e.Control;

    grid.BeginEdit(1, 0);
    var editor = grid.EditingControl as DataGridViewComboBoxEditingControl;

    Assert.Multiple(() => {
      Assert.That(editor, Is.Not.Null);
      Assert.That(shown, Is.SameAs(editor), "EditingControlShowing hands it out");
      Assert.That(editor!.EditingControlDataGridView, Is.SameAs(grid));
      Assert.That(editor.EditingControlRowIndex, Is.EqualTo(1));
      Assert.That(editor.Items, Is.EqualTo(new object?[] { "Red", "Green", "Blue" }), "the cell's choices");
      Assert.That(editor.SelectedIndex, Is.EqualTo(2), "the cell's value");
      Assert.That(editor.EditingControlFormattedValue, Is.EqualTo("Blue"));
      Assert.That(editor.EditingControlValueChanged, Is.False);
      Assert.That(editor.DropDownStyle, Is.EqualTo(ComboBoxStyle.DropDownList));
      Assert.That(grid.Controls, Does.Not.Contain(editor), "the popup picks; the control is not hosted");
    });
  }

  [Test]
  public void A_pick_in_the_popup_selects_in_the_editing_control_before_the_value_is_stored() {
    var (grid, backend, _, rows) = Grid();
    var seen = new List<(int Index, string Stored)>();
    grid.EditingControlShowing += (_, e) => {
      var combo = (ComboBox)e.Control;
      combo.SelectedIndexChanged += (_, _) => seen.Add((combo.SelectedIndex, rows[0].Color));
    };

    grid.BeginEdit(0, 0);
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    popup.RaiseMouseDown(10, 27); // choice row 1, Green

    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(new[] { (1, "Red") }), "SelectedIndexChanged comes first, as WinForms' editing control raises it");
      Assert.That(rows[0].Color, Is.EqualTo("Green"));
      Assert.That(grid.EditingControl, Is.Null, "the pick ends the edit");
    });
  }

  [Test]
  public void Setting_the_formatted_value_picks_that_choice() {
    var (grid, _, _, rows) = Grid();
    grid.BeginEdit(0, 0);
    var editor = (IDataGridViewEditingControl)grid.EditingControl!;

    editor.EditingControlFormattedValue = "Blue";

    Assert.Multiple(() => {
      Assert.That(editor.EditingControlValueChanged, Is.True);
      Assert.That(grid.IsCurrentCellDirty, Is.True, "the grid sees the change too");
      Assert.That(editor.GetEditingControlFormattedValue(DataGridViewDataErrorContexts.Formatting), Is.EqualTo("Blue"));
    });

    grid.CommitEdit();
    Assert.That(rows[0].Color, Is.EqualTo("Blue"), "a commit stores what the control selects");
  }
}
