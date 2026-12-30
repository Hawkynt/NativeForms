using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The text-view options slice of the GTK binding: wrapping, scroll-bar policy, margins, the
/// adjustments a scrolled window reports through, editability queries for protected text, the drag
/// refusal the rich box needs and the error bell.
/// </summary>
internal static partial class NativeMethods {
  /// <summary>Value of <c>GTK_WRAP_NONE</c>.</summary>
  internal const int GTK_WRAP_NONE = 0;

  /// <summary>Value of <c>GTK_WRAP_WORD_CHAR</c>: wrap at word boundaries, or between graphemes when a word is too long.</summary>
  internal const int GTK_WRAP_WORD_CHAR = 3;

  /// <summary>Value of <c>GTK_POLICY_ALWAYS</c>.</summary>
  internal const int GTK_POLICY_ALWAYS = 0;

  /// <summary>Value of <c>GTK_POLICY_AUTOMATIC</c>.</summary>
  internal const int GTK_POLICY_AUTOMATIC = 1;

  /// <summary>Value of <c>GTK_POLICY_NEVER</c>: no bar, and the content is not allowed to exceed the window in that direction.</summary>
  internal const int GTK_POLICY_NEVER = 2;

  /// <summary>Value of <c>GTK_POLICY_EXTERNAL</c>: no bar, but the content still scrolls (caret, wheel).</summary>
  internal const int GTK_POLICY_EXTERNAL = 3;

  /// <summary>Sets how a text view wraps its lines.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_text_view_set_wrap_mode(nint textView, int wrapMode);

  /// <summary>Sets the left padding of a text view, in pixels.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_text_view_set_left_margin(nint textView, int margin);

  /// <summary>Sets the right padding of a text view, in pixels.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_text_view_set_right_margin(nint textView, int margin);

  /// <summary>Sets when the horizontal and vertical bars of a scrolled window are shown.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_scrolled_window_set_policy(nint scrolledWindow, int horizontal, int vertical);

  /// <summary>Returns the horizontal adjustment of a scrolled window (owned by it).</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_scrolled_window_get_hadjustment(nint scrolledWindow);

  /// <summary>Returns the vertical adjustment of a scrolled window (owned by it).</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_scrolled_window_get_vadjustment(nint scrolledWindow);

  /// <summary>Returns the upper bound of an adjustment — the full extent of the scrolled content.</summary>
  [LibraryImport(Gtk)]
  internal static partial double gtk_adjustment_get_upper(nint adjustment);

  /// <summary>Returns the buffer's insertion-point mark (owned by the buffer).</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_text_buffer_get_insert(nint buffer);

  /// <summary>Returns the buffer's selection-bound mark (owned by the buffer).</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_text_buffer_get_selection_bound(nint buffer);

  /// <summary>Whether text at an iterator may be edited, given the view's default editability.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_text_iter_editable(in GtkTextIter iter, int defaultSetting);

  /// <summary>Answers a drag-motion: <paramref name="action"/> 0 refuses the drop.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_drag_status(nint context, int action, uint time);

  /// <summary>Scrolls the view the least distance that brings <paramref name="mark"/> on screen.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_text_view_scroll_mark_onscreen(nint textView, nint mark);

  /// <summary>Deletes the selection; interactively, text in a non-editable range stays. Returns whether anything
  /// was selected.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_text_buffer_delete_selection(nint buffer, int interactive, int defaultEditable);

  /// <summary>Inserts text at the insertion mark unless that position is not editable; -1 length means
  /// NUL-terminated. Returns whether it was inserted.</summary>
  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial int gtk_text_buffer_insert_interactive_at_cursor(nint buffer, string text, int len, int defaultEditable);

  /// <summary>Rings the display's bell.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_display_beep(nint display);
}
