using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// One page of a <see cref="TaskDialog"/>: the caption, the heading (main instruction) and text, the icon, the
/// buttons and command links, radio buttons, the verification box, the expander, the footnote and the
/// progress bar. <see cref="TaskDialog.ShowDialog(TaskDialogPage, TaskDialogStartupLocation)"/> shows it;
/// <see cref="Navigate"/> replaces it by another page while the dialog stays open.
/// </summary>
/// <remarks>
/// While shown the page is <em>bound</em> (<see cref="BoundDialog"/>). The texts, the icons, the progress bar
/// and the enabled states can change then and show at once; the set of controls cannot.
/// </remarks>
public class TaskDialogPage {
  /// <summary>The first id a custom button gets; the standard ones keep their results (1 to 11).</summary>
  internal const int CustomButtonStartId = 100;

  /// <summary>The first id a radio button gets.</summary>
  internal const int RadioButtonStartId = 200;

  private string? _caption;
  private string? _heading;
  private string? _text;
  private TaskDialogIcon? _icon;
  private TaskDialogVerificationCheckBox? _verification;
  private TaskDialogExpander? _expander;
  private TaskDialogFootnote? _footnote;
  private TaskDialogProgressBar? _progressBar;
  private TaskDialogButtonCollection _buttons = [];
  private TaskDialogRadioButtonCollection _radioButtons = [];
  private bool _allowCancel;
  private bool _allowMinimize;
  private bool _sizeToContent;
  private bool _rightToLeftLayout;

  /// <summary>Raised once the page shows — when the dialog appears, or after <see cref="Navigate"/> reached it.</summary>
  public event EventHandler? Created;

  /// <summary>Raised when the page stops showing — the dialog closes, or navigates away from it.</summary>
  public event EventHandler? Destroyed;

  /// <summary>Raised when help is asked for: F1, or the standard Help button.</summary>
  public event EventHandler? HelpRequest;

  /// <summary>Raised when a link in the text, the expanded text or the footnote is clicked (see <see cref="EnableLinks"/>).</summary>
  public event EventHandler<TaskDialogLinkClickedEventArgs>? LinkClicked;

  /// <summary>An empty page; shown as it is it has an OK button.</summary>
  public TaskDialogPage() { }

