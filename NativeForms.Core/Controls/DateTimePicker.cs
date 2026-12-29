using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A date field in the ComboBox shape: a closed, owner-drawn field showing <see cref="Value"/> in the
/// invariant <see cref="Format"/> with a themed drop arrow, which opens a light-dismiss popup hosting
/// the same month page as <see cref="MonthCalendar"/> — both surfaces run one shared engine, so they
/// stay pixel- and behavior-identical. Clicking a day commits it into <see cref="Value"/> preserving
/// the time of day; Escape or clicking elsewhere cancels. With <see cref="ShowCheckBox"/> the field
/// carries a check box; while unchecked the text greys and the value cannot be changed. Closed,
/// Up/Down step the day (the classic control steps whichever date part is focused — per-part focus is
/// not implemented yet, and neither is time editing) and Alt+Down or F4 opens the calendar. With
/// <see cref="ShowUpDown"/> a spinner replaces the drop arrow and the calendar never opens.
/// </summary>
[DesignerCategory("Date and time")]
public class DateTimePicker : OwnerDrawnControl {
  /// <summary>The Windows Forms default of 200×23 — the height in Segoe UI 9 pt.</summary>
  protected override Size DefaultSize => new(200, 23);

  /// <summary>
  /// Whether the control mirrors its layout when <see cref="Control.RightToLeft"/> resolves to
  /// <see cref="NativeForms.RightToLeft.Yes"/>: the drop-down button sits on the left and the calendar opens aligned the other way. Painting, mouse coordinates and hosted children
  /// are mirrored together, so the control's own coordinates run from the right. Off by default, as in
  /// Windows Forms; without it only the text direction changes.
  /// </summary>
  public bool RightToLeftLayout {
    get => this.RightToLeftLayoutValue;
    set => this.SetRightToLeftLayout(value);
  }

  /// <summary>Raised after <see cref="RightToLeftLayout"/> changed.</summary>
  public event EventHandler? RightToLeftLayoutChanged {
    add => this.AddHandler(RightToLeftLayoutChangedEvent, value);
    remove => this.RemoveHandler(RightToLeftLayoutChangedEvent, value);
  }

  /// <summary>Raises <see cref="RightToLeftLayoutChanged"/>.</summary>
  protected virtual void OnRightToLeftLayoutChanged(EventArgs e) => this.RaiseEvent(RightToLeftLayoutChangedEvent, e);

  /// <inheritdoc/>
  private protected override bool SupportsRightToLeftLayout => true;

  /// <inheritdoc/>
  private protected override void RaiseRightToLeftLayoutChanged() => this.OnRightToLeftLayoutChanged(EventArgs.Empty);

  /// <summary>The gap around the check box and before the text.</summary>
  private const int _Padding = 4;

  /// <summary>The earliest date a picker takes, 1 January 1753, as Windows Forms' <c>DateTimePicker.MinimumDateTime</c>.</summary>
  public static DateTime MinimumDateTime => CalendarCore.MinimumDate;

  /// <summary>The latest date a picker takes, 31 December 9998, as Windows Forms' <c>DateTimePicker.MaximumDateTime</c>.</summary>
  public static DateTime MaximumDateTime => CalendarCore.MaximumDate;

  /// <summary>The earliest date a picker takes; the field Windows Forms keeps beside <see cref="MinimumDateTime"/>.</summary>
  public static readonly DateTime MinDateTime = CalendarCore.MinimumDate;

  /// <summary>The latest date a picker takes; the field Windows Forms keeps beside <see cref="MaximumDateTime"/>.</summary>
  public static readonly DateTime MaxDateTime = CalendarCore.MaximumDate;

  /// <summary>The system colour Windows Forms names as the drop-down calendar's default month background, the window colour.
  /// NativeForms draws the calendar in the theme's colours until <see cref="CalendarMonthBackground"/> is set.</summary>
  protected static readonly Color DefaultMonthBackColor = Color.FromKnownColor(KnownColor.Window);

