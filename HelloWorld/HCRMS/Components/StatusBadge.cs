using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Small tinted label with the status text, for example "NORMAL"
    internal class StatusBadge : Control
    {
        private string status = "Normal";

        // Set in code only, never saved by the Windows Forms designer
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Status
        {
            get { return status; }
            set
            {
                status = value;
                Text = Theme.BadgeText(value);
                Size textSize = TextRenderer.MeasureText(Text, Font);
                Size = new Size(textSize.Width + 16, textSize.Height + 6);
                Invalidate();
            }
        }

        public StatusBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint, true);
            Font = new Font(Theme.FontName, 8.25F, FontStyle.Bold);
            BackColor = Theme.Surface;
            Margin = new Padding(0, 6, 0, 0);
            Status = "Normal";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            using GraphicsPath path = Theme.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), (Height - 1) / 2f);
            using Brush brush = new SolidBrush(Theme.Tint(Theme.ForStatus(status)));
            g.FillPath(brush, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Theme.ForStatus(status),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
