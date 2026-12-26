namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class WinFormsCodeTests {
  [Test]
  public void A_designer_file_finds_its_code_behind_in_another_case() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["mainform.Designer.cs"] = """
        namespace App;
        partial class MainForm {
          private System.Windows.Forms.DataVisualization.Charting.Chart chart1;
          private void InitializeComponent() {
            this.chart1 = new System.Windows.Forms.DataVisualization.Charting.Chart();
            ((System.ComponentModel.ISupportInitialize)(this.chart1)).BeginInit();
            this.SuspendLayout();
            this.Controls.Add(this.chart1);
            ((System.ComponentModel.ISupportInitialize)(this.chart1)).EndInit();
            this.ResumeLayout(false);
          }
        }
        """,
      ["MainForm.cs"] = "namespace App;\npublic partial class MainForm : System.Windows.Forms.Form { public MainForm() { InitializeComponent(); } }\n",
    }, WinFormsReference.Instance.Folder);
    Assert.That(result.Files.Keys, Is.EquivalentTo(new[] { "mainform.Designer.cs", "MainForm.cs" }));
    Assert.That(result.Files["MainForm.cs"], Does.Contain("partial void OnUnsupportedWinFormsMembers()"));
  }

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
    Assert.That(code, Does.Contain("grid.Rows.Add(42, \"Pens\")").And.Contain("DataRow").And.Contain("page").And.Not.Contain("#if WINFORMS_ORIGINAL"));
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
            e.Graphics.FillRectangle(brush, grid.GetCellDisplayRectangle(0, -1, true));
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
            e.Graphics.FillRectangle(System.Drawing.Brushes.Red, e.CellBounds);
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
  public void A_virtual_grids_cell_value_handlers_carry_over() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["View.cs"] = """
        using System.Collections.Generic;
        using System.Windows.Forms;
        class View : Form {
          DataGridView grid = new DataGridView();
          Dictionary<(int, int), object> store = new();
          View() {
            grid.VirtualMode = true;
            grid.Columns.Add("Name", "Name");
            grid.RowCount = 1000;
            grid.CellValueNeeded += new DataGridViewCellValueEventHandler(Needed);
            grid.CellValuePushed += Pushed;
            grid.NewRowNeeded += (s, e) => { };
          }
          void Needed(object sender, DataGridViewCellValueEventArgs e) {
            e.Value = store.TryGetValue((e.ColumnIndex, e.RowIndex), out var v) ? v : "row " + e.RowIndex;
          }
          void Pushed(object sender, DataGridViewCellValueEventArgs e) => store[(e.ColumnIndex, e.RowIndex)] = e.Value;
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files["View.cs"], Does.Contain("e.Value = store.TryGetValue").And.Not.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void A_grids_column_and_row_change_handlers_carry_over() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["View.cs"] = """
        using System.Windows.Forms;
        class View : Form {
          DataGridView grid = new DataGridView();
          string last = "";
          View() {
            grid.ColumnStateChanged += new DataGridViewColumnStateChangedEventHandler(ColumnState);
            grid.AutoSizeColumnModeChanged += new DataGridViewAutoSizeColumnModeEventHandler(ColumnMode);
            grid.ColumnSortModeChanged += (s, e) => last = e.Column.Name;
            grid.RowStateChanged += RowState;
            grid.RowHeightChanged += (s, e) => last = "height";
          }
          void ColumnState(object sender, DataGridViewColumnStateChangedEventArgs e) {
            if (e.StateChanged == DataGridViewElementStates.Frozen) last = e.Column.Name;
          }
          void ColumnMode(object sender, DataGridViewAutoSizeColumnModeEventArgs e) => last = e.PreviousMode.ToString();
          void RowState(object sender, DataGridViewRowStateChangedEventArgs e) => last = e.Row.Index + " " + e.StateChanged;
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files["View.cs"], Does.Contain("e.Row.Index").And.Not.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void A_grid_paint_handler_without_GDI_drawing_carries_over() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["View.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class View : Form {
          DataGridView grid = new DataGridView();
          View() {
            grid.CellPainting += new DataGridViewCellPaintingEventHandler(PaintCell);
            grid.RowPrePaint += Skip;
          }
          void PaintCell(object sender, DataGridViewCellPaintingEventArgs e) {
            if (e.RowIndex != -1) return;
            e.PaintBackground(e.CellBounds, false);
            Rectangle lower = e.CellBounds;
            lower.Y += lower.Height / 2;
            e.PaintContent(lower);
            e.Handled = true;
          }
          void Skip(object sender, DataGridViewRowPrePaintEventArgs e) {
            e.PaintParts &= ~DataGridViewPaintParts.Focus;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files["View.cs"], Does.Contain("e.PaintContent(lower)").And.Not.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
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
            if (edit.Site == null) edit.Focus();
            p.Save();
          }
        }
        """,
    });
    var code = result.Files["Select.cs"];
    Assert.That(code, Does.Contain("p.Save();").And.Contain("edit.Text = p.Name;"));
    Assert.That(result.Report.Items.Any(i => i.Original?.Contains("edit.Site") == true), Is.True);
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
  [Test]
  public void A_project_type_named_like_a_toolkit_type_keeps_its_binding() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Docking/DockContent.cs"] = """
        using System.Windows.Forms;
        namespace Suite.Docking {
          public enum DockState { Unknown, DockLeft, Float }
          public class DockContent : Form {
            public DockState DockState { get; set; }
            public string TabText { get; set; }
          }
        }
        """,
      ["App/Document.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        using Suite.Docking;
        namespace App {
          public class Document : DockContent {
            public Document() {
              TabText = "Notes";
              ClientSize = new Size(300, 200);
              DockState = DockState.DockLeft;
            }
            public static bool Floats(DockState state) => state == DockState.Float;
            public bool Close() {
              var answer = MessageBox.Show("Close?", "Notes", MessageBoxButtons.YesNo);
              return answer == DialogResult.Yes;
            }
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["App/Document.cs"];
    Assert.That(code, Does.Contain("global::Suite.Docking.DockContent").And.Contain("global::Suite.Docking.DockState.DockLeft").And.Not.Contain("#if WINFORMS_ORIGINAL"));
    Assert.That(code, Does.Contain("var answer = "), "an implicitly typed local stays implicit");
    Assert.That(result.Report.Items.Count(i => i.Item is "DockState" or "DockContent"), Is.EqualTo(2), "one clash entry per name");
  }

  [Test]
  public void A_framework_attribute_named_like_a_toolkit_attribute_is_not_ambiguous() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Editor.cs"] = """
        using System.ComponentModel;
        using System.Windows.Forms;
        public class Editor : UserControl {
          [Bindable(true), Browsable(true)]
          public string Code { get; set; }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Editor.cs"], Does.Contain("global::System.ComponentModel.Bindable"));
  }
  [Test]
  public void A_project_type_named_like_a_newer_framework_type_binds_to_the_project() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Range.cs"] = "namespace Editor { public class Range { public int Start; } }",
      ["Sample.cs"] = """
        using System;
        using System.Windows.Forms;
        using Editor;
        public class Sample : Form {
          Range selection = new Range();
          public int Start => selection.Start;
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Sample.cs"], Does.Contain("global::Editor.Range selection = new global::Editor.Range()"));
  }
  // #625: code-behind names the WinForms delegate types of events the toolkit types as EventHandler<TArgs>.
  [Test]
  public void WinForms_event_delegates_in_code_behind_become_typed_event_handlers() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Map.cs"] = """
        using System.ComponentModel;
        using System.Windows.Forms;
        public class Map : UserControl {
          private readonly TextBox box = new TextBox();
          private ScrollEventHandler stored;
          public Map() { stored = new ScrollEventHandler(OnScrolled); }
          public void Subscribe(Map target) {
            target.Scroll += new ScrollEventHandler(OnScrolled);
            target.Scroll += new System.Windows.Forms.ScrollEventHandler(this.OnScrolled);
            box.KeyDown += new KeyEventHandler(OnKey);
          }
          public void Unsubscribe(Map target) {
            target.Scroll -= new ScrollEventHandler(OnScrolled);
            box.KeyDown -= new KeyEventHandler(OnKey);
            ScrollEventHandler local = OnScrolled;
            target.Scroll -= local;
            Attach(target, stored);
          }
          private static void Attach(Map target, ScrollEventHandler handler) => target.Scroll += handler;
          public new event CancelEventHandler Validating {
            add { box.Validating += value; }
            remove { box.Validating -= value; }
          }
          private void OnScrolled(object sender, ScrollEventArgs e) { }
          private void OnKey(object sender, KeyEventArgs e) { }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Map.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("target.Scroll += OnScrolled;").And.Contain("target.Scroll += this.OnScrolled;").And.Contain("target.Scroll -= OnScrolled;"));
      Assert.That(code, Does.Contain("box.KeyDown -= OnKey;"));
      Assert.That(code, Does.Not.Contain("ScrollEventHandler").And.Not.Contain("CancelEventHandler").And.Not.Contain("KeyEventHandler"));
      Assert.That(code, Does.Contain("global::System.EventHandler<global::System.ComponentModel.CancelEventArgs> Validating"));
    });
  }

  [Test]
  public void Invoke_with_a_parameterless_project_delegate_passes_the_method() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pump.cs"] = """
        using System.Windows.Forms;
        public delegate void Finished();
        public delegate void Counted(int count);
        public class Pump {
          private readonly Control owner = new Panel();
          public void End() {
            owner.BeginInvoke(new Finished(OnEnd));
            owner.Invoke(new Finished(this.OnEnd));
            owner.BeginInvoke(new Counted(OnCount), 3);
          }
          private void OnEnd() { }
          private void OnCount(int count) { }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Pump.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("owner.BeginInvoke(OnEnd);").And.Contain("owner.Invoke(this.OnEnd);"));
      Assert.That(code, Does.Contain("owner.BeginInvoke(OnCount, 3);"));
      Assert.That(result.Report.Items.Any(i => i.Item == "BeginInvoke" && i.Outcome == MigrationOutcome.Adjusted), Is.True);
    });
  }
}
