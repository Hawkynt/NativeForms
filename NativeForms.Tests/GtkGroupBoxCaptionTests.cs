using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1130: the caption of a real <c>GtkFrame</c> shows the letter a <see cref="GroupBox"/> marks as GTK's own mnemonic,
/// without the ampersand and with an underscore left alone. Without a display the fixture is ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkGroupBoxCaptionTests {
  [Test]
  public void Given_a_marked_caption_When_the_frame_shows_it_Then_the_letter_is_the_mnemonic([Values] bool later) {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    const string text = "Pens && my_&Ink";
    var form = new Form { ClientSize = new(240, 200) };
    var group = new GroupBox { Bounds = new(10, 10, 200, 120), Text = later ? "" : text };
    form.Controls.Add(group);

    string? shown = null;
    uint key = 0;
    var timer = new Timer { Interval = 50 };
    timer.Tick += (_, _) => {
      timer.Stop();
      group.Text = text;
      var children = gtk_container_get_children(((GtkControlPeer)group.Peer!).WidgetHandle);
      var label = gtk_frame_get_label_widget(g_list_nth_data(children, 0));
      g_list_free(children);
      shown = Marshal.PtrToStringUTF8(gtk_label_get_text(label));
      key = gtk_label_get_mnemonic_keyval(label);
      form.Close();
    };
    timer.Start();
    Application.Run(form, new GtkBackend());

    Assert.Multiple(() => {
      Assert.That(shown, Is.EqualTo("Pens & my_Ink"));
      Assert.That((char)key, Is.EqualTo('i'));
    });
  }

  private const string Gtk = "libgtk-3.so.0";
  private const string GLib = "libglib-2.0.so.0";

  [LibraryImport(Gtk)] private static partial nint gtk_container_get_children(nint container);
  [LibraryImport(Gtk)] private static partial nint gtk_frame_get_label_widget(nint frame);
  [LibraryImport(Gtk)] private static partial nint gtk_label_get_text(nint label);
  [LibraryImport(Gtk)] private static partial uint gtk_label_get_mnemonic_keyval(nint label);
  [LibraryImport(GLib)] private static partial nint g_list_nth_data(nint list, uint n);
  [LibraryImport(GLib)] private static partial void g_list_free(nint list);
}
