using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1187: per-track <see cref="TableLayoutStyle.MinimumSize"/> / <see cref="TableLayoutStyle.MaximumSize"/>,
/// <see cref="TableLayoutStyle.SharedSizeGroup"/> across tracks and tables, <see cref="Control.IsSharedSizeScope"/>,
/// and zero warm-layout allocation when unused.
/// </summary>
[TestFixture]
internal sealed class TableLayoutPanelTrackConstraintsTests {
  private static Button Child(int width = 20, int height = 10) => new() { Size = new(width, height), Margin = Padding.Empty };

  private static TableLayoutPanel MakeTable(TableLayoutPanelCellLayout cellLayout, int columns, int rows, int width = 300, int height = 100)
    => new() { CellLayout = cellLayout, Bounds = new(0, 0, width, height), ColumnCount = columns, RowCount = rows };

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_Two50PercentColumnsIn300Px_When_FirstHasMinimumSize200_Then_WidthsAre200And100(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 2, 1, 300, 100);
    table.ColumnStyles.Add(new(SizeType.Percent, 50) { MinimumSize = 200 });
    table.ColumnStyles.Add(new(SizeType.Percent, 50));
    table.RowStyles.Add(new(SizeType.Percent, 100));
    table.Controls.AddRange(Child(), Child());

    Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 200, 100 }));
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_Two50PercentColumnsIn300Px_When_FirstHasMaximumSize100_Then_WidthsAre100And200(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 2, 1, 300, 100);
    table.ColumnStyles.Add(new(SizeType.Percent, 50) { MaximumSize = 100 });
    table.ColumnStyles.Add(new(SizeType.Percent, 50));
    table.RowStyles.Add(new(SizeType.Percent, 100));
    table.Controls.AddRange(Child(), Child());

    Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 100, 200 }));
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_ThreeEqualPercentColumnsIn300Px_When_FirstHasMin200AndSecondHasMax80_Then_WidthsAre200_50_50(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 3, 1, 300, 100);
    table.ColumnStyles.Add(new(SizeType.Percent, 1) { MinimumSize = 200 });
    table.ColumnStyles.Add(new(SizeType.Percent, 1) { MaximumSize = 80 });
    table.ColumnStyles.Add(new(SizeType.Percent, 1));
    table.RowStyles.Add(new(SizeType.Percent, 100));
    table.Controls.AddRange(Child(), Child(), Child());

    Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 200, 50, 50 }));
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_ThreeEqualPercentColumnsIn300Px_When_CascadingMaxConstraintsApply_Then_RedistributionCascades(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 3, 1, 300, 100);
    table.ColumnStyles.Add(new(SizeType.Percent, 1) { MaximumSize = 50 });
    table.ColumnStyles.Add(new(SizeType.Percent, 1) { MaximumSize = 110 });
    table.ColumnStyles.Add(new(SizeType.Percent, 1));
    table.RowStyles.Add(new(SizeType.Percent, 100));
    table.Controls.AddRange(Child(), Child(), Child());

    Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 50, 110, 140 }));
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_PercentRowsWithMinAndMax_When_LaidOut_Then_RowHeightsRespectBoundsAndRedistribute(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 1, 2, 100, 300);
    table.ColumnStyles.Add(new(SizeType.Percent, 100));
    table.RowStyles.Add(new(SizeType.Percent, 50) { MinimumSize = 200 });
    table.RowStyles.Add(new(SizeType.Percent, 50));
    table.Controls.AddRange(Child(), Child());

    Assert.That(table.GetRowHeights(), Is.EqualTo(new[] { 200, 100 }));
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_AbsoluteOrAutoSizeTrackWithBounds_When_LaidOutAndMeasured_Then_ClampedWithMinimumWinningOverMaximum(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 4, 2, 500, 120);
    table.ColumnStyles.Add(new(SizeType.Absolute, 30) { MinimumSize = 50 });
    table.ColumnStyles.Add(new(SizeType.Absolute, 120) { MaximumSize = 70 });
    table.ColumnStyles.Add(new(SizeType.AutoSize) { MinimumSize = 80, MaximumSize = 60 }); // min wins over max
    table.ColumnStyles.Add(new(SizeType.AutoSize) { MaximumSize = 45 });
    table.RowStyles.Add(new(SizeType.Absolute, 40) { MinimumSize = 60 });
    table.RowStyles.Add(new(SizeType.Percent, 100));
    table.Controls.AddRange(Child(10, 10), Child(10, 10), Child(25, 10), Child(100, 10));

    Assert.Multiple(() => {
      Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 50, 70, 80, 45 }));
      Assert.That(table.GetRowHeights(), Is.EqualTo(new[] { 60, 60 }));
      Assert.That(table.GetPreferredSize(Size.Empty), Is.EqualTo(new Size(50 + 70 + 80 + 45, 60)));
    });
  }

  [Test]
  public void Given_WindowsFormsCellLayout_When_LastTrackHasMaximumSizeAndExtraSpaceRemains_Then_LastTrackDoesNotExceedMaximumSize() {
    var table = MakeTable(TableLayoutPanelCellLayout.WindowsForms, 2, 1, 300, 100);
    table.ColumnStyles.Add(new(SizeType.Percent, 50) { MaximumSize = 80 });
    table.ColumnStyles.Add(new(SizeType.Percent, 50) { MaximumSize = 90 });
    table.RowStyles.Add(new(SizeType.AutoSize) { MaximumSize = 40 });
    table.Controls.AddRange(Child(20, 20), Child(20, 20));

    Assert.Multiple(() => {
      Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 80, 90 }));
      Assert.That(table.GetRowHeights(), Is.EqualTo(new[] { 40 }));
    });
  }

  [Test]
  public void Given_NegativeMinimumOrMaximumSize_When_Assigned_Then_ThrowsArgumentOutOfRangeException() {
    var style = new ColumnStyle(SizeType.Percent, 50);

    Assert.Multiple(() => {
      Assert.Throws<ArgumentOutOfRangeException>(() => style.MinimumSize = -1);
      Assert.Throws<ArgumentOutOfRangeException>(() => style.MaximumSize = -5);
    });
  }

  [Test]
  public void Given_LayoutSettingsAssignedFromAnotherTable_When_Copied_Then_BoundsAndSharedSizeGroupAreCopied() {
    var source = new TableLayoutPanel { ColumnCount = 1, RowCount = 1 };
    source.ColumnStyles.Add(new(SizeType.AutoSize) { MinimumSize = 30, MaximumSize = 120, SharedSizeGroup = "cols" });
    source.RowStyles.Add(new(SizeType.Percent, 50) { MinimumSize = 20, MaximumSize = 80, SharedSizeGroup = "rows" });

    var target = new TableLayoutPanel { LayoutSettings = source.LayoutSettings };

    Assert.Multiple(() => {
      Assert.That((target.ColumnStyles[0].MinimumSize, target.ColumnStyles[0].MaximumSize, target.ColumnStyles[0].SharedSizeGroup), Is.EqualTo((30, 120, "cols")));
      Assert.That((target.RowStyles[0].MinimumSize, target.RowStyles[0].MaximumSize, target.RowStyles[0].SharedSizeGroup), Is.EqualTo((20, 80, "rows")));
    });
  }

  [Test]
  public void Given_WindowsFormsCellLayout_When_Scaled_Then_TrackMinimumAndMaximumSizesScale() {
    var table = MakeTable(TableLayoutPanelCellLayout.WindowsForms, 1, 1, 200, 100);
    table.ColumnStyles.Add(new(SizeType.Percent, 100) { MinimumSize = 40, MaximumSize = 100 });
    table.RowStyles.Add(new(SizeType.Percent, 100) { MinimumSize = 20, MaximumSize = 60 });

    table.Scale(new SizeF(1.5f, 2.0f));

    Assert.Multiple(() => {
      Assert.That((table.ColumnStyles[0].MinimumSize, table.ColumnStyles[0].MaximumSize), Is.EqualTo((60, 150)));
      Assert.That((table.RowStyles[0].MinimumSize, table.RowStyles[0].MaximumSize), Is.EqualTo((40, 120)));
    });
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_TwoTablesInOneSharedSizeScope_When_AutoSizeColumnsShareGroup_Then_BothTakeLargestWidthAndUpdateOnShrinkOrRemoval(TableLayoutPanelCellLayout cellLayout) {
    var scope = new Panel { Size = new(400, 200), IsSharedSizeScope = true };
    var first = MakeTable(cellLayout, 2, 1, 300, 50);
    first.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "labels" });
    first.ColumnStyles.Add(new(SizeType.Percent, 100));
    var narrow = Child(60, 20);
    first.Controls.AddRange(narrow, Child(20, 20));

    var second = MakeTable(cellLayout, 2, 1, 300, 50);
    second.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "labels" });
    second.ColumnStyles.Add(new(SizeType.Percent, 100));
    var wide = Child(140, 20);
    second.Controls.AddRange(wide, Child(20, 20));

    scope.Controls.Add(first);
    scope.Controls.Add(second);

    Assert.Multiple(() => {
      Assert.That(first.GetColumnWidths()[0], Is.EqualTo(140));
      Assert.That(second.GetColumnWidths()[0], Is.EqualTo(140));
      Assert.That(first.GetColumnWidths()[1], Is.EqualTo(160));
    });

    wide.Size = new(90, 20);
    Assert.Multiple(() => {
      Assert.That(first.GetColumnWidths()[0], Is.EqualTo(90));
      Assert.That(second.GetColumnWidths()[0], Is.EqualTo(90));
    });

    second.ColumnStyles[0].SharedSizeGroup = null;
    Assert.That(first.GetColumnWidths()[0], Is.EqualTo(60));

    second.ColumnStyles[0].SharedSizeGroup = "labels";
    Assert.That(first.GetColumnWidths()[0], Is.EqualTo(90));

    scope.Controls.Remove(second);
    Assert.That(first.GetColumnWidths()[0], Is.EqualTo(60));
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_TwoTracksInSameTableWithSharedSizeGroup_When_LaidOut_Then_BothTakeLargestSize(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 3, 1, 300, 100);
    table.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "pair" });
    table.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "pair" });
    table.ColumnStyles.Add(new(SizeType.Percent, 100));
    table.Controls.AddRange(Child(50, 20), Child(110, 20), Child(10, 20));

    Assert.That(table.GetColumnWidths(), Is.EqualTo(new[] { 110, 110, 80 }));
  }

  [Test]
  public void Given_TwoSiblingContainersEachWithIsSharedSizeScope_When_TablesUseSameGroupName_Then_ScopesAreIndependent() {
    var form = new Form { ClientSize = new(400, 300) };
    var scopeA = new Panel { Size = new(400, 100), IsSharedSizeScope = true };
    var scopeB = new Panel { Size = new(400, 100), IsSharedSizeScope = true };

    var tableA = MakeTable(TableLayoutPanelCellLayout.FillCells, 2, 1, 300, 50);
    tableA.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "col" });
    tableA.ColumnStyles.Add(new(SizeType.Percent, 100));
    tableA.Controls.AddRange(Child(55, 20), Child(20, 20));

    var tableB = MakeTable(TableLayoutPanelCellLayout.FillCells, 2, 1, 300, 50);
    tableB.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "col" });
    tableB.ColumnStyles.Add(new(SizeType.Percent, 100));
    tableB.Controls.AddRange(Child(150, 20), Child(20, 20));

    scopeA.Controls.Add(tableA);
    scopeB.Controls.Add(tableB);
    form.Controls.AddRange(scopeA, scopeB);

    Assert.Multiple(() => {
      Assert.That(tableA.GetColumnWidths()[0], Is.EqualTo(55));
      Assert.That(tableB.GetColumnWidths()[0], Is.EqualTo(150));
    });

    scopeA.IsSharedSizeScope = false;
    scopeB.IsSharedSizeScope = false;
    Assert.Multiple(() => {
      Assert.That(tableA.GetColumnWidths()[0], Is.EqualTo(150));
      Assert.That(tableB.GetColumnWidths()[0], Is.EqualTo(150));
    });

    scopeA.IsSharedSizeScope = true;
    Assert.That(tableA.GetColumnWidths()[0], Is.EqualTo(55));
  }

  [Test]
  public void Given_SharedSizeGroupTrackWithOwnMaximumSize_When_PeerIsWider_Then_TrackStillHonorsItsOwnMaximumSize() {
    var scope = new Panel { Size = new(400, 200), IsSharedSizeScope = true };
    var first = MakeTable(TableLayoutPanelCellLayout.FillCells, 2, 1, 300, 50);
    first.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "capped", MaximumSize = 100 });
    first.ColumnStyles.Add(new(SizeType.Percent, 100));
    first.Controls.AddRange(Child(50, 20), Child(20, 20));

    var second = MakeTable(TableLayoutPanelCellLayout.FillCells, 2, 1, 300, 50);
    second.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "capped" });
    second.ColumnStyles.Add(new(SizeType.Percent, 100));
    second.Controls.AddRange(Child(140, 20), Child(20, 20));

    scope.Controls.AddRange(first, second);

    Assert.Multiple(() => {
      Assert.That(first.GetColumnWidths()[0], Is.EqualTo(100));
      Assert.That(second.GetColumnWidths()[0], Is.EqualTo(140));
    });
  }

  [Test]
  public void Given_TwoTablesInSameFormWithoutExplicitIsSharedSizeScope_When_AutoSizeColumnsShareGroup_Then_TheyShareRootScopeWhileDetachedTablesStayIsolated() {
    var form = new Form { ClientSize = new(400, 200) };
    var first = MakeTable(TableLayoutPanelCellLayout.FillCells, 2, 1, 300, 50);
    first.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "g" });
    first.ColumnStyles.Add(new(SizeType.Percent, 100));
    first.Controls.AddRange(Child(45, 20), Child(20, 20));

    var second = MakeTable(TableLayoutPanelCellLayout.FillCells, 2, 1, 300, 50);
    second.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "g" });
    second.ColumnStyles.Add(new(SizeType.Percent, 100));
    second.Controls.AddRange(Child(125, 20), Child(20, 20));

    var detached = MakeTable(TableLayoutPanelCellLayout.FillCells, 2, 1, 300, 50);
    detached.ColumnStyles.Add(new(SizeType.AutoSize) { SharedSizeGroup = "g" });
    detached.ColumnStyles.Add(new(SizeType.Percent, 100));
    detached.Controls.AddRange(Child(35, 20), Child(20, 20));

    form.Controls.AddRange(first, second);

    Assert.Multiple(() => {
      Assert.That(first.GetColumnWidths()[0], Is.EqualTo(125));
      Assert.That(second.GetColumnWidths()[0], Is.EqualTo(125));
      Assert.That(detached.GetColumnWidths()[0], Is.EqualTo(35));
    });
  }

  [TestCase(TableLayoutPanelCellLayout.FillCells)]
  [TestCase(TableLayoutPanelCellLayout.WindowsForms)]
  public void Given_TableWithoutLimitsOrSharedGroups_When_LaidOutAfterWarmUp_Then_WarmPerformLayoutAllocatesZeroBytes(TableLayoutPanelCellLayout cellLayout) {
    var table = MakeTable(cellLayout, 3, 2, 300, 120);
    table.ColumnStyles.Add(new(SizeType.Absolute, 50));
    table.ColumnStyles.Add(new(SizeType.AutoSize));
    table.ColumnStyles.Add(new(SizeType.Percent, 100));
    table.RowStyles.Add(new(SizeType.AutoSize));
    table.RowStyles.Add(new(SizeType.Percent, 100));
    table.Controls.AddRange(Child(30, 20), Child(45, 20), Child(20, 20), Child(30, 20), Child(60, 20), Child(20, 20));

    table.PerformLayout();
    var before = GC.GetAllocatedBytesForCurrentThread();
    table.PerformLayout();
    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(allocated, Is.Zero, $"{allocated} bytes allocated on warm PerformLayout");
  }
}
