namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>
  /// Navigates forward (by Line.LastVisit property)
  /// </summary>
  public bool NavigateForward() {
    DateTime min = DateTime.Now;
    int iLine = -1;
    for (int i = 0; i < LinesCount; i++)
      if (lines.IsLineLoaded(i))
        if (lines[i].LastVisit > lastNavigatedDateTime && lines[i].LastVisit < min) {
          min = lines[i].LastVisit;
          iLine = i;
        }
    if (iLine >= 0) {
      Navigate(iLine);
      return true;
    } else
      return false;
  }

  /// <summary>
  /// Navigates backward (by Line.LastVisit property)
  /// </summary>
  public bool NavigateBackward() {
    var max = new DateTime();
    int iLine = -1;
    for (int i = 0; i < LinesCount; i++)
      if (lines.IsLineLoaded(i))
        if (lines[i].LastVisit < lastNavigatedDateTime && lines[i].LastVisit > max) {
          max = lines[i].LastVisit;
          iLine = i;
        }
    if (iLine >= 0) {
      Navigate(iLine);
      return true;
    } else
      return false;
  }

  /// <summary>
  /// Navigates to defined line, without Line.LastVisit reseting
  /// </summary>
  public void Navigate(int iLine) {
    if (iLine >= LinesCount) return;
    lastNavigatedDateTime = lines[iLine].LastVisit;
    Selection.Start = new Place(0, iLine);
    DoSelectionVisible();
  }

  /// <summary>
  /// Scrolls to nearest bookmark or to first bookmark
  /// </summary>
  /// <param name="iLine">Current bookmark line index</param>
  public bool GotoNextBookmark(int iLine) {
    Bookmark nearestBookmark = null;
    int minNextLineIndex = int.MaxValue;
    Bookmark minBookmark = null;
    int minLineIndex = int.MaxValue;
    foreach (Bookmark bookmark in bookmarks) {
      if (bookmark.LineIndex < minLineIndex) {
        minLineIndex = bookmark.LineIndex;
        minBookmark = bookmark;
      }

      if (bookmark.LineIndex > iLine && bookmark.LineIndex < minNextLineIndex) {
        minNextLineIndex = bookmark.LineIndex;
        nearestBookmark = bookmark;
      }
    }

    if (nearestBookmark != null) {
      nearestBookmark.DoVisible();
      return true;
    } else if (minBookmark != null) {
      minBookmark.DoVisible();
      return true;
    }

    return false;
  }

  /// <summary>
  /// Scrolls to nearest previous bookmark or to last bookmark
  /// </summary>
  /// <param name="iLine">Current bookmark line index</param>
  public bool GotoPrevBookmark(int iLine) {
    Bookmark nearestBookmark = null;
    int maxPrevLineIndex = -1;
    Bookmark maxBookmark = null;
    int maxLineIndex = -1;
    foreach (Bookmark bookmark in bookmarks) {
      if (bookmark.LineIndex > maxLineIndex) {
        maxLineIndex = bookmark.LineIndex;
        maxBookmark = bookmark;
      }

      if (bookmark.LineIndex < iLine && bookmark.LineIndex > maxPrevLineIndex) {
        maxPrevLineIndex = bookmark.LineIndex;
        nearestBookmark = bookmark;
      }
    }

    if (nearestBookmark != null) {
      nearestBookmark.DoVisible();
      return true;
    } else if (maxBookmark != null) {
      maxBookmark.DoVisible();
      return true;
    }

    return false;
  }

  /// <summary>
  /// Bookmarks line
  /// </summary>
  public virtual void BookmarkLine(int iLine) {
    if (!bookmarks.Contains(iLine))
      bookmarks.Add(iLine);
  }

  internal virtual void CalcAutoIndentShiftByCodeFolding(object sender, AutoIndentEventArgs args) {
    //inset TAB after start folding marker
    if (string.IsNullOrEmpty(lines[args.iLine].FoldingEndMarker) &&
        !string.IsNullOrEmpty(lines[args.iLine].FoldingStartMarker)) {
      args.ShiftNextLines = TabLength;
      return;
    }
    //remove TAB before end folding marker
    if (!string.IsNullOrEmpty(lines[args.iLine].FoldingEndMarker) &&
        string.IsNullOrEmpty(lines[args.iLine].FoldingStartMarker)) {
      args.Shift = -TabLength;
      args.ShiftNextLines = -TabLength;
      return;
    }
  }

  /// <summary>
  /// Clears folding state for range of text
  /// </summary>
  private void ClearFoldingState(Range range) {
    for (int iLine = range.Start.iLine; iLine <= range.End.iLine; iLine++)
      if (iLine >= 0 && iLine < lines.Count)
        FoldedBlocks.Remove(this[iLine].UniqueId);
  }

  //find folding markers for highlighting
  private void HighlightFoldings() {
    if (LinesCount == 0)
      return;
    //
    int prevStartFoldingLine = startFoldingLine;
    int prevEndFoldingLine = endFoldingLine;
    //
    startFoldingLine = -1;
    endFoldingLine = -1;
    int counter = 0;
    for (int i = Selection.Start.iLine; i >= Math.Max(Selection.Start.iLine - maxLinesForFolding, 0); i--) {
      bool hasStartMarker = lines.LineHasFoldingStartMarker(i);
      bool hasEndMarker = lines.LineHasFoldingEndMarker(i);

      if (hasEndMarker && hasStartMarker)
        continue;

      if (hasStartMarker) {
        counter--;
        if (counter == -1) //found start folding
        {
          startFoldingLine = i;
          break;
        }
      }
      if (hasEndMarker && i != Selection.Start.iLine)
        counter++;
    }
    if (startFoldingLine >= 0) {
      //find end of block
      endFoldingLine = FindEndOfFoldingBlock(startFoldingLine, maxLinesForFolding);
      if (endFoldingLine == startFoldingLine)
        endFoldingLine = -1;
    }

    if (startFoldingLine != prevStartFoldingLine || endFoldingLine != prevEndFoldingLine)
      OnFoldingHighlightChanged();
  }

  protected virtual void OnFoldingHighlightChanged() {
    if (FoldingHighlightChanged != null)
      FoldingHighlightChanged(this, EventArgs.Empty);
  }

  /// <summary>
  /// Exapnds folded block
  /// </summary>
  /// <param name="iLine">Start line</param>
  public virtual void ExpandFoldedBlock(int iLine) {
    if (iLine < 0 || iLine >= lines.Count)
      throw new ArgumentOutOfRangeException("Line index out of range");
    //find all hidden lines afetr iLine
    int end = iLine;
    for (; end < LinesCount - 1; end++) {
      if (LineInfos[end + 1].VisibleState != VisibleState.Hidden)
        break;
    }

    ExpandBlock(iLine, end);

    FoldedBlocks.Remove(this[iLine].UniqueId);//remove folded state for this line
    AdjustFolding();
  }

  /// <summary>
  /// Collapse folding blocks using FoldedBlocks dictionary.
  /// </summary>
  public virtual void AdjustFolding() {
    //collapse folded blocks
    for (int iLine = 0; iLine < LinesCount; iLine++)
      if (LineInfos[iLine].VisibleState == VisibleState.Visible)
        if (FoldedBlocks.ContainsKey(this[iLine].UniqueId))
          CollapseFoldingBlock(iLine);
  }

  /// <summary>
  /// Expand collapsed block
  /// </summary>
  public virtual void ExpandBlock(int fromLine, int toLine) {
    int from = Math.Min(fromLine, toLine);
    int to = Math.Max(fromLine, toLine);
    for (int i = from; i <= to; i++)
      SetVisibleState(i, VisibleState.Visible);
    needRecalc = true;

    Invalidate();
    OnVisibleRangeChanged();
  }

  /// <summary>
  /// Expand collapsed block
  /// </summary>
  /// <param name="iLine">Any line inside collapsed block</param>
  public void ExpandBlock(int iLine) {
    if (LineInfos[iLine].VisibleState == VisibleState.Visible)
      return;

    for (int i = iLine; i < LinesCount; i++)
      if (LineInfos[i].VisibleState == VisibleState.Visible)
        break;
      else {
        SetVisibleState(i, VisibleState.Visible);
        needRecalc = true;
      }

    for (int i = iLine - 1; i >= 0; i--)
      if (LineInfos[i].VisibleState == VisibleState.Visible)
        break;
      else {
        SetVisibleState(i, VisibleState.Visible);
        needRecalc = true;
      }

    Invalidate();
    OnVisibleRangeChanged();
  }

  /// <summary>
  /// Collapses all folding blocks
  /// </summary>
  public virtual void CollapseAllFoldingBlocks() {
    for (int i = 0; i < LinesCount; i++)
      if (lines.LineHasFoldingStartMarker(i)) {
        int iFinish = FindEndOfFoldingBlock(i);
        if (iFinish >= 0) {
          CollapseBlock(i, iFinish);
          i = iFinish;
        }
      }

    OnVisibleRangeChanged();
    UpdateScrollbars();
  }

  /// <summary>
  /// Exapnds all folded blocks
  /// </summary>
  public virtual void ExpandAllFoldingBlocks() {
    for (int i = 0; i < LinesCount; i++)
      SetVisibleState(i, VisibleState.Visible);

    FoldedBlocks.Clear();

    OnVisibleRangeChanged();
    Invalidate();
    UpdateScrollbars();
  }

  /// <summary>
  /// Collapses folding block
  /// </summary>
  /// <param name="iLine">Start folding line</param>
  public virtual void CollapseFoldingBlock(int iLine) {
    if (iLine < 0 || iLine >= lines.Count)
      throw new ArgumentOutOfRangeException("Line index out of range");
    if (string.IsNullOrEmpty(lines[iLine].FoldingStartMarker))
      throw new ArgumentOutOfRangeException("This line is not folding start line");
    //find end of block
    int i = FindEndOfFoldingBlock(iLine);
    //collapse
    if (i >= 0) {
      CollapseBlock(iLine, i);
      var id = this[iLine].UniqueId;
      FoldedBlocks[id] = id; //add folded state for line
    }
  }

  private int FindEndOfFoldingBlock(int iStartLine) {
    return FindEndOfFoldingBlock(iStartLine, int.MaxValue);
  }

  protected virtual int FindEndOfFoldingBlock(int iStartLine, int maxLines) {
    //find end of block
    int i;
    string marker = lines[iStartLine].FoldingStartMarker;
    var stack = new Stack<string>();

    switch (FindEndOfFoldingBlockStrategy) {
      case FindEndOfFoldingBlockStrategy.Strategy1:
        for (i = iStartLine /*+1*/; i < LinesCount; i++) {
          if (lines.LineHasFoldingStartMarker(i))
            stack.Push(lines[i].FoldingStartMarker);

          if (lines.LineHasFoldingEndMarker(i)) {
            string m = lines[i].FoldingEndMarker;
            while (stack.Count > 0 && stack.Pop() != m) ;
            if (stack.Count == 0)
              return i;
          }

          maxLines--;
          if (maxLines < 0)
            return i;
        }
        break;

      case FindEndOfFoldingBlockStrategy.Strategy2:
        for (i = iStartLine /*+1*/; i < LinesCount; i++) {
          if (lines.LineHasFoldingEndMarker(i)) {
            string m = lines[i].FoldingEndMarker;
            while (stack.Count > 0 && stack.Pop() != m) ;
            if (stack.Count == 0)
              return i;
          }

          if (lines.LineHasFoldingStartMarker(i))
            stack.Push(lines[i].FoldingStartMarker);

          maxLines--;
          if (maxLines < 0)
            return i;
        }
        break;
    }

    //return -1;
    return LinesCount - 1;
  }

  /// <summary>
  /// Start foilding marker for the line
  /// </summary>
  public string GetLineFoldingStartMarker(int iLine) {
    if (lines.LineHasFoldingStartMarker(iLine))
      return lines[iLine].FoldingStartMarker;
    return null;
  }

  /// <summary>
  /// End foilding marker for the line
  /// </summary>
  public string GetLineFoldingEndMarker(int iLine) {
    if (lines.LineHasFoldingEndMarker(iLine))
      return lines[iLine].FoldingEndMarker;
    return null;
  }

  protected virtual void RecalcFoldingLines() {
    if (!needRecalcFoldingLines)
      return;
    needRecalcFoldingLines = false;
    if (!ShowFoldingLines)
      return;

    foldingPairs.Clear();
    //
    Range range = VisibleRange;
    int startLine = Math.Max(range.Start.iLine - maxLinesForFolding, 0);
    int endLine = Math.Min(range.End.iLine + maxLinesForFolding, Math.Max(range.End.iLine, LinesCount - 1));
    var stack = new Stack<int>();
    for (int i = startLine; i <= endLine; i++) {
      bool hasStartMarker = lines.LineHasFoldingStartMarker(i);
      bool hasEndMarker = lines.LineHasFoldingEndMarker(i);

      if (hasEndMarker && hasStartMarker)
        continue;

      if (hasStartMarker) {
        stack.Push(i);
      }
      if (hasEndMarker) {
        string m = lines[i].FoldingEndMarker;
        while (stack.Count > 0) {
          int iStartLine = stack.Pop();
          foldingPairs[iStartLine] = i;
          if (m == lines[iStartLine].FoldingStartMarker)
            break;
        }
      }
    }

    while (stack.Count > 0)
      foldingPairs[stack.Pop()] = endLine + 1;
  }

  /// <summary>
  /// Collapse text block
  /// </summary>
  public virtual void CollapseBlock(int fromLine, int toLine) {
    int from = Math.Min(fromLine, toLine);
    int to = Math.Max(fromLine, toLine);
    if (from == to)
      return;

    //hide lines
    for (int i = from + 1; i <= to; i++)
      SetVisibleState(i, VisibleState.Hidden);
    SetVisibleState(from, VisibleState.StartOfHiddenBlock);
    Invalidate();

    //Move caret outside
    from = Math.Min(fromLine, toLine);
    to = Math.Max(fromLine, toLine);
    int newLine = FindNextVisibleLine(to);
    if (newLine == to)
      newLine = FindPrevVisibleLine(from);
    Selection.Start = new Place(0, newLine);
    //
    needRecalc = true;
    Invalidate();
    OnVisibleRangeChanged();
  }

  internal int FindNextVisibleLine(int iLine) {
    if (iLine >= lines.Count - 1) return iLine;
    int old = iLine;
    do
      iLine++; while (iLine < lines.Count - 1 && LineInfos[iLine].VisibleState != VisibleState.Visible);

    if (LineInfos[iLine].VisibleState != VisibleState.Visible)
      return old;
    else
      return iLine;
  }

  internal int FindPrevVisibleLine(int iLine) {
    if (iLine <= 0) return iLine;
    int old = iLine;
    do
      iLine--; while (iLine > 0 && LineInfos[iLine].VisibleState != VisibleState.Visible);

    if (LineInfos[iLine].VisibleState != VisibleState.Visible)
      return old;
    else
      return iLine;
  }

  /// <summary>
  /// Set VisibleState of line
  /// </summary>
  public void SetVisibleState(int iLine, VisibleState state) {
    LineInfo li = LineInfos[iLine];
    li.VisibleState = state;
    LineInfos[iLine] = li;
    needRecalc = true;
  }

  /// <summary>
  /// Returns VisibleState of the line
  /// </summary>
  public VisibleState GetVisibleState(int iLine) {
    return LineInfos[iLine].VisibleState;
  }
}
