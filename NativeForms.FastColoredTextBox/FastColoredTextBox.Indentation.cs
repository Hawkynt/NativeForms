namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>
  /// Insert/remove comment prefix into selected lines
  /// </summary>
  public void CommentSelected() {
    CommentSelected(CommentPrefix);
  }

  /// <summary>
  /// Insert/remove comment prefix into selected lines
  /// </summary>
  public virtual void CommentSelected(string commentPrefix) {
    if (string.IsNullOrEmpty(commentPrefix))
      return;
    Selection.Normalize();
    bool isCommented = lines[Selection.Start.iLine].Text.TrimStart().StartsWith(commentPrefix);
    if (isCommented)
      RemoveLinePrefix(commentPrefix);
    else
      InsertLinePrefix(commentPrefix);
  }

  /// <summary>
  /// Do AutoIndentChars
  /// </summary>
  public void DoAutoIndentChars(int iLine) {
    var patterns = AutoIndentCharsPatterns.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

    foreach (var pattern in patterns) {
      var m = Regex.Match(this[iLine].Text, pattern);
      if (m.Success) {
        DoAutoIndentChars(iLine, new Regex(pattern));
        break;
      }
    }
  }

  protected void DoAutoIndentChars(int iLine, Regex regex) {
    var oldSel = Selection.Clone();

    var captures = new SortedDictionary<int, CaptureCollection>();
    var texts = new SortedDictionary<int, string>();
    var maxCapturesCount = 0;

    var spaces = this[iLine].StartSpacesCount;

    for (var i = iLine; i >= 0; i--) {
      if (spaces != this[i].StartSpacesCount)
        break;

      var text = this[i].Text;
      var m = regex.Match(text);
      if (m.Success) {
        captures[i] = m.Groups["range"].Captures;
        texts[i] = text;

        if (captures[i].Count > maxCapturesCount)
          maxCapturesCount = captures[i].Count;
      } else
        break;
    }

    for (var i = iLine + 1; i < LinesCount; i++) {
      if (spaces != this[i].StartSpacesCount)
        break;

      var text = this[i].Text;
      var m = regex.Match(text);
      if (m.Success) {
        captures[i] = m.Groups["range"].Captures;
        texts[i] = text;

        if (captures[i].Count > maxCapturesCount)
          maxCapturesCount = captures[i].Count;
      } else
        break;
    }

    var changed = new Dictionary<int, bool>();
    var was = false;

    for (int iCapture = maxCapturesCount - 1; iCapture >= 0; iCapture--) {
      //find max dist
      var maxDist = 0;
      foreach (var i in captures.Keys) {
        var caps = captures[i];
        if (caps.Count <= iCapture)
          continue;
        var dist = 0;
        var cap = caps[iCapture];

        var index = cap.Index;

        var text = texts[i];
        while (index > 0 && text[index - 1] == ' ') index--;

        if (iCapture == 0)
          dist = index;
        else
          dist = index - caps[iCapture - 1].Index - 1;

        if (dist > maxDist)
          maxDist = dist;
      }

      //insert whitespaces
      foreach (var i in new List<int>(texts.Keys)) {
        if (captures[i].Count <= iCapture)
          continue;

        var dist = 0;
        var cap = captures[i][iCapture];

        if (iCapture == 0)
          dist = cap.Index;
        else
          dist = cap.Index - captures[i][iCapture - 1].Index - 1;

        var addSpaces = maxDist - dist + 1;//+1 because min space count is 1

        if (addSpaces == 0)
          continue;

        if (oldSel.Start.iLine == i && oldSel.Start.iChar > cap.Index)
          oldSel.Start = new Place(oldSel.Start.iChar + addSpaces, i);

        if (addSpaces > 0)
          texts[i] = texts[i].Insert(cap.Index, new string(' ', addSpaces));
        else
          texts[i] = texts[i].Remove(cap.Index + addSpaces, -addSpaces);

        changed[i] = true;
        was = true;
      }
    }

    //insert text
    if (was) {
      Selection.BeginUpdate();
      BeginAutoUndo();
      BeginUpdate();

      TextSource.Manager.ExecuteCommand(new SelectCommand(TextSource));

      foreach (var i in texts.Keys)
        if (changed.ContainsKey(i)) {
          Selection = new Range(this, 0, i, this[i].Count, i);
          if (!Selection.ReadOnly)
            InsertText(texts[i]);
        }

      Selection = oldSel;

      EndUpdate();
      EndAutoUndo();
      Selection.EndUpdate();
    }
  }

  public virtual void DoAutoIndentIfNeed() {
    if (Selection.ColumnSelectionMode)
      return;
    if (AutoIndent) {
      DoCaretVisible();
      int needSpaces = CalcAutoIndent(Selection.Start.iLine);
      if (this[Selection.Start.iLine].AutoIndentSpacesNeededCount != needSpaces) {
        DoAutoIndent(Selection.Start.iLine);
        this[Selection.Start.iLine].AutoIndentSpacesNeededCount = needSpaces;
      }
    }
  }

  private void RemoveSpacesAfterCaret() {
    if (!Selection.IsEmpty)
      return;
    Place end = Selection.Start;
    while (Selection.CharAfterStart == ' ')
      Selection.GoRight(true);
    ClearSelected();
  }

  /// <summary>
  /// Inserts autoindent's spaces in the line
  /// </summary>
  public virtual void DoAutoIndent(int iLine) {
    if (Selection.ColumnSelectionMode)
      return;
    Place oldStart = Selection.Start;
    //
    int needSpaces = CalcAutoIndent(iLine);
    //
    int spaces = lines[iLine].StartSpacesCount;
    int needToInsert = needSpaces - spaces;
    if (needToInsert < 0)
      needToInsert = -Math.Min(-needToInsert, spaces);
    //insert start spaces
    if (needToInsert == 0)
      return;
    Selection.Start = new Place(0, iLine);
    if (needToInsert > 0)
      InsertText(new String(' ', needToInsert));
    else {
      Selection.Start = new Place(0, iLine);
      Selection.End = new Place(-needToInsert, iLine);
      ClearSelected();
    }

    Selection.Start = new Place(Math.Min(lines[iLine].Count, Math.Max(0, oldStart.iChar + needToInsert)), iLine);
  }

  /// <summary>
  /// Returns needed start space count for the line
  /// </summary>
  public virtual int CalcAutoIndent(int iLine) {
    if (iLine < 0 || iLine >= LinesCount) return 0;

    EventHandler<AutoIndentEventArgs> calculator = AutoIndentNeeded;
    if (calculator == null)
      if (Language != Language.Custom && SyntaxHighlighter != null)
        calculator = SyntaxHighlighter.AutoIndentNeeded;
      else
        calculator = CalcAutoIndentShiftByCodeFolding;

    int needSpaces = 0;

    var stack = new Stack<AutoIndentEventArgs>();
    //calc indent for previous lines, find stable line
    int i;
    for (i = iLine - 1; i >= 0; i--) {
      var args = new AutoIndentEventArgs(i, lines[i].Text, i > 0 ? lines[i - 1].Text : "", TabLength, 0);
      calculator(this, args);
      stack.Push(args);
      if (args.Shift == 0 && args.AbsoluteIndentation == 0 && args.LineText.Trim() != "")
        break;
    }
    int indent = lines[i >= 0 ? i : 0].StartSpacesCount;
    while (stack.Count != 0) {
      var arg = stack.Pop();
      if (arg.AbsoluteIndentation != 0)
        indent = arg.AbsoluteIndentation + arg.ShiftNextLines;
      else
        indent += arg.ShiftNextLines;
    }
    //clalc shift for current line
    var a = new AutoIndentEventArgs(iLine, lines[iLine].Text, iLine > 0 ? lines[iLine - 1].Text : "", TabLength, indent);
    calculator(this, a);
    needSpaces = a.AbsoluteIndentation + a.Shift;

    return needSpaces;
  }

  protected int GetMinStartSpacesCount(int fromLine, int toLine) {
    if (fromLine > toLine)
      return 0;

    int result = int.MaxValue;
    for (int i = fromLine; i <= toLine; i++) {
      int count = lines[i].StartSpacesCount;
      if (count < result)
        result = count;
    }

    return result;
  }

  protected int GetMaxStartSpacesCount(int fromLine, int toLine) {
    if (fromLine > toLine)
      return 0;

    int result = 0;
    for (int i = fromLine; i <= toLine; i++) {
      int count = lines[i].StartSpacesCount;
      if (count > result)
        result = count;
    }

    return result;
  }

  /// <summary>
  /// Insert TAB into front of seletcted lines.
  /// </summary>
  public virtual void IncreaseIndent() {
    if (Selection.Start == Selection.End) {
      if (!Selection.ReadOnly) {
        Selection.Start = new Place(this[Selection.Start.iLine].StartSpacesCount, Selection.Start.iLine);
        //insert tab as spaces
        int spaces = TabLength - (Selection.Start.iChar % TabLength);
        //replace mode? select forward chars
        if (IsReplaceMode) {
          for (int i = 0; i < spaces; i++)
            Selection.GoRight(true);
          Selection.Inverse();
        }

        InsertText(new String(' ', spaces));
      }
      return;
    }

    bool carretAtEnd = (Selection.Start > Selection.End) && !Selection.ColumnSelectionMode;

    int startChar = 0; // Only move selection when in 'ColumnSelectionMode'
    if (Selection.ColumnSelectionMode)
      startChar = Math.Min(Selection.End.iChar, Selection.Start.iChar);

    BeginUpdate();
    Selection.BeginUpdate();
    lines.Manager.BeginAutoUndoCommands();

    var old = Selection.Clone();
    lines.Manager.ExecuteCommand(new SelectCommand(TextSource));//remember selection

    //
    Selection.Normalize();
    Range currentSelection = this.Selection.Clone();
    int from = Selection.Start.iLine;
    int to = Selection.End.iLine;

    if (!Selection.ColumnSelectionMode)
      if (Selection.End.iChar == 0) to--;

    for (int i = from; i <= to; i++) {
      if (lines[i].Count == 0) continue;
      Selection.Start = new Place(startChar, i);
      lines.Manager.ExecuteCommand(new InsertTextCommand(TextSource, new String(' ', TabLength)));
    }

    // Restore selection
    if (Selection.ColumnSelectionMode == false) {
      int newSelectionStartCharacterIndex = currentSelection.Start.iChar + this.TabLength;
      int newSelectionEndCharacterIndex = currentSelection.End.iChar + (currentSelection.End.iLine == to ? this.TabLength : 0);
      this.Selection.Start = new Place(newSelectionStartCharacterIndex, currentSelection.Start.iLine);
      this.Selection.End = new Place(newSelectionEndCharacterIndex, currentSelection.End.iLine);
    } else {
      Selection = old;
    }
    lines.Manager.EndAutoUndoCommands();

    if (carretAtEnd)
      Selection.Inverse();

    needRecalc = true;
    Selection.EndUpdate();
    EndUpdate();
    Invalidate();
  }

  /// <summary>
  /// Remove TAB from front of seletcted lines.
  /// </summary>
  public virtual void DecreaseIndent() {
    if (Selection.Start.iLine == Selection.End.iLine) {
      DecreaseIndentOfSingleLine();
      return;
    }

    int startCharIndex = 0;
    if (Selection.ColumnSelectionMode)
      startCharIndex = Math.Min(Selection.End.iChar, Selection.Start.iChar);

    BeginUpdate();
    Selection.BeginUpdate();
    lines.Manager.BeginAutoUndoCommands();
    var old = Selection.Clone();
    lines.Manager.ExecuteCommand(new SelectCommand(TextSource));//remember selection

    // Remember current selection infos
    Range currentSelection = this.Selection.Clone();
    Selection.Normalize();
    int from = Selection.Start.iLine;
    int to = Selection.End.iLine;

    if (!Selection.ColumnSelectionMode)
      if (Selection.End.iChar == 0) to--;

    int numberOfDeletedWhitespacesOfFirstLine = 0;
    int numberOfDeletetWhitespacesOfLastLine = 0;

    for (int i = from; i <= to; i++) {
      if (startCharIndex > lines[i].Count)
        continue;
      // Select first characters from the line
      int endIndex = Math.Min(this.lines[i].Count, startCharIndex + this.TabLength);
      string wasteText = this.lines[i].Text.Substring(startCharIndex, endIndex - startCharIndex);

      // Only select the first whitespace characters
      endIndex = Math.Min(endIndex, startCharIndex + wasteText.Length - wasteText.TrimStart().Length);

      // Select the characters to remove
      this.Selection = new Range(this, new Place(startCharIndex, i), new Place(endIndex, i));

      // Remember characters to remove for first and last line
      int numberOfWhitespacesToRemove = endIndex - startCharIndex;
      if (i == currentSelection.Start.iLine) {
        numberOfDeletedWhitespacesOfFirstLine = numberOfWhitespacesToRemove;
      }
      if (i == currentSelection.End.iLine) {
        numberOfDeletetWhitespacesOfLastLine = numberOfWhitespacesToRemove;
      }

      // Remove marked/selected whitespace characters
      if (!Selection.IsEmpty)
        this.ClearSelected();
    }

    // Restore selection
    if (Selection.ColumnSelectionMode == false) {
      int newSelectionStartCharacterIndex = Math.Max(0, currentSelection.Start.iChar - numberOfDeletedWhitespacesOfFirstLine);
      int newSelectionEndCharacterIndex = Math.Max(0, currentSelection.End.iChar - numberOfDeletetWhitespacesOfLastLine);
      this.Selection.Start = new Place(newSelectionStartCharacterIndex, currentSelection.Start.iLine);
      this.Selection.End = new Place(newSelectionEndCharacterIndex, currentSelection.End.iLine);
    } else {
      Selection = old;
    }
    lines.Manager.EndAutoUndoCommands();

    needRecalc = true;
    Selection.EndUpdate();
    EndUpdate();
    Invalidate();
  }

  /// <summary>
  /// Remove TAB in front of the caret ot the selected line.
  /// </summary>
  protected virtual void DecreaseIndentOfSingleLine() {
    if (this.Selection.Start.iLine != this.Selection.End.iLine)
      return;

    // Remeber current selection infos
    Range currentSelection = this.Selection.Clone();
    int currentLineIndex = this.Selection.Start.iLine;
    int currentLeftSelectionStartIndex = Math.Min(this.Selection.Start.iChar, this.Selection.End.iChar);

    // Determine number of whitespaces to remove
    string lineText = this.lines[currentLineIndex].Text;
    Match whitespacesLeftOfSelectionStartMatch = new Regex(@"\s*", RegexOptions.RightToLeft).Match(lineText, currentLeftSelectionStartIndex);
    int leftOffset = whitespacesLeftOfSelectionStartMatch.Index;
    int countOfWhitespaces = whitespacesLeftOfSelectionStartMatch.Length;
    int numberOfCharactersToRemove = 0;
    if (countOfWhitespaces > 0) {
      int remainder = (this.TabLength > 0)
          ? currentLeftSelectionStartIndex % this.TabLength
          : 0;
      numberOfCharactersToRemove = (remainder != 0)
          ? Math.Min(remainder, countOfWhitespaces)
          : Math.Min(this.TabLength, countOfWhitespaces);
    }

    // Remove whitespaces if available
    if (numberOfCharactersToRemove > 0) {
      // Start selection update
      this.BeginUpdate();
      this.Selection.BeginUpdate();
      lines.Manager.BeginAutoUndoCommands();
      lines.Manager.ExecuteCommand(new SelectCommand(TextSource));//remember selection

      // Remove whitespaces
      this.Selection.Start = new Place(leftOffset, currentLineIndex);
      this.Selection.End = new Place(leftOffset + numberOfCharactersToRemove, currentLineIndex);
      ClearSelected();

      // Restore selection
      int newSelectionStartCharacterIndex = currentSelection.Start.iChar - numberOfCharactersToRemove;
      int newSelectionEndCharacterIndex = currentSelection.End.iChar - numberOfCharactersToRemove;
      this.Selection.Start = new Place(newSelectionStartCharacterIndex, currentLineIndex);
      this.Selection.End = new Place(newSelectionEndCharacterIndex, currentLineIndex);

      lines.Manager.ExecuteCommand(new SelectCommand(TextSource));//remember selection
                                                                  // End selection update
      lines.Manager.EndAutoUndoCommands();
      this.Selection.EndUpdate();
      this.EndUpdate();
    }

    Invalidate();
  }

  /// <summary>
  /// Insert autoindents into selected lines
  /// </summary>
  public virtual void DoAutoIndent() {
    if (Selection.ColumnSelectionMode)
      return;
    Range r = Selection.Clone();
    r.Normalize();
    //
    BeginUpdate();
    Selection.BeginUpdate();
    lines.Manager.BeginAutoUndoCommands();
    //
    for (int i = r.Start.iLine; i <= r.End.iLine; i++)
      DoAutoIndent(i);
    //
    lines.Manager.EndAutoUndoCommands();
    Selection.Start = r.Start;
    Selection.End = r.End;
    Selection.Expand();
    //
    Selection.EndUpdate();
    EndUpdate();
  }

  /// <summary>
  /// Insert prefix into front of seletcted lines
  /// </summary>
  public virtual void InsertLinePrefix(string prefix) {
    Range old = Selection.Clone();
    int from = Math.Min(Selection.Start.iLine, Selection.End.iLine);
    int to = Math.Max(Selection.Start.iLine, Selection.End.iLine);
    BeginUpdate();
    Selection.BeginUpdate();
    lines.Manager.BeginAutoUndoCommands();
    lines.Manager.ExecuteCommand(new SelectCommand(TextSource));
    int spaces = GetMinStartSpacesCount(from, to);
    for (int i = from; i <= to; i++) {
      Selection.Start = new Place(spaces, i);
      lines.Manager.ExecuteCommand(new InsertTextCommand(TextSource, prefix));
    }
    Selection.Start = new Place(0, from);
    Selection.End = new Place(lines[to].Count, to);
    needRecalc = true;
    lines.Manager.EndAutoUndoCommands();
    Selection.EndUpdate();
    EndUpdate();
    Invalidate();
  }

  /// <summary>
  /// Remove prefix from front of selected lines
  /// This method ignores forward spaces of the line
  /// </summary>
  public virtual void RemoveLinePrefix(string prefix) {
    Range old = Selection.Clone();
    int from = Math.Min(Selection.Start.iLine, Selection.End.iLine);
    int to = Math.Max(Selection.Start.iLine, Selection.End.iLine);
    BeginUpdate();
    Selection.BeginUpdate();
    lines.Manager.BeginAutoUndoCommands();
    lines.Manager.ExecuteCommand(new SelectCommand(TextSource));
    for (int i = from; i <= to; i++) {
      string text = lines[i].Text;
      string trimmedText = text.TrimStart();
      if (trimmedText.StartsWith(prefix)) {
        int spaces = text.Length - trimmedText.Length;
        Selection.Start = new Place(spaces, i);
        Selection.End = new Place(spaces + prefix.Length, i);
        ClearSelected();
      }
    }
    Selection.Start = new Place(0, from);
    Selection.End = new Place(lines[to].Count, to);
    needRecalc = true;
    lines.Manager.EndAutoUndoCommands();
    Selection.EndUpdate();
    EndUpdate();
  }
}
