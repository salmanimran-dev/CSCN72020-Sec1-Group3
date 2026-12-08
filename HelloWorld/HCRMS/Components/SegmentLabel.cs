namespace HCRMS
{
    // UI redesign - one line of text made of coloured parts, for example
    // "Room Status: NORMAL" with NORMAL in green. Screen readers get the whole line.
    internal class SegmentLabel : Control
    {
        private (string Text, Color Colour, bool Bold)[] segments = Array.Empty<(string, Color, bool)>();

        public SegmentLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Font = Theme.Font(10F);
            AccessibleRole = AccessibleRole.StaticText;
        }

        public void SetSegments(params (string Text, Color Colour, bool Bold)[] parts)
        {
            segments = parts;
            AccessibleName = string.Concat(parts.Select(p => p.Text));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                          TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            using Font bold = new Font(Font, FontStyle.Bold);
            int x = 0;

            foreach (var part in segments)
            {
                Font font = part.Bold ? bold : Font;
                Size size = TextRenderer.MeasureText(g, part.Text, font, Size.Empty, flags);
                TextRenderer.DrawText(g, part.Text, font, new Rectangle(x, 0, size.Width + 2, Height), part.Colour, flags);
                x += size.Width;
            }
        }
    }
}
