namespace FastColoredTextBoxNS;

public partial class Ruler : UserControl {
  public EventHandler TargetChanged;

  public Color BackColor2 { get; set; }

  public Color TickColor { get; set; }

  public Color CaretTickColor { get; set; }

  FastColoredTextBox target;

  /// <summary>Target FastColoredTextBox</summary>
  public FastColoredTextBox Target {
    get => target;
    set {
      if (target != null)
        UnSubscribe(target);
      target = value;
      Subscribe(target);
      OnTargetChanged();
    }
  }

  public Ruler() {
    InitializeComponent();

    MinimumSize = new Size(0, 24);
    MaximumSize = new Size(int.MaxValue / 2, 24);

    BackColor2 = SystemColors.ControlLight;
    TickColor = Color.DarkGray;
    CaretTickColor = Color.Black;
  }

  protected virtual void OnTargetChanged() {
    if (TargetChanged != null)
      TargetChanged(this, EventArgs.Empty);
  }

  protected virtual void UnSubscribe(FastColoredTextBox target) {
    target.Scroll -= target_Scroll;
    target.SelectionChanged -= target_SelectionChanged;
    target.VisibleRangeChanged -= target_VisibleRangeChanged;
  }

  protected virtual void Subscribe(FastColoredTextBox target) {
    target.Scroll += target_Scroll;
    target.SelectionChanged += target_SelectionChanged;
    target.VisibleRangeChanged += target_VisibleRangeChanged;
  }

  void target_VisibleRangeChanged(object sender, EventArgs e) {
    Invalidate();
  }

  void target_SelectionChanged(object sender, EventArgs e) {
    Invalidate();
  }

  protected virtual void target_Scroll(object sender, ScrollEventArgs e) {
    Invalidate();
  }

  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    Invalidate();
  }

  private static readonly StringFormat numberFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
  private readonly PaintResources paint = new PaintResources();

  protected override void OnPaint(PaintEventArgs e) {
    if (target == null)
      return;

    var gr = paint.Canvas(e.Graphics);
    Point car = PointToClient(target.PointToScreen(target.PlaceToPoint(target.Selection.Start)));
    int numberHeight = e.Graphics.MeasureText("W", Font).Height;
    var client = new Rectangle(0, 0, Width, Height);
    gr.FillRectangle(paint.Gradient(client, BackColor, BackColor2, 270), client);

    float columnWidth = target.CharWidth;
    var zeroPoint = target.PositionToPoint(0);
    zeroPoint = PointToClient(target.PointToScreen(zeroPoint));

    var tickPen = paint.Pen(TickColor);
    var textBrush = paint.Brush(ForeColor);
    int column = 0;
    for (float x = zeroPoint.X; x < Right; x += columnWidth, ++column) {
      if (column % 10 == 0)
        gr.DrawString(paint.Number(column), Font, textBrush, x, 0f, numberFormat);

      gr.DrawLine(tickPen, (int)x, numberHeight + (column % 5 == 0 ? 1 : 3), (int)x, Height - 4);
    }

    gr.DrawLine(tickPen, car.X - 3, Height - 3, car.X + 3, Height - 3);

    var caretPen = paint.Pen(CaretTickColor);
    gr.DrawLine(caretPen, car.X - 2, numberHeight + 3, car.X - 2, Height - 4);
    gr.DrawLine(caretPen, car.X, numberHeight + 1, car.X, Height - 4);
    gr.DrawLine(caretPen, car.X + 2, numberHeight + 3, car.X + 2, Height - 4);
  }
}
