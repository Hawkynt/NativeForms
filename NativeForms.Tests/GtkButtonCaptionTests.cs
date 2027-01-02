using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1247: GTK builds the label inside a button anew whenever the button's text, image or image position changes. The
/// caption has to end in an ellipsis after each of them, as it does when the form shows. Read from the real widget's
/// Pango layout; without a display the fixture is ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkButtonCaptionTests {
  private const string _Long = "A caption that is far too long for its button";
  private const string _OtherLong = "&Another caption that is far too long for its button";

  public enum Change { None, Text, Image, ImageAbove, ImageThenText, ImageRemoved, FontThenText }

  [Test]
  public void Given_a_button_When_its_caption_is_too_long_Then_it_ends_in_an_ellipsis([Values] Change change)
    => Assert.That(Show(_Long, button => Apply(button, change, _OtherLong)), Is.EqualTo((true, true)), "(ellipsized, inside the button)");

  [Test]
  public void Given_a_button_When_its_caption_gets_short_Then_it_is_whole([Values(Change.Text, Change.ImageThenText)] Change change)
    => Assert.That(Show(_Long, button => Apply(button, change, "OK")), Is.EqualTo((false, true)), "(ellipsized, inside the button)");

  private static void Apply(Button button, Change change, string text) {
    if (change is Change.Image or Change.ImageAbove or Change.ImageThenText or Change.ImageRemoved)
      button.Image = new GtkBackend().CreateImage(8, 8, new int[64]);
    if (change is Change.ImageAbove)
      button.TextImageRelation = TextImageRelation.ImageAboveText;
    if (change is Change.ImageRemoved)
      button.Image = null;
    if (change is Change.FontThenText)
      button.Font = new("Sans", 12f, FontStyle.Underline);
    if (change is Change.Text or Change.ImageThenText or Change.FontThenText)
      button.Text = text;
  }

  /// <summary>Shows the button, changes it and reads its caption once GTK has laid it out.</summary>
  private static (bool Ellipsized, bool Inside) Show(string text, Action<Button> change) {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    var form = new Form { ClientSize = new(320, 120) };
    var button = new Button { Text = text, Bounds = new(10, 10, 120, 50) };
    form.Controls.Add(button);

    (bool, bool)? result = null;
    var ticks = 0;
    var timer = new Timer { Interval = 50 };
    timer.Tick += (_, _) => {
      if (++ticks == 1) {
        change(button);
        return;
      }

      // A busy machine lays the new label out late: until then it has no size of its own.
      var widget = ((GtkControlPeer)button.Peer!).WidgetHandle;
      var label = NativeMethods.LabelIn(widget);
      gtk_widget_get_allocation(widget, out var outer);
      gtk_widget_get_allocation(label, out var inner);
      if (inner.Width <= 1 && ticks < 200)
        return;

      timer.Stop();
      if (inner.Width > 1)
        result = (pango_layout_is_ellipsized(gtk_label_get_layout(label)) != 0, inner.X >= outer.X && inner.X + inner.Width <= outer.X + outer.Width);
      form.Close();
    };
    timer.Start();
    Application.Run(form, new GtkBackend());
    Assert.That(result, Is.Not.Null, "the button lays its caption out");
    return result!.Value;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct Allocation {
    public int X, Y, Width, Height;
  }

  private const string Gtk = "libgtk-3.so.0";

  [LibraryImport(Gtk)] private static partial void gtk_widget_get_allocation(nint widget, out Allocation allocation);
  [LibraryImport(Gtk)] private static partial nint gtk_label_get_layout(nint label);
  [LibraryImport("libpango-1.0.so.0")] private static partial int pango_layout_is_ellipsized(nint layout);
}
