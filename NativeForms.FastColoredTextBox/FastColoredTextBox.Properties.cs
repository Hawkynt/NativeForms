namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  public char[] AutoCompleteBracketsList {
    get => autoCompleteBracketsList;
    set => autoCompleteBracketsList = value;
  }

  /// <summary>
  /// AutoComplete brackets
  /// </summary>
  [DesignerDefault(false)]
  public bool AutoCompleteBrackets { get; set; }

  /// <summary>
  /// Colors of some service visual markers
  /// </summary>
  [DesignerBrowsable(true)]
  public ServiceColors ServiceColors { get; set; }

  /// <summary>
  /// Contains UniqueId of start lines of folded blocks
  /// </summary>
  /// <remarks>This dictionary remembers folding state of blocks.
  /// It is needed to restore child folding after user collapsed/expanded top-level folding block.</remarks>
  [DesignerBrowsable(false)]
  public Dictionary<int, int> FoldedBlocks { get; private set; }

  /// <summary>
  /// Strategy of search of brackets to highlighting
  /// </summary>
  public BracketsHighlightStrategy BracketsHighlightStrategy { get; set; }

  /// <summary>
  /// Automatically shifts secondary wordwrap lines on the shift amount of the first line
  /// </summary>
  [DesignerDefault(true)]
  public bool WordWrapAutoIndent { get; set; }

  /// <summary>
  /// Indent of secondary wordwrap lines (in chars)
  /// </summary>
  [DesignerDefault(0)]
  public int WordWrapIndent { get; set; }

  /// <summary>
  /// MacrosManager records, stores and executes the macroses
  /// </summary>
  [DesignerBrowsable(false)]
  public MacrosManager MacrosManager => macrosManager;

  /// <summary>
  /// Allows drag and drop
  /// </summary>

  /// <summary>
  /// Collection of Hints.
  /// This is temporary buffer for currently displayed hints.
  /// </summary>
  /// <remarks>You can asynchronously add, remove and clear hints. Appropriate hints will be shown or hidden from the screen.</remarks>
  [DesignerBrowsable(false), EditorBrowsable(EditorBrowsableState.Never)]
  public Hints Hints {
    get => hints;
    set => hints = value;
  }

  /// <summary>
  /// Delay (ms) of ToolTip
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(500)]
  public int ToolTipDelay {
    get => timer3.Interval;
    set => timer3.Interval = value;
  }

  /// <summary>
  /// ToolTip component
  /// </summary>
  [DesignerBrowsable(true)]
  public ToolTip ToolTip { get; set; }

  /// <summary>
  /// Color of bookmarks
  /// </summary>
  [DesignerBrowsable(true)]
  public Color BookmarkColor { get; set; }

  /// <summary>
  /// Bookmarks
  /// </summary>
  [DesignerBrowsable(false), EditorBrowsable(EditorBrowsableState.Never)]
  public BaseBookmarks Bookmarks {
    get => bookmarks;
    set => bookmarks = value;
  }

  /// <summary>
  /// Enables virtual spaces
  /// </summary>
  [DesignerDefault(false)]
  public bool VirtualSpace { get; set; }

  /// <summary>
  /// Strategy of search of end of folding block
  /// </summary>
  [DesignerDefault(FindEndOfFoldingBlockStrategy.Strategy1)]
  public FindEndOfFoldingBlockStrategy FindEndOfFoldingBlockStrategy { get; set; }

  /// <summary>
  /// Indicates if tab characters are accepted as input
  /// </summary>
  [DesignerDefault(true)]
  public bool AcceptsTab { get; set; }

  /// <summary>
  /// Indicates if return characters are accepted as input
  /// </summary>
  [DesignerDefault(true)]
  public bool AcceptsReturn { get; set; }

  /// <summary>
  /// Shows or hides the caret
  /// </summary>
  [DesignerDefault(true)]
  public bool CaretVisible {
    get => caretVisible;
    set {
      caretVisible = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Enables caret blinking
  /// </summary>
  [DesignerDefault(true)]
  public bool CaretBlinking { get; set; }

  /// <summary>
  /// Draw caret when the control is not focused
  /// </summary>
  [DesignerDefault(false)]
  public bool ShowCaretWhenInactive { get; set; }

  /// <summary>
  /// Color of border of text area
  /// </summary>
  public Color TextAreaBorderColor {
    get => textAreaBorderColor;
    set {
      textAreaBorderColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Type of border of text area
  /// </summary>
  public TextAreaBorderType TextAreaBorder {
    get => textAreaBorder;
    set {
      textAreaBorder = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Background color for current line
  /// </summary>
  public Color CurrentLineColor {
    get => currentLineColor;
    set {
      currentLineColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Background color for highlighting of changed lines
  /// </summary>
  public Color ChangedLineColor {
    get => changedLineColor;
    set {
      changedLineColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Fore color (default style color)
  /// </summary>

  /// <summary>
  /// Height of char in pixels (includes LineInterval)
  /// </summary>
  [DesignerBrowsable(false)]
  public int CharHeight {
    get => charHeight;
    set {
      charHeight = value;
      NeedRecalc();
      OnCharSizeChanged();
    }
  }

  /// <summary>
  /// Interval between lines (in pixels)
  /// </summary>
  [DesignerDefault(0)]
  public int LineInterval {
    get => lineInterval;
    set {
      lineInterval = value;
      SetFont(Font);
      Invalidate();
    }
  }

  /// <summary>
  /// Width of char in pixels
  /// </summary>
  [DesignerBrowsable(false)]
  public int CharWidth { get; set; }

  /// <summary>
  /// Spaces count for tab
  /// </summary>
  [DesignerDefault(4)]
  public int TabLength { get; set; }

  /// <summary>
  /// Text was changed
  /// </summary>
  [DesignerBrowsable(false)]
  public bool IsChanged {
    get => isChanged;
    set {
      if (!value)
        //clear line's IsChanged property
        lines.ClearIsChanged();

      isChanged = value;
    }
  }

  /// <summary>
  /// Text version
  /// </summary>
  /// <remarks>This counter is incremented each time changes the text</remarks>
  [DesignerBrowsable(false)]
  public int TextVersion { get; private set; }

  /// <summary>
  /// Read only
  /// </summary>
  [DesignerDefault(false)]
  public bool ReadOnly { get; set; }

  /// <summary>
  /// Shows line numbers.
  /// </summary>
  [DesignerDefault(true)]
  public bool ShowLineNumbers {
    get => showLineNumbers;
    set {
      showLineNumbers = value;
      NeedRecalc();
      Invalidate();
    }
  }

  /// <summary>
  /// Shows vertical lines between folding start line and folding end line.
  /// </summary>
  [DesignerDefault(false)]
  public bool ShowFoldingLines {
    get => showFoldingLines;
    set {
      showFoldingLines = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Rectangle where located text
  /// </summary>
  [DesignerBrowsable(false)]
  public Rectangle TextAreaRect {
    get {
      int rightPaddingStartX = LeftIndent + maxLineLength * CharWidth + Paddings.Left + 1;
      rightPaddingStartX = Math.Max(ClientSize.Width - Paddings.Right, rightPaddingStartX);
      int bottomPaddingStartY = TextHeight + Paddings.Top;
      bottomPaddingStartY = Math.Max(ClientSize.Height - Paddings.Bottom, bottomPaddingStartY);
      var top = Math.Max(0, Paddings.Top - 1) - VerticalScroll.Value;
      var left = LeftIndent - HorizontalScroll.Value - 2 + Math.Max(0, Paddings.Left - 1);
      var rect = Rectangle.FromLTRB(left, top, rightPaddingStartX - HorizontalScroll.Value, bottomPaddingStartY - VerticalScroll.Value);
      return rect;
    }
  }

  /// <summary>
  /// Color of line numbers.
  /// </summary>
  public Color LineNumberColor {
    get => lineNumberColor;
    set {
      lineNumberColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Start value of first line number.
  /// </summary>
  public uint LineNumberStartValue {
    get => lineNumberStartValue;
    set {
      lineNumberStartValue = value;
      needRecalc = true;
      Invalidate();
    }
  }

  /// <summary>
  /// To create your own line number formatting, you have to implement the abstract LineNumberFormatting class
  /// </summary>
  public LineNumberFormatting LineNumberFormatting {
    get => lineNumberFormatting;
    set {
      lineNumberFormatting = value;
      needRecalc = true;
      Invalidate();
    }
  }

  /// <summary>
  /// Background color of indent area
  /// </summary>
  public Color IndentBackColor {
    get => indentBackColor;
    set {
      indentBackColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Background color of padding area
  /// </summary>
  public Color PaddingBackColor {
    get => paddingBackColor;
    set {
      paddingBackColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Color of disabled component
  /// </summary>
  public Color DisabledColor { get; set; }

  /// <summary>
  /// Color of caret
  /// </summary>
  public Color CaretColor { get; set; }

  /// <summary>
  /// Wide caret
  /// </summary>
  [DesignerDefault(false)]
  public bool WideCaret { get; set; }

  /// <summary>
  /// Color of service lines (folding lines, borders of blocks etc.)
  /// </summary>
  public Color ServiceLinesColor {
    get => serviceLinesColor;
    set {
      serviceLinesColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Padings of text area
  /// </summary>
  [DesignerBrowsable(true)]
  public Padding Paddings { get; set; }

  /// <summary>
  /// --Do not use this property--
  /// </summary>
  [DesignerBrowsable(false), EditorBrowsable(EditorBrowsableState.Never)]
  public new Padding Padding {
    get { throw new NotImplementedException(); }
    set { throw new NotImplementedException(); }
  }

  //hide RTL
  [DesignerBrowsable(false), EditorBrowsable(EditorBrowsableState.Never)]
  public new bool RightToLeft {
    get { throw new NotImplementedException(); }
    set { throw new NotImplementedException(); }
  }

  /// <summary>
  /// Color of folding area indicator
  /// </summary>
  public Color FoldingIndicatorColor {
    get => foldingIndicatorColor;
    set {
      foldingIndicatorColor = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Enables folding indicator (left vertical line between folding bounds)
  /// </summary>
  [DesignerDefault(true)]
  public bool HighlightFoldingIndicator {
    get => highlightFoldingIndicator;
    set {
      highlightFoldingIndicator = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Left distance to text beginning
  /// </summary>
  [DesignerBrowsable(false)]
  public int LeftIndent { get; private set; }

  /// <summary>
  /// Left padding in pixels
  /// </summary>
  [DesignerDefault(0)]
  public int LeftPadding {
    get => leftPadding;
    set {
      leftPadding = value;
      Invalidate();
    }
  }

  /// <summary>
  /// This property draws vertical line after defined char position.
  /// Set to 0 for disable drawing of vertical line.
  /// </summary>
  [DesignerDefault(0)]
  public int PreferredLineWidth {
    get => preferredLineWidth;
    set {
      preferredLineWidth = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Styles
  /// </summary>
  [DesignerBrowsable(false)]
  public Style[] Styles => lines.Styles;

  /// <summary>
  /// Hotkeys. Do not use this property in your code, use HotkeysMapping property.
  /// </summary>
  [DesignerDefault("Tab=IndentIncrease, Escape=ClearHints, PgUp=GoPageUp, PgDn=GoPageDown, End=GoEnd, Home=GoHome, Left=GoLeft, Up=GoUp, Right=GoRight, Down=GoDown, Ins=ReplaceMode, Del=DeleteCharRight, F3=FindNext, Shift+Tab=IndentDecrease, Shift+PgUp=GoPageUpWithSelection, Shift+PgDn=GoPageDownWithSelection, Shift+End=GoEndWithSelection, Shift+Home=GoHomeWithSelection, Shift+Left=GoLeftWithSelection, Shift+Up=GoUpWithSelection, Shift+Right=GoRightWithSelection, Shift+Down=GoDownWithSelection, Shift+Ins=Paste, Shift+Del=Cut, Ctrl+Back=ClearWordLeft, Ctrl+Space=AutocompleteMenu, Ctrl+End=GoLastLine, Ctrl+Home=GoFirstLine, Ctrl+Left=GoWordLeft, Ctrl+Up=ScrollUp, Ctrl+Right=GoWordRight, Ctrl+Down=ScrollDown, Ctrl+Ins=Copy, Ctrl+Del=ClearWordRight, Ctrl+0=ZoomNormal, Ctrl+A=SelectAll, Ctrl+B=BookmarkLine, Ctrl+C=Copy, Ctrl+E=MacroExecute, Ctrl+F=FindDialog, Ctrl+G=GoToDialog, Ctrl+H=ReplaceDialog, Ctrl+I=AutoIndentChars, Ctrl+M=MacroRecord, Ctrl+N=GoNextBookmark, Ctrl+R=Redo, Ctrl+U=UpperCase, Ctrl+V=Paste, Ctrl+X=Cut, Ctrl+Z=Undo, Ctrl+Add=ZoomIn, Ctrl+Subtract=ZoomOut, Ctrl+OemMinus=NavigateBackward, Ctrl+Shift+End=GoLastLineWithSelection, Ctrl+Shift+Home=GoFirstLineWithSelection, Ctrl+Shift+Left=GoWordLeftWithSelection, Ctrl+Shift+Right=GoWordRightWithSelection, Ctrl+Shift+B=UnbookmarkLine, Ctrl+Shift+C=CommentSelected, Ctrl+Shift+N=GoPrevBookmark, Ctrl+Shift+U=LowerCase, Ctrl+Shift+OemMinus=NavigateForward, Alt+Back=Undo, Alt+Up=MoveSelectedLinesUp, Alt+Down=MoveSelectedLinesDown, Alt+F=FindChar, Alt+Shift+Left=GoLeft_ColumnSelectionMode, Alt+Shift+Up=GoUp_ColumnSelectionMode, Alt+Shift+Right=GoRight_ColumnSelectionMode, Alt+Shift+Down=GoDown_ColumnSelectionMode")]
  public string Hotkeys {
    get => HotkeysMapping.ToString();
    set => HotkeysMapping = HotkeysMapping.Parse(value);
  }

  /// <summary>
  /// Hotkeys mapping
  /// </summary>
  [DesignerBrowsable(false)]
  public HotkeysMapping HotkeysMapping { get; set; }

  /// <summary>
  /// Default text style
  /// This style is using when no one other TextStyle is not defined in Char.style
  /// </summary>
  [DesignerBrowsable(false)]
  public TextStyle DefaultStyle {
    get => lines.DefaultStyle;
    set => lines.DefaultStyle = value;
  }

  /// <summary>
  /// Style for rendering Selection area
  /// </summary>
  [DesignerBrowsable(false)]
  public SelectionStyle SelectionStyle { get; set; }

  /// <summary>
  /// Style for folded block rendering
  /// </summary>
  [DesignerBrowsable(false)]
  public TextStyle FoldedBlockStyle { get; set; }

  /// <summary>
  /// Style for brackets highlighting
  /// </summary>
  [DesignerBrowsable(false)]
  public MarkerStyle BracketsStyle { get; set; }

  /// <summary>
  /// Style for alternative brackets highlighting
  /// </summary>
  [DesignerBrowsable(false)]
  public MarkerStyle BracketsStyle2 { get; set; }

  /// <summary>
  /// Opening bracket for brackets highlighting.
  /// Set to '\x0' for disable brackets highlighting.
  /// </summary>
  [DesignerDefault('\x0')]
  public char LeftBracket { get; set; }

  /// <summary>
  /// Closing bracket for brackets highlighting.
  /// Set to '\x0' for disable brackets highlighting.
  /// </summary>
  [DesignerDefault('\x0')]
  public char RightBracket { get; set; }

  /// <summary>
  /// Alternative opening bracket for brackets highlighting.
  /// Set to '\x0' for disable brackets highlighting.
  /// </summary>
  [DesignerDefault('\x0')]
  public char LeftBracket2 { get; set; }

  /// <summary>
  /// Alternative closing bracket for brackets highlighting.
  /// Set to '\x0' for disable brackets highlighting.
  /// </summary>
  [DesignerDefault('\x0')]
  public char RightBracket2 { get; set; }

  /// <summary>
  /// Comment line prefix.
  /// </summary>
  [DesignerDefault("//")]
  public string CommentPrefix { get; set; }

  /// <summary>
  /// This property specifies which part of the text will be highlighted as you type (by built-in highlighter).
  /// </summary>
  /// <remarks>When a user enters text, a component refreshes highlighting (because the text was changed).
  /// This property specifies exactly which section of the text will be re-highlighted.
  /// This can be useful to highlight multi-line comments, for example.</remarks>
  public HighlightingRangeType HighlightingRangeType { get; set; }

  /// <summary>
  /// Is keyboard in replace mode (wide caret) ?
  /// </summary>
  [DesignerBrowsable(false)]
  public bool IsReplaceMode {
    get => isReplaceMode &&
               Selection.IsEmpty &&
               (!Selection.ColumnSelectionMode) &&
               Selection.Start.iChar < lines[Selection.Start.iLine].Count;
    set => isReplaceMode = value;
  }

  /// <summary>
  /// Allows text rendering several styles same time.
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(false)]
  public bool AllowSeveralTextStyleDrawing { get; set; }

  /// <summary>
  /// Allows to record macros.
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(true)]
  public bool AllowMacroRecording {
    get => macrosManager.AllowMacroRecordingByUser;
    set => macrosManager.AllowMacroRecordingByUser = value;
  }

  /// <summary>
  /// Allows AutoIndent. Inserts spaces before new line.
  /// </summary>
  [DesignerDefault(true)]
  public bool AutoIndent { get; set; }

  /// <summary>
  /// Does autoindenting in existing lines. It works only if AutoIndent is True.
  /// </summary>
  [DesignerDefault(true)]
  public bool AutoIndentExistingLines { get; set; }

  /// <summary>
  /// Minimal delay(ms) for delayed events (except TextChangedDelayed).
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(100)]
  public int DelayedEventsInterval {
    get => timer.Interval;
    set => timer.Interval = value;
  }

  /// <summary>
  /// Minimal delay(ms) for TextChangedDelayed event.
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(100)]
  public int DelayedTextChangedInterval {
    get => timer2.Interval;
    set => timer2.Interval = value;
  }

  /// <summary>
  /// Language for highlighting by built-in highlighter.
  /// </summary>
  [DesignerBrowsable(true)]
  public Language Language {
    get => language;
    set {
      language = value;
      if (SyntaxHighlighter != null)
        SyntaxHighlighter.InitStyleSchema(language);
      Invalidate();
    }
  }

  /// <summary>
  /// Syntax Highlighter
  /// </summary>
  [DesignerBrowsable(false)]
  public SyntaxHighlighter SyntaxHighlighter { get; set; }

  /// <summary>
  /// XML file with description of syntax highlighting.
  /// This property works only with Language == Language.Custom.
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(null)]
  public string DescriptionFile {
    get => descriptionFile;
    set {
      descriptionFile = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Position of left highlighted bracket.
  /// </summary>
  [DesignerBrowsable(false)]
  public Range LeftBracketPosition => leftBracketPosition;

  /// <summary>
  /// Position of right highlighted bracket.
  /// </summary>
  [DesignerBrowsable(false)]
  public Range RightBracketPosition => rightBracketPosition;

  /// <summary>
  /// Position of left highlighted alternative bracket.
  /// </summary>
  [DesignerBrowsable(false)]
  public Range LeftBracketPosition2 => leftBracketPosition2;

  /// <summary>
  /// Position of right highlighted alternative bracket.
  /// </summary>
  [DesignerBrowsable(false)]
  public Range RightBracketPosition2 => rightBracketPosition2;

  /// <summary>
  /// Start line index of current highlighted folding area. Return -1 if start of area is not found.
  /// </summary>
  [DesignerBrowsable(false)]
  public int StartFoldingLine => startFoldingLine;

  /// <summary>
  /// End line index of current highlighted folding area. Return -1 if end of area is not found.
  /// </summary>
  [DesignerBrowsable(false)]
  public int EndFoldingLine => endFoldingLine;

  /// <summary>
  /// TextSource
  /// </summary>
  [DesignerBrowsable(false)]
  public TextSource TextSource {
    get => lines;
    set => InitTextSource(value);
  }

  [DesignerBrowsable(false)]
  public bool HasSourceTextBox => SourceTextBox != null;

  /// <summary>
  /// The source of the text.
  /// Allows to get text from other FastColoredTextBox.
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(null)]
  //[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
  public FastColoredTextBox SourceTextBox {
    get => sourceTextBox;
    set {
      if (value == sourceTextBox)
        return;

      sourceTextBox = value;

      if (sourceTextBox == null) {
        InitTextSource(CreateTextSource());
        lines.InsertLine(0, TextSource.CreateLine());
        IsChanged = false;
      } else {
        InitTextSource(SourceTextBox.TextSource);
        isChanged = false;
      }
      Invalidate();
    }
  }

  /// <summary>Start and end of the visible range, without making one.</summary>
  internal (Place Start, Place End) VisiblePlaces => visibleRange != null
    ? (visibleRange.Start, visibleRange.End)
    : (PointToPlace(new Point(LeftIndent, 0)), PointToPlace(new Point(ClientSize.Width, ClientSize.Height)));

  /// <summary>
  /// Returns current visible range of text
  /// </summary>
  [DesignerBrowsable(false)]
  public Range VisibleRange {
    get {
      if (visibleRange != null)
        return visibleRange;
      return GetRange(
          PointToPlace(new Point(LeftIndent, 0)),
          PointToPlace(new Point(ClientSize.Width, ClientSize.Height))
          );
    }
  }

  /// <summary>
  /// Current selection range
  /// </summary>
  [DesignerBrowsable(false)]
  public Range Selection {
    get => selection;
    set {
      if (value == selection)
        return;

      selection.BeginUpdate();
      selection.Start = value.Start;
      selection.End = value.End;
      selection.EndUpdate();
      Invalidate();
    }
  }

  /// <summary>
  /// Background color.
  /// It is used if BackBrush is null.
  /// </summary>

  /// <summary>
  /// Background brush.
  /// If Null then BackColor is used.
  /// </summary>
  [DesignerBrowsable(false)]
  public Brush BackBrush {
    get => backBrush;
    set {
      backBrush = value;
      Invalidate();
    }
  }

  /// <summary>Scollbars visibility.</summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(true)]
  public bool ShowScrollBars {
    get => scrollBars;
    set {
      if (value == scrollBars) return;
      scrollBars = value;
      needRecalc = true;
      Invalidate();
    }
  }

  /// <summary>
  /// Multiline
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(true)]
  public bool Multiline {
    get => multiline;
    set {
      if (multiline == value) return;
      multiline = value;
      needRecalc = true;
      if (multiline) {
        base.AutoScroll = true;
        ShowScrollBars = true;
      } else {
        base.AutoScroll = false;
        ShowScrollBars = false;
        if (lines.Count > 1)
          lines.RemoveLine(1, lines.Count - 1);
        lines.Manager.ClearHistory();
      }
      Invalidate();
    }
  }

  /// <summary>
  /// WordWrap.
  /// </summary>
  [DesignerBrowsable(true)]
  [DesignerDefault(false)]
  public bool WordWrap {
    get => wordWrap;
    set {
      if (wordWrap == value) return;
      wordWrap = value;
      if (wordWrap)
        Selection.ColumnSelectionMode = false;
      NeedRecalc(false, true);
      //RecalcWordWrap(0, LinesCount - 1);
      Invalidate();
    }
  }

  /// <summary>
  /// WordWrap mode.
  /// </summary>
  [DesignerBrowsable(true)]
  public WordWrapMode WordWrapMode {
    get => wordWrapMode;
    set {
      if (wordWrapMode == value) return;
      wordWrapMode = value;
      NeedRecalc(false, true);
      //RecalcWordWrap(0, LinesCount - 1);
      Invalidate();
    }
  }

  /// <summary>
  /// If <c>true</c> then line breaks included into the selection will be selected too.
  /// Then line breaks will be shown as selected blank character.
  /// </summary>
  [DesignerDefault(true)]
  public bool SelectionHighlightingForLineBreaksEnabled {
    get => selectionHighlightingForLineBreaksEnabled;
    set {
      selectionHighlightingForLineBreaksEnabled = value;
      Invalidate();
    }
  }

  [DesignerBrowsable(false)]
  public FindForm findForm { get; private set; }

  [DesignerBrowsable(false)]
  public ReplaceForm replaceForm { get; private set; }

  /// <summary>
  /// Do not change this property
  /// </summary>

  /// <summary>
  /// Count of lines
  /// </summary>
  [DesignerBrowsable(false)]
  public int LinesCount => lines.Count;

  /// <summary>
  /// Gets or sets char and styleId for given place
  /// This property does not fire OnTextChanged event
  /// </summary>
  public Char this[Place place] {
    get => lines[place.iLine][place.iChar];
    set => lines[place.iLine][place.iChar] = value;
  }

  /// <summary>
  /// Gets Line
  /// </summary>
  public Line this[int iLine] {
    get => lines[iLine];
  }

  /// <summary>
  /// Text of control
  /// </summary>
  [DesignerBrowsable(true)]
  public override string Text {
    get {
      if (LinesCount == 0)
        return "";
      var sel = new Range(this);
      sel.SelectAll();
      return sel.Text;
    }

    set {
      if (value == Text && value != "")
        return;

      SetAsCurrentTB();

      Selection.ColumnSelectionMode = false;

      Selection.BeginUpdate();
      try {
        Selection.SelectAll();
        InsertText(value);
        GoHome();
      } finally {
        Selection.EndUpdate();
      }
    }
  }

  public int TextLength {
    get {
      if (LinesCount == 0)
        return 0;
      var sel = new Range(this);
      sel.SelectAll();
      return sel.Length;
    }
  }

  /// <summary>
  /// Text lines
  /// </summary>
  [DesignerBrowsable(false)]
  public IList<string> Lines => lines.GetLines();

  /// <summary>
  /// Gets colored text as HTML
  /// </summary>
  /// <remarks>For more flexibility you can use ExportToHTML class also</remarks>
  [DesignerBrowsable(false)]
  public string Html {
    get {
      var exporter = new ExportToHTML();
      exporter.UseNbsp = false;
      exporter.UseStyleTag = false;
      exporter.UseBr = false;
      return "<pre>" + exporter.GetHtml(this) + "</pre>";
    }
  }

  /// <summary>
  /// Gets colored text as RTF
  /// </summary>
  /// <remarks>For more flexibility you can use ExportToRTF class also</remarks>
  [DesignerBrowsable(false)]
  public string Rtf {
    get {
      var exporter = new ExportToRTF();
      return exporter.GetRtf(this);
    }
  }

  /// <summary>
  /// Text of current selection
  /// </summary>
  [DesignerBrowsable(false)]
  public string SelectedText {
    get => Selection.Text;
    set => InsertText(value);
  }

  /// <summary>
  /// Start position of selection
  /// </summary>
  [DesignerBrowsable(false)]
  public int SelectionStart {
    get => Math.Min(PlaceToPosition(Selection.Start), PlaceToPosition(Selection.End));
    set => Selection.Start = PositionToPlace(value);
  }

  /// <summary>
  /// Length of selected text
  /// </summary>
  [DesignerBrowsable(false)]
  [DesignerDefault(0)]
  public int SelectionLength {
    get => Selection.Length;
    set {
      if (value > 0)
        Selection.End = PositionToPlace(SelectionStart + value);
    }
  }

  /// <summary>
  /// Font
  /// </summary>
  /// <remarks>Use only monospaced font</remarks>
  public new Font Font {
    get => BaseFont;
    set {
      originalFont = value;
      settingFont = true;
      base.Font = value;
      settingFont = false;
      SetFont(value);
    }
  }

  /// <summary>Takes a font set through the base class, as a designer or a loop over controls does.</summary>
  protected override void OnFontChanged(EventArgs e) {
    if (!settingFont) {
      originalFont = base.Font;
      SetFont(originalFont);
    }

    base.OnFontChanged(e);
  }

  /// <summary>Resets the default style, whose brush comes from the fore color.</summary>
  protected override void OnForeColorChanged(EventArgs e) {
    lines?.InitDefaultStyle();
    base.OnForeColorChanged(e);
    Invalidate();
  }

  /// <summary>
  /// Pointer over the text; markers, the left indent and scrolling show their own for a while
  /// </summary>
  public new Cursor Cursor {
    get => base.Cursor;
    set {
      base.Cursor = value;
      defaultCursor = value;
    }
  }

  /// <summary>
  /// The editor scrolls itself: the value set is ignored
  /// </summary>
  [DesignerBrowsable(false), EditorBrowsable(EditorBrowsableState.Never)]
  public new bool AutoScroll {
    get => base.AutoScroll;
    set { }
  }

  /// <summary>
  /// The input method mode; any but Off, Disable and NoControl fits wide characters into the grid of columns
  /// </summary>
  [DesignerDefault(ImeMode.NoControl)]
  public ImeMode ImeMode { get; set; } = ImeMode.NoControl;

  /// <summary>
  /// The editor takes the focus also while it hosts hints with controls of their own
  /// </summary>
  protected override bool Focusable => true;

  /// <summary>
  /// Font
  /// </summary>
  /// <remarks>Use only monospaced font</remarks>
  private Font BaseFont {
    get => baseFont;
    set => baseFont = value;
  }

  public new Size AutoScrollMinSize {
    set {
      if (scrollBars) {
        if (!base.AutoScroll)
          base.AutoScroll = true;
        Size newSize = value;
        if (WordWrap && WordWrapMode != FastColoredTextBoxNS.WordWrapMode.Custom) {
          int maxWidth = GetMaxLineWordWrapedWidth();
          newSize = new Size(Math.Min(newSize.Width, maxWidth), newSize.Height);
        }
        base.AutoScrollMinSize = newSize;
      } else {
        if (base.AutoScroll)
          base.AutoScroll = false;
        base.AutoScrollMinSize = new Size(0, 0);
        VerticalScroll.Visible = false;
        HorizontalScroll.Visible = false;
        VerticalScroll.Maximum = Math.Max(0, value.Height - ClientSize.Height);
        HorizontalScroll.Maximum = Math.Max(0, value.Width - ClientSize.Width);
        localAutoScrollMinSize = value;
      }
    }

    get {
      if (scrollBars)
        return base.AutoScrollMinSize;
      else
        //return new Size(HorizontalScroll.Maximum, VerticalScroll.Maximum);
        return localAutoScrollMinSize;
    }
  }

  /// <summary>
  /// Is undo enabled?
  /// </summary>
  [DesignerBrowsable(false)]
  public bool UndoEnabled => lines.Manager.UndoEnabled;

  /// <summary>
  /// Is redo enabled?
  /// </summary>
  [DesignerBrowsable(false)]
  public bool RedoEnabled => lines.Manager.RedoEnabled;

  /// <summary>
  /// Range of all text
  /// </summary>
  [DesignerBrowsable(false)]
  public Range Range => new Range(this, new Place(0, 0), new Place(lines[lines.Count - 1].Count, lines.Count - 1));

  /// <summary>
  /// Color of selected area
  /// </summary>
  public virtual Color SelectionColor {
    get => selectionColor;
    set {
      selectionColor = value;
      if (selectionColor.A == 255)
        selectionColor = Color.FromArgb(60, selectionColor);
      SelectionStyle = new SelectionStyle(new SolidBrush(selectionColor));
      Invalidate();
    }
  }

  /// <summary>
  /// Reserved space for line number characters.
  /// If smaller than needed (e. g. line count >= 10 and this value set to 1) this value will have no impact.
  /// If you want to reserve space, e. g. for line numbers >= 10 or >= 100 than you can set this value to 2 or 3 or higher.
  /// </summary>
  [DesignerDefault(1)]
  public int ReservedCountOfLineNumberChars {
    get => reservedCountOfLineNumberChars;
    set {
      reservedCountOfLineNumberChars = value;
      NeedRecalc();
      Invalidate();
    }
  }

  /// <summary>
  /// Default size of the markers
  /// </summary>
  [DesignerBrowsable(false)]
  [DesignerDefault(0)]
  public int DefaultMarkerSize {
    get => defaultMarkerSize;
    set {
      defaultMarkerSize = value;
      Invalidate();
    }
  }

  /// <summary>
  /// Enables AutoIndentChars mode
  /// </summary>
  [DesignerDefault(true)]
  public bool AutoIndentChars { get; set; }

  /// <summary>
  /// Regex patterns for AutoIndentChars (one regex per line)
  /// </summary>
  [DesignerDefault(@"^\s*[\w\.]+\s*(?<range>=)\s*(?<range>[^;]+);")]
  public string AutoIndentCharsPatterns { get; set; }

  /// <summary>
  /// Zooming (in percentages)
  /// </summary>
  [DesignerBrowsable(false)]
  public int Zoom {
    get => zoom;
    set {
      zoom = value;
      DoZoom(zoom / 100f);
      OnZoomChanged();
    }
  }
}
