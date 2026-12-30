using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

public sealed partial class GtkBackend {
  /// <inheritdoc/>
  /// <remarks>The default icon theme's icon by its freedesktop name, the first of the names that the theme has.</remarks>
  public IImage? GetSystemIcon(SystemIcon icon, int size) {
    EnsureInitialized();
    string[] names = icon switch {
      SystemIcon.Application => ["application-x-executable", "application-default-icon", "system-run"],
      SystemIcon.Error => ["dialog-error"],
      SystemIcon.Question => ["dialog-question", "help-browser"],
      SystemIcon.Warning => ["dialog-warning"],
      SystemIcon.Information => ["dialog-information"],
      SystemIcon.WinLogo => ["start-here", "distributor-logo", "computer"],
      SystemIcon.Shield => ["security-high", "dialog-password", "changes-prevent"],
      _ => [],
    };
    var theme = GtkIconNative.gtk_icon_theme_get_default();
    if (theme == 0)
      return null;
    foreach (var name in names) {
      var pixbuf = GtkIconNative.gtk_icon_theme_load_icon(theme, name, size, GtkIconNative.GTK_ICON_LOOKUP_FORCE_SIZE, out var error);
      if (error != 0)
        NativeMethods.g_error_free(error);
      if (pixbuf == 0)
        continue;
      try {
        if (FromPixbuf(pixbuf) is { } image)
          return image;
      } finally {
        NativeMethods.g_object_unref(pixbuf);
      }
    }

    return null;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// GIO's <c>standard::icon</c> of the file — its content type's themed icon with the generic fallbacks — looked up in
  /// the default icon theme; <c>text-x-generic</c> when the theme has none of those names.
  /// </remarks>
  public IImage? GetFileIcon(string path, int size) {
    EnsureInitialized();
    var theme = GtkIconNative.gtk_icon_theme_get_default();
    if (theme == 0)
      return null;
    var file = GtkIconNative.g_file_new_for_path(path);
    if (file == 0)
      return null;
    try {
      var info = GtkIconNative.g_file_query_info(file, "standard::icon", 0, 0, out var error);
      if (error != 0)
        NativeMethods.g_error_free(error);
      if (info != 0)
        try {
          var icon = GtkIconNative.g_file_info_get_icon(info);
          var lookup = icon == 0 ? 0 : GtkIconNative.gtk_icon_theme_lookup_by_gicon(theme, icon, size, GtkIconNative.GTK_ICON_LOOKUP_FORCE_SIZE);
          if (lookup != 0)
            try {
              var pixbuf = GtkIconNative.gtk_icon_info_load_icon(lookup, out var loadError);
              if (loadError != 0)
                NativeMethods.g_error_free(loadError);
              if (pixbuf != 0)
                try {
                  if (FromPixbuf(pixbuf) is { } image)
                    return image;
                } finally {
                  NativeMethods.g_object_unref(pixbuf);
                }
            } finally {
              NativeMethods.g_object_unref(lookup);
            }
        } finally {
          NativeMethods.g_object_unref(info);
        }
    } finally {
      NativeMethods.g_object_unref(file);
    }

    return Themed(theme, "text-x-generic", size);
  }

  private static IImage? Themed(nint theme, string name, int size) {
    var pixbuf = GtkIconNative.gtk_icon_theme_load_icon(theme, name, size, GtkIconNative.GTK_ICON_LOOKUP_FORCE_SIZE, out var error);
    if (error != 0)
      NativeMethods.g_error_free(error);
    if (pixbuf == 0)
      return null;
    try {
      return FromPixbuf(pixbuf);
    } finally {
      NativeMethods.g_object_unref(pixbuf);
    }
  }

  /// <summary>The pixels of a <c>GdkPixbuf</c> (RGB or straight-alpha RGBA rows) as an image; <see langword="null"/> for one that has none.</summary>
  internal static unsafe GtkImage? FromPixbuf(nint pixbuf) {
    var (width, height) = (GtkRuntimeNative.gdk_pixbuf_get_width(pixbuf), GtkRuntimeNative.gdk_pixbuf_get_height(pixbuf));
    var channels = GtkRuntimeNative.gdk_pixbuf_get_n_channels(pixbuf);
    var stride = NativeMethods.gdk_pixbuf_get_rowstride(pixbuf);
    var pixels = (byte*)NativeMethods.gdk_pixbuf_get_pixels(pixbuf);
    if (width <= 0 || height <= 0 || channels is not (3 or 4) || pixels == null)
      return null;

    var argb = new int[width * height];
    for (var y = 0; y < height; ++y) {
      var row = pixels + (y * stride);
      for (var x = 0; x < width; ++x) {
        var p = row + (x * channels);
        var a = channels == 4 ? p[3] : 0xFF;
        argb[(y * width) + x] = (a << 24) | (p[0] << 16) | (p[1] << 8) | p[2];
      }
    }

    return new GtkImage(width, height, argb);
  }
}

/// <summary>The icon theme entry points of GTK 3.</summary>
internal static partial class GtkIconNative {
  private const string Gtk = "libgtk-3.so.0";

  /// <summary><c>GTK_ICON_LOOKUP_FORCE_SIZE</c>: scale the icon to the size asked for even when the theme has another.</summary>
  internal const int GTK_ICON_LOOKUP_FORCE_SIZE = 1 << 4;

  /// <summary>The icon theme of the default screen; owned by GTK.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_icon_theme_get_default();

  private const string Gio = "libgio-2.0.so.0";

  /// <summary>A <c>GFile</c> for a local path (to unref).</summary>
  [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint g_file_new_for_path(string path);

  /// <summary>The file's <c>GFileInfo</c> with the asked attributes (to unref), or 0 and <paramref name="error"/>.</summary>
  [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint g_file_query_info(nint file, string attributes, int flags, nint cancellable, out nint error);

  /// <summary>The <c>GIcon</c> of a file info; owned by the info.</summary>
  [LibraryImport(Gio)]
  internal static partial nint g_file_info_get_icon(nint info);

  /// <summary>The theme's <c>GtkIconInfo</c> for a <c>GIcon</c> (to unref), or 0.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_icon_theme_lookup_by_gicon(nint theme, nint icon, int size, int flags);

  /// <summary>Renders an icon info as a new <c>GdkPixbuf</c> (to unref), or 0 and <paramref name="error"/>.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_icon_info_load_icon(nint iconInfo, out nint error);

  /// <summary>Loads the named icon as a new <c>GdkPixbuf</c> (to unref), or returns 0 and sets <paramref name="error"/>.</summary>
  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gtk_icon_theme_load_icon(nint theme, string iconName, int size, int flags, out nint error);
}
