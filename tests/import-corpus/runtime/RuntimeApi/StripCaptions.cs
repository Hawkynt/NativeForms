using System.Windows.Forms;

namespace RuntimeApi {
  // A strip renderer that ends long captions in an ellipsis and builds right-aligned caption arguments itself.
  public class CaptionRenderer : ToolStripProfessionalRenderer {
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
      e.TextFormat |= TextFormatFlags.EndEllipsis;
      if ((e.TextFormat & TextFormatFlags.Right) == 0)
        e.TextFormat &= ~TextFormatFlags.HorizontalCenter;
      base.OnRenderItemText(e);
    }

    public static ToolStripItemTextRenderEventArgs RightAligned(ToolStripItemTextRenderEventArgs e)
      => new ToolStripItemTextRenderEventArgs(e.Graphics, e.Item, e.Text, e.TextRectangle, e.TextColor, e.TextFont, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
  }
}
