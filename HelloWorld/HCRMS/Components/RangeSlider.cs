using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Figma slider: 6 px track (radius 3), teal selected part and a 16 px teal thumb.
    // Drag, click the track, or use Left / Right / Home / End on the keyboard.
    internal class RangeSlider : Control
    {
        private double value;
        private bool dragging;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double Minimum { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double Maximum { get; set; } = 100;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double Step { get; set; } = 1;

        public event EventHandler? ValueChanged;

        public RangeSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            Size = new Size(284, 20);
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double Value
        {
            get { return value; }
            set
            {
                double clamped = Math.Clamp(Math.Round(value / Step) * Step, Minimum, Maximum);
                if (Math.Abs(clamped - this.value) < 1e-9)
                    return;
                this.value = clamped;
                AccessibleDescription = clamped.ToString("0.#");
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetSilently(double newValue)
        {
            value = Math.Clamp(newValue, Minimum, Maximum);
            Invalidate();
        }

        private float ThumbSize => Theme.Scale(this, 16);

        private void SetFromMouse(int x)
        {
            float left = ThumbSize / 2;
            float width = Width - ThumbSize;
            double fraction = Math.Clamp((x - left) / width, 0, 1);
            Value = Minimum + fraction * (Maximum - Minimum);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (Enabled && e.Button == MouseButtons.Left)
            {
                dragging = true;
                SetFromMouse(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
                SetFromMouse(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            base.OnMouseUp(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Enabled)
                return;
            switch (e.KeyCode)
            {
                case Keys.Left or Keys.Down: Value -= Step; e.Handled = true; break;
                case Keys.Right or Keys.Up: Value += Step; e.Handled = true; break;
                case Keys.Home: Value = Minimum; e.Handled = true; break;
                case Keys.End: Value = Maximum; e.Handled = true; break;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float thumb = ThumbSize;
            float trackHeight = Theme.Scale(this, 6);
            float left = thumb / 2;
            float width = Width - thumb;
            float y = (Height - trackHeight) / 2;
            double fraction = Maximum > Minimum ? (value - Minimum) / (Maximum - Minimum) : 0;
            float x = left + (float)(fraction * width);
            Color teal = Enabled ? Theme.Action : Theme.MutedText;

            using (GraphicsPath track = Theme.RoundedRect(new RectangleF(left, y, width, trackHeight), trackHeight / 2))
            using (Brush brush = new SolidBrush(Theme.Track))
                g.FillPath(brush, track);

            if (x - left > 0.5f)
            {
                using GraphicsPath selected = Theme.RoundedRect(new RectangleF(left, y, x - left, trackHeight), trackHeight / 2);
                using Brush brush = new SolidBrush(teal);
                g.FillPath(brush, selected);
            }

            using (Brush thumbBrush = new SolidBrush(teal))
                g.FillEllipse(thumbBrush, x - thumb / 2, (Height - thumb) / 2, thumb, thumb);

            if (Focused && ShowFocusCues)
            {
                using Pen ring = new Pen(Theme.Navy, 1.5f) { DashStyle = DashStyle.Dot };
                g.DrawEllipse(ring, x - thumb / 2 - 3, (Height - thumb) / 2 - 3, thumb + 6, thumb + 6);
            }
        }
    }
}
