using System.ComponentModel;
using System.Globalization;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// How finely a printer prints, as in <c>System.Drawing.Printing.PrinterResolution</c>: one of its quality levels
/// (<see cref="Kind"/> <see cref="PrinterResolutionKind.High"/> to <see cref="PrinterResolutionKind.Draft"/>), or
/// <see cref="X"/> by <see cref="Y"/> dots per inch (<see cref="PrinterResolutionKind.Custom"/>).
/// </summary>
public sealed class PrinterResolution {
  private PrinterResolutionKind _kind = PrinterResolutionKind.Custom;

  /// <summary>A custom resolution of 0 by 0 dots per inch.</summary>
  public PrinterResolution() { }

  /// <summary>A resolution of the given kind and dots per inch.</summary>
  internal PrinterResolution(PrinterResolutionKind kind, int x, int y) {
    _kind = kind;
    this.X = x;
    this.Y = y;
  }

  /// <summary>The quality level, or <see cref="PrinterResolutionKind.Custom"/> for <see cref="X"/> by <see cref="Y"/> dots per inch.</summary>
  /// <exception cref="InvalidEnumArgumentException">The value is not a <see cref="PrinterResolutionKind"/>.</exception>
  public PrinterResolutionKind Kind {
    get => _kind;
    set {
      if (value is < PrinterResolutionKind.High or > PrinterResolutionKind.Custom)
        throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(PrinterResolutionKind));

      _kind = value;
    }
  }

  /// <summary>The horizontal resolution in dots per inch.</summary>
  public int X { get; set; }

  /// <summary>The vertical resolution in dots per inch.</summary>
  public int Y { get; set; }

  /// <summary>A copy that changes independently.</summary>
  internal PrinterResolution Clone() => new(_kind, this.X, this.Y);

  /// <inheritdoc/>
  public override string ToString() => _kind != PrinterResolutionKind.Custom
    ? Culture.Format(CultureInfo.InvariantCulture, $"[PrinterResolution {_kind}]")
    : Culture.Format(CultureInfo.InvariantCulture, $"[PrinterResolution X={this.X} Y={this.Y}]");
}
