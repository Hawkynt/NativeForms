using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The task dialog composed from the toolkit's own controls, in the platform's theme: what GTK and macOS
/// show, and what Win32 shows under a dark theme or without the version 6 common controls. It plays the
/// part of Win32's <c>TaskDialogIndirect</c> behind <see cref="ITaskDialogPeer"/>: it lays out a page,
/// reports what the user does, and leaves every decision to the core.
/// </summary>
/// <remarks>
/// The layout follows the Win32 dialog: the icon left of a column holding the heading, the text, the
/// expanded information (when it shows after the text), the progress bar, the radio buttons and the
/// command links; under it a row with the expander's toggle at the left and the push buttons at the
/// right, then the verification box, then the footnote (and the expanded information placed after it).
/// </remarks>
internal sealed partial class TaskDialogForm : Form, ITaskDialogPeer {
  private const int _Pad = 12;
  private const int _Gap = 10;
  private const int _SmallGap = 6;
  private const int _IconSize = 32;
  private const int _SmallIconSize = 16;
  private const int _ButtonHeight = 26;
  private const int _ButtonGap = 8;
  private const int _MinButtonWidth = 80;
  private const int _ButtonTextPad = 32;
  private const int _StandardTextWidth = 320;
  private const int _MaxTextWidth = 560;
  private const int _ProgressHeight = 16;
  private const int _CommandLinkPad = 8;
  private const int _CommandLinkGlyph = 20;

  private readonly IPlatformBackend _backend;
  private ITaskDialogEvents? _events;
  private TaskDialogContent _content = new();
  private int _resultId = (int)TaskDialogResult.Cancel;
  private bool _closing;
  private bool _syncing;
  private bool _created;
  private bool _allowCancel;

  // The page's controls, rebuilt on navigation.
  private Control? _icon;
  private Panel? _bar;
  private TaskDialogTextBlock? _heading;
  private TaskDialogTextBlock? _text;
  private TaskDialogTextBlock? _expanded;
  private TaskDialogDisclosure? _disclosure;
  private ProgressBar? _progress;
  private CheckBox? _verification;
  private TaskDialogTextBlock? _footnote;
  private Control? _footnoteIcon;
  private TaskDialogSeparator? _separator;
  private readonly List<(int Id, RadioButton Control)> _radios = [];
  private readonly List<(int Id, Control Control, bool Shield)> _buttons = [];

  internal TaskDialogForm(IPlatformBackend backend) {
    _backend = backend;
    this.FormBorderStyle = FormBorderStyle.FixedDialog;
    this.MaximizeBox = false;
    this.FormClosing += this.OnClosingRequested;
  }

  /// <summary>Test seam: runs on every composed dialog before it shows, as <see cref="MessageBox.ConfiguredForTest"/> does.</summary>
  internal static Action<TaskDialogForm>? ConfiguredForTest;

  /// <summary>The button and command link controls by id, for tests.</summary>
  internal Control? ButtonControl(int id) {
    foreach (var (buttonId, control, _) in _buttons)
      if (buttonId == id)
        return control;

    return null;
  }

  /// <summary>The ids of the shown buttons and command links, in the order they show.</summary>
  internal IEnumerable<int> ButtonIds {
    get {
      foreach (var (id, _, _) in _buttons)
        yield return id;
    }
  }

  /// <summary>The radio button control with <paramref name="id"/>, for tests.</summary>
  internal RadioButton? RadioControl(int id) {
    foreach (var (radioId, control) in _radios)
      if (radioId == id)
        return control;

    return null;
  }

  internal CheckBox? VerificationControl => _verification;

  internal TaskDialogDisclosure? DisclosureControl => _disclosure;

  internal ProgressBar? ProgressBarControl => _progress;

  internal string HeadingText => _heading?.Source ?? string.Empty;

  internal string ContentText => _text?.Source ?? string.Empty;

