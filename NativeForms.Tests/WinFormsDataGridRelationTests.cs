using System.ComponentModel;
using System.Data;
using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
#if !NETFRAMEWORK // there for every file
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif
using HitTestType = Hawkynt.NativeForms.WinForms.DataGrid.HitTestType;

namespace Hawkynt.NativeForms.Tests;

/// <summary>A customer whose orders are a list of its own, and whose tags are an array, which is no relation.</summary>
[Bindable]
internal sealed partial class RelatedCustomer {
  public string Name { get; init; } = string.Empty;
  public List<RelatedOrder> Orders { get; } = [];
  public string[] Tags { get; } = [];
}

[Bindable]
internal sealed partial class RelatedOrder {
  public string Item { get; init; } = string.Empty;
}

/// <summary>#1136: the compatibility package's <c>DataGrid</c> expands rows to links, follows them to related rows and comes back.</summary>
[TestFixture]
internal sealed class WinFormsDataGridRelationTests {
  /// <summary>Customers with their orders, those with their lines.</summary>
  private static DataSet Shop() {
    var data = new DataSet("Shop");
    var (customers, orders, lines) = (data.Tables.Add("Customers"), data.Tables.Add("Orders"), data.Tables.Add("Lines"));
    customers.Columns.Add("Id", typeof(int));
    customers.Columns.Add("Name");
    orders.Columns.Add("No", typeof(int));
    orders.Columns.Add("Customer", typeof(int));
    orders.Columns.Add("Item");
    lines.Columns.Add("Order", typeof(int));
    lines.Columns.Add("Text");
    customers.Rows.Add(1, "Ada");
    customers.Rows.Add(2, "Grace");
    customers.Rows.Add(3, "Linus");
    orders.Rows.Add(10, 1, "Bolt");
    orders.Rows.Add(20, 2, "Nut");
    orders.Rows.Add(21, 2, "Gear");
    lines.Rows.Add(21, "Small");
    data.Relations.Add("Placed", customers.Columns["Id"]!, orders.Columns["Customer"]!);
    data.Relations.Add("Contains", orders.Columns["No"]!, lines.Columns["Order"]!);
    data.AcceptChanges();
    return data;
  }

  private static T Bound<T>(T grid, DataSet data, string member = "Customers") where T : DataGrid {
    grid.SetDataBinding(data, member);
    return grid;
  }

