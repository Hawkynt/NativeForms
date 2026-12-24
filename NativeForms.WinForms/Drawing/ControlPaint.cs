using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.ControlPaint</c> on a <see cref="Graphics"/>: the shaded colours, borders,
/// focus rectangle and button, check box and radio button faces owner-draw code paints with. The faces come from
/// the platform's visual style where the surface has one (<see cref="ThemeParts.TryDrawThemePart"/>), else they
/// are drawn in the theme's colours.
/// </summary>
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
  public static void DrawBorder3D(Graphics graphics, Rectangle rectangle, Border3DStyle style) {
    ArgumentNullException.ThrowIfNull(graphics);
    var face = Theme.ControlBackground;
    Color light = Light(face), lightLight = LightLight(face), dark = Dark(face), darkDark = DarkDark(face);
    switch (style) {
      case Border3DStyle.Adjust:
        return;
      case Border3DStyle.Flat:
        Frame(graphics, rectangle, dark, dark);
        return;
      case Border3DStyle.RaisedOuter:
        Frame(graphics, rectangle, light, darkDark);
        return;
      case Border3DStyle.RaisedInner:
        Frame(graphics, rectangle, lightLight, dark);
        return;
      case Border3DStyle.SunkenOuter:
        Frame(graphics, rectangle, dark, lightLight);
        return;
      case Border3DStyle.SunkenInner:
        Frame(graphics, rectangle, darkDark, light);
        return;
    }

    var (outer, inner) = style switch {
      Border3DStyle.Raised => ((light, darkDark), (lightLight, dark)),
      Border3DStyle.Sunken => ((dark, lightLight), (darkDark, light)),
      Border3DStyle.Bump => ((light, darkDark), (darkDark, light)),
      _ => ((dark, lightLight), (lightLight, dark)),
    };
    Frame(graphics, rectangle, outer.Item1, outer.Item2);
    rectangle.Inflate(-1, -1);
    Frame(graphics, rectangle, inner.Item1, inner.Item2);
  }

  /// <summary>A one-pixel frame inside <paramref name="r"/>: top and left in <paramref name="topLeft"/>, bottom and right in <paramref name="bottomRight"/>.</summary>
  private static void Frame(Graphics g, Rectangle r, Color topLeft, Color bottomRight) {
    if (r.Width <= 0 || r.Height <= 0)
      return;
    g.Line(topLeft, r.Left, r.Top, r.Right - 1, r.Top);
    g.Line(topLeft, r.Left, r.Top, r.Left, r.Bottom - 1);
    g.Line(bottomRight, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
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

    float x = rectangle.X, y = rectangle.Y, w = rectangle.Width, h = rectangle.Height;
    graphics.Line(ink, x + (w * 0.25f), y + (h * 0.5f), x + (w * 0.45f), y + (h * 0.7f));
    graphics.Line(ink, x + (w * 0.45f), y + (h * 0.7f), x + (w * 0.75f), y + (h * 0.3f));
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
}