  internal string FootnoteText => _footnote?.Source ?? string.Empty;

  internal string ExpandedText => _expanded?.Source ?? string.Empty;

  /// <summary>Whether the expanded information is on screen.</summary>
  internal bool ExpandedInformationShown => _expanded is { } expanded && expanded.Parent is not null && _disclosure?.Expanded == true;

  internal TaskDialogTextBlock? ContentTextBlock => _text;

  /// <summary>Whether the button with <paramref name="id"/> carries the elevation shield.</summary>
  internal bool HasShield(int id) {
    foreach (var (buttonId, _, shield) in _buttons)
      if (buttonId == id)
        return shield;

    return false;
  }

  // --- ITaskDialogPeer ----------------------------------------------------------------------------

  public int Show(TaskDialogContent content, IWindowPeer? owner, ITaskDialogEvents events) {
    _events = events;
    this.Build(content);
    var ownerForm = FromWindowPeer(owner);
    this.StartPosition = content.CenterOwner && ownerForm is not null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
    ConfiguredForTest?.Invoke(this);
    try {
      this.ShowDialog(ownerForm, _backend);
    } finally {
      if (_created) {
        _created = false;
        events.OnDestroyed();
      }
    }

    return _resultId;
  }

  protected override void OnLoad(EventArgs e) {
    base.OnLoad(e);
    _created = true;
    _events?.OnCreated();
  }

  public void Navigate(TaskDialogContent content) {
    // Win32 shows the new page after the notification that asked for it returns; doing the same keeps
    // a Click handler from tearing down the button it runs for.
    _backend.Post(() => {
      if (_closing || _events is null)
        return;

      this.Build(content);
      _events.OnNavigated();
    });
  }

  public void ClickButton(int id) => this.Press(id);

  public void ClickRadioButton(int id) {
    if (this.RadioControl(id) is not { } radio)
      return;

    _syncing = true;
    try {
      radio.Checked = true;
    } finally {
      _syncing = false;
    }

    _events?.OnRadioButtonClicked(id);
  }

  public void ClickVerification(bool isChecked) {
    if (_verification is null)
      return;

    _syncing = true;
    try {
      _verification.Checked = isChecked;
    } finally {
      _syncing = false;
    }

    _events?.OnVerificationClicked(isChecked);
  }

  public void SetButtonEnabled(int id, bool enabled) {
    if (this.ButtonControl(id) is { } control)
      control.Enabled = enabled;
  }

  public void SetButtonShield(int id, bool shield) {
    for (var i = 0; i < _buttons.Count; ++i)
      if (_buttons[i].Id == id) {
        _buttons[i] = _buttons[i] with { Shield = shield };
        if (_buttons[i].Control is TaskDialogCommandLink link)
          link.Shield = shield;
      }
  }

  public void SetRadioButtonEnabled(int id, bool enabled) {
    if (this.RadioControl(id) is { } radio)
      radio.Enabled = enabled;
  }

  public void SetText(TaskDialogTextElement element, string text) {
    switch (element) {
      case TaskDialogTextElement.Caption:
        this.Text = text;
        return;
      case TaskDialogTextElement.Heading:
        _content = With(_content, heading: text);
        break;
      case TaskDialogTextElement.Text:
        _content = With(_content, text: text);
        break;
      case TaskDialogTextElement.ExpandedInformation:
        _content = With(_content, expandedInformation: text);
        break;
      case TaskDialogTextElement.Footnote:
        _content = With(_content, footnote: text);
        break;
    }

    this.Build(_content, keepState: true);
  }

  public void SetIcon(bool footnote, TaskDialogStandardIcon standardIcon, IImage? image) {
    _content = footnote ? With(_content, footnoteIcon: (standardIcon, image)) : With(_content, icon: (standardIcon, image));
    this.Build(_content, keepState: true);
  }

