using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> text markers (squiggles, highlights, borders) follow edits, paint only
/// when on screen, and show their tooltips on hover; gutter markers stay with their line and report
/// clicks in the marker margin.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxMarkerTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 200) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  [Test]
  public void An_insertion_before_a_squiggle_moves_it() {
    var box = Create(out _, out _);
    box.Text = "0123456789abcdefghij";
    var marker = box.AddMarker(10, 5);

    box.Select(5, 0);
    box.SelectedText = "xyz";

    Assert.That((marker.StartOffset, marker.EndOffset), Is.EqualTo((13, 18)));
  }

  [Test]
  public void Typing_inside_a_marker_grows_it_and_backspace_shrinks_it() {
    var box = Create(out var canvas, out _);
    box.Text = "abcdefgh";
    var marker = box.AddMarker(2, 4, TextMarkerKind.Background);
    box.Select(4, 0);

    canvas.RaiseKeyPress('X');
    Assert.That(marker.Length, Is.EqualTo(5));

    canvas.RaiseKeyDown(Keys.Back);
    canvas.RaiseKeyDown(Keys.Back);
    Assert.That((marker.StartOffset, marker.Length), Is.EqualTo((2, 3)));
  }

  [Test]
  public void A_deletion_covering_a_collapsing_marker_keeps_it_empty() {
    var box = Create(out _, out _);
    box.Text = "0123456789abcdefghij";
    var marker = box.AddMarker(10, 5);

    box.Select(8, 10);
    box.SelectedText = string.Empty;

    Assert.Multiple(() => {
      Assert.That(box.Markers, Does.Contain(marker));
      Assert.That((marker.StartOffset, marker.Length), Is.EqualTo((8, 0)));
      Assert.That(marker.Owner, Is.SameAs(box));
    });
  }

  [Test]
  public void A_deletion_covering_a_removing_marker_drops_it() {
    var box = Create(out _, out _);
    box.Text = "0123456789abcdefghij";
    var marker = box.AddMarker(10, 5);
    marker.TrackingMode = TextMarkerTrackingMode.Remove;

    box.Select(8, 10);
    box.SelectedText = string.Empty;

    Assert.Multiple(() => {
      Assert.That(box.Markers, Is.Empty);
      Assert.That(marker.Owner, Is.Null);
    });
  }

  [Test]
  public void Markers_follow_multi_line_edits_and_undo() {
    var box = Create(out var canvas, out _);
    box.Text = "line one\nline two\nline three";
    var marker = box.AddMarker(box.GetFirstCharIndexFromLine(2), 4); // "line" on line three
    box.Select(0, 0);

    canvas.RaiseKeyDown(Keys.Enter);
    Assert.That(box.GetLineFromCharIndex(marker.StartOffset), Is.EqualTo(3));

    box.Undo();
    Assert.That((marker.StartOffset, marker.Length), Is.EqualTo((box.GetFirstCharIndexFromLine(2), 4)));
  }

  [Test]
  public void Replacing_the_text_collapses_or_drops_every_marker() {
    var box = Create(out _, out _);
    box.Text = "alpha beta";
    var keep = box.AddMarker(0, 5);
    var drop = box.AddMarker(6, 4);
    drop.TrackingMode = TextMarkerTrackingMode.Remove;

    box.Text = "something else";

    Assert.Multiple(() => {
      Assert.That(box.Markers, Is.EqualTo(new[] { keep }));
      Assert.That((keep.StartOffset, keep.Length), Is.EqualTo((0, 0)));
    });
  }

  [Test]
  public void Add_marker_clamps_to_the_document() {
    var box = Create(out _, out _);
    box.Text = "short";

    var marker = box.AddMarker(3, 100);

    Assert.That((marker.StartOffset, marker.Length), Is.EqualTo((3, 2)));
  }

  [Test]
  public void Markers_at_an_offset_and_removal_by_predicate() {
    var box = Create(out _, out _);
    box.Text = "0123456789";
    var a = box.AddMarker(1, 4);
    var b = box.AddMarker(3, 4);
    a.Tag = "diagnostic";

    Assert.That(box.GetMarkersAt(4), Is.EqualTo(new[] { a, b }));
    Assert.That(box.RemoveMarkers(m => Equals(m.Tag, "diagnostic")), Is.EqualTo(1));
    Assert.That(box.Markers, Is.EqualTo(new[] { b }));

    box.ClearMarkers();
    Assert.That(box.Markers, Is.Empty);
  }

  [Test]
  public void A_marker_cannot_join_two_editors() {
    var box = Create(out _, out _);
    var other = Create(out _, out _);
    box.Text = other.Text = "0123456789";
    var marker = box.AddMarker(1, 2);

    Assert.Throws<ArgumentException>(() => other.AddMarker(marker));
  }

  [Test]
  public void A_squiggle_paints_a_wave_under_its_text() {
    var box = Create(out var canvas, out _);
    box.ShowLineNumbers = false;
    box.Text = "int x = y;";
    box.AddMarker(8, 1).Color = Color.FromArgb(255, 0x12, 0x34, 0x56);

    var g = canvas.RaisePaint();

    var wave = g.Operations.Where(op => op.StartsWith("polyline #FF123456", StringComparison.Ordinal)).ToList();
    Assert.That(wave, Has.Count.EqualTo(1));

    // Text starts at 4 px, the headless font is 7 px per character, so 'y' spans 60..67 on the 16 px line.
    var points = wave[0].Split(' ').Skip(2).Where(p => p.Contains(',')).Select(p => p.Split(',').Select(int.Parse).ToArray()).ToList();
    Assert.Multiple(() => {
      Assert.That(points.First()[0], Is.EqualTo(4 + (8 * 7)));
      Assert.That(points.Last()[0], Is.EqualTo(4 + (9 * 7)));
      Assert.That(points.Select(p => p[1]).Distinct().Count(), Is.EqualTo(2), "a wave alternates between two heights");
      Assert.That(points.Max(p => p[1]), Is.EqualTo(15), "on the line's bottom pixel row");
    });
  }

  [Test]
  public void Each_kind_paints_its_shape_and_a_background_goes_under_the_selection() {
    var box = Create(out var canvas, out _);
    box.ShowLineNumbers = false;
    box.Text = "abcdefghij";
    box.AddMarker(0, 2, TextMarkerKind.Background).Color = Color.FromArgb(255, 1, 1, 1);
    box.AddMarker(2, 2, TextMarkerKind.Border).Color = Color.FromArgb(255, 2, 2, 2);
    box.AddMarker(4, 2, TextMarkerKind.Underline).Color = Color.FromArgb(255, 3, 3, 3);
    box.AddMarker(6, 2, TextMarkerKind.Strikethrough).Color = Color.FromArgb(255, 4, 4, 4);
    box.Select(0, 3);

    var ops = canvas.RaisePaint().Operations;

    var background = ops.FindIndex(op => op.StartsWith("fill #FF010101", StringComparison.Ordinal));
    var selection = ops.FindIndex(op => op.StartsWith("fill #" + Hex(box.Theme.SelectionBackground), StringComparison.Ordinal));
    var border = ops.FindIndex(op => op.StartsWith("rect #FF020202", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(background, Is.GreaterThanOrEqualTo(0));
      Assert.That(selection, Is.GreaterThan(background), "the selection covers a background marker");
      Assert.That(border, Is.GreaterThan(selection), "line markers stay visible over the selection");
      Assert.That(ops, Has.Some.StartsWith("line #FF030303 32,15-46,15"), "underline on the bottom row");
      Assert.That(ops, Has.Some.StartsWith("line #FF040404 46,8-60,8"), "strikethrough through the middle");
    });
  }

  private static string Hex(Color c) => $"{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  [Test]
  public void Ten_thousand_markers_repaint_only_the_visible_ones() {
    var box = Create(out var canvas, out _);
    box.Text = string.Join('\n', Enumerable.Range(0, 5000).Select(i => $"line {i}"));
    for (var line = 0; line < 5000; ++line) {
      var start = box.GetFirstCharIndexFromLine(line);
      box.AddMarker(start, 4);
      box.AddMarker(start + 5, 1, TextMarkerKind.Background);
    }

    canvas.RaisePaint();

    // 200 px / 16 px lines: 12 full lines plus the partial one below.
    Assert.That(box.MarkersPaintedForTest, Is.EqualTo(2 * 13));
    Assert.That(box.MarkerTreeForTest!.VisitsForTest, Is.LessThan(200), "the visible-range query is logarithmic, not a scan");
  }

  [Test]
  public void Ten_thousand_markers_update_in_logarithmic_time_on_an_edit() {
    var box = Create(out var canvas, out _);
    box.Text = string.Join('\n', Enumerable.Range(0, 5000).Select(i => $"line {i}"));
    for (var line = 0; line < 5000; ++line) {
      var start = box.GetFirstCharIndexFromLine(line);
      box.AddMarker(start, 4);
      box.AddMarker(start + 5, 1);
    }

    var last = box.Markers.Last();
    var before = last.StartOffset;
    box.Select(3, 0);
    canvas.RaiseKeyPress('x');

    Assert.Multiple(() => {
      Assert.That(last.StartOffset, Is.EqualTo(before + 1));
      Assert.That(box.MarkerTreeForTest!.VisitsForTest, Is.LessThan(200));
    });
  }

  [Test]
  public void Hovering_a_marker_with_a_tooltip_shows_it_after_the_delay() {
    var box = Create(out var canvas, out var backend);
    box.ShowLineNumbers = false;
    box.Text = "int x = undefined;";
    box.AddMarker(8, 9).ToolTipText = "CS0103: The name 'undefined' does not exist";

    canvas.RaiseMouseMove(4 + (10 * 7) + 3, 5);
    Assert.That(box.ToolTipShownForTest, Is.Null, "not before the hover delay");

    var timer = backend.Timers.Single();
    Assert.That(timer.StartedIntervals.Last(), Is.EqualTo(500));
    timer.FireTick();

    Assert.That(box.ToolTipShownForTest, Is.EqualTo("CS0103: The name 'undefined' does not exist"));
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    Assert.That(popup.IsShown, Is.True);

    canvas.RaiseMouseMove(4 + 3, 5); // drift away
    Assert.That(box.ToolTipShownForTest, Is.Null);
  }

  [Test]
  public void Hovering_plain_text_shows_nothing_and_a_key_closes_a_tip() {
    var box = Create(out var canvas, out var backend);
    box.ShowLineNumbers = false;
    box.Text = "abc def";
    box.AddMarker(4, 3).ToolTipText = "tip";

    canvas.RaiseMouseMove(4 + 3, 5);
    backend.Timers.Single().FireTick();
    Assert.That(box.ToolTipShownForTest, Is.Null);

    canvas.RaiseMouseMove(4 + (5 * 7), 5);
    backend.Timers.Single().FireTick();
    Assert.That(box.ToolTipShownForTest, Is.EqualTo("tip"));

    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(box.ToolTipShownForTest, Is.Null);
  }

  [Test]
  public void Mouse_hover_offset_reports_the_character_and_can_show_its_own_tip() {
    var box = Create(out var canvas, out var backend);
    box.ShowLineNumbers = false;
    box.Text = "first\nsecond";
    box.AddMarker(6, 6).ToolTipText = "marker tip";
    var offsets = new List<int>();
    box.MouseHoverOffset += (_, e) => {
      offsets.Add(e.Offset);
      box.ShowToolTip($"quick info at {e.Offset}");
    };

    canvas.RaiseMouseMove(4 + (2 * 7) + 1, 16 + 5); // the 'c' of "second"
    backend.Timers.Single().FireTick();

    Assert.Multiple(() => {
      Assert.That(offsets, Is.EqualTo(new[] { 8 }));
      Assert.That(box.ToolTipShownForTest, Is.EqualTo("quick info at 8"), "the handler's content wins over the marker's");
    });
  }

  [Test]
  public void Gutter_markers_stay_with_their_line() {
    var box = Create(out var canvas, out _);
    box.Text = "a\nb\nc\nd";
    var breakpoint = box.AddGutterMarker(2, GutterMarkerKind.Breakpoint);

    box.Select(0, 0);
    canvas.RaiseKeyDown(Keys.Enter);
    Assert.That(breakpoint.Line, Is.EqualTo(3), "a line inserted above pushes it down");

    box.Select(box.GetFirstCharIndexFromLine(3), 0);
    canvas.RaiseKeyDown(Keys.Enter);
    Assert.That(breakpoint.Line, Is.EqualTo(4), "Enter at the start of its line carries it down with the text");

    box.Select(0, box.GetFirstCharIndexFromLine(2));
    box.SelectedText = string.Empty;
    Assert.That(breakpoint.Line, Is.EqualTo(2));
    Assert.That(box.GetGutterMarkers(2), Is.EqualTo(new[] { breakpoint }));
  }

  [Test]
  public void The_marker_margin_appears_with_gutter_markers_and_paints_their_glyphs() {
    var box = Create(out var canvas, out _);
    box.Text = "a\nb";
    var textLeftBefore = box.GetPositionFromCharIndex(0).X;

    var marker = box.AddGutterMarker(1, GutterMarkerKind.Error);
    var textLeftAfter = box.GetPositionFromCharIndex(0).X;
    var ops = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(textLeftAfter - textLeftBefore, Is.EqualTo(16), "a line-high margin opens left of the numbers");
      Assert.That(ops, Has.Some.StartsWith("fillellipse #FFE81123"), "the error glyph");
    });

    box.RemoveGutterMarker(marker);
    Assert.That(box.GetPositionFromCharIndex(0).X, Is.EqualTo(textLeftBefore), "and closes when the last one goes");

    box.ShowMarkerMargin = true;
    Assert.That(box.GetPositionFromCharIndex(0).X, Is.EqualTo(textLeftAfter), "unless it is pinned open");
  }

  [Test]
  public void Clicking_the_marker_margin_raises_gutter_marker_click_without_moving_the_caret() {
    var box = Create(out var canvas, out _);
    box.ShowMarkerMargin = true;
    box.Text = "a\nb\nc";
    var bookmark = box.AddGutterMarker(1, GutterMarkerKind.Bookmark);
    var clicks = new List<GutterMarkerClickEventArgs>();
    box.GutterMarkerClick += (_, e) => clicks.Add(e);

    canvas.RaiseMouseDown(5, 16 + 5);
    canvas.RaiseMouseDown(5, 32 + 5, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(clicks.Select(c => c.Line), Is.EqualTo(new[] { 1, 2 }));
      Assert.That(clicks[0].Markers, Is.EqualTo(new[] { bookmark }));
      Assert.That(clicks[1].Markers, Is.Empty);
      Assert.That(clicks[1].Button, Is.EqualTo(MouseButtons.Right));
      Assert.That(box.CaretLine, Is.Zero);
    });
  }

  [Test]
  public void Hovering_a_gutter_marker_shows_its_tip() {
    var box = Create(out var canvas, out var backend);
    box.Text = "a\nb";
    box.AddGutterMarker(1, GutterMarkerKind.Warning).ToolTipText = "unused variable";

    canvas.RaiseMouseMove(5, 16 + 5);
    backend.Timers.Single().FireTick();

    Assert.That(box.ToolTipShownForTest, Is.EqualTo("unused variable"));
  }

  [Test]
  public void Get_char_index_from_position_maps_back_from_get_position() {
    var box = Create(out _, out _);
    box.Text = "alpha\nbeta";

    var point = box.GetPositionFromCharIndex(8);

    Assert.That(box.GetCharIndexFromPosition(point), Is.EqualTo(8));
  }
}
