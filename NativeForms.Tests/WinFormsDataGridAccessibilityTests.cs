using System.Data;
using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1153: a screen reader reaches the links of a <c>DataGrid</c>'s rows, its parent rows and its caption's buttons.</summary>
[TestFixture]
internal sealed class WinFormsDataGridAccessibilityTests {
  private static (DataGrid Grid, HeadlessCanvasPeer Canvas) Shop(string member = "Customers") {
    var data = new DataSet("Shop");
    var (customers, orders) = (data.Tables.Add("Customers"), data.Tables.Add("Orders"));
    customers.Columns.Add("Id", typeof(int));
    customers.Columns.Add("Name");
    orders.Columns.Add("Customer", typeof(int));
    orders.Columns.Add("Item");
    orders.Columns.Add("Payer", typeof(int));
    customers.Rows.Add(1, "Ada");
    customers.Rows.Add(2, "Grace");
    orders.Rows.Add(2, "Nut", 2);
    data.Relations.Add("Placed", customers.Columns[0], orders.Columns[0]);
    data.Relations.Add("Again", customers.Columns[0], orders.Columns[2], false);

    var grid = new DataGrid { Bounds = new(10, 20, 500, 300) };
    grid.SetDataBinding(data, member);
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    form.Controls.Add(grid);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return (grid, backend.Created.OfType<HeadlessCanvasPeer>().First(peer => peer.Bounds.Size == grid.Bounds.Size));
  }

  private static IEnumerable<AccessibleObject> Children(AccessibleObject parent) => Enumerable.Range(0, parent.GetChildCount()).Select(parent.GetChild).OfType<AccessibleObject>();

  private static AccessibleObject Named(AccessibleObject parent, string name) => Children(parent).First(child => child.Name == name);

  private static AccessibleObject Row(DataGrid grid, int index) => Children(grid.AccessibilityObject).Where(child => child.Role == AccessibleRole.Row).ElementAt(index);

  [Test]
  public void Given_ARowWithRelations_When_ItIsRead_Then_ItsActionExpandsItAndItsLinksShow() {
    var (grid, canvas) = Shop();
    var row = Row(grid, 1);
    var links = Children(row).Where(child => child.Role == AccessibleRole.Link).ToList();
    Assert.That(links.Select(link => link.Name), Is.EqualTo(new[] { "Placed", "Again" }));
    Assert.That((row.State & AccessibleStates.Collapsed, row.DefaultAction, links[0].State & AccessibleStates.Invisible, links[0].Bounds), Is.EqualTo((AccessibleStates.Collapsed, "Expand", AccessibleStates.Invisible, Rectangle.Empty)));

    row.DoDefaultAction();
    Assert.That((grid.IsExpanded(1), row.State & AccessibleStates.Expanded, row.DefaultAction), Is.EqualTo((true, AccessibleStates.Expanded, "Collapse")));
    Assert.That(canvas.AccessibleEvents, Does.Contain((AccessibleEvent.StateChange, row)));
    Assert.That((links[0].State & (AccessibleStates.Invisible | AccessibleStates.Linked), links[0].DefaultAction, links[0].Parent), Is.EqualTo((AccessibleStates.Linked, "Navigate", row)));
    Assert.That(links[1].Bounds.Y, Is.EqualTo(links[0].Bounds.Bottom));
    Assert.That(row.Bounds.Contains(links[1].Bounds) && links[0].Bounds.Y >= row.GetChild(0)!.Bounds.Bottom, Is.True, $"{row.Bounds} {links[0].Bounds} {links[1].Bounds}");
    Assert.That((links[0].Navigate(AccessibleNavigation.Next), links[1].Navigate(AccessibleNavigation.Previous)), Is.EqualTo((links[1], links[0])));

    var middle = links[1].Bounds.Location + new Size(links[1].Bounds.Width / 2, links[1].Bounds.Height / 2);
    Assert.That(grid.AccessibilityObject.HitTest(middle.X, middle.Y), Is.SameAs(links[1]));
    var cell = row.GetChild(1)!;
    Assert.That(grid.AccessibilityObject.HitTest(cell.Bounds.X + 2, cell.Bounds.Y + 2), Is.SameAs(cell));
    row.DoDefaultAction();
    Assert.That(grid.IsExpanded(1), Is.False);
  }

  [Test]
  public void Given_ALink_When_ItTakesTheFocus_Then_TheGridSaysSoAndItsActionFollowsIt() {
    var (grid, canvas) = Shop();
    var row = Row(grid, 1);
    var link = Named(row, "Again");
    link.Select(AccessibleSelection.TakeFocus | AccessibleSelection.TakeSelection);
    Assert.That((grid.SelectedRowIndex, grid.IsExpanded(1)), Is.EqualTo((1, true)));
    Assert.That(grid.AccessibilityObject.GetFocused(), Is.SameAs(link));
    Assert.That(row.GetFocused(), Is.SameAs(link));
    Assert.That(link.State & AccessibleStates.Focused, Is.EqualTo(AccessibleStates.Focused));
    Assert.That(canvas.AccessibleEvents, Does.Contain((AccessibleEvent.Focus, link)));

    link.DoDefaultAction();
    Assert.That((grid.DataMember, grid.RowCount), Is.EqualTo(("Customers.Again", 1)));
    Assert.That(link.State, Is.EqualTo(AccessibleStates.Unavailable));
  }

