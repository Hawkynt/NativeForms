using System.ComponentModel;
using System.Data;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
using HitTestType = Hawkynt.NativeForms.WinForms.DataGrid.HitTestType;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1135: the compatibility package's <c>DataGrid</c>, for code that uses what only the original had.</summary>
[TestFixture]
internal sealed class WinFormsDataGridCompatTests {
  private static DataTable Orders() {
    var table = new DataTable("Orders");
    table.Columns.Add("Id", typeof(int));
    table.Columns.Add("Item", typeof(string));
    table.Columns.Add("Paid", typeof(bool));
    table.Rows.Add(10, "Bolt", true);
    table.Rows.Add(9, "Nut", false);
    table.Rows.Add(100, DBNull.Value, false);
    table.AcceptChanges();
    return table;
  }

  private static HeadlessCanvasPeer Realize(DataGrid grid, out HeadlessBackend backend, params Control[] others) {
    backend = new();
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    if (grid.Width < 200)
      grid.Bounds = new(0, 0, 400, 200);
    form.Controls.Add(grid);
    foreach (var other in others)
      form.Controls.Add(other);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(peer => peer.Bounds.Size == grid.Bounds.Size);
  }

  private static HeadlessCanvasPeer Realize(DataGrid grid) => Realize(grid, out _);

  private static List<string> Texts(HeadlessCanvasPeer canvas) => [.. canvas.RaisePaint().TextDraws.Select(draw => draw.Text)];

  [Test]
  public void Given_ACaption_When_TheGridIsPainted_Then_ItLiesAboveTheHeadersInBold() {
    var grid = new DataGrid { CaptionText = "All orders", DataSource = Orders() };
    var canvas = Realize(grid);

    var paint = canvas.RaisePaint();
    Assert.That(paint.TextDraws.Single(draw => draw.Text == "All orders").Font.Style, Is.EqualTo(FontStyle.Bold));
    Assert.That(paint.TextDraws.Select(draw => draw.Text), Does.Contain("Id").And.Contain("Bolt"));
    Assert.That(grid.HitTest(5, 5).Type, Is.EqualTo(HitTestType.Caption));

    var withCaption = grid.GetCellBounds(0, 0).Y;
    var changes = 0;
    grid.CaptionVisibleChanged += (_, _) => ++changes;
    grid.CaptionVisible = false;
    Assert.That(Texts(canvas), Does.Not.Contain("All orders"));
    Assert.That(grid.GetCellBounds(0, 0).Y, Is.LessThan(withCaption), "the headers move up");
    Assert.That(changes, Is.EqualTo(1));
  }

  [Test]
  public void Given_HiddenColumnHeaders_When_TheCaptionShows_Then_OnlyTheCaptionIsAboveTheRows() {
    var grid = new DataGrid { CaptionText = "All orders", ColumnHeadersVisible = false, DataSource = Orders() };
    var canvas = Realize(grid);

    Assert.That(grid.GetCellBounds(0, 0).Y, Is.InRange(15, 30));
    grid.CaptionVisible = false;
    Assert.That(grid.GetCellBounds(0, 0).Y, Is.Zero);
    Assert.That(Texts(canvas), Does.Not.Contain("Id"));
  }

  [Test]
  public void Given_AClickOnTheCaption_When_SortingIsOn_Then_OnlyAClickOnTheHeaderSortsByValue() {
    var grid = new DataGrid { DataSource = Orders() };
    var canvas = Realize(grid);
    canvas.RaisePaint();
    var header = grid.GetCellBounds(0, 0);

    canvas.RaiseMouseDown(header.X + 20, 4);
    canvas.RaiseMouseUp(header.X + 20, 4);
    Assert.That(Texts(canvas).FindAll(text => text is "10" or "9" or "100"), Is.EqualTo(new[] { "10", "9", "100" }));

    canvas.RaiseMouseDown(header.X + 20, header.Y - 4);
    canvas.RaiseMouseUp(header.X + 20, header.Y - 4);
    Assert.That(Texts(canvas).FindAll(text => text is "10" or "9" or "100"), Is.EqualTo(new[] { "9", "10", "100" }), "numbers, not texts");
  }

