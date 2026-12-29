using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>Prints a <see cref="Chart"/>: alone on a page through <see cref="PrintDocument"/>, or anywhere on a page of the application's own.</summary>
public sealed class ChartPrinting {
  private readonly Chart _chart;
  private PrintDocument? _document;

  internal ChartPrinting(Chart chart) => _chart = chart;

  /// <summary>
  /// The document the methods here print. The one it starts with shows the chart as large as the margins allow, in
  /// its proportions and centred; a document set instead prints what its own handlers draw.
  /// </summary>
  public PrintDocument PrintDocument {
    get {
      if (_document is null) {
        _document = new();
        _document.PrintPage += this.OnPrintPage;
      }

      return _document;
    }
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (_document is not null)
        _document.PrintPage -= this.OnPrintPage;
      _document = value;
    }
  }

  /// <summary>
  /// Draws the chart at a place of a page or any other surface. It is laid out for the size of
  /// <paramref name="position"/>, so its texts keep the size of their fonts.
  /// </summary>
  /// <param name="graphics">Where to draw, such as the graphics of a <see cref="Printing.PrintDocument.PrintPage"/> handler.</param>
  /// <param name="position">Where the chart goes, in units of <paramref name="graphics"/>.</param>
  public void PrintPaint(IGraphics graphics, Rectangle position) {
    ArgumentNullException.ThrowIfNull(graphics);
    _chart.DrawInto(graphics, position);
  }

  /// <summary>Lets the user choose paper, orientation and margins.</summary>
  public void PageSetup() => new PageSetupDialog { Document = this.PrintDocument }.ShowDialog(_chart.FindForm());

  /// <summary>Shows the pages in a window before they are printed.</summary>
  public void PrintPreview() {
    using var dialog = new PrintPreviewDialog { Document = this.PrintDocument };
    dialog.ShowDialog(_chart.FindForm());
  }

  /// <summary>Prints the document.</summary>
  /// <param name="showPrintDialog">Whether the user chooses the printer first and may cancel.</param>
  public void Print(bool showPrintDialog) {
    if (showPrintDialog && new PrintDialog { UseEXDialog = true, Document = this.PrintDocument }.ShowDialog(_chart.FindForm()) is not (DialogResult.OK or DialogResult.Yes))
      return;

    this.PrintDocument.Print();
  }

  private void OnPrintPage(object? sender, PrintPageEventArgs e) {
    if (_chart.Width <= 0 || _chart.Height <= 0)
      return;

    var margins = e.MarginBounds;
    var scale = Math.Min(margins.Width / (double)_chart.Width, margins.Height / (double)_chart.Height);
    int width = (int)(_chart.Width * scale), height = (int)(_chart.Height * scale);
    this.PrintPaint(e.Graphics, new(margins.X + (margins.Width - width) / 2, margins.Y + (margins.Height - height) / 2, width, height));
  }
}