  /// <summary>The buttons and command links. Without any, the dialog shows an OK button.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public TaskDialogButtonCollection Buttons {
    get => _buttons;
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.DenyIfBound();
      _buttons = value;
    }
  }

  /// <summary>The button Enter presses, which has the focus at first; one of <see cref="Buttons"/> (a standard one may be an equal instance).</summary>
  public TaskDialogButton? DefaultButton { get; set; }

  /// <summary>The radio buttons, of which at most one is checked.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public TaskDialogRadioButtonCollection RadioButtons {
    get => _radioButtons;
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.DenyIfBound();
      _radioButtons = value;
    }
  }

  /// <summary>The verification box at the bottom, or <see langword="null"/>.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public TaskDialogVerificationCheckBox? Verification {
    get => _verification;
    set {
      this.DenyIfBound();
      _verification = value;
    }
  }

  /// <summary>The expander, or <see langword="null"/>.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public TaskDialogExpander? Expander {
    get => _expander;
    set {
      this.DenyIfBound();
      _expander = value;
    }
  }

  /// <summary>The footnote, or <see langword="null"/>.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public TaskDialogFootnote? Footnote {
    get => _footnote;
    set {
      this.DenyIfBound();
      _footnote = value;
    }
  }

  /// <summary>The progress bar, or <see langword="null"/>.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public TaskDialogProgressBar? ProgressBar {
    get => _progressBar;
    set {
      this.DenyIfBound();
      _progressBar = value;
    }
  }

  /// <summary>The window title; may change while shown. Empty shows the application's name, as Windows does.</summary>
  public string? Caption {
    get => _caption;
    set {
      _caption = value;
      this.LivePeer?.SetText(TaskDialogTextElement.Caption, CaptionOrDefault(value));
    }
  }

  /// <summary>The heading — the main instruction, larger above the text; may change while shown.</summary>
  public string? Heading {
    get => _heading;
    set {
      _heading = value;
      this.LivePeer?.SetText(TaskDialogTextElement.Heading, value ?? string.Empty);
    }
  }

  /// <summary>The text under the heading; may change while shown.</summary>
  public string? Text {
    get => _text;
    set {
      _text = value;
      this.LivePeer?.SetText(TaskDialogTextElement.Text, value ?? string.Empty);
    }
  }

  /// <summary>The icon beside the heading; may change while shown. The shield bar icons also colour a bar across the top.</summary>
  public TaskDialogIcon? Icon {
    get => _icon;
    set {
      _icon = value;
      this.LivePeer?.SetIcon(false, value?.StandardIcon ?? TaskDialogStandardIcon.None, value?.Image);
    }
  }

  /// <summary>Whether Escape, Alt+F4 and the close box close the dialog even without a <see cref="TaskDialogButton.Cancel"/> button, with Cancel as the result.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public bool AllowCancel {
    get => _allowCancel;
    set {
      this.DenyIfBound();
      _allowCancel = value;
    }
  }

  /// <summary>Whether the window can be minimized.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public bool AllowMinimize {
    get => _allowMinimize;
    set {
      this.DenyIfBound();
      _allowMinimize = value;
    }
  }

  /// <summary>Whether the width follows the content instead of the standard width.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public bool SizeToContent {
    get => _sizeToContent;
    set {
      this.DenyIfBound();
      _sizeToContent = value;
    }
  }

  /// <summary>Whether the dialog lays out right to left.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public bool RightToLeftLayout {
    get => _rightToLeftLayout;
    set {
      this.DenyIfBound();
      _rightToLeftLayout = value;
    }
  }

  /// <summary>
  /// Whether <c>&lt;a href="…"&gt;…&lt;/a&gt;</c> in <see cref="Text"/>, the expander's text and the footnote are
  /// links that raise <see cref="LinkClicked"/>, rather than text shown as written.
  /// </summary>
  public bool EnableLinks { get; set; }

  /// <summary>The dialog showing this page, or <see langword="null"/>.</summary>
  public TaskDialog? BoundDialog { get; private set; }

  /// <summary>Whether the shown page has appeared, so changes go to the dialog at once.</summary>
  internal bool IsInitialized { get; private set; }

  /// <summary>Whether something changed between binding and appearing, which <see cref="ApplyInitialization"/> then pushes.</summary>
  internal bool HasPendingUpdates { get; set; }

  /// <summary>Replaces the page the dialog shows by <paramref name="page"/>, keeping the dialog open.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="page"/> is <see langword="null"/>.</exception>
  /// <exception cref="InvalidOperationException">This page is not shown, or <paramref name="page"/> cannot be shown.</exception>
  public void Navigate(TaskDialogPage page) {
    ArgumentNullException.ThrowIfNull(page);
    if (this.BoundDialog is not { } dialog)
      throw new InvalidOperationException("Only a shown task dialog page can navigate.");

    dialog.Navigate(page);
  }

  /// <summary>Raises <see cref="Created"/>.</summary>
  protected internal void OnCreated(EventArgs e) => this.Created?.Invoke(this, e);

  /// <summary>Raises <see cref="Destroyed"/>.</summary>
  protected internal void OnDestroyed(EventArgs e) => this.Destroyed?.Invoke(this, e);

  /// <summary>Raises <see cref="HelpRequest"/>.</summary>
  protected internal void OnHelpRequest(EventArgs e) => this.HelpRequest?.Invoke(this, e);

  /// <summary>Raises <see cref="LinkClicked"/>.</summary>
  protected internal void OnLinkClicked(TaskDialogLinkClickedEventArgs e) => this.LinkClicked?.Invoke(this, e);

  private ITaskDialogPeer? LivePeer {
    get {
      if (this.BoundDialog is not { } dialog)
        return null;

      if (this.IsInitialized)
        return dialog.Peer;

      this.HasPendingUpdates = true;
      return null;
    }
  }

  private void DenyIfBound() {
    if (this.BoundDialog is not null)
      throw new InvalidOperationException("This property cannot be changed while the task dialog page is shown.");
  }

  /// <summary>The title Windows shows for an empty caption: the executable's name.</summary>
  internal static string CaptionOrDefault(string? caption)
      => !string.IsNullOrEmpty(caption) ? caption : Path.GetFileName(Environment.ProcessPath) ?? string.Empty;

  /// <summary>Checks that the page can be shown, before anything is bound.</summary>
  internal void Validate() {
    if (this.BoundDialog is not null)
      throw new InvalidOperationException("The task dialog page is already shown.");

    if (_buttons.BoundPage is not null || _radioButtons.BoundPage is not null)
      throw new InvalidOperationException("A collection of this page is already shown on another page.");

    foreach (var control in this.Controls())
      if (control.BoundPage is not null)
        throw new InvalidOperationException("A control of this page is already shown on another page.");

    var checkedRadios = 0;
    foreach (var radio in _radioButtons) {
      if (radio.Checked)
        ++checkedRadios;

      if (string.IsNullOrEmpty(radio.Text))
        throw new InvalidOperationException("A task dialog radio button needs a text.");
    }

    if (checkedRadios > 1)
      throw new InvalidOperationException("Only one radio button of a task dialog page can be checked.");

    bool customButton = false, commandLink = false;
    foreach (var button in _buttons) {
      if (button is TaskDialogCommandLinkButton)
        commandLink = true;
      else if (!button.IsStandardButton)
        customButton = true;

      if (!button.IsStandardButton && button.Visible && string.IsNullOrEmpty(button.Text))
        throw new InvalidOperationException("A custom task dialog button needs a text.");
    }

    if (customButton && commandLink)
      throw new InvalidOperationException("A task dialog page cannot show custom buttons and command links at the same time.");

    if (this.DefaultButton is { } defaultButton && !_buttons.Contains(defaultButton))
      throw new InvalidOperationException("The default button must be one of the page's buttons.");
  }

  /// <summary>Binds the page and its controls to <paramref name="dialog"/> and describes what it shows.</summary>
  internal TaskDialogContent Bind(TaskDialog dialog, bool centerOwner) {
    this.BoundDialog = dialog;
    this.IsInitialized = false;
    this.HasPendingUpdates = false;
    _buttons.BoundPage = this;
    _radioButtons.BoundPage = this;

    var buttons = new List<TaskDialogButtonContent>(_buttons.Count);
    var nextCustom = CustomButtonStartId;
    foreach (var button in _buttons) {
      if (!button.IsStandardButton)
        button.CustomId = nextCustom++;

      button.Bind(this);
      if (button.IsCreated)
        buttons.Add(button.ToContent());
    }

    var defaultButtonId = 0;
    if (this.DefaultButton is { } wanted) {
      var bound = _buttons[_buttons.IndexOf(wanted)];
      if (bound.IsCreated)
        defaultButtonId = bound.ButtonId;
    }

    var radios = new List<TaskDialogRadioButtonContent>(_radioButtons.Count);
    var checkedRadio = 0;
    for (var i = 0; i < _radioButtons.Count; ++i) {
      var radio = _radioButtons[i];
      radio.RadioButtonId = RadioButtonStartId + i;
      radio.Bind(this);
      if (!radio.IsCreated)
        continue;

      radios.Add(radio.ToContent());
      if (radio.Checked)
        checkedRadio = radio.RadioButtonId;
    }

    _verification?.Bind(this);
    _expander?.Bind(this);
    _footnote?.Bind(this);
    _progressBar?.Bind(this);

    return new() {
      Caption = CaptionOrDefault(_caption),
      Heading = _heading ?? string.Empty,
      Text = _text ?? string.Empty,
      Icon = _icon?.StandardIcon ?? TaskDialogStandardIcon.None,
      IconImage = _icon?.Image,
      Buttons = buttons,
      DefaultButtonId = defaultButtonId,
      RadioButtons = radios,
      CheckedRadioButtonId = checkedRadio,
      VerificationText = _verification is { IsCreated: true } verification ? verification.Text : null,
      VerificationChecked = _verification?.Checked ?? false,
      ExpandedInformation = _expander is { IsCreated: true } expander ? expander.Text : null,
      ExpandedButtonText = _expander?.ExpandedButtonText ?? string.Empty,
      CollapsedButtonText = _expander?.CollapsedButtonText ?? string.Empty,
      Expanded = _expander?.Expanded ?? false,
      ExpandedAfterFootnote = _expander?.Position == TaskDialogExpanderPosition.AfterFootnote,
      Footnote = _footnote is { IsCreated: true } footnote ? footnote.Text : null,
      FootnoteIcon = _footnote?.Icon?.StandardIcon ?? TaskDialogStandardIcon.None,
      FootnoteIconImage = _footnote?.Icon?.Image,
      ProgressBarState = _progressBar is { IsCreated: true } bar ? bar.State : null,
      ProgressBarMinimum = _progressBar?.Minimum ?? 0,
      ProgressBarMaximum = _progressBar?.Maximum ?? 100,
      ProgressBarValue = _progressBar?.Value ?? 0,
      ProgressBarMarqueeSpeed = _progressBar?.MarqueeSpeed ?? 0,
      AllowCancel = _allowCancel,
      AllowMinimize = _allowMinimize,
      SizeToContent = _sizeToContent,
      RightToLeftLayout = _rightToLeftLayout,
      EnableLinks = this.EnableLinks,
      CenterOwner = centerOwner,
    };
  }

  /// <summary>Marks the page as shown and pushes what changed while it was appearing.</summary>
  internal void ApplyInitialization(ITaskDialogPeer peer) {
    this.IsInitialized = true;
    if (!this.HasPendingUpdates)
      return;

    this.HasPendingUpdates = false;
    peer.SetText(TaskDialogTextElement.Caption, CaptionOrDefault(_caption));
    peer.SetText(TaskDialogTextElement.Heading, _heading ?? string.Empty);
    peer.SetText(TaskDialogTextElement.Text, _text ?? string.Empty);
    peer.SetIcon(false, _icon?.StandardIcon ?? TaskDialogStandardIcon.None, _icon?.Image);
    foreach (var button in _buttons)
      button.ApplyInitialization(peer);

    foreach (var radio in _radioButtons)
      radio.ApplyInitialization(peer);

    if (_verification is { IsCreated: true } verification)
      peer.ClickVerification(verification.Checked);

    if (_expander is { IsCreated: true } expander)
      peer.SetText(TaskDialogTextElement.ExpandedInformation, expander.Text ?? string.Empty);

    if (_footnote is { IsCreated: true } footnote) {
      peer.SetText(TaskDialogTextElement.Footnote, footnote.Text ?? string.Empty);
      peer.SetIcon(true, footnote.Icon?.StandardIcon ?? TaskDialogStandardIcon.None, footnote.Icon?.Image);
    }

    _progressBar?.ApplyInitialization(peer);
  }

  /// <summary>Releases the page and its controls from the dialog.</summary>
  internal void Unbind() {
    foreach (var control in this.Controls())
      control.Unbind();

    _buttons.BoundPage = null;
    _radioButtons.BoundPage = null;
    this.BoundDialog = null;
    this.IsInitialized = false;
    this.HasPendingUpdates = false;
  }

  /// <summary>The bound button with <paramref name="id"/>, or <see langword="null"/> (an implicit OK, a Cancel the page lacks).</summary>
  internal TaskDialogButton? FindButton(int id) {
    foreach (var button in _buttons)
      if (button.BoundPage is not null && button.ButtonId == id)
        return button;

    return null;
  }

  /// <summary>The bound radio button with <paramref name="id"/>, or <see langword="null"/>.</summary>
  internal TaskDialogRadioButton? FindRadioButton(int id) {
    var index = id - RadioButtonStartId;
    return (uint)index < (uint)_radioButtons.Count ? _radioButtons[index] : null;
  }

  /// <summary>Every control of the page, for binding and unbinding.</summary>
  private IEnumerable<TaskDialogControl> Controls() {
    foreach (var button in _buttons)
      yield return button;

    foreach (var radio in _radioButtons)
      yield return radio;

    if (_verification is not null)
      yield return _verification;

    if (_expander is not null)
      yield return _expander;

    if (_footnote is not null)
      yield return _footnote;

    if (_progressBar is not null)
      yield return _progressBar;
  }
}
