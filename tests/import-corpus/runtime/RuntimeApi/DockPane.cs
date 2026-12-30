using System;
using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A docking-style pane: it releases its own state in Dispose(bool) and reads IsDisposed and Disposing.
  public class DockPane : Control {
    private readonly Timer _flash = new Timer { Interval = 500 };
    private Control _content;

    public DockPane() {
      _flash.Tick += (s, e) => Invalidate();
    }

    public Control Content {
      get { return _content; }
      set {
        if (_content != null)
          _content.Disposed -= Content_Disposed;
        _content = value;
        if (_content != null)
          _content.Disposed += Content_Disposed;
      }
    }

    private void Content_Disposed(object sender, EventArgs e) {
      if (!IsDisposed && !Disposing)
        _content = null;
    }

    protected override void OnPaint(PaintEventArgs e) {
      if (!IsDisposed)
        e.Graphics.FillRectangle(SystemBrushes.Control, 0, 0, Width, Height);
    }

    protected override void Dispose(bool disposing) {
      if (!IsDisposed && disposing) {
        _flash.Dispose();
        Content = null;
      }
      base.Dispose(disposing);
    }
  }
}
