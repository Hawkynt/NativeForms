namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class WinFormsCodeTests {
  [Test]
  public void Grid_rows_tables_and_columns_retain_their_data() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Items.cs"] = """
        using System.Data;
        using System.Windows.Forms;
        class Items : Form {
          DataGridView grid = new DataGridView();
          public void Init() {
            grid.Columns.Add("ID", "Identifier");
            grid.Columns.Add("Product", "Product name");
            for (int i = 0; i < grid.ColumnCount; i++) grid.Columns[i].Width = 100;
            grid.Rows.Add(42, "Pens");
            grid.RowHeadersVisible = false;
            grid.ColumnHeadersHeight = 28;
          }
          public void ShowPage(DataTable page) { grid.DataSource = page; }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Items.cs"];
    Assert.That(code, Does.Contain("grid.Columns.Count").And.Contain("grid.ShowRowHeaders").And.Contain("grid.ColumnHeaderHeight"));
    Assert.That(code, Does.Contain("grid.Items.Add(").And.Contain("DataRow").And.Contain("page").And.Not.Contain("#if WINFORMS_ORIGINAL"));
  }

  [Test]
  public void An_unsupported_paint_handler_is_kept_for_porting_and_its_subscription_is_guarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Merge.cs"] = """
        using System.Windows.Forms;
        using System.Drawing;
        class Merge : Form {
          DataGridView grid = new DataGridView();
          public Merge() {
            grid.Paint += PaintHeader;
          }
          void PaintHeader(object sender, PaintEventArgs e) {
            using var brush = new SolidBrush(grid.ColumnHeadersDefaultCellStyle.BackColor);
            e.Graphics.FillRectangle(brush, new Rectangle(1,2,3,4));
          }
        }
        """,
    });
    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Report.Items.Any(i => i.Item == "PaintHeader" && i.Original?.Contains("FillRectangle") == true), Is.True);
    Assert.That(result.Files["Merge.cs"], Does.Contain("#if WINFORMS_ORIGINAL").And.Contain("grid.Paint += PaintHeader;"));
  }

  [Test]
  public void A_third_party_window_base_and_table_queries_keep_the_game_logic() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Cards.cs"] = """
        using System.Windows.Forms;
        using MetroFramework.Forms;
        partial class Cards : MetroForm {
          public Cards() { InitializeComponent(); }
          void ResetCard(int x, int y) {
            var card = board.GetControlFromPosition(x, y);
            card.Text = $"{board.GetColumn(card)}, {board.GetRow(card)}";
            card.BackColor = Color.Blue;
          }
        }
        """,
      ["Cards.Designer.cs"] = """
        partial class Cards {
          private System.Windows.Forms.TableLayoutPanel board;
          private void InitializeComponent() {
            board = new System.Windows.Forms.TableLayoutPanel();
            board.Size = new Size(400, 400);
            Controls.Add(board);
          }
        }
        """,
    });
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Report.Items.Any(i => i.Item.Contains("MetroForm") && i.Outcome == MigrationOutcome.Fallback), Is.True);
      Assert.That(result.Files["Cards.cs"], Does.Contain("GetCellPosition").And.Contain("card.Text").And.Not.Contain("WINFORMS_ORIGINAL"));
    });
  }

  [Test]
  public void Columns_in_code_and_an_unsupported_grid_extension_keep_usable_columns() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["AddressColumn.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public class AddressColumn : DataGridViewColumn {
          public string Mask {get;set;}
          public AddressColumn() : base(new DataGridViewTextBoxCell()) { }
        }
        """,
      ["View.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        class View : Form {
          DataGridView grid = new DataGridView();
          public void Columns() {
            var name = new DataGridViewTextBoxColumn { HeaderText = "Name" };
            AddressColumn code = new AddressColumn();
            code.Mask = "00000";
            grid.Columns.Add(name);
            grid.Columns.Add(code);
            grid.RowHeadersVisible = false;
          }
          void PaintCell(object sender, DataGridViewCellPaintingEventArgs e) {
            e.PaintBackground(e.CellBounds, false);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files["View.cs"], Does.Contain("MaskedText").And.Contain("code.Mask").And.Contain("HeaderText = \"Name\""));
      Assert.That(result.Files["AddressColumn.cs"], Does.Contain("#if WINFORMS_ORIGINAL").And.Contain("base(new DataGridViewTextBoxCell())"));
      Assert.That(result.Report.Items.Any(i => i.Original?.Contains("PaintCell") == true && i.Outcome == MigrationOutcome.NeedsAttention), Is.True);
    });
  }

  [Test]
  public void Missing_reference_pack_still_maps_aliases_and_does_not_change_custom_symbols() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Program.cs"] = """
        using Forms = System.Windows.Forms;
        using WinButton = System.Windows.Forms.Button;
        class Button { public string Label = "My Button"; }
        class View : Forms.Form {
          private Button mine = new Button();
          private WinButton theirs = new WinButton();
          void Ready() { theirs.Text = mine.Label; }
        }
        """,
    }, referenceDirectory: Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
    Assert.That(result.Report.Items.Any(i => i.Item == "Microsoft.WindowsDesktop.App.Ref"), Is.True);
    Assert.That(result.Files["Program.cs"], Does.Contain("new Button()").And.Contain("mine.Label"));
    WinFormsConversionTests.Compile(result.Files);
  }

  [Test]
  public void Only_the_unsupported_statement_is_guarded_and_unresolved_package_code_is_preserved() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Select.cs"] = """
        using System.Windows.Forms;
        using Vendor.People;
        class View : Form {
          private TextBox edit = new TextBox();
          void Change(Person p) {
            edit.Text = p.Name;
            if (edit.ShortcutsEnabled) edit.Focus();
            p.Save();
          }
        }
        """,
    });
    var code = result.Files["Select.cs"];
    Assert.That(code, Does.Contain("p.Save();").And.Contain("edit.Text = p.Name;"));
    Assert.That(result.Report.Items.Any(i => i.Original?.Contains("ShortcutsEnabled") == true), Is.True);
    Assert.That(result.Report.Items.Any(i => i.Detail.Contains("Vendor")), Is.True);
    var sources = new Dictionary<string, string>(result.Files) {
      ["Vendor.cs"] = "namespace Vendor.People; public class Person { public string Name => \"\"; public void Save() {} }",
    };
    WinFormsConversionTests.Compile(sources);
  }

  [Test]
  public void Both_startup_paths_are_initialized_and_methods_with_similar_names_are_left_alone() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Config { public static void Initialize() {} }
        class Program {
          static void Run(bool arg) {
            Config.Initialize();
            if (arg) Application.Run(new Form());
            else Application.Run(new Form());
          }
        }
        """,
    });
    var code = result.Files["Main.cs"];
    Assert.That(code, Does.Contain("Config.Initialize();").And.Contain("BackendRegistry.Register").And.Contain("Application.Run"));
  }
}
