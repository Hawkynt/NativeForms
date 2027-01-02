using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The Cairo and Pango entry points the GTK backend draws with. Cairo provides the immediate-mode
/// vector surface handed to each "draw" callback; Pango (via PangoCairo) lays out and renders text.
/// Bound with <c>[LibraryImport]</c> so nothing is marshalled by reflection at runtime.
/// </summary>
internal static partial class NativeMethods {
  private const string Cairo = "libcairo.so.2";
  private const string Pango = "libpango-1.0.so.0";
  private const string PangoCairo = "libpangocairo-1.0.so.0";
  private const string HarfBuzz = "libharfbuzz.so.0";

  /// <summary>Value of <c>CAIRO_FORMAT_ARGB32</c> — 32-bit, premultiplied, native-endian ARGB.</summary>
  internal const int CAIRO_FORMAT_ARGB32 = 0;

  /// <summary>Points-to-Pango-units factor (<c>PANGO_SCALE</c>).</summary>
  internal const int PANGO_SCALE = 1024;

  /// <summary>Value of <c>PANGO_WEIGHT_NORMAL</c>.</summary>
  internal const int PANGO_WEIGHT_NORMAL = 400;

  /// <summary>Value of <c>PANGO_WEIGHT_BOLD</c>.</summary>
  internal const int PANGO_WEIGHT_BOLD = 700;

  /// <summary>Value of <c>PANGO_STYLE_NORMAL</c> (upright).</summary>
  internal const int PANGO_STYLE_NORMAL = 0;

  /// <summary>Value of <c>PANGO_STYLE_ITALIC</c>.</summary>
  internal const int PANGO_STYLE_ITALIC = 2;

  // --- Cairo image surfaces -------------------------------------------------------------------

  /// <summary>Wraps caller-owned pixel <paramref name="data"/> in a Cairo image surface (no copy).</summary>
  [LibraryImport(Cairo)]
  internal static partial nint cairo_image_surface_create_for_data(nint data, int format, int width, int height, int stride);

  /// <summary>Returns the byte stride a row of <paramref name="width"/> pixels needs for <paramref name="format"/>.</summary>
  [LibraryImport(Cairo)]
  internal static partial int cairo_format_stride_for_width(int format, int width);

  /// <summary>Marks the whole surface dirty after its backing pixel data was written directly.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_surface_mark_dirty(nint surface);

  /// <summary>Drops one reference to a Cairo surface, freeing it when the last reference goes.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_surface_destroy(nint surface);

  /// <summary>Creates an image surface that owns its own pixel buffer, cleared to transparent black.</summary>
  [LibraryImport(Cairo)]
  internal static partial nint cairo_image_surface_create(int format, int width, int height);

  /// <summary>The surface's error status; <c>CAIRO_STATUS_SUCCESS</c> (0) when it is usable.</summary>
  [LibraryImport(Cairo)]
  internal static partial int cairo_surface_status(nint surface);

  /// <summary>Completes pending drawing so the image surface's buffer can be read directly.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_surface_flush(nint surface);

  /// <summary>The image surface's pixel buffer.</summary>
  [LibraryImport(Cairo)]
  internal static partial nint cairo_image_surface_get_data(nint surface);

  /// <summary>The byte distance between the starts of two rows of the image surface.</summary>
  [LibraryImport(Cairo)]
  internal static partial int cairo_image_surface_get_stride(nint surface);

  /// <summary>Creates a drawing context targeting <paramref name="surface"/>.</summary>
  [LibraryImport(Cairo)]
  internal static partial nint cairo_create(nint surface);

  /// <summary>Drops one reference to a drawing context.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_destroy(nint cr);

  // --- Cairo drawing state --------------------------------------------------------------------

  /// <summary>Saves the current graphics state (source, clip, transform) onto Cairo's stack.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_save(nint cr);

  /// <summary>Restores the graphics state saved by the matching <see cref="cairo_save"/>.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_restore(nint cr);

  /// <summary>Sets the current source to a solid RGBA color (components in 0..1).</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_set_source_rgba(nint cr, double red, double green, double blue, double alpha);

  /// <summary>Uses <paramref name="surface"/> as the current source, offset by (<paramref name="x"/>, <paramref name="y"/>).</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_set_source_surface(nint cr, nint surface, double x, double y);

  /// <summary>The current source pattern of <paramref name="cr"/>, owned by the context (no reference added).</summary>
  [LibraryImport(Cairo)]
  internal static partial nint cairo_get_source(nint cr);

  /// <summary>Sets how <paramref name="pattern"/> is sampled when it is scaled.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_pattern_set_filter(nint pattern, int filter);

  /// <summary>Sets what <paramref name="pattern"/> paints beyond its own extent.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_pattern_set_extend(nint pattern, int extend);

  /// <summary><c>CAIRO_EXTEND_NONE</c>: nothing beyond the pattern's extent.</summary>
  internal const int CAIRO_EXTEND_NONE = 0;