  [Test]
  public void Given_AllowSortingIsOff_When_AHeaderIsClicked_Then_TheRowsStay() {
    var grid = new DataGrid { AllowSorting = false, DataSource = Orders() };
    var canvas = Realize(grid);
    canvas.RaisePaint();
    var header = grid.GetCellBounds(0, 0);
    canvas.RaiseMouseDown(header.X + 20, header.Y - 4);
    canvas.RaiseMouseUp(header.X + 20, header.Y - 4);

    Assert.That(Texts(canvas).FindAll(text => text is "10" or "9" or "100"), Is.EqualTo(new[] { "10", "9", "100" }));
  }

  [Test]
  public void Given_ATableWithoutAStyle_When_ItIsShown_Then_EveryFieldGetsAColumnOfThePreferredWidth() {
    var data = new DataSet();
    data.Tables.Add(Orders());
    var grid = new DataGrid { PreferredColumnWidth = 60 };
    grid.SetDataBinding(data, "Orders");
    var canvas = Realize(grid);

    Assert.That(grid.Columns.Select(column => (column.HeaderText, column.Width)), Is.EqualTo(new[] { ("Id", 60), ("Item", 60), ("Paid", 60) }));
    Assert.That(grid.Columns[2].Kind, Is.EqualTo(DataGridViewColumnKind.Check));
    Assert.That(Texts(canvas), Does.Contain("(null)"));
    grid.PreferredColumnWidth = 90;
    Assert.That(grid.Columns[0].Width, Is.EqualTo(90));
  }

  [Test]
  public void Given_TwoTableStyles_When_AnotherTableIsShown_Then_TheStyleOfItsNameApplies() {
    var data = new DataSet();
    data.Tables.Add(Orders());
    data.Tables.Add("People").Columns.Add("Name");
    data.Tables["People"]!.Rows.Add("Ada");
    var orders = new DataGridTableStyle { MappingName = "Orders", AllowSorting = false, BackColor = Color.Beige };
    orders.GridColumnStyles.Add(new DataGridTextBoxColumn { MappingName = "Item", HeaderText = "What", Width = 120, NullText = "-" });
    orders.GridColumnStyles.Add(new DataGridTextBoxColumn { MappingName = "Gone", HeaderText = "Gone" });
    orders.GridColumnStyles.Add(new DataGridTextBoxColumn { MappingName = "Id", HeaderText = "No.", Format = "000", Alignment = ContentAlignment.MiddleRight });
    var people = new DataGridTableStyle { MappingName = "People" };
    var grid = new DataGrid { TableStyles = { orders, people } };
    grid.SetDataBinding(data, "Orders");
    var canvas = Realize(grid);

    Assert.That(grid.Columns.Select(column => (column.HeaderText, column.Width)), Is.EqualTo(new[] { ("What", 120), ("No.", 75) }), "a column of no field is left out");
    Assert.That(Texts(canvas), Does.Contain("010").And.Contain("-"));
    Assert.That(grid.DefaultCellStyle.BackColor, Is.EqualTo(Color.Beige));

    grid.DataMember = "People";
    Assert.That(grid.Columns.Select(column => column.HeaderText), Is.EqualTo(new[] { "Name" }));
    Assert.That(people.GridColumnStyles["name"]!.Width, Is.EqualTo(75), "the columns the grid made are in the style");
    people.GridColumnStyles["Name"]!.Width = 200;
    Assert.That(grid.Columns[0].Width, Is.EqualTo(200));
    Assert.That(Texts(canvas), Does.Contain("Ada"));
  }

  [Test]
  public void Given_ATableStyleAddedAfterTheData_When_TheListChanges_Then_TheGridFollows() {
    var table = Orders();
    var grid = new DataGrid { DataSource = table };
    var canvas = Realize(grid);
    var style = new DataGridTableStyle { MappingName = "Orders" };
    grid.TableStyles.Clear();
    style.GridColumnStyles.Add(new DataGridTextBoxColumn { MappingName = "Item", HeaderText = "What" });
    grid.TableStyles.Add(style);
    Assert.That(grid.Columns.Select(column => column.HeaderText), Is.EqualTo(new[] { "What" }));

    table.Rows.Add(5, "Washer", false);
    table.Rows[0]["Item"] = "Screw";
    Assert.That(Texts(canvas), Does.Contain("Washer").And.Contain("Screw").And.Not.Contain("Bolt"));
  }

