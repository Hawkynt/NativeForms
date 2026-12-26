using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="DataGridView.SortCompare"/>, <see cref="DataGridView.Sorted"/>, <see cref="DataGridView.ScrollBars"/>,
/// <see cref="DataGridView.AutoSizeColumnsMode"/> and <see cref="DataGridView.AutoSize"/> (#449), driven through the
/// headless canvas.
/// </summary>
[TestFixture]
internal sealed class DataGridViewSortingAndViewTests {
  private sealed record Person(string Name, int Age);

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    _canvases.AddOrUpdate(grid, canvas);
    return canvas;
  }

  private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DataGridView, HeadlessCanvasPeer> _canvases = new();
  private static readonly string[] _names = ["Alice", "Bob", "Carolina"];

  private static DataGridView MakeGrid() {
    // 22px header + rows at 22px; columns at x 0..100 and 100..160.
    var grid = new DataGridView { Bounds = new(0, 0, 200, 110) }.Classic();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) { Width = 60 });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25), new Person("Carolina", 40)]);
    return grid;
  }

  // The names as the grid paints them, top to bottom.
  private static string[] NamesInDisplayOrder(DataGridView grid) {
    Assert.That(_canvases.TryGetValue(grid, out var canvas), "realized");
    var g = canvas!.RaisePaint();
    return [.. g.TextRects.Where(static t => _names.Contains(t.Text)).OrderBy(static t => t.Bounds.Y).Select(static t => t.Text)];
  }

  [Test]
  public void A_handled_SortCompare_decides_the_order() {
    var grid = MakeGrid();
    grid.SortCompare += static (_, e) => {
      e.SortResult = ((string)e.CellValue1!).Length.CompareTo(((string)e.CellValue2!).Length);
      e.Handled = true;
    };
    Realize(grid);

    grid.Sort(grid.Columns[0], SortOrder.Descending);

    Assert.That(NamesInDisplayOrder(grid), Is.EqualTo(new[] { "Carolina", "Alice", "Bob" }));
  }

  [Test]
  public void An_unhandled_SortCompare_falls_back_to_the_value_order_and_sees_the_rows() {
    var grid = MakeGrid();
    var pairs = new List<(int, int, object?, object?)>();
    DataGridViewColumn? sorted = null;
    grid.SortCompare += (_, e) => {
      sorted = e.Column;
      pairs.Add((e.RowIndex1, e.RowIndex2, e.CellValue1, e.CellValue2));
    };
    Realize(grid);

    grid.Sort(grid.Columns[1], SortOrder.Ascending);

    Assert.Multiple(() => {
      Assert.That(NamesInDisplayOrder(grid), Is.EqualTo(new[] { "Bob", "Alice", "Carolina" }));
      Assert.That(sorted, Is.SameAs(grid.Columns[1]));
      Assert.That(pairs, Is.Not.Empty);
      Assert.That(pairs, Has.All.Matches<(int A, int B, object? X, object? Y)>(p => Equals(p.X, ((Person)grid.Items[p.A]!).Age) && Equals(p.Y, ((Person)grid.Items[p.B]!).Age)));
    });
  }

  [Test]
  public void The_column_SortComparison_wins_without_asking_SortCompare() {
    var grid = MakeGrid();
    grid.Columns[0].SortComparison = static (x, y) => ((Person)y!).Age.CompareTo(((Person)x!).Age);
    var asked = 0;
    grid.SortCompare += (_, _) => ++asked;
    Realize(grid);

    grid.Sort(grid.Columns[0], SortOrder.Ascending);

    Assert.Multiple(() => {
      Assert.That(NamesInDisplayOrder(grid), Is.EqualTo(new[] { "Carolina", "Alice", "Bob" }));
      Assert.That(asked, Is.Zero);
    });
  }

  [Test]
  public void Sorted_follows_a_sort_and_a_header_click_but_not_clearing() {
    var grid = MakeGrid();
    grid.Columns[1].SortMode = DataGridViewColumnSortMode.Automatic;
    var order = new List<string>();
    grid.Sorted += (_, _) => order.Add(string.Join(",", NamesInDisplayOrder(grid)));
    var canvas = Realize(grid);

    grid.Sort(grid.Columns[0], SortOrder.Descending);
    canvas.RaiseMouseDown(130, 5);
    canvas.RaiseMouseUp(130, 5);
    grid.Sort(null, SortOrder.None);

    Assert.That(order, Is.EqualTo(new[] { "Carolina,Bob,Alice", "Bob,Alice,Carolina" }), "each handler sees the new order");
  }

  [Test]
  public void ScrollBars_hides_the_bars_it_leaves_out() {
    var grid = MakeGrid();
    for (var i = 0; i < 20; ++i)
      grid.Items.Add(new Person("P" + i, i));
    grid.Columns[0].Width = 300;
    Realize(grid);

    Assert.Multiple(() => {
      Assert.That(grid.ScrollBars, Is.EqualTo(ScrollBars.Both));
      Assert.That(grid.IsVerticalScrollBarVisible && grid.IsHorizontalScrollBarVisible, Is.True);
    });

    grid.ScrollBars = ScrollBars.Vertical;
    Assert.Multiple(() => {
      Assert.That(grid.IsVerticalScrollBarVisible, Is.True);
      Assert.That(grid.IsHorizontalScrollBarVisible, Is.False);
    });

    grid.ScrollBars = ScrollBars.None;
    Assert.That(grid.IsVerticalScrollBarVisible || grid.IsHorizontalScrollBarVisible, Is.False);
  }

  [Test]
  public void AutoSizeColumnsMode_applies_to_the_columns_without_their_own_mode() {
    var grid = MakeGrid();
    grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
    grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnMode.Fill;
    var canvas = Realize(grid);

    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(new DataGridView().AutoSizeColumnsMode, Is.EqualTo(DataGridViewAutoSizeColumnMode.None));
      Assert.That(grid.Columns[0].Width + grid.Columns[1].Width, Is.EqualTo(200), "the two fill the width");
      Assert.That(grid.Columns[0].Width, Is.EqualTo(grid.Columns[1].Width));
    });
  }

  [Test]
  public void AutoSize_fits_the_columns_and_rows() {
    var grid = MakeGrid();
    grid.ShowRowHeaders = true;
    var expected = new Size(grid.RowHeaderWidth + 160 + 2, 22 + (3 * 22) + 2);

    Assert.Multiple(() => {
      Assert.That(grid.GetPreferredSize(Size.Empty), Is.EqualTo(expected));
      Assert.That(new DataGridView().AutoSize, Is.False);
    });
  }

  [Test]
  public void An_auto_sized_grid_takes_its_preferred_size_in_the_layout_pass() {
    var grid = MakeGrid();
    grid.Bounds = new(0, 0, 50, 50); // GrowOnly, the default, grows from smaller than the content
    grid.AutoSize = true;
    Realize(grid);

    Assert.That(grid.Size, Is.EqualTo(new Size(160 + 2, 22 + (3 * 22) + 2)));
  }
}