  public void SetProgressBar(TaskDialogProgressBarState state, int minimum, int maximum, int value, int marqueeSpeed) {
    var hadBar = _progress is not null;
    _content = With(_content, progress: (state, minimum, maximum, value, marqueeSpeed));
    if (hadBar && _progress is { } bar)
      ApplyProgress(bar, _content);
    else
      this.Build(_content, keepState: true);
  }

  // --- what the user does -------------------------------------------------------------------------

  /// <summary>A button or command link pressed, by the user or by <see cref="ClickButton"/>.</summary>
  private void Press(int id) {
    if (_closing || _events is not { } events)
      return;

    if (!events.OnButtonClicked(id))
      return;

    if (id == (int)TaskDialogResult.Help) {
      events.OnHelp();
      return;
    }

    _resultId = id;
    _closing = true;
    this.Close();
  }

  /// <summary>The close box, Alt+F4 and Escape without a Cancel button: a Cancel while cancelling is allowed.</summary>
  private void OnClosingRequested(object? sender, FormClosingEventArgs e) {
    if (_closing || e.CloseReason != CloseReason.UserClosing)
      return;

    if (!_allowCancel || _events is not { } events || !events.OnButtonClicked((int)TaskDialogResult.Cancel)) {
      e.Cancel = true;
      return;
    }

    _resultId = (int)TaskDialogResult.Cancel;
    _closing = true;
  }

  protected override void OnHelpRequested(HelpEventArgs e) {
    base.OnHelpRequested(e);
    if (e.Handled || _events is not { } events)
      return;

    e.Handled = true;
    events.OnHelp();
  }

  // --- building and laying out a page -------------------------------------------------------------

