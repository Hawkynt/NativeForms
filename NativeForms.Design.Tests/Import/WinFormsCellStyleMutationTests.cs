using System.Drawing;
using System.Reflection;
using Hawkynt.NativeForms.WinForms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// WinForms code changes a cell style member by member through whatever reaches it — a cell's <c>Style</c>, a row's,
/// a column's or the grid's <c>DefaultCellStyle</c>, a local that holds one of them, the style a formatting handler is
/// handed. A WinForms style is a shared object, a NativeForms one a value: the converted code must compile and every
/// such change must still land on the grid.
/// </summary>
[TestFixture]
internal sealed class WinFormsCellStyleMutationTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.grid = new System.Windows.Forms.DataGridView();
        this.grid.Name = "grid";
        this.grid.Size = new System.Drawing.Size(300, 200);
        this.Controls.Add(this.grid);
      }
      private System.Windows.Forms.DataGridView grid;
    }
    """;

  private const string Code = """
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public Shop() {
        InitializeComponent();
        grid.Columns.Add("A", "A");
        grid.Columns.Add("B", "B");
        grid.Rows.Add("x", "1");
        grid.Rows.Add("y", "2");
        grid.Rows.Add("z", "3");

        grid.Rows[0].Cells[0].Style.BackColor = Color.Red;
        grid.Rows[1].DefaultCellStyle.ForeColor = Color.Blue;
        grid.Columns[1].DefaultCellStyle.Format = "N2";
        grid.DefaultCellStyle.SelectionBackColor = Color.Green;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.Yellow;
        grid.RowsDefaultCellStyle.ForeColor = Color.Maroon;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.Orange;
        grid.RowHeadersDefaultCellStyle.ForeColor = Color.Purple;

        DataGridViewCell cell = grid.Rows[2].Cells[1];
        cell.Style.BackColor = Color.Pink;
        foreach (DataGridViewRow row in grid.Rows)
          row.DefaultCellStyle.WrapMode = DataGridViewTriState.True;

        var style = grid.Rows[2].Cells[0].Style;
        style.ForeColor = Color.Olive;
        DataGridViewCellStyle columnStyle = grid.Columns[0].DefaultCellStyle;
        columnStyle.NullValue = "-";
        columnStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        grid.CellFormatting += OnCellFormatting;
      }

      private void OnCellFormatting(object sender, DataGridViewCellFormattingEventArgs e) {
        if (e.RowIndex == 0 && e.ColumnIndex == 1)
          e.CellStyle.ForeColor = Color.Gray;
      }

      public object[] Inherited() => [grid.Rows[1].Cells[0].InheritedStyle.ForeColor, grid.Rows[0].InheritedStyle.ForeColor, grid.Rows[1].Cells[1].InheritedStyle.Format];

      public Color Formatted() {
        var e = new DataGridViewCellFormattingEventArgs(1, 0, "1", new DataGridViewCellStyle());
        OnCellFormatting(grid, e);
        return e.CellStyle.ForeColor;
      }
    }
    """;

  [Test]
  public void Every_style_change_compiles_and_lands_on_the_grid() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = Designer,
      ["Shop.cs"] = Code,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("grid.Rows[2].Cells[0].Style = style = style with { ForeColor = Color.Olive };"), "a style local writes its change back");
      Assert.That(code, Does.Contain("row.DefaultCellStyle = row.DefaultCellStyle with { WrapMode = "));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, string.Join("\n", result.Report.Items));
    });

    var shop = Run(result.Files);
    var grid = (DataGridView)shop.GetType().GetField("grid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(shop)!;

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].Cells[0].Style.BackColor, Is.EqualTo(Color.Red), "a cell's Style");
      Assert.That(grid.Rows[1].DefaultCellStyle.ForeColor, Is.EqualTo(Color.Blue), "a row's DefaultCellStyle");
      Assert.That(grid.Columns[1].DefaultCellStyle.Format, Is.EqualTo("N2"), "a column's DefaultCellStyle");
      Assert.That(grid.DefaultCellStyle.SelectionBackColor, Is.EqualTo(Color.Green), "the grid's DefaultCellStyle");
      Assert.That(grid.AlternatingRowsDefaultCellStyle.BackColor, Is.EqualTo(Color.Yellow), "AlternatingRowsDefaultCellStyle");
      Assert.That(grid.RowsDefaultCellStyle.ForeColor, Is.EqualTo(Color.Maroon), "RowsDefaultCellStyle");
      Assert.That(grid.ColumnHeaderDefaultCellStyle.BackColor, Is.EqualTo(Color.Orange), "ColumnHeadersDefaultCellStyle");
      Assert.That(grid.RowHeaderDefaultCellStyle.ForeColor, Is.EqualTo(Color.Purple), "RowHeadersDefaultCellStyle");
      Assert.That(grid.Rows[2].Cells[1].Style.BackColor, Is.EqualTo(Color.Pink), "through a cell local");
      Assert.That(grid.Rows[0].DefaultCellStyle.WrapMode, Is.EqualTo(DataGridViewTriState.True), "through the loop's row");
      Assert.That(grid.Rows[2].DefaultCellStyle.WrapMode, Is.EqualTo(DataGridViewTriState.True), "through the loop's row");
      Assert.That(grid.Rows[2].Cells[0].Style.ForeColor, Is.EqualTo(Color.Olive), "through a style local");
      Assert.That(grid.Columns[0].DefaultCellStyle.NullValue, Is.EqualTo("-"), "through a typed style local");
      Assert.That(grid.Columns[0].DefaultCellStyle.Alignment, Is.EqualTo(Drawing.ContentAlignment.MiddleRight), "through a typed style local");
      Assert.That(shop.GetType().GetMethod("Formatted")!.Invoke(shop, []), Is.EqualTo(Color.Gray), "the style a formatting handler is handed");
      Assert.That(shop.GetType().GetMethod("Inherited")!.Invoke(shop, []), Is.EqualTo(new object[] { Color.Blue, Color.Maroon, "N2" }), "InheritedStyle walks the chain");
    });
  }

  [Test]
  public void A_style_local_that_cannot_be_written_back_is_reported() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = Designer,
      ["Shop.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        namespace Store;
        public partial class Shop : Form {
          public Shop() {
            InitializeComponent();
            var style = Pick().DefaultCellStyle;
            style.BackColor = Color.Red;
          }
          private DataGridViewColumn Pick() => grid.Columns[0];
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);

    Assert.That(result.Report.Items.Any(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item == "style.BackColor"), Is.True,
      string.Join("\n", result.Report.Items));
  }

  private const string References = """
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      private DataGridViewCellStyle _plain = new DataGridViewCellStyle();

      public Shop() {
        InitializeComponent();
        grid.Columns.Add("A", "A");
        grid.Columns.Add("B", "B");
        grid.Rows.Add("x", "1");
        grid.Rows.Add("y", "2");

        var shared = new DataGridViewCellStyle();
        shared.ForeColor = Color.Navy;
        grid.Columns[0].DefaultCellStyle = shared;
        grid.Columns[1].DefaultCellStyle = shared;
        shared.BackColor = Color.Red;

        var copy = new DataGridViewCellStyle(grid.Columns[0].DefaultCellStyle) { Format = "N2" };
        copy.BackColor = Color.Lime;
        grid.Rows[0].DefaultCellStyle = copy;
        grid.Rows[1].DefaultCellStyle = grid.Rows[0].DefaultCellStyle.Clone();

        var highlight = new DataGridViewCellStyle { BackColor = Color.Gold };
        grid.Rows[1].DefaultCellStyle.ApplyStyle(highlight);
        _plain.ApplyStyle(highlight);
        _plain.ForeColor = Color.Teal;
      }

      public Color[] Plain() => [_plain.BackColor, _plain.ForeColor];
    }
    """;

  [Test]
  public void Shared_copied_and_applied_styles_land_as_they_do_in_WinForms() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = Designer,
      ["Shop.cs"] = References,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("grid.Columns[0].DefaultCellStyle = grid.Columns[1].DefaultCellStyle = shared = shared with { BackColor = Color.Red };"),
        "one style given to two columns writes its change back to both");
      Assert.That(code, Does.Not.Contain("Clone()"));
      Assert.That(code, Does.Not.Contain("ApplyStyle"));
      Assert.That(code, Does.Contain("grid.Rows[1].DefaultCellStyle = (highlight).InheritFrom(grid.Rows[1].DefaultCellStyle);"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, string.Join("\n", result.Report.Items));
    });

    var shop = Run(result.Files);
    var grid = (DataGridView)shop.GetType().GetField("grid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(shop)!;

    Assert.Multiple(() => {
      Assert.That(grid.Columns[0].DefaultCellStyle.BackColor, Is.EqualTo(Color.Red), "the first column given the shared style");
      Assert.That(grid.Columns[1].DefaultCellStyle.BackColor, Is.EqualTo(Color.Red), "the second column given the shared style");
      Assert.That(grid.Columns[1].DefaultCellStyle.ForeColor, Is.EqualTo(Color.Navy), "set before it was given");
      Assert.That(grid.Rows[0].DefaultCellStyle.ForeColor, Is.EqualTo(Color.Navy), "the copy constructor copies");
      Assert.That(grid.Rows[0].DefaultCellStyle.Format, Is.EqualTo("N2"), "the copy constructor's initializer");
      Assert.That(grid.Rows[0].DefaultCellStyle.BackColor, Is.EqualTo(Color.Lime), "a change of the copy");
      Assert.That(grid.Columns[0].DefaultCellStyle.BackColor, Is.EqualTo(Color.Red), "a change of the copy leaves the original");
      Assert.That(grid.Rows[1].DefaultCellStyle.Format, Is.EqualTo("N2"), "Clone copies");
      Assert.That(grid.Rows[1].DefaultCellStyle.BackColor, Is.EqualTo(Color.Gold), "ApplyStyle takes what the other style sets");
      Assert.That(grid.Rows[0].DefaultCellStyle.BackColor, Is.EqualTo(Color.Lime), "a change of the clone leaves the original");
      Assert.That(shop.GetType().GetMethod("Plain")!.Invoke(shop, []), Is.EqualTo(new[] { Color.Gold, Color.Teal }), "ApplyStyle and a change on a field of its own");
    });
  }

  [TestCase("""
      private void Paint(DataGridViewCellStyle style) => style.BackColor = Color.Red;
      private void Use() => Paint(grid.DefaultCellStyle);
    """, "style.BackColor", TestName = "A style parameter the method changes is reported")]
  [TestCase("""
      private DataGridViewCellStyle _warning = new DataGridViewCellStyle();
      private void Use() => grid.Columns[0].DefaultCellStyle = _warning;
      private void Later() => _warning.ForeColor = Color.Red;
    """, "_warning.ForeColor", TestName = "A style field given to a column and changed later is reported")]
  [TestCase("""
      private DataGridViewCellStyle _warning;
      private void Use() => _warning = grid.DefaultCellStyle;
      private void Later() => this._warning.ApplyStyle(new DataGridViewCellStyle { ForeColor = Color.Red });
    """, "this._warning.ApplyStyle(new DataGridViewCellStyle { ForeColor = Color.Red })", TestName = "A style field read from the grid and applied to later is reported")]
  [TestCase("""
      private void Use(bool first) {
        var style = new DataGridViewCellStyle();
        if (first) {
          DataGridViewColumn column = grid.Columns[0];
          column.DefaultCellStyle = style;
        }
        style.BackColor = Color.Red;
      }
    """, "style.BackColor", TestName = "A style given to a target out of reach and changed later is reported")]
  public void A_style_change_no_rewrite_can_carry_is_reported(string members, string item) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = Designer,
      ["Shop.cs"] = $$"""
        using System.Drawing;
        using System.Windows.Forms;
        namespace Store;
        public partial class Shop : Form {
          public Shop() => InitializeComponent();
        {{members}}
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);

    Assert.That(result.Report.Items.Any(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item == item), Is.True,
      string.Join("\n", result.Report.Items));
    WinFormsConversionTests.Compile(result.Files);
  }

  /// <summary>Compiles the converted files against the toolkit and the compatibility package, and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files) {
    WinFormsConversionTests.Compile(files);
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    _ = typeof(ControlCompat);
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Shop")!)!;
  }
}
