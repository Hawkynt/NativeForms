using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// The base of everything a <see cref="TaskDialogPage"/> shows besides its texts: buttons, radio buttons,
/// the verification box, the expander, the footnote and the progress bar.
/// </summary>
/// <remarks>
/// While its page is shown the control is <em>bound</em> to it (<see cref="BoundPage"/>): what the platform
/// can change in a shown dialog is forwarded to it at once, and what it cannot (a caption, a button's
/// visibility) throws <see cref="InvalidOperationException"/>, as in Windows Forms.
/// </remarks>
public abstract class TaskDialogControl {
  private protected TaskDialogControl() { }

  /// <summary>Data of the application's, carried along and never read.</summary>
  public object? Tag { get; set; }

  /// <summary>The page this control is shown on, or <see langword="null"/> while it is not shown.</summary>
  public TaskDialogPage? BoundPage { get; private set; }

  /// <summary>Whether the shown dialog contains this control (a hidden button or an empty text is bound but not created).</summary>
  internal bool IsCreated { get; private set; }

  /// <summary>Whether binding would put this control into the dialog.</summary>
  internal virtual bool IsCreatable => true;

  internal void Bind(TaskDialogPage page) {
    this.BoundPage = page;
    this.IsCreated = this.IsCreatable;
  }

  internal virtual void Unbind() {
    this.BoundPage = null;
    this.IsCreated = false;
  }

  /// <summary>Refuses a change a shown dialog cannot take.</summary>
  private protected void DenyIfBound() {
    if (this.BoundPage is not null)
      throw new InvalidOperationException("This property cannot be changed while its task dialog page is shown.");
  }

  /// <summary>
  /// The peer to forward a change to: present while the control is created on a shown page that has
  /// finished appearing. A change made before that is recorded, and the page applies it when it appears.
  /// </summary>
  private protected ITaskDialogPeer? LivePeer {
    get {
      if (!this.IsCreated || this.BoundPage is not { } page)
        return null;

      if (page.IsInitialized)
        return page.BoundDialog?.Peer;

      page.HasPendingUpdates = true;
      return null;
    }
  }
}

/// <summary>
/// A button of a <see cref="TaskDialogPage"/>: one of the standard ones (<see cref="OK"/>, <see cref="Cancel"/>,
/// …), whose captions come from the platform, or one with a <see cref="Text"/> of the application's.
/// Clicking it raises <see cref="Click"/> and, unless <see cref="AllowCloseDialog"/> is off, closes the dialog
/// with it as the result.
/// </summary>
/// <remarks>
/// Each standard property returns a new instance, and standard buttons compare equal by result, so
/// <c>TaskDialog.ShowDialog(page) == TaskDialogButton.Yes</c> works as in Windows Forms.
/// </remarks>
public class TaskDialogButton : TaskDialogControl {
  private readonly TaskDialogResult _standardResult;
  private bool _enabled = true;
  private bool _showShieldIcon;
  private bool _visible = true;
  private string? _text;

  /// <summary>Raised when the button is clicked, before the dialog closes with it.</summary>
  public event EventHandler? Click;

  /// <summary>A custom button without a caption yet.</summary>
  public TaskDialogButton() { }

  /// <summary>A custom button.</summary>
  /// <param name="text">The caption; an <c>&amp;</c> marks the access key.</param>
  /// <param name="enabled">Whether it can be clicked.</param>
  /// <param name="allowCloseDialog">Whether clicking it closes the dialog.</param>
  public TaskDialogButton(string? text, bool enabled = true, bool allowCloseDialog = true) {
    _text = text;
    _enabled = enabled;
    this.AllowCloseDialog = allowCloseDialog;
  }

  internal TaskDialogButton(TaskDialogResult standardResult) {
    _standardResult = standardResult;
    _text = NameOf(standardResult);
  }

  /// <summary>A new standard OK button.</summary>
  public static TaskDialogButton OK => new(TaskDialogResult.OK);

