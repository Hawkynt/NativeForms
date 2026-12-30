# Printing

> `PrintDocument` and its events, the `PrintDialog` and `PageSetupDialog`, and a print preview as a control (`PrintPreviewControl`) or a window (`PrintPreviewDialog`), all shaped like `System.Drawing.Printing` and Windows Forms. A page is drawn once, through the same `IGraphics` the screen uses, and that drawing goes to the preview and to the printer alike.

![The print preview in the NativeForms demo](../screenshots/34-print.png)

`Hawkynt.NativeForms.Printing.PrintDocument` · `Hawkynt.NativeForms.PrintDialog`, `PageSetupDialog`, `PrintPreviewControl`, `PrintPreviewDialog` · strategy: **native printing and dialogs, owner-drawn preview** (`StartDocW` on a printer DC with `PrintDlgExW`/`PrintDlgW`/`PageSetupDlgW` on Win32; `GtkPrintOperation` with `GtkPrintUnixDialog`/`GtkPageSetupUnixDialog` on GTK; a PDF printed by `NSPrintOperation` with `NSPrintPanel`/`NSPageLayout` on macOS)

## Usage

```csharp
using Hawkynt.NativeForms.Printing;

var document = new PrintDocument { DocumentName = "Invoice" };
var next = 0;
document.BeginPrint += (_, _) => next = 0;
document.PrintPage += (_, e) => {
  var font = new Font("Sans", 10);
  var y = e.MarginBounds.Top;                   // hundredths of an inch
  while (next < lines.Length && y < e.MarginBounds.Bottom - 20) {
    e.Graphics.DrawText(lines[next++], font, Color.Black, new(e.MarginBounds.Left, y, e.MarginBounds.Width, 20));
    y += 20;
  }
  e.HasMorePages = next < lines.Length;
};

using var dialog = new PrintDialog { Document = document, AllowSomePages = true };
if (dialog.ShowDialog() == DialogResult.OK)
  document.Print();

new PrintPreviewDialog { Document = document }.ShowDialog(this);
```

## PrintDocument

| Member | Type | Default | Description |
|---|---|---|---|
| `DocumentName` | `string` | `"document"` | The job's name in the printer queue. |
| `OriginAtMargins` | `bool` | `false` | Whether a page's 0, 0 is the corner of the margins rather than of the paper; drawing is then clipped to the margins. |
| `PrinterSettings` | `PrinterSettings` | default printer | The printer and the job: `PrinterName`, `Copies`, `Collate`, `Duplex`, `PrintRange`, `FromPage`/`ToPage`, `MinimumPage`/`MaximumPage`, `PrintToFile`/`PrintFileName`, `IsDefaultPrinter`, `IsValid`, static `InstalledPrinters`. |
| `DefaultPageSettings` | `PageSettings` | region's paper | The layout every page starts with: `PaperSize`, `Landscape`, `Margins` (100 each), `Color`, `PaperSource`, `PrinterResolution`, and the read-only `Bounds`, `PrintableArea`, `HardMarginX`/`Y`. |
| `PrintController` | `PrintController` | `StandardPrintController` | Where the pages go: the printer, a `PreviewPrintController` that keeps them, a controller of the application's own, or a `PrintControllerWithStatusDialog` around another. |
| `Print()` | method | | Runs the document through `PrintController`: to `PrinterSettings`' printer by default. Throws `InvalidPrinterException` for a printer that is not installed. |
| `BeginPrint` / `EndPrint` | `EventHandler<PrintEventArgs>` | | Before the first page and after the last. Cancelling `BeginPrint` starts no job. `EndPrint` always comes, with `Cancel` set when the job was cancelled. |
| `QueryPageSettings` | `EventHandler<QueryPageSettingsEventArgs>` | | Before each page, with a copy of `DefaultPageSettings` to change for that page only (a landscape page in a portrait document). |
| `PrintPage` | `EventHandler<PrintPageEventArgs>` | | Draws a page on `Graphics` within `PageBounds`/`MarginBounds`; `HasMorePages` asks for another, `Cancel` stops the job. |

Page units are hundredths of an inch, as in `System.Drawing.Printing`: `MarginBounds`, `PageBounds`, `PaperSize` and `Margins` all use them, and so does the `Graphics` a page draws on, whatever the printer's resolution. Text is measured the same way, so `Graphics.MeasureText` answers in page units.

## Printer capabilities

