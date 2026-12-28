namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>
  /// Gets length of given line
  /// </summary>
  /// <param name="iLine">Line index</param>
  /// <returns>Length of line</returns>
  public int GetLineLength(int iLine) {
    if (iLine < 0 || iLine >= lines.Count)
      throw new ArgumentOutOfRangeException("Line index out of range");

    return lines[iLine].Count;
  }

  /// <summary>
  /// Get range of line
  /// </summary>
  /// <param name="iLine">Line index</param>
  public Range GetLine(int iLine) {
    if (iLine < 0 || iLine >= lines.Count)
      throw new ArgumentOutOfRangeException("Line index out of range");

    var sel = new Range(this);
    sel.Start = new Place(0, iLine);
    sel.End = new Place(lines[iLine].Count, iLine);
    return sel;
  }

  /// <summary>
  /// Copy selected text into Clipboard
  /// </summary>
  public virtual void Copy() {
    if (Selection.IsEmpty)
      Selection.Expand();
    if (!Selection.IsEmpty) {
      var data = new DataObject();
      OnCreateClipboardData(data);
      SetClipboard(data);
    }
  }

  /// <summary>
  /// Cut selected text into Clipboard
  /// </summary>
  public virtual void Cut() {
    if (!Selection.IsEmpty) {
      Copy();
      ClearSelected();
    } else
      if (LinesCount == 1) {
        Selection.SelectAll();
        Copy();
        ClearSelected();
      } else {
        //copy
        var data = new DataObject();
        OnCreateClipboardData(data);
        SetClipboard(data);

        //remove current line
        if (Selection.Start.iLine >= 0 && Selection.Start.iLine < LinesCount) {
          int iLine = Selection.Start.iLine;
          RemoveLines(new List<int> { iLine });
          Selection.Start = new Place(0, Math.Max(0, Math.Min(iLine, LinesCount - 1)));
        }
      }
  }

  /// <summary>
  /// Paste text from clipboard into selected position
  /// </summary>
  public virtual void Paste() {
    string text = Clipboard.ContainsText() ? Clipboard.GetText() : null;

    if (Pasting != null) {
      var args = new TextChangingEventArgs {
        Cancel = false,
        InsertingText = text
      };

      Pasting(this, args);

      if (args.Cancel)
        text = string.Empty;
      else
        text = args.InsertingText;
    }

    if (!string.IsNullOrEmpty(text))
      InsertText(text);
  }

  /// <summary>
  /// Select all chars of text
  /// </summary>
  public void SelectAll() {
    Selection.SelectAll();
  }

  /// <summary>
  /// Move caret to end of text
  /// </summary>
  public void GoEnd() {
    if (lines.Count > 0)
      Selection.Start = new Place(lines[lines.Count - 1].Count, lines.Count - 1);
    else
      Selection.Start = new Place(0, 0);

    DoCaretVisible();
  }

  /// <summary>
  /// Move caret to first position
  /// </summary>
  public void GoHome() {
    Selection.Start = new Place(0, 0);

    DoCaretVisible();
    //VerticalScroll.Value = 0;
    //HorizontalScroll.Value = 0;
  }

  /// <summary>
  /// Clear text, styles, history, caches
  /// </summary>
  public virtual void Clear() {
    Selection.BeginUpdate();
    try {
      Selection.SelectAll();
      ClearSelected();
      lines.Manager.ClearHistory();
      Invalidate();
    } finally {
      Selection.EndUpdate();
    }
  }

  /// <summary>
  /// Clears undo and redo stacks
  /// </summary>
  public void ClearUndo() {
    lines.Manager.ClearHistory();
  }

  /// <summary>
  /// Insert text into current selected position
  /// </summary>
  public virtual void InsertText(string text) {
    InsertText(text, true);
  }

  /// <summary>
  /// Insert text into current selected position
  /// </summary>
  /// <param name="text"></param>
  /// <param name="jumpToCaret">Scrolls to the caret after inserting</param>
  public virtual void InsertText(string text, bool jumpToCaret) {
    if (text == null)
      return;
    if (text == "\r")
      text = "\n";

    lines.Manager.BeginAutoUndoCommands();
    try {
      if (!Selection.IsEmpty)
        lines.Manager.ExecuteCommand(new ClearSelectedCommand(TextSource));

      //insert virtual spaces
      if (this.TextSource.Count > 0)
        if (Selection.IsEmpty && Selection.Start.iChar > GetLineLength(Selection.Start.iLine) && VirtualSpace)
          InsertVirtualSpaces();

      lines.Manager.ExecuteCommand(new InsertTextCommand(TextSource, text));
      if (updating <= 0 && jumpToCaret)
        DoCaretVisible();
    } finally {
      lines.Manager.EndAutoUndoCommands();
    }
    //
    Invalidate();
  }

  /// <summary>
  /// Insert text into current selection position (with predefined style)
  /// </summary>
  /// <param name="text"></param>
  /// <param name="style">Style of the inserted text</param>
  public virtual Range InsertText(string text, Style style) {
    return InsertText(text, style, true);
  }

  /// <summary>
  /// Insert text into current selection position (with predefined style)
  /// </summary>
  public virtual Range InsertText(string text, Style style, bool jumpToCaret) {
    if (text == null)
      return null;

    //remember last caret position
    Place last = Selection.Start > Selection.End ? Selection.End : Selection.Start;
    //insert text
    InsertText(text, jumpToCaret);
    //get range
    var range = new Range(this, last, Selection.Start) { ColumnSelectionMode = Selection.ColumnSelectionMode };
    range = range.GetIntersectionWith(Range);
    //set style for range
    range.SetStyle(style);

    return range;
  }

  /// <summary>
  /// Insert text into replaceRange and restore previous selection
  /// </summary>
  public virtual Range InsertTextAndRestoreSelection(Range replaceRange, string text, Style style) {
    if (text == null)
      return null;

    var oldStart = PlaceToPosition(Selection.Start);
    var oldEnd = PlaceToPosition(Selection.End);
    var count = replaceRange.Text.Length;
    var pos = PlaceToPosition(replaceRange.Start);
    //
    Selection.BeginUpdate();
    Selection = replaceRange;
    var range = InsertText(text, style);
    //
    count = range.Text.Length - count;
    Selection.Start = PositionToPlace(oldStart + (oldStart >= pos ? count : 0));
    Selection.End = PositionToPlace(oldEnd + (oldEnd >= pos ? count : 0));
    Selection.EndUpdate();

    return range;
  }

  /// <summary>
  /// Append string to end of the Text
  /// </summary>
  public virtual void AppendText(string text) {
    AppendText(text, null);
  }

  /// <summary>
  /// Append string to end of the Text
  /// </summary>
  public virtual void AppendText(string text, Style style) {
    if (text == null)
      return;

    Selection.ColumnSelectionMode = false;

    Place oldStart = Selection.Start;
    Place oldEnd = Selection.End;

    Selection.BeginUpdate();
    lines.Manager.BeginAutoUndoCommands();
    try {
      if (lines.Count > 0)
        Selection.Start = new Place(lines[lines.Count - 1].Count, lines.Count - 1);
      else
        Selection.Start = new Place(0, 0);

      //remember last caret position
      Place last = Selection.Start;

      lines.Manager.ExecuteCommand(new InsertTextCommand(TextSource, text));

      if (style != null)
        new Range(this, last, Selection.Start).SetStyle(style);
    } finally {
      lines.Manager.EndAutoUndoCommands();
      Selection.Start = oldStart;
      Selection.End = oldEnd;
      Selection.EndUpdate();
    }
    //
    Invalidate();
  }

  protected virtual void InsertChar(char c) {
    lines.Manager.BeginAutoUndoCommands();
    try {
      if (!Selection.IsEmpty)
        lines.Manager.ExecuteCommand(new ClearSelectedCommand(TextSource));

      //insert virtual spaces
      if (Selection.IsEmpty && Selection.Start.iChar > GetLineLength(Selection.Start.iLine) && VirtualSpace)
        InsertVirtualSpaces();

      //insert char
      lines.Manager.ExecuteCommand(new InsertCharCommand(TextSource, c));
    } finally {
      lines.Manager.EndAutoUndoCommands();
    }

    Invalidate();
  }

  private void InsertVirtualSpaces() {
    int lineLength = GetLineLength(Selection.Start.iLine);
    int count = Selection.Start.iChar - lineLength;
    Selection.BeginUpdate();
    try {
      Selection.Start = new Place(lineLength, Selection.Start.iLine);
      lines.Manager.ExecuteCommand(new InsertTextCommand(TextSource, new string(' ', count)));
    } finally {
      Selection.EndUpdate();
    }
  }

  /// <summary>
  /// Deletes selected chars
  /// </summary>
  public virtual void ClearSelected() {
    if (!Selection.IsEmpty) {
      lines.Manager.ExecuteCommand(new ClearSelectedCommand(TextSource));
      Invalidate();
    }
  }

  /// <summary>
  /// Deletes current line(s)
  /// </summary>
  public void ClearCurrentLine() {
    Selection.Expand();

    lines.Manager.ExecuteCommand(new ClearSelectedCommand(TextSource));
    if (Selection.Start.iLine == 0)
      if (!Selection.GoRightThroughFolded()) return;
    if (Selection.Start.iLine > 0)
      lines.Manager.ExecuteCommand(new InsertCharCommand(TextSource, '\b')); //backspace
    Invalidate();
  }

  /// <summary>
  /// Unbookmarks current line
  /// </summary>
  public virtual void UnbookmarkLine(int iLine) {
    bookmarks.Remove(iLine);
  }

  /// <summary>
  /// Moves selected lines down
  /// </summary>
  public virtual void MoveSelectedLinesDown() {
    Range prevSelection = Selection.Clone();
    Selection.Expand();
    if (!Selection.ReadOnly) {
      int iLine = Selection.Start.iLine;
      if (Selection.End.iLine >= LinesCount - 1) {
        Selection = prevSelection;
        return;
      }
      string text = SelectedText;
      var temp = new List<int>();
      for (int i = Selection.Start.iLine; i <= Selection.End.iLine; i++)
        temp.Add(i);
      RemoveLines(temp);
      Selection.Start = new Place(GetLineLength(iLine), iLine);
      SelectedText = "\n" + text;
      Selection.Start = new Place(prevSelection.Start.iChar, prevSelection.Start.iLine + 1);
      Selection.End = new Place(prevSelection.End.iChar, prevSelection.End.iLine + 1);
    } else
      Selection = prevSelection;
  }

  /// <summary>
  /// Moves selected lines up
  /// </summary>
  public virtual void MoveSelectedLinesUp() {
    Range prevSelection = Selection.Clone();
    Selection.Expand();
    if (!Selection.ReadOnly) {
      int iLine = Selection.Start.iLine;
      if (iLine == 0) {
        Selection = prevSelection;
        return;
      }
      string text = SelectedText;
      var temp = new List<int>();
      for (int i = Selection.Start.iLine; i <= Selection.End.iLine; i++)
        temp.Add(i);
      RemoveLines(temp);
      Selection.Start = new Place(0, iLine - 1);
      SelectedText = text + "\n";
      Selection.Start = new Place(prevSelection.Start.iChar, prevSelection.Start.iLine - 1);
      Selection.End = new Place(prevSelection.End.iChar, prevSelection.End.iLine - 1);
    } else
      Selection = prevSelection;
  }

  private void GoHome(bool shift) {
    Selection.BeginUpdate();
    try {
      int iLine = Selection.Start.iLine;
      int spaces = this[iLine].StartSpacesCount;
      if (Selection.Start.iChar <= spaces)
        Selection.GoHome(shift);
      else {
        Selection.GoHome(shift);
        for (int i = 0; i < spaces; i++)
          Selection.GoRight(shift);
      }
    } finally {
      Selection.EndUpdate();
    }
  }

  /// <summary>
  /// Convert selected text to upper case
  /// </summary>
  public virtual void UpperCase() {
    Range old = Selection.Clone();
    SelectedText = SelectedText.ToUpper();
    Selection.Start = old.Start;
    Selection.End = old.End;
  }

  /// <summary>
  /// Convert selected text to lower case
  /// </summary>
  public virtual void LowerCase() {
    Range old = Selection.Clone();
    SelectedText = SelectedText.ToLower();
    Selection.Start = old.Start;
    Selection.End = old.End;
  }

  /// <summary>
  /// Convert selected text to title case
  /// </summary>
  public virtual void TitleCase() {
    Range old = Selection.Clone();
    SelectedText = Thread.CurrentThread.CurrentCulture.TextInfo.ToTitleCase(SelectedText.ToLower());
    Selection.Start = old.Start;
    Selection.End = old.End;
  }

  /// <summary>
  /// Convert selected text to sentence case
  /// </summary>
  public virtual void SentenceCase() {
    Range old = Selection.Clone();
    var lowerCase = SelectedText.ToLower();
    var r = new Regex(@"(^\S)|[\.\?!:]\s+(\S)", RegexOptions.ExplicitCapture);
    SelectedText = r.Replace(lowerCase, s => s.Value.ToUpper());
    Selection.Start = old.Start;
    Selection.End = old.End;
  }

  /// <summary>
  /// Undo last operation
  /// </summary>
  public virtual void Undo() {
    lines.Manager.Undo();
    DoCaretVisible();
    Invalidate();
  }

  /// <summary>
  /// Redo
  /// </summary>
  public virtual void Redo() {
    lines.Manager.Redo();
    DoCaretVisible();
    Invalidate();
  }

  private void MarkLinesAsChanged(Range range) {
    for (int iLine = range.Start.iLine; iLine <= range.End.iLine; iLine++)
      if (iLine >= 0 && iLine < lines.Count)
        lines[iLine].IsChanged = true;
  }

  /// <summary>
  /// Get range of text
  /// </summary>
  /// <param name="fromPos">Absolute start position</param>
  /// <param name="toPos">Absolute finish position</param>
  /// <returns>Range</returns>
  public Range GetRange(int fromPos, int toPos) {
    var sel = new Range(this);
    sel.Start = PositionToPlace(fromPos);
    sel.End = PositionToPlace(toPos);
    return sel;
  }

  /// <summary>
  /// Get range of text
  /// </summary>
  /// <param name="fromPlace">Line and char position</param>
  /// <param name="toPlace">Line and char position</param>
  /// <returns>Range</returns>
  public Range GetRange(Place fromPlace, Place toPlace) {
    return new Range(this, fromPlace, toPlace);
  }

  /// <summary>
  /// Finds ranges for given regex pattern
  /// </summary>
  /// <param name="regexPattern">Regex pattern</param>
  /// <returns>Enumeration of ranges</returns>
  public IEnumerable<Range> GetRanges(string regexPattern) {
    var range = new Range(this);
    range.SelectAll();
    //
    foreach (Range r in range.GetRanges(regexPattern, RegexOptions.None))
      yield return r;
  }

  /// <summary>
  /// Finds ranges for given regex pattern
  /// </summary>
  /// <param name="regexPattern">Regex pattern</param>
  /// <param name="options">Regex options</param>
  /// <returns>Enumeration of ranges</returns>
  public IEnumerable<Range> GetRanges(string regexPattern, RegexOptions options) {
    var range = new Range(this);
    range.SelectAll();
    //
    foreach (Range r in range.GetRanges(regexPattern, options))
      yield return r;
  }

  /// <summary>
  /// Get text of given line
  /// </summary>
  /// <param name="iLine">Line index</param>
  /// <returns>Text</returns>
  public string GetLineText(int iLine) {
    if (iLine < 0 || iLine >= lines.Count)
      throw new ArgumentOutOfRangeException("Line index out of range");
    var sb = new StringBuilder(lines[iLine].Count);
    foreach (Char c in lines[iLine])
      sb.Append(c.c);
    return sb.ToString();
  }

  /// <summary>
  /// Begins AutoUndo block.
  /// All changes of text between BeginAutoUndo() and EndAutoUndo() will be canceled in one operation Undo.
  /// </summary>
  public void BeginAutoUndo() {
    lines.Manager.BeginAutoUndoCommands();
  }

  /// <summary>
  /// Ends AutoUndo block.
  /// All changes of text between BeginAutoUndo() and EndAutoUndo() will be canceled in one operation Undo.
  /// </summary>
  public void EndAutoUndo() {
    lines.Manager.EndAutoUndoCommands();
  }

  /// <summary>
  /// Selectes next fragment for given regex.
  /// </summary>
  public bool SelectNext(string regexPattern, bool backward = false, RegexOptions options = RegexOptions.None) {
    var sel = Selection.Clone();
    sel.Normalize();
    var range1 = backward ? new Range(this, Range.Start, sel.Start) : new Range(this, sel.End, Range.End);

    Range res = null;
    foreach (var r in range1.GetRanges(regexPattern, options)) {
      res = r;
      if (!backward) break;
    }

    if (res == null) return false;
    Selection = res;
    Invalidate();
    return true;
  }

  /// <summary>
  /// Set current line number and make it visible
  /// </summary>
  /// <param name="lineNumberToSelect"></param>
  public void SetSelectedLine(int lineNumberToSelect) {
    var line = Math.Min(LinesCount - 1, Math.Max(0, lineNumberToSelect - 1));
    Selection = new Range(this, 0, line, 0, line);
    DoSelectionVisible();
  }

  /// <summary>
  /// Search lines by regex pattern
  /// </summary>
  public List<int> FindLines(string searchPattern, RegexOptions options) {
    var iLines = new List<int>();
    foreach (Range r in Range.GetRangesByLines(searchPattern, options))
      iLines.Add(r.Start.iLine);

    return iLines;
  }

  /// <summary>
  /// Removes given lines
  /// </summary>
  public void RemoveLines(List<int> iLines) {
    TextSource.Manager.ExecuteCommand(new RemoveLinesCommand(TextSource, iLines));
    if (iLines.Count > 0)
      IsChanged = true;
    if (LinesCount == 0)
      Text = "";
    NeedRecalc();
    Invalidate();
  }

}
