namespace FastColoredTextBoxNS;

[DesignerBrowsable(false)]
public class UnfocusablePanel : UserControl {
  public Color BackColor2 { get; set; }
  public Color BorderColor { get; set; }
  public new string Text { get; set; }
  public StringAlignment TextAlignment { get; set; }

  /// <summary>The panel never takes the focus from the editor it lies on; a control on it can.</summary>
  protected override bool Focusable => false;

  private readonly PaintResources paint = new PaintResources();
  private readonly StringFormat textFormat = new StringFormat { LineAlignment = StringAlignment.Center };

  protected override void OnPaint(PaintEventArgs e) {
    var gr = paint.Canvas(e.Graphics);
    gr.FillRectangle(paint.Gradient(ClientRectangle, BackColor2, BackColor, 90), 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    gr.DrawRectangle(paint.Pen(BorderColor), 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);

    if (!string.IsNullOrEmpty(Text)) {
      textFormat.Alignment = TextAlignment;
      gr.DrawString(Text, Font, paint.Brush(ForeColor), new RectangleF(1, 1, ClientSize.Width - 2, ClientSize.Height - 2), textFormat);
    }
  }
}
