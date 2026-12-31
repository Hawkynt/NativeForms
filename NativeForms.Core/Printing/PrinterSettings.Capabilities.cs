using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Printing;

public sealed partial class PrinterSettings {
  /// <summary>The copies a print dialog offers at most, where the platform does not tell the printer's own limit.</summary>
  internal const int UnknownMaximumCopies = 999;

  /// <summary>
  /// What <see cref="PrinterName"/>'s printer can do, asked of the platform each time (the printer may change), or
  /// <see langword="null"/> where it does not tell.
  /// </summary>
  internal PrinterCapabilities? Capabilities
    => Application.Current?.Printing is { } system && this.PrinterName is { Length: > 0 } name ? system.GetCapabilities(name) : null;

  /// <summary>Whether the printer prints on both sides; <see langword="false"/> where the platform does not tell.</summary>
  public bool CanDuplex => this.Capabilities?.CanDuplex ?? false;

  /// <summary>Whether the printer is a plotter, which draws vectors and no raster images.</summary>
  public bool IsPlotter => this.Capabilities?.IsPlotter ?? false;

  /// <summary>How many degrees landscape turns the page: 90, 270, or 0 where the printer has no landscape. 90 where the platform does not tell.</summary>
  public int LandscapeAngle => this.Capabilities?.LandscapeAngle ?? 90;

  /// <summary>The most copies the printer prints of one job; where the platform does not tell, as many as a print dialog offers (999).</summary>
  public int MaximumCopies => this.Capabilities?.MaximumCopies ?? UnknownMaximumCopies;

  /// <summary>Whether the printer prints in colour; <see langword="true"/> where the platform does not tell.</summary>
  public bool SupportsColor => this.Capabilities?.SupportsColor ?? true;

  /// <summary>The papers the printer takes; the standard sizes <see cref="PaperSize.FromKind"/> knows where the platform does not tell.</summary>
  public PaperSizeCollection PaperSizes
    => new(this.Capabilities?.PaperSizes is { Count: > 0 } sizes ? Copy(sizes, static p => p.Clone()) : PaperSize.Standard());

  /// <summary>The printer's trays and feeds; one that picks the tray by the paper (<see cref="PaperSourceKind.FormSource"/>) where the platform does not tell.</summary>
  public PaperSourceCollection PaperSources
    => new(this.Capabilities?.PaperSources is { Count: > 0 } sources ? Copy(sources, static s => s.Clone()) : [new((int)PaperSourceKind.FormSource, "Automatically Select")]);

  /// <summary>
  /// The printer's resolutions: its four quality levels (<see cref="PrinterResolutionKind.High"/>, <c>Medium</c>,
  /// <c>Low</c>, <c>Draft</c>) first, as in WinForms, then the dots per inch it reports.
  /// </summary>
  public PrinterResolutionCollection PrinterResolutions {
    get {
      var reported = this.Capabilities?.Resolutions ?? [];
      var all = new PrinterResolution[4 + reported.Count];
      all[0] = new(PrinterResolutionKind.High, -4, -1);
      all[1] = new(PrinterResolutionKind.Medium, -3, -1);
      all[2] = new(PrinterResolutionKind.Low, -2, -1);
      all[3] = new(PrinterResolutionKind.Draft, -1, -1);
      for (var i = 0; i < reported.Count; ++i)
        all[4 + i] = reported[i].Clone();

      return new(all);
    }
  }

  /// <summary>A surface to measure text on for this printer's <see cref="DefaultPageSettings"/>, in page units; what is drawn on it goes nowhere.</summary>
  public IGraphics CreateMeasurementGraphics() => this.CreateMeasurementGraphics(this.DefaultPageSettings, false);

  /// <summary>A measuring surface whose 0, 0 is the corner of the default page's margins when <paramref name="honorOriginAtMargins"/>.</summary>
  public IGraphics CreateMeasurementGraphics(bool honorOriginAtMargins) => this.CreateMeasurementGraphics(this.DefaultPageSettings, honorOriginAtMargins);

  /// <summary>A measuring surface for a page laid out as <paramref name="pageSettings"/>.</summary>
  public IGraphics CreateMeasurementGraphics(PageSettings pageSettings) => this.CreateMeasurementGraphics(pageSettings, false);

  /// <summary>
  /// A surface to measure text on, in page units, for a page laid out as <paramref name="pageSettings"/>: the same
  /// measurement a <see cref="PrintDocument.PrintPage"/> handler gets. Its 0, 0 is the corner of the margins when
  /// <paramref name="honorOriginAtMargins"/>, as for a document with <see cref="PrintDocument.OriginAtMargins"/>.
  /// </summary>
  public IGraphics CreateMeasurementGraphics(PageSettings pageSettings, bool honorOriginAtMargins) {
    ArgumentNullException.ThrowIfNull(pageSettings);
    var page = new PageRecording(pageSettings);
    return page.CreateRecorder(PageUnits.Measurer(Application.Current), honorOriginAtMargins ? pageSettings.MarginBounds.Location : Point.Empty);
  }

  private static T[] Copy<T>(IReadOnlyList<T> items, Func<T, T> clone) {
    var copy = new T[items.Count];
    for (var i = 0; i < copy.Length; ++i)
      copy[i] = clone(items[i]);

    return copy;
  }

  /// <summary>The papers a printer takes (<see cref="PaperSizes"/>), as <c>PrinterSettings.PaperSizeCollection</c>.</summary>
  public sealed partial class PaperSizeCollection(PaperSize[] array) : PrinterSettingsCollection<PaperSize>(array);

  /// <summary>The trays and feeds of a printer (<see cref="PaperSources"/>), as <c>PrinterSettings.PaperSourceCollection</c>.</summary>
  public sealed partial class PaperSourceCollection(PaperSource[] array) : PrinterSettingsCollection<PaperSource>(array);

  /// <summary>The resolutions of a printer (<see cref="PrinterResolutions"/>), as <c>PrinterSettings.PrinterResolutionCollection</c>.</summary>
  public sealed partial class PrinterResolutionCollection(PrinterResolution[] array) : PrinterSettingsCollection<PrinterResolution>(array);

  /// <summary>The names of the installed printers (<see cref="InstalledPrinters"/>), as <c>PrinterSettings.StringCollection</c>.</summary>
  public sealed partial class StringCollection(string[] array) : PrinterSettingsCollection<string>(array);
}

/// <summary>
/// The shape of <see cref="PrinterSettings"/>' lists, as WinForms' <c>PrinterSettings.*Collection</c>: made from an array,
/// read by index, and added to by the application.
/// </summary>
/// <typeparam name="T">The item.</typeparam>
public abstract partial class PrinterSettingsCollection<T> : IReadOnlyList<T>, ICollection {
  private readonly List<T> _items;

  /// <summary>A list of <paramref name="array"/>'s items.</summary>
  protected PrinterSettingsCollection(T[] array) {
    ArgumentNullException.ThrowIfNull(array);
    _items = [.. array];
  }

  /// <summary>The number of items.</summary>
  public int Count => _items.Count;

  /// <summary>The item at <paramref name="index"/>.</summary>
  public virtual T this[int index] => _items[index];

  /// <summary>Adds an item and returns its index.</summary>
  public int Add(T value) {
    _items.Add(value);
    return _items.Count - 1;
  }

  /// <summary>Copies the items into <paramref name="array"/> from <paramref name="index"/> on.</summary>
  public void CopyTo(T[] array, int index) => _items.CopyTo(array, index);

  /// <summary>The items in order.</summary>
  public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  bool ICollection.IsSynchronized => false;

  object ICollection.SyncRoot => this;

  void ICollection.CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
}
