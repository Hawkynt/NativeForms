namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#449: the grid's editing, row management, selection and clipboard settings and events in the catalog and the
/// <c>.Designer.cs</c> round trip.</summary>
[TestFixture]
internal sealed class DataGridViewEditingDesignTests {
  private const string Form = """
    namespace Sample;

    partial class Orders
    {
        private void InitializeComponent()
        {
            this.grid = new DataGridView();
            this.SuspendLayout();
            this.grid.AllowUserToAddRows = false;
            this.grid.AllowUserToDeleteRows = false;
            this.grid.AllowUserToResizeRows = false;
            this.grid.AutoSize = true;
            this.grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnMode.Fill;
            this.grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            this.grid.Name = "grid";
            this.grid.ScrollBars = ScrollBars.Vertical;
            this.grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            this.grid.ShowCellErrors = false;
            this.grid.ShowEditingIcon = false;
            this.grid.ShowRowErrors = false;
            this.grid.StandardTab = true;
            this.grid.CellParsing += this.grid_CellParsing;
            this.grid.DataError += this.grid_DataError;
            this.grid.UserAddedRow += this.grid_UserAddedRow;
            this.grid.RowValidating += this.grid_RowValidating;
            this.Controls.Add(this.grid);
            this.ResumeLayout(false);
        }

        private DataGridView grid;
    }

    """;

  private static readonly string[] _Events = [
    "CellFormatting", "CellParsing", "CellValidated", "CellValueChanged", "DataError", "EditingControlShowing", "DefaultValuesNeeded",
    "UserAddedRow", "UserDeletingRow", "UserDeletedRow", "CancelRowEdit", "RowValidating", "RowValidated", "CellErrorTextNeeded",
    "RowErrorTextNeeded", "RowsAdded", "RowsRemoved", "SortCompare", "Sorted", "SelectionChanged", "DataBindingComplete",
  ];

  [Test]
  public void Given_TheGrid_Then_TheCatalogOffersItsEditingEventsAndDataMember() {
    var info = ToolkitCatalog.Catalog.Find("DataGridView")!;

    Assert.Multiple(() => {
      foreach (var e in _Events)
        Assert.That(info.FindEvent(e), Is.Not.Null, e);
      Assert.That(info.FindProperty("DataMember")?.PropertyType, Is.EqualTo(typeof(string)));
    });
  }

  [Test]
  public void Given_TheSettingsInDesignerCode_Then_TheFileRoundTripsAndTheSceneHasThem() {
    var doc = DesignDocument.Parse(Form);
    var grid = (DataGridView)DesignScene.Build(doc, ToolkitCatalog.Catalog).Find("grid")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(doc.Write(), Is.EqualTo(Form));
      Assert.That(grid.AllowUserToAddRows, Is.False);
      Assert.That(grid.AllowUserToDeleteRows, Is.False);
      Assert.That(grid.AllowUserToResizeRows, Is.False);
      Assert.That(grid.AutoSize, Is.True);
      Assert.That(grid.AutoSizeColumnsMode, Is.EqualTo(DataGridViewAutoSizeColumnMode.Fill));
      Assert.That(grid.ClipboardCopyMode, Is.EqualTo(DataGridViewClipboardCopyMode.EnableWithoutHeaderText));
      Assert.That(grid.ScrollBars, Is.EqualTo(ScrollBars.Vertical));
      Assert.That(grid.SelectionMode, Is.EqualTo(DataGridViewSelectionMode.FullRowSelect));
      Assert.That(grid.ShowCellErrors, Is.False);
      Assert.That(grid.ShowEditingIcon, Is.False);
      Assert.That(grid.ShowRowErrors, Is.False);
      Assert.That(grid.StandardTab, Is.True);
      Assert.That(doc.FindComponent("grid")!.Events, Is.EqualTo(new[] {
        new DesignEvent("CellParsing", "grid_CellParsing"),
        new DesignEvent("DataError", "grid_DataError"),
        new DesignEvent("UserAddedRow", "grid_UserAddedRow"),
        new DesignEvent("RowValidating", "grid_RowValidating"),
      }));
    });
  }

  [Test]
  public void Given_AnEditInThePropertyGrid_Then_TheSettingAndTheHandlerAreWrittenAndReadBack() {
    var doc = DesignDocument.Parse(Form);

    doc.SetProperty("grid", "SelectionMode", DesignValue.Enum("DataGridViewSelectionMode", "CellSelect"));
    doc.SetProperty("grid", "DataMember", DesignValue.String("Orders"));
    doc.AddEventHandler("grid", "UserDeletingRow", "grid_UserDeletingRow");
    var reread = DesignDocument.Parse(doc.Write());
    var grid = (DataGridView)DesignScene.Build(reread, ToolkitCatalog.Catalog).Find("grid")!;

    Assert.Multiple(() => {
      Assert.That(reread.Diagnostics, Is.Empty);
      Assert.That(grid.SelectionMode, Is.EqualTo(DataGridViewSelectionMode.CellSelect));
      Assert.That(grid.DataMember, Is.EqualTo("Orders"));
      Assert.That(reread.FindComponent("grid")!.Events, Does.Contain(new DesignEvent("UserDeletingRow", "grid_UserDeletingRow")));
    });
  }
}
