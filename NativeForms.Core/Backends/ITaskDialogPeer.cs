using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// The native side of a <see cref="TaskDialog"/>: Win32's <c>TaskDialogIndirect</c>, or the toolkit's
/// own dialog composed from its controls where a platform has no task dialog (GTK, macOS).
/// </summary>
/// <remarks>
/// <para>
/// The core owns every rule: which button closes the dialog, which result is returned, the pages, the
/// events and their order. A peer only shows what it is given and reports what the user did, through
/// <see cref="ITaskDialogEvents"/>, in the shape of the Win32 notifications. Buttons and radio buttons
/// are known to the peer by the ids the content carries; a standard button's id is its result
/// (<see cref="TaskDialogButtonContent.StandardResult"/>), as Win32's <c>IDOK</c>…<c>IDCONTINUE</c>.
/// </para>
/// <para>
/// Every update arrives while <see cref="Show"/> is running, on the thread that called it.
/// </para>
/// </remarks>
public interface ITaskDialogPeer {
  /// <summary>
  /// Shows <paramref name="content"/> modally, owned by <paramref name="owner"/> when given, and blocks until the
  /// dialog closes. Returns the id of the button that closed it: the one <see cref="ITaskDialogEvents.OnButtonClicked"/>
  /// last agreed to close with, or the Cancel id (2) when the window was closed without one.
  /// </summary>
  int Show(TaskDialogContent content, IWindowPeer? owner, ITaskDialogEvents events);

  /// <summary>Replaces the shown page by <paramref name="content"/>; the peer reports <see cref="ITaskDialogEvents.OnNavigated"/> when it shows.</summary>
  void Navigate(TaskDialogContent content);

  /// <summary>Clicks a button as the user would, raising <see cref="ITaskDialogEvents.OnButtonClicked"/> (Win32 <c>TDM_CLICK_BUTTON</c>).</summary>
  void ClickButton(int id);

  /// <summary>Selects a radio button, raising <see cref="ITaskDialogEvents.OnRadioButtonClicked"/> (<c>TDM_CLICK_RADIO_BUTTON</c>).</summary>
  void ClickRadioButton(int id);

  /// <summary>Sets the verification box, raising <see cref="ITaskDialogEvents.OnVerificationClicked"/> (<c>TDM_CLICK_VERIFICATION</c>).</summary>
  void ClickVerification(bool isChecked);

  /// <summary>Enables or disables a button (<c>TDM_ENABLE_BUTTON</c>).</summary>
  void SetButtonEnabled(int id, bool enabled);

  /// <summary>Shows or hides the elevation shield on a button (<c>TDM_SET_BUTTON_ELEVATION_REQUIRED_STATE</c>).</summary>
  void SetButtonShield(int id, bool shield);

  /// <summary>Enables or disables a radio button (<c>TDM_ENABLE_RADIO_BUTTON</c>).</summary>
  void SetRadioButtonEnabled(int id, bool enabled);

  /// <summary>Replaces one of the texts and fits the dialog to it (<c>TDM_SET_ELEMENT_TEXT</c>; the caption through the window title).</summary>
  void SetText(TaskDialogTextElement element, string text);

  /// <summary>Replaces the main or the footnote icon (<c>TDM_UPDATE_ICON</c>).</summary>
  void SetIcon(bool footnote, TaskDialogStandardIcon standardIcon, IImage? image);

  /// <summary>Applies the progress bar's state, range, position and marquee speed (<c>TDM_SET_PROGRESS_BAR_*</c>).</summary>
  void SetProgressBar(TaskDialogProgressBarState state, int minimum, int maximum, int value, int marqueeSpeed);
}

/// <summary>What the user did in a shown <see cref="ITaskDialogPeer"/> — the Win32 task dialog notifications.</summary>
public interface ITaskDialogEvents {
  /// <summary>The dialog window exists and shows the first page (<c>TDN_CREATED</c>).</summary>
  void OnCreated();

  /// <summary>A page <see cref="ITaskDialogPeer.Navigate"/> asked for now shows (<c>TDN_NAVIGATED</c>).</summary>
  void OnNavigated();

  /// <summary>The window is going away (<c>TDN_DESTROYED</c>).</summary>
  void OnDestroyed();

