using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.SystemPens</c>: one shared, unchangeable one-pixel pen per system colour, in the colour <see cref="SystemColors"/> gives it now.</summary>
public static class SystemPens {
  private static readonly Pen?[] _items = new Pen?[33];

  private static Pen Get(int index, Color color) {
    var item = _items[index] ??= new(color) { IsShared = true };
    item.Refresh(color);
    return item;
  }

  /// <summary>A one-pixel pen of <see cref="SystemColors.ActiveBorder"/>.</summary>
  public static Pen ActiveBorder => Get(0, SystemColors.ActiveBorder);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ActiveCaption"/>.</summary>
  public static Pen ActiveCaption => Get(1, SystemColors.ActiveCaption);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ActiveCaptionText"/>.</summary>
  public static Pen ActiveCaptionText => Get(2, SystemColors.ActiveCaptionText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.AppWorkspace"/>.</summary>
  public static Pen AppWorkspace => Get(3, SystemColors.AppWorkspace);

  /// <summary>A one-pixel pen of <see cref="SystemColors.Control"/>.</summary>
  public static Pen Control => Get(4, SystemColors.Control);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ControlDark"/>.</summary>
  public static Pen ControlDark => Get(5, SystemColors.ControlDark);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ControlDarkDark"/>.</summary>
  public static Pen ControlDarkDark => Get(6, SystemColors.ControlDarkDark);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ControlLight"/>.</summary>
  public static Pen ControlLight => Get(7, SystemColors.ControlLight);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ControlLightLight"/>.</summary>
  public static Pen ControlLightLight => Get(8, SystemColors.ControlLightLight);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ControlText"/>.</summary>
  public static Pen ControlText => Get(9, SystemColors.ControlText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.Desktop"/>.</summary>
  public static Pen Desktop => Get(10, SystemColors.Desktop);

  /// <summary>A one-pixel pen of <see cref="SystemColors.GrayText"/>.</summary>
  public static Pen GrayText => Get(11, SystemColors.GrayText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.Highlight"/>.</summary>
  public static Pen Highlight => Get(12, SystemColors.Highlight);

  /// <summary>A one-pixel pen of <see cref="SystemColors.HighlightText"/>.</summary>
  public static Pen HighlightText => Get(13, SystemColors.HighlightText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.HotTrack"/>.</summary>
  public static Pen HotTrack => Get(14, SystemColors.HotTrack);

  /// <summary>A one-pixel pen of <see cref="SystemColors.InactiveBorder"/>.</summary>
  public static Pen InactiveBorder => Get(15, SystemColors.InactiveBorder);

  /// <summary>A one-pixel pen of <see cref="SystemColors.InactiveCaption"/>.</summary>
  public static Pen InactiveCaption => Get(16, SystemColors.InactiveCaption);

  /// <summary>A one-pixel pen of <see cref="SystemColors.InactiveCaptionText"/>.</summary>
  public static Pen InactiveCaptionText => Get(17, SystemColors.InactiveCaptionText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.Info"/>.</summary>
  public static Pen Info => Get(18, SystemColors.Info);

  /// <summary>A one-pixel pen of <see cref="SystemColors.InfoText"/>.</summary>
  public static Pen InfoText => Get(19, SystemColors.InfoText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.Menu"/>.</summary>
  public static Pen Menu => Get(20, SystemColors.Menu);

  /// <summary>A one-pixel pen of <see cref="SystemColors.MenuText"/>.</summary>
  public static Pen MenuText => Get(21, SystemColors.MenuText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ScrollBar"/>.</summary>
  public static Pen ScrollBar => Get(22, SystemColors.ScrollBar);

  /// <summary>A one-pixel pen of <see cref="SystemColors.Window"/>.</summary>
  public static Pen Window => Get(23, SystemColors.Window);

  /// <summary>A one-pixel pen of <see cref="SystemColors.WindowFrame"/>.</summary>
  public static Pen WindowFrame => Get(24, SystemColors.WindowFrame);

  /// <summary>A one-pixel pen of <see cref="SystemColors.WindowText"/>.</summary>
  public static Pen WindowText => Get(25, SystemColors.WindowText);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ButtonFace"/>.</summary>
  public static Pen ButtonFace => Get(26, SystemColors.ButtonFace);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ButtonHighlight"/>.</summary>
  public static Pen ButtonHighlight => Get(27, SystemColors.ButtonHighlight);

  /// <summary>A one-pixel pen of <see cref="SystemColors.ButtonShadow"/>.</summary>
  public static Pen ButtonShadow => Get(28, SystemColors.ButtonShadow);

  /// <summary>A one-pixel pen of <see cref="SystemColors.GradientActiveCaption"/>.</summary>
  public static Pen GradientActiveCaption => Get(29, SystemColors.GradientActiveCaption);

  /// <summary>A one-pixel pen of <see cref="SystemColors.GradientInactiveCaption"/>.</summary>
  public static Pen GradientInactiveCaption => Get(30, SystemColors.GradientInactiveCaption);

  /// <summary>A one-pixel pen of <see cref="SystemColors.MenuBar"/>.</summary>
  public static Pen MenuBar => Get(31, SystemColors.MenuBar);

  /// <summary>A one-pixel pen of <see cref="SystemColors.MenuHighlight"/>.</summary>
  public static Pen MenuHighlight => Get(32, SystemColors.MenuHighlight);

  /// <summary>A new one-pixel pen of <paramref name="c"/>.</summary>
  public static Pen FromSystemColor(Color c) => new(c);
}
