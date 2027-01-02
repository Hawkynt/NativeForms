using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #448: the grid appearance members and the WinForms designer's cell-style locals carry over, and the result
/// reopens in the NativeForms designer with the styles applied.
/// </summary>
[TestFixture]
internal sealed class WinFormsCellStyleImportTests {
  // What the Visual Studio designer writes for a styled grid: one local per style, filled member by member.
  private const string Designer = """
    namespace Store;
    partial class Orders {
      private void InitializeComponent() {
        System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle1 = new System.Windows.Forms.DataGridViewCellStyle();
        System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle2 = new System.Windows.Forms.DataGridViewCellStyle();
        System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle3 = new System.Windows.Forms.DataGridViewCellStyle();
        System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle4 = new System.Windows.Forms.DataGridViewCellStyle();
        this.grid = new System.Windows.Forms.DataGridView();
        this.price = new System.Windows.Forms.DataGridViewTextBoxColumn();
        ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
        this.SuspendLayout();
        dataGridViewCellStyle1.BackColor = System.Drawing.Color.LightGray;
        this.grid.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle1;
        this.grid.BackgroundColor = System.Drawing.SystemColors.Window;
        this.grid.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
        this.grid.CellBorderStyle = System.Windows.Forms.DataGridViewCellBorderStyle.SingleHorizontal;
        this.grid.ColumnHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.Single;
        dataGridViewCellStyle2.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
        dataGridViewCellStyle2.BackColor = System.Drawing.SystemColors.Control;
        dataGridViewCellStyle2.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
        dataGridViewCellStyle2.ForeColor = System.Drawing.SystemColors.WindowText;
        dataGridViewCellStyle2.SelectionBackColor = System.Drawing.SystemColors.Highlight;
        dataGridViewCellStyle2.SelectionForeColor = System.Drawing.SystemColors.HighlightText;
        dataGridViewCellStyle2.WrapMode = System.Windows.Forms.DataGridViewTriState.True;
        this.grid.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle2;
        this.grid.ColumnHeadersHeight = 29;
        this.grid.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        this.grid.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { this.price });
        dataGridViewCellStyle3.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(192)))));
        dataGridViewCellStyle3.ForeColor = System.Drawing.SystemColors.ControlText;
        dataGridViewCellStyle3.Padding = new System.Windows.Forms.Padding(2);
        dataGridViewCellStyle3.SelectionBackColor = System.Drawing.SystemColors.Highlight;
        this.grid.DefaultCellStyle = dataGridViewCellStyle3;
        this.grid.EnableHeadersVisualStyles = false;
        this.grid.GridColor = System.Drawing.Color.Silver;
        this.grid.Location = new System.Drawing.Point(12, 12);
        this.grid.Name = "grid";
        this.grid.RowHeadersVisible = false;
        this.grid.RowHeadersWidth = 51;
        this.grid.RowHeadersWidthSizeMode = System.Windows.Forms.DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        this.grid.RowTemplate.Height = 29;
        this.grid.Size = new System.Drawing.Size(400, 200);
        this.grid.TabIndex = 0;
        dataGridViewCellStyle4.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleRight;
        dataGridViewCellStyle4.Format = "N2";
        dataGridViewCellStyle4.NullValue = "-";
        dataGridViewCellStyle4.DataSourceNullValue = null;
        this.price.DefaultCellStyle = dataGridViewCellStyle4;
        this.price.HeaderText = "Price";
        this.price.Name = "price";
        this.ClientSize = new System.Drawing.Size(424, 224);
        this.Controls.Add(this.grid);
        ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.DataGridView grid;
      private System.Windows.Forms.DataGridViewTextBoxColumn price;
    }
    """;

