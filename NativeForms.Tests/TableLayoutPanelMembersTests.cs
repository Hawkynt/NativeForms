using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: the cell members of <c>TableLayoutPanel</c> Windows Forms code places and finds children with.</summary>
[TestFixture]
internal sealed class TableLayoutPanelMembersTests {
  private static TableLayoutPanel Grid(int columns = 2, int rows = 2) {
    var table = new TableLayoutPanel { Bounds = new(0, 0, 200, 100), ColumnCount = columns, RowCount = rows };
    for (var i = 0; i < columns; ++i)
      table.ColumnStyles.Add(new(SizeType.Percent, 100f / columns));
    for (var i = 0; i < rows; ++i)
      table.RowStyles.Add(new(SizeType.Percent, 100f / rows));
    return table;
  }

  [Test]
  public void SetColumn_and_SetRow_pin_both_axes_and_GetColumn_GetRow_read_them_back() {
    var table = Grid();
    var button = new Button();
    table.Controls.Add(new Label());
    table.Controls.Add(button);

    table.SetColumn(button, 1);
    table.SetRow(button, 1);

    Assert.Multiple(() => {
      Assert.That(table.GetColumn(button), Is.EqualTo(1));
      Assert.That(table.GetRow(button), Is.EqualTo(1));
      Assert.That(table.GetCellPosition(button), Is.EqualTo(new TableLayoutPanelCellPosition(1, 1)));
      Assert.That(button.Location, Is.EqualTo(new Point(100, 50)));
      Assert.That(table.GetColumn(new Button()), Is.EqualTo(-1));
      Assert.That(table.GetRow(new Button()), Is.EqualTo(-1));
    });
  }

  [Test]
  public void SetCellPosition_takes_a_cell_position() {
    var table = Grid();
    var button = new Button();
    table.Controls.Add(button);

    table.SetCellPosition(button, new TableLayoutPanelCellPosition(1, 0));

    Assert.That(table.GetPositionFromControl(button), Is.EqualTo(new TableLayoutPanelCellPosition(1, 0)));
  }

  [Test]
  public void A_control_with_only_its_column_set_takes_the_first_free_cell_of_that_column() {
    var table = Grid();
    Button first = new(), second = new(), third = new();
    table.Controls.AddRange(first, second, third);

    table.SetColumn(third, 0);

    Assert.Multiple(() => {
      Assert.That(table.GetPositionFromControl(first), Is.EqualTo(new TableLayoutPanelCellPosition(0, 0)));
      Assert.That(table.GetPositionFromControl(second), Is.EqualTo(new TableLayoutPanelCellPosition(1, 0)));
      Assert.That(table.GetPositionFromControl(third), Is.EqualTo(new TableLayoutPanelCellPosition(0, 1)));
      Assert.That(table.GetColumn(third), Is.Zero);
      Assert.That(table.GetRow(third), Is.EqualTo(-1));
    });
  }

  [Test]
  public void A_control_with_only_its_row_set_takes_the_first_free_cell_of_that_row() {
    var table = Grid();
    Button first = new(), second = new();
    table.Controls.AddRange(first, second);

    table.SetRow(first, 1);

    Assert.Multiple(() => {
      Assert.That(table.GetPositionFromControl(first), Is.EqualTo(new TableLayoutPanelCellPosition(0, 1)));
      Assert.That(table.GetPositionFromControl(second), Is.EqualTo(new TableLayoutPanelCellPosition(0, 0)));
    });
  }

  [Test]
  public void GetPositionFromControl_is_where_an_auto_placed_child_ended_up() {
    var table = Grid();
    Button a = new(), b = new(), c = new();
    table.Controls.AddRange(a, b, c);

    Assert.Multiple(() => {
      Assert.That(table.GetPositionFromControl(c), Is.EqualTo(new TableLayoutPanelCellPosition(0, 1)));
      Assert.That(table.GetCellPosition(c), Is.EqualTo(new TableLayoutPanelCellPosition(-1, -1)), "the assigned cell stays unset");
      Assert.That(table.GetPositionFromControl(new Button()), Is.EqualTo(new TableLayoutPanelCellPosition(-1, -1)));
    });
  }

  [Test]
  public void GetControlFromPosition_finds_the_child_in_a_cell_its_span_covers() {
    var table = Grid();
    Button wide = new(), other = new();
    table.Controls.AddRange(wide, other);
    table.SetColumnSpan(wide, 2);

    Assert.Multiple(() => {
      Assert.That(table.GetControlFromPosition(0, 0), Is.SameAs(wide));
      Assert.That(table.GetControlFromPosition(1, 0), Is.SameAs(wide));
      Assert.That(table.GetControlFromPosition(0, 1), Is.SameAs(other));
      Assert.That(table.GetControlFromPosition(1, 1), Is.Null);
      Assert.That(table.GetControlFromPosition(5, 5), Is.Null);
    });
  }

  [Test]
  public void GetColumnWidths_and_GetRowHeights_are_the_laid_out_tracks() {
    var table = new TableLayoutPanel { Bounds = new(0, 0, 200, 100), ColumnCount = 2, RowCount = 1 };
    table.ColumnStyles.Add(new(SizeType.Absolute, 50));
    table.ColumnStyles.Add(new(SizeType.Percent, 100));
    table.RowStyles.Add(new(SizeType.Percent, 100));
    table.Controls.Add(new Button());

    Assert.Multiple(() => {
      Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 50, 150 }));
      Assert.That(table.GetRowHeights(), Is.EqualTo(new[] { 100 }));
    });
  }

  [Test]
  public void The_tracks_of_an_empty_table_are_there_too() {
    var table = Grid(3, 1);

    Assert.Multiple(() => {
      Assert.That(table.GetColumnWidths(), Has.Length.EqualTo(3));
      Assert.That(table.GetRowHeights(), Has.Length.EqualTo(1));
    });
  }
}
