using KeyData = Hawkynt.NativeForms.Keys;

namespace FastColoredTextBoxNS;

/// <summary>
/// Dictionary of shortcuts for FCTB
/// </summary>
public class HotkeysMapping : SortedDictionary<Keys, FCTBAction> {
  public virtual void InitDefault() {
    this[KeyData.Control | KeyData.G] = FCTBAction.GoToDialog;
    this[KeyData.Control | KeyData.F] = FCTBAction.FindDialog;
    this[KeyData.Alt | KeyData.F] = FCTBAction.FindChar;
    this[KeyData.F3] = FCTBAction.FindNext;
    this[KeyData.Control | KeyData.H] = FCTBAction.ReplaceDialog;
    this[KeyData.Control | KeyData.C] = FCTBAction.Copy;
    this[KeyData.Control | KeyData.Shift | KeyData.C] = FCTBAction.CommentSelected;
    this[KeyData.Control | KeyData.X] = FCTBAction.Cut;
    this[KeyData.Control | KeyData.V] = FCTBAction.Paste;
    this[KeyData.Control | KeyData.A] = FCTBAction.SelectAll;
    this[KeyData.Control | KeyData.Z] = FCTBAction.Undo;
    this[KeyData.Control | KeyData.R] = FCTBAction.Redo;
    this[KeyData.Control | KeyData.U] = FCTBAction.UpperCase;
    this[KeyData.Shift | KeyData.Control | KeyData.U] = FCTBAction.LowerCase;
    this[KeyData.Control | KeyData.OemMinus] = FCTBAction.NavigateBackward;
    this[KeyData.Control | KeyData.Shift | KeyData.OemMinus] = FCTBAction.NavigateForward;
    this[KeyData.Control | KeyData.B] = FCTBAction.BookmarkLine;
    this[KeyData.Control | KeyData.Shift | KeyData.B] = FCTBAction.UnbookmarkLine;
    this[KeyData.Control | KeyData.N] = FCTBAction.GoNextBookmark;
    this[KeyData.Control | KeyData.Shift | KeyData.N] = FCTBAction.GoPrevBookmark;
    this[KeyData.Alt | KeyData.Back] = FCTBAction.Undo;
    this[KeyData.Control | KeyData.Back] = FCTBAction.ClearWordLeft;
    this[KeyData.Insert] = FCTBAction.ReplaceMode;
    this[KeyData.Control | KeyData.Insert] = FCTBAction.Copy;
    this[KeyData.Shift | KeyData.Insert] = FCTBAction.Paste;
    this[KeyData.Delete] = FCTBAction.DeleteCharRight;
    this[KeyData.Control | KeyData.Delete] = FCTBAction.ClearWordRight;
    this[KeyData.Shift | KeyData.Delete] = FCTBAction.Cut;
    this[KeyData.Left] = FCTBAction.GoLeft;
    this[KeyData.Shift | KeyData.Left] = FCTBAction.GoLeftWithSelection;
    this[KeyData.Control | KeyData.Left] = FCTBAction.GoWordLeft;
    this[KeyData.Control | KeyData.Shift | KeyData.Left] = FCTBAction.GoWordLeftWithSelection;
    this[KeyData.Alt | KeyData.Shift | KeyData.Left] = FCTBAction.GoLeft_ColumnSelectionMode;
    this[KeyData.Right] = FCTBAction.GoRight;
    this[KeyData.Shift | KeyData.Right] = FCTBAction.GoRightWithSelection;
    this[KeyData.Control | KeyData.Right] = FCTBAction.GoWordRight;
    this[KeyData.Control | KeyData.Shift | KeyData.Right] = FCTBAction.GoWordRightWithSelection;
    this[KeyData.Alt | KeyData.Shift | KeyData.Right] = FCTBAction.GoRight_ColumnSelectionMode;
    this[KeyData.Up] = FCTBAction.GoUp;
    this[KeyData.Shift | KeyData.Up] = FCTBAction.GoUpWithSelection;
    this[KeyData.Alt | KeyData.Shift | KeyData.Up] = FCTBAction.GoUp_ColumnSelectionMode;
    this[KeyData.Alt | KeyData.Up] = FCTBAction.MoveSelectedLinesUp;
    this[KeyData.Control | KeyData.Up] = FCTBAction.ScrollUp;
    this[KeyData.Down] = FCTBAction.GoDown;
    this[KeyData.Shift | KeyData.Down] = FCTBAction.GoDownWithSelection;
    this[KeyData.Alt | KeyData.Shift | KeyData.Down] = FCTBAction.GoDown_ColumnSelectionMode;
    this[KeyData.Alt | KeyData.Down] = FCTBAction.MoveSelectedLinesDown;
    this[KeyData.Control | KeyData.Down] = FCTBAction.ScrollDown;
    this[KeyData.PageUp] = FCTBAction.GoPageUp;
    this[KeyData.Shift | KeyData.PageUp] = FCTBAction.GoPageUpWithSelection;
    this[KeyData.PageDown] = FCTBAction.GoPageDown;
    this[KeyData.Shift | KeyData.PageDown] = FCTBAction.GoPageDownWithSelection;
    this[KeyData.Home] = FCTBAction.GoHome;
    this[KeyData.Shift | KeyData.Home] = FCTBAction.GoHomeWithSelection;
    this[KeyData.Control | KeyData.Home] = FCTBAction.GoFirstLine;
    this[KeyData.Control | KeyData.Shift | KeyData.Home] = FCTBAction.GoFirstLineWithSelection;
    this[KeyData.End] = FCTBAction.GoEnd;
    this[KeyData.Shift | KeyData.End] = FCTBAction.GoEndWithSelection;
    this[KeyData.Control | KeyData.End] = FCTBAction.GoLastLine;
    this[KeyData.Control | KeyData.Shift | KeyData.End] = FCTBAction.GoLastLineWithSelection;
    this[KeyData.Escape] = FCTBAction.ClearHints;
    this[KeyData.Control | KeyData.M] = FCTBAction.MacroRecord;
    this[KeyData.Control | KeyData.E] = FCTBAction.MacroExecute;
    this[KeyData.Control | KeyData.Space] = FCTBAction.AutocompleteMenu;
    this[KeyData.Tab] = FCTBAction.IndentIncrease;
    this[KeyData.Shift | KeyData.Tab] = FCTBAction.IndentDecrease;
    this[KeyData.Control | KeyData.Subtract] = FCTBAction.ZoomOut;
    this[KeyData.Control | KeyData.Add] = FCTBAction.ZoomIn;
    this[KeyData.Control | KeyData.D0] = FCTBAction.ZoomNormal;
    this[KeyData.Control | KeyData.I] = FCTBAction.AutoIndentChars;
  }

