#if NETSTANDARD
// In the namespace the other frameworks have these in, so that no source file has to know the difference.
namespace System.Drawing;

#if !NETSTANDARD2_1_OR_GREATER
/// <summary><c>System.Drawing.KnownColor</c>, which .NET Standard 2.0 leaves out, with the values it has everywhere else.</summary>
internal enum KnownColor {
  ActiveBorder = 1,
  ActiveCaption = 2,
  ActiveCaptionText = 3,
  AppWorkspace = 4,
  Control = 5,
  ControlDark = 6,
  ControlDarkDark = 7,
  ControlLight = 8,
  ControlLightLight = 9,
  ControlText = 10,
  Desktop = 11,
  GrayText = 12,
  Highlight = 13,
  HighlightText = 14,
  HotTrack = 15,
  InactiveBorder = 16,
  InactiveCaption = 17,
  InactiveCaptionText = 18,
  Info = 19,
  InfoText = 20,
  Menu = 21,
  MenuText = 22,
  ScrollBar = 23,
  Window = 24,
  WindowFrame = 25,
  WindowText = 26,
  Transparent = 27,
  AliceBlue = 28,
  AntiqueWhite = 29,
  Aqua = 30,
  Aquamarine = 31,
  Azure = 32,
  Beige = 33,
  Bisque = 34,
  Black = 35,
  BlanchedAlmond = 36,
  Blue = 37,
  BlueViolet = 38,
  Brown = 39,
  BurlyWood = 40,
  CadetBlue = 41,
  Chartreuse = 42,
  Chocolate = 43,
  Coral = 44,
  CornflowerBlue = 45,
  Cornsilk = 46,
  Crimson = 47,
  Cyan = 48,
  DarkBlue = 49,
  DarkCyan = 50,
  DarkGoldenrod = 51,
  DarkGray = 52,
  DarkGreen = 53,
  DarkKhaki = 54,
  DarkMagenta = 55,
  DarkOliveGreen = 56,
  DarkOrange = 57,
  DarkOrchid = 58,
  DarkRed = 59,
  DarkSalmon = 60,
  DarkSeaGreen = 61,
  DarkSlateBlue = 62,
  DarkSlateGray = 63,
  DarkTurquoise = 64,
  DarkViolet = 65,
  DeepPink = 66,
  DeepSkyBlue = 67,
  DimGray = 68,
  DodgerBlue = 69,
  Firebrick = 70,
  FloralWhite = 71,
  ForestGreen = 72,
  Fuchsia = 73,
  Gainsboro = 74,
  GhostWhite = 75,
  Gold = 76,
  Goldenrod = 77,
  Gray = 78,
  Green = 79,
  GreenYellow = 80,
  Honeydew = 81,
  HotPink = 82,
  IndianRed = 83,
  Indigo = 84,
  Ivory = 85,
  Khaki = 86,
  Lavender = 87,
  LavenderBlush = 88,
  LawnGreen = 89,
  LemonChiffon = 90,
  LightBlue = 91,
  LightCoral = 92,
  LightCyan = 93,
  LightGoldenrodYellow = 94,
  LightGray = 95,
  LightGreen = 96,
  LightPink = 97,
  LightSalmon = 98,
  LightSeaGreen = 99,
  LightSkyBlue = 100,
  LightSlateGray = 101,
  LightSteelBlue = 102,
  LightYellow = 103,
  Lime = 104,
  LimeGreen = 105,
  Linen = 106,
  Magenta = 107,
  Maroon = 108,
  MediumAquamarine = 109,
  MediumBlue = 110,
  MediumOrchid = 111,
  MediumPurple = 112,
  MediumSeaGreen = 113,
  MediumSlateBlue = 114,
  MediumSpringGreen = 115,
  MediumTurquoise = 116,
  MediumVioletRed = 117,
  MidnightBlue = 118,
  MintCream = 119,
  MistyRose = 120,
  Moccasin = 121,
  NavajoWhite = 122,
  Navy = 123,
  OldLace = 124,
  Olive = 125,
  OliveDrab = 126,
  Orange = 127,
  OrangeRed = 128,
  Orchid = 129,
  PaleGoldenrod = 130,
  PaleGreen = 131,
  PaleTurquoise = 132,
  PaleVioletRed = 133,
  PapayaWhip = 134,
  PeachPuff = 135,
  Peru = 136,
  Pink = 137,
  Plum = 138,
  PowderBlue = 139,
  Purple = 140,
  Red = 141,
  RosyBrown = 142,
  RoyalBlue = 143,
  SaddleBrown = 144,
  Salmon = 145,
  SandyBrown = 146,
  SeaGreen = 147,
  SeaShell = 148,
  Sienna = 149,
  Silver = 150,
  SkyBlue = 151,
  SlateBlue = 152,
  SlateGray = 153,
  Snow = 154,
  SpringGreen = 155,
  SteelBlue = 156,
  Tan = 157,
  Teal = 158,
  Thistle = 159,
  Tomato = 160,
  Turquoise = 161,
  Violet = 162,
  Wheat = 163,
  White = 164,
  WhiteSmoke = 165,
  Yellow = 166,
  YellowGreen = 167,
  ButtonFace = 168,
  ButtonHighlight = 169,
  ButtonShadow = 170,
  GradientActiveCaption = 171,
  GradientInactiveCaption = 172,
  MenuBar = 173,
  MenuHighlight = 174,
  RebeccaPurple = 175,
}

