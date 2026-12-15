using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // White card with 12 px rounded corners and a thin border, on the canvas colour
    internal class CardPanel : Panel
    {
        private Color fillColour = Theme.Surface;
        private Color borderColour = Theme.Border;

        public CardPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Canvas;
            Padding = new Padding(Theme.CardPadding);
        }

        // Card colour (white unless a card is highlighted)
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color Fill
        {
            get { return fillColour; }
            set { fillColour = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColour
        {
            get { return borderColour; }
            set { borderColour = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            float radius = Theme.Scale(this, Theme.CardRadius);
            using GraphicsPath path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), radius);
            using Brush fill = new SolidBrush(fillColour);
            using Pen border = new Pen(borderColour);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
        }
    }
}
