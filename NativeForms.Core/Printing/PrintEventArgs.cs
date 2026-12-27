using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Printing;

/// <summary>The arguments of <see cref="PrintDocument.BeginPrint"/> and <see cref="PrintDocument.EndPrint"/>; setting <see cref="CancelEventArgs.Cancel"/> in <c>BeginPrint</c> prints nothing.</summary>
public class PrintEventArgs : CancelEventArgs {
  /// <summary>Arguments for a run to a printer.</summary>
  public PrintEventArgs() : this(PrintAction.PrintToPrinter) { }

  /// <summary>Arguments for a run that goes where <paramref name="action"/> says.</summary>
  public PrintEventArgs(PrintAction action) => this.PrintAction = action;

  /// <summary>Where the run goes: a printer, a file, a preview.</summary>
  public PrintAction PrintAction { get; }
}

/// <summary>The arguments of <see cref="PrintDocument.QueryPageSettings"/>: the layout of the page about to be printed, which a handler may change.</summary>
public class QueryPageSettingsEventArgs : PrintEventArgs {
  private PageSettings _pageSettings;

  /// <summary>Arguments for a page laid out as <paramref name="pageSettings"/>.</summary>
  public QueryPageSettingsEventArgs(PageSettings pageSettings) : this(pageSettings, PrintAction.PrintToPrinter) { }

  /// <summary>Arguments for a page laid out as <paramref name="pageSettings"/> in a run to <paramref name="action"/>.</summary>
  public QueryPageSettingsEventArgs(PageSettings pageSettings, PrintAction action) : base(action) {
    ArgumentNullException.ThrowIfNull(pageSettings);
    _pageSettings = pageSettings;
  }

  /// <summary>The page's layout; a copy of <see cref="PrintDocument.DefaultPageSettings"/> to begin with.</summary>
  public PageSettings PageSettings {
    get => _pageSettings;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _pageSettings = value;
    }
  }
}

/// <summary>
/// The arguments of <see cref="PrintDocument.PrintPage"/>: the surface to draw one page on, and where the
/// page and its margins are. Every length is in hundredths of an inch from the paper's top-left corner
/// (from the margins' with <see cref="PrintDocument.OriginAtMargins"/>).
/// </summary>
public class PrintPageEventArgs : EventArgs {
  /// <summary>Arguments for one page.</summary>
  public PrintPageEventArgs(IGraphics graphics, Rectangle marginBounds, Rectangle pageBounds, PageSettings pageSettings) {
    ArgumentNullException.ThrowIfNull(graphics);
    ArgumentNullException.ThrowIfNull(pageSettings);
    this.Graphics = graphics;
    this.MarginBounds = marginBounds;
    this.PageBounds = pageBounds;
    this.PageSettings = pageSettings;
  }

  /// <summary>The surface the page is drawn on — the same <see cref="IGraphics"/> a paint handler gets, in page units.</summary>
  public IGraphics Graphics { get; internal set; }

  /// <summary>The page less its margins: where the content goes.</summary>
  public Rectangle MarginBounds { get; }

  /// <summary>The whole page.</summary>
  public Rectangle PageBounds { get; }

  /// <summary>The page's layout.</summary>
  public PageSettings PageSettings { get; }

  /// <summary>Set to <see langword="true"/> to be asked for another page.</summary>
  public bool HasMorePages { get; set; }

  /// <summary>Set to <see langword="true"/> to stop the run; nothing is printed.</summary>
  public bool Cancel { get; set; }
}
