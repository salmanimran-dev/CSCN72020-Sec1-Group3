using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using HCRMS.Core;
using HCRMS.Data;

namespace HCRMS
{
    // A shaded value band on the trend graph (Figma: warning band and critical band)
    internal readonly record struct ChartBand(double From, double To, Color Colour);

    // P19 - Trend graph for the Historical data page (FR-06), in the Figma style:
    // a teal reading line over light warning and critical bands, with light grid lines.
    // The line is continuous: breaks in the readings (the app was closed, or readings were
    // missing or invalid) are bridged by a lighter dashed line marked "Estimated" in the legend.
    // Estimated values are drawn only; they are never saved or used for alarms.
    internal class TrendChart : Control
    {
        private static readonly Color GridColour = Color.FromArgb(0xEC, 0xF0, 0xF3);
        internal static Color EstimatedColour => Theme.Tint(Theme.Action, 0.55);

        private List<TrendRun> runs = new List<TrendRun>();
        private IReadOnlyList<ChartBand> bands = new List<ChartBand>();
        private DateTime from = DateTime.Now.AddMinutes(-5);
        private DateTime to = DateTime.Now;
        private string? problem;

        public TrendChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Font = Theme.Px(12);
            AccessibleRole = AccessibleRole.Chart;
        }

        // Shows new readings. minValid/maxValid reject physically impossible values.
        public void SetData(IReadOnlyList<ReadingRecord> newReadings, IReadOnlyList<ChartBand> newBands,
                            DateTime rangeFrom, DateTime rangeTo,
                            double minValid = double.NegativeInfinity, double maxValid = double.PositiveInfinity)
        {
            problem = null;
            bands = newBands;
            to = rangeTo;
            runs = TrendSeries.Build(newReadings.Where(r => r.Timestamp >= rangeFrom && r.Timestamp <= rangeTo),
                                     minValid, maxValid);

            // When there is less data than the chosen range (for example, just after start-up),
            // the time axis starts at the first reading instead of leaving the graph empty
            DateTime? first = runs.Count > 0 ? runs[0].Points[0].Time : null;
            from = first.HasValue && first.Value > rangeFrom && rangeTo - first.Value >= TimeSpan.FromSeconds(30)
                ? first.Value : rangeFrom;

            int real = runs.Where(r => !r.Estimated).Sum(r => r.Points.Count);
            int bridges = runs.Count(r => r.Estimated);
            AccessibleName = bridges == 0
                ? $"Trend graph, {real} readings"
                : $"Trend graph, {real} readings, {bridges} estimated section(s) where readings were missing";
            Invalidate();
        }

        // Keeps the last graph on screen and shows why it could not be refreshed
        public void ShowProblem(string message)
        {
            problem = message;
            Invalidate();
        }

