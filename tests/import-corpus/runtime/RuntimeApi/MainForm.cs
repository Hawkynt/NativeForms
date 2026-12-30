using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RuntimeApi {
  public partial class MainForm : Form {
    private readonly string _settings;

    public MainForm() {
      InitializeComponent();
      _settings = Path.Combine(Application.StartupPath, "settings.txt");
      toolTipMain.SetToolTip(buttonSave, "Save the text");
      toolTipMain.SetToolTip(buttonCopy, "Copy the text to the clipboard");
    }

    private void MainForm_Load(object sender, EventArgs e) {
      Text = Application.ProductName + " " + Application.ProductVersion;
      var area = Screen.PrimaryScreen.WorkingArea;
      Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
      var screen = Screen.FromControl(this);
      labelStatus.Text = $"{Screen.AllScreens.Length} screen(s), this one {screen.Bounds.Width}x{screen.Bounds.Height}";
      timerClock.Start();
      textBoxInput.Focus();
      textBoxInput.Select();
    }

    private void buttonSave_Click(object sender, EventArgs e) {
      if (MessageBox.Show(this, "Save the text?", "Runtime API", MessageBoxButtons.YesNo) != DialogResult.Yes)
        return;

      Cursor.Current = Cursors.WaitCursor;
      UseWaitCursor = true;
      Application.UseWaitCursor = true;
      try {
        File.WriteAllText(_settings, textBoxInput.Text);
        Application.DoEvents();
      } finally {
        Application.UseWaitCursor = false;
        UseWaitCursor = false;
        Cursor.Current = Cursors.Default;
      }

      var answer = MessageBox.Show("Saved. Open the help?", "Runtime API", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
      if (answer == DialogResult.Yes)
        Help.ShowHelp(this, "https://learn.microsoft.com/dotnet/desktop/winforms/");
      else if (answer == DialogResult.Cancel)
        MessageBox.Show("Cancelled.", "Runtime API", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);

      using (var about = new AboutDialog()) {
        if (about.ShowDialog(this) == DialogResult.OK)
          labelStatus.Text = "About closed with OK";
      }
    }

    private void buttonCopy_Click(object sender, EventArgs e) {
      if (textBoxInput.Text.Length > 0)
        Clipboard.SetText(textBoxInput.Text);
      if (Clipboard.ContainsText())
        labelStatus.Text = Clipboard.GetText();
      if (Clipboard.ContainsImage()) {
        var image = Clipboard.GetImage();
        labelStatus.Text = $"Image {image.Width}x{image.Height}";
      }
      Clipboard.SetDataObject(textBoxInput.Text, true);
      var data = Clipboard.GetDataObject();
      if (data != null && data.GetDataPresent(DataFormats.Text))
        labelStatus.Text = (string)data.GetData(DataFormats.Text);
      if ((ModifierKeys & Keys.Shift) == Keys.Shift)
        Clipboard.Clear();
    }

    private void textBoxInput_KeyDown(object sender, KeyEventArgs e) {
      if (e.KeyCode == Keys.Enter && e.Modifiers == Keys.Control) {
        SelectNextControl(textBoxInput, true, true, true, true);
        e.Handled = true;
      }
      if (e.KeyCode == Keys.F1)
        SendKeys.Send("{TAB}");
    }

    private void panelCanvas_MouseDown(object sender, MouseEventArgs e) {
      var screenPoint = panelCanvas.PointToScreen(e.Location);
      var client = PointToClient(Cursor.Position);
      var bounds = RectangleToScreen(panelCanvas.Bounds);
      var child = GetChildAtPoint(client);
      labelStatus.Text = $"{screenPoint} {client} {bounds} {child?.Name} {MousePosition} {MouseButtons}";
      if (e.Button == MouseButtons.Right && SystemInformation.MouseButtonsSwapped)
        labelStatus.Text += " swapped";
      var doubleClick = SystemInformation.DoubleClickTime;
      var drag = SystemInformation.DragSize;
      var border = SystemInformation.BorderSize;
      var caption = SystemInformation.CaptionHeight;
      var scroll = SystemInformation.VerticalScrollBarWidth + SystemInformation.HorizontalScrollBarHeight;
      var desk = SystemInformation.WorkingArea;
      var primary = SystemInformation.PrimaryMonitorSize;
      var name = SystemInformation.ComputerName + "\\" + SystemInformation.UserName;
      labelStatus.Text += $" {doubleClick} {drag} {border} {caption} {scroll} {desk} {primary} {name} {SystemInformation.MonitorCount}";
      panelCanvas.Invalidate();
      panelCanvas.Update();
      panelCanvas.Refresh();
      panelCanvas.BringToFront();
      labelStatus.SendToBack();
      var form = panelCanvas.FindForm();
      if (form != null && panelCanvas.IsHandleCreated && panelCanvas.Handle != IntPtr.Zero)
        form.Activate();
    }

    private void timerClock_Tick(object sender, EventArgs e) {
      Task.Run(() => {
        var now = DateTime.Now.ToLongTimeString();
        if (InvokeRequired)
          BeginInvoke((MethodInvoker)delegate { labelStatus.Text = now; });
        else
          labelStatus.Text = now;
        Invoke(new Action(() => buttonSave.Enabled = true));
        var pending = BeginInvoke(new Action(() => textBoxInput.ReadOnly = false));
        EndInvoke(pending);
        labelStatus.Invoke((Action)(() => labelStatus.Text += "."));
      });
    }

    private void RebuildLayout() {
      SuspendLayout();
      panelCanvas.SuspendLayout();
      var found = Controls.Find("labelStatus", true);
      if (found.Length > 0)
        found[0].Text = "Found";
      panelCanvas.ResumeLayout(false);
      ResumeLayout(false);
      PerformLayout();
    }

    private void MainForm_FormClosing(object sender, FormClosingEventArgs e) {
      timerClock.Stop();
      if (e.CloseReason == CloseReason.UserClosing && MessageBox.Show(this, "Quit?", "Runtime API", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.Cancel)
        e.Cancel = true;
    }
  }

  public class AboutDialog : Form {
    private readonly Button _ok = new Button();

    public AboutDialog() {
      Text = "About";
      _ok.Text = "OK";
      _ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
      AcceptButton = _ok;
      Controls.Add(_ok);
      Load += (s, e) => Activate();
      _ok.LostFocus += (s, e) => Hide();
    }
  }
}
