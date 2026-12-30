namespace FastColoredTextBoxNS;

partial class GoToForm {
  /// <summary>
  /// Required designer variable.
  /// </summary>
  private IContainer components = null;

  /// <summary>
  /// Clean up any resources being used.
  /// </summary>
  /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
  private void DisposeImportedComponents(bool disposing) {
    if (disposing && (components != null)) {
      components.Dispose();
    }
  }


  /// <summary>
  /// Required method for Designer support - do not modify
  /// the contents of this method with the code editor.
  /// </summary>
  private void InitializeComponent() {
    this.label = new Label();
    this.tbLineNumber = new TextBox();
    this.btnOk = new Button();
    this.btnCancel = new Button();
    this.SuspendLayout();
    //
    // label
    //
    this.label.AutoSize = true;
    this.label.Location = new Point(12, 9);
    this.label.Name = "label";
    this.label.Size = new Size(96, 13);
    this.label.TabIndex = 0;
    this.label.Text = "Line Number (1/1):";
    //
    // tbLineNumber
    //
    this.tbLineNumber.MaxLength = 32767;
    this.tbLineNumber.Anchor = ((AnchorStyles)(((AnchorStyles.Top | AnchorStyles.Left)
    | AnchorStyles.Right)));
    this.tbLineNumber.Location = new Point(12, 29);
    this.tbLineNumber.Name = "tbLineNumber";
    this.tbLineNumber.Size = new Size(296, 20);
    this.tbLineNumber.TabIndex = 1;
    //
    // btnOk
    //
    this.btnOk.DialogResult = DialogResult.OK;
    this.btnOk.Location = new Point(152, 71);
    this.btnOk.Name = "btnOk";
    this.btnOk.Size = new Size(75, 23);
    this.btnOk.TabIndex = 2;
    this.btnOk.Text = "OK";
    this.btnOk.Click += this.btnOk_Click;
    //
    // btnCancel
    //
    this.btnCancel.DialogResult = DialogResult.Cancel;
    this.btnCancel.Location = new Point(233, 71);
    this.btnCancel.Name = "btnCancel";
    this.btnCancel.Size = new Size(75, 23);
    this.btnCancel.TabIndex = 3;
    this.btnCancel.Text = "Cancel";
    this.btnCancel.Click += this.btnCancel_Click;
    //
    // GoToForm
    //
    this.AcceptButton = this.btnOk;
    this.AutoScaleDimensions = new SizeF(6F, 13F);
    this.AutoScaleMode = AutoScaleMode.Font;
    this.CancelButton = this.btnCancel;
    this.ClientSize = new Size(320, 106);
    this.Controls.Add(this.btnCancel);
    this.Controls.Add(this.btnOk);
    this.Controls.Add(this.tbLineNumber);
    this.Controls.Add(this.label);
    this.FormBorderStyle = FormBorderStyle.FixedToolWindow;
    this.MaximizeBox = false;
    this.MinimizeBox = false;
    this.Name = "GoToForm";
    this.ShowIcon = false;
    this.ShowInTaskbar = false;
    this.SizeGripStyle = SizeGripStyle.Hide;
    this.StartPosition = FormStartPosition.CenterParent;
    this.Text = "Go To Line";
    this.TopMost = true;
    this.Font = new Font("Microsoft Sans Serif", 8.25F, FontStyle.Regular);
    this.ResumeLayout(false);
    this.PerformLayout();

    this.FormClosed += (_, _) => this.DisposeImportedComponents(true);
  }


  private Label label;
  private TextBox tbLineNumber;
  private Button btnOk;
  private Button btnCancel;
}
