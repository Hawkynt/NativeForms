using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms list box members code reaches for beyond the everyday ones (#765): <c>PreferredHeight</c>,
/// <c>IndexFromPoint(Point)</c>, the overridable <c>Sort</c>, <c>DefaultItemHeight</c>, the custom tab stops
/// (<c>UseCustomTabOffsets</c>, <c>CustomTabOffsets</c>) and the public selection collection constructors.
/// </summary>
[TestFixture]
internal sealed class ListBoxMiscMembersTests {
  private static HeadlessCanvasPeer Realize(Control control) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(c => c is not HeadlessPopupPeer);
  }

  private sealed class CountingList : ListBox {
    public int Sorts;

    protected override void Sort() => ++this.Sorts; // keeps the order it has
  }

  [Test]
  public void Given_fixed_rows_Then_the_preferred_height_fits_every_item_and_the_frame() {
    var list = new ListBox { ItemHeight = 20 };
    Assert.That(list.PreferredHeight, Is.EqualTo(20 + 7), "an empty list still wants one row");
    list.Items.AddRange(["a", "b", "c"]);
    Assert.That(list.PreferredHeight, Is.EqualTo((3 * 20) + 7));
    list.BorderStyle = BorderStyle.None;
    Assert.That(list.PreferredHeight, Is.EqualTo(3 * 20));
  }

  [Test]
  public void Given_variable_rows_Then_the_preferred_height_adds_the_measured_heights() {
    var list = new ListBox { DrawMode = DrawMode.OwnerDrawVariable, BorderStyle = BorderStyle.None };
    list.MeasureItem += (_, e) => e.ItemHeight = 10 + (e.Index * 5);
    list.Items.AddRange(["a", "b", "c"]);
    Realize(list);
    Assert.That(list.PreferredHeight, Is.EqualTo(10 + 15 + 20));
  }

  [Test]
  public void Given_a_point_Then_IndexFromPoint_finds_the_row_as_the_coordinates_overload() {
    var list = new ListBox { Bounds = new(0, 0, 120, 110), ItemHeight = 22 };
    list.Items.AddRange(["a", "b", "c"]);
    Realize(list);
    Assert.Multiple(() => {
      Assert.That(list.IndexFromPoint(new Point(5, 30)), Is.EqualTo(1));
      Assert.That(list.IndexFromPoint(new Point(5, 30)), Is.EqualTo(list.IndexFromPoint(5, 30)));
      Assert.That(list.IndexFromPoint(new Point(-1, 0)), Is.EqualTo(-1));
    });
  }

  [Test]
  public void Given_Sorted_turned_on_Then_the_overridable_Sort_orders_the_items() {
    var plain = new ListBox();
    plain.Items.AddRange(["b", "c", "a"]);
    plain.Sorted = true;
    var counting = new CountingList();
    counting.Items.AddRange(["b", "c", "a"]);
    counting.Sorted = true;
    Assert.Multiple(() => {
      Assert.That(plain.Items, Is.EqualTo(new[] { "a", "b", "c" }));
      Assert.That(counting.Sorts, Is.EqualTo(1));
      Assert.That(counting.Items, Is.EqualTo(new[] { "b", "c", "a" }), "the override decides the order");
      Assert.That(ListBox.DefaultItemHeight, Is.EqualTo(13));
    });
  }

  [Test]
  public void Given_custom_tab_offsets_Then_they_stay_ascending_and_each_once() {
    var list = new ListBox();
    Assert.That(list.CustomTabOffsets.Add(40), Is.EqualTo(0));
    Assert.That(list.CustomTabOffsets.Add(8), Is.EqualTo(0));
    list.CustomTabOffsets.AddRange(40, 20);
    var copy = new int[3];
    list.CustomTabOffsets.CopyTo(copy, 0);
    Assert.Multiple(() => {
      Assert.That(list.CustomTabOffsets, Is.EqualTo(new[] { 8, 20, 40 }));
      Assert.That(copy, Is.EqualTo(new[] { 8, 20, 40 }));
      Assert.That(list.CustomTabOffsets.Contains(20), Is.True);
      Assert.That(list.CustomTabOffsets.IndexOf(40), Is.EqualTo(2));
      Assert.That(list.UseCustomTabOffsets, Is.False);
    });

    list.CustomTabOffsets.Remove(20);
    list.CustomTabOffsets.RemoveAt(0);
    Assert.That(list.CustomTabOffsets, Is.EqualTo(new[] { 40 }));
    list.CustomTabOffsets.Clear();
    Assert.That(list.CustomTabOffsets, Is.Empty);
  }

  [Test]
  public void Given_one_custom_tab_offset_Then_tabs_stop_every_that_many_dialog_units() {
    // The headless font is 7 pixels a character, so a dialog unit is 7/4 of a pixel: 16 units are 28 pixels.
    var list = new ListBox { Bounds = new(0, 0, 300, 50), UseCustomTabOffsets = true };
    list.CustomTabOffsets.Add(16);
    list.Items.Add("a\tb\tc");
    var pieces = Realize(list).RaisePaint().TextRects;
    Assert.Multiple(() => {
      Assert.That(pieces.Select(p => p.Text), Is.EqualTo(new[] { "a", "b", "c" }));
      Assert.That(pieces[1].Bounds.X - pieces[0].Bounds.X, Is.EqualTo(28));
      Assert.That(pieces[2].Bounds.X - pieces[0].Bounds.X, Is.EqualTo(56));
    });
  }

  [Test]
  public void Given_several_custom_tab_offsets_Then_tabs_stop_there_and_past_the_last_at_the_default_stops() {
    var list = new ListBox { Bounds = new(0, 0, 400, 50), UseCustomTabOffsets = true };
    list.CustomTabOffsets.AddRange(8, 40);
    list.Items.Add("a\tb\tc\td");
    var pieces = Realize(list).RaisePaint().TextRects;
    Assert.Multiple(() => {
      Assert.That(pieces[1].Bounds.X - pieces[0].Bounds.X, Is.EqualTo(14), "8 units");
      Assert.That(pieces[2].Bounds.X - pieces[0].Bounds.X, Is.EqualTo(70), "40 units");
      Assert.That(pieces[3].Bounds.X - pieces[0].Bounds.X, Is.EqualTo(112), "then every eight characters (56 pixels)");
    });
  }

  [Test]
  public void Given_custom_offsets_without_UseTabStops_Then_tabs_are_not_expanded() {
    var list = new ListBox { Bounds = new(0, 0, 300, 50), UseCustomTabOffsets = true, UseTabStops = false };
    list.CustomTabOffsets.Add(16);
    list.Items.Add("a\tb");
    Assert.That(Realize(list).RaisePaint().TextRects.Select(p => p.Text), Is.EqualTo(new[] { "a\tb" }));
  }

  [Test]
  public void Given_the_WinForms_constructors_Then_the_selection_collections_read_the_given_list() {
    var list = new ListBox { SelectionMode = SelectionMode.MultiExtended };
    list.Items.AddRange(["a", "b", "c"]);
    list.SetSelected(2, true);
    Assert.Multiple(() => {
      Assert.That(new ListBox.SelectedIndexCollection(list), Is.EqualTo(new[] { 2 }));
      Assert.That(new ListBox.SelectedObjectCollection(list), Is.EqualTo(new object[] { "c" }));
      Assert.That(new ListBox.IntegerCollection(list), Is.Empty);
    });
  }
}
