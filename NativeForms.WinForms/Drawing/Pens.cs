using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Pens</c>: one shared, unchangeable one-pixel <see cref="Pen"/> per named colour, created on first use.</summary>
public static class Pens {
  private static readonly Pen?[] _pens = new Pen?[(int)KnownColor.RebeccaPurple + 1];

  private static Pen Get(KnownColor color) => _pens[(int)color] ??= new(Color.FromKnownColor(color)) { IsShared = true };

  /// <summary>A one-pixel pen of transparent.</summary>
  public static Pen Transparent => Get(KnownColor.Transparent);

  /// <summary>A one-pixel pen of alice blue.</summary>
  public static Pen AliceBlue => Get(KnownColor.AliceBlue);

  /// <summary>A one-pixel pen of antique white.</summary>
  public static Pen AntiqueWhite => Get(KnownColor.AntiqueWhite);

  /// <summary>A one-pixel pen of aqua.</summary>
  public static Pen Aqua => Get(KnownColor.Aqua);

  /// <summary>A one-pixel pen of aquamarine.</summary>
  public static Pen Aquamarine => Get(KnownColor.Aquamarine);

  /// <summary>A one-pixel pen of azure.</summary>
  public static Pen Azure => Get(KnownColor.Azure);

  /// <summary>A one-pixel pen of beige.</summary>
  public static Pen Beige => Get(KnownColor.Beige);

  /// <summary>A one-pixel pen of bisque.</summary>
  public static Pen Bisque => Get(KnownColor.Bisque);

  /// <summary>A one-pixel pen of black.</summary>
  public static Pen Black => Get(KnownColor.Black);

  /// <summary>A one-pixel pen of blanched almond.</summary>
  public static Pen BlanchedAlmond => Get(KnownColor.BlanchedAlmond);

  /// <summary>A one-pixel pen of blue.</summary>
  public static Pen Blue => Get(KnownColor.Blue);

  /// <summary>A one-pixel pen of blue violet.</summary>
  public static Pen BlueViolet => Get(KnownColor.BlueViolet);

  /// <summary>A one-pixel pen of brown.</summary>
  public static Pen Brown => Get(KnownColor.Brown);

  /// <summary>A one-pixel pen of burly wood.</summary>
  public static Pen BurlyWood => Get(KnownColor.BurlyWood);

  /// <summary>A one-pixel pen of cadet blue.</summary>
  public static Pen CadetBlue => Get(KnownColor.CadetBlue);

  /// <summary>A one-pixel pen of chartreuse.</summary>
  public static Pen Chartreuse => Get(KnownColor.Chartreuse);

  /// <summary>A one-pixel pen of chocolate.</summary>
  public static Pen Chocolate => Get(KnownColor.Chocolate);

  /// <summary>A one-pixel pen of coral.</summary>
  public static Pen Coral => Get(KnownColor.Coral);

  /// <summary>A one-pixel pen of cornflower blue.</summary>
  public static Pen CornflowerBlue => Get(KnownColor.CornflowerBlue);

  /// <summary>A one-pixel pen of cornsilk.</summary>
  public static Pen Cornsilk => Get(KnownColor.Cornsilk);

  /// <summary>A one-pixel pen of crimson.</summary>
  public static Pen Crimson => Get(KnownColor.Crimson);

  /// <summary>A one-pixel pen of cyan.</summary>
  public static Pen Cyan => Get(KnownColor.Cyan);

  /// <summary>A one-pixel pen of dark blue.</summary>
  public static Pen DarkBlue => Get(KnownColor.DarkBlue);

  /// <summary>A one-pixel pen of dark cyan.</summary>
  public static Pen DarkCyan => Get(KnownColor.DarkCyan);

  /// <summary>A one-pixel pen of dark goldenrod.</summary>
  public static Pen DarkGoldenrod => Get(KnownColor.DarkGoldenrod);

  /// <summary>A one-pixel pen of dark gray.</summary>
  public static Pen DarkGray => Get(KnownColor.DarkGray);

