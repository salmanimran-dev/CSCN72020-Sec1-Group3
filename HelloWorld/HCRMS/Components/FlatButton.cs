using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    public enum ButtonKind
    {
        Primary,    // Teal fill, white text (Apply, Save, Sign in)
        Secondary,  // Light grey fill, dark text (Clear filters, Restore defaults)
        Danger,     // Red fill, white text (Sign out in the confirmation)
        Link,       // Teal text only (Review, Details)
        Dark        // Dark fill on the navy sidebar (Sign out)
    }

    // Rounded button drawn to the Figma style. Works with the mouse and keyboard
    // (Tab, then Enter or Space) and shows a clear focus ring.
    internal class FlatButton : Control, IButtonControl
    {
        private ButtonKind kind;
        private bool hover;
        private bool pressed;

        public FlatButton(string text, ButtonKind kind = ButtonKind.Primary)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.StandardClick, true);
            Text = text;
            this.kind = kind;
            Font = Theme.Px(13, FontStyle.Bold);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = text;
            Size = new Size(92, 36);
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ButtonKind Kind
        {
            get { return kind; }
            set { kind = value; Invalidate(); }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public DialogResult DialogResult { get; set; }

        public void NotifyDefault(bool value) { }

        public void PerformClick()
        {
            if (Enabled)
                OnClick(EventArgs.Empty);
        }

        // Width that fits the text with the Figma padding
        public void FitToText(int minWidth = 0)
        {
            int textWidth = TextRenderer.MeasureText(Text, Font).Width;
            Width = Math.Max(minWidth, textWidth + Theme.Scale(this, kind == ButtonKind.Link ? 8 : 32));
        }

        protected override void OnTextChanged(EventArgs e) { AccessibleName = Text; Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                PerformClick();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill;
            Color text;
            switch (kind)
            {
                case ButtonKind.Primary:
                    fill = pressed || hover ? Theme.ActionHover : Theme.Action;
                    text = Color.White;
                    break;
                case ButtonKind.Danger:
                    fill = hover ? ControlPaint.Dark(Theme.Critical, 0.05f) : Theme.Critical;
                    text = Color.White;
                    break;
                case ButtonKind.Secondary:
                    fill = hover ? Theme.Track : Color.FromArgb(0xE8, 0xEE, 0xF2);
                    text = Theme.Text;
                    break;
                case ButtonKind.Dark:
                    fill = hover ? Color.FromArgb(0x0A, 0x1A, 0x29) : Color.FromArgb(0x10, 0x22, 0x33);
                    text = Color.White;
                    break;
                default:
                    fill = Color.Transparent;
                    text = hover ? Theme.ActionHover : Theme.Action;
                    break;
            }

            if (!Enabled)
            {
                fill = kind == ButtonKind.Link ? Color.Transparent : Theme.Track;
                text = Theme.MutedText;
            }

            RectangleF bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float radius = Theme.Scale(this, 7);

            if (fill != Color.Transparent)
            {
                using GraphicsPath path = Theme.RoundedRect(bounds, radius);
                using Brush brush = new SolidBrush(fill);
                g.FillPath(brush, path);
            }

            if (Focused && ShowFocusCues)
            {
                using GraphicsPath ring = Theme.RoundedRect(new RectangleF(1, 1, Width - 3, Height - 3), radius);
                Color ringColour = kind == ButtonKind.Link ? Theme.Action : kind == ButtonKind.Dark ? Color.White : Theme.Navy;
                using Pen focus = new Pen(ringColour, 2f) { DashStyle = DashStyle.Dot };
                g.DrawPath(focus, ring);
            }

            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                    (kind == ButtonKind.Link ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text, flags);
        }
    }
}
