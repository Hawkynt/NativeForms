using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A panel that paints a status icon from an image list: alone, and over a frame it draws itself.
  public class StatusPanel : Panel {
    private readonly ImageList _icons = new ImageList();

    public int Status { get; set; }

    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      _icons.Draw(e.Graphics, new Point(2, 2), Status);
      _icons.Draw(e.Graphics, 20, 2, Status);
    }

    public void PaintFramed(PaintEventArgs e) {
      e.Graphics.DrawRectangle(Pens.Gray, 0, 0, 20, 20);
      _icons.Draw(e.Graphics, 2, 2, 16, 16, Status);
    }
  }
}
