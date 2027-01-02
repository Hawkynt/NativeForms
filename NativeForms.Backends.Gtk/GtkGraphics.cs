using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// An <see cref="IGraphics"/> over one <c>cairo_t*</c> — the surface handed to a single "draw"
/// callback. The owning canvas peer keeps one instance alive and <see cref="Bind"/>s it to each
/// draw's context, so a steady-state repaint allocates no managed memory. Shapes go straight to
/// Cairo; text is laid out and rendered with Pango through a single cached layout that is re-synced
/// to the current context (<c>pango_cairo_update_layout</c>) instead of created and destroyed per
/// call, and whose font description is only rebuilt when the font actually changes. The clip stack
/// is Cairo's own save/restore, so <see cref="PushClip(Rectangle)"/>/<see cref="PopClip"/> must be balanced.
/// </summary>
internal sealed partial class GtkGraphics : IGraphics, IDisposable {
  private nint _cr;

  // The reusable Pango layout plus the font identity it currently carries.
  private nint _layout;
  private string? _layoutFamily;
  private float _layoutSize;
  private FontStyle _layoutStyle;

  /// <summary>Wraps the Cairo context for the lifetime of one paint.</summary>
  internal GtkGraphics(nint cr) => this.Bind(cr);

  /// <summary>Rebinds the instance to the next draw's Cairo context — the peer-side reuse hook. Shapes
  /// are drawn without anti-aliasing in <see cref="RenderingMode.Lite"/>; text keeps its font options.</summary>
  internal void Bind(nint cr) {
    _cr = cr;
    if (cr != 0)
      NativeMethods.cairo_set_antialias(cr, Lite ? NativeMethods.CAIRO_ANTIALIAS_NONE : NativeMethods.CAIRO_ANTIALIAS_DEFAULT);
  }

  /// <summary>Set by <see cref="GtkBackend.SetLiteRendering"/>.</summary>
  internal static bool Lite { get; set; }

  /// <summary>Releases the cached Pango layout.</summary>
  public void Dispose() {
    if (_layout == 0)
      return;

    NativeMethods.g_object_unref(_layout);
    _layout = 0;
    _layoutFamily = null;
  }

  /// <inheritdoc />
  public void FillRectangle(Color color, Rectangle bounds) {
    SetSource(color);
    NativeMethods.cairo_rectangle(_cr, bounds.X, bounds.Y, bounds.Width, bounds.Height);
    NativeMethods.cairo_fill(_cr);
  }

  /// <inheritdoc />
  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (2 * thickness >= Math.Min(bounds.Width, bounds.Height)) {
      this.FillRectangle(color, bounds); // The strokes meet: nothing is left inside.
      return;
    }

    SetSource(color);
    NativeMethods.cairo_set_line_width(_cr, thickness);

