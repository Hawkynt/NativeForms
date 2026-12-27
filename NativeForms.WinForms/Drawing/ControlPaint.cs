using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.ControlPaint</c> on a <see cref="Graphics"/>: the shaded colours, borders,
/// focus rectangle and button, check box and radio button faces owner-draw code paints with. The faces come from
/// the platform's visual style where the surface has one (<see cref="ThemeParts.TryDrawThemePart"/>), else they
/// are drawn in the theme's colours.
/// </summary>
/// <remarks>
/// The disabled-image matrix, the designer adornments (grab handles, locked and selection frames, grid) and
/// <see cref="ContrastControlDark"/> are converted from <c>ControlPaint</c> of dotnet/winforms (MIT); see
/// THIRD-PARTY-NOTICE.winforms.txt. Glyphs WinForms takes from Win32's <c>DrawFrameControl</c> are drawn here as lines.
/// </remarks>
public static class ControlPaint {
  private static ITheme Theme => Application.Theme ?? Application.SystemTheme;

  /// <summary>A lighter shade: halfway towards <see cref="LightLight"/>.</summary>
  public static Color Light(Color baseColor) => new HlsColor(baseColor).Lighter(0.5f);

  /// <summary>A lighter shade: <paramref name="percOfLightLight"/> of the way towards <see cref="LightLight"/>.</summary>
  public static Color Light(Color baseColor, float percOfLightLight) => new HlsColor(baseColor).Lighter(percOfLightLight);

  /// <summary>The lightest shade.</summary>
  public static Color LightLight(Color baseColor) => new HlsColor(baseColor).Lighter(1);

  /// <summary>A darker shade: halfway towards <see cref="DarkDark"/>.</summary>
  public static Color Dark(Color baseColor) => new HlsColor(baseColor).Darker(0.5f);

  /// <summary>A darker shade: <paramref name="percOfDarkDark"/> of the way towards <see cref="DarkDark"/>.</summary>
  public static Color Dark(Color baseColor, float percOfDarkDark) => new HlsColor(baseColor).Darker(percOfDarkDark);

  /// <summary>The darkest shade.</summary>
  public static Color DarkDark(Color baseColor) => new HlsColor(baseColor).Darker(1);

  /// <summary>Draws a one-pixel border inside <paramref name="bounds"/> in <paramref name="color"/> and <paramref name="style"/>.</summary>
  public static void DrawBorder(Graphics graphics, Rectangle bounds, Color color, ButtonBorderStyle style)
    => DrawBorder(graphics, bounds, color, 1, style, color, 1, style, color, 1, style, color, 1, style);

  /// <summary>Draws a border inside <paramref name="bounds"/> with a colour, width and style per side.</summary>
  public static void DrawBorder(Graphics graphics, Rectangle bounds,
      Color leftColor, int leftWidth, ButtonBorderStyle leftStyle, Color topColor, int topWidth, ButtonBorderStyle topStyle,
      Color rightColor, int rightWidth, ButtonBorderStyle rightStyle, Color bottomColor, int bottomWidth, ButtonBorderStyle bottomStyle) {
    ArgumentNullException.ThrowIfNull(graphics);
    for (var i = 0; i < topWidth; ++i)
      Side(graphics, topColor, topStyle, true, bounds.Left, bounds.Top + i, bounds.Right - 1, bounds.Top + i);
    for (var i = 0; i < leftWidth; ++i)
      Side(graphics, leftColor, leftStyle, true, bounds.Left + i, bounds.Top, bounds.Left + i, bounds.Bottom - 1);
    for (var i = 0; i < bottomWidth; ++i)
      Side(graphics, bottomColor, bottomStyle, false, bounds.Left, bounds.Bottom - 1 - i, bounds.Right - 1, bounds.Bottom - 1 - i);
    for (var i = 0; i < rightWidth; ++i)
      Side(graphics, rightColor, rightStyle, false, bounds.Right - 1 - i, bounds.Top, bounds.Right - 1 - i, bounds.Bottom - 1);
  }

