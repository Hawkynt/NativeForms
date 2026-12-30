using System.Drawing;
using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #770: <see cref="Control.LayoutEngine"/> as Windows Forms' extension point, the layout settings views of the flow
/// and table panels, and the collection members of the table styles and the child collection.
/// </summary>
[TestFixture]
internal sealed class LayoutEngineTests {
  /// <summary>Stacks the children top to bottom, each its own height, and records what it was handed.</summary>
  private sealed class StackEngine : LayoutEngine {
    public readonly List<string> Calls = [];
    public bool AskParent;

    public override void InitLayout(object child, BoundsSpecified specified) => this.Calls.Add($"init {((Control)child).Name} {specified}");

    public override bool Layout(object container, LayoutEventArgs layoutEventArgs) {
      this.Calls.Add($"layout {layoutEventArgs.AffectedProperty}");
      var y = 0;
      foreach (Control child in ((Control)container).Controls) {
        child.Location = new(0, y);
        y += child.Height;
      }

      return this.AskParent;
    }
  }

  private sealed class StackPanel : Panel {
    public readonly StackEngine Engine = new();

    public override LayoutEngine LayoutEngine => this.Engine;
  }

  [Test]
  public void A_container_reports_its_built_in_engine() {
    Assert.Multiple(() => {
      Assert.That(new Panel().LayoutEngine, Is.Not.Null);
      Assert.That(new Panel().LayoutEngine, Is.SameAs(new FlowLayoutPanel().LayoutEngine), "one engine instance: the container's own pass");
    });
  }

  [Test]
  public void A_custom_engine_arranges_the_children_and_hears_each_join() {
    var panel = new StackPanel { Size = new(200, 300) };
    panel.Controls.Add(new Button { Name = "a", Size = new(50, 20), Dock = DockStyle.Fill });
    panel.Controls.Add(new Button { Name = "b", Size = new(50, 30) });

    panel.PerformLayout(panel, "Bounds");

    Assert.Multiple(() => {
      Assert.That(panel.Controls[0].Bounds, Is.EqualTo(new Rectangle(0, 0, 50, 20)), "the engine, not the dock");
      Assert.That(panel.Controls[1].Location, Is.EqualTo(new Point(0, 20)));
      Assert.That(panel.Engine.Calls, Does.Contain("init a All").And.Contain("init b All").And.Contain("layout Bounds"));
    });
  }

  [Test]
  public void A_custom_engine_that_asks_for_it_lays_the_parent_out_again() {
    var parent = new Panel { Size = new(400, 400) };
    var panel = new StackPanel { Size = new(200, 300) };
    parent.Controls.Add(panel);
    var parentLayouts = 0;
    parent.Layout += (_, _) => ++parentLayouts;
    panel.Engine.AskParent = true;

    panel.PerformLayout();

    Assert.That(parentLayouts, Is.EqualTo(1));
  }

  [Test]
  public void The_table_settings_are_a_view_of_the_table() {
    var table = new TableLayoutPanel();
    var cell = new Button();
    table.Controls.Add(cell);
    var settings = table.LayoutSettings;

    settings.ColumnCount = 3;
    settings.RowCount = 2;
    settings.GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
    settings.SetColumn(cell, 2);
    settings.SetRowSpan(cell, 2);

    Assert.Multiple(() => {
      Assert.That((table.ColumnCount, table.RowCount, table.GrowStyle), Is.EqualTo((3, 2, TableLayoutPanelGrowStyle.FixedSize)));
      Assert.That(table.GetColumn(cell), Is.EqualTo(2));
      Assert.That(settings.GetRowSpan(cell), Is.EqualTo(2));
      Assert.That(settings.ColumnStyles, Is.SameAs(table.ColumnStyles));
      Assert.That(settings.LayoutEngine, Is.SameAs(table.LayoutEngine));
      Assert.Throws<ArgumentException>(() => settings.GetColumn("no control"));
    });
  }

  [Test]
  public void Assigning_another_tables_settings_copies_its_grid() {
    var source = new TableLayoutPanel { ColumnCount = 2, RowCount = 3, GrowStyle = TableLayoutPanelGrowStyle.AddColumns, CellBorderStyle = TableLayoutPanelCellBorderStyle.Single };
    source.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
    source.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
    var target = new TableLayoutPanel();
    target.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

    target.LayoutSettings = source.LayoutSettings;
    target.LayoutSettings = target.LayoutSettings;

    Assert.Multiple(() => {
      Assert.That((target.ColumnCount, target.RowCount, target.GrowStyle, target.CellBorderStyle),
        Is.EqualTo((2, 3, TableLayoutPanelGrowStyle.AddColumns, TableLayoutPanelCellBorderStyle.Single)));
      Assert.That(target.ColumnStyles.Select(c => (c.SizeType, c.Width)), Is.EqualTo(new[] { (SizeType.Percent, 40f) }));
      Assert.That(target.RowStyles.Select(r => (r.SizeType, r.Height)), Is.EqualTo(new[] { (SizeType.Absolute, 20f) }));
      Assert.That(target.ColumnStyles[0], Is.Not.SameAs(source.ColumnStyles[0]), "the styles are copies");
      Assert.Throws<ArgumentNullException>(() => target.LayoutSettings = null!);
    });
  }

  [Test]
  public void The_flow_settings_are_a_view_of_the_panel() {
    var flow = new FlowLayoutPanel();
    var child = new Button();
    flow.Controls.Add(child);
    var settings = flow.LayoutSettings;

    settings.FlowDirection = FlowDirection.TopDown;
    settings.WrapContents = false;
    settings.SetFlowBreak(child, true);

    Assert.Multiple(() => {
      Assert.That((flow.FlowDirection, flow.WrapContents), Is.EqualTo((FlowDirection.TopDown, false)));
      Assert.That(flow.GetFlowBreak(child), Is.True);
      Assert.That(settings.GetFlowBreak(child), Is.True);
    });
  }

  [Test]
  public void The_style_collections_insert_find_replace_and_remove() {
    var table = new TableLayoutPanel { ColumnCount = 3 };
    var first = new ColumnStyle(SizeType.Absolute, 10);
    var second = new ColumnStyle(SizeType.Percent, 50);
    var inserted = new ColumnStyle(SizeType.AutoSize);
    table.ColumnStyles.Add(first);
    table.ColumnStyles.Add(second);

    table.ColumnStyles.Insert(1, inserted);
    Assert.Multiple(() => {
      Assert.That(table.ColumnStyles.IndexOf(inserted), Is.EqualTo(1));
      Assert.That(table.ColumnStyles.Contains(second), Is.True);
    });

    var replacement = new ColumnStyle(SizeType.Absolute, 99);
    table.ColumnStyles[0] = replacement;
    table.ColumnStyles.Remove(inserted);

    Assert.Multiple(() => {
      Assert.That(table.ColumnStyles, Is.EqualTo(new[] { replacement, second }));
      Assert.That(table.ColumnStyles.Contains(first), Is.False);
    });
  }

  [Test]
  public void The_child_collection_is_writable_and_copies_into_an_array() {
    var panel = new Panel();
    var a = new Button();
    var b = new Label();
    panel.Controls.Add(a);
    panel.Controls.Add(b);
    var copy = new object[3];

    panel.Controls.CopyTo(copy, 1);

    Assert.Multiple(() => {
      Assert.That(panel.Controls.IsReadOnly, Is.False);
      Assert.That(copy, Is.EqualTo(new object?[] { null, a, b }));
    });
  }
}
