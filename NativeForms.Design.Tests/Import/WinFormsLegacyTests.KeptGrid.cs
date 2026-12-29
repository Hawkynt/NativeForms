using System.Data;
using System.Drawing;
using System.Reflection;
using Hawkynt.NativeForms.Tests.Fakes;
using Compat = Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1135: projects whose code uses what only the removed DataGrid had, and panel clicks of every button.</summary>
partial class WinFormsLegacyTests {
  private const string KeptGridDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.grid = new System.Windows.Forms.DataGrid();
        this.orders = new System.Windows.Forms.DataGridTableStyle();
        this.name = new System.Windows.Forms.DataGridTextBoxColumn();
        this.note = new Store.NoteColumn();
        this.SuspendLayout();
        this.grid.AllowNavigation = false;
        this.grid.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
        this.grid.CaptionBackColor = System.Drawing.Color.Navy;
        this.grid.CaptionText = "Orders";
        this.grid.DataMember = "";
        this.grid.GridLineStyle = System.Windows.Forms.DataGridLineStyle.None;
        this.grid.HeaderForeColor = System.Drawing.SystemColors.ControlText;
        this.grid.Location = new System.Drawing.Point(8, 8);
        this.grid.Name = "grid";
        this.grid.Size = new System.Drawing.Size(300, 200);
        this.grid.TabIndex = 0;
        this.grid.TableStyles.AddRange(new System.Windows.Forms.DataGridTableStyle[] { this.orders });
        this.grid.CurrentCellChanged += new System.EventHandler(this.grid_CurrentCellChanged);
        this.grid.MouseUp += new System.Windows.Forms.MouseEventHandler(this.grid_MouseUp);
        this.orders.DataGrid = this.grid;
        this.orders.GridColumnStyles.AddRange(new System.Windows.Forms.DataGridColumnStyle[] { this.name, this.note });
        this.orders.HeaderForeColor = System.Drawing.SystemColors.ControlText;
        this.orders.MappingName = "Orders";
        this.name.Format = "";
        this.name.FormatInfo = null;
        this.name.HeaderText = "Name";
        this.name.MappingName = "Name";
        this.name.Width = 90;
        this.note.Alignment = System.Windows.Forms.HorizontalAlignment.Right;
        this.note.HeaderText = "Note";
        this.note.MappingName = "Note";
        this.ClientSize = new System.Drawing.Size(320, 230);
        this.Controls.Add(this.grid);
        ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.DataGrid grid;
      private System.Windows.Forms.DataGridTableStyle orders;
      private System.Windows.Forms.DataGridTextBoxColumn name;
      private Store.NoteColumn note;
    }
    """;

  private const string KeptGridCode = """
    using System;
    using System.Data;
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public class NoteColumn : DataGridTextBoxColumn {
      public string Log = "";
      protected override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, Brush backBrush, Brush foreBrush, bool alignToRight) {
        object value = GetColumnValueAtRow(source, rowNum);
        bool late = value.ToString() == "late";
        if (late) backBrush = new SolidBrush(Color.Red);
        g.FillRectangle(backBrush, bounds);
        g.DrawString("<" + value + ">", DataGridTableStyle.DataGrid.Font, late ? Brushes.White : foreBrush, bounds.X, bounds.Y);
      }
      protected override void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string instantText, bool cellIsVisible) {
        Log += "edit " + rowNum + ";";
        base.Edit(source, rowNum, bounds, readOnly, instantText, cellIsVisible);
      }
      protected override bool Commit(CurrencyManager dataSource, int rowNum) {
        Log += "commit " + rowNum + ";";
        return base.Commit(dataSource, rowNum);
      }
      protected override object GetColumnValueAtRow(CurrencyManager source, int rowNum) {
        return base.GetColumnValueAtRow(source, rowNum).ToString().Trim();
      }
    }
    public class ButtonColumn : DataGridColumnStyle {
      public event EventHandler Pushed;
      protected override void Abort(int rowNum) { }
      protected override bool Commit(CurrencyManager dataSource, int rowNum) { return true; }
      protected override void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string instantText, bool cellIsVisible) { Pushed?.Invoke(rowNum, EventArgs.Empty); }
      protected override int GetMinimumHeight() { return 24; }
      protected override int GetPreferredHeight(Graphics g, object value) { return 24; }
      protected override Size GetPreferredSize(Graphics g, object value) { return new Size(50, 24); }
      protected override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum) { this.Paint(g, bounds, source, rowNum, false); }
      protected override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, bool alignToRight) {
        ControlPaint.DrawButton(g, bounds, ButtonState.Normal);
      }
    }
    public class OrderGrid : DataGrid {
      public int Started;
      public OrderGrid() { CaptionText = "Mine"; AllowSorting = false; VertScrollBar.ValueChanged += (s, e) => Started += 0; }
      public int Position => ListManager.Position;
      protected override void ColumnStartedEditing(Control editingControl) { Started++; base.ColumnStartedEditing(editingControl); }
      public void Open() { OnNavigate(new NavigateEventArgs(true)); }
    }
    public partial class Shop : Form {
      public string Log = "";
      public OrderGrid Mine = new OrderGrid();
      public Shop() {
        InitializeComponent();
        grid.CaptionVisible = true;
        Mine.Bounds = new Rectangle(8, 210, 300, 100);
        DataGridTableStyle style = new DataGridTableStyle();
        style.MappingName = "Orders";
        var push = new ButtonColumn { MappingName = "Name", HeaderText = "Go" };
        push.Pushed += delegate(object sender, EventArgs e) { Log += "push " + sender + ";"; };
        style.GridColumnStyles.Add(push);
        Mine.TableStyles.Add(style);
        Controls.Add(Mine);
      }
      public void Bind(DataSet data) {
        grid.SetDataBinding(data, "Orders");
        Mine.DataSource = data;
        Mine.DataMember = "Orders";
      }
      public string Status => grid.CaptionText + "/" + grid.TableStyles["Orders"].GridColumnStyles.Count + "/" + ((CurrencyManager)BindingContext[grid.DataSource, grid.DataMember]).Position;
      private void grid_CurrentCellChanged(object sender, EventArgs e) { Log += "cell " + grid.CurrentCell.RowNumber + ";"; }
      private void grid_MouseUp(object sender, MouseEventArgs e) {
        DataGrid.HitTestInfo hit = grid.HitTest(new Point(e.X, e.Y));
        if (hit.Type == DataGrid.HitTestType.Caption && e.Button == MouseButtons.Right) Log += "caption;";
      }
    }
    """;

  [Test]
  public void Given_CodeThatNeedsTheOriginalDataGrid_When_Converted_Then_ItKeepsItAsTheCompatibilityPackages() {
    var result = Convert(KeptGridDesigner, KeptGridCode);
    var (designer, code) = (result.Files["Shop.Designer.cs"], result.Files["Shop.cs"]);
    var all = designer + code;
    Assert.Multiple(() => {
      Assert.That(result.UsesCompat, Is.True);
      Assert.That(all, Does.Not.Contain("System.Windows.Forms").And.Not.Contain("DataGridView"), all);
      Assert.That(designer, Does.Contain("this.grid.CaptionText = \"Orders\";").And.Contain("new Hawkynt.NativeForms.WinForms.DataGrid()"));
      Assert.That(code, Does.Contain("class NoteColumn : DataGridTextBoxColumn").And.Contain("using Hawkynt.NativeForms.WinForms;"));
      var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
      Assert.That(attention.Select(i => i.Item).Distinct(), Is.EqualTo(new[] { "DataGrid.OnNavigate" }), string.Join("\n", attention));
      Assert.That(result.Report.Items.First(i => i.Item == "DataGrid" && i.File == "Shop.cs").Detail, Does.Contain("the column style NoteColumn"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var shop = Run(result.Files);
    var data = new DataSet();
    var orders = data.Tables.Add("Orders");
    orders.Columns.Add("Name");
    orders.Columns.Add("Note");
    orders.Rows.Add("Ada", " late ");
    orders.Rows.Add("Grace", "paid");
    shop.GetType().GetMethod("Bind")!.Invoke(shop, [data]);
    var grid = Field<Compat.DataGrid>(shop, "grid");
    var backend = new HeadlessBackend();
    Application.Run(shop, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds.Size == grid.Bounds.Size);
    var paint = canvas.RaisePaint();
    string Get(object owner, string name) => owner.GetType().GetProperty(name)?.GetValue(owner)?.ToString() ?? owner.GetType().GetField(name)!.GetValue(owner)!.ToString()!;
    Assert.Multiple(() => {
      Assert.That(paint.TextDraws.Select(t => t.Text), Is.SupersetOf(new[] { "Orders", "Name", "Note", "Ada", "Grace", "<late>", "<paid>" }));
      Assert.That(paint.Operations.Exists(o => o.StartsWith("fill #FFFF0000", StringComparison.Ordinal)), Is.True, "the class paints a cell of its own colour");
      Assert.That(Get(shop, "Status"), Is.EqualTo("Orders/2/0"));
      Assert.That(grid.TableStyles[0].GridColumnStyles[0].Width, Is.EqualTo(90));
    });

    grid.CurrentCell = new(1, 1);
    var note = Field<object>(shop, "note");
    var mine = shop.GetType().GetField("Mine")!.GetValue(shop)!;
    Assert.Multiple(() => {
      Assert.That(Get(note, "Log"), Does.Contain("edit 1;"));
      Assert.That(Get(shop, "Log"), Does.Contain("cell 1;"));
      Assert.That(Get(shop, "Status"), Is.EqualTo("Orders/2/1"));
      Assert.That(Get(mine, "Position"), Is.EqualTo("1"), "a second grid on the same table follows");
      ((Compat.DataGridTextBoxColumn)note).TextBox.Text = "sent";
      grid.CurrentCell = new(0, 1);
      Assert.That(orders.Rows[1]["Note"], Is.EqualTo("sent"));
      canvas.RaiseMouseDown(20, 4, MouseButtons.Right);
      canvas.RaiseMouseUp(20, 4, MouseButtons.Right);
      Assert.That(Get(shop, "Log"), Does.EndWith("caption;"));
    });
  }

  [Test]
  public void Given_TableStylesForSeveralTables_When_Converted_Then_TheGridKeepsThemAll() {
    var designer = KeptGridDesigner.Replace("new Store.NoteColumn()", "new System.Windows.Forms.DataGridTextBoxColumn()").Replace("Store.NoteColumn", "System.Windows.Forms.DataGridTextBoxColumn")
      .Replace("DataGridTableStyle[] { this.orders }", "DataGridTableStyle[] { this.orders, this.people }")
      .Replace("this.name = new", "this.people = new System.Windows.Forms.DataGridTableStyle();\n    this.name = new")
      .Replace("this.ClientSize", "this.people.MappingName = \"People\";\n    this.ClientSize")
      .Replace("private System.Windows.Forms.DataGridTableStyle orders;", "private System.Windows.Forms.DataGridTableStyle orders;\n  private System.Windows.Forms.DataGridTableStyle people;");
    var result = Convert(designer, """
      using System; using System.Windows.Forms;
      namespace Store;
      public partial class Shop : Form {
        public Shop() { InitializeComponent(); }
        private void grid_CurrentCellChanged(object sender, EventArgs e) { }
        private void grid_MouseUp(object sender, MouseEventArgs e) { }
      }
      """);
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    var grid = Field<Compat.DataGrid>(Run(result.Files), "grid");
    Assert.That(grid.TableStyles.Count, Is.EqualTo(2));
  }

  [Test]
  public void Given_ADataMemberSetInCode_When_Converted_Then_ThePlainGridShowsThatTable() {
    var result = ConvertCode("""
      using System.Data; using System.Windows.Forms;
      namespace Store;
      public class Shop : Form {
        public DataGrid Orders = new DataGrid();
        public Shop() { Controls.Add(Orders); }
        public void Bind(DataSet data, string table) { Orders.DataSource = data; Orders.DataMember = "People"; Orders.SetDataBinding(data, table); }
        public string Shown => Orders.DataMember;
      }
      """);
    Assert.That(result.Files["Shop.cs"], Does.Not.Contain("WINFORMS_ORIGINAL").And.Contain("DataGridView Orders"));
    var shop = Run(result.Files);
    var data = new DataSet();
    data.Tables.Add("People").Columns.Add("Name");
    data.Tables.Add("Orders").Columns.Add("Item");
    data.Tables["Orders"]!.Rows.Add("Bolt");
    shop.GetType().GetMethod("Bind")!.Invoke(shop, [data, "Orders"]);
    var grid = (DataGridView)shop.GetType().GetField("Orders")!.GetValue(shop)!;
    Assert.That((grid.Columns.Single().HeaderText, grid.RowCount), Is.EqualTo(("Item", 1)));
    Assert.That(shop.GetType().GetProperty("Shown")!.GetValue(shop), Is.EqualTo("Orders"));
  }

  [Test]
  public void Given_ADesignedDataMemberAndADataSourceSetInCode_When_Converted_Then_TheDesignedColumnsShowThatTable() {
    var result = Convert("""
      namespace Store;
      partial class Shop {
        private void InitializeComponent() {
          this.grid = new System.Windows.Forms.DataGrid();
          this.style = new System.Windows.Forms.DataGridTableStyle();
          this.item = new System.Windows.Forms.DataGridTextBoxColumn();
          this.grid.DataMember = "Orders";
          this.grid.TableStyles.AddRange(new System.Windows.Forms.DataGridTableStyle[] { this.style });
          this.style.DataGrid = this.grid;
          this.style.GridColumnStyles.AddRange(new System.Windows.Forms.DataGridColumnStyle[] { this.item });
          this.style.MappingName = "Orders";
          this.item.HeaderText = "What";
          this.item.MappingName = "Item";
          this.Controls.Add(this.grid);
        }
        private System.Windows.Forms.DataGrid grid;
        private System.Windows.Forms.DataGridTableStyle style;
        private System.Windows.Forms.DataGridTextBoxColumn item;
      }
      """, """
      using System.Data; using System.Windows.Forms;
      namespace Store;
      public partial class Shop : Form {
        public Shop() { InitializeComponent(); }
        public void Bind(DataSet data) { grid.DataSource = data; }
        public object First => grid[0, 0];
      }
      """);
    Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("DataGridView grid;"));
    var shop = Run(result.Files);
    var data = new DataSet();
    data.Tables.Add("People").Columns.Add("Name");
    data.Tables.Add("Orders").Columns.Add("Item");
    data.Tables["Orders"]!.Rows.Add("Bolt");
    shop.GetType().GetMethod("Bind")!.Invoke(shop, [data]);
    var grid = Field<DataGridView>(shop, "grid");
    Assert.That(grid.Columns.Select(c => c.HeaderText), Is.EqualTo(new[] { "What" }));
    Assert.That(shop.GetType().GetProperty("First")!.GetValue(shop), Is.EqualTo("Bolt"));
  }

  [Test]
  public void Given_ARelationAsTheDataMember_When_Converted_Then_TheGridFollowsTheParentsCurrentRow() {
    var result = ConvertCode("""
      using System.Data; using System.Windows.Forms;
      namespace Store;
      public class Shop : Form {
        public DataGrid Customers = new DataGrid();
        public DataGrid Orders = new DataGrid();
        public Shop() { Controls.Add(Customers); Controls.Add(Orders); }
        public void Bind(DataSet data) { Customers.SetDataBinding(data, "Customers"); Orders.SetDataBinding(data, "Customers.Placed"); }
      }
      """);
    var shop = Run(result.Files);
    var data = new DataSet();
    var (customers, orders) = (data.Tables.Add("Customers"), data.Tables.Add("Orders"));
    customers.Columns.Add("Name");
    orders.Columns.Add("Name");
    orders.Columns.Add("Item");
    data.Relations.Add("Placed", customers.Columns["Name"]!, orders.Columns["Name"]!);
    customers.Rows.Add("Ada");
    customers.Rows.Add("Grace");
    orders.Rows.Add("Ada", "Bolt");
    orders.Rows.Add("Grace", "Nut");
    orders.Rows.Add("Grace", "Gear");
    shop.GetType().GetMethod("Bind")!.Invoke(shop, [data]);
    var (parent, child) = (Field<Compat.DataGrid>(shop, "Customers"), Field<Compat.DataGrid>(shop, "Orders"));
    Assert.That((child.RowCount, child[0, 1]), Is.EqualTo((1, (object)"Bolt")));
    parent.CurrentRowIndex = 1;
    Assert.That((child.RowCount, child[1, 1]), Is.EqualTo((2, (object)"Gear")));
  }

  /// <summary>Visual Basic's WithEvents fields come back from a decompiler as properties.</summary>
  [Test]
  public void Given_AGridInAProperty_When_CodeUsesTheOriginalsMembers_Then_TheProjectKeepsIt() {
    var result = ConvertCode("""
      using System.Drawing; using System.Windows.Forms;
      namespace Store;
      public class Shop : Form {
        private DataGrid _orders;
        internal virtual DataGrid Orders { get => _orders; set => _orders = value; }
        public Shop() {
          Orders = new DataGrid();
          Orders.CaptionText = "Orders";
          Find().CaptionFont = new Font("Arial", 9f);
          Controls.Add(Orders);
        }
        private DataGrid Find() => Orders;
      }
      """);
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    Assert.That(Field<Compat.DataGrid>(Run(result.Files), "_orders").CaptionText, Is.EqualTo("Orders"));
  }

  [Test]
  public void Given_APanelClickHandlerThatReadsTheButton_When_Converted_Then_ItRunsForEveryButton() {
    var result = Convert("""
      namespace Store;
      partial class Shop {
        private void InitializeComponent() {
          this.bar = new System.Windows.Forms.StatusBar();
          this.first = new System.Windows.Forms.StatusBarPanel();
          this.first.Text = "One";
          this.bar.Dock = System.Windows.Forms.DockStyle.None;
          this.bar.Location = new System.Drawing.Point(0, 100);
          this.bar.Size = new System.Drawing.Size(200, 22);
          this.bar.ShowPanels = true;
          this.bar.Panels.AddRange(new System.Windows.Forms.StatusBarPanel[] { this.first });
          this.bar.PanelClick += new System.Windows.Forms.StatusBarPanelClickEventHandler(this.bar_PanelClick);
          this.Controls.Add(this.bar);
        }
        private System.Windows.Forms.StatusBar bar;
        private System.Windows.Forms.StatusBarPanel first;
      }
      """, """
      using System.Windows.Forms;
      namespace Store;
      public partial class Shop : Form {
        public string Log = "";
        public Shop() {
          InitializeComponent();
          bar.PanelClick += (s, e) => { if (e.Button == MouseButtons.Middle) Log += "middle;"; };
          bar.PanelClick += Gone;
          bar.PanelClick -= Gone;
        }
        private void Gone(object sender, StatusBarPanelClickEventArgs e) { Log += "gone;"; }
        private void bar_PanelClick(object sender, StatusBarPanelClickEventArgs e) {
          if (e.Button == MouseButtons.Right) Log += e.StatusBarPanel.Text + " " + e.X + "," + e.Y + " x" + e.Clicks + ";";
        }
      }
      """);
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    Assert.That(result.UsesCompat, Is.True);

    var shop = Run(result.Files);
    var bar = Field<StatusStrip>(shop, "bar");
    var backend = new HeadlessBackend();
    Application.Run(shop, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds.Height == bar.Height);
    canvas.RaisePaint();
    var x = bar.Items[0].Bounds.X + 4;
    foreach (var button in new[] { MouseButtons.Left, MouseButtons.Right, MouseButtons.Middle }) {
      canvas.RaiseMouseDown(x, 9, button);
      canvas.RaiseMouseUp(x, 9, button);
    }
    Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo($"One {x},9 x1;middle;"));
  }
}
