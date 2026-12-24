using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.SystemBrushes</c>: one shared, unchangeable brush per system colour, in the colour <see cref="SystemColors"/> gives it now.</summary>
public static class SystemBrushes {
  private static readonly SolidBrush?[] _items = new SolidBrush?[33];

  private static SolidBrush Get(int index, Color color) {
    var item = _items[index] ??= new(color) { IsShared = true };
    item.Refresh(color);
    return item;
  }

  /// <summary>A brush of <see cref="SystemColors.ActiveBorder"/>.</summary>
  public static Brush ActiveBorder => Get(0, SystemColors.ActiveBorder);

  /// <summary>A brush of <see cref="SystemColors.ActiveCaption"/>.</summary>
  public static Brush ActiveCaption => Get(1, SystemColors.ActiveCaption);

  /// <summary>A brush of <see cref="SystemColors.ActiveCaptionText"/>.</summary>
  public static Brush ActiveCaptionText => Get(2, SystemColors.ActiveCaptionText);

  /// <summary>A brush of <see cref="SystemColors.AppWorkspace"/>.</summary>
  public static Brush AppWorkspace => Get(3, SystemColors.AppWorkspace);

  /// <summary>A brush of <see cref="SystemColors.Control"/>.</summary>
  public static Brush Control => Get(4, SystemColors.Control);

  /// <summary>A brush of <see cref="SystemColors.ControlDark"/>.</summary>
  public static Brush ControlDark => Get(5, SystemColors.ControlDark);

  /// <summary>A brush of <see cref="SystemColors.ControlDarkDark"/>.</summary>
  public static Brush ControlDarkDark => Get(6, SystemColors.ControlDarkDark);

  /// <summary>A brush of <see cref="SystemColors.ControlLight"/>.</summary>
  public static Brush ControlLight => Get(7, SystemColors.ControlLight);

  /// <summary>A brush of <see cref="SystemColors.ControlLightLight"/>.</summary>
  public static Brush ControlLightLight => Get(8, SystemColors.ControlLightLight);

  /// <summary>A brush of <see cref="SystemColors.ControlText"/>.</summary>
  public static Brush ControlText => Get(9, SystemColors.ControlText);

  /// <summary>A brush of <see cref="SystemColors.Desktop"/>.</summary>
  public static Brush Desktop => Get(10, SystemColors.Desktop);

  /// <summary>A brush of <see cref="SystemColors.GrayText"/>.</summary>
  public static Brush GrayText => Get(11, SystemColors.GrayText);

  /// <summary>A brush of <see cref="SystemColors.Highlight"/>.</summary>
  public static Brush Highlight => Get(12, SystemColors.Highlight);

  /// <summary>A brush of <see cref="SystemColors.HighlightText"/>.</summary>
  public static Brush HighlightText => Get(13, SystemColors.HighlightText);

  /// <summary>A brush of <see cref="SystemColors.HotTrack"/>.</summary>
  public static Brush HotTrack => Get(14, SystemColors.HotTrack);

  /// <summary>A brush of <see cref="SystemColors.InactiveBorder"/>.</summary>
  public static Brush InactiveBorder => Get(15, SystemColors.InactiveBorder);

  /// <summary>A brush of <see cref="SystemColors.InactiveCaption"/>.</summary>
  public static Brush InactiveCaption => Get(16, SystemColors.InactiveCaption);

  /// <summary>A brush of <see cref="SystemColors.InactiveCaptionText"/>.</summary>
  public static Brush InactiveCaptionText => Get(17, SystemColors.InactiveCaptionText);

  /// <summary>A brush of <see cref="SystemColors.Info"/>.</summary>
  public static Brush Info => Get(18, SystemColors.Info);

  /// <summary>A brush of <see cref="SystemColors.InfoText"/>.</summary>
  public static Brush InfoText => Get(19, SystemColors.InfoText);

  /// <summary>A brush of <see cref="SystemColors.Menu"/>.</summary>
  public static Brush Menu => Get(20, SystemColors.Menu);

  /// <summary>A brush of <see cref="SystemColors.MenuText"/>.</summary>
  public static Brush MenuText => Get(21, SystemColors.MenuText);

  /// <summary>A brush of <see cref="SystemColors.ScrollBar"/>.</summary>
  public static Brush ScrollBar => Get(22, SystemColors.ScrollBar);

  /// <summary>A brush of <see cref="SystemColors.Window"/>.</summary>
  public static Brush Window => Get(23, SystemColors.Window);

  /// <summary>A brush of <see cref="SystemColors.WindowFrame"/>.</summary>
  public static Brush WindowFrame => Get(24, SystemColors.WindowFrame);

  /// <summary>A brush of <see cref="SystemColors.WindowText"/>.</summary>
  public static Brush WindowText => Get(25, SystemColors.WindowText);

  /// <summary>A brush of <see cref="SystemColors.ButtonFace"/>.</summary>
  public static Brush ButtonFace => Get(26, SystemColors.ButtonFace);

  /// <summary>A brush of <see cref="SystemColors.ButtonHighlight"/>.</summary>
  public static Brush ButtonHighlight => Get(27, SystemColors.ButtonHighlight);

  /// <summary>A brush of <see cref="SystemColors.ButtonShadow"/>.</summary>
  public static Brush ButtonShadow => Get(28, SystemColors.ButtonShadow);

  /// <summary>A brush of <see cref="SystemColors.GradientActiveCaption"/>.</summary>
  public static Brush GradientActiveCaption => Get(29, SystemColors.GradientActiveCaption);

  /// <summary>A brush of <see cref="SystemColors.GradientInactiveCaption"/>.</summary>
  public static Brush GradientInactiveCaption => Get(30, SystemColors.GradientInactiveCaption);

  /// <summary>A brush of <see cref="SystemColors.MenuBar"/>.</summary>
  public static Brush MenuBar => Get(31, SystemColors.MenuBar);

  /// <summary>A brush of <see cref="SystemColors.MenuHighlight"/>.</summary>
  public static Brush MenuHighlight => Get(32, SystemColors.MenuHighlight);

  /// <summary>A new brush of <paramref name="c"/>.</summary>
  public static Brush FromSystemColor(Color c) => new SolidBrush(c);
}
