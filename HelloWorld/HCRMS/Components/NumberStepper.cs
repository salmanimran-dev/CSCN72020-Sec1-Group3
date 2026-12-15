using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Figma numeric control: 180 x 38, radius 6, canvas fill, with minus, the value and plus.
    // Keyboard: Up / Down (or + / -) change the value by one step.
    internal class NumberStepper : Control
    {
        private double value;
        private bool hoverMinus;
        private bool hoverPlus;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double Minimum { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double Maximum { get; set; } = 100;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double Step { get; set; } = 1;

        // How the value is written, for example 22.0 °C or 60 %
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<double, string> Format { get; set; } = v => v.ToString("0");

        public event EventHandler? ValueChanged;

        public NumberStepper()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.Px(15, FontStyle.Bold);
            TabStop = true;
            AccessibleRole = AccessibleRole.SpinButton;
            Size = new Size(180, 38);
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
                AccessibleName = Format(clamped);
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // Sets the value without raising ValueChanged (used when the page shows the real state)
        public void SetSilently(double newValue)
        {
            value = Math.Clamp(newValue, Minimum, Maximum);
            AccessibleName = Format(value);
            Invalidate();
        }

        private int ButtonWidth => Theme.Scale(this, 34);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool minus = e.X < ButtonWidth;
            bool plus = e.X > Width - ButtonWidth;
            if (minus != hoverMinus || plus != hoverPlus)
            {
                hoverMinus = minus;
                hoverPlus = plus;
                Cursor = minus || plus ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverMinus = hoverPlus = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (!Enabled)
                return;
            if (e.X < ButtonWidth)
                Value -= Step;
            else if (e.X > Width - ButtonWidth)
                Value += Step;
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Enabled)
                return;
            if (e.KeyCode is Keys.Up or Keys.Add or Keys.Oemplus)
            {
                Value += Step;
                e.Handled = true;
            }
            else if (e.KeyCode is Keys.Down or Keys.Subtract or Keys.OemMinus)
            {
                Value -= Step;
                e.Handled = true;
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

            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(box, Theme.Scale(this, 6)))
            using (Brush fill = new SolidBrush(Theme.Canvas))
            {
                g.FillPath(fill, path);
                if (Focused && ShowFocusCues)
                {
                    using Pen focus = new Pen(Theme.Action, 1.5f);
                    g.DrawPath(focus, path);
                }
            }

            Color ink = Enabled ? Theme.Text : Theme.MutedText;
            const TextFormatFlags centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;

            TextRenderer.DrawText(g, "–", Font, new Rectangle(0, 0, ButtonWidth, Height),
                hoverMinus && Enabled ? Theme.Action : ink, centre);
            TextRenderer.DrawText(g, "+", Font, new Rectangle(Width - ButtonWidth, 0, ButtonWidth, Height),
                hoverPlus && Enabled ? Theme.Action : ink, centre);
            TextRenderer.DrawText(g, Format(value), Font,
                new Rectangle(ButtonWidth, 0, Width - ButtonWidth * 2, Height), ink, centre);
        }
    }
}
