namespace AddressBook
{
    partial class MainForm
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
            this.home = new AddressBook.AddressBox();
            this.saveButton = new System.Windows.Forms.Button();
            this.SuspendLayout();
            //
            // home
            //
            this.home.City = "Springfield";
            this.home.Location = new System.Drawing.Point(12, 12);
            this.home.Name = "home";
            this.home.Size = new System.Drawing.Size(300, 60);
            this.home.Street = "742 Evergreen Terrace";
            this.home.TabIndex = 0;
            this.home.AddressChanged += new System.EventHandler(this.home_AddressChanged);
            //
            // saveButton
            //
            this.saveButton.Enabled = false;
            this.saveButton.Location = new System.Drawing.Point(237, 78);
            this.saveButton.Name = "saveButton";
            this.saveButton.Size = new System.Drawing.Size(75, 23);
            this.saveButton.TabIndex = 1;
            this.saveButton.Text = "Save";
            this.saveButton.UseVisualStyleBackColor = true;
            //
            // MainForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(324, 113);
            this.Controls.Add(this.saveButton);
            this.Controls.Add(this.home);
            this.Name = "MainForm";
            this.Text = "Address";
            this.ResumeLayout(false);

        }

        #endregion

        private AddressBook.AddressBox home;
        private System.Windows.Forms.Button saveButton;
    }
}