  public override string ToString() {
    var cult = Thread.CurrentThread.CurrentUICulture;
    Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;
    StringBuilder sb = new StringBuilder();
    var kc = new KeysConverter();
    foreach (var pair in this) {
      sb.AppendFormat("{0}={1}, ", kc.ConvertToString(pair.Key), pair.Value);
    }

    if (sb.Length > 1)
      sb.Remove(sb.Length - 2, 2);
    Thread.CurrentThread.CurrentUICulture = cult;

    return sb.ToString();
  }

  public static HotkeysMapping Parse(string s) {
    var result = new HotkeysMapping();
    result.Clear();
    var cult = Thread.CurrentThread.CurrentUICulture;
    Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;

    var kc = new KeysConverter();

    foreach (var p in s.Split(',')) {
      var pp = p.Split('=');
      var k = (KeyData)kc.ConvertFromString(pp[0].Trim());
      var a = Enum.Parse<FCTBAction>(pp[1].Trim());
      result[k] = a;
    }

    Thread.CurrentThread.CurrentUICulture = cult;

    return result;
  }
}

/// <summary>
/// Actions for shortcuts
/// </summary>
public enum FCTBAction {
  None,
  AutocompleteMenu,
  AutoIndentChars,
  BookmarkLine,
  ClearHints,
  ClearWordLeft,
  ClearWordRight,
  CommentSelected,
  Copy,
  Cut,
  DeleteCharRight,
  FindChar,
  FindDialog,
  FindNext,
  GoDown,
  GoDownWithSelection,
  GoDown_ColumnSelectionMode,
  GoEnd,
  GoEndWithSelection,
  GoFirstLine,
  GoFirstLineWithSelection,
  GoHome,
  GoHomeWithSelection,
  GoLastLine,
  GoLastLineWithSelection,
  GoLeft,
  GoLeftWithSelection,
  GoLeft_ColumnSelectionMode,
  GoPageDown,
  GoPageDownWithSelection,
  GoPageUp,
  GoPageUpWithSelection,
  GoRight,
  GoRightWithSelection,
  GoRight_ColumnSelectionMode,
  GoToDialog,
  GoNextBookmark,
  GoPrevBookmark,
  GoUp,
  GoUpWithSelection,
  GoUp_ColumnSelectionMode,
  GoWordLeft,
  GoWordLeftWithSelection,
  GoWordRight,
  GoWordRightWithSelection,
  IndentIncrease,
  IndentDecrease,
  LowerCase,
  MacroExecute,
  MacroRecord,
  MoveSelectedLinesDown,
  MoveSelectedLinesUp,
  NavigateBackward,
  NavigateForward,
  Paste,
  Redo,
  ReplaceDialog,
  ReplaceMode,
  ScrollDown,
  ScrollUp,
  SelectAll,
  UnbookmarkLine,
  Undo,
  UpperCase,
  ZoomIn,
  ZoomNormal,
  ZoomOut,
  CustomAction1,
  CustomAction2,
  CustomAction3,
  CustomAction4,
  CustomAction5,
  CustomAction6,
  CustomAction7,
  CustomAction8,
  CustomAction9,
  CustomAction10,
  CustomAction11,
  CustomAction12,
  CustomAction13,
  CustomAction14,
  CustomAction15,
  CustomAction16,
  CustomAction17,
  CustomAction18,
  CustomAction19,
  CustomAction20
}
