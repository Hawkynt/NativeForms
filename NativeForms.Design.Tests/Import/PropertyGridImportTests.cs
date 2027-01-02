using System.Reflection;
using Hawkynt.NativeForms.WinForms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #466: a WinForms property grid converts with every member it lists, and an object selected into it keeps
/// its rows: the importer marks the object's class <c>[GridEditable]</c>, so the source generator describes
/// it without reflection.
/// </summary>
[TestFixture]
internal sealed class PropertyGridImportTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.grid = new System.Windows.Forms.PropertyGrid();
        this.SuspendLayout();
        this.grid.CanShowVisualStyleGlyphs = false;
        this.grid.CategoryForeColor = System.Drawing.Color.Purple;
        this.grid.CategorySplitterColor = System.Drawing.Color.Orange;
        this.grid.CommandsActiveLinkColor = System.Drawing.Color.Red;
        this.grid.CommandsBackColor = System.Drawing.Color.Ivory;
        this.grid.CommandsBorderColor = System.Drawing.Color.Olive;
        this.grid.CommandsDisabledLinkColor = System.Drawing.Color.Silver;
        this.grid.CommandsForeColor = System.Drawing.Color.Gray;
        this.grid.CommandsLinkColor = System.Drawing.Color.Navy;
        this.grid.CommandsVisibleIfAvailable = false;
        this.grid.DisabledItemForeColor = System.Drawing.Color.Sienna;
        this.grid.HelpBackColor = System.Drawing.Color.Linen;
        this.grid.HelpBorderColor = System.Drawing.Color.Olive;
        this.grid.HelpForeColor = System.Drawing.Color.Teal;
        this.grid.HelpVisible = false;
        this.grid.LargeButtons = true;
        this.grid.LineColor = System.Drawing.Color.Khaki;
        this.grid.Name = "grid";
        this.grid.PropertySort = System.Windows.Forms.PropertySort.Alphabetical;
        this.grid.SelectedItemWithFocusBackColor = System.Drawing.Color.Navy;
        this.grid.SelectedItemWithFocusForeColor = System.Drawing.Color.Yellow;
        this.grid.ToolbarVisible = true;
        this.grid.UseCompatibleTextRendering = true;
        this.grid.ViewBackColor = System.Drawing.Color.Ivory;
        this.grid.ViewBorderColor = System.Drawing.Color.Maroon;
        this.grid.ViewForeColor = System.Drawing.Color.DarkGreen;
        this.grid.PropertySortChanged += new System.EventHandler(this.SortChanged);
        this.grid.SelectedGridItemChanged += new System.Windows.Forms.SelectedGridItemChangedEventHandler(this.ItemChanged);
        this.grid.SelectedObjectsChanged += new System.EventHandler(this.ObjectsChanged);
        this.grid.PropertyTabChanged += new System.Windows.Forms.PropertyTabChangedEventHandler(this.TabChanged);
        this.Controls.Add(this.grid);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.PropertyGrid grid;
    }
    """;

  private const string Code = """
    using System;
    using System.ComponentModel;
    using System.Windows.Forms;
    namespace Store;
    public class Settings {
      [Category("Connection"), Description("The server.")]
      public string Host { get; set; } = "localhost";
      [Browsable(false)]
      public string Token { get; set; } = "";
      public int Port { get; set; } = 80;
    }
    public partial class Shop : Form {
      public int Sorts, Items, Objects;
      public string Selected = "";
      public Settings Current = new Settings();
      public Shop() {
        InitializeComponent();
        grid.SelectedObject = Current;
      }
      private void SortChanged(object sender, EventArgs e) => ++Sorts;
      private void ItemChanged(object sender, SelectedGridItemChangedEventArgs e) { ++Items; Selected = e.NewSelection == null ? "" : "row"; }
      private void ObjectsChanged(object sender, EventArgs e) => ++Objects;
      private void TabChanged(object s, PropertyTabChangedEventArgs e) {}
      public void Sort() => grid.PropertySort = PropertySort.CategorizedAlphabetical;
    }
    """;

  [Test]
  public void Given_a_grid_with_its_Windows_Forms_members_Then_every_member_converts_and_the_selected_object_keeps_its_rows() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, string.Join("\n", result.Files.Values));
      Assert.That(code, Does.Contain("this.grid.PropertyTabChanged +=").And.Contain("this.grid.UseCompatibleTextRendering = true;"), "only the two dropped members stay behind, under #if WINFORMS_ORIGINAL");
      Assert.That(code, Does.Match(@"\[global::Hawkynt\.NativeForms\.GridEditable\]\r?\npublic partial class Settings"));
      Assert.That(code, Does.Contain("SelectedRowChangedEventArgs e"));
      Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("PropertySort.Alphabetical").And.Not.Contain("PropertyTabChanged").And.Not.Contain("UseCompatibleTextRendering"));
      Assert.That(DesignDocument.Parse(result.Files["Shop.Designer.cs"]).Diagnostics, Is.Empty, result.Files["Shop.Designer.cs"]);
    });

    var shop = Run(result.Files);
    var grid = Field<PropertyGrid>(shop, "grid");
    Assert.Multiple(() => {
      Assert.That((grid.CanShowVisualStyleGlyphs, grid.CommandsVisibleIfAvailable, grid.HelpVisible, grid.LargeButtons, grid.ToolbarVisible),
        Is.EqualTo((false, false, false, true, true)));
      Assert.That(grid.PropertySort, Is.EqualTo(PropertySort.Alphabetical));
      Assert.That(new[] { grid.CategoryForeColor, grid.CategorySplitterColor, grid.CommandsActiveLinkColor, grid.CommandsBackColor, grid.CommandsBorderColor,
          grid.CommandsDisabledLinkColor, grid.CommandsForeColor, grid.CommandsLinkColor, grid.DisabledItemForeColor, grid.HelpBackColor, grid.HelpBorderColor,
          grid.HelpForeColor, grid.LineColor, grid.SelectedItemWithFocusBackColor, grid.SelectedItemWithFocusForeColor, grid.ViewBackColor, grid.ViewBorderColor,
          grid.ViewForeColor },
        Is.EqualTo(new[] { System.Drawing.Color.Purple, System.Drawing.Color.Orange, System.Drawing.Color.Red, System.Drawing.Color.Ivory, System.Drawing.Color.Olive,
          System.Drawing.Color.Silver, System.Drawing.Color.Gray, System.Drawing.Color.Navy, System.Drawing.Color.Sienna, System.Drawing.Color.Linen, System.Drawing.Color.Olive,
          System.Drawing.Color.Teal, System.Drawing.Color.Khaki, System.Drawing.Color.Navy, System.Drawing.Color.Yellow, System.Drawing.Color.Ivory, System.Drawing.Color.Maroon,
          System.Drawing.Color.DarkGreen }));
      Assert.That(grid.Rows.Select(r => r.Name), Is.EqualTo(new[] { "Host", "Port" }), "the generated rows; [Browsable(false)] hides Token");
      Assert.That(grid.Rows[0].Category, Is.EqualTo("Connection"));
      Assert.That(shop.GetType().GetField("Objects")!.GetValue(shop), Is.EqualTo(1), "SelectedObjectsChanged reaches the original handler");
    });

    grid.Rows.Single(r => r.Name == "Port").Set!("8080");
    grid.SelectedRow = grid.Rows[0];
    shop.GetType().GetMethod("Sort")!.Invoke(shop, []);
    var current = shop.GetType().GetField("Current")!.GetValue(shop)!;
    Assert.Multiple(() => {
      Assert.That(current.GetType().GetProperty("Port")!.GetValue(current), Is.EqualTo(8080), "the row writes the object");
      Assert.That(shop.GetType().GetField("Items")!.GetValue(shop), Is.EqualTo(1), "SelectedGridItemChanged reaches the original handler");
      Assert.That(shop.GetType().GetField("Selected")!.GetValue(shop), Is.EqualTo("row"));
      Assert.That(shop.GetType().GetField("Sorts")!.GetValue(shop), Is.EqualTo(1), "PropertySortChanged reaches the original handler");
    });
  }

  [Test]
  public void Given_properties_with_an_expandable_converter_Then_they_open_into_the_rows_of_their_class() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = """
        namespace Store;
        partial class Shop {
          private void InitializeComponent() {
            this.grid = new System.Windows.Forms.PropertyGrid();
            this.SuspendLayout();
            this.grid.Name = "grid";
            this.Controls.Add(this.grid);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.PropertyGrid grid;
        }
        """,
      ["Shop.cs"] = """
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Store;
        public class Plain { public int Depth { get; set; } }
        [TypeConverter(typeof(ExpandableObjectConverter))]
        public class Address { public string Street { get; set; } = "Main"; }
        public class Contact { public int Phone { get; set; } = 1; }
        public class Customer {
          public string Name { get; set; } = "";
          public Address Home { get; } = new Address();
          [TypeConverter(typeof(ExpandableObjectConverter))]
          public Contact Office { get; set; } = new Contact();
          public Plain Other { get; } = new Plain();
        }
        public partial class Shop : Form {
          public Customer Current = new Customer();
          public Shop() { InitializeComponent(); grid.SelectedObject = Current; }
          public void Open() {
            GridItem home = grid.SelectedGridItem;
            home.Expanded = true;
            home.GridItems[0].Select();
          }
          public string Path() { return grid.SelectedGridItem.Parent.Label + "." + grid.SelectedGridItem.Label; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Match(@"GridEditable\](?s:.{0,120})partial class Address").And.Match(@"GridEditable\]\r?\npublic partial class Contact"), code);
      Assert.That(code, Does.Contain("public class Plain"), "WinForms does not open it either");
    });

    var shop = Run(result.Files);
    var grid = Field<PropertyGrid>(shop, "grid");
    grid.SelectedRow = grid.Rows.Single(static r => r.Name == "Home");
    shop.GetType().GetMethod("Open")!.Invoke(shop, []);
    grid.SelectedRow!.Set!("Side");
    var current = shop.GetType().GetField("Current")!.GetValue(shop)!;
    var home = current.GetType().GetProperty("Home")!.GetValue(current)!;
    Assert.Multiple(() => {
      Assert.That(grid.Rows.Select(static r => r.Name), Is.EqualTo(new[] { "Name", "Home", "Office" }));
      Assert.That(shop.GetType().GetMethod("Path")!.Invoke(shop, []), Is.EqualTo("Home.Street"));
      Assert.That(home.GetType().GetProperty("Street")!.GetValue(home), Is.EqualTo("Side"));
      Assert.That(grid.Rows[2].GridItems["Phone"]!.Get(), Is.EqualTo("1"));
    });
  }

  [Test]
  public void Given_an_object_the_project_does_not_declare_Then_the_selection_is_reported() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = """
        namespace Store;
        partial class Shop {
          private void InitializeComponent() {
            this.grid = new System.Windows.Forms.PropertyGrid();
            this.ok = new System.Windows.Forms.Button();
            this.SuspendLayout();
            this.grid.Name = "grid";
            this.grid.SelectedObject = this.ok;
            this.Controls.Add(this.grid);
            this.Controls.Add(this.ok);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.PropertyGrid grid;
          private System.Windows.Forms.Button ok;
        }
        """,
      ["Shop.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public class Pair { public string Left { get; set; } public string Right { get; set; } }
        public partial class Shop : Form {
          public Shop() { InitializeComponent(); }
          public void Both(Pair a, Pair b) => grid.SelectedObjects = new object[] { a, b, new System.Version() };
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);

    var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
    Assert.Multiple(() => {
      Assert.That(attention.Select(i => (i.Item, i.Detail.Split(' ')[0])), Is.EquivalentTo(new[] { ("SelectedObject", "this.ok"), ("SelectedObjects", "new") }),
        string.Join("\n", attention.Select(i => i.Detail)));
      Assert.That(result.Files["Shop.cs"], Does.Match(@"\[global::Hawkynt\.NativeForms\.GridEditable\]\r?\npublic partial class Pair"), "Pair is described");
      Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.grid.SelectedObject = this.ok;"), "the assignment still compiles and runs");
    });
  }

  /// <summary>Compiles the converted files with the property grid generator, against the toolkit and the compatibility package, and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files) {
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    CSharpGeneratorDriver.Create(new PropertyGridGenerator()).RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);
    using var image = new MemoryStream();
    var emitted = generated.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    _ = typeof(ControlCompat);
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Shop")!)!;
  }

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
}
