using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn calendar in the native theme: one or more month pages (<see cref="CalendarDimensions"/>),
/// each a title row ("July 2026", invariant), a day-of-week header of two-letter invariant names
/// starting at <see cref="FirstDayOfWeek"/>, an optional week-number column and a 6×7 day grid with
/// leading/trailing days greyed, <see cref="BoldedDates"/> bold and today circled in the accent color,
/// over a "Today:" row (<see cref="ShowToday"/>). A click selects one day; Shift+click or dragging
/// selects a range of up to <see cref="MaxSelectionCount"/> days. The keyboard moves a focus day
/// (arrows), pages months (PageUp/PageDown, with Ctrl whole years), jumps to the month edges
/// (Home/End) and selects (Enter/Space); the wheel and the arrows page <see cref="ScrollChange"/>
/// months. Days outside [<see cref="MinDate"/>, <see cref="MaxDate"/>] paint disabled and reject clicks.
/// </summary>
[DesignerCategory("Date and time")]
public class MonthCalendar : OwnerDrawnControl {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin => new(9);

  /// <summary>
  /// Whether the control mirrors its layout when <see cref="Control.RightToLeft"/> resolves to
  /// <see cref="NativeForms.RightToLeft.Yes"/>: the weekdays run from the right and the month arrows swap sides. Painting, mouse coordinates and hosted children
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

  /// <summary>The width of a day column in the automatic size.</summary>
  private const int _DayWidth = 28;

  /// <summary>The height of one month page (title, header, six weeks) in the automatic size.</summary>
  private const int _PageHeight = 164;

  /// <summary>The height of the today row in the automatic size.</summary>
  private const int _TodayHeight = 22;

  private readonly CalendarCore _core;
  private bool _focused;
  private DateTime? _hoverDay;
  private ToolTip? _dayTip;

  /// <summary>Creates a calendar showing the current month with today selected.</summary>
  public MonthCalendar() {
    var core = new CalendarCore();
    core.Invalidated = this.Invalidate;
    core.SelectionChanged = this.RaiseDateChanged;
    core.DateSelected = this.RaiseDateSelected;
    core.ShowToday = true;
    _core = core;
  }

  /// <summary>One month page with the today row, as in Windows Forms; <see cref="CalendarDimensions"/>,
  /// <see cref="ShowWeekNumbers"/> and <see cref="ShowToday"/> grow and shrink a calendar still at its
  /// automatic size.</summary>
  protected override Size DefaultSize => new(7 * _DayWidth, _PageHeight + _TodayHeight);

  /// <summary>The size the calendar takes for its current pages, week column and today row.</summary>
  private Size AutomaticSize => new(
      _core.Columns * _DayWidth * (_core.ShowWeekNumbers ? 8 : 7),
      (_core.Rows * _PageHeight) + (_core.ShowToday ? _TodayHeight : 0));

  /// <summary>Applies a layout change, following it with the size while the calendar is at its automatic size.</summary>
  private void ChangeLayout(Action<CalendarCore> change) {
    var automatic = this.Size == this.AutomaticSize;
    change(_core);
    _core.ShowMonthOf(_core.FocusDate);
    if (automatic)
      this.Size = this.AutomaticSize;

    this.Invalidate();
  }

  /// <summary>How many month pages show, as columns × rows; at most 12 months in all, as in Windows
  /// Forms: a wider grid is cut to 12 columns, then the rows to what still fits. A calendar at its
  /// automatic size grows to fit.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A dimension is less than 1.</exception>
  public Size CalendarDimensions {
    get => new(_core.Columns, _core.Rows);
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value.Width, 1, nameof(value));
      ArgumentOutOfRangeException.ThrowIfLessThan(value.Height, 1, nameof(value));
      var columns = Math.Min(value.Width, CalendarCore.MaximumMonths);
      var rows = Math.Min(value.Height, CalendarCore.MaximumMonths / columns);
      if (columns == _core.Columns && rows == _core.Rows)
        return;

