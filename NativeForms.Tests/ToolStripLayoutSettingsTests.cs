using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>ToolStrip.LayoutSettings</c> and <c>CreateLayoutSettings</c> (#770): a flow strip hands out
/// <see cref="FlowLayoutSettings"/>, a table strip <see cref="TableLayoutSettings"/>, a stacking one none; what is
/// set through them arranges the items.
/// </summary>
[TestFixture]
internal sealed class ToolStripLayoutSettingsTests {
  private static ToolStrip CreateStrip(ToolStripLayoutStyle style, int width, int height, int buttons, out ToolStripButton[] items) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, height), LayoutStyle = style };
    items = new ToolStripButton[buttons];
    for (var i = 0; i < buttons; ++i)
      strip.Items.Add(items[i] = new ToolStripButton("B" + (i + 1)));

    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    form.RealizeWindow(new HeadlessBackend());
    return strip;
  }

  private sealed class ProbeStrip : ToolStrip {
    public LayoutSettings? Create(ToolStripLayoutStyle style) => this.CreateLayoutSettings(style);
  }

  [Test]
  public void A_stacking_strip_has_no_layout_settings() {
    var probe = new ProbeStrip();

    Assert.Multiple(() => {
      Assert.That(new ToolStrip().LayoutSettings, Is.Null);
      Assert.That(probe.Create(ToolStripLayoutStyle.HorizontalStackWithOverflow), Is.Null);
      Assert.That(probe.Create(ToolStripLayoutStyle.StackWithOverflow), Is.Null);
      Assert.That(probe.Create(ToolStripLayoutStyle.Flow), Is.InstanceOf<FlowLayoutSettings>());
      Assert.That(probe.Create(ToolStripLayoutStyle.Table), Is.InstanceOf<TableLayoutSettings>());
    });
  }

  [Test]
  public void The_settings_follow_the_layout_style_and_stay_the_same_object_meanwhile() {
    var strip = new ToolStrip { LayoutStyle = ToolStripLayoutStyle.Flow };
    var flow = strip.LayoutSettings;
    var again = strip.LayoutSettings;
    strip.LayoutStyle = ToolStripLayoutStyle.Table;
    var table = strip.LayoutSettings;
    strip.LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow;

    Assert.Multiple(() => {
      Assert.That(flow, Is.InstanceOf<FlowLayoutSettings>());
      Assert.That(again, Is.SameAs(flow));
      Assert.That(flow!.LayoutEngine, Is.SameAs(strip.LayoutEngine));
      Assert.That(table, Is.InstanceOf<TableLayoutSettings>());
      Assert.That(strip.LayoutSettings, Is.Null);
      Assert.That(new StatusStrip().LayoutSettings, Is.InstanceOf<TableLayoutSettings>(), "a status strip lays out as a table");
    });
  }

  [Test]
  public void Flow_settings_start_with_the_WinForms_defaults() {
    var flow = (FlowLayoutSettings)new ToolStrip { LayoutStyle = ToolStripLayoutStyle.Flow }.LayoutSettings!;

    Assert.Multiple(() => {
      Assert.That(flow.FlowDirection, Is.EqualTo(FlowDirection.LeftToRight));
      Assert.That(flow.WrapContents, Is.True);
    });
  }

  [Test]
  public void Flow_without_wrapping_keeps_one_row() {
    var strip = CreateStrip(ToolStripLayoutStyle.Flow, 50, 80, 3, out var buttons);

    ((FlowLayoutSettings)strip.LayoutSettings!).WrapContents = false;

    Assert.Multiple(() => {
      Assert.That(buttons.Select(b => b.Bounds.Y).Distinct(), Is.EqualTo(new[] { 0 }));
      Assert.That(buttons[2].Bounds.X, Is.EqualTo(44));
    });
  }

  [Test]
  public void A_flow_break_starts_a_new_row_after_the_item() {
    var strip = CreateStrip(ToolStripLayoutStyle.Flow, 200, 80, 3, out var buttons);
    var flow = (FlowLayoutSettings)strip.LayoutSettings!;

    flow.SetFlowBreak(buttons[0], true);

    Assert.Multiple(() => {
      Assert.That(flow.GetFlowBreak(buttons[0]), Is.True);
      Assert.That(flow.GetFlowBreak(buttons[1]), Is.False);
      Assert.That(buttons[1].Bounds.Location, Is.EqualTo(new Point(0, buttons[0].Bounds.Bottom)));
      Assert.That(buttons[2].Bounds.X, Is.EqualTo(22));
      Assert.That(() => flow.GetFlowBreak(new Button()), Throws.ArgumentException, "a strip's flow arranges items");
    });
  }

  [Test]
  public void Top_down_flow_stacks_the_items_and_wraps_into_the_next_column() {
    var strip = CreateStrip(ToolStripLayoutStyle.Flow, 200, 50, 3, out var buttons);

    ((FlowLayoutSettings)strip.LayoutSettings!).FlowDirection = FlowDirection.TopDown;

    Assert.Multiple(() => {
      Assert.That(buttons[0].Bounds.Location, Is.EqualTo(Point.Empty));
      Assert.That(buttons[1].Bounds.Location, Is.EqualTo(new Point(0, buttons[0].Bounds.Bottom)));
      Assert.That(buttons[2].Bounds.Location, Is.EqualTo(new Point(buttons[0].Bounds.Right, 0)));
    });
  }

  [Test]
  public void Right_to_left_flow_starts_at_the_right_edge() {
    var strip = CreateStrip(ToolStripLayoutStyle.Flow, 200, 50, 2, out var buttons);

    ((FlowLayoutSettings)strip.LayoutSettings!).FlowDirection = FlowDirection.RightToLeft;

    Assert.Multiple(() => {
      Assert.That(buttons[0].Bounds.Right, Is.EqualTo(200));
      Assert.That(buttons[1].Bounds.Right, Is.EqualTo(buttons[0].Bounds.Left));
    });
  }

  [Test]
  public void Table_settings_start_with_the_WinForms_defaults() {
    var table = (TableLayoutSettings)new ToolStrip { LayoutStyle = ToolStripLayoutStyle.Table }.LayoutSettings!;

    Assert.Multiple(() => {
      Assert.That((table.ColumnCount, table.RowCount), Is.EqualTo((0, 0)));
      Assert.That(table.GrowStyle, Is.EqualTo(TableLayoutPanelGrowStyle.AddRows));
      Assert.That(table.CellBorderStyle, Is.EqualTo(TableLayoutPanelCellBorderStyle.None));
      Assert.That(table.ColumnStyles, Is.Empty);
      Assert.That(table.RowStyles, Is.Empty);
    });
  }

  [Test]
  public void A_table_with_two_columns_fills_them_row_by_row() {
    var strip = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 3, out var buttons);

    ((TableLayoutSettings)strip.LayoutSettings!).ColumnCount = 2;

    Assert.Multiple(() => {
      Assert.That(buttons[0].Bounds.Location, Is.EqualTo(Point.Empty));
      Assert.That(buttons[1].Bounds.Location, Is.EqualTo(new Point(buttons[0].Bounds.Right, 0)));
      Assert.That(buttons[2].Bounds.Location, Is.EqualTo(new Point(0, buttons[0].Bounds.Bottom)));
    });
  }

  [Test]
  public void Absolute_column_styles_size_the_columns() {
    var strip = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 2, out var buttons);
    var table = (TableLayoutSettings)strip.LayoutSettings!;

    table.ColumnCount = 2;
    table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));

    Assert.That(buttons[1].Bounds.X, Is.EqualTo(60));
  }

  [Test]
  public void Percent_column_styles_share_the_room_left() {
    var strip = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 2, out var buttons);
    var table = (TableLayoutSettings)strip.LayoutSettings!;

    table.ColumnCount = 2;
    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

    Assert.That(buttons[1].Bounds.X, Is.EqualTo(100));
  }

  [Test]
  public void An_item_placed_in_a_cell_takes_it_and_the_others_fill_the_free_ones() {
    var strip = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 3, out var buttons);
    var table = (TableLayoutSettings)strip.LayoutSettings!;
    table.ColumnCount = 2;

    table.SetCellPosition(buttons[2], new(0, 0));

    Assert.Multiple(() => {
      Assert.That(table.GetCellPosition(buttons[2]), Is.EqualTo(new TableLayoutPanelCellPosition(0, 0)));
      Assert.That((table.GetColumn(buttons[0]), table.GetRow(buttons[0])), Is.EqualTo((-1, -1)), "a flowing item has no cell of its own");
      Assert.That(buttons[2].Bounds.Location, Is.EqualTo(Point.Empty));
      Assert.That(buttons[0].Bounds.Location, Is.EqualTo(new Point(buttons[2].Bounds.Right, 0)));
      Assert.That(buttons[1].Bounds.Location, Is.EqualTo(new Point(0, buttons[2].Bounds.Bottom)));
    });
  }

  [Test]
  public void An_item_pinned_to_one_axis_outside_the_grid_widens_it_instead_of_hanging() {
    var strip = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 3, out var buttons);
    var table = (TableLayoutSettings)strip.LayoutSettings!;
    table.ColumnCount = 2;

    table.SetColumn(buttons[1], 3);
    var byColumns = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 2, out var others);
    var grid = (TableLayoutSettings)byColumns.LayoutSettings!;
    grid.RowCount = 1;
    grid.GrowStyle = TableLayoutPanelGrowStyle.AddColumns;
    grid.SetRow(others[1], 2);

    Assert.Multiple(() => {
      Assert.That(buttons[1].Bounds.Y, Is.Zero);
      Assert.That(buttons[1].Bounds.X, Is.GreaterThan(buttons[0].Bounds.Right), "column 3, past an empty column");
      Assert.That(others[1].Bounds.Location, Is.EqualTo(new Point(0, others[0].Bounds.Bottom)), "row 2 of the first column, past an empty row");
    });
  }

  [Test]
  public void A_column_span_reaches_over_the_next_column() {
    var strip = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 3, out var buttons);
    var table = (TableLayoutSettings)strip.LayoutSettings!;
    table.ColumnCount = 2;

    table.SetColumnSpan(buttons[0], 2);

    Assert.Multiple(() => {
      Assert.That(table.GetColumnSpan(buttons[0]), Is.EqualTo(2));
      Assert.That(buttons[1].Bounds.Location, Is.EqualTo(new Point(0, buttons[0].Bounds.Bottom)));
      Assert.That(buttons[2].Bounds.Y, Is.EqualTo(buttons[0].Bounds.Bottom));
    });
    table.SetRowSpan(buttons[1], 0);
    Assert.That(table.GetRowSpan(buttons[1]), Is.EqualTo(1), "a span is at least one track, as on the panel");
    Assert.Multiple(() => {
    });
  }

  [Test]
  public void Assigning_another_strips_table_settings_copies_the_grid() {
    var source = new ToolStrip { LayoutStyle = ToolStripLayoutStyle.Table };
    var from = (TableLayoutSettings)source.LayoutSettings!;
    from.ColumnCount = 3;
    from.RowCount = 2;
    from.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
    var target = new ToolStrip { LayoutStyle = ToolStripLayoutStyle.Table };

    target.LayoutSettings = from;
    var copied = (TableLayoutSettings)target.LayoutSettings!;

    Assert.Multiple(() => {
      Assert.That((copied.ColumnCount, copied.RowCount), Is.EqualTo((3, 2)));
      Assert.That(copied.ColumnStyles.Single().Width, Is.EqualTo(40));
      Assert.That(copied.ColumnStyles.Single(), Is.Not.SameAs(from.ColumnStyles.Single()), "the styles are copies");
      Assert.That(() => target.LayoutSettings = null!, Throws.ArgumentNullException);
    });
  }

  [Test]
  public void Assigning_another_strips_flow_settings_copies_direction_and_wrapping() {
    var source = new ToolStrip { LayoutStyle = ToolStripLayoutStyle.Flow };
    var from = (FlowLayoutSettings)source.LayoutSettings!;
    from.FlowDirection = FlowDirection.BottomUp;
    from.WrapContents = false;
    var target = new ToolStrip { LayoutStyle = ToolStripLayoutStyle.Flow };

    target.LayoutSettings = from;
    var copied = (FlowLayoutSettings)target.LayoutSettings!;

    Assert.That((copied.FlowDirection, copied.WrapContents), Is.EqualTo((FlowDirection.BottomUp, false)));
  }

  [Test]
  public void A_settings_change_lays_the_strip_out_again() {
    var strip = CreateStrip(ToolStripLayoutStyle.Table, 200, 120, 2, out _);
    var completed = 0;
    strip.LayoutCompleted += (_, _) => ++completed;

    ((TableLayoutSettings)strip.LayoutSettings!).ColumnCount = 2;

    Assert.That(completed, Is.GreaterThanOrEqualTo(1));
  }
}
