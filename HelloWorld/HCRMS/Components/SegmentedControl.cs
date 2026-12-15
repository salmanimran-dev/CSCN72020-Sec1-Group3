using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Figma tab switch ("Event log | Command log", "5 min | 1 hour | 24 hours"):
    // a light track with the selected option filled teal. Left / Right move between options.
    internal class SegmentedControl : Control
    {
        private readonly string[] options;
        private int selectedIndex;
        private int hoverIndex = -1;

        public event EventHandler? SelectedIndexChanged;

        public SegmentedControl(params string[] options)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            this.options = options;
            BackColor = Color.Transparent;
            Font = Theme.Px(13, FontStyle.Bold);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PageTabList;
            Size = new Size(options.Length * 120, 34);
        }

        // Track colour; transparent for the page tabs that sit on a light bar
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color TrackColour { get; set; } = Theme.Canvas;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                int index = Math.Clamp(value, 0, options.Length - 1);
                if (index == selectedIndex)
                    return;
                selectedIndex = index;
                AccessibleName = options[index];
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // Each option is as wide as its text plus padding, or the widths are equal
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SegmentWidth { get; set; }

        private RectangleF Segment(int i)
        {
            float pad = Theme.Scale(this, 3);
            float width = SegmentWidth > 0 ? Theme.Scale(this, SegmentWidth) : (Width - pad * 2) / options.Length;
            return new RectangleF(pad + i * width, pad, width, Height - pad * 2);
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < options.Length; i++)
            {
                if (Segment(i).Contains(p))
                    return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int index = HitTest(e.Location);
            if (index != hoverIndex)
            {
                hoverIndex = index;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int index = HitTest(e.Location);
            if (index >= 0 && Enabled)
                SelectedIndex = index;
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) { SelectedIndex = selectedIndex - 1; e.Handled = true; }
            if (e.KeyCode == Keys.Right) { SelectedIndex = selectedIndex + 1; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float radius = Theme.Scale(this, 7);

            if (TrackColour != Color.Transparent)
            {
                using GraphicsPath track = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), radius);
                using Brush brush = new SolidBrush(TrackColour);
                g.FillPath(brush, track);
            }

            for (int i = 0; i < options.Length; i++)
            {
                RectangleF segment = Segment(i);
                bool selected = i == selectedIndex;

                if (selected || i == hoverIndex)
                {
                    using GraphicsPath path = Theme.RoundedRect(segment, radius - 1);
                    using Brush fill = new SolidBrush(selected ? Theme.Action : Theme.Hover);
                    g.FillPath(fill, path);
                }

                if (selected && Focused && ShowFocusCues)
                {
                    using GraphicsPath ring = Theme.RoundedRect(RectangleF.Inflate(segment, 1, 1), radius);
                    using Pen pen = new Pen(Theme.Navy, 1.5f) { DashStyle = DashStyle.Dot };
                    g.DrawPath(pen, ring);
                }

                TextRenderer.DrawText(g, options[i], Font, Rectangle.Round(segment),
                    selected ? Color.White : Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }
}
