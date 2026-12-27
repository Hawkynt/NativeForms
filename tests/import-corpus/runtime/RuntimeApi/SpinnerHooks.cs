using System;
using System.Windows.Forms;

namespace RuntimeApi {
  // A spinner that takes digits only, commits on leaving and selects its text when it changes.
  public class DigitSpinner : NumericUpDown {
    protected override void OnTextBoxKeyPress(object source, KeyPressEventArgs e) {
      if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) {
        e.Handled = true;
        return;
      }
      base.OnTextBoxKeyPress(source, e);
    }

    protected override void OnTextBoxLostFocus(object source, EventArgs e) {
      base.OnTextBoxLostFocus(source, e);
      if (UserEdit)
        ParseEditText();
    }

    protected override void OnChanged(object source, EventArgs e) {
      base.OnChanged(source, e);
      if (!ChangingText)
        Select(0, Text.Length);
    }

    public static void Load(DigitSpinner spinner, TrackBar zoom, ProgressBar progress) {
      spinner.BeginInit();
      spinner.Value = 250;
      spinner.Maximum = 500;
      spinner.EndInit();
      zoom.BeginInit();
      zoom.SetRange(10, 400);
      zoom.EndInit();
      progress.Increment(5);
    }
  }

  // A canvas that keeps the wheel to itself, so the panel around it does not scroll.
  public class WheelCanvas : Control {
    public int Zoom { get; private set; } = 100;

    protected override void OnMouseWheel(MouseEventArgs e) {
      Zoom += e.Delta / 12;
      if (e is HandledMouseEventArgs handled)
        handled.Handled = true;
      base.OnMouseWheel(e);
    }

    public static HandledMouseEventArgs Scroll(int delta) => new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, delta, false);
  }
}