  /// <summary>The system colour Windows Forms names as the calendar title's default background, the active caption colour.</summary>
  protected static readonly Color DefaultTitleBackColor = Color.FromKnownColor(KnownColor.ActiveCaption);

  /// <summary>The system colour Windows Forms names as the calendar title's default text colour.</summary>
  protected static readonly Color DefaultTitleForeColor = Color.FromKnownColor(KnownColor.ActiveCaptionText);

  /// <summary>The system colour Windows Forms names as the default colour of the neighbouring months' days, the grey text colour.</summary>
  protected static readonly Color DefaultTrailingForeColor = Color.FromKnownColor(KnownColor.GrayText);

  /// <summary>The field frame around the text line: the same allowance as an up-down's field.</summary>
  private const int _FieldChrome = 8;

  /// <summary>The height of one line of the field's text plus its frame, measured through the backend; the current
  /// height before realization.</summary>
  public int PreferredHeight
      => this.Backend is { } backend ? backend.MeasureText("Ag", this.Font).Height + _FieldChrome : this.Height;

  private DateTime _value = DateTime.Now;
  private DateTime _minDate = CalendarCore.MinimumDate;
  private DateTime _maxDate = CalendarCore.MaximumDate;
  private string? _text;
  private bool _droppedDown;
  private bool _focused;

  private CalendarCore? _calendar;
  private IPopupPeer? _popup;
  private Size _popupSize;

  /// <summary>The drop-down calendar's colours and font, created on the first explicit set.</summary>
  private CalendarAppearance? _look;

  /// <summary>The picked date and time, clamped into [<see cref="MinDate"/>, <see cref="MaxDate"/>].
  /// Setting it repaints and raises <see cref="ValueChanged"/> when the value actually changes, then,
  /// where the field shows another text, <see cref="Control.TextChanged"/>.</summary>
  public DateTime Value {
    get => _value;
    set {
      var text = this.TellsOfChanges ? this.FormatValue() : null;
      if (!this.MoveValue(value))
        return;

      if (text is null)
        this.TellBindings(nameof(this.Text));
      else if (text != this.FormatValue())
        this.OnTextChanged(EventArgs.Empty);
    }
  }

  /// <summary>Takes the value into a new range, which raises no TextChanged in Windows Forms.</summary>
  private void ClampValue() {
    if (!Application.FollowsWindowsForms)
      this.Value = _value;
    else if (this.MoveValue(_value))
      this.TellBindings(nameof(this.Text));
  }

  /// <summary>Clamps and applies a value and raises <see cref="ValueChanged"/> if it moved.</summary>
  private bool MoveValue(DateTime value) {
    var clamped = value < _minDate ? _minDate : value > _maxDate ? _maxDate : value;
    if (_value == clamped)
      return false;

    _value = clamped;
    _text = null;
    this.Invalidate();
    this.OnValueChanged(EventArgs.Empty);
    return true;
  }

  /// <summary>
  /// The date as the field shows it. Assigning reads a date in the culture of <see cref="Strings.DateTimeFormat"/> into
  /// <see cref="Value"/>; an empty text sets the current date and time, as in Windows Forms.
  /// </summary>
  /// <exception cref="FormatException">The text is no date.</exception>
  public override string Text {
    get => this.FormatValue();
    set => this.Value = string.IsNullOrEmpty(value) ? DateTime.Now : DateTime.Parse(value, Strings.DateTimeFormat);
  }

