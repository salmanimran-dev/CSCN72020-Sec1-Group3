using System.Drawing.Drawing2D;
using HCRMS.Core;
using HCRMS.Models;

namespace HCRMS
{
    // Figma "Sensor card": sensor name, reading with unit and a coloured status word.
    // Status is written out, never shown by colour alone (IR-02, UR-06).
    internal class SensorTile : Control
    {
        private string name = "";
        private string valueText = "";
        private string status = "Normal";
        private IReadOnlyList<double?> recent = Array.Empty<double?>();

        public SensorTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
            Dock = DockStyle.Fill;
            AccessibleRole = AccessibleRole.StaticText;
        }

        // Shows the sensor's latest reading and, when given, its recent trend
        public void ShowSensor(Sensor sensor, IReadOnlyList<double?>? recentValues = null)
        {
            recent = recentValues ?? Array.Empty<double?>();
            name = SensorNames.For(sensor);
            status = sensor.Status;

            // A failed sensor shows "--" instead of a made-up value (US-1)
            if (sensor.Status == "Failed" || !double.IsFinite(sensor.CurrentValue))
                valueText = "--";
            else
                valueText = $"{sensor.CurrentValue:0.##} {DisplayUnit(sensor.Unit)}";

            AccessibleName = $"{name}: {valueText}, {Theme.StatusText(status)}";
            Invalidate();
        }

        public static string DisplayUnit(string unit) => unit switch
        {
            "%RH" => "% RH",
            "%O2" => "% O₂",
            _ => unit
        };

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int s(float v) => Theme.Scale(this, v);

            using (GraphicsPath path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), s(Theme.CardRadius)))
            using (Brush fill = new SolidBrush(Theme.Surface))
            using (Pen border = new Pen(Theme.Border))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            const TextFormatFlags line = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            int pad = s(16);
            int width = Width - pad * 2;

            using (Font nameFont = Theme.Px(14, FontStyle.Bold))
                TextRenderer.DrawText(g, name, nameFont, new Rectangle(pad, s(13), width, s(20)), Theme.MutedText, line);

            // Live trend of the last few minutes on the right of the tile
            Sparkline.Draw(g, new RectangleF(Width * 0.55f, s(16), Width * 0.45f - pad, Height - s(32)), recent,
                Theme.ForStatus(status), null, Theme.Scale(this, 1));

            using (Font valueFont = Theme.Px(24, FontStyle.Bold))
                TextRenderer.DrawText(g, valueText, valueFont, new Rectangle(pad, s(36), width, s(34)),
                    status == "Failed" ? Theme.MutedText : Theme.Text, line);

            using (Font statusFont = Theme.Px(12, FontStyle.Bold))
                TextRenderer.DrawText(g, Theme.StatusText(status), statusFont,
                    new Rectangle(pad, Height - s(31), width, s(18)), Theme.ForStatus(status), line);
        }
    }
}
