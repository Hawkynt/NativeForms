using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>Split-button events and arrow widths, and the drop-down button's hidden arrow (#461).</summary>
[TestFixture]
internal sealed class ToolStripSplitButtonTests {
  private static ToolStrip CreateStrip(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, params ToolStripItem[] items) {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 28) };
    strip.Items.AddRange(items);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return strip;
  }

  private static ToolStripSplitButton CreateSplit(out ToolStripMenuItem variant) {
    var split = new ToolStripSplitButton("Split"); // width 8 + 35 + 12 = 55; arrow zone x >= 43
    variant = new ToolStripMenuItem("Variant");
    split.DropDownItems.Add(variant);
    return split;
  }

  [Test]
  public void The_main_zone_raises_ButtonClick_and_the_arrow_only_opens_the_drop_down() {
    var split = CreateSplit(out _);
    CreateStrip(out var canvas, out var backend, split);
    var buttonClicks = 0;
    var clicks = 0;
    split.ButtonClick += (_, _) => ++buttonClicks;
    split.Click += (_, _) => ++clicks;

    canvas.RaiseMouseDown(10, 5);
    canvas.RaiseMouseUp(10, 5);
    var afterMain = (buttonClicks, clicks, popups: backend.Created.OfType<HeadlessPopupPeer>().Count());

    canvas.RaiseMouseDown(48, 5);
    canvas.RaiseMouseUp(48, 5);

    Assert.Multiple(() => {
      Assert.That(afterMain, Is.EqualTo((1, 1, 0)), "the main zone clicks and opens nothing");
      Assert.That(buttonClicks, Is.EqualTo(1), "the arrow zone does not click the button");
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().IsShown, Is.True);
    });
  }

  [Test]
  public void DefaultItem_runs_on_the_main_zone_and_reports_its_changes() {
    var split = CreateSplit(out var variant);
    CreateStrip(out var canvas, out _, split);
    var changes = 0;
    var variantClicks = 0;
    split.DefaultItemChanged += (_, _) => ++changes;
    variant.Click += (_, _) => ++variantClicks;

    split.DefaultItem = variant;
    split.DefaultItem = variant;
    canvas.RaiseMouseDown(10, 5);
    canvas.RaiseMouseUp(10, 5);

    Assert.Multiple(() => {
      Assert.That(changes, Is.EqualTo(1));
      Assert.That(variantClicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_quick_second_click_is_a_ButtonDoubleClick_when_someone_listens() {
    var split = CreateSplit(out _);
    CreateStrip(out var canvas, out _, split);
    var buttonClicks = 0;
    var doubleClicks = 0;
    split.ButtonClick += (_, _) => ++buttonClicks;
    split.ButtonDoubleClick += (_, _) => ++doubleClicks;

    for (var i = 0; i < 2; ++i) {
      canvas.RaiseMouseDown(10, 5);
      canvas.RaiseMouseUp(10, 5);
    }

    Assert.Multiple(() => {
      Assert.That(buttonClicks, Is.EqualTo(1));
      Assert.That(doubleClicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void Without_a_double_click_handler_two_quick_clicks_are_two_clicks() {
    var split = CreateSplit(out _);
    CreateStrip(out var canvas, out _, split);
    var buttonClicks = 0;
    split.ButtonClick += (_, _) => ++buttonClicks;

    for (var i = 0; i < 2; ++i) {
      canvas.RaiseMouseDown(10, 5);
      canvas.RaiseMouseUp(10, 5);
    }

    Assert.That(buttonClicks, Is.EqualTo(2));
  }

  [Test]
  public void DropDownButtonWidth_sizes_the_arrow_zone() {
    var split = CreateSplit(out _);
    split.DropDownButtonWidth = 20; // width 8 + 35 + 20 = 63; arrow zone x >= 43
    var strip = CreateStrip(out var canvas, out var backend, split);
    var buttonClicks = 0;
    split.ButtonClick += (_, _) => ++buttonClicks;

    var width = strip.MeasureItemWidth(0);
    var g = canvas.RaisePaint();
    canvas.RaiseMouseDown(45, 5);

    Assert.Multiple(() => {
      Assert.That(width, Is.EqualTo(63));
      Assert.That(g.Operations, Does.Contain("line #FFC8C8C8 43,3-43,24"), "the zone divider");
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().IsShown, Is.True, "x = 45 is in the wider zone");
      Assert.That(buttonClicks, Is.Zero);
    });
  }

  [Test]
  public void A_drop_down_button_without_its_arrow_is_as_wide_as_its_caption_and_still_opens() {
    var menu = new ToolStripDropDownButton("Menu") { ShowDropDownArrow = false }; // 8 + 28
    menu.DropDownItems.Add(new ToolStripMenuItem("First"));
    var strip = CreateStrip(out var canvas, out var backend, menu);

    var width = strip.MeasureItemWidth(0);
    var g = canvas.RaisePaint();
    canvas.RaiseMouseDown(5, 5);

    Assert.Multiple(() => {
      Assert.That(width, Is.EqualTo(36));
      Assert.That(g.Operations, Has.None.StartsWith("fill #FF1A1A1A"), "no arrow glyph");
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().IsShown, Is.True);
    });
  }
}
