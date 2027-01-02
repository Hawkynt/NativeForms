using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A window around a <see cref="PrintPreviewControl"/>, as <c>System.Windows.Forms.PrintPreviewDialog</c>:
/// a bar to print, zoom, show one to six pages at once, go to a page and close, over the preview of
/// <see cref="Document"/>. Show it with <see cref="Form.ShowDialog(IWin32Window?)"/>.
/// </summary>
/// <remarks>
/// The print button prints the document directly, without a print dialog, as in WinForms; show a
/// <see cref="PrintDialog"/> first to let the user pick the printer. The bar's captions come from
/// <see cref="Strings"/>. Like <see cref="Form"/> it is created in code rather than dropped from the toolbox.
/// </remarks>
[DesignerBrowsable(false)]
public class PrintPreviewDialog : Form {
  private static readonly double[] _zooms = [0, 5, 2, 1.5, 1, 0.75, 0.5, 0.25, 0.1];
  private static readonly int[] _layouts = [1, 2, 3, 4, 6];

  private readonly PrintPreviewControl _preview = new() { Dock = DockStyle.Fill };
  private readonly ComboBox _zoom = new() { Width = 80, DropDownStyle = ComboBoxStyle.DropDownList };
  private readonly NumericUpDown _page = new() { Width = 64, Minimum = 1, Maximum = 1, Value = 1 };
  private bool _syncing;

  /// <summary>An empty preview window.</summary>
  public PrintPreviewDialog() {
    this.Text = Strings.PrintPreviewTitle;
    this.ClientSize = new Size(640, 520);
    this.StartPosition = FormStartPosition.CenterParent;

    var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, WrapContents = false, Padding = new Padding(4) };
    var print = new Button { Text = Strings.PrintPreviewPrint, Width = 72 };
    print.Click += (_, _) => _preview.Document?.Print();
    bar.Controls.Add(print);

    foreach (var zoom in _zooms)
      _zoom.Items.Add(zoom == 0 ? Strings.PrintPreviewZoomAuto : Culture.Format(System.Globalization.CultureInfo.CurrentCulture, $"{zoom * 100:0}%"));
    _zoom.SelectedIndex = 0;
    _zoom.SelectedIndexChanged += (_, _) => this.ApplyZoom();
    bar.Controls.Add(_zoom);

    foreach (var count in _layouts) {
      var pages = new Button { Text = count.ToString(System.Globalization.CultureInfo.CurrentCulture), Width = 32 };
      pages.Click += (_, _) => this.ShowPages(count);
      bar.Controls.Add(pages);
    }

    bar.Controls.Add(new Label { Text = Strings.PrintPreviewPage, AutoSize = true, Margin = new Padding(12, 8, 4, 0) });
    _page.ValueChanged += (_, _) => {
      if (!_syncing)
        _preview.StartPage = (int)_page.Value - 1;
    };
    bar.Controls.Add(_page);

    var close = new Button { Text = Strings.PrintPreviewClose, Width = 72 };
    close.Click += (_, _) => this.Close();
    bar.Controls.Add(close);

    _preview.StartPageChanged += (_, _) => this.SyncPage();
    _preview.PagesRendered = this.SyncPage;
    this.Controls.Add(_preview);
    this.Controls.Add(bar);
  }

  /// <summary>The document previewed.</summary>
  public PrintDocument? Document {
    get => _preview.Document;
    set {
      _preview.Document = value;
      this.SyncPage();
    }
  }

  /// <summary>The preview the window shows.</summary>
  public PrintPreviewControl PrintPreviewControl => _preview;

  /// <summary>Shows <paramref name="count"/> pages at once, fitted: 1, 2 and 3 side by side, 4 and 6 in two rows.</summary>
  internal void ShowPages(int count) {
    (_preview.Columns, _preview.Rows) = count switch { 4 => (2, 2), 6 => (3, 2), _ => (Math.Max(1, count), 1) };
    _zoom.SelectedIndex = 0;
    _preview.AutoZoom = true;
  }

  private void ApplyZoom() {
    var index = _zoom.SelectedIndex;
    if (index <= 0)
      _preview.AutoZoom = true;
    else
      _preview.Zoom = _zooms[index];
  }

  private void SyncPage() {
    _syncing = true;
    try {
      var count = _preview.RenderedPageCount;
      _page.Maximum = Math.Max(1, count);
      _page.Value = Math.Min(_page.Maximum, _preview.StartPage + 1);
    } finally {
      _syncing = false;
    }
  }
}
