namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #449: a grid bound to a <see cref="BindingSource"/> follows its list, as a WinForms grid does, so the designer's
/// <c>grid.DataSource = bindingSource</c> before the form's code fills the binding source still shows the rows.
/// </summary>
[TestFixture]
internal sealed class DataGridViewBindingSourceFollowTests {
  private sealed class Person(string name) {
    public string Name { get; set; } = name;
  }

  private static DataGridView MakeGrid(BindingSource source) {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.DataSource = source;
    return grid;
  }

  [Test]
  public void Given_a_binding_source_filled_later_Then_the_grid_shows_its_items() {
    var source = new BindingSource();
    var grid = MakeGrid(source);

    source.DataSource = new List<Person> { new("Ada"), new("Grace") };

    Assert.That(grid.Items, Has.Count.EqualTo(2));
  }

  [Test]
  public void Items_the_binding_source_adds_and_removes_reach_the_grid() {
    var source = new BindingSource { DataSource = new List<Person> { new("Ada") } };
    var grid = MakeGrid(source);

    source.Add(new Person("Grace"));
    Assert.That(grid.Items, Has.Count.EqualTo(2));

    source.RemoveAt(0);
    Assert.That(grid[0, 0].Value, Is.EqualTo("Grace"));
  }

  [Test]
  public void Removing_a_row_through_the_grid_removes_it_once() {
    var people = new List<Person> { new("Ada"), new("Grace"), new("Linus") };
    var source = new BindingSource { DataSource = people };
    var grid = MakeGrid(source);

    grid.Rows.RemoveAt(0);

    Assert.Multiple(() => {
      Assert.That(people.Select(static p => p.Name), Is.EqualTo(new[] { "Grace", "Linus" }));
      Assert.That(grid.Items, Has.Count.EqualTo(2));
      Assert.That(grid[0, 0].Value, Is.EqualTo("Grace"));
    });
  }

  [Test]
  public void A_replaced_data_source_is_no_longer_followed() {
    var source = new BindingSource { DataSource = new List<Person> { new("Ada") } };
    var grid = MakeGrid(source);

    grid.DataSource = new List<Person> { new("Linus") };
    source.Add(new Person("Grace"));

    Assert.That(grid.Items, Has.Count.EqualTo(1));
  }
}
