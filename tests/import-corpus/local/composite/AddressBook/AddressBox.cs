using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace AddressBook
{
    /// <summary>Street, city and postcode as one control.</summary>
    [DefaultEvent("AddressChanged")]
    [DefaultProperty("Street")]
    public partial class AddressBox : UserControl
    {
        public AddressBox()
        {
            InitializeComponent();
        }

        [Category("Action")]
        [Description("Raised when any part of the address changes.")]
        public event EventHandler AddressChanged;

        [Category("Data")]
        [Description("The street and house number.")]
        [DefaultValue("")]
        public string Street
        {
            get { return streetBox.Text; }
            set { streetBox.Text = value; }
        }

        [Category("Data")]
        [Description("The city.")]
        [DefaultValue("")]
        public string City
        {
            get { return cityBox.Text; }
            set { cityBox.Text = value; }
        }

        [Category("Data")]
        [DefaultValue("")]
        public string Postcode
        {
            get { return postcodeBox.Text; }
            set { postcodeBox.Text = value; }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsComplete
        {
            get { return Street.Length > 0 && City.Length > 0 && Postcode.Length > 0; }
        }

        private void AddressBox_Load(object sender, EventArgs e)
        {
            streetBox.Focus();
        }

        private void Part_TextChanged(object sender, EventArgs e)
        {
            AddressChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
