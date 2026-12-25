namespace AddressBook
{
    partial class AddressBox
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.streetLabel = new System.Windows.Forms.Label();
            this.streetBox = new System.Windows.Forms.TextBox();
            this.cityLabel = new System.Windows.Forms.Label();
            this.cityBox = new System.Windows.Forms.TextBox();
            this.postcodeBox = new System.Windows.Forms.TextBox();
            this.SuspendLayout();
            //
            // streetLabel
            //
            this.streetLabel.AutoSize = true;
            this.streetLabel.Location = new System.Drawing.Point(3, 6);
            this.streetLabel.Name = "streetLabel";
            this.streetLabel.Size = new System.Drawing.Size(40, 15);
            this.streetLabel.TabIndex = 0;
            this.streetLabel.Text = "Street";
            //
            // streetBox
            //
            this.streetBox.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) | System.Windows.Forms.AnchorStyles.Right)));
            this.streetBox.Location = new System.Drawing.Point(60, 3);
            this.streetBox.Name = "streetBox";
            this.streetBox.Size = new System.Drawing.Size(237, 23);
            this.streetBox.TabIndex = 1;
            this.streetBox.TextChanged += new System.EventHandler(this.Part_TextChanged);
            //
            // cityLabel
            //
            this.cityLabel.AutoSize = true;
            this.cityLabel.Location = new System.Drawing.Point(3, 35);
            this.cityLabel.Name = "cityLabel";
            this.cityLabel.Size = new System.Drawing.Size(28, 15);
            this.cityLabel.TabIndex = 2;
            this.cityLabel.Text = "City";
            //
            // postcodeBox
            //
            this.postcodeBox.Location = new System.Drawing.Point(60, 32);
            this.postcodeBox.Name = "postcodeBox";
            this.postcodeBox.Size = new System.Drawing.Size(70, 23);
            this.postcodeBox.TabIndex = 3;
            this.postcodeBox.TextChanged += new System.EventHandler(this.Part_TextChanged);
            //
            // cityBox
            //
            this.cityBox.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) | System.Windows.Forms.AnchorStyles.Right)));
            this.cityBox.Location = new System.Drawing.Point(136, 32);
            this.cityBox.Name = "cityBox";
            this.cityBox.Size = new System.Drawing.Size(161, 23);
            this.cityBox.TabIndex = 4;
            this.cityBox.TextChanged += new System.EventHandler(this.Part_TextChanged);
            //
            // AddressBox
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.cityBox);
            this.Controls.Add(this.postcodeBox);
            this.Controls.Add(this.cityLabel);
            this.Controls.Add(this.streetBox);
            this.Controls.Add(this.streetLabel);
            this.Name = "AddressBox";
            this.Size = new System.Drawing.Size(300, 60);
            this.Load += new System.EventHandler(this.AddressBox_Load);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label streetLabel;
        private System.Windows.Forms.TextBox streetBox;
        private System.Windows.Forms.Label cityLabel;
        private System.Windows.Forms.TextBox cityBox;
        private System.Windows.Forms.TextBox postcodeBox;
    }
}