  [Test]
  public void Given_ABoundGrid_When_TheCurrentRowMoves_Then_TheListAndTheGridAgree() {
    var table = Orders();
    var grid = new Probe { DataSource = table };
    Realize(grid);
    var manager = (CurrencyManager)grid.BindingContext![table];

    Assert.That(grid.List, Is.SameAs(manager));
    grid.CurrentRowIndex = 2;
    Assert.That(manager.Position, Is.EqualTo(2));
    manager.Position = 1;
    Assert.That((grid.CurrentRowIndex, grid.CurrentCell.RowNumber), Is.EqualTo((1, 1)));
    grid.CurrentCell = new(0, 1);
    Assert.That((manager.Position, grid.CurrentColumnIndex), Is.EqualTo((0, 1)));
    Assert.That(grid[1, 1], Is.EqualTo("Nut"));
    grid[1, 1] = "Pin";
    Assert.That(table.Rows[1]["Item"], Is.EqualTo("Pin"));
    Assert.That(grid[new DataGridCell(0, 0)], Is.EqualTo(10));

    grid.Select(1);
    grid.Select(2);
    Assert.That((grid.IsSelected(0), grid.IsSelected(1), grid.IsSelected(2)), Is.EqualTo((false, true, true)));
    grid.UnSelect(2);
    Assert.That(grid.IsSelected(2), Is.False);
  }

  [Test]
  public void Given_AColumnClassWithItsOwnPaint_When_TheGridIsPainted_Then_ItPaintsEveryCellOfItsColumn() {
    var column = new Shouting { MappingName = "Item", HeaderText = "What" };
    var style = new DataGridTableStyle { MappingName = "Orders", GridColumnStyles = { column, new DataGridTextBoxColumn { MappingName = "Id" } } };
    var grid = new DataGrid { TableStyles = { style }, DataSource = Orders() };
    var canvas = Realize(grid);

    var texts = Texts(canvas);
    Assert.That(texts, Does.Contain("BOLT!").And.Contain("NUT!").And.Contain("10").And.Not.Contain("Bolt"));
    Assert.That(column.Rows, Is.SupersetOf(new[] { 0, 1, 2 }));
    var cell = grid.GetCellBounds(0, 0);
    Assert.That(column.First, Is.EqualTo(new Rectangle(cell.X, cell.Y, cell.Width - 1, cell.Height - 1)), "the cell without its lines");
    Assert.That(column.GridOf, Is.SameAs(grid));
  }

  [Test]
  public void Given_ATextColumnClass_When_AnotherCellBecomesCurrent_Then_TheEditIsCommittedAndTheNextOneStarts() {
    var table = Orders();
    var column = new Shouting { MappingName = "Item" };
    var grid = new Probe { TableStyles = { new DataGridTableStyle { MappingName = "Orders", GridColumnStyles = { column } } }, DataSource = table };
    var other = new TextBox { Bounds = new(0, 300, 100, 20) };
    Realize(grid, out _, other);

    grid.Focus();
    Assert.That(column.Log, Is.EqualTo(new[] { "edit 0" }));
    Assert.That((column.TextBox.Visible, column.TextBox.Text, grid.Started), Is.EqualTo((true, "Bolt", 0)));
    column.TextBox.Text = "Rivet";
    Assert.That(grid.Started, Is.EqualTo(1), "the grid hears of the first change");
    column.TextBox.Text = "Rivets";
    Assert.That(grid.Started, Is.EqualTo(1));

    grid.CurrentRowIndex = 1;
    Assert.That(column.Log, Is.EqualTo(new[] { "edit 0", "commit 0", "edit 1" }));
    Assert.That((table.Rows[0]["Item"], column.TextBox.Text), Is.EqualTo(((object)"Rivets", "Nut")));

    column.TextBox.Text = "Lost";
    Assert.That(grid.Key(new(Keys.Escape)), Is.True);
    Assert.That(column.Log[3..], Is.EqualTo(new[] { "abort 1", "edit 1" }));
    Assert.That((table.Rows[1]["Item"], column.TextBox.Text), Is.EqualTo(((object)"Nut", "Nut")));

    column.TextBox.Text = "Kept";
    Assert.That(grid.Key(new(Keys.Enter)), Is.True);
    Assert.That((table.Rows[1]["Item"], grid.CurrentRowIndex), Is.EqualTo(((object)"Kept", 2)));
    Assert.That(column.TextBox.Text, Is.EqualTo("(null)"));

    column.TextBox.Text = "Last";
    other.Focus();
    Assert.That(table.Rows[2]["Item"], Is.EqualTo("Last"), "leaving the grid commits");
    Assert.That(column.TextBox.Visible, Is.False);
  }

