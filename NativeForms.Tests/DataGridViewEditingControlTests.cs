using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: a text cell edits in a <see cref="DataGridViewTextBoxEditingControl"/>, WinForms'
/// <see cref="IDataGridViewEditingControl"/> over a <see cref="TextBox"/>.
/// </summary>
[TestFixture]
internal sealed class DataGridViewEditingControlTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
  }

  private static DataGridView Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 220, 110), ShowRowHeaders = false, ColumnHeaderHeight = 22, RowHeight = 22 };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) { TextSetter = static (o, v) => ((Row)o!).Name = v });
    grid.DataSource = new List<Row> { new() { Name = "Alice" }, new() { Name = "Bob" } };
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  [Test]
  public void A_text_cell_edits_in_the_text_box_editing_control() {
    var grid = Grid();
    Control? shown = null;
    grid.EditingControlShowing += (_, e) => shown = e.Control;

    grid.BeginEdit(1, 0);
    var editor = grid.EditingControl as DataGridViewTextBoxEditingControl;

    Assert.Multiple(() => {
      Assert.That(editor, Is.Not.Null);
      Assert.That(shown, Is.SameAs(editor), "EditingControlShowing hands it out");
      Assert.That(editor!.EditingControlDataGridView, Is.SameAs(grid));
      Assert.That(editor.EditingControlRowIndex, Is.EqualTo(1));
      Assert.That(editor.EditingControlFormattedValue, Is.EqualTo("Bob"));
      Assert.That(editor.EditingControlValueChanged, Is.False, "nothing typed yet");
      Assert.That(editor, Is.InstanceOf<IDataGridViewEditingControl>());
    });
  }

  [Test]
  public void Typing_marks_the_value_changed_and_the_formatted_value_is_the_text() {
    var grid = Grid();
    grid.BeginEdit(0, 0);
    var editor = (IDataGridViewEditingControl)grid.EditingControl!;

    editor.EditingControlFormattedValue = "Alicia";

    Assert.Multiple(() => {
      Assert.That(editor.EditingControlValueChanged, Is.True);
      Assert.That(grid.IsCurrentCellDirty, Is.True, "the grid sees the change too");
      Assert.That(editor.GetEditingControlFormattedValue(DataGridViewDataErrorContexts.Formatting), Is.EqualTo("Alicia"));
    });

    grid.CommitEdit();
    Assert.That(grid[0, 0].Value, Is.EqualTo("Alicia"));
  }

  [Test]
  public void PrepareEditingControlForEdit_selects_all_or_puts_the_caret_at_the_end() {
    var grid = Grid();
    grid.BeginEdit(0, 0);
    var editor = (DataGridViewTextBoxEditingControl)grid.EditingControl!;

    editor.PrepareEditingControlForEdit(selectAll: true);
    var all = (editor.SelectionStart, editor.SelectionLength);
    editor.PrepareEditingControlForEdit(selectAll: false);

    Assert.Multiple(() => {
      Assert.That(all, Is.EqualTo((0, 5)));
      Assert.That((editor.SelectionStart, editor.SelectionLength), Is.EqualTo((5, 0)));
    });
  }
}
