using System.Drawing.Drawing2D;
using HCRMS.Data;

namespace HCRMS
{
    // One dashed limit line on the trend graph, such as the warning or critical limit.
    // Zone shades the danger side of a critical limit: 1 above it, -1 below it, 0 none.
    internal readonly struct LimitLine
    {
        public double Value { get; }
        public Color Colour { get; }
        public string Label { get; }
        public int Zone { get; }

        public LimitLine(double value, Color colour, string label, int zone)
        {
            Value = value;
            Colour = colour;
            Label = label;
            Zone = zone;
        }
    }

    // P19 - Trend graph for the Historical Data page (FR-06)
    // Draws one sensor's saved readings over time, with its warning and critical limits.
    // Failed readings and gaps in the readings break the line.
    internal class TrendChart : Control
    {
        private static readonly Color GridColour = Color.FromArgb(230, 237, 240);

        // Space around the plot for the axis labels and the legend
        private const int LeftMargin = 64;
        private const int RightMargin = 16;
        private const int TopMargin = 30;
        private const int BottomMargin = 30;

        // Readings are saved every 2 seconds, so a longer wait means the app was closed
        // or the sensor stopped; the line is broken there instead of joined
        private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(10);

        private IReadOnlyList<ReadingRecord> readings = new List<ReadingRecord>();
        private IReadOnlyList<LimitLine> limits = new List<LimitLine>();
        private DateTime from = DateTime.Now.AddMinutes(-5);
        private DateTime to = DateTime.Now;
        private string unit = "";

        public TrendChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Font = new Font(Theme.FontName, 9F);
        }