  /// <summary>
  /// Creates the controls for <paramref name="content"/> and lays them out. <paramref name="keepState"/>
  /// rebuilds the same page after a text, an icon or the progress bar changed, keeping what the user set.
  /// </summary>
  private void Build(TaskDialogContent content, bool keepState = false) {
    var expanded = keepState ? _disclosure?.Expanded ?? content.Expanded : content.Expanded;
    var verificationChecked = keepState ? _verification?.Checked ?? content.VerificationChecked : content.VerificationChecked;
    var checkedRadio = content.CheckedRadioButtonId;
    var radioEnabled = new Dictionary<int, bool>();
    var buttonState = new Dictionary<int, (bool Enabled, bool Shield)>();
    if (keepState) {
      checkedRadio = 0;
      foreach (var (id, radio) in _radios) {
        radioEnabled[id] = radio.Enabled;
        if (radio.Checked)
          checkedRadio = id;
      }

      foreach (var (id, control, shield) in _buttons)
        buttonState[id] = (control.Enabled, shield);
    }

    var focusedButton = keepState ? this.FocusedButtonId() : 0;
    _content = content;
    this.SuspendLayout();
    try {
      this.Controls.Clear();
      _radios.Clear();
      _buttons.Clear();
      _icon = _footnoteIcon = null;
      _bar = null;
      _heading = _text = _expanded = _footnote = null;
      _disclosure = null;
      _progress = null;
      _verification = null;
      _separator = null;

      this.Text = content.Caption;
      this.MinimizeBox = content.AllowMinimize;
      this.RightToLeftLayout = content.RightToLeftLayout;
      this.RightToLeft = content.RightToLeftLayout ? RightToLeft.Yes : RightToLeft.No;
      this.AcceptButton = null;
      this.CancelButton = null;
      _allowCancel = content.AllowCancel;

      var theme = Application.ThemeFor(_backend);
      var font = theme.DefaultFont;
      var headingFont = new Font(font.Family, font.SizeInPoints * 1.25f, FontStyle.Bold);

      this.CreateIcon(content, theme);
      if (content.Heading.Length > 0)
        _heading = new(content.Heading, headingFont, content.EnableLinks);
      if (content.Text.Length > 0)
        _text = new(content.Text, font, content.EnableLinks);
      if (content.ExpandedInformation is { } info) {
        _expanded = new(info, font, content.EnableLinks);
        _disclosure = new(content.ExpandedButtonText, content.CollapsedButtonText) { Expanded = expanded };
        _disclosure.ExpandedChanged += this.OnDisclosureToggled;
      }

      if (content.ProgressBarState is not null) {
        _progress = new ProgressBar();
        ApplyProgress(_progress, content);
      }

      foreach (var radio in content.RadioButtons) {
        var control = new RadioButton {
          Text = radio.Text,
          Enabled = keepState && radioEnabled.TryGetValue(radio.Id, out var enabled) ? enabled : radio.Enabled,
          Checked = radio.Id == checkedRadio,
        };
        var id = radio.Id;
        control.CheckedChanged += (_, _) => this.OnRadioToggled(id, control);
        _radios.Add((id, control));
      }

      foreach (var button in OrderedButtons(content.Buttons)) {
        var (enabled, shield) = keepState && buttonState.TryGetValue(button.Id, out var state) ? state : (button.Enabled, button.Shield);
        var id = button.Id;
        Control control = button.IsCommandLink
            ? new TaskDialogCommandLink(button.Text, button.Description, shield)
            : new Button { Text = CaptionOf(button) };
        control.Enabled = enabled;
        control.Click += (_, _) => this.Press(id);
        _buttons.Add((id, control, shield));
      }

      // A page without a button still has one to close it with, as Win32 shows an OK.
      if (_buttons.Count == 0) {
        var ok = new Button { Text = CaptionOf(new((int)TaskDialogResult.OK, "OK", (int)TaskDialogResult.OK, null, false, true, false)) };
        ok.Click += (_, _) => this.Press((int)TaskDialogResult.OK);
        _buttons.Add(((int)TaskDialogResult.OK, ok, false));
      }

      if (content.VerificationText is { } verification) {
        _verification = new CheckBox { Text = verification, Checked = verificationChecked };
        _verification.CheckedChanged += this.OnVerificationToggled;
      }

      if (content.Footnote is { } footnote) {
        _separator = new();
        _footnote = new(footnote, font, content.EnableLinks);
        _footnoteIcon = CreateSmallIcon(content.FootnoteIcon, content.FootnoteIconImage);
      }

      foreach (var block in (ReadOnlySpan<TaskDialogTextBlock?>)[_heading, _text, _expanded, _footnote])
        if (block is not null)
          block.LinkClicked += this.OnLinkClicked;

      // Enter presses the default button; Escape the Cancel button, which closes through Press so a
      // handler can still keep the dialog open.
      foreach (var (id, control, _) in _buttons) {
        if (control is Button push && (id == content.DefaultButtonId || (content.DefaultButtonId == 0 && this.AcceptButton is null)))
          this.AcceptButton = push;

        if (id == (int)TaskDialogResult.Cancel) {
          _allowCancel = true;
          if (control is Button cancel) {
            this.CancelButton = cancel;
            cancel.DialogResult = DialogResult.None;
          }
        }
      }

      this.ControlBox = true;
      this.Arrange();
    } finally {
      this.ResumeLayout();
    }

    this.FocusInitial(focusedButton != 0 ? focusedButton : content.DefaultButtonId);
  }

