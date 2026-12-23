using System;
using System.Windows.Forms;

namespace AddressBook
{
    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
        }

        private void home_AddressChanged(object sender, EventArgs e)
        {
            saveButton.Enabled = home.IsComplete;
        }
    }
}