  /// <summary>A one-pixel pen of dark green.</summary>
  public static Pen DarkGreen => Get(KnownColor.DarkGreen);

  /// <summary>A one-pixel pen of dark khaki.</summary>
  public static Pen DarkKhaki => Get(KnownColor.DarkKhaki);

  /// <summary>A one-pixel pen of dark magenta.</summary>
  public static Pen DarkMagenta => Get(KnownColor.DarkMagenta);

  /// <summary>A one-pixel pen of dark olive green.</summary>
  public static Pen DarkOliveGreen => Get(KnownColor.DarkOliveGreen);

  /// <summary>A one-pixel pen of dark orange.</summary>
  public static Pen DarkOrange => Get(KnownColor.DarkOrange);

  /// <summary>A one-pixel pen of dark orchid.</summary>
  public static Pen DarkOrchid => Get(KnownColor.DarkOrchid);

  /// <summary>A one-pixel pen of dark red.</summary>
  public static Pen DarkRed => Get(KnownColor.DarkRed);

  /// <summary>A one-pixel pen of dark salmon.</summary>
  public static Pen DarkSalmon => Get(KnownColor.DarkSalmon);

  /// <summary>A one-pixel pen of dark sea green.</summary>
  public static Pen DarkSeaGreen => Get(KnownColor.DarkSeaGreen);

  /// <summary>A one-pixel pen of dark slate blue.</summary>
  public static Pen DarkSlateBlue => Get(KnownColor.DarkSlateBlue);

  /// <summary>A one-pixel pen of dark slate gray.</summary>
  public static Pen DarkSlateGray => Get(KnownColor.DarkSlateGray);

  /// <summary>A one-pixel pen of dark turquoise.</summary>
  public static Pen DarkTurquoise => Get(KnownColor.DarkTurquoise);

  /// <summary>A one-pixel pen of dark violet.</summary>
  public static Pen DarkViolet => Get(KnownColor.DarkViolet);

  /// <summary>A one-pixel pen of deep pink.</summary>
  public static Pen DeepPink => Get(KnownColor.DeepPink);

  /// <summary>A one-pixel pen of deep sky blue.</summary>
  public static Pen DeepSkyBlue => Get(KnownColor.DeepSkyBlue);

  /// <summary>A one-pixel pen of dim gray.</summary>
  public static Pen DimGray => Get(KnownColor.DimGray);

  /// <summary>A one-pixel pen of dodger blue.</summary>
  public static Pen DodgerBlue => Get(KnownColor.DodgerBlue);

  /// <summary>A one-pixel pen of firebrick.</summary>
  public static Pen Firebrick => Get(KnownColor.Firebrick);

  /// <summary>A one-pixel pen of floral white.</summary>
  public static Pen FloralWhite => Get(KnownColor.FloralWhite);

  /// <summary>A one-pixel pen of forest green.</summary>
  public static Pen ForestGreen => Get(KnownColor.ForestGreen);

  /// <summary>A one-pixel pen of fuchsia.</summary>
  public static Pen Fuchsia => Get(KnownColor.Fuchsia);

  /// <summary>A one-pixel pen of gainsboro.</summary>
  public static Pen Gainsboro => Get(KnownColor.Gainsboro);

  /// <summary>A one-pixel pen of ghost white.</summary>
  public static Pen GhostWhite => Get(KnownColor.GhostWhite);

  /// <summary>A one-pixel pen of gold.</summary>
  public static Pen Gold => Get(KnownColor.Gold);

  /// <summary>A one-pixel pen of goldenrod.</summary>
  public static Pen Goldenrod => Get(KnownColor.Goldenrod);

  /// <summary>A one-pixel pen of gray.</summary>
  public static Pen Gray => Get(KnownColor.Gray);

  /// <summary>A one-pixel pen of green.</summary>
  public static Pen Green => Get(KnownColor.Green);

  /// <summary>A one-pixel pen of green yellow.</summary>
  public static Pen GreenYellow => Get(KnownColor.GreenYellow);

