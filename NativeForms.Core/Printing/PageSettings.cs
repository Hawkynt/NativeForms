using System.Drawing;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// How one page is laid out on the paper — paper size, orientation and margins — as in
/// <c>System.Drawing.Printing.PageSettings</c>. Every length is in hundredths of an inch; the page's
/// origin is the paper's top-left corner.
/// </summary>
public sealed class PageSettings {
  private PrinterSettings? _printer;
  private PaperSize? _paper;
  private Margins _margins = new();
  private PaperSource? _source;
  private PrinterResolution? _resolution;

  /// <summary>Settings for the default printer.</summary>
  public PageSettings() { }

  /// <summary>Settings for the given printer.</summary>
  public PageSettings(PrinterSettings printerSettings) {
    ArgumentNullException.ThrowIfNull(printerSettings);
    _printer = printerSettings;
  }

  /// <summary>The printer the page is printed on.</summary>
  public PrinterSettings PrinterSettings {
    get => _printer ??= new PrinterSettings();
    set {
      ArgumentNullException.ThrowIfNull(value);
      _printer = value;
    }
  }

  /// <summary>Whether the page is printed across the paper (landscape). Default <see langword="false"/>.</summary>
  public bool Landscape { get; set; }

  /// <summary>Whether the page is printed in colour, where the printer can. Default <see langword="true"/>.</summary>
  public bool Color { get; set; } = true;

  /// <summary>The paper; the printing system's default, or the region's (Letter or A4), until set.</summary>
  public PaperSize PaperSize {
    get => _paper ??= Application.Current?.Printing?.DefaultPaperSize?.Clone() ?? PaperSize.RegionDefault();
    set {
      ArgumentNullException.ThrowIfNull(value);
      _paper = value;
    }
  }

  /// <summary>
  /// The tray the paper comes from; until set, the printer's own choice (<see cref="Backends.PrinterCapabilities.DefaultPaperSource"/>,
  /// else the first of <see cref="PrinterSettings.PaperSources"/>), read afresh each time.
  /// </summary>
  public PaperSource PaperSource {
    get => _source ?? this.PrinterSettings.Capabilities?.DefaultPaperSource?.Clone() ?? this.PrinterSettings.PaperSources[0];
    set {
      ArgumentNullException.ThrowIfNull(value);
      _source = value;
    }
  }

  /// <summary>
  /// The resolution the page prints at; until set, the printer's own (<see cref="Backends.PrinterCapabilities.DefaultResolution"/>,
  /// else <see cref="PrinterResolutionKind.High"/>), read afresh each time. The page's lengths stay hundredths of an inch.
  /// </summary>
  public PrinterResolution PrinterResolution {
    get => _resolution ?? this.PrinterSettings.Capabilities?.DefaultResolution?.Clone() ?? new(PrinterResolutionKind.High, -4, -1);
    set {
      ArgumentNullException.ThrowIfNull(value);
      _resolution = value;
    }
  }

  /// <summary>The tray the application chose, or <see langword="null"/> for the printer's.</summary>
  internal PaperSource? ChosenPaperSource => _source;

  /// <summary>The resolution the application chose, or <see langword="null"/> for the printer's.</summary>
  internal PrinterResolution? ChosenResolution => _resolution;

  /// <summary>The margins around the area <see cref="PrintPageEventArgs.MarginBounds"/> describes. One inch on every side by default.</summary>
  public Margins Margins {
    get => _margins;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _margins = value;
    }
  }

  /// <summary>The horizontal width of the edge the printer cannot print on, in hundredths of an inch; 0 where the printing system does not tell.</summary>
  public float HardMarginX { get; internal set; }

  /// <summary>The vertical height of the edge the printer cannot print on, in hundredths of an inch; 0 where the printing system does not tell.</summary>
  public float HardMarginY { get; internal set; }

  /// <summary>The page, oriented: the paper's width and height, swapped when <see cref="Landscape"/>.</summary>
  public Rectangle Bounds {
    get {
      var paper = this.PaperSize;
      return this.Landscape ? new Rectangle(0, 0, paper.Height, paper.Width) : new Rectangle(0, 0, paper.Width, paper.Height);
    }
  }

  /// <summary>The part of the page the printer can print on: <see cref="Bounds"/> less the hard margins.</summary>
  public RectangleF PrintableArea {
    get {
      var bounds = this.Bounds;
      return new RectangleF(this.HardMarginX, this.HardMarginY, Math.Max(0, bounds.Width - (2 * this.HardMarginX)), Math.Max(0, bounds.Height - (2 * this.HardMarginY)));
    }
  }

  /// <summary>The page less its margins — where a page's content goes.</summary>
  internal Rectangle MarginBounds {
    get {
      var bounds = this.Bounds;
      var m = _margins;
      return new Rectangle(m.Left, m.Top, Math.Max(0, bounds.Width - m.Left - m.Right), Math.Max(0, bounds.Height - m.Top - m.Bottom));
    }
  }

  /// <summary>A copy whose paper and margins change independently; it shares the printer.</summary>
  public PageSettings Clone() => new() {
    _printer = _printer,
    _paper = _paper?.Clone(),
    _margins = _margins.Clone(),
    _source = _source?.Clone(),
    _resolution = _resolution?.Clone(),
    Landscape = this.Landscape,
    Color = this.Color,
    HardMarginX = this.HardMarginX,
    HardMarginY = this.HardMarginY,
  };
}
