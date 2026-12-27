using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Font = Hawkynt.NativeForms.Drawing.Font;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;

namespace Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

/// <summary>
/// WinForms' <c>System.Windows.Forms.VisualStyles.VisualStyleRenderer</c> over the toolkit's theme: an element of
/// the common control classes (button, edit, combo box, scroll bar, spin, header, tree, progress, track bar, tab) is
/// drawn as its <see cref="ThemePart"/>, which the platform's visual style paints where the surface has one and the
/// toolkit paints from <see cref="ITheme"/> elsewhere; the other classes (window captions and frames, task-dialog
/// panels, bars, menus) are painted from the theme's colours. Text, fonts, colours, sizes and margins come from the
/// theme too, so owner-draw code ported from WinForms looks native on every backend.
/// </summary>
/// <remarks>
/// The element's class names and part and state numbers are WinForms' (<see cref="VisualStyleElement"/>). The
/// uxtheme handle (<c>Handle</c>) has no counterpart: no backend opens one.
/// </remarks>
public sealed class VisualStyleRenderer {
  private ElementKind _kind;
  private ThemePart _part;
  private ThemePartState _state;

  /// <summary>A renderer for <paramref name="element"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="element"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The element's class is not one the renderer draws.</exception>
  public VisualStyleRenderer(VisualStyleElement element)
      : this((element ?? throw new ArgumentNullException(nameof(element))).ClassName, element.Part, element.State) { }

  /// <summary>A renderer for the element of this class, part and state.</summary>
  /// <exception cref="ArgumentException">The class is not one the renderer draws.</exception>
  public VisualStyleRenderer(string className, int part, int state) {
    this.Class = string.Empty;
    this.SetParameters(className, part, state);
  }

  /// <summary>Always <see langword="true"/>: every backend draws in its platform's own style.</summary>
  public static bool IsSupported => true;

  /// <summary>Whether the renderer draws <paramref name="element"/>: its class is one of the uxtheme classes WinForms lists, or a task-dialog or text style.</summary>
  public static bool IsElementDefined(VisualStyleElement element) {
    ArgumentNullException.ThrowIfNull(element);
    return VisualStyleParts.IsDefined(element.ClassName);
  }

  /// <summary>The element's class name.</summary>
  public string Class { get; private set; }

  /// <summary>The element's part.</summary>
  public int Part { get; private set; }

  /// <summary>The element's state.</summary>
  public int State { get; private set; }

  /// <summary>Always 0: drawing through the theme does not fail.</summary>
  public int LastHResult => 0;

  /// <summary>Draws another element from now on.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="element"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The element's class is not one the renderer draws.</exception>
  public void SetParameters(VisualStyleElement element) {
    ArgumentNullException.ThrowIfNull(element);
    this.SetParameters(element.ClassName, element.Part, element.State);
  }

  /// <summary>Draws the element of this class, part and state from now on.</summary>
  /// <exception cref="ArgumentException">The class is not one the renderer draws.</exception>
  public void SetParameters(string className, int part, int state) {
    if (!VisualStyleParts.IsDefined(className))
      throw new ArgumentException($"The visual style element '{className}' ({part}, {state}) is not defined.", nameof(className));

    (this.Class, this.Part, this.State) = (className, part, state);
    _kind = VisualStyleParts.Resolve(className, part, state, out _part, out _state);
  }

  private static ITheme Theme => Application.Theme ?? Application.SystemTheme;

  // ---- drawing ------------------------------------------------------------------------------------

  /// <summary>Draws the element's background into <paramref name="bounds"/>.</summary>
  public void DrawBackground(Graphics dc, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(dc);
    this.Paint(dc, dc.DeviceRect(bounds));
  }

  /// <summary>Draws the element's background into <paramref name="bounds"/>, only where it meets <paramref name="clipRectangle"/>.</summary>
  public void DrawBackground(Graphics dc, Rectangle bounds, Rectangle clipRectangle) {
    ArgumentNullException.ThrowIfNull(dc);
    if (!bounds.IntersectsWith(clipRectangle))
      return;

    var surface = dc.Surface;
    surface.PushClip(dc.DeviceRect(clipRectangle));
    try {
      this.Paint(dc, dc.DeviceRect(bounds));
    } finally {
      surface.PopClip();
    }
  }

