using System.Globalization;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// A tray or feed a printer takes its paper from, as in <c>System.Drawing.Printing.PaperSource</c>:
/// <see cref="PrinterSettings.PaperSources"/> lists a printer's, and <see cref="PageSettings.PaperSource"/> picks one.
/// </summary>
public sealed class PaperSource {
  // DMBIN_USER: a driver's own bins are numbered from 256 up.
  private const int FirstDriverBin = 256;

  private string _name = string.Empty;

  /// <summary>A source of no name, of the kind <see cref="PaperSourceKind.Custom"/>.</summary>
  public PaperSource() => this.RawKind = (int)PaperSourceKind.Custom;

  /// <summary>A source of the given kind and name.</summary>
  internal PaperSource(int rawKind, string name) {
    this.RawKind = rawKind;
    _name = name;
  }

  /// <summary>The kind of source; a bin the driver numbers itself (<see cref="RawKind"/> 256 and above) is <see cref="PaperSourceKind.Custom"/>.</summary>
  public PaperSourceKind Kind => this.RawKind >= FirstDriverBin ? PaperSourceKind.Custom : (PaperSourceKind)this.RawKind;

  /// <summary>The source's number as a Windows printer driver knows it (<c>DMBIN_</c>).</summary>
  public int RawKind { get; set; }

  /// <summary>The name the printer gives the source.</summary>
  public string SourceName {
    get => _name;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _name = value;
    }
  }

  /// <summary>A copy that changes independently.</summary>
  internal PaperSource Clone() => new(this.RawKind, _name);

  /// <inheritdoc/>
  public override string ToString() => Culture.Format(CultureInfo.InvariantCulture, $"[PaperSource {_name} Kind={this.Kind}]");
}
