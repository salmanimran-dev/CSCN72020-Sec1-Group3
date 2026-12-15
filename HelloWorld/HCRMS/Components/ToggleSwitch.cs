using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Power switch from the Figma: 60 x 30, radius 15, teal when on, with a 22 px white thumb.
    // Clicking only asks for a change (ToggleRequested); the page sets Checked after the
    // controller confirms it, so the switch always shows the equipment's real state.
    internal class ToggleSwitch : Control
    {
        private bool isOn;

        public event EventHandler? ToggleRequested;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.CheckButton;
            Size = new Size(60, 30);
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get { return isOn; }
            set
            {
                isOn = value;
                AccessibleDescription = value ? "On" : "Off";
                Invalidate();
            }
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            if (Enabled)
                ToggleRequested?.Invoke(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && Enabled)
            {
                ToggleRequested?.Invoke(this, EventArgs.Empty);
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

            RectangleF track = new RectangleF(1, 1, Width - 3, Height - 3);
            Color trackColour = isOn ? Theme.Action : Theme.Track;
            if (!Enabled)
                trackColour = Theme.Tint(trackColour, 0.45);

            using (GraphicsPath path = Theme.RoundedRect(track, track.Height / 2))
            using (Brush brush = new SolidBrush(trackColour))
                g.FillPath(brush, path);

            // 22 px thumb, 4 px from the edge (Figma: thumb at x 32 when on)
            float thumb = track.Height * 22f / 30f;
            float inset = (track.Height - thumb) / 2;
            float x = isOn ? track.Right - inset - thumb : track.Left + inset;
            using (Brush white = new SolidBrush(Color.White))
                g.FillEllipse(white, x, track.Top + inset, thumb, thumb);

            if (Focused && ShowFocusCues)
            {
                using GraphicsPath ring = Theme.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), (Height - 1) / 2f);
                using Pen pen = new Pen(Theme.Navy, 1.5f) { DashStyle = DashStyle.Dot };
                g.DrawPath(pen, ring);
            }
        }
    }
}