  [Test]
  public void Given_AColumnThatRefusesAValue_When_AnotherCellIsChosen_Then_TheCellStaysCurrent() {
    var table = Orders();
    var column = new Shouting { MappingName = "Id", Refuses = true };
    var grid = new Probe { TableStyles = { new DataGridTableStyle { MappingName = "Orders", GridColumnStyles = { column } } }, DataSource = table };
    Realize(grid);
    grid.Focus();
    column.TextBox.Text = "77";

    grid.CurrentRowIndex = 1;
    Assert.That((grid.CurrentCell.RowNumber, table.Rows[0]["Id"]), Is.EqualTo((0, (object)10)));
    column.Refuses = false;
    grid.CurrentRowIndex = 1;
    Assert.That((grid.CurrentCell.RowNumber, table.Rows[0]["Id"]), Is.EqualTo((1, (object)77)));
  }

  [Test]
  public void Given_AReadOnlyColumnClass_When_ItIsEdited_Then_ItsEditIsToldSo() {
    var column = new Shouting { MappingName = "Item", ReadOnly = true };
    var grid = new DataGrid { TableStyles = { new DataGridTableStyle { MappingName = "Orders", GridColumnStyles = { column } } }, DataSource = Orders() };
    Realize(grid);
    grid.Focus();
    Assert.That((column.LastReadOnly, column.TextBox.ReadOnly), Is.EqualTo((true, true)));
  }

  [Test]
  public void Given_AStockColumn_When_ItIsEditedInTheGrid_Then_TheTableTakesTheValueInItsType() {
    var table = Orders();
    var grid = new Probe { DataSource = table };
    Realize(grid);

    Assert.That(grid.BeginEdit(grid.TableColumns[0], 1), Is.True);
    ((TextBox)grid.EditingControl!).Text = "42";
    Assert.That(grid.Started, Is.EqualTo(1));
    Assert.That(grid.EndEdit(grid.TableColumns[0], 1, false), Is.True);
    grid.ListManagerEnd();
    Assert.That(table.Rows[1]["Id"], Is.EqualTo(42));
    grid.ReadOnly = true;
    Assert.That(grid.BeginEdit(grid.TableColumns[0], 1), Is.False);
  }

  [Test]
  public void Given_AClassOfTheGrid_When_ItMakesItsOwnColumns_Then_TheyAreShown() {
    var grid = new Probe { MakesOwn = true, DataSource = Orders() };
    Realize(grid);
    Assert.That(grid.TableColumns, Has.All.InstanceOf<Shouting>());
    Assert.That(grid.Made, Is.EqualTo(new[] { "Id", "Item", "Paid" }));
  }

  [Test]
  public void Given_AScrollHook_When_TheGridScrolls_Then_TheHookAndTheScrollBarKnow() {
    var table = Orders();
    for (var i = 0; i < 100; ++i)
      table.Rows.Add(i, "Item " + i, false);
    var grid = new Probe { DataSource = table, Bounds = new(0, 0, 220, 150) };
    var canvas = Realize(grid);
    canvas.RaisePaint();
    var scrolls = 0;
    ((DataGrid)grid).Scroll += (_, _) => ++scrolls;

    canvas.RaiseMouseWheel(-120, 60, 60);
    Assert.That(grid.TopRow, Is.GreaterThan(0));
    Assert.That((grid.Vertical, scrolls), Is.EqualTo((new[] { grid.TopRow }, 1)));
    Assert.That((grid.VerticalBar.Value, grid.VerticalBar.Maximum, grid.VerticalBar.Visible), Is.EqualTo((grid.TopRow, 102, true)));

    grid.VerticalBar.Value = 20;
    Assert.That((grid.TopRow, scrolls), Is.EqualTo((20, 2)));
    grid.HorizontalBar.Value = 30;
    Assert.That((grid.HorizontalOffset, scrolls, grid.Horizontal), Is.EqualTo((30, 3, new[] { 30 })));
  }

