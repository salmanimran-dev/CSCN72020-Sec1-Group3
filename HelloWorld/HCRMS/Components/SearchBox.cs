using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Figma search field: canvas-filled rounded box with placeholder text
    internal class SearchBox : Panel
    {
        public TextBox Input { get; }

        public SearchBox(string placeholder)
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.Transparent;

            Input = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Canvas,
                ForeColor = Theme.Text,
                Font = Theme.Px(13),
                PlaceholderText = placeholder,
                AccessibleName = placeholder
            };
            Controls.Add(Input);
            Input.GotFocus += (_, _) => Invalidate();
            Input.LostFocus += (_, _) => Invalidate();

            // Sized after the text box exists, because resizing runs OnLayout
            Size = new Size(240, 36);
            Padding = new Padding(12, 0, 12, 0);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int pad = Theme.Scale(this, 12);
            Input.SetBounds(pad, (Height - Input.Height) / 2, Width - pad * 2, Input.Height);
        }

        protected override void OnClick(EventArgs e)
        {
            Input.Focus();
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Scale(this, 6));
            using Brush fill = new SolidBrush(Theme.Canvas);
            e.Graphics.FillPath(fill, path);
            if (Input.Focused)
            {
                using Pen focus = new Pen(Theme.Action, 1.5f);
                e.Graphics.DrawPath(focus, path);
            }
        }
    }
}