    // Half the stroke in from the edge, so it lies on the pixel grid and inside the bounds.
    var inset = thickness / 2.0;
    NativeMethods.cairo_rectangle(_cr, bounds.X + inset, bounds.Y + inset, bounds.Width - thickness, bounds.Height - thickness);
    NativeMethods.cairo_stroke(_cr);
  }

  /// <inheritdoc />
  public void FillEllipse(Color color, Rectangle bounds) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return; // Cairo cannot scale to nothing, and its error would stay with the whole window's paint.

    SetSource(color);
    AddEllipsePath(bounds);
    NativeMethods.cairo_fill(_cr);
  }

  /// <inheritdoc />
  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    SetSource(color);
    NativeMethods.cairo_set_line_width(_cr, thickness);
    AddEllipsePath(bounds);
    NativeMethods.cairo_stroke(_cr);
  }

  /// <inheritdoc />
  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    radius = ClampRadius(radius, bounds);
    if (radius <= 0) {
      this.FillRectangle(color, bounds);
      return;
    }

    SetSource(color);
    AddRoundedRectPath(bounds.X, bounds.Y, bounds.Width, bounds.Height, radius);
    NativeMethods.cairo_fill(_cr);
  }

  /// <inheritdoc />
  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    radius = ClampRadius(radius, bounds);
    if (radius <= thickness / 2) {
      this.DrawRectangle(color, bounds, thickness);
      return;
    }

    SetSource(color);
    NativeMethods.cairo_set_line_width(_cr, thickness);

    // Half the stroke in from the edge, like DrawRectangle.
    var inset = thickness / 2.0;
    AddRoundedRectPath(bounds.X + inset, bounds.Y + inset, bounds.Width - thickness, bounds.Height - thickness, radius - (thickness / 2));
    NativeMethods.cairo_stroke(_cr);
  }

  /// <inheritdoc />
  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) {
    SetSource(color);
    NativeMethods.cairo_set_line_width(_cr, thickness);
    NativeMethods.cairo_move_to(_cr, x1 + 0.5, y1 + 0.5);
    NativeMethods.cairo_line_to(_cr, x2 + 0.5, y2 + 0.5);
    NativeMethods.cairo_stroke(_cr);
  }

  /// <inheritdoc />
  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    if (Strokes.Pattern(dashStyle).IsEmpty) {
      this.DrawLine(color, x1, y1, x2, y2, thickness);
      return;
    }

    ReadOnlySpan<Point> ends = [new(x1, y1), new(x2, y2)];
    this.StrokePath(color, ends, thickness, dashStyle, closed: false);
  }

  /// <inheritdoc />
  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.StrokePath(color, points, thickness, dashStyle, closed: false);

  /// <inheritdoc />
  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.StrokePath(color, points, thickness, dashStyle, closed: true);

  /// <inheritdoc />
  public void FillPolygon(Color color, ReadOnlySpan<Point> points) {
    if (points.Length < 3 || color.A == 0)
      return;

    // Vertices are pixel corners, as for FillRectangle; Cairo's default fill rule is nonzero winding.
    SetSource(color);
    NativeMethods.cairo_move_to(_cr, points[0].X, points[0].Y);
    for (var i = 1; i < points.Length; ++i)
      NativeMethods.cairo_line_to(_cr, points[i].X, points[i].Y);

    NativeMethods.cairo_close_path(_cr);
    NativeMethods.cairo_fill(_cr);
  }

  /// <inheritdoc />
  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3 || color.A == 0)
      return;

    // One path of closed sub-paths, filled once under the requested rule; the context keeps nonzero.
    SetSource(color);
    this.AddFigures(points, figureLengths);
    NativeMethods.cairo_set_fill_rule(_cr, fillMode == FillMode.Alternate ? 1 : 0);
    NativeMethods.cairo_fill(_cr);
    NativeMethods.cairo_set_fill_rule(_cr, 0);
  }

  /// <inheritdoc />
  /// <remarks>
  /// The pattern's tile (with its mirror images for a flipping wrap) is premultiplied into a Cairo image
  /// surface made for this fill, set as a surface pattern under the pattern's transform and repeated
  /// (<c>CAIRO_EXTEND_REPEAT</c>) or not at all (<c>CAIRO_EXTEND_NONE</c>) for a clamped one. The path is
  /// added first, in device space, so the transform moves only the pattern; the saved state takes the
  /// transform, source and fill rule back afterwards.
  /// </remarks>
  public unsafe void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3)
      return;

    var (width, height) = pattern.RepeatedSize;
    var surface = NativeMethods.cairo_image_surface_create(NativeMethods.CAIRO_FORMAT_ARGB32, width, height);
    if (NativeMethods.cairo_surface_status(surface) != 0) {
      NativeMethods.cairo_surface_destroy(surface);
      return;
    }

    var tile = System.Buffers.ArrayPool<int>.Shared.Rent(width * height);
    try {
      pattern.WriteRepeatedTile(tile);
      NativeMethods.cairo_surface_flush(surface);
      GtkImage.Premultiply(tile.AsSpan(0, width * height), width, height, (byte*)NativeMethods.cairo_image_surface_get_data(surface),
          NativeMethods.cairo_image_surface_get_stride(surface));
      NativeMethods.cairo_surface_mark_dirty(surface);
    } finally {
      System.Buffers.ArrayPool<int>.Shared.Return(tile);
    }

    this.AddFigures(points, figureLengths);
    NativeMethods.cairo_save(_cr);
    var m = pattern.Transform;
    var matrix = new NativeMethods.CairoMatrix(m.M11, m.M12, m.M21, m.M22, m.M31, m.M32);
    NativeMethods.cairo_transform(_cr, in matrix);
    NativeMethods.cairo_set_source_surface(_cr, surface, 0, 0);
    NativeMethods.cairo_pattern_set_extend(NativeMethods.cairo_get_source(_cr),
        pattern.Wrap == PatternWrap.Clamp ? NativeMethods.CAIRO_EXTEND_NONE : NativeMethods.CAIRO_EXTEND_REPEAT);
    NativeMethods.cairo_set_fill_rule(_cr, fillMode == FillMode.Alternate ? 1 : 0);
    NativeMethods.cairo_fill(_cr);
    NativeMethods.cairo_restore(_cr);
    NativeMethods.cairo_surface_destroy(surface);
  }

  /// <summary>Adds each closed figure of a path as a sub-path; a figure of fewer than three points adds nothing.</summary>
  private void AddFigures(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths) {
    var offset = 0;
    foreach (var length in figureLengths) {
      var count = Math.Min(Math.Max(length, 0), points.Length - offset);
      if (count >= 3) {
        NativeMethods.cairo_move_to(_cr, points[offset].X, points[offset].Y);
        for (var i = 1; i < count; ++i)
          NativeMethods.cairo_line_to(_cr, points[offset + i].X, points[offset + i].Y);
        NativeMethods.cairo_close_path(_cr);
      }

      offset += count;
      if (offset >= points.Length)
        break;
    }
  }

  /// <inheritdoc />
  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (thickness <= 0)
      return;

    NativeMethods.cairo_move_to(_cr, start.X + 0.5, start.Y + 0.5);
    NativeMethods.cairo_curve_to(_cr, control1.X + 0.5, control1.Y + 0.5, control2.X + 0.5, control2.Y + 0.5, end.X + 0.5, end.Y + 0.5);
    this.Stroke(color, thickness, dashStyle);
  }

  /// <summary>Strokes the path through <paramref name="points"/> along pixel centres, like <see cref="DrawLine(Color,int,int,int,int,int)"/>.</summary>
  private void StrokePath(Color color, ReadOnlySpan<Point> points, int thickness, DashStyle dashStyle, bool closed) {
    if (thickness <= 0 || points.Length < 2)
      return;

    NativeMethods.cairo_move_to(_cr, points[0].X + 0.5, points[0].Y + 0.5);
    for (var i = 1; i < points.Length; ++i)
      NativeMethods.cairo_line_to(_cr, points[i].X + 0.5, points[i].Y + 0.5);

    if (closed)
      NativeMethods.cairo_close_path(_cr);

    this.Stroke(color, thickness, dashStyle);
  }

  /// <summary>
  /// Strokes the current path, dashed as <paramref name="dashStyle"/> asks. The pattern starts half a
  /// pixel before the path — on the pixel edge its first point names — so the dots of a horizontal or
  /// vertical one-pixel line land on whole pixels; dashing is switched off again afterwards.
  /// </summary>
  private unsafe void Stroke(Color color, int thickness, DashStyle dashStyle) {
    SetSource(color);
    NativeMethods.cairo_set_line_width(_cr, thickness);
    var pattern = Strokes.Pattern(dashStyle);
    if (pattern.IsEmpty) {
      NativeMethods.cairo_stroke(_cr);
      return;
    }

    var dashes = stackalloc double[pattern.Length];
    for (var i = 0; i < pattern.Length; ++i)
      dashes[i] = (double)pattern[i] * thickness;

    NativeMethods.cairo_set_dash(_cr, dashes, pattern.Length, 0.5);
    NativeMethods.cairo_stroke(_cr);
    NativeMethods.cairo_set_dash(_cr, null, 0, 0);
  }

  /// <inheritdoc />
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) {
    if (string.IsNullOrEmpty(text))
      return;

    var layout = PrepareLayout(text, font);
    var (textWidth, textHeight) = LayoutSize(layout);
    var x = HorizontalOrigin(alignment, bounds, textWidth);
    var y = VerticalOrigin(alignment, bounds, textHeight);

    // Like GDI's DrawText, nothing lands outside the rectangle; text that fits needs no clip.
    var overflows = textWidth > bounds.Width || textHeight > bounds.Height;
    if (overflows)
      this.PushClip(bounds);

    SetSource(color);
    NativeMethods.cairo_move_to(_cr, x, y);
    NativeMethods.pango_cairo_show_layout(_cr, layout);

    if (overflows)
      this.PopClip();
  }

  /// <inheritdoc />
  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise) {
    if (string.IsNullOrEmpty(text))
      return;

    var layout = PrepareLayout(text, font);
    var (textWidth, textHeight) = LayoutSize(layout);
    this.PushClip(bounds);
    NativeMethods.cairo_save(_cr);
    NativeMethods.cairo_translate(_cr, bounds.X + (bounds.Width / 2.0), bounds.Y + (bounds.Height / 2.0));
    NativeMethods.cairo_rotate(_cr, clockwise ? Math.PI / 2 : -Math.PI / 2);
    SetSource(color);
    NativeMethods.cairo_move_to(_cr, -textWidth / 2.0, -textHeight / 2.0);
    NativeMethods.pango_cairo_update_layout(_cr, layout);
    NativeMethods.pango_cairo_show_layout(_cr, layout);
    NativeMethods.cairo_restore(_cr);
    this.PopClip();
  }

  /// <inheritdoc />
  public Size MeasureText(string text, Font font) {
    if (string.IsNullOrEmpty(text))
      return Size.Empty;

    var (width, height) = LayoutSize(PrepareLayout(text, font));
    return new Size(width, height);
  }

  /// <summary>
  /// The pixel size of a laid-out text: wide enough for its advances and for its ink, as tall as its
  /// lines. Shared with <see cref="GtkBackend.MeasureText"/>, so both measure the same way.
  /// </summary>
  /// <remarks>
  /// Pango's logical rectangle, which <c>pango_layout_get_pixel_size</c> answers, ends at the last
  /// advance; the ink of a slanted or overhanging last glyph (an italic, a <c>/</c>, an <c>r</c>)
  /// reaches past it, so a box sized from the logical width cut a column of ink (#427). Both edges
  /// are read in Pango units and the further one rounded up to whole pixels.
  /// </remarks>
  internal static (int Width, int Height) LayoutSize(nint layout) {
    NativeMethods.pango_layout_get_extents(layout, out var ink, out var logical);
    var right = Math.Max(logical.x + logical.width, ink.width > 0 ? ink.x + ink.width : 0);
    var top = (int)Math.Floor(logical.y / (double)NativeMethods.PANGO_SCALE);
    return (
        TextExtents.CeilingToPixels(right / (double)NativeMethods.PANGO_SCALE),
        TextExtents.CeilingToPixels((logical.y + logical.height) / (double)NativeMethods.PANGO_SCALE) - top);
  }

  /// <inheritdoc />
  public void DrawImage(IImage image, Rectangle bounds) => this.DrawImage(image, bounds, ImageScaling.Smooth);

  /// <inheritdoc />
  /// <remarks>
  /// <see cref="ImageScaling.Crisp"/> samples the nearest pixel wherever the image is not reduced in
  /// device pixels. That covers the copy an image list makes at a box's exact device size, which on a
  /// 2× window is drawn into half as many units and must come out pixel for pixel rather than through
  /// Cairo's default filter, which interpolates as soon as the mapping is anything but the identity.
  /// </remarks>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => this.DrawImage(image, bounds, scaling, mirrored: false);

  /// <inheritdoc />
  /// <remarks>The same paint with the x axis reversed: Cairo flips the source pattern, so nothing is copied.</remarks>
  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => this.DrawImage(image, bounds, scaling, mirrored: true);

  private void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, bool mirrored) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    // A bitmap surface is a Cairo image surface like any icon, so both paint the same way. A large
    // image drawn small paints from a halved copy near the drawn size (GtkImage.SurfaceFor).
    var (width, height) = (image.Width, image.Height);
    var surface = image switch {
      GtkImage native => native.SurfaceFor(bounds.Width, bounds.Height, out width, out height),
      GtkBitmapSurface offscreen => offscreen.Surface,
      _ => 0,
    };
    if (surface == 0)
      return;

    NativeMethods.cairo_save(_cr);
    NativeMethods.cairo_translate(_cr, mirrored ? bounds.Right : bounds.X, bounds.Y);
    if (mirrored)
      NativeMethods.cairo_scale(_cr, -1, 1);

    if (width > 0 && height > 0)
      NativeMethods.cairo_scale(_cr, (double)bounds.Width / width, (double)bounds.Height / height);

    NativeMethods.cairo_set_source_surface(_cr, surface, 0, 0);
    if (scaling == ImageScaling.Crisp && !this.Reduces(width, height, bounds))
      NativeMethods.cairo_pattern_set_filter(NativeMethods.cairo_get_source(_cr), NativeMethods.CAIRO_FILTER_NEAREST);
    else if (width != image.Width)
      NativeMethods.cairo_pattern_set_filter(NativeMethods.cairo_get_source(_cr), NativeMethods.CAIRO_FILTER_BILINEAR);

    NativeMethods.cairo_paint(_cr);
    NativeMethods.cairo_restore(_cr);
  }

  /// <inheritdoc />
  /// <remarks>The text is laid out and drawn as ever inside a saved state whose transformation is multiplied by <paramref name="transform"/>; Pango lays it out for that transformation.</remarks>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2 transform) {
    if (string.IsNullOrEmpty(text))
      return;

    this.Transform(transform);
    ((IGraphics)this).DrawText(text, font, color, bounds, alignment, trimming);
    NativeMethods.cairo_restore(_cr);
  }

  /// <inheritdoc />
  /// <remarks>The image is painted as ever inside a saved state whose transformation is multiplied by <paramref name="transform"/>.</remarks>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, System.Numerics.Matrix3x2 transform) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    this.Transform(transform);
    this.DrawImage(image, bounds, scaling);
    NativeMethods.cairo_restore(_cr);
  }

  /// <summary>Saves the state and multiplies the transformation by <paramref name="m"/>; the caller restores it.</summary>
  private void Transform(System.Numerics.Matrix3x2 m) {
    NativeMethods.cairo_save(_cr);
    var matrix = new NativeMethods.CairoMatrix(m.M11, m.M12, m.M21, m.M22, m.M31, m.M32);
    NativeMethods.cairo_transform(_cr, in matrix);
  }

  /// <summary>Whether a <paramref name="width"/> × <paramref name="height"/> image drawn into <paramref name="bounds"/> covers fewer device pixels than it has.</summary>
  private bool Reduces(int width, int height, Rectangle bounds) {
    var scale = this.DeviceScale;
    return bounds.Width * scale < width - 0.5 || bounds.Height * scale < height - 0.5;
  }

  /// <inheritdoc />
  /// <remarks>
  /// What one unit maps to on the target: the current transformation times the device scale of the
  /// surface being drawn on. GTK paints a widget on a 2× scale factor into a surface with a device
  /// scale of 2, which Cairo keeps apart from the transformation; an off-screen surface has none.
  /// </remarks>
  public double DeviceScale {
    get {
      if (_cr == 0)
        return 1;

      double dx = 1, dy = 0;
      NativeMethods.cairo_user_to_device_distance(_cr, ref dx, ref dy);
      var scale = Math.Sqrt((dx * dx) + (dy * dy));
      if (NativeMethods.cairo_get_group_target(_cr) is var surface && surface != 0) {
        NativeMethods.cairo_surface_get_device_scale(surface, out var deviceScale, out _);
        scale *= deviceScale;
      }

      return scale > 0 && double.IsFinite(scale) ? scale : 1;
    }
  }

  /// <inheritdoc />
  public void PushClip(Rectangle bounds) {
    NativeMethods.cairo_save(_cr);
    NativeMethods.cairo_rectangle(_cr, bounds.X, bounds.Y, bounds.Width, bounds.Height);
    NativeMethods.cairo_clip(_cr);
  }

  /// <inheritdoc />
  /// <remarks>Cairo clips to the path itself under the fill rule; the saved state takes the rule back on pop.</remarks>
  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    NativeMethods.cairo_save(_cr);
    this.AddFigures(points, figureLengths);
    NativeMethods.cairo_set_fill_rule(_cr, fillMode == FillMode.Alternate ? 1 : 0);
    NativeMethods.cairo_clip(_cr);
  }

  /// <inheritdoc />
  public void PopClip() => NativeMethods.cairo_restore(_cr);

  /// <summary>
  /// Loads text (always) and the font description (only when the font changed) into the cached
  /// layout, then re-syncs the layout with the bound Cairo context. Creating the layout on a
  /// context from the default font map — rather than from one paint's <c>cairo_t*</c> — is what
  /// makes it reusable across draw callbacks.
  /// </summary>
  private nint PrepareLayout(string text, Font font) {
    var layout = _layout;
    if (layout == 0) {
      var context = NativeMethods.pango_font_map_create_context(NativeMethods.pango_cairo_font_map_get_default());
      layout = _layout = NativeMethods.pango_layout_new(context);
      NativeMethods.g_object_unref(context); // the layout holds its own reference
    }

    NativeMethods.pango_layout_set_text(layout, text, -1);

    if (!ReferenceEquals(_layoutFamily, font.Family) || _layoutSize != font.SizeInPoints || _layoutStyle != font.Style) {
      SetFont(layout, font);
      _layoutFamily = font.Family;
      _layoutSize = font.SizeInPoints;
      _layoutStyle = font.Style;
    }

    NativeMethods.pango_cairo_update_layout(_cr, layout);
    return layout;
  }

  /// <summary>
  /// Loads text and a font description into an existing layout — shared by
  /// <see cref="GtkBackend.MeasureText"/>, which brings a fresh layout on a default Pango context
  /// so it can measure without a Cairo surface.
  /// </summary>
  internal static void ConfigureLayout(nint layout, string text, Font font) {
    NativeMethods.pango_layout_set_text(layout, text, -1);
    SetFont(layout, font);
  }

  /// <summary>Applies the Pango font description matching <paramref name="font"/>, and its lines.</summary>
  internal static void SetFont(nint layout, Font font) {
    var description = CreateFontDescription(font);
    NativeMethods.pango_layout_set_font_description(layout, description);
    NativeMethods.pango_font_description_free(description);
    NativeMethods.pango_layout_set_attributes(layout, GtkFontLines.AttributesFor(font.Style));
  }

  /// <summary>
  /// Builds a <c>PangoFontDescription</c> from a font descriptor — family, point size and the
  /// bold/italic flags (underline/strikeout are text attributes in Pango, not font properties:
  /// <see cref="GtkFontLines"/>). The caller frees it.
  /// </summary>
  internal static nint CreateFontDescription(Font font) {
    var description = NativeMethods.pango_font_description_new();
    NativeMethods.pango_font_description_set_family(description, font.Family);
    NativeMethods.pango_font_description_set_size(description, (int)(font.SizeInPoints * NativeMethods.PANGO_SCALE));
    NativeMethods.pango_font_description_set_weight(
        description,
        (font.Style & FontStyle.Bold) != 0 ? NativeMethods.PANGO_WEIGHT_BOLD : NativeMethods.PANGO_WEIGHT_NORMAL);
    NativeMethods.pango_font_description_set_style(
        description,
        (font.Style & FontStyle.Italic) != 0 ? NativeMethods.PANGO_STYLE_ITALIC : NativeMethods.PANGO_STYLE_NORMAL);
    return description;
  }

  /// <summary>Adds an ellipse inscribed in <paramref name="bounds"/> to the current path via a scaled unit-circle arc.</summary>
  private void AddEllipsePath(Rectangle bounds) {
    NativeMethods.cairo_save(_cr);
    NativeMethods.cairo_translate(_cr, bounds.X + bounds.Width / 2.0, bounds.Y + bounds.Height / 2.0);
    NativeMethods.cairo_scale(_cr, bounds.Width / 2.0, bounds.Height / 2.0);
    NativeMethods.cairo_new_sub_path(_cr); // detach from any pending point so the arc has no lead-in line
    NativeMethods.cairo_arc(_cr, 0, 0, 1, 0, 2 * Math.PI);
    NativeMethods.cairo_restore(_cr);
  }

  /// <summary>Adds a rounded-rectangle path: four quarter-circle corner arcs joined by straight edges.</summary>
  private void AddRoundedRectPath(double x, double y, double w, double h, double r) {
    const double HalfPi = Math.PI / 2;
    NativeMethods.cairo_new_sub_path(_cr); // no lead-in line from a pending point into the first corner arc
    NativeMethods.cairo_arc(_cr, x + w - r, y + r, r, -HalfPi, 0);           // top-right
    NativeMethods.cairo_arc(_cr, x + w - r, y + h - r, r, 0, HalfPi);        // bottom-right
    NativeMethods.cairo_arc(_cr, x + r, y + h - r, r, HalfPi, Math.PI);      // bottom-left
    NativeMethods.cairo_arc(_cr, x + r, y + r, r, Math.PI, 3 * HalfPi);      // top-left
    NativeMethods.cairo_close_path(_cr);
  }

  /// <summary>Limits a corner radius to half the rectangle's smaller dimension.</summary>
  private static int ClampRadius(int radius, Rectangle bounds)
      => Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);

  /// <summary>Sets the Cairo source to a solid color, mapping 0..255 channels onto 0..1.</summary>
  private void SetSource(Color color)
      => NativeMethods.cairo_set_source_rgba(_cr, color.R / 255.0, color.G / 255.0, color.B / 255.0, color.A / 255.0);

  /// <summary>Left edge of text of the given width within <paramref name="bounds"/> for the alignment.</summary>
  private static int HorizontalOrigin(ContentAlignment alignment, Rectangle bounds, int textWidth)
      => alignment switch {
        ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter
              => bounds.X + (bounds.Width - textWidth) / 2,
        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight
              => bounds.Right - textWidth,
        _ => bounds.X,
      };

  /// <summary>Top edge of text of the given height within <paramref name="bounds"/> for the alignment.</summary>
  private static int VerticalOrigin(ContentAlignment alignment, Rectangle bounds, int textHeight)
      => alignment switch {
        ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight
              => bounds.Y + (bounds.Height - textHeight) / 2,
        ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight
              => bounds.Bottom - textHeight,
        _ => bounds.Y,
      };
}