  /// <summary>
  /// A button was pressed, by the user or by <see cref="ITaskDialogPeer.ClickButton"/>; also Escape, Alt+F4 and
  /// the close box with the Cancel id while cancelling is allowed. Returns whether the dialog closes with it.
  /// </summary>
  bool OnButtonClicked(int id);

  /// <summary>A radio button was selected (<c>TDN_RADIO_BUTTON_CLICKED</c>).</summary>
  void OnRadioButtonClicked(int id);

  /// <summary>The verification box was toggled (<c>TDN_VERIFICATION_CLICKED</c>).</summary>
  void OnVerificationClicked(bool isChecked);

  /// <summary>The expander was opened or closed (<c>TDN_EXPANDO_BUTTON_CLICKED</c>).</summary>
  void OnExpandoButtonClicked(bool expanded);

  /// <summary>Help was asked for: F1, or the Help button (<c>TDN_HELP</c>).</summary>
  void OnHelp();

  /// <summary>A link in a text was clicked (<c>TDN_HYPERLINK_CLICKED</c>).</summary>
  void OnHyperlinkClicked(string href);
}

/// <summary>The texts a shown task dialog can change.</summary>
public enum TaskDialogTextElement {
  /// <summary>The window title.</summary>
  Caption,

  /// <summary>The main instruction.</summary>
  Heading,

  /// <summary>The content text.</summary>
  Text,

  /// <summary>The text the expander shows and hides.</summary>
  ExpandedInformation,

  /// <summary>The footnote.</summary>
  Footnote,
}

/// <summary>
/// The icons a task dialog draws from the system. The values are Win32's <c>TD_*_ICON</c> resource ids
/// (and the undocumented shield bars), so the Win32 peer passes them on unchanged.
/// </summary>
public enum TaskDialogStandardIcon {
  /// <summary>No icon.</summary>
  None = 0,

  /// <summary>An information symbol.</summary>
  Information = ushort.MaxValue - 2,

  /// <summary>A warning symbol.</summary>
  Warning = ushort.MaxValue,

  /// <summary>An error symbol.</summary>
  Error = ushort.MaxValue - 1,

  /// <summary>A security shield.</summary>
  Shield = ushort.MaxValue - 3,

  /// <summary>A shield on a blue bar across the top.</summary>
  ShieldBlueBar = ushort.MaxValue - 4,

  /// <summary>A shield on a gray bar.</summary>
  ShieldGrayBar = ushort.MaxValue - 8,

  /// <summary>A warning shield on a yellow bar.</summary>
  ShieldWarningYellowBar = ushort.MaxValue - 5,

  /// <summary>An error shield on a red bar.</summary>
  ShieldErrorRedBar = ushort.MaxValue - 6,

  /// <summary>A success shield on a green bar.</summary>
  ShieldSuccessGreenBar = ushort.MaxValue - 7,
}

/// <summary>One push button or command link of a <see cref="TaskDialogContent"/>.</summary>
/// <param name="Id">The id the peer reports it by: the standard result for a standard button, from 100 for the others.</param>
/// <param name="Text">The caption, with <c>&amp;</c> marking its access key; for a standard button the English name, which a platform may replace with its own.</param>
/// <param name="StandardResult">The Win32 dialog result (<c>IDOK</c> 1 … <c>IDCONTINUE</c> 11) of a standard button, 0 for a custom one.</param>
/// <param name="Description">A command link's note under its caption, or <see langword="null"/>.</param>
/// <param name="IsCommandLink">Whether it is a command link rather than a push button.</param>
/// <param name="Enabled">Whether it can be pressed.</param>
/// <param name="Shield">Whether it carries the elevation shield.</param>
public sealed record TaskDialogButtonContent(int Id, string Text, int StandardResult, string? Description, bool IsCommandLink, bool Enabled, bool Shield);

/// <summary>One radio button of a <see cref="TaskDialogContent"/>.</summary>
/// <param name="Id">The id the peer reports it by, from 200.</param>
/// <param name="Text">The caption.</param>
/// <param name="Enabled">Whether it can be selected.</param>
public sealed record TaskDialogRadioButtonContent(int Id, string Text, bool Enabled);

