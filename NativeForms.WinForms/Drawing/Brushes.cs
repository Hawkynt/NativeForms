using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Brushes</c>: one shared, unchangeable <see cref="SolidBrush"/> per named colour, created on first use.</summary>
public static class Brushes {
  private static readonly SolidBrush?[] _brushes = new SolidBrush?[(int)KnownColor.RebeccaPurple + 1];

  private static SolidBrush Get(KnownColor color) => _brushes[(int)color] ??= new(Color.FromKnownColor(color)) { IsShared = true };

  /// <summary>A brush of transparent.</summary>
  public static Brush Transparent => Get(KnownColor.Transparent);

  /// <summary>A brush of alice blue.</summary>
  public static Brush AliceBlue => Get(KnownColor.AliceBlue);

  /// <summary>A brush of antique white.</summary>
  public static Brush AntiqueWhite => Get(KnownColor.AntiqueWhite);

  /// <summary>A brush of aqua.</summary>
  public static Brush Aqua => Get(KnownColor.Aqua);

  /// <summary>A brush of aquamarine.</summary>
  public static Brush Aquamarine => Get(KnownColor.Aquamarine);

  /// <summary>A brush of azure.</summary>
  public static Brush Azure => Get(KnownColor.Azure);

  /// <summary>A brush of beige.</summary>
  public static Brush Beige => Get(KnownColor.Beige);

  /// <summary>A brush of bisque.</summary>
  public static Brush Bisque => Get(KnownColor.Bisque);

  /// <summary>A brush of black.</summary>
  public static Brush Black => Get(KnownColor.Black);

  /// <summary>A brush of blanched almond.</summary>
  public static Brush BlanchedAlmond => Get(KnownColor.BlanchedAlmond);

  /// <summary>A brush of blue.</summary>
  public static Brush Blue => Get(KnownColor.Blue);

  /// <summary>A brush of blue violet.</summary>
  public static Brush BlueViolet => Get(KnownColor.BlueViolet);

  /// <summary>A brush of brown.</summary>
  public static Brush Brown => Get(KnownColor.Brown);

  /// <summary>A brush of burly wood.</summary>
  public static Brush BurlyWood => Get(KnownColor.BurlyWood);

  /// <summary>A brush of cadet blue.</summary>
  public static Brush CadetBlue => Get(KnownColor.CadetBlue);

  /// <summary>A brush of chartreuse.</summary>
  public static Brush Chartreuse => Get(KnownColor.Chartreuse);

  /// <summary>A brush of chocolate.</summary>
  public static Brush Chocolate => Get(KnownColor.Chocolate);

  /// <summary>A brush of coral.</summary>
  public static Brush Coral => Get(KnownColor.Coral);

  /// <summary>A brush of cornflower blue.</summary>
  public static Brush CornflowerBlue => Get(KnownColor.CornflowerBlue);

  /// <summary>A brush of cornsilk.</summary>
  public static Brush Cornsilk => Get(KnownColor.Cornsilk);

  /// <summary>A brush of crimson.</summary>
  public static Brush Crimson => Get(KnownColor.Crimson);

  /// <summary>A brush of cyan.</summary>
  public static Brush Cyan => Get(KnownColor.Cyan);

  /// <summary>A brush of dark blue.</summary>
  public static Brush DarkBlue => Get(KnownColor.DarkBlue);

  /// <summary>A brush of dark cyan.</summary>
  public static Brush DarkCyan => Get(KnownColor.DarkCyan);

  /// <summary>A brush of dark goldenrod.</summary>
  public static Brush DarkGoldenrod => Get(KnownColor.DarkGoldenrod);

  /// <summary>A brush of dark gray.</summary>
  public static Brush DarkGray => Get(KnownColor.DarkGray);

  /// <summary>A brush of dark green.</summary>
  public static Brush DarkGreen => Get(KnownColor.DarkGreen);

  /// <summary>A brush of dark khaki.</summary>
  public static Brush DarkKhaki => Get(KnownColor.DarkKhaki);

  /// <summary>A brush of dark magenta.</summary>
  public static Brush DarkMagenta => Get(KnownColor.DarkMagenta);

  /// <summary>A brush of dark olive green.</summary>
  public static Brush DarkOliveGreen => Get(KnownColor.DarkOliveGreen);

  /// <summary>A brush of dark orange.</summary>
  public static Brush DarkOrange => Get(KnownColor.DarkOrange);

  /// <summary>A brush of dark orchid.</summary>
  public static Brush DarkOrchid => Get(KnownColor.DarkOrchid);

