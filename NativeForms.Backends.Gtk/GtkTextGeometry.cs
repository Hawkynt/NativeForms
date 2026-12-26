using System.Drawing;
using System.Text;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The line and position lookups of the text boxes on GTK: display lines and character cells of a <c>GtkTextView</c>
/// (a wrapped line counts as the lines it is shown as), and the Pango layout of a single-line <c>GtkEntry</c>.
/// Positions are in pixels from the top-left of the peer's own widget (the scrolled window around a view). Offsets
/// are the buffer's character offsets, as everywhere in these peers.
/// </summary>
internal static class GtkTextGeometry {
  /// <summary>The display line, from 0, the character at <paramref name="index"/> is on.</summary>
  public static int LineOf(nint textView, int index) {
    var buffer = NativeMethods.gtk_text_view_get_buffer(textView);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var iter, 0);
    var line = 0;
    while (Next(textView, ref iter) is var start and >= 0 && start <= index)
      ++line;

    return line;
  }

  /// <summary>The offset the display line <paramref name="line"/> starts at, or -1 past the last one.</summary>
  public static int FirstCharOf(nint textView, int line) {
    var buffer = NativeMethods.gtk_text_view_get_buffer(textView);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var iter, 0);
    var start = 0;
    for (var i = 0; i < line; ++i)
      if ((start = Next(textView, ref iter)) < 0)
        return -1;

    return start;
  }

  /// <summary>
  /// Moves to the start of the next display line and returns its offset, or -1 when there is none. The end iterator
  /// counts when a line break leaves an empty last line there, which <c>gtk_text_view_forward_display_line</c>
  /// reports as not moving.
  /// </summary>
  private static int Next(nint textView, ref NativeMethods.GtkTextIter iter) {
    var before = NativeMethods.gtk_text_iter_get_offset(in iter);
    var moved = NativeMethods.gtk_text_view_forward_display_line(textView, ref iter) != 0;
    var after = NativeMethods.gtk_text_iter_get_offset(in iter);
    if (after == before || !moved && NativeMethods.gtk_text_view_starts_display_line(textView, in iter) == 0)
      return -1;

    return after;
  }

  /// <summary>The top-left of the cell of the character at <paramref name="index"/>, from the top-left of <paramref name="outer"/>.</summary>
  public static Point PositionInView(nint textView, nint outer, int index) {
    var buffer = NativeMethods.gtk_text_view_get_buffer(textView);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var iter, index);
    NativeMethods.gtk_text_view_get_iter_location(textView, in iter, out var cell);
    NativeMethods.gtk_text_view_buffer_to_window_coords(textView, NativeMethods.GTK_TEXT_WINDOW_WIDGET, cell.X, cell.Y, out var x, out var y);
    return outer != textView && NativeMethods.gtk_widget_translate_coordinates(textView, outer, x, y, out var ox, out var oy) != 0
        ? new(ox, oy)
        : new(x, y);
  }

  /// <summary>The offset nearest <paramref name="point"/> (from the top-left of <paramref name="outer"/>), the next one past a character's middle.</summary>
  public static int IndexInView(nint textView, nint outer, Point point) {
    var (x, y) = (point.X, point.Y);
    if (outer != textView && NativeMethods.gtk_widget_translate_coordinates(outer, textView, x, y, out var vx, out var vy) != 0)
      (x, y) = (vx, vy);

    NativeMethods.gtk_text_view_window_to_buffer_coords(textView, NativeMethods.GTK_TEXT_WINDOW_WIDGET, x, y, out var bx, out var by);
    NativeMethods.gtk_text_view_get_iter_at_position(textView, out var iter, out var trailing, bx, by);
    return NativeMethods.gtk_text_iter_get_offset(in iter) + Math.Max(0, trailing);
  }

  /// <summary>The top-left of the cell of the character at <paramref name="index"/> of an entry showing <paramref name="text"/>.</summary>
  public static Point PositionInEntry(nint entry, string text, int index) {
    var layout = NativeMethods.gtk_entry_get_layout(entry);
    NativeMethods.gtk_entry_get_layout_offsets(entry, out var left, out var top);
    var bytes = Encoding.UTF8.GetByteCount(text.AsSpan(0, Math.Clamp(index, 0, text.Length)));
    NativeMethods.pango_layout_index_to_pos(layout, NativeMethods.gtk_entry_text_index_to_layout_index(entry, bytes), out var cell);
    return new(left + cell.x / NativeMethods.PANGO_SCALE, top + cell.y / NativeMethods.PANGO_SCALE);
  }

  /// <summary>The index nearest <paramref name="point"/> in an entry showing <paramref name="text"/>, the next one past a character's middle.</summary>
  public static int IndexInEntry(nint entry, string text, Point point) {
    var layout = NativeMethods.gtk_entry_get_layout(entry);
    NativeMethods.gtk_entry_get_layout_offsets(entry, out var left, out var top);
    NativeMethods.pango_layout_xy_to_index(layout, (point.X - left) * NativeMethods.PANGO_SCALE, (point.Y - top) * NativeMethods.PANGO_SCALE, out var index, out var trailing);
    var bytes = NativeMethods.gtk_entry_layout_index_to_text_index(entry, index);
    return CharIndexOf(text, bytes) + Math.Max(0, trailing);
  }

  /// <summary>The character index of a UTF-8 byte index into <paramref name="text"/>.</summary>
  private static int CharIndexOf(string text, int bytes) {
    var count = 0;
    for (var i = 0; i < text.Length; ++i) {
      if (count >= bytes)
        return i;

      count += char.IsHighSurrogate(text[i]) && i + 1 < text.Length ? 4 : Encoding.UTF8.GetByteCount(text.AsSpan(i, 1));
      if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length)
        ++i;
    }

    return text.Length;
  }
}
