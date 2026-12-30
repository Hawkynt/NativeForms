namespace FastColoredTextBoxNS;

partial class ReplaceForm {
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
    this.btClose = new Button();
    this.btFindNext = new Button();
    this.tbFind = new TextBox();
    this.cbRegex = new CheckBox();
    this.cbMatchCase = new CheckBox();
    this.label1 = new Label();
    this.cbWholeWord = new CheckBox();
    this.btReplace = new Button();
    this.btReplaceAll = new Button();
    this.label2 = new Label();
    this.tbReplace = new TextBox();
    this.SuspendLayout();
    //
    // btClose
    //
    this.btClose.Location = new Point(273, 153);
    this.btClose.Name = "btClose";
    this.btClose.Size = new Size(75, 23);
    this.btClose.TabIndex = 8;
    this.btClose.Text = "Close";
    this.btClose.Click += this.btClose_Click;
    //
    // btFindNext
    //
    this.btFindNext.Location = new Point(111, 124);
    this.btFindNext.Name = "btFindNext";
    this.btFindNext.Size = new Size(75, 23);
    this.btFindNext.TabIndex = 5;
    this.btFindNext.Text = "Find next";
    this.btFindNext.Click += this.btFindNext_Click;
    //
    // tbFind
    //
    this.tbFind.MaxLength = 32767;
    this.tbFind.Location = new Point(62, 12);
    this.tbFind.Name = "tbFind";
    this.tbFind.Size = new Size(286, 20);
    this.tbFind.TabIndex = 0;
    this.tbFind.TextChanged += this.cbMatchCase_CheckedChanged;
    this.tbFind.KeyPress += this.tbFind_KeyPress;
    //
    // cbRegex
    //
    this.cbRegex.AutoSize = true;
    this.cbRegex.Location = new Point(273, 38);
    this.cbRegex.Name = "cbRegex";
    this.cbRegex.Size = new Size(57, 17);
    this.cbRegex.TabIndex = 3;
    this.cbRegex.Text = "Regex";
    this.cbRegex.CheckedChanged += this.cbMatchCase_CheckedChanged;
    //
    // cbMatchCase
    //
    this.cbMatchCase.AutoSize = true;
    this.cbMatchCase.Location = new Point(66, 38);
    this.cbMatchCase.Name = "cbMatchCase";
    this.cbMatchCase.Size = new Size(82, 17);
    this.cbMatchCase.TabIndex = 1;
    this.cbMatchCase.Text = "Match case";
    this.cbMatchCase.CheckedChanged += this.cbMatchCase_CheckedChanged;
    //
    // label1
    //
    this.label1.AutoSize = true;
    this.label1.Location = new Point(23, 14);
    this.label1.Name = "label1";
    this.label1.Size = new Size(33, 13);
    this.label1.TabIndex = 5;
    this.label1.Text = "Find: ";
    //
    // cbWholeWord
    //
    this.cbWholeWord.AutoSize = true;
    this.cbWholeWord.Location = new Point(154, 38);
    this.cbWholeWord.Name = "cbWholeWord";
    this.cbWholeWord.Size = new Size(113, 17);
    this.cbWholeWord.TabIndex = 2;
    this.cbWholeWord.Text = "Match whole word";
    this.cbWholeWord.CheckedChanged += this.cbMatchCase_CheckedChanged;
    //
    // btReplace
    //
    this.btReplace.Location = new Point(192, 124);
    this.btReplace.Name = "btReplace";
    this.btReplace.Size = new Size(75, 23);
    this.btReplace.TabIndex = 6;
    this.btReplace.Text = "Replace";
    this.btReplace.Click += this.btReplace_Click;
    //
    // btReplaceAll
    //
    this.btReplaceAll.Location = new Point(273, 124);
    this.btReplaceAll.Name = "btReplaceAll";
    this.btReplaceAll.Size = new Size(75, 23);
    this.btReplaceAll.TabIndex = 7;
    this.btReplaceAll.Text = "Replace all";
    this.btReplaceAll.Click += this.btReplaceAll_Click;
    //
    // label2
    //
    this.label2.AutoSize = true;
    this.label2.Location = new Point(6, 81);
    this.label2.Name = "label2";
    this.label2.Size = new Size(50, 13);
    this.label2.TabIndex = 9;
    this.label2.Text = "Replace:";
    //
    // tbReplace
    //
    this.tbReplace.MaxLength = 32767;
    this.tbReplace.Location = new Point(62, 78);
    this.tbReplace.Name = "tbReplace";
    this.tbReplace.Size = new Size(286, 20);
    this.tbReplace.TabIndex = 0;
    this.tbReplace.TextChanged += this.cbMatchCase_CheckedChanged;
    this.tbReplace.KeyPress += this.tbFind_KeyPress;
    //
    // ReplaceForm
    //
    this.AutoScaleDimensions = new SizeF(6F, 13F);
    this.AutoScaleMode = AutoScaleMode.Font;
    this.ClientSize = new Size(360, 191);
    this.Controls.Add(this.tbFind);
    this.Controls.Add(this.label2);
    this.Controls.Add(this.tbReplace);
    this.Controls.Add(this.btReplaceAll);
    this.Controls.Add(this.btReplace);
    this.Controls.Add(this.cbWholeWord);
    this.Controls.Add(this.label1);
    this.Controls.Add(this.cbMatchCase);
    this.Controls.Add(this.cbRegex);
    this.Controls.Add(this.btFindNext);
    this.Controls.Add(this.btClose);
    this.FormBorderStyle = FormBorderStyle.FixedToolWindow;
    this.Name = "ReplaceForm";
    this.ShowIcon = false;
    this.ShowInTaskbar = false;
    this.StartPosition = FormStartPosition.CenterScreen;
    this.Text = "Find and replace";
    this.TopMost = true;
    this.FormClosing += this.ReplaceForm_FormClosing;
    this.Font = new Font("Microsoft Sans Serif", 8.25F, FontStyle.Regular);
    this.ResumeLayout(false);
    this.PerformLayout();

    this.FormClosed += (_, _) => this.DisposeImportedComponents(true);
  }


  private Button btClose;
  private Button btFindNext;
  private CheckBox cbRegex;
  private CheckBox cbMatchCase;
  private Label label1;
  private CheckBox cbWholeWord;
  private Button btReplace;
  private Button btReplaceAll;
  private Label label2;
  public TextBox tbFind;
  public TextBox tbReplace;
}