/// <summary>Everything one page of a task dialog shows: what <see cref="ITaskDialogPeer"/> is given to show or to navigate to.</summary>
public sealed class TaskDialogContent {
  /// <summary>The window title.</summary>
  public string Caption { get; init; } = string.Empty;

  /// <summary>The main instruction, or empty.</summary>
  public string Heading { get; init; } = string.Empty;

  /// <summary>The content text, or empty.</summary>
  public string Text { get; init; } = string.Empty;

  /// <summary>The main icon from the system, or <see cref="TaskDialogStandardIcon.None"/>.</summary>
  public TaskDialogStandardIcon Icon { get; init; }

  /// <summary>The main icon as an image, which takes the place of <see cref="Icon"/>.</summary>
  public IImage? IconImage { get; init; }

  /// <summary>The buttons and command links, in order. A page without any shows an OK button (id 1).</summary>
  public IReadOnlyList<TaskDialogButtonContent> Buttons { get; init; } = [];

  /// <summary>The id of the button Enter presses, or 0 for the first.</summary>
  public int DefaultButtonId { get; init; }

  /// <summary>The radio buttons, in order.</summary>
  public IReadOnlyList<TaskDialogRadioButtonContent> RadioButtons { get; init; } = [];

  /// <summary>The id of the radio button selected at first, or 0 for none.</summary>
  public int CheckedRadioButtonId { get; init; }

  /// <summary>The verification box's caption, or <see langword="null"/> for none.</summary>
  public string? VerificationText { get; init; }

  /// <summary>Whether the verification box starts checked.</summary>
  public bool VerificationChecked { get; init; }

  /// <summary>The text the expander shows, or <see langword="null"/> for no expander.</summary>
  public string? ExpandedInformation { get; init; }

  /// <summary>The expander's caption while expanded, or empty for the platform's.</summary>
  public string ExpandedButtonText { get; init; } = string.Empty;

  /// <summary>The expander's caption while collapsed, or empty for the platform's.</summary>
  public string CollapsedButtonText { get; init; } = string.Empty;

  /// <summary>Whether the expander starts expanded.</summary>
  public bool Expanded { get; init; }

  /// <summary>Whether the expanded text shows below the footnote rather than below the content text.</summary>
  public bool ExpandedAfterFootnote { get; init; }

  /// <summary>The footnote, or <see langword="null"/> for none.</summary>
  public string? Footnote { get; init; }

  /// <summary>The footnote's system icon.</summary>
  public TaskDialogStandardIcon FootnoteIcon { get; init; }

  /// <summary>The footnote's icon as an image, which takes the place of <see cref="FootnoteIcon"/>.</summary>
  public IImage? FootnoteIconImage { get; init; }

  /// <summary>The progress bar's state, or <see langword="null"/> for no progress bar.</summary>
  public TaskDialogProgressBarState? ProgressBarState { get; init; }

  /// <summary>The progress bar's lower bound.</summary>
  public int ProgressBarMinimum { get; init; }

  /// <summary>The progress bar's upper bound.</summary>
  public int ProgressBarMaximum { get; init; } = 100;

  /// <summary>The progress bar's position.</summary>
  public int ProgressBarValue { get; init; }

  /// <summary>The marquee's interval in milliseconds; 0 for the platform's.</summary>
  public int ProgressBarMarqueeSpeed { get; init; }

  /// <summary>Whether Escape, Alt+F4 and the close box close the dialog with the Cancel id.</summary>
  public bool AllowCancel { get; init; }

  /// <summary>Whether the window can be minimized.</summary>
  public bool AllowMinimize { get; init; }

  /// <summary>Whether the width follows the content instead of the platform's standard width.</summary>
  public bool SizeToContent { get; init; }

  /// <summary>Whether the dialog lays out right to left.</summary>
  public bool RightToLeftLayout { get; init; }

  /// <summary>Whether <c>&lt;a href="…"&gt;…&lt;/a&gt;</c> in the texts are links rather than text.</summary>
  public bool EnableLinks { get; init; }

  /// <summary>Whether the dialog is centred on its owner rather than on the screen.</summary>
  public bool CenterOwner { get; init; }
}
