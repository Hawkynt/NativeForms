using System.Globalization;

namespace Hawkynt.NativeForms;

/// <summary>
/// The built-in user-facing strings the toolkit itself renders, gathered behind settable providers
/// so applications can localize without resources, satellite assemblies or reflection (PRD §8).
/// Dialog and message-box buttons come from the OS and need no translation here; what remains is
/// the audit result below. Defaults match the toolkit's historical (invariant English) values, and
/// providers are read at render time — set them before building the UI. Repository-wide
/// <c>InvariantGlobalization</c> means <see cref="DateTimeFormat"/> defaults to the invariant
/// culture; supply a hand-built <see cref="DateTimeFormatInfo"/> to localize month and day names.
/// </summary>
public static class Strings {
  private static readonly string[] _DefaultDayNames = ["Su", "Mo", "Tu", "We", "Th", "Fr", "Sa"];

  private static readonly string[] _DefaultMonthNames =
      ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

  /// <summary>The placeholder a <see cref="SearchBox"/> shows while empty (read at construction).</summary>
  public static string SearchPlaceholder {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Search";

  /// <summary>The placeholder of a <see cref="CodeTextBox"/> find bar's search box.</summary>
  public static string FindPlaceholder {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Find";

  /// <summary>The placeholder of a <see cref="CodeTextBox"/> find bar's replacement box.</summary>
  public static string ReplacePlaceholder {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Replace";

  /// <summary>What a <see cref="CodeTextBox"/> find bar shows when nothing matches.</summary>
  public static string FindNoResults {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "No results";

  /// <summary>A <see cref="CodeTextBox"/> find bar's position among the matches: <c>{0}</c> the current one, <c>{1}</c> the count.</summary>
  public static string FindMatchCount {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0} of {1}";

  /// <summary>What a <see cref="CodeTextBox"/> search reports when a regular expression ran past its timeout.</summary>
  public static string FindTimedOut {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "The search timed out";

  /// <summary>A <see cref="CodeTextBox"/> signature-help popup's overload position: <c>{0}</c> the shown one, <c>{1}</c> the count.</summary>
  public static string SignatureOverloadCount {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0} of {1}";

  /// <summary>A <see cref="CodeTextBox"/> replace bar's button replacing one match.</summary>
  public static string ReplaceButton {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Replace";

  /// <summary>A <see cref="CodeTextBox"/> replace bar's button replacing every match.</summary>
  public static string ReplaceAllButton {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "All";

  /// <summary>The all-or-nothing entry heading a column's filter menu.</summary>
  public static string FilterAll {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "(All)";

  /// <summary>What a column's filter menu calls the empty value, which would otherwise be a blank row.</summary>
  public static string FilterBlank {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "(Blank)";

  /// <summary>What a <see cref="PropertyGrid"/> colour row shows when it holds no colour (an empty,
  /// nullable value — "automatic").</summary>
  public static string NoColor {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "(none)";

  /// <summary>The caption of a <see cref="MonthCalendar"/>'s today row; <c>{0}</c> is today's date in
  /// <see cref="DateTimeFormat"/>'s <c>MM/dd/yyyy</c>.</summary>
  public static string CalendarToday {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Today: {0}";

  /// <summary>The header of the implicit <see cref="ListView"/> group holding ungrouped items.</summary>
  public static string DefaultListViewGroupHeader {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Default";

  /// <summary>What a <see cref="WebView"/> placeholder says when no browser engine is available.</summary>
  public static string WebViewUnavailable {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Web content is not available";

  /// <summary>The Control-key prefix in rendered menu shortcut chords ("Ctrl+S").</summary>
  public static string ShortcutControlPrefix {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Ctrl+";

  /// <summary>The Shift-key prefix in rendered menu shortcut chords.</summary>
  public static string ShortcutShiftPrefix {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Shift+";

  /// <summary>The Alt-key prefix in rendered menu shortcut chords.</summary>
  public static string ShortcutAltPrefix {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Alt+";

  /// <summary>
  /// The seven abbreviated day names the calendar header paints, indexed by
  /// <see cref="DayOfWeek"/> (Sunday first). Assigning copies the array, so later caller mutations
  /// do not leak into painting.
  /// </summary>
  /// <exception cref="ArgumentException">The array does not hold exactly seven names.</exception>
  public static string[] AbbreviatedDayNames {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Length != 7)
        throw new ArgumentException($"Expected 7 day names (Sunday first), got {value.Length}.", nameof(value));

      field = (string[])value.Clone();
    }
  } = _DefaultDayNames;

  /// <summary>
  /// The twelve abbreviated month names the calendar's month grid paints when the title is drilled
  /// out of the day page, January first. Assigning copies the array, so later caller mutations do
  /// not leak into painting.
  /// </summary>
  /// <exception cref="ArgumentException">The array does not hold exactly twelve names.</exception>
  public static string[] AbbreviatedMonthNames {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Length != 12)
        throw new ArgumentException($"Expected 12 month names (January first), got {value.Length}.", nameof(value));

      field = (string[])value.Clone();
    }
  } = _DefaultMonthNames;

  /// <summary>
  /// The format provider behind every date/time string the toolkit renders (the calendar's month
  /// title, <see cref="DateTimePicker"/> text). Typically a hand-built
  /// <see cref="DateTimeFormatInfo"/> carrying localized month/day names.
  /// </summary>
  public static IFormatProvider DateTimeFormat {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = CultureInfo.InvariantCulture;

  /// <summary>The hint a <see cref="CodeTextBox"/> linked edit (an inline rename) shows after its line.</summary>
  public static string LinkedEditHint {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Enter to apply, Esc to cancel";

  /// <summary>A file dialog's warning when <see cref="FileDialog.CheckFileExists"/> refuses a name: <c>{0}</c> the path.</summary>
  public static string FileDialogFileNotFound {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0}\nFile not found.\nCheck the file name and try again.";

  /// <summary>A file dialog's warning when <see cref="FileDialog.CheckPathExists"/> refuses a name: <c>{0}</c> the path.</summary>
  public static string FileDialogPathNotFound {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0}\nPath does not exist.\nCheck the path and try again.";

  /// <summary>A file dialog's warning when <see cref="FileDialog.ValidateNames"/> refuses a name: <c>{0}</c> the path.</summary>
  public static string FileDialogInvalidName {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0}\nThe file name is not valid.";

  /// <summary>A save dialog's question before overwriting (<see cref="SaveFileDialog.OverwritePrompt"/>): <c>{0}</c> the path.</summary>
  public static string FileDialogOverwritePrompt {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0} already exists.\nDo you want to replace it?";

  /// <summary>A save dialog's question before creating (<see cref="SaveFileDialog.CreatePrompt"/>): <c>{0}</c> the path.</summary>
  public static string FileDialogCreatePrompt {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0} does not exist.\nDo you want to create it?";

  /// <summary>A save dialog's warning when <see cref="SaveFileDialog.CheckWriteAccess"/> refuses a name: <c>{0}</c> the path.</summary>
  public static string FileDialogNoWriteAccess {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0}\nYou do not have permission to write this file.";

  /// <summary>An open dialog's warning when <see cref="OpenFileDialog.SelectReadOnly"/> is off and a read-only file was chosen: <c>{0}</c> the path.</summary>
  public static string FileDialogReadOnly {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "{0}\nThis file is read-only.\nChoose another file.";

  /// <summary>The caption of a composed <see cref="TaskDialog"/>'s expander while its details are hidden.</summary>
  public static string TaskDialogShowDetails {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "See details";

  /// <summary>The caption of a composed <see cref="TaskDialog"/>'s expander while its details show.</summary>
  public static string TaskDialogHideDetails {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Hide details";

  /// <summary>The text a <see cref="PrintPreviewControl"/> shows while its document has no pages or there is none.</summary>
  public static string PrintPreviewEmpty {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Document does not contain any pages.";

  /// <summary>The caption of a <see cref="PrintPreviewDialog"/>.</summary>
  public static string PrintPreviewTitle {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Print preview";

  /// <summary>The print button of a <see cref="PrintPreviewDialog"/>.</summary>
  public static string PrintPreviewPrint {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Print";

  /// <summary>The close button of a <see cref="PrintPreviewDialog"/>.</summary>
  public static string PrintPreviewClose {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Close";

  /// <summary>The label before the page number of a <see cref="PrintPreviewDialog"/>.</summary>
  public static string PrintPreviewPage {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Page";

  /// <summary>The zoom entry of a <see cref="PrintPreviewDialog"/> that fits the pages into the window.</summary>
  public static string PrintPreviewZoomAuto {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Auto";

  /// <summary>The title of a <see cref="PrintControllerWithStatusDialog"/>'s window unless the application gives one.</summary>
  public static string PrintStatusTitle {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Printing";

  /// <summary>What a <see cref="PrintControllerWithStatusDialog"/>'s window says while a page prints: {0} is the page, {1} the document's name.</summary>
  public static string PrintStatusPage {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Printing page {0} of '{1}'";

  /// <summary>What a <see cref="PrintControllerWithStatusDialog"/>'s window says once Cancel was pressed.</summary>
  public static string PrintStatusCanceling {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Cancelling...";

  /// <summary>The cancel button of a <see cref="PrintControllerWithStatusDialog"/>'s window.</summary>
  public static string PrintStatusCancel {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
    }
  } = "Cancel";

  /// <summary>Restores every provider to its built-in default.</summary>
  public static void Reset() {
    SearchPlaceholder = "Search";
    FindPlaceholder = "Find";
    ReplacePlaceholder = "Replace";
    FindNoResults = "No results";
    FindMatchCount = "{0} of {1}";
    FindTimedOut = "The search timed out";
    ReplaceButton = "Replace";
    SignatureOverloadCount = "{0} of {1}";
    LinkedEditHint = "Enter to apply, Esc to cancel";
    ReplaceAllButton = "All";
    FilterAll = "(All)";
    FilterBlank = "(Blank)";
    NoColor = "(none)";
    CalendarToday = "Today: {0}";
    DefaultListViewGroupHeader = "Default";
    WebViewUnavailable = "Web content is not available";
    ShortcutControlPrefix = "Ctrl+";
    ShortcutShiftPrefix = "Shift+";
    ShortcutAltPrefix = "Alt+";
    AbbreviatedDayNames = _DefaultDayNames;
    AbbreviatedMonthNames = _DefaultMonthNames;
    DateTimeFormat = CultureInfo.InvariantCulture;
    FileDialogFileNotFound = "{0}\nFile not found.\nCheck the file name and try again.";
    FileDialogPathNotFound = "{0}\nPath does not exist.\nCheck the path and try again.";
    FileDialogInvalidName = "{0}\nThe file name is not valid.";
    FileDialogOverwritePrompt = "{0} already exists.\nDo you want to replace it?";
    FileDialogCreatePrompt = "{0} does not exist.\nDo you want to create it?";
    FileDialogNoWriteAccess = "{0}\nYou do not have permission to write this file.";
    FileDialogReadOnly = "{0}\nThis file is read-only.\nChoose another file.";
    TaskDialogShowDetails = "See details";
    TaskDialogHideDetails = "Hide details";
    PrintPreviewEmpty = "Document does not contain any pages.";
    PrintPreviewTitle = "Print preview";
    PrintPreviewPrint = "Print";
    PrintPreviewClose = "Close";
    PrintPreviewPage = "Page";
    PrintPreviewZoomAuto = "Auto";
    PrintStatusTitle = "Printing";
    PrintStatusPage = "Printing page {0} of '{1}'";
    PrintStatusCanceling = "Cancelling...";
    PrintStatusCancel = "Cancel";
  }
}
