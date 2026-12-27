using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The strip queries converted WinForms code calls (#761): <see cref="ToolStripBase.GetItemAt(int, int)"/>,
/// <see cref="ToolStripBase.GetNextItem"/>, <see cref="ToolStrip.DisplayedItems"/>,
/// <see cref="ToolStrip.GripDisplayStyle"/>, <see cref="ToolStrip.IsCurrentlyDragging"/>,
/// <see cref="ToolStripBase.IsDropDown"/> and an overridable <c>DefaultGripMargin</c>.
/// </summary>
[TestFixture]
internal sealed class ToolStripQueryMembersTests {
  private static T Realize<T>(T strip) where T : Control {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    form.RealizeWindow(new HeadlessBackend());
    return strip;
  }

  [Test]
  public void GetItemAt_finds_the_item_under_a_point_on_a_tool_strip_and_a_menu_bar() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    var first = new ToolStripButton("One");
    var second = new ToolStripButton("Two");
    strip.Items.Add(first);
    strip.Items.Add(second);
    Realize(strip);
    var bar = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    var file = new ToolStripMenuItem("File");
    var edit = new ToolStripMenuItem("Edit");
    bar.Items.Add(file);
    bar.Items.Add(edit);
    Realize(bar);
    var slot = second.Bounds;

    Assert.Multiple(() => {
      Assert.That(strip.GetItemAt(slot.X + 1, slot.Y + 1), Is.SameAs(second));
      Assert.That(strip.GetItemAt(new Point(299, 24)), Is.Null);
      Assert.That(bar.GetItemAt(edit.Bounds.X + 1, 5), Is.SameAs(edit));
      Assert.That(file.Bounds.Right, Is.EqualTo(edit.Bounds.X), "menu bar items sit side by side");
    });
  }

  [Test]
  public void GetNextItem_walks_the_items_both_ways_wrapping_and_skipping_separators() {
    var strip = new ToolStrip();
    var a = new ToolStripButton("a");
    var b = new ToolStripButton("b") { Available = false };
    var c = new ToolStripButton("c");
    strip.Items.Add(a);
    strip.Items.Add(new ToolStripSeparator());
    strip.Items.Add(b);
    strip.Items.Add(c);

    Assert.Multiple(() => {
      Assert.That(strip.GetNextItem(a, ArrowDirection.Right), Is.SameAs(c));
      Assert.That(strip.GetNextItem(c, ArrowDirection.Down), Is.SameAs(a), "wraps");
      Assert.That(strip.GetNextItem(a, ArrowDirection.Left), Is.SameAs(c), "wraps backwards");
      Assert.That(strip.GetNextItem(null, ArrowDirection.Right), Is.SameAs(a));
      Assert.That(strip.GetNextItem(null, ArrowDirection.Up), Is.SameAs(c));
      Assert.That(new ToolStrip().GetNextItem(null, ArrowDirection.Right), Is.Null);
      Assert.Throws<ArgumentOutOfRangeException>(() => strip.GetNextItem(a, (ArrowDirection)99));
    });
  }

  [Test]
  public void DisplayedItems_leaves_out_the_overflowed_and_hidden_items() {
    var strip = new ToolStrip { Bounds = new(0, 0, 80, 25), AutoSize = false };
    var shown = new ToolStripButton("A");
    var hidden = new ToolStripButton("B") { Available = false };
    strip.Items.Add(shown);
    strip.Items.Add(hidden);
    for (var i = 0; i < 8; ++i)
      strip.Items.Add(new ToolStripButton("Overflowing " + i));
    Realize(strip);

    var displayed = strip.DisplayedItems;

    Assert.Multiple(() => {
      Assert.That(displayed, Does.Contain(shown));
      Assert.That(displayed, Does.Not.Contain(hidden));
      Assert.That(displayed.Count, Is.LessThan(strip.Items.Count - 1));
    });
  }

  [Test]
  public void GripDisplayStyle_runs_across_the_strip() {
    var horizontal = new ToolStrip();
    var vertical = new ToolStrip { LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow };

    Assert.Multiple(() => {
      Assert.That(horizontal.GripDisplayStyle, Is.EqualTo(ToolStripGripDisplayStyle.Vertical));
      Assert.That(vertical.GripDisplayStyle, Is.EqualTo(ToolStripGripDisplayStyle.Horizontal));
      Assert.That(horizontal.IsCurrentlyDragging, Is.False);
      Assert.That(horizontal.IsDropDown, Is.False);
    });
  }

  private sealed class WideGripStrip : ToolStrip {
    protected override Padding DefaultGripMargin => new(6);
  }

  [Test]
  public void DefaultGripMargin_is_the_margin_until_one_is_set() {
    var strip = new WideGripStrip();

    var before = strip.GripMargin;
    strip.GripMargin = new(1);

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(new Padding(6)));
      Assert.That(new ToolStrip().GripMargin, Is.EqualTo(new Padding(2)));
      Assert.That(strip.GripMargin, Is.EqualTo(new Padding(1)));
    });
  }
}
