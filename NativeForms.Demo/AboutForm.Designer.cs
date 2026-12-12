using System.Drawing;
using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Demo;

partial class AboutForm
{
    private Label message = null!;
    private Button okButton = null!;

    private void InitializeComponent()
    {
        this.message = new Label();
        this.okButton = new Button();
        this.SuspendLayout();
        // message
        this.message.Location = new Point(16, 16);
        this.message.Size = new Size(328, 40);
        this.message.Text = "A WinForms-shaped UI toolkit\nrendering through native widgets.";
        // okButton
        this.okButton.DialogResult = DialogResult.OK;
        this.okButton.Location = new Point(264, 68);
        this.okButton.Size = new Size(80, 26);
        this.okButton.Text = "OK";
        // AboutForm
        this.AcceptButton = this.okButton;
        this.CancelButton = this.okButton;
        this.ClientSize = new Size(360, 108);
        this.Controls.Add(this.message);
        this.Controls.Add(this.okButton);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.StartPosition = FormStartPosition.CenterParent;
        this.Text = "About NativeForms";
        this.ApplyCultureResources();
        this.ResumeLayout(false);
    }
}