/// <summary>The colours of <see cref="KnownColor"/>: .NET Standard 2.0 finds them by name.</summary>
internal static class KnownColors {
  extension(Color) {
    /// <summary>The colour <paramref name="color"/> names; <c>RebeccaPurple</c> is newer than .NET Framework's list.</summary>
    public static Color FromKnownColor(KnownColor color)
      => color == KnownColor.RebeccaPurple ? Color.FromArgb(0x66, 0x33, 0x99) : Color.FromName(color.ToString());
  }

  extension(Color color) {
    /// <summary>Whether a colour made by name is one the framework knows: an unknown name gives one without any component.</summary>
    public bool IsKnownColor => color.IsNamedColor && color.ToArgb() != 0;
  }
}
#endif

/// <summary><c>System.Drawing.SystemColors</c>, which .NET Standard leaves out.</summary>
internal static class SystemColors {
  public static Color ActiveBorder => Color.FromKnownColor(KnownColor.ActiveBorder);
  public static Color ActiveCaption => Color.FromKnownColor(KnownColor.ActiveCaption);
  public static Color ActiveCaptionText => Color.FromKnownColor(KnownColor.ActiveCaptionText);
  public static Color AppWorkspace => Color.FromKnownColor(KnownColor.AppWorkspace);
  public static Color Control => Color.FromKnownColor(KnownColor.Control);
  public static Color ControlDark => Color.FromKnownColor(KnownColor.ControlDark);
  public static Color ControlDarkDark => Color.FromKnownColor(KnownColor.ControlDarkDark);
  public static Color ControlLight => Color.FromKnownColor(KnownColor.ControlLight);
  public static Color ControlLightLight => Color.FromKnownColor(KnownColor.ControlLightLight);
  public static Color ControlText => Color.FromKnownColor(KnownColor.ControlText);
  public static Color Desktop => Color.FromKnownColor(KnownColor.Desktop);
  public static Color GrayText => Color.FromKnownColor(KnownColor.GrayText);
  public static Color Highlight => Color.FromKnownColor(KnownColor.Highlight);
  public static Color HighlightText => Color.FromKnownColor(KnownColor.HighlightText);
  public static Color HotTrack => Color.FromKnownColor(KnownColor.HotTrack);
  public static Color InactiveBorder => Color.FromKnownColor(KnownColor.InactiveBorder);
  public static Color InactiveCaption => Color.FromKnownColor(KnownColor.InactiveCaption);
  public static Color InactiveCaptionText => Color.FromKnownColor(KnownColor.InactiveCaptionText);
  public static Color Info => Color.FromKnownColor(KnownColor.Info);
  public static Color InfoText => Color.FromKnownColor(KnownColor.InfoText);
  public static Color Menu => Color.FromKnownColor(KnownColor.Menu);
  public static Color MenuText => Color.FromKnownColor(KnownColor.MenuText);
  public static Color ScrollBar => Color.FromKnownColor(KnownColor.ScrollBar);
  public static Color Window => Color.FromKnownColor(KnownColor.Window);
  public static Color WindowFrame => Color.FromKnownColor(KnownColor.WindowFrame);
  public static Color WindowText => Color.FromKnownColor(KnownColor.WindowText);
  public static Color ButtonFace => Color.FromKnownColor(KnownColor.ButtonFace);
  public static Color ButtonHighlight => Color.FromKnownColor(KnownColor.ButtonHighlight);
  public static Color ButtonShadow => Color.FromKnownColor(KnownColor.ButtonShadow);
  public static Color GradientActiveCaption => Color.FromKnownColor(KnownColor.GradientActiveCaption);
  public static Color GradientInactiveCaption => Color.FromKnownColor(KnownColor.GradientInactiveCaption);
  public static Color MenuBar => Color.FromKnownColor(KnownColor.MenuBar);
  public static Color MenuHighlight => Color.FromKnownColor(KnownColor.MenuHighlight);
}

/// <summary>The part of <c>System.Drawing.ColorTranslator</c> the toolkit uses, which .NET Standard leaves out.</summary>
internal static class ColorTranslator {
  /// <summary>The colour an HTML page names: <c>#rgb</c>, <c>#rrggbb</c>, a colour's name or one of CSS 2's system colours.</summary>
  /// <exception cref="ArgumentException">It is none of these.</exception>
  public static Color FromHtml(string text) {
    if (string.IsNullOrEmpty(text))
      return Color.Empty;

    if (text[0] == '#' && text.Length is 4 or 7 && int.TryParse(text.Substring(1), Globalization.NumberStyles.AllowHexSpecifier, Globalization.CultureInfo.InvariantCulture, out var rgb))
      return text.Length == 7
        ? Color.FromArgb(rgb >> 16, rgb >> 8 & 0xFF, rgb & 0xFF)
        : Color.FromArgb((rgb >> 8) * 0x11, (rgb >> 4 & 0xF) * 0x11, (rgb & 0xF) * 0x11);

    var named = text.ToLowerInvariant() switch {
      "lightgrey" => Color.LightGray,
      "background" => SystemColors.Desktop,
      "buttonface" or "threedface" => SystemColors.Control,
      "buttonhighlight" or "threedlightshadow" => SystemColors.ControlLightLight,
      "buttonshadow" => SystemColors.ControlDark,
      "buttontext" => SystemColors.ControlText,
      "captiontext" => SystemColors.ActiveCaptionText,
      "infobackground" => SystemColors.Info,
      "threeddarkshadow" => SystemColors.ControlDarkDark,
      "threedhighlight" => SystemColors.ControlLight,
      _ => Color.FromName(text),
    };
    return named.IsKnownColor ? named : throw new ArgumentException($"'{text}' is no HTML colour.", nameof(text));
  }
}
#endif
