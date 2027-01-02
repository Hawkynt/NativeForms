using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A strip that draws a sunken line along its top and bottom only, and a raised tile with a filled face.
  public class RuledStrip : Panel {
    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Sunken, Border3DSide.Top | Border3DSide.Bottom);
      ControlPaint.DrawBorder3D(e.Graphics, 4, 4, 16, 16, Border3DStyle.Raised, Border3DSide.All);
    }
  }
}