  private void Paint(Graphics dc, Rectangle device) {
    if (device.Width <= 0 || device.Height <= 0)
      return;

    var theme = Theme;
    var g = dc.Surface;
    switch (_kind) {
      case ElementKind.Part:
        g.Draw(theme, _part, _state, device);
        break;
      case ElementKind.Page:
        g.FillRectangle(theme.WindowBackground, device);
        break;
      case ElementKind.Footer:
        g.FillRectangle(theme.ControlBackground, device);
        g.DrawLine(theme.Border, device.X, device.Y, device.Right - 1, device.Y);
        break;
      case ElementKind.Caption:
        g.FillRectangle((_state & ThemePartState.Disabled) != 0 ? theme.ControlBackground : theme.Accent, device);
        break;
      case ElementKind.Frame:
        g.FillRectangle(theme.Border, device);
        break;
      case ElementKind.Ticks: {
        var vertical = this.Part == 10;
        if (vertical)
          g.DrawLine(theme.Border, device.X + (device.Width / 2), device.Y, device.X + (device.Width / 2), device.Bottom - 1);
        else
          g.DrawLine(theme.Border, device.X, device.Y + (device.Height / 2), device.Right - 1, device.Y + (device.Height / 2));
        break;
      }
      case ElementKind.Caret:
        g.FillRectangle(theme.ControlText, device);
        break;
      case ElementKind.Text:
        break;
      default:
        g.FillRectangle(theme.ControlBackground, device);
        break;
    }
  }

  /// <summary>
  /// Draws an edge on the sides <paramref name="edges"/> names, in <paramref name="style"/>'s light and dark shades
  /// of the theme's control colour, and returns what is left inside it.
  /// </summary>
  public Rectangle DrawEdge(Graphics dc, Rectangle bounds, Edges edges, EdgeStyle style, EdgeEffects effects) {
    ArgumentNullException.ThrowIfNull(dc);
    var theme = Theme;
    var face = theme.ControlBackground;
    var mono = (effects & EdgeEffects.Mono) != 0;
    var flat = (effects & EdgeEffects.Flat) != 0;
    Color light = new HlsColor(face).Lighter(1), soft = new HlsColor(face).Lighter(0.5f), shadow = new HlsColor(face).Darker(0.5f), dark = new HlsColor(face).Darker(1);
    if (mono)
      (light, soft, shadow, dark) = (theme.Border, theme.Border, theme.Border, theme.Border);
    else if (flat)
      (light, soft, dark) = (shadow, face, shadow);

    // The outer ring, then the inner one: raised is light over dark, sunken dark over light; etched and bump mix them.
    var (outerTopLeft, outerBottomRight, innerTopLeft, innerBottomRight) = style switch {
      EdgeStyle.Sunken => (shadow, light, dark, soft),
      EdgeStyle.Etched => (shadow, light, light, shadow),
      EdgeStyle.Bump => (light, shadow, shadow, light),
      _ => (soft, dark, light, shadow),
    };

    if ((effects & EdgeEffects.FillInterior) != 0)
      dc.Fill(face, bounds);
    var rect = bounds;
    Ring(dc, rect, edges, outerTopLeft, outerBottomRight);
    rect = Shrink(rect, edges);
    if (!mono) {
      Ring(dc, rect, edges, innerTopLeft, innerBottomRight);
      rect = Shrink(rect, edges);
    }

    return rect;

    static void Ring(Graphics dc, Rectangle r, Edges edges, Color topLeft, Color bottomRight) {
      if (r.Width <= 0 || r.Height <= 0)
        return;
      if ((edges & Edges.Top) != 0)
        dc.Fill(topLeft, new Rectangle(r.X, r.Y, r.Width, 1));
      if ((edges & Edges.Left) != 0)
        dc.Fill(topLeft, new Rectangle(r.X, r.Y, 1, r.Height));
      if ((edges & Edges.Bottom) != 0)
        dc.Fill(bottomRight, new Rectangle(r.X, r.Bottom - 1, r.Width, 1));
      if ((edges & Edges.Right) != 0)
        dc.Fill(bottomRight, new Rectangle(r.Right - 1, r.Y, 1, r.Height));
    }

    static Rectangle Shrink(Rectangle r, Edges edges) {
      var left = (edges & Edges.Left) != 0 ? 1 : 0;
      var top = (edges & Edges.Top) != 0 ? 1 : 0;
      var right = (edges & Edges.Right) != 0 ? 1 : 0;
      var bottom = (edges & Edges.Bottom) != 0 ? 1 : 0;
      return new(r.X + left, r.Y + top, Math.Max(0, r.Width - left - right), Math.Max(0, r.Height - top - bottom));
    }
  }