`PrinterSettings` answers what its printer can do, asking the platform each time: `CanDuplex`, `IsPlotter`, `LandscapeAngle`, `MaximumCopies`, `SupportsColor`, and the lists `PaperSizes`, `PaperSources` (trays, `PaperSourceKind`) and `PrinterResolutions` (the four quality levels `High`, `Medium`, `Low`, `Draft` first, then the printer's dots per inch, as in Windows Forms). A tray or resolution set on `PageSettings` goes with the job; until set, `PaperSource` and `PrinterResolution` read the printer's own. `PrinterSettings.InstalledPrinters` is a `PrinterSettings.StringCollection`.

Win32 asks the driver (`DeviceCapabilitiesW`, the printer's `DEVMODEW` for its default tray and resolution) and writes the chosen tray and resolution into the job's `DEVMODEW`. Where a backend does not tell (GTK, macOS, no printer), the answers are the toolkit's: no duplex, colour, a 90° landscape, 999 copies, the standard paper sizes, one tray that picks itself by the paper (`FormSource`) and the quality levels alone.

`CreateMeasurementGraphics` gives the `IGraphics` a `PrintPage` handler measures text with, in page units, for laying a document out before it prints. `PrinterUnitConvert` converts between hundredths of an inch (`PrinterUnit.Display`), thousandths of an inch and hundredths or tenths of a millimetre, rounding as Windows Forms does. `PaperKind` has every Win32 paper number; `PaperSize.FromKind` knows the dimensions of the sixteen common ones.

`PrintAction` says where the run goes: `PrintToPrinter`, `PrintToFile` or `PrintToPreview`. As in Windows Forms the document decides which pages it prints: `PrintRange` and `FromPage`/`ToPage` come back from the dialog, and a `PrintPage` handler that honours them skips the other pages.

## Print controllers

`Print()` runs the document through its `PrintController`, in Windows Forms' order: `BeginPrint`, the controller's `OnStartPrint`, then for each page `QueryPageSettings`, `OnStartPage`, `PrintPage` and `OnEndPage`, and finally `EndPrint` and `OnEndPrint`. A run that fails reaches `OnEndPrint` as a cancelled one.

- `StandardPrintController` (the default) prints: it checks the printer before any event, starts the job with the first page and sends it after the last, or throws it away when the run is cancelled or fails.
- `PreviewPrintController` keeps the pages instead (`IsPreview`, `PrintAction.PrintToPreview`, no printer needed); `GetPreviewPageInfo()` returns each as a `PreviewPageInfo` with its `PhysicalSize` in hundredths of an inch and an `Image` of the page at the screen's resolution, drawn the first time it is read. `UseAntiAlias` is kept and changes nothing.
- A controller of the application's own derives from `PrintController`; its `OnStartPage` may return an `IGraphics` for the handlers to draw on instead of the page's recording.
- `PrintControllerWithStatusDialog` shows the progress of another controller in a small window (`Strings.PrintStatusTitle`, `PrintStatusPage`, `PrintStatusCanceling`, `PrintStatusCancel`) while an application runs; Cancel stops the run at the page under way.

## PrintDialog

Chooses the printer and the job for `Document`'s `PrinterSettings` (or `PrinterSettings` alone). `AllowSomePages`, `AllowSelection`, `AllowCurrentPage` offer those ranges; `AllowPrintToFile` (default on) and `PrintToFile` show and hold the print-to-file box; `ShowNetwork` (default on), `ShowHelp` and `UseEXDialog` are the Windows Forms flags. `Reset()` restores the defaults. `ShowDialog` returns `OK` with the choice written back, or `Cancel` with nothing changed, and `Cancel` too where the platform has no printing.

## PageSetupDialog

Edits `PageSettings` (from `Document` when it is set): paper, orientation, margins and, with `AllowPrinter`, the printer. `AllowMargins`, `AllowOrientation`, `AllowPaper`, `AllowPrinter` turn the parts on (all default on); `MinMargins` is the smallest margin the answer may have; `EnableMetric` shows the margins in millimetres on Win32 when the region is metric; the answer is in hundredths of an inch either way. `ShowDialog` without page settings throws `ArgumentException`, as in Windows Forms.

## PrintPreviewControl

An owner-drawn control showing `Document`'s pages as white sheets with a shadow on a darker workspace.

| Member | Type | Default | Description |
|---|---|---|---|
| `Document` | `PrintDocument?` | `null` | The document; it runs as a preview the next time the control paints. |
| `Columns`, `Rows` | `int` | 1, 1 | How many pages side by side and above one another. |
| `StartPage` | `int` | 0 | The first page shown, kept within the pages; `StartPageChanged` reports a change. |
| `AutoZoom` | `bool` | `true` | Fits the shown pages into the control. |
| `Zoom` | `double` | 0.3 | 1 is the page's size on paper; reads the fitted zoom while `AutoZoom` is on, and writing it turns `AutoZoom` off. |
| `PageCount` | `int` | | The document's pages, running it if it has not run yet. |
| `InvalidatePreview()` | method | | Runs the document again, after the data it prints changed. |

Pages larger than the control scroll with the wheel (Shift for sideways), by dragging, and with the arrow keys; Page Up/Down move `StartPage` by a screenful and Home/End go to the first and last page.

## PrintPreviewDialog

A window around a `PrintPreviewControl`, with a bar to print, zoom (Auto and 500 % to 10 %), show one, two, three, four or six pages, go to a page and close. The print button prints directly, without a print dialog, as in Windows Forms. Its captions come from `Strings` (`PrintPreviewTitle`, `PrintPreviewPrint`, `PrintPreviewClose`, `PrintPreviewPage`, `PrintPreviewZoomAuto`, `PrintPreviewEmpty`).

## Notes

- **One drawing, every target.** The core runs the document and records each page's `IGraphics` calls in a `PageRecording`; the preview replays a recording at its zoom, and a print job replays it onto the printer at the printer's resolution. Turned text, paths, path clips and pattern fills are kept as such. Replaying allocates nothing, so scrolling and zooming the preview stay off the allocation path.
- **Per backend.** Win32 replays onto a printer DC with `Win32Graphics` at the printer's `LOGPIXELSX`, moved by its unprintable offset, and calls `ResetDCW` when a page changes the layout. GTK collects the pages and runs a `GtkPrintOperation` over them, playing each onto the operation's Cairo context with `GtkGraphics`; print to file exports a PDF. macOS draws the pages into a PDF with `CocoaGraphics` and prints it with an `NSPrintOperation`, or writes it to the file. Details in [backends.md](../backends.md#printing).
- **No printing, no job.** Where a backend has no printing (`IPlatformBackend.Printing` is `null`) the dialogs answer `Cancel` and `Print()` throws `InvalidPrinterException`.
- **The designer** offers `PrintDocument`, `PrintDialog` and `PageSetupDialog` in the component tray and `PrintPreviewControl` under *Data and visualization*. `PrintPreviewDialog` is a window and, like `Form`, is created in code.
- **The import** maps all five components and their designer properties and events. A `PrintPage` handler that draws with GDI+ (`e.Graphics.DrawString`, brushes, pens) is converted like a paint handler and draws the page through the compatibility package; one that uses a GDI+ member without a counterpart is kept under `#if WINFORMS_ORIGINAL` and reported with its name.
- Testable headlessly: `PrintDocumentTests`, `PrintDialogTests` and `PrintPreviewTests` run documents, dialogs and the preview against a fake print system that records every page; `Win32PrintingTests` pin the COMDLG32 structures, and `GtkPrintingTests` export a two-page PDF through GTK for real when there is a display.

## Differences from System.Drawing.Printing and Windows Forms

- **`Graphics` is `IGraphics`**, not GDI+'s `Graphics`: `DrawText`, `FillRectangle(Color, …)`, `DrawLine(Color, …)` instead of brushes, pens and `DrawString`.
- **Events are `EventHandler<T>`**: there are no `PrintPageEventHandler`-style delegate types.
- **The preview control runs a `PreviewPrintController` of its own**, without a status window.
- **`CreateMeasurementGraphics` returns an `IGraphics`**, and `IsDirectPrintingSupported` (in the compatibility package) is always `false`: every page is drawn by the document. The `DEVMODE` and `DEVNAMES` handles (`GetHdevmode`, `SetHdevmode`, `GetHdevnames`, `SetHdevnames`, `PageSettings.CopyToHdevmode`) do not exist.
- **`UseAntiAlias`** does not exist: the preview always draws anti-aliased.
- **Help**: `ShowHelp` shows the Help button on Win32, but `HelpRequest` is not raised there yet; GTK and Cocoa have no Help button.
- **Margins on GTK and macOS**: their page-setup dialogs have no margin fields, so margins come back as they went in, and `MinMargins` has nothing to clamp.