        private int S(float px) => Theme.Scale(this, px);

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Rectangle plot = new Rectangle(S(40), S(8), Math.Max(Width - S(52), 10), Math.Max(Height - S(36), 10));
            try
            {
                Draw(g, plot);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException ||
                                       ex is OverflowException || ex is ExternalException)
            {
                g.Clear(BackColor);
                TextRenderer.DrawText(g, "The graph could not be drawn. It will try again with the next reading.",
                    Theme.Px(13), plot, Theme.MutedText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            if (problem != null)
            {
                Size size = TextRenderer.MeasureText(problem, Theme.Px(12));
                Rectangle note = new Rectangle(plot.Right - size.Width - S(16), plot.Top + S(4), size.Width + S(12), S(22));
                using Brush fill = new SolidBrush(Theme.Tint(Theme.Warning, 0.12));
                g.FillRectangle(fill, note);
                TextRenderer.DrawText(g, problem, Theme.Px(12), note, Theme.Warning,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private void Draw(Graphics g, Rectangle plot)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            List<double> values = runs.SelectMany(r => r.Points).Select(p => p.Value).ToList();

            if (values.Count == 0)
            {
                TextRenderer.DrawText(g, "No readings saved for this sensor in this time range yet.", Theme.Px(13), plot,
                    Theme.MutedText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            // Y axis fits the readings, so the line always fills the graph. Bands are shaded only
            // where they fall inside that range: a reading in the warning or critical range
            // brings its band into view.
            double min = values.Min();
            double max = values.Max();
            double padding = Math.Max((max - min) * 0.25, Math.Max(Math.Abs(max) * 0.01, 0.5));
            min -= padding;
            max += padding;

            // Bands
            g.SetClip(plot);
            foreach (ChartBand band in bands)
            {
                if (band.To <= min || band.From >= max)
                    continue;
                float y1 = ToY(Math.Min(band.To, max), plot, min, max);
                float y2 = ToY(Math.Max(band.From, min), plot, min, max);
                using Brush fill = new SolidBrush(Theme.Tint(band.Colour, 0.11));
                g.FillRectangle(fill, plot.Left, Math.Min(y1, y2), plot.Width, Math.Abs(y2 - y1));
            }
            g.ResetClip();

            // Grid and labels
            using Pen grid = new Pen(GridColour);
            const int steps = 5;
            for (int i = 0; i <= steps; i++)
            {
                double value = min + (max - min) * i / steps;
                float y = ToY(value, plot, min, max);
                g.DrawLine(grid, plot.Left, y, plot.Right, y);
                TextRenderer.DrawText(g, value.ToString(max - min > 20 ? "0" : "0.#"), Font,
                    new Rectangle(0, (int)y - S(9), plot.Left - S(8), S(18)), Theme.MutedText,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            string format = (to - from).TotalMinutes > 10 ? "HH:mm" : "HH:mm:ss";
            for (int i = 0; i <= 6; i++)
            {
                float x = plot.Left + plot.Width * i / 6f;
                DateTime time = FromX(x, plot);
                TextFormatFlags align = i == 0 ? TextFormatFlags.Left : i == 6 ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter;
                int left = i == 0 ? (int)x : i == 6 ? (int)x - S(80) : (int)x - S(40);
                TextRenderer.DrawText(g, time.ToString(format), Font, new Rectangle(left, plot.Bottom + S(8), S(80), S(18)),
                    Theme.MutedText, align);
            }

            // Estimated bridges first (dashed, lighter), then the real readings on top
            g.SetClip(new Rectangle(plot.Left - S(3), plot.Top - S(3), plot.Width + S(6), plot.Height + S(6)));
            using (Pen dashed = new Pen(EstimatedColour, 2f) { DashPattern = new[] { 3f, 2.5f }, LineJoin = LineJoin.Round })
            {
                foreach (TrendRun run in runs.Where(r => r.Estimated))
                    g.DrawLines(dashed, run.Points.Select(p => new PointF(ToX(p.Time, plot), ToY(p.Value, plot, min, max))).ToArray());
            }
            using (Pen pen = new Pen(Theme.Action, 2.25f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                foreach (TrendRun run in runs.Where(r => !r.Estimated))
                {
                    PointF[] line = Thin(run.Points, plot, min, max);
                    if (line.Length >= 2)
                        g.DrawLines(pen, line);
                    else if (line.Length == 1)
                    {
                        using Brush dot = new SolidBrush(pen.Color);
                        g.FillEllipse(dot, line[0].X - 2.5f, line[0].Y - 2.5f, 5, 5);
                    }
                }
            }
            g.ResetClip();
        }

        // Long ranges have more readings than pixels. Each pixel column keeps its first, lowest,
        // highest and last reading in time order, so the line stays continuous and no peak
        // (for example a critical spike) is averaged away.
        private PointF[] Thin(IReadOnlyList<TrendPoint> points, Rectangle plot, double min, double max)
        {
            List<PointF> line = new List<PointF>();
            int i = 0;
            while (i < points.Count)
            {
                int column = (int)ToX(points[i].Time, plot);
                int start = i;
                while (i < points.Count && (int)ToX(points[i].Time, plot) == column)
                    i++;

                if (i - start <= 4)
                {
                    for (int k = start; k < i; k++)
                        line.Add(new PointF(ToX(points[k].Time, plot), ToY(points[k].Value, plot, min, max)));
                    continue;
                }

                int lo = start, hi = start;
                for (int k = start; k < i; k++)
                {
                    if (points[k].Value < points[lo].Value) lo = k;
                    if (points[k].Value > points[hi].Value) hi = k;
                }
                foreach (int k in new[] { start, lo, hi, i - 1 }.Distinct().OrderBy(k => k))
                    line.Add(new PointF(ToX(points[k].Time, plot), ToY(points[k].Value, plot, min, max)));
            }
            return line.ToArray();
        }

        private float ToX(DateTime time, Rectangle plot)
        {
            double total = Math.Max((to - from).TotalSeconds, 1);
            double seconds = Math.Clamp((time - from).TotalSeconds, 0, total);
            return (float)(plot.Left + seconds / total * plot.Width);
        }

        // x position back to a time, for the axis labels
        private DateTime FromX(float x, Rectangle plot)
        {
            double total = Math.Max((to - from).TotalSeconds, 1);
            return from.AddSeconds((x - plot.Left) / Math.Max(plot.Width, 1) * total);
        }

        private static float ToY(double value, Rectangle plot, double min, double max)
        {
            return (float)(plot.Bottom - (value - min) / (max - min) * plot.Height);
        }
    }

    // Small key shown in the chart card header: reading line, estimated line, warning band, critical band
    internal sealed class ChartLegend : Control
    {
        public ChartLegend()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.Px(12);
            Size = new Size(320, 20);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int s(float v) => Theme.Scale(this, v);
            (string Text, Color Colour, bool Band)[] items =
            {
                ("Reading", Theme.Action, false),
                ("Estimated", TrendChart.EstimatedColour, false),
                ("Warning band", Theme.Warning, true),
                ("Critical band", Theme.Critical, true)
            };

            // Right-aligned, like the Figma
            int total = items.Sum(i => s(14) + TextRenderer.MeasureText(i.Text, Font).Width + s(14));
            int x = Width - total;
            foreach (var item in items)
            {
                using Brush brush = new SolidBrush(item.Band ? Theme.Tint(item.Colour, 0.35) : item.Colour);
                if (item.Band)
                    g.FillRectangle(brush, x, Height / 2 - s(4), s(9), s(9));
                else if (item.Text == "Estimated")
                {
                    using Pen dashed = new Pen(item.Colour, 2f) { DashPattern = new[] { 2f, 1.5f } };
                    g.DrawLine(dashed, x - s(3), Height / 2f + 0.5f, x + s(11), Height / 2f + 0.5f);
                }
                else
                    g.FillEllipse(brush, x, Height / 2 - s(4), s(8), s(8));
                x += s(14);
                TextRenderer.DrawText(g, item.Text, Font, new Point(x, (Height - Font.Height) / 2), Theme.MutedText);
                x += TextRenderer.MeasureText(item.Text, Font).Width + s(14);
            }
        }
    }
}
