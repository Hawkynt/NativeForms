using System.Drawing;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#353: PrintPreviewControl and PrintPreviewDialog.</summary>
[TestFixture]
internal sealed class PrintPreviewTests {
  private static PrintPreviewControl Realize(PrintDocument? document, out HeadlessCanvasPeer canvas, HeadlessBackend? backend = null) {
    backend ??= new HeadlessBackend();
    var preview = new PrintPreviewControl { Bounds = new Rectangle(0, 0, 600, 400), Document = document };
    var form = new Form();
    form.Controls.Add(preview);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return preview;
  }

  [Test]
  public void Given_ADocumentPrintingTwoPages_Then_ThePreviewShowsTwoPagesWithWhatPrintPageDrew() {
    var runs = 0;
    var document = PrintDocumentTests.Pages(new HeadlessBackend(), 2);
    document.BeginPrint += (_, e) => {
      ++runs;
      Assert.That(e.PrintAction, Is.EqualTo(PrintAction.PrintToPreview));
    };
    var preview = Realize(document, out var canvas);
    preview.Columns = 2;

    var paint = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(preview.PageCount, Is.EqualTo(2));
      Assert.That(paint.DrewTextClipped("Page 1"), Is.True);
      Assert.That(paint.DrewTextClipped("Page 2"), Is.True);
      Assert.That(paint.Operations.Count(o => o.StartsWith("fill #FFFFFFFF", StringComparison.Ordinal)), Is.EqualTo(2), "two white sheets");
      Assert.That(runs, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_ThePagesRan_When_RepaintedOrZoomed_Then_TheDocumentDoesNotRunAgain() {
    var runs = 0;
    var document = PrintDocumentTests.Pages(new HeadlessBackend(), 2);
    document.BeginPrint += (_, _) => ++runs;
    var preview = Realize(document, out var canvas);

    canvas.RaisePaint();
    preview.Zoom = 0.5;
    canvas.RaisePaint();
    var before = runs;
    preview.InvalidatePreview();
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(1));
      Assert.That(runs, Is.EqualTo(2), "InvalidatePreview runs it again");
    });
  }

  [Test]
  public void Given_OnePageAtATime_When_StartPageMoves_Then_TheNextPageShowsAndTheEventFires() {
    var document = PrintDocumentTests.Pages(new HeadlessBackend(), 2);
    var preview = Realize(document, out var canvas);
    var changes = 0;
    preview.StartPageChanged += (_, _) => ++changes;

    var first = canvas.RaisePaint();
    preview.StartPage = 1;
    var second = canvas.RaisePaint();
    preview.StartPage = 7;

    Assert.Multiple(() => {
      Assert.That(first.DrewText("Page 1"), Is.True);
      Assert.That(first.DrewText("Page 2"), Is.False);
      Assert.That(second.DrewText("Page 2"), Is.True);
      Assert.That(preview.StartPage, Is.EqualTo(1), "kept within the pages");
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_AutoZoom_Then_ThePageFitsTheControl_AndSettingZoomTurnsItOff() {
    var document = PrintDocumentTests.Pages(new HeadlessBackend(), 1);
    var preview = Realize(document, out var canvas);
    canvas.RaisePaint();

    var fitted = preview.Zoom;
    preview.Zoom = 1;

    Assert.Multiple(() => {
      // 400 px high less two 10 px gaps over a 1100-unit page at 0.96 px a unit.
      Assert.That(fitted, Is.EqualTo(380 / (1100 * 0.96)).Within(1e-9));
      Assert.That(preview.AutoZoom, Is.False);
      Assert.That(preview.Zoom, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_ZoomedBeyondTheControl_When_TheWheelTurns_Then_ThePagesScroll() {
    var document = PrintDocumentTests.Pages(new HeadlessBackend(), 1);
    var preview = Realize(document, out var canvas);
    preview.Zoom = 1;
    canvas.RaisePaint();

    canvas.RaiseMouseWheel(-120, 10, 10);

    Assert.That(preview.ScrollPosition.Y, Is.GreaterThan(0));
  }

  [Test]
  public void Given_NoDocument_Then_ThePreviewSaysSo() {
    Realize(null, out var canvas);

    Assert.That(canvas.RaisePaint().DrewText(Strings.PrintPreviewEmpty), Is.True);
  }

  [Test]
  public void Given_ThePreviewDialog_Then_ItForwardsTheDocumentAndLaysOutPages() {
    var document = new PrintDocument();
    var dialog = new PrintPreviewDialog { Document = document };

    dialog.ShowPages(4);
    var four = (dialog.PrintPreviewControl.Columns, dialog.PrintPreviewControl.Rows);
    dialog.ShowPages(6);

    Assert.Multiple(() => {
      Assert.That(dialog.PrintPreviewControl.Document, Is.SameAs(document));
      Assert.That(four, Is.EqualTo((2, 2)));
      Assert.That((dialog.PrintPreviewControl.Columns, dialog.PrintPreviewControl.Rows), Is.EqualTo((3, 2)));
      Assert.That(dialog.PrintPreviewControl.AutoZoom, Is.True);
      Assert.That(dialog.Text, Is.EqualTo(Strings.PrintPreviewTitle));
    });
  }
}
