using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Editor
{
    /// <summary>A bold label for the head of a dialog section.</summary>
    [ToolboxItem(true)]
    public class CaptionLabel : Label
    {
        private bool emphasized = true;

        [Category("Appearance")]
        [Description("Whether the caption is drawn in bold.")]
        [DefaultValue(true)]
        public bool Emphasized
        {
            get { return emphasized; }
            set
            {
                emphasized = value;
                Font = new Font(Font, value ? FontStyle.Bold : FontStyle.Regular);
            }
        }
    }
}
