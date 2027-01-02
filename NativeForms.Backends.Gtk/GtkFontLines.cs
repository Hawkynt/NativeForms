using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The underline and the strikeout of a font. Pango keeps both as attributes of the text and not in the font
/// description, so whatever takes a font takes its lines from here as well (#1245).
/// </summary>
internal static class GtkFontLines {
  private const FontStyle _Lines = FontStyle.Underline | FontStyle.Strikeout;

  // One list per combination, kept for the life of the process and shared by every layout and widget.
  private static nint _underline;
  private static nint _strikeout;
  private static nint _both;

  /// <summary>Whether the style has a line at all.</summary>
  internal static bool In(FontStyle style) => (style & _Lines) != 0;

  /// <summary>The attributes of the style's lines over the whole text, owned by this class; 0 for a style without one.</summary>
  internal static nint AttributesFor(FontStyle style) => (style & _Lines) switch {
    FontStyle.Underline => _underline != 0 ? _underline : _underline = Create(true, false),
    FontStyle.Strikeout => _strikeout != 0 ? _strikeout : _strikeout = Create(false, true),
    _Lines => _both != 0 ? _both : _both = Create(true, true),
    _ => 0,
  };

  private static nint Create(bool underline, bool strikeout) {
    var list = NativeMethods.pango_attr_list_new();
    if (underline)
      NativeMethods.pango_attr_list_insert(list, NativeMethods.pango_attr_underline_new(NativeMethods.PANGO_UNDERLINE_SINGLE));
    if (strikeout)
      NativeMethods.pango_attr_list_insert(list, NativeMethods.pango_attr_strikethrough_new(1));
    return list;
  }

  /// <summary>Gives the label inside <paramref name="widget"/>, or the widget itself when it is one, the style's lines.</summary>
  /// <remarks>A button with an image keeps its label some containers further in.</remarks>
  internal static void ApplyToCaption(nint widget, FontStyle style) {
    if (NativeMethods.IsLabel(widget)) {
      NativeMethods.gtk_label_set_attributes(widget, AttributesFor(style));
      return;
    }

    if (!NativeMethods.IsContainer(widget))
      return;

    var children = NativeMethods.gtk_container_get_children(widget);
    for (uint i = 0; NativeMethods.g_list_nth_data(children, i) is var child and not 0; ++i)
      ApplyToCaption(child, style);
    NativeMethods.g_list_free(children);
  }

  /// <summary>Gives the text cells of a tree view's column or a combo box the style's lines.</summary>
  internal static void ApplyToCells(nint cellLayout, FontStyle style) {
    var cells = NativeMethods.gtk_cell_layout_get_cells(cellLayout);
    for (uint i = 0; NativeMethods.g_list_nth_data(cells, i) is var cell and not 0; ++i)
      SetOn(cell, style);
    NativeMethods.g_list_free(cells);
  }

  /// <summary>Gives the whole text of a buffer the style's lines, through a tag of its own.</summary>
  internal static void ApplyToBuffer(nint buffer, FontStyle style) {
    const string name = "font-lines";
    var tag = NativeMethods.gtk_text_tag_table_lookup(NativeMethods.gtk_text_buffer_get_tag_table(buffer), name);
    if (tag == 0) {
      if (!In(style))
        return;

      tag = NativeMethods.gtk_text_buffer_create_tag(buffer, name, 0);
    }

    SetOn(tag, style);
    NativeMethods.gtk_text_buffer_get_bounds(buffer, out var start, out var end);
    NativeMethods.gtk_text_buffer_apply_tag(buffer, tag, in start, in end);
  }

  /// <summary>A text cell and a text tag name the two properties alike.</summary>
  private static void SetOn(nint target, FontStyle style) {
    NativeMethods.g_object_set_int(target, "underline", (style & FontStyle.Underline) != 0 ? NativeMethods.PANGO_UNDERLINE_SINGLE : 0, 0);
    NativeMethods.g_object_set_int(target, "strikethrough", (style & FontStyle.Strikeout) != 0 ? 1 : 0, 0);
  }
}
