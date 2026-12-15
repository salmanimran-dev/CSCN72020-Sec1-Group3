using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Round avatar with the role's initial (N, H or A), as in the Figma session chips
    internal class Avatar : Control
    {
        private string initial = "N";

        public Avatar(int size = 32)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(size, size);
            Font = Theme.Px(size * 0.42f, FontStyle.Bold);
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Initial
        {
            get { return initial; }
            set { initial = value; Invalidate(); }
        }

        // Darker style for the navy sidebar
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool OnDark { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using Brush fill = new SolidBrush(OnDark ? Theme.ActionTint : Theme.ActionTint);
            g.FillEllipse(fill, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(g, initial, Font, ClientRectangle, Theme.Action,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
