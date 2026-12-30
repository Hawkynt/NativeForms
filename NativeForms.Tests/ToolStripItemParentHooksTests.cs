using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The notifications an item hears from its strip (#761): <c>OnParentEnabledChanged</c>,
/// <c>OnParentBackColorChanged</c>, <c>OnParentForeColorChanged</c>, <c>OnParentRightToLeftChanged</c>,
/// <c>OnOwnerFontChanged</c> and <c>OnFontChanged</c>, and the item's <c>Renderer</c>.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemParentHooksTests {
  private sealed class ListeningItem : ToolStripButton {
    public List<string> Heard { get; } = [];
    public ToolStripRenderer SeenRenderer => this.Renderer;
    protected override void OnParentEnabledChanged(EventArgs e) { this.Heard.Add("enabled"); base.OnParentEnabledChanged(e); }
    protected override void OnParentBackColorChanged(EventArgs e) { this.Heard.Add("back"); base.OnParentBackColorChanged(e); }
    protected override void OnParentForeColorChanged(EventArgs e) { this.Heard.Add("fore"); base.OnParentForeColorChanged(e); }
    protected override void OnParentRightToLeftChanged(EventArgs e) { this.Heard.Add("rtl"); base.OnParentRightToLeftChanged(e); }
    protected override void OnOwnerFontChanged(EventArgs e) { this.Heard.Add("owner font"); base.OnOwnerFontChanged(e); }
    protected override void OnFontChanged(EventArgs e) => this.Heard.Add("font");
  }

  [Test]
  public void A_strip_change_reaches_every_item() {
    var strip = new ToolStrip();
    var item = new ListeningItem();
    strip.Items.Add(item);

    strip.Enabled = false;
    strip.BackColor = Color.Red;
    strip.ForeColor = Color.Blue;
    strip.RightToLeft = RightToLeft.Yes;
    strip.Font = new Font("Serif", 12);

    Assert.That(item.Heard, Is.EqualTo(new[] { "enabled", "back", "fore", "rtl", "owner font", "font" }));
  }

  [Test]
  public void An_inherited_setting_raises_the_item_event_an_own_one_does_not() {
    var strip = new ToolStrip();
    var inheriting = new ToolStripButton("a");
    var own = new ToolStripButton("b") { BackColor = Color.Green, RightToLeft = RightToLeft.No };
    strip.Items.Add(inheriting);
    strip.Items.Add(own);
    var raised = new List<string>();
    inheriting.BackColorChanged += (_, _) => raised.Add("a back");
    inheriting.RightToLeftChanged += (_, _) => raised.Add("a rtl");
    inheriting.EnabledChanged += (_, _) => raised.Add("a enabled");
    own.BackColorChanged += (_, _) => raised.Add("b back");
    own.RightToLeftChanged += (_, _) => raised.Add("b rtl");

    strip.BackColor = Color.Red;
    strip.RightToLeft = RightToLeft.Yes;
    strip.Enabled = false;

    Assert.That(raised, Is.EqualTo(new[] { "a back", "a rtl", "a enabled" }));
  }

  [Test]
  public void Setting_the_item_font_calls_OnFontChanged() {
    var item = new ListeningItem();

    item.Font = new Font("Serif", 9);

    Assert.That(item.Heard, Is.EqualTo(new[] { "font" }));
  }

  private sealed class OwnRenderer : ToolStripRenderer;

  [Test]
  public void Renderer_is_the_strip_renderer_or_the_manager_one_off_a_strip() {
    var item = new ListeningItem();
    var detached = item.SeenRenderer;
    var renderer = new OwnRenderer();
    var strip = new ToolStrip { Renderer = renderer };
    strip.Items.Add(item);

    Assert.Multiple(() => {
      Assert.That(detached, Is.SameAs(ToolStripManager.Renderer));
      Assert.That(item.SeenRenderer, Is.SameAs(renderer));
    });
  }
}
