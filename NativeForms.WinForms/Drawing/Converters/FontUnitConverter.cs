using System.ComponentModel;
using System.Globalization;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>FontConverter.FontUnitConverter</c>: the units a font size may have, by name.</summary>
/// <remarks>Written from System.Drawing.Common of dotnet/winforms, MIT licence, © .NET Foundation and Contributors, without its reflection.</remarks>
public class FontUnitConverter : EnumConverter {
  private static readonly StandardValuesCollection _units = new(new[] {
    GraphicsUnit.World, GraphicsUnit.Pixel, GraphicsUnit.Point, GraphicsUnit.Inch, GraphicsUnit.Document, GraphicsUnit.Millimeter,
  });

  /// <summary>Makes the converter.</summary>
  public FontUnitConverter() : base(typeof(GraphicsUnit)) { }

  /// <summary>Reads a unit by its name, whatever its case.</summary>
  /// <exception cref="FormatException">There is no such unit.</exception>
  public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) {
    if (value is not string text)
      return base.ConvertFrom(context, culture, value);

    return Enum.TryParse<GraphicsUnit>(text, ignoreCase: true, out var unit) ? unit : throw new FormatException($"{text} is not a valid value for GraphicsUnit.");
  }

  /// <summary>Every unit but <see cref="GraphicsUnit.Display"/>, which no font has.</summary>
  public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) => _units;
}
