using System.ComponentModel;
using System.Data;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="DataGridView.AutoGenerateColumns"/> (#449), with WinForms' rules: a column per field of the items in
/// declaration order, headed with its <c>[DisplayName]</c>, none for a <c>[Browsable(false)]</c> or list-valued field,
/// a check box column for <c>bool</c> and <c>CheckState</c>, and none for a field a column of the grid's own binds.
/// </summary>
[TestFixture]
internal sealed class DataGridViewAutoGenerateColumnsTests {
  private static string[] Names(DataGridView grid) => [.. Enumerable.Range(0, grid.Columns.Count).Select(i => grid.Columns[i].Name)];

  [Test]
  public void It_is_on_by_default() => Assert.That(new DataGridView().AutoGenerateColumns, Is.True);

  [Test]
  public void Bindable_items_get_a_column_per_field_in_declaration_order() {
    var grid = new DataGridView { DataSource = new[] { new GeneratedRow { Id = 7, Name = "Ada", Active = true } } };

    Assert.Multiple(() => {
      Assert.That(Names(grid), Is.EqualTo(new[] { "Id", "Name", "Active", "Maybe", "State", "Created" }), "Hidden and Tags get none");
      Assert.That(grid.Columns["Name"]!.HeaderText, Is.EqualTo("Full name"), "[DisplayName]");
      Assert.That(grid.Columns["Id"]!.HeaderText, Is.EqualTo("Id"));
      Assert.That(grid.Columns["Id"]!.DataPropertyName, Is.EqualTo("Id"));
      Assert.That(grid.Columns["Id"]!.ValueType, Is.EqualTo(typeof(int)));
      Assert.That(grid.Columns["Active"]!.Kind, Is.EqualTo(DataGridViewColumnKind.Check));
      Assert.That(grid.Columns["Active"]!.ThreeState, Is.False);
      Assert.That(grid.Columns["State"]!.Kind, Is.EqualTo(DataGridViewColumnKind.Check));
      Assert.That(grid.Columns["State"]!.ThreeState, Is.True);
      Assert.That(grid.Columns["Maybe"]!.Kind, Is.EqualTo(DataGridViewColumnKind.Text), "bool? is a text column in WinForms");
      Assert.That(grid.Columns["Created"]!.ReadOnly, Is.True, "a read-only property");
      Assert.That(grid.Columns["Name"]!.ReadOnly, Is.False);
      Assert.That(grid[0, 0].Value, Is.EqualTo(7));
      Assert.That(grid[1, 0].Value, Is.EqualTo("Ada"));
    });
  }

  [Test]
  public void A_field_a_column_of_its_own_binds_gets_no_second_column() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Who") { DataPropertyName = "name" });
    grid.Columns.Add(new DataGridViewColumn("Note"));
    grid.DataSource = new[] { new GeneratedRow { Name = "Ada" } };

    Assert.That(Names(grid).Select(static n => n.Length == 0 ? "-" : n), Is.EqualTo(new[] { "-", "-", "Id", "Active", "Maybe", "State", "Created" }),
      "the own columns first, matched case-insensitively");
  }

  [Test]
  public void A_column_bound_after_the_columns_were_generated_takes_the_place_of_the_generated_one() {
    var grid = new DataGridView();
    var own = new DataGridViewColumn("Who");
    grid.Columns.Add(own);
    grid.DataSource = new[] { new GeneratedOther { Title = "x" } };
    var before = grid.Columns.Count;

    own.DataPropertyName = "Title";

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(2));
      Assert.That(grid.Columns.Count, Is.EqualTo(1));
      Assert.That(grid[0, 0].Value, Is.EqualTo("x"));
    });
  }

  [Test]
  public void A_new_data_source_replaces_the_generated_columns_and_an_emptied_list_keeps_them() {
    var grid = new DataGridView();
    grid.Columns.Add(new DataGridViewColumn("Own"));
    var source = new BindingSource { DataSource = new List<GeneratedRow> { new() } };
    grid.DataSource = source;
    var before = grid.Columns.Count;

    source.Clear();
    var afterClear = grid.Columns.Count;
    grid.DataSource = new[] { new GeneratedOther { Title = "x" } };

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(7));
      Assert.That(afterClear, Is.EqualTo(7), "no items to read the fields from: the columns stay");
      Assert.That(Names(grid), Is.EqualTo(new[] { "", "Title" }));
    });
  }

  [Test]
  public void A_binding_source_filled_after_binding_generates_its_columns_then() {
    var source = new BindingSource { DataSource = new List<GeneratedOther>() };
    var grid = new DataGridView { DataSource = source };
    var before = grid.Columns.Count;

    source.Add(new GeneratedOther { Title = "x" });

    Assert.Multiple(() => {
      Assert.That(before, Is.Zero);
      Assert.That(Names(grid), Is.EqualTo(new[] { "Title" }));
    });
  }

  [Test]
  public void Turned_off_it_makes_no_columns_and_keeps_those_it_made() {
    var off = new DataGridView { AutoGenerateColumns = false, DataSource = new[] { new GeneratedOther() } };
    var on = new DataGridView { DataSource = new[] { new GeneratedOther() } };
    on.AutoGenerateColumns = false;
    on.DataSource = new[] { new GeneratedRow() };

    Assert.Multiple(() => {
      Assert.That(off.Columns.Count, Is.Zero);
      Assert.That(Names(on), Is.EqualTo(new[] { "Title" }));
    });
  }

  [Test]
  public void Turned_on_again_it_generates_for_the_bound_source() {
    var grid = new DataGridView { AutoGenerateColumns = false, DataSource = new[] { new GeneratedOther() } };
    grid.AutoGenerateColumns = true;

    Assert.That(Names(grid), Is.EqualTo(new[] { "Title" }));
  }

  [Test]
  public void The_columns_of_an_empty_typed_list_come_from_its_type() {
    var grid = new DataGridView { DataSource = new List<GeneratedOther>() };
    grid.GenerateColumnsFor<GeneratedOther>();

    Assert.That(Names(grid), Is.EqualTo(new[] { "Title" }));
  }

  [Test]
  public void A_DataTable_gets_a_column_per_data_column_and_edits_its_rows() {
    var table = new DataTable();
    table.Columns.Add("Name", typeof(string));
    table.Columns.Add("Age", typeof(int)).ReadOnly = true;
    table.Columns.Add("Member", typeof(bool));
    table.Rows.Add("Ada", 36, true);
    var grid = new DataGridView { DataSource = table };

    grid.Columns["Name"]!.TextSetter!(grid.Items[0], "Grace");

    Assert.Multiple(() => {
      Assert.That(Names(grid), Is.EqualTo(new[] { "Name", "Age", "Member" }));
      Assert.That(grid.Columns["Age"]!.ReadOnly, Is.True);
      Assert.That(grid.Columns["Age"]!.ValueType, Is.EqualTo(typeof(int)));
      Assert.That(grid.Columns["Member"]!.Kind, Is.EqualTo(DataGridViewColumnKind.Check));
      Assert.That(grid[1, 0].Value, Is.EqualTo(36));
      Assert.That(table.Rows[0]["Name"], Is.EqualTo("Grace"), "written through the row");
    });
  }
}

[Bindable]
internal sealed partial class GeneratedRow {
  public int Id { get; set; }

  [DisplayName("Full name")]
  public string Name { get; set; } = string.Empty;

  public bool Active { get; set; }

  public bool? Maybe { get; set; }

  public CheckState State { get; set; }

  [Browsable(false)]
  public string Hidden { get; set; } = string.Empty;

  public List<string> Tags { get; } = [];

  public DateTime Created { get; } = new(2020, 1, 2);
}

[Bindable]
internal sealed partial class GeneratedOther {
  public string Title { get; set; } = string.Empty;
}
