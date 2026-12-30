namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// Which printer a document goes to and how — copies, collation, page range, both sides — as in
/// <c>System.Drawing.Printing.PrinterSettings</c>. A <see cref="PrintDialog"/> fills it in; a
/// <see cref="PrintDocument"/> prints with it.
/// </summary>
public sealed partial class PrinterSettings {
  private string? _name;
  private short _copies = 1;
  private int _fromPage, _toPage, _minimumPage, _maximumPage = 9999;
  private PageSettings? _defaultPageSettings;

  /// <summary>The printers the platform knows, by name; empty where it has no printing system.</summary>
  public static StringCollection InstalledPrinters => new([.. Application.Current?.Printing?.InstalledPrinters ?? []]);

  /// <summary>The printer, by name; the platform's default printer until set (empty when there is none).</summary>
  public string PrinterName {
    get => _name ?? Application.Current?.Printing?.DefaultPrinterName ?? "";
    set => _name = string.IsNullOrEmpty(value) ? null : value;
  }

  /// <summary>The printer named by the application, or <see langword="null"/> for the default one.</summary>
  internal string? ChosenName => _name;

  /// <summary>Whether <see cref="PrinterName"/> is the platform's default printer.</summary>
  public bool IsDefaultPrinter => _name is null || _name == Application.Current?.Printing?.DefaultPrinterName;

  /// <summary>Whether <see cref="PrinterName"/> names an installed printer.</summary>
  public bool IsValid {
    get {
      var name = this.PrinterName;
      foreach (var printer in Application.Current?.Printing?.InstalledPrinters ?? [])
        if (printer == name)
          return true;

      return false;
    }
  }

  /// <summary>How many copies to print. Default 1.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
  public short Copies {
    get => _copies;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, (short)1);
      _copies = value;
    }
  }

  /// <summary>Whether several copies are printed one whole document after another. Default <see langword="false"/>.</summary>
  public bool Collate { get; set; }

  /// <summary>Whether to print on both sides, and how. Default <see cref="Duplex.Default"/>.</summary>
  public Duplex Duplex { get; set; } = Duplex.Default;

  /// <summary>Which pages to print. Default <see cref="PrintRange.AllPages"/>.</summary>
  public PrintRange PrintRange { get; set; }

  /// <summary>The first page to print under <see cref="PrintRange.SomePages"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int FromPage {
    get => _fromPage;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _fromPage = value;
    }
  }

  /// <summary>The last page to print under <see cref="PrintRange.SomePages"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int ToPage {
    get => _toPage;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _toPage = value;
    }
  }

  /// <summary>The lowest page number the print dialog accepts. Default 0.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int MinimumPage {
    get => _minimumPage;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _minimumPage = value;
    }
  }

  /// <summary>The highest page number the print dialog accepts. Default 9999.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int MaximumPage {
    get => _maximumPage;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _maximumPage = value;
    }
  }

  /// <summary>Whether the printer driver writes the output to <see cref="PrintFileName"/> instead of the printer.</summary>
  public bool PrintToFile { get; set; }

  /// <summary>The file <see cref="PrintToFile"/> writes to; the platform asks for one while it is empty.</summary>
  public string PrintFileName { get; set; } = "";

  /// <summary>The page layout this printer starts every page with.</summary>
  public PageSettings DefaultPageSettings => _defaultPageSettings ??= new PageSettings(this);

  /// <summary>A copy that changes independently, with a copy of <see cref="DefaultPageSettings"/>.</summary>
  public PrinterSettings Clone() {
    var copy = (PrinterSettings)this.MemberwiseClone();
    if (_defaultPageSettings is { } page) {
      var pageCopy = page.Clone();
      pageCopy.PrinterSettings = copy;
      copy._defaultPageSettings = pageCopy;
    }

    return copy;
  }
}
