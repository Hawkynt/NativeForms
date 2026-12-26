using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' <c>ListViewItemSorter</c>, <c>RedrawItems</c>, <c>ArrangeIcons(ListViewAlignment)</c> and
/// <c>InsertionMark</c> on <see cref="ListView"/> (#765).
/// </summary>
[TestFixture]
internal sealed class ListViewSorterInsertionMarkTests {
  private sealed class ByLength : IComparer {
    public int Compare(object? x, object? y) => ((ListViewItem)x!).Text.Length.CompareTo(((ListViewItem)y!).Text.Length);
  }

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ListView Show(out HeadlessCanvasPeer canvas, ListViewView view = ListViewView.LargeIcon, int items = 4) {
    var list = new ListView { Bounds = new(0, 0, 400, 200), View = view };
    for (var i = 0; i < items; ++i)
      list.Items.Add(new ListViewItem($"Item{i}"));

    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  [Test]
  public void Given_a_comparer_When_set_Then_the_items_sort_by_it_and_it_reads_back() {
    var list = new ListView();
    list.Items.AddRange([new ListViewItem("ccc"), new ListViewItem("a"), new ListViewItem("bb")]);
    var comparer = new ByLength();
    list.ListViewItemSorter = comparer;
    Assert.Multiple(() => {
      Assert.That(list.Items.Select(static i => i.Text), Is.EqualTo(new[] { "a", "bb", "ccc" }));
      Assert.That(list.ListViewItemSorter, Is.SameAs(comparer));
      Assert.That(list.ItemSorter, Is.Not.Null);
    });

    list.ItemSorter = static (a, b) => string.CompareOrdinal(b.Text, a.Text);
    Assert.That(list.ListViewItemSorter, Is.Null, "a delegate sorter replaces the comparer");

    list.ListViewItemSorter = comparer;
    list.ListViewItemSorter = null;
    Assert.That((list.ListViewItemSorter, list.ItemSorter), Is.EqualTo(((IComparer?)null, (Comparison<ListViewItem>?)null)));
  }

  [Test]
  public void Given_items_When_redrawn_Then_their_cells_are_invalidated_and_bad_ranges_throw() {
    var list = Show(out var canvas, ListViewView.Details);
    canvas.InvalidatedRegions.Clear();
    list.RedrawItems(1, 2, invalidateOnly: true);
    Assert.Multiple(() => {
      Assert.That(canvas.InvalidatedRegions, Has.Some.EqualTo(Rectangle.Union(list.GetItemRect(1), list.GetItemRect(2))));
      Assert.That(() => list.RedrawItems(2, 1, true), Throws.ArgumentException);
      Assert.That(() => list.RedrawItems(0, 4, true), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => list.RedrawItems(-1, 0, false), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => list.RedrawItems(0, 0, false), Throws.Nothing);
    });
  }

  [Test]
  public void Given_an_alignment_When_arranged_Then_it_lays_out_and_an_undefined_one_throws() {
    var list = Show(out _);
    Assert.Multiple(() => {
      Assert.That(() => list.ArrangeIcons(ListViewAlignment.SnapToGrid), Throws.Nothing);
      Assert.That(() => list.ArrangeIcons((ListViewAlignment)3), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_an_insertion_mark_When_placed_Then_a_bar_is_painted_at_the_items_edge() {
    var list = Show(out var canvas);
    var mark = list.InsertionMark;
    Assert.That((mark.Index, mark.AppearsAfterItem, mark.Bounds, mark.Color), Is.EqualTo((-1, false, Rectangle.Empty, list.ForeColor)));

    mark.Color = Color.Red;
    mark.Index = 1;
    var cell = list.GetItemRect(1);
    Assert.That(mark.Bounds, Is.EqualTo(new Rectangle(cell.X - 1, cell.Y, 2, cell.Height)));
    Assert.That(canvas.RaisePaint().Operations, Does.Contain($"fill {Hex(Color.Red)} {cell.X - 1},{cell.Y},2,{cell.Height}"));

    mark.AppearsAfterItem = true;
    Assert.That(mark.Bounds.X, Is.EqualTo(cell.Right - 1));

    list.View = ListViewView.Details;
    Assert.That(mark.Bounds, Is.EqualTo(Rectangle.Empty), "the bar is the icon views'");
  }

  [Test]
  public void Given_a_point_Then_the_nearest_index_is_the_closest_cell() {
    var list = Show(out _);
    var third = list.GetItemRect(2);
    Assert.Multiple(() => {
      Assert.That(list.InsertionMark.NearestIndex(new Point(third.X + 3, third.Y + 3)), Is.EqualTo(2));
      Assert.That(new ListView().InsertionMark.NearestIndex(Point.Empty), Is.EqualTo(-1));
    });
  }
}
