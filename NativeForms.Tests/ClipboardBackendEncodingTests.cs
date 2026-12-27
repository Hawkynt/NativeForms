using System.Text;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// How each backend writes the parts of a clipboard content (#764): Win32's <c>DROPFILES</c> block and terminated text
/// formats, GTK's MIME targets and <c>x-special/gnome-copied-files</c>, Cocoa's pasteboard types. Pure encoding, so it
/// runs on every machine.
/// </summary>
[TestFixture]
internal sealed class ClipboardBackendEncodingTests {
  [Test]
  public void Given_paths_when_encoded_for_CF_HDROP_then_a_wide_DROPFILES_block_with_double_terminated_paths() {
    var block = Win32Clipboard.EncodeDropFiles([@"C:\a.txt", @"C:\dir\b"]);

    Assert.Multiple(() => {
      Assert.That(BitConverter.ToInt32(block, 0), Is.EqualTo(20), "pFiles");
      Assert.That(BitConverter.ToInt32(block, 4), Is.Zero, "pt.x");
      Assert.That(BitConverter.ToInt32(block, 8), Is.Zero, "pt.y");
      Assert.That(BitConverter.ToInt32(block, 12), Is.Zero, "fNC");
      Assert.That(BitConverter.ToInt32(block, 16), Is.EqualTo(1), "fWide");
      Assert.That(Encoding.Unicode.GetString(block, 20, block.Length - 20), Is.EqualTo("C:\\a.txt\0C:\\dir\\b\0\0"));
    });
  }

  [Test]
  public void Given_a_text_format_when_written_on_Win32_then_it_is_terminated_and_reading_stops_at_the_terminator() {
    var rtf = Encoding.UTF8.GetBytes(@"{\rtf1}");
    var written = Win32Clipboard.Prepare(DataFormats.Rtf, rtf);
    byte[] padded = [.. written, 0x55, 0x66]; // GlobalSize rounds the block up

    Assert.Multiple(() => {
      Assert.That(written, Is.EqualTo((byte[])[.. rtf, 0]));
      Assert.That(Win32Clipboard.Trim(DataFormats.Rtf, padded), Is.EqualTo(rtf));
      Assert.That(Win32Clipboard.Prepare("Custom", [1, 2]), Is.EqualTo(new byte[] { 1, 2 }), "other formats stay as they are");
      Assert.That(Win32Clipboard.Trim("Custom", [1, 0, 2]), Is.EqualTo(new byte[] { 1, 0, 2 }));
    });
  }

  [Test]
  public void Given_DataFormats_names_when_mapped_then_GTK_and_Cocoa_use_the_platform_types() {
    Assert.Multiple(() => {
      Assert.That(GtkClipboard.TargetOf(DataFormats.Rtf), Is.EqualTo("text/rtf"));
      Assert.That(GtkClipboard.TargetOf(DataFormats.Html), Is.EqualTo("text/html"));
      Assert.That(GtkClipboard.TargetOf(DataFormats.CommaSeparatedValue), Is.EqualTo("text/csv"));
      Assert.That(GtkClipboard.TargetOf(DataFormats.WaveAudio), Is.EqualTo("audio/x-wav"));
      Assert.That(GtkClipboard.TargetOf("Custom"), Is.EqualTo("Custom"));
      Assert.That(CocoaClipboard.TypeOf(DataFormats.Rtf), Is.EqualTo("public.rtf"));
      Assert.That(CocoaClipboard.TypeOf(DataFormats.Html), Is.EqualTo("public.html"));
      Assert.That(CocoaClipboard.TypeOf(DataFormats.CommaSeparatedValue), Is.EqualTo("public.comma-separated-values-text"));
      Assert.That(CocoaClipboard.TypeOf(DataFormats.WaveAudio), Is.EqualTo("com.microsoft.waveform-audio"));
      Assert.That(CocoaClipboard.TypeOf("Custom"), Is.EqualTo("Custom"));
    });
  }

  [Test]
  public void Given_files_when_offered_to_GNOME_file_managers_then_copy_and_one_file_URI_per_line() {
    var payload = GtkClipboard.GnomeFiles(["/home/a b.txt", "/tmp/c"]);

    Assert.That(Encoding.UTF8.GetString(payload), Is.EqualTo("copy\nfile:///home/a%20b.txt\nfile:///tmp/c"));
  }
}
