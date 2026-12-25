using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // Sizes itself to its caption outside any paint, and marks a click with a cross drawn straight on the control.
  public sealed class RubberBand : Panel {
    public string Caption { get; set; } = "Drag to select";

    public void FitCaption() {
      using (var g = CreateGraphics()) {
        var size = g.MeasureString(Caption, Font);
        Width = (int)size.Width + 8;
      }
    }

    protected override void OnMouseDown(MouseEventArgs e) {
      base.OnMouseDown(e);
      using (Graphics g = this.CreateGraphics()) {
        g.DrawLine(Pens.Red, e.X - 3, e.Y - 3, e.X + 3, e.Y + 3);
        g.DrawLine(Pens.Red, e.X - 3, e.Y + 3, e.X + 3, e.Y - 3);
      }
    }
  }
}