  private static void Side(Graphics g, Color color, ButtonBorderStyle style, bool leading, int x1, int y1, int x2, int y2) {
    switch (style) {
      case ButtonBorderStyle.None:
        return;
      case ButtonBorderStyle.Dotted:
        g.Line(color, x1, y1, x2, y2, DashStyle.Dot);
        return;
      case ButtonBorderStyle.Dashed:
        g.Line(color, x1, y1, x2, y2, DashStyle.Dash);
        return;
      case ButtonBorderStyle.Inset:
        g.Line(leading ? Dark(color) : LightLight(color), x1, y1, x2, y2);
        return;
      case ButtonBorderStyle.Outset:
        g.Line(leading ? LightLight(color) : Dark(color), x1, y1, x2, y2);
        return;
      default:
        g.Line(color, x1, y1, x2, y2);
        return;
    }
  }

  /// <summary>Draws a raised (etched by default in WinForms) three-dimensional border inside the rectangle.</summary>
  public static void DrawBorder3D(Graphics graphics, Rectangle rectangle) => DrawBorder3D(graphics, rectangle, Border3DStyle.Etched);

  /// <summary>Draws a three-dimensional border inside the rectangle.</summary>
  public static void DrawBorder3D(Graphics graphics, int x, int y, int width, int height) => DrawBorder3D(graphics, new Rectangle(x, y, width, height), Border3DStyle.Etched);

  /// <summary>Draws a three-dimensional border inside the rectangle.</summary>
  public static void DrawBorder3D(Graphics graphics, int x, int y, int width, int height, Border3DStyle style) => DrawBorder3D(graphics, new Rectangle(x, y, width, height), style);

  /// <summary>Draws a three-dimensional border of <paramref name="style"/> inside the rectangle, shaded from the theme's control colour.</summary>
  public static void DrawBorder3D(Graphics graphics, Rectangle rectangle, Border3DStyle style) => DrawBorder3D(graphics, rectangle, style, Border3DSide.All);

  /// <summary>Draws the <paramref name="sides"/> of a three-dimensional border of <paramref name="style"/> inside the rectangle.</summary>
  public static void DrawBorder3D(Graphics graphics, int x, int y, int width, int height, Border3DStyle style, Border3DSide sides)
    => DrawBorder3D(graphics, new Rectangle(x, y, width, height), style, sides);

  /// <summary>
  /// Draws the <paramref name="sides"/> of a three-dimensional border of <paramref name="style"/> inside the rectangle,
  /// shaded from the theme's control colour; <see cref="Border3DSide.Middle"/> fills the inside in that colour, as
  /// Win32's <c>DrawEdge</c> does with <c>BF_MIDDLE</c>.
  /// </summary>
  public static void DrawBorder3D(Graphics graphics, Rectangle rectangle, Border3DStyle style, Border3DSide sides) {
    ArgumentNullException.ThrowIfNull(graphics);
    var face = Theme.ControlBackground;
    Color light = Light(face), lightLight = LightLight(face), dark = Dark(face), darkDark = DarkDark(face);
    var width = 2;
    switch (style) {
      case Border3DStyle.Adjust:
        return;
      case Border3DStyle.Flat:
        Frame(graphics, rectangle, dark, dark, sides);
        width = 1;
        break;
      case Border3DStyle.RaisedOuter:
        Frame(graphics, rectangle, light, darkDark, sides);
        width = 1;
        break;
      case Border3DStyle.RaisedInner:
        Frame(graphics, rectangle, lightLight, dark, sides);
        width = 1;
        break;
      case Border3DStyle.SunkenOuter:
        Frame(graphics, rectangle, dark, lightLight, sides);
        width = 1;
        break;
      case Border3DStyle.SunkenInner:
        Frame(graphics, rectangle, darkDark, light, sides);
        width = 1;
        break;
      default: {
        var (outer, inner) = style switch {
          Border3DStyle.Raised => ((light, darkDark), (lightLight, dark)),
          Border3DStyle.Sunken => ((dark, lightLight), (darkDark, light)),
          Border3DStyle.Bump => ((light, darkDark), (darkDark, light)),
          _ => ((dark, lightLight), (lightLight, dark)),
        };
        Frame(graphics, rectangle, outer.Item1, outer.Item2, sides);
        var inside = rectangle;
        inside.Inflate(-1, -1);
        Frame(graphics, inside, inner.Item1, inner.Item2, sides);
        break;
      }
    }

    if ((sides & Border3DSide.Middle) == 0)
      return;

    var middle = rectangle;
    middle.Inflate(-width, -width);
    if (middle.Width > 0 && middle.Height > 0)
      graphics.Fill(face, middle);
  }