  /// <summary>Places every control of the page and sizes the window around them.</summary>
  private void Arrange() {
    var theme = Application.ThemeFor(_backend);
    var font = theme.DefaultFont;
    var scale = _backend.GetDpiScale();
    var pad = Scale(_Pad, scale);
    var gap = Scale(_Gap, scale);
    var smallGap = Scale(_SmallGap, scale);
    var iconSize = Scale(_IconSize, scale);
    var smallIcon = Scale(_SmallIconSize, scale);
    var buttonHeight = Scale(_ButtonHeight, scale);
    var buttonGap = Scale(_ButtonGap, scale);
    var rowHeight = Math.Max(_backend.MeasureText("Ag", font).Height, theme.RowHeight - 4) + 4;

    // The push buttons share one width, wide enough for the longest caption.
    var pushes = 0;
    var pushWidth = Scale(_MinButtonWidth, scale);
    foreach (var (_, control, _) in _buttons)
      if (control is Button push) {
        ++pushes;
        pushWidth = Math.Max(pushWidth, _backend.MeasureText(StripMnemonic(push.Text), font).Width + Scale(_ButtonTextPad, scale));
      }

    var pushesWidth = pushes == 0 ? 0 : (pushes * pushWidth) + ((pushes - 1) * buttonGap);
    var disclosureWidth = _disclosure?.Measure(_backend, font).Width ?? 0;
    var iconColumn = _icon is null ? 0 : iconSize + gap;

    // The text column: the standard width, or the content's own up to a limit.
    var column = Scale(_StandardTextWidth, scale);
    if (_content.SizeToContent) {
      column = 0;
      foreach (var block in (ReadOnlySpan<TaskDialogTextBlock?>)[_heading, _text, _expanded])
        if (block is not null)
          column = Math.Max(column, block.NaturalWidth(_backend));

      column = Math.Clamp(column, Scale(_MinButtonWidth * 2, scale), Scale(_MaxTextWidth, scale));
    }

    foreach (var (_, control, _) in _buttons)
      if (control is TaskDialogCommandLink link)
        column = Math.Max(column, Math.Min(Scale(_MaxTextWidth, scale), link.NaturalWidth(_backend, scale)));

    foreach (var (_, radio) in _radios)
      column = Math.Max(column, Math.Min(Scale(_MaxTextWidth, scale), _backend.MeasureText(radio.Text, font).Width + theme.CheckBoxSize + Scale(12, scale)));

    var bottomRow = pushesWidth + (disclosureWidth > 0 ? disclosureWidth + gap : 0);
    var clientWidth = Math.Max((2 * pad) + iconColumn + column, (2 * pad) + bottomRow);
    column = clientWidth - (2 * pad) - iconColumn;

    var y = pad;
    var left = pad + iconColumn;

    // A shield bar icon puts the heading on a coloured band across the top.
    if (BarColor(_content.Icon) is { } barColor) {
      _bar = new Panel { BackColor = barColor };
      var barHeight = Math.Max(iconSize, _heading?.Arrange(_backend, column) ?? 0) + (2 * pad);
      _bar.Bounds = new(0, 0, clientWidth, barHeight);
      if (_icon is not null) {
        _icon.Bounds = new(pad, pad, iconSize, iconSize);
        _bar.Controls.Add(_icon);
      }

      if (_heading is not null) {
        _heading.ForeColor = Color.White;
        _heading.BackColor = barColor;
        _heading.Bounds = new(left, pad, column, _heading.Arrange(_backend, column));
        _bar.Controls.Add(_heading);
      }

      this.Controls.Add(_bar);
      y = barHeight + gap;
    } else {
      if (_icon is not null) {
        _icon.Bounds = new(pad, pad, iconSize, iconSize);
        this.Controls.Add(_icon);
      }

      if (_heading is not null) {
        var height = _heading.Arrange(_backend, column);
        _heading.Bounds = new(left, y, column, height);
        this.Controls.Add(_heading);
        y += height + smallGap;
      }
    }

    void Block(TaskDialogTextBlock? block) {
      if (block is null)
        return;

      var height = block.Arrange(_backend, column);
      block.Bounds = new(left, y, column, height);
      this.Controls.Add(block);
      y += height + smallGap;
    }

    Block(_text);
    if (_disclosure?.Expanded == true && !_content.ExpandedAfterFootnote)
      Block(_expanded);

    if (_progress is not null) {
      y += smallGap;
      _progress.Bounds = new(left, y, column, Scale(_ProgressHeight, scale));
      this.Controls.Add(_progress);
      y += _progress.Height + gap;
    }

    foreach (var (_, radio) in _radios) {
      radio.Bounds = new(left, y, column, rowHeight);
      this.Controls.Add(radio);
      y += rowHeight;
    }

    if (_radios.Count > 0)
      y += smallGap;

    foreach (var (_, control, _) in _buttons)
      if (control is TaskDialogCommandLink link) {
        var height = link.Arrange(_backend, column, scale);
        link.Bounds = new(left, y, column, height);
        this.Controls.Add(link);
        y += height + Scale(2, scale);
      }

    // The row of push buttons, with the expander's toggle at its left.
    y = Math.Max(y, _icon is null || _bar is not null ? y : pad + iconSize) + gap;
    var rowTop = y;
    if (_disclosure is not null) {
      var size = _disclosure.Measure(_backend, font);
      _disclosure.Bounds = new(pad, rowTop + Math.Max(0, (buttonHeight - size.Height) / 2), size.Width, size.Height);
      this.Controls.Add(_disclosure);
    }

    var x = clientWidth - pad - pushesWidth;
    foreach (var (_, control, _) in _buttons)
      if (control is Button push) {
        push.Bounds = new(x, rowTop, pushWidth, buttonHeight);
        this.Controls.Add(push);
        x += pushWidth + buttonGap;
      }

    if (pushes > 0 || _disclosure is not null)
      y = rowTop + buttonHeight + gap;

    if (_verification is not null) {
      _verification.Bounds = new(pad, y, clientWidth - (2 * pad), rowHeight);
      this.Controls.Add(_verification);
      y += rowHeight + gap;
    }

    if (_footnote is not null) {
      _separator!.Bounds = new(0, y, clientWidth, 1);
      this.Controls.Add(_separator);
      y += gap;
      var footLeft = pad;
      if (_footnoteIcon is not null) {
        _footnoteIcon.Bounds = new(pad, y, smallIcon, smallIcon);
        this.Controls.Add(_footnoteIcon);
        footLeft += smallIcon + smallGap;
      }

      var height = _footnote.Arrange(_backend, clientWidth - pad - footLeft);
      _footnote.Bounds = new(footLeft, y, clientWidth - pad - footLeft, height);
      this.Controls.Add(_footnote);
      y += Math.Max(height, _footnoteIcon is null ? 0 : smallIcon) + gap;
    }

    if (_disclosure?.Expanded == true && _content.ExpandedAfterFootnote && _expanded is not null) {
      var height = _expanded.Arrange(_backend, clientWidth - (2 * pad));
      _expanded.Bounds = new(pad, y, clientWidth - (2 * pad), height);
      this.Controls.Add(_expanded);
      y += height + gap;
    }

    this.ClientSize = new(clientWidth, Math.Max(y + pad - gap, pad * 2));
  }

