using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  private sealed record InvoiceLine(string Item, int Quantity, decimal Price);

  private static readonly Color _InvoiceAccent = Color.FromArgb(0xFF, 0x2B, 0x57, 0xC0);
  private static readonly Color _InvoiceRule = Color.FromArgb(0xFF, 0xC8, 0xC8, 0xC8);

  /// <summary>An order long enough for two pages, so the preview shows the page break.</summary>
  private static InvoiceLine[] BuildInvoice() {
    string[] items = ["Spinning wheel", "Gear rack", "Bearing kit", "Drive belt", "Cooling fan", "Control board", "Sensor cable", "Mounting plate"];
    var lines = new InvoiceLine[44];
    for (var i = 0; i < lines.Length; ++i)
      lines[i] = new($"{items[i % items.Length]} #{i + 1:00}", 1 + i * 7 % 5, 4.5m + i * 13 % 40);
    return lines;
  }

  /// <summary>
  /// The Print page (#353): a <see cref="PrintPreviewControl"/> showing a two-page invoice that a
  /// <see cref="PrintDocument"/> draws in hundredths of an inch, side by side. Page setup, the print
  /// dialog and the preview window each run the same document; the status line says what they did.
  /// </summary>
  private TabPage BuildPrintPage() {
    var page = new TabPage("Print") { ImageIndex = _IconGreen };
    var lines = BuildInvoice();
    var document = new PrintDocument { DocumentName = "Invoice 2026-0815" };
    var next = 0;
    var number = 0;
    var family = this.Font.Family;
    document.BeginPrint += (_, _) => (next, number) = (0, 0);
    document.PrintPage += (_, e) => next = DrawInvoicePage(e, lines, next, ++number, family);

    var setup = new Button { Text = "Page setup…", Bounds = new(16, 12, 120, 28) };
    var print = new Button { Text = "Print…", Bounds = new(144, 12, 100, 28) };
    var window = new Button { Text = "Preview window…", Bounds = new(252, 12, 150, 28) };
    var state = new Label { Text = "Two pages, side by side.", Bounds = new(414, 18, 400, 18) };
    var preview = new PrintPreviewControl {
      Bounds = new(16, 52, 948, 480), Columns = 2, Document = document,
      Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
    };

    setup.Click += (_, _) => {
      using var dialog = new PageSetupDialog { Document = document };
      if (dialog.ShowDialog() == DialogResult.OK) {
        preview.InvalidatePreview();
        state.Text = document.DefaultPageSettings.Landscape ? "Landscape pages." : "Portrait pages.";
      }
    };
    print.Click += (_, _) => {
      using var dialog = new PrintDialog { Document = document, AllowSomePages = true };
      if (dialog.ShowDialog() != DialogResult.OK) {
        state.Text = "Printing cancelled.";
        return;
      }
      try {
        document.Print();
        state.Text = $"Sent to {document.PrinterSettings.PrinterName}.";
      } catch (InvalidPrinterException e) {
        state.Text = e.Message;
      }
    };
    window.Click += (_, _) => {
      var dialog = new PrintPreviewDialog { Document = document };
      dialog.ShowDialog(this);
    };

    page.Controls.AddRange(setup, print, window, state, preview);
    this.Publish("print.preview", preview);
    return page;
  }

  /// <summary>Draws invoice page <paramref name="number"/> from line <paramref name="first"/> on and returns the next line to print.</summary>
  private static int DrawInvoicePage(PrintPageEventArgs e, InvoiceLine[] lines, int first, int number, string family) {
    var g = e.Graphics;
    var area = e.MarginBounds;
    var title = new Font(family, 18, FontStyle.Bold);
    var body = new Font(family, 10);
    var bold = new Font(family, 10, FontStyle.Bold);
    var culture = CultureInfo.InvariantCulture;
    var y = area.Top;

    if (first == 0) {
      g.DrawText("Invoice 2026-0815", title, _InvoiceAccent, new(area.Left, y, area.Width, 40));
      g.DrawText("Native Parts Ltd. · 12 Widget Lane · Springfield", body, Color.Gray, new(area.Left, y + 42, area.Width, 20));
      y += 80;
    }

    var price = area.Right - 120;
    var quantity = price - 100;
    g.FillRectangle(_InvoiceAccent, new(area.Left, y, area.Width, 24));
    g.DrawText("Item", bold, Color.White, new(area.Left + 8, y + 3, quantity - area.Left, 20));
    g.DrawText("Qty", bold, Color.White, new(quantity, y + 3, 90, 20), ContentAlignment.TopRight);
    g.DrawText("Price", bold, Color.White, new(price, y + 3, 112, 20), ContentAlignment.TopRight);
    y += 30;

    const int row = 24;
    var index = first;
    for (; index < lines.Length && y + row * 3 < area.Bottom; ++index, y += row) {
      var line = lines[index];
      g.DrawText(line.Item, body, Color.Black, new(area.Left + 8, y, quantity - area.Left, row));
      g.DrawText(line.Quantity.ToString(culture), body, Color.Black, new(quantity, y, 90, row), ContentAlignment.TopRight);
      g.DrawText((line.Quantity * line.Price).ToString("0.00", culture), body, Color.Black, new(price, y, 112, row), ContentAlignment.TopRight);
      g.DrawLine(_InvoiceRule, area.Left, y + row - 2, area.Right, y + row - 2);
    }

    e.HasMorePages = index < lines.Length;
    if (!e.HasMorePages) {
      var total = 0m;
      foreach (var line in lines)
        total += line.Quantity * line.Price;
      g.DrawText("Total " + total.ToString("0.00", culture), bold, Color.Black, new(price - 200, y + 8, 312, row), ContentAlignment.TopRight);
    }
    g.DrawText($"Page {number}", body, Color.Gray, new(area.Left, area.Bottom - 20, area.Width, 20), ContentAlignment.TopCenter);
    return index;
  }
}