  /// <summary><c>CAIRO_EXTEND_REPEAT</c>: the pattern tiled.</summary>
  internal const int CAIRO_EXTEND_REPEAT = 1;

  /// <summary>A <c>cairo_matrix_t</c>: x' = xx·x + xy·y + x0, y' = yx·x + yy·y + y0.</summary>
  [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
  internal readonly record struct CairoMatrix(double Xx, double Yx, double Xy, double Yy, double X0, double Y0);

  /// <summary>Applies <paramref name="matrix"/> to the user space, before the current transformation.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_transform(nint cr, in CairoMatrix matrix);

  /// <summary><c>CAIRO_FILTER_BILINEAR</c>: linear interpolation in two dimensions, no area filtering.</summary>
  internal const int CAIRO_FILTER_BILINEAR = 4;

  /// <summary><c>CAIRO_FILTER_NEAREST</c>: the nearest source pixel, no interpolation at all.</summary>
  internal const int CAIRO_FILTER_NEAREST = 3;

  /// <summary>Maps a distance from user space through the current transformation, without translation. The surface's device scale is not part of it.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_user_to_device_distance(nint cr, ref double dx, ref double dy);

  /// <summary>The surface <paramref name="cr"/> currently draws on — the innermost pushed group, else its target. Owned by the context.</summary>
  [LibraryImport(Cairo)]
  internal static partial nint cairo_get_group_target(nint cr);

  /// <summary>The device scale of <paramref name="surface"/>: 2 for a GDK window surface under a scale factor of 2.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_surface_get_device_scale(nint surface, out double xScale, out double yScale);

  /// <summary>Sets how many device pixels <paramref name="surface"/> has per unit: a surface of twice an icon's pixels at a scale of 2 is drawn at the icon's own size, pixel for pixel on a 2× window.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_surface_set_device_scale(nint surface, double xScale, double yScale);

  /// <summary><c>CAIRO_ANTIALIAS_DEFAULT</c>: the backend's usual anti-aliasing.</summary>
  internal const int CAIRO_ANTIALIAS_DEFAULT = 0;

  /// <summary><c>CAIRO_ANTIALIAS_NONE</c>: hard pixel edges.</summary>
  internal const int CAIRO_ANTIALIAS_NONE = 1;

  /// <summary>Sets how shapes are anti-aliased; text keeps its own font options.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_set_antialias(nint cr, int antialias);

  /// <summary>Sets the line width used by <see cref="cairo_stroke"/>.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_set_line_width(nint cr, double width);

  /// <summary>Adds a rectangle sub-path to the current path.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_rectangle(nint cr, double x, double y, double width, double height);

  /// <summary>Begins a new sub-path at the given point.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_move_to(nint cr, double x, double y);

  /// <summary>Adds a line to the current path from the current point to the given point.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_line_to(nint cr, double x, double y);

  /// <summary>Adds a circular arc sub-path centered at (<paramref name="xc"/>, <paramref name="yc"/>).</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_arc(nint cr, double xc, double yc, double radius, double angle1, double angle2);

  /// <summary>Begins a new sub-path so a following <c>cairo_arc</c> does not draw a connecting line from
  /// the previous current point into the arc's start.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_new_sub_path(nint cr);

  /// <summary>Sets the rule a fill decides what is inside by: 0 nonzero winding, 1 even-odd.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_set_fill_rule(nint cr, int fillRule);

  /// <summary>Closes the current sub-path with a straight line back to its starting point.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_close_path(nint cr);

  /// <summary>Adds a cubic Bezier spline from the current point to (<paramref name="x3"/>, <paramref name="y3"/>).</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_curve_to(nint cr, double x1, double y1, double x2, double y2, double x3, double y3);

  /// <summary>
  /// Sets the dash pattern for strokes: alternating on/off lengths, <paramref name="offset"/> into
  /// the pattern at the start of each stroke. A count of 0 turns dashing off.
  /// </summary>
  [LibraryImport(Cairo)]
  internal static unsafe partial void cairo_set_dash(nint cr, double* dashes, int count, double offset);

  /// <summary>Fills the current path with the current source and clears the path.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_fill(nint cr);

  /// <summary>Strokes the current path with the current source/line width and clears the path.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_stroke(nint cr);

  /// <summary>Intersects the clip region with the current path, then clears the path.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_clip(nint cr);

  /// <summary>Paints the current source everywhere within the clip region.</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_paint(nint cr);

  /// <summary>Translates the coordinate system by (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_translate(nint cr, double tx, double ty);

  /// <summary>Scales the coordinate system by (<paramref name="sx"/>, <paramref name="sy"/>).</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_scale(nint cr, double sx, double sy);

  /// <summary>Rotates the coordinate system by <paramref name="angle"/> radians (clockwise on a y-down surface).</summary>
  [LibraryImport(Cairo)]
  internal static partial void cairo_rotate(nint cr, double angle);

  // --- Pango text layout ----------------------------------------------------------------------

  /// <summary>Creates a <c>PangoLayout</c> wired to the Cairo context's font options and resolution.</summary>
  [LibraryImport(PangoCairo)]
  internal static partial nint pango_cairo_create_layout(nint cr);

  /// <summary>Renders a laid-out <c>PangoLayout</c> at the Cairo current point using the current source.</summary>
  [LibraryImport(PangoCairo)]
  internal static partial void pango_cairo_show_layout(nint cr, nint layout);

  /// <summary>Re-syncs a layout with a Cairo context's font options and resolution — the call that
  /// lets one long-lived layout be reused across draw callbacks with differing contexts.</summary>
  [LibraryImport(PangoCairo)]
  internal static partial void pango_cairo_update_layout(nint cr, nint layout);

  /// <summary>Returns the default PangoCairo font map (owned by Pango; do not unref).</summary>
  [LibraryImport(PangoCairo)]
  internal static partial nint pango_cairo_font_map_get_default();

  /// <summary>Creates a new <c>PangoContext</c> connected to the font map; caller unrefs it.</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_font_map_create_context(nint fontMap);

  /// <summary>Loads the font of the map closest to the description; the caller unrefs it.</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_font_map_load_font(nint fontMap, nint context, nint description);

  /// <summary>The font's HarfBuzz side (owned by the font; Pango 1.44).</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_font_get_hb_font(nint font);

  /// <summary>The face of a HarfBuzz font (owned by the font).</summary>
  [LibraryImport(HarfBuzz)]
  internal static partial nint hb_font_get_face(nint font);

  /// <summary>A table of the face by its tag, first letter highest; an empty blob when it has none. The caller destroys it.</summary>
  [LibraryImport(HarfBuzz)]
  internal static partial nint hb_face_reference_table(nint face, uint tag);

  /// <summary>The blob's bytes, valid until it is destroyed.</summary>
  [LibraryImport(HarfBuzz)]
  internal static partial nint hb_blob_get_data(nint blob, out uint length);

  /// <summary>Drops a reference to the blob.</summary>
  [LibraryImport(HarfBuzz)]
  internal static partial void hb_blob_destroy(nint blob);

  /// <summary>Creates an empty <c>PangoLayout</c> for the given context; caller unrefs it.</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_layout_new(nint context);

  /// <summary>Sets the layout's text; <paramref name="length"/> of -1 means the whole NUL-terminated string.</summary>
  [LibraryImport(Pango, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void pango_layout_set_text(nint layout, string text, int length);

  /// <summary>Sets the font a layout renders with (a copy is taken; the description may be freed after).</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_layout_set_font_description(nint layout, nint description);

  /// <summary>Sets the attributes of the layout's text, replacing the ones it had; 0 clears them. The layout takes its own reference.</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_layout_set_attributes(nint layout, nint attributes);

  /// <summary>Creates an empty attribute list, owned by the caller.</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_attr_list_new();

  /// <summary>Adds an attribute to the list, which owns it from then on.</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_attr_list_insert(nint list, nint attribute);

  /// <summary>An underline over the whole text.</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_attr_underline_new(int underline);

  /// <summary>A strikeout over the whole text.</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_attr_strikethrough_new(int strikethrough);

  /// <summary>Reads the layout's rendered size, rounded up to whole device pixels.</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_layout_get_pixel_size(nint layout, out int width, out int height);

  /// <summary>A rectangle in Pango units (1/<see cref="PANGO_SCALE"/> of a pixel), as
  /// <see cref="pango_layout_get_extents"/> fills it in.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct PangoRectangle {
    /// <summary>The left edge.</summary>
    public int x;

    /// <summary>The top edge.</summary>
    public int y;

    /// <summary>The width.</summary>
    public int width;

    /// <summary>The height.</summary>
    public int height;
  }

  /// <summary>Reads the layout's ink rectangle (what is painted) and logical rectangle (the advances
  /// and line height), in Pango units relative to the layout's origin.</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_layout_get_extents(nint layout, out PangoRectangle ink, out PangoRectangle logical);

  /// <summary>Allocates an empty, mutable <c>PangoFontDescription</c>.</summary>
  [LibraryImport(Pango)]
  internal static partial nint pango_font_description_new();

  /// <summary>Frees a <c>PangoFontDescription</c>.</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_font_description_free(nint description);

  /// <summary>Sets the font family name (UTF-8).</summary>
  [LibraryImport(Pango, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void pango_font_description_set_family(nint description, string family);

  /// <summary>Sets the font size in Pango units (points * <see cref="PANGO_SCALE"/>).</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_font_description_set_size(nint description, int size);

  /// <summary>Sets the font weight (for example <see cref="PANGO_WEIGHT_BOLD"/>).</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_font_description_set_weight(nint description, int weight);

  /// <summary>Sets the font slant (for example <see cref="PANGO_STYLE_ITALIC"/>).</summary>
  [LibraryImport(Pango)]
  internal static partial void pango_font_description_set_style(nint description, int style);
}
