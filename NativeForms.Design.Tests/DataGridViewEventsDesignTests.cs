namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#450: the grid's mouse, paint, virtual-mode and change events and its VirtualMode in the catalog, the
/// property grid's defaults and the <c>.Designer.cs</c> round trip.</summary>
[TestFixture]
internal sealed class DataGridViewEventsDesignTests {
  private const string Form = """
    namespace Sample;

    partial class Orders
    {
        private void InitializeComponent()
        {
            this.grid = new DataGridView();
            this.SuspendLayout();
            this.grid.Name = "grid";
            this.grid.RowCount = 1000;
            this.grid.VirtualMode = true;
            this.grid.CellPainting += this.grid_CellPainting;
            this.grid.CellValueNeeded += this.grid_CellValueNeeded;
            this.grid.ColumnStateChanged += this.grid_ColumnStateChanged;
            this.grid.RowHeaderMouseDoubleClick += this.grid_RowHeaderMouseDoubleClick;
            this.Controls.Add(this.grid);
            this.ResumeLayout(false);
        }

        private DataGridView grid;
    }

    """;

  private static readonly string[] _Events = [
    "CellMouseClick", "CellMouseDoubleClick", "CellMouseDown", "CellMouseUp", "CellMouseMove", "CellMouseEnter", "CellMouseLeave",
    "CellContentDoubleClick", "RowHeaderMouseClick", "RowHeaderMouseDoubleClick", "ColumnHeaderMouseDoubleClick", "ColumnDividerDoubleClick", "RowDividerDoubleClick",
    "CellPainting", "RowPrePaint", "RowPostPaint",
    "CellValueNeeded", "CellValuePushed", "NewRowNeeded",
    "CellEnter", "CellLeave", "RowEnter", "RowLeave", "CellToolTipTextNeeded", "CellContextMenuStripNeeded", "RowContextMenuStripNeeded", "Scroll",
    "AllowUserToAddRowsChanged", "DataSourceChanged", "ReadOnlyChanged", "ColumnAdded", "ColumnRemoved", "ColumnWidthChanged",
    "AutoSizeColumnModeChanged", "ColumnStateChanged", "ColumnSortModeChanged", "RowHeightChanged", "RowStateChanged", "RowErrorTextChanged",
  ];

  [Test]
  public void Given_TheGrid_Then_TheCatalogOffersItsEventsAndVirtualModeWithAFreshInstancesDefault() {
    var info = ToolkitCatalog.Catalog.Find("DataGridView")!;
    var fresh = (DataGridView)info.CreateInstance();

    Assert.Multiple(() => {
      foreach (var e in _Events)
        Assert.That(info.FindEvent(e), Is.Not.Null, e);
      Assert.That(info.FindProperty("VirtualMode")?.PropertyType, Is.EqualTo(typeof(bool)));
      Assert.That(info.GetDefaultValue(info.FindProperty("VirtualMode")!), Is.EqualTo(fresh.VirtualMode));
    });
  }

  [Test]
  public void Given_TheEventsInDesignerCode_Then_TheFileRoundTripsAndTheSceneHasVirtualMode() {
    var doc = DesignDocument.Parse(Form);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    var grid = (DataGridView)scene.Find("grid")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(doc.Write(), Is.EqualTo(Form));
      Assert.That(grid.VirtualMode, Is.True);
      Assert.That(doc.FindComponent("grid")!.Events, Is.EqualTo(new[] {
        new DesignEvent("CellPainting", "grid_CellPainting"),
        new DesignEvent("CellValueNeeded", "grid_CellValueNeeded"),
        new DesignEvent("ColumnStateChanged", "grid_ColumnStateChanged"),
        new DesignEvent("RowHeaderMouseDoubleClick", "grid_RowHeaderMouseDoubleClick"),
      }));
    });
  }

  [Test]
  public void Given_AnEditInThePropertyGrid_Then_TheSettingAndTheHandlerAreWrittenAndReadBack() {
    var doc = DesignDocument.Parse(Form);

    doc.SetProperty("grid", "VirtualMode", DesignValue.Bool(false));
    doc.AddEventHandler("grid", "RowPostPaint", "grid_RowPostPaint");
    doc.AddEventHandler("grid", "CellValuePushed", "grid_CellValuePushed");
    var reread = DesignDocument.Parse(doc.Write());
    var grid = (DataGridView)DesignScene.Build(reread, ToolkitCatalog.Catalog).Find("grid")!;

    Assert.Multiple(() => {
      Assert.That(reread.Diagnostics, Is.Empty);
      Assert.That(grid.VirtualMode, Is.False);
      Assert.That(reread.FindComponent("grid")!.Events, Does.Contain(new DesignEvent("RowPostPaint", "grid_RowPostPaint")));
      Assert.That(reread.FindComponent("grid")!.Events, Does.Contain(new DesignEvent("CellValuePushed", "grid_CellValuePushed")));
    });
  }
}
