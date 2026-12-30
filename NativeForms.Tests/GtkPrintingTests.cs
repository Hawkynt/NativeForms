using System.Drawing;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #353 on real GTK: a job exports its pages through <c>GtkPrintOperation</c> as a PDF, which needs no
/// printer — the same operation, Cairo context and <see cref="GtkGraphics"/> a printer gets.
/// </summary>
[TestFixture]
internal sealed class GtkPrintingTests {
  [Test]
  public void Given_TwoPagesOneOfThemLandscape_When_PrintedToFile_Then_ThePdfHasBothPagesInTheirSizes() {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: GTK cannot start.");

    var backend = new GtkBackend();
    var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"gtk-print-{Guid.NewGuid():N}.pdf");
    var document = new PrintDocument(backend) { DocumentName = "Two pages" };
    document.DefaultPageSettings.PaperSize = PaperSize.FromKind(PaperKind.Letter);
    var page = 0;
    document.QueryPageSettings += (_, e) => e.PageSettings.Landscape = page == 1;
    document.PrintPage += (_, e) => {
      e.Graphics.DrawRectangle(Color.Black, e.MarginBounds, 2);
      e.Graphics.DrawText($"Page {++page}", new Font("Sans", 24), Color.Black, e.MarginBounds);
      e.HasMorePages = page < 2;
    };
    var pages = document.RenderPreview(backend);
    var system = backend.Printing!;

    var job = system.StartJob(new PrintJobOptions {
      DocumentName = document.DocumentName,
      Printer = new PrinterChoice { Copies = 1, PrintToFile = true, PrintFileName = path },
      Page = PageSetupChoice.From(document.DefaultPageSettings),
    });
    try {
      foreach (var recorded in pages)
        job.PrintPage(recorded);
      job.End(cancelled: false);
    } finally {
      job.Dispose();
    }

    try {
      var pdf = Inflated(File.ReadAllBytes(path));
      var boxes = Regex.Matches(pdf, @"/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]")
          .Select(static m => (Width: (int)Math.Round(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)),
                               Height: (int)Math.Round(double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture))))
          .ToList();
      Assert.Multiple(() => {
        Assert.That(pdf, Does.StartWith("%PDF"));
        Assert.That(Regex.IsMatch(pdf, @"/Count\s+2\b"), Is.True, "two pages");
        Assert.That(boxes, Does.Contain((612, 792)), "Letter, portrait, in points");
        Assert.That(boxes, Does.Contain((792, 612)), "the landscape page");
      });
    } finally {
      File.Delete(path);
    }
  }

  /// <summary>The PDF as text with every deflated stream inflated in place, so compressed object streams can be searched.</summary>
  private static string Inflated(byte[] pdf) {
    var text = new StringBuilder(Encoding.Latin1.GetString(pdf));
    var raw = Encoding.Latin1.GetString(pdf);
    for (var at = raw.IndexOf("stream", StringComparison.Ordinal); at >= 0; at = raw.IndexOf("stream", at + 6, StringComparison.Ordinal)) {
      if (at >= 3 && raw.AsSpan(at - 3, 3).SequenceEqual("end"))
        continue;

      var start = at + 6;
      if (start < raw.Length && raw[start] == '\r')
        ++start;
      if (start < raw.Length && raw[start] == '\n')
        ++start;

      var end = raw.IndexOf("endstream", start, StringComparison.Ordinal);
      if (end < 0)
        break;

      try {
        using var input = new ZLibStream(new MemoryStream(pdf, start, end - start), CompressionMode.Decompress);
        using var output = new MemoryStream();
        input.CopyTo(output);
        text.Append('\n').Append(Encoding.Latin1.GetString(output.ToArray()));
      } catch (InvalidDataException) {
      }
    }

    return text.ToString();
  }
}
