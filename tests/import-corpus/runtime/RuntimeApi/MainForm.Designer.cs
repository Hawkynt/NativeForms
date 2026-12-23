namespace RuntimeApi {
  partial class MainForm {
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing) {
      if (disposing && (components != null))
        components.Dispose();
      base.Dispose(disposing);
    }

    private void InitializeComponent() {
      this.components = new System.ComponentModel.Container();
      this.buttonSave = new System.Windows.Forms.Button();
      this.buttonCopy = new System.Windows.Forms.Button();
      this.labelStatus = new System.Windows.Forms.Label();
      this.textBoxInput = new System.Windows.Forms.TextBox();
      this.panelCanvas = new System.Windows.Forms.Panel();
      this.timerClock = new System.Windows.Forms.Timer(this.components);
      this.toolTipMain = new System.Windows.Forms.ToolTip(this.components);
      this.SuspendLayout();
      //
      // buttonSave
      //
      this.buttonSave.Location = new System.Drawing.Point(12, 12);
      this.buttonSave.Name = "buttonSave";
      this.buttonSave.Size = new System.Drawing.Size(75, 23);
      this.buttonSave.TabIndex = 0;
      this.buttonSave.Text = "&Save";
      this.buttonSave.Click += new System.EventHandler(this.buttonSave_Click);
      //
      // buttonCopy
      //
      this.buttonCopy.Location = new System.Drawing.Point(93, 12);
      this.buttonCopy.Name = "buttonCopy";
      this.buttonCopy.Size = new System.Drawing.Size(75, 23);
      this.buttonCopy.TabIndex = 1;
      this.buttonCopy.Text = "&Copy";
      this.buttonCopy.Click += new System.EventHandler(this.buttonCopy_Click);
      //
      // labelStatus
      //
      this.labelStatus.AutoSize = true;
      this.labelStatus.Location = new System.Drawing.Point(12, 46);
      this.labelStatus.Name = "labelStatus";
      this.labelStatus.Size = new System.Drawing.Size(38, 15);
      this.labelStatus.TabIndex = 2;
      this.labelStatus.Text = "Ready";
      //
      // textBoxInput
      //
      this.textBoxInput.Location = new System.Drawing.Point(12, 70);
      this.textBoxInput.Name = "textBoxInput";
      this.textBoxInput.Size = new System.Drawing.Size(260, 23);
      this.textBoxInput.TabIndex = 3;
      this.textBoxInput.KeyDown += new System.Windows.Forms.KeyEventHandler(this.textBoxInput_KeyDown);
      //
      // panelCanvas
      //
      this.panelCanvas.Location = new System.Drawing.Point(12, 100);
      this.panelCanvas.Name = "panelCanvas";
      this.panelCanvas.Size = new System.Drawing.Size(260, 120);
      this.panelCanvas.TabIndex = 4;
      this.panelCanvas.MouseDown += new System.Windows.Forms.MouseEventHandler(this.panelCanvas_MouseDown);
      //
      // timerClock
      //
      this.timerClock.Interval = 1000;
      this.timerClock.Tick += new System.EventHandler(this.timerClock_Tick);
      //
      // MainForm
      //
      this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
      this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
      this.ClientSize = new System.Drawing.Size(284, 231);
      this.Controls.Add(this.panelCanvas);
      this.Controls.Add(this.textBoxInput);
      this.Controls.Add(this.labelStatus);
      this.Controls.Add(this.buttonCopy);
      this.Controls.Add(this.buttonSave);
      this.Name = "MainForm";
      this.Text = "Runtime API";
      this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.MainForm_FormClosing);
      this.Load += new System.EventHandler(this.MainForm_Load);
      this.ResumeLayout(false);
      this.PerformLayout();
    }

    private System.Windows.Forms.Button buttonSave;
    private System.Windows.Forms.Button buttonCopy;
    private System.Windows.Forms.Label labelStatus;
    private System.Windows.Forms.TextBox textBoxInput;
    private System.Windows.Forms.Panel panelCanvas;
    private System.Windows.Forms.Timer timerClock;
    private System.Windows.Forms.ToolTip toolTipMain;
  }
}
