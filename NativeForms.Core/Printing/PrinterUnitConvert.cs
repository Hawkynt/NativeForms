using System.Drawing;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// Converts lengths between the units printers and their drivers use, as <c>System.Drawing.Printing.PrinterUnitConvert</c>:
/// hundredths of an inch (<see cref="PrinterUnit.Display"/>, the page unit), thousandths of an inch, and hundredths and
/// tenths of a millimetre. Whole-number results round to the nearest, halves to even.
/// </summary>
/// <remarks>Converted from dotnet/winforms (MIT, see THIRD-PARTY-NOTICE.dotnet-winforms.txt).</remarks>
public static class PrinterUnitConvert {
  /// <summary>Converts a length.</summary>
  public static double Convert(double value, PrinterUnit fromUnit, PrinterUnit toUnit)
    => value * UnitsPerDisplay(toUnit) / UnitsPerDisplay(fromUnit);

  /// <summary>Converts a length, rounded to a whole number.</summary>
  public static int Convert(int value, PrinterUnit fromUnit, PrinterUnit toUnit)
    => (int)Math.Round(Convert((double)value, fromUnit, toUnit));

  /// <summary>Converts a point.</summary>
  public static Point Convert(Point value, PrinterUnit fromUnit, PrinterUnit toUnit)
    => new(Convert(value.X, fromUnit, toUnit), Convert(value.Y, fromUnit, toUnit));

  /// <summary>Converts a size.</summary>
  public static Size Convert(Size value, PrinterUnit fromUnit, PrinterUnit toUnit)
    => new(Convert(value.Width, fromUnit, toUnit), Convert(value.Height, fromUnit, toUnit));

  /// <summary>Converts a rectangle.</summary>
  public static Rectangle Convert(Rectangle value, PrinterUnit fromUnit, PrinterUnit toUnit)
    => new(Convert(value.X, fromUnit, toUnit), Convert(value.Y, fromUnit, toUnit), Convert(value.Width, fromUnit, toUnit), Convert(value.Height, fromUnit, toUnit));

  /// <summary>Converts margins into new ones.</summary>
  public static Margins Convert(Margins value, PrinterUnit fromUnit, PrinterUnit toUnit) {
    ArgumentNullException.ThrowIfNull(value);
    return new(Convert(value.Left, fromUnit, toUnit), Convert(value.Right, fromUnit, toUnit), Convert(value.Top, fromUnit, toUnit), Convert(value.Bottom, fromUnit, toUnit));
  }

  private static double UnitsPerDisplay(PrinterUnit unit) => unit switch {
    PrinterUnit.Display => 1.0,
    PrinterUnit.ThousandthsOfAnInch => 10.0,
    PrinterUnit.HundredthsOfAMillimeter => 25.4,
    PrinterUnit.TenthsOfAMillimeter => 2.54,
    _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Not a printer unit."),
  };
}
