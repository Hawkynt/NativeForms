using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="DataGridView.Columns"/> as a <see cref="DataGridViewColumnCollection"/> (#449): the list it always was,
/// plus the Windows Forms lookups by <see cref="DataGridViewColumn.Name"/> and <c>Add(name, headerText)</c>.
/// </summary>
[TestFixture]
internal sealed class DataGridViewColumnCollectionTests {
  private static DataGridView Grid() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Name") { Name = "colName" });
    grid.Columns.Add(new DataGridViewColumn("Age") { Name = "colAge" });
    return grid;
  }

  [Test]
  public void Given_named_columns_When_one_is_looked_up_by_name_Then_the_name_matches_regardless_of_case() {
    var grid = Grid();

    Assert.Multiple(() => {
      Assert.That(grid.Columns["colAge"]!.HeaderText, Is.EqualTo("Age"));
      Assert.That(grid.Columns["COLNAME"], Is.SameAs(grid.Columns[0]));
      Assert.That(grid.Columns["missing"], Is.Null, "WinForms returns null for an unknown name");
      Assert.That(grid.Columns.Contains("colage"), Is.True);
      Assert.That(grid.Columns.Contains("missing"), Is.False);
      Assert.That(grid.Columns["colAge"]!.Index, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_name_and_header_When_a_column_is_added_Then_it_is_an_unbound_column_and_its_index_comes_back() {
    var grid = Grid();

    var index = grid.Columns.Add("colCity", "City");
    grid.Rows.Add("Alice", 30, "Bern");

    Assert.Multiple(() => {
      Assert.That(index, Is.EqualTo(2));
      Assert.That(grid.Columns[2].Name, Is.EqualTo("colCity"));
      Assert.That(grid.Columns[2].HeaderText, Is.EqualTo("City"));
      Assert.That(grid["colCity", 0].Value, Is.EqualTo("Bern"));
      Assert.That(grid.Columns.Add(new DataGridViewColumn("Zip")), Is.EqualTo(3));
    });
  }

  [Test]
  public void Given_a_name_When_its_column_is_removed_Then_it_goes_and_an_unknown_name_throws_as_in_WinForms() {
    var grid = Grid();

    grid.Columns.Remove("colName");
    var e = Assert.Throws<ArgumentException>(() => grid.Columns.Remove("missing"));

    Assert.Multiple(() => {
      Assert.That(grid.Columns.Select(static c => c.Name), Is.EqualTo(new[] { "colAge" }));
      Assert.That(e!.Message, Does.StartWith("Column named missing cannot be found."));
    });
  }

  [Test]
  public void Given_the_collection_When_it_is_used_as_a_list_Then_it_behaves_as_one() {
    var grid = Grid();
    IList<DataGridViewColumn> list = grid.Columns;
    var city = new DataGridViewColumn("City");

    list.Insert(1, city);
    grid.Columns.AddRange(new DataGridViewColumn("Zip"));

    Assert.Multiple(() => {
      Assert.That(list.IndexOf(city), Is.EqualTo(1));
      Assert.That(grid.Columns.Contains(city), Is.True);
      Assert.That(list.Count, Is.EqualTo(4));
      Assert.That(city.DataGridView, Is.SameAs(grid));
      Assert.That(grid.Columns.Remove(city), Is.True);
      Assert.That((city.Index, city.DataGridView), Is.EqualTo((-1, (DataGridView?)null)), "a removed column belongs to no grid");
      Assert.That(grid.Columns.Count, Is.EqualTo(3));
    });

    grid.Columns.RemoveAt(0);
    grid.Columns[0] = city;
    var seen = new List<string>();
    foreach (var column in grid.Columns)
      seen.Add(column.HeaderText);

    Assert.That(seen, Is.EqualTo(new[] { "City", "Zip" }));

    grid.Columns.Clear();

    Assert.That(grid.Columns, Is.Empty);
  }

  [Test]
  public void Given_a_null_column_When_it_is_added_Then_it_throws() {
    var grid = Grid();

    Assert.Throws<ArgumentNullException>(() => grid.Columns.Add((DataGridViewColumn)null!));
  }
}
