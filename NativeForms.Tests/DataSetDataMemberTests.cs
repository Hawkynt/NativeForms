using System.Data;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #626: a <c>DataMember</c> over a <see cref="DataSet"/> names one of its tables, and over a table's rows one of its
/// relations. The names resolve through the list's <see cref="System.ComponentModel.ITypedList"/> descriptors, which
/// the data set writes itself, so the toolkit finds the table without reflection and without referencing System.Data.
/// </summary>
[TestFixture]
internal sealed class DataSetDataMemberTests {
  private static DataSet Menu() {
    var set = new DataSet();
    var menu = set.Tables.Add("Menu");
    menu.Columns.Add("Id", typeof(int));
    menu.Columns.Add("Beverages");
    menu.Rows.Add(1, "coffee");
    menu.Rows.Add(2, "tea");
    menu.Rows.Add(3, "milk");
    var sizes = set.Tables.Add("Sizes");
    sizes.Columns.Add("MenuId", typeof(int));
    sizes.Columns.Add("Size");
    sizes.Rows.Add(1, "small");
    sizes.Rows.Add(1, "large");
    sizes.Rows.Add(2, "mug");
    set.Relations.Add("MenuSizes", menu.Columns["Id"]!, sizes.Columns["MenuId"]!);
    return set;
  }

  private static string? Column(object? row, string name) => (row as DataRowView)?[name] as string;

  [Test]
  public void A_binding_sources_DataMember_picks_the_DataSets_table() {
    var set = Menu();
    var errors = 0;
    var source = new BindingSource();
    source.DataError += (_, _) => ++errors;

    source.DataSource = set;
    source.DataMember = "Menu";

    Assert.Multiple(() => {
      Assert.That(errors, Is.Zero);
      Assert.That(source, Has.Count.EqualTo(3));
      Assert.That(Column(source.Current, "Beverages"), Is.EqualTo("coffee"));
    });
  }

  [Test]
  public void The_table_name_matches_ignoring_case_and_follows_the_table() {
    var set = Menu();
    var source = new BindingSource(set, "menu");

    set.Tables["Menu"]!.Rows.Add(4, "juice");

    Assert.That(source, Has.Count.EqualTo(4), "the table's own view, which reports its changes");
  }

  [Test]
  public void A_name_the_DataSet_does_not_have_raises_DataError() {
    var errors = 0;
    var source = new BindingSource();
    source.DataError += (_, _) => ++errors;

    source.DataSource = Menu();
    source.DataMember = "Drinks";

    Assert.Multiple(() => {
      Assert.That(errors, Is.EqualTo(1));
      Assert.That(source, Is.Empty);
    });
  }

  [Test]
  public void A_detail_source_follows_the_relation_of_the_masters_current_row() {
    var set = Menu();
    var master = new BindingSource(set, "Menu");
    var detail = new BindingSource(master, "MenuSizes");

    Assert.That(detail.Cast<object>().Select(r => Column(r, "Size")), Is.EqualTo(new[] { "small", "large" }));

    master.MoveNext();

    Assert.That(detail.Cast<object>().Select(r => Column(r, "Size")), Is.EqualTo(new[] { "mug" }));
  }

  [Test]
  public void A_grid_shows_the_table_its_DataMember_names_with_its_columns() {
    var grid = new DataGridView();

    grid.DataSource = Menu();
    grid.DataMember = "Menu";

    Assert.Multiple(() => {
      Assert.That(grid.Items, Has.Count.EqualTo(3));
      Assert.That(grid.Columns.Select(c => c.Name), Is.EqualTo(new[] { "Id", "Beverages" }), "generated from the table's columns");
    });
  }

  [Test]
  public void A_grid_takes_any_object_as_its_data_source_as_WinForms_code_assigns_it() {
    object source = new BindingSource(Menu(), "Menu");
    var grid = new DataGridView();

    grid.DataSource = source;

    Assert.Multiple(() => {
      Assert.That(grid.DataSource, Is.SameAs(source));
      Assert.That(grid.Items, Has.Count.EqualTo(3));
      Assert.That(grid.Columns.Select(c => c.Name), Is.EqualTo(new[] { "Id", "Beverages" }), "the columns of the table the binding source shows");
    });
  }

  [Test]
  public void A_text_box_bound_through_the_source_shows_the_current_rows_column() {
    var source = new BindingSource { DataSource = Menu(), DataMember = "Menu" };
    var box = new TextBox();
    var form = new Form();
    form.Controls.Add(box);

    // As the importer converts textBox1.DataBindings.Add("Text", bindingSource1, "Beverages", …).
    box.DataBindings.Add(new Binding("Text", source, "Beverages", true, DataSourceUpdateMode.OnPropertyChanged) {
      MemberPath = [BindableMember.Create("Beverages", static (DataRowView o) => o["Beverages"], static (o, v) => o["Beverages"] = v)],
    });
    source.MoveNext();

    Assert.That(box.Text, Is.EqualTo("tea"));
  }
}