  /// <summary>A new standard Cancel button. A page with one can be closed by Escape and the close box.</summary>
  public static TaskDialogButton Cancel => new(TaskDialogResult.Cancel);

  /// <summary>A new standard Abort button.</summary>
  public static TaskDialogButton Abort => new(TaskDialogResult.Abort);

  /// <summary>A new standard Retry button.</summary>
  public static TaskDialogButton Retry => new(TaskDialogResult.Retry);

  /// <summary>A new standard Ignore button.</summary>
  public static TaskDialogButton Ignore => new(TaskDialogResult.Ignore);

  /// <summary>A new standard Yes button.</summary>
  public static TaskDialogButton Yes => new(TaskDialogResult.Yes);

  /// <summary>A new standard No button.</summary>
  public static TaskDialogButton No => new(TaskDialogResult.No);

  /// <summary>A new standard Close button.</summary>
  public static TaskDialogButton Close => new(TaskDialogResult.Close);

  /// <summary>A new standard Help button. It raises <see cref="TaskDialogPage.HelpRequest"/> and does not close the dialog.</summary>
  public static TaskDialogButton Help => new(TaskDialogResult.Help);

  /// <summary>A new standard Try Again button.</summary>
  public static TaskDialogButton TryAgain => new(TaskDialogResult.TryAgain);

  /// <summary>A new standard Continue button.</summary>
  public static TaskDialogButton Continue => new(TaskDialogResult.Continue);

  /// <summary>Whether clicking the button closes the dialog. Defaults to <see langword="true"/>; may change while shown.</summary>
  public bool AllowCloseDialog { get; set; } = true;

  /// <summary>Whether the button can be clicked; may change while shown.</summary>
  public bool Enabled {
    get => _enabled;
    set {
      _enabled = value;
      this.LivePeer?.SetButtonEnabled(this.ButtonId, value);
    }
  }

  /// <summary>Whether the button carries the elevation shield; may change while shown.</summary>
  public bool ShowShieldIcon {
    get => _showShieldIcon;
    set {
      _showShieldIcon = value;
      this.LivePeer?.SetButtonShield(this.ButtonId, value);
    }
  }