  /// <summary>Lays the page out again, as the expander opened or closed.</summary>
  private void Rearrange() {
    var focused = this.FocusedButtonId();
    this.SuspendLayout();
    try {
      this.Controls.Clear();
      if (_bar is not null) {
        _bar.Controls.Clear();
        _bar = null;
      }

      this.Arrange();
    } finally {
      this.ResumeLayout();
    }

    if (focused != 0)
      this.FocusInitial(focused);
    else
      _disclosure?.Focus();
  }

  private void OnDisclosureToggled(object? sender, EventArgs e) {
    if (_disclosure is not { } disclosure)
      return;

    this.Rearrange();
    _events?.OnExpandoButtonClicked(disclosure.Expanded);
  }

  private void OnRadioToggled(int id, RadioButton radio) {
    if (_syncing || !radio.Checked)
      return;

    _events?.OnRadioButtonClicked(id);
  }

  private void OnVerificationToggled(object? sender, EventArgs e) {
    if (_syncing || _verification is null)
      return;

    _events?.OnVerificationClicked(_verification.Checked);
  }

  private void OnLinkClicked(object? sender, TaskDialogLinkClickedEventArgs e) => _events?.OnHyperlinkClicked(e.LinkHref);

  private int FocusedButtonId() {
    foreach (var (id, control, _) in _buttons)
      if (control.Focused)
        return id;

    return 0;
  }

