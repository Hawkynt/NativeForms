using System.Globalization;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// A sheet of paper: its name and its portrait width and height in hundredths of an inch, as in
/// <c>System.Drawing.Printing.PaperSize</c>. <see cref="Kind"/> names a standard size; a size made from a
/// name and dimensions is <see cref="PaperKind.Custom"/> unless they are a standard one's.
/// </summary>
public sealed class PaperSize {
  private static readonly (PaperKind Kind, string Name, int Width, int Height)[] _standard = [
    (PaperKind.Letter, "Letter", 850, 1100),
    (PaperKind.Legal, "Legal", 850, 1400),
    (PaperKind.Executive, "Executive", 725, 1050),
    (PaperKind.Statement, "Statement", 550, 850),
    (PaperKind.Tabloid, "Tabloid", 1100, 1700),
    (PaperKind.Ledger, "Ledger", 1700, 1100),
    (PaperKind.Folio, "Folio", 850, 1300),
    (PaperKind.A3, "A3", 1169, 1654),
    (PaperKind.A4, "A4", 827, 1169),
    (PaperKind.A5, "A5", 583, 827),
    (PaperKind.A6, "A6", 413, 583),
    (PaperKind.B4, "B4 (JIS)", 1012, 1433),
    (PaperKind.B5, "B5 (JIS)", 717, 1012),
    (PaperKind.Number10Envelope, "Envelope #10", 413, 950),
    (PaperKind.DLEnvelope, "Envelope DL", 433, 866),
    (PaperKind.C5Envelope, "Envelope C5", 638, 902),
  ];

  private string _name;
  private int _width, _height;

  /// <summary>A custom size named "Custom", as large as a sheet of Letter.</summary>
  public PaperSize() : this("Custom", 850, 1100) { }

  /// <summary>A size of the given name and portrait dimensions in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A dimension is zero or negative.</exception>
  public PaperSize(string name, int width, int height) {
    ArgumentNullException.ThrowIfNull(name);
    _name = name;
    this.Width = width;
    this.Height = height;
    this.RawKind = (int)Match(width, height);
  }

  /// <summary>The name the printer or the user knows the size by.</summary>
  public string PaperName {
    get => _name;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _name = value;
    }
  }

  /// <summary>The portrait width, in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
  public int Width {
    get => _width;
    set {
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
      _width = value;
    }
  }

  /// <summary>The portrait height, in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
  public int Height {
    get => _height;
    set {
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
      _height = value;
    }
  }

  /// <summary>The standard size this is, or <see cref="PaperKind.Custom"/>.</summary>
  public PaperKind Kind => System.Enum.IsDefined((PaperKind)this.RawKind) ? (PaperKind)this.RawKind : PaperKind.Custom;

  /// <summary>The size's number as a Windows printer driver knows it (<c>DMPAPER_</c>); sizes a driver adds have numbers <see cref="PaperKind"/> does not name.</summary>
  public int RawKind { get; set; }

  /// <summary>The standard size of a kind; <see cref="PaperKind.Custom"/> is Letter-sized.</summary>
  /// <remarks>Of the 117 kinds the 16 common ones have their dimensions here; any other is Letter-sized (<see cref="Known"/> tells which).</remarks>
  public static PaperSize FromKind(PaperKind kind) => Known(kind) ?? new();

  /// <summary>The standard size of a kind whose dimensions the toolkit knows, or <see langword="null"/>.</summary>
  internal static PaperSize? Known(PaperKind kind) {
    foreach (var (k, name, width, height) in _standard)
      if (k == kind)
        return new(name, width, height) { RawKind = (int)k };

    return null;
  }

  /// <summary>Every standard size <see cref="FromKind"/> knows, in a new array.</summary>
  internal static PaperSize[] Standard() {
    var sizes = new PaperSize[_standard.Length];
    for (var i = 0; i < sizes.Length; ++i)
      sizes[i] = FromKind(_standard[i].Kind);

    return sizes;
  }

  /// <summary>The paper of the current region: Letter where it measures in inches (the US and its neighbours), A4 elsewhere.</summary>
  public static PaperSize RegionDefault()
      => FromKind(RegionInfo.CurrentRegion.IsMetric ? PaperKind.A4 : PaperKind.Letter);

  /// <summary>A copy that changes independently.</summary>
  public PaperSize Clone() => new(_name, _width, _height) { RawKind = this.RawKind };

  /// <inheritdoc/>
  public override string ToString()
      => Culture.Format(CultureInfo.InvariantCulture, $"[PaperSize {_name} Kind={this.Kind} Height={_height} Width={_width}]");

  /// <summary>The standard size of these dimensions (within a hundredth of an inch), or <see cref="PaperKind.Custom"/>.</summary>
  internal static PaperKind Match(int width, int height) {
    foreach (var (kind, _, w, h) in _standard)
      if (Math.Abs(w - width) <= 1 && Math.Abs(h - height) <= 1)
        return kind;

    return PaperKind.Custom;
  }
}