  /// <summary>
  /// Whether the button is shown. An invisible standard button still takes part: an invisible Cancel keeps
  /// Escape and the close box working, and its <see cref="Click"/> can keep the dialog open.
  /// </summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public bool Visible {
    get => _visible;
    set {
      this.DenyIfBound();
      _visible = value;
    }
  }

  /// <summary>The caption of a custom button; for a standard one the result's name.</summary>
  /// <exception cref="InvalidOperationException">The button is a standard one, or the page is shown.</exception>
  public string? Text {
    get => _text;
    set {
      if (this.IsStandardButton)
        throw new InvalidOperationException("A standard button's text is the platform's and cannot be set.");

      this.DenyIfBound();
      _text = value;
    }
  }

  internal override bool IsCreatable => base.IsCreatable && _visible;

  internal bool IsStandardButton => _standardResult != TaskDialogResult.None;

  internal TaskDialogResult StandardResult => _standardResult;

  /// <summary>The id the dialog knows the button by: its result when standard, else the one binding gave.</summary>
  internal int ButtonId => this.IsStandardButton ? (int)_standardResult : this.CustomId;

  internal int CustomId { get; set; }

  /// <summary>The collection the button was added to, so one button cannot be in two.</summary>
  internal TaskDialogButtonCollection? Collection { get; set; }

  /// <summary>Clicks the button as the user would: <see cref="Click"/>, then the dialog closes unless <see cref="AllowCloseDialog"/> is off.</summary>
  /// <exception cref="InvalidOperationException">The page is not shown.</exception>
  public void PerformClick() {
    if (this.BoundPage?.BoundDialog is not { } dialog)
      throw new InvalidOperationException("Only a button of a shown task dialog page can be clicked.");

    dialog.ClickButton(this.ButtonId);
  }

  /// <summary>Standard buttons are equal when their results are; any other button only to itself.</summary>
  public override bool Equals(object? obj)
      => this.IsStandardButton && obj is TaskDialogButton { IsStandardButton: true } other
          ? _standardResult == other._standardResult
          : ReferenceEquals(this, obj);

  /// <inheritdoc/>
  public override int GetHashCode() => this.IsStandardButton ? (int)_standardResult : base.GetHashCode();

  /// <summary>Whether two buttons are equal (see <see cref="Equals(object)"/>).</summary>
  public static bool operator ==(TaskDialogButton? left, TaskDialogButton? right) => Equals(left, right);

  /// <summary>Whether two buttons differ (see <see cref="Equals(object)"/>).</summary>
  public static bool operator !=(TaskDialogButton? left, TaskDialogButton? right) => !Equals(left, right);

  /// <summary>The caption, or the result's name for a standard button.</summary>
  public override string ToString() => _text ?? base.ToString() ?? string.Empty;

  /// <summary>Raises <see cref="Click"/> and answers whether the dialog may close.</summary>
  internal bool HandleClicked() {
    this.Click?.Invoke(this, EventArgs.Empty);
    return this.AllowCloseDialog;
  }

  /// <summary>The state a shown page re-applies when it was changed before the dialog appeared.</summary>
  internal void ApplyInitialization(ITaskDialogPeer peer) {
    if (!this.IsCreated)
      return;

    peer.SetButtonEnabled(this.ButtonId, _enabled);
    peer.SetButtonShield(this.ButtonId, _showShieldIcon);
  }

  internal override void Unbind() {
    this.CustomId = 0;
    base.Unbind();
  }

  internal virtual TaskDialogButtonContent ToContent()
      => new(this.ButtonId, _text ?? string.Empty, (int)_standardResult, null, false, _enabled, _showShieldIcon);

  /// <summary>A result's name as <see cref="ToString"/> shows it — spelled out, since an enum's name is not kept under trimming.</summary>
  private static string NameOf(TaskDialogResult result) => result switch {
    TaskDialogResult.OK => "OK",
    TaskDialogResult.Cancel => "Cancel",
    TaskDialogResult.Abort => "Abort",
    TaskDialogResult.Retry => "Retry",
    TaskDialogResult.Ignore => "Ignore",
    TaskDialogResult.Yes => "Yes",
    TaskDialogResult.No => "No",
    TaskDialogResult.Close => "Close",
    TaskDialogResult.Help => "Help",
    TaskDialogResult.TryAgain => "TryAgain",
    TaskDialogResult.Continue => "Continue",
    _ => string.Empty,
  };
}

/// <summary>
/// A command link: a large button with an arrow, a caption and an optional <see cref="DescriptionText"/> under
/// it — the choice-list style of a task dialog. A page cannot mix command links with other custom buttons;
/// standard buttons still go to the button row.
/// </summary>
public sealed class TaskDialogCommandLinkButton : TaskDialogButton {
  private string? _descriptionText;

  /// <summary>A command link without a caption yet.</summary>
  public TaskDialogCommandLinkButton() { }

  /// <summary>A command link.</summary>
  /// <param name="text">The caption; an <c>&amp;</c> marks the access key.</param>
  /// <param name="descriptionText">The note under the caption, or <see langword="null"/>.</param>
  /// <param name="enabled">Whether it can be clicked.</param>
  /// <param name="allowCloseDialog">Whether clicking it closes the dialog.</param>
  public TaskDialogCommandLinkButton(string? text, string? descriptionText = null, bool enabled = true, bool allowCloseDialog = true)
      : base(text, enabled, allowCloseDialog)
      => _descriptionText = descriptionText;

  /// <summary>The note under the caption.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public string? DescriptionText {
    get => _descriptionText;
    set {
      this.DenyIfBound();
      _descriptionText = value;
    }
  }

  internal override TaskDialogButtonContent ToContent()
      => base.ToContent() with { Description = _descriptionText, IsCommandLink = true };
}