  /// <summary>A brush of dark red.</summary>
  public static Brush DarkRed => Get(KnownColor.DarkRed);

  /// <summary>A brush of dark salmon.</summary>
  public static Brush DarkSalmon => Get(KnownColor.DarkSalmon);

  /// <summary>A brush of dark sea green.</summary>
  public static Brush DarkSeaGreen => Get(KnownColor.DarkSeaGreen);

  /// <summary>A brush of dark slate blue.</summary>
  public static Brush DarkSlateBlue => Get(KnownColor.DarkSlateBlue);

  /// <summary>A brush of dark slate gray.</summary>
  public static Brush DarkSlateGray => Get(KnownColor.DarkSlateGray);

  /// <summary>A brush of dark turquoise.</summary>
  public static Brush DarkTurquoise => Get(KnownColor.DarkTurquoise);

  /// <summary>A brush of dark violet.</summary>
  public static Brush DarkViolet => Get(KnownColor.DarkViolet);

  /// <summary>A brush of deep pink.</summary>
  public static Brush DeepPink => Get(KnownColor.DeepPink);

  /// <summary>A brush of deep sky blue.</summary>
  public static Brush DeepSkyBlue => Get(KnownColor.DeepSkyBlue);

  /// <summary>A brush of dim gray.</summary>
  public static Brush DimGray => Get(KnownColor.DimGray);

  /// <summary>A brush of dodger blue.</summary>
  public static Brush DodgerBlue => Get(KnownColor.DodgerBlue);

  /// <summary>A brush of firebrick.</summary>
  public static Brush Firebrick => Get(KnownColor.Firebrick);

  /// <summary>A brush of floral white.</summary>
  public static Brush FloralWhite => Get(KnownColor.FloralWhite);

  /// <summary>A brush of forest green.</summary>
  public static Brush ForestGreen => Get(KnownColor.ForestGreen);

  /// <summary>A brush of fuchsia.</summary>
  public static Brush Fuchsia => Get(KnownColor.Fuchsia);

  /// <summary>A brush of gainsboro.</summary>
  public static Brush Gainsboro => Get(KnownColor.Gainsboro);

  /// <summary>A brush of ghost white.</summary>
  public static Brush GhostWhite => Get(KnownColor.GhostWhite);

  /// <summary>A brush of gold.</summary>
  public static Brush Gold => Get(KnownColor.Gold);

  /// <summary>A brush of goldenrod.</summary>
  public static Brush Goldenrod => Get(KnownColor.Goldenrod);

  /// <summary>A brush of gray.</summary>
  public static Brush Gray => Get(KnownColor.Gray);

  /// <summary>A brush of green.</summary>
  public static Brush Green => Get(KnownColor.Green);

  /// <summary>A brush of green yellow.</summary>
  public static Brush GreenYellow => Get(KnownColor.GreenYellow);

  /// <summary>A brush of honeydew.</summary>
  public static Brush Honeydew => Get(KnownColor.Honeydew);

  /// <summary>A brush of hot pink.</summary>
  public static Brush HotPink => Get(KnownColor.HotPink);

  /// <summary>A brush of indian red.</summary>
  public static Brush IndianRed => Get(KnownColor.IndianRed);

  /// <summary>A brush of indigo.</summary>
  public static Brush Indigo => Get(KnownColor.Indigo);

  /// <summary>A brush of ivory.</summary>
  public static Brush Ivory => Get(KnownColor.Ivory);

  /// <summary>A brush of khaki.</summary>
  public static Brush Khaki => Get(KnownColor.Khaki);

  /// <summary>A brush of lavender.</summary>
  public static Brush Lavender => Get(KnownColor.Lavender);

  /// <summary>A brush of lavender blush.</summary>
  public static Brush LavenderBlush => Get(KnownColor.LavenderBlush);

  /// <summary>A brush of lawn green.</summary>
  public static Brush LawnGreen => Get(KnownColor.LawnGreen);

  /// <summary>A brush of lemon chiffon.</summary>
  public static Brush LemonChiffon => Get(KnownColor.LemonChiffon);

  /// <summary>A brush of light blue.</summary>
  public static Brush LightBlue => Get(KnownColor.LightBlue);

  /// <summary>A brush of light coral.</summary>
  public static Brush LightCoral => Get(KnownColor.LightCoral);

  /// <summary>A brush of light cyan.</summary>
  public static Brush LightCyan => Get(KnownColor.LightCyan);

  /// <summary>A brush of light goldenrod yellow.</summary>
  public static Brush LightGoldenrodYellow => Get(KnownColor.LightGoldenrodYellow);