  /// <summary>
  /// A one-pixel frame inside <paramref name="r"/> along <paramref name="sides"/>: top and left in
  /// <paramref name="topLeft"/>, bottom and right in <paramref name="bottomRight"/>.
  /// </summary>
  private static void Frame(Graphics g, Rectangle r, Color topLeft, Color bottomRight, Border3DSide sides = Border3DSide.All) {
    if (r.Width <= 0 || r.Height <= 0)
      return;
    if ((sides & Border3DSide.Top) != 0)
      g.Line(topLeft, r.Left, r.Top, r.Right - 1, r.Top);
    if ((sides & Border3DSide.Left) != 0)
      g.Line(topLeft, r.Left, r.Top, r.Left, r.Bottom - 1);
    if ((sides & Border3DSide.Bottom) != 0)
      g.Line(bottomRight, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
    if ((sides & Border3DSide.Right) != 0)
      g.Line(bottomRight, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
  }

  /// <summary>Draws a dotted focus rectangle inside the rectangle in the theme's text colour.</summary>
  public static void DrawFocusRectangle(Graphics graphics, Rectangle rectangle) => DrawFocusRectangle(graphics, rectangle, Theme.ControlText, Theme.ControlBackground);

  /// <summary>Draws a dotted focus rectangle inside the rectangle in <paramref name="foreColor"/>.</summary>
  public static void DrawFocusRectangle(Graphics graphics, Rectangle rectangle, Color foreColor, Color backColor) {
    ArgumentNullException.ThrowIfNull(graphics);
    rectangle.Width--;
    rectangle.Height--;
    graphics.Line(foreColor, rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Top, DashStyle.Dot);
    graphics.Line(foreColor, rectangle.Right, rectangle.Top, rectangle.Right, rectangle.Bottom, DashStyle.Dot);
    graphics.Line(foreColor, rectangle.Right, rectangle.Bottom, rectangle.Left, rectangle.Bottom, DashStyle.Dot);
    graphics.Line(foreColor, rectangle.Left, rectangle.Bottom, rectangle.Left, rectangle.Top, DashStyle.Dot);
  }

  /// <summary>Draws a push button face in the theme's colours: raised, or sunken while pushed or checked; one frame when flat.</summary>
  public static void DrawButton(Graphics graphics, Rectangle rectangle, ButtonState state) {
    ArgumentNullException.ThrowIfNull(graphics);
    var face = Theme.ControlBackground;
    graphics.Fill((state & ButtonState.Checked) != 0 ? Light(face) : face, rectangle);
    if ((state & ButtonState.Flat) != 0)
      Frame(graphics, rectangle, Dark(face), Dark(face));
    else
      DrawBorder3D(graphics, rectangle, (state & (ButtonState.Pushed | ButtonState.Checked)) != 0 ? Border3DStyle.Sunken : Border3DStyle.Raised);
  }

  /// <summary>Draws a push button face.</summary>
  public static void DrawButton(Graphics graphics, int x, int y, int width, int height, ButtonState state) => DrawButton(graphics, new Rectangle(x, y, width, height), state);

  /// <summary>Draws a check box: the platform's own where the surface offers it, else a framed box with a tick.</summary>
  public static void DrawCheckBox(Graphics graphics, Rectangle rectangle, ButtonState state) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (graphics.Surface.TryDrawThemePart(ThemePart.CheckBox, Part(state), graphics.DeviceRect(rectangle)))
      return;

    var theme = Theme;
    var ink = (state & ButtonState.Inactive) != 0 ? theme.DisabledText : theme.ControlText;
    graphics.Fill((state & ButtonState.Pushed) != 0 ? theme.ControlBackground : theme.FieldBackground, rectangle);
    Frame(graphics, rectangle, theme.Border, theme.Border);
    if ((state & ButtonState.Checked) == 0)
      return;

    Tick(graphics, rectangle, ink);
  }

  /// <summary>Draws a check box.</summary>
  public static void DrawCheckBox(Graphics graphics, int x, int y, int width, int height, ButtonState state) => DrawCheckBox(graphics, new Rectangle(x, y, width, height), state);

  /// <summary>Draws a radio button: the platform's own where the surface offers it, else a ring with a dot.</summary>
  public static void DrawRadioButton(Graphics graphics, Rectangle rectangle, ButtonState state) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (graphics.Surface.TryDrawThemePart(ThemePart.RadioButton, Part(state), graphics.DeviceRect(rectangle)))
      return;

    var theme = Theme;
    var device = graphics.DeviceRect(rectangle);
    graphics.Surface.FillEllipse((state & ButtonState.Pushed) != 0 ? theme.ControlBackground : theme.FieldBackground, device);
    graphics.Surface.DrawEllipse(theme.Border, device);
    if ((state & ButtonState.Checked) != 0) {
      device.Inflate(-Math.Max(2, device.Width / 4), -Math.Max(2, device.Height / 4));
      graphics.Surface.FillEllipse((state & ButtonState.Inactive) != 0 ? theme.DisabledText : theme.ControlText, device);
    }
  }

