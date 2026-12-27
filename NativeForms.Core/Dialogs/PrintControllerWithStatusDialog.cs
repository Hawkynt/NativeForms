using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A <see cref="PrintController"/> that shows the progress of another, as
/// <c>System.Windows.Forms.PrintControllerWithStatusDialog</c>: a small window names the page being printed and
/// offers Cancel, which cancels the run at the page under way.
/// </summary>
/// <remarks>
/// The window shows while an application runs (<see cref="Application.Current"/>), and the run lets it repaint and
/// take the click between pages. Its texts come from <see cref="Strings"/> (<see cref="Strings.PrintStatusTitle"/>,
/// <see cref="Strings.PrintStatusPage"/>, <see cref="Strings.PrintStatusCanceling"/>).
/// </remarks>
public class PrintControllerWithStatusDialog : PrintController {
  private readonly PrintController _underlying;
  private readonly string _title;
  private int _page;

  /// <summary>Shows the progress of <paramref name="underlyingController"/> under the title <see cref="Strings.PrintStatusTitle"/>.</summary>
  public PrintControllerWithStatusDialog(PrintController underlyingController) : this(underlyingController, Strings.PrintStatusTitle) { }

  /// <summary>Shows the progress of <paramref name="underlyingController"/> under the title <paramref name="dialogTitle"/>.</summary>
  public PrintControllerWithStatusDialog(PrintController underlyingController, string dialogTitle) {
    ArgumentNullException.ThrowIfNull(underlyingController);
    _underlying = underlyingController;
    _title = dialogTitle ?? Strings.PrintStatusTitle;
  }

  /// <summary>Whether the controller it shows is a preview.</summary>
  public override bool IsPreview => _underlying.IsPreview;

  /// <summary>The status window while it shows; <see langword="null"/> otherwise.</summary>
  internal StatusDialog? Dialog { get; private set; }

  /// <inheritdoc/>
  /// <remarks>Starts the controller it shows, then opens the status window.</remarks>
  public override void OnStartPrint(PrintDocument document, PrintEventArgs e) {
    ArgumentNullException.ThrowIfNull(document);
    ArgumentNullException.ThrowIfNull(e);
    _underlying.OnStartPrint(document, e);
    _page = 0;
    if (e.Cancel || Application.Current is null)
      return;

    var dialog = new StatusDialog(_title, document.DocumentName);
    this.Dialog = dialog;
    dialog.Show();
    Application.DoEvents();
  }

  /// <inheritdoc/>
  /// <remarks>Names the page in the status window; a press of Cancel cancels the run.</remarks>
  public override IGraphics? OnStartPage(PrintDocument document, PrintPageEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    this.Dialog?.ShowPage(++_page);
    Application.DoEvents();
    var surface = _underlying.OnStartPage(document, e);
    if (this.Dialog is { Cancelled: true })
      e.Cancel = true;

    return surface;
  }

  /// <inheritdoc/>
  public override void OnEndPage(PrintDocument document, PrintPageEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    _underlying.OnEndPage(document, e);
    Application.DoEvents();
    if (this.Dialog is { Cancelled: true })
      e.Cancel = true;
  }

  /// <inheritdoc/>
  /// <remarks>Ends the controller it shows, then closes the status window.</remarks>
  public override void OnEndPrint(PrintDocument document, PrintEventArgs e) {
    try {
      _underlying.OnEndPrint(document, e);
    } finally {
      var dialog = this.Dialog;
      this.Dialog = null;
      dialog?.Close();
      dialog?.Dispose();
    }
  }

  internal override PrintAction Action(PrintDocument document) => _underlying.Action(document);

  internal override void Prepare(PrintDocument document, IPlatformBackend? backend) => _underlying.Prepare(document, backend);

  internal override void Printed(PageRecording page) => _underlying.Printed(page);

  /// <summary>The status window: the page under way and Cancel.</summary>
  internal sealed class StatusDialog : Form {
    private readonly Label _status;
    private readonly Button _cancel;
    private readonly string _document;

    internal StatusDialog(string title, string document) {
      _document = document;
      this.Text = title;
      this.FormBorderStyle = FormBorderStyle.FixedDialog;
      this.ControlBox = false;
      this.ShowInTaskbar = false;
      this.StartPosition = FormStartPosition.CenterScreen;
      this.ClientSize = new Size(320, 96);
      _status = new Label { Location = new Point(12, 16), Size = new Size(296, 32), Text = this.PageText(0) };
      _cancel = new Button { Text = Strings.PrintStatusCancel, Location = new Point(122, 56), Size = new Size(76, 28) };
      _cancel.Click += (_, _) => this.Cancel();
      this.Controls.Add(_status);
      this.Controls.Add(_cancel);
      this.CancelButton = _cancel;
    }

    /// <summary>Whether the user pressed Cancel.</summary>
    internal bool Cancelled { get; private set; }

    /// <summary>What the window says.</summary>
    internal string Status => _status.Text;

    /// <summary>Names the page under way.</summary>
    internal void ShowPage(int page) {
      if (!this.Cancelled)
        _status.Text = this.PageText(page);
    }

    /// <summary>What a press of Cancel does: the run stops at the page under way.</summary>
    internal void Cancel() {
      this.Cancelled = true;
      _cancel.Enabled = false;
      _status.Text = Strings.PrintStatusCanceling;
    }

    private string PageText(int page) => string.Format(CultureInfo.CurrentCulture, Strings.PrintStatusPage, page, _document);
  }
}
