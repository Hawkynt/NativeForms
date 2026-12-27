using System;
using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A dark button that never shows the default emphasis and keeps its flat colours in one place.
  public class DarkButton : Button {
    public DarkButton() {
      FlatStyle = FlatStyle.Flat;
      FlatButtonAppearance look = FlatAppearance;
      look.BorderColor = Color.FromArgb(51, 51, 51);
      look.BorderSize = 1;
      look.MouseOverBackColor = Color.FromArgb(62, 62, 66);
      look.MouseDownBackColor = Color.FromArgb(0, 122, 204);
      look.CheckedBackColor = look.MouseDownBackColor;
    }

    public override void NotifyDefault(bool value) {
      base.NotifyDefault(false);
    }

    public bool ShowsDefault => IsDefault;

    public void Rest() => ResetFlagsandPaint();
  }

  // A painted tile that works as a dialog's OK button.
  public class OkTile : Control, IButtonControl {
    private bool _default;

    public DialogResult DialogResult { get; set; } = DialogResult.OK;

    public void NotifyDefault(bool value) {
      _default = value;
      Invalidate();
    }

    public void PerformClick() => OnClick(EventArgs.Empty);

    protected override void OnPaint(PaintEventArgs e) {
      if (_default)
        e.Graphics.DrawRectangle(SystemPens.Highlight, 0, 0, Width - 1, Height - 1);
    }

    public static void Use(Form form, OkTile tile, IButtonControl cancel) {
      form.AcceptButton = tile;
      form.CancelButton = cancel;
      cancel.PerformClick();
    }
  }
}
