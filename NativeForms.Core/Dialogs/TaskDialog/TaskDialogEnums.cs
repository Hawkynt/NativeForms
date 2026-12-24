namespace Hawkynt.NativeForms;

/// <summary>Where a task dialog's expander shows the text it opens. The values match <c>System.Windows.Forms.TaskDialogExpanderPosition</c>.</summary>
public enum TaskDialogExpanderPosition {
  /// <summary>Below the content text.</summary>
  AfterText = 0,

  /// <summary>Below the footnote.</summary>
  AfterFootnote = 1,
}

/// <summary>How a task dialog's progress bar shows. The values match <c>System.Windows.Forms.TaskDialogProgressBarState</c>.</summary>
public enum TaskDialogProgressBarState {
  /// <summary>A regular bar showing the value.</summary>
  Normal = 0,

  /// <summary>The value, paused (yellow on Windows).</summary>
  Paused = 1,

  /// <summary>The value, in error (red on Windows).</summary>
  Error = 2,

  /// <summary>A marquee that runs without a value.</summary>
  Marquee = 3,

  /// <summary>A marquee standing still.</summary>
  MarqueePaused = 4,

  /// <summary>No progress bar. Only before the dialog is shown; a shown bar cannot be removed.</summary>
  None = 5,
}

/// <summary>Where a task dialog first appears. The values match <c>System.Windows.Forms.TaskDialogStartupLocation</c>.</summary>
public enum TaskDialogStartupLocation {
  /// <summary>Centred on the screen.</summary>
  CenterScreen = 0,

  /// <summary>Centred on the owner window.</summary>
  CenterOwner = 1,
}

/// <summary>
/// The result of a standard task dialog button. The values are Win32's <c>IDOK</c>…<c>IDCONTINUE</c>, which a
/// standard button also uses as its id.
/// </summary>
internal enum TaskDialogResult {
  None = 0,
  OK = 1,
  Cancel = 2,
  Abort = 3,
  Retry = 4,
  Ignore = 5,
  Yes = 6,
  No = 7,
  Close = 8,
  Help = 9,
  TryAgain = 10,
  Continue = 11,
}

/// <summary>The arguments of <see cref="TaskDialogPage.LinkClicked"/>.</summary>
/// <param name="linkHref">The <c>href</c> of the clicked link.</param>
public class TaskDialogLinkClickedEventArgs(string linkHref) : EventArgs {
  /// <summary>The <c>href</c> of the clicked link.</summary>
  public string LinkHref { get; } = linkHref;
}
