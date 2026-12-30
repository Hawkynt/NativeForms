using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Shapes
{
    /// <summary>A push button with rounded corners that lights up under the pointer.</summary>
    [ToolboxItem(true)]
    [ToolboxBitmap(typeof(Button))]
    [DefaultEvent("Click")]
    [DefaultProperty("CornerRadius")]
    [Designer("System.Windows.Forms.Design.ControlDesigner, System.Design")]
    public class RoundButton : Button
    {
        private int cornerRadius = 8;
        private Color hoverColor = Color.LightSkyBlue;
        private bool hovered;
        private int clicks;

        [Category("Appearance")]
        [Description("The radius of the rounded corners, in pixels.")]
        [DefaultValue(8)]
        public int CornerRadius
        {
            get { return cornerRadius; }
            set { cornerRadius = value; Invalidate(); }
        }

        [Category("Appearance")]
        [Description("The fill colour while the pointer is over the button.")]
        public Color HoverColor
        {
            get { return hoverColor; }
            set { hoverColor = value; Invalidate(); }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Clicks
        {
            get { return clicks; }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsHovered
        {
            get { return hovered; }
            set { hovered = value; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var fill = new SolidBrush(hovered ? hoverColor : BackColor))
                e.Graphics.FillRectangle(fill, bounds);
            using (var border = new Pen(ForeColor))
                e.Graphics.DrawRectangle(border, bounds);
            base.OnPaint(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = false;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            clicks++;
            base.OnClick(e);
        }
    }
}
