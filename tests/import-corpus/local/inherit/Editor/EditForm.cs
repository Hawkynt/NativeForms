using System;
using System.Windows.Forms;

namespace Editor
{
    public partial class EditForm : BaseForm
    {
        public EditForm()
        {
            InitializeComponent();
        }

        protected override bool Commit()
        {
            return nameBox.Text.Trim().Length > 0;
        }

        private void EditForm_Load(object sender, EventArgs e)
        {
            nameBox.Focus();
        }
    }
}
