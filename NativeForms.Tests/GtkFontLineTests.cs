using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1245: the underline and the strikeout of a font show on the real GTK widgets, where Pango keeps them as attributes
/// of the text and not of the font. Each widget is painted into an image and the lines are counted in its pixels,
/// against the same widget in the plain font, whose borders count too. Without a display the fixture is ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkFontLineTests {
  // Narrow letters with gaps: no row of them is dark for long unless a line runs through it.
  private const string _Text = "i i i i i i i i";
  private const string _Marked = "&i i i i i i i i";

  private static readonly string[] _Kinds = ["label", "label with a mnemonic", "button", "button with an image", "link", "check box", "radio button", "group box", "text box", "text box of several lines", "list box", "combo box"];

  private static Control Create(string kind) => kind switch {
    "label" => new Label { Text = _Text },
    "label with a mnemonic" => new Label { Text = _Marked },
    "button" => new Button { Text = _Marked },
    "button with an image" => new Button { Text = _Marked, TextImageRelation = TextImageRelation.ImageBeforeText },
    "link" => new LinkLabel { Text = _Text },
    "check box" => new CheckBox { Text = _Marked },
    "radio button" => new RadioButton { Text = _Marked },
    "group box" => new GroupBox { Text = _Marked },
    "text box" => new TextBox { Text = _Text },
    "text box of several lines" => new TextBox { Multiline = true, Text = _Text },
    "list box" => new ListBox { Items = { _Text } },
    "combo box" => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Items = { _Text }, SelectedIndex = 0 },
    _ => throw new ArgumentOutOfRangeException(nameof(kind)),
  };

  [Test]
  public void Given_a_font_with_lines_When_a_widget_shows_it_Then_they_are_drawn([ValueSource(nameof(_Kinds))] string kind, [Values] bool later) {
    var plain = Count(kind, later, FontStyle.Regular) - (kind == "link" ? 1 : 0); // the desktop underlines a link as it is

    Assert.Multiple(() => {
      Assert.That(Count(kind, later, FontStyle.Underline), Is.EqualTo(plain + 1), "underline");
      Assert.That(Count(kind, later, FontStyle.Strikeout), Is.EqualTo(plain + (kind == "link" ? 2 : 1)), "strikeout");
      Assert.That(Count(kind, later, FontStyle.Underline | FontStyle.Strikeout), Is.EqualTo(plain + 2), "both");
    });
  }

  [Test]
  public void Given_a_font_with_lines_When_the_text_changes_Then_they_stay([ValueSource(nameof(_Kinds))] string kind) {
    Assume.That(kind, Is.Not.EqualTo("list box").And.Not.EqualTo("combo box"));
    static void Change(Control control) {
      var text = control.Text;
      control.Text = "other";
      control.Text = text;
    }

    Assert.That(Count(kind, false, FontStyle.Strikeout, Change), Is.EqualTo(Count(kind, false, FontStyle.Regular, Change) + 1));
  }

  [Test]
  public void Given_a_font_with_lines_When_a_plain_one_follows_Then_they_are_gone([ValueSource(nameof(_Kinds))] string kind)
    => Assert.That(
      Count(kind, false, FontStyle.Underline | FontStyle.Strikeout, static control => control.Font = FontOf(FontStyle.Regular)),
      Is.EqualTo(Count(kind, false, FontStyle.Regular)));

  [Test]
  public void Given_a_box_of_several_lines_When_text_is_typed_at_its_end_Then_it_has_the_lines_too() {
    const string kind = "text box of several lines";
    static void Type(Control box) {
      box.Text = "";
      var view = gtk_bin_get_child(((GtkControlPeer)box.Peer!).WidgetHandle);
      gtk_text_buffer_insert_at_cursor(gtk_text_view_get_buffer(view), _Text, -1);
    }

    Assert.That(Count(kind, false, FontStyle.Underline, Type), Is.EqualTo(Count(kind, false, FontStyle.Regular, Type) + 1));
  }

  private static Font FontOf(FontStyle style) => new("Sans", 18f, style);

  /// <summary>Shows the control and counts the long dark lines in its picture.</summary>
  private static int Count(string kind, bool later, FontStyle style, Action<Control>? change = null) {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    var form = new Form { ClientSize = new(320, 160) };
    var other = new Button { Bounds = new(10, 120, 80, 30), Text = "focus" };
    var control = Create(kind);
    control.AutoSize = false;
    control.Bounds = new(10, 10, 280, 80);
    if (!later)
      control.Font = FontOf(style);
    form.Controls.Add(other);
    form.Controls.Add(control);

    var lines = -1;
    var ticks = 0;
    int[]? last = null;
    var timer = new Timer { Interval = 50 };
    timer.Tick += (_, _) => {
      if (++ticks == 1) {
        other.Focus();
        if (later)
          control.Font = FontOf(style);
        change?.Invoke(control);
        if (kind == "button with an image")
          ((Button)control).Image = new GtkBackend().CreateImage(8, 8, new int[64]);
        return;
      }

      // A busy machine shows the window late: the picture counts once it has text and stays as it is.
      var picture = Paint(((GtkControlPeer)control.Peer!).WidgetHandle, 290, 90);
      var settled = last is not null && TextLineInk.HasInk(picture) && picture.AsSpan().SequenceEqual(last);
      last = picture;
      if (!settled && ticks < 200)
        return;

      timer.Stop();
      if (settled)
        lines = TextLineInk.Count(picture, 290, 60);
      form.Close();
    };
    timer.Start();
    Application.Run(form, new GtkBackend());
    Assert.That(lines, Is.Not.Negative, "the widget shows its text");
    return lines;
  }

  private static int[] Paint(nint widget, int width, int height) {
    var surface = cairo_image_surface_create(0, width, height);
    var cr = cairo_create(surface);
    cairo_set_source_rgba(cr, 1, 1, 1, 1);
    cairo_paint(cr);
    gtk_widget_draw(widget, cr);
    cairo_surface_flush(surface);
    var pixels = new int[width * height];
    Marshal.Copy(cairo_image_surface_get_data(surface), pixels, 0, pixels.Length);
    cairo_destroy(cr);
    cairo_surface_destroy(surface);
    return pixels;
  }

  private const string Gtk = "libgtk-3.so.0";
  private const string Cairo = "libcairo.so.2";

  [LibraryImport(Gtk)] private static partial void gtk_widget_draw(nint widget, nint cr);
  [LibraryImport(Gtk)] private static partial nint gtk_bin_get_child(nint bin);
  [LibraryImport(Gtk)] private static partial nint gtk_text_view_get_buffer(nint view);
  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] private static partial void gtk_text_buffer_insert_at_cursor(nint buffer, string text, int length);
  [LibraryImport(Cairo)] private static partial nint cairo_image_surface_create(int format, int width, int height);
  [LibraryImport(Cairo)] private static partial nint cairo_create(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_set_source_rgba(nint cr, double r, double g, double b, double a);
  [LibraryImport(Cairo)] private static partial void cairo_paint(nint cr);
  [LibraryImport(Cairo)] private static partial void cairo_surface_flush(nint surface);
  [LibraryImport(Cairo)] private static partial nint cairo_image_surface_get_data(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_destroy(nint cr);
  [LibraryImport(Cairo)] private static partial void cairo_surface_destroy(nint surface);
}
