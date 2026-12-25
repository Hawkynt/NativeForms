using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #449: a designer grid column's <c>DataPropertyName</c> becomes a compiled selector, and a setter for edits, over
/// the item type the grid is bound to (a typed <c>BindingSource</c>, a <c>List&lt;T&gt;</c>, a <c>DataTable</c> by column
/// name), as list controls bind with compiled members (#624); without a known item type it stays, resolved through the
/// items' <c>[Bindable]</c> lookup, and is reported with the reason.
/// </summary>
[TestFixture]
internal sealed class BoundColumnImportTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.customers = new System.Windows.Forms.BindingSource(this.components);
        this.grid = new System.Windows.Forms.DataGridView();
        this.idColumn = new System.Windows.Forms.DataGridViewTextBoxColumn();
        this.nameColumn = new System.Windows.Forms.DataGridViewTextBoxColumn();
        this.activeColumn = new System.Windows.Forms.DataGridViewCheckBoxColumn();
        this.joinedColumn = new System.Windows.Forms.DataGridViewTextBoxColumn();
        ((System.ComponentModel.ISupportInitialize)(this.customers)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
        this.SuspendLayout();
        this.customers.DataSource = typeof(Store.Customer);
        this.grid.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { this.idColumn, this.nameColumn, this.activeColumn, this.joinedColumn });
        this.grid.DataSource = this.customers;
        this.grid.Name = "grid";
        this.idColumn.DataPropertyName = "Id";
        this.idColumn.HeaderText = "Id";
        this.idColumn.Name = "idColumn";
        this.nameColumn.DataPropertyName = "Name";
        this.nameColumn.HeaderText = "Name";
        this.nameColumn.Name = "nameColumn";
        this.activeColumn.DataPropertyName = "Active";
        this.activeColumn.HeaderText = "Active";
        this.activeColumn.Name = "activeColumn";
        this.joinedColumn.DataPropertyName = "Joined";
        this.joinedColumn.HeaderText = "Joined";
        this.joinedColumn.Name = "joinedColumn";
        this.Controls.Add(this.grid);
        ((System.ComponentModel.ISupportInitialize)(this.customers)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.BindingSource customers;
      private System.Windows.Forms.DataGridView grid;
      private System.Windows.Forms.DataGridViewTextBoxColumn idColumn;
      private System.Windows.Forms.DataGridViewTextBoxColumn nameColumn;
      private System.Windows.Forms.DataGridViewCheckBoxColumn activeColumn;
      private System.Windows.Forms.DataGridViewTextBoxColumn joinedColumn;
    }
    """;

  private const string Code = """
    using System;
    using System.Collections.Generic;
    using System.Windows.Forms;
    namespace Store;
    public class Customer {
      public int Id { get; set; }
      public string Name { get; set; } = "";
      public bool Active { get; set; }
      public DateTime Joined { get; } = new(2020, 1, 2);
    }
    public partial class Shop : Form {
      public Shop() {
        InitializeComponent();
        customers.DataSource = new List<Customer> { new() { Id = 1, Name = "Ada", Active = true }, new() { Id = 2, Name = "Grace" } };
      }
    }
    """;

  private static WinFormsConversionResult Convert(string designer = Designer, string code = Code)
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = designer, ["Shop.cs"] = code },
      referenceDirectory: WinFormsReference.Instance.Folder);

  [Test]
  public void DataPropertyName_over_a_known_item_type_becomes_a_typed_selector_and_setter() {
    var result = Convert();
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.nameColumn.DataPropertyName = \"Name\";"), "kept, so generated columns leave the field out");
      Assert.That(designer, Does.Contain("this.nameColumn.ValueSelector = static item => ((global::Store.Customer)item!).Name;"));
      Assert.That(designer, Does.Contain("this.nameColumn.TextSetter = static (item, text) => ((global::Store.Customer)item!).Name = text;"));
      Assert.That(designer, Does.Contain("this.idColumn.ValueType = typeof(int);"));
      Assert.That(designer, Does.Contain("this.idColumn.ValueSetter = static (item, value) => ((global::Store.Customer)item!).Id = (int)value!;"));
      Assert.That(designer, Does.Contain("this.joinedColumn.ValueSelector = static item => ((global::Store.Customer)item!).Joined;"));
      Assert.That(designer, Does.Contain("this.joinedColumn.ValueSetter = null;").And.Contain("this.joinedColumn.TextSetter = null;"), "a read-only property is display-only");
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item), Has.None.EqualTo("DataPropertyName"),
        result.Report.ToMarkdown());
    });
  }

  [Test]
  public void The_converted_grid_shows_and_stores_through_the_bound_members() {
    var shop = Run(Convert().Files);
    var grid = Field<DataGridView>(shop, "grid");
    var id = Field<DataGridViewColumn>(shop, "idColumn");
    var active = Field<DataGridViewColumn>(shop, "activeColumn");

    Assert.Multiple(() => {
      Assert.That(grid[1, 0].Value, Is.EqualTo("Ada"));
      Assert.That(grid[0, 1].Value, Is.EqualTo(2));
      Assert.That(grid[2, 0].Value, Is.EqualTo(true));
      Assert.That(grid[3, 0].Value, Is.EqualTo(new DateTime(2020, 1, 2)));
    });

    id.ValueSetter!(grid.Items[1], 42);
    active.ValueSetter!(grid.Items[1], true);

    Assert.Multiple(() => {
      Assert.That(grid[0, 1].Value, Is.EqualTo(42));
      Assert.That(grid[2, 1].Value, Is.EqualTo(true));
    });
  }

  [Test]
  public void A_DataTable_row_binds_by_column_name() {
    var designer = Designer
      .Replace("this.customers.DataSource = typeof(Store.Customer);", "", StringComparison.Ordinal)
      .Replace("this.grid.DataSource = this.customers;", "this.grid.DataSource = this.table;", StringComparison.Ordinal)
      .Replace("private System.Windows.Forms.DataGridView grid;", "private System.Windows.Forms.DataGridView grid;\n  private System.Data.DataTable table = new();", StringComparison.Ordinal);
    var result = Convert(designer, Code.Replace("customers.DataSource = new List<Customer>", "_ = new List<Customer>", StringComparison.Ordinal));
    var converted = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(converted, Does.Contain("this.nameColumn.ValueSelector = static item => item switch { global::System.Data.DataRowView __view => __view[\"Name\"], global::System.Data.DataRow __row => __row[\"Name\"], _ => null };"), converted);
      Assert.That(converted, Does.Contain("this.nameColumn.ValueSetter = static (item, value) => { if (item is global::System.Data.DataRowView __view) __view[\"Name\"] = value ?? global::System.DBNull.Value; else if (item is global::System.Data.DataRow __row) __row[\"Name\"] = value ?? global::System.DBNull.Value; };"));
      Assert.That(converted, Does.Contain("this.nameColumn.TextSetter = static (item, text) => { if (item is global::System.Data.DataRowView __view) __view[\"Name\"] = text; else if (item is global::System.Data.DataRow __row) __row[\"Name\"] = text; };"));
    });
  }

  [Test]
  public void Without_a_known_item_type_DataPropertyName_is_reported_with_the_reason() {
    var designer = Designer.Replace("this.grid.DataSource = this.customers;", "", StringComparison.Ordinal);
    var result = Convert(designer);

    Assert.Multiple(() => {
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item == "DataPropertyName").Select(i => i.Detail),
        Has.Some.Contains("item type of this.grid is not known here"), result.Report.ToMarkdown());
      Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.nameColumn.DataPropertyName = \"Name\";"), "kept, to resolve through the [Bindable] lookup");
    });
    WinFormsConversionTests.Compile(result.Files);
  }

  [Test]
  public void An_unknown_member_of_a_known_item_type_is_reported() {
    var result = Convert(Designer.Replace("this.nameColumn.DataPropertyName = \"Name\";", "this.nameColumn.DataPropertyName = \"Nmae\";", StringComparison.Ordinal));

    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Detail),
      Has.Some.Contains("no public readable property \"Nmae\""), result.Report.ToMarkdown());
  }

  // --- AutoGenerateColumns ------------------------------------------------------------------------

  [Test]
  public void A_grid_over_a_known_item_class_generates_its_columns_from_the_bindable_member_list() {
    var result = Convert();
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.grid.DataSource = this.customers;\n").Or.Contain("this.grid.DataSource = this.customers;\r\n"));
      Assert.That(designer, Does.Contain("this.grid.GenerateColumnsFor<global::Store.Customer>();"), designer);
      Assert.That(result.Files["Shop.cs"], Does.Contain("[global::Hawkynt.NativeForms.Bindable]"), "the item class gets the member list");
    });
  }

  [Test]
  public void The_converted_grid_generates_no_column_for_a_field_a_designer_column_binds() {
    var designer = Designer.Replace("this.joinedColumn.DataPropertyName = \"Joined\";", "", StringComparison.Ordinal);
    var shop = Run(Convert(designer).Files);
    var grid = Field<DataGridView>(shop, "grid");

    Assert.Multiple(() => {
      Assert.That(grid.Columns.Count, Is.EqualTo(5), "the four designer columns and one for Joined, which none binds");
      Assert.That(grid.Columns[4].Name, Is.EqualTo("Joined"));
      Assert.That(grid[4, 0].Value, Is.EqualTo(new DateTime(2020, 1, 2)));
    });
  }

  [Test]
  public void A_grid_that_does_not_generate_columns_is_left_alone() {
    var result = Convert(Designer.Replace("this.grid.Name = \"grid\";", "this.grid.AutoGenerateColumns = false;\n        this.grid.Name = \"grid\";", StringComparison.Ordinal));

    Assert.Multiple(() => {
      Assert.That(result.Files["Shop.Designer.cs"], Does.Not.Contain("GenerateColumnsFor"));
      Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.grid.AutoGenerateColumns = false;"));
    });
  }

  [Test]
  public void A_grid_over_an_unknown_item_type_is_reported_for_its_generated_columns() {
    var designer = Designer.Replace("this.grid.DataSource = this.customers;", "this.grid.DataSource = Load();", StringComparison.Ordinal);
    var code = Code.Replace("public Shop() {", "private static System.Collections.IList Load() => new System.Collections.ArrayList();\n      public Shop() {", StringComparison.Ordinal);
    var result = Convert(designer, code);

    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item == "AutoGenerateColumns").Select(i => i.Detail),
      Has.Some.Contains("item type of this.grid is not known here"), result.Report.ToMarkdown());
  }

  // --- Combo box column choices ----------------------------------------------------------------

  private const string ComboDesigner = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.orders = new System.Windows.Forms.BindingSource(this.components);
        this.statuses = new System.Windows.Forms.BindingSource(this.components);
        this.grid = new System.Windows.Forms.DataGridView();
        this.statusColumn = new System.Windows.Forms.DataGridViewComboBoxColumn();
        this.colorColumn = new System.Windows.Forms.DataGridViewComboBoxColumn();
        this.orders.DataSource = typeof(Store.Order);
        this.statuses.DataSource = typeof(Store.Status);
        this.grid.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { this.statusColumn, this.colorColumn });
        this.grid.DataSource = this.orders;
        this.statusColumn.DataPropertyName = "StatusId";
        this.statusColumn.DataSource = this.statuses;
        this.statusColumn.DisplayMember = "Name";
        this.statusColumn.ValueMember = "Id";
        this.statusColumn.Name = "statusColumn";
        this.colorColumn.DataPropertyName = "Color";
        this.colorColumn.Items.AddRange(new object[] { "Red", "Green" });
        this.colorColumn.Name = "colorColumn";
        this.Controls.Add(this.grid);
      }
      private System.Windows.Forms.BindingSource orders;
      private System.Windows.Forms.BindingSource statuses;
      private System.Windows.Forms.DataGridView grid;
      private System.Windows.Forms.DataGridViewComboBoxColumn statusColumn;
      private System.Windows.Forms.DataGridViewComboBoxColumn colorColumn;
    }
    """;

  private const string ComboCode = """
    using System.Collections.Generic;
    using System.Windows.Forms;
    namespace Store;
    public class Order {
      public int StatusId { get; set; }
      public string Color { get; set; } = "";
    }
    public class Status {
      public int Id { get; set; }
      public string Name { get; set; } = "";
    }
    public partial class Shop : Form {
      public Shop() {
        InitializeComponent();
        statuses.DataSource = new List<Status> { new() { Id = 1, Name = "New" }, new() { Id = 2, Name = "Done" } };
        orders.DataSource = new List<Order> { new() { StatusId = 2, Color = "Red" } };
      }
    }
    """;

  [Test]
  public void A_combo_columns_members_over_a_known_choice_type_become_typed_selectors() {
    var result = Convert(ComboDesigner, ComboCode);
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.statusColumn.ItemDisplaySelector = static item => global::System.Convert.ToString(((global::Store.Status)item!).Name, global::System.Globalization.CultureInfo.CurrentCulture) ?? \"\";"), designer);
      Assert.That(designer, Does.Contain("this.statusColumn.ItemValueSelector = static item => ((global::Store.Status)item!).Id;"));
      Assert.That(designer, Does.Contain("this.statusColumn.DataSource = this.statuses;"));
      Assert.That(designer, Does.Contain("this.colorColumn.Items.AddRange("));
      Assert.That(designer, Does.Not.Contain("DisplayMember").And.Not.Contain("ValueMember"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item), Has.None.EqualTo("DisplayMember").And.None.EqualTo("ValueMember"),
        result.Report.ToMarkdown());
    });
  }

  [Test]
  public void The_converted_combo_column_shows_the_display_member_and_stores_the_value_member() {
    var shop = Run(Convert(ComboDesigner, ComboCode).Files);
    var grid = Field<DataGridView>(shop, "grid");
    var status = Field<DataGridViewColumn>(shop, "statusColumn");
    var color = Field<DataGridViewColumn>(shop, "colorColumn");

    Assert.Multiple(() => {
      Assert.That(status.Kind, Is.EqualTo(DataGridViewColumnKind.ComboBox));
      Assert.That(grid[0, 0].Value, Is.EqualTo(2));
      Assert.That(grid[0, 0].FormattedValue, Is.EqualTo("Done"), "the text of the choice whose Id the cell holds");
      Assert.That(color.Items, Is.EqualTo(new object[] { "Red", "Green" }));
      Assert.That(grid[1, 0].Value, Is.EqualTo("Red"));
    });
  }

  [Test]
  public void A_display_member_alone_is_also_the_value_as_in_WinForms() {
    var result = Convert(ComboDesigner.Replace("this.statusColumn.ValueMember = \"Id\";", "", StringComparison.Ordinal), ComboCode);

    Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.statusColumn.ItemValueSelector = static item => ((global::Store.Status)item!).Name;"));
  }

  [Test]
  public void Without_a_known_choice_type_the_members_stay_and_are_reported() {
    var result = Convert(ComboDesigner.Replace("this.statusColumn.DataSource = this.statuses;", "", StringComparison.Ordinal), ComboCode);

    Assert.Multiple(() => {
      Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.statusColumn.DisplayMember = \"Name\";"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item == "DisplayMember").Select(i => i.Detail),
        Has.Some.Contains("choices' item type of this.statusColumn is not known here"), result.Report.ToMarkdown());
    });
    WinFormsConversionTests.Compile(result.Files);
  }

  /// <summary>Compiles the converted files against the toolkit and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files) {
    WinFormsConversionTests.Compile(files);
    var parse = new CSharpParseOptions(LanguageVersion.Preview);
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, parse, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    CSharpGeneratorDriver.Create([new global::NativeForms.Generators.BindableMemberGenerator().AsSourceGenerator()], parseOptions: parse)
      .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);
    using var image = new MemoryStream();
    var emitted = generated.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Shop")!)!;
  }

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
}