  /// <summary>The earliest pickable date; assignments and steps clamp to it.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is later than <see cref="MaxDate"/>.</exception>
  public DateTime MinDate {
    get => _minDate;
    set {
      if (value < CalendarCore.MinimumDate)
        value = CalendarCore.MinimumDate;

      ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _maxDate);
      _minDate = value;
      this.ClampValue();
      this.Invalidate();
    }
  }

  /// <summary>The latest pickable date; assignments and steps clamp to it.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is earlier than <see cref="MinDate"/>.</exception>
  public DateTime MaxDate {
    get => _maxDate;
    set {
      if (value > CalendarCore.MaximumDate)
        value = CalendarCore.MaximumDate;

      ArgumentOutOfRangeException.ThrowIfLessThan(value, _minDate);
      _maxDate = value;
      this.ClampValue();
      this.Invalidate();
    }
  }

  /// <summary>An optional per-day background colour for the drop-down calendar — shade holidays and
  /// the like. Applied the next time the calendar opens.</summary>
  public Func<DateTime, System.Drawing.Color?>? DayBackgroundProvider { get; set; }

  /// <summary>An optional predicate that blocks individual days in the drop-down from being picked,
  /// on top of <see cref="MinDate"/>/<see cref="MaxDate"/>.</summary>
  public Func<DateTime, bool>? DateSelectable { get; set; }

  /// <summary>An optional per-day tooltip for the drop-down calendar, shown on hover.</summary>
  public Func<DateTime, string?>? DayTooltipProvider { get; set; }

  /// <summary>How the closed field renders <see cref="Value"/>; always the invariant culture.</summary>
  public DateTimePickerFormat Format {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _text = null;
      this.Invalidate();
      this.OnFormatChanged(EventArgs.Empty);
    }
  } = DateTimePickerFormat.Long;

  /// <summary>The invariant pattern used while <see cref="Format"/> is
  /// <see cref="DateTimePickerFormat.Custom"/>; empty renders an empty field.</summary>
  public string CustomFormat {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      _text = null;
      this.Invalidate();
    }
  } = string.Empty;

  /// <summary>Whether the field carries a check box in front of the text.</summary>
  public bool ShowCheckBox {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether the value applies. While <see cref="ShowCheckBox"/> is on and this is off,
  /// the text greys and every value-changing gesture is suppressed.</summary>
  public bool Checked {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = true;

  /// <summary>Whether the field shows a spinner instead of the drop arrow: its buttons and Up/Down
  /// step the day, and the calendar never opens. Turning it on closes an open calendar.</summary>
  public bool ShowUpDown {
    get => field;
    set {
      if (field == value)
        return;

      if (value)
        this.CloseDropDown();

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Which edge of the field the drop-down calendar lines up with.</summary>
  public LeftRightAlignment DropDownAlign { get; set; } = LeftRightAlignment.Left;

  /// <summary>The font of the drop-down calendar; until set it is the field's <see cref="Control.Font"/>
  /// for reading and the theme's font for painting, as the calendar always was.</summary>
  public Font CalendarFont {
    get => _look?.Font ?? this.Font;
    set => (_look ??= new()).Font = value;
  }

  /// <summary>The day numbers of the drop-down calendar; <see cref="Color.Empty"/> for the theme's text colour.</summary>
  public Color CalendarForeColor {
    get => _look?.ForeColor ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.ForeColor = color);
  }

  /// <summary>The page background of the drop-down calendar; <see cref="Color.Empty"/> for the theme's field background.</summary>
  public Color CalendarMonthBackground {
    get => _look?.MonthBackground ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.MonthBackground = color);
  }

  /// <summary>The title-row background of the drop-down calendar; <see cref="Color.Empty"/> for the page background.</summary>
  public Color CalendarTitleBackColor {
    get => _look?.TitleBackColor ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.TitleBackColor = color);
  }

  /// <summary>The title text and arrows of the drop-down calendar; <see cref="Color.Empty"/> for the theme's text colour.</summary>
  public Color CalendarTitleForeColor {
    get => _look?.TitleForeColor ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.TitleForeColor = color);
  }

  /// <summary>The leading and trailing days of the drop-down calendar; <see cref="Color.Empty"/> for the theme's disabled text.</summary>
  public Color CalendarTrailingForeColor {
    get => _look?.TrailingForeColor ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.TrailingForeColor = color);
  }

  /// <summary>Stores a calendar colour, creating the appearance only for a real colour, and repaints an open calendar.</summary>
  private void SetLook(Color color, Action<CalendarAppearance, Color> store) {
    if (_look is null && color.IsEmpty)
      return;

    store(_look ??= new(), color);
    _popup?.InvalidateAll();
  }

  /// <summary>Whether the calendar popup is currently open.</summary>
  public bool DroppedDown => _droppedDown;

  /// <summary>Raised when <see cref="Value"/> changes, by user gesture or assignment.</summary>
  public event EventHandler? ValueChanged;

  /// <summary>Raised when the calendar popup opens.</summary>
  public event EventHandler? DropDown;

  /// <summary>Raised when the calendar popup closes — by pick, cancel or light dismissal alike.</summary>
  public event EventHandler? CloseUp;

  /// <summary>Raised when <see cref="Format"/> changes.</summary>
  public event EventHandler? FormatChanged;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>An open calendar claims Enter (pick) and Escape (close) ahead of the form's dialog keys.</summary>
  protected override bool IsInputKey(Keys keyData)
      => this.DroppedDown && keyData is Keys.Enter or Keys.Escape;

  /// <summary>The width of the arrow-button zone at the right edge of the field.</summary>
  private int ButtonWidth => this.Theme.ScrollBarSize + 1;

  /// <summary>Whether value-changing gestures are currently suppressed by the unchecked box.</summary>
  private bool ValueLocked => this.ShowCheckBox && !this.Checked;

  /// <summary>Raises <see cref="ValueChanged"/>.</summary>
  protected virtual void OnValueChanged(EventArgs e) => this.ValueChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="DropDown"/>.</summary>
  protected virtual void OnDropDown(EventArgs e) => this.DropDown?.Invoke(this, e);

  /// <summary>Raises <see cref="CloseUp"/>.</summary>
  protected virtual void OnCloseUp(EventArgs e) => this.CloseUp?.Invoke(this, e);

  /// <summary>Raises <see cref="FormatChanged"/>.</summary>
  protected virtual void OnFormatChanged(EventArgs e) => this.FormatChanged?.Invoke(this, e);

  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _droppedDown = false;
    _popup?.Dispose();
    _popup = null;
  }

  // --- The closed field --------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var width = this.Width;
    var height = this.Height;
    g.FillRectangle(theme.FieldBackground, new Rectangle(0, 0, width, height));

    var textLeft = _Padding;
    if (this.ShowCheckBox) {
      GlyphRenderer.DrawCheckBox(g, theme, new(_Padding, (height - this.Theme.CheckBoxSize) / 2, this.Theme.CheckBoxSize, this.Theme.CheckBoxSize), this.Checked);
      textLeft = _Padding + this.Theme.CheckBoxSize + _Padding;
    }

    var buttonWidth = this.ButtonWidth;
    var textColor = !this.Enabled || this.ValueLocked ? theme.DisabledText : theme.ControlText;
    g.DrawText(this.FormatValue(), theme.DefaultFont, textColor, new Rectangle(textLeft, 0, Math.Max(0, width - buttonWidth - textLeft), height), ContentAlignment.MiddleLeft);

    if (this.ShowUpDown) {
      SpinnerRenderer.Paint(g, theme, width, height, 0, this.Enabled && !this.ValueLocked);
      if (_focused)
        g.DrawRectangle(theme.Accent, new Rectangle(0, 0, width, height));

      return;
    }

    // The drop-down arrow, centered in the button zone.
    var arrowColor = this.Enabled ? theme.ControlText : theme.DisabledText;
    GlyphRenderer.DrawComboArrow(g, arrowColor, new Rectangle(width - buttonWidth, 0, buttonWidth, height), this.Enabled);

    g.DrawRectangle(_focused ? theme.Accent : theme.Border, new Rectangle(0, 0, width, height));
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    if (this.ShowCheckBox && e.X < _Padding + this.Theme.CheckBoxSize + _Padding) {
      this.Checked = !this.Checked;
      return;
    }

    if (this.ShowUpDown) {
      if (SpinnerRenderer.UpButton(this.Theme, this.Width, this.Height).Contains(e.Location))
        this.StepDays(+1);
      else if (SpinnerRenderer.DownButton(this.Theme, this.Width, this.Height).Contains(e.Location))
        this.StepDays(-1);

      return;
    }

    if (_droppedDown)
      this.CloseDropDown();
    else
      this.OpenDropDown();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.KeyCode == Keys.F4 || (e.KeyCode == Keys.Down && e.Alt)) {
      if (_droppedDown && e.KeyCode == Keys.F4)
        this.CloseDropDown();
      else
        this.OpenDropDown();

      e.Handled = true;
      return;
    }

    if (_droppedDown) {
      if (e.KeyCode == Keys.Escape) {
        this.CloseDropDown();
        e.Handled = true;
        return;
      }

      _calendar?.HandleKeyDown(e); // the popup calendar owns navigation while open
      return;
    }

    switch (e.KeyCode) {
      case Keys.Up: // closed arrows step the day directly; per-part stepping is pending
        this.StepDays(+1);
        e.Handled = true;
        break;

      case Keys.Down:
        this.StepDays(-1);
        e.Handled = true;
        break;
    }
  }

  /// <inheritdoc/>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    _focused = true;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    _focused = false;
    this.CloseDropDown();
    this.Invalidate();
  }

  /// <summary>Formats <see cref="Value"/> with the pattern of the active <see cref="Format"/>
  /// through <see cref="Strings.DateTimeFormat"/> (invariant by default), cached between value
  /// changes so painting stays allocation-free.</summary>
  private string FormatValue()
      => _text ??= this.Format switch {
        DateTimePickerFormat.Long => _value.ToString("dddd, dd MMMM yyyy", Strings.DateTimeFormat),
        DateTimePickerFormat.Short => _value.ToString("MM/dd/yyyy", Strings.DateTimeFormat),
        DateTimePickerFormat.Time => _value.ToString("HH:mm:ss", Strings.DateTimeFormat),
        _ => this.CustomFormat.Length > 0 ? _value.ToString(this.CustomFormat, Strings.DateTimeFormat) : string.Empty,
      };

  /// <summary>Moves <see cref="Value"/> by whole days, refusing steps that leave the clamp window
  /// and steps while the unchecked box locks the value.</summary>
  private void StepDays(int days) {
    if (this.ValueLocked)
      return;

    var target = _value.AddDays(days);
    if (target < _minDate || target > _maxDate)
      return;

    this.Value = target;
  }

  // --- The calendar popup ------------------------------------------------------------------------

  /// <summary>
  /// Opens the calendar popup below the field, its page centered on <see cref="Value"/> and its edge
  /// lined up by <see cref="DropDownAlign"/>. A no-op while already open, while <see cref="ShowUpDown"/>,
  /// or before the control is realized (only a live widget knows its screen position).
  /// </summary>
  public void OpenDropDown() {
    if (_droppedDown || this.ShowUpDown)
      return;

    var backend = this.Backend;
    if (backend is null)
      return;

    var popup = _popup ??= this.CreatePopup(backend);
    var calendar = _calendar!;
    var theme = this.Theme;
    _popupSize = new(7 * (theme.RowHeight + 4), 8 * theme.RowHeight);

    var day = _value.Date;
    calendar.MinDate = _minDate;
    calendar.MaxDate = _maxDate;
    calendar.DayBackgroundProvider = this.DayBackgroundProvider;
    calendar.DateSelectable = this.DateSelectable;
    calendar.DayTooltipProvider = this.DayTooltipProvider;
    calendar.Appearance = _look;
    calendar.TodayDate = DateTime.Today;
    calendar.SelectionStart = day;
    calendar.SelectionEnd = day;
    calendar.AnchorDate = day;
    calendar.FocusDate = day;
    calendar.DisplayMonth = new(day.Year, day.Month, 1);
    calendar.Level = CalendarLevel.Month; // every open starts on the day page, however it was left

    _droppedDown = true;
    this.OwnsOpenPopup = true;
    // DropDownAlign names the side in the control's own coordinates, which run from the right while it
    // mirrors its layout; the popup is placed on the screen, so the side is turned back there.
    var alignRight = (this.DropDownAlign == LeftRightAlignment.Right) != this.IsMirroredSurface;
    var left = alignRight ? this.Width - _popupSize.Width : 0;
    popup.ShowAt(this.PointToScreen(new Point(left, this.Height)), _popupSize);
    this.Invalidate();
    this.OnDropDown(EventArgs.Empty);
  }

  /// <summary>Closes the calendar popup without committing. A no-op while closed.</summary>
  public void CloseDropDown() {
    if (!_droppedDown)
      return;

    _droppedDown = false;
    this.OwnsOpenPopup = false;
    _popup?.Hide();
    this.Invalidate();
    this.OnCloseUp(EventArgs.Empty);
  }

  private IPopupPeer CreatePopup(IPlatformBackend backend) {
    var calendar = new CalendarCore();
    calendar.Invalidated = () => _popup?.InvalidateAll();
    calendar.DateSelected = this.OnCalendarDateSelected;
    _calendar = calendar;

    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.PaintCalendar(calendar, e.Graphics);
    popup.MouseDown += (_, e) => calendar.HandleMouseDown(this.Theme, _popupSize, this.MirrorPopupInput(e));
    popup.MouseMove += (_, e) => calendar.HandleMouseMove(this.Theme, _popupSize, this.MirrorPopupInput(e));
    popup.MouseUp += (_, e) => calendar.HandleMouseUp(this.MirrorPopupInput(e));
    popup.MouseWheel += (_, e) => calendar.HandleMouseWheel(e.Delta);
    popup.KeyDown += (_, e) => this.DispatchKeyDown(e); // backends with a keyboard grab route keys here
    popup.Dismissed += (_, _) => this.OnPopupDismissed();
    return popup;
  }

  /// <summary>Paints the popup calendar, mirrored along with the picker under <see cref="RightToLeftLayout"/>.</summary>
  private void PaintCalendar(CalendarCore calendar, IGraphics graphics) {
    if (!this.IsMirroredSurface) {
      calendar.Paint(graphics, this.Theme, _popupSize, true);
      return;
    }

    var mirror = MirroredGraphics.Shared;
    var (outer, axis) = (mirror.Inner, mirror.Axis);
    try {
      calendar.Paint(mirror.Bind(graphics, _popupSize.Width), this.Theme, _popupSize, true);
    } finally {
      mirror.Restore(outer, axis);
    }
  }

  /// <summary>A pointer position over the popup in the calendar's own, possibly mirrored, coordinates.</summary>
  private MouseEventArgs MirrorPopupInput(MouseEventArgs e)
      => this.IsMirroredSurface ? new(e.Button, _popupSize.Width - 1 - e.X, e.Y, e.Delta, e.Modifiers, e.Clicks) : e;

  /// <summary>Commits the day the popup calendar selected — keeping the time of day — unless the
  /// unchecked box locks the value; the popup closes either way.</summary>
  private void OnCalendarDateSelected() {
    this.CloseDropDown();
    if (this.ValueLocked)
      return;

    this.Value = _calendar!.SelectionStart.Date + _value.TimeOfDay;
  }

  /// <summary>Reacts to light dismissal (click outside, grab loss, Escape): the surface is already
  /// hidden, so only the open flag and the field's arrow state need resetting.</summary>
  private void OnPopupDismissed() {
    if (!_droppedDown)
      return;

    _droppedDown = false;
    this.OwnsOpenPopup = false;
    this.Invalidate();
    this.OnCloseUp(EventArgs.Empty);
  }
}