  /// <summary>A brush of light gray.</summary>
  public static Brush LightGray => Get(KnownColor.LightGray);

  /// <summary>A brush of light green.</summary>
  public static Brush LightGreen => Get(KnownColor.LightGreen);

  /// <summary>A brush of light pink.</summary>
  public static Brush LightPink => Get(KnownColor.LightPink);

  /// <summary>A brush of light salmon.</summary>
  public static Brush LightSalmon => Get(KnownColor.LightSalmon);

  /// <summary>A brush of light sea green.</summary>
  public static Brush LightSeaGreen => Get(KnownColor.LightSeaGreen);

  /// <summary>A brush of light sky blue.</summary>
  public static Brush LightSkyBlue => Get(KnownColor.LightSkyBlue);

  /// <summary>A brush of light slate gray.</summary>
  public static Brush LightSlateGray => Get(KnownColor.LightSlateGray);

  /// <summary>A brush of light steel blue.</summary>
  public static Brush LightSteelBlue => Get(KnownColor.LightSteelBlue);

  /// <summary>A brush of light yellow.</summary>
  public static Brush LightYellow => Get(KnownColor.LightYellow);

  /// <summary>A brush of lime.</summary>
  public static Brush Lime => Get(KnownColor.Lime);

  /// <summary>A brush of lime green.</summary>
  public static Brush LimeGreen => Get(KnownColor.LimeGreen);

  /// <summary>A brush of linen.</summary>
  public static Brush Linen => Get(KnownColor.Linen);

  /// <summary>A brush of magenta.</summary>
  public static Brush Magenta => Get(KnownColor.Magenta);

  /// <summary>A brush of maroon.</summary>
  public static Brush Maroon => Get(KnownColor.Maroon);

  /// <summary>A brush of medium aquamarine.</summary>
  public static Brush MediumAquamarine => Get(KnownColor.MediumAquamarine);

  /// <summary>A brush of medium blue.</summary>
  public static Brush MediumBlue => Get(KnownColor.MediumBlue);

  /// <summary>A brush of medium orchid.</summary>
  public static Brush MediumOrchid => Get(KnownColor.MediumOrchid);

  /// <summary>A brush of medium purple.</summary>
  public static Brush MediumPurple => Get(KnownColor.MediumPurple);

  /// <summary>A brush of medium sea green.</summary>
  public static Brush MediumSeaGreen => Get(KnownColor.MediumSeaGreen);

  /// <summary>A brush of medium slate blue.</summary>
  public static Brush MediumSlateBlue => Get(KnownColor.MediumSlateBlue);

  /// <summary>A brush of medium spring green.</summary>
  public static Brush MediumSpringGreen => Get(KnownColor.MediumSpringGreen);

  /// <summary>A brush of medium turquoise.</summary>
  public static Brush MediumTurquoise => Get(KnownColor.MediumTurquoise);

  /// <summary>A brush of medium violet red.</summary>
  public static Brush MediumVioletRed => Get(KnownColor.MediumVioletRed);

  /// <summary>A brush of midnight blue.</summary>
  public static Brush MidnightBlue => Get(KnownColor.MidnightBlue);

  /// <summary>A brush of mint cream.</summary>
  public static Brush MintCream => Get(KnownColor.MintCream);

  /// <summary>A brush of misty rose.</summary>
  public static Brush MistyRose => Get(KnownColor.MistyRose);

  /// <summary>A brush of moccasin.</summary>
  public static Brush Moccasin => Get(KnownColor.Moccasin);

  /// <summary>A brush of navajo white.</summary>
  public static Brush NavajoWhite => Get(KnownColor.NavajoWhite);

  /// <summary>A brush of navy.</summary>
  public static Brush Navy => Get(KnownColor.Navy);

  /// <summary>A brush of old lace.</summary>
  public static Brush OldLace => Get(KnownColor.OldLace);

  /// <summary>A brush of olive.</summary>
  public static Brush Olive => Get(KnownColor.Olive);

  /// <summary>A brush of olive drab.</summary>
  public static Brush OliveDrab => Get(KnownColor.OliveDrab);

  /// <summary>A brush of orange.</summary>
  public static Brush Orange => Get(KnownColor.Orange);

  /// <summary>A brush of orange red.</summary>
  public static Brush OrangeRed => Get(KnownColor.OrangeRed);

  /// <summary>A brush of orchid.</summary>
  public static Brush Orchid => Get(KnownColor.Orchid);

  /// <summary>A brush of pale goldenrod.</summary>
  public static Brush PaleGoldenrod => Get(KnownColor.PaleGoldenrod);

