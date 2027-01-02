using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The zero-per-frame-allocation guarantee for owner-drawn painting: once realized and warmed up, a
/// repaint driven through the peer's reused <see cref="PaintEventArgs"/> must allocate no managed
/// memory at all. Painted onto <see cref="NullGraphics"/> so the only bytes the measurement could
/// see are the control's own — a regression here means a paint path started newing per frame.
/// Every owner-drawn control is swept with a representative instance (filled lists, expanded trees,
/// populated strips, active containers) so no paint path escapes the guarantee.
/// </summary>
[TestFixture]
internal sealed class PaintAllocationTests {
  private const int _Frames = 100;

  private sealed record Person(string Name, int Age);

  /// <summary>Realizes the control, warms the paint paths up, then measures a steady-state run
  /// over every canvas the control tree realized (containers own several).</summary>
  private static long MeasureSteadyStatePaint(OwnerDrawnControl control) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(control);
    Application.Run(form, backend);
    var canvases = backend.Created.OfType<HeadlessCanvasPeer>().ToArray();
    var graphics = new NullGraphics();

    // The two warm-up frames JIT the paint paths and let each peer build its reusable event args.
    return AllocationMeter.Measure(() => {
      foreach (var canvas in canvases)
        canvas.RaisePaint(graphics);
    }, _Frames);
  }

  // ---- Docking ----

  [Test]
  public void DockPanel_populated_layout_steady_state_repaint_allocates_nothing() {
    // Several docked panes, a document tab well and two splitters: the whole chrome paint path
    // must recompute geometry from value types and never allocate while no drag is in flight.
    var dock = new DockPanel { Bounds = new(0, 0, 640, 480) };
    dock.AddDocument(new DockContent("Doc1") { Name = "d1" });
    dock.AddDocument(new DockContent("Doc2") { Name = "d2" });
    dock.Add(new DockContent("Solution") { Name = "sol" }, DockState.Docked, DockEdge.Left);
    dock.Add(new DockContent("Properties") { Name = "props" }, DockState.Docked, DockEdge.Right);
    dock.Add(new DockContent("Output") { Name = "out" }, DockState.Docked, DockEdge.Bottom);

    Assert.That(MeasureSteadyStatePaint(dock), Is.Zero);
  }

  // ---- Property grid ----

  [Test]
  public void PropertyGrid_with_toolbar_commands_help_and_colours_steady_state_repaint_allocates_nothing() {
    // #466: the toolbar glyphs, the command links with their separators and the custom colours are
    // all drawn from value types and constants; the rows return constant text.
    var grid = new PropertyGrid {
      Bounds = new(0, 0, 320, 400),
      ToolbarVisible = true,
      PropertySort = PropertySort.CategorizedAlphabetical,
      ViewBackColor = System.Drawing.Color.Ivory,
      LineColor = System.Drawing.Color.Khaki,
      CategorySplitterColor = System.Drawing.Color.Orange,
      HelpBackColor = System.Drawing.Color.Linen,
      CommandsLinkColor = System.Drawing.Color.Navy,
    };
    grid.AddRow(new PropertyGridRow("Name", () => "Widget", _ => { }) { Category = "General", Description = "The display name of the widget." });
    grid.AddRow(new PropertyGridRow("Width", () => "120", _ => { }) { Category = "Layout", Editor = PropertyGridEditor.Number });
    grid.AddRow(new PropertyGridRow("Id", () => "7") { Category = "Layout" });
    grid.AddRow(new PropertyGridRow("Server", () => "db1") { Category = "Layout", CreateGridItems = static () => [new PropertyGridRow("Port", static () => "80")] });
    grid.Rows[^1].Expanded = true;
    grid.Commands.Add(new PropertyGridCommand("Reset", () => { }));
    grid.Commands.Add(new PropertyGridCommand("Edit", () => { }) { Enabled = false });
    grid.SelectedRow = grid.Rows[0];

    Assert.That(MeasureSteadyStatePaint(grid), Is.Zero);
  }

  // ---- Background images ----

  [Test]
  public void Panel_with_a_tiled_background_image_steady_state_repaint_allocates_nothing() {
    // A small tile over a large panel is hundreds of draws a frame: a loop of value-type rectangles,
    // never a brush or a list of tiles.
    var panel = new Panel { Bounds = new(0, 0, 640, 480), BackgroundImage = new HeadlessImage(16, 16) };

    Assert.That(MeasureSteadyStatePaint(panel), Is.Zero);
  }

  // ---- Labels ----

  [Test]
  public void Label_with_an_ellipsis_and_a_list_image_repaints_without_allocating() {
    using var images = new ImageList(16);
    images.Add(new int[16 * 16]);
    var label = new Label { Text = "A caption far too long for the label", Bounds = new(0, 0, 90, 24), AutoEllipsis = true, ImageList = images, ImageIndex = 0 };

    Assert.That(MeasureSteadyStatePaint(label), Is.Zero);
  }

  [Test]
  public void Wrapped_label_cut_by_its_ellipsis_repaints_without_allocating() {
    var label = new Label { Text = "one two three four five six seven eight nine ten", Bounds = new(0, 0, 70, 32), AutoEllipsis = true, UseNativeWidget = false };

    Assert.That(MeasureSteadyStatePaint(label), Is.Zero);
  }

  // ---- Rulers ----

  [Test]
  public void Ruler_steady_state_repaint_allocates_nothing() {
    // Labels, minor ticks, a highlight, markers and the pointer hairline: the labels are formatted
    // once into the ruler's cache and the vertical ruler's single digits come from a static table.
    var ruler = new Ruler { Bounds = new(0, 0, 600, 22), Zoom = 1.7, Origin = -35, Units = RulerUnit.Millimeter, Position = 40, HighlightStart = 10, HighlightLength = 30 };
    ruler.Markers.Add(25);

    Assert.That(MeasureSteadyStatePaint(ruler), Is.Zero);
  }

  [Test]
  public void Vertical_Ruler_steady_state_repaint_allocates_nothing() {
    var ruler = new Ruler { Orientation = Orientation.Vertical, Bounds = new(0, 0, 22, 400), Zoom = 0.4 };

    Assert.That(MeasureSteadyStatePaint(ruler), Is.Zero);
  }

  // ---- Toggles, indicators, labels ----

  [Test]
  public void CheckBox_steady_state_repaint_allocates_nothing() {
    var check = new CheckBox { Text = "Remember me", Bounds = new(0, 0, 160, 20), Checked = true };

    Assert.That(MeasureSteadyStatePaint(check), Is.Zero);
  }

  [Test]
  public void RadioButton_steady_state_repaint_allocates_nothing() {
    var radio = new RadioButton { Text = "Option A", Bounds = new(0, 0, 160, 20), Checked = true };

    Assert.That(MeasureSteadyStatePaint(radio), Is.Zero);
  }

  [Test]
  public void ToggleSwitch_steady_state_repaint_allocates_nothing() {
    var toggle = new ToggleSwitch { Text = "Run", Bounds = new(0, 0, 120, 24), Checked = true };

    Assert.That(MeasureSteadyStatePaint(toggle), Is.Zero);
  }

  [Test]
  public void ProgressBar_steady_state_repaint_allocates_nothing() {
    var bar = new ProgressBar { Bounds = new(0, 0, 160, 20), Value = 40 };

    Assert.That(MeasureSteadyStatePaint(bar), Is.Zero);
  }

  [Test]
  public void LinkLabel_steady_state_repaint_allocates_nothing() {
    var link = new LinkLabel { Text = "Read more", Bounds = new(0, 0, 120, 24) };

    Assert.That(MeasureSteadyStatePaint(link), Is.Zero);
  }

  [Test]
  public void LinkLabel_with_several_links_a_mnemonic_and_an_ellipsis_repaints_without_allocating() {
    var link = new LinkLabel { Text = "&Go home or away and somewhere else", Bounds = new(0, 0, 150, 20), AutoEllipsis = true, LinkBehavior = LinkBehavior.HoverUnderline };
    link.Links.Add(4, 4);
    link.Links.Add(12, 4).Visited = true;

    Assert.That(MeasureSteadyStatePaint(link), Is.Zero);
  }

  [Test]
  public void IconLabel_steady_state_repaint_allocates_nothing() {
    var label = new IconLabel {
      Text = "Documents",
      Image = new HeadlessImage(16, 16),
      Bounds = new(0, 0, 200, 24),
    };

    Assert.That(MeasureSteadyStatePaint(label), Is.Zero);
  }

  [Test]
  public void ProgressTile_steady_state_repaint_allocates_nothing() {
    // Both captions are stored strings, so a repaint may not format, concatenate or box anything
    // — the reason SecondaryText is a plain string rather than a value plus a formatter.
    var tile = new ProgressTile {
      Text = "Windows (C:)",
      SecondaryText = "45.2 GB free of 128 GB",
      Image = new HeadlessImage(24, 24),
      Bounds = new(0, 0, 220, 64),
      Maximum = 128,
      Value = 118,
      WarningThreshold = 115,
    };

    Assert.That(MeasureSteadyStatePaint(tile), Is.Zero);
  }

  [Test]
  public void FilePicker_steady_state_repaint_allocates_nothing() {
    // The existence check must sit on the commit path, not the paint path: a repaint that stat'ed
    // the filesystem would both allocate and block.
    var picker = new FilePicker { Bounds = new(0, 0, 240, 26), SelectedPath = "/tmp/missing.txt" };

    Assert.That(MeasureSteadyStatePaint(picker), Is.Zero);
  }

  [Test]
  public void FolderPicker_steady_state_repaint_allocates_nothing() {
    var picker = new FolderPicker { Bounds = new(0, 0, 240, 26), SelectedPath = "/tmp" };

    Assert.That(MeasureSteadyStatePaint(picker), Is.Zero);
  }

  [Test]
  public void PictureBox_steady_state_repaint_allocates_nothing() {
    var picture = new PictureBox { Bounds = new(0, 0, 100, 100), Image = new HeadlessImage(16, 16) };

    Assert.That(MeasureSteadyStatePaint(picture), Is.Zero);
  }

  [Test]
  public void PictureBox_showing_its_error_image_repaints_without_allocating() {
    var picture = new PictureBox { Bounds = new(0, 0, 100, 100), ErrorImage = new HeadlessImage(16, 16) };
    Assert.Throws<FileNotFoundException>(() => picture.Load(Path.Combine(TestContext.CurrentContext.WorkDirectory, "no-such-picture.png")));

    Assert.That(MeasureSteadyStatePaint(picture), Is.Zero);
  }

  // ---- Buttons and drop-downs ----

  [Test]
  public void DropDownButton_steady_state_repaint_allocates_nothing() {
    var button = new DropDownButton { Text = "Open", Bounds = new(0, 0, 120, 26) };

    Assert.That(MeasureSteadyStatePaint(button), Is.Zero);
  }

  [Test]
  public void SplitButton_steady_state_repaint_allocates_nothing() {
    var button = new SplitButton { Text = "Save", Bounds = new(0, 0, 120, 26) };

    Assert.That(MeasureSteadyStatePaint(button), Is.Zero);
  }

  [Test]
  public void GridPicker_steady_state_repaint_allocates_nothing() {
    // Hover a cell first so the dynamic "C × R Table" caption is live: a regression that formatted
    // it per frame rather than caching it on the hover change would show up here.
    var picker = new GridPicker { Bounds = new(0, 0, 200, 200), MaxColumns = 8, MaxRows = 6 };
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 320, 320) };
    form.Controls.Add(picker);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.RaiseMouseMove(6 + (2 * 18) + 9, 6 + 18 + 9); // hover a 3×2 block

    var graphics = new NullGraphics();
    for (var pass = 0; pass < 2; ++pass)
      canvas.RaisePaint(graphics);

    var allocated = AllocationMeter.Measure(() => canvas.RaisePaint(graphics), _Frames, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }

  [Test]
  public void Flyout_ribbon_steady_state_repaint_allocates_nothing() {
    // The minimized tab-click flyout paints the group area onto a popup surface. Open it, then
    // sweep the popup like a hover-repaint storm would — the flyout paint must allocate nothing.
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    var clipboard = new RibbonGroup("Clipboard");
    clipboard.Items.AddRange(
        new RibbonButton("Paste"),
        new RibbonButton("Cut", RibbonItemSize.Small),
        new RibbonButton("Copy", RibbonItemSize.Small));
    home.Groups.Add(clipboard);
    ribbon.Tabs.AddRange(home, new RibbonTab("Insert"));

    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);
    ribbon.Minimized = true;
    backend.Created.OfType<HeadlessCanvasPeer>().First().RaiseMouseDown(20, 12); // open the flyout

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    var graphics = new NullGraphics();
    for (var pass = 0; pass < 2; ++pass)
      popup.RaisePaint(graphics);

    var allocated = AllocationMeter.Measure(() => popup.RaisePaint(graphics), _Frames, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }

  [Test]
  public void ComboBox_steady_state_repaint_allocates_nothing() {
    var combo = new ComboBox { Bounds = new(0, 0, 140, 24) };
    combo.Items.AddRange(["Alpha", "Beta", "Gamma"]);
    combo.SelectedIndex = 1;

    Assert.That(MeasureSteadyStatePaint(combo), Is.Zero);
  }

  [Test]
  public void SearchBox_steady_state_repaint_allocates_nothing() {
    var search = new SearchBox { Bounds = new(0, 0, 180, 24), Text = "query" };

    Assert.That(MeasureSteadyStatePaint(search), Is.Zero);
  }

  // ---- Spinners and pickers ----

  [Test]
  public void NumericUpDown_steady_state_repaint_allocates_nothing() {
    var upDown = new NumericUpDown { Bounds = new(0, 0, 120, 24), Maximum = 1000, Value = 42, DecimalPlaces = 2 };

    Assert.That(MeasureSteadyStatePaint(upDown), Is.Zero);
  }

  [Test]
  public void NumericUpDown_with_the_Windows_Forms_options_repaints_without_allocating() {
    var upDown = new NumericUpDown {
      Bounds = new(0, 0, 120, 24), Maximum = 1000, Value = 255, Hexadecimal = true,
      UpDownAlign = LeftRightAlignment.Left, BorderStyle = BorderStyle.None, ReadOnly = true,
    };

    Assert.That(MeasureSteadyStatePaint(upDown), Is.Zero);
  }

  [Test]
  public void DomainUpDown_steady_state_repaint_allocates_nothing() {
    var upDown = new DomainUpDown { Bounds = new(0, 0, 120, 24) };
    upDown.Items.AddRange(["Red", "Green", "Blue"]);
    upDown.SelectedIndex = 1;

    Assert.That(MeasureSteadyStatePaint(upDown), Is.Zero);
  }

  [Test]
  public void DateTimePicker_steady_state_repaint_allocates_nothing() {
    var picker = new DateTimePicker { Bounds = new(0, 0, 200, 24), Value = new(2026, 7, 19, 14, 30, 5) };

    Assert.That(MeasureSteadyStatePaint(picker), Is.Zero);
  }

  [Test]
  public void A_spinner_DateTimePicker_repaints_allocation_free() {
    var picker = new DateTimePicker { Bounds = new(0, 0, 200, 24), Value = new(2026, 7, 19, 14, 30, 5), ShowUpDown = true };

    Assert.That(MeasureSteadyStatePaint(picker), Is.Zero);
  }

  [Test]
  public void MonthCalendar_steady_state_repaint_allocates_nothing() {
    var calendar = new MonthCalendar { Bounds = new(0, 0, 210, 180), TodayDate = new(2026, 7, 19) };

    Assert.That(MeasureSteadyStatePaint(calendar), Is.Zero);
  }

  [Test]
  public void A_multi_month_MonthCalendar_with_week_numbers_and_bolded_dates_repaints_allocation_free() {
    var calendar = new MonthCalendar {
      Bounds = new(0, 0, 640, 400),
      TodayDate = new(2026, 7, 19),
      CalendarDimensions = new(3, 2),
      ShowWeekNumbers = true,
      BoldedDates = [new(2026, 7, 4), new(2026, 9, 1)],
      AnnuallyBoldedDates = [new(2000, 12, 24)],
      MonthlyBoldedDates = [new(2000, 1, 15)],
      TitleBackColor = System.Drawing.Color.Navy,
    };

    Assert.That(MeasureSteadyStatePaint(calendar), Is.Zero);
  }

  [Test]
  public void A_MonthCalendar_with_its_own_ForeColor_and_BackColor_repaints_allocation_free() {
    var calendar = new MonthCalendar {
      Bounds = new(0, 0, 210, 180),
      TodayDate = new(2026, 7, 19),
      ForeColor = System.Drawing.Color.Blue,
      BackColor = System.Drawing.Color.LightYellow,
    };

    Assert.That(MeasureSteadyStatePaint(calendar), Is.Zero);
  }

  [Test]
  public void TimePicker_steady_state_repaint_allocates_nothing() {
    var picker = new TimePicker { Bounds = new(0, 0, 160, 24), Value = new(14, 30, 5), Use24HourClock = false };

    Assert.That(MeasureSteadyStatePaint(picker), Is.Zero);
  }

  [Test]
  public void ClockFace_steady_state_repaint_allocates_nothing_at_every_stage() {
    // The ring numbers and the readout come from shared static string tables and the hand endpoint
    // is cached, so painting the dial — the two-ring 24-hour hour page, the 12-hour ring, and the
    // minute and seconds pages — must allocate nothing once warmed up, at every stage.
    (bool Use24Hour, ClockFaceStage Stage)[] cases =
    [
        (true, ClockFaceStage.Hour),
            (false, ClockFaceStage.Hour),
            (true, ClockFaceStage.Minute),
            (true, ClockFaceStage.Second),
        ];

    foreach (var (use24Hour, stage) in cases) {
      var clock = new ClockFace {
        Bounds = new(0, 0, 192, 236),
        Use24HourClock = use24Hour,
        ShowSeconds = true,
        Value = new(9, 30, 15),
        Stage = stage,
      };

      Assert.That(MeasureSteadyStatePaint(clock), Is.Zero, $"24h={use24Hour} stage={stage}");
    }
  }

  private static Appointment[] BusyWeek() {
    var list = new List<Appointment>();
    var monday = new DateTime(2026, 7, 13);
    for (var d = 0; d < 7; ++d) {
      var day = monday.AddDays(d);
      // Several timed appointments per day, some overlapping so the column packing runs, plus an
      // all-day banner — dozens of appointments across the shown week.
      list.Add(new Appointment("Standup", day.AddHours(9), day.AddHours(9).AddMinutes(30)));
      list.Add(new Appointment("Design", day.AddHours(9).AddMinutes(15), day.AddHours(10)));
      list.Add(new Appointment("Review", day.AddHours(11), day.AddHours(12)));
      list.Add(new Appointment("Lunch", day.AddHours(12), day.AddHours(13)));
      list.Add(new Appointment("Sync", day.AddHours(14), day.AddHours(15)));
      list.Add(new Appointment("Focus", day.AddHours(15).AddMinutes(30), day.AddHours(17)));
      if (d % 2 == 0)
        list.Add(new Appointment("Conference", day, day, allDay: true));
    }

    return [.. list];
  }

  [Test]
  public void CalendarView_week_steady_state_repaint_allocates_nothing() {
    // A populated week with overlapping timed appointments and all-day banners: the column packing
    // and the day layout must be cached, so a steady repaint (the "now" line ticking, a hover)
    // allocates nothing.
    var calendar = new CalendarView {
      Bounds = new(0, 0, 700, 460),
      SelectedDate = new(2026, 7, 15),
      Now = new(2026, 7, 15, 10, 30, 0),
    };
    calendar.SetAppointments(BusyWeek());

    Assert.That(MeasureSteadyStatePaint(calendar), Is.Zero);
  }

  [Test]
  public void CalendarView_month_steady_state_repaint_allocates_nothing() {
    var calendar = new CalendarView {
      Bounds = new(0, 0, 700, 520),
      ViewMode = CalendarViewMode.Month,
      SelectedDate = new(2026, 7, 15),
      Now = new(2026, 7, 15, 10, 30, 0),
    };
    calendar.SetAppointments(BusyWeek());

    Assert.That(MeasureSteadyStatePaint(calendar), Is.Zero);
  }

  [Test]
  public void CalendarView_with_an_active_move_preview_steady_state_repaint_allocates_nothing() {
    // A live reschedule drag left mid-flight: every repaint renders the translucent move ghost from
    // the reused value-type preview fields, so even an active drag paints allocation-free.
    var calendar = new CalendarView {
      Bounds = new(0, 0, 700, 700),
      SelectedDate = new(2026, 7, 15),
      Now = new(2026, 7, 15, 10, 30, 0),
    };
    calendar.SetAppointments(BusyWeek());

    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 760, 760) };
    form.Controls.Add(calendar);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    Assert.That(calendar.TryGetAppointmentBounds(0, out var bounds), Is.True);
    var cx = bounds.X + (bounds.Width / 2);
    var cy = bounds.Y + (bounds.Height / 2);
    canvas.RaiseMouseDown(cx, cy);
    canvas.RaiseMouseMove(cx, cy + 44); // past the threshold — the preview is now live, held open

    var graphics = new NullGraphics();
    for (var pass = 0; pass < 2; ++pass)
      canvas.RaisePaint(graphics);

    var allocated = AllocationMeter.Measure(() => canvas.RaisePaint(graphics), _Frames, warmups: 0);

    Assert.That(allocated, Is.Zero, "the active drag preview paints allocation-free");
  }

  [Test]
  public void A_drilled_out_MonthCalendar_steady_state_repaint_allocates_nothing() {
    // The decade page is the worst case: its twelve captions are built strings rather than the
    // static month names, so a regression that rebuilt them per frame would show up here.
    var calendar = new MonthCalendar { Bounds = new(0, 0, 210, 180), TodayDate = new(2026, 7, 19) };
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(calendar);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    canvas.RaiseMouseDown(100, 10); // the title: drill out to the year page
    canvas.RaiseMouseUp(100, 10);
    canvas.RaiseMouseDown(100, 10); // and again: the decade page
    canvas.RaiseMouseUp(100, 10);

    var graphics = new NullGraphics();
    for (var pass = 0; pass < 2; ++pass)
      canvas.RaisePaint(graphics);

    var allocated = AllocationMeter.Measure(() => canvas.RaisePaint(graphics), _Frames, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }

  // ---- Range controls ----

  [Test]
  public void TrackBar_steady_state_repaint_allocates_nothing() {
    var track = new TrackBar { Bounds = new(0, 0, 200, 32), Maximum = 100, Value = 30 };

    Assert.That(MeasureSteadyStatePaint(track), Is.Zero);
  }

  [Test]
  public void HScrollBar_steady_state_repaint_allocates_nothing() {
    var bar = new HScrollBar { Bounds = new(0, 0, 200, 16), Maximum = 100, Value = 30 };

    Assert.That(MeasureSteadyStatePaint(bar), Is.Zero);
  }

  [Test]
  public void VScrollBar_steady_state_repaint_allocates_nothing() {
    var bar = new VScrollBar { Bounds = new(0, 0, 16, 200), Maximum = 100, Value = 30 };

    Assert.That(MeasureSteadyStatePaint(bar), Is.Zero);
  }

  // ---- Item lists ----

  [Test]
  public void TokenBox_with_five_tokens_repaints_allocation_free() {
    // #514: the chip rectangles are walked from value types, not collected into a list per paint.
    var tokens = new TokenBox { Bounds = new(0, 0, 320, 80) };
    foreach (var token in (string[])["alpha", "beta", "gamma", "delta", "epsilon"])
      tokens.AddToken(token);

    Assert.That(MeasureSteadyStatePaint(tokens), Is.Zero);
  }

  [Test]
  public void ListBox_steady_state_repaint_allocates_nothing() {
    var list = new ListBox { Bounds = new(0, 0, 160, 110) };
    list.Items.AddRange(["One", "Two", "Three", "Four", "Five"]);
    list.SelectedIndex = 1;

    Assert.That(MeasureSteadyStatePaint(list), Is.Zero);
  }

  /// <summary>A handler that paints like a typical owner-drawn row and allocates nothing itself.</summary>
  private static void DrawPlainRow(ListBox list, DrawItemEventArgs e) {
    e.DrawBackground();
    e.Graphics.DrawText((string)list.Items[e.Index]!, e.Font, e.ForeColor, e.Bounds);
    e.DrawFocusRectangle();
  }

  [Test]
  public void Owner_drawn_ListBox_steady_state_repaint_allocates_nothing() {
    // The args are one reused instance and the clip push is a value; tabbed text is split once and
    // remembered, and measured heights are kept, so nothing is made per frame in any mode.
    var fixedRows = new ListBox { Bounds = new(0, 0, 160, 110), DrawMode = DrawMode.OwnerDrawFixed };
    fixedRows.Items.AddRange(["One", "Two", "Three", "Four", "Five", "Six", "Seven"]);
    fixedRows.DrawItem += (_, e) => DrawPlainRow(fixedRows, e);
    fixedRows.SelectedIndex = 1;

    var variableRows = new ListBox { Bounds = new(0, 0, 160, 110), DrawMode = DrawMode.OwnerDrawVariable };
    variableRows.Items.AddRange(["One", "Two", "Three", "Four", "Five", "Six", "Seven"]);
    variableRows.MeasureItem += static (_, e) => e.ItemHeight = 14 + (e.Index * 3);
    variableRows.DrawItem += (_, e) => DrawPlainRow(variableRows, e);

    Assert.Multiple(() => {
      Assert.That(MeasureSteadyStatePaint(fixedRows), Is.Zero);
      Assert.That(MeasureSteadyStatePaint(variableRows), Is.Zero);
    });
  }

  [Test]
  public void Scrolled_multi_column_and_wide_ListBox_steady_state_repaint_allocates_nothing() {
    var columns = new ListBox { Bounds = new(0, 0, 160, 110), MultiColumn = true, ColumnWidth = 60 };
    for (var i = 0; i < 40; ++i)
      columns.Items.Add("Item " + i);

    var wide = new ListBox { Bounds = new(0, 0, 160, 110), HorizontalScrollbar = true, ScrollAlwaysVisible = true };
    wide.Items.AddRange(["A long row that is wider than the list", "Tabbed\trow\there", "Short"]);

    Assert.Multiple(() => {
      Assert.That(MeasureSteadyStatePaint(columns), Is.Zero);
      Assert.That(MeasureSteadyStatePaint(wide), Is.Zero);
    });
  }

  [Test]
  public void Owner_drawn_ComboBox_steady_state_repaint_allocates_nothing() {
    var combo = new ComboBox { Bounds = new(0, 0, 140, 24), DrawMode = DrawMode.OwnerDrawFixed, FlatStyle = FlatStyle.Flat };
    combo.Items.AddRange(["Alpha", "Beta", "Gamma"]);
    combo.DrawItem += (_, e) => {
      e.DrawBackground();
      if (e.Index >= 0)
        e.Graphics.DrawText((string)combo.Items[e.Index]!, e.Font, e.ForeColor, e.Bounds);
    };
    combo.SelectedIndex = 1;

    Assert.That(MeasureSteadyStatePaint(combo), Is.Zero);
  }

  [Test]
  public void CheckedListBox_steady_state_repaint_allocates_nothing() {
    var list = new CheckedListBox { Bounds = new(0, 0, 160, 110) };
    list.Items.AddRange(["One", "Two", "Three"]);
    list.SetItemChecked(1, true);

    Assert.That(MeasureSteadyStatePaint(list), Is.Zero);
  }

  [Test]
  public void ListView_steady_state_repaint_allocates_nothing() {
    var list = new ListView { Bounds = new(0, 0, 320, 160) };
    list.Columns.AddRange([new ColumnHeader("Name", 140), new ColumnHeader("Size", 80)]);
    list.Items.AddRange(
    [
        new ListViewItem("File1", "1 KB"),
            new ListViewItem("File2", "2 KB"),
            new ListViewItem("File3", "3 KB"),
        ]);
    list.SelectedIndex = 0;

    Assert.That(MeasureSteadyStatePaint(list), Is.Zero);
  }

  [Test]
  public void ListView_repaint_of_labels_too_long_for_their_cells_allocates_nothing() {
    // Shortening a label to fit builds a string, and building one per frame is exactly what this
    // fixture exists to catch — so every name here is far too long for its cell, in both the
    // views that centre a label under an icon and the one that lays it out in columns.
    var list = new ListView { Bounds = new(0, 0, 320, 200), View = ListViewView.LargeIcon };
    list.Items.AddRange(
    [
        new ListViewItem("a very long plain ascii filename indeed.txt"),
            new ListViewItem("🎉 an emoji name that does not come close to fitting.txt"),
            new ListViewItem("日本語のとても長いファイル名です.txt"),
        ]);
    list.SelectedIndex = 0;

    Assert.That(MeasureSteadyStatePaint(list), Is.Zero);
  }

  [Test]
  public void ListView_virtual_scrolled_and_repainted_allocates_nothing([Values] bool hintsCache) {
    // #526: one set of arguments asks for every row, another names the range to load.
    var list = new ListView { Bounds = new(0, 0, 320, 160), VirtualMode = true, VirtualListSize = 1_000_000 };
    list.Columns.AddRange([new ColumnHeader("Name", 140), new ColumnHeader("Size", 80)]);
    ListViewItem[] rows = [new("File1", "1 KB"), new("File2", "2 KB"), new("File3", "3 KB")];
    list.RetrieveVirtualItem += (_, e) => e.Item = rows[e.ItemIndex % rows.Length];
    var hints = 0;
    if (hintsCache)
      list.CacheVirtualItems += (_, _) => ++hints;

    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(list);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    var graphics = new NullGraphics();
    var row = 0;
    Assert.That(AllocationMeter.Measure(() => {
      row = (row + 9973) % list.VirtualListSize;
      list.EnsureVisible(row);
      canvas.RaisePaint(graphics);
    }, _Frames), Is.Zero);
    Assert.That((list.TopIndex > 0, hints > _Frames), Is.EqualTo((true, hintsCache)));
  }

  [Test]
  public void ListView_owner_drawn_repaint_allocates_nothing() {
    // The owner-draw arguments are reused per kind, so a list whose handlers draw part of each row and
    // hand the rest back with DrawDefault stays as cheap as a plain one.
    var list = new ListView { Bounds = new(0, 0, 320, 160), OwnerDraw = true };
    list.Columns.AddRange([new ColumnHeader("Name", 140), new ColumnHeader("Size", 80)]);
    list.Items.AddRange([new ListViewItem("File1", "1 KB"), new ListViewItem("File2", "2 KB")]);
    list.SelectedIndex = 0;
    list.DrawColumnHeader += static (_, e) => e.DrawDefault = e.ColumnIndex == 1;
    list.DrawItem += static (_, e) => e.DrawBackground();
    list.DrawSubItem += static (_, e) => {
      if (e.ColumnIndex == 0)
        e.DrawText();
      else
        e.DrawDefault = true;
    };

    Assert.That(MeasureSteadyStatePaint(list), Is.Zero);
  }

  [Test]
  public void ListView_with_the_WinForms_options_repaint_allocates_nothing() {
    // Grid lines, a reordered and an iconed header, state images, collapsible groups with subtitles, task
    // links and footers, with hot tracking on: every option's paint path runs on value types.
    var list = new ListView { Bounds = new(0, 0, 320, 200), GridLines = true, HotTracking = true, HideSelection = false };
    var images = new ImageList(16);
    images.Add(new int[16 * 16]);
    images.Add(new int[16 * 16]);
    list.SmallImageList = images;
    list.StateImageList = images;
    list.GroupImageList = images;
    list.Columns.AddRange([new ColumnHeader("Name", 140) { ImageIndex = 0 }, new ColumnHeader("Size", 80) { DisplayIndex = 0 }]);
    var group = new ListViewGroup("Docs") { Subtitle = "2 files", TaskLink = "More", Footer = "End", TitleImageIndex = 1, CollapsedState = ListViewGroupCollapsedState.Expanded };
    list.Groups.Add(group);
    list.Items.AddRange([new ListViewItem("File1", "1 KB") { Group = group, StateImageIndex = 1 }, new ListViewItem("File2", "2 KB")]);
    list.SelectedIndex = 0;

    Assert.That(MeasureSteadyStatePaint(list), Is.Zero);
  }

  [Test]
  public void DataGridView_repaint_of_text_too_long_for_its_column_allocates_nothing() {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 160) };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name) { Width = 80 });
    grid.Items.AddRange(
    [
        new Person("a very long plain ascii filename indeed.txt", 30),
            new Person("🎉 an emoji name that does not come close to fitting.txt", 25),
        ]);
    grid.SelectedRowIndex = 0;

    Assert.That(MeasureSteadyStatePaint(grid), Is.Zero);
  }

  [Test]
  public void TreeView_steady_state_repaint_allocates_nothing() {
    var tree = new TreeView { Bounds = new(0, 0, 240, 200) };
    var root = tree.Nodes.Add("root");
    var child = root.Nodes.Add("child");
    child.Nodes.Add("leaf");
    tree.Nodes.Add("sibling");
    root.ExpandAll();
    tree.SelectedNode = child;

    Assert.That(MeasureSteadyStatePaint(tree), Is.Zero);
  }

  [Test]
  public void TreeView_with_the_WinForms_options_repaint_allocates_nothing() {
    // Tree-wide and state images, a label-only highlight, hot tracking, a custom indent and line colour:
    // every option's paint path runs on value types.
    var images = new ImageList(16);
    images.Add(new int[16 * 16]);
    images.Add(new int[16 * 16]);
    var tree = new TreeView {
      Bounds = new(0, 0, 240, 200), ImageList = images, ImageIndex = 0, SelectedImageIndex = 1, StateImageList = images,
      FullRowSelect = false, HideSelection = false, HotTracking = true, Indent = 30, LineColor = System.Drawing.Color.Red,
      BorderStyle = BorderStyle.FixedSingle,
    };
    var root = tree.Nodes.Add("root");
    root.Nodes.Add("child").StateImageIndex = 1;
    root.ExpandAll();
    tree.SelectedNode = root;

    Assert.That(MeasureSteadyStatePaint(tree), Is.Zero);
  }

  [Test]
  public void TableLayoutPanel_with_CellPaint_and_grown_rows_repaint_allocates_nothing() {
    // One reused argument instance serves every cell, the grown row included.
    var table = new TableLayoutPanel { Bounds = new(0, 0, 200, 100), ColumnCount = 2, RowCount = 1, CellBorderStyle = TableLayoutPanelCellBorderStyle.Single };
    table.Controls.AddRange(new Label(), new Label(), new Label());
    table.CellPaint += static (_, e) => e.Graphics.FillRectangle(System.Drawing.Color.Gold, e.CellBounds);

    Assert.That(MeasureSteadyStatePaint(table), Is.Zero);
  }

  [Test]
  public void TreeView_owner_drawn_repaint_allocates_nothing() {
    // The owner-draw arguments are reused, so a tree whose handler draws some labels and hands the rest
    // back with DrawDefault stays as cheap as a plain one.
    var tree = new TreeView { Bounds = new(0, 0, 240, 200), DrawMode = TreeViewDrawMode.OwnerDrawText };
    var root = tree.Nodes.Add("root");
    root.Nodes.Add("child");
    root.ExpandAll();
    tree.DrawNode += static (_, e) => {
      if (e.Node.Level == 0)
        e.Graphics.FillRectangle(System.Drawing.Color.Gold, e.Bounds);
      else
        e.DrawDefault = true;
    };

    Assert.That(MeasureSteadyStatePaint(tree), Is.Zero);
  }

  [Test]
  public void TreeListView_steady_state_repaint_allocates_nothing() {
    var tree = new TreeListView { Bounds = new(0, 0, 320, 200) };
    tree.Columns.AddRange(
    [
        new TreeListViewColumn("Name", 200),
            new TreeListViewColumn("Size", 80, static n => n.Tag as string ?? string.Empty),
        ]);
    var root = tree.Nodes.Add("root");
    root.Nodes.Add("child").Tag = "1 KB";
    root.ExpandAll();

    Assert.That(MeasureSteadyStatePaint(tree), Is.Zero);
  }

  [Test]
  public void DataGridView_steady_state_repaint_allocates_nothing() {
    // The Age column exercises the boxing/formatting path the display-text pipeline must cache:
    // a value-typed cell with a FormatSelector may only pay for its string when the row changes.
    var grid = new DataGridView { Bounds = new(0, 0, 320, 160) };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) {
      Width = 60,
      FormatSelector = static v => $"{v} yrs",
    });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25), new Person("Carol", 40)]);
    grid.SelectedRowIndex = 1;

    Assert.That(MeasureSteadyStatePaint(grid), Is.Zero);
  }

  [Test]
  public void DataGridView_styled_steady_state_repaint_allocates_nothing() {
    // #448: every level of the cell-style chain is set, so each cell resolves cell → row → alternating
    // → rows default → column → grid default on every frame; the styles are value types, so that walk
    // copies and never allocates. Headers and row headers paint from their own styles.
    var grid = new DataGridView {
      Bounds = new(0, 0, 320, 160),
      ShowRowHeaders = true,
      EnableHeadersVisualStyles = false,
      CellBorderStyle = DataGridViewCellBorderStyle.Raised,
      BorderStyle = BorderStyle.Fixed3D,
      BackgroundColor = System.Drawing.Color.Gray,
      GridColor = System.Drawing.Color.Silver,
      DefaultCellStyle = new() { BackColor = System.Drawing.Color.White, Font = new("Sans", 9), Padding = new(2) },
      RowsDefaultCellStyle = new() { ForeColor = System.Drawing.Color.Navy },
      AlternatingRowsDefaultCellStyle = new() { BackColor = System.Drawing.Color.Lavender, SelectionBackColor = System.Drawing.Color.Purple },
      ColumnHeaderDefaultCellStyle = new() { BackColor = System.Drawing.Color.Navy, ForeColor = System.Drawing.Color.White, WrapMode = DataGridViewTriState.True },
      RowHeaderDefaultCellStyle = new() { BackColor = System.Drawing.Color.Navy, SelectionBackColor = System.Drawing.Color.Red },
      ColumnHeaderHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
      RowStyleSelector = static o => ((Person)o!).Age > 35 ? _Highlighted : default,
    };
    grid.RowTemplate.DefaultCellStyle = new() { Alignment = Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleCenter };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name) {
      CellStyleSelector = static o => ((Person)o!).Name == "Bob" ? _Highlighted : default,
    });
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) {
      Width = 60,
      DefaultCellStyle = new() { Format = "N1", NullValue = "-", WrapMode = DataGridViewTriState.True },
    });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25), new Person("Carol", 40)]);
    grid.SelectedRowIndex = 1;

    Assert.That(MeasureSteadyStatePaint(grid), Is.Zero);
  }

  private static readonly DataGridViewCellStyle _Highlighted = new() { BackColor = System.Drawing.Color.Yellow, ForeColor = System.Drawing.Color.Black };

  [Test]
  public void DataGridView_list_columns_steady_state_repaint_allocates_nothing() {
    // The list-shaped kinds are the ones that could quietly re-run a selector per frame: the
    // single-select list has to map its value through ItemDisplaySelector, and the two set-valued
    // ones have to re-join a whole item collection into the closed cell's summary. Both may only
    // ever happen on a cache miss, so a steady repaint of them still allocates nothing.
    var choices = new object?[] { "Alpha", "Beta", "Gamma", "Delta" };
    var grid = new DataGridView { Bounds = new(0, 0, 480, 160) };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Pick", static o => ((Person)o!).Name) {
      Kind = DataGridViewColumnKind.ListBox,
      Width = 120,
      ItemsSelector = _ => choices,
      ItemDisplaySelector = static c => (string)c!,
      ValueSetter = static (_, _) => { },
    });
    grid.Columns.Add(new DataGridViewColumn("Picks", static _ => null) {
      Kind = DataGridViewColumnKind.ListBox,
      SelectionMode = SelectionMode.MultiExtended,
      Width = 120,
      ItemsSelector = _ => choices,
      CheckedItemsSelector = _ => choices,
      CheckedItemsSetter = static (_, _) => { },
    });
    grid.Columns.Add(new DataGridViewColumn("Tags", static _ => null) {
      Kind = DataGridViewColumnKind.CheckedListBox,
      Width = 120,
      ItemsSelector = _ => choices,
      CheckedItemsSelector = _ => choices,
      CheckedItemsSetter = static (_, _) => { },
    });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25), new Person("Carol", 40)]);
    grid.SelectedRowIndex = 1;

    Assert.That(MeasureSteadyStatePaint(grid), Is.Zero);
  }

  // ---- Strips and menus ----

  [Test]
  public void MenuStrip_steady_state_repaint_allocates_nothing() {
    var strip = new MenuStrip { Bounds = new(0, 0, 320, 24) };
    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(new ToolStripMenuItem("Open"));
    file.DropDownItems.Add(new ToolStripSeparator());
    file.DropDownItems.Add(new ToolStripMenuItem("Exit"));
    strip.Items.AddRange(file, new ToolStripMenuItem("&Edit"));

    Assert.That(MeasureSteadyStatePaint(strip), Is.Zero);
  }

  [Test]
  public void MenuStrip_open_drop_down_steady_state_repaint_allocates_nothing() {
    // Covers the popup-hosted menu paint path (MenuDropDown): open the File menu first, then
    // sweep every surface — bar and drop-down — like a hover-repaint storm would.
    var strip = new MenuStrip { Bounds = new(0, 0, 320, 24) };
    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(new ToolStripMenuItem("Open"));
    file.DropDownItems.Add(new ToolStripSeparator());
    file.DropDownItems.Add(new ToolStripMenuItem("Exit"));
    strip.Items.Add(file);

    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(strip);
    Application.Run(form, backend);
    backend.Created.OfType<HeadlessCanvasPeer>().First().RaiseMouseDown(5, 5); // open the menu

    var canvases = backend.Created.OfType<HeadlessCanvasPeer>().ToArray();
    var graphics = new NullGraphics();
    for (var pass = 0; pass < 2; ++pass)
      foreach (var canvas in canvases)
        canvas.RaisePaint(graphics);

    var allocated = AllocationMeter.Measure(() => {
      foreach (var canvas in canvases)
        canvas.RaisePaint(graphics);
    }, _Frames, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }

  [Test]
  public void Owner_drawn_columned_right_to_left_drop_down_repaint_allocates_nothing() {
    // The rows with a layout of their own (#762): owner-drawn on the bar and in the drop-down, two columns, mirrored.
    var strip = new MenuStrip { Bounds = new(0, 0, 320, 24) };
    var file = new ToolStripMenuItem("&File") { OwnerDraw = true };
    file.DrawItem += static (_, e) => e.DrawBackground();
    file.DropDown.RightToLeft = RightToLeft.Yes;
    var drawn = new ToolStripMenuItem("Open") { OwnerDraw = true, Checked = true };
    drawn.DrawItem += static (_, e) => e.Graphics.DrawText("Open", e.Font, e.ForeColor, e.Bounds);
    var second = new ToolStripMenuItem("E&xit") { BarBreak = true };
    second.DropDownItems.Add(new ToolStripMenuItem("Now"));
    file.DropDownItems.AddRange(drawn, second);
    strip.Items.Add(file);

    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(strip);
    Application.Run(form, backend);
    backend.Created.OfType<HeadlessCanvasPeer>().First().RaiseMouseDown(5, 5);

    var canvases = backend.Created.OfType<HeadlessCanvasPeer>().ToArray();
    var graphics = new NullGraphics();
    foreach (var canvas in canvases)
      canvas.RaisePaint(graphics);

    var allocated = AllocationMeter.Measure(() => {
      foreach (var canvas in canvases)
        canvas.RaisePaint(graphics);
    }, _Frames, warmups: 0);

    Assert.That((canvases.Length, allocated), Is.EqualTo((2, 0L)));
  }

  [Test]
  public void ToolStrip_steady_state_repaint_allocates_nothing() {
    var strip = new ToolStrip { Bounds = new(0, 0, 320, 28) };
    strip.Items.Add(new ToolStripButton("Run"));
    strip.Items.Add(new ToolStripSeparator());
    strip.Items.Add(new ToolStripDropDownButton("Menu"));
    strip.Items.Add(new ToolStripSplitButton("Split"));

    Assert.That(MeasureSteadyStatePaint(strip), Is.Zero);
  }

  [Test]
  public void ToolStrip_with_grip_overflow_and_vertical_text_repaint_allocates_nothing() {
    // The renderer pipeline refills one set of render arguments per strip for every part it paints.
    var strip = new ToolStrip { Bounds = new(0, 0, 90, 40), GripStyle = ToolStripGripStyle.Visible };
    strip.Items.Add(new ToolStripButton("Run") { TextDirection = ToolStripTextDirection.Vertical90 });
    strip.Items.Add(new ToolStripButton("Stop") { BackColor = System.Drawing.Color.Red, Alignment = ToolStripItemAlignment.Right });
    for (var i = 0; i < 6; ++i)
      strip.Items.Add(new ToolStripButton("Item" + i));

    Assert.That(MeasureSteadyStatePaint(strip), Is.Zero);
  }

  [Test]
  public void StatusStrip_steady_state_repaint_allocates_nothing() {
    var strip = new StatusStrip { Bounds = new(0, 0, 320, 24) };
    strip.Items.AddRange(
        new ToolStripStatusLabel("Ready"),
        new ToolStripStatusLabel { Spring = true },
        new ToolStripProgressBarItem { Value = 50 });

    Assert.That(MeasureSteadyStatePaint(strip), Is.Zero);
  }

  [Test]
  public void StatusStrip_with_an_owner_drawn_panel_repaint_allocates_nothing() {
    var strip = new StatusStrip { Bounds = new(0, 0, 320, 24) };
    strip.Items.Add(new ToolStripStatusLabel("Led") { OwnerDraw = true, BorderSides = ToolStripStatusLabelBorderSides.All });
    strip.DrawItem += static (_, e) => e.DrawBackground();

    Assert.That(MeasureSteadyStatePaint(strip), Is.Zero);
  }

  [Test]
  public void ToolStrip_with_a_border_repaint_allocates_nothing() {
    var strip = new ToolStrip { Bounds = new(0, 0, 320, 30), BorderStyle = BorderStyle.Fixed3D };
    strip.Items.Add(new ToolStripButton("Open"));

    Assert.That(MeasureSteadyStatePaint(strip), Is.Zero);
  }

  // ---- Containers ----

  [Test]
  public void Panel_steady_state_repaint_allocates_nothing() {
    var panel = new Panel { Bounds = new(0, 0, 200, 150) };
    panel.Controls.Add(new CheckBox { Text = "Child", Bounds = new(10, 10, 120, 20) });

    Assert.That(MeasureSteadyStatePaint(panel), Is.Zero);
  }

  [Test]
  public void GroupBox_steady_state_repaint_allocates_nothing() {
    var box = new GroupBox { Text = "Options", Bounds = new(0, 0, 200, 120) };
    box.Controls.Add(new RadioButton { Text = "Choice", Bounds = new(10, 24, 120, 20) });

    Assert.That(MeasureSteadyStatePaint(box), Is.Zero);
  }

  [Test]
  public void Expander_steady_state_repaint_allocates_nothing() {
    var expander = new Expander { Text = "Details", Bounds = new(0, 0, 200, 150), Expanded = true };
    expander.Controls.Add(new CheckBox { Text = "Inner", Bounds = new(10, 30, 120, 20) });

    Assert.That(MeasureSteadyStatePaint(expander), Is.Zero);
  }

  [Test]
  public void TabControl_steady_state_repaint_allocates_nothing() {
    var tabs = new TabControl { Bounds = new(0, 0, 320, 200) };
    var one = new TabPage("One");
    one.Controls.Add(new CheckBox { Text = "Inner", Bounds = new(10, 10, 120, 20) });
    tabs.TabPages.AddRange(one, new TabPage("Two"));

    Assert.That(MeasureSteadyStatePaint(tabs), Is.Zero);
  }

  [Test]
  public void Multiline_button_TabControl_steady_state_repaint_allocates_nothing() {
    // Two rows of flat buttons stretched to the width, with a hot-tracked strip and tooltips on.
    var tabs = new TabControl {
      Bounds = new(0, 0, 120, 200), Multiline = true, SizeMode = TabSizeMode.FillToRight,
      Appearance = TabAppearance.FlatButtons, HotTrack = true, ShowToolTips = true,
    };
    tabs.TabPages.AddRange(new TabPage("Alpha"), new TabPage("Beta"), new TabPage("Gamma"), new TabPage("Delta"));

    Assert.That(MeasureSteadyStatePaint(tabs), Is.Zero);
  }

  [Test]
  public void Owner_drawn_TabControl_steady_state_repaint_allocates_nothing() {
    var tabs = new TabControl { Bounds = new(0, 0, 320, 200), DrawMode = TabDrawMode.OwnerDrawFixed };
    tabs.TabPages.AddRange(new TabPage("One"), new TabPage("Two"));
    tabs.DrawItem += static (_, e) => e.Graphics.FillRectangle(e.BackColor, e.Bounds);

    Assert.That(MeasureSteadyStatePaint(tabs), Is.Zero);
  }

  [Test]
  public void Accordion_steady_state_repaint_allocates_nothing() {
    // A populated stack, not an empty one: three headers with captions and icons, a body with
    // real children, and one pane open — every branch the header walk can take.
    var accordion = new Accordion { Bounds = new(0, 0, 220, 300) };
    var mail = new AccordionPane("Mail");
    mail.Controls.Add(new CheckBox { Text = "Unread only", Bounds = new(8, 8, 160, 20) });
    mail.Controls.Add(new Button { Text = "Compose", Bounds = new(8, 34, 100, 26) });
    var calendar = new AccordionPane("Calendar");
    calendar.Controls.Add(new RadioButton { Text = "Week", Bounds = new(8, 8, 120, 20) });
    accordion.Panes.AddRange(mail, calendar, new AccordionPane("Contacts"));

    Assert.That(MeasureSteadyStatePaint(accordion), Is.Zero);
  }

  [Test]
  public void Accordion_in_multiple_mode_steady_state_repaint_allocates_nothing() {
    var accordion = new Accordion { Bounds = new(0, 0, 220, 300), ExpandMode = AccordionExpandMode.Multiple };
    var first = new AccordionPane("Mail");
    var second = new AccordionPane("Calendar");
    accordion.Panes.AddRange(first, second, new AccordionPane("Contacts"));
    second.Expanded = true; // two open bodies sharing the leftover height

    Assert.That(MeasureSteadyStatePaint(accordion), Is.Zero);
  }

  [Test]
  public void Ribbon_steady_state_repaint_allocates_nothing() {
    // Several tabs, several groups, both item sizes, a toggle latched down and a hosted control —
    // the whole column-scanning paint path, not an empty strip.
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    var clipboard = new RibbonGroup("Clipboard");
    clipboard.Items.AddRange(
        new RibbonButton("Paste"),
        new RibbonButton("Cut", RibbonItemSize.Small),
        new RibbonButton("Copy", RibbonItemSize.Small),
        new RibbonButton("Format", RibbonItemSize.Small));
    var font = new RibbonGroup("Font");
    font.Items.AddRange(
        new RibbonToggleButton("Bold", RibbonItemSize.Small) { Checked = true },
        new RibbonToggleButton("Italic", RibbonItemSize.Small),
        new RibbonButton("Size", RibbonItemSize.Small));
    var styles = new RibbonGroup("Styles");
    styles.Items.Add(new RibbonHostItem(new ComboBox()) { HostWidth = 120 });
    home.Groups.AddRange(clipboard, font, styles);

    var insert = new RibbonTab("Insert");
    var tables = new RibbonGroup("Tables");
    tables.Items.AddRange(new RibbonButton("Table"), new RibbonButton("Chart"));
    insert.Groups.Add(tables);

    ribbon.Tabs.AddRange(home, insert);

    Assert.That(MeasureSteadyStatePaint(ribbon), Is.Zero);
  }

  [Test]
  public void Ribbon_fields_steady_state_repaint_allocates_nothing() {
    // A combo box and a spinner paint a label, a framed value and their arrows on every frame: the
    // value text must come from a cache, not from formatting the number per paint.
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120) };
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Defrag");
    var combo = new RibbonComboBox("Mode");
    combo.Items.AddRange(["Fast", "Full"]);
    combo.SelectedIndex = 1;
    group.Items.AddRange(combo, new RibbonSpinner("Passes") { DecimalPlaces = 2, Value = 3.5m });
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);

    Assert.That(MeasureSteadyStatePaint(ribbon), Is.Zero);
  }

  [Test]
  public void Collapsed_group_flyout_steady_state_repaint_allocates_nothing() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 200, 120) };
    var home = new RibbonTab("Home");
    var clipboard = new RibbonGroup("Clipboard");
    clipboard.Items.AddRange(
        new RibbonButton("Paste"),
        new RibbonButton("Cut", RibbonItemSize.Small),
        new RibbonButton("Copy", RibbonItemSize.Small),
        new RibbonButton("Format", RibbonItemSize.Small));
    var fields = new RibbonGroup("Fields");
    var combo = new RibbonComboBox("Mode");
    combo.Items.AddRange(["Fast", "Full"]);
    combo.SelectedIndex = 0;
    fields.Items.AddRange(combo, new RibbonSpinner("Passes"));
    home.Groups.AddRange(clipboard, fields);
    ribbon.Tabs.Add(home);

    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);
    backend.Created.OfType<HeadlessCanvasPeer>().First().RaiseMouseDown(fields.Bounds.X + 20, fields.Bounds.Y + 20);

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    var graphics = new NullGraphics();
    for (var pass = 0; pass < 2; ++pass)
      popup.RaisePaint(graphics);

    var allocated = AllocationMeter.Measure(() => popup.RaisePaint(graphics), _Frames, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }

  [Test]
  public void Ribbon_with_a_collapsed_group_steady_state_repaint_allocates_nothing() {
    // Narrow enough that the rightmost group folds into its drop-down button, which is a
    // different paint branch from a laid-out group.
    var ribbon = new Ribbon { Bounds = new(0, 0, 200, 120) };
    var home = new RibbonTab("Home");
    var clipboard = new RibbonGroup("Clipboard");
    clipboard.Items.AddRange(
        new RibbonButton("Paste"),
        new RibbonButton("Cut", RibbonItemSize.Small),
        new RibbonButton("Copy", RibbonItemSize.Small));
    var font = new RibbonGroup("Font");
    font.Items.AddRange(
        new RibbonButton("Bold", RibbonItemSize.Small),
        new RibbonButton("Italic", RibbonItemSize.Small));
    home.Groups.AddRange(clipboard, font);
    ribbon.Tabs.Add(home);

    Assert.That(MeasureSteadyStatePaint(ribbon), Is.Zero);
  }

  [Test]
  public void Minimized_ribbon_steady_state_repaint_allocates_nothing() {
    var ribbon = new Ribbon { Bounds = new(0, 0, 600, 120), Minimized = true };
    var home = new RibbonTab("Home");
    var clipboard = new RibbonGroup("Clipboard");
    clipboard.Items.Add(new RibbonButton("Paste"));
    home.Groups.Add(clipboard);
    ribbon.Tabs.AddRange(home, new RibbonTab("Insert"));

    Assert.That(MeasureSteadyStatePaint(ribbon), Is.Zero);
  }

  [Test]
  public void SplitContainer_steady_state_repaint_allocates_nothing() {
    var split = new SplitContainer { Bounds = new(0, 0, 320, 160), SplitterDistance = 120 };
    split.Panel1.Controls.Add(new CheckBox { Text = "Left", Bounds = new(10, 10, 100, 20) });
    split.Panel2.Controls.Add(new CheckBox { Text = "Right", Bounds = new(10, 10, 100, 20) });

    Assert.That(MeasureSteadyStatePaint(split), Is.Zero);
  }

  [Test]
  public void FlowLayoutPanel_steady_state_repaint_allocates_nothing() {
    var panel = new FlowLayoutPanel { Bounds = new(0, 0, 300, 100) };
    panel.Controls.Add(new CheckBox { Text = "A", Bounds = new(0, 0, 60, 20) });
    panel.Controls.Add(new CheckBox { Text = "B", Bounds = new(0, 0, 60, 20) });

    Assert.That(MeasureSteadyStatePaint(panel), Is.Zero);
  }

  [Test]
  public void TableLayoutPanel_steady_state_repaint_allocates_nothing() {
    var table = new TableLayoutPanel { Bounds = new(0, 0, 300, 120), ColumnCount = 2, RowCount = 2 };
    table.ColumnStyles.Add(new(SizeType.Percent, 50));
    table.ColumnStyles.Add(new(SizeType.Percent, 50));
    table.Controls.Add(new CheckBox { Text = "Cell", Bounds = new(0, 0, 60, 20) });

    Assert.That(MeasureSteadyStatePaint(table), Is.Zero);
  }

  // ---- Charts ----

  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Line)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Spline)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.StackedArea)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Column)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.StackedBar100)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Pie)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Donut)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Scatter)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Bubble)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Candlestick)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.OHLC)]
  public void Chart_steady_state_repaint_allocates_nothing(Hawkynt.NativeForms.Charting.ChartType type) {
    // Axes, ticks, labels, the legend and every series' geometry are laid out once; a repaint only
    // draws the stored points, rectangles and strings.
    var chart = new Hawkynt.NativeForms.Charting.Chart { Bounds = new(0, 0, 480, 320), ChartType = type, Title = "Quarterly", ShowDataLabels = true, EnableCrosshair = true };
    chart.XAxis.Title = "Quarter";
    chart.YAxis.Title = "EUR";
    chart.YAxis.MinorGrid.Enabled = true;
    chart.YAxis.MinorTickMark.Enabled = true;
    chart.YAxis.LabelStyle.Interval = 4;
    chart.XAxis.CustomLabels.Add(0.5, 2.5, "Half", 1, Hawkynt.NativeForms.Charting.ChartLabelMarkStyle.LineSideMark);
    chart.X2Axis.CustomLabels.Add(0.5, 1.5, "First", 0, gridTicks: Hawkynt.NativeForms.Charting.ChartGridTickTypes.All);
    chart.X2Axis.Enabled = Hawkynt.NativeForms.Charting.ChartAxisEnabled.True;
    chart.Titles.Add(new Hawkynt.NativeForms.Charting.ChartTitle("Subtitle"));
    chart.Series.Add("A").Points.DataBindY(new[] { 3d, 5d, 2d, 6d }, new[] { 6d, 7d, 4d, 8d }, new[] { 4d, 6d, 3d, 7d }, new[] { 5d, 6.5d, 2.5d, 7.5d });
    chart.Series.Add("B").Points.DataBindY(new[] { 1d, 2d, 3d, 2d }, new[] { 2d, 3d, 4d, 3d }, new[] { 1d, 2d, 3d, 2d }, new[] { 2d, 2d, 4d, 3d });

    Assert.That(MeasureSteadyStatePaint(chart), Is.Zero);
  }

  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Column)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.StackedBar)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Line)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Area)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Donut)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Scatter)]
  public void Chart_with_depth_repaint_allocates_nothing(Hawkynt.NativeForms.Charting.ChartType type) {
    var chart = new Hawkynt.NativeForms.Charting.Chart { Bounds = new(0, 0, 480, 320), ChartType = type, ShowDataLabels = true };
    chart.DefaultArea.Area3DStyle.Enable3D = true;
    chart.DefaultArea.Area3DStyle.Perspective = 10;
    chart.Series.Add("A").Points.DataBindY(new[] { 3d, 5d, 2d, 6d });
    chart.Series.Add("B").Points.DataBindY(new[] { 1d, 2d, 3d, 2d });
    chart.Series[1]["DrawingStyle"] = "Cylinder";

    Assert.That(MeasureSteadyStatePaint(chart), Is.Zero);
  }

  [Test]
  public void Chart_zoomed_with_scroll_bars_and_cursors_repaint_allocates_nothing() {
    var chart = new Hawkynt.NativeForms.Charting.Chart { Bounds = new(0, 0, 480, 320) };
    chart.ChartAreas.Add("Main");
    chart.Series.Add("A").Points.DataBindY(new[] { 3d, 5d, 2d, 6d, 4d, 7d });
    chart.XAxis.ScaleView.Zoom(2, 4);
    chart.YAxis.ScaleView.Zoom(1, 5);
    chart.ChartAreas[0].CursorX.SetSelectionPosition(2, 3);
    chart.ChartAreas[0].CursorY.SetCursorPosition(4);

    Assert.That(MeasureSteadyStatePaint(chart), Is.Zero);
  }

  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Column)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Area)]
  [TestCase(Hawkynt.NativeForms.Charting.ChartType.Pie)]
  public void Chart_points_with_gradients_patterns_and_shadows_repaint_allocates_nothing(Hawkynt.NativeForms.Charting.ChartType type) {
    var chart = new Hawkynt.NativeForms.Charting.Chart { Bounds = new(0, 0, 480, 320), ChartType = type };
    var series = chart.Series.Add("Sales");
    series.Points.DataBindY(new[] { 3, 6, 2, 7 });
    series.ShadowOffset = 3;
    series.IsValueShownAsLabel = true;
    series.LabelBackColor = System.Drawing.Color.Yellow;
    series.LabelAngle = 30;
    series.BackGradientStyle = Hawkynt.NativeForms.Charting.ChartGradientStyle.DiagonalLeft;
    series.Points[1].BackHatchStyle = Hawkynt.NativeForms.Charting.ChartHatchStyle.Weave;
    series.CustomProperties = "DrawingStyle=Cylinder, ShowMarkerLines=True, PieLabelStyle=Outside, PieDrawingStyle=SoftEdge, Exploded=True";
    Assert.That(MeasureSteadyStatePaint(chart), Is.Zero);
  }

  [Test]
  public void Chart_legend_table_and_turned_title_repaint_allocates_nothing() {
    var chart = new Hawkynt.NativeForms.Charting.Chart { Bounds = new(0, 0, 480, 320) };
    chart.Titles.Add(new Hawkynt.NativeForms.Charting.ChartTitle("Units\nsold") { Docking = Hawkynt.NativeForms.Charting.ChartDocking.Left });
    var legend = new Hawkynt.NativeForms.Charting.ChartLegend("Key") {
      Title = "Regions", InterlacedRows = true, TitleSeparator = Hawkynt.NativeForms.Charting.LegendSeparatorStyle.GradientLine,
      HeaderSeparator = Hawkynt.NativeForms.Charting.LegendSeparatorStyle.DoubleLine,
    };
    legend.CellColumns.Add(new Hawkynt.NativeForms.Charting.LegendCellColumn("", Hawkynt.NativeForms.Charting.LegendCellColumnType.SeriesSymbol, ""));
    legend.CellColumns.Add(new Hawkynt.NativeForms.Charting.LegendCellColumn("Total", Hawkynt.NativeForms.Charting.LegendCellColumnType.Text, "#TOTAL"));
    legend.CustomItems.Add(System.Drawing.Color.Red, "Goal").ShadowOffset = 2;
    chart.Legends.Add(legend);
    chart.Series.Add("A").Points.DataBindY(new[] { 3d, 5d, 2d, 6d });

    Assert.That(MeasureSteadyStatePaint(chart), Is.Zero);
  }

  [TestCaseSource(typeof(Charting.ChartTypeTests), nameof(Charting.ChartTypeTests.Sampled))]
  public void Chart_type_steady_state_repaint_allocates_nothing(Hawkynt.NativeForms.Charting.ChartType type) {
    // The gallery's sample of every further chart type, value labels on: its shapes are laid out once and replayed.
    var chart = Demo.ChartSamples.Create(type);
    chart.Bounds = new(0, 0, 480, 320);
    chart.ShowDataLabels = true;

    Assert.That(MeasureSteadyStatePaint(chart), Is.Zero);
  }

  // ---- Diagrams ----

  [Test]
  public void Diagram_steady_state_repaint_allocates_nothing([Values] Hawkynt.NativeForms.Diagrams.DiagramType type, [Values(1f, 1.7f)] float zoom) {
    // The renderer describes the picture once; a repaint at any zoom maps the stored scene into a kept buffer.
    var diagram = new Hawkynt.NativeForms.Diagrams.DiagramControl { Bounds = new(0, 0, 480, 320), DiagramType = type, Title = "Title", Subtitle = "Subtitle", ShowZoomIndicator = true };
    Diagrams.DiagramSamples.Fill(diagram);
    diagram.ZoomLevel = zoom;

    Assert.That(MeasureSteadyStatePaint(diagram), Is.Zero);
  }
}