  /// <summary>A one-pixel pen of honeydew.</summary>
  public static Pen Honeydew => Get(KnownColor.Honeydew);

  /// <summary>A one-pixel pen of hot pink.</summary>
  public static Pen HotPink => Get(KnownColor.HotPink);

  /// <summary>A one-pixel pen of indian red.</summary>
  public static Pen IndianRed => Get(KnownColor.IndianRed);

  /// <summary>A one-pixel pen of indigo.</summary>
  public static Pen Indigo => Get(KnownColor.Indigo);

  /// <summary>A one-pixel pen of ivory.</summary>
  public static Pen Ivory => Get(KnownColor.Ivory);

  /// <summary>A one-pixel pen of khaki.</summary>
  public static Pen Khaki => Get(KnownColor.Khaki);

  /// <summary>A one-pixel pen of lavender.</summary>
  public static Pen Lavender => Get(KnownColor.Lavender);

  /// <summary>A one-pixel pen of lavender blush.</summary>
  public static Pen LavenderBlush => Get(KnownColor.LavenderBlush);

  /// <summary>A one-pixel pen of lawn green.</summary>
  public static Pen LawnGreen => Get(KnownColor.LawnGreen);

  /// <summary>A one-pixel pen of lemon chiffon.</summary>
  public static Pen LemonChiffon => Get(KnownColor.LemonChiffon);

  /// <summary>A one-pixel pen of light blue.</summary>
  public static Pen LightBlue => Get(KnownColor.LightBlue);

  /// <summary>A one-pixel pen of light coral.</summary>
  public static Pen LightCoral => Get(KnownColor.LightCoral);

  /// <summary>A one-pixel pen of light cyan.</summary>
  public static Pen LightCyan => Get(KnownColor.LightCyan);

  /// <summary>A one-pixel pen of light goldenrod yellow.</summary>
  public static Pen LightGoldenrodYellow => Get(KnownColor.LightGoldenrodYellow);

  /// <summary>A one-pixel pen of light gray.</summary>
  public static Pen LightGray => Get(KnownColor.LightGray);

  /// <summary>A one-pixel pen of light green.</summary>
  public static Pen LightGreen => Get(KnownColor.LightGreen);

  /// <summary>A one-pixel pen of light pink.</summary>
  public static Pen LightPink => Get(KnownColor.LightPink);

  /// <summary>A one-pixel pen of light salmon.</summary>
  public static Pen LightSalmon => Get(KnownColor.LightSalmon);

  /// <summary>A one-pixel pen of light sea green.</summary>
  public static Pen LightSeaGreen => Get(KnownColor.LightSeaGreen);

  /// <summary>A one-pixel pen of light sky blue.</summary>
  public static Pen LightSkyBlue => Get(KnownColor.LightSkyBlue);

  /// <summary>A one-pixel pen of light slate gray.</summary>
  public static Pen LightSlateGray => Get(KnownColor.LightSlateGray);

  /// <summary>A one-pixel pen of light steel blue.</summary>
  public static Pen LightSteelBlue => Get(KnownColor.LightSteelBlue);

  /// <summary>A one-pixel pen of light yellow.</summary>
  public static Pen LightYellow => Get(KnownColor.LightYellow);

  /// <summary>A one-pixel pen of lime.</summary>
  public static Pen Lime => Get(KnownColor.Lime);

  /// <summary>A one-pixel pen of lime green.</summary>
  public static Pen LimeGreen => Get(KnownColor.LimeGreen);

  /// <summary>A one-pixel pen of linen.</summary>
  public static Pen Linen => Get(KnownColor.Linen);

  /// <summary>A one-pixel pen of magenta.</summary>
  public static Pen Magenta => Get(KnownColor.Magenta);

  /// <summary>A one-pixel pen of maroon.</summary>
  public static Pen Maroon => Get(KnownColor.Maroon);

  /// <summary>A one-pixel pen of medium aquamarine.</summary>
  public static Pen MediumAquamarine => Get(KnownColor.MediumAquamarine);

