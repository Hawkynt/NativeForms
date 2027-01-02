using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1188: a bar in a cell of a <see cref="TableLayoutPanel"/> that drags the columns or rows beside it.</summary>
[TestFixture(TableLayoutPanelCellLayout.FillCells)]
[TestFixture(TableLayoutPanelCellLayout.WindowsForms)]
internal sealed class TableLayoutSplitterTests(TableLayoutPanelCellLayout cellLayout) {
  private const string Star = "*", Auto = "a";

  private sealed record View(TableLayoutPanel Table, TableLayoutSplitter Bar, HeadlessCanvasPeer Canvas) {
    internal int[] Columns => this.Table.GetColumnWidths();
    internal int[] Rows => this.Table.GetRowHeights();

    internal void Drag(int dx, int dy = 0) {
      this.Canvas.RaiseMouseDown(1, 1);
      // The bar moves under the pointer, whose place in the bar is what the peer reports.
      var start = this.Bar.Location;
      this.Canvas.RaiseMouseMove(1 + dx, 1 + dy);
      this.Canvas.RaiseMouseUp(1 + dx - (this.Bar.Left - start.X), 1 + dy - (this.Bar.Top - start.Y));
    }
  }

  private static (SizeType, float) Length(string text)
    => text == Auto ? (SizeType.AutoSize, 0) : text.EndsWith('*') ? (SizeType.Percent, text.Length == 1 ? 1 : int.Parse(text[..^1])) : (SizeType.Absolute, int.Parse(text));

