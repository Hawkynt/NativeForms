using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>The members of <c>System.Drawing.Printing.PrinterSettings</c> that take GDI+ types the toolkit does not have (#767).</summary>
public static class PrintingCompat {
  extension(PrinterSettings settings) {
    /// <summary>
    /// Whether the printer takes images of the format as they are, without the application drawing them: never, as
    /// every backend prints the pages a <see cref="PrintDocument"/> draws, so draw the image in a <c>PrintPage</c> handler.
    /// </summary>
    public bool IsDirectPrintingSupported(ImageFormat imageFormat) {
      ArgumentNullException.ThrowIfNull(settings);
      ArgumentNullException.ThrowIfNull(imageFormat);
      return false;
    }

    /// <summary>
    /// Whether the printer takes the image as it is, without the application drawing it: never, as every backend
    /// prints the pages a <see cref="PrintDocument"/> draws, so draw the image in a <c>PrintPage</c> handler.
    /// </summary>
    public bool IsDirectPrintingSupported(IImage image) {
      ArgumentNullException.ThrowIfNull(settings);
      ArgumentNullException.ThrowIfNull(image);
      return false;
    }
  }
}
