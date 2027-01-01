using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// GTK 3 printing: <c>GtkPrintOperation</c> with its settings and page setups, the Unix print and page
/// setup dialogs (<c>gtkunixprint</c>, part of <c>libgtk-3</c> itself), the paper sizes and printer
/// enumeration.
/// </summary>
internal static partial class NativeMethods {
  // --- GtkUnit ---
  internal const int GTK_UNIT_POINTS = 1;
  internal const int GTK_UNIT_INCH = 2;

  // --- GtkPageOrientation ---
  internal const int GTK_PAGE_ORIENTATION_PORTRAIT = 0;
  internal const int GTK_PAGE_ORIENTATION_LANDSCAPE = 1;
  internal const int GTK_PAGE_ORIENTATION_REVERSE_LANDSCAPE = 3;

  // --- GtkPrintOperationAction / Result ---
  internal const int GTK_PRINT_OPERATION_ACTION_PRINT = 1;
  internal const int GTK_PRINT_OPERATION_ACTION_EXPORT = 3;
  internal const int GTK_PRINT_OPERATION_RESULT_ERROR = 0;

  // --- GtkPrintPages ---
  internal const int GTK_PRINT_PAGES_ALL = 0;
  internal const int GTK_PRINT_PAGES_CURRENT = 1;
  internal const int GTK_PRINT_PAGES_RANGES = 2;
  internal const int GTK_PRINT_PAGES_SELECTION = 3;

  // --- GtkPrintDuplex ---
  internal const int GTK_PRINT_DUPLEX_SIMPLEX = 0;
  internal const int GTK_PRINT_DUPLEX_HORIZONTAL = 1;
  internal const int GTK_PRINT_DUPLEX_VERTICAL = 2;

  // --- GtkPrintCapabilities ---
  internal const int GTK_PRINT_CAPABILITY_GENERATE_PDF = 1 << 5;
  internal const int GTK_PRINT_CAPABILITY_GENERATE_PS = 1 << 6;