  [Test]
  public void Given_NavigationMembers_When_TheyAreUsed_Then_TheyKeepTheirValuesAndDoNothing() {
    var grid = new DataGrid { DataSource = Orders(), AllowNavigation = false, ParentRowsVisible = false, FlatMode = true };
    Realize(grid);
    grid.Expand(-1);
    grid.NavigateTo(0, "Lines");
    grid.NavigateBack();
    Assert.That((grid.AllowNavigation, grid.ParentRowsVisible, grid.FlatMode, grid.IsExpanded(0)), Is.EqualTo((false, false, true, false)));
  }

  [Test]
  public void Given_ACheckColumnWithItsOwnValues_When_ACellIsToggled_Then_TheyAreStored() {
    var table = new DataTable("T");
    table.Columns.Add("Flag", typeof(string));
    table.Rows.Add("Y");
    var column = new DataGridBoolColumn { MappingName = "Flag", TrueValue = "Y", FalseValue = "N" };
    var grid = new DataGrid { TableStyles = { new DataGridTableStyle { MappingName = "T", GridColumnStyles = { column } } }, DataSource = table };
    var canvas = Realize(grid);
    canvas.RaisePaint();
    var cell = grid.GetCellBounds(0, 0);
    canvas.RaiseMouseDown(cell.X + cell.Width / 2, cell.Y + cell.Height / 2);
    canvas.RaiseMouseUp(cell.X + cell.Width / 2, cell.Y + cell.Height / 2);
    Assert.That(grid[0, 0], Is.EqualTo("N"));
  }

  private sealed class Shouting : DataGridTextBoxColumn {
    public readonly List<string> Log = [];
    public readonly List<int> Rows = [];
    public Rectangle First;
    public bool Refuses;
    public bool LastReadOnly;
    public DataGrid? GridOf => this.DataGridTableStyle?.DataGrid;

    protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, Brush backBrush, Brush foreBrush, bool alignToRight) {
      if (this.Rows.Count == 0)
        First = bounds;
      this.Rows.Add(rowNum);
      this.PaintText(g, bounds, this.GetColumnValueAtRow(source, rowNum)?.ToString()!.ToUpperInvariant() + "!", backBrush, foreBrush, alignToRight);
    }

    protected internal override void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string? displayText, bool cellIsVisible) {
      this.Log.Add($"edit {rowNum}");
      this.LastReadOnly = readOnly;
      base.Edit(source, rowNum, bounds, readOnly, displayText, cellIsVisible);
    }

    protected internal override bool Commit(CurrencyManager dataSource, int rowNum) {
      if (this.Refuses)
        return false;
      this.Log.Add($"commit {rowNum}");
      return base.Commit(dataSource, rowNum);
    }

    protected internal override void Abort(int rowNum) {
      this.Log.Add($"abort {rowNum}");
      base.Abort(rowNum);
    }
  }

  private sealed class Probe : DataGrid {
    public readonly List<string> Made = [];
    public readonly List<int> Vertical = [];
    public readonly List<int> Horizontal = [];
    public bool MakesOwn;
    public int Started;
    public CurrencyManager? List => this.ListManager;
    public ScrollBar VerticalBar => this.VertScrollBar;
    public ScrollBar HorizontalBar => this.HorizScrollBar;
    public List<DataGridColumnStyle> TableColumns { get; } = [];

    public bool Key(KeyEventArgs e) => this.ProcessGridKey(e);
    public void ListManagerEnd() => this.ListManager!.EndCurrentEdit();

    protected override DataGridColumnStyle CreateGridColumn(PropertyDescriptor prop, bool isDefault) {
      if (this.TableColumns.Count == 3)
        this.TableColumns.Clear();
      this.Made.Add(prop.Name);
      if (this.Made.Count > 3)
        this.Made.RemoveAt(0);
      var column = this.MakesOwn ? new Shouting { PropertyDescriptor = prop } : base.CreateGridColumn(prop, isDefault);
      this.TableColumns.Add(column);
      return column;
    }

    protected internal override void ColumnStartedEditing(Control editingControl) => ++this.Started;

    protected override void GridVScrolled(object? sender, ScrollEventArgs se) {
      this.Vertical.Add(se.NewValue);
      base.GridVScrolled(sender, se);
    }

    protected override void GridHScrolled(object? sender, ScrollEventArgs se) {
      this.Horizontal.Add(se.NewValue);
      base.GridHScrolled(sender, se);
    }
  }
}
