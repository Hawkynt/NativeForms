using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// An item's <see cref="ListViewItem.Cells"/>, WinForms' <c>SubItems</c> (#765): cell 0 is the label, the others the
/// <see cref="ListViewItem.SubItems"/> texts, each a <see cref="ListViewItem.ListViewSubItem"/> with its own text,
/// key, tag and bounds; and the WinForms constructors from text arrays, icons, groups and cell objects.
/// </summary>
[TestFixture]
internal sealed class ListViewItemCellsTests {
  private static ListView Show(params ListViewItem[] items) {
    var list = new ListView { Bounds = new(0, 0, 400, 200), View = ListViewView.Details };
    list.Columns.Add(new ColumnHeader { Text = "Name", Width = 150 });
    list.Columns.Add(new ColumnHeader { Text = "Size", Width = 80 });
    list.Columns.Add(new ColumnHeader { Text = "Kind", Width = 100 });
    foreach (var item in items)
      list.Items.Add(item);
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());
    return list;
  }

  [Test]
  public void Given_an_item_with_sub_items_Then_its_cells_start_with_the_label() {
    var item = new ListViewItem("Logo.png", "48 KB", "Image");
    Assert.Multiple(() => {
      Assert.That(item.Cells, Has.Count.EqualTo(3));
      Assert.That(item.Cells[0].Text, Is.EqualTo("Logo.png"));
      Assert.That(item.Cells[1].Text, Is.EqualTo("48 KB"));
      Assert.That(item.Cells[2].Text, Is.EqualTo("Image"));
      Assert.That(new ListViewItem().Cells, Has.Count.EqualTo(1), "an empty item has its blank label cell, as in WinForms");
    });
  }

  [Test]
  public void Given_a_cell_When_its_text_is_set_Then_the_label_or_sub_item_changes_and_the_same_cell_answers_again() {
    var item = new ListViewItem("a", "b");
    var cell = item.Cells[1];
    cell.Text = "B";
    item.Cells[0].Text = "A";
    item.SubItems[0] = "bee";
    Assert.Multiple(() => {
      Assert.That(item.Text, Is.EqualTo("A"));
      Assert.That(cell.Text, Is.EqualTo("bee"), "a cell reads the text it stands for");
      Assert.That(item.Cells[1], Is.SameAs(cell));
      Assert.That(item.Cells.IndexOf(cell), Is.EqualTo(1));
      Assert.That(item.Cells.Contains(cell), Is.True);
    });
  }

  [Test]
  public void Given_cells_added_and_removed_Then_the_sub_items_follow() {
    var item = new ListViewItem("a");
    var added = item.Cells.Add("b");
    item.Cells.Add(new ListViewItem.ListViewSubItem(item, "c") { Name = "kind", Tag = 7 });
    item.Cells.AddRange("d", null!, "e");
    Assert.That(item.SubItems, Is.EqualTo(new[] { "b", "c", "d", "e" }));
    Assert.That(added.Text, Is.EqualTo("b"));

    item.Cells.RemoveAt(3);
    item.Cells.Remove(added);
    item.Cells.Insert(1, new ListViewItem.ListViewSubItem(null, "x"));
    Assert.Multiple(() => {
      Assert.That(item.SubItems, Is.EqualTo(new[] { "x", "c", "e" }));
      Assert.That(added.Text, Is.EqualTo("b"), "a removed cell keeps the text it had");
      Assert.That(item.Cells["kind"]!.Text, Is.EqualTo("c"));
      Assert.That(item.Cells["kind"]!.Tag, Is.EqualTo(7));
    });

    item.Cells.RemoveAt(0);
    Assert.Multiple(() => {
      Assert.That(item.Text, Is.EqualTo("x"), "removing the first cell makes the next one the label");
      Assert.That(item.SubItems, Is.EqualTo(new[] { "c", "e" }));
    });

    item.Cells.Clear();
    Assert.Multiple(() => {
      Assert.That(item.Text, Is.Empty);
      Assert.That(item.SubItems, Is.Empty);
      Assert.That(item.Cells, Has.Count.EqualTo(1));
    });
  }

  [Test]
  public void Given_keyed_cells_Then_they_are_found_by_key_ignoring_case_and_the_first_is_the_items_name() {
    var item = new ListViewItem("a", "b", "c") { Name = "file" };
    item.Cells[2].Name = "Kind";
    Assert.Multiple(() => {
      Assert.That(item.Cells.IndexOfKey("kind"), Is.EqualTo(2));
      Assert.That(item.Cells.ContainsKey("FILE"), Is.True);
      Assert.That(item.Cells[0].Name, Is.EqualTo("file"));
      Assert.That(item.Cells.IndexOfKey(""), Is.EqualTo(-1));
      Assert.That(item.Cells["missing"], Is.Null);
    });

    item.Cells[0].Name = "renamed";
    item.Cells.RemoveByKey("kind");
    item.Cells.RemoveByKey("missing");
    Assert.Multiple(() => {
      Assert.That(item.Name, Is.EqualTo("renamed"));
      Assert.That(item.SubItems, Is.EqualTo(new[] { "b" }));
    });
  }

  [Test]
  public void Given_a_cell_put_in_place_of_another_Then_it_takes_its_text_there() {
    var item = new ListViewItem("a", "b");
    var old = item.Cells[1];
    var replacement = new ListViewItem.ListViewSubItem(null, "new");
    item.Cells[1] = replacement;
    Assert.Multiple(() => {
      Assert.That(item.SubItems, Is.EqualTo(new[] { "new" }));
      Assert.That(item.Cells[1], Is.SameAs(replacement));
      Assert.That(old.Text, Is.EqualTo("b"));
    });
  }

  [Test]
  public void Given_sub_items_changed_straight_Then_the_cells_start_afresh() {
    var item = new ListViewItem("a", "b");
    var cell = item.Cells[1];
    item.SubItems.Add("c");
    Assert.Multiple(() => {
      Assert.That(item.Cells, Has.Count.EqualTo(3));
      Assert.That(item.Cells[2].Text, Is.EqualTo("c"));
      Assert.That(item.Cells.Contains(cell), Is.False);
      Assert.That(cell.Text, Is.EqualTo("b"));
    });
  }

  [Test]
  public void Given_the_WinForms_constructors_Then_the_texts_icon_and_group_land_where_WinForms_puts_them() {
    var group = new ListViewGroup("Files");
    var cells = new[] { new ListViewItem.ListViewSubItem(null, "Logo.png"), new ListViewItem.ListViewSubItem(null, "48 KB") };
    var fromCells = new ListViewItem(cells, 2);
    Assert.Multiple(() => {
      Assert.That(new ListViewItem(["a", "b", "c"]).SubItems, Is.EqualTo(new[] { "b", "c" }));
      Assert.That(new ListViewItem(["a", "b"]).Text, Is.EqualTo("a"));
      Assert.That(new ListViewItem((string[]?)null).Text, Is.Empty);
      Assert.That(new ListViewItem(["a"], 3).ImageIndex, Is.EqualTo(3));
      Assert.That(new ListViewItem(["a"], "key").ImageKey, Is.EqualTo("key"));
      Assert.That(new ListViewItem("a", 4).ImageIndex, Is.EqualTo(4));
      Assert.That(new ListViewItem("a", 4).SubItems, Is.Empty);
      Assert.That(new ListViewItem("a", group).Group, Is.SameAs(group));
      Assert.That(new ListViewItem(["a", "b"], 1, group).Group, Is.SameAs(group));
      Assert.That(new ListViewItem(group).Group, Is.SameAs(group));
      Assert.That(fromCells.Text, Is.EqualTo("Logo.png"));
      Assert.That(fromCells.SubItems, Is.EqualTo(new[] { "48 KB" }));
      Assert.That(fromCells.ImageIndex, Is.EqualTo(2));
      Assert.That(fromCells.Cells[0], Is.SameAs(cells[0]), "the cell objects become the item's cells");
      Assert.That(fromCells.Cells[1], Is.SameAs(cells[1]));
      Assert.That(new ListViewItem(cells, "key", group).ImageKey, Is.EqualTo("key"));
    });
  }

  [Test]
  public void Given_an_item_in_a_details_list_Then_a_cells_bounds_are_its_column_and_the_first_is_the_row() {
    var item = new ListViewItem("a", "b", "c");
    var list = Show(new ListViewItem("first"), item);
    var row = list.GetItemBounds(1);
    Assert.Multiple(() => {
      Assert.That(item.Cells[0].Bounds, Is.EqualTo(row));
      Assert.That(item.Cells[1].Bounds, Is.EqualTo(new System.Drawing.Rectangle(150, row.Y, 80, row.Height)));
      Assert.That(item.Cells[2].Bounds, Is.EqualTo(new System.Drawing.Rectangle(230, row.Y, 100, row.Height)));
      Assert.That(new ListViewItem("x", "y").Cells[1].Bounds, Is.EqualTo(System.Drawing.Rectangle.Empty), "off a list");
    });

    list.View = ListViewView.List;
    Assert.That(item.Cells[1].Bounds, Is.EqualTo(System.Drawing.Rectangle.Empty), "only the Details view has columns");
  }

  [Test]
  public void Given_a_cell_text_set_on_a_shown_list_Then_the_listed_item_reads_it() {
    var item = new ListViewItem("a", "b");
    var list = Show(item);
    item.Cells[1].Text = "changed";
    Assert.That(list.Items[0].SubItems[0], Is.EqualTo("changed"));
  }
}
