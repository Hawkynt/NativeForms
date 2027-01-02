namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>
  /// Occurs when mouse is moving over text and tooltip is needed
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<ToolTipNeededEventArgs> ToolTipNeeded;

  private void timer3_Tick(object sender, EventArgs e) {
    timer3.Stop();
    OnToolTip();
  }

  /// <summary>
  /// HintClick event.
  /// It occurs if user click on the hint.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<HintClickEventArgs> HintClick;

  /// <summary>
  /// TextChanged event.
  /// It occurs after insert, delete, clear, undo and redo operations.
  /// </summary>
  [DesignerBrowsable(true)]
  public new event EventHandler<TextChangedEventArgs> TextChanged;

  /// <summary>
  /// Fake event for correct data binding
  /// </summary>
  [DesignerBrowsable(false)]
  internal event EventHandler BindingTextChanged;

  /// <summary>
  /// Occurs when user paste text from clipboard
  /// </summary>
  public event EventHandler<TextChangingEventArgs> Pasting;

  /// <summary>
  /// TextChanging event.
  /// It occurs before insert, delete, clear, undo and redo operations.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<TextChangingEventArgs> TextChanging;

  /// <summary>
  /// SelectionChanged event.
  /// It occurs after changing of selection.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler SelectionChanged;

  /// <summary>
  /// VisibleRangeChanged event.
  /// It occurs after changing of visible range.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler VisibleRangeChanged;

  /// <summary>
  /// TextChangedDelayed event.
  /// It occurs after insert, delete, clear, undo and redo operations.
  /// This event occurs with a delay relative to TextChanged, and fires only once.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<TextChangedEventArgs> TextChangedDelayed;

  /// <summary>
  /// SelectionChangedDelayed event.
  /// It occurs after changing of selection.
  /// This event occurs with a delay relative to SelectionChanged, and fires only once.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler SelectionChangedDelayed;

  /// <summary>
  /// VisibleRangeChangedDelayed event.
  /// It occurs after changing of visible range.
  /// This event occurs with a delay relative to VisibleRangeChanged, and fires only once.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler VisibleRangeChangedDelayed;

  /// <summary>
  /// It occurs when user click on VisualMarker.
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<VisualMarkerEventArgs> VisualMarkerClick;

  /// <summary>
  /// It occurs when visible char is enetering (alphabetic, digit, punctuation, DEL, BACKSPACE)
  /// </summary>
  /// <remarks>Set Handle to True for cancel key</remarks>
  [DesignerBrowsable(true)]
  public event EventHandler<KeyPressEventArgs> KeyPressing;

  /// <summary>
  /// It occurs when visible char is enetered (alphabetic, digit, punctuation, DEL, BACKSPACE)
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<KeyPressEventArgs> KeyPressed;

  /// <summary>
  /// It occurs when calculates AutoIndent for new line
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<AutoIndentEventArgs> AutoIndentNeeded;

  /// <summary>
  /// It occurs when line background is painting
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<PaintLineEventArgs> PaintLine;

  /// <summary>
  /// Occurs when line was inserted/added
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<LineInsertedEventArgs> LineInserted;

  /// <summary>
  /// Occurs when line was removed
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<LineRemovedEventArgs> LineRemoved;

  /// <summary>
  /// Occurs when current highlighted folding area is changed.
  /// Current folding area see in StartFoldingLine and EndFoldingLine.
  /// </summary>
  /// <remarks></remarks>
  [DesignerBrowsable(true)]
  public event EventHandler<EventArgs> FoldingHighlightChanged;

  /// <summary>
  /// Occurs when undo/redo stack is changed
  /// </summary>
  /// <remarks></remarks>
  [DesignerBrowsable(true)]
  public event EventHandler<EventArgs> UndoRedoStateChanged;

  /// <summary>
  /// Occurs when component was zoomed
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler ZoomChanged;

  /// <summary>
  /// Occurs when user pressed key, that specified as CustomAction
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<CustomActionEventArgs> CustomAction;

  /// <summary>
  /// Occurs when scroolbars are updated
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler ScrollbarsUpdated;

  /// <summary>
  /// Occurs when custom wordwrap is needed
  /// </summary>
  [DesignerBrowsable(true)]
  public event EventHandler<WordWrapNeededEventArgs> WordWrapNeeded;

  private void ts_TextChanging(object sender, TextChangingEventArgs e) {
    if (TextSource.CurrentTB == this) {
      string text = e.InsertingText;
      OnTextChanging(ref text);
      e.InsertingText = text;
    }
  }

  private void ts_TextChanged(object sender, TextSource.TextChangedEventArgs e) {
    if (e.iFromLine == e.iToLine && !WordWrap)
      RecalcScrollByOneLine(e.iFromLine);
    else
      needRecalc = true;

    Invalidate();
    if (TextSource.CurrentTB == this)
      OnTextChanged(e.iFromLine, e.iToLine);
  }

  private void ts_LineRemoved(object sender, LineRemovedEventArgs e) {
    LineInfos.RemoveRange(e.Index, e.Count);
    OnLineRemoved(e.Index, e.Count, e.RemovedLineUniqueIds);
  }

  private void ts_LineInserted(object sender, LineInsertedEventArgs e) {
    VisibleState newState = VisibleState.Visible;
    if (e.Index >= 0 && e.Index < LineInfos.Count && LineInfos[e.Index].VisibleState == VisibleState.Hidden)
      newState = VisibleState.Hidden;

    if (e.Count > 100000)
      LineInfos.Capacity = LineInfos.Count + e.Count + 1000;

    var temp = new LineInfo[e.Count];
    for (int i = 0; i < e.Count; i++) {
      temp[i].startY = -1;
      temp[i].VisibleState = newState;
    }
    LineInfos.InsertRange(e.Index, temp);

    /*
    for (int i = 0; i < e.Count; i++)
    {
        LineInfos.Add(new LineInfo(-1) { VisibleState = newState });//<---- needed Insert
        if(i % 1000000 == 0 && i > 0)
            GC.Collect();
    }*/

    if (e.Count > 1000000)
      GC.Collect();

    OnLineInserted(e.Index, e.Count);
  }

  private void timer2_Tick(object sender, EventArgs e) {
    timer2.Enabled = false;
    if (needRiseTextChangedDelayed) {
      needRiseTextChangedDelayed = false;
      if (delayedTextChangedRange == null)
        return;
      delayedTextChangedRange = Range.GetIntersectionWith(delayedTextChangedRange);
      delayedTextChangedRange.Expand();
      OnTextChangedDelayed(delayedTextChangedRange);
      delayedTextChangedRange = null;
    }
  }

  private void timer_Tick(object sender, EventArgs e) {
    timer.Enabled = false;
    if (needRiseSelectionChangedDelayed) {
      needRiseSelectionChangedDelayed = false;
      OnSelectionChangedDelayed();
    }
    if (needRiseVisibleRangeChangedDelayed) {
      needRiseVisibleRangeChangedDelayed = false;
      OnVisibleRangeChangedDelayed();
    }
  }

  public virtual void OnTextChangedDelayed(Range changedRange) {
    if (TextChangedDelayed != null)
      TextChangedDelayed(this, new TextChangedEventArgs(changedRange));
  }

  public virtual void OnSelectionChangedDelayed() {
    RecalcScrollByOneLine(Selection.Start.iLine);
    //highlight brackets
    ClearBracketsPositions();
    if (LeftBracket != '\x0' && RightBracket != '\x0')
      HighlightBrackets(LeftBracket, RightBracket, ref leftBracketPosition, ref rightBracketPosition);
    if (LeftBracket2 != '\x0' && RightBracket2 != '\x0')
      HighlightBrackets(LeftBracket2, RightBracket2, ref leftBracketPosition2, ref rightBracketPosition2);
    //remember last visit time
    if (Selection.IsEmpty && Selection.Start.iLine < LinesCount) {
      if (lastNavigatedDateTime != lines[Selection.Start.iLine].LastVisit) {
        lines[Selection.Start.iLine].LastVisit = DateTime.Now;
        lastNavigatedDateTime = lines[Selection.Start.iLine].LastVisit;
      }
    }

    if (SelectionChangedDelayed != null)
      SelectionChangedDelayed(this, new EventArgs());
  }

  private void ResetTimer(Timer timer) {
    if (InvokeRequired) {
      BeginInvoke(() => ResetTimer(timer));
      return;
    }
    timer.Stop();
    if (IsHandleCreated)
      timer.Start();
    else
      timersToReset[timer] = timer;
  }

  protected override void OnHandleCreated(EventArgs e) {
    base.OnHandleCreated(e);
    if (charSizeEstimated)
      SetFont(BaseFont);
    foreach (var timer in new List<Timer>(timersToReset.Keys))
      ResetTimer(timer);
    timersToReset.Clear();

    OnScrollbarsUpdated();
  }

  /// <summary>
  /// Fires TextChanging event
  /// </summary>
  public virtual void OnTextChanging(ref string text) {
    ClearBracketsPositions();

    if (TextChanging != null) {
      var args = new TextChangingEventArgs { InsertingText = text };
      TextChanging(this, args);
      text = args.InsertingText;
      if (args.Cancel)
        text = string.Empty;
    }
  }

  public virtual void OnTextChanging() {
    string temp = null;
    OnTextChanging(ref temp);
  }

  /// <summary>
  /// Fires TextChanged event
  /// </summary>
  public virtual void OnTextChanged() {
    var r = new Range(this);
    r.SelectAll();
    OnTextChanged(new TextChangedEventArgs(r));
  }

  /// <summary>
  /// Fires TextChanged event
  /// </summary>
  public virtual void OnTextChanged(int fromLine, int toLine) {
    var r = new Range(this);
    r.Start = new Place(0, Math.Min(fromLine, toLine));
    r.End = new Place(lines[Math.Max(fromLine, toLine)].Count, Math.Max(fromLine, toLine));
    OnTextChanged(new TextChangedEventArgs(r));
  }

  /// <summary>
  /// Fires TextChanged event
  /// </summary>
  public virtual void OnTextChanged(Range r) {
    OnTextChanged(new TextChangedEventArgs(r));
  }

  /// <summary>
  /// Fires TextChanged event
  /// </summary>
  protected virtual void OnTextChanged(TextChangedEventArgs args) {
    //
    args.ChangedRange.Normalize();
    //
    if (updating > 0) {
      if (updatingRange == null)
        updatingRange = args.ChangedRange.Clone();
      else {
        if (updatingRange.Start.iLine > args.ChangedRange.Start.iLine)
          updatingRange.Start = new Place(0, args.ChangedRange.Start.iLine);
        if (updatingRange.End.iLine < args.ChangedRange.End.iLine)
          updatingRange.End = new Place(lines[args.ChangedRange.End.iLine].Count,
                                        args.ChangedRange.End.iLine);
        updatingRange = updatingRange.GetIntersectionWith(Range);
      }
      return;
    }
    //
    CancelToolTip();
    ClearHints();
    IsChanged = true;
    TextVersion++;
    MarkLinesAsChanged(args.ChangedRange);
    ClearFoldingState(args.ChangedRange);
    //
    if (wordWrap)
      RecalcWordWrap(args.ChangedRange.Start.iLine, args.ChangedRange.End.iLine);
    //
    base.OnTextChanged(args);

    //dalayed event stuffs
    if (delayedTextChangedRange == null)
      delayedTextChangedRange = args.ChangedRange.Clone();
    else
      delayedTextChangedRange = delayedTextChangedRange.GetUnionWith(args.ChangedRange);

    needRiseTextChangedDelayed = true;
    ResetTimer(timer2);
    //
    OnSyntaxHighlight(args);
    //
    if (TextChanged != null)
      TextChanged(this, args);
    //
    if (BindingTextChanged != null)
      BindingTextChanged(this, EventArgs.Empty);
    //
    base.OnTextChanged(EventArgs.Empty);
    //

    OnVisibleRangeChanged();
  }

  /// <summary>
  /// Fires SelectionChanged event
  /// </summary>
  public virtual void OnSelectionChanged() {
    //find folding markers for highlighting
    if (HighlightFoldingIndicator)
      HighlightFoldings();
    //
    needRiseSelectionChangedDelayed = true;
    ResetTimer(timer);

    if (SelectionChanged != null)
      SelectionChanged(this, new EventArgs());

  }

  internal void OnLineInserted(int index) {
    OnLineInserted(index, 1);
  }

  internal void OnLineInserted(int index, int count) {
    if (LineInserted != null)
      LineInserted(this, new LineInsertedEventArgs(index, count));
  }

  internal void OnLineRemoved(int index, int count, List<int> removedLineIds) {
    if (count > 0)
      if (LineRemoved != null)
        LineRemoved(this, new LineRemovedEventArgs(index, count, removedLineIds));
  }

  /// <summary>
  /// Occurs when undo/redo stack is changed
  /// </summary>
  public void OnUndoRedoStateChanged() {
    if (UndoRedoStateChanged != null)
      UndoRedoStateChanged(this, EventArgs.Empty);
  }
}
