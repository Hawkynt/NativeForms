using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // The runtime API follow-ups (#578): event arguments whose shape differs, the client area, control styles,
  // ISupportInitialize in code-behind, the input language and activation.
  public class EventsForm : Form {
    private readonly LinkLabel _link = new LinkLabel();
    private readonly WebBrowser _browser = new WebBrowser();
    private readonly SplitContainer _split = new SplitContainer();
    private readonly ContextMenuStrip _menu = new ContextMenuStrip();
    private readonly ListView _list = new ListView();
    private readonly TreeView _tree = new TreeView();
    private readonly NumericUpDown _number = new NumericUpDown();
    private readonly Label _status = new Label();

    public EventsForm() {
      ((ISupportInitialize)_number).BeginInit();
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
      UpdateStyles();
      _link.Links.Add(0, 4, "https://example.org");
      _link.LinkClicked += OnLinkClicked;
      _browser.Navigated += OnNavigated;
      _split.SplitterMoved += OnSplitterMoved;
      _menu.Closed += OnMenuClosed;
      _list.ItemDrag += OnItemDrag;
      _tree.ItemDrag += OnItemDrag;
      Activated += (s, e) => _status.Text = "active " + InputLanguage.CurrentInputLanguage.Culture.Name;
      Deactivate += (s, e) => _status.Text = "inactive";
      InputLanguageChanged += (s, e) => _status.Text = e.InputLanguage.LayoutName;
      Controls.Add(_link);
      Controls.Add(_browser);
      Controls.Add(_split);
      Controls.Add(_list);
      Controls.Add(_tree);
      Controls.Add(_number);
      Controls.Add(_status);
      ((ISupportInitialize)_number).EndInit();
    }

    private void OnLinkClicked(object sender, LinkLabelLinkClickedEventArgs e) {
      e.Link.Visited = true;
      _status.Text = e.Link.LinkData as string;
    }

    private void OnNavigated(object sender, WebBrowserNavigatedEventArgs e) {
      _status.Text = e.Url.Host + " " + e.Url;
    }

    private void OnSplitterMoved(object sender, SplitterEventArgs e) {
      _status.Text = $"{e.SplitX},{e.SplitY} at {e.X},{e.Y}";
    }

    private void OnMenuClosed(object sender, ToolStripDropDownClosedEventArgs e) {
      if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)
        _status.Text = "picked";
    }

    private void OnItemDrag(object sender, ItemDragEventArgs e) {
      if (e.Button == MouseButtons.Left)
        DoDragDrop(e.Item, DragDropEffects.Move);
    }

    protected override void OnResize(EventArgs e) {
      base.OnResize(e);
      var area = ClientRectangle;
      var screen = RectangleToScreen(ClientRectangle);
      var inner = _split.ClientRectangle;
      _status.Text = $"{area.Width}x{area.Height} {screen.Location} {inner.Size} {GetStyle(ControlStyles.UserPaint)}";
    }
  }
}
