using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The platform's page setup dialog: paper, orientation and margins. It edits <see cref="PageSettings"/>
/// (the <see cref="PrintDocument.DefaultPageSettings"/> of <see cref="Document"/> when one is set) and
/// writes the choice back after <see cref="DialogResult.OK"/>; Cancel changes nothing.
/// </summary>
/// <remarks>
/// The options follow <c>System.Windows.Forms.PageSetupDialog</c> with the same defaults:
/// <c>PageSetupDlgW</c> on Windows, GTK's page setup dialog on Linux, <c>NSPageLayout</c> on macOS — the
/// last two have no margin fields, so margins stay as they are there.
/// </remarks>
public sealed class PageSetupDialog : CommonDialog {
  private const PageSetupDialogFlags _Defaults = PageSetupDialogFlags.AllowMargins | PageSetupDialogFlags.AllowOrientation
      | PageSetupDialogFlags.AllowPaper | PageSetupDialogFlags.AllowPrinter | PageSetupDialogFlags.ShowNetwork;

  private PageSetupDialogFlags _flags = _Defaults;
  private PageSettings? _pageSettings;
  private PrinterSettings? _printerSettings;
  private PrintDocument? _document;
  private Margins? _minMargins;

  /// <inheritdoc cref="CommonDialog()"/>
  public PageSetupDialog() { }

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal PageSetupDialog(IPlatformBackend backend) : base(backend) { }

  /// <summary>The document whose <see cref="PrintDocument.DefaultPageSettings"/> the dialog edits.</summary>
  public PrintDocument? Document {
    get => _document;
    set {
      _document = value;
      if (value is not null) {
        _pageSettings = value.DefaultPageSettings;
        _printerSettings = value.PrinterSettings;
      }
    }
  }

  /// <summary>The page layout the dialog edits.</summary>
  [DesignerBrowsable(false)]
  public PageSettings? PageSettings {
    get => _pageSettings;
    set {
      _pageSettings = value;
      _document = null;
    }
  }

  /// <summary>The printer the page is set up for; the one <see cref="AllowPrinter"/> lets the user change.</summary>
  [DesignerBrowsable(false)]
  public PrinterSettings? PrinterSettings {
    get => _printerSettings;
    set {
      _printerSettings = value;
      _document = null;
    }
  }

  /// <summary>The smallest margins the user may set, in hundredths of an inch; none by default.</summary>
  public Margins? MinMargins {
    get => _minMargins;
    set => _minMargins = value;
  }

  /// <summary>Whether the user may change the margins. Default <see langword="true"/>.</summary>
  public bool AllowMargins {
    get => this.Get(PageSetupDialogFlags.AllowMargins);
    set => this.Set(PageSetupDialogFlags.AllowMargins, value);
  }

  /// <summary>Whether the user may change the orientation. Default <see langword="true"/>.</summary>
  public bool AllowOrientation {
    get => this.Get(PageSetupDialogFlags.AllowOrientation);
    set => this.Set(PageSetupDialogFlags.AllowOrientation, value);
  }

  /// <summary>Whether the user may change the paper. Default <see langword="true"/>.</summary>
  public bool AllowPaper {
    get => this.Get(PageSetupDialogFlags.AllowPaper);
    set => this.Set(PageSetupDialogFlags.AllowPaper, value);
  }

  /// <summary>Whether the user may pick another printer. Default <see langword="true"/>.</summary>
  public bool AllowPrinter {
    get => this.Get(PageSetupDialogFlags.AllowPrinter);
    set => this.Set(PageSetupDialogFlags.AllowPrinter, value);
  }

  /// <summary>Whether the dialog shows millimetres where the region measures in them. Default <see langword="false"/>.</summary>
  public bool EnableMetric {
    get => this.Get(PageSetupDialogFlags.EnableMetric);
    set => this.Set(PageSetupDialogFlags.EnableMetric, value);
  }

  /// <summary>Whether the dialog shows a Help button, which raises <see cref="CommonDialog.HelpRequest"/>. Default <see langword="false"/>.</summary>
  public bool ShowHelp {
    get => this.Get(PageSetupDialogFlags.ShowHelp);
    set => this.Set(PageSetupDialogFlags.ShowHelp, value);
  }

  /// <summary>Whether the printer list offers network printers. Default <see langword="true"/>.</summary>
  public bool ShowNetwork {
    get => this.Get(PageSetupDialogFlags.ShowNetwork);
    set => this.Set(PageSetupDialogFlags.ShowNetwork, value);
  }

  /// <summary>Restores every option to its default and forgets the document and settings.</summary>
  public override void Reset() {
    _flags = _Defaults;
    _document = null;
    _pageSettings = null;
    _printerSettings = null;
    _minMargins = null;
  }

  /// <inheritdoc/>
  protected override bool RunDialog(nint hwndOwner) => this.RunOnBackend();

  /// <inheritdoc/>
  /// <exception cref="ArgumentException">Neither <see cref="Document"/> nor <see cref="PageSettings"/> is set.</exception>
  private protected override DialogResult RunDialog(IPlatformBackend backend) {
    var page = _pageSettings ?? throw new ArgumentException("PageSetupDialog needs a Document or PageSettings to edit.");
    if (backend.Printing is not { } system)
      return DialogResult.Cancel;

    if (_printerSettings is { } printer)
      page.PrinterSettings = printer;

    var min = _minMargins;
    var options = new PageSetupDialogOptions {
      Page = PageSetupChoice.From(page),
      MinMarginLeft = min?.Left ?? 0,
      MinMarginRight = min?.Right ?? 0,
      MinMarginTop = min?.Top ?? 0,
      MinMarginBottom = min?.Bottom ?? 0,
      Flags = _flags,
      HelpRequested = this.ShowHelp ? this.RaiseHelpRequest : null,
      Owner = this.OwnerWindow,
    };

    if (system.ShowPageSetupDialog(in options) is not { } chosen)
      return DialogResult.Cancel;

    var choice = chosen;
    if (min is not null)
      choice = choice with {
        MarginLeft = Math.Max(choice.MarginLeft, min.Left),
        MarginRight = Math.Max(choice.MarginRight, min.Right),
        MarginTop = Math.Max(choice.MarginTop, min.Top),
        MarginBottom = Math.Max(choice.MarginBottom, min.Bottom),
      };

    if (!this.AllowPrinter)
      choice = choice with { PrinterName = "" };

    choice.ApplyTo(page);
    return DialogResult.OK;
  }

  private bool Get(PageSetupDialogFlags flag) => (_flags & flag) != 0;

  private void Set(PageSetupDialogFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;
}