  /// <summary>Draws <paramref name="image"/> into <paramref name="imageRectangle"/>.</summary>
  public void DrawImage(Graphics g, Rectangle imageRectangle, IImage image) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(image);
    g.DrawImage(image, imageRectangle);
  }

  /// <summary>Draws the image at <paramref name="imageIndex"/> of <paramref name="imageList"/> into <paramref name="imageRectangle"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The list has no image at that index.</exception>
  public void DrawImage(Graphics g, Rectangle imageRectangle, ImageList imageList, int imageIndex) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(imageList);
    if (imageIndex < 0 || imageIndex >= imageList.Images.Count)
      throw new ArgumentOutOfRangeException(nameof(imageIndex), imageIndex, null);
    g.DrawImage(imageList.Images[imageIndex], imageRectangle);
  }

  /// <summary>Fills <paramref name="bounds"/> with the background of <paramref name="childControl"/>'s parent, which a part with see-through corners shows.</summary>
  public void DrawParentBackground(Graphics dc, Rectangle bounds, Control childControl) {
    ArgumentNullException.ThrowIfNull(dc);
    ArgumentNullException.ThrowIfNull(childControl);
    if (childControl.Parent is { } parent)
      dc.Fill(parent.BackColor, bounds);
  }

  /// <summary>Draws <paramref name="textToDraw"/> in the element's font and colour.</summary>
  public void DrawText(Graphics dc, Rectangle bounds, string? textToDraw) => this.DrawText(dc, bounds, textToDraw, false, TextFormatFlags.HorizontalCenter);

  /// <summary>Draws <paramref name="textToDraw"/> in the element's font and colour, or in the disabled colour.</summary>
  public void DrawText(Graphics dc, Rectangle bounds, string? textToDraw, bool drawDisabled) => this.DrawText(dc, bounds, textToDraw, drawDisabled, TextFormatFlags.HorizontalCenter);

  /// <summary>Draws <paramref name="textToDraw"/> in the element's font and colour, or in the disabled colour, as <paramref name="flags"/> say.</summary>
  public void DrawText(Graphics dc, Rectangle bounds, string? textToDraw, bool drawDisabled, TextFormatFlags flags) {
    ArgumentNullException.ThrowIfNull(dc);
    var theme = Theme;
    TextRenderer.DrawText(dc, textToDraw, this.Font(theme), bounds, drawDisabled ? theme.DisabledText : this.TextColor(theme), flags);
  }

  // ---- measuring ----------------------------------------------------------------------------------

  /// <summary>The space the text takes on one line per hard break, in the element's font.</summary>
  public Rectangle GetTextExtent(Graphics dc, string? textToDraw, TextFormatFlags flags) {
    ArgumentNullException.ThrowIfNull(dc);
    return new(Point.Empty, TextRenderer.MeasureText(dc, textToDraw, this.Font(Theme), Size.Empty, flags));
  }

  /// <summary>The space the text takes inside <paramref name="bounds"/>, wrapped at its width with <see cref="TextFormatFlags.WordBreak"/>, at its top left.</summary>
  public Rectangle GetTextExtent(Graphics dc, Rectangle bounds, string? textToDraw, TextFormatFlags flags) {
    ArgumentNullException.ThrowIfNull(dc);
    return new(bounds.Location, TextRenderer.MeasureText(dc, textToDraw, this.Font(Theme), bounds.Size, flags));
  }

  /// <summary>The metrics of the element's font.</summary>
  public TextMetrics GetTextMetrics(Graphics dc) {
    ArgumentNullException.ThrowIfNull(dc);
    var font = this.Font(Theme);
    var height = TextRenderer.MeasureText(dc, "Ag", font).Height;
    var ascent = (height * 4 + 2) / 5;
    return new() {
      Height = height,
      Ascent = ascent,
      Descent = height - ascent,
      AverageCharWidth = TextRenderer.MeasureText(dc, "x", font).Width,
      MaxCharWidth = TextRenderer.MeasureText(dc, "W", font).Width,
      Weight = (font.Style & FontStyle.Bold) != 0 ? 700 : 400,
      Italic = (font.Style & FontStyle.Italic) != 0,
      Underlined = (font.Style & FontStyle.Underline) != 0,
      StruckOut = (font.Style & FontStyle.Strikeout) != 0,
      DigitizedAspectX = (int)dc.DpiX,
      DigitizedAspectY = (int)dc.DpiY,
      FirstChar = ' ',
      LastChar = '\uFFFF',
      DefaultChar = '?',
      BreakChar = ' ',
      PitchAndFamily = TextMetricsPitchAndFamilyValues.Vector | TextMetricsPitchAndFamilyValues.TrueType,
      CharSet = TextMetricsCharacterSet.Default,
    };
  }

  /// <summary>The element's size: a glyph's or a button's own, or <paramref name="bounds"/>' for <see cref="ThemeSizeType.Draw"/>.</summary>
  public Size GetPartSize(Graphics dc, Rectangle bounds, ThemeSizeType type) {
    ArgumentNullException.ThrowIfNull(dc);
    return this.TrueSize() ?? bounds.Size;
  }

  /// <summary>The element's own size: a glyph's or a button's, or nothing for a part that takes the size it is given.</summary>
  public Size GetPartSize(Graphics dc, ThemeSizeType type) {
    ArgumentNullException.ThrowIfNull(dc);
    return this.TrueSize() ?? Size.Empty;
  }

  private Size? TrueSize() {
    if (_kind != ElementKind.Part)
      return null;

    var theme = Theme;
    return _part switch {
      ThemePart.CheckBox or ThemePart.RadioButton => new(theme.CheckBoxSize, theme.CheckBoxSize),
      ThemePart.TreeGlyphCollapsed or ThemePart.TreeGlyphExpanded => new(9, 9),
      ThemePart.ScrollBarArrowUp or ThemePart.ScrollBarArrowDown or ThemePart.ScrollBarArrowLeft or ThemePart.ScrollBarArrowRight
          or ThemePart.ScrollBarSizeBox or ThemePart.ComboDropDownButton => new(theme.ScrollBarSize, theme.ScrollBarSize),
      ThemePart.SpinUp or ThemePart.SpinDown => new(theme.ScrollBarSize, theme.ScrollBarSize / 2),
      ThemePart.ScrollBarGripperHorizontal or ThemePart.ScrollBarGripperVertical => new(8, 8),
      ThemePart.TrackBarThumbHorizontal or ThemePart.TrackBarThumbUp or ThemePart.TrackBarThumbDown => new(11, 21),
      ThemePart.TrackBarThumbVertical or ThemePart.TrackBarThumbLeft or ThemePart.TrackBarThumbRight => new(21, 11),
      _ => null,
    };
  }

  /// <summary>How far the element's content keeps from its edges.</summary>
  private Padding ContentMargins() => _kind != ElementKind.Part ? new(0, 0, 0, 0) : _part switch {
    ThemePart.PushButton => new(3, 3, 3, 3),
    ThemePart.TextField or ThemePart.GroupBox or ThemePart.TabPane or ThemePart.TabItem or ThemePart.ProgressTrack or ThemePart.ProgressTrackVertical
        or ThemePart.TrackBarTrackHorizontal or ThemePart.TrackBarTrackVertical or ThemePart.HeaderItem => new(1, 1, 1, 1),
    _ => new(0, 0, 0, 0),
  };

  /// <summary>The part of <paramref name="bounds"/> inside the element's border, where its content goes.</summary>
  public Rectangle GetBackgroundContentRectangle(Graphics dc, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(dc);
    var m = this.ContentMargins();
    return new(bounds.X + m.Left, bounds.Y + m.Top, Math.Max(0, bounds.Width - m.Left - m.Right), Math.Max(0, bounds.Height - m.Top - m.Bottom));
  }

  /// <summary>The whole element around content of <paramref name="contentBounds"/>: the inverse of <see cref="GetBackgroundContentRectangle"/>.</summary>
  public Rectangle GetBackgroundExtent(Graphics dc, Rectangle contentBounds) {
    ArgumentNullException.ThrowIfNull(dc);
    var m = this.ContentMargins();
    return new(contentBounds.X - m.Left, contentBounds.Y - m.Top, contentBounds.Width + m.Left + m.Right, contentBounds.Height + m.Top + m.Bottom);
  }

  /// <summary>The region the element covers: its bounds.</summary>
  public Region GetBackgroundRegion(Graphics dc, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(dc);
    return new(bounds);
  }

  /// <summary>Where <paramref name="pt"/> lies on the element drawn into <paramref name="backgroundRectangle"/>.</summary>
  public HitTestCode HitTestBackground(Graphics dc, Rectangle backgroundRectangle, Point pt, HitTestOptions options) {
    ArgumentNullException.ThrowIfNull(dc);
    return backgroundRectangle.Contains(pt) ? HitTestCode.Client : HitTestCode.Nowhere;
  }

  /// <summary>Where <paramref name="pt"/> lies on the element drawn into <paramref name="region"/>.</summary>
  public HitTestCode HitTestBackground(Graphics g, Rectangle backgroundRectangle, Region region, Point pt, HitTestOptions options) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(region);
    return region.IsVisible(pt) ? HitTestCode.Client : HitTestCode.Nowhere;
  }

  /// <summary>Whether the element leaves parts of its bounds unpainted, so the parent shows through (glyphs, pointed thumbs, text).</summary>
  public bool IsBackgroundPartiallyTransparent() => _kind switch {
    ElementKind.Text or ElementKind.Ticks or ElementKind.Caret => true,
    ElementKind.Part => _part is ThemePart.CheckBox or ThemePart.RadioButton or ThemePart.TreeGlyphCollapsed or ThemePart.TreeGlyphExpanded
        or ThemePart.TrackBarThumbUp or ThemePart.TrackBarThumbDown or ThemePart.TrackBarThumbLeft or ThemePart.TrackBarThumbRight
        or ThemePart.GroupBox or ThemePart.TabItem or ThemePart.ScrollBarGripperHorizontal or ThemePart.ScrollBarGripperVertical,
    _ => false,
  };

  // ---- properties ---------------------------------------------------------------------------------

  /// <summary>A yes-or-no property: whether the element is see-through, fills its background or is a border only.</summary>
  public bool GetBoolean(BooleanProperty prop) => prop switch {
    BooleanProperty.Transparent => this.IsBackgroundPartiallyTransparent(),
    BooleanProperty.BackgroundFill => !this.IsBackgroundPartiallyTransparent(),
    BooleanProperty.BorderOnly => _kind == ElementKind.Part && _part == ThemePart.GroupBox,
    BooleanProperty.GlyphTransparent or BooleanProperty.GlyphOnly => _kind == ElementKind.Part && _part is ThemePart.CheckBox or ThemePart.RadioButton,
    _ => false,
  };

  /// <summary>A colour of the element, from the theme.</summary>
  public Color GetColor(ColorProperty prop) {
    var theme = Theme;
    var face = this.FillColor(theme);
    return prop switch {
      ColorProperty.BorderColor or ColorProperty.BorderColorHint or ColorProperty.TextBorderColor => theme.Border,
      ColorProperty.FillColor or ColorProperty.FillColorHint or ColorProperty.EdgeFillColor
          or ColorProperty.GradientColor1 or ColorProperty.GradientColor2 or ColorProperty.GradientColor3 or ColorProperty.GradientColor4 or ColorProperty.GradientColor5 => face,
      ColorProperty.TextColor or ColorProperty.GlyphTextColor => this.TextColor(theme),
      ColorProperty.EdgeLightColor => new HlsColor(theme.ControlBackground).Lighter(0.5f),
      ColorProperty.EdgeHighlightColor => new HlsColor(theme.ControlBackground).Lighter(1),
      ColorProperty.EdgeShadowColor => new HlsColor(theme.ControlBackground).Darker(0.5f),
      ColorProperty.EdgeDarkShadowColor => new HlsColor(theme.ControlBackground).Darker(1),
      ColorProperty.AccentColorHint or ColorProperty.GlowColor => theme.Accent,
      ColorProperty.ShadowColor or ColorProperty.TextShadowColor => theme.DisabledText,
      _ => Color.Empty,
    };
  }

  private Color FillColor(ITheme theme) => _kind switch {
    ElementKind.Page => theme.WindowBackground,
    ElementKind.Caption => (_state & ThemePartState.Disabled) != 0 ? theme.ControlBackground : theme.Accent,
    ElementKind.Part => _part switch {
      ThemePart.TextField or ThemePart.ProgressTrack or ThemePart.ProgressTrackVertical => theme.FieldBackground,
      ThemePart.ProgressFill or ThemePart.ProgressFillVertical => theme.Accent,
      ThemePart.TabPane => theme.WindowBackground,
      ThemePart.HeaderItem => theme.HeaderBackground,
      _ => theme.ControlBackground,
    },
    _ => theme.ControlBackground,
  };

  private Color TextColor(ITheme theme) {
    if ((_state & ThemePartState.Disabled) != 0 && _kind == ElementKind.Part)
      return theme.DisabledText;
    return _kind switch {
      ElementKind.Caption => (_state & ThemePartState.Disabled) != 0 ? theme.DisabledText : theme.SelectionText,
      // The task dialog's main instruction and links stand out in the accent.
      ElementKind.Text when this.Part is 1 or 6 => theme.Accent,
      ElementKind.Part when _part == ThemePart.HeaderItem => theme.HeaderText,
      _ => theme.ControlText,
    };
  }

  /// <summary>The element's font: the theme's, larger for a task dialog's main instruction, bold for a caption or a body title.</summary>
  private Font Font(ITheme theme) {
    var font = theme.DefaultFont;
    return _kind switch {
      ElementKind.Text when this.Part == 1 => new Font(font.Family, font.SizeInPoints * 4 / 3, font.Style),
      ElementKind.Text when this.Part == 3 => font.WithStyle(font.Style | FontStyle.Bold),
      ElementKind.Caption => font.WithStyle(font.Style | FontStyle.Bold),
      _ => font,
    };
  }

  /// <summary>An enumerated property, as the theme draws the element: its background type, border, fill, sizing and alignment.</summary>
  public int GetEnumValue(EnumProperty prop) => prop switch {
    EnumProperty.BackgroundType => (int)(_kind == ElementKind.Text ? BackgroundType.None : BackgroundType.BorderFill),
    EnumProperty.SizingType => (int)SizingType.Stretch,
    EnumProperty.ContentAlignment => (int)(_kind == ElementKind.Part && _part is ThemePart.PushButton or ThemePart.TabItem ? ContentAlignment.Center : ContentAlignment.Left),
    EnumProperty.VerticalAlignment => (int)VerticalAlignment.Center,
    EnumProperty.GlyphType => (int)(_kind == ElementKind.Part && _part is ThemePart.CheckBox or ThemePart.RadioButton ? GlyphType.ImageGlyph : GlyphType.None),
    _ => 0,
  };

  /// <summary>Always empty: the theme draws from no image files.</summary>
  public string GetFilename(FilenameProperty prop) => string.Empty;

  /// <summary>The element's font.</summary>
  public Font GetFont(Graphics dc, FontProperty prop) {
    ArgumentNullException.ThrowIfNull(dc);
    return this.Font(Theme);
  }

  /// <summary>A number of the element: its border size, corner radius, progress chunk and gap, size.</summary>
  public int GetInteger(IntegerProperty prop) {
    var theme = Theme;
    return prop switch {
      IntegerProperty.ImageCount => 1,
      IntegerProperty.AlphaLevel or IntegerProperty.AlphaThreshold => 255,
      IntegerProperty.BorderSize => this.ContentMargins().Left > 0 ? 1 : 0,
      IntegerProperty.RoundCornerWidth or IntegerProperty.RoundCornerHeight => _kind == ElementKind.Part && _part == ThemePart.PushButton ? theme.ButtonCornerRadius : 0,
      IntegerProperty.ProgressChunkSize => 8,
      IntegerProperty.ProgressSpaceSize => 2,
      IntegerProperty.Width => this.TrueSize()?.Width ?? 0,
      IntegerProperty.Height => this.TrueSize()?.Height ?? 0,
      IntegerProperty.MinDpi1 or IntegerProperty.MinDpi2 or IntegerProperty.MinDpi3 or IntegerProperty.MinDpi4 or IntegerProperty.MinDpi5 => 96,
      _ => 0,
    };
  }

  /// <summary>The element's margins: the content margins keep its content off the border; the others are none.</summary>
  public Padding GetMargins(Graphics dc, MarginProperty prop) {
    ArgumentNullException.ThrowIfNull(dc);
    return prop == MarginProperty.ContentMargins ? this.ContentMargins() : new(0, 0, 0, 0);
  }

  /// <summary>A point of the element: its minimum size for the minimum-size properties, else none.</summary>
  public Point GetPoint(PointProperty prop) => prop is PointProperty.MinSize or PointProperty.MinSize1 or PointProperty.MinSize2 or PointProperty.MinSize3
      or PointProperty.MinSize4 or PointProperty.MinSize5 && this.TrueSize() is { } size ? new(size.Width, size.Height) : Point.Empty;

  /// <summary>Always empty: the theme carries no text properties.</summary>
  public string GetString(StringProperty prop) => string.Empty;
}
