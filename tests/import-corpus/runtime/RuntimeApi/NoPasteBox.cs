using System;
using System.Windows.Forms;

namespace RuntimeApi {
  // A text box that refuses pasting in its window procedure: the paste message on Windows, Ctrl+V's character anywhere.
  public class NoPasteBox : TextBox {
    private const int WM_CHAR = 0x0102;
    private const int WM_PASTE = 0x0302;

    public int Refused { get; private set; }

    protected override void WndProc(ref Message m) {
      if (m.Msg == WM_PASTE || m.Msg == WM_CHAR && (int)m.WParam == 0x16) {
        ++Refused;
        return;
      }

      base.WndProc(ref m);
    }
  }

  // A borderless panel window dragged by its body: the hit test the platform answers, turned from client into caption.
  public class DragAnywhereForm : Form {
    private const int WM_NCHITTEST = 0x0084;
    private const int HTCLIENT = 1;
    private const int HTCAPTION = 2;

    protected override void WndProc(ref Message m) {
      if (m.Msg == WM_NCHITTEST) {
        DefWndProc(ref m);
        if ((int)m.Result == HTCLIENT)
          m.Result = (IntPtr)HTCAPTION;
        return;
      }

      base.WndProc(ref m);
    }
  }
}
