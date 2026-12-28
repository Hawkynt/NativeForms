namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>
  /// Removes all hints
  /// </summary>
  public void ClearHints() {
    if (Hints != null)
      Hints.Clear();
  }

  /// <summary>
  /// Add and shows the hint
  /// </summary>
  /// <param name="range">Linked range</param>
  /// <param name="innerControl">Inner control</param>
  /// <param name="scrollToHint">Scrolls textbox to the hint</param>
  /// <param name="inline">Inlining. If True then hint will moves apart text</param>
  /// <param name="dock">Docking. If True then hint will fill whole line</param>
  public virtual Hint AddHint(Range range, Control innerControl, bool scrollToHint, bool inline, bool dock) {
    var hint = new Hint(range, innerControl, inline, dock);
    Hints.Add(hint);
    if (scrollToHint)
      hint.DoVisible();

    return hint;
  }

  /// <summary>
  /// Add and shows the hint
  /// </summary>
  /// <param name="range">Linked range</param>
  /// <param name="innerControl">Inner control</param>
  public Hint AddHint(Range range, Control innerControl) {
    return AddHint(range, innerControl, true, true, true);
  }

  /// <summary>
  /// Add and shows simple text hint
  /// </summary>
  /// <param name="range">Linked range</param>
  /// <param name="text">Text of simple hint</param>
  /// <param name="scrollToHint">Scrolls textbox to the hint</param>
  /// <param name="inline">Inlining. If True then hint will moves apart text</param>
  /// <param name="dock">Docking. If True then hint will fill whole line</param>
  public virtual Hint AddHint(Range range, string text, bool scrollToHint, bool inline, bool dock) {
    var hint = new Hint(range, text, inline, dock);
    Hints.Add(hint);
    if (scrollToHint)
      hint.DoVisible();

    return hint;
  }

  /// <summary>
  /// Add and shows simple text hint
  /// </summary>
  /// <param name="range">Linked range</param>
  /// <param name="text">Text of simple hint</param>
  public Hint AddHint(Range range, string text) {
    return AddHint(range, text, true, true, true);
  }

  /// <summary>
  /// Occurs when user click on the hint
  /// </summary>
  /// <param name="hint"></param>
  public virtual void OnHintClick(Hint hint) {
    if (HintClick != null)
      HintClick(this, new HintClickEventArgs(hint));
  }

  void HideHints() {
    //temporarly remove hints
    if (!ShowScrollBars && Hints.Count > 0) {
      (this as Control).SuspendLayout();

      foreach (Control c in Controls)
        tempHintsList.Add(c);

      Controls.Clear();
    }
  }

  void RestoreHints() {
    //restore hints
    if (!ShowScrollBars && Hints.Count > 0) {
      foreach (var c in tempHintsList)
        Controls.Add(c);

      tempHintsList.Clear();

      (this as Control).ResumeLayout(false);

      if (!Focused)
        Focus();
    }
  }

  private readonly PaintResources paint = new PaintResources();
  private readonly Dictionary<int, Bookmark> bookmarksByLineIndex = new Dictionary<int, Bookmark>();
  private static readonly StringFormat lineNumberFormat = new StringFormat(StringFormatFlags.DirectionRightToLeft) { LineAlignment = StringAlignment.Center };
  private static readonly Font recordingFont = new Font(FontFamily.GenericSansSerif, 8f);
  private PaintLineEventArgs paintLineArgs;
  private Range paintRange;

  /// <summary>The font of the text in the given style.</summary>
  internal Font GetStyledFont(FontStyle style) => style == BaseFont.Style ? BaseFont : BaseFont.WithStyle(style);

  /// <summary>
  /// A range to hand to a style's Draw. The styles of the package only read it, so they share one;
  /// a style of the application may keep its range and gets one of its own.
  /// </summary>
  private Range RangeFor(Style style, int fromChar, int toChar, int iLine) {
    var type = style.GetType();
    if (type != typeof(TextStyle) && type != typeof(MarkerStyle) && type != typeof(SelectionStyle) && type != typeof(FoldedBlockStyle)
        && type != typeof(WavyLineStyle) && type != typeof(ReadOnlyStyle))
      return new Range(this, fromChar, iLine, toChar, iLine);

    paintRange ??= new Range(this);
    paintRange.SetPlaces(new Place(fromChar, iLine), new Place(toChar, iLine));
    return paintRange;
  }

  protected override void OnPaintBackground(PaintEventArgs e) {
    var gr = paint.Canvas(e.Graphics);
    if (BackBrush == null)
      base.OnPaintBackground(e);
    else
      gr.FillRectangle(BackBrush, ClientRectangle);
  }

  /// <summary>
  /// Draws text to given Graphics
  /// </summary>
  /// <param name="gr"></param>
  /// <param name="start">Start place of drawing text</param>
  /// <param name="size">Size of drawing</param>
  public void DrawText(Graphics gr, Place start, Size size) {
    if (needRecalc)
      Recalc();

    if (needRecalcFoldingLines)
      RecalcFoldingLines();

    var startPoint = PlaceToPoint(start);
    var startY = startPoint.Y + VerticalScroll.Value;
    var startX = startPoint.X + HorizontalScroll.Value - LeftIndent - Paddings.Left;
    int firstChar = start.iChar;
    int lastChar = (startX + size.Width) / CharWidth;

    var startLine = start.iLine;
    //draw text
    for (int iLine = startLine; iLine < lines.Count; iLine++) {
      Line line = lines[iLine];
      LineInfo lineInfo = LineInfos[iLine];
      //
      if (lineInfo.startY > startY + size.Height)
        break;
      if (lineInfo.startY + lineInfo.WordWrapStringsCount * CharHeight < startY)
        continue;
      if (lineInfo.VisibleState == VisibleState.Hidden)
        continue;

      int y = lineInfo.startY - startY;
      //
      gr.SmoothingMode = SmoothingMode.None;
      //draw line background
      if (lineInfo.VisibleState == VisibleState.Visible)
        if (line.BackgroundBrush != null)
          gr.FillRectangle(line.BackgroundBrush, new Rectangle(0, y, size.Width, CharHeight * lineInfo.WordWrapStringsCount));
      //
      gr.SmoothingMode = SmoothingMode.AntiAlias;

      //draw wordwrap strings of line
      for (int iWordWrapLine = 0; iWordWrapLine < lineInfo.WordWrapStringsCount; iWordWrapLine++) {
        y = lineInfo.startY + iWordWrapLine * CharHeight - startY;
        //indent
        var indent = iWordWrapLine == 0 ? 0 : lineInfo.wordWrapIndent * CharWidth;
        //draw chars
        DrawLineChars(gr, firstChar, lastChar, iLine, iWordWrapLine, -startX + indent, y);
      }
    }
  }

  /// <summary>
  /// Draw control
  /// </summary>
  protected override void OnPaint(PaintEventArgs e) {
    var gr = paint.Canvas(e.Graphics);
    if (needRecalc)
      Recalc();

    if (needRecalcFoldingLines)
      RecalcFoldingLines();
    (visibleMarkers, previousMarkers) = (previousMarkers, visibleMarkers);
    visibleMarkers.Clear();
    gr.SmoothingMode = SmoothingMode.None;
    //
    var servicePen = paint.Pen(ServiceLinesColor);
    Brush changedLineBrush = paint.Brush(ChangedLineColor);
    Brush indentBrush = paint.Brush(IndentBackColor);
    Brush paddingBrush = paint.Brush(PaddingBackColor);
    Brush currentLineBrush =
        paint.Brush(Color.FromArgb(CurrentLineColor.A == 255 ? 50 : CurrentLineColor.A, CurrentLineColor));
    //draw padding area
    var textAreaRect = TextAreaRect;
    //top
    gr.FillRectangle(paddingBrush, 0, -VerticalScroll.Value, ClientSize.Width, Math.Max(0, Paddings.Top - 1));
    //bottom
    gr.FillRectangle(paddingBrush, 0, textAreaRect.Bottom, ClientSize.Width, ClientSize.Height);
    //right
    gr.FillRectangle(paddingBrush, textAreaRect.Right, 0, ClientSize.Width, ClientSize.Height);
    //left
    gr.FillRectangle(paddingBrush, LeftIndentLine, 0, LeftIndent - LeftIndentLine - 1, ClientSize.Height);
    if (HorizontalScroll.Value <= Paddings.Left)
      gr.FillRectangle(paddingBrush, LeftIndent - HorizontalScroll.Value - 2, 0,
                               Math.Max(0, Paddings.Left - 1), ClientSize.Height);
    //
    int leftTextIndent = Math.Max(LeftIndent, LeftIndent + Paddings.Left - HorizontalScroll.Value);
    int textWidth = textAreaRect.Width;
    //draw indent area
    gr.FillRectangle(indentBrush, 0, 0, LeftIndentLine, ClientSize.Height);
    if (LeftIndent > minLeftIndent)
      gr.DrawLine(servicePen, LeftIndentLine, 0, LeftIndentLine, ClientSize.Height);
    //draw preferred line width
    if (PreferredLineWidth > 0)
      gr.DrawLine(servicePen,
                          new Point(
                              LeftIndent + Paddings.Left + PreferredLineWidth * CharWidth -
                              HorizontalScroll.Value + 1, textAreaRect.Top + 1),
                          new Point(
                              LeftIndent + Paddings.Left + PreferredLineWidth * CharWidth -
                              HorizontalScroll.Value + 1, textAreaRect.Bottom - 1));

    //draw text area border
    DrawTextAreaBorder(gr);
    //
    int firstChar = (Math.Max(0, HorizontalScroll.Value - Paddings.Left)) / CharWidth;
    int lastChar = (HorizontalScroll.Value + ClientSize.Width) / CharWidth;
    //
    var x = LeftIndent + Paddings.Left - HorizontalScroll.Value;
    if (x < LeftIndent)
      firstChar++;
    //create dictionary of bookmarks
    bookmarksByLineIndex.Clear();
    for (int i = 0; i < bookmarks.Count; i++) {
      var item = bookmarks.GetBookmark(i);
      bookmarksByLineIndex[item.LineIndex] = item;
    }
    //
    int startLine = YtoLineIndex(VerticalScroll.Value);
    int iLine;

    gr.SmoothingMode = SmoothingMode.AntiAlias;

    //draw text
    for (iLine = startLine; iLine < lines.Count; iLine++) {
      Line line = lines[iLine];
      LineInfo lineInfo = LineInfos[iLine];
      //
      if (lineInfo.startY > VerticalScroll.Value + ClientSize.Height)
        break;
      if (lineInfo.startY + lineInfo.WordWrapStringsCount * CharHeight < VerticalScroll.Value)
        continue;
      if (lineInfo.VisibleState == VisibleState.Hidden)
        continue;

      int y = lineInfo.startY - VerticalScroll.Value;
      //
      gr.SmoothingMode = SmoothingMode.None;
      //draw line background
      if (lineInfo.VisibleState == VisibleState.Visible)
        if (line.BackgroundBrush != null)
          gr.FillRectangle(line.BackgroundBrush,
                                   new Rectangle(textAreaRect.Left, y, textAreaRect.Width,
                                                 CharHeight * lineInfo.WordWrapStringsCount));
      //draw current line background
      if (CurrentLineColor != Color.Transparent && iLine == Selection.Start.iLine)
        if (Selection.IsEmpty)
          gr.FillRectangle(currentLineBrush,
                                   new Rectangle(textAreaRect.Left, y, textAreaRect.Width, CharHeight));
      //draw changed line marker
      if (ChangedLineColor != Color.Transparent && line.IsChanged)
        gr.FillRectangle(changedLineBrush,
                                 new RectangleF(-10, y, LeftIndent - minLeftIndent - 2 + 10, CharHeight + 1));
      //
      gr.SmoothingMode = SmoothingMode.AntiAlias;
      //
      //draw bookmark
      if (bookmarksByLineIndex.TryGetValue(iLine, out var bookmark))
        bookmark.Paint(gr,
                                          new Rectangle(LeftIndent, y, Width,
                                                        CharHeight * lineInfo.WordWrapStringsCount));
      //OnPaintLine event
      if (lineInfo.VisibleState == VisibleState.Visible)
        RaisePaintLine(iLine, new Rectangle(LeftIndent, y, Width, CharHeight * lineInfo.WordWrapStringsCount), e);
      //draw line number
      if (ShowLineNumbers) {
        var lineNumber = iLine + (int)lineNumberStartValue;
        var lineNumberText = LineNumberFormatting?.FromLineNumberToString(lineNumber) ?? paint.Number(lineNumber);

        gr.DrawString(lineNumberText, Font, paint.Brush(LineNumberColor),
                              new RectangleF(-10, y, LeftIndent - minLeftIndent - 2 + 10, CharHeight + (int)(lineInterval * 0.5f)),
                              lineNumberFormat);
      }

      //create markers
      int markerSize = (int)(defaultMarkerSize * zoom / 100f);
      int markerRadius = markerSize / 2;
      if (lineInfo.VisibleState == VisibleState.StartOfHiddenBlock)
        AddFoldingMarker(FoldingMarkerKind.Expand, iLine, new Rectangle(LeftIndentLine - markerRadius, y + CharHeight / 2 - markerRadius + 1, markerSize, markerSize));

      if (!string.IsNullOrEmpty(line.FoldingStartMarker) && lineInfo.VisibleState == VisibleState.Visible &&
          string.IsNullOrEmpty(line.FoldingEndMarker))
        AddFoldingMarker(FoldingMarkerKind.Collapse, iLine, new Rectangle(LeftIndentLine - markerRadius, y + CharHeight / 2 - markerRadius + 1, markerSize, markerSize));

      if (lineInfo.VisibleState == VisibleState.Visible && !string.IsNullOrEmpty(line.FoldingEndMarker) &&
          string.IsNullOrEmpty(line.FoldingStartMarker))
        gr.DrawLine(servicePen, LeftIndentLine, y + CharHeight * lineInfo.WordWrapStringsCount - 1,
                            LeftIndentLine + 4, y + CharHeight * lineInfo.WordWrapStringsCount - 1);
      //draw wordwrap strings of line
      for (int iWordWrapLine = 0; iWordWrapLine < lineInfo.WordWrapStringsCount; iWordWrapLine++) {
        y = lineInfo.startY + iWordWrapLine * CharHeight - VerticalScroll.Value;
        // break if too long line (important for extremly big lines)
        if (y > VerticalScroll.Value + ClientSize.Height)
          break;
        // continue if wordWrapLine isn't seen yet (important for extremly big lines)
        if (lineInfo.startY + iWordWrapLine * CharHeight < VerticalScroll.Value)
          continue;

        //indent
        var indent = iWordWrapLine == 0 ? 0 : lineInfo.wordWrapIndent * CharWidth;
        //draw chars
        DrawLineChars(gr, firstChar, lastChar, iLine, iWordWrapLine, x + indent, y);
      }
    }

    int endLine = iLine - 1;

    //draw folding lines
    if (ShowFoldingLines)
      DrawFoldingLines(e, startLine, endLine);

    //draw column selection
    if (Selection.ColumnSelectionMode)
      if (SelectionStyle.BackgroundBrush is SolidBrush) {
        Color color = ((SolidBrush)SelectionStyle.BackgroundBrush).Color;
        Point p1 = PlaceToPoint(Selection.Start);
        Point p2 = PlaceToPoint(Selection.End);
        gr.DrawRectangle(paint.Pen(color),
                                   Rectangle.FromLTRB(Math.Min(p1.X, p2.X) - 1, Math.Min(p1.Y, p2.Y),
                                                      Math.Max(p1.X, p2.X),
                                                      Math.Max(p1.Y, p2.Y) + CharHeight));
      }
    //draw brackets highlighting
    if (BracketsStyle != null && leftBracketPosition != null && rightBracketPosition != null) {
      BracketsStyle.Draw(gr, PlaceToPoint(leftBracketPosition.Start), leftBracketPosition);
      BracketsStyle.Draw(gr, PlaceToPoint(rightBracketPosition.Start), rightBracketPosition);
    }
    if (BracketsStyle2 != null && leftBracketPosition2 != null && rightBracketPosition2 != null) {
      BracketsStyle2.Draw(gr, PlaceToPoint(leftBracketPosition2.Start), leftBracketPosition2);
      BracketsStyle2.Draw(gr, PlaceToPoint(rightBracketPosition2.Start), rightBracketPosition2);
    }
    //
    gr.SmoothingMode = SmoothingMode.None;
    //draw folding indicator
    if ((startFoldingLine >= 0 || endFoldingLine >= 0) && Selection.Start == Selection.End)
      if (endFoldingLine < LineInfos.Count) {
        //folding indicator
        int startFoldingY = (startFoldingLine >= 0 ? LineInfos[startFoldingLine].startY : 0) -
                            VerticalScroll.Value + CharHeight / 2;
        int endFoldingY = (endFoldingLine >= 0
                               ? LineInfos[endFoldingLine].startY +
                                 (LineInfos[endFoldingLine].WordWrapStringsCount - 1) * CharHeight
                               : TextHeight + CharHeight) - VerticalScroll.Value + CharHeight;

        gr.DrawLine(paint.Pen(Color.FromArgb(100, FoldingIndicatorColor), 4), LeftIndent - 5, startFoldingY, LeftIndent - 5, endFoldingY);
      }
    //draw hint's brackets
    PaintHintBrackets(gr);
    //draw markers
    DrawMarkers(e, servicePen);
    //draw caret
    DrawCaret(gr);

    //draw disabled mask
    if (!Enabled)
      gr.FillRectangle(paint.Brush(DisabledColor), ClientRectangle);

    if (MacrosManager.IsRecording)
      DrawRecordingHint(gr);

    if (middleClickScrollingActivated)
      DrawMiddleClickScrolling(gr);

    base.OnPaint(e);
  }

  private void RaisePaintLine(int iLine, Rectangle rect, PaintEventArgs e) {
    if (paintLineArgs == null || !ReferenceEquals(paintLineArgs.Graphics, e.Graphics) || paintLineArgs.ClipRectangle != e.ClipRectangle)
      paintLineArgs = new PaintLineEventArgs(iLine, rect, paint.Canvas(e.Graphics), e.ClipRectangle);
    else
      paintLineArgs.MoveTo(iLine, rect);

    OnPaintLine(paintLineArgs);
  }

  private void DrawMarkers(PaintEventArgs e, Pen servicePen) {
    var gr = paint.Canvas(e.Graphics);
    foreach (VisualMarker m in visibleMarkers) {
      if (m is CollapseFoldingMarker collapse)
        collapse.Draw(gr, paint.Pen(ServiceColors.CollapseMarkerBorderColor), paint.Brush(ServiceColors.CollapseMarkerBackColor), paint.Pen(ServiceColors.CollapseMarkerForeColor));
      else if (m is ExpandFoldingMarker expand)
        expand.Draw(gr, paint.Pen(ServiceColors.ExpandMarkerBorderColor), paint.Brush(ServiceColors.ExpandMarkerBackColor), paint.Pen(ServiceColors.ExpandMarkerForeColor));
      else
        m.Draw(gr, servicePen);
    }
  }

  private const int recordingHintHeight = 13;

  private Rectangle RecordingHintRect => new Rectangle(ClientRectangle.Right - 75, ClientRectangle.Bottom - recordingHintHeight, 75, recordingHintHeight);

  private void DrawRecordingHint(Graphics graphics) {
    const int h = recordingHintHeight;
    var rect = RecordingHintRect;
    var iconRect = new Rectangle(-h / 2 + 3, -h / 2 + 3, h - 7, h - 7);
    var state = graphics.Save();
    graphics.SmoothingMode = SmoothingMode.HighQuality;
    graphics.TranslateTransform(rect.Left + h / 2, rect.Top + h / 2);
    graphics.RotateTransform(180 * (DateTime.Now.Millisecond / 1000f));
    var pen = paint.Pen(Color.Red, 2);
    graphics.DrawArc(pen, iconRect, 0, 90);
    graphics.DrawArc(pen, iconRect, 180, 90);
    graphics.DrawEllipse(Pens.Red, iconRect);
    graphics.Restore(state);
    graphics.DrawString("Recording...", recordingFont, Brushes.Red, new PointF(rect.Left + h, rect.Top));
    recordingTimer.Start();
  }

  private void DrawTextAreaBorder(Graphics graphics) {
    if (TextAreaBorder == TextAreaBorderType.None)
      return;

    var rect = TextAreaRect;

    if (TextAreaBorder == TextAreaBorderType.Shadow) {
      const int shadowSize = 4;
      var rBottom = new Rectangle(rect.Left + shadowSize, rect.Bottom, rect.Width - shadowSize, shadowSize);
      var rCorner = new Rectangle(rect.Right, rect.Bottom, shadowSize, shadowSize);
      var rRight = new Rectangle(rect.Right, rect.Top + shadowSize, shadowSize, rect.Height - shadowSize);

      var brush = paint.Brush(Color.FromArgb(80, TextAreaBorderColor));
      graphics.FillRectangle(brush, rBottom);
      graphics.FillRectangle(brush, rRight);
      graphics.FillRectangle(brush, rCorner);
    }

    graphics.DrawRectangle(paint.Pen(TextAreaBorderColor), rect);
  }

  private void PaintHintBrackets(Graphics gr) {
    for (var i = 0; i < hints.Count; i++) {
      var hint = hints[i];
      Place start = hint.Range.Start, end = hint.Range.End;
      if (end < start)
        (start, end) = (end, start);
      if (GetVisibleState(start.iLine) != VisibleState.Visible ||
          GetVisibleState(end.iLine) != VisibleState.Visible)
        continue;

      Point p1 = PlaceToPoint(start);
      Point p2 = PlaceToPoint(end);
      var pen = paint.Pen(hint.BorderColor, 1, DashStyle.Dash);
      if (start == end)
        gr.DrawLine(pen, p1.X + 1, p1.Y - 1, p1.X + 1, p1.Y + charHeight + 1);
      else {
        DrawHintBracket(gr, pen, p1.X - 1, p1.Y - 1, CharWidth / 2);
        DrawHintBracket(gr, pen, p2.X + 1, p2.Y - 1, -CharWidth / 2);
      }
    }
  }

  private void DrawHintBracket(Graphics gr, Pen pen, int x, int y, int arm) {
    var bottom = y + charHeight + 2;
    gr.DrawLine(pen, x + arm, y, x, y);
    gr.DrawLine(pen, x, y, x, bottom);
    gr.DrawLine(pen, x, bottom, x + arm, bottom);
  }

  protected virtual void DrawFoldingLines(PaintEventArgs e, int startLine, int endLine) {
    var gr = paint.Canvas(e.Graphics);
    gr.SmoothingMode = SmoothingMode.None;
    var pen = paint.Pen(Color.FromArgb(200, ServiceLinesColor), 1, DashStyle.Dot);
    foreach (var iLine in foldingPairs)
      if (iLine.Key < endLine && iLine.Value > startLine) {
        Line line = lines[iLine.Key];
        int y = LineInfos[iLine.Key].startY - VerticalScroll.Value + CharHeight;
        y += y % 2;

        int y2;

        if (iLine.Value >= LinesCount)
          y2 = LineInfos[LinesCount - 1].startY + CharHeight - VerticalScroll.Value;
        else if (LineInfos[iLine.Value].VisibleState == VisibleState.Visible) {
          int d = 0;
          int spaceCount = line.StartSpacesCount;
          if (lines[iLine.Value].Count <= spaceCount || lines[iLine.Value][spaceCount].c == ' ')
            d = CharHeight;
          y2 = LineInfos[iLine.Value].startY - VerticalScroll.Value + d;
        } else
          continue;

        int x = LeftIndent + Paddings.Left + line.StartSpacesCount * CharWidth - HorizontalScroll.Value;
        if (x >= LeftIndent + Paddings.Left)
          gr.DrawLine(pen, x, y >= 0 ? y : 0, x,
                              y2 < ClientSize.Height ? y2 : ClientSize.Height);
      }
  }

  private void DrawLineChars(Graphics gr, int firstChar, int lastChar, int iLine, int iWordWrapLine, int startX,
                             int y) {
    Line line = lines[iLine];
    LineInfo lineInfo = LineInfos[iLine];
    int from = lineInfo.GetWordWrapStringStartPosition(iWordWrapLine);
    int to = lineInfo.GetWordWrapStringFinishPosition(iWordWrapLine, line);

    lastChar = Math.Min(to - from, lastChar);

    gr.SmoothingMode = SmoothingMode.AntiAlias;

    //folded block ?
    if (lineInfo.VisibleState == VisibleState.StartOfHiddenBlock) {
      //rendering by FoldedBlockStyle
      FoldedBlockStyle.Draw(gr, new Point(startX + firstChar * CharWidth, y),
                            RangeFor(FoldedBlockStyle, from + firstChar, from + lastChar + 1, iLine));
    } else {
      //render by custom styles
      StyleIndex currentStyleIndex = StyleIndex.None;
      int iLastFlushedChar = firstChar - 1;

      for (int iChar = firstChar; iChar <= lastChar; iChar++) {
        StyleIndex style = line[from + iChar].style;
        if (currentStyleIndex != style) {
          FlushRendering(gr, currentStyleIndex, startX, y, from, iLastFlushedChar + 1, iChar, iLine);
          iLastFlushedChar = iChar - 1;
          currentStyleIndex = style;
        }
      }
      FlushRendering(gr, currentStyleIndex, startX, y, from, iLastFlushedChar + 1, lastChar + 1, iLine);
    }

    //draw selection
    if (SelectionHighlightingForLineBreaksEnabled && iWordWrapLine == lineInfo.WordWrapStringsCount - 1) lastChar++;//draw selection for CR
    if (!Selection.IsEmpty && lastChar >= firstChar && SelectionStyle != null) {
      gr.SmoothingMode = SmoothingMode.None;
      var (selFrom, selTo) = SelectedChars(iLine, from + firstChar, from + lastChar + 1);
      if (selFrom < selTo)
        SelectionStyle.Draw(gr, new Point(startX + (selFrom - from) * CharWidth, 1 + y), RangeFor(SelectionStyle, selFrom, selTo, iLine));
    }
  }

  /// <summary>The chars [from, to) of a line that lie in the selection; empty when from is not below to.</summary>
  private (int from, int to) SelectedChars(int iLine, int from, int to) {
    var bounds = Selection.Bounds;
    if (iLine < bounds.iStartLine || iLine > bounds.iEndLine)
      return (0, 0);

    if (Selection.ColumnSelectionMode)
      return (Math.Max(from, bounds.iStartChar), Math.Min(to, bounds.iEndChar));

    if (iLine == bounds.iStartLine)
      from = Math.Max(from, Selection.FromX);
    if (iLine == bounds.iEndLine)
      to = Math.Min(to, Selection.ToX);
    return (from, to);
  }

  private void FlushRendering(Graphics gr, StyleIndex styleIndex, int startX, int y, int from, int firstChar, int lastChar, int iLine) {
    if (lastChar <= firstChar)
      return;

    var pos = new Point(startX + firstChar * CharWidth, y);
    int mask = 1;
    bool hasTextStyle = false;
    var styles = Styles;
    for (int i = 0; i < styles.Length; i++) {
      if (styles[i] != null && ((int)styleIndex & mask) != 0) {
        Style style = styles[i];
        bool isTextStyle = style is TextStyle;
        if (!hasTextStyle || !isTextStyle || AllowSeveralTextStyleDrawing)
          //cancelling secondary rendering by TextStyle
          style.Draw(gr, pos, RangeFor(style, from + firstChar, from + lastChar, iLine)); //rendering
        hasTextStyle |= isTextStyle;
      }
      mask = mask << 1;
    }
    //draw by default renderer
    if (!hasTextStyle)
      DefaultStyle.Draw(gr, pos, RangeFor(DefaultStyle, from + firstChar, from + lastChar, iLine));
  }

  protected virtual void OnPaintLine(PaintLineEventArgs e) {
    if (PaintLine != null)
      PaintLine(this, e);
  }

  private void DrawMiddleClickScrolling(Graphics gr) {
    // If mouse scrolling mode activated draw the scrolling cursor image
    bool ableToScrollVertically = this.VerticalScroll.Visible || !ShowScrollBars;
    bool ableToScrollHorizontally = this.HorizontalScroll.Visible || !ShowScrollBars;

    // Calculate inverse color
    Color inverseColor = Color.FromArgb(100, (byte)~this.BackColor.R, (byte)~this.BackColor.G, (byte)~this.BackColor.B);
    var inverseColorBrush = paint.Brush(inverseColor);
    var p = middleClickScrollingOriginPoint;

    var state = gr.Save();

    gr.SmoothingMode = SmoothingMode.HighQuality;
    gr.TranslateTransform(p.X, p.Y);
    gr.FillEllipse(inverseColorBrush, -2, -2, 4, 4);

    if (ableToScrollVertically) DrawTriangle(gr, inverseColorBrush);
    gr.RotateTransform(90);
    if (ableToScrollHorizontally) DrawTriangle(gr, inverseColorBrush);
    gr.RotateTransform(90);
    if (ableToScrollVertically) DrawTriangle(gr, inverseColorBrush);
    gr.RotateTransform(90);
    if (ableToScrollHorizontally) DrawTriangle(gr, inverseColorBrush);

    gr.Restore(state);
  }

  private static readonly Point[] scrollTriangle = { new Point(5, 10), new Point(0, 15), new Point(-5, 10) };

  private void DrawTriangle(Graphics g, Brush brush) {
    g.FillPolygon(brush, scrollTriangle);
  }
}
