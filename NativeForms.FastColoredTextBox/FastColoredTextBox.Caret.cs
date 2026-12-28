namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  private readonly Timer caretTimer = new Timer();
  private readonly Timer recordingTimer = new Timer { Interval = 200 };
  private Rectangle prevCaretRect;
  private bool caretBlinkedOut;

  /// <summary>Whether the caret is in the hidden half of its blink; tests read it.</summary>
  internal bool CaretBlinkedOut => caretBlinkedOut;

  private void caretTimer_Tick(object sender, EventArgs e) => BlinkCaret();

  /// <summary>Shows or hides the caret and repaints only its place.</summary>
  internal void BlinkCaret() {
    if (!CaretBlinking || !Focused || prevCaretRect.IsEmpty) {
      caretTimer.Stop();
      caretBlinkedOut = false;
      return;
    }

    caretBlinkedOut = !caretBlinkedOut;
    base.Invalidate(CaretRectangle(prevCaretRect));
  }

  private Rectangle CaretRectangle(Rectangle caret) =>
      new Rectangle(caret.X - HorizontalScroll.Value - 1, caret.Y - VerticalScroll.Value - 1, caret.Width + 2, caret.Height + 2);

  private void DrawCaret(Graphics gr) {
    Point car = PlaceToPoint(Selection.Start);
    var caretHeight = CharHeight - lineInterval;
    car.Offset(0, lineInterval / 2);

    if ((!Focused && !IsDragDrop && !ShowCaretWhenInactive) || car.X < LeftIndent || !CaretVisible) {
      prevCaretRect = Rectangle.Empty;
      return;
    }

    int carWidth = (IsReplaceMode || WideCaret) ? CharWidth : 1;
    var caretRect = new Rectangle(HorizontalScroll.Value + car.X, VerticalScroll.Value + car.Y, carWidth, caretHeight + 1);
    //a caret that moved starts its blink anew
    if (prevCaretRect != caretRect) {
      prevCaretRect = caretRect;
      caretBlinkedOut = false;
      caretTimer.Stop();
    }

    if (CaretBlinking && Focused && !caretTimer.Enabled) {
      var interval = SystemInformation.CaretBlinkTime;
      if (interval > 0) {
        caretTimer.Interval = interval;
        caretTimer.Start();
      }
    }

    if (caretBlinkedOut && CaretBlinking && Focused)
      return;

    if (carWidth > 1)
      gr.FillRectangle(paint.Brush(WideCaret ? CaretColor : Color.FromArgb(128, CaretColor)), car.X, car.Y, carWidth, caretHeight + 1);
    else
      gr.DrawLine(paint.Pen(CaretColor), car.X, car.Y, car.X, car.Y + caretHeight);
  }

  private void recordingTimer_Tick(object sender, EventArgs e) {
    recordingTimer.Stop();
    base.Invalidate(RecordingHintRect);
  }
}
