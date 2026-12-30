using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1083: with <see cref="TableLayoutPanelCellLayout.WindowsForms"/> a table places its children and sizes its tracks as Windows Forms does.
/// <c>Fixtures/TableLayoutWinFormsCells.txt</c> holds layouts measured on Windows by <c>tests/table-cells</c>.
/// </summary>
[TestFixture]
internal sealed class TableLayoutWinFormsCellsTests {
  [Test]
  public void Given_LayoutsMeasuredOnWindowsForms_When_LaidOut_Then_EveryRectangleIsTheSame() {
    var different = new List<string>();
    var count = 0;
    foreach (var line in File.ReadLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "TableLayoutWinFormsCells.txt"))) {
      var (layout, expected) = (line[..line.IndexOf(" => ", StringComparison.Ordinal)], line[(line.IndexOf(" => ", StringComparison.Ordinal) + 4)..]);
      ++count;
      string actual;
      try {
        actual = Measure(layout);
      } catch (ArgumentException) {
        actual = "throws";
      }
      if (actual != expected)
        different.Add($"{layout}\n    expected {expected}\n    but was  {actual}");
    }

    Assert.That(count, Is.GreaterThan(400));
    Assert.That(different, Is.Empty, $"{different.Count} of {count}:\n{string.Join("\n", different.Take(12))}");
  }

  private static string Measure(string layout) {
    var parts = layout.Split(" | ");
    var head = Fields(parts[0]);
    var parent = new Panel { Size = new(600, 500) };
    var table = new TableLayoutPanel { CellLayout = TableLayoutPanelCellLayout.WindowsForms, Size = Pair(head["size"]) };
    parent.Controls.Add(table);
    table.SuspendLayout();
    if (head.ContainsKey("autosize")) {
      table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      table.AutoSize = true;
    }
    if (head.TryGetValue("cols", out var cols))
      table.ColumnCount = int.Parse(cols, CultureInfo.InvariantCulture);
    if (head.TryGetValue("rows", out var rows))
      table.RowCount = int.Parse(rows, CultureInfo.InvariantCulture);
    if (head.TryGetValue("grow", out var grow))
      table.GrowStyle = Enum.Parse<TableLayoutPanelGrowStyle>(grow);
    if (head.ContainsKey("border"))
      table.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
    if (head.TryGetValue("pad", out var pad))
      table.Padding = new(int.Parse(pad, CultureInfo.InvariantCulture));
    foreach (var (kind, size) in Styles(head, "cs"))
      table.ColumnStyles.Add(new(kind, size));
    foreach (var (kind, size) in Styles(head, "rs"))
      table.RowStyles.Add(new(kind, size));

    foreach (var part in parts[1..]) {
      var fields = Fields(part);
      var child = new Sized { Size = Pair(part.Split(' ')[0]) };
      if (fields.TryGetValue("auto", out var auto)) {
        child.Preferred = Pair(auto);
        child.AutoSize = true;
      }
      if (fields.TryGetValue("dock", out var dock))
        child.Dock = Enum.Parse<DockStyle>(dock);
      if (fields.TryGetValue("anchor", out var anchor))
        child.Anchor = Anchors(anchor);
      if (fields.TryGetValue("margin", out var margin))
        child.Margin = new(int.Parse(margin, CultureInfo.InvariantCulture));
      child.Visible = !fields.ContainsKey("hidden");
      if (fields.TryGetValue("cell", out var cell))
        table.Controls.Add(child, First(cell), Second(cell));
      else
        table.Controls.Add(child);
      if (fields.TryGetValue("span", out var span)) {
        table.SetColumnSpan(child, First(span));
        table.SetRowSpan(child, Second(span));
      }
    }

    table.ResumeLayout(true);
    parent.PerformLayout();
    var preferred = table.GetPreferredSize(Size.Empty);
    return $"{table.Width}x{table.Height} [{string.Join(',', table.GetColumnWidths())}] [{string.Join(',', table.GetRowHeights())}] {preferred.Width}x{preferred.Height} | "
        + string.Join(" | ", table.Controls.Select(c => $"{c.Left},{c.Top},{c.Width},{c.Height}"));
  }

  private static Dictionary<string, string> Fields(string part)
      => part.Split(' ').Select(f => f.Split('=')).ToDictionary(f => f[0], f => f.Length > 1 ? f[1] : "");

  private static int First(string pair) => int.Parse(pair.Split(',')[0], CultureInfo.InvariantCulture);

  private static int Second(string pair) => int.Parse(pair.Split(',')[1], CultureInfo.InvariantCulture);

  private static Size Pair(string text) => new(First(text.Replace('x', ',')), Second(text.Replace('x', ',')));

  private static IEnumerable<(SizeType Kind, float Size)> Styles(Dictionary<string, string> head, string key)
      => !head.TryGetValue(key, out var text) ? [] : text.Split(',').Select(s => (
          s[0] switch { 'A' => SizeType.AutoSize, 'P' => SizeType.Percent, _ => SizeType.Absolute },
          s.Length > 1 ? float.Parse(s[1..], CultureInfo.InvariantCulture) : 0));

  private static AnchorStyles Anchors(string text) => text == "None" ? AnchorStyles.None
      : text.Aggregate(AnchorStyles.None, (a, c) => a | c switch { 'T' => AnchorStyles.Top, 'B' => AnchorStyles.Bottom, 'L' => AnchorStyles.Left, _ => AnchorStyles.Right });

  private sealed class Sized : Panel {
    public Size Preferred;

    public override Size GetPreferredSize(Size proposedSize) => this.Preferred.IsEmpty ? base.GetPreferredSize(proposedSize) : this.Preferred;
  }

  private static TableLayoutPanel Table(int columns, int rows)
      => new() { CellLayout = TableLayoutPanelCellLayout.WindowsForms, Size = new(200, 100), ColumnCount = columns, RowCount = rows };

  private static Button Child(int width = 20, int height = 10) => new() { Size = new(width, height), Margin = default };

  [Test]
  public void Given_AHiddenChild_When_ItIsShownAgain_Then_TheOthersMakeRoomAndTakeItBack() {
    var table = Table(2, 1);
    table.ColumnStyles.Add(new(SizeType.Absolute, 50));
    table.ColumnStyles.Add(new(SizeType.Absolute, 50));
    var (first, second) = (Child(), Child());
    table.Controls.AddRange(first, second);
    Assert.That(second.Left, Is.EqualTo(50));

    first.Visible = false;
    Assert.That(second.Left, Is.Zero, "a hidden child leaves its cell to the next one");

    first.Visible = true;
    Assert.That(second.Left, Is.EqualTo(50));
  }

  [Test]
  public void Given_AStretchedChild_When_ItsMarginAndAnchorChange_Then_ItGoesBackToItsOwnSize() {
    var table = Table(1, 1);
    var child = Child();
    child.Dock = DockStyle.Fill;
    table.Controls.Add(child);
    Assert.That(child.Size, Is.EqualTo(new Size(200, 100)));

    child.Margin = new(4);
    child.Dock = DockStyle.None;
    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(4, 4, 20, 10)));

    child.Width = 60;
    Assert.That(child.Size, Is.EqualTo(new Size(60, 10)));
  }

  [Test]
  public void Given_ChildrenWithoutAMargin_When_LaidOut_Then_TheyTakeTheOneOfWindowsForms() {
    var table = Table(1, 0);
    Control[] children = [new Button { Size = new(20, 10) }, new Label { Size = new(20, 10) }, new Button { Size = new(20, 10), Margin = default }, new HScrollBar { Size = new(20, 10) }];
    table.Controls.AddRange(children);
    Assert.That(children.Select(c => c.Location), Is.EqualTo(new Point[] { new(3, 3), new(3, 16), new(0, 26), new(0, 36) }));
    Assert.That(children[0].Margin, Is.EqualTo(new Padding(3)), "it reads as it counts (#1139)");
    table.Controls.Remove(children[0]);
    Assert.That(children[0].Margin, Is.EqualTo(default(Padding)), "it only counts in the table");
  }

  [Test]
  public void Given_AScaledTable_When_LaidOut_Then_FixedTracksMarginsAndOwnSizesScale() {
    var table = Table(3, 1);
    table.ColumnStyles.Add(new(SizeType.Absolute, 40));
    table.ColumnStyles.Add(new(SizeType.AutoSize));
    table.ColumnStyles.Add(new(SizeType.Absolute, 20));
    Control[] children = [new Button { Size = new(10, 10), Dock = DockStyle.Fill }, new Button { Size = new(30, 10), Dock = DockStyle.Fill }];
    table.Controls.AddRange(children);
    Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 40, 36, 124 }));

    table.Scale(new SizeF(2, 2));
    Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 80, 72, 248 }));
    Assert.That(children[1].Bounds, Is.EqualTo(new Rectangle(86, 6, 60, 188)));
  }

  [Test]
  public void Given_ANewTable_When_ChildrenAreAddedToCells_Then_TheyMakeTheColumns() {
    var table = new TableLayoutPanel { CellLayout = TableLayoutPanelCellLayout.WindowsForms, Size = new(200, 100) };
    Assert.That((table.ColumnCount, table.RowCount), Is.EqualTo((0, 0)));

    var (left, right) = (Child(), Child());
    table.Controls.Add(left, 0, 0);
    table.Controls.Add(right, 1, 0);

    Assert.That((left.Bounds, right.Bounds), Is.EqualTo((new Rectangle(0, 0, 20, 10), new Rectangle(20, 0, 20, 10))));
    Assert.Throws<ArgumentOutOfRangeException>(() => table.ColumnCount = -1);
  }

  [Test]
  public void Given_ADerivedTable_When_ItAsksForWindowsFormsCells_Then_ItStartsWithThem() {
    Assert.That(new Derived().CellLayout, Is.EqualTo(TableLayoutPanelCellLayout.WindowsForms));
    Assert.That(new TableLayoutPanel().CellLayout, Is.EqualTo(TableLayoutPanelCellLayout.FillCells));
  }

  private sealed class Derived : TableLayoutPanel {
    protected override TableLayoutPanelCellLayout DefaultCellLayout => TableLayoutPanelCellLayout.WindowsForms;
  }

  [Test]
  public void Given_AWarmTable_When_LaidOutAgain_Then_NothingIsAllocated() {
    var table = Table(3, 2);
    for (var i = 0; i < 6; ++i)
      table.Controls.Add(Child());
    table.PerformLayout();

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 100; ++i)
      table.PerformLayout();
    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(100 * 200), "layout events aside");
  }
}
