using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // The popup window everybody writes: any control in a drop-down that is as large as the control.
  public class Popup : ToolStripDropDown {
    private readonly Control _content;
    private readonly ToolStripControlHost _host;

    public Popup(Control content) {
      if (content == null)
        throw new ArgumentNullException("content");

      _content = content;
      AutoSize = false;
      DoubleBuffered = true;
      ResizeRedraw = true;
      _host = new ToolStripControlHost(content);
      Padding = Margin = _host.Padding = _host.Margin = Padding.Empty;
      content.Location = Point.Empty;
      Items.Add(_host);
      Size = content.Size;
      content.Disposed += delegate {
        Dispose(true);
      };
    }

    public bool FocusOnOpen { get; set; }

    public Control Content {
      get { return _content; }
    }

    public void ShowBelow(Control owner) {
      Show(owner, new Rectangle(Point.Empty, owner.Size));
    }

    public void Show(Control owner, Rectangle area) {
      Point location = owner.PointToScreen(new Point(area.Left, area.Bottom));
      Rectangle screen = Screen.FromControl(owner).WorkingArea;
      if (location.X + Size.Width > screen.Right)
        location.X = screen.Right - Size.Width;
      if (location.Y + Size.Height > screen.Bottom)
        location.Y -= Size.Height + area.Height;
      Show(owner, owner.PointToClient(location), ToolStripDropDownDirection.BelowRight);
    }

    protected override void OnOpening(System.ComponentModel.CancelEventArgs e) {
      if (_content.IsDisposed || _content.Disposing) {
        e.Cancel = true;
        return;
      }

      base.OnOpening(e);
    }

    protected override void OnOpened(EventArgs e) {
      if (FocusOnOpen)
        _content.Focus();
      base.OnOpened(e);
    }

    protected override bool ProcessDialogKey(Keys keyData) {
      if ((keyData & Keys.Alt) == Keys.Alt)
        return false;

      return base.ProcessDialogKey(keyData);
    }
  }

  // An autocomplete list under a text box: it stays open and never takes the focus while the user types.
  public class SuggestBox : TextBox {
    private readonly ToolStripDropDown _dropDown = new ToolStripDropDown();
    private readonly ListBox _list = new ListBox();
    private readonly List<string> _words = new List<string>();

    public SuggestBox() {
      _list.BorderStyle = BorderStyle.None;
      _list.Size = new Size(160, 80);
      _list.Click += (sender, e) => Accept();
      ToolStripControlHost host = new ToolStripControlHost(_list);
      host.Margin = Padding.Empty;
      host.Padding = Padding.Empty;
      host.AutoSize = false;
      host.Size = _list.Size;
      _dropDown.AutoClose = false;
      _dropDown.Padding = Padding.Empty;
      _dropDown.Items.Add(host);
    }

    public List<string> Words {
      get { return _words; }
    }

    public bool IsListOpen {
      get { return _dropDown.Visible; }
    }

    protected override void OnTextChanged(EventArgs e) {
      base.OnTextChanged(e);
      _list.BeginUpdate();
      _list.Items.Clear();
      if (Text.Length > 0)
        foreach (string word in _words)
          if (word.StartsWith(Text, StringComparison.OrdinalIgnoreCase) && word != Text)
            _list.Items.Add(word);
      _list.EndUpdate();

      if (_list.Items.Count == 0) {
        _dropDown.Close();
        return;
      }

      _list.SelectedIndex = 0;
      if (!_dropDown.Visible)
        _dropDown.Show(this, new Point(0, Height));
    }

    protected override void OnKeyDown(KeyEventArgs e) {
      if (_dropDown.Visible) {
        switch (e.KeyCode) {
          case Keys.Down:
            _list.SelectedIndex = Math.Min(_list.SelectedIndex + 1, _list.Items.Count - 1);
            e.Handled = true;
            return;
          case Keys.Up:
            _list.SelectedIndex = Math.Max(_list.SelectedIndex - 1, 0);
            e.Handled = true;
            return;
          case Keys.Enter:
            Accept();
            e.Handled = true;
            return;
          case Keys.Escape:
            _dropDown.Close();
            e.Handled = true;
            return;
        }
      }

      base.OnKeyDown(e);
    }

    protected override void OnLostFocus(EventArgs e) {
      base.OnLostFocus(e);
      if (!_list.Focused)
        _dropDown.Close();
    }

    private void Accept() {
      if (_list.SelectedItem == null)
        return;

      Text = _list.SelectedItem.ToString();
      SelectionStart = Text.Length;
      _dropDown.Close();
      Focus();
    }
  }

  // The same by hand in a form: a menu with a text box row and a panel with children.
  public static class HostedPopups {
    public static ContextMenuStrip FilterMenu(EventHandler apply) {
      TextBox filter = new TextBox();
      filter.Width = 140;
      Panel panel = new Panel();
      panel.Size = new Size(150, 40);
      Button ok = new Button();
      ok.Text = "Apply";
      ok.Location = new Point(4, 8);
      ok.Click += apply;
      panel.Controls.Add(ok);

      ContextMenuStrip menu = new ContextMenuStrip();
      menu.Items.Add("All", null, apply);
      menu.Items.Add(new ToolStripSeparator());
      menu.Items.Add(new ToolStripControlHost(filter));
      menu.Items.Add(new ToolStripControlHost(panel, "panel"));
      return menu;
    }

    public static void ShowDetails(Control owner, TreeView tree) {
      ToolStripDropDown dropDown = new ToolStripDropDown();
      dropDown.Items.Add(new ToolStripControlHost(tree) { AutoSize = false, Size = new Size(200, 120), Margin = new Padding(2) });
      dropDown.Closed += (sender, e) => dropDown.Items.Clear();
      dropDown.Show(owner, 0, owner.Height);
    }
  }
}
