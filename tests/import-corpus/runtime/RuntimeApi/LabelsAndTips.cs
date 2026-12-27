using System;
using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A caption that reports its one-line width, where its picture lands and whether the parent shows through.
  public class BadgeLabel : Label {
    public int OneLineWidth {
      get { return PreferredWidth; }
    }

    public bool ShowsParent {
      get { return RenderTransparent; }
    }

    public Rectangle BadgeBounds() {
      return Image == null ? Rectangle.Empty : CalcImageRenderBounds(Image, ClientRectangle, ContentAlignment.TopRight);
    }
  }

  // A link label that shows the arrow over its first link and tells which link a point is on.
  public class HelpLinks : LinkLabel {
    public LinkCollection Copy() {
      return new LinkCollection(this);
    }

    protected override void OnMouseMove(MouseEventArgs e) {
      base.OnMouseMove(e);
      var link = PointInLink(e.X, e.Y);
      if (link != null && Links.IndexOf(link) == 0)
        OverrideCursor = Cursors.Arrow;
    }
  }

  // A tool window that stays open while its owner closes only when asked, and a tip that knows its shape.
  public class ToolWindow : Form {
    private readonly ToolTip _tip = new ToolTip { OwnerDraw = true };

    public bool KeepWithOwner { get; set; }

    public ToolWindow() {
      _tip.Popup += Tip_Popup;
      _tip.Draw += Tip_Draw;
    }

    private void Tip_Popup(object sender, PopupEventArgs e) {
      if (e.IsBalloon && e.AssociatedWindow == null)
        e.Cancel = true;
    }

    private void Tip_Draw(object sender, DrawToolTipEventArgs e) {
      e.DrawBackground();
      e.DrawBorder();
      if (e.Font.Size > 0)
        e.DrawText(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
      if (e.CloseReason == CloseReason.FormOwnerClosing && KeepWithOwner)
        e.Cancel = true;
      else if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing)
        e.Cancel = false;
      base.OnFormClosing(e);
    }
  }
}
