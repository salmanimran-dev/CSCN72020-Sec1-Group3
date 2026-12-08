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

    // One sensor card (FR-02, UR-03): icon, name, reading with unit, configured limits
    // and a status label. Drawn in one piece and scaled to the card's size, so nothing
    // wraps or overlaps when the window is small.
    internal class SensorTile : Control
    {
        private string name = "";
        private string icon = "";
        private string valueText = "";
        private string limitsText = "";
        private string shortLimitsText = "";
        private string status = "Normal";

        public SensorTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 14, 14);
            BackColor = Theme.Canvas;
            AccessibleRole = AccessibleRole.StaticText;
        }

        // Updates the card with the sensor's latest reading
        public void ShowSensor(Sensor sensor)
        {
            name = SensorNames.For(sensor);
            icon = IconFor(sensor);
            status = sensor.Status;

            // A failed sensor shows "--" instead of a made-up value (US-1)
            if (sensor.Status == "Failed" || !double.IsFinite(sensor.CurrentValue))
                valueText = $"-- {sensor.Unit}";
            else
                valueText = $"{sensor.CurrentValue:0.##} {sensor.Unit}";

            // Full limits text, and a shorter one for narrow cards
            if (sensor is PowerSensor)
            {
                limitsText = $"Normal 210 – {sensor.WarningLimit:0.##} {sensor.Unit}";
                shortLimitsText = $"210 – {sensor.WarningLimit:0.##} {sensor.Unit}";
            }
            else
            {
                limitsText = $"Warning {sensor.WarningLimit:0.##}  ·  Critical {sensor.CriticalLimit:0.##}";
                shortLimitsText = $"{sensor.WarningLimit:0.##} / {sensor.CriticalLimit:0.##} {sensor.Unit}";
            }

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

            // Card, with a thin coloured outline when the sensor is not Normal
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(card, 8))
            using (Brush fill = new SolidBrush(Theme.Surface))
            using (Pen border = new Pen(alerting ? statusColour : Theme.Border, alerting ? 1.5f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            // Everything scales with the card (and the screen's display scaling),
            // within limits, so small windows stay tidy
            float dpi = DeviceDpi / 96f;
            float scale = Math.Clamp(Math.Min(Width / (230f * dpi), Height / (150f * dpi)), 0.7f, 1.15f);
            float px = scale * dpi;
            int pad = (int)(16 * px);
            int width = Width - pad * 2;
            int y = (int)(12 * px);
            const TextFormatFlags line = TextFormatFlags.Left | TextFormatFlags.EndEllipsis |
                                         TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

            // Icon and sensor name
            using (Font iconFont = new Font("Segoe UI Emoji", 11F * scale))
                TextRenderer.DrawText(g, icon, iconFont, new Point(pad - 2, y - 1), Theme.Primary);
            using (Font nameFont = Theme.Font(10F * scale, FontStyle.Bold))
            {
                int nameLeft = pad + (int)(24 * px);
                TextRenderer.DrawText(g, name, nameFont,
                    new Rectangle(nameLeft, y, Width - nameLeft - pad, nameFont.Height + 2), Theme.Text, line);
                y += nameFont.Height + (int)(6 * px);
            }

            // Reading
            using (Font valueFont = Theme.Font(21F * scale, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, valueText, valueFont, new Rectangle(pad - 1, y, width, valueFont.Height + 2),
                    status == "Failed" ? Theme.MutedText : Theme.Text, line);
                y += valueFont.Height + (int)(2 * px);
            }

            // Status label at the bottom left: tinted pill, text only
            using Font badgeFont = Theme.Font(8F * scale, FontStyle.Bold);
            string badge = StatusStyle.For(status).Label;
            Size badgeSize = TextRenderer.MeasureText(badge, badgeFont);
            float badgeHeight = badgeSize.Height + 6 * px;
            RectangleF badgeRect = new RectangleF(pad, Height - (int)(12 * px) - badgeHeight,
                                                  badgeSize.Width + 14 * px, badgeHeight);

            // Configured limits, shortened on narrow cards and left out if there is no room
            using (Font smallFont = Theme.Font(8.75F * scale))
            {
                bool fits = badgeRect.Top - (y + smallFont.Height) >= 4;
                if (fits)
                {
                    string limits = TextRenderer.MeasureText(limitsText, smallFont).Width <= width
                        ? limitsText : shortLimitsText;
                    TextRenderer.DrawText(g, limits, smallFont,
                        new Rectangle(pad, y, width, smallFont.Height + 2), Theme.MutedText, line);
                }
            }

            using (GraphicsPath badgePath = Theme.RoundedRect(badgeRect, badgeRect.Height / 2))
            using (Brush badgeFill = new SolidBrush(Theme.Tint(statusColour)))
                g.FillPath(badgeFill, badgePath);
            TextRenderer.DrawText(g, badge, badgeFont, Rectangle.Round(badgeRect), statusColour,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