  private static HeadlessCanvasPeer Realize(DataGrid grid, params Control[] others) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    if (grid.Bounds.Location == default && grid.Size == new DataGrid().Size)
      grid.Bounds = new(0, 0, 500, 300);
    form.Controls.Add(grid);
    foreach (var other in others)
      form.Controls.Add(other);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(peer => peer.Bounds.Size == grid.Bounds.Size);
  }

  private static List<string> Texts(HeadlessCanvasPeer canvas) => [.. canvas.RaisePaint().TextDraws.Select(draw => draw.Text)];

  private static void Click(HeadlessCanvasPeer canvas, Point point) {
    canvas.RaiseMouseDown(point.X, point.Y);
    canvas.RaiseMouseUp(point.X, point.Y);
  }

  /// <summary>The middle of the first drawing of a text.</summary>
  private static Point Of(HeadlessCanvasPeer canvas, string text) {
    var bounds = canvas.RaisePaint().TextRects.First(draw => draw.Text == text).Bounds;
    return new(bounds.X + 3, bounds.Y + bounds.Height / 2);
  }

  /// <summary>Whether a text is painted in a colour.</summary>
  private static bool Paints(HeadlessCanvasPeer canvas, string text, Color color)
    => canvas.RaisePaint().Operations.Exists(operation => operation.StartsWith($"text \"{text}\" #{color.ToArgb():X8}", StringComparison.Ordinal));

  /// <summary>The middle of the expander of a row, at the right end of its header.</summary>
  private static Point Expander(DataGrid grid, int row) => new(grid.GetCellBounds(row, 0) is var cell ? cell.X - 9 : 0, cell.Y + cell.Height / 2);

  [Test]
  public void Given_ATableWithARelation_When_ARowExpands_Then_ItsLinkShowsBelowItsCells() {
    var grid = Bound(new DataGrid(), Shop());
    var canvas = Realize(grid);
    Assert.That(Texts(canvas), Does.Contain("Ada").And.Not.Contain("Placed"));
    var (first, second) = (grid.GetCellBounds(0, 0), grid.GetCellBounds(1, 0));

    grid.Expand(0);
    var paint = canvas.RaisePaint();
    var link = paint.TextRects.Single(draw => draw.Text == "Placed");
    Assert.Multiple(() => {
      Assert.That((grid.IsExpanded(0), grid.IsExpanded(1)), Is.EqualTo((true, false)));
      Assert.That(Paints(canvas, "Placed", grid.LinkColor), Is.True);
      Assert.That(link.Bounds.Y, Is.GreaterThanOrEqualTo(first.Bottom));
      Assert.That(link.Bounds.Bottom, Is.LessThanOrEqualTo(grid.GetCellBounds(1, 0).Y), "between the row and the next one");
      Assert.That(grid.GetCellBounds(0, 0), Is.EqualTo(first), "the cells keep their size, and with them the editors and custom columns");
      Assert.That(grid.GetCellBounds(1, 0).Y, Is.GreaterThan(second.Y));
      Assert.That(grid.Rows[0].Height, Is.EqualTo(first.Height));
      Assert.That(grid.GetRowDisplayRectangle(0, false).Bottom, Is.EqualTo(grid.GetCellBounds(1, 0).Y));
      Assert.That(grid.HitTest(grid.GetCellBounds(1, 0).X + 2, grid.GetCellBounds(1, 0).Y + 2).Row, Is.EqualTo(1));
    });

    grid.Collapse(0);
    Assert.That((grid.IsExpanded(0), grid.GetCellBounds(1, 0)), Is.EqualTo((false, second)));
    grid.Expand(-1);
    Assert.That(Texts(canvas).Count(text => text == "Placed"), Is.EqualTo(3));
    grid.Collapse(-1);
    Assert.That(Texts(canvas), Does.Not.Contain("Placed"));
  }

  [Test]
  public void Given_ARowThatIsNotThere_When_ItIsUsed_Then_TheGridSaysSo() {
    var grid = Bound(new DataGrid(), Shop());
    Realize(grid);
    Assert.Multiple(() => {
      Assert.That(() => grid.Expand(-2), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => grid.Collapse(3), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => grid.IsExpanded(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => grid.NavigateTo(3, "Placed"), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => new DataGrid().Expand(-1), Throws.Nothing, "a grid without rows");
    });
  }

  [Test]
  public void Given_ATableWithoutRelations_When_ItExpands_Then_NothingHappens() {
    var grid = Bound(new DataGrid(), Shop(), "Lines");
    var canvas = Realize(grid);
    var before = canvas.RaisePaint().Operations;
    grid.Expand(-1);
    Assert.That((grid.IsExpanded(0), canvas.RaisePaint().Operations), Is.EqualTo((false, before)));
  }

  [Test]
  public void Given_AnExpander_When_ItIsClicked_Then_TheRowExpandsAndCollapses() {
    var grid = Bound(new DataGrid(), Shop());
    var canvas = Realize(grid);
    canvas.RaisePaint();
    Click(canvas, Expander(grid, 1));
    Assert.That((grid.IsExpanded(1), grid.CurrentRowIndex), Is.EqualTo((true, 0)));
    Click(canvas, Expander(grid, 1));
    Assert.That(grid.IsExpanded(1), Is.False);
  }

  [Test]
  public void Given_ALink_When_ItIsClicked_Then_TheGridShowsTheRelatedRowsUnderTheirParentRow() {
    var data = Shop();
    var grid = Bound(new DataGrid { CaptionText = "Shop" }, data);
    var ways = new List<bool>();
    grid.Navigate += (_, e) => ways.Add(e.Forward);
    var canvas = Realize(grid);
    grid.Expand(1);

    Click(canvas, Of(canvas, "Placed"));
    var texts = Texts(canvas);
    Assert.Multiple(() => {
      Assert.That((grid.DataMember, grid.DataSource), Is.EqualTo(("Customers.Placed", data)));
      Assert.That(texts, Is.SupersetOf(new[] { "Shop", "Customers: ", "Id: ", "2", "Name: ", "Grace", "No", "Item", "Nut", "Gear" }));
      Assert.That(texts, Does.Not.Contain("Bolt").And.Not.Contain("Ada").And.Not.Contain("Placed"));
      Assert.That(ways, Is.EqualTo(new[] { true }));
      Assert.That(grid.CurrentRowIndex, Is.Zero);
    });

    grid.NavigateTo(1, "contains");
    Assert.That(grid.DataMember, Is.EqualTo("Customers.Placed.Contains"));
    Assert.That(Texts(canvas), Is.SupersetOf(new[] { "Customers: ", "Orders: ", "21", "Gear", "Small" }));

    grid.NavigateBack();
    Assert.That((grid.DataMember, grid.CurrentRowIndex), Is.EqualTo(("Customers.Placed", 1)));
    grid.NavigateBack();
    Assert.That((grid.DataMember, grid.CurrentRowIndex, grid.IsExpanded(1), grid.IsExpanded(0)), Is.EqualTo(("Customers", 1, true, false)));
    grid.NavigateBack();
    Assert.That(ways, Is.EqualTo(new[] { true, true, false, false }), "without a parent row nothing happens");
    Assert.That(Texts(canvas), Does.Not.Contain("Customers: "));
  }

  [Test]
  public void Given_ATableAsTheSource_When_ItNavigates_Then_TheRelationIsTheMember() {
    var data = Shop();
    var grid = new DataGrid { DataSource = data.Tables["Customers"] };
    var canvas = Realize(grid);
    grid.NavigateTo(1, "Placed");
    Assert.That((grid.DataMember, grid.RowCount, grid[1, 2]), Is.EqualTo(("Placed", 2, (object)"Gear")));
    grid.NavigateBack();
    Assert.That((grid.DataMember, grid.RowCount, grid[1, 1]), Is.EqualTo((string.Empty, 3, (object)"Grace")));
    Assert.That(Texts(canvas), Does.Contain("Linus"));
  }

  [Test]
  public void Given_ADataSetWithoutAMember_When_ItIsShown_Then_ItsOneRowLinksToTheTables() {
    var grid = new DataGrid { DataSource = Shop() };
    var canvas = Realize(grid);
    Assert.That(grid.RowCount, Is.EqualTo(1));
    grid.Expand(0);
    Assert.That(Texts(canvas), Is.SupersetOf(new[] { "Customers", "Orders", "Lines" }));
    Click(canvas, Of(canvas, "Orders"));
    Assert.That((grid.DataMember, grid.RowCount), Is.EqualTo(("Orders", 3)));
    Assert.That(Texts(canvas), Does.Contain("Bolt"));
    grid.NavigateBack();
    Assert.That((grid.DataMember, grid.RowCount, grid.IsExpanded(0)), Is.EqualTo((string.Empty, 1, true)));
  }

  [Test]
  public void Given_AnEditOnTheWay_When_TheGridNavigates_Then_ItIsStoredFirstAndARefusedOneStays() {
    var data = Shop();
    var column = new Refusing { MappingName = "Name" };
    var style = new DataGridTableStyle { MappingName = "Customers", GridColumnStyles = { column } };
    var grid = Bound(new DataGrid { TableStyles = { style } }, data);
    Realize(grid);
    grid.Focus();
    column.TextBox.Text = "Eve";
    column.Refuses = true;
    grid.NavigateTo(0, "Placed");
    Assert.That((grid.DataMember, data.Tables["Customers"]!.Rows[0]["Name"]), Is.EqualTo(("Customers", (object)"Ada")));
    column.Refuses = false;
    grid.NavigateTo(0, "Placed");
    Assert.That((grid.DataMember, data.Tables["Customers"]!.Rows[0]["Name"]), Is.EqualTo(("Customers.Placed", (object)"Eve")));
    Assert.That(column.TextBox.Visible, Is.False);
  }

  [Test]
  public void Given_ATableStyleForEachTable_When_TheGridNavigates_Then_TheStyleOfTheTableApplies() {
    var orders = new DataGridTableStyle { MappingName = "Orders", GridColumnStyles = { new DataGridTextBoxColumn { MappingName = "Item", HeaderText = "What", Width = 111 } } };
    var grid = Bound(new DataGrid { TableStyles = { orders } }, Shop());
    var canvas = Realize(grid);
    grid.Columns[1].Width = 133;
    grid.NavigateTo(1, "Placed");
    Assert.That(grid.Columns.Select(shown => (shown.HeaderText, shown.Width)), Is.EqualTo(new[] { ("What", 111) }));
    grid.NavigateBack();
    Assert.That(grid.Columns.Select(shown => (shown.HeaderText, shown.Width)), Is.EqualTo(new[] { ("Id", 75), ("Name", 133) }), "a width the user gave stays");
    Assert.That(Texts(canvas), Does.Contain("Grace"));
  }

  [Test]
  public void Given_AScrolledGrid_When_ItComesBack_Then_ItIsAtItsPlace() {
    var data = Shop();
    for (var i = 4; i < 60; ++i)
      data.Tables["Customers"]!.Rows.Add(i, "Customer " + i);
    var grid = Bound(new DataGrid { Bounds = new(0, 0, 210, 200) }, data);
    var canvas = Realize(grid);
    canvas.RaisePaint();
    grid.CurrentRowIndex = 30;
    grid.Expand(30);
    grid.CurrentColumnIndex = 1;
    var top = grid.TopRow;
    grid.NavigateTo(30, "Placed");
    Assert.That((grid.RowCount, grid.TopRow), Is.EqualTo((0, 0)));
    grid.NavigateBack();
    canvas.RaisePaint();
    Assert.That((grid.TopRow, grid.CurrentRowIndex, grid.CurrentColumnIndex, grid.IsExpanded(30)), Is.EqualTo((top, 30, 1, true)));
  }

  [Test]
  public void Given_ManyExpandedRows_When_TheGridScrollsToTheEnd_Then_TheLastRowIsInView() {
    var data = Shop();
    for (var i = 4; i < 30; ++i)
      data.Tables["Customers"]!.Rows.Add(i, "Customer " + i);
    var grid = Bound(new DataGrid { Bounds = new(0, 0, 210, 200) }, data);
    var canvas = Realize(grid);
    canvas.RaisePaint();
    grid.Expand(-1);
    grid.CurrentRowIndex = 28;
    canvas.RaisePaint();
    var last = grid.GetCellBounds(28, 0);
    Assert.That(last.IsEmpty, Is.False);
    Assert.That(grid.GetRowDisplayRectangle(28, false).Bottom, Is.LessThanOrEqualTo(200));
  }

  [Test]
  public void Given_ASortedGrid_When_ItComesBack_Then_ItIsStillSorted() {
    var grid = Bound(new DataGrid(), Shop());
    var canvas = Realize(grid);
    grid.Sort(grid.Columns[1], SortOrder.Descending);
    grid.Expand(0);
    grid.NavigateTo(0, "Placed");
    grid.NavigateBack();
    Assert.That(Texts(canvas).FindAll(text => text is "Ada" or "Grace" or "Linus"), Is.EqualTo(new[] { "Linus", "Grace", "Ada" }));
    Assert.That((grid.IsExpanded(0), grid[0, 1]), Is.EqualTo((true, (object)"Ada")), "the row expanded is the same one");
  }

  [Test]
  public void Given_NavigationIsOff_When_TheGridIsUsed_Then_ThereIsNoWayToRelatedRows() {
    var grid = Bound(new DataGrid(), Shop());
    var changes = 0;
    grid.AllowNavigationChanged += (_, _) => ++changes;
    var canvas = Realize(grid);
    canvas.RaisePaint();
    var glyph = Expander(grid, 0);
    grid.Expand(-1);
    grid.AllowNavigation = false;
    Assert.That((grid.IsExpanded(0), changes), Is.EqualTo((false, 1)));
    Assert.That(Texts(canvas), Does.Not.Contain("Placed"));
    grid.Expand(-1);
    grid.NavigateTo(0, "Placed");
    Click(canvas, glyph);
    Assert.That((grid.IsExpanded(0), grid.DataMember), Is.EqualTo((false, "Customers")));

    grid.AllowNavigation = true;
    grid.NavigateTo(1, "Placed");
    grid.AllowNavigation = false;
    var clicked = 0;
    grid.BackButtonClick += (_, _) => ++clicked;
    Click(canvas, Back(grid));
    Assert.That((clicked, grid.DataMember), Is.EqualTo((0, "Customers.Placed")), "no back button");
    grid.NavigateBack();
    Assert.That(grid.DataMember, Is.EqualTo("Customers"), "code still comes back");
  }

  /// <summary>The caption's buttons lie at its right end: the one for the parent rows last, the back button before it.</summary>
  private static Point Details(DataGrid grid) => new(grid.Width - 12, 10);
  private static Point Back(DataGrid grid) => new(grid.Width - 34, 10);

  [Test]
  public void Given_TheCaptionsButtons_When_TheyAreClicked_Then_TheParentRowsHideAndTheGridComesBack() {
    var grid = Bound(new DataGrid(), Shop());
    var log = new List<string>();
    grid.BackButtonClick += (_, _) => log.Add("back " + grid.DataMember);
    grid.ShowParentDetailsButtonClick += (_, _) => log.Add("details " + grid.ParentRowsVisible);
    grid.ParentRowsVisibleChanged += (_, _) => log.Add("visible");
    var canvas = Realize(grid);
    canvas.RaisePaint();
    Click(canvas, Back(grid));
    Click(canvas, Details(grid));
    Assert.That(log, Is.Empty, "no buttons without parent rows");

    grid.NavigateTo(1, "Placed");
    canvas.RaisePaint();
    var with = grid.GetCellBounds(0, 0).Y;
    Assert.That(grid.HitTest(20, 28).Type, Is.EqualTo(HitTestType.ParentRows));
    Click(canvas, Details(grid));
    Assert.That(grid.ParentRowsVisible, Is.False);
    Assert.That(grid.GetCellBounds(0, 0).Y, Is.LessThan(with));
    Assert.That(Texts(canvas), Does.Not.Contain("Customers: "));
    Click(canvas, Details(grid));
    Assert.That(Texts(canvas), Does.Contain("Customers: "));
    Click(canvas, Back(grid));
    Assert.That(log, Is.EqualTo(new[] { "visible", "details False", "visible", "details True", "back Customers" }));
  }

  [Test]
  public void Given_ParentRows_When_TheirSettingsChange_Then_TheyShowThem() {
    var grid = Bound(new DataGrid { ParentRowsBackColor = Color.Beige, ParentRowsForeColor = Color.Navy }, Shop());
    var canvas = Realize(grid);
    grid.NavigateTo(1, "Placed");
    var paint = canvas.RaisePaint();
    Assert.That(Paints(canvas, "Grace", Color.Navy), Is.True);
    Assert.That(paint.Operations.Exists(operation => operation.StartsWith("fill #FFF5F5DC", StringComparison.Ordinal)), Is.True);

    grid.ParentRowsLabelStyle = DataGridParentRowsLabelStyle.ColumnName;
    Assert.That(Texts(canvas), Does.Contain("Name: ").And.Not.Contain("Customers: "));
    grid.ParentRowsLabelStyle = DataGridParentRowsLabelStyle.TableName;
    Assert.That(Texts(canvas), Does.Contain("Customers: ").And.Not.Contain("Name: "));
    grid.ParentRowsLabelStyle = DataGridParentRowsLabelStyle.None;
    Assert.That(Texts(canvas), Does.Contain("Grace").And.Not.Contain("Name: ").And.Not.Contain("Customers: "));
  }

  [Test]
  [NonParallelizable]
  public void Given_AGridMadeBeforeTheTheme_When_TheThemeComes_Then_TheParentRowsTakeItsColours() {
    var previous = Application.Theme;
    try {
      var grid = new DataGrid();
      Application.Theme = Hawkynt.NativeForms.Drawing.DarkTheme.Instance;
      Assert.That((grid.ParentRowsBackColor, grid.ParentRowsForeColor), Is.EqualTo((Hawkynt.NativeForms.Drawing.DarkTheme.Instance.ControlBackground, WinForms.Drawing.SystemColors.WindowText)));
    } finally {
      Application.Theme = previous;
    }
  }

  [Test]
  public void Given_AParentRow_When_ItsTableChanges_Then_ItFollowsAndARowThatIsGoneTakesTheGridBack() {
    var data = Shop();
    var grid = Bound(new DataGrid(), data);
    var canvas = Realize(grid);
    grid.NavigateTo(1, "Placed");
    data.Tables["Customers"]!.Rows[1]["Name"] = "Hopper";
    Assert.That(Texts(canvas), Does.Contain("Hopper"));
    data.Tables["Orders"]!.Rows.Add(22, 2, "Washer");
    Assert.That((grid.DataMember, grid.RowCount), Is.EqualTo(("Customers.Placed", 3)));
    grid.NavigateTo(1, "Contains");

    data.Tables["Customers"]!.Rows[1].Delete();
    Assert.That((grid.DataMember, grid.RowCount), Is.EqualTo(("Customers", 2)));
    Assert.That(Texts(canvas), Does.Contain("Linus").And.Not.Contain("Customers: "));
  }

  [Test]
  public void Given_ParentRowsWiderThanTheGrid_When_TheArrowsAreClicked_Then_TheFieldsMove() {
    var data = Shop();
    data.Tables["Customers"]!.Columns.Add("City").DefaultValue = "";
    data.Tables["Customers"]!.Rows[1]["City"] = "A city with a name that takes more room than the grid has";
    var grid = Bound(new DataGrid { Bounds = new(0, 0, 260, 200) }, data);
    var canvas = Realize(grid);
    grid.NavigateTo(1, "Placed");
    Assert.That(Texts(canvas), Does.Contain("Id: "));
    var row = grid.HitTest(5, 28).Type;
    Click(canvas, new(grid.Width - 6, 30));
    Assert.That((row, Texts(canvas).Contains("Id: "), Texts(canvas).Contains("Name: ")), Is.EqualTo((HitTestType.ParentRows, false, true)));
    Click(canvas, new(grid.Width - 26, 30));
    Assert.That(Texts(canvas), Does.Contain("Id: "));
  }

  [Test]
  public void Given_ANewBinding_When_TheGridNavigatedBefore_Then_TheWayIsForgotten() {
    var data = Shop();
    var grid = Bound(new DataGrid(), data);
    var canvas = Realize(grid);
    grid.NavigateTo(1, "Placed");
    grid.SetDataBinding(data, "Customers");
    Assert.That(Texts(canvas), Does.Not.Contain("Customers: ").And.Contain("Ada"));
    grid.NavigateBack();
    Assert.That(grid.DataMember, Is.EqualTo("Customers"));
  }

  [Test]
  public void Given_ARelationTheTableDoesNotHave_When_ItIsNavigatedTo_Then_TheGridGoesBack() {
    var grid = Bound(new DataGrid(), Shop());
    Realize(grid);
    grid.NavigateTo(0, "Lines");
    Assert.That(grid.DataMember, Is.EqualTo("Customers"));
    grid.NavigateTo(1, "Placed");
    grid.NavigateTo(0, "Lines");
    Assert.That(grid.DataMember, Is.EqualTo("Customers"));
  }

  [Test]
  public void Given_TheKeyboard_When_ItIsUsed_Then_ItExpandsFollowsAndComesBack() {
    var grid = Bound(new Probe(), Shop());
    Realize(grid);
    grid.Focus();
    Assert.That(grid.Key(Keys.F5) && grid.IsExpanded(0), Is.True);
    Assert.That(grid.Key(Keys.F5) && !grid.IsExpanded(0), Is.True);
    grid.Key(Keys.Control | Keys.Add);
    Assert.That((grid.IsExpanded(0), grid.IsExpanded(2)), Is.EqualTo((true, true)));
    grid.Key(Keys.Control | Keys.Subtract);
    Assert.That(grid.IsExpanded(0), Is.False);
    grid.Key(Keys.Alt | Keys.Down);
    Assert.That(grid.IsExpanded(1), Is.True);
    grid.Key(Keys.Alt | Keys.Up);
    Assert.That(grid.IsExpanded(1), Is.False);

    grid.CurrentCell = new(1, 1);
    Assert.That(grid.Takes(Keys.Tab), Is.True);
    grid.Key(Keys.Tab);
    Assert.That((grid.IsExpanded(1), grid.CurrentRowIndex, grid.DataMember), Is.EqualTo((true, 1, "Customers")), "the last column leads to the links");
    grid.Key(Keys.Tab);
    Assert.That((grid.CurrentRowIndex, grid.CurrentColumnIndex), Is.EqualTo((2, 0)), "the last link leads to the next row");
    grid.Key(Keys.Tab | Keys.Shift);
    Assert.That((grid.CurrentRowIndex, grid.CurrentColumnIndex), Is.EqualTo((1, 1)), "and back");
    grid.Key(Keys.Enter);
    Assert.That((grid.DataMember, grid.RowCount), Is.EqualTo(("Customers.Placed", 2)));

    grid.Key(Keys.Control | Keys.PageUp);
    Assert.That(grid.ParentRowsVisible, Is.False);
    grid.Key(Keys.Control | Keys.PageDown);
    Assert.That(grid.ParentRowsVisible, Is.True);
    grid.Key(Keys.Alt | Keys.Left);
    Assert.That((grid.DataMember, grid.CurrentRowIndex), Is.EqualTo(("Customers", 1)));
  }

  [Test]
  public void Given_ALinkWithTheFocus_When_ItIsLeft_Then_EnterMovesDownAgain() {
    var grid = Bound(new Probe(), Shop());
    Realize(grid);
    grid.CurrentCell = new(0, 1);
    grid.Key(Keys.Tab);
    grid.Key(Keys.Tab | Keys.Shift);
    Assert.That((grid.CurrentRowIndex, grid.CurrentColumnIndex), Is.EqualTo((0, 1)));
    grid.Key(Keys.Enter);
    Assert.That((grid.DataMember, grid.CurrentRowIndex), Is.EqualTo(("Customers", 1)));
  }

  [Test]
  public void Given_ThePointerOverALink_When_ItMoves_Then_TheLinkTakesTheHoverColour() {
    var grid = Bound(new DataGrid { LinkHoverColor = Color.Red }, Shop());
    var canvas = Realize(grid);
    grid.Expand(0);
    var link = Of(canvas, "Placed");
    canvas.RaiseMouseMove(link.X, link.Y);
    Assert.That(Paints(canvas, "Placed", Color.Red), Is.True);
    Assert.That(canvas.Cursor, Is.EqualTo(Cursors.Hand));
    canvas.RaiseMouseMove(link.X, 5);
    Assert.That(Paints(canvas, "Placed", Color.Red), Is.False);
    Assert.That(canvas.Cursor, Is.Not.EqualTo(Cursors.Hand));
  }

  [Test]
  public void Given_AnExpandedRow_When_TheListChanges_Then_TheRowStaysExpanded() {
    var data = Shop();
    var grid = Bound(new DataGrid(), data);
    Realize(grid);
    grid.Expand(1);
    data.Tables["Customers"]!.Rows[0].Delete();
    Assert.That((grid.IsExpanded(0), grid.IsExpanded(1)), Is.EqualTo((true, false)));
    data.Tables["Customers"]!.Rows[1]["Name"] = "Hopper";
    Assert.That(grid.IsExpanded(0), Is.True);
  }

  [Test]
  public void Given_AnExpandedRow_When_ItsEdgeIsDragged_Then_ItsCellsGrowByAsMuch() {
    var grid = Bound(new DataGrid(), Shop());
    var canvas = Realize(grid);
    grid.Expand(0);
    canvas.RaisePaint();
    var (height, edge) = (grid.Rows[0].Height, grid.GetRowDisplayRectangle(0, false).Bottom - 1);
    canvas.RaiseMouseDown(8, edge);
    canvas.RaiseMouseMove(8, edge + 10);
    canvas.RaiseMouseUp(8, edge + 10);
    Assert.That((grid.Rows[0].Height, grid.GetCellBounds(0, 0).Height), Is.EqualTo((height + 10, height + 10)));
    Assert.That(grid.GetRowDisplayRectangle(0, false).Bottom - 1, Is.EqualTo(edge + 10));
  }

  [Test]
  public void Given_AColumnClass_When_ItsRowIsAParentRow_Then_ItPaintsItsFieldThere() {
    var column = new Refusing { MappingName = "Name", HeaderText = "Who" };
    var style = new DataGridTableStyle { MappingName = "Customers", GridColumnStyles = { column } };
    var grid = Bound(new DataGrid { TableStyles = { style } }, Shop());
    var canvas = Realize(grid);
    grid.NavigateTo(1, "Placed");
    Assert.That(Texts(canvas), Does.Contain("Who: ").And.Contain("<Grace>"));
  }

  [Test]
  public void Given_AListOfObjects_When_AnItemHasAList_Then_ItLinksToThatList() {
    var ada = new RelatedCustomer { Name = "Ada" };
    ada.Orders.Add(new() { Item = "Bolt" });
    var source = new BindingSource { DataSource = new List<RelatedCustomer> { new() { Name = "Grace" }, ada } };
    var grid = new DataGrid { DataSource = source };
    var canvas = Realize(grid);
    grid.Expand(1);
    Assert.That(Texts(canvas), Does.Contain("Orders").And.Not.Contain("Tags"));
    grid.NavigateTo(1, "Orders");
    Assert.That((grid.DataMember, Texts(canvas).Contains("Bolt")), Is.EqualTo(("Orders", true)));
    grid.NavigateBack();
    Assert.That((grid.RowCount, grid.CurrentRowIndex, grid.IsExpanded(1)), Is.EqualTo((2, 1, true)));
  }

  private sealed class Refusing : DataGridTextBoxColumn {
    public bool Refuses;

    protected internal override bool Commit(CurrencyManager dataSource, int rowNum) => !this.Refuses && base.Commit(dataSource, rowNum);

    protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, Brush backBrush, Brush foreBrush, bool alignToRight)
      => this.PaintText(g, bounds, $"<{this.GetColumnValueAtRow(source, rowNum)}>", backBrush, foreBrush, alignToRight);
  }

  private sealed class Probe : DataGrid {
    public bool Key(Keys keyData) => this.ProcessGridKey(new(keyData));
    public bool Takes(Keys keyData) => this.IsInputKey(keyData);
  }

  [Test]
  public void Given_AnEmptyDataSet_When_ASchemaIsReadIntoIt_Then_ItsTablesAndRelationsShowAsLinks() {
    var full = Shop();
    using var schema = new StringWriter();
    full.WriteXmlSchema(schema);
    var data = new DataSet();
    var grid = new DataGrid { DataSource = data };
    var canvas = Realize(grid);
    data.ReadXmlSchema(new StringReader(schema.ToString()));
    grid.Expand(0);
    Assert.That(Texts(canvas), Does.Contain("Customers"));

    grid.NavigateTo(0, "Customers");
    data.Tables["Customers"]!.Rows.Add(1, "Ada");
    data.Relations.Clear();
    grid.Expand(0);
    Assert.That((grid.RowCount, grid.IsExpanded(0)), Is.EqualTo((1, false)));
    data.Relations.Add("Again", data.Tables["Customers"]!.Columns[0], data.Tables["Orders"]!.Columns[0], false);
    grid.Expand(0);
    Assert.That((grid.IsExpanded(0), Texts(canvas).Contains("Again"), Texts(canvas).Contains("Ada")), Is.EqualTo((true, true, true)));
  }

  [TestCase("Expand"), TestCase("Collapse"), TestCase("IsExpanded"), TestCase("NavigateTo"), TestCase("NavigateBack")]
  public void Given_APlainDataGridView_When_CodeNavigates_Then_TheCompilerSaysItHasNoEffect(string member) {
    var told = typeof(DataGridCompat).GetMethod(member)!.GetCustomAttributes(typeof(ObsoleteAttribute), false).Cast<ObsoleteAttribute>().Single();
    Assert.That((told.IsError, told.Message), Is.EqualTo((false, "A DataGridView shows one table and does not navigate to related rows, so this has no effect. Hawkynt.NativeForms.WinForms.DataGrid does.")));
  }
}
