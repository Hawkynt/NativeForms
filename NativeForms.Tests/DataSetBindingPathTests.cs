using System.Data;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #716: a hand-written <c>DataBindings.Add("Text", set, "Menu.Beverages")</c> resolves by name, without compiled
/// members: tables, relations and columns come from the data set's own <see cref="System.ComponentModel.ITypedList"/>
/// descriptors.
/// </summary>
[TestFixture]
internal sealed class DataSetBindingPathTests {
  private static DataSet Menu() {
    var set = new DataSet();
    var menu = set.Tables.Add("Menu");
    menu.Columns.Add("Id", typeof(int));
    menu.Columns.Add("Beverages");
    menu.Columns.Add("Price", typeof(decimal));
    menu.Rows.Add(1, "coffee", 2.5m);
    menu.Rows.Add(2, "tea", 2m);
    var sizes = set.Tables.Add("Sizes");
    sizes.Columns.Add("MenuId", typeof(int));
    sizes.Columns.Add("Size");
    sizes.Rows.Add(1, "small");
    sizes.Rows.Add(1, "large");
    sizes.Rows.Add(2, "mug");
    set.Relations.Add("MenuSizes", menu.Columns["Id"]!, sizes.Columns["MenuId"]!);
    set.AcceptChanges();
    return set;
  }

  private static (Form Form, TextBox[] Boxes) Boxes(int count) {
    var form = new Form();
    var boxes = new TextBox[count];
    for (var i = 0; i < count; ++i)
      form.Controls.Add(boxes[i] = new());
    return (form, boxes);
  }

  [TestCase("Menu.Beverages")]
  [TestCase("menu.beverages", Description = "Matched ignoring case, as Windows Forms does.")]
  public void Given_ATableAndColumnPath_When_TheTablesCurrencyMoves_Then_TheControlFollows(string path) {
    var set = Menu();
    var (form, boxes) = Boxes(2);
    boxes[0].DataBindings.Add("Text", set, path);
    boxes[1].DataBindings.Add("Text", set, "Menu.Price");

    Assert.That(boxes[0].Text, Is.EqualTo("coffee"));
    form.BindingContext![set, "Menu"].Position = 1;

    Assert.Multiple(() => {
      Assert.That(boxes[0].Text, Is.EqualTo("tea"));
      Assert.That(boxes[1].Text, Is.EqualTo(2m.ToString(System.Globalization.CultureInfo.CurrentCulture)), "both follow the one currency of the path");
    });
  }

  [Test]
  public void Given_ABoundColumn_When_EitherSideChanges_Then_TheOtherShowsItInTheColumnsType() {
    var set = Menu();
    var (form, boxes) = Boxes(1);
    boxes[0].DataBindings.Add("Text", set, "menu.price", true, DataSourceUpdateMode.OnPropertyChanged);

    boxes[0].Text = "7";
    form.BindingContext![set, "Menu"].EndCurrentEdit();
    Assert.That(set.Tables["Menu"]!.Rows[0]["Price"], Is.EqualTo(7m));

    set.Tables["Menu"]!.Rows[0]["Price"] = 9m;
    Assert.That(boxes[0].Text, Is.EqualTo("9"));
  }

  [Test]
  public void Given_ARelationOnThePath_When_TheParentMoves_Then_TheChildRowsFollow() {
    var set = Menu();
    var (form, boxes) = Boxes(1);
    boxes[0].DataBindings.Add("Text", set, "Menu.MenuSizes.Size");
    Assert.That(boxes[0].Text, Is.EqualTo("small"));

    form.BindingContext![set, "Menu.MenuSizes"].Position = 1;
    Assert.That(boxes[0].Text, Is.EqualTo("large"));

    form.BindingContext![set, "Menu"].Position = 1;
    Assert.That(boxes[0].Text, Is.EqualTo("mug"));
  }

  [Test]
  public void Given_ACompiledAndANamedBinding_When_TheCurrencyMoves_Then_BothFollow([Values] bool compiledFirst) {
    var set = Menu();
    var (form, boxes) = Boxes(2);
    void Compiled() => boxes[0].DataBindings.Add(new Binding("Text", set, "Menu.Beverages") {
      MemberPath = [
        BindableMember.Create<DataSet, DataTable>("Menu", static s => s.Tables["Menu"]!),
        BindableMember.Create<DataRowView, object?>("Beverages", static r => r["Beverages"], static (r, v) => r["Beverages"] = v),
      ],
    });
    if (compiledFirst)
      Compiled();
    boxes[1].DataBindings.Add("Text", set, "Menu.Beverages");
    if (!compiledFirst)
      Compiled();

    form.BindingContext![set, "Menu"].Position = 1;

    Assert.That(boxes.Select(static b => b.Text), Is.All.EqualTo("tea"));
  }

  [Test]
  public void Given_ATableAViewOrABindingSource_When_AColumnOrRelationIsNamed_Then_ItResolvesToo() {
    var set = Menu();
    var table = set.Tables["Menu"]!;
    var source = new BindingSource(set, "Menu");
    var (_, boxes) = Boxes(4);

    boxes[0].DataBindings.Add("Text", table, "Beverages");
    boxes[1].DataBindings.Add("Text", new DataView(table, "Id = 2", null, DataViewRowState.CurrentRows), "Beverages");
    boxes[2].DataBindings.Add("Text", source, "Beverages");
    boxes[3].DataBindings.Add("Text", source, "MenuSizes.Size");
    Assert.That(boxes.Select(static b => b.Text), Is.EqualTo(new[] { "coffee", "tea", "coffee", "small" }));

    source.MoveNext();
    Assert.That(boxes.Select(static b => b.Text), Is.EqualTo(new[] { "coffee", "tea", "tea", "mug" }));
  }

  [Test]
  public void Given_AnEmptyTable_When_ARowArrives_Then_TheControlShowsIt() {
    var set = Menu();
    set.Tables["Sizes"]!.Clear();
    set.Tables["Menu"]!.Clear();
    var (_, boxes) = Boxes(1);

    boxes[0].DataBindings.Add("Text", set, "Menu.Beverages");
    Assert.That(boxes[0].Text, Is.Empty);
    set.Tables["Menu"]!.Rows.Add(5, "juice", 3m);

    Assert.That(boxes[0].Text, Is.EqualTo("juice"));
  }

  [TestCase("Nope.Beverages", "Nope")]
  [TestCase("Menu.Nope", "Nope")]
  [TestCase("Menu.MenuSizes.Nope", "Nope")]
  public void Given_ANameTheDataSetDoesNotHave_When_Bound_Then_AddThrowsNamingIt(string path, string missing) {
    var box = new TextBox();
    Assert.That(() => box.DataBindings.Add("Text", Menu(), path), Throws.ArgumentException.With.Message.Contains(missing));
    Assert.That(box.DataBindings, Is.Empty);
  }

  [Test]
  public void Given_AnEmptyTable_When_AnUnknownColumnIsBound_Then_AddThrows() {
    var set = new DataSet();
    set.Tables.Add("Menu").Columns.Add("Beverages");
    Assert.That(() => new TextBox().DataBindings.Add("Text", set, "Menu.Nope"), Throws.ArgumentException);
  }
}