  /// <summary>A table of these tracks along one axis, 305 px long, with a panel in every track and the bar in <paramref name="at"/>.</summary>
  private View Show(string tracks, int at = 1, bool rows = false, Action<TableLayoutSplitter>? setUp = null, Action<TableLayoutPanel>? table = null, int length = 305, bool shares = false) {
    var lengths = tracks.Split(' ');
    var panel = new TableLayoutPanel { CellLayout = cellLayout, Size = rows ? new(100, length) : new(length, 100), ColumnCount = rows ? 1 : lengths.Length, RowCount = rows ? lengths.Length : 1 };
    foreach (var (type, size) in lengths.Select(Length))
      if (rows)
        panel.RowStyles.Add(new(type, size));
      else
        panel.ColumnStyles.Add(new(type, size));
    if (rows)
      panel.ColumnStyles.Add(new(SizeType.Percent, 100));
    else
      panel.RowStyles.Add(new(SizeType.Percent, 100));
    for (var i = 0; i < lengths.Length; ++i)
      if (i != at || shares)
        panel.Controls.Add(new Panel { Dock = DockStyle.Fill, Size = new(40, 40), Margin = new(0) }, rows ? 0 : i, rows ? i : 0);
    var bar = new TableLayoutSplitter();
    setUp?.Invoke(bar);
    table?.Invoke(panel);
    panel.Controls.Add(bar, rows ? 0 : at, rows ? at : 0);
    var form = new Form { ClientSize = new(800, 600) };
    form.Controls.Add(panel);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return new(panel, bar, backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, bar.Peer)));
  }

  [Test]
  public void Given_ANewBar_Then_ItFillsItsCellAndIsATabStop() {
    var bar = new TableLayoutSplitter();
    Assert.That((bar.Dock, bar.Size, bar.DragIncrement, bar.KeyboardIncrement, bar.ResizeDirection, bar.ResizeBehavior, bar.TabStop, bar.EffectiveAccessibleRole),
      Is.EqualTo((DockStyle.Fill, new Size(5, 5), 1, 10, TableResizeDirection.Auto, TableResizeBehavior.BasedOnAlignment, true, AccessibleRole.Separator)));
    Assert.That(this.Show("* 5 *").Bar.Bounds, Is.EqualTo(new Rectangle(150, 0, 5, 100)));
  }

  [Test]
  public void Given_TwoStarsAroundTheBar_When_DraggedBy30_Then_TheyAre180And120AndKeepThatRatio() {
    var view = this.Show("* 5 *");
    view.Drag(30);
    Assert.That(view.Columns, Is.EqualTo(new[] { 180, 5, 120 }));
    view.Table.Width = 605;
    Assert.That(view.Columns, Is.EqualTo(new[] { 360, 5, 240 }));
  }

  [Test]
  public void Given_Rows_When_Dragged_Then_TheRowsChange() {
    var view = this.Show("* 5 *", rows: true);
    view.Drag(0, 30);
    Assert.That(view.Rows, Is.EqualTo(new[] { 180, 5, 120 }));
  }

  [Test]
  public void Given_TheBarMovesUnderThePointer_When_TheDragGoesOn_Then_ItFollowsThePointer() {
    var view = this.Show("* 5 *");
    view.Canvas.RaiseMouseDown(1, 1);
    view.Canvas.RaiseMouseMove(31, 1); // the bar is at 180 now, so the pointer at 1 is at 181
    view.Canvas.RaiseMouseMove(11, 1);
    view.Canvas.RaiseMouseMove(1, 1);
    Assert.That(view.Columns, Is.EqualTo(new[] { 190, 5, 110 }));
  }

  [Test]
  public void Given_OtherStars_When_TwoAreDraggedManyTimes_Then_TheOthersKeepEveryPixel() {
    var view = this.Show("3* 5 7* 2* *", length: 1018);
    var before = view.Columns;
    foreach (var by in (int[])[1, 17, -40, 3, 101, -7, 1, 1, -1]) {
      view.Drag(by);
      var now = view.Columns;
      Assert.That((now[0] - before[0], now[2] - before[2], now[3], now[4]), Is.EqualTo((by, -by, before[3], before[4])), $"by {by}");
      before = now;
    }
  }

  [Test]
  public void Given_OtherStarsWithLimits_When_TwoAreDragged_Then_TheOthersKeepEveryPixel() {
    // The first star is held at 200, so the weights say nothing about the sizes.
    var view = this.Show("* 5 * *", length: 455, table: static t => t.ColumnStyles[0].MinimumSize = 200);
    Assert.That(view.Columns, Is.EqualTo(new[] { 200, 5, 125, 125 }));
    view.Drag(23);
    Assert.That(view.Columns, Is.EqualTo(new[] { 223, 5, 102, 125 }));
  }

  [TestCase("100 5 *", 30, "130 5 170")]
  [TestCase("* 5 100", 30, "230 5 70")]
  [TestCase("100 5 100 *", 30, "130 5 100 70")]
  [TestCase("a 5 *", 30, "70 5 230")]
  public void Given_ATrackThatIsNoStar_When_Dragged_Then_ItChangesByTheDistance(string tracks, int by, string expected) {
    var view = this.Show(tracks);
    view.Drag(by);
    Assert.That(string.Join(' ', view.Columns), Is.EqualTo(expected));
    Assert.That(view.Table.ColumnStyles[tracks[0] == '*' ? 2 : 0].SizeType, Is.EqualTo(SizeType.Absolute));
  }

  [TestCase("* 5 *", -400, "0 5 300")]
  [TestCase("* 5 *", 400, "300 5 0")]
  [TestCase("100 5 *", 400, "300 5 0")]
  [TestCase("* 5 100", -400, "0 5 300")]
  [TestCase("100 5 *", -400, "0 5 300")]
  public void Given_ALongDrag_Then_TheBarStaysInTheTable(string tracks, int by, string expected) {
    var view = this.Show(tracks);
    view.Drag(by);
    Assert.That(string.Join(' ', view.Columns), Is.EqualTo(expected));
  }

  [TestCase(-400, "60 5 240")]
  [TestCase(400, "220 5 80")]
  public void Given_Limits_When_Dragged_Then_TheyHold(int by, string expected) {
    var view = this.Show("* 5 *", table: static t => (t.ColumnStyles[0].MinimumSize, t.ColumnStyles[0].MaximumSize, t.ColumnStyles[2].MinimumSize) = (60, 220, 70));
    view.Drag(by);
    Assert.That(string.Join(' ', view.Columns), Is.EqualTo(expected));
  }

  [Test]
  public void Given_OnlyFixedTracks_When_Dragged_Then_TheBarStopsAtTheEdgeOfTheTable() {
    var view = this.Show("100 5 50", table: static t => t.GrowStyle = TableLayoutPanelGrowStyle.FixedSize);
    view.Drag(400);
    Assert.That((view.Columns[0], view.Bar.Right), Is.EqualTo((300, 305)));
  }

  [TestCase(DockStyle.Right, "130 * *", 0)] // its own and the next
  [TestCase(DockStyle.Left, "130 * *", 1)] // the one before and its own
  public void Given_ABarAtTheEdgeOfACellItShares_When_Dragged_Then_ItsPlaceSaysWhatMoves(DockStyle dock, string tracks, int at) {
    var view = this.Show(tracks, at, setUp: b => b.Dock = dock, shares: true);
    var cell = view.Table.Controls[at].Bounds;
    Assert.That((cell.Left, view.Bar.Bounds), Is.EqualTo((at == 0 ? 0 : 130, new Rectangle(dock == DockStyle.Right ? cell.Right - 5 : cell.Left, 0, 5, 100))), "both are in the cell");
    view.Drag(30);
    Assert.That((view.Columns[0], view.Columns.Sum()), Is.EqualTo((160, 305)));
  }

  [Test]
  public void Given_ABarInItsOwnShareOfATrack_When_Dragged_Then_TheTrackStaysAsWideAsTheBar() {
    var view = this.Show("* *", 0, setUp: static b => b.Dock = DockStyle.Right, length: 300, shares: true);
    view.Drag(-400);
    Assert.That(view.Columns, Is.EqualTo(new[] { 5, 295 }));
  }

  [TestCase(TableResizeBehavior.PreviousAndCurrent, "130 75 100")]
  [TestCase(TableResizeBehavior.CurrentAndNext, "100 135 70")]
  [TestCase(TableResizeBehavior.PreviousAndNext, "130 105 70")]
  public void Given_ABehaviour_When_Dragged_Then_TheseTracksMove(TableResizeBehavior behavior, string expected) {
    var view = this.Show("100* 105* 100*", setUp: b => (b.ResizeBehavior, b.Anchor) = (behavior, AnchorStyles.Top | AnchorStyles.Bottom));
    view.Drag(30);
    Assert.That(string.Join(' ', view.Columns), Is.EqualTo(expected));
  }

  [TestCase(AnchorStyles.Top | AnchorStyles.Bottom, true)]
  [TestCase(AnchorStyles.Left | AnchorStyles.Right, false)]
  [TestCase(AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, false)]
  [TestCase(AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right, true)]
  public void Given_AnAnchor_Then_TheBarResizesAcrossTheAxisItStretchesAlong(AnchorStyles anchor, bool columns) {
    var view = this.Show("* 30 *", setUp: b => b.Anchor = anchor);
    view.Canvas.RaiseMouseMove(1, 1);
    Assert.That(view.Canvas.Cursor, Is.SameAs(columns ? Cursors.SizeWE : Cursors.SizeNS));
    view.Canvas.RaiseMouseLeave();
    Assert.That(view.Canvas.Cursor, Is.Not.SameAs(columns ? Cursors.SizeWE : Cursors.SizeNS));
  }

  [Test]
  public void Given_ABarWithoutATrackOnOneSide_When_Dragged_Then_NothingMoves() {
    var view = this.Show("5 * *", 0);
    var before = view.Columns;
    view.Drag(30);
    view.Canvas.RaiseKeyDown(Keys.Right);
    Assert.That(view.Columns, Is.EqualTo(before));
  }

  [Test]
  public void Given_ABarOutsideATable_When_Dragged_Then_NothingHappens() {
    var form = new Form { ClientSize = new(300, 200) };
    var bar = new TableLayoutSplitter { Dock = DockStyle.Left };
    form.Controls.Add(bar);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, bar.Peer));
    canvas.RaiseMouseDown(1, 1);
    canvas.RaiseMouseMove(31, 1);
    canvas.RaiseMouseUp(31, 1);
    Assert.That(bar.Bounds, Is.EqualTo(new Rectangle(0, 0, 5, 200)));
  }

  [Test]
  public void Given_ADragIncrement_Then_TheBarMovesInSteps() {
    var view = this.Show("* 5 *", setUp: static b => b.DragIncrement = 20);
    view.Drag(33);
    Assert.That(view.Columns, Is.EqualTo(new[] { 190, 5, 110 }));
    Assert.That(() => view.Bar.DragIncrement = 0, Throws.InstanceOf<ArgumentOutOfRangeException>());
    Assert.That(() => view.Bar.KeyboardIncrement = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void Given_TheFocus_When_AnArrowKeyIsPressed_Then_TheBarMovesAndTellsIt() {
    var view = this.Show("* 5 *");
    var moved = new List<Point>();
    view.Bar.SplitterMoved += (_, e) => moved.Add(new(e.SplitX, e.SplitY));
    view.Canvas.RaiseKeyDown(Keys.Right);
    view.Canvas.RaiseKeyDown(Keys.Right);
    view.Canvas.RaiseKeyDown(Keys.Left);
    view.Canvas.RaiseKeyDown(Keys.Down);
    Assert.That(view.Columns, Is.EqualTo(new[] { 160, 5, 140 }));
    Assert.That(moved, Is.EqualTo(new Point[] { new(160, 0), new(170, 0), new(160, 0) }));

    var rows = this.Show("* 5 *", rows: true);
    rows.Canvas.RaiseKeyDown(Keys.Up);
    rows.Canvas.RaiseKeyDown(Keys.Left);
    Assert.That(rows.Rows, Is.EqualTo(new[] { 140, 5, 160 }));
  }

  [Test]
  public void Given_ADrag_When_ItEnds_Then_ItIsToldOnce_And_AClickIsNot() {
    var view = this.Show("* 5 *");
    var moved = new List<(int, int)>();
    view.Bar.SplitterMoved += (_, e) => moved.Add((e.X, e.SplitX));
    view.Canvas.RaiseMouseDown(1, 1);
    view.Canvas.RaiseMouseUp(1, 1);
    Assert.That(moved, Is.Empty);
    view.Drag(30);
    Assert.That(moved, Is.EqualTo(new[] { (1, 180) }));
  }

  [Test]
  public void Given_ADrag_When_EscapeIsPressed_Then_EveryTrackIsAsBefore() {
    var view = this.Show("3* 5 7* 2*", length: 1000);
    var (before, moved) = (view.Columns, 0);
    view.Bar.SplitterMoved += (_, _) => ++moved;
    view.Canvas.RaiseMouseDown(1, 1);
    view.Canvas.RaiseMouseMove(51, 1);
    view.Canvas.RaiseKeyDown(Keys.Left); // the pointer has it
    Assert.That(view.Columns[0], Is.EqualTo(before[0] + 50));
    view.Canvas.RaiseKeyDown(Keys.Escape);
    view.Canvas.RaiseMouseMove(81, 1);
    view.Canvas.RaiseMouseUp(81, 1);
    Assert.That(view.Columns, Is.EqualTo(before));
    Assert.That(view.Table.ColumnStyles.Select(static s => (s.SizeType, s.Width)), Is.EqualTo(new[] { (SizeType.Percent, 3f), (SizeType.Absolute, 5f), (SizeType.Percent, 7f), (SizeType.Percent, 2f) }));
    Assert.That(moved, Is.Zero);
  }

  [Test]
  public void Given_ADrag_When_TheFocusIsLost_Then_ItIsCancelled() {
    var view = this.Show("* 5 *");
    view.Canvas.RaiseMouseDown(1, 1);
    view.Canvas.RaiseMouseMove(31, 1);
    view.Canvas.RaiseLostFocus();
    view.Canvas.RaiseMouseMove(61, 1);
    Assert.That(view.Columns, Is.EqualTo(new[] { 150, 5, 150 }));
  }

  [TestCase(TableLayoutPanelGrowStyle.FixedSize)]
  [TestCase(TableLayoutPanelGrowStyle.AddColumns)]
  public void Given_AFullTable_When_TheBarSharesACell_Then_ItNeedsNoMoreCells(TableLayoutPanelGrowStyle grow) {
    var view = this.Show("* *", 0, length: 300, shares: true, setUp: static b => b.Dock = DockStyle.Right, table: t => t.GrowStyle = grow);
    Assert.That((view.Columns.Length, view.Bar.Bounds), Is.EqualTo((2, new Rectangle(145, 0, 5, 100))));
  }

  [Test]
  public void Given_TracksWithoutAStyle_When_Dragged_Then_TheyGetOne_And_EscapeTakesItAway() {
    var view = this.Show("* 5 *", table: static t => t.ColumnStyles.RemoveAt(2));
    var before = view.Columns;
    view.Canvas.RaiseMouseDown(1, 1);
    view.Canvas.RaiseMouseMove(31, 1);
    Assert.That(view.Columns[0], Is.EqualTo(before[0] + 30));
    view.Canvas.RaiseKeyDown(Keys.Escape);
    Assert.That((view.Table.ColumnStyles.Count, view.Columns), Is.EqualTo((2, before)));
  }

  [Test]
  public void Given_ABarAcrossARowOfContent_Then_BothKeepTheirCells() {
    // A header over all columns, and the bar beside the content from top to bottom.
    var table = new TableLayoutPanel { CellLayout = cellLayout, Size = new(305, 100), ColumnCount = 3, RowCount = 2 };
    table.ColumnStyles.Add(new(SizeType.Percent, 50));
    table.ColumnStyles.Add(new(SizeType.Absolute, 5));
    table.ColumnStyles.Add(new(SizeType.Percent, 50));
    table.RowStyles.Add(new(SizeType.Absolute, 20));
    table.RowStyles.Add(new(SizeType.Percent, 100));
    Panel header = new() { Dock = DockStyle.Fill, Margin = new(0) }, left = new() { Dock = DockStyle.Fill, Margin = new(0) }, right = new() { Dock = DockStyle.Fill, Margin = new(0) };
    var bar = new TableLayoutSplitter();
    table.Controls.Add(header, 0, 0);
    table.SetColumnSpan(header, 3);
    table.Controls.Add(left, 0, 1);
    table.Controls.Add(right, 2, 1);
    table.Controls.Add(bar, 1, 0);
    table.SetRowSpan(bar, 2);
    Assert.That((header.Bounds, left.Bounds, right.Bounds, bar.Bounds), Is.EqualTo((new Rectangle(0, 0, 305, 20), new Rectangle(0, 20, 150, 80), new Rectangle(155, 20, 150, 80), new Rectangle(150, 0, 5, 100))));
  }

  [Test]
  public void Given_AMirroredForm_When_DraggedToTheRight_Then_TheBarGoesRight() {
    var view = this.Show("* 5 *");
    var form = view.Table.FindForm()!;
    (form.RightToLeft, form.RightToLeftLayout) = (RightToLeft.Yes, true);
    view.Canvas.RaiseMouseDown(1, 1);
    view.Canvas.RaiseMouseMove(31, 1);
    view.Canvas.RaiseMouseUp(1, 1);
    Assert.That(view.Columns, Is.EqualTo(new[] { 120, 5, 180 }), "the first column is the right one");
    view.Canvas.RaiseKeyDown(Keys.Right);
    Assert.That(view.Columns, Is.EqualTo(new[] { 110, 5, 190 }));
  }

  [Test]
  public void Given_TheFocus_Then_TheBarPaintsARing() {
    var view = this.Show("* 5 *");
    static int Rings(RecordingGraphics g) => g.Operations.Count(static o => o.StartsWith("rect ", StringComparison.Ordinal));
    Assert.That((view.Bar.Focused, Rings(view.Canvas.RaisePaint())), Is.EqualTo((true, 1)), "the form gives it to its first tab stop");
    view.Canvas.RaiseLostFocus();
    Assert.That(Rings(view.Canvas.RaisePaint()), Is.Zero);
  }
}
