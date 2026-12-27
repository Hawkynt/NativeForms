using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The platform's print dialog: pick a printer, copies and pages. It edits <see cref="PrinterSettings"/>
/// (those of <see cref="Document"/> when one is set) and writes the choice back after
/// <see cref="DialogResult.OK"/>; Cancel changes nothing.
/// </summary>
/// <remarks>
/// The options follow <c>System.Windows.Forms.PrintDialog</c> with the same defaults: <c>PrintDlgExW</c>
/// on Windows, <c>GtkPrintUnixDialog</c> on Linux, <c>NSPrintPanel</c> on macOS. Showing the dialog prints
/// nothing; call <see cref="PrintDocument.Print"/> after OK.
/// </remarks>
public sealed class PrintDialog : CommonDialog {
  private PrintDialogFlags _flags = PrintDialogFlags.AllowPrintToFile | PrintDialogFlags.ShowNetwork;
  private PrinterSettings? _printerSettings;
  private PrintDocument? _document;

  /// <inheritdoc cref="CommonDialog()"/>
  public PrintDialog() { }

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal PrintDialog(IPlatformBackend backend) : base(backend) { }

  /// <summary>The document whose <see cref="PrintDocument.PrinterSettings"/> the dialog edits.</summary>
  public PrintDocument? Document {
    get => _document;
    set {
      _document = value;
      if (value is not null)
        _printerSettings = value.PrinterSettings;
    }
  }

  /// <summary>The settings the dialog edits: the document's, or settings of its own.</summary>
  [DesignerBrowsable(false)]
  public PrinterSettings PrinterSettings {
    get => _printerSettings ??= new PrinterSettings();
    set => _printerSettings = value;
  }

  /// <summary>Whether the dialog offers the current page as a range. Default <see langword="false"/>.</summary>
  public bool AllowCurrentPage {
    get => this.Get(PrintDialogFlags.AllowCurrentPage);
    set => this.Set(PrintDialogFlags.AllowCurrentPage, value);
  }

  /// <summary>Whether the dialog offers printing to a file. Default <see langword="true"/>.</summary>
  public bool AllowPrintToFile {
    get => this.Get(PrintDialogFlags.AllowPrintToFile);
    set => this.Set(PrintDialogFlags.AllowPrintToFile, value);
  }

  /// <summary>Whether the dialog offers the selection as a range. Default <see langword="false"/>.</summary>
  public bool AllowSelection {
    get => this.Get(PrintDialogFlags.AllowSelection);
    set => this.Set(PrintDialogFlags.AllowSelection, value);
  }

  /// <summary>Whether the dialog offers a page range (<see cref="PrinterSettings.FromPage"/> to <see cref="PrinterSettings.ToPage"/>). Default <see langword="false"/>.</summary>
  public bool AllowSomePages {
    get => this.Get(PrintDialogFlags.AllowSomePages);
    set => this.Set(PrintDialogFlags.AllowSomePages, value);
  }

  /// <summary>Whether "print to file" is ticked; carries the user's choice after OK. Default <see langword="false"/>.</summary>
  public bool PrintToFile { get; set; }

  /// <summary>Whether the dialog shows a Help button, which raises <see cref="CommonDialog.HelpRequest"/>. Default <see langword="false"/>.</summary>
  public bool ShowHelp {
    get => this.Get(PrintDialogFlags.ShowHelp);
    set => this.Set(PrintDialogFlags.ShowHelp, value);
  }

  /// <summary>Whether the dialog offers network printers. Default <see langword="true"/>.</summary>
  public bool ShowNetwork {
    get => this.Get(PrintDialogFlags.ShowNetwork);
    set => this.Set(PrintDialogFlags.ShowNetwork, value);
  }

  /// <summary>Whether Windows shows its newer print dialog instead of the classic one; the other platforms have one dialog. Default <see langword="false"/>.</summary>
  public bool UseEXDialog {
    get => this.Get(PrintDialogFlags.UseEXDialog);
    set => this.Set(PrintDialogFlags.UseEXDialog, value);
  }

  /// <summary>Restores every option to its default and forgets the document and settings.</summary>
  public override void Reset() {
    _flags = PrintDialogFlags.AllowPrintToFile | PrintDialogFlags.ShowNetwork;
    _document = null;
    _printerSettings = null;
    this.PrintToFile = false;
  }

  /// <inheritdoc/>
  protected override bool RunDialog(nint hwndOwner) => this.RunOnBackend();

  /// <inheritdoc/>
  private protected override DialogResult RunDialog(IPlatformBackend backend) {
    if (backend.Printing is not { } system)
      return DialogResult.Cancel;

    var settings = this.PrinterSettings;
    var printer = PrinterChoice.From(settings) with { PrintToFile = this.PrintToFile || settings.PrintToFile };
    var options = new PrintDialogOptions {
      Printer = printer,
      MinimumPage = settings.MinimumPage,
      MaximumPage = settings.MaximumPage,
      Flags = _flags,
      HelpRequested = this.ShowHelp ? this.RaiseHelpRequest : null,
      Owner = this.OwnerWindow,
    };

    if (system.ShowPrintDialog(in options) is not { } chosen)
      return DialogResult.Cancel;

    chosen.ApplyTo(settings);
    this.PrintToFile = chosen.PrintToFile;
    return DialogResult.OK;
  }

  private bool Get(PrintDialogFlags flag) => (_flags & flag) != 0;

  private void Set(PrintDialogFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;
}
