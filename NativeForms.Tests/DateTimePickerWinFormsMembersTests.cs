using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #457: the drop-down calendar's colours and font, <see cref="DateTimePicker.DropDownAlign"/>,
/// <see cref="DateTimePicker.ShowUpDown"/> and <see cref="DateTimePicker.FormatChanged"/>.
/// </summary>
[TestFixture]
internal sealed class DateTimePickerWinFormsMembersTests {
  // The field is 180x24 (spinner buttons 17 wide at the right edge, up 0-11, down 12-23); its popup
  // calendar is 182x176 (RowHeight 22), July 2026, Monday first.

  private static DateTimePicker CreatePicker(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var picker = new DateTimePicker { Bounds = new(10, 10, 180, 24), Value = new(2026, 7, 19, 14, 30, 5) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(picker);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return picker;
  }

  private static HeadlessPopupPeer PopupOf(HeadlessBackend backend)
      => backend.Created.OfType<HeadlessPopupPeer>().Single();

  [Test]
  public void Defaults_match_Windows_Forms() {
    var picker = new DateTimePicker();

    Assert.Multiple(() => {
      Assert.That(picker.ShowUpDown, Is.False);
      Assert.That(picker.DropDownAlign, Is.EqualTo(LeftRightAlignment.Left));
      Assert.That(picker.CalendarFont, Is.EqualTo(picker.Font));
      Assert.That(picker.CalendarForeColor, Is.EqualTo(Color.Empty));
      Assert.That(picker.CalendarMonthBackground, Is.EqualTo(Color.Empty));
      Assert.That(picker.CalendarTitleBackColor, Is.EqualTo(Color.Empty));
      Assert.That(picker.CalendarTitleForeColor, Is.EqualTo(Color.Empty));
      Assert.That(picker.CalendarTrailingForeColor, Is.EqualTo(Color.Empty));
    });
  }

  [Test]
  public void Given_ShowUpDown_Then_the_field_shows_a_spinner_instead_of_a_drop_down_calendar() {
    var picker = CreatePicker(out var canvas, out var backend);
    picker.ShowUpDown = true;

    var g = canvas.RaisePaint();
    canvas.RaiseMouseDown(170, 4); // the up button

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("line ").And.EndsWith(" 163,0-163,23"), "the spinner column's seam");
      Assert.That(picker.DroppedDown, Is.False);
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty, "no calendar is ever created");
      Assert.That(picker.Value, Is.EqualTo(new DateTime(2026, 7, 20, 14, 30, 5)), "up steps a day forward");
    });

    canvas.RaiseMouseDown(170, 20); // the down button
    canvas.RaiseMouseDown(170, 20);
    canvas.RaiseKeyDown(Keys.F4);
    picker.OpenDropDown();

    Assert.Multiple(() => {
      Assert.That(picker.Value, Is.EqualTo(new DateTime(2026, 7, 18, 14, 30, 5)));
      Assert.That(picker.DroppedDown, Is.False, "neither F4 nor OpenDropDown opens a calendar");
    });
  }

  [Test]
  public void Turning_ShowUpDown_on_closes_an_open_calendar() {
    var picker = CreatePicker(out _, out _);
    picker.OpenDropDown();
    var closes = 0;
    picker.CloseUp += (_, _) => ++closes;

    picker.ShowUpDown = true;

    Assert.Multiple(() => {
      Assert.That(picker.DroppedDown, Is.False);
      Assert.That(closes, Is.EqualTo(1));
    });
  }

  [Test]
  public void An_unchecked_spinner_does_not_step() {
    var picker = CreatePicker(out var canvas, out _);
    picker.ShowUpDown = true;
    picker.ShowCheckBox = true;
    picker.Checked = false;

    canvas.RaiseMouseDown(170, 4);

    Assert.That(picker.Value, Is.EqualTo(new DateTime(2026, 7, 19, 14, 30, 5)));
  }

  [Test]
  public void DropDownAlign_right_lines_the_calendar_up_with_the_right_edge() {
    var picker = CreatePicker(out var canvas, out var backend);
    canvas.ScreenOrigin = new(300, 400);
    picker.DropDownAlign = LeftRightAlignment.Right;

    picker.OpenDropDown();

    Assert.That(PopupOf(backend).ShowCalls, Is.EqualTo(new[] { (new Point(300 + 180 - 182, 424), new Size(182, 176)) }));
  }

  [Test]
  public void The_calendar_colours_and_font_paint_in_the_drop_down() {
    var picker = CreatePicker(out _, out var backend);
    var font = new Drawing.Font("Serif", 11);
    picker.CalendarFont = font;
    picker.CalendarForeColor = Color.DarkGreen;
    picker.CalendarMonthBackground = Color.Ivory;
    picker.CalendarTitleBackColor = Color.Navy;
    picker.CalendarTitleForeColor = Color.White;
    picker.CalendarTrailingForeColor = Color.Gray;
    picker.OpenDropDown();

    var g = PopupOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(picker.CalendarFont, Is.EqualTo(font));
      Assert.That(g.Operations[0], Is.EqualTo("fill #FFFFFFF0 0,0,182,176"), "the month background");
      Assert.That(g.Operations, Does.Contain("fill #FF000080 0,0,182,22"), "the title background");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"July 2026\" #FFFFFFFF"));
      Assert.That(g.Operations, Does.Contain("text \"16\" #FF006400 MiddleCenter @78,88"), "a July day in the fore colour");
      Assert.That(g.Operations, Does.Contain("text \"29\" #FF808080 MiddleCenter @0,44"), "leading June 29 in the trailing colour");
      Assert.That(g.DrewTextWithFont("July 2026", font), Is.True);
    });
  }

  [Test]
  public void FormatChanged_is_raised_when_the_format_changes() {
    var picker = new DateTimePicker();
    var changes = 0;
    picker.FormatChanged += (_, _) => ++changes;

    picker.Format = DateTimePickerFormat.Short;
    picker.Format = DateTimePickerFormat.Short;
    picker.Format = DateTimePickerFormat.Custom;

    Assert.That(changes, Is.EqualTo(2));
  }
}
