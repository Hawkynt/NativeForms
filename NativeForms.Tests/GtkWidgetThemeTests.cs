using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1198: real GTK widgets wear the theme the application sets, whatever the desktop's looks like, and get the desktop's
/// look back without it. The widgets are drawn into a picture and their pixels read. Without a display it is ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class GtkWidgetThemeTests {
  [TearDown]
  public void Restore() => Application.Theme = null;

  private static Control[] Widgets() {
    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    combo.Items.Add("Alpha");
    combo.SelectedIndex = 0;
    var list = new ListBox();
    list.Items.Add("Alpha");
    return [new Button { Text = "i" }, combo, new TextBox(), new TextBox { Multiline = true }, new RichTextBox(), list];
  }

  /// <summary>The colour in the middle of the left half of each widget, where no caption is, after the start and after each step.</summary>
  /// <remarks>GTK's own theme fades a colour in for 200 ms, so a face counts once that time is over and it no longer changes.</remarks>
  private static Color[][] Faces(Action<Form> prepare, params Action<Form>[] then) {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    var form = new Form { ClientSize = new(200, 300) };
    var widgets = Widgets();
    for (var i = 0; i < widgets.Length; ++i) {
      widgets[i].Bounds = new(10, 10 + (45 * i), 160, 36);
      form.Controls.Add(widgets[i]);
    }

    prepare(form);
    var faces = new List<Color[]>();
    var timer = new Timer { Interval = 100 };
    var ticks = 0;
    Color[] last = [];
    timer.Tick += (_, _) => {
      Color[] now = [.. widgets.Select(static w => Pixel(((GtkControlPeer)w.Peer!).WidgetHandle, 100, 29))];
      var settled = ++ticks >= 4 && now.SequenceEqual(last);
      last = now;
      if (!settled && ticks < 50)
        return;

      ticks = 0;
      faces.Add(now);
      if (faces.Count > then.Length) {
        timer.Stop();
        form.Close();
      } else
        then[faces.Count - 1](form);
    };
    timer.Start();
    Application.Run(form, new GtkBackend());
    return [.. faces];
  }

  private static Color Pixel(nint widget, int x, int y) {
    var surface = cairo_image_surface_create(0, 160, 36);
    var context = cairo_create(surface);
    gtk_widget_draw(widget, context);
    cairo_destroy(context);
    cairo_surface_flush(surface);
    var pixel = Marshal.ReadInt32(cairo_image_surface_get_data(surface), (y * cairo_image_surface_get_stride(surface)) + (x * 4));
    cairo_surface_destroy(surface);
    return Color.FromArgb(pixel);
  }

  private static Color[] Dark => [
    DarkTheme.Instance.ControlBackground, DarkTheme.Instance.ControlBackground,
    .. Enumerable.Repeat(DarkTheme.Instance.FieldBackground, 4),
  ];

  [Test]
  public void Given_a_text_box_with_a_colour_of_its_own_Then_it_shows_it_and_loses_it_again() {
    static TextBox[] Boxes(Form form) => [.. form.Controls.OfType<TextBox>()];
    var faces = Faces(static form => Array.ForEach(Boxes(form), static b => b.BackColor = Color.FromArgb(200, 220, 240)), static form => Array.ForEach(Boxes(form), static b => b.ResetBackColor()));

    Assert.Multiple(() => {
      Assert.That(faces[0][2..5], Is.All.EqualTo(Color.FromArgb(200, 220, 240)), "one line, several lines, rich text");
      Assert.That(faces[1][2..5], Has.None.EqualTo(Color.FromArgb(200, 220, 240)));
    });
  }

  [Test]
  public void Given_a_dark_application_theme_Then_every_face_has_its_colour_and_loses_it_with_the_theme() {
    Application.Theme = DarkTheme.Instance;
    var faces = Faces(static _ => { }, static _ => Application.Theme = null, static _ => Application.Theme = DarkTheme.Instance);

    Assert.Multiple(() => {
      Assert.That(faces[0], Is.EqualTo(Dark), "from the start");
      Assert.That(faces[1], Has.None.Matches<Color>(static c => c == DarkTheme.Instance.ControlBackground || c == DarkTheme.Instance.FieldBackground), "the desktop's look again");
      Assert.That(faces[2], Is.EqualTo(Dark), "set while the form is open");
    });
  }

  [Test]
  public void Given_a_theme_for_one_part_Then_only_its_widgets_wear_it() {
    var faces = Faces(static form => form.Controls[0].ThemeOverride = DarkTheme.Instance);

    Assert.Multiple(() => {
      Assert.That(faces[0][0], Is.EqualTo(DarkTheme.Instance.ControlBackground));
      Assert.That(faces[0][1], Is.Not.EqualTo(DarkTheme.Instance.ControlBackground));
    });
  }

  [Test]
  public void Given_a_colour_of_its_own_Then_it_wins_over_the_theme() {
    Application.Theme = DarkTheme.Instance;
    var faces = Faces(static form => form.Controls[2].BackColor = Color.DarkRed);

    Assert.That(faces[0][2].ToArgb(), Is.EqualTo(Color.DarkRed.ToArgb()));
  }

  [Test]
  public void Given_a_theme_Then_the_settings_of_the_desktop_stay() {
    var before = 0;
    var during = 0;
    Faces(_ => before = Prefers(), _ => { Application.Theme = DarkTheme.Instance; during = Prefers(); });

    Assert.That(during, Is.EqualTo(before));

    static int Prefers() => NativeMethods.g_object_get_bool(NativeMethods.gtk_settings_get_default(), "gtk-application-prefer-dark-theme") ? 1 : 0;
  }

  private const string Gtk = "libgtk-3.so.0";
  private const string Cairo = "libcairo.so.2";

  [LibraryImport(Gtk)] private static partial void gtk_widget_draw(nint widget, nint context);
  [LibraryImport(Cairo)] private static partial nint cairo_image_surface_create(int format, int width, int height);
  [LibraryImport(Cairo)] private static partial nint cairo_create(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_destroy(nint context);
  [LibraryImport(Cairo)] private static partial void cairo_surface_flush(nint surface);
  [LibraryImport(Cairo)] private static partial nint cairo_image_surface_get_data(nint surface);
  [LibraryImport(Cairo)] private static partial int cairo_image_surface_get_stride(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_surface_destroy(nint surface);
}
