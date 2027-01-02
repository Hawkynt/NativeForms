using System;
using System.Windows.Forms;

namespace RuntimeApi {
  // A pad that takes F5 and the middle button in its window procedure, before its own key and mouse handling.
  public class HotkeyPad : Control {
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_MBUTTONDOWN = 0x0207;

    public event EventHandler Refreshed;

    protected override void WndProc(ref Message m) {
      switch (m.Msg) {
        case WM_KEYDOWN when (Keys)(int)m.WParam == Keys.F5:
          Refreshed?.Invoke(this, EventArgs.Empty);
          return;
        case WM_MBUTTONDOWN:
          Refreshed?.Invoke(this, EventArgs.Empty);
          return;
      }
      base.WndProc(ref m);
    }
  }
}
