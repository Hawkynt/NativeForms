namespace FastColoredTextBoxNS;

/// <summary>
/// Fast colored textbox
/// </summary>
public partial class FastColoredTextBox : UserControl, ISupportInitialize {
  internal const int minLeftIndent = 8;
  private const int maxBracketSearchIterations = 1000;
  private const int maxLinesForFolding = 3000;
  private const int minLinesForAccuracy = 100000;
  public readonly List<LineInfo> LineInfos = new List<LineInfo>();
  private readonly Range selection;
  private readonly Timer timer = new Timer();
  private readonly Timer timer2 = new Timer();
  private readonly Timer timer3 = new Timer();
  private List<VisualMarker> visibleMarkers = new List<VisualMarker>();
  private List<VisualMarker> previousMarkers = new List<VisualMarker>();
  public int TextHeight;
  public bool AllowInsertRemoveLines = true;
  private Brush backBrush;
  private BaseBookmarks bookmarks;
  private bool caretVisible;
  private Color changedLineColor;
  private int charHeight;
  private Color currentLineColor;
  private Cursor defaultCursor;
  private Range delayedTextChangedRange;
  private string descriptionFile;
  private int endFoldingLine = -1;
  private Color foldingIndicatorColor;
  protected Dictionary<int, int> foldingPairs = new Dictionary<int, int>();
  private bool handledChar;
  private bool keyReachedEditor;
  private bool highlightFoldingIndicator;
  private Hints hints;
  private Color indentBackColor;
  private bool isChanged;
  private bool isLineSelect;
  private bool isReplaceMode;
  private Language language;
  private Keys lastModifiers;
  private Point lastMouseCoord;
  private DateTime lastNavigatedDateTime;
  private Range leftBracketPosition;
  private Range leftBracketPosition2;
  private int leftPadding;
  private int lineInterval;
  private Color lineNumberColor;
  private uint lineNumberStartValue;
  private LineNumberFormatting lineNumberFormatting;
  private int lineSelectFrom;
  private TextSource lines;
  private int maxLineLength;
  private bool mouseIsDrag;
  private bool mouseIsDragDrop;
  private bool multiline;
  protected bool needRecalc;
  protected bool needRecalcWordWrap;
  private Point needRecalcWordWrapInterval;
  private bool needRecalcFoldingLines;
  private bool needRiseSelectionChangedDelayed;
  private bool needRiseTextChangedDelayed;
  private bool needRiseVisibleRangeChangedDelayed;
  private Color paddingBackColor;
  private int preferredLineWidth;
  private Range rightBracketPosition;
  private Range rightBracketPosition2;
  private bool scrollBars;
  private Color selectionColor;
  private Color serviceLinesColor;
  private bool showFoldingLines;
  private bool showLineNumbers;
  private FastColoredTextBox sourceTextBox;
  private int startFoldingLine = -1;
  private int updating;
  private Range updatingRange;
  private Range visibleRange;
  private bool wordWrap;
  private WordWrapMode wordWrapMode = WordWrapMode.WordWrapControlWidth;
  private int reservedCountOfLineNumberChars = 1;
  private int zoom = 100;
  private Size localAutoScrollMinSize;