  private const string Code = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Orders : Form {
      public Orders() {
        InitializeComponent();
        grid.DefaultCellStyle.ForeColor = System.Drawing.Color.Navy;
        grid.Columns[0].DefaultCellStyle.Format = "C2";
        grid.ColumnHeadersHeightSizeModeChanged += OnHeaderModeChanged;
        var bold = new DataGridViewCellStyle { BackColor = System.Drawing.Color.Yellow };
        grid.RowsDefaultCellStyle = bold;
        grid.Rows[0].Cells[0].Style.BackColor = System.Drawing.Color.Red;
        grid.Rows[0].Cells[0].ToolTipText = "Overdue";
        grid.Rows[0].Cells[0].ReadOnly = true;
        grid.Rows[0].ContextMenuStrip = new ContextMenuStrip();
        grid.CellStyleChanged += OnCellStyleChanged;
        grid.EditingControlShowing += OnEditingControlShowing;
        grid.Rows[0].HeaderCell.Value = "1";
        grid.Columns[0].HeaderCell.Style.ForeColor = System.Drawing.Color.Navy;
        grid.Columns[0].HeaderCell.SortGlyphDirection = SortOrder.Ascending;
      }
      private void OnEditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e) {
        if (e.Control is DataGridViewTextBoxEditingControl box)
          box.CharacterCasing = CharacterCasing.Upper;
      }
      private void OnComboEditing(object sender, DataGridViewEditingControlShowingEventArgs e) {
        if (e.Control is DataGridViewComboBoxEditingControl combo)
          combo.DropDownStyle = ComboBoxStyle.DropDown;
      }
      private void OnHeaderModeChanged(object sender, DataGridViewAutoSizeModeEventArgs e) { }
      private void OnCellStyleChanged(object sender, DataGridViewCellEventArgs e) { }
    }
    """;

  private static WinFormsConversionResult Convert() => WinFormsConverter.Convert(new Dictionary<string, string> {
    ["Orders.Designer.cs"] = Designer,
    ["Orders.cs"] = Code,
  }, referenceDirectory: WinFormsReference.Instance.Folder);

  [Test]
  public void The_designers_style_locals_become_object_initializers_that_compile() {
    var result = Convert();
    var designer = result.Files["Orders.Designer.cs"];
    WinFormsConversionTests.Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("dataGridViewCellStyle1"), "the locals are gone");
      Assert.That(designer, Does.Contain("this.grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = System.Drawing.Color.LightGray };"));
      Assert.That(designer, Does.Contain("this.grid.ColumnHeaderDefaultCellStyle = new DataGridViewCellStyle { Alignment = global::Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleLeft, Font = "));
      Assert.That(designer, Does.Contain("WrapMode = global::Hawkynt.NativeForms.DataGridViewTriState.True }"));
      Assert.That(designer, Does.Not.Contain("SystemColors.Control,").And.Not.Contain("SystemColors.WindowText").And.Not.Contain("HighlightText"),
        "WinForms' default colours are left to the theme");
      Assert.That(designer, Does.Contain("this.price.DefaultCellStyle = new DataGridViewCellStyle { Alignment = global::Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleRight, Format = \"N2\", NullValue = \"-\", DataSourceNullValue = null };"),
        "DataSourceNullValue carries over (#715)");
      Assert.That(designer, Does.Contain("this.grid.ColumnHeaderHeightSizeMode = global::Hawkynt.NativeForms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;"));
      Assert.That(designer, Does.Contain("this.grid.ShowRowHeaders = false;").And.Contain("this.grid.RowHeaderWidth = 51;").And.Contain("this.grid.ColumnHeaderHeight = 29;"));
      Assert.That(designer, Does.Contain("this.grid.ColumnHeaderBorderStyle = global::Hawkynt.NativeForms.DataGridViewHeaderBorderStyle.Single;"));
      Assert.That(designer, Does.Contain("this.grid.RowTemplate.Height = 29;"));
      Assert.That(result.Report.Items.Any(i => i.Item == "DataGridViewCellStyle.DataSourceNullValue" && i.Outcome == MigrationOutcome.Fallback), Is.False);
    });
  }

  [Test]
  public void A_member_of_a_style_property_is_changed_through_a_copy() {
    var code = Convert().Files["Orders.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("grid.DefaultCellStyle = grid.DefaultCellStyle with { ForeColor = System.Drawing.Color.Navy };"));
      Assert.That(code, Does.Contain("grid.Columns[0].DefaultCellStyle = grid.Columns[0].DefaultCellStyle with { Format = \"C2\" };"));
      Assert.That(code, Does.Contain("grid.ColumnHeaderHeightSizeModeChanged += OnHeaderModeChanged;"));
      Assert.That(code, Does.Contain("new DataGridViewCellStyle { BackColor = System.Drawing.Color.Yellow }"), "a local stays a local");
      Assert.That(code, Does.Contain("grid.Rows[0].Cells[0].Style = grid.Rows[0].Cells[0].Style with { BackColor = System.Drawing.Color.Red };"), "a cell's own style (#715)");
      Assert.That(code, Does.Contain("grid.Rows[0].Cells[0].ToolTipText = \"Overdue\";").And.Contain("grid.Rows[0].Cells[0].ReadOnly = true;"));
      Assert.That(code, Does.Contain("grid.Rows[0].ContextMenuStrip = new ContextMenuStrip();").And.Contain("grid.CellStyleChanged += OnCellStyleChanged;"));
      Assert.That(code, Does.Contain("if (e.Control is DataGridViewTextBoxEditingControl box)"), "the text editing control carries over (#715)");
      Assert.That(code, Does.Contain("private void OnEditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e)"), "the handler itself carries over");
      Assert.That(code, Does.Contain("grid.Rows[0].HeaderCell.Value = \"1\";"), "header cells carry over (#715)");
      Assert.That(code, Does.Contain("grid.Columns[0].HeaderCell.Style = grid.Columns[0].HeaderCell.Style with { ForeColor = System.Drawing.Color.Navy };"));
      Assert.That(code, Does.Contain("grid.Columns[0].HeaderCell.SortGlyphDirection = global::Hawkynt.NativeForms.SortOrder.Ascending;").Or.Contain("grid.Columns[0].HeaderCell.SortGlyphDirection = SortOrder.Ascending;"));
      Assert.That(code, Does.Contain("if (e.Control is DataGridViewComboBoxEditingControl combo)"), "the combo editing control carries over (#715)");
      Assert.That(code[..code.IndexOf("OnUnsupportedWinFormsMembers", StringComparison.Ordinal)], Does.Not.Contain("#if WINFORMS_ORIGINAL"),
        "every cell and row setting and both editing control handlers carry over");
    });
  }

  [Test]
  public void The_import_reopens_in_the_designer_with_the_styles_applied() {
    var designer = Convert().Files["Orders.Designer.cs"];
    var doc = DesignDocument.Parse(designer);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    var grid = (DataGridView)scene.Find("grid")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty, designer);
      Assert.That(doc.Write(), Is.EqualTo(designer), "round trip");
      Assert.That(doc.FindComponent("grid")!.Properties.Single(p => p.Name == "DefaultCellStyle").Value.Kind, Is.EqualTo(DesignValueKind.Constructed));
      Assert.That(grid.AlternatingRowsDefaultCellStyle.BackColor, Is.EqualTo(Color.LightGray));
      Assert.That(grid.DefaultCellStyle.BackColor, Is.EqualTo(Color.FromArgb(255, 255, 192)));
      Assert.That(grid.DefaultCellStyle.Padding, Is.EqualTo(new Padding(2)));
      Assert.That(grid.ColumnHeaderDefaultCellStyle.Font?.Style, Is.EqualTo(FontStyle.Bold));
      Assert.That(grid.ColumnHeaderDefaultCellStyle.WrapMode, Is.EqualTo(DataGridViewTriState.True));
      Assert.That(grid.ColumnHeaderHeightSizeMode, Is.EqualTo(DataGridViewColumnHeadersHeightSizeMode.AutoSize));
      Assert.That(grid.CellBorderStyle, Is.EqualTo(DataGridViewCellBorderStyle.SingleHorizontal));
      Assert.That(grid.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));
      Assert.That(grid.GridColor, Is.EqualTo(Color.Silver));
      Assert.That(grid.EnableHeadersVisualStyles, Is.False);
      Assert.That(grid.ShowRowHeaders, Is.False);
      Assert.That(grid.Columns.Single().DefaultCellStyle.Format, Is.EqualTo("N2"));
      Assert.That(grid.Columns.Single().DefaultCellStyle.Alignment, Is.EqualTo(ContentAlignment.MiddleRight));
      Assert.That(grid.Columns.Single().DefaultCellStyle.IsDataSourceNullValueDefault, Is.False, "the designer's DataSourceNullValue = null");
      Assert.That(grid.Columns.Single().DefaultCellStyle.DataSourceNullValue, Is.Null);
    });
  }
}
