using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Small live trend line (no axes or labels) used inside cards and tiles, so a reading's
    // recent movement is visible at a glance. Missing readings break the line.
    internal class Sparkline : Control
    {
        private IReadOnlyList<double?> values = Array.Empty<double?>();

        // Line colour, usually the sensor's status colour
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color LineColour { get; set; } = Theme.Action;

        // Optional dashed reference line, for example the HVAC setpoint
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public double? Reference { get; set; }

        public Sparkline()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            AccessibleRole = AccessibleRole.Graphic;
        }

        public void SetValues(IReadOnlyList<double?> newValues)
        {
            values = newValues;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw(e.Graphics, new RectangleF(0, 0, Width, Height), values, LineColour, Reference, Theme.Scale(this, 1));
        }

        // Draws a trend line inside the bounds; also used by the dashboard sensor tiles.
        // px is one 96-dpi pixel at the current screen scaling.
        public static void Draw(Graphics g, RectangleF bounds, IReadOnlyList<double?> values, Color colour, double? reference, float px)
        {
            List<double> known = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
            if (known.Count < 2 || bounds.Width < 4 || bounds.Height < 4)
                return;

            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            double min = known.Min(), max = known.Max();
            if (reference.HasValue)
            {
                min = Math.Min(min, reference.Value);
                max = Math.Max(max, reference.Value);
            }
            // A minimum scale (5% of the value), so tiny wobbles on a steady reading look calm
            double minSpan = Math.Max(Math.Abs(max + min) / 2 * 0.05, 0.5);
            if (max - min < minSpan)
            {
                double centre = (max + min) / 2;
                min = centre - minSpan / 2;
                max = centre + minSpan / 2;
            }
            double pad = (max - min) * 0.15;
            min -= pad;
            max += pad;

            float dot = 3 * px;
            RectangleF area = RectangleF.Inflate(bounds, -dot, -dot);
            float X(int i) => area.Left + area.Width * i / Math.Max(values.Count - 1, 1);
            float Y(double v) => (float)(area.Bottom - (v - min) / (max - min) * area.Height);

            if (reference.HasValue)
            {
                using Pen dashed = new Pen(Theme.Tint(Theme.MutedText, 0.55), px) { DashStyle = DashStyle.Dash };
                float y = Y(reference.Value);
                g.DrawLine(dashed, area.Left, y, area.Right, y);
            }

            // Line segments (broken where a reading is missing), with a soft fill underneath
            using Pen pen = new Pen(colour, 2 * px) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            using Brush fill = new SolidBrush(Color.FromArgb(28, colour));
            List<PointF> segment = new List<PointF>();
            void Flush()
            {
                if (segment.Count >= 2)
                {
                    using GraphicsPath under = new GraphicsPath();
                    under.AddLines(segment.ToArray());
                    under.AddLine(segment[^1], new PointF(segment[^1].X, area.Bottom));
                    under.AddLine(new PointF(segment[^1].X, area.Bottom), new PointF(segment[0].X, area.Bottom));
                    under.CloseFigure();
                    g.FillPath(fill, under);
                    g.DrawLines(pen, segment.ToArray());
                }
                segment.Clear();
            }
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] is double v)
                    segment.Add(new PointF(X(i), Y(v)));
                else
                    Flush();
            }
            Flush();

            // Latest reading as a dot
            if (values[^1] is double last)
            {
                using Brush end = new SolidBrush(colour);
                g.FillEllipse(end, X(values.Count - 1) - dot, Y(last) - dot, dot * 2, dot * 2);
            }
            g.SmoothingMode = oldMode;
        }
    }
}