        // Replaces the readings shown and redraws the graph
        public void SetData(IReadOnlyList<ReadingRecord> newReadings, IReadOnlyList<LimitLine> newLimits,
                            DateTime rangeFrom, DateTime rangeTo, string newUnit)
        {
            readings = newReadings;
            limits = newLimits;
            from = rangeFrom;
            to = rangeTo;
            unit = newUnit;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle plot = new Rectangle(LeftMargin, TopMargin,
                Math.Max(Width - LeftMargin - RightMargin, 10), Math.Max(Height - TopMargin - BottomMargin, 10));

            DrawLegend(g, plot);

            List<double> values = readings.Where(r => r.Value.HasValue).Select(r => r.Value!.Value).ToList();

            if (values.Count == 0)
            {
                TextRenderer.DrawText(g, "No readings saved for this sensor in this time range yet.", Font, plot,
                    Theme.MutedText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            // The Y axis covers the readings and the limit lines, with a little room above and below
            double min = Math.Min(values.Min(), limits.Count > 0 ? limits.Min(l => l.Value) : values.Min());
            double max = Math.Max(values.Max(), limits.Count > 0 ? limits.Max(l => l.Value) : values.Max());
            double padding = Math.Max((max - min) * 0.1, 0.5);
            min -= padding;
            max += padding;

            DrawZones(g, plot, min, max);
            DrawGrid(g, plot, min, max);
            DrawLimits(g, plot, min, max);
            DrawReadings(g, plot, min, max);
        }

        // Small key above the graph: reading line, warning and critical limits
        private void DrawLegend(Graphics g, Rectangle plot)
        {
            float x = plot.Left;
            float y = 6;

            x = DrawLegendItem(g, x, y, Theme.Primary, false, "Reading");
            x = DrawLegendItem(g, x, y, Theme.Warning, true, "Warning limit");
            DrawLegendItem(g, x, y, Theme.Critical, true, "Critical limit");
        }

        private float DrawLegendItem(Graphics g, float x, float y, Color colour, bool dashed, string text)
        {
            using Pen pen = new Pen(colour, 2f);
            if (dashed)
                pen.DashStyle = DashStyle.Dash;
            g.DrawLine(pen, x, y + 8, x + 22, y + 8);

            Size size = TextRenderer.MeasureText(text, Font);
            TextRenderer.DrawText(g, text, Font, new Point((int)x + 28, (int)y), Theme.MutedText);
            return x + 28 + size.Width + 18;
        }

        // Faint red shading on the danger side of each critical limit
        private void DrawZones(Graphics g, Rectangle plot, double min, double max)
        {
            using Brush zone = new SolidBrush(Color.FromArgb(14, Theme.Critical));

            foreach (LimitLine limit in limits.Where(l => l.Zone != 0))
            {
                float y = Math.Clamp(ToY(limit.Value, plot, min, max), plot.Top, plot.Bottom);
                if (limit.Zone > 0)
                    g.FillRectangle(zone, plot.Left, plot.Top, plot.Width, y - plot.Top);
                else
                    g.FillRectangle(zone, plot.Left, y, plot.Width, plot.Bottom - y);
            }
        }

        // Light grid lines with values on the left and times along the bottom
        private void DrawGrid(Graphics g, Rectangle plot, double min, double max)
        {
            using Pen gridPen = new Pen(GridColour);

            const int steps = 5;
            for (int i = 0; i <= steps; i++)
            {
                double value = min + (max - min) * i / steps;
                float y = ToY(value, plot, min, max);
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                TextRenderer.DrawText(g, $"{value:0.#} {unit}", Font,
                    new Rectangle(0, (int)y - 10, LeftMargin - 8, 20), Theme.MutedText,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            // Show seconds for short ranges, hours and minutes for long ones
            string timeFormat = (to - from).TotalHours > 2 ? "HH:mm" : "HH:mm:ss";
            for (int i = 0; i <= steps; i++)
            {
                DateTime time = from + TimeSpan.FromTicks((to - from).Ticks * i / steps);
                float x = ToX(time, plot);
                if (i > 0 && i < steps)
                    g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);

                TextFormatFlags align = i == 0 ? TextFormatFlags.Left : i == steps ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter;
                int left = i == 0 ? (int)x : i == steps ? (int)x - 80 : (int)x - 40;
                TextRenderer.DrawText(g, time.ToString(timeFormat), Font,
                    new Rectangle(left, plot.Bottom + 8, 80, 20), Theme.MutedText, align);
            }

            using Pen axis = new Pen(Theme.Border);
            g.DrawLine(axis, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        }

        // Dashed warning and critical lines, each labelled at the left,
        // away from the newest readings on the right
        private void DrawLimits(Graphics g, Rectangle plot, double min, double max)
        {
            foreach (LimitLine limit in limits)
            {
                float y = ToY(limit.Value, plot, min, max);
                using Pen pen = new Pen(limit.Colour, 1.5f) { DashStyle = DashStyle.Dash };
                g.DrawLine(pen, plot.Left, y, plot.Right, y);
                TextRenderer.DrawText(g, $"{limit.Label} {limit.Value:0.##} {unit}", Font,
                    new Point(plot.Left + 6, (int)y - 18), limit.Colour);
            }
        }

        // The reading line with a light fill underneath. A Failed reading (no value)
        // or a gap in the readings breaks the line. Long ranges are averaged into one
        // point per pixel column so the graph stays readable.
        private void DrawReadings(Graphics g, Rectangle plot, double min, double max)
        {
            using Pen pen = new Pen(Theme.Primary, 2.25f) { LineJoin = LineJoin.Round };
            using Brush fill = new SolidBrush(Color.FromArgb(28, Theme.Primary));
            List<PointF> segment = new List<PointF>();
            DateTime? lastTime = null;
            PointF? latest = null;
            double latestValue = 0;

            foreach (IGrouping<int, ReadingRecord> column in readings.GroupBy(r => (int)ToX(r.Timestamp, plot)))
            {
                List<double> columnValues = column.Where(r => r.Value.HasValue).Select(r => r.Value!.Value).ToList();

                // Start a new piece of line after a Failed reading or a gap in time
                bool gap = lastTime.HasValue && column.First().Timestamp - lastTime.Value > MaxGap;
                if (columnValues.Count == 0 || gap)
                {
                    DrawSegment(g, pen, fill, plot, segment);
                    segment.Clear();
                }

                lastTime = column.Last().Timestamp;

                if (columnValues.Count > 0)
                {
                    PointF point = new PointF(column.Key, ToY(columnValues.Average(), plot, min, max));
                    segment.Add(point);
                    latest = point;
                    latestValue = columnValues.Last();
                }
            }

            DrawSegment(g, pen, fill, plot, segment);

            if (latest.HasValue)
                DrawLatest(g, plot, latest.Value, latestValue);
        }

        private static void DrawSegment(Graphics g, Pen pen, Brush fill, Rectangle plot, List<PointF> segment)
        {
            if (segment.Count >= 2)
            {
                // Fill the area between the line and the bottom of the graph
                List<PointF> area = new List<PointF>(segment)
                {
                    new PointF(segment[^1].X, plot.Bottom),
                    new PointF(segment[0].X, plot.Bottom)
                };
                g.FillPolygon(fill, area.ToArray());
                g.DrawLines(pen, segment.ToArray());
            }
            else if (segment.Count == 1)
            {
                using Brush dot = new SolidBrush(pen.Color);
                g.FillEllipse(dot, segment[0].X - 2.5f, segment[0].Y - 2.5f, 5, 5);
            }
        }

        // Marks the newest reading with a dot and its value
        private void DrawLatest(Graphics g, Rectangle plot, PointF point, double value)
        {
            using Brush white = new SolidBrush(Color.White);
            using Brush primary = new SolidBrush(Theme.Primary);
            g.FillEllipse(white, point.X - 6, point.Y - 6, 12, 12);
            g.FillEllipse(primary, point.X - 4, point.Y - 4, 8, 8);

            string text = $"{value:0.##} {unit}";
            Size size = TextRenderer.MeasureText(text, Font);
            RectangleF bubble = new RectangleF(point.X - size.Width - 18, point.Y - size.Height / 2f - 3,
                                               size.Width + 8, size.Height + 6);
            if (bubble.Left < plot.Left)
                bubble.X = point.X + 10;

            using GraphicsPath path = Theme.RoundedRect(bubble, 4);
            g.FillPath(primary, path);
            TextRenderer.DrawText(g, text, Font, Rectangle.Round(bubble), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private float ToX(DateTime time, Rectangle plot)
        {
            double span = Math.Max((to - from).TotalSeconds, 1);
            double offset = Math.Clamp((time - from).TotalSeconds, 0, span);
            return (float)(plot.Left + offset / span * plot.Width);
        }

        private static float ToY(double value, Rectangle plot, double min, double max)
        {
            return (float)(plot.Bottom - (value - min) / (max - min) * plot.Height);
        }
    }
}
