using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Windows Forms shapes of <c>ListView.ColumnHeaderCollection</c> on <see cref="ListView.Columns"/> (#765): the
/// <c>Add</c>/<c>Insert</c> overloads with width, alignment, key and image, and the keyed lookups on
/// <see cref="ColumnHeader.Name"/>.
/// </summary>
[TestFixture]
internal sealed class ColumnHeaderCollectionTests {
  [Test]
  public void Given_the_add_overloads_Then_each_column_gets_what_it_was_given() {
    var list = new ListView();
    var plain = list.Columns.Add("Plain");
    var wide = list.Columns.Add("Wide", 200);
    var right = list.Columns.Add("Size", 80, ContentAlignment.MiddleRight);
    var keyed = list.Columns.Add("name", "Name");
    var keyedWide = list.Columns.Add("date", "Date", 90);
    var indexed = list.Columns.Add("type", "Type", 70, ContentAlignment.MiddleCenter, 2);
    var imaged = list.Columns.Add("tag", "Tag", 50, ContentAlignment.MiddleLeft, "label");
    Assert.Multiple(() => {
      Assert.That(list.Columns, Is.EqualTo(new[] { plain, wide, right, keyed, keyedWide, indexed, imaged }));
      Assert.That((plain.Text, plain.Width, plain.Name), Is.EqualTo(("Plain", new ColumnHeader().Width, "")));
      Assert.That((wide.Width, right.Width, right.TextAlign), Is.EqualTo((200, 80, ContentAlignment.MiddleRight)));
      Assert.That((keyed.Name, keyed.Text, keyedWide.Width), Is.EqualTo(("name", "Name", 90)));
      Assert.That((indexed.TextAlign, indexed.ImageIndex, imaged.ImageKey), Is.EqualTo((ContentAlignment.MiddleCenter, 2, "label")));
      Assert.That((plain.ListView, plain.Index, imaged.Index), Is.EqualTo((list, 0, 6)));
    });
  }

  [Test]
  public void Given_the_insert_overloads_Then_the_columns_land_where_asked() {
    var list = new ListView();
    list.Columns.Add("Last");
    list.Columns.Insert(0, "A");
    list.Columns.Insert(0, "B", 10);
    list.Columns.Insert(0, "C", 20, ContentAlignment.MiddleRight);
    list.Columns.Insert(0, "d", "D");
    list.Columns.Insert(0, "e", "E", 30);
    list.Columns.Insert(0, "f", "F", 40, ContentAlignment.MiddleCenter, 1);
    list.Columns.Insert(0, "g", "G", 50, ContentAlignment.MiddleLeft, "img");
    Assert.Multiple(() => {
      Assert.That(list.Columns.Select(static c => c.Text), Is.EqualTo(new[] { "G", "F", "E", "D", "C", "B", "A", "Last" }));
      Assert.That(list.Columns.Select(static c => c.Name), Is.EqualTo(new[] { "g", "f", "e", "d", "", "", "", "" }));
      Assert.That((list.Columns[0].ImageKey, list.Columns[1].ImageIndex, list.Columns[2].Width), Is.EqualTo(("img", 1, 30)));
      Assert.That((list.Columns[4].Width, list.Columns[4].TextAlign), Is.EqualTo((20, ContentAlignment.MiddleRight)));
    });
  }

  [Test]
  public void Given_keyed_columns_Then_they_are_found_and_removed_by_key_ignoring_case() {
    var list = new ListView();
    list.Columns.Add("name", "Name");
    list.Columns.Add("size", "Size");
    list.Columns.Add("Plain");
    Assert.Multiple(() => {
      Assert.That(list.Columns.IndexOfKey("SIZE"), Is.EqualTo(1));
      Assert.That(list.Columns.IndexOfKey(""), Is.EqualTo(-1));
      Assert.That(list.Columns.ContainsKey("name"), Is.True);
      Assert.That(list.Columns.ContainsKey("missing"), Is.False);
    });

    list.Columns.RemoveByKey("missing");
    list.Columns.RemoveByKey("Name");
    Assert.That(list.Columns.Select(static c => c.Text), Is.EqualTo(new[] { "Size", "Plain" }));
  }

  [Test]
  public void Given_a_column_outside_a_list_Then_it_has_no_list_and_no_index() {
    var column = new ColumnHeader("Loose");
    Assert.That((column.ListView, column.Index, column.Name), Is.EqualTo(((ListView?)null, -1, "")));
    column.Name = null!;
    Assert.That(column.Name, Is.Empty);
  }
}
