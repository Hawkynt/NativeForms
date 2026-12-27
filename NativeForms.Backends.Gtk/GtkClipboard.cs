using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK side of <see cref="ClipboardContent"/> (#764): one <c>gtk_clipboard_set_with_data</c> offers every part —
/// the text targets for the text, the image targets for the image, <c>text/uri-list</c> and
/// <c>x-special/gnome-copied-files</c> for files (what file managers paste), and one target per further format under
/// its MIME type (<see cref="TargetOf"/>). The data is produced when another application asks; GTK calls the clear
/// function once another owner takes the clipboard. <c>gtk_clipboard_set_can_store</c> lets a clipboard manager keep
/// the content after the application exits. Reading asks for one target with <c>gtk_clipboard_wait_for_contents</c>.
/// </summary>
internal static unsafe class GtkClipboard {
  private const uint TextInfo = 1, ImageInfo = 2, UriInfo = 3, GnomeFilesInfo = 4, FormatInfo = 100;
  private const string GnomeCopiedFiles = "x-special/gnome-copied-files";

  /// <summary>What the clipboard offers while this process owns it, or <see langword="null"/>.</summary>
  private static ClipboardContent? _content;

  /// <summary>
  /// The selection target of a <see cref="DataFormats"/> name: the MIME type of rich text, HTML, CSV, wave audio and
  /// TIFF, the name itself for any other format (an X atom can be any string).
  /// </summary>
  internal static string TargetOf(string format)
      => format.Equals(DataFormats.Rtf, StringComparison.OrdinalIgnoreCase) ? "text/rtf"
       : format.Equals(DataFormats.Html, StringComparison.OrdinalIgnoreCase) ? "text/html"
       : format.Equals(DataFormats.CommaSeparatedValue, StringComparison.OrdinalIgnoreCase) ? "text/csv"
       : format.Equals(DataFormats.WaveAudio, StringComparison.OrdinalIgnoreCase) ? "audio/x-wav"
       : format.Equals(DataFormats.Tiff, StringComparison.OrdinalIgnoreCase) ? "image/tiff"
       : format;

  /// <summary>The <c>x-special/gnome-copied-files</c> payload: <c>copy</c>, then one <c>file://</c> URI per line.</summary>
  internal static byte[] GnomeFiles(IEnumerable<string> paths) {
    var text = new System.Text.StringBuilder("copy");
    foreach (var path in paths)
      text.Append("\nfile://").AppendJoin('/', path.Split('/').Select(Uri.EscapeDataString));
    return System.Text.Encoding.UTF8.GetBytes(text.ToString());
  }

  /// <summary>Offers <paramref name="content"/>; <see langword="false"/> when GTK refused to take the clipboard.</summary>
  internal static bool Set(nint clipboard, ClipboardContent content) {
    var list = NativeMethods.gtk_target_list_new(0, 0);
    try {
      if (content.Text is not null)
        GtkClipboardNative.gtk_target_list_add_text_targets(list, TextInfo);
      if (content.Image is GtkImage { Surface: not 0 })
        GtkClipboardNative.gtk_target_list_add_image_targets(list, ImageInfo, 1);
      if (content.Files is { Length: > 0 }) {
        NativeMethods.gtk_target_list_add_uri_targets(list, UriInfo);
        NativeMethods.gtk_target_list_add(list, NativeMethods.gdk_atom_intern(GnomeCopiedFiles, 0), 0, GnomeFilesInfo);
      }
      for (var i = 0; i < content.Formats.Count; ++i)
        NativeMethods.gtk_target_list_add(list, NativeMethods.gdk_atom_intern(TargetOf(content.Formats[i].Key), 0), 0, FormatInfo + (uint)i);

      var table = GtkClipboardNative.gtk_target_table_new_from_list(list, out var count);
      try {
        // Taking the clipboard first clears what this process offered before (OnClear), so the new content goes in after.
        var taken = GtkClipboardNative.gtk_clipboard_set_with_data(
            clipboard, table, (uint)count,
            (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, nint, void>)&OnGet,
            (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnClear, 0) != 0;
        if (!taken)
          return false;

        _content = content;
        GtkClipboardNative.gtk_clipboard_set_can_store(clipboard, 0, 0);
        return true;
      } finally {
        GtkClipboardNative.gtk_target_table_free(table, count);
      }
    } finally {
      NativeMethods.gtk_target_list_unref(list);
    }
  }

  /// <summary>The bytes the clipboard holds under <paramref name="format"/>'s target, or <see langword="null"/>.</summary>
  internal static byte[]? Get(nint clipboard, string format) {
    var selection = GtkClipboardNative.gtk_clipboard_wait_for_contents(clipboard, NativeMethods.gdk_atom_intern(TargetOf(format), 0));
    if (selection == 0)
      return null;
    try {
      var length = GtkClipboardNative.gtk_selection_data_get_length(selection);
      var data = GtkClipboardNative.gtk_selection_data_get_data(selection);
      return length < 0 || data == null ? null : new ReadOnlySpan<byte>(data, length).ToArray();
    } finally {
      GtkClipboardNative.gtk_selection_data_free(selection);
    }
  }

  /// <summary>The local paths of the <c>file://</c> URIs on the clipboard, or <see langword="null"/>.</summary>
  internal static string[]? GetFiles(nint clipboard) {
    var uris = GtkClipboardNative.gtk_clipboard_wait_for_uris(clipboard);
    if (uris == 0)
      return null;
    try {
      var files = new List<string>();
      for (var current = (nint*)uris; *current != 0; ++current)
        if (Marshal.PtrToStringUTF8(*current) is { } text && Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.IsFile)
          files.Add(uri.LocalPath);
      return files.Count > 0 ? files.ToArray() : null;
    } finally {
      NativeMethods.g_strfreev(uris);
    }
  }

  /// <summary>Native get function: <c>void (GtkClipboard*, GtkSelectionData*, guint info, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnGet(nint clipboard, nint selection, uint info, nint userData) {
    try {
      if (_content is not { } content)
        return;

      switch (info) {
        case TextInfo when content.Text is { } text:
          var utf8 = System.Text.Encoding.UTF8.GetBytes(text);
          fixed (byte* bytes = utf8)
            GtkClipboardNative.gtk_selection_data_set_text(selection, bytes, utf8.Length);
          break;

        case ImageInfo when content.Image is GtkImage image:
          var pixbuf = GtkRuntimeNative.gdk_pixbuf_get_from_surface(image.Surface, 0, 0, image.Width, image.Height);
          if (pixbuf == 0)
            break;
          GtkClipboardNative.gtk_selection_data_set_pixbuf(selection, pixbuf);
          NativeMethods.g_object_unref(pixbuf);
          break;

        case UriInfo when content.Files is { } files:
          var uris = (nint*)NativeMemory.AllocZeroed((nuint)(files.Length + 1), (nuint)sizeof(nint));
          try {
            for (var i = 0; i < files.Length; ++i)
              uris[i] = NativeMethods.g_filename_to_uri(files[i], 0, 0);
            NativeMethods.gtk_selection_data_set_uris(selection, (nint)uris);
          } finally {
            for (var i = 0; i < files.Length; ++i)
              if (uris[i] != 0)
                NativeMethods.g_free(uris[i]);
            NativeMemory.Free(uris);
          }
          break;

        case GnomeFilesInfo when content.Files is { } files:
          Answer(selection, GnomeFiles(files));
          break;

        case >= FormatInfo when info - FormatInfo < content.Formats.Count:
          Answer(selection, content.Formats[(int)(info - FormatInfo)].Value);
          break;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native clear function: <c>void (GtkClipboard*, gpointer)</c> — another owner took the clipboard.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnClear(nint clipboard, nint userData) {
    try {
      _content = null;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  private static void Answer(nint selection, byte[] value) {
    fixed (byte* bytes = value)
      NativeMethods.gtk_selection_data_set(selection, NativeMethods.gtk_selection_data_get_target(selection), 8, bytes, value.Length);
  }
}

/// <summary>The GTK calls behind <see cref="GtkClipboard"/>.</summary>
internal static unsafe partial class GtkClipboardNative {
  private const string Gtk = "libgtk-3.so.0";

  [LibraryImport(Gtk)]
  internal static partial void gtk_target_list_add_text_targets(nint list, uint info);

  [LibraryImport(Gtk)]
  internal static partial void gtk_target_list_add_image_targets(nint list, uint info, int writable);

  /// <summary>A <c>GtkTargetEntry</c> array of the list, freed with <see cref="gtk_target_table_free"/>.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_target_table_new_from_list(nint list, out int count);

  [LibraryImport(Gtk)]
  internal static partial void gtk_target_table_free(nint targets, int count);

  [LibraryImport(Gtk)]
  internal static partial int gtk_clipboard_set_with_data(nint clipboard, nint targets, uint count, nint getFunc, nint clearFunc, nint userData);

  [LibraryImport(Gtk)]
  internal static partial void gtk_clipboard_set_can_store(nint clipboard, nint targets, int count);

  /// <summary>The clipboard's data in one target, waiting for the owner's reply; free with <see cref="gtk_selection_data_free"/>.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_clipboard_wait_for_contents(nint clipboard, nint target);

  /// <summary>The URIs on the clipboard, a NULL-terminated array freed with <c>g_strfreev</c>, or 0.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_clipboard_wait_for_uris(nint clipboard);

  [LibraryImport(Gtk)]
  internal static partial int gtk_selection_data_get_length(nint selection);

  [LibraryImport(Gtk)]
  internal static partial byte* gtk_selection_data_get_data(nint selection);

  [LibraryImport(Gtk)]
  internal static partial void gtk_selection_data_free(nint selection);

  [LibraryImport(Gtk)]
  internal static partial int gtk_selection_data_set_text(nint selection, byte* text, int length);

  [LibraryImport(Gtk)]
  internal static partial int gtk_selection_data_set_pixbuf(nint selection, nint pixbuf);
}