  /// <summary>One page range of a print setting, 0-based and inclusive.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct GtkPageRange {
    public int Start;
    public int End;
  }

  [LibraryImport(Gtk)]
  internal static partial nint gtk_print_settings_new();

  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void gtk_print_settings_set_printer(nint settings, string printer);

  /// <summary>The printer's name, owned by the settings, or 0.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_print_settings_get_printer(nint settings);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_settings_set_n_copies(nint settings, int copies);

  [LibraryImport(Gtk)]
  internal static partial int gtk_print_settings_get_n_copies(nint settings);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_settings_set_collate(nint settings, int collate);

  [LibraryImport(Gtk)]
  internal static partial int gtk_print_settings_get_collate(nint settings);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_settings_set_duplex(nint settings, int duplex);

  [LibraryImport(Gtk)]
  internal static partial int gtk_print_settings_get_duplex(nint settings);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_settings_set_print_pages(nint settings, int pages);

  [LibraryImport(Gtk)]
  internal static partial int gtk_print_settings_get_print_pages(nint settings);

  [LibraryImport(Gtk)]
  internal static unsafe partial void gtk_print_settings_set_page_ranges(nint settings, GtkPageRange* ranges, int count);

  /// <summary>The page ranges, a <c>g_malloc</c>ed array to free with <see cref="g_free"/>, or 0.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_print_settings_get_page_ranges(nint settings, out int count);

  /// <summary>A setting by key, owned by the settings, or 0.</summary>
  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gtk_print_settings_get(nint settings, string key);

  [LibraryImport(Gtk)]
  internal static partial nint gtk_page_setup_new();

  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_set_orientation(nint setup, int orientation);

  [LibraryImport(Gtk)]
  internal static partial int gtk_page_setup_get_orientation(nint setup);

  /// <summary>Sets the paper; the setup copies it.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_set_paper_size(nint setup, nint size);

  /// <summary>The paper, owned by the setup.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_page_setup_get_paper_size(nint setup);

  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_set_top_margin(nint setup, double margin, int unit);

  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_set_bottom_margin(nint setup, double margin, int unit);

  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_set_left_margin(nint setup, double margin, int unit);

  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_set_right_margin(nint setup, double margin, int unit);

  /// <summary>A standard paper by its PWG name (<c>iso_a4</c>, <c>na_letter</c>); free with <see cref="gtk_paper_size_free"/>.</summary>
  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gtk_paper_size_new(string name);

  /// <summary>A custom paper; free with <see cref="gtk_paper_size_free"/>.</summary>
  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gtk_paper_size_new_custom(string name, string displayName, double width, double height, int unit);

  [LibraryImport(Gtk)]
  internal static partial void gtk_paper_size_free(nint size);

  /// <summary>The locale's default paper's PWG name, owned by GTK.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_paper_size_get_default();

  /// <summary>The paper's human-readable name, owned by the paper.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_paper_size_get_display_name(nint size);

  [LibraryImport(Gtk)]
  internal static partial double gtk_paper_size_get_width(nint size, int unit);

  [LibraryImport(Gtk)]
  internal static partial double gtk_paper_size_get_height(nint size, int unit);

  [LibraryImport(Gtk)]
  internal static partial nint gtk_print_operation_new();

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_operation_set_print_settings(nint operation, nint settings);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_operation_set_default_page_setup(nint operation, nint setup);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_operation_set_n_pages(nint operation, int pages);

  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void gtk_print_operation_set_job_name(nint operation, string name);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_operation_set_use_full_page(nint operation, int fullPage);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_operation_set_unit(nint operation, int unit);

  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void gtk_print_operation_set_export_filename(nint operation, string filename);

  /// <summary>Runs the operation to its end (synchronously); <paramref name="error"/> is a <c>GError</c> to free on failure.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_print_operation_run(nint operation, int action, nint parent, out nint error);

  /// <summary>The page's Cairo context, owned by the print context.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_print_context_get_cairo_context(nint context);

  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gtk_print_unix_dialog_new(string title, nint parent);

  /// <summary>Seeds the dialog; it copies the settings.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_print_unix_dialog_set_settings(nint dialog, nint settings);

  /// <summary>The dialog's settings: a new reference to unref.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_print_unix_dialog_get_settings(nint dialog);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_unix_dialog_set_manual_capabilities(nint dialog, int capabilities);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_unix_dialog_set_current_page(nint dialog, int page);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_unix_dialog_set_support_selection(nint dialog, int support);

  [LibraryImport(Gtk)]
  internal static partial void gtk_print_unix_dialog_set_has_selection(nint dialog, int hasSelection);

  /// <summary>The printer the user picked, owned by the dialog, or 0.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_print_unix_dialog_get_selected_printer(nint dialog);

  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gtk_page_setup_unix_dialog_new(string title, nint parent);

  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_unix_dialog_set_page_setup(nint dialog, nint setup);

  /// <summary>The page the user set up, owned by the dialog.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_page_setup_unix_dialog_get_page_setup(nint dialog);

  [LibraryImport(Gtk)]
  internal static partial void gtk_page_setup_unix_dialog_set_print_settings(nint dialog, nint settings);

  /// <summary>The settings the dialog formats for (its printer), owned by the dialog.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_page_setup_unix_dialog_get_print_settings(nint dialog);

  /// <summary>The printer's name, owned by the printer.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_printer_get_name(nint printer);

  [LibraryImport(Gtk)]
  internal static partial int gtk_printer_is_default(nint printer);

  /// <summary>Calls <paramref name="func"/> (<c>gboolean (*)(GtkPrinter*, gpointer)</c>) for every printer; with <paramref name="wait"/>, returns when all are listed.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_enumerate_printers(nint func, nint data, nint destroy, int wait);
}