  /// <summary>A one-pixel pen of medium blue.</summary>
  public static Pen MediumBlue => Get(KnownColor.MediumBlue);

  /// <summary>A one-pixel pen of medium orchid.</summary>
  public static Pen MediumOrchid => Get(KnownColor.MediumOrchid);

  /// <summary>A one-pixel pen of medium purple.</summary>
  public static Pen MediumPurple => Get(KnownColor.MediumPurple);

  /// <summary>A one-pixel pen of medium sea green.</summary>
  public static Pen MediumSeaGreen => Get(KnownColor.MediumSeaGreen);

  /// <summary>A one-pixel pen of medium slate blue.</summary>
  public static Pen MediumSlateBlue => Get(KnownColor.MediumSlateBlue);

  /// <summary>A one-pixel pen of medium spring green.</summary>
  public static Pen MediumSpringGreen => Get(KnownColor.MediumSpringGreen);

  /// <summary>A one-pixel pen of medium turquoise.</summary>
  public static Pen MediumTurquoise => Get(KnownColor.MediumTurquoise);

  /// <summary>A one-pixel pen of medium violet red.</summary>
  public static Pen MediumVioletRed => Get(KnownColor.MediumVioletRed);

  /// <summary>A one-pixel pen of midnight blue.</summary>
  public static Pen MidnightBlue => Get(KnownColor.MidnightBlue);

  /// <summary>A one-pixel pen of mint cream.</summary>
  public static Pen MintCream => Get(KnownColor.MintCream);

  /// <summary>A one-pixel pen of misty rose.</summary>
  public static Pen MistyRose => Get(KnownColor.MistyRose);

  /// <summary>A one-pixel pen of moccasin.</summary>
  public static Pen Moccasin => Get(KnownColor.Moccasin);

  /// <summary>A one-pixel pen of navajo white.</summary>
  public static Pen NavajoWhite => Get(KnownColor.NavajoWhite);

  /// <summary>A one-pixel pen of navy.</summary>
  public static Pen Navy => Get(KnownColor.Navy);

  /// <summary>A one-pixel pen of old lace.</summary>
  public static Pen OldLace => Get(KnownColor.OldLace);

  /// <summary>A one-pixel pen of olive.</summary>
  public static Pen Olive => Get(KnownColor.Olive);

  /// <summary>A one-pixel pen of olive drab.</summary>
  public static Pen OliveDrab => Get(KnownColor.OliveDrab);

  /// <summary>A one-pixel pen of orange.</summary>
  public static Pen Orange => Get(KnownColor.Orange);

  /// <summary>A one-pixel pen of orange red.</summary>
  public static Pen OrangeRed => Get(KnownColor.OrangeRed);

  /// <summary>A one-pixel pen of orchid.</summary>
  public static Pen Orchid => Get(KnownColor.Orchid);

  /// <summary>A one-pixel pen of pale goldenrod.</summary>
  public static Pen PaleGoldenrod => Get(KnownColor.PaleGoldenrod);

  /// <summary>A one-pixel pen of pale green.</summary>
  public static Pen PaleGreen => Get(KnownColor.PaleGreen);

  /// <summary>A one-pixel pen of pale turquoise.</summary>
  public static Pen PaleTurquoise => Get(KnownColor.PaleTurquoise);

  /// <summary>A one-pixel pen of pale violet red.</summary>
  public static Pen PaleVioletRed => Get(KnownColor.PaleVioletRed);

  /// <summary>A one-pixel pen of papaya whip.</summary>
  public static Pen PapayaWhip => Get(KnownColor.PapayaWhip);

  /// <summary>A one-pixel pen of peach puff.</summary>
  public static Pen PeachPuff => Get(KnownColor.PeachPuff);

  /// <summary>A one-pixel pen of peru.</summary>
  public static Pen Peru => Get(KnownColor.Peru);

  /// <summary>A one-pixel pen of pink.</summary>
  public static Pen Pink => Get(KnownColor.Pink);

  /// <summary>A one-pixel pen of plum.</summary>
  public static Pen Plum => Get(KnownColor.Plum);

