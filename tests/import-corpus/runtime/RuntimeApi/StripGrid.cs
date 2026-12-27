using System.Windows.Forms;

namespace RuntimeApi {
  // A tool strip laid out as a two-column grid with a wide first item, and one that flows top down.
  public class GridStrip : ToolStrip {
    public GridStrip() {
      LayoutStyle = ToolStripLayoutStyle.Table;
      var grid = (TableLayoutSettings)LayoutSettings;
      grid.ColumnCount = 2;
      grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      var title = new ToolStripLabel("Title");
      Items.Add(title);
      grid.SetColumnSpan(title, 2);
      Items.Add(new ToolStripButton("Left"));
      Items.Add(new ToolStripButton("Right"));
    }

    protected override LayoutSettings CreateLayoutSettings(ToolStripLayoutStyle layoutStyle) => base.CreateLayoutSettings(layoutStyle);

    public static void Column(ToolStrip strip, ToolStripItem breakAfter) {
      strip.LayoutStyle = ToolStripLayoutStyle.Flow;
      var flow = strip.LayoutSettings as FlowLayoutSettings;
      if (flow == null)
        return;
      flow.FlowDirection = FlowDirection.TopDown;
      flow.WrapContents = false;
      flow.SetFlowBreak(breakAfter, true);
    }
  }
}
