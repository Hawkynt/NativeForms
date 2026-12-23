using System;
using System.Windows.Forms;

namespace Editor
{
    /// <summary>A dialog with OK and Cancel along the bottom; derived dialogs add their fields.</summary>
    public partial class BaseForm : Form
    {
        public BaseForm()
        {
            InitializeComponent();
        }

        protected virtual bool Commit()
        {
            return true;
        }

        private void okButton_Click(object sender, EventArgs e)
        {
            if (!Commit())
                DialogResult = DialogResult.None;
        }
    }
}
