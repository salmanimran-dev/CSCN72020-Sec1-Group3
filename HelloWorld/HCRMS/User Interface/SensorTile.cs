using System.Drawing.Drawing2D;
using HCRMS.Core;
using HCRMS.Models;

namespace HCRMS
{
    // Colour and text label for each sensor status.
    // Colour is never the only signal: each status also has a text label (IR-02, UR-06).
    internal readonly struct StatusStyle
    {
        public Color Back { get; }
        public Color Fore { get; }
        public string Label { get; }

        // Sort order for the alert list: Critical, Failed, Warning, Normal
        public int Rank { get; }

        public StatusStyle(Color back, Color fore, string label, int rank)
        {
            Back = back;
            Fore = fore;
            Label = label;
            Rank = rank;
        }

        public static StatusStyle For(string status)
        {
            if (status == "Normal")
                return new StatusStyle(Theme.Normal, Color.White, "NORMAL", 3);
            else if (status == "Warning")
                return new StatusStyle(Theme.Warning, Color.White, "WARNING", 2);
            else if (status == "Critical")
                return new StatusStyle(Theme.Critical, Color.White, "CRITICAL", 0);
            else
                return new StatusStyle(Theme.MutedText, Color.White, "FAILED", 1);
        }
    }

    // One sensor card (FR-02, UR-03): icon, name, reading with unit, configured limits,
    // a status badge and a sparkline of the recent readings. Drawn in one piece so the
    // value never wraps, whatever the window size.
    internal class SensorTile : Control
    {
        private string name = "";
        private string icon = "";
        private string valueText = "";
        private string rangeText = "";
        private string status = "Normal";
        private IReadOnlyList<double> history = Array.Empty<double>();

        public SensorTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 16, 16);
            BackColor = Theme.Canvas;
            MinimumSize = new Size(170, 132);
            AccessibleRole = AccessibleRole.StaticText;
        }

        // Updates the card with the sensor's latest reading
        public void ShowSensor(Sensor sensor)
        {
            ShowSensor(sensor, Array.Empty<double>());
        }

        // Updates the card with the latest reading and the recent readings for the sparkline
        public void ShowSensor(Sensor sensor, IReadOnlyList<double> recent)
        {
            name = SensorNames.For(sensor);
            icon = IconFor(sensor);
            status = sensor.Status;
            history = recent;

            // A failed sensor shows "--" instead of a made-up value (US-1)
            if (sensor.Status == "Failed" || !double.IsFinite(sensor.CurrentValue))
                valueText = $"-- {sensor.Unit}";
            else
                valueText = $"{sensor.CurrentValue:0.##} {sensor.Unit}";

            if (sensor is PowerSensor)
                rangeText = $"Normal: 210 – {sensor.WarningLimit:0.##} {sensor.Unit}";
            else
                rangeText = $"Warning ≥ {sensor.WarningLimit:0.##}  ·  Critical ≥ {sensor.CriticalLimit:0.##}";

            AccessibleName = $"{name}: {valueText}, {StatusStyle.For(status).Label}";
            Invalidate();
        }

        // Icon for each sensor type, drawn from the Segoe UI Emoji font in one colour
        private static string IconFor(Sensor sensor)
        {
            return sensor switch
            {
                TemperatureSensor => "🌡",
                HumiditySensor => "💧",
                OxygenSensor => "🫁",
                AirQualitySensor => "🌫",
                PressureSensor => "🧭",
                SmokeSensor => "🔥",
                PowerSensor => "⚡",
                _ => "●"
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color statusColour = Theme.ForStatus(status);
            bool alerting = status != "Normal";

            // Card, with a coloured outline when the sensor is not Normal
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(card, 8))
            using (Brush fill = new SolidBrush(Theme.Surface))
            using (Pen border = new Pen(alerting ? statusColour : Theme.Border, alerting ? 2f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            int pad = 16;
            int y = 14;

            // Icon and sensor name
            using (Font iconFont = new Font("Segoe UI Emoji", 12F))
                TextRenderer.DrawText(g, icon, iconFont, new Point(pad - 2, y - 2), Theme.Primary);
            using (Font nameFont = Theme.Font(10.5F, FontStyle.Bold))
                TextRenderer.DrawText(g, name, nameFont, new Point(pad + 26, y), Theme.Text);

            // Reading
            y += 26;
            using (Font valueFont = Theme.Font(20F, FontStyle.Bold))
            {
                Rectangle valueArea = new Rectangle(pad - 2, y, Width - pad * 2, valueFont.Height + 4);
                TextRenderer.DrawText(g, valueText, valueFont, valueArea,
                    status == "Failed" ? Theme.MutedText : Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                y += valueFont.Height + 4;
            }

            // Configured limits
            using (Font smallFont = Theme.Font(9F))
            {
                TextRenderer.DrawText(g, rangeText, smallFont,
                    new Rectangle(pad, y, Width - pad * 2, smallFont.Height + 2), Theme.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                y += smallFont.Height + 2;
            }

            // Status badge at the bottom left
            using Font badgeFont = Theme.Font(8.5F, FontStyle.Bold);
            string badge = Theme.BadgeText(status);
            Size badgeSize = TextRenderer.MeasureText(badge, badgeFont);
            RectangleF badgeRect = new RectangleF(pad, Height - badgeSize.Height - 22,
                                                  badgeSize.Width + 14, badgeSize.Height + 8);
            using (GraphicsPath badgePath = Theme.RoundedRect(badgeRect, 6))
            using (Brush badgeFill = new SolidBrush(statusColour))
                g.FillPath(badgeFill, badgePath);
            TextRenderer.DrawText(g, badge, badgeFont, Rectangle.Round(badgeRect), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // Sparkline of the recent readings: it fills the space between the limits and
            // the badge on a tall card, or sits beside the badge on a short one
            RectangleF spark = new RectangleF(pad, y + 12, Width - pad * 2, badgeRect.Top - y - 24);
            if (spark.Height < 24)
                spark = new RectangleF(badgeRect.Right + 14, badgeRect.Top + 2,
                                       Width - badgeRect.Right - 14 - pad, badgeRect.Height - 4);
            DrawSparkline(g, spark, statusColour);
        }

        private void DrawSparkline(Graphics g, RectangleF area, Color colour)
        {
            if (history.Count < 2 || area.Width < 30)
                return;

            double min = history.Min();
            double max = history.Max();
            double span = Math.Max(max - min, 0.0001);

            PointF[] points = new PointF[history.Count];
            for (int i = 0; i < history.Count; i++)
            {
                float x = area.Left + area.Width * i / (history.Count - 1);
                float y = (float)(area.Bottom - (history[i] - min) / span * area.Height);
                points[i] = new PointF(x, y);
            }

            List<PointF> fillArea = new List<PointF>(points)
            {
                new PointF(area.Right, area.Bottom),
                new PointF(area.Left, area.Bottom)
            };
            using (Brush fill = new SolidBrush(Color.FromArgb(30, colour)))
                g.FillPolygon(fill, fillArea.ToArray());
            using (Pen pen = new Pen(colour, 1.75f) { LineJoin = LineJoin.Round })
                g.DrawLines(pen, points);
        }
    }
}