  /// <summary>
  /// Constructor
  /// </summary>
  public FastColoredTextBox() {
    this.MouseDoubleClick += static (sender, e) => ((FastColoredTextBox)sender).OnMouseDoubleClick(e);
    //append monospace font
    Font = new Font(FontFamily.GenericMonospace, 9.75f);
    //create one line
    InitTextSource(CreateTextSource());
    if (lines.Count == 0)
      lines.InsertLine(0, lines.CreateLine());
    selection = new Range(this) { Start = new Place(0, 0) };
    //default settings
    Cursor = Cursors.IBeam;
    BackColor = Color.White;
    LineNumberColor = Color.Teal;
    IndentBackColor = Color.WhiteSmoke;
    ServiceLinesColor = Color.Silver;
    FoldingIndicatorColor = Color.Green;
    CurrentLineColor = Color.Transparent;
    ChangedLineColor = Color.Transparent;
    HighlightFoldingIndicator = true;
    ShowLineNumbers = true;
    TabLength = 4;
    FoldedBlockStyle = new FoldedBlockStyle(Brushes.Gray, null, FontStyle.Regular);
    SelectionColor = Color.Blue;
    BracketsStyle = new MarkerStyle(new SolidBrush(Color.FromArgb(80, Color.Lime)));
    BracketsStyle2 = new MarkerStyle(new SolidBrush(Color.FromArgb(60, Color.Red)));
    DelayedEventsInterval = 100;
    DelayedTextChangedInterval = 100;
    AllowSeveralTextStyleDrawing = false;
    LeftBracket = '\x0';
    RightBracket = '\x0';
    LeftBracket2 = '\x0';
    RightBracket2 = '\x0';
    SyntaxHighlighter = new SyntaxHighlighter(this);
    language = Language.Custom;
    PreferredLineWidth = 0;
    needRecalc = true;
    lastNavigatedDateTime = DateTime.Now;
    AutoIndent = true;
    AutoIndentExistingLines = true;
    CommentPrefix = "//";
    lineNumberStartValue = 1;
    multiline = true;
    scrollBars = true;
    AcceptsTab = true;
    AcceptsReturn = true;
    caretVisible = true;
    CaretColor = Color.Black;
    WideCaret = false;
    Paddings = new Padding(0, 0, 0, 0);
    PaddingBackColor = Color.Transparent;
    DisabledColor = Color.FromArgb(100, 180, 180, 180);
    needRecalcFoldingLines = true;
    AllowDrop = true;
    FindEndOfFoldingBlockStrategy = FindEndOfFoldingBlockStrategy.Strategy1;
    VirtualSpace = false;
    bookmarks = new Bookmarks(this);
    BookmarkColor = Color.PowderBlue;
    ToolTip = new ToolTip();
    timer3.Interval = 500;
    hints = new Hints(this);
    SelectionHighlightingForLineBreaksEnabled = true;
    textAreaBorder = TextAreaBorderType.None;
    textAreaBorderColor = Color.Black;
    macrosManager = new MacrosManager(this);
    HotkeysMapping = new HotkeysMapping();
    HotkeysMapping.InitDefault();
    WordWrapAutoIndent = true;
    FoldedBlocks = new Dictionary<int, int>();
    AutoCompleteBrackets = false;
    AutoIndentCharsPatterns = @"^\s*[\w\.]+(\s\w+)?\s*(?<range>=)\s*(?<range>[^;=]+);
^\s*(case|default)\s*[^:]*(?<range>:)\s*(?<range>[^;]+);";
    AutoIndentChars = true;
    CaretBlinking = true;
    ServiceColors = new ServiceColors();
    //
    base.AutoScroll = true;
    timer.Tick += timer_Tick;
    timer2.Tick += timer2_Tick;
    timer3.Tick += timer3_Tick;
    caretTimer.Tick += caretTimer_Tick;
    recordingTimer.Tick += recordingTimer_Tick;
    middleClickScrollingTimer.Tick += middleClickScrollingTimer_Tick;
  }

  private char[] autoCompleteBracketsList = { '(', ')', '{', '}', '[', ']', '"', '"', '\'', '\'' };
  MacrosManager macrosManager;
  Color textAreaBorderColor;
  TextAreaBorderType textAreaBorder;
  private bool selectionHighlightingForLineBreaksEnabled;

  Font baseFont;
  bool settingFont;

  /// <summary>
  /// Indicates that IME is allowed (for CJK language entering)
  /// </summary>
  [DesignerBrowsable(false)]
  public bool ImeAllowed => ImeMode != ImeMode.Disable &&
                 ImeMode != ImeMode.Off &&
                 ImeMode != ImeMode.NoControl;

  private int LeftIndentLine => LeftIndent - minLeftIndent / 2 - 3;
  private int defaultMarkerSize = 8;

  /// <summary>
  /// Invalidates the entire surface of the control and causes the control to be redrawn.
  /// This method is thread safe and does not require Invoke.
  /// </summary>
  public new void Invalidate() {
    if (InvokeRequired)
      BeginInvoke(Invalidate);
    else
      base.Invalidate();
  }

