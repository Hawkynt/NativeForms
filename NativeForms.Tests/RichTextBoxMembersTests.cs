using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #444: the RichTextBox members WinForms forms use — scroll bars, word selection, bullet indent, drag and drop,
/// the right margin, the selection margin, protected text — and the events the widget reports back.
/// </summary>
[TestFixture]
internal sealed class RichTextBoxMembersTests {
  private static HeadlessRichTextBoxPeer Realize(RichTextBox box) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessRichTextBoxPeer>().Single();
  }

  [Test]
  public void The_defaults_are_those_of_WinForms() {
    var box = new RichTextBox();

    Assert.Multiple(() => {
      Assert.That(box.ScrollBars, Is.EqualTo(RichTextBoxScrollBars.Both));
      Assert.That((box.AutoWordSelection, box.EnableAutoDragDrop, box.ShowSelectionMargin), Is.EqualTo((false, false, false)));
      Assert.That((box.BulletIndent, box.RightMargin), Is.EqualTo((0, 0)));
    });
  }

  [Test]
  public void Both_scroll_bars_show_while_needed_and_the_forced_ones_always() {
    var box = new RichTextBox();
    var peer = Realize(box);
    Assert.That((peer.ScrollBars, peer.ScrollBarsForced), Is.EqualTo((ScrollBars.Both, false)));

    box.ScrollBars = RichTextBoxScrollBars.ForcedVertical;
    Assert.That((peer.ScrollBars, peer.ScrollBarsForced), Is.EqualTo((ScrollBars.Vertical, true)));

    box.ScrollBars = RichTextBoxScrollBars.None;
    Assert.That((peer.ScrollBars, peer.ScrollBarsForced), Is.EqualTo((ScrollBars.None, false)));
    Assert.Throws<ArgumentOutOfRangeException>(() => box.ScrollBars = (RichTextBoxScrollBars)4);
  }

  [Test]
  public void The_view_settings_buffer_into_the_widget_and_follow_it_live() {
    var box = new RichTextBox { AutoWordSelection = true, BulletIndent = 12, RightMargin = 300, ShowSelectionMargin = true, EnableAutoDragDrop = true };
    var peer = Realize(box);
    Assert.Multiple(() => {
      Assert.That((peer.AutoWordSelection, peer.BulletIndent, peer.RightMargin, peer.ShowSelectionMargin, peer.EnableAutoDragDrop),
          Is.EqualTo((true, 12, 300, true, (bool?)true)));
    });

    box.RightMargin = -5;
    box.EnableAutoDragDrop = false;
    Assert.That((box.RightMargin, peer.RightMargin, peer.EnableAutoDragDrop), Is.EqualTo((0, 0, (bool?)false)));
  }

  [Test]
  public void A_plain_box_sends_drag_and_drop_off_and_nothing_else() {
    var peer = Realize(new RichTextBox());

    Assert.Multiple(() => {
      Assert.That(peer.EnableAutoDragDrop, Is.False, "WinForms' default, which the platforms do not share");
      Assert.That(peer.RichCalls, Has.None.StartsWith("autoWordSelection").And.None.StartsWith("rightMargin").And.None.StartsWith("bulletIndent"));
    });
  }

  [Test]
  public void SelectionProtected_marks_the_current_selection() {
    var box = new RichTextBox { Text = "keep this" };
    var peer = Realize(box);
    box.Select(0, 4);

    box.SelectionProtected = true;

    Assert.That(peer.RichCalls, Does.Contain("protected=True@0,4"));
  }

  [Test]
  public void The_widget_events_reach_the_box() {
    var box = new RichTextBox();
    var peer = Realize(box);
    var log = new List<string>();
    box.SelectionChanged += (_, _) => log.Add("selection");
    box.HScroll += (_, _) => log.Add("h");
    box.VScroll += (_, _) => log.Add("v");
    box.Protected += (_, _) => log.Add("protected");
    box.ContentsResized += (_, e) => log.Add($"resized {e.NewRectangle.Width}x{e.NewRectangle.Height}");

    peer.FireSelectionChanged();
    peer.FireHScroll();
    peer.FireVScroll();
    peer.FireProtected();
    peer.FireContentsResized(new Rectangle(0, 0, 200, 64));

    Assert.That(log, Is.EqualTo(new[] { "selection", "h", "v", "protected", "resized 200x64" }));
  }

  [Test]
  public void An_unrealized_box_drops_its_widget_events() {
    var box = new RichTextBox();
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    var peer = backend.Created.OfType<HeadlessRichTextBoxPeer>().Single();
    var raised = 0;
    box.SelectionChanged += (_, _) => ++raised;

    form.Controls.Remove(box);
    peer.FireSelectionChanged();

    Assert.That(raised, Is.Zero);
  }
}
