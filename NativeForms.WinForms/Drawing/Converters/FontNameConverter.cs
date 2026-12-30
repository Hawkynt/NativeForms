using System.ComponentModel;
using System.Globalization;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>FontConverter.FontNameConverter</c>: completes a font name to an installed family's and lists those there are.
/// </summary>
/// <remarks>Written from System.Drawing.Common of dotnet/winforms, MIT licence, © .NET Foundation and Contributors, without its reflection.</remarks>
public sealed class FontNameConverter : TypeConverter, IDisposable {
  private StandardValuesCollection? _names;

  /// <summary>Does nothing: the converter holds no native resource.</summary>
  void IDisposable.Dispose() { }

  /// <inheritdoc/>
  public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

  /// <summary>The installed family of that name whatever its case, else the shortest that starts so, else the text itself.</summary>
  public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) {
    if (value is not string text)
      return base.ConvertFrom(context, culture, value);

    string? best = null;
    foreach (string name in this.GetStandardValues(context)) {
      if (name.Equals(text, StringComparison.OrdinalIgnoreCase))
        return name;
      if (name.StartsWith(text, StringComparison.OrdinalIgnoreCase) && (best is null || name.Length <= best.Length))
        best = name;
    }

    return best ?? text;
  }

  /// <summary>The names of the installed families, sorted.</summary>
  public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) {
    if (_names is { } known)
      return known;

    var names = Array.ConvertAll(FontFamily.Families, static f => f.Name);
    Array.Sort(names, StringComparer.CurrentCulture);
    return _names = new(names);
  }

  /// <inheritdoc/>
  public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => false;

  /// <inheritdoc/>
  public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
}
