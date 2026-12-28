namespace Snippets {
  partial class SnippetForm {
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing) {
      if (disposing && (components != null))
        components.Dispose();
      base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent() {
      this.components = new System.ComponentModel.Container();
      this.menuStrip1 = new System.Windows.Forms.MenuStrip();
      this.findToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.hintToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.exportToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
      this.fctb = new FastColoredTextBoxNS.FastColoredTextBox();
      this.documentMap1 = new FastColoredTextBoxNS.DocumentMap();
      this.menuStrip1.SuspendLayout();
      ((System.ComponentModel.ISupportInitialize)(this.fctb)).BeginInit();
      this.SuspendLayout();
      // 
      // menuStrip1
      // 
      this.menuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
      this.findToolStripMenuItem,
      this.hintToolStripMenuItem,
      this.exportToolStripMenuItem});
      this.menuStrip1.Location = new System.Drawing.Point(0, 0);
      this.menuStrip1.Name = "menuStrip1";
      this.menuStrip1.Size = new System.Drawing.Size(584, 24);
      this.menuStrip1.TabIndex = 0;
      // 
      // findToolStripMenuItem
      // 
      this.findToolStripMenuItem.Name = "findToolStripMenuItem";
      this.findToolStripMenuItem.Size = new System.Drawing.Size(42, 20);
      this.findToolStripMenuItem.Text = "&Find";
      this.findToolStripMenuItem.Click += new System.EventHandler(this.findToolStripMenuItem_Click);
      // 
      // hintToolStripMenuItem
      // 
      this.hintToolStripMenuItem.Name = "hintToolStripMenuItem";
      this.hintToolStripMenuItem.Size = new System.Drawing.Size(47, 20);
      this.hintToolStripMenuItem.Text = "&Hints";
      this.hintToolStripMenuItem.Click += new System.EventHandler(this.hintToolStripMenuItem_Click);
      // 
      // exportToolStripMenuItem
      // 
      this.exportToolStripMenuItem.Name = "exportToolStripMenuItem";
      this.exportToolStripMenuItem.Size = new System.Drawing.Size(88, 20);
      this.exportToolStripMenuItem.Text = "Copy as H&TML";
      this.exportToolStripMenuItem.Click += new System.EventHandler(this.exportToolStripMenuItem_Click);
      // 
      // fctb
      // 
      this.fctb.AutoCompleteBracketsList = new char[] {
        '(',
        ')',
        '{',
        '}',
        '[',
        ']',
        '\"',
        '\"',
        '\'',
        '\''};
      this.fctb.AutoScrollMinSize = new System.Drawing.Size(179, 70);
      this.fctb.BackBrush = null;
      this.fctb.CharHeight = 14;
      this.fctb.CharWidth = 8;
      this.fctb.CurrentLineColor = System.Drawing.Color.LightSteelBlue;
      this.fctb.Cursor = System.Windows.Forms.Cursors.IBeam;
      this.fctb.DisabledColor = System.Drawing.Color.FromArgb(((int)(((byte)(100)))), ((int)(((byte)(180)))), ((int)(((byte)(180)))), ((int)(((byte)(180)))));
      this.fctb.Dock = System.Windows.Forms.DockStyle.Fill;
      this.fctb.IsReplaceMode = false;
      this.fctb.LeftBracket = '(';
      this.fctb.Location = new System.Drawing.Point(0, 24);
      this.fctb.Name = "fctb";
      this.fctb.Paddings = new System.Windows.Forms.Padding(0);
      this.fctb.RightBracket = ')';
      this.fctb.SelectionColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(255)))));
      this.fctb.Size = new System.Drawing.Size(504, 337);
      this.fctb.TabIndex = 1;
      this.fctb.Text = "class Shop\r\n{\r\n  int Total = 0;  // TODO\r\n}\r\n";
      this.fctb.ToolTipDelay = 300;
      this.fctb.Zoom = 100;
      this.fctb.ToolTipNeeded += new System.EventHandler<FastColoredTextBoxNS.ToolTipNeededEventArgs>(this.fctb_ToolTipNeeded);
      this.fctb.TextChanged += new System.EventHandler<FastColoredTextBoxNS.TextChangedEventArgs>(this.fctb_TextChanged);
      this.fctb.KeyDown += new System.Windows.Forms.KeyEventHandler(this.fctb_KeyDown);
      // 
      // documentMap1
      // 
      this.documentMap1.Dock = System.Windows.Forms.DockStyle.Right;
      this.documentMap1.ForeColor = System.Drawing.Color.Maroon;
      this.documentMap1.Location = new System.Drawing.Point(504, 24);
      this.documentMap1.Name = "documentMap1";
      this.documentMap1.Size = new System.Drawing.Size(80, 337);
      this.documentMap1.TabIndex = 2;
      this.documentMap1.Target = this.fctb;
      this.documentMap1.Text = "documentMap1";
      // 
      // SnippetForm
      // 
      this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
      this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
      this.ClientSize = new System.Drawing.Size(584, 361);
      this.Controls.Add(this.fctb);
      this.Controls.Add(this.documentMap1);
      this.Controls.Add(this.menuStrip1);
      this.MainMenuStrip = this.menuStrip1;
      this.Name = "SnippetForm";
      this.Text = "Snippets";
      this.menuStrip1.ResumeLayout(false);
      this.menuStrip1.PerformLayout();
      ((System.ComponentModel.ISupportInitialize)(this.fctb)).EndInit();
      this.ResumeLayout(false);
      this.PerformLayout();
    }

    #endregion

    private System.Windows.Forms.MenuStrip menuStrip1;
    private System.Windows.Forms.ToolStripMenuItem findToolStripMenuItem;
    private System.Windows.Forms.ToolStripMenuItem hintToolStripMenuItem;
    private System.Windows.Forms.ToolStripMenuItem exportToolStripMenuItem;
    private FastColoredTextBoxNS.FastColoredTextBox fctb;
    private FastColoredTextBoxNS.DocumentMap documentMap1;
  }
}