  /// <summary>A one-pixel pen of powder blue.</summary>
  public static Pen PowderBlue => Get(KnownColor.PowderBlue);

  /// <summary>A one-pixel pen of purple.</summary>
  public static Pen Purple => Get(KnownColor.Purple);

  /// <summary>A one-pixel pen of red.</summary>
  public static Pen Red => Get(KnownColor.Red);

  /// <summary>A one-pixel pen of rosy brown.</summary>
  public static Pen RosyBrown => Get(KnownColor.RosyBrown);

  /// <summary>A one-pixel pen of royal blue.</summary>
  public static Pen RoyalBlue => Get(KnownColor.RoyalBlue);

  /// <summary>A one-pixel pen of saddle brown.</summary>
  public static Pen SaddleBrown => Get(KnownColor.SaddleBrown);

  /// <summary>A one-pixel pen of salmon.</summary>
  public static Pen Salmon => Get(KnownColor.Salmon);

  /// <summary>A one-pixel pen of sandy brown.</summary>
  public static Pen SandyBrown => Get(KnownColor.SandyBrown);

  /// <summary>A one-pixel pen of sea green.</summary>
  public static Pen SeaGreen => Get(KnownColor.SeaGreen);

  /// <summary>A one-pixel pen of sea shell.</summary>
  public static Pen SeaShell => Get(KnownColor.SeaShell);

  /// <summary>A one-pixel pen of sienna.</summary>
  public static Pen Sienna => Get(KnownColor.Sienna);

  /// <summary>A one-pixel pen of silver.</summary>
  public static Pen Silver => Get(KnownColor.Silver);

  /// <summary>A one-pixel pen of sky blue.</summary>
  public static Pen SkyBlue => Get(KnownColor.SkyBlue);

  /// <summary>A one-pixel pen of slate blue.</summary>
  public static Pen SlateBlue => Get(KnownColor.SlateBlue);

  /// <summary>A one-pixel pen of slate gray.</summary>
  public static Pen SlateGray => Get(KnownColor.SlateGray);

  /// <summary>A one-pixel pen of snow.</summary>
  public static Pen Snow => Get(KnownColor.Snow);

  /// <summary>A one-pixel pen of spring green.</summary>
  public static Pen SpringGreen => Get(KnownColor.SpringGreen);

  /// <summary>A one-pixel pen of steel blue.</summary>
  public static Pen SteelBlue => Get(KnownColor.SteelBlue);

  /// <summary>A one-pixel pen of tan.</summary>
  public static Pen Tan => Get(KnownColor.Tan);

  /// <summary>A one-pixel pen of teal.</summary>
  public static Pen Teal => Get(KnownColor.Teal);

  /// <summary>A one-pixel pen of thistle.</summary>
  public static Pen Thistle => Get(KnownColor.Thistle);

  /// <summary>A one-pixel pen of tomato.</summary>
  public static Pen Tomato => Get(KnownColor.Tomato);

  /// <summary>A one-pixel pen of turquoise.</summary>
  public static Pen Turquoise => Get(KnownColor.Turquoise);

  /// <summary>A one-pixel pen of violet.</summary>
  public static Pen Violet => Get(KnownColor.Violet);

  /// <summary>A one-pixel pen of wheat.</summary>
  public static Pen Wheat => Get(KnownColor.Wheat);

  /// <summary>A one-pixel pen of white.</summary>
  public static Pen White => Get(KnownColor.White);

  /// <summary>A one-pixel pen of white smoke.</summary>
  public static Pen WhiteSmoke => Get(KnownColor.WhiteSmoke);

  /// <summary>A one-pixel pen of yellow.</summary>
  public static Pen Yellow => Get(KnownColor.Yellow);

  /// <summary>A one-pixel pen of yellow green.</summary>
  public static Pen YellowGreen => Get(KnownColor.YellowGreen);

  /// <summary>A one-pixel pen of rebecca purple.</summary>
  public static Pen RebeccaPurple => Get(KnownColor.RebeccaPurple);
}
