namespace Editor
{
    partial class EditForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.caption = new Editor.CaptionLabel();
            this.nameBox = new System.Windows.Forms.TextBox();
            this.SuspendLayout();
            //
            // okButton
            //
            this.okButton.Text = "&Save";
            //
            // cancelButton
            //
            this.cancelButton.Text = "&Discard";
            //
            // caption
            //
            this.caption.AutoSize = true;
            this.caption.Location = new System.Drawing.Point(12, 12);
            this.caption.Name = "caption";
            this.caption.Size = new System.Drawing.Size(39, 15);
            this.caption.TabIndex = 1;
            this.caption.Text = "Name";
            //
            // nameBox
            //
            this.nameBox.Location = new System.Drawing.Point(12, 36);
            this.nameBox.Name = "nameBox";
            this.nameBox.Size = new System.Drawing.Size(310, 23);
            this.nameBox.TabIndex = 2;
            //
            // EditForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.ClientSize = new System.Drawing.Size(334, 161);
            this.Controls.Add(this.nameBox);
            this.Controls.Add(this.caption);
            this.Name = "EditForm";
            this.Text = "Edit name";
            this.Load += new System.EventHandler(this.EditForm_Load);
            this.Controls.SetChildIndex(this.caption, 0);
            this.Controls.SetChildIndex(this.nameBox, 0);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private Editor.CaptionLabel caption;
        private System.Windows.Forms.TextBox nameBox;
    }
}
