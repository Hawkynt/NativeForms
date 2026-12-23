using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A tool, menu or status strip docked without a height used to stay 0 px tall and show nothing.
/// Each now starts at its Windows Forms <see cref="Control.DefaultSize"/> and, once realized, grows
/// to the height its items need (headless text line: 16 px).
/// </summary>
[TestFixture]
internal sealed class StripHeightTests {
  private static T Docked<T>(T strip, DockStyle dock = DockStyle.Top) where T : Control {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var panel = new Panel { Dock = DockStyle.Fill };
    strip.Dock = dock;
    panel.Controls.Add(strip);
    form.Controls.Add(panel);
    Application.Run(form, new HeadlessBackend());
    return strip;
  }

  private static ToolStrip Tools() {
    var strip = new ToolStrip();
    strip.Items.Add(new ToolStripButton("Run"));
    strip.Items.Add(new ToolStripButton("Stop"));
    return strip;
  }

#if NET11_0_OR_GREATER
  // Drives the gallery application, which, like every application here, targets the newest .NET only.
  [Test]
  public void Gallery_chrome_honours_strip_growth_and_resizing() {
    var window = new Form { Size = new Size(1320, 720) };
    var menu = new MenuStrip();
    var tools = new ToolStrip();
    var tabs = new TabControl();
    var status = new StatusStrip();
    Demo.MainForm.AttachChrome(window, menu, tools, tabs, status);
    status.Height = 25;
    Assert.That(status.Bounds.Bottom, Is.EqualTo(window.Height));
    Assert.That(tabs.Bounds.Bottom, Is.EqualTo(status.Top));
    menu.Height = 30;
    tools.Height = 33;
    window.Size = new(960, 600);
    Assert.Multiple(() => {
      Assert.That(menu.Bounds, Is.EqualTo(new Rectangle(0, 0, 960, 30)));
      Assert.That(tools.Bounds, Is.EqualTo(new Rectangle(0, 30, 960, 33)));
      Assert.That(tabs.Bounds, Is.EqualTo(new Rectangle(0, 63, 960, 512)));
      Assert.That(status.Bounds, Is.EqualTo(new Rectangle(0, 575, 960, 25)));
    });
  }
#endif

  [Test]
  public void Strips_start_at_their_Windows_Forms_default_sizes() {
    Assert.Multiple(() => {
      Assert.That(new ToolStrip().Size, Is.EqualTo(new Size(100, 25)));
      Assert.That(new MenuStrip().Size, Is.EqualTo(new Size(200, 24)));
      Assert.That(new StatusStrip().Size, Is.EqualTo(new Size(200, 22)));
    });
  }

  [Test]
  public void A_tool_strip_docked_top_sizes_to_its_items() {
    var strip = Docked(Tools());

    Assert.That(strip.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, 25)));
  }

  [Test]
  public void A_menu_strip_docked_top_sizes_to_its_text_line()
      => Assert.That(Docked(new MenuStrip()).Height, Is.EqualTo(24));

  [Test]
  public void A_status_strip_docked_bottom_sizes_to_its_panels()
      => Assert.That(Docked(new StatusStrip(), DockStyle.Bottom).Height, Is.EqualTo(22));

  [TestCase(0)]
  [TestCase(1)]
  [TestCase(24)]
  public void A_tool_strip_shorter_than_its_items_grows(int height) {
    var strip = Tools();
    strip.Height = height;

    Assert.That(Docked(strip).Height, Is.EqualTo(25));
  }

  [TestCase(25)]
  [TestCase(40)]
  public void A_taller_tool_strip_keeps_its_height(int height) {
    var strip = Tools();
    strip.Height = height;

    Assert.That(Docked(strip).Height, Is.EqualTo(height));
  }

  [Test]
  public void An_unrealized_strip_set_to_zero_stays_zero_until_shown() {
    var strip = new ToolStrip { Height = 0 };

    Assert.That(strip.Height, Is.Zero);
  }
}