  /// <summary>Draws a radio button.</summary>
  public static void DrawRadioButton(Graphics graphics, int x, int y, int width, int height, ButtonState state) => DrawRadioButton(graphics, new Rectangle(x, y, width, height), state);

  private static ThemePartState Part(ButtonState state) {
    var part = ThemePartState.Normal;
    if ((state & ButtonState.Checked) != 0)
      part |= ThemePartState.Checked;
    if ((state & ButtonState.Pushed) != 0)
      part |= ThemePartState.Pressed;
    if ((state & ButtonState.Inactive) != 0)
      part |= ThemePartState.Disabled;
    return part;
  }

  /// <summary>Draws text as disabled, as WinForms does: a light copy one pixel down and right under a dark one.</summary>
  public static void DrawStringDisabled(Graphics graphics, string? s, Hawkynt.NativeForms.Drawing.Font font, Color color, RectangleF layoutRectangle, StringFormat? format) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (string.IsNullOrEmpty(s))
      return;
    var shifted = layoutRectangle;
    shifted.Offset(1, 1);
    using var light = new SolidBrush(LightLight(color));
    graphics.DrawString(s, font, light, shifted, format);
    using var dark = new SolidBrush(Dark(color));
    graphics.DrawString(s, font, dark, layoutRectangle, format);
  }

  /// <summary>Draws text as disabled, as WinForms does: a light copy one pixel down and right under a dark one.</summary>
  public static void DrawStringDisabled(Graphics dc, string? s, Hawkynt.NativeForms.Drawing.Font font, Color color, Rectangle layoutRectangle, TextFormatFlags format) {
    ArgumentNullException.ThrowIfNull(dc);
    var shifted = layoutRectangle;
    shifted.Offset(1, 1);
    TextRenderer.DrawText(dc, s, font, shifted, LightLight(color), format);
    TextRenderer.DrawText(dc, s, font, layoutRectangle, Dark(color), format);
  }

  /// <summary>Draws the diagonal grip of a sizing corner, shaded from <paramref name="backColor"/>.</summary>
  public static void DrawSizeGrip(Graphics graphics, Color backColor, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(graphics);
    var size = Math.Min(bounds.Width, bounds.Height);
    var (right, bottom) = (bounds.Right - 1, bounds.Bottom - 1);
    for (var i = 2; i < size; i += 4) {
      graphics.Line(LightLight(backColor), right - i, bottom, right, bottom - i);
      graphics.Line(Dark(backColor), right - i + 1, bottom, right, bottom - i + 1);
      graphics.Line(Dark(backColor), right - i + 2, bottom, right, bottom - i + 2);
    }
  }

  /// <summary>Draws the diagonal grip of a sizing corner.</summary>
  public static void DrawSizeGrip(Graphics graphics, Color backColor, int x, int y, int width, int height) => DrawSizeGrip(graphics, backColor, new Rectangle(x, y, width, height));

  /// <summary>
  /// The colour for edges that are <see cref="SystemColors.ControlDark"/> normally and <see cref="SystemColors.WindowFrame"/>
  /// under a high-contrast scheme, where the control dark shade does not stand out.
  /// </summary>
  public static Color ContrastControlDark => SystemInformation.HighContrast ? SystemColors.WindowFrame : SystemColors.ControlDark;

  /// <summary>WinForms' grey-and-lighten matrix for disabled images (Office command bar look), converted from dotnet/winforms.</summary>
  private static readonly ColorMatrix _DisabledMatrix = new([
    [0.2125f, 0.2125f, 0.2125f, 0, 0],
    [0.2577f, 0.2577f, 0.2577f, 0, 0],
    [0.0361f, 0.0361f, 0.0361f, 0, 0],
    [0, 0, 0, 1, 0],
    [0.38f, 0.38f, 0.38f, 0, 1],
  ]);

  /// <summary>Draws <paramref name="image"/> at its own size at (<paramref name="x"/>, <paramref name="y"/>), greyed and lightened as WinForms draws disabled images; <paramref name="background"/> is unused, as in WinForms.</summary>
  public static void DrawImageDisabled(Graphics graphics, IImage image, int x, int y, Color background) {
    ArgumentNullException.ThrowIfNull(graphics);
    ArgumentNullException.ThrowIfNull(image);
    using var attributes = new ImageAttributes();
    attributes.SetColorMatrix(_DisabledMatrix);
    graphics.DrawImage(image, new Rectangle(x, y, image.Width, image.Height), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
  }

  /// <summary>Draws a 3-state check box in its indeterminate look: the platform's own where the surface offers it, else a greyed tick.</summary>
  public static void DrawMixedCheckBox(Graphics graphics, Rectangle rectangle, ButtonState state) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (graphics.Surface.TryDrawThemePart(ThemePart.CheckBox, Part(state) | ThemePartState.Mixed, graphics.DeviceRect(rectangle)))
      return;

    var theme = Theme;
    graphics.Fill((state & ButtonState.Pushed) != 0 ? theme.ControlBackground : theme.FieldBackground, rectangle);
    Frame(graphics, rectangle, theme.Border, theme.Border);
    if ((state & ButtonState.Checked) != 0)
      Tick(graphics, rectangle, theme.DisabledText);
  }

  /// <summary>Draws a 3-state check box in its indeterminate look.</summary>
  public static void DrawMixedCheckBox(Graphics graphics, int x, int y, int width, int height, ButtonState state) => DrawMixedCheckBox(graphics, new Rectangle(x, y, width, height), state);

  /// <summary>Draws a combo box's drop-down button: the platform's own where the surface offers it, else a button face with a down arrow.</summary>
  public static void DrawComboButton(Graphics graphics, Rectangle rectangle, ButtonState state) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (!graphics.Surface.TryDrawThemePart(ThemePart.ComboDropDownButton, Part(state), graphics.DeviceRect(rectangle)))
      ArrowButton(graphics, rectangle, ScrollButton.Down, state);
  }

  /// <summary>Draws a combo box's drop-down button.</summary>
  public static void DrawComboButton(Graphics graphics, int x, int y, int width, int height, ButtonState state) => DrawComboButton(graphics, new Rectangle(x, y, width, height), state);

  /// <summary>Draws a scroll bar's arrow button: the platform's own where the surface offers it, else a button face with an arrow.</summary>
  public static void DrawScrollButton(Graphics graphics, Rectangle rectangle, ScrollButton button, ButtonState state) {
    ArgumentNullException.ThrowIfNull(graphics);
    var part = button switch {
      ScrollButton.Up => ThemePart.ScrollBarArrowUp,
      ScrollButton.Down => ThemePart.ScrollBarArrowDown,
      ScrollButton.Left => ThemePart.ScrollBarArrowLeft,
      ScrollButton.Right => ThemePart.ScrollBarArrowRight,
      _ => throw new ArgumentOutOfRangeException(nameof(button), button, null),
    };
    if (!graphics.Surface.TryDrawThemePart(part, Part(state), graphics.DeviceRect(rectangle)))
      ArrowButton(graphics, rectangle, button, state);
  }

  /// <summary>Draws a scroll bar's arrow button.</summary>
  public static void DrawScrollButton(Graphics graphics, int x, int y, int width, int height, ScrollButton button, ButtonState state)
    => DrawScrollButton(graphics, new Rectangle(x, y, width, height), button, state);

  /// <summary>Draws a window caption button: a button face with the close, minimize, maximize, restore or help glyph, in the theme's colours.</summary>
  public static void DrawCaptionButton(Graphics graphics, Rectangle rectangle, CaptionButton button, ButtonState state) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (button is < CaptionButton.Close or > CaptionButton.Help)
      throw new ArgumentOutOfRangeException(nameof(button), button, null);

    DrawButton(graphics, rectangle, state & ~ButtonState.Checked);
    var ink = Ink(state);
    var glyph = Glyph(rectangle, state);
    int x = glyph.X, y = glyph.Y, right = glyph.Right - 1, bottom = glyph.Bottom - 1;
    switch (button) {
      case CaptionButton.Close:
        graphics.Line(ink, x, y, right, bottom);
        graphics.Line(ink, x, bottom, right, y);
        break;
      case CaptionButton.Minimize:
        graphics.Fill(ink, new Rectangle(x, bottom - 1, glyph.Width, 2));
        break;
      case CaptionButton.Maximize:
        Frame(graphics, glyph, ink, ink);
        graphics.Line(ink, x, y + 1, right, y + 1);
        break;
      case CaptionButton.Restore:
        var shift = Math.Max(2, glyph.Width / 3);
        Frame(graphics, new Rectangle(x + shift, y, glyph.Width - shift, glyph.Height - shift), ink, ink);
        var front = new Rectangle(x, y + shift, glyph.Width - shift, glyph.Height - shift);
        graphics.Fill(Theme.ControlBackground, front);
        Frame(graphics, front, ink, ink);
        break;
      default:
        TextRenderer.DrawText(graphics, "?", Theme.DefaultFont, glyph, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        break;
    }
  }

  /// <summary>Draws a window caption button.</summary>
  public static void DrawCaptionButton(Graphics graphics, int x, int y, int width, int height, CaptionButton button, ButtonState state)
    => DrawCaptionButton(graphics, new Rectangle(x, y, width, height), button, state);

  /// <summary>Draws a menu glyph in black on white, as WinForms does.</summary>
  public static void DrawMenuGlyph(Graphics graphics, Rectangle rectangle, MenuGlyph glyph) => DrawMenuGlyph(graphics, rectangle, glyph, Color.Black, Color.White);

  /// <summary>Draws a menu glyph.</summary>
  public static void DrawMenuGlyph(Graphics graphics, int x, int y, int width, int height, MenuGlyph glyph) => DrawMenuGlyph(graphics, new Rectangle(x, y, width, height), glyph);

  /// <summary>Draws a menu glyph.</summary>
  public static void DrawMenuGlyph(Graphics graphics, int x, int y, int width, int height, MenuGlyph glyph, Color foreColor, Color backColor)
    => DrawMenuGlyph(graphics, new Rectangle(x, y, width, height), glyph, foreColor, backColor);

  /// <summary>Draws a menu glyph (submenu arrow, check mark or bullet) in <paramref name="foreColor"/> on <paramref name="backColor"/>.</summary>
  public static void DrawMenuGlyph(Graphics graphics, Rectangle rectangle, MenuGlyph glyph, Color foreColor, Color backColor) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (glyph is < MenuGlyph.Min or > MenuGlyph.Max)
      throw new ArgumentOutOfRangeException(nameof(glyph), glyph, null);

    graphics.Fill(backColor, rectangle);
    switch (glyph) {
      case MenuGlyph.Arrow:
        Arrow(graphics, rectangle, ScrollButton.Right, foreColor);
        break;
      case MenuGlyph.Checkmark:
        Tick(graphics, rectangle, foreColor);
        break;
      default:
        var dot = graphics.DeviceRect(rectangle);
        var size = Math.Max(2, Math.Min(dot.Width, dot.Height) / 3);
        graphics.Surface.FillEllipse(foreColor, new Rectangle(dot.X + ((dot.Width - size) / 2), dot.Y + ((dot.Height - size) / 2), size, size));
        break;
    }
  }

  /// <summary>Draws the one-pixel border of a visual-style text field just outside <paramref name="bounds"/>' right and bottom edges, as WinForms' <c>DrawRectangle</c> does.</summary>
  public static void DrawVisualStyleBorder(Graphics graphics, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(graphics);
    using var pen = new Pen(Theme.Border);
    graphics.DrawRectangle(pen, bounds);
  }

  /// <summary>Draws a designer grab handle: black frame on white when <paramref name="primary"/>, white on black otherwise; control-coloured when not <paramref name="enabled"/>.</summary>
  public static void DrawGrabHandle(Graphics graphics, Rectangle rectangle, bool primary, bool enabled) {
    ArgumentNullException.ThrowIfNull(graphics);
    var fill = !enabled ? SystemColors.Control : primary ? Color.White : Color.Black;
    graphics.Fill(fill, new Rectangle(rectangle.X + 1, rectangle.Y + 1, rectangle.Width - 1, rectangle.Height - 1));
    Outline(graphics, new Rectangle(rectangle.X, rectangle.Y, rectangle.Width - 1, rectangle.Height - 1), primary ? Color.Black : Color.White);
  }

  /// <summary>Draws the move glyph of a designer container: a white box with clipped corners and a four-way arrow cross in black.</summary>
  public static void DrawContainerGrabHandle(Graphics graphics, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(graphics);
    var ink = Color.Black;
    graphics.Fill(Color.White, new Rectangle(bounds.Left + 1, bounds.Top + 1, bounds.Width - 2, bounds.Height - 2));
    graphics.Line(ink, bounds.X + 1, bounds.Y, bounds.Right - 2, bounds.Y);
    graphics.Line(ink, bounds.X + 1, bounds.Bottom - 1, bounds.Right - 2, bounds.Bottom - 1);
    graphics.Line(ink, bounds.X, bounds.Y + 1, bounds.X, bounds.Bottom - 2);
    graphics.Line(ink, bounds.Right - 1, bounds.Y + 1, bounds.Right - 1, bounds.Bottom - 2);

    int midX = bounds.X + (bounds.Width / 2), midY = bounds.Y + (bounds.Height / 2);
    graphics.Line(ink, midX, bounds.Y, midX, bounds.Bottom - 2);
    graphics.Line(ink, bounds.X, midY, bounds.Right - 2, midY);
    graphics.Line(ink, midX - 1, bounds.Y + 2, midX + 1, bounds.Y + 2);
    graphics.Line(ink, midX - 2, bounds.Y + 3, midX + 2, bounds.Y + 3);
    graphics.Line(ink, bounds.X + 2, midY - 1, bounds.X + 2, midY + 1);
    graphics.Line(ink, bounds.X + 3, midY - 2, bounds.X + 3, midY + 2);
    graphics.Line(ink, bounds.Right - 3, midY - 1, bounds.Right - 3, midY + 1);
    graphics.Line(ink, bounds.Right - 4, midY - 2, bounds.Right - 4, midY + 2);
    graphics.Line(ink, midX - 1, bounds.Bottom - 3, midX + 1, bounds.Bottom - 3);
    graphics.Line(ink, midX - 2, bounds.Bottom - 4, midX + 2, bounds.Bottom - 4);
  }

  /// <summary>Draws the frame of a locked designer selection: two outer rings and an inner one, white-white-black when <paramref name="primary"/>, else black-black-white.</summary>
  public static void DrawLockedFrame(Graphics graphics, Rectangle rectangle, bool primary) {
    ArgumentNullException.ThrowIfNull(graphics);
    Color outer = primary ? Color.White : Color.Black, inner = primary ? Color.Black : Color.White;
    for (var ring = 0; ring < 3; ++ring) {
      Outline(graphics, new Rectangle(rectangle.X, rectangle.Y, rectangle.Width - 1, rectangle.Height - 1), ring < 2 ? outer : inner);
      rectangle.Inflate(-1, -1);
    }
  }

  /// <summary>Draws a designer grid of one-pixel dots every <paramref name="pixelsBetweenDots"/> across <paramref name="area"/>: black on a light <paramref name="backColor"/>, white on a dark one.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A spacing is not positive.</exception>
  public static void DrawGrid(Graphics graphics, Rectangle area, Size pixelsBetweenDots, Color backColor) {
    ArgumentNullException.ThrowIfNull(graphics);
    if (pixelsBetweenDots.Width <= 0 || pixelsBetweenDots.Height <= 0)
      throw new ArgumentOutOfRangeException(nameof(pixelsBetweenDots));

    var dot = backColor.GetBrightness() < 0.5f ? Color.White : Color.Black;
    for (var y = FirstOnGrid(area.Top, pixelsBetweenDots.Height); y < area.Bottom; y += pixelsBetweenDots.Height)
    for (var x = FirstOnGrid(area.Left, pixelsBetweenDots.Width); x < area.Right; x += pixelsBetweenDots.Width)
      graphics.Fill(dot, new Rectangle(x, y, 1, 1));
  }

  /// <summary>
  /// Draws a designer selection frame: the ring between <paramref name="outsideRect"/> and <paramref name="insideRect"/> hatched in
  /// the control light shade on a dark <paramref name="backColor"/>, the control dark one on a light; diagonal stripes when
  /// <paramref name="active"/>, a checkerboard otherwise.
  /// </summary>
  public static void DrawSelectionFrame(Graphics graphics, bool active, Rectangle outsideRect, Rectangle insideRect, Color backColor) {
    ArgumentNullException.ThrowIfNull(graphics);
    var ink = backColor.GetBrightness() <= 0.5f ? SystemColors.ControlLight : SystemColors.ControlDark;
    for (var y = outsideRect.Top; y < outsideRect.Bottom; ++y)
    for (var x = outsideRect.Left; x < outsideRect.Right; ++x) {
      if (insideRect.Contains(x, y))
        continue;
      int px = x & 7, py = y & 7;
      var set = active ? (px + py) % 4 == 0 : (px & 1) == 0 && ((py + (px >> 1)) & 1) == 0;
      if (set)
        graphics.Fill(ink, new Rectangle(x, y, 1, 1));
    }
  }

  /// <summary>The first multiple of <paramref name="step"/> at or after <paramref name="from"/>, so dots line up across areas as WinForms' tiled brush does.</summary>
  private static int FirstOnGrid(int from, int step) {
    var rest = ((from % step) + step) % step;
    return rest == 0 ? from : from + step - rest;
  }

  /// <summary>The outline of <paramref name="r"/> including its right and bottom edges, as GDI+'s <c>DrawRectangle</c> draws.</summary>
  private static void Outline(Graphics g, Rectangle r, Color color) {
    if (r.Width < 0 || r.Height < 0)
      return;
    g.Line(color, r.Left, r.Top, r.Right, r.Top);
    g.Line(color, r.Right, r.Top, r.Right, r.Bottom);
    g.Line(color, r.Right, r.Bottom, r.Left, r.Bottom);
    g.Line(color, r.Left, r.Bottom, r.Left, r.Top);
  }

  /// <summary>The glyph colour for <paramref name="state"/>: the disabled text colour while inactive.</summary>
  private static Color Ink(ButtonState state) => (state & ButtonState.Inactive) != 0 ? Theme.DisabledText : Theme.ControlText;

  /// <summary>The square a button's glyph goes in, centred, a quarter in from the edges; nudged down and right while pushed.</summary>
  private static Rectangle Glyph(Rectangle face, ButtonState state) {
    var size = Math.Max(3, Math.Min(face.Width, face.Height) / 2);
    var glyph = new Rectangle(face.X + ((face.Width - size) / 2), face.Y + ((face.Height - size) / 2), size, size);
    if ((state & ButtonState.Pushed) != 0)
      glyph.Offset(1, 1);
    return glyph;
  }

  /// <summary>A button face with a filled arrow pointing towards <paramref name="direction"/>.</summary>
  private static void ArrowButton(Graphics g, Rectangle face, ScrollButton direction, ButtonState state) {
    DrawButton(g, face, state & ~ButtonState.Checked);
    Arrow(g, Glyph(face, state), direction, Ink(state));
  }

  /// <summary>A filled arrow head centred in <paramref name="box"/>, drawn as rows of shrinking lines.</summary>
  private static void Arrow(Graphics g, Rectangle box, ScrollButton direction, Color ink) {
    var vertical = direction is ScrollButton.Up or ScrollButton.Down;
    var depth = Math.Max(1, ((vertical ? box.Width : box.Height) + 1) / 2);
    int cx = box.X + (box.Width / 2), cy = box.Y + (box.Height / 2);
    for (var i = 0; i < depth; ++i) {
      var half = depth - 1 - i;
      switch (direction) {
        case ScrollButton.Down:
          g.Line(ink, cx - half, cy - (depth / 2) + i, cx + half, cy - (depth / 2) + i);
          break;
        case ScrollButton.Up:
          g.Line(ink, cx - half, cy + (depth / 2) - i, cx + half, cy + (depth / 2) - i);
          break;
        case ScrollButton.Right:
          g.Line(ink, cx - (depth / 2) + i, cy - half, cx - (depth / 2) + i, cy + half);
          break;
        default:
          g.Line(ink, cx + (depth / 2) - i, cy - half, cx + (depth / 2) - i, cy + half);
          break;
      }
    }
  }

  /// <summary>A check mark across <paramref name="r"/>.</summary>
  private static void Tick(Graphics g, Rectangle r, Color ink) {
    float x = r.X, y = r.Y, w = r.Width, h = r.Height;
    g.Line(ink, x + (w * 0.25f), y + (h * 0.5f), x + (w * 0.45f), y + (h * 0.7f));
    g.Line(ink, x + (w * 0.45f), y + (h * 0.7f), x + (w * 0.75f), y + (h * 0.3f));
  }
}
