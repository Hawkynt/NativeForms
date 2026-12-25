using System;
using System.Windows.Forms;

namespace RuntimeApi {
  // An application-wide key hook: swallows F12 and counts every left click, before any control sees them.
  public sealed class KeyFilter : IMessageFilter {
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_LBUTTONDOWN = 0x0201;

    public int Clicks { get; private set; }

    public static KeyFilter Install() {
      var filter = new KeyFilter();
      Application.AddMessageFilter(filter);
      return filter;
    }

    public void Uninstall() {
      Application.RemoveMessageFilter(this);
    }

    public bool PreFilterMessage(ref Message m) {
      if (m.Msg == WM_LBUTTONDOWN)
        ++Clicks;
      return m.Msg == WM_KEYDOWN && (Keys)(int)m.WParam == Keys.F12;
    }
  }
}
