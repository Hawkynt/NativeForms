using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #746 on real GTK: each dialog shown with an owner is a toplevel transient for the owner's window. A timer that ticks
/// inside the dialog's own loop looks and then cancels it; without a display the fixture reports itself ignored. The file
/// dialogs are left out: a desktop portal may show them in another process, where nothing here can look or cancel.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed partial class GtkDialogOwnerTests {
  private const string _Gtk = "libgtk-3.so.0";
  private const string _GObject = "libgobject-2.0.so.0";
  private const string _GLib = "libglib-2.0.so.0";
  private const int _ResponseCancel = -6;

  [TestCase("colour")]
  [TestCase("font")]
  [TestCase("print")]
  [TestCase("page setup")]
  public void Given_an_owner_Then_the_dialog_is_transient_for_its_window(string name) {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: GTK cannot start.");

    var backend = new GtkBackend();
    BackendRegistry.Register(backend);
    var form = new Form { Text = "gtk dialog owner", Width = 400, Height = 300 };
    var (owned, unowned) = ((nint?)null, (nint?)null);
    nint window = 0;
    string? failure = null;

    var start = new Timer { Interval = 200 };
    start.Tick += (_, _) => {
      start.Stop();
      try {
        window = form.Handle;
        owned = ShowAndLook(owner: form);
        unowned = ShowAndLook(owner: null);
      } catch (Exception exception) {
        failure = exception.ToString();
      } finally {
        form.Close();
      }
    };
    start.Start();
    Application.Run(form);

    Assert.Multiple(() => {
      Assert.That(failure, Is.Null);
      Assert.That(window, Is.Not.EqualTo(IntPtr.Zero));
      Assert.That(owned, Is.EqualTo(window), "the dialog's transient parent");
      Assert.That(unowned, Is.EqualTo(IntPtr.Zero), "no parent without an owner");
    });

    // The transient parent the dialog had while it was up, or null when it never showed.
    nint? ShowAndLook(IWin32Window? owner) {
      nint? parent = null;
      using CommonDialog dialog = name switch {
        "colour" => new ColorDialog(),
        "font" => new FontDialog(),
        "print" => new PrintDialog(),
        "page setup" => new PageSetupDialog { Document = new PrintDocument(backend) },
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
      };
      var look = new Timer { Interval = 50 };
      look.Tick += (_, _) => {
        if (VisibleDialog() is not (var shown and not 0))
          return;

        look.Stop();
        parent = gtk_window_get_transient_for(shown);
        gtk_dialog_response(shown, _ResponseCancel);
      };
      look.Start();
      dialog.ShowDialog(owner);
      look.Stop();
      return parent;
    }
  }

  private static nint VisibleDialog() {
    var type = gtk_dialog_get_type();
    var all = gtk_window_list_toplevels();
    try {
      for (uint i = 0; i < g_list_length(all); ++i)
        if (g_list_nth_data(all, i) is var window && g_type_check_instance_is_a(window, type) != 0 && gtk_widget_get_mapped(window) != 0)
          return window;

      return 0;
    } finally {
      g_list_free(all);
    }
  }

  [LibraryImport(_Gtk)] private static partial nint gtk_dialog_get_type();
  [LibraryImport(_Gtk)] private static partial nint gtk_window_list_toplevels();
  [LibraryImport(_Gtk)] private static partial int gtk_widget_get_mapped(nint widget);
  [LibraryImport(_Gtk)] private static partial nint gtk_window_get_transient_for(nint window);
  [LibraryImport(_Gtk)] private static partial void gtk_dialog_response(nint dialog, int response);
  [LibraryImport(_GObject)] private static partial int g_type_check_instance_is_a(nint instance, nint type);
  [LibraryImport(_GLib)] private static partial uint g_list_length(nint list);
  [LibraryImport(_GLib)] private static partial nint g_list_nth_data(nint list, uint n);
  [LibraryImport(_GLib)] private static partial void g_list_free(nint list);
}
