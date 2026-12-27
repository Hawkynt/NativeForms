using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// Where text is drawn: the display lines and character cells of a <c>GtkTextView</c>, and the Pango layout of a
/// <c>GtkEntry</c>, behind the text boxes' line and position lookups.
/// </summary>
internal static partial class NativeMethods {
  /// <summary>Moves the iterator to the start of the next display line (a wrapped line counts as several); returns
  /// <c>FALSE</c> (0) when it did not move or landed on the end iterator.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_text_view_forward_display_line(nint textView, ref GtkTextIter iter);

  /// <summary>Whether the iterator is at the start of a display line.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_text_view_starts_display_line(nint textView, in GtkTextIter iter);

  /// <summary>The rectangle, in buffer coordinates, of the character cell at the iterator.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_text_view_get_iter_location(nint textView, in GtkTextIter iter, out GdkRectangle location);

  /// <summary>Converts buffer coordinates into coordinates of one of the view's windows.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_text_view_buffer_to_window_coords(nint textView, int windowType, int bufferX, int bufferY, out int windowX, out int windowY);

  /// <summary>The iterator of the character at buffer coordinates, and in <paramref name="trailing"/> how many characters
  /// of its grapheme lie before the point (0 on its leading half); returns whether the point is over text.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_text_view_get_iter_at_position(nint textView, out GtkTextIter iter, out int trailing, int x, int y);

  /// <summary>Translates coordinates relative to one widget's allocation into another's; <c>FALSE</c> when they share no toplevel.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_widget_translate_coordinates(nint source, nint destination, int sourceX, int sourceY, out int destinationX, out int destinationY);

  /// <summary>The Pango layout the entry draws its text with (owned by the entry).</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_entry_get_layout(nint entry);

  /// <summary>Where the entry draws its layout, in widget coordinates.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_entry_get_layout_offsets(nint entry, out int x, out int y);

  /// <summary>The layout's byte index for a byte index into the entry's text (they differ by a preedit string).</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_entry_text_index_to_layout_index(nint entry, int textIndex);

  /// <summary>The byte index into the entry's text for a byte index into its layout.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_entry_layout_index_to_text_index(nint entry, int layoutIndex);

  /// <summary>The cell, in Pango units, of the grapheme at a byte index of the layout.</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_layout_index_to_pos(nint layout, int index, out PangoRectangle position);

  /// <summary>The byte index of the grapheme at a point in Pango units and how many of its characters lie before the point.</summary>
  [LibraryImport(Pango)]
  internal static partial int pango_layout_xy_to_index(nint layout, int x, int y, out int index, out int trailing);
}