/// <summary>A radio button of a <see cref="TaskDialogPage"/>; at most one of a page is checked.</summary>
public sealed class TaskDialogRadioButton : TaskDialogControl {
  private bool _enabled = true;
  private bool _checked;
  private string? _text;

  /// <summary>Raised when <see cref="Checked"/> changes, by the user or by code.</summary>
  public event EventHandler? CheckedChanged;

  /// <summary>A radio button without a caption yet.</summary>
  public TaskDialogRadioButton() { }

  /// <summary>A radio button with a caption.</summary>
  public TaskDialogRadioButton(string? text) => _text = text;

  /// <summary>Whether the radio button can be selected; may change while shown.</summary>
  public bool Enabled {
    get => _enabled;
    set {
      _enabled = value;
      this.LivePeer?.SetRadioButtonEnabled(this.RadioButtonId, value);
    }
  }

  /// <summary>The caption; an <c>&amp;</c> marks the access key.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public string? Text {
    get => _text;
    set {
      this.DenyIfBound();
      _text = value;
    }
  }

  /// <summary>
  /// Whether the radio button is selected. Checking one clears the others of its collection; while the page is
  /// shown it selects the button in the dialog, and a shown radio button cannot be cleared.
  /// </summary>
  /// <exception cref="InvalidOperationException">The page is shown and the value is <see langword="false"/>, or a
  /// <see cref="CheckedChanged"/> handler of the same dialog is running.</exception>
  public bool Checked {
    get => _checked;
    set {
      if (this.BoundPage is not { } page) {
        _checked = value;
        if (value && this.Collection is { } collection)
          foreach (var radio in collection)
            radio._checked = ReferenceEquals(radio, this);

        return;
      }

      if (!value)
        throw new InvalidOperationException("A radio button of a shown task dialog page cannot be cleared; check another one.");

      if (page.BoundDialog is { RadioButtonEventDepth: > 0 })
        throw new InvalidOperationException("A radio button cannot be checked from within a CheckedChanged handler of the same dialog.");

      if (this.LivePeer is { } peer)
        peer.ClickRadioButton(this.RadioButtonId);

      // A peer that reports the click back has already done this; one that does not leaves it to here.
      page.BoundDialog?.HandleRadioButtonClicked(this);
    }
  }

  internal int RadioButtonId { get; set; }

  internal TaskDialogRadioButtonCollection? Collection { get; set; }

  internal override bool IsCreatable => base.IsCreatable && !string.IsNullOrEmpty(_text);

  /// <summary>Adopts a selection the dialog reports: the previously checked button reports its change first.</summary>
  internal void HandleClicked() {
    if (_checked || this.BoundPage is not { } page)
      return;

    _checked = true;
    foreach (var radio in page.RadioButtons)
      if (!ReferenceEquals(radio, this) && radio._checked) {
        radio._checked = false;
        radio.CheckedChanged?.Invoke(radio, EventArgs.Empty);
      }

    this.CheckedChanged?.Invoke(this, EventArgs.Empty);
  }

  internal void ApplyInitialization(ITaskDialogPeer peer) {
    if (this.IsCreated)
      peer.SetRadioButtonEnabled(this.RadioButtonId, _enabled);
  }

  internal override void Unbind() {
    this.RadioButtonId = 0;
    base.Unbind();
  }

  internal TaskDialogRadioButtonContent ToContent() => new(this.RadioButtonId, _text ?? string.Empty, _enabled);

  /// <inheritdoc/>
  public override string ToString() => _text ?? base.ToString() ?? string.Empty;
}

/// <summary>The verification check box at the bottom of a <see cref="TaskDialogPage"/> ("Do not show again").</summary>
public sealed class TaskDialogVerificationCheckBox : TaskDialogControl {
  private string? _text;
  private bool _checked;

  /// <summary>Raised when <see cref="Checked"/> changes, by the user or by code.</summary>
  public event EventHandler? CheckedChanged;

  /// <summary>A verification box without a caption yet.</summary>
  public TaskDialogVerificationCheckBox() { }