      this.ChangeLayout(core => {
        core.Columns = columns;
        core.Rows = rows;
      });
    }
  }

  /// <summary>How many months the paging arrows and the wheel move; 0 (the default) moves by the
  /// number of months shown.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative or above 20000.</exception>
  public int ScrollChange {
    get => _core.ScrollChange;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 20000);
      _core.ScrollChange = value;
    }
  }

  /// <summary>Whether the "Today:" row under the pages shows; clicking it selects <see cref="TodayDate"/>.</summary>
  public bool ShowToday {
    get => _core.ShowToday;
    set {
      if (_core.ShowToday != value)
        this.ChangeLayout(core => core.ShowToday = value);
    }
  }

  /// <summary>Whether today wears the accent circle in the grid and the marker in the today row.</summary>
  public bool ShowTodayCircle {
    get => _core.ShowTodayCircle;
    set {
      if (_core.ShowTodayCircle == value)
        return;

      _core.ShowTodayCircle = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether a week-number column leads every page: ISO 8601 weeks while the week starts on
  /// Monday, otherwise the week holding January 1 is week 1.</summary>
  public bool ShowWeekNumbers {
    get => _core.ShowWeekNumbers;
    set {
      if (_core.ShowWeekNumbers != value)
        this.ChangeLayout(core => core.ShowWeekNumbers = value);
    }
  }

  /// <summary>The background of the title rows; <see cref="Color.Empty"/> for the theme's page background.</summary>
  public Color TitleBackColor {
    get => _core.Appearance?.TitleBackColor ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.TitleBackColor = color);
  }

  /// <summary>The title text and paging arrows; <see cref="Color.Empty"/> for the theme's text colour.</summary>
  public Color TitleForeColor {
    get => _core.Appearance?.TitleForeColor ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.TitleForeColor = color);
  }

  /// <summary>The leading and trailing days of the neighbouring months; <see cref="Color.Empty"/> for
  /// the theme's disabled text.</summary>
  public Color TrailingForeColor {
    get => _core.Appearance?.TrailingForeColor ?? Color.Empty;
    set => this.SetLook(value, static (look, color) => look.TrailingForeColor = color);
  }

  /// <summary>Stores a colour in the lazily created appearance and repaints.</summary>
  private void SetLook(Color color, Action<CalendarAppearance, Color> store) {
    if (_core.Appearance is null && color.IsEmpty)
      return;

    store(_core.Appearance ??= new(), color);
    this.Invalidate();
  }

  // --- Bolded dates ------------------------------------------------------------------------------

  /// <summary>Days painted bold. Reading returns a copy; setting replaces the list and repaints.</summary>
  public DateTime[] BoldedDates {
    get => ToArray(_core.Bolded?.Dates);
    set {
      this.Bolding.Dates = ToList(value);
      this.Invalidate();
    }
  }

  /// <summary>Days painted bold every year (month and day count). Reading returns a copy; setting
  /// replaces the list and repaints.</summary>
  public DateTime[] AnnuallyBoldedDates {
    get => ToArray(_core.Bolded?.Annually);
    set {
      this.Bolding.Annually = ToList(value);
      this.Invalidate();
    }
  }

  /// <summary>Days painted bold every month (the day counts). Reading returns a copy; setting replaces
  /// the list and repaints.</summary>
  public DateTime[] MonthlyBoldedDates {
    get => ToArray(_core.Bolded?.Monthly);
    set {
      this.Bolding.Monthly = ToList(value);
      this.Invalidate();
    }
  }

  /// <summary>Adds a bolded day; it shows after <see cref="UpdateBoldedDates"/> or the next repaint, as
  /// in Windows Forms, so a batch of additions repaints once.</summary>
  public void AddBoldedDate(DateTime date) => (this.Bolding.Dates ??= []).Add(date);

  /// <summary>Adds a day bolded every year; see <see cref="AddBoldedDate"/>.</summary>
  public void AddAnnuallyBoldedDate(DateTime date) => (this.Bolding.Annually ??= []).Add(date);

  /// <summary>Adds a day bolded every month; see <see cref="AddBoldedDate"/>.</summary>
  public void AddMonthlyBoldedDate(DateTime date) => (this.Bolding.Monthly ??= []).Add(date);

  /// <summary>Removes the first bolded day on the same date; see <see cref="AddBoldedDate"/>.</summary>
  public void RemoveBoldedDate(DateTime date) => RemoveFirst(_core.Bolded?.Dates, date, static (a, b) => a.Date == b.Date);

  /// <summary>Removes the first yearly bolded day on the same month and day; see <see cref="AddBoldedDate"/>.</summary>
  public void RemoveAnnuallyBoldedDate(DateTime date) => RemoveFirst(_core.Bolded?.Annually, date, static (a, b) => a.Month == b.Month && a.Day == b.Day);

  /// <summary>Removes the first monthly bolded day on the same day; see <see cref="AddBoldedDate"/>.</summary>
  public void RemoveMonthlyBoldedDate(DateTime date) => RemoveFirst(_core.Bolded?.Monthly, date, static (a, b) => a.Day == b.Day);

  /// <summary>Removes every bolded day; see <see cref="AddBoldedDate"/>.</summary>
  public void RemoveAllBoldedDates() {
    if (_core.Bolded is { } lists)
      lists.Dates = null;
  }

  /// <summary>Removes every yearly bolded day; see <see cref="AddBoldedDate"/>.</summary>
  public void RemoveAllAnnuallyBoldedDates() {
    if (_core.Bolded is { } lists)
      lists.Annually = null;
  }

  /// <summary>Removes every monthly bolded day; see <see cref="AddBoldedDate"/>.</summary>
  public void RemoveAllMonthlyBoldedDates() {
    if (_core.Bolded is { } lists)
      lists.Monthly = null;
  }

  /// <summary>Repaints, so the bolded days added or removed since show.</summary>
  public void UpdateBoldedDates() => this.Invalidate();

  /// <summary>Whether <paramref name="date"/> paints bold through any of the three lists.</summary>
  public bool IsBoldedDate(DateTime date) => _core.IsBolded(date.Date);

  /// <summary>The bolded-date lists, created on first use.</summary>
  private CalendarBoldedDates Bolding => _core.Bolded ??= new();

  private static DateTime[] ToArray(List<DateTime>? dates) => dates is null ? [] : [.. dates];

  private static List<DateTime>? ToList(DateTime[]? dates) => dates is null or { Length: 0 } ? null : [.. dates];

  private static void RemoveFirst(List<DateTime>? dates, DateTime date, Func<DateTime, DateTime, bool> same) {
    if (dates is null)
      return;

    for (var i = 0; i < dates.Count; ++i)
      if (same(dates[i], date)) {
        dates.RemoveAt(i);
        return;
      }
  }

  /// <summary>The first selected day. Setting it keeps the end when still valid, collapsing or
  /// capping the range onto the new start otherwise.</summary>
  public DateTime SelectionStart {
    get => _core.SelectionStart;
    set {
      var start = value.Date;
      var end = _core.SelectionEnd;
      if (end < start)
        end = start;
      else if ((end - start).Days >= _core.MaxSelectionCount)
        end = start.AddDays(_core.MaxSelectionCount - 1);

      this.ApplyRange(start, end, true);
    }
  }

  /// <summary>The last selected day. Setting it keeps the start when still valid, collapsing or
  /// capping the range onto the new end otherwise.</summary>
  public DateTime SelectionEnd {
    get => _core.SelectionEnd;
    set {
      var end = value.Date;
      var start = _core.SelectionStart;
      if (start > end)
        start = end;
      else if ((end - start).Days >= _core.MaxSelectionCount)
        start = end.AddDays(-(_core.MaxSelectionCount - 1));

      this.ApplyRange(start, end, false);
    }
  }

  /// <summary>The largest number of days a selection may span. Shrinking it trims the current range.</summary>
  public int MaxSelectionCount {
    get => _core.MaxSelectionCount;
    set {
      _core.MaxSelectionCount = Math.Max(1, value);
      if ((_core.SelectionEnd - _core.SelectionStart).Days >= _core.MaxSelectionCount)
        this.ApplyRange(_core.SelectionStart, _core.SelectionStart.AddDays(_core.MaxSelectionCount - 1), true);
    }
  }

  /// <summary>The day of week shown in the leftmost column. Defaults to Monday.</summary>
  public DayOfWeek FirstDayOfWeek {
    get => _core.FirstDayOfWeek;
    set {
      if (_core.FirstDayOfWeek == value)
        return;

      _core.FirstDayOfWeek = value;
      this.Invalidate();
    }
  }

  /// <summary>The earliest selectable day; earlier cells paint disabled and reject clicks.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is later than <see cref="MaxDate"/>.</exception>
  public DateTime MinDate {
    get => _core.MinDate;
    set {
      if (value < CalendarCore.MinimumDate)
        value = CalendarCore.MinimumDate;

      ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _core.MaxDate);
      _core.MinDate = value;
      this.ApplyRange(_core.SelectionStart, _core.SelectionEnd, true);
    }
  }

  /// <summary>The latest selectable day; later cells paint disabled and reject clicks.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is earlier than <see cref="MinDate"/>.</exception>
  public DateTime MaxDate {
    get => _core.MaxDate;
    set {
      if (value > CalendarCore.MaximumDate)
        value = CalendarCore.MaximumDate;

      ArgumentOutOfRangeException.ThrowIfLessThan(value, _core.MinDate);
      _core.MaxDate = value;
      this.ApplyRange(_core.SelectionStart, _core.SelectionEnd, true);
    }
  }

  /// <summary>The day wearing the accent circle. Defaults to the current date; settable, like its
  /// WinForms namesake, so long-running views and tests stay deterministic.</summary>
  public DateTime TodayDate {
    get => _core.TodayDate;
    set {
      _core.TodayDate = value.Date;
      _core.TodayDateSet = true;
      this.Invalidate();
    }
  }

  /// <summary>Whether code set <see cref="TodayDate"/>; until then it is the date the calendar was made on.</summary>
  public bool TodayDateSet => _core.TodayDateSet;

  /// <summary>
  /// The size one month page takes at the automatic size: seven day columns (eight with
  /// <see cref="ShowWeekNumbers"/>), the title, the weekday captions and six weeks, and the today row while
  /// <see cref="ShowToday"/> is on, as Windows Forms' <c>SingleMonthSize</c>.
  /// </summary>
  public Size SingleMonthSize => new(_DayWidth * (_core.ShowWeekNumbers ? 8 : 7), _PageHeight + (_core.ShowToday ? _TodayHeight : 0));

  /// <summary>Sets <see cref="CalendarDimensions"/> to <paramref name="x"/> columns by <paramref name="y"/> rows of months.</summary>
  /// <param name="x">The columns.</param>
  /// <param name="y">The rows.</param>
  /// <exception cref="ArgumentOutOfRangeException">A dimension is less than 1.</exception>
  public void SetCalendarDimensions(int x, int y) => this.CalendarDimensions = new(x, y);

  /// <summary>
  /// The days the calendar shows: with <paramref name="visible"/> the first day of the first month page to the last day of
  /// the last one; otherwise also the days of the neighbouring months the first and last pages show in their grids.
  /// </summary>
  /// <param name="visible">Whether to leave out the neighbouring months' days.</param>
  public SelectionRange GetDisplayRange(bool visible) {
    var first = _core.DisplayMonth;
    var last = first.AddMonths(_core.MonthCount - 1);
    return visible
      ? new(first, last.AddMonths(1).AddDays(-1))
      : new(CalendarCore.FirstGridDate(first, _core.FirstDayOfWeek), CalendarCore.FirstGridDate(last, _core.FirstDayOfWeek).AddDays(41));
  }

  /// <summary>What lies at a point of the calendar, as Windows Forms' <c>MonthCalendar.HitTest</c>.</summary>
  /// <param name="point">The point, in client coordinates.</param>
  public HitTestInfo HitTest(Point point) => this.HitTest(point.X, point.Y);

  /// <inheritdoc cref="HitTest(Point)"/>
  /// <param name="x">The x-coordinate, in client coordinates.</param>
  /// <param name="y">The y-coordinate, in client coordinates.</param>
  public HitTestInfo HitTest(int x, int y) {
    var point = new Point(x, y);
    if (x < 0 || y < 0 || x >= this.Width || y >= this.Height)
      return new(point, HitArea.Nowhere, DateTime.MinValue);

    var hit = _core.HitTest(this.Theme, this.Size, x, y, out var day, out _);
    var first = _core.DisplayMonth;
    var area = hit switch {
      CalendarHit.PreviousMonth => HitArea.PrevMonthButton,
      CalendarHit.NextMonth => HitArea.NextMonthButton,
      CalendarHit.Title => HitArea.TitleBackground,
      CalendarHit.Today => HitArea.TodayLink,
      CalendarHit.DayOfWeek => HitArea.DayOfWeek,
      CalendarHit.WeekNumber => HitArea.WeekNumbers,
      CalendarHit.Day when day < first => HitArea.PrevMonthDate,
      CalendarHit.Day when day >= first.AddMonths(_core.MonthCount) => HitArea.NextMonthDate,
      CalendarHit.Day => HitArea.Date,
      _ => HitArea.CalendarBackground,
    };
    var time = area switch {
      HitArea.Date or HitArea.PrevMonthDate or HitArea.NextMonthDate or HitArea.WeekNumbers => day,
      HitArea.TodayLink => _core.TodayDate,
      _ => DateTime.MinValue,
    };
    return new(point, area, time);
  }

  /// <summary>What a point of a <see cref="MonthCalendar"/> lies on, as Windows Forms' <c>MonthCalendar.HitArea</c>.</summary>
  public enum HitArea {
    /// <summary>Outside the calendar.</summary>
    Nowhere,

    /// <summary>The title of a month page, around its caption.</summary>
    TitleBackground,

    /// <summary>The month name in a title; NativeForms' title is one drill-out button and reports <see cref="TitleBackground"/>.</summary>
    TitleMonth,

    /// <summary>The year in a title; NativeForms' title is one drill-out button and reports <see cref="TitleBackground"/>.</summary>
    TitleYear,

    /// <summary>The arrow that pages forward.</summary>
    NextMonthButton,

    /// <summary>The arrow that pages back.</summary>
    PrevMonthButton,

    /// <summary>The calendar, but no part of it: between the cells, or a drilled-out page.</summary>
    CalendarBackground,

    /// <summary>A day of a shown month.</summary>
    Date,

    /// <summary>A day of the month after the last page, shown in its grid.</summary>
    NextMonthDate,

    /// <summary>A day of the month before the first page, shown in its grid.</summary>
    PrevMonthDate,

    /// <summary>The weekday captions.</summary>
    DayOfWeek,

    /// <summary>The week-number column.</summary>
    WeekNumbers,

    /// <summary>The today row.</summary>
    TodayLink,
  }

  /// <summary>What <see cref="HitTest(int, int)"/> found, as Windows Forms' <c>MonthCalendar.HitTestInfo</c>.</summary>
  public sealed class HitTestInfo {
    internal HitTestInfo(Point point, HitArea hitArea, DateTime time) {
      this.Point = point;
      this.HitArea = hitArea;
      this.Time = time;
    }

    /// <summary>The point that was tested.</summary>
    public Point Point { get; }

    /// <summary>What the point lies on.</summary>
    public HitArea HitArea { get; }

    /// <summary>
    /// The day at the point: the date of a day cell, the first day of a week-number row, today for the today row;
    /// <see cref="DateTime.MinValue"/> elsewhere.
    /// </summary>
    public DateTime Time { get; }
  }

  /// <summary>Raised whenever the selected range changes, by gesture or assignment.</summary>
  public event EventHandler<DateRangeEventArgs>? DateChanged;

  /// <summary>Raised when the user commits a selection: the click gesture ends or Enter/Space lands.</summary>
  public event EventHandler<DateRangeEventArgs>? DateSelected;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>Enter picks the highlighted date, so it stays out of the form's AcceptButton routing.</summary>
  protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter;

  /// <summary>Selects the given range in one call, swapping reversed ends and capping the span at
  /// <see cref="MaxSelectionCount"/> days.</summary>
  public void SetSelectionRange(DateTime start, DateTime end) {
    start = start.Date;
    end = end.Date;
    if (end < start)
      (start, end) = (end, start);

    if ((end - start).Days >= _core.MaxSelectionCount)
      end = start.AddDays(_core.MaxSelectionCount - 1);

    this.ApplyRange(start, end, true);
  }

  /// <summary>The selected range as one value. Reading returns a snapshot; setting selects it like
  /// <see cref="SetSelectionRange"/>.</summary>
  public SelectionRange SelectionRange {
    get => new(_core.SelectionStart, _core.SelectionEnd);
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.SetSelectionRange(value.Start, value.End);
    }
  }

  /// <summary>Raises <see cref="DateChanged"/>.</summary>
  protected virtual void OnDateChanged(DateRangeEventArgs e) => this.DateChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="DateSelected"/>.</summary>
  protected virtual void OnDateSelected(DateRangeEventArgs e) => this.DateSelected?.Invoke(this, e);

  /// <inheritdoc/>
  /// <summary>An optional per-day background colour — shade holidays, deadlines and the like.
  /// In-month days only; the selection still paints over it.</summary>
  public Func<DateTime, Color?>? DayBackgroundProvider {
    get => _core.DayBackgroundProvider;
    set {
      _core.DayBackgroundProvider = value;
      this.Invalidate();
    }
  }

  /// <summary>An optional predicate that blocks individual days from being picked (weekends, booked
  /// days, …) on top of <see cref="MinDate"/>/<see cref="MaxDate"/>; a rejected day paints disabled.</summary>
  public Func<DateTime, bool>? DateSelectable {
    get => _core.DateSelectable;
    set {
      _core.DateSelectable = value;
      this.Invalidate();
    }
  }

  /// <summary>An optional per-day tooltip text, shown on hover.</summary>
  public Func<DateTime, string?>? DayTooltipProvider {
    get => _core.DayTooltipProvider;
    set => _core.DayTooltipProvider = value;
  }

  /// <summary>The tooltip text for the day currently under the pointer, for tests.</summary>
  internal string? HoveredDayTooltipText { get; private set; }

  /// <summary>An unset <see cref="Control.BackColor"/> resolves to the theme's field background, the
  /// calendar body's default.</summary>
  private protected override Color FallbackBackColor => this.Theme.FieldBackground;

  /// <inheritdoc/>
  /// <remarks><see cref="Control.BackColor"/> fills the body and <see cref="Control.ForeColor"/> draws the
  /// days; <see cref="TitleBackColor"/>, <see cref="TitleForeColor"/> and <see cref="TrailingForeColor"/>
  /// take precedence where set.</remarks>
  protected override void OnPaint(PaintEventArgs e) => _core.Paint(e.Graphics, this.Theme, this.Size, _focused, this.ForeColor, this.BackColor);

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    _core.HandleMouseDown(this.Theme, this.Size, e);
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    _core.HandleMouseMove(this.Theme, this.Size, e);
    this.UpdateDayTooltip(e.X, e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    _hoverDay = null;
    this.HoveredDayTooltipText = null;
    _dayTip?.Hide();
  }

  /// <summary>Refreshes the per-day tooltip as the pointer moves onto a new day.</summary>
  private void UpdateDayTooltip(int x, int y) {
    if (_core.DayTooltipProvider is not { } provider)
      return;

    var day = _core.DayAt(this.Theme, this.Size, x, y);
    if (day == _hoverDay)
      return;

    _hoverDay = day;
    this.HoveredDayTooltipText = day is { } d ? provider(d) : null;

    var tip = _dayTip ??= new ToolTip();
    tip.Hide(); // re-arm so the new day's text shows after the delay
    tip.SetToolTip(this, this.HoveredDayTooltipText ?? string.Empty);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) => _core.HandleMouseUp(e);

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) => _core.HandleMouseWheel(e.Delta);

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) => _core.HandleKeyDown(e);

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
    this.Invalidate();
  }

  /// <summary>Applies a normalized range: anchor and focus follow it, the displayed month follows
  /// the focused end, and the engine raises <see cref="DateChanged"/> if anything moved.</summary>
  private void ApplyRange(DateTime start, DateTime end, bool focusStart) {
    start = _core.ClampDay(start);
    end = _core.ClampDay(end);
    _core.AnchorDate = start;
    _core.FocusDate = focusStart ? start : end;
    _core.ShowMonthOf(_core.FocusDate);
    _core.SetSelection(start, end);
  }

  private void RaiseDateChanged() => this.OnDateChanged(new(_core.SelectionStart, _core.SelectionEnd));

  private void RaiseDateSelected() => this.OnDateSelected(new(_core.SelectionStart, _core.SelectionEnd));
}
