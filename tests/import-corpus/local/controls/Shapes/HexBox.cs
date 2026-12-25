using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;

namespace Shapes
{
    /// <summary>A text box that only accepts hexadecimal digits.</summary>
    [DefaultProperty("Value")]
    [DefaultEvent("ValueChanged")]
    public class HexBox : TextBox
    {
        private const int WM_PASTE = 0x0302;
        private const int ES_UPPERCASE = 0x0008;

        public event EventHandler ValueChanged;

        [Category("Data")]
        [Description("The number the text stands for.")]
        [DefaultValue(0)]
        public int Value
        {
            get { return int.TryParse(Text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value) ? value : 0; }
            set { Text = value.ToString("X", CultureInfo.InvariantCulture); }
        }

        [Category("Appearance")]
        [Localizable(true)]
        [Description("The text shown before the digits.")]
        [Editor("System.ComponentModel.Design.MultilineStringEditor, System.Design", "System.Drawing.Design.UITypeEditor, System.Drawing")]
        public string Prefix { get; set; } = "0x";

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.Style |= ES_UPPERCASE;
                return parameters;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_PASTE)
                return;
            base.WndProc(ref m);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !Uri.IsHexDigit(e.KeyChar))
                e.Handled = true;
            base.OnKeyPress(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