  /// <summary>A verification box.</summary>
  public TaskDialogVerificationCheckBox(string? text, bool isChecked = false) {
    _text = text;
    _checked = isChecked;
  }

  /// <summary>A verification box with <paramref name="verificationText"/> as its caption.</summary>
  public static implicit operator TaskDialogVerificationCheckBox(string verificationText) => new(verificationText);

  /// <summary>The caption; an <c>&amp;</c> marks the access key.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public string? Text {
    get => _text;
    set {
      this.DenyIfBound();
      _text = value;
    }
  }

  /// <summary>Whether the box is checked; may change while shown.</summary>
  public bool Checked {
    get => _checked;
    set {
      if (this.LivePeer is { } peer) {
        peer.ClickVerification(value);
        this.HandleClicked(value); // in case the peer does not report the change back
        return;
      }

      if (_checked == value)
        return;

      _checked = value;
      if (this.BoundPage is not null)
        this.CheckedChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  internal override bool IsCreatable => base.IsCreatable && !string.IsNullOrEmpty(_text);

  internal void HandleClicked(bool isChecked) {
    if (_checked == isChecked)
      return;

    _checked = isChecked;
    this.CheckedChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <inheritdoc/>
  public override string ToString() => _text ?? base.ToString() ?? string.Empty;
}

/// <summary>
/// The expander of a <see cref="TaskDialogPage"/>: a toggle that shows or hides <see cref="Text"/>, below the
/// content text or below the footnote (<see cref="Position"/>).
/// </summary>
public sealed class TaskDialogExpander : TaskDialogControl {
  private string? _text;
  private string? _expandedButtonText;
  private string? _collapsedButtonText;
  private bool _expanded;
  private TaskDialogExpanderPosition _position;

  /// <summary>Raised when the user opens or closes the expander.</summary>
  public event EventHandler? ExpandedChanged;

  /// <summary>An expander without a text yet.</summary>
  public TaskDialogExpander() { }

  /// <summary>An expander showing <paramref name="text"/>.</summary>
  public TaskDialogExpander(string? text) => _text = text;

  /// <summary>The text the expander shows and hides; may change while shown.</summary>
  public string? Text {
    get => _text;
    set {
      _text = value;
      this.LivePeer?.SetText(TaskDialogTextElement.ExpandedInformation, value ?? string.Empty);
    }
  }

  /// <summary>The toggle's caption while expanded, or <see langword="null"/> for the platform's.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public string? ExpandedButtonText {
    get => _expandedButtonText;
    set {
      this.DenyIfBound();
      _expandedButtonText = value;
    }
  }

  /// <summary>The toggle's caption while collapsed, or <see langword="null"/> for the platform's.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public string? CollapsedButtonText {
    get => _collapsedButtonText;
    set {
      this.DenyIfBound();
      _collapsedButtonText = value;
    }
  }

  /// <summary>Whether the text shows. Set it before showing the page; afterwards the user's toggle updates it.</summary>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public bool Expanded {
    get => _expanded;
    set {
      this.DenyIfBound();
      _expanded = value;
    }
  }

  /// <summary>Where the text shows.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="TaskDialogExpanderPosition"/>.</exception>
  /// <exception cref="InvalidOperationException">The page is shown.</exception>
  public TaskDialogExpanderPosition Position {
    get => _position;
    set {
      if (value is not (TaskDialogExpanderPosition.AfterText or TaskDialogExpanderPosition.AfterFootnote))
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      this.DenyIfBound();
      _position = value;
    }
  }

  internal override bool IsCreatable => base.IsCreatable && !string.IsNullOrEmpty(_text);

  internal void HandleClicked(bool expanded) {
    _expanded = expanded;
    this.ExpandedChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <inheritdoc/>
  public override string ToString() => _text ?? base.ToString() ?? string.Empty;
}

/// <summary>The footnote at the very bottom of a <see cref="TaskDialogPage"/>, with an optional small icon.</summary>
public sealed class TaskDialogFootnote : TaskDialogControl {
  private string? _text;
  private TaskDialogIcon? _icon;