  [Test]
  public void Given_ATableWithoutRelationsOrNavigation_When_ItIsRead_Then_ItIsAPlainTable() {
    var (grid, _) = Shop("Orders");
    Assert.That((Row(grid, 0).DefaultAction, Row(grid, 0).GetChildCount(), grid.AccessibilityObject.GetChild(0)!.Role), Is.EqualTo(((string?)null, 3, AccessibleRole.ColumnHeader)));
    var (off, _) = Shop();
    off.AllowNavigation = false;
    Assert.That((Row(off, 0).DefaultAction, Row(off, 0).GetChildCount(), Row(off, 0).State & AccessibleStates.Collapsed), Is.EqualTo(((string?)null, 2, AccessibleStates.None)));
  }

  [Test]
  public void Given_AParentRow_When_ItIsRead_Then_ItTellsItsFieldsAndTheWayBack() {
    var (grid, canvas) = Shop();
    grid.NavigateTo(1, "Placed");
    var root = grid.AccessibilityObject;
    var list = root.GetChild(0)!;
    Assert.That((list.Role, list.Name, list.DefaultAction, list.GetChildCount(), list.Parent), Is.EqualTo((AccessibleRole.List, "Parent Rows", "Navigate Back", 1, root)));
    var parent = list.GetChild(0)!;
    Assert.That((parent.Role, parent.Name, parent.Value), Is.EqualTo((AccessibleRole.ListItem, "Parent Row", "Customers: Id: 2, Name: Grace")));
    Assert.That(list.Bounds.Contains(parent.Bounds) && !parent.Bounds.IsEmpty, Is.True);
    Assert.That(root.HitTest(parent.Bounds.X + 5, parent.Bounds.Y + 5), Is.SameAs(parent));
    Assert.That(list.GetChild(0), Is.SameAs(parent));

    var header = Children(root).First(child => child.Role == AccessibleRole.ColumnHeader);
    Assert.That(header.Bounds.Y, Is.GreaterThanOrEqualTo(list.Bounds.Bottom - 1));
    Assert.That(root.HitTest(header.Bounds.X + 2, header.Bounds.Bottom - 2), Is.SameAs(header));

    grid.ParentRowsVisible = false;
    Assert.That((list.State & AccessibleStates.Collapsed, list.Bounds, parent.State & AccessibleStates.Invisible), Is.EqualTo((AccessibleStates.Collapsed, Rectangle.Empty, AccessibleStates.Invisible)));
    Assert.That(canvas.AccessibleEvents, Does.Contain((AccessibleEvent.StateChange, list)));
    list.DoDefaultAction();
    Assert.That((grid.DataMember, root.GetChild(0)!.Role), Is.EqualTo(("Customers", AccessibleRole.ColumnHeader)));
  }

  [Test]
  public void Given_TheCaptionsButtons_When_TheyAreRead_Then_TheirActionsAreThoseOfAClick() {
    var (grid, _) = Shop();
    var clicked = new List<string>();
    grid.BackButtonClick += (_, _) => clicked.Add("back");
    grid.ShowParentDetailsButtonClick += (_, _) => clicked.Add("details");
    grid.NavigateTo(1, "Placed");
    var root = grid.AccessibilityObject;
    var (back, details) = (Named(root, "Back"), Named(root, "Show Parent Rows"));
    Assert.That((back.Role, back.DefaultAction, details.State & AccessibleStates.Expanded), Is.EqualTo((AccessibleRole.PushButton, "Press", AccessibleStates.Expanded)));
    foreach (var button in new[] { back, details })
      Assert.That(root.HitTest(button.Bounds.X + button.Bounds.Width / 2, button.Bounds.Y + button.Bounds.Height / 2), Is.SameAs(button));

    details.DoDefaultAction();
    Assert.That((grid.ParentRowsVisible, details.State & AccessibleStates.Collapsed), Is.EqualTo((false, AccessibleStates.Collapsed)));
    back.DoDefaultAction();
    Assert.That((grid.DataMember, back.State, back.Bounds), Is.EqualTo(("Customers", AccessibleStates.Invisible, Rectangle.Empty)));
    back.DoDefaultAction();
    Assert.That(clicked, Is.EqualTo(new[] { "details", "back" }));
  }

  [Test]
  public void Given_ADataSetWithoutAMember_When_ItIsRead_Then_ItsRowAndItsTablesHaveBounds() {
    var (grid, _) = Shop("");
    grid.Expand(0);
    var row = Row(grid, 0);
    var table = Named(row, "Orders");
    Assert.That(!table.Bounds.IsEmpty && row.Bounds.Contains(table.Bounds), Is.True, $"{row.Bounds} {table.Bounds}");
    table.DoDefaultAction();
    Assert.That((grid.DataMember, grid.AccessibilityObject.GetChild(0)!.GetChild(0)!.Value), Is.EqualTo(("Orders", "Shop: ")));
  }
}
