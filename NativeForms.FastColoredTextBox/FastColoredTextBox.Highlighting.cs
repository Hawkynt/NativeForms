namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>
  /// Returns list of styles of given place
  /// </summary>
  public List<Style> GetStylesOfChar(Place place) {
    var result = new List<Style>();
    if (place.iLine < LinesCount && place.iChar < this[place.iLine].Count) {
      var s = (ushort)this[place].style;
      for (int i = 0; i < 16; i++)
        if ((s & ((ushort)1) << i) != 0)
          result.Add(Styles[i]);
    }

    return result;
  }

  /// <summary>
  /// Add new style
  /// </summary>
  /// <returns>Layer index of this style</returns>
  public int AddStyle(Style style) {
    if (style == null) return -1;

    int i = GetStyleIndex(style);
    if (i >= 0)
      return i;

    i = CheckStylesBufferSize();
    Styles[i] = style;
    return i;
  }

  /// <summary>
  /// Checks if the styles buffer has enough space to add one
  /// more element. If not, an exception is thrown. Otherwise,
  /// the index of a free slot is returned.
  /// </summary>
  /// <returns>Index of free styles buffer slot</returns>
  /// <exception cref="Exception">If maximum count of styles is exceeded</exception>
  public int CheckStylesBufferSize() {
    int i;
    for (i = Styles.Length - 1; i >= 0; i--)
      if (Styles[i] != null)
        break;

    i++;
    if (i >= Styles.Length)
      throw new Exception("Maximum count of Styles is exceeded.");

    return i;
  }

  /// <summary>
  /// Clear buffer of styles
  /// </summary>
  public void ClearStylesBuffer() {
    for (int i = 0; i < Styles.Length; i++)
      Styles[i] = null;
  }

  /// <summary>
  /// Clear style of all text
  /// </summary>
  public void ClearStyle(StyleIndex styleIndex) {
    foreach (Line line in lines)
      line.ClearStyle(styleIndex);

    for (int i = 0; i < LineInfos.Count; i++)
      SetVisibleState(i, VisibleState.Visible);

    Invalidate();
  }

  /// <summary>
  /// Returns index of the style in Styles
  /// -1 otherwise
  /// </summary>
  /// <param name="style"></param>
  /// <returns>Index of the style in Styles</returns>
  public int GetStyleIndex(Style style) {
    return Array.IndexOf(Styles, style);
  }

  /// <summary>
  /// Returns StyleIndex mask of given styles
  /// </summary>
  /// <param name="styles"></param>
  /// <returns>StyleIndex mask of given styles</returns>
  public StyleIndex GetStyleIndexMask(Style[] styles) {
    StyleIndex mask = StyleIndex.None;
    foreach (Style style in styles) {
      int i = GetStyleIndex(style);
      if (i >= 0)
        mask |= Range.ToStyleIndex(i);
    }

    return mask;
  }

  internal int GetOrSetStyleLayerIndex(Style style) {
    int i = GetStyleIndex(style);
    if (i < 0)
      i = AddStyle(style);
    return i;
  }

  private bool DoAutocompleteBrackets(char c) {
    if (AutoCompleteBrackets) {
      if (!Selection.ColumnSelectionMode)
        for (int i = 1; i < autoCompleteBracketsList.Length; i += 2)
          if (c == autoCompleteBracketsList[i] && c == Selection.CharAfterStart) {
            Selection.GoRight();
            return true;
          }

      for (int i = 0; i < autoCompleteBracketsList.Length; i += 2)
        if (c == autoCompleteBracketsList[i]) {
          InsertBrackets(autoCompleteBracketsList[i], autoCompleteBracketsList[i + 1]);
          return true;
        }
    }
    return false;
  }

  private bool InsertBrackets(char left, char right) {
    if (Selection.ColumnSelectionMode) {
      var range = Selection.Clone();
      range.Normalize();
      Selection.BeginUpdate();
      BeginAutoUndo();
      Selection = new Range(this, range.Start.iChar, range.Start.iLine, range.Start.iChar, range.End.iLine) { ColumnSelectionMode = true };
      InsertChar(left);
      Selection = new Range(this, range.End.iChar + 1, range.Start.iLine, range.End.iChar + 1, range.End.iLine) { ColumnSelectionMode = true };
      InsertChar(right);
      if (range.IsEmpty)
        Selection = new Range(this, range.End.iChar + 1, range.Start.iLine, range.End.iChar + 1, range.End.iLine) { ColumnSelectionMode = true };
      EndAutoUndo();
      Selection.EndUpdate();
    } else
      if (Selection.IsEmpty) {
        InsertText(left + "" + right);
        Selection.GoLeft();
      } else
        InsertText(left + SelectedText + right);

    return true;
  }

  private void ClearBracketsPositions() {
    leftBracketPosition = null;
    rightBracketPosition = null;
    leftBracketPosition2 = null;
    rightBracketPosition2 = null;
  }

  /// <summary>
  /// Highlights brackets around caret
  /// </summary>
  private void HighlightBrackets(char LeftBracket, char RightBracket, ref Range leftBracketPosition, ref Range rightBracketPosition) {
    switch (BracketsHighlightStrategy) {
      case BracketsHighlightStrategy.Strategy1: HighlightBrackets1(LeftBracket, RightBracket, ref leftBracketPosition, ref rightBracketPosition); break;
      case BracketsHighlightStrategy.Strategy2: HighlightBrackets2(LeftBracket, RightBracket, ref leftBracketPosition, ref rightBracketPosition); break;
    }
  }

  private void HighlightBrackets1(char LeftBracket, char RightBracket, ref Range leftBracketPosition, ref Range rightBracketPosition) {
    if (!Selection.IsEmpty)
      return;
    if (LinesCount == 0)
      return;
    //
    Range oldLeftBracketPosition = leftBracketPosition;
    Range oldRightBracketPosition = rightBracketPosition;
    var range = GetBracketsRange(Selection.Start, LeftBracket, RightBracket, true);

    if (range != null) {
      leftBracketPosition = new Range(this, range.Start, new Place(range.Start.iChar + 1, range.Start.iLine));
      rightBracketPosition = new Range(this, new Place(range.End.iChar - 1, range.End.iLine), range.End);
    }

    if (oldLeftBracketPosition != leftBracketPosition ||
        oldRightBracketPosition != rightBracketPosition)
      Invalidate();
  }

  /// <summary>
  /// Returns range between brackets (or null if not found)
  /// </summary>
  public Range GetBracketsRange(Place placeInsideBrackets, char leftBracket, char rightBracket, bool includeBrackets) {
    var startRange = new Range(this, placeInsideBrackets, placeInsideBrackets);
    var range = startRange.Clone();

    Range leftBracketPosition = null;
    Range rightBracketPosition = null;

    int counter = 0;
    int maxIterations = maxBracketSearchIterations;
    while (range.GoLeftThroughFolded()) //move caret left
    {
      if (range.CharAfterStart == leftBracket) counter++;
      if (range.CharAfterStart == rightBracket) counter--;
      if (counter == 1) {
        range.Start = new Place(range.Start.iChar + (!includeBrackets ? 1 : 0), range.Start.iLine);
        leftBracketPosition = range;
        break;
      }
      //
      maxIterations--;
      if (maxIterations <= 0) break;
    }
    //
    range = startRange.Clone();
    counter = 0;
    maxIterations = maxBracketSearchIterations;
    do {
      if (range.CharAfterStart == leftBracket) counter++;
      if (range.CharAfterStart == rightBracket) counter--;
      if (counter == -1) {
        range.End = new Place(range.Start.iChar + (includeBrackets ? 1 : 0), range.Start.iLine);
        rightBracketPosition = range;
        break;
      }
      //
      maxIterations--;
      if (maxIterations <= 0) break;
    } while (range.GoRightThroughFolded()); //move caret right

    if (leftBracketPosition != null && rightBracketPosition != null)
      return new Range(this, leftBracketPosition.Start, rightBracketPosition.End);
    else
      return null;
  }

  private void HighlightBrackets2(char LeftBracket, char RightBracket, ref Range leftBracketPosition, ref Range rightBracketPosition) {
    if (!Selection.IsEmpty)
      return;
    if (LinesCount == 0)
      return;
    //
    Range oldLeftBracketPosition = leftBracketPosition;
    Range oldRightBracketPosition = rightBracketPosition;
    Range range = Selection.Clone(); //need clone because we will move caret

    bool found = false;
    int counter = 0;
    int maxIterations = maxBracketSearchIterations;
    if (range.CharBeforeStart == RightBracket) {
      rightBracketPosition = new Range(this, range.Start.iChar - 1, range.Start.iLine, range.Start.iChar, range.Start.iLine);
      while (range.GoLeftThroughFolded()) //move caret left
      {
        if (range.CharAfterStart == LeftBracket) counter++;
        if (range.CharAfterStart == RightBracket) counter--;
        if (counter == 0) {
          //highlighting
          range.End = new Place(range.Start.iChar + 1, range.Start.iLine);
          leftBracketPosition = range;
          found = true;
          break;
        }
        //
        maxIterations--;
        if (maxIterations <= 0) break;
      }
    }
    //
    range = Selection.Clone(); //need clone because we will move caret
    counter = 0;
    maxIterations = maxBracketSearchIterations;
    if (!found)
      if (range.CharAfterStart == LeftBracket) {
        leftBracketPosition = new Range(this, range.Start.iChar, range.Start.iLine, range.Start.iChar + 1, range.Start.iLine);
        do {
          if (range.CharAfterStart == LeftBracket) counter++;
          if (range.CharAfterStart == RightBracket) counter--;
          if (counter == 0) {
            //highlighting
            range.End = new Place(range.Start.iChar + 1, range.Start.iLine);
            rightBracketPosition = range;
            found = true;
            break;
          }
          //
          maxIterations--;
          if (maxIterations <= 0) break;
        } while (range.GoRightThroughFolded()); //move caret right
      }

    if (oldLeftBracketPosition != leftBracketPosition || oldRightBracketPosition != rightBracketPosition)
      Invalidate();
  }

  public virtual void OnSyntaxHighlight(TextChangedEventArgs args) {

    Range range;

    switch (HighlightingRangeType) {
      case HighlightingRangeType.VisibleRange:
        range = VisibleRange.GetUnionWith(args.ChangedRange);
        break;
      case HighlightingRangeType.AllTextRange:
        range = Range;
        break;
      default:
        range = args.ChangedRange;
        break;
    }

    if (SyntaxHighlighter != null) {
      if (Language == Language.Custom && !string.IsNullOrEmpty(DescriptionFile))
        SyntaxHighlighter.HighlightSyntax(DescriptionFile, range);
      else
        SyntaxHighlighter.HighlightSyntax(Language, range);
    }

  }
}
