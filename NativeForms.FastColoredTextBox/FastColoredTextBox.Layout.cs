namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>Set while the grid of chars is an estimate, because nothing could measure the font yet.</summary>
  private bool charSizeEstimated;

  private static bool CanMeasure {
    get {
      foreach (var backend in Hawkynt.NativeForms.Backends.BackendRegistry.Registered)
        if (backend.IsSupported)
          return true;
      return false;
    }
  }

  private void SetFont(Font newFont) {
    charSizeEstimated = !CanMeasure;
    BaseFont = newFont;
    //check monospace font
    SizeF sizeM = GetCharSize(BaseFont, 'M');
    SizeF sizeDot = GetCharSize(BaseFont, '.');
    if (sizeM != sizeDot)
      BaseFont = new Font("Courier New", BaseFont.SizeInPoints, FontStyle.Regular);
    //clac size
    SizeF size = GetCharSize(BaseFont, 'M');
    CharWidth = (int)Math.Round(size.Width * 1f /*0.85*/) - 1 /*0*/;
    CharHeight = lineInterval + (int)Math.Round(size.Height * 1f /*0.9*/) - 1 /*0*/;
    //
    //if (wordWrap)
    //    RecalcWordWrap(0, Lines.Count - 1);
    NeedRecalc(false, wordWrap);
    //
    Invalidate();
  }

  /// <summary>
  /// Occurs when VisibleRange is changed
  /// </summary>
  public virtual void OnVisibleRangeChanged() {
    needRecalcFoldingLines = true;

    needRiseVisibleRangeChangedDelayed = true;
    ResetTimer(timer);
    if (VisibleRangeChanged != null)
      VisibleRangeChanged(this, new EventArgs());
  }

  protected virtual void OnCharSizeChanged() {
    VerticalScroll.SmallChange = charHeight;
    VerticalScroll.LargeChange = 10 * charHeight;
    HorizontalScroll.SmallChange = CharWidth;
  }

  private void ts_RecalcWordWrap(object sender, TextSource.TextChangedEventArgs e) {
    RecalcWordWrap(e.iFromLine, e.iToLine);
  }

  private void ts_RecalcNeeded(object sender, TextSource.TextChangedEventArgs e) {
    if (e.iFromLine == e.iToLine && !WordWrap && lines.Count > minLinesForAccuracy)
      RecalcScrollByOneLine(e.iFromLine);
    else {
      NeedRecalc(false, WordWrap);
      //needRecalc = true;
    }
  }

  /// <summary>
  /// Call this method if the recalc of the position of lines is needed.
  /// </summary>
  public void NeedRecalc() {
    NeedRecalc(false);
  }

  /// <summary>
  /// Call this method if the recalc of the position of lines is needed.
  /// </summary>
  public void NeedRecalc(bool forced) {
    NeedRecalc(forced, false);
  }

  /// <summary>
  /// Call this method if the recalc of the position of lines is needed.
  /// </summary>
  public void NeedRecalc(bool forced, bool wordWrapRecalc) {
    needRecalc = true;

    if (wordWrapRecalc) {
      needRecalcWordWrapInterval = new Point(0, LinesCount - 1);
      needRecalcWordWrap = true;
    }

    if (forced)
      Recalc();
  }

  public virtual void OnVisibleRangeChangedDelayed() {
    if (VisibleRangeChangedDelayed != null)
      VisibleRangeChangedDelayed(this, new EventArgs());
  }

  public static SizeF GetCharSize(Font font, char c) {
    //without a platform to measure on, a typical monospaced font's proportions; the control measures again once it is shown
    if (!CanMeasure) {
      var pixels = font.SizeInPoints * 96 / 72;
      return new SizeF((float)Math.Ceiling(pixels * 0.6f) + 1, (float)Math.Ceiling(pixels * 1.2f));
    }

    Size sz2 = TextRenderer.MeasureText("<" + c.ToString() + ">", font);
    Size sz3 = TextRenderer.MeasureText("<>", font);

    return new SizeF(sz2.Width - sz3.Width + 1, /*sz2.Height*/font.Height);
  }

  public void OnScroll(ScrollEventArgs se, bool alignByLines) {
    HideHints();

    if (se.ScrollOrientation == ScrollOrientation.VerticalScroll) {
      //align by line height
      int newValue = se.NewValue;
      if (alignByLines)
        newValue = (int)(Math.Ceiling(1d * newValue / CharHeight) * CharHeight);
      //
      VerticalScroll.Value = Math.Max(VerticalScroll.Minimum, Math.Min(VerticalScroll.Maximum, newValue));
    }
    if (se.ScrollOrientation == ScrollOrientation.HorizontalScroll)
      HorizontalScroll.Value = Math.Max(HorizontalScroll.Minimum, Math.Min(HorizontalScroll.Maximum, se.NewValue));

    UpdateScrollbars();

    RestoreHints();

    Invalidate();
    //
    base.OnScroll(se);
    OnVisibleRangeChanged();
  }

  protected override void OnScroll(ScrollEventArgs se) {
    OnScroll(se, true);
  }

  private void Recalc() {
    if (!needRecalc)
      return;


    needRecalc = false;
    //calc min left indent
    LeftIndent = LeftPadding;
    long maxLineNumber = LinesCount + lineNumberStartValue - 1;
    int charsForLineNumber = 2 + (maxLineNumber > 0 ? (int)Math.Log10(maxLineNumber) : 0);

    // If there are reserved character for line numbers: correct this
    if (this.ReservedCountOfLineNumberChars + 1 > charsForLineNumber)
      charsForLineNumber = this.ReservedCountOfLineNumberChars + 1;

    if (Created) {
      if (ShowLineNumbers)
        LeftIndent += charsForLineNumber * CharWidth + minLeftIndent + 1;

      //calc wordwrapping
      if (needRecalcWordWrap) {
        RecalcWordWrap(needRecalcWordWrapInterval.X, needRecalcWordWrapInterval.Y);
        needRecalcWordWrap = false;
      }
    } else
      needRecalc = true;

    //calc max line length and count of wordWrapLines
    TextHeight = 0;

    maxLineLength = RecalcMaxLineLength();

    //adjust AutoScrollMinSize
    int minWidth;
    CalcMinAutosizeWidth(out minWidth, ref maxLineLength);

    AutoScrollMinSize = new Size(minWidth, TextHeight + Paddings.Top + Paddings.Bottom);
    UpdateScrollbars();
  }

  private void CalcMinAutosizeWidth(out int minWidth, ref int maxLineLength) {
    //adjust AutoScrollMinSize
    minWidth = LeftIndent + (maxLineLength) * CharWidth + 2 + Paddings.Left + Paddings.Right;
    if (wordWrap)
      switch (WordWrapMode) {
        case WordWrapMode.WordWrapControlWidth:
        case WordWrapMode.CharWrapControlWidth:
          maxLineLength = Math.Min(maxLineLength,
                                   (ClientSize.Width - LeftIndent - Paddings.Left - Paddings.Right) /
                                   CharWidth);
          minWidth = 0;
          break;
        case WordWrapMode.WordWrapPreferredWidth:
        case WordWrapMode.CharWrapPreferredWidth:
          maxLineLength = Math.Min(maxLineLength, PreferredLineWidth);
          minWidth = LeftIndent + PreferredLineWidth * CharWidth + 2 + Paddings.Left + Paddings.Right;
          break;
      }
  }

  private void RecalcScrollByOneLine(int iLine) {
    if (iLine >= lines.Count)
      return;

    int maxLineLength = lines[iLine].Count;
    if (this.maxLineLength < maxLineLength && !WordWrap)
      this.maxLineLength = maxLineLength;

    int minWidth;
    CalcMinAutosizeWidth(out minWidth, ref maxLineLength);

    if (AutoScrollMinSize.Width < minWidth)
      AutoScrollMinSize = new Size(minWidth, AutoScrollMinSize.Height);
  }

  private int RecalcMaxLineLength() {
    int maxLineLength = 0;
    TextSource lines = this.lines;
    int count = lines.Count;
    int charHeight = CharHeight;
    int topIndent = Paddings.Top;
    TextHeight = topIndent;

    for (int i = 0; i < count; i++) {
      int lineLength = lines.GetLineLength(i);
      LineInfo lineInfo = LineInfos[i];
      if (lineLength > maxLineLength && lineInfo.VisibleState == VisibleState.Visible)
        maxLineLength = lineLength;
      lineInfo.startY = TextHeight;
      TextHeight += lineInfo.WordWrapStringsCount * charHeight + lineInfo.bottomPadding;
      LineInfos[i] = lineInfo;
    }

    TextHeight -= topIndent;

    return maxLineLength;
  }

  private int GetMaxLineWordWrapedWidth() {
    if (wordWrap)
      switch (wordWrapMode) {
        case WordWrapMode.WordWrapControlWidth:
        case WordWrapMode.CharWrapControlWidth:
          return ClientSize.Width;
        case WordWrapMode.WordWrapPreferredWidth:
        case WordWrapMode.CharWrapPreferredWidth:
          return LeftIndent + PreferredLineWidth * CharWidth + 2 + Paddings.Left + Paddings.Right;
      }

    return int.MaxValue;
  }

  private void RecalcWordWrap(int fromLine, int toLine) {
    int maxCharsPerLine = 0;
    bool charWrap = false;

    toLine = Math.Min(LinesCount - 1, toLine);

    switch (WordWrapMode) {
      case WordWrapMode.WordWrapControlWidth:
        maxCharsPerLine = (ClientSize.Width - LeftIndent - Paddings.Left - Paddings.Right) / CharWidth;
        break;
      case WordWrapMode.CharWrapControlWidth:
        maxCharsPerLine = (ClientSize.Width - LeftIndent - Paddings.Left - Paddings.Right) / CharWidth;
        charWrap = true;
        break;
      case WordWrapMode.WordWrapPreferredWidth:
        maxCharsPerLine = PreferredLineWidth;
        break;
      case WordWrapMode.CharWrapPreferredWidth:
        maxCharsPerLine = PreferredLineWidth;
        charWrap = true;
        break;
    }

    for (int iLine = fromLine; iLine <= toLine; iLine++)
      if (lines.IsLineLoaded(iLine)) {
        if (!wordWrap)
          LineInfos[iLine].CutOffPositions.Clear();
        else {
          LineInfo li = LineInfos[iLine];

          li.wordWrapIndent = WordWrapAutoIndent ? lines[iLine].StartSpacesCount + WordWrapIndent : WordWrapIndent;

          if (WordWrapMode == WordWrapMode.Custom) {
            if (WordWrapNeeded != null)
              WordWrapNeeded(this, new WordWrapNeededEventArgs(li.CutOffPositions, ImeAllowed, lines[iLine]));
          } else
            CalcCutOffs(li.CutOffPositions, maxCharsPerLine, maxCharsPerLine - li.wordWrapIndent, ImeAllowed, charWrap, lines[iLine]);

          LineInfos[iLine] = li;
        }
      }
    needRecalc = true;
  }

  /// <summary>
  /// Calculates wordwrap cutoffs
  /// </summary>
  public static void CalcCutOffs(List<int> cutOffPositions, int maxCharsPerLine, int maxCharsPerSecondaryLine, bool allowIME, bool charWrap, Line line) {
    if (maxCharsPerSecondaryLine < 1) maxCharsPerSecondaryLine = 1;
    if (maxCharsPerLine < 1) maxCharsPerLine = 1;

    int segmentLength = 0;
    int cutOff = 0;
    cutOffPositions.Clear();

    for (int i = 0; i < line.Count - 1; i++) {
      char c = line[i].c;
      if (charWrap) {
        //char wrapping
        cutOff = i + 1;
      } else {
        //word wrapping
        if (allowIME && IsCJKLetter(c))//in CJK languages cutoff can be in any letter
        {
          cutOff = i;
        } else
          if (!char.IsLetterOrDigit(c) && c != '_' && c != '\'' && c != '\xa0'
              && ((c != '.' && c != ',') || !char.IsDigit(line[i + 1].c)))//dot before digit
            cutOff = Math.Min(i + 1, line.Count - 1);
      }

      segmentLength++;

      if (segmentLength == maxCharsPerLine) {
        if (cutOff == 0 || (cutOffPositions.Count > 0 && cutOff == cutOffPositions[cutOffPositions.Count - 1]))
          cutOff = i + 1;
        cutOffPositions.Add(cutOff);
        segmentLength = 1 + i - cutOff;
        maxCharsPerLine = maxCharsPerSecondaryLine;
      }
    }
  }

  public static bool IsCJKLetter(char c) {
    int code = Convert.ToInt32(c);
    return
    (code >= 0x3300 && code <= 0x33FF) ||
    (code >= 0xFE30 && code <= 0xFE4F) ||
    (code >= 0xF900 && code <= 0xFAFF) ||
    (code >= 0x2E80 && code <= 0x2EFF) ||
    (code >= 0x31C0 && code <= 0x31EF) ||
    (code >= 0x4E00 && code <= 0x9FFF) ||
    (code >= 0x3400 && code <= 0x4DBF) ||
    (code >= 0x3200 && code <= 0x32FF) ||
    (code >= 0x2460 && code <= 0x24FF) ||
    (code >= 0x3040 && code <= 0x309F) ||
    (code >= 0x2F00 && code <= 0x2FDF) ||
    (code >= 0x31A0 && code <= 0x31BF) ||
    (code >= 0x4DC0 && code <= 0x4DFF) ||
    (code >= 0x3100 && code <= 0x312F) ||
    (code >= 0x30A0 && code <= 0x30FF) ||
    (code >= 0x31F0 && code <= 0x31FF) ||
    (code >= 0x2FF0 && code <= 0x2FFF) ||
    (code >= 0x1100 && code <= 0x11FF) ||
    (code >= 0xA960 && code <= 0xA97F) ||
    (code >= 0xD7B0 && code <= 0xD7FF) ||
    (code >= 0x3130 && code <= 0x318F) ||
    (code >= 0xAC00 && code <= 0xD7AF);
  }

  protected override void OnClientSizeChanged(EventArgs e) {
    base.OnClientSizeChanged(e);
    if (WordWrap) {
      //RecalcWordWrap(0, lines.Count - 1);
      NeedRecalc(false, true);
      Invalidate();
    }
    OnVisibleRangeChanged();
    UpdateScrollbars();
  }

  /// <summary>
  /// Scroll control for display defined rectangle
  /// </summary>
  /// <param name="rect"></param>
  internal void DoVisibleRectangle(Rectangle rect) {
    HideHints();

    int oldV = VerticalScroll.Value;
    int v = VerticalScroll.Value;
    int h = HorizontalScroll.Value;

    if (rect.Bottom > ClientRectangle.Height)
      v += rect.Bottom - ClientRectangle.Height;
    else if (rect.Top < 0)
      v += rect.Top;

    if (rect.Right > ClientRectangle.Width)
      h += rect.Right - ClientRectangle.Width;
    else if (rect.Left < LeftIndent)
      h += rect.Left - LeftIndent;
    //
    if (!Multiline)
      v = 0;
    //
    v = Math.Max(VerticalScroll.Minimum, v); // was 0
    h = Math.Max(HorizontalScroll.Minimum, h); // was 0
                                               //
    try {
      if (VerticalScroll.Visible || !ShowScrollBars)
        VerticalScroll.Value = Math.Min(v, VerticalScroll.Maximum);
      if (HorizontalScroll.Visible || !ShowScrollBars)
        HorizontalScroll.Value = Math.Min(h, HorizontalScroll.Maximum);
    } catch (ArgumentOutOfRangeException) {
      ;
    }

    UpdateScrollbars();
    //
    RestoreHints();
    //
    if (oldV != VerticalScroll.Value)
      OnVisibleRangeChanged();
  }

  /// <summary>
  /// Updates scrollbar position after Value changed
  /// </summary>
  public void UpdateScrollbars() {
    if (ShowScrollBars) {
      OnMagicUpdateScrollBars();
    } else
      PerformLayout();

    if (IsHandleCreated)
      BeginInvoke((Action)OnScrollbarsUpdated);
  }

  private void OnMagicUpdateScrollBars() {
    if (this.InvokeRequired) {
      Invoke(OnMagicUpdateScrollBars);
    } else {
      base.AutoScrollMinSize -= new Size(1, 0);
      base.AutoScrollMinSize += new Size(1, 0);
    }
  }

  protected virtual void OnScrollbarsUpdated() {
    if (ScrollbarsUpdated != null)
      ScrollbarsUpdated(this, EventArgs.Empty);
  }

  /// <summary>
  /// Scroll control for display caret
  /// </summary>
  public void DoCaretVisible() {
    Invalidate();
    Recalc();
    Point car = PlaceToPoint(Selection.Start);
    car.Offset(-CharWidth, 0);
    DoVisibleRectangle(new Rectangle(car, new Size(2 * CharWidth, 2 * CharHeight)));
  }

  /// <summary>
  /// Scroll control left
  /// </summary>
  public void ScrollLeft() {
    Invalidate();
    HorizontalScroll.Value = 0;
    AutoScrollMinSize -= new Size(1, 0);
    AutoScrollMinSize += new Size(1, 0);
  }

  /// <summary>
  /// Scroll control for display selection area
  /// </summary>
  public void DoSelectionVisible() {
    if (LineInfos[Selection.End.iLine].VisibleState != VisibleState.Visible)
      ExpandBlock(Selection.End.iLine);

    if (LineInfos[Selection.Start.iLine].VisibleState != VisibleState.Visible)
      ExpandBlock(Selection.Start.iLine);

    Recalc();
    DoVisibleRectangle(new Rectangle(PlaceToPoint(new Place(0, Selection.End.iLine)),
                                     new Size(2 * CharWidth, 2 * CharHeight)));

    Point car = PlaceToPoint(Selection.Start);
    Point car2 = PlaceToPoint(Selection.End);
    car.Offset(-CharWidth, -ClientSize.Height / 2);
    DoVisibleRectangle(new Rectangle(car, new Size(Math.Abs(car2.X - car.X), ClientSize.Height)));
    //Math.Abs(car2.Y-car.Y) + 2 * CharHeight

    Invalidate();
  }

  /// <summary>
  /// Scroll control for display given range
  /// </summary>
  public void DoRangeVisible(Range range) {
    DoRangeVisible(range, false);
  }

  /// <summary>
  /// Scroll control for display given range
  /// </summary>
  public void DoRangeVisible(Range range, bool tryToCentre) {
    range = range.Clone();
    range.Normalize();
    range.End = new Place(range.End.iChar,
                          Math.Min(range.End.iLine, range.Start.iLine + ClientSize.Height / CharHeight));

    if (LineInfos[range.End.iLine].VisibleState != VisibleState.Visible)
      ExpandBlock(range.End.iLine);

    if (LineInfos[range.Start.iLine].VisibleState != VisibleState.Visible)
      ExpandBlock(range.Start.iLine);

    Recalc();
    int h = (1 + range.End.iLine - range.Start.iLine) * CharHeight;
    Point p = PlaceToPoint(new Place(0, range.Start.iLine));
    if (tryToCentre) {
      p.Offset(0, -ClientSize.Height / 2);
      h = ClientSize.Height;
    }
    DoVisibleRectangle(new Rectangle(p, new Size(2 * CharWidth, h)));

    Invalidate();
  }

  private void DoScrollVertical(int countLines, int direction) {
    if (VerticalScroll.Visible || !ShowScrollBars) {
      int numberOfVisibleLines = ClientSize.Height / CharHeight;

      int offset;
      if ((countLines == -1) || (countLines > numberOfVisibleLines))
        offset = CharHeight * numberOfVisibleLines;
      else
        offset = CharHeight * countLines;

      var newScrollPos = VerticalScroll.Value - Math.Sign(direction) * offset;

      var ea =
          new ScrollEventArgs(direction > 0 ? ScrollEventType.SmallDecrement : ScrollEventType.SmallIncrement,
                              VerticalScroll.Value,
                              newScrollPos,
                              ScrollOrientation.VerticalScroll);

      OnScroll(ea);
    }
  }

  public void ChangeFontSize(int step) {
    var points = Font.SizeInPoints;
    var newPoints = points + step * 72f / DeviceDpi;
    if (newPoints < 1f) return;
    var k = newPoints / originalFont.SizeInPoints;
    Zoom = (int)Math.Round(100 * k);
  }

  protected virtual void OnZoomChanged() {
    if (ZoomChanged != null)
      ZoomChanged(this, EventArgs.Empty);
  }

  private void DoZoom(float koeff) {
    //remember first displayed line
    var iLine = YtoLineIndex(VerticalScroll.Value);
    //
    var points = originalFont.SizeInPoints;
    points *= koeff;

    if (points < 1f || points > 300f) return;

    SetFont(new Font(Font.FontFamily, points, Font.Style));

    NeedRecalc(true);

    //restore first displayed line
    if (iLine < LinesCount)
      VerticalScroll.Value = Math.Min(VerticalScroll.Maximum, LineInfos[iLine].startY - Paddings.Top);
    UpdateScrollbars();
    //
    Invalidate();
    OnVisibleRangeChanged();
  }

  private readonly LineYComparer lineYComparer = new LineYComparer();

  public int YtoLineIndex(int y) {
    lineYComparer.Y = y;
    int i = LineInfos.BinarySearch(new LineInfo(-10), lineYComparer);
    i = i < 0 ? -i - 2 : i;
    if (i < 0) return 0;
    if (i > lines.Count - 1) return lines.Count - 1;
    return i;
  }

  /// <summary>
  /// Gets nearest line and char position from coordinates
  /// </summary>
  /// <param name="point">Point</param>
  /// <returns>Line and char position</returns>
  public Place PointToPlace(Point point) {
    point.Offset(HorizontalScroll.Value, VerticalScroll.Value);
    point.Offset(-LeftIndent - Paddings.Left, 0);
    int iLine = YtoLineIndex(point.Y);
    if (iLine < 0)
      return Place.Empty;

    int y = 0;

    for (; iLine < lines.Count; iLine++) {
      y = LineInfos[iLine].startY + LineInfos[iLine].WordWrapStringsCount * CharHeight;
      if (y > point.Y && LineInfos[iLine].VisibleState == VisibleState.Visible)
        break;
    }
    if (iLine >= lines.Count)
      iLine = lines.Count - 1;
    if (LineInfos[iLine].VisibleState != VisibleState.Visible)
      iLine = FindPrevVisibleLine(iLine);
    //
    int iWordWrapLine = LineInfos[iLine].WordWrapStringsCount;

    //set iWordWrapLine more accurate (important for extremly big lines)
    if (y > point.Y) {
      int approximatelyLines = (y - point.Y - CharHeight) / CharHeight;
      y -= approximatelyLines * CharHeight;
      iWordWrapLine -= approximatelyLines;
    }

    do {
      iWordWrapLine--;
      y -= CharHeight;
    } while (y > point.Y);
    if (iWordWrapLine < 0) iWordWrapLine = 0;
    //
    int start = LineInfos[iLine].GetWordWrapStringStartPosition(iWordWrapLine);
    int finish = LineInfos[iLine].GetWordWrapStringFinishPosition(iWordWrapLine, lines[iLine]);
    var x = (int)Math.Round((float)point.X / CharWidth);
    if (iWordWrapLine > 0)
      x -= LineInfos[iLine].wordWrapIndent;

    x = x < 0 ? start : start + x;
    if (x > finish)
      x = finish + 1;
    if (x > lines[iLine].Count)
      x = lines[iLine].Count;


    return new Place(x, iLine);
  }

  private Place PointToPlaceSimple(Point point) {
    point.Offset(HorizontalScroll.Value, VerticalScroll.Value);
    point.Offset(-LeftIndent - Paddings.Left, 0);
    int iLine = YtoLineIndex(point.Y);
    var x = (int)Math.Round((float)point.X / CharWidth);
    if (x < 0) x = 0;
    return new Place(x, iLine);
  }

  /// <summary>
  /// Gets nearest absolute text position for given point
  /// </summary>
  /// <param name="point">Point</param>
  /// <returns>Position</returns>
  public int PointToPosition(Point point) {
    return PlaceToPosition(PointToPlace(point));
  }

  /// <summary>
  /// Gets absolute text position from line and char position
  /// </summary>
  /// <param name="point">Line and char position</param>
  /// <returns>Point of char</returns>
  public int PlaceToPosition(Place point) {
    if (point.iLine < 0 || point.iLine >= lines.Count ||
        point.iChar >= lines[point.iLine].Count + Environment.NewLine.Length)
      return -1;

    int result = 0;
    for (int i = 0; i < point.iLine; i++)
      result += lines[i].Count + Environment.NewLine.Length;
    result += point.iChar;

    return result;
  }

  /// <summary>
  /// Gets line and char position from absolute text position
  /// </summary>
  public Place PositionToPlace(int pos) {
    if (pos < 0)
      return new Place(0, 0);

    for (int i = 0; i < lines.Count; i++) {
      int lineLength = lines[i].Count + Environment.NewLine.Length;
      if (pos < lines[i].Count)
        return new Place(pos, i);
      if (pos < lineLength)
        return new Place(lines[i].Count, i);

      pos -= lineLength;
    }

    if (lines.Count > 0)
      return new Place(lines[lines.Count - 1].Count, lines.Count - 1);
    else
      return new Place(0, 0);
    //throw new ArgumentOutOfRangeException("Position out of range");
  }

  /// <summary>
  /// Gets absolute char position from char position
  /// </summary>
  public Point PositionToPoint(int pos) {
    return PlaceToPoint(PositionToPlace(pos));
  }

  /// <summary>
  /// Gets point for given line and char position
  /// </summary>
  /// <param name="place">Line and char position</param>
  /// <returns>Coordiantes</returns>
  public Point PlaceToPoint(Place place) {
    if (place.iLine >= LineInfos.Count)
      return new Point();
    int y = LineInfos[place.iLine].startY;
    //
    int iWordWrapIndex = LineInfos[place.iLine].GetWordWrapStringIndex(place.iChar);
    y += iWordWrapIndex * CharHeight;
    int x = (place.iChar - LineInfos[place.iLine].GetWordWrapStringStartPosition(iWordWrapIndex)) * CharWidth;
    if (iWordWrapIndex > 0)
      x += LineInfos[place.iLine].wordWrapIndent * CharWidth;
    //
    y = y - VerticalScroll.Value;
    x = LeftIndent + Paddings.Left + x - HorizontalScroll.Value;

    return new Point(x, y);
  }

  void middleClickScrollingTimer_Tick(object sender, EventArgs e) {
    if (IsDisposed)
      return;

    if (!middleClickScrollingActivated)
      return;

    Point currentMouseLocation = PointToClient(Cursor.Position);

    Capture = true;

    // Calculate angle and distance between current position point and origin point
    int distanceX = this.middleClickScrollingOriginPoint.X - currentMouseLocation.X;
    int distanceY = this.middleClickScrollingOriginPoint.Y - currentMouseLocation.Y;

    if (!VerticalScroll.Visible && ShowScrollBars) distanceY = 0;
    if (!HorizontalScroll.Visible && ShowScrollBars) distanceX = 0;

    double angleInDegree = 180 - Math.Atan2(distanceY, distanceX) * 180 / Math.PI;
    double distance = Math.Sqrt(Math.Pow(distanceX, 2) + Math.Pow(distanceY, 2));

    // determine scrolling direction depending on the angle
    if (distance > 10) {
      if (angleInDegree >= 325 || angleInDegree <= 35)
        this.middleClickScollDirection = ScrollDirection.Right;
      else if (angleInDegree <= 55)
        this.middleClickScollDirection = ScrollDirection.Right | ScrollDirection.Up;
      else if (angleInDegree <= 125)
        this.middleClickScollDirection = ScrollDirection.Up;
      else if (angleInDegree <= 145)
        this.middleClickScollDirection = ScrollDirection.Up | ScrollDirection.Left;
      else if (angleInDegree <= 215)
        this.middleClickScollDirection = ScrollDirection.Left;
      else if (angleInDegree <= 235)
        this.middleClickScollDirection = ScrollDirection.Left | ScrollDirection.Down;
      else if (angleInDegree <= 305)
        this.middleClickScollDirection = ScrollDirection.Down;
      else
        this.middleClickScollDirection = ScrollDirection.Down | ScrollDirection.Right;
    } else {
      this.middleClickScollDirection = ScrollDirection.None;
    }

    // Set mouse cursor
    switch (this.middleClickScollDirection) {
      case ScrollDirection.Right: base.Cursor = Cursors.PanEast; break;
      case ScrollDirection.Right | ScrollDirection.Up: base.Cursor = Cursors.PanNE; break;
      case ScrollDirection.Up: base.Cursor = Cursors.PanNorth; break;
      case ScrollDirection.Up | ScrollDirection.Left: base.Cursor = Cursors.PanNW; break;
      case ScrollDirection.Left: base.Cursor = Cursors.PanWest; break;
      case ScrollDirection.Left | ScrollDirection.Down: base.Cursor = Cursors.PanSW; break;
      case ScrollDirection.Down: base.Cursor = Cursors.PanSouth; break;
      case ScrollDirection.Down | ScrollDirection.Right: base.Cursor = Cursors.PanSE; break;
      default: base.Cursor = defaultCursor; return;
    }

    var xScrollOffset = (int)(-distanceX / 5.0);
    var yScrollOffset = (int)(-distanceY / 5.0);

    var xea = new ScrollEventArgs(xScrollOffset < 0 ? ScrollEventType.SmallIncrement : ScrollEventType.SmallDecrement,
        HorizontalScroll.Value,
        HorizontalScroll.Value + xScrollOffset,
        ScrollOrientation.HorizontalScroll);

    var yea = new ScrollEventArgs(yScrollOffset < 0 ? ScrollEventType.SmallDecrement : ScrollEventType.SmallIncrement,
        VerticalScroll.Value,
        VerticalScroll.Value + yScrollOffset,
        ScrollOrientation.VerticalScroll);

    if ((middleClickScollDirection & (ScrollDirection.Down | ScrollDirection.Up)) > 0)
      //DoScrollVertical(1 + Math.Abs(yScrollOffset), Math.Sign(distanceY));
      OnScroll(yea, false);

    if ((middleClickScollDirection & (ScrollDirection.Right | ScrollDirection.Left)) > 0)
      OnScroll(xea);

    Invalidate();
  }
}
