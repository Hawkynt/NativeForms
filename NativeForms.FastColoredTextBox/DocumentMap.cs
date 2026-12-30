namespace FastColoredTextBoxNS;

/// <summary>
/// Shows document map of FCTB
/// </summary>
public class DocumentMap : OwnerDrawnControl {
  public EventHandler TargetChanged;

  FastColoredTextBox target;
  private float scale = 0.3f;
  private bool needRepaint = true;
  private Place startPlace = Place.Empty;
  private bool scrollbarVisible = true;

  /// <summary>Target FastColoredTextBox</summary>
  public FastColoredTextBox Target {
    get => target;
    set {
      if (target != null)
        UnSubscribe(target);

      target = value;
      if (value != null) {
        Subscribe(target);
      }
      OnTargetChanged();
    }
  }

  /// <summary>
  /// Scale
  /// </summary>
  [DesignerDefault(0.3f)]
  public new float Scale {
    get => scale;
    set {
      scale = value;
      NeedRepaint();
    }
  }

  /// <summary>
  /// Scrollbar visibility
  /// </summary>
  [DesignerDefault(true)]
  public bool ScrollbarVisible {
    get => scrollbarVisible;
    set {
      scrollbarVisible = value;
      NeedRepaint();
    }
  }

  public DocumentMap() {
    ForeColor = Color.Maroon;

    Application.Idle += Application_Idle;
  }

  void Application_Idle(object sender, EventArgs e) {
    if (needRepaint)
      Invalidate();
  }

  protected virtual void OnTargetChanged() {
    NeedRepaint();

    if (TargetChanged != null)
      TargetChanged(this, EventArgs.Empty);
  }

  protected virtual void UnSubscribe(FastColoredTextBox target) {
    target.Scroll -= Target_Scroll;
    target.SelectionChangedDelayed -= Target_SelectionChanged;
    target.VisibleRangeChanged -= Target_VisibleRangeChanged;
  }

  protected virtual void Subscribe(FastColoredTextBox target) {
    target.Scroll += Target_Scroll;
    target.SelectionChangedDelayed += Target_SelectionChanged;
    target.VisibleRangeChanged += Target_VisibleRangeChanged;
  }

  protected virtual void Target_VisibleRangeChanged(object sender, EventArgs e) {
    NeedRepaint();
  }

  protected virtual void Target_SelectionChanged(object sender, EventArgs e) {
    NeedRepaint();
  }

  protected virtual void Target_Scroll(object sender, ScrollEventArgs e) {
    NeedRepaint();
  }

  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    NeedRepaint();
  }

  public void NeedRepaint() {
    needRepaint = true;
  }

  private readonly PaintResources paint = new PaintResources();

  protected override void OnPaint(PaintEventArgs e) {
    if (target == null)
      return;

    var gr = paint.Canvas(e.Graphics);

    var zoom = this.Scale * 100 / target.Zoom;

    if (zoom <= float.Epsilon)
      return;

    //calc startPlace
    var (rStart, rEnd) = target.VisiblePlaces;
    if (startPlace.iLine > rStart.iLine)
      startPlace.iLine = rStart.iLine;
    else {
      var endP = target.PlaceToPoint(rEnd);
      endP.Offset(0, -(int)(ClientSize.Height / zoom) + target.CharHeight);
      var pp = target.PointToPlace(endP);
      if (pp.iLine > startPlace.iLine)
        startPlace.iLine = pp.iLine;
    }
    startPlace.iChar = 0;
    //calc scroll pos
    var linesCount = target.LinesCount;
    var sp1 = (float)rStart.iLine / linesCount;
    var sp2 = (float)rEnd.iLine / linesCount;

    //scale graphics
    gr.ScaleTransform(zoom, zoom);
    //draw text
    var size = new SizeF(ClientSize.Width / zoom, ClientSize.Height / zoom);
    target.DrawText(gr, startPlace, size.ToSize());

    //draw visible rect
    var p0 = target.PlaceToPoint(startPlace);
    var p1 = target.PlaceToPoint(rStart);
    var p2 = target.PlaceToPoint(rEnd);
    var y1 = p1.Y - p0.Y;
    var y2 = p2.Y + target.CharHeight - p0.Y;

    gr.SmoothingMode = SmoothingMode.HighQuality;

    var frame = Color.FromArgb(50, ForeColor);
    var visible = new Rectangle(0, y1, (int)((ClientSize.Width - 1) / zoom), y2 - y1);
    gr.FillRectangle(paint.Brush(frame), visible);
    gr.DrawRectangle(paint.Pen(frame, 1 / zoom), visible);

    //draw scrollbar
    if (scrollbarVisible) {
      gr.ResetTransform();
      gr.SmoothingMode = SmoothingMode.None;

      gr.FillRectangle(paint.Brush(Color.FromArgb(200, ForeColor)), ClientSize.Width - 3, ClientSize.Height * sp1, 2, ClientSize.Height * (sp2 - sp1));
    }

    needRepaint = false;
  }

  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button == MouseButtons.Left)
      Scroll(e.Location);
    base.OnMouseDown(e);
  }

  protected override void OnMouseMove(MouseEventArgs e) {
    if (e.Button == MouseButtons.Left)
      Scroll(e.Location);
    base.OnMouseMove(e);
  }

  private void Scroll(Point point) {
    if (target == null)
      return;

    var zoom = this.Scale * 100 / target.Zoom;

    if (zoom <= float.Epsilon)
      return;

    var p0 = target.PlaceToPoint(startPlace);
    p0 = new Point(0, p0.Y + (int)(point.Y / zoom));
    var pp = target.PointToPlace(p0);
    target.DoRangeVisible(new Range(target, pp, pp), true);
    BeginInvoke((Action)OnScroll);
  }

  private void OnScroll() {
    Refresh();
    target.Refresh();
  }

  protected override void Dispose(bool disposing) {
    if (disposing) {
      Application.Idle -= Application_Idle;
      if (target != null)
        UnSubscribe(target);
    }
    base.Dispose(disposing);
  }
}
