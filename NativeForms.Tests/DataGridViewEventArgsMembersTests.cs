using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: the last WinForms grid members with a NativeForms counterpart — a row event's <c>Row</c>, the validating
/// cell's <c>FormattedValue</c>, a style's <c>IsFormatProviderDefault</c> and the cell collection's queries.
/// </summary>
[TestFixture]
internal sealed class DataGridViewEventArgsMembersTests {
  private static DataGridView Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200) }.Classic();
    grid.Columns.Add(new DataGridViewColumn("A") { Width = 80 });
    grid.Columns.Add(new DataGridViewColumn("B") { Width = 60 });
    grid.Rows.Add("a0", "b0");
    grid.Rows.Add("a1", "b1");
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  [Test]
  public void A_row_event_carries_the_row_view() {
    var grid = Grid();
    DataGridViewRow? row = null;
    grid.RowHeightChanged += (_, e) => row = e.Row;

    grid.Rows[1].Height = 30;

    Assert.That(row, Is.EqualTo(grid.Rows[1]));
  }

  [Test]
  public void Row_event_arguments_made_from_a_row_take_its_index_and_item() {
    var grid = Grid();
    var args = new DataGridViewRowEventArgs(grid.Rows[1]);

    Assert.Multiple(() => {
      Assert.That(args.Row, Is.EqualTo(grid.Rows[1]));
      Assert.That(args.RowIndex, Is.EqualTo(1));
      Assert.That(args.Item, Is.SameAs(grid.Items[1]));
      Assert.That(new DataGridViewRowEventArgs(0, null).Row, Is.Null);
    });
  }

  [Test]
  public void The_validating_cell_value_is_its_formatted_value() {
    var args = new DataGridViewCellValidatingEventArgs(0, 1, "text");

    Assert.That(args.FormattedValue, Is.EqualTo("text"));
  }

  [Test]
  public void A_style_without_a_format_provider_has_the_default_one() {
    var style = new DataGridViewCellStyle();
    var withProvider = new DataGridViewCellStyle { FormatProvider = System.Globalization.CultureInfo.InvariantCulture };

    Assert.Multiple(() => {
      Assert.That(style.IsFormatProviderDefault, Is.True);
      Assert.That(withProvider.IsFormatProviderDefault, Is.False);
    });
  }

  [Test]
  public void The_cell_collection_finds_and_copies_its_cells() {
    var grid = Grid();
    var cells = grid.Rows[1].Cells;
    var copy = new DataGridViewCell[3];

    cells.CopyTo(copy, 1);

    Assert.Multiple(() => {
      Assert.That(cells.Contains(grid[1, 1]), Is.True);
      Assert.That(cells.Contains(grid[1, 0]), Is.False);
      Assert.That(cells.IndexOf(grid[1, 1]), Is.EqualTo(1));
      Assert.That(cells.IndexOf(grid[0, 0]), Is.EqualTo(-1));
      Assert.That(copy[0], Is.Null);
      Assert.That(copy[1], Is.EqualTo(grid[0, 1]));
      Assert.That(copy[2], Is.EqualTo(grid[1, 1]));
    });
  }
}
