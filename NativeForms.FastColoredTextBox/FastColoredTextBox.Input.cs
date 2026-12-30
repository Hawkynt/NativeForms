namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  protected virtual void OnToolTip() {
    if (ToolTip == null)
      return;
    if (ToolTipNeeded == null)
      return;

    //get place under mouse
    Place place = PointToPlace(lastMouseCoord);

    //check distance
    Point p = PlaceToPoint(place);
    if (Math.Abs(p.X - lastMouseCoord.X) > CharWidth * 2 ||
        Math.Abs(p.Y - lastMouseCoord.Y) > CharHeight * 2)
      return;
    //get word under mouse
    var r = new Range(this, place, place);
    string hoveredWord = r.GetFragment("[a-zA-Z]").Text;
    //event handler
    var ea = new ToolTipNeededEventArgs(place, hoveredWord);
    ToolTipNeeded(this, ea);

    if (ea.ToolTipText != null) {
      //show tooltip
      ToolTip.ToolTipTitle = ea.ToolTipTitle;
      ToolTip.ToolTipIcon = ea.ToolTipIcon;
      //ToolTip.SetToolTip(this, ea.ToolTipText);
      ToolTip.Show(ea.ToolTipText, this, new Point(lastMouseCoord.X, lastMouseCoord.Y + CharHeight));
    }
  }

  public void AddVisualMarker(VisualMarker marker) {
    visibleMarkers.Add(marker);
  }

  /// <summary>Adds the marker of a line; the previous paint's is taken again when it is the same.</summary>
  internal void AddFoldingMarker(FoldingMarkerKind kind, int iLine, Rectangle rectangle) {
    var index = visibleMarkers.Count;
    if (index < previousMarkers.Count) {
      var known = previousMarkers[index];
      if (known.rectangle == rectangle && kind switch {
        FoldingMarkerKind.Collapse => known is CollapseFoldingMarker c && c.iLine == iLine,
        FoldingMarkerKind.Expand => known is ExpandFoldingMarker x && x.iLine == iLine,
        _ => known is FoldedAreaMarker f && f.iLine == iLine,
      }) {
        AddVisualMarker(known);
        return;
      }
    }

    AddVisualMarker(kind switch {
      FoldingMarkerKind.Collapse => new CollapseFoldingMarker(iLine, rectangle),
      FoldingMarkerKind.Expand => new ExpandFoldingMarker(iLine, rectangle),
      _ => new FoldedAreaMarker(iLine, rectangle),
    });
  }

  /// <summary>Adds the marker of a style's range; the previous paint's is taken again when it is the same.</summary>
  internal void AddStyleMarker(Rectangle rectangle, Style style, Action<FastColoredTextBox, StyleVisualMarker> add) {
    var index = visibleMarkers.Count;
    var known = index < previousMarkers.Count ? previousMarkers[index] as StyleVisualMarker : null;
    add(this, known?.Style == style && known.rectangle == rectangle ? known : new StyleVisualMarker(rectangle, style));
  }

  /// <summary>
  /// Shows find dialog
  /// </summary>
  public virtual void ShowFindDialog() {
    ShowFindDialog(null);
  }

  /// <summary>
  /// Shows find dialog
  /// </summary>
  public virtual void ShowFindDialog(string findText) {
    if (findForm == null)
      findForm = new FindForm(this);

    if (findText != null)
      findForm.tbFind.Text = findText;
    else if (!Selection.IsEmpty && Selection.Start.iLine == Selection.End.iLine)
      findForm.tbFind.Text = Selection.Text;

    findForm.tbFind.SelectAll();
    findForm.Show();
    findForm.Focus();
  }

  /// <summary>
  /// Shows replace dialog
  /// </summary>
  public virtual void ShowReplaceDialog() {
    ShowReplaceDialog(null);
  }

  /// <summary>
  /// Shows replace dialog
  /// </summary>
  public virtual void ShowReplaceDialog(string findText) {
    if (ReadOnly)
      return;
    if (replaceForm == null)
      replaceForm = new ReplaceForm(this);

    if (findText != null)
      replaceForm.tbFind.Text = findText;
    else if (!Selection.IsEmpty && Selection.Start.iLine == Selection.End.iLine)
      replaceForm.tbFind.Text = Selection.Text;

    replaceForm.tbFind.SelectAll();
    replaceForm.Show();
    replaceForm.Focus();
  }

  protected override void OnKeyUp(KeyEventArgs e) {
    base.OnKeyUp(e);

    if (e.KeyCode == Keys.ShiftKey)
      lastModifiers &= ~Keys.Shift;
    if (e.KeyCode == Keys.Alt)
      lastModifiers &= ~Keys.Alt;
    if (e.KeyCode == Keys.ControlKey)
      lastModifiers &= ~Keys.Control;
  }

  protected override void OnKeyDown(KeyEventArgs e) {
    if (middleClickScrollingActivated)
      return;

    base.OnKeyDown(e);
    keyReachedEditor = true;

    if (Focused)//???
      lastModifiers = (e.KeyData & Keys.Modifiers);

    handledChar = false;

    if (e.Handled) {
      handledChar = true;
      return;
    }

    if (ProcessKey(e.KeyData))
      return;

    e.Handled = true;

    DoCaretVisible();
    Invalidate();
  }

  protected override bool ProcessDialogKey(Keys keyData) {
    if ((keyData & Keys.Alt) > 0) {
      if (HotkeysMapping.ContainsKey(keyData)) {
        ProcessKey(keyData);
        return true;
      }
    }

    return base.ProcessDialogKey(keyData);
  }

  /// <summary>
  /// Process control keys
  /// </summary>
  public virtual bool ProcessKey(Keys keyData) {
    KeyEventArgs a = new KeyEventArgs(keyData);

    if (a.KeyCode == Keys.Tab && !AcceptsTab)
      return false;

    if (macrosManager != null)
      if (!HotkeysMapping.ContainsKey(keyData) || (HotkeysMapping[keyData] != FCTBAction.MacroExecute && HotkeysMapping[keyData] != FCTBAction.MacroRecord))
        macrosManager.ProcessKey(keyData);

    if (HotkeysMapping.ContainsKey(keyData)) {
      var act = HotkeysMapping[keyData];
      DoAction(act);
      if (scrollActions.ContainsKey(act))
        return true;
      if (keyData == Keys.Tab || keyData == (Keys.Tab | Keys.Shift)) {
        handledChar = true;
        return true;
      }
    } else {
      //
      if (a.KeyCode == Keys.Alt)
        return true;

      if (((a.KeyData & Keys.Modifiers) & Keys.Control) != 0)
        return true;

      if (((a.KeyData & Keys.Modifiers) & Keys.Alt) != 0) {
        if ((MouseButtons & MouseButtons.Left) != 0)
          CheckAndChangeSelectionType();
        return true;
      }

      if (a.KeyCode == Keys.ShiftKey)
        return true;
    }

    return false;
  }

  private void DoAction(FCTBAction action) {
    switch (action) {
      case FCTBAction.ZoomIn:
        ChangeFontSize(2);
        break;
      case FCTBAction.ZoomOut:
        ChangeFontSize(-2);
        break;
      case FCTBAction.ZoomNormal:
        RestoreFontSize();
        break;
      case FCTBAction.ScrollDown:
        DoScrollVertical(1, -1);
        break;

      case FCTBAction.ScrollUp:
        DoScrollVertical(1, 1);
        break;

      case FCTBAction.GoToDialog:
        ShowGoToDialog();
        break;

      case FCTBAction.FindDialog:
        ShowFindDialog();
        break;

      case FCTBAction.FindChar:
        findCharMode = true;
        break;

      case FCTBAction.FindNext:
        if (findForm == null || findForm.tbFind.Text == "")
          ShowFindDialog();
        else
          findForm.FindNext(findForm.tbFind.Text);
        break;

      case FCTBAction.ReplaceDialog:
        ShowReplaceDialog();
        break;

      case FCTBAction.Copy:
        Copy();
        break;

      case FCTBAction.CommentSelected:
        CommentSelected();
        break;

      case FCTBAction.Cut:
        if (!Selection.ReadOnly)
          Cut();
        break;

      case FCTBAction.Paste:
        if (!Selection.ReadOnly)
          Paste();
        break;

      case FCTBAction.SelectAll:
        Selection.SelectAll();
        break;

      case FCTBAction.Undo:
        if (!ReadOnly)
          Undo();
        break;

      case FCTBAction.Redo:
        if (!ReadOnly)
          Redo();
        break;

      case FCTBAction.LowerCase:
        if (!Selection.ReadOnly)
          LowerCase();
        break;

      case FCTBAction.UpperCase:
        if (!Selection.ReadOnly)
          UpperCase();
        break;

      case FCTBAction.IndentDecrease:
        if (!Selection.ReadOnly) {
          var sel = Selection.Clone();
          if (sel.Start.iLine == sel.End.iLine) {
            var line = this[sel.Start.iLine];
            if (sel.Start.iChar == 0 && sel.End.iChar == line.Count)
              Selection = new Range(this, line.StartSpacesCount, sel.Start.iLine, line.Count, sel.Start.iLine);
            else
              if (sel.Start.iChar == line.Count && sel.End.iChar == 0)
                Selection = new Range(this, line.Count, sel.Start.iLine, line.StartSpacesCount, sel.Start.iLine);
          }

          DecreaseIndent();
        }
        break;

      case FCTBAction.IndentIncrease:
        if (!Selection.ReadOnly) {
          var sel = Selection.Clone();
          var inverted = sel.Start > sel.End;
          sel.Normalize();
          var spaces = this[sel.Start.iLine].StartSpacesCount;
          if (sel.Start.iLine != sel.End.iLine || //selected several lines
             (sel.Start.iChar <= spaces && sel.End.iChar == this[sel.Start.iLine].Count) || //selected whole line
             sel.End.iChar <= spaces)//selected space prefix
          {
            IncreaseIndent();
            if (sel.Start.iLine == sel.End.iLine && !sel.IsEmpty) {
              Selection = new Range(this, this[sel.Start.iLine].StartSpacesCount, sel.End.iLine, this[sel.Start.iLine].Count, sel.End.iLine); //select whole line
              if (inverted)
                Selection.Inverse();
            }
          } else
            ProcessKey('\t', Keys.None);
        }
        break;

      case FCTBAction.AutoIndentChars:
        if (!Selection.ReadOnly)
          DoAutoIndentChars(Selection.Start.iLine);
        break;

      case FCTBAction.NavigateBackward:
        NavigateBackward();
        break;

      case FCTBAction.NavigateForward:
        NavigateForward();
        break;

      case FCTBAction.UnbookmarkLine:
        UnbookmarkLine(Selection.Start.iLine);
        break;

      case FCTBAction.BookmarkLine:
        BookmarkLine(Selection.Start.iLine);
        break;

      case FCTBAction.GoNextBookmark:
        GotoNextBookmark(Selection.Start.iLine);
        break;

      case FCTBAction.GoPrevBookmark:
        GotoPrevBookmark(Selection.Start.iLine);
        break;

      case FCTBAction.ClearWordLeft:
        if (OnKeyPressing('\b')) //KeyPress event processed key
          break;
        if (!Selection.ReadOnly) {
          if (!Selection.IsEmpty)
            ClearSelected();
          Selection.GoWordLeft(true);
          if (!Selection.ReadOnly)
            ClearSelected();
        }
        OnKeyPressed('\b');
        break;

      case FCTBAction.ReplaceMode:
        if (!ReadOnly)
          isReplaceMode = !isReplaceMode;
        break;

      case FCTBAction.DeleteCharRight:
        if (!Selection.ReadOnly) {
          if (OnKeyPressing((char)0xff)) //KeyPress event processed key
            break;
          if (!Selection.IsEmpty)
            ClearSelected();
          else {
            //if line contains only spaces then delete line
            if (this[Selection.Start.iLine].StartSpacesCount == this[Selection.Start.iLine].Count)
              RemoveSpacesAfterCaret();

            if (!Selection.IsReadOnlyRightChar())
              if (Selection.GoRightThroughFolded()) {
                int iLine = Selection.Start.iLine;

                InsertChar('\b');

                //if removed \n then trim spaces
                if (iLine != Selection.Start.iLine && AutoIndent)
                  if (Selection.Start.iChar > 0)
                    RemoveSpacesAfterCaret();
              }
          }

          if (AutoIndentChars)
            DoAutoIndentChars(Selection.Start.iLine);

          OnKeyPressed((char)0xff);
        }
        break;

      case FCTBAction.ClearWordRight:
        if (OnKeyPressing((char)0xff)) //KeyPress event processed key
          break;
        if (!Selection.ReadOnly) {
          if (!Selection.IsEmpty)
            ClearSelected();
          Selection.GoWordRight(true);
          if (!Selection.ReadOnly)
            ClearSelected();
        }
        OnKeyPressed((char)0xff);
        break;

      case FCTBAction.GoWordLeft:
        Selection.GoWordLeft(false);
        break;

      case FCTBAction.GoWordLeftWithSelection:
        Selection.GoWordLeft(true);
        break;

      case FCTBAction.GoLeft:
        Selection.GoLeft(false);
        break;

      case FCTBAction.GoLeftWithSelection:
        Selection.GoLeft(true);
        break;

      case FCTBAction.GoLeft_ColumnSelectionMode:
        CheckAndChangeSelectionType();
        if (Selection.ColumnSelectionMode)
          Selection.GoLeft_ColumnSelectionMode();
        Invalidate();
        break;

      case FCTBAction.GoWordRight:
        Selection.GoWordRight(false, true);
        break;

      case FCTBAction.GoWordRightWithSelection:
        Selection.GoWordRight(true, true);
        break;

      case FCTBAction.GoRight:
        Selection.GoRight(false);
        break;

      case FCTBAction.GoRightWithSelection:
        Selection.GoRight(true);
        break;

      case FCTBAction.GoRight_ColumnSelectionMode:
        CheckAndChangeSelectionType();
        if (Selection.ColumnSelectionMode)
          Selection.GoRight_ColumnSelectionMode();
        Invalidate();
        break;

      case FCTBAction.GoUp:
        Selection.GoUp(false);
        ScrollLeft();
        break;

      case FCTBAction.GoUpWithSelection:
        Selection.GoUp(true);
        ScrollLeft();
        break;

      case FCTBAction.GoUp_ColumnSelectionMode:
        CheckAndChangeSelectionType();
        if (Selection.ColumnSelectionMode)
          Selection.GoUp_ColumnSelectionMode();
        Invalidate();
        break;

      case FCTBAction.MoveSelectedLinesUp:
        if (!Selection.ColumnSelectionMode)
          MoveSelectedLinesUp();
        break;

      case FCTBAction.GoDown:
        Selection.GoDown(false);
        ScrollLeft();
        break;

      case FCTBAction.GoDownWithSelection:
        Selection.GoDown(true);
        ScrollLeft();
        break;

      case FCTBAction.GoDown_ColumnSelectionMode:
        CheckAndChangeSelectionType();
        if (Selection.ColumnSelectionMode)
          Selection.GoDown_ColumnSelectionMode();
        Invalidate();
        break;

      case FCTBAction.MoveSelectedLinesDown:
        if (!Selection.ColumnSelectionMode)
          MoveSelectedLinesDown();
        break;
      case FCTBAction.GoPageUp:
        Selection.GoPageUp(false);
        ScrollLeft();
        break;

      case FCTBAction.GoPageUpWithSelection:
        Selection.GoPageUp(true);
        ScrollLeft();
        break;

      case FCTBAction.GoPageDown:
        Selection.GoPageDown(false);
        ScrollLeft();
        break;

      case FCTBAction.GoPageDownWithSelection:
        Selection.GoPageDown(true);
        ScrollLeft();
        break;

      case FCTBAction.GoFirstLine:
        Selection.GoFirst(false);
        break;

      case FCTBAction.GoFirstLineWithSelection:
        Selection.GoFirst(true);
        break;

      case FCTBAction.GoHome:
        GoHome(false);
        ScrollLeft();
        break;

      case FCTBAction.GoHomeWithSelection:
        GoHome(true);
        ScrollLeft();
        break;

      case FCTBAction.GoLastLine:
        Selection.GoLast(false);
        break;

      case FCTBAction.GoLastLineWithSelection:
        Selection.GoLast(true);
        break;

      case FCTBAction.GoEnd:
        Selection.GoEnd(false);
        break;

      case FCTBAction.GoEndWithSelection:
        Selection.GoEnd(true);
        break;

      case FCTBAction.ClearHints:
        ClearHints();
        if (MacrosManager != null)
          MacrosManager.IsRecording = false;
        break;

      case FCTBAction.MacroRecord:
        if (MacrosManager != null) {
          if (MacrosManager.AllowMacroRecordingByUser)
            MacrosManager.IsRecording = !MacrosManager.IsRecording;
          if (MacrosManager.IsRecording)
            MacrosManager.ClearMacros();
        }
        break;

      case FCTBAction.MacroExecute:
        if (MacrosManager != null) {
          MacrosManager.IsRecording = false;
          MacrosManager.ExecuteMacros();
        }
        break;
      case FCTBAction.CustomAction1:
      case FCTBAction.CustomAction2:
      case FCTBAction.CustomAction3:
      case FCTBAction.CustomAction4:
      case FCTBAction.CustomAction5:
      case FCTBAction.CustomAction6:
      case FCTBAction.CustomAction7:
      case FCTBAction.CustomAction8:
      case FCTBAction.CustomAction9:
      case FCTBAction.CustomAction10:
      case FCTBAction.CustomAction11:
      case FCTBAction.CustomAction12:
      case FCTBAction.CustomAction13:
      case FCTBAction.CustomAction14:
      case FCTBAction.CustomAction15:
      case FCTBAction.CustomAction16:
      case FCTBAction.CustomAction17:
      case FCTBAction.CustomAction18:
      case FCTBAction.CustomAction19:
      case FCTBAction.CustomAction20:
        OnCustomAction(new CustomActionEventArgs(action));
        break;
    }
  }

  protected virtual void OnCustomAction(CustomActionEventArgs e) {
    if (CustomAction != null)
      CustomAction(this, e);
  }

  private void RestoreFontSize() {
    Zoom = 100;
  }

  public void OnKeyPressing(KeyPressEventArgs args) {
    if (KeyPressing != null)
      KeyPressing(this, args);
  }

  private bool OnKeyPressing(char c) {
    if (findCharMode) {
      findCharMode = false;
      FindChar(c);
      return true;
    }
    var args = new KeyPressEventArgs(c);
    OnKeyPressing(args);
    return args.Handled;
  }

  public void OnKeyPressed(char c) {
    var args = new KeyPressEventArgs(c);
    if (KeyPressed != null)
      KeyPressed(this, args);
  }

  protected override bool ProcessMnemonic(char charCode) {
    if (middleClickScrollingActivated)
      return false;

    if (Focused)
      return ProcessKey(charCode, lastModifiers) || base.ProcessMnemonic(charCode);
    else
      return false;
  }

  protected override bool ProcessKeyMessage(ref Message m) {
    if (m.Msg == WM_CHAR)
      ProcessMnemonic(Convert.ToChar(checked((int)m.WParam)));

    if (m.Msg is not (WM_KEYDOWN or WM_SYSKEYDOWN))
      return base.ProcessKeyMessage(ref m);

    //a KeyDown handler that claims the key keeps it from OnKeyDown; the key's character is claimed with it
    keyReachedEditor = false;
    var handled = base.ProcessKeyMessage(ref m);
    if (handled && !keyReachedEditor)
      handledChar = true;

    return handled;
  }

  /// <summary>
  /// Process "real" keys (no control)
  /// </summary>
  public virtual bool ProcessKey(char c, Keys modifiers) {
    if (handledChar)
      return true;

    if (macrosManager != null)
      macrosManager.ProcessKey(c, modifiers);
    /*  !!!!
    if (c == ' ')
        return true;*/

    //backspace
    if (c == '\b' && (modifiers == Keys.None || modifiers == Keys.Shift || (modifiers & Keys.Alt) != 0)) {
      if (ReadOnly || !Enabled)
        return false;

      if (OnKeyPressing(c))
        return true;

      if (Selection.ReadOnly)
        return false;

      if (!Selection.IsEmpty)
        ClearSelected();
      else
        if (!Selection.IsReadOnlyLeftChar()) //is not left char readonly?
          InsertChar('\b');

      if (AutoIndentChars)
        DoAutoIndentChars(Selection.Start.iLine);

      OnKeyPressed('\b');
      return true;
    }

    /* !!!!
    if (c == '\b' && (modifiers & Keys.Alt) != 0)
        return true;*/

    if (char.IsControl(c) && c != '\r' && c != '\t')
      return false;

    if (ReadOnly || !Enabled)
      return false;

    if (modifiers != Keys.None &&
        modifiers != Keys.Shift &&
        modifiers != (Keys.Control | Keys.Alt) && //ALT+CTRL is special chars (AltGr)
        modifiers != (Keys.Shift | Keys.Control | Keys.Alt) && //SHIFT + ALT + CTRL is special chars (AltGr)
        (modifiers != (Keys.Alt) || char.IsLetterOrDigit(c)) //may be ALT+LetterOrDigit is mnemonic code
        )
      return false; //do not process Ctrl+? and Alt+? keys

    char sourceC = c;
    if (OnKeyPressing(sourceC)) //KeyPress event processed key
      return true;

    //
    if (Selection.ReadOnly)
      return false;
    //
    if (c == '\r' && !AcceptsReturn)
      return false;

    //replace \r on \n
    if (c == '\r')
      c = '\n';
    //replace mode? select forward char
    if (IsReplaceMode) {
      Selection.GoRight(true);
      Selection.Inverse();
    }
    //insert char
    if (!Selection.ReadOnly) {
      if (!DoAutocompleteBrackets(c))
        InsertChar(c);
    }

    //do autoindent
    if (c == '\n' || AutoIndentExistingLines)
      DoAutoIndentIfNeed();

    if (AutoIndentChars)
      DoAutoIndentChars(Selection.Start.iLine);

    DoCaretVisible();
    Invalidate();

    OnKeyPressed(sourceC);

    return true;
  }

  /// <summary>
  /// Finds given char after current caret position, moves the caret to found pos.
  /// </summary>
  /// <param name="c"></param>
  protected virtual void FindChar(char c) {
    if (c == '\r')
      c = '\n';

    var r = Selection.Clone();
    while (r.GoRight()) {
      if (r.CharBeforeStart == c) {
        Selection = r;
        DoCaretVisible();
        return;
      }
    }
  }

  protected override bool IsInputKey(Keys keyData) {
    if ((keyData == Keys.Tab || keyData == (Keys.Shift | Keys.Tab)) && !AcceptsTab)
      return false;
    if (keyData == Keys.Enter && !AcceptsReturn)
      return false;

    if ((keyData & Keys.Alt) == Keys.None) {
      Keys keys = keyData & Keys.KeyCode;
      if (keys == Keys.Return)
        return true;
    }

    if ((keyData & Keys.Alt) != Keys.Alt) {
      switch ((keyData & Keys.KeyCode)) {
        case Keys.PageUp:
        case Keys.PageDown:
        case Keys.End:
        case Keys.Home:
        case Keys.Left:
        case Keys.Right:
        case Keys.Up:
        case Keys.Down:
          return true;

        case Keys.Escape:
          return false;

        case Keys.Tab:
          return (keyData & Keys.Control) == Keys.None;
      }
    }

    return base.IsInputKey(keyData);
  }

  protected override void OnEnter(EventArgs e) {
    base.OnEnter(e);
    mouseIsDrag = false;
    mouseIsDragDrop = false;
    draggedRange = null;
  }

  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    isLineSelect = false;

    if (e.Button == MouseButtons.Left) {
      if (mouseIsDragDrop)
        OnMouseClickText(e);
    }
  }

  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);

    if (middleClickScrollingActivated) {
      DeactivateMiddleClickScrollingMode();
      mouseIsDrag = false;
      if (e.Button == MouseButtons.Middle)
        RestoreScrollsAfterMiddleClickScrollingMode();
      return;
    }

    MacrosManager.IsRecording = false;

    Select();
    ActiveControl = null;

    if (e.Button == MouseButtons.Left) {
      VisualMarker marker = FindVisualMarkerForPoint(e.Location);
      //click on marker
      if (marker != null) {
        mouseIsDrag = false;
        mouseIsDragDrop = false;
        draggedRange = null;
        OnMarkerClick(e, marker);
        return;
      }

      mouseIsDrag = true;
      mouseIsDragDrop = false;
      draggedRange = null;
      isLineSelect = (e.Location.X < LeftIndentLine);

      if (!isLineSelect) {
        var p = PointToPlace(e.Location);

        if (e.Clicks == 2) {
          mouseIsDrag = false;
          mouseIsDragDrop = false;
          draggedRange = null;

          SelectWord(p);
          return;
        }

        if (Selection.IsEmpty || !Selection.Contains(p) || this[p.iLine].Count <= p.iChar || ReadOnly)
          OnMouseClickText(e);
        else {
          mouseIsDragDrop = true;
          mouseIsDrag = false;
        }
      } else {
        CheckAndChangeSelectionType();

        Selection.BeginUpdate();
        //select whole line
        int iLine = PointToPlaceSimple(e.Location).iLine;
        lineSelectFrom = iLine;
        Selection.Start = new Place(0, iLine);
        Selection.End = new Place(GetLineLength(iLine), iLine);
        Selection.EndUpdate();
        Invalidate();
      }
    } else
      if (e.Button == MouseButtons.Middle) {
        ActivateMiddleClickScrollingMode(e);
      }
  }

  private void OnMouseClickText(MouseEventArgs e) {
    //click on text
    Place oldEnd = Selection.End;
    Selection.BeginUpdate();

    if (Selection.ColumnSelectionMode) {
      Selection.Start = PointToPlaceSimple(e.Location);
      Selection.ColumnSelectionMode = true;
    } else {
      if (VirtualSpace)
        Selection.Start = PointToPlaceSimple(e.Location);
      else
        Selection.Start = PointToPlace(e.Location);
    }

    if ((lastModifiers & Keys.Shift) != 0)
      Selection.End = oldEnd;

    CheckAndChangeSelectionType();

    Selection.EndUpdate();
    Invalidate();
    return;
  }

  protected virtual void CheckAndChangeSelectionType() {
    //change selection type to ColumnSelectionMode
    if ((ModifierKeys & Keys.Alt) != 0 && !WordWrap) {
      Selection.ColumnSelectionMode = true;
    } else
      //change selection type to Range
      {
      Selection.ColumnSelectionMode = false;
    }
  }

  protected override void OnMouseWheel(MouseEventArgs e) {
    Invalidate();

    if (lastModifiers == Keys.Control) {
      ChangeFontSize(2 * Math.Sign(e.Delta));
      ((HandledMouseEventArgs)e).Handled = true;
    } else
      if (VerticalScroll.Visible || !ShowScrollBars) {
        //base.OnMouseWheel(e);

        DoScrollVertical(SystemInformation.MouseWheelScrollLines, e.Delta);

        ((HandledMouseEventArgs)e).Handled = true;
      }

    DeactivateMiddleClickScrollingMode();
  }

  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);

    CancelToolTip();
  }

  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);

    if (middleClickScrollingActivated)
      return;

    if (lastMouseCoord != e.Location) {
      //restart tooltip timer
      CancelToolTip();
      timer3.Start();
    }
    lastMouseCoord = e.Location;

    if (e.Button == MouseButtons.Left && mouseIsDragDrop) {
      draggedRange = Selection.Clone();
      DoDragDrop(SelectedText, DragDropEffects.Copy);
      draggedRange = null;
      return;
    }

    if (e.Button == MouseButtons.Left && mouseIsDrag) {
      Place place;
      if (Selection.ColumnSelectionMode || VirtualSpace)
        place = PointToPlaceSimple(e.Location);
      else
        place = PointToPlace(e.Location);

      if (isLineSelect) {
        Selection.BeginUpdate();

        int iLine = place.iLine;
        if (iLine < lineSelectFrom) {
          Selection.Start = new Place(0, iLine);
          Selection.End = new Place(GetLineLength(lineSelectFrom), lineSelectFrom);
        } else {
          Selection.Start = new Place(GetLineLength(iLine), iLine);
          Selection.End = new Place(0, lineSelectFrom);
        }

        Selection.EndUpdate();
        DoCaretVisible();
        HorizontalScroll.Value = 0;
        UpdateScrollbars();
        Invalidate();
      } else if (place != Selection.Start) {
        Place oldEnd = Selection.End;
        Selection.BeginUpdate();
        if (Selection.ColumnSelectionMode) {
          Selection.Start = place;
          Selection.ColumnSelectionMode = true;
        } else
          Selection.Start = place;
        Selection.End = oldEnd;
        Selection.EndUpdate();
        DoCaretVisible();
        Invalidate();
        return;
      }
    }

    VisualMarker marker = FindVisualMarkerForPoint(e.Location);
    if (marker != null)
      base.Cursor = marker.Cursor;
    else {
      if (e.Location.X < LeftIndentLine || isLineSelect)
        base.Cursor = Cursors.Arrow;
      else
        base.Cursor = defaultCursor;
    }
  }

  private void CancelToolTip() {
    timer3.Stop();
    if (ToolTip != null && !string.IsNullOrEmpty(ToolTip.GetToolTip(this))) {
      ToolTip.Hide(this);
      ToolTip.SetToolTip(this, null);
    }
  }

  protected virtual void OnMouseDoubleClick(MouseEventArgs e) {
    var m = FindVisualMarkerForPoint(e.Location);
    if (m != null)
      OnMarkerDoubleClick(m);
  }

  private void SelectWord(Place p) {
    int fromX = p.iChar;
    int toX = p.iChar;

    for (int i = p.iChar; i < lines[p.iLine].Count; i++) {
      char c = lines[p.iLine][i].c;
      if (char.IsLetterOrDigit(c) || c == '_')
        toX = i + 1;
      else
        break;
    }

    for (int i = p.iChar - 1; i >= 0; i--) {
      char c = lines[p.iLine][i].c;
      if (char.IsLetterOrDigit(c) || c == '_')
        fromX = i;
      else
        break;
    }

    Selection = new Range(this, toX, p.iLine, fromX, p.iLine);
  }

  protected override void OnGotFocus(EventArgs e) {
    SetAsCurrentTB();
    base.OnGotFocus(e);
    Invalidate();
  }

  protected override void OnLostFocus(EventArgs e) {
    lastModifiers = Keys.None;
    DeactivateMiddleClickScrollingMode();
    base.OnLostFocus(e);
    Invalidate();
  }

  private VisualMarker FindVisualMarkerForPoint(Point p) {
    foreach (VisualMarker m in visibleMarkers)
      if (m.rectangle.Contains(p))
        return m;
    return null;
  }

  public virtual void OnVisualMarkerClick(MouseEventArgs args, StyleVisualMarker marker) {
    if (VisualMarkerClick != null)
      VisualMarkerClick(this, new VisualMarkerEventArgs(marker.Style, marker, args));
    marker.Style.OnVisualMarkerClick(this, new VisualMarkerEventArgs(marker.Style, marker, args));
  }

  protected virtual void OnMarkerClick(MouseEventArgs args, VisualMarker marker) {
    if (marker is StyleVisualMarker) {
      OnVisualMarkerClick(args, marker as StyleVisualMarker);
      return;
    }
    if (marker is CollapseFoldingMarker) {
      CollapseFoldingBlock((marker as CollapseFoldingMarker).iLine);
      return;
    }

    if (marker is ExpandFoldingMarker) {
      ExpandFoldedBlock((marker as ExpandFoldingMarker).iLine);
      return;
    }

    if (marker is FoldedAreaMarker) {
      //select folded block
      int iStart = (marker as FoldedAreaMarker).iLine;
      int iEnd = FindEndOfFoldingBlock(iStart);
      if (iEnd < 0)
        return;
      Selection.BeginUpdate();
      Selection.Start = new Place(0, iStart);
      Selection.End = new Place(lines[iEnd].Count, iEnd);
      Selection.EndUpdate();
      Invalidate();
      return;
    }
  }

  protected virtual void OnMarkerDoubleClick(VisualMarker marker) {
    if (marker is FoldedAreaMarker) {
      ExpandFoldedBlock((marker as FoldedAreaMarker).iLine);
      Invalidate();
      return;
    }
  }

  /// <summary>
  /// Shows Goto dialog form
  /// </summary>
  public void ShowGoToDialog() {
    var form = new GoToForm();
    form.TotalLineCount = LinesCount;
    form.SelectedLineNumber = Selection.Start.iLine + 1;

    if (form.ShowDialog() == DialogResult.OK) {
      SetSelectedLine(form.SelectedLineNumber);
    }
  }

  protected override void OnDragEnter(DragEventArgs e) {
    if (e.DataObject.GetDataPresent(DataFormats.Text) && AllowDrop) {
      e.Effect = DragDropEffects.Copy;
      IsDragDrop = true;
    }
    base.OnDragEnter(e);
  }

  protected override void OnDragDrop(DragEventArgs e) {
    if (ReadOnly || !AllowDrop) {
      IsDragDrop = false;
      return;
    }

    if (e.DataObject.GetDataPresent(DataFormats.Text)) {
      if (ParentForm != null)
        ParentForm.Activate();
      Focus();
      Point p = PointToClient(new Point(e.X, e.Y));
      var text = e.DataObject.GetData(DataFormats.Text).ToString();
      var place = PointToPlace(p);
      DoDragDrop(place, text);
      IsDragDrop = false;
    }
    base.OnDragDrop(e);
  }

  private void DoDragDrop_old(Place place, string text) {
    Range insertRange = new Range(this, place, place);

    // Abort, if insertRange is read only
    if (insertRange.ReadOnly)
      return;

    // Abort, if dragged range contains target place
    if ((draggedRange != null) && (draggedRange.Contains(place) == true))
      return;

    // Determine, if the dragged string should be copied or moved
    bool copyMode =
        (draggedRange == null) ||       // drag from outside
        (draggedRange.ReadOnly) ||      // dragged range is read only
        ((ModifierKeys & Keys.Control) != Keys.None);

    //drag from outside?
    if (draggedRange == null) {
      Selection.BeginUpdate();
      // Insert text
      Selection.Start = place;
      InsertText(text);
      // Select inserted text
      Selection = new Range(this, place, Selection.Start);
      Selection.EndUpdate();
      return;
    }

    //drag from me
    Place caretPositionAfterInserting;
    BeginAutoUndo();
    Selection.BeginUpdate();

    //remember dragged selection for undo/redo
    Selection = draggedRange;
    lines.Manager.ExecuteCommand(new SelectCommand(lines));
    //
    if (draggedRange.ColumnSelectionMode) {
      draggedRange.Normalize();
      insertRange = new Range(this, place, new Place(place.iChar, place.iLine + draggedRange.End.iLine - draggedRange.Start.iLine)) { ColumnSelectionMode = true };
      for (int i = LinesCount; i <= insertRange.End.iLine; i++) {
        Selection.GoLast(false);
        InsertChar('\n');
      }
    }

    if (!insertRange.ReadOnly) {
      if (place < draggedRange.Start) {
        // Delete dragged range if not in copy mode
        if (copyMode == false) {
          Selection = draggedRange;
          ClearSelected();
        }

        // Insert text
        Selection = insertRange;
        Selection.ColumnSelectionMode = insertRange.ColumnSelectionMode;
        InsertText(text);
        caretPositionAfterInserting = Selection.Start;
      } else {
        // Insert text
        Selection = insertRange;
        Selection.ColumnSelectionMode = insertRange.ColumnSelectionMode;
        InsertText(text);
        caretPositionAfterInserting = Selection.Start;
        var lineLength = this[caretPositionAfterInserting.iLine].Count;

        // Delete dragged range if not in copy mode
        if (copyMode == false) {
          Selection = draggedRange;
          ClearSelected();
        }

        var shift = lineLength - this[caretPositionAfterInserting.iLine].Count;
        caretPositionAfterInserting.iChar = caretPositionAfterInserting.iChar - shift;
        place.iChar = place.iChar - shift;
      }

      // Select inserted text
      if (!draggedRange.ColumnSelectionMode) {
        Selection = new Range(this, place, caretPositionAfterInserting);
      } else {
        draggedRange.Normalize();
        Selection = new Range(this, place,
                                new Place(place.iChar + draggedRange.End.iChar - draggedRange.Start.iChar,
                                        place.iLine + draggedRange.End.iLine - draggedRange.Start.iLine)) { ColumnSelectionMode = true };
      }
    }

    Selection.EndUpdate();
    EndAutoUndo();
    draggedRange = null;
  }

  protected virtual void DoDragDrop(Place place, string text) {
    Range insertRange = new Range(this, place, place);

    // Abort, if insertRange is read only
    if (insertRange.ReadOnly)
      return;

    // Abort, if dragged range contains target place
    if ((draggedRange != null) && (draggedRange.Contains(place) == true))
      return;

    // Determine, if the dragged string should be copied or moved
    bool copyMode =
        (draggedRange == null) ||       // drag from outside
        (draggedRange.ReadOnly) ||      // dragged range is read only
        ((ModifierKeys & Keys.Control) != Keys.None);

    if (draggedRange == null)//drag from outside
    {
      Selection.BeginUpdate();
      // Insert text
      Selection.Start = place;
      InsertText(text);
      // Select inserted text
      Selection = new Range(this, place, Selection.Start);
      Selection.EndUpdate();
    } else//drag from me
      {
      if (!draggedRange.Contains(place)) {
        BeginAutoUndo();

        //remember dragged selection for undo/redo
        Selection = draggedRange;
        lines.Manager.ExecuteCommand(new SelectCommand(lines));
        //
        if (draggedRange.ColumnSelectionMode) {
          draggedRange.Normalize();
          insertRange = new Range(this, place, new Place(place.iChar, place.iLine + draggedRange.End.iLine - draggedRange.Start.iLine)) { ColumnSelectionMode = true };
          for (int i = LinesCount; i <= insertRange.End.iLine; i++) {
            Selection.GoLast(false);
            InsertChar('\n');
          }
        }

        if (!insertRange.ReadOnly) {
          if (place < draggedRange.Start) {
            // Delete dragged range if not in copy mode
            if (copyMode == false) {
              Selection = draggedRange;
              ClearSelected();
            }

            // Insert text
            Selection = insertRange;
            Selection.ColumnSelectionMode = insertRange.ColumnSelectionMode;
            InsertText(text);
          } else {
            // Insert text
            Selection = insertRange;
            Selection.ColumnSelectionMode = insertRange.ColumnSelectionMode;
            InsertText(text);

            // Delete dragged range if not in copy mode
            if (copyMode == false) {
              Selection = draggedRange;
              ClearSelected();
            }
          }
        }

        // Selection start and end position
        Place startPosition = place;
        Place endPosition = Selection.Start;

        // Correct selection
        Range dR = (draggedRange.End > draggedRange.Start)  // dragged selection
            ? this.GetRange(draggedRange.Start, draggedRange.End)
            : this.GetRange(draggedRange.End, draggedRange.Start);
        Place tP = place; // targetPlace
        int tS_S_Line;  // targetSelection.Start.iLine
        int tS_S_Char;  // targetSelection.Start.iChar
        int tS_E_Line;  // targetSelection.End.iLine
        int tS_E_Char;  // targetSelection.End.iChar
        if ((place > draggedRange.Start) && (copyMode == false)) {
          if (draggedRange.ColumnSelectionMode == false) {
            // Normal selection mode:

            // Determine character/column position of target selection
            if (dR.Start.iLine != dR.End.iLine) // If more then one line was selected/dragged ...
            {
              tS_S_Char = (dR.End.iLine != tP.iLine)
                  ? tP.iChar
                  : dR.Start.iChar + (tP.iChar - dR.End.iChar);
              tS_E_Char = dR.End.iChar;
            } else // only one line was selected/dragged
              {
              if (dR.End.iLine == tP.iLine) {
                tS_S_Char = tP.iChar - dR.Text.Length;
                tS_E_Char = tP.iChar;
              } else {
                tS_S_Char = tP.iChar;
                tS_E_Char = tP.iChar + dR.Text.Length;
              }
            }

            // Determine line/row of target selection
            if (dR.End.iLine != tP.iLine) {
              tS_S_Line = tP.iLine - (dR.End.iLine - dR.Start.iLine);
              tS_E_Line = tP.iLine;
            } else {
              tS_S_Line = dR.Start.iLine;
              tS_E_Line = dR.End.iLine;
            }

            startPosition = new Place(tS_S_Char, tS_S_Line);
            endPosition = new Place(tS_E_Char, tS_E_Line);
          }
        }

        // Select inserted text
        if (!draggedRange.ColumnSelectionMode)
          Selection = new Range(this, startPosition, endPosition);
        else {
          if ((copyMode == false) &&
              (place.iLine >= dR.Start.iLine) && (place.iLine <= dR.End.iLine) &&
              (place.iChar >= dR.End.iChar)) {
            tS_S_Char = tP.iChar - (dR.End.iChar - dR.Start.iChar);
            tS_E_Char = tP.iChar;
          } else {
            tS_S_Char = tP.iChar;
            tS_E_Char = tP.iChar + (dR.End.iChar - dR.Start.iChar);
          }
          tS_S_Line = tP.iLine;
          tS_E_Line = tP.iLine + (dR.End.iLine - dR.Start.iLine);

          startPosition = new Place(tS_S_Char, tS_S_Line);
          endPosition = new Place(tS_E_Char, tS_E_Line);
          Selection = new Range(this, startPosition, endPosition) {
            ColumnSelectionMode = true
          };
        }

        EndAutoUndo();
      }

      this.selection.Inverse();
      OnSelectionChanged();
    }
    draggedRange = null;
  }

  protected override void OnDragOver(DragEventArgs e) {
    if (e.DataObject.GetDataPresent(DataFormats.Text)) {
      Point p = PointToClient(new Point(e.X, e.Y));
      Selection.Start = PointToPlace(p);
      if (p.Y < 6 && VerticalScroll.Visible && VerticalScroll.Value > 0)
        VerticalScroll.Value = Math.Max(0, VerticalScroll.Value - charHeight);

      DoCaretVisible();
      Invalidate();
    }
    base.OnDragOver(e);
  }

  protected override void OnDragLeave(EventArgs e) {
    IsDragDrop = false;
    base.OnDragLeave(e);
  }

  /// <summary>
  /// Activates the scrolling mode (middle click button).
  /// </summary>
  /// <param name="e">MouseEventArgs</param>
  private void ActivateMiddleClickScrollingMode(MouseEventArgs e) {
    if (!middleClickScrollingActivated) {
      if ((!HorizontalScroll.Visible) && (!VerticalScroll.Visible))
        if (ShowScrollBars)
          return;
      middleClickScrollingActivated = true;
      middleClickScrollingOriginPoint = e.Location;
      middleClickScrollingOriginScroll = new Point(HorizontalScroll.Value, VerticalScroll.Value);
      middleClickScrollingTimer.Interval = 50;
      middleClickScrollingTimer.Enabled = true;
      Capture = true;
      Invalidate();
    }
  }

  /// <summary>
  /// Deactivates the scrolling mode (middle click button).
  /// </summary>
  private void DeactivateMiddleClickScrollingMode() {
    if (middleClickScrollingActivated) {
      middleClickScrollingActivated = false;
      middleClickScrollingTimer.Enabled = false;
      Capture = false;
      base.Cursor = defaultCursor;
      Invalidate();
    }
  }

  /// <summary>
  /// Restore scrolls
  /// </summary>
  private void RestoreScrollsAfterMiddleClickScrollingMode() {
    var xea = new ScrollEventArgs(ScrollEventType.ThumbPosition,
        HorizontalScroll.Value,
        middleClickScrollingOriginScroll.X,
        ScrollOrientation.HorizontalScroll);
    OnScroll(xea);

    var yea = new ScrollEventArgs(ScrollEventType.ThumbPosition,
        VerticalScroll.Value,
        middleClickScrollingOriginScroll.Y,
        ScrollOrientation.VerticalScroll);
    OnScroll(yea);
  }
}