  private void FocusInitial(int id) {
    var target = this.ButtonControl(id) ?? (_buttons.Count > 0 ? _buttons[0].Control : null);
    if (target is null)
      return;

    this.ActiveControl = target;
    if (target.IsHandleCreated)
      target.Focus();
  }

  private void CreateIcon(TaskDialogContent content, ITheme theme) {
    if (content.IconImage is { } image)
      _icon = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, ShowsIcon = true, Image = image };
    else if (content.Icon != TaskDialogStandardIcon.None)
      _icon = new TaskDialogIconGlyph(content.Icon);
  }

  private static Control? CreateSmallIcon(TaskDialogStandardIcon icon, IImage? image) {
    if (image is not null)
      return new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, ShowsIcon = true, Image = image };

    return icon == TaskDialogStandardIcon.None ? null : new TaskDialogIconGlyph(icon);
  }

  private static void ApplyProgress(ProgressBar bar, TaskDialogContent content) {
    var state = content.ProgressBarState ?? TaskDialogProgressBarState.Normal;
    var marquee = state is TaskDialogProgressBarState.Marquee or TaskDialogProgressBarState.MarqueePaused;
    bar.Style = marquee ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
    bar.MarqueeAnimationSpeed = state == TaskDialogProgressBarState.MarqueePaused ? 0 : content.ProgressBarMarqueeSpeed > 0 ? content.ProgressBarMarqueeSpeed : 30;
    var minimum = Math.Min(content.ProgressBarMinimum, content.ProgressBarMaximum);
    var maximum = Math.Max(content.ProgressBarMinimum, content.ProgressBarMaximum);
    bar.Minimum = 0;
    bar.Maximum = maximum;
    bar.Minimum = minimum;
    bar.Value = Math.Clamp(content.ProgressBarValue, minimum, maximum);
  }

  /// <summary>Custom buttons first, in order, then the standard ones in the order Win32 shows them.</summary>
  private static IEnumerable<TaskDialogButtonContent> OrderedButtons(IReadOnlyList<TaskDialogButtonContent> buttons) {
    foreach (var button in buttons)
      if (button.StandardResult == 0)
        yield return button;

    foreach (var result in (TaskDialogResult[])[
        TaskDialogResult.OK, TaskDialogResult.Yes, TaskDialogResult.No, TaskDialogResult.Abort, TaskDialogResult.Retry,
        TaskDialogResult.Ignore, TaskDialogResult.TryAgain, TaskDialogResult.Continue, TaskDialogResult.Cancel,
        TaskDialogResult.Close, TaskDialogResult.Help])
      foreach (var button in buttons)
        if (button.StandardResult == (int)result)
          yield return button;
  }

  /// <summary>A push button's caption: a standard button's through <see cref="MessageBox.ButtonCaptions"/> where it has a <see cref="DialogResult"/>.</summary>
  private static string CaptionOf(TaskDialogButtonContent button) {
    if (button.StandardResult is >= (int)DialogResult.OK and <= (int)DialogResult.No
        && MessageBox.ButtonCaptions?.Invoke((DialogResult)button.StandardResult) is { Length: > 0 } localised)
      return localised;

    return (TaskDialogResult)button.StandardResult switch {
      TaskDialogResult.TryAgain => "&Try Again",
      TaskDialogResult.Continue => "&Continue",
      TaskDialogResult.Close => "&Close",
      TaskDialogResult.Help => "&Help",
      TaskDialogResult.Yes => "&Yes",
      TaskDialogResult.No => "&No",
      TaskDialogResult.Abort => "&Abort",
      TaskDialogResult.Retry => "&Retry",
      TaskDialogResult.Ignore => "&Ignore",
      _ => button.Text,
    };
  }

  /// <summary>The band colour a shield bar icon puts behind the heading.</summary>
  private static Color? BarColor(TaskDialogStandardIcon icon) => icon switch {
    TaskDialogStandardIcon.ShieldBlueBar => Color.FromArgb(0xFF, 0x1F, 0x5F, 0xA8),
    TaskDialogStandardIcon.ShieldGrayBar => Color.FromArgb(0xFF, 0x6E, 0x6E, 0x6E),
    TaskDialogStandardIcon.ShieldWarningYellowBar => Color.FromArgb(0xFF, 0xC8, 0x8A, 0x00),
    TaskDialogStandardIcon.ShieldErrorRedBar => Color.FromArgb(0xFF, 0xB0, 0x22, 0x22),
    TaskDialogStandardIcon.ShieldSuccessGreenBar => Color.FromArgb(0xFF, 0x2E, 0x7D, 0x32),
    _ => null,
  };

  internal static string StripMnemonic(string text) {
    if (text.IndexOf('&') < 0)
      return text;

    var builder = new System.Text.StringBuilder(text.Length);
    for (var i = 0; i < text.Length; ++i) {
      if (text[i] == '&' && i + 1 < text.Length) {
        ++i;
        builder.Append(text[i]);
        continue;
      }

      builder.Append(text[i]);
    }

    return builder.ToString();
  }

  private static int Scale(int value, double scale) => (int)Math.Round(value * scale);

  private static TaskDialogContent With(
      TaskDialogContent c,
      string? heading = null,
      string? text = null,
      string? expandedInformation = null,
      string? footnote = null,
      (TaskDialogStandardIcon Icon, IImage? Image)? icon = null,
      (TaskDialogStandardIcon Icon, IImage? Image)? footnoteIcon = null,
      (TaskDialogProgressBarState State, int Minimum, int Maximum, int Value, int Speed)? progress = null) => new() {
    Caption = c.Caption,
    Heading = heading ?? c.Heading,
    Text = text ?? c.Text,
    Icon = icon?.Icon ?? c.Icon,
    IconImage = icon is { } i ? i.Image : c.IconImage,
    Buttons = c.Buttons,
    DefaultButtonId = c.DefaultButtonId,
    RadioButtons = c.RadioButtons,
    CheckedRadioButtonId = c.CheckedRadioButtonId,
    VerificationText = c.VerificationText,
    VerificationChecked = c.VerificationChecked,
    ExpandedInformation = c.ExpandedInformation is null ? null : expandedInformation ?? c.ExpandedInformation,
    ExpandedButtonText = c.ExpandedButtonText,
    CollapsedButtonText = c.CollapsedButtonText,
    Expanded = c.Expanded,
    ExpandedAfterFootnote = c.ExpandedAfterFootnote,
    Footnote = c.Footnote is null ? null : footnote ?? c.Footnote,
    FootnoteIcon = footnoteIcon?.Icon ?? c.FootnoteIcon,
    FootnoteIconImage = footnoteIcon is { } f ? f.Image : c.FootnoteIconImage,
    ProgressBarState = progress?.State ?? c.ProgressBarState,
    ProgressBarMinimum = progress?.Minimum ?? c.ProgressBarMinimum,
    ProgressBarMaximum = progress?.Maximum ?? c.ProgressBarMaximum,
    ProgressBarValue = progress?.Value ?? c.ProgressBarValue,
    ProgressBarMarqueeSpeed = progress?.Speed ?? c.ProgressBarMarqueeSpeed,
    AllowCancel = c.AllowCancel,
    AllowMinimize = c.AllowMinimize,
    SizeToContent = c.SizeToContent,
    RightToLeftLayout = c.RightToLeftLayout,
    EnableLinks = c.EnableLinks,
    CenterOwner = c.CenterOwner,
  };
}
