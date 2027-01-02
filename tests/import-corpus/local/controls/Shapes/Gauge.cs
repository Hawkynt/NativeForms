using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Shapes
{
    /// <summary>A horizontal bar showing a value between zero and a maximum.</summary>
    [DefaultEvent("ValueChanged")]
    [DefaultProperty("Value")]
    public class Gauge : Control
    {
        private int value;
        private int maximum = 100;
        private Rectangle bar;

        public Gauge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        [Category("Behavior")]
        [Description("Raised when Value changes.")]
        public event EventHandler ValueChanged;

        [Category("Behavior")]
        [Description("The value the bar shows.")]
        [DefaultValue(0)]
        public int Value
        {
            get { return value; }
            set
            {
                if (this.value == value)
                    return;
                this.value = Math.Max(0, Math.Min(maximum, value));
                UpdateBar();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        [Category("Behavior")]
        [DefaultValue(100)]
        public int Maximum
        {
            get { return maximum; }
            set { maximum = Math.Max(1, value); UpdateBar(); }
        }

        protected override Size DefaultSize
        {
            get { return new Size(120, 16); }
        }

        private void UpdateBar()
        {
            bar = new Rectangle(0, 0, Width * value / maximum, Height);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateBar();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            UpdateBar();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateBar();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var fill = new SolidBrush(ForeColor))
                e.Graphics.FillRectangle(fill, bar);
            base.OnPaint(e);
        }
    }
}
