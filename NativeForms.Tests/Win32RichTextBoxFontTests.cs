using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>A rich text without a font of its own shows in the box's font on Win32 (#489).</summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32RichTextBoxFontTests {
  [Test]
  public void Given_rtf_that_names_no_font_then_the_text_has_the_font_of_the_box() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Reads the format back from a real rich edit.");

    using var surface = new Win32PopupPeer(0) { LightDismiss = false };
    surface.ShowAt(new Point(100, 100), new Size(200, 100));
    var box = new Win32Backend().CreateRichTextBox();
    box.SetFont(new Font("Courier New", 10));
    box.SetRtf(@"{\rtf1\ansi\deff0{\fonttbl{\f0\fnil;}}\pard\ql plain {\b bold}}");
    surface.AddChild(box);
    box.SetBounds(new Rectangle(0, 0, 180, 80));
    box.SetSelection(0, 3);

    var format = box.GetSelectionCharFormat();

    Assert.That((format.FontFamily, format.FontSize), Is.EqualTo(("Courier New", 10f)));
  }
}