  protected virtual TextSource CreateTextSource() {
    return new TextSource(this);
  }

  private void SetAsCurrentTB() {
    TextSource.CurrentTB = this;
  }

  protected virtual void InitTextSource(TextSource ts) {
    if (lines != null) {
      lines.LineInserted -= ts_LineInserted;
      lines.LineRemoved -= ts_LineRemoved;
      lines.TextChanged -= ts_TextChanged;
      lines.RecalcNeeded -= ts_RecalcNeeded;
      lines.RecalcWordWrap -= ts_RecalcWordWrap;
      lines.TextChanging -= ts_TextChanging;

      lines.Dispose();
    }

    LineInfos.Clear();
    ClearHints();
    if (Bookmarks != null)
      Bookmarks.Clear();

    lines = ts;

    if (ts != null) {
      ts.LineInserted += ts_LineInserted;
      ts.LineRemoved += ts_LineRemoved;
      ts.TextChanged += ts_TextChanged;
      ts.RecalcNeeded += ts_RecalcNeeded;
      ts.RecalcWordWrap += ts_RecalcWordWrap;
      ts.TextChanging += ts_TextChanging;

      while (LineInfos.Count < ts.Count)
        LineInfos.Add(new LineInfo(-1));
    }

    isChanged = false;
    needRecalc = true;
  }

  Dictionary<Timer, Timer> timersToReset = new Dictionary<Timer, Timer>();
  List<Control> tempHintsList = new List<Control>();
  bool findCharMode;
  static Dictionary<FCTBAction, bool> scrollActions = new Dictionary<FCTBAction, bool>() { { FCTBAction.ScrollDown, true }, { FCTBAction.ScrollUp, true }, { FCTBAction.ZoomOut, true }, { FCTBAction.ZoomIn, true }, { FCTBAction.ZoomNormal, true } };
  Font originalFont;
  const int WM_KEYDOWN = 0x100;
  const int WM_CHAR = 0x102;
  const int WM_SYSKEYDOWN = 0x104;
  protected Range draggedRange;

  /// <summary>
  /// Call this method before multiple text changing
  /// </summary>
  public void BeginUpdate() {
    if (updating == 0)
      updatingRange = null;
    updating++;
  }

  /// <summary>
  /// Call this method after multiple text changing
  /// </summary>
  public void EndUpdate() {
    updating--;

    if (updating == 0 && updatingRange != null) {
      updatingRange.Expand();
      OnTextChanged(updatingRange);
    }
  }

  protected override void Dispose(bool disposing) {
    base.Dispose(disposing);
    if (disposing) {
      if (SyntaxHighlighter != null)
        SyntaxHighlighter.Dispose();
      timer.Dispose();
      timer2.Dispose();
      timer3.Dispose();
      caretTimer.Dispose();
      recordingTimer.Dispose();
      middleClickScrollingTimer.Dispose();

      if (findForm != null)
        findForm.Dispose();

      if (replaceForm != null)
        replaceForm.Dispose();

      if (TextSource != null)
        TextSource.Dispose();

      if (ToolTip != null)
        ToolTip.Dispose();
    }
  }

  void ISupportInitialize.BeginInit() {
    //
  }

  void ISupportInitialize.EndInit() {
    OnTextChanged();
    Selection.Start = Place.Empty;
    DoCaretVisible();
    IsChanged = false;
    ClearUndo();
  }

  private bool IsDragDrop { get; set; }
  private bool middleClickScrollingActivated;
  private Point middleClickScrollingOriginPoint;
  private Point middleClickScrollingOriginScroll;
  private readonly Timer middleClickScrollingTimer = new Timer();
  private ScrollDirection middleClickScollDirection = ScrollDirection.None;

  private class LineYComparer : IComparer<LineInfo> {
    public int Y;

    public int Compare(LineInfo x, LineInfo y) {
      if (x.startY == -10)
        return -y.startY.CompareTo(Y);
      else
        return x.startY.CompareTo(Y);
    }

  }
}
