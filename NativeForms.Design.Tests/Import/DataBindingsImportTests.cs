using System.Data;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #469: <c>Control.DataBindings</c> and <c>Binding</c> convert into the toolkit's binding layer. A constant path
/// Roslyn resolves gets its members compiled (<c>MemberPath</c>), a control property the toolkit does not bind by
/// name a compiled <c>PropertyMember</c>; the project's classes still named at run time are marked
/// <c>[Bindable]</c>; whatever stays unknown is reported with its file and line. The converted form compiles
/// with nothing under <c>#if WINFORMS_ORIGINAL</c> and binds, formats and writes back as in Windows Forms.
/// </summary>
[TestFixture]
internal sealed class DataBindingsImportTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.menu = new System.Windows.Forms.BindingSource(this.components);
        this.drink = new System.Windows.Forms.TextBox();
        this.city = new System.Windows.Forms.TextBox();
        this.price = new System.Windows.Forms.TextBox();
        this.note = new System.Windows.Forms.TextBox();
        this.rush = new System.Windows.Forms.CheckBox();
        this.badge = new Store.Badge();
        ((System.ComponentModel.ISupportInitialize)(this.menu)).BeginInit();
        this.SuspendLayout();
        this.drink.Name = "drink";
        this.city.Name = "city";
        this.price.Name = "price";
        this.note.Name = "note";
        this.rush.Name = "rush";
        this.badge.Name = "badge";
        this.Controls.Add(this.drink);
        this.Controls.Add(this.city);
        this.Controls.Add(this.price);
        this.Controls.Add(this.note);
        this.Controls.Add(this.rush);
        this.Controls.Add(this.badge);
        ((System.ComponentModel.ISupportInitialize)(this.menu)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.BindingSource menu;
      private System.Windows.Forms.TextBox drink;
      private System.Windows.Forms.TextBox city;
      private System.Windows.Forms.TextBox price;
      private System.Windows.Forms.TextBox note;
      private System.Windows.Forms.CheckBox rush;
      private Store.Badge badge;
    }
    """;

  private const string Code = """
    using System;
    using System.Data;
    using System.Windows.Forms;
    namespace Store;
    public class Address {
      public string City { get; set; } = "";
    }
    public class Customer {
      public Address Address { get; set; } = new();
      public string Nick { get; set; } = "";
    }
    public class Order {
      public Customer Customer { get; set; } = new();
      public decimal Price { get; set; }
      public bool Rush { get; set; }
      public event EventHandler RushChanged;
      public void SetRush(bool value) { Rush = value; RushChanged?.Invoke(this, EventArgs.Empty); }
    }
    public class Badge : UserControl {
      public string Caption { get; set; } = "";
    }
    public partial class Shop : Form {
      public readonly DataTable Drinks = new();
      public readonly Order Order = new();
      public string Member = "Nick";
      public int Completed;
      public Shop() {
        InitializeComponent();
        Drinks.Columns.Add("Beverages");
        Drinks.Rows.Add("coffee");
        Drinks.Rows.Add("tea");
        menu.DataSource = Drinks;
        Order.Customer.Address.City = "Oslo";
        Order.Customer.Nick = "Ada";
        Order.Price = 2.5m;
        drink.DataBindings.Add("Text", menu, "Beverages", true, DataSourceUpdateMode.OnPropertyChanged);
        city.DataBindings.Add("Text", Order, "Customer.Address.City", false, updateMode: DataSourceUpdateMode.OnPropertyChanged);
        var priced = new Binding("Text", Order, "Price", true);
        priced.Format += new ConvertEventHandler(FormatPrice);
        price.DataBindings.Add(priced);
        note.DataBindings.Add("Text", Order.Customer, Member);
        note.DataBindings.Add("AccessibleName", Order.Customer, "Nick");
        rush.DataBindings.Add("Checked", Order, "Rush");
        badge.DataBindings.Add("Caption", Order.Customer, "Nick");
        menu.BindingComplete += new BindingCompleteEventHandler(MenuBindingComplete);
      }
      private void FormatPrice(object sender, ConvertEventArgs e) => e.Value = "$" + e.Value;
      private void MenuBindingComplete(object sender, BindingCompleteEventArgs e) {
        if (e.BindingCompleteContext == BindingCompleteContext.DataSourceUpdate && e.Exception == null) {
          e.Binding.BindingManagerBase.EndCurrentEdit();
          Completed++;
        }
      }
      public void BindSet(TextBox box, DataSet set) {
        box.DataBindings.Add("Text", set, "Menu.Beverages");
      }
      public void Unknown(object anything) => note.DataBindings.Add("Tag", anything, "Name");
      public void Typo() => note.DataBindings.Add("Tag", new Version(1, 0), "Majro");
    }
    """;

  private static WinFormsConversionResult Convert()
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);

  [Test]
  public void Constant_paths_over_known_types_get_compiled_members() {
    var result = Convert();
    var code = result.Files["Shop.cs"];
    var original = code.Split('\n').SkipWhile(l => !l.Contains("#if WINFORMS_ORIGINAL", StringComparison.Ordinal)).Skip(1)
      .TakeWhile(l => !l.Contains("#endif", StringComparison.Ordinal)).Select(l => l.Trim()).Where(l => l.Length > 0);

    Assert.Multiple(() => {
      Assert.That(result.Files["Shop.Designer.cs"], Does.Not.Match(@"(?m)^\s*#if WINFORMS_ORIGINAL"));
      Assert.That(original, Has.All.Contains("ISupportInitialize"), "only the dropped BeginInit/EndInit brackets are kept as the original");
      Assert.That(code, Does.Contain("drink.DataBindings.Add(new global::Hawkynt.NativeForms.Binding(\"Text\", menu, \"Beverages\", true, global::Hawkynt.NativeForms.DataSourceUpdateMode.OnPropertyChanged) { MemberPath = [global::Hawkynt.NativeForms.BindableMember.Create(\"Beverages\", static (global::System.Data.DataRowView o) => o[\"Beverages\"], static (o, v) => o[\"Beverages\"] = v)] });"), code);
      Assert.That(code, Does.Contain("dataSourceUpdateMode: global::Hawkynt.NativeForms.DataSourceUpdateMode.OnPropertyChanged) { MemberPath = [global::Hawkynt.NativeForms.BindableMember.Create(\"Customer\", static (global::Store.Order o) => o.Customer, static (o, v) => o.Customer = v), "
        + "global::Hawkynt.NativeForms.BindableMember.Create(\"Address\", static (global::Store.Customer o) => o.Address, static (o, v) => o.Address = v), "
        + "global::Hawkynt.NativeForms.BindableMember.Create(\"City\", static (global::Store.Address o) => o.City, static (o, v) => o.City = v)] });"), code);
      Assert.That(code, Does.Contain("new Binding(\"Text\", Order, \"Price\", true) { MemberPath = [global::Hawkynt.NativeForms.BindableMember.Create(\"Price\", static (global::Store.Order o) => o.Price, static (o, v) => o.Price = v)] }"), code);
      Assert.That(code, Does.Contain("static (o, h) => o.RushChanged += h, static (o, h) => o.RushChanged -= h"), "the XxxChanged convention");
      Assert.That(code, Does.Contain("PropertyMember = global::Hawkynt.NativeForms.BindableMember.Create(\"AccessibleName\", static (global::Hawkynt.NativeForms.TextBox c) => c.AccessibleName, static (c, v) => c.AccessibleName = v)"), code);
      Assert.That(code, Does.Contain("MemberPath = [global::Hawkynt.NativeForms.BindableMember.Create(\"Menu\", static (global::System.Data.DataSet o) => o.Tables[\"Menu\"]), global::Hawkynt.NativeForms.BindableMember.Create(\"Beverages\", static (global::System.Data.DataRowView o) => o[\"Beverages\"]"), "a DataSet's table, then its column");
      Assert.That(code, Does.Contain("priced.Format += FormatPrice;").And.Contain("menu.BindingComplete += MenuBindingComplete;"));
    });
  }

  [Test]
  public void A_strip_items_bindings_convert_and_bind() {
    // #626: ToolStripItem is a bindable component in Windows Forms too.
    const string designer = """
      namespace Store;
      partial class Shop {
        private void InitializeComponent() {
          this.strip = new System.Windows.Forms.ToolStrip();
          this.save = new System.Windows.Forms.ToolStripButton();
          this.strip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.save });
          this.strip.Name = "strip";
          this.save.Name = "save";
          this.Controls.Add(this.strip);
        }
        private System.Windows.Forms.ToolStrip strip;
        private System.Windows.Forms.ToolStripButton save;
      }
      """;
    const string code = """
      using System.Windows.Forms;
      namespace Store;
      public class Document {
        public string Title { get; set; } = "Draft";
        public bool Dirty { get; set; } = true;
      }
      public partial class Shop : Form {
        public readonly Document Document = new();
        public Shop() {
          InitializeComponent();
          save.DataBindings.Add("Text", Document, "Title");
          save.DataBindings.Add("ToolTipText", Document, "Title");
          save.DataBindings.Add("Checked", Document, "Dirty");
        }
      }
      """;
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = designer, ["Shop.cs"] = code },
      referenceDirectory: WinFormsReference.Instance.Folder);

    Assert.That(result.Report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback), Is.Empty, result.Report.ToMarkdown());
    Assert.That(result.Files["Shop.cs"], Does.Contain("PropertyMember = global::Hawkynt.NativeForms.BindableMember.Create(\"ToolTipText\", static (global::Hawkynt.NativeForms.ToolStripButton c) => c.ToolTipText"), result.Files["Shop.cs"]);

    var save = Field<ToolStripButton>(Run(result.Files), "save");
    Assert.Multiple(() => {
      Assert.That(save.Text, Is.EqualTo("Draft"));
      Assert.That(save.ToolTipText, Is.EqualTo("Draft"));
      Assert.That(save.Checked, Is.True);
    });
  }

  [Test]
  public void Classes_deriving_from_BindableComponent_and_BaseCollection_convert_and_run() {
    // #771: both come from the compatibility package.
    const string code = """
      using System;
      using System.Collections;
      using System.Windows.Forms;
      namespace Store;
      public class Order {
        public string Title { get; set; } = "Tea";
      }
      public class Command : BindableComponent {
        private string _caption = "";
        public string Log = "";
        public string Caption {
          get => _caption;
          set { _caption = value; CaptionChanged?.Invoke(this, EventArgs.Empty); }
        }
        public event EventHandler CaptionChanged;
        protected override void OnBindingContextChanged(EventArgs e) { base.OnBindingContextChanged(e); Log += "context;"; }
        protected override void Dispose(bool disposing) { Log += "disposed;"; base.Dispose(disposing); }
      }
      public class CommandCollection : BaseCollection {
        private readonly ArrayList _commands = new ArrayList();
        protected override ArrayList List { get { return _commands; } }
        public Command this[int index] => (Command)List[index];
        public void Add(Command command) => List.Add(command);
      }
      public partial class Shop : Form {
        public readonly Order Order = new();
        public readonly CommandCollection Commands = new();
        public Shop() {
          var command = new Command();
          command.BindingContext = BindingContext;
          command.DataBindings.Add("Caption", Order, "Title", true, DataSourceUpdateMode.OnPropertyChanged);
          Commands.Add(command);
          BaseCollection all = Commands;
          IBindableComponent first = Commands[0];
          foreach (Command c in all)
            c.Caption += "!" + all.Count + (first == c) + all.IsReadOnly;
          command.Dispose();
        }
        public string Result => Order.Title + "|" + Commands[0].Log;
      }
      """;
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.cs"] = code }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(result.UsesCompat, Is.True, "the project references the package");
      Assert.That(result.Report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback), Is.Empty, result.Report.ToMarkdown());
      Assert.That(converted, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), converted);
    });

    var shop = Run(result.Files);
    Assert.That(shop.GetType().GetProperty("Result")!.GetValue(shop), Is.EqualTo("Tea!1TrueFalse|context;disposed;"));
  }

  [Test]
  public void Classes_named_at_run_time_are_marked_Bindable() {
    var code = Convert().Files["Shop.cs"].ReplaceLineEndings("\n");

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("[global::Hawkynt.NativeForms.Bindable]\npublic partial class Customer"), "a member named in a variable");
      Assert.That(code, Does.Contain("[global::Hawkynt.NativeForms.Bindable]\npublic partial class Badge"), "a user control's own property");
      Assert.That(code, Does.Not.Contain("[global::Hawkynt.NativeForms.Bindable]\npublic partial class Order"), "every path over it compiles");
    });
  }

  [Test]
  public void A_binding_used_as_a_value_gets_compiled_members_too() {
    // #626: DataBindings.Add returns the binding; used as a value it keeps the call and passes the compiled members.
    const string code = """
      using System.Windows.Forms;
      namespace Store;
      public class Order {
        public decimal Price { get; set; } = 2.5m;
        public string Note { get; set; } = "rush";
      }
      public partial class Till : Form {
        public readonly Order Order = new();
        public readonly TextBox Price = new();
        public readonly TextBox Note = new();
        public Binding Priced;
        public Till() {
          Controls.Add(Price);
          Controls.Add(Note);
          Priced = BindPrice();
          var named = Note.DataBindings.Add("AccessibleName", Order, "Note");
        }
        private Binding BindPrice() => Price.DataBindings.Add("Text", Order, "Price", true, DataSourceUpdateMode.OnPropertyChanged);
      }
      """;
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Till.cs"] = code }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Till.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, result.Report.ToMarkdown());
      Assert.That(converted, Does.Contain("Price.DataBindings.Add(\"Text\", Order, \"Price\", true, global::Hawkynt.NativeForms.DataSourceUpdateMode.OnPropertyChanged, memberPath: [global::Hawkynt.NativeForms.BindableMember.Create(\"Price\", static (global::Store.Order o) => o.Price, static (o, v) => o.Price = v)])"), converted);
      Assert.That(converted, Does.Contain("propertyMember: global::Hawkynt.NativeForms.BindableMember.Create(\"AccessibleName\""), converted);
    });

    var till = Run(result.Files, "Store.Till");
    var price = (TextBox)Public(till, "Price")!;
    var note = (TextBox)Public(till, "Note")!;
    var priced = (Binding)Public(till, "Priced")!;
    Assert.Multiple(() => {
      Assert.That(price.Text, Is.EqualTo("2.5"));
      Assert.That(note.AccessibleName, Is.EqualTo("rush"));
      Assert.That(priced.MemberPath, Has.Count.EqualTo(1), "the returned binding carries the compiled members");
      Assert.That(priced.BindableComponent, Is.SameAs(price));
    });
  }

  [Test]
  public void What_stays_unknown_is_reported_with_its_line() {
    var result = Convert();
    var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.File == "Shop.cs").ToList();

    Assert.Multiple(() => {
      Assert.That(attention.Select(i => i.Line), Is.EquivalentTo(new[] { LineOf("Unknown(object"), LineOf("Typo()") }), result.Report.ToMarkdown());
      Assert.That(attention.Select(i => i.Detail), Has.Some.Contains("item type is not known here").And.Some.Contains("\"Majro\""));
    });

    static int LineOf(string text) => Code.Split('\n').Select((l, i) => (l, i)).First(x => x.l.Contains(text, StringComparison.Ordinal)).i + 1;
  }

  [Test]
  public void The_converted_form_binds_formats_and_writes_back() {
    var shop = Run(Convert().Files);
    var drink = Field<TextBox>(shop, "drink");
    var city = Field<TextBox>(shop, "city");
    var price = Field<TextBox>(shop, "price");
    var note = Field<TextBox>(shop, "note");
    var rush = Field<CheckBox>(shop, "rush");
    var badge = Field<Control>(shop, "badge");
    var menu = Field<BindingSource>(shop, "menu");
    var drinks = (DataTable)Public(shop, "Drinks")!;
    var order = Public(shop, "Order")!;

    Assert.Multiple(() => {
      Assert.That(drink.Text, Is.EqualTo("coffee"));
      Assert.That(city.Text, Is.EqualTo("Oslo"));
      Assert.That(price.Text, Is.EqualTo("$2.5"), "through the Format handler");
      Assert.That(note.Text, Is.EqualTo("Ada"), "a member named in a variable, through the generated lookup");
      Assert.That(note.AccessibleName, Is.EqualTo("Ada"), "through the compiled PropertyMember");
      Assert.That(badge.GetType().GetProperty("Caption")!.GetValue(badge), Is.EqualTo("Ada"), "the user control's own property");
      Assert.That(rush.Checked, Is.False);
    });

    drink.Text = "milk";
    city.Text = "Rome";
    order.GetType().GetMethod("SetRush")!.Invoke(order, [true]);
    menu.MoveNext();

    Assert.Multiple(() => {
      Assert.That(drinks.Rows[0]["Beverages"], Is.EqualTo("milk"), "written back on the edit");
      Assert.That((int)Public(shop, "Completed")!, Is.GreaterThan(0), "BindingComplete ended the edit");
      Assert.That(drink.Text, Is.EqualTo("tea"), "follows the current row");
      Assert.That(Read(order, "Customer.Address.City"), Is.EqualTo("Rome"));
      Assert.That(rush.Checked, Is.True, "RushChanged reached the binding");
    });
  }

  [Test]
  public void A_DataSet_path_binds_the_tables_current_row() {
    var shop = Run(Convert().Files);
    var set = new DataSet();
    var table = set.Tables.Add("Menu");
    table.Columns.Add("Beverages");
    table.Rows.Add("coffee");
    var box = new TextBox();
    var form = new Form();
    form.Controls.Add(box);

    shop.GetType().GetMethod("BindSet")!.Invoke(shop, [box, set]);

    Assert.That(box.Text, Is.EqualTo("coffee"));
  }

  [Test]
  public void A_binding_source_over_a_DataSet_table_binds_the_converted_form() {
    // The binding-source corpus sample (#626): DataMember names the DataSet's table, found at run time without reflection.
    const string designer = """
      namespace Store;
      partial class Menu {
        private System.ComponentModel.IContainer components;
        private void InitializeComponent() {
          this.components = new System.ComponentModel.Container();
          this.set1 = new System.Data.DataSet();
          this.bindingSource1 = new System.Windows.Forms.BindingSource(this.components);
          this.dataGridView1 = new System.Windows.Forms.DataGridView();
          this.textBox1 = new System.Windows.Forms.TextBox();
          this.SuspendLayout();
          this.set1.DataSetName = "NewDataSet";
          this.dataGridView1.Name = "dataGridView1";
          this.textBox1.Name = "textBox1";
          this.Controls.Add(this.dataGridView1);
          this.Controls.Add(this.textBox1);
          this.ResumeLayout(false);
        }
        private System.Data.DataSet set1;
        private System.Windows.Forms.BindingSource bindingSource1;
        private System.Windows.Forms.DataGridView dataGridView1;
        private System.Windows.Forms.TextBox textBox1;
      }
      """;
    const string code = """
      using System.Windows.Forms;
      namespace Store;
      public partial class Menu : Form {
        public Menu() {
          InitializeComponent();
          set1.Tables.Add("Menu");
          set1.Tables[0].Columns.Add("Beverages");
          set1.Tables[0].Rows.Add("coffee");
          set1.Tables[0].Rows.Add("tea");
          bindingSource1.DataSource = set1;
          bindingSource1.DataMember = "Menu";
          dataGridView1.DataSource = bindingSource1;
          textBox1.DataBindings.Add("Text", bindingSource1, "Beverages", true, DataSourceUpdateMode.OnPropertyChanged);
        }
      }
      """;
    var files = WinFormsConverter.Convert(new Dictionary<string, string> { ["Menu.Designer.cs"] = designer, ["Menu.cs"] = code },
      referenceDirectory: WinFormsReference.Instance.Folder).Files;

    var form = Run(files, "Store.Menu");
    var grid = Field<DataGridView>(form, "dataGridView1");
    Field<BindingSource>(form, "bindingSource1").MoveNext();

    Assert.Multiple(() => {
      Assert.That(grid.Items, Has.Count.EqualTo(2), "the table's rows");
      Assert.That(grid.Columns.Select(c => c.Name), Is.EqualTo(new[] { "Beverages" }), "the table's columns");
      Assert.That(Field<TextBox>(form, "textBox1").Text, Is.EqualTo("tea"), "the current row's column");
    });
  }

  private static object? Read(object owner, string path) {
    foreach (var name in path.Split('.'))
      owner = owner.GetType().GetProperty(name)!.GetValue(owner)!;
    return owner;
  }

  /// <summary>Compiles the converted files with the <c>[Bindable]</c> generator against the toolkit, and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files, string form = "Store.Shop") {
    WinFormsConversionTests.Compile(files);
    var parse = new CSharpParseOptions(LanguageVersion.Preview);
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, parse, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    CSharpGeneratorDriver.Create([new BindableMemberGenerator().AsSourceGenerator()], parseOptions: parse)
      .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);
    using var image = new MemoryStream();
    var emitted = generated.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType(form)!)!;
  }

  private static object? Public(object owner, string name) => owner.GetType().GetField(name)!.GetValue(owner);

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
}
