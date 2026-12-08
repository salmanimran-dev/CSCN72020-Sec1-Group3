using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Rounded option button; the selected one is filled with the primary colour.
    // Works with the keyboard too (Tab, then Enter or Space), with a visible focus ring.
    internal class PillButton : Control
    {
        private bool selected;
        private bool hover;

        // Set in code only, never saved by the Windows Forms designer
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        public PillButton(string text)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Text = text;
            Font = new Font(Theme.FontName, 9.75F);
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
            TabStop = true;
            Margin = new Padding(0, 0, 8, 8);
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = text;

            Size textSize = TextRenderer.MeasureText(text, Font);
            Size = new Size(textSize.Width + 28, textSize.Height + 14);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            Color fill = selected ? Theme.Primary : hover ? Theme.Hover : Theme.Surface;
            Color border = selected ? Theme.Primary : Theme.Border;
            Color text = selected ? Color.White : Theme.Text;

            RectangleF bounds = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Theme.RoundedRect(bounds, bounds.Height / 2))
            using (Brush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            // Keyboard focus ring (only after the keyboard is used)
            if (Focused && ShowFocusCues)
            {
                using GraphicsPath ring = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), (Height - 2) / 2f);
                using Pen focusPen = new Pen(Theme.Accent, 2f);
                g.DrawPath(focusPen, ring);
            }

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