  /// <summary>A brush of pale green.</summary>
  public static Brush PaleGreen => Get(KnownColor.PaleGreen);

  /// <summary>A brush of pale turquoise.</summary>
  public static Brush PaleTurquoise => Get(KnownColor.PaleTurquoise);

  /// <summary>A brush of pale violet red.</summary>
  public static Brush PaleVioletRed => Get(KnownColor.PaleVioletRed);

  /// <summary>A brush of papaya whip.</summary>
  public static Brush PapayaWhip => Get(KnownColor.PapayaWhip);

  /// <summary>A brush of peach puff.</summary>
  public static Brush PeachPuff => Get(KnownColor.PeachPuff);

  /// <summary>A brush of peru.</summary>
  public static Brush Peru => Get(KnownColor.Peru);

  /// <summary>A brush of pink.</summary>
  public static Brush Pink => Get(KnownColor.Pink);

  /// <summary>A brush of plum.</summary>
  public static Brush Plum => Get(KnownColor.Plum);

  /// <summary>A brush of powder blue.</summary>
  public static Brush PowderBlue => Get(KnownColor.PowderBlue);

  /// <summary>A brush of purple.</summary>
  public static Brush Purple => Get(KnownColor.Purple);

  /// <summary>A brush of red.</summary>
  public static Brush Red => Get(KnownColor.Red);

  /// <summary>A brush of rosy brown.</summary>
  public static Brush RosyBrown => Get(KnownColor.RosyBrown);

  /// <summary>A brush of royal blue.</summary>
  public static Brush RoyalBlue => Get(KnownColor.RoyalBlue);

  /// <summary>A brush of saddle brown.</summary>
  public static Brush SaddleBrown => Get(KnownColor.SaddleBrown);

  /// <summary>A brush of salmon.</summary>
  public static Brush Salmon => Get(KnownColor.Salmon);

  /// <summary>A brush of sandy brown.</summary>
  public static Brush SandyBrown => Get(KnownColor.SandyBrown);

  /// <summary>A brush of sea green.</summary>
  public static Brush SeaGreen => Get(KnownColor.SeaGreen);

  /// <summary>A brush of sea shell.</summary>
  public static Brush SeaShell => Get(KnownColor.SeaShell);

  /// <summary>A brush of sienna.</summary>
  public static Brush Sienna => Get(KnownColor.Sienna);

  /// <summary>A brush of silver.</summary>
  public static Brush Silver => Get(KnownColor.Silver);

  /// <summary>A brush of sky blue.</summary>
  public static Brush SkyBlue => Get(KnownColor.SkyBlue);

  /// <summary>A brush of slate blue.</summary>
  public static Brush SlateBlue => Get(KnownColor.SlateBlue);

  /// <summary>A brush of slate gray.</summary>
  public static Brush SlateGray => Get(KnownColor.SlateGray);

  /// <summary>A brush of snow.</summary>
  public static Brush Snow => Get(KnownColor.Snow);

  /// <summary>A brush of spring green.</summary>
  public static Brush SpringGreen => Get(KnownColor.SpringGreen);

  /// <summary>A brush of steel blue.</summary>
  public static Brush SteelBlue => Get(KnownColor.SteelBlue);

  /// <summary>A brush of tan.</summary>
  public static Brush Tan => Get(KnownColor.Tan);

  /// <summary>A brush of teal.</summary>
  public static Brush Teal => Get(KnownColor.Teal);

  /// <summary>A brush of thistle.</summary>
  public static Brush Thistle => Get(KnownColor.Thistle);

  /// <summary>A brush of tomato.</summary>
  public static Brush Tomato => Get(KnownColor.Tomato);

  /// <summary>A brush of turquoise.</summary>
  public static Brush Turquoise => Get(KnownColor.Turquoise);

  /// <summary>A brush of violet.</summary>
  public static Brush Violet => Get(KnownColor.Violet);

  /// <summary>A brush of wheat.</summary>
  public static Brush Wheat => Get(KnownColor.Wheat);

  /// <summary>A brush of white.</summary>
  public static Brush White => Get(KnownColor.White);

  /// <summary>A brush of white smoke.</summary>
  public static Brush WhiteSmoke => Get(KnownColor.WhiteSmoke);

  /// <summary>A brush of yellow.</summary>
  public static Brush Yellow => Get(KnownColor.Yellow);

  /// <summary>A brush of yellow green.</summary>
  public static Brush YellowGreen => Get(KnownColor.YellowGreen);

  /// <summary>A brush of rebecca purple.</summary>
  public static Brush RebeccaPurple => Get(KnownColor.RebeccaPurple);
}
