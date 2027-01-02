using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #445 and #348: a form whose lists bind by member name through a <c>BindingSource</c> with a
/// <c>BindingNavigator</c> converts without anything left under <c>#if WINFORMS_ORIGINAL</c>: constant member
/// names over a known item type become typed selectors, the class whose members are still named at run time is
/// marked <c>[Bindable]</c>, and the converted form binds, formats, navigates and sorts as in Windows Forms.
/// </summary>
[TestFixture]
internal sealed class ListBindingImportTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.customers = new System.Windows.Forms.BindingSource(this.components);
        this.picker = new System.Windows.Forms.ComboBox();
        this.names = new System.Windows.Forms.ListBox();
        this.navigator = new System.Windows.Forms.BindingNavigator(this.components);
        this.first = new System.Windows.Forms.ToolStripButton();
        this.next = new System.Windows.Forms.ToolStripButton();
        this.position = new System.Windows.Forms.ToolStripTextBox();
        this.count = new System.Windows.Forms.ToolStripLabel();
        ((System.ComponentModel.ISupportInitialize)(this.customers)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.navigator)).BeginInit();
        this.navigator.SuspendLayout();
        this.SuspendLayout();
        this.customers.DataSource = typeof(Store.Customer);
        this.customers.ListChanged += new System.ComponentModel.ListChangedEventHandler(this.CustomersChanged);
        this.picker.DataSource = this.customers;
        this.picker.DisplayMember = "Name";
        this.picker.ValueMember = "Id";
        this.picker.FormattingEnabled = true;
        this.picker.Name = "picker";
        this.picker.Format += new System.Windows.Forms.ListControlConvertEventHandler(this.FormatCustomer);
        this.picker.SelectedValueChanged += new System.EventHandler(this.PickerValueChanged);
        this.names.Name = "names";
        this.navigator.BindingSource = this.customers;
        this.navigator.CountItem = this.count;
        this.navigator.CountItemFormat = "of {0}";
        this.navigator.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.first, this.position, this.count, this.next });
        this.navigator.MoveFirstItem = this.first;
        this.navigator.MoveNextItem = this.next;
        this.navigator.Name = "navigator";
        this.navigator.PositionItem = this.position;
        this.count.Text = "of {0}";
        this.Controls.Add(this.navigator);
        this.Controls.Add(this.picker);
        this.Controls.Add(this.names);
        ((System.ComponentModel.ISupportInitialize)(this.customers)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.navigator)).EndInit();
        this.navigator.ResumeLayout(false);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.BindingSource customers;
      private System.Windows.Forms.ComboBox picker;
      private System.Windows.Forms.ListBox names;
      private System.Windows.Forms.BindingNavigator navigator;
      private System.Windows.Forms.ToolStripButton first;
      private System.Windows.Forms.ToolStripButton next;
      private System.Windows.Forms.ToolStripTextBox position;
      private System.Windows.Forms.ToolStripLabel count;
    }
    """;

  private const string Code = """
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Windows.Forms;
    namespace Store;
    public class Customer {
      public int Id { get; set; }
      public string Name { get; set; } = "";
    }
    public partial class Shop : Form {
      public string Changes = "";
      public int ValueChanges;
      public string Member = "Name";
      public Shop() {
        InitializeComponent();
        customers.DataSource = new List<Customer> { new() { Id = 1, Name = "Ada" }, new() { Id = 2, Name = "Grace" }, new() { Id = 3, Name = "Linus" } };
        names.DataSource = customers;
        names.DisplayMember = Member;
      }
      private void CustomersChanged(object sender, ListChangedEventArgs e) => Changes += e.ListChangedType + ";";
      private void FormatCustomer(object sender, ListControlConvertEventArgs e) {
        if (e.ListItem is Customer { Id: 2 })
          e.Value = "the admiral";
      }
      private void PickerValueChanged(object sender, EventArgs e) => ValueChanges++;
      public string Pick(int id) {
        picker.SelectedValue = id;
        return picker.Text;
      }
      public string Shown(int index) => names.GetItemText(names.Items[index]);
      public void SortDescending() => customers.Sort = "Name DESC";
      public void Values(ComboBox other) {
        other.ValueMember = "Id";
      }
    }
    """;

  private static WinFormsConversionResult Convert()
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);

  [Test]
  public void Member_names_over_a_known_item_type_become_typed_selectors() {
    var result = Convert();
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if WINFORMS_ORIGINAL"), designer);
      Assert.That(Original(result.Files["Shop.cs"]), Has.All.Contains("ISupportInitialize"), "only the dropped BeginInit/EndInit brackets are kept as the original");
      Assert.That(designer, Does.Contain("this.picker.SetDisplayMember(static (global::Store.Customer item) => item.Name, \"Name\");"));
      Assert.That(designer, Does.Contain("this.picker.SetValueMember(static (global::Store.Customer item) => item.Id, \"Id\");"));
      Assert.That(designer, Does.Contain("this.customers.NewItemFactory = static () => new global::Store.Customer();"));
      Assert.That(designer, Does.Contain("this.customers.ListChanged += (__sender, __e) => this.CustomersChanged(__sender, new global::System.ComponentModel.ListChangedEventArgs("));
      Assert.That(designer, Does.Not.Contain("BeginInit").And.Not.Contain("EndInit"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });
  }

  [Test]
  public void A_class_whose_members_are_named_at_run_time_is_marked_Bindable() {
    var code = Convert().Files["Shop.cs"];

    Assert.That(code.ReplaceLineEndings("\n"), Does.Contain("[global::Hawkynt.NativeForms.Bindable]\npublic partial class Customer"), code);
  }

  [Test]
  public void A_member_name_without_a_known_item_type_is_reported() {
    var result = Convert();

    Assert.Multiple(() => {
      Assert.That(result.Files["Shop.cs"], Does.Contain("other.ValueMember = \"Id\";"), "left to the run-time lookup");
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => (i.File, i.Item)).ToList(),
        Is.EqualTo(new[] { ("Shop.cs", "ValueMember") }), result.Report.ToMarkdown());
    });
  }

  [Test]
  public void An_unknown_member_of_a_known_item_type_is_reported() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = Designer.Replace("this.picker.DisplayMember = \"Name\";", "this.picker.DisplayMember = \"Nmae\";", StringComparison.Ordinal),
      ["Shop.cs"] = Code,
    }, referenceDirectory: WinFormsReference.Instance.Folder);

    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Detail),
      Has.Some.Contains("no public readable property \"Nmae\""), result.Report.ToMarkdown());
  }

  [Test]
  public void The_converted_form_binds_formats_navigates_and_sorts() {
    var shop = Run(Convert().Files);
    var picker = Field<ComboBox>(shop, "picker");
    var source = Field<BindingSource>(shop, "customers");
    var position = Field<ToolStripTextBox>(shop, "position");
    var count = Field<ToolStripLabel>(shop, "count");

    Assert.Multiple(() => {
      Assert.That(picker.Items, Has.Count.EqualTo(3));
      Assert.That(picker.Text, Is.EqualTo("Ada"));
      Assert.That(Invoke(shop, "Pick", 2), Is.EqualTo("the admiral"), "SelectedValue through the typed value member, text through Format");
      Assert.That(source.Position, Is.EqualTo(1), "the selection moved the binding source");
      Assert.That((position.Text, count.Text), Is.EqualTo(("2", "of 3")));
      Assert.That(Invoke(shop, "Shown", 0), Is.EqualTo("Ada"), "a member named in a variable, through the generated lookup");
      Assert.That(shop.GetType().GetField("Changes")!.GetValue(shop), Is.EqualTo("Reset;"), "the handler gets System.ComponentModel arguments");
      Assert.That((int)shop.GetType().GetField("ValueChanges")!.GetValue(shop)!, Is.GreaterThan(0));
    });

    Field<ToolStripButton>(shop, "next").PerformClick();
    Invoke(shop, "SortDescending");

    Assert.Multiple(() => {
      Assert.That(picker.Items.Select(picker.GetItemText), Is.EqualTo(new[] { "Linus", "the admiral", "Ada" }), "Sort resolves Name through the generated lookup");
      Assert.That(source.AddNew(), Is.Not.Null, "AddNew makes a Customer through the factory the importer wrote");
    });
  }

  /// <summary>Compiles the converted files with the <c>[Bindable]</c> generator against the toolkit, and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files) {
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
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Shop")!)!;
  }

  /// <summary>The lines kept under <c>#if WINFORMS_ORIGINAL</c>.</summary>
  private static List<string> Original(string code)
    => code.Split('\n').SkipWhile(l => !l.Contains("#if WINFORMS_ORIGINAL", StringComparison.Ordinal)).Skip(1)
      .TakeWhile(l => !l.Contains("#endif", StringComparison.Ordinal)).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

  private static object? Invoke(object owner, string method, params object[] arguments) => owner.GetType().GetMethod(method)!.Invoke(owner, arguments);

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
}
