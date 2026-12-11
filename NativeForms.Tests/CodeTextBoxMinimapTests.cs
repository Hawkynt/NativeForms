using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> minimap: a strip at the right edge drawn from an off-screen bitmap that is
/// refreshed per changed line, a viewport to click or drag, and ticks for markers.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxMinimapTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, int height = 300) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, height) };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  private static string Lines(int count) => string.Join('\n', Enumerable.Range(1, count).Select(n => $"line {n};"));

  [Test]
  public void A_click_at_half_the_minimap_height_scrolls_to_the_middle_of_the_document() {
    var box = Create(out var canvas);
    box.ShowMinimap = true;
    box.Text = Lines(100); // 100 lines at 2 px: the strip's content is 200 px tall
    canvas.RaisePaint();

    canvas.RaiseMouseDown(400 - 1 - 45, 1 + 100);
    canvas.RaiseMouseUp(400 - 1 - 45, 1 + 100);

    var visible = 300 / 16;
    var top = box.GetLineFromCharIndex(box.GetCharIndexFromPosition(new(40, 2)));
    Assert.That(top + (visible / 2), Is.InRange(49, 51), "line 50 is centred");
  }

  [Test]
  public void An_edit_on_one_line_redraws_only_that_lines_band() {
    var box = Create(out var canvas);
    box.ShowMinimap = true;
    box.Text = Lines(50);
    canvas.RaisePaint();
    var redrawn = box.MinimapRedrawnForTest;
    Assert.That(redrawn, Has.Count.EqualTo(50), "the first paint draws every line");

    box.Select(box.GetFirstCharIndexFromLine(7), 0);
    canvas.RaiseKeyPress('x');
    canvas.RaisePaint();

    Assert.That(box.MinimapRedrawnForTest, Is.EqualTo(new[] { 7 }));

    canvas.RaisePaint();
    Assert.That(box.MinimapRedrawnForTest, Is.Empty, "a repaint without edits redraws nothing");
  }

  [Test]
  public void A_new_line_redraws_every_band() {
    var box = Create(out var canvas);
    box.ShowMinimap = true;
    box.Text = Lines(20);
    canvas.RaisePaint();

    box.Select(0, 0);
    canvas.RaiseKeyDown(Keys.Enter);
    canvas.RaisePaint();

    Assert.That(box.MinimapRedrawnForTest, Has.Count.EqualTo(21), "the bands moved");
  }

  [Test]
  public void Dragging_the_viewport_scrolls_with_the_pointer() {
    var box = Create(out var canvas);
    box.ShowMinimap = true;
    box.Text = Lines(100);
    canvas.RaisePaint();
    var x = 400 - 1 - 45;

    canvas.RaiseMouseDown(x, 1 + 5); // inside the viewport at the top
    canvas.RaiseMouseMove(x, 1 + 5 + 40); // 40 px = 20 lines down
    canvas.RaiseMouseUp(x, 1 + 45);

    var top = box.GetLineFromCharIndex(box.GetCharIndexFromPosition(new(40, 2)));
    Assert.That(top, Is.EqualTo(20));
  }

  [Test]
  public void Markers_show_as_ticks_at_the_minimaps_edge() {
    var box = Create(out var canvas);
    box.ShowMinimap = true;
    box.Text = Lines(100);
    box.AddMarker(box.GetFirstCharIndexFromLine(30), 4);

    var g = canvas.RaisePaint();

    // A squiggle's tick: red, 4 px wide at the right edge, at line 30's band (y = 1 + 60).
    Assert.That(g.Operations, Has.Member($"fill #FFE51400 {400 - 1 - 4},{1 + 60},4,2"));
  }

  [Test]
  public void The_minimap_is_drawn_from_a_bitmap_and_off_by_default() {
    var box = Create(out var canvas);
    box.Text = Lines(10);
    Assert.That(box.ShowMinimap, Is.False);

    box.ShowMinimap = true;
    var g = canvas.RaisePaint();

    Assert.That(g.DrawnImages, Has.Count.EqualTo(1));
  }
}
