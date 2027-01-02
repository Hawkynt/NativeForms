using System.Drawing;
using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests.Localization;

partial class LocalizedTestForm
{
    private Button saveButton = null!;
    private Label greeting = null!;

    private void InitializeComponent()
    {
        this.saveButton = new Button();
        this.greeting = new Label();
        this.SuspendLayout();
        // saveButton
        this.saveButton.Location = new Point(12, 40);
        this.saveButton.Size = new Size(75, 23);
        this.saveButton.Text = "Save";
        // greeting
        this.greeting.Location = new Point(12, 12);
        this.greeting.Text = "Hello";
        // LocalizedTestForm
        this.ClientSize = new Size(320, 120);
        this.Controls.Add(this.saveButton);
        this.Controls.Add(this.greeting);
        this.Text = "Settings";
        this.ApplyCultureResources();
        this.ResumeLayout(false);
    }
}