  /// <summary>A footnote without a text yet.</summary>
  public TaskDialogFootnote() { }

  /// <summary>A footnote showing <paramref name="text"/>.</summary>
  public TaskDialogFootnote(string? text) => _text = text;

  /// <summary>A footnote showing <paramref name="footnoteText"/>.</summary>
  public static implicit operator TaskDialogFootnote(string footnoteText) => new(footnoteText);

  /// <summary>The text; may change while shown.</summary>
  public string? Text {
    get => _text;
    set {
      _text = value;
      this.LivePeer?.SetText(TaskDialogTextElement.Footnote, value ?? string.Empty);
    }
  }

  /// <summary>The icon beside the text; may change while shown.</summary>
  public TaskDialogIcon? Icon {
    get => _icon;
    set {
      _icon = value;
      this.LivePeer?.SetIcon(true, value?.StandardIcon ?? TaskDialogStandardIcon.None, value?.Image);
    }
  }

  internal override bool IsCreatable => base.IsCreatable && !string.IsNullOrEmpty(_text);

  /// <inheritdoc/>
  public override string ToString() => _text ?? base.ToString() ?? string.Empty;
}

/// <summary>The progress bar of a <see cref="TaskDialogPage"/>: a value bar, or a marquee for work of unknown length.</summary>
public sealed class TaskDialogProgressBar : TaskDialogControl {
  private TaskDialogProgressBarState _state;
  private int _minimum;
  private int _maximum = 100;
  private int _value;
  private int _marqueeSpeed;

  /// <summary>A <see cref="TaskDialogProgressBarState.Normal"/> bar from 0 to 100.</summary>
  public TaskDialogProgressBar() { }

  /// <summary>A bar in <paramref name="state"/>.</summary>
  public TaskDialogProgressBar(TaskDialogProgressBarState state) => this.State = state;

  /// <summary>How the bar shows; may change while shown, except to <see cref="TaskDialogProgressBarState.None"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="TaskDialogProgressBarState"/>.</exception>
  /// <exception cref="InvalidOperationException">The page is shown and the value is <see cref="TaskDialogProgressBarState.None"/>.</exception>
  public TaskDialogProgressBarState State {
    get => _state;
    set {
      if (value is < TaskDialogProgressBarState.Normal or > TaskDialogProgressBarState.None)
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      if (this.BoundPage is not null && value == TaskDialogProgressBarState.None)
        throw new InvalidOperationException("A shown progress bar cannot be removed.");

      _state = value;
      this.Push();
    }
  }

  /// <summary>The lower bound, 0 to 65535.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative or above 65535.</exception>
  public int Minimum {
    get => _minimum;
    set {
      _minimum = CheckRange(value);
      this.Push();
    }
  }

  /// <summary>The upper bound, 0 to 65535.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative or above 65535.</exception>
  public int Maximum {
    get => _maximum;
    set {
      _maximum = CheckRange(value);
      this.Push();
    }
  }

  /// <summary>The position, 0 to 65535.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative or above 65535.</exception>
  public int Value {
    get => _value;
    set {
      _value = CheckRange(value);
      this.Push();
    }
  }

  /// <summary>The marquee's interval in milliseconds; 0 for the platform's.</summary>
  public int MarqueeSpeed {
    get => _marqueeSpeed;
    set {
      _marqueeSpeed = value;
      this.Push();
    }
  }

  internal override bool IsCreatable => base.IsCreatable && _state != TaskDialogProgressBarState.None;

  internal void ApplyInitialization(ITaskDialogPeer peer) {
    if (this.IsCreated)
      peer.SetProgressBar(_state, _minimum, _maximum, _value, _marqueeSpeed);
  }

  private void Push() => this.LivePeer?.SetProgressBar(_state, _minimum, _maximum, _value, _marqueeSpeed);

  private static int CheckRange(int value) {
    ArgumentOutOfRangeException.ThrowIfNegative(value);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(value, ushort.MaxValue);
    return value;
  }
}
