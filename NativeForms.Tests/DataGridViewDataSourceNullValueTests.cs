using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: <see cref="DataGridViewCellStyle.DataSourceNullValue"/> — what an edit that leaves a cell empty (its text equal
/// to the style's <see cref="DataGridViewCellStyle.NullValue"/>) stores, as in WinForms.
/// </summary>
[TestFixture]
internal sealed class DataGridViewDataSourceNullValueTests {
  private sealed class Measure {
    public object? Count = 3;
    public string? Note = "kept";
  }

  private static DataGridView Grid(out List<Measure> rows) {
    rows = [new()];
    var grid = new DataGridView { Bounds = new(0, 0, 220, 110), ShowRowHeaders = false, ColumnHeaderHeight = 22, RowHeight = 22 };
    grid.Columns.Add(new DataGridViewColumn("Count", static o => ((Measure)o!).Count) {
      ValueType = typeof(int),
      ValueSetter = static (o, value) => ((Measure)o!).Count = value,
    });
    grid.Columns.Add(new DataGridViewColumn("Note", static o => ((Measure)o!).Note) {
      ValueType = typeof(string),
      ValueSetter = static (o, value) => ((Measure)o!).Note = (string?)value,
    });
    grid.DataSource = rows;
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  private static void Type(DataGridView grid, int column, string text) {
    grid.BeginEdit(0, column);
    grid.EditingControl!.Text = text;
    grid.CommitEdit();
  }

  [Test]
  public void Unset_it_reads_DBNull_and_an_emptied_cell_stores_the_types_null() {
    var grid = Grid(out var rows);

    Type(grid, 0, string.Empty);
    Type(grid, 1, string.Empty);

    Assert.Multiple(() => {
      Assert.That(default(DataGridViewCellStyle).DataSourceNullValue, Is.SameAs(DBNull.Value), "WinForms' default");
      Assert.That(default(DataGridViewCellStyle).IsDataSourceNullValueDefault, Is.True);
      Assert.That(rows[0].Count, Is.SameAs(DBNull.Value), "a value type stores DBNull");
      Assert.That(rows[0].Note, Is.Null, "a reference type stores null");
    });
  }

  [Test]
  public void Set_it_is_what_an_emptied_cell_stores() {
    var grid = Grid(out var rows);
    grid.Columns[0].DefaultCellStyle = grid.Columns[0].DefaultCellStyle with { DataSourceNullValue = 0 };
    grid.DefaultCellStyle = grid.DefaultCellStyle with { DataSourceNullValue = "(none)" };

    Type(grid, 0, string.Empty);
    Type(grid, 1, string.Empty);

    Assert.Multiple(() => {
      Assert.That(rows[0].Count, Is.EqualTo(0), "the column's own");
      Assert.That(rows[0].Note, Is.EqualTo("(none)"), "inherited from the grid");
    });
  }

  [Test]
  public void An_explicit_null_is_set_and_inherits_like_any_other_value() {
    var style = new DataGridViewCellStyle { DataSourceNullValue = null };
    var inherited = default(DataGridViewCellStyle).InheritFrom(style);

    Assert.Multiple(() => {
      Assert.That(style.IsDataSourceNullValueDefault, Is.False);
      Assert.That(style.DataSourceNullValue, Is.Null);
      Assert.That(inherited.DataSourceNullValue, Is.Null);
      Assert.That(style, Is.Not.EqualTo(default(DataGridViewCellStyle)));
      Assert.That(style.ToString(), Does.Contain("DataSourceNullValue=null"));
      Assert.That(new DataGridViewCellStyle { DataSourceNullValue = DBNull.Value }.IsDataSourceNullValueDefault, Is.True, "DBNull is the default");
    });
  }

  [Test]
  public void It_matches_where_the_cell_shows_its_NullValue() {
    var grid = Grid(out var rows);
    grid.Columns[0].DefaultCellStyle = grid.Columns[0].DefaultCellStyle with { NullValue = "-", DataSourceNullValue = -1 };

    Type(grid, 0, "-");

    Assert.That(rows[0].Count, Is.EqualTo(-1), "the text that shows null stores the data source's null");
  }
}
