using System.Drawing.Drawing2D;

namespace HCRMS
{
    public enum EquipmentKind
    {
        AirConditioner,
        Fan,
        Humidifier,
        Dehumidifier
    }

    // Equipment illustration from the Figma "03 Equipment controls" frame (HVAC, ventilation fan,
    // humidifier and dehumidifier). The shapes, positions and colours were measured from the
    // Figma artwork at 700% zoom and are drawn as vectors, so they stay sharp at any screen
    // scaling and need no image files at runtime. Each picture keeps its own Figma proportions.
    internal class EquipmentIcon : Control
    {
        // Figma artwork colours
        private static readonly Color Outline = Color.FromArgb(0x9D, 0xAE, 0xBE);
        private static readonly Color Navy = Color.FromArgb(0x34, 0x4F, 0x64);
        private static readonly Color Teal = Color.FromArgb(0x13, 0x8F, 0x90);
        private static readonly Color Disc = Color.FromArgb(0xDD, 0xE5, 0xEC);
        private static readonly Color Blade = Color.FromArgb(0x52, 0x73, 0x86);
        private static readonly Color Tank = Color.FromArgb(0xBA, 0xE1, 0xE6);
        private static readonly Color Water = Color.FromArgb(0x66, 0xB8, 0xC4);

        // The area each picture was measured in (units of the 700% capture)
        private static RectangleF ViewBox(EquipmentKind kind) => kind switch
        {
            EquipmentKind.AirConditioner => new RectangleF(138, 175, 394, 249),
            EquipmentKind.Fan => new RectangleF(261, 170, 290, 288),
            EquipmentKind.Humidifier => new RectangleF(247, 4, 310, 462),
            _ => new RectangleF(234, 45, 349, 437)
        };

        // One Figma pixel is 5.47 units of the capture
        private const float UnitsPerPixel = 5.47f;

        public EquipmentKind Kind { get; }

        // Size in the Figma frame at 100% (96 dpi); callers scale it for the screen
        public SizeF NaturalSize
        {
            get
            {
                RectangleF box = ViewBox(Kind);
                return new SizeF(box.Width / UnitsPerPixel, box.Height / UnitsPerPixel);
            }
        }

        public EquipmentIcon(EquipmentKind kind)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Kind = kind;
            BackColor = Color.Transparent;
            Size = Size.Round(NaturalSize);
            AccessibleRole = AccessibleRole.Graphic;
            AccessibleName = kind switch
            {
                EquipmentKind.AirConditioner => "HVAC unit",
                EquipmentKind.Fan => "Ventilation fan",
                EquipmentKind.Humidifier => "Humidifier",
                _ => "Dehumidifier"
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            // Fit the picture inside the control, keeping its proportions
            RectangleF box = ViewBox(Kind);
            float s = Math.Min(Width / box.Width, Height / box.Height);
            g.TranslateTransform((Width - box.Width * s) / 2, (Height - box.Height * s) / 2);
            g.ScaleTransform(s, s);
            g.TranslateTransform(-box.X, -box.Y);

            switch (Kind)
            {
                case EquipmentKind.AirConditioner: DrawAirConditioner(g); break;
                case EquipmentKind.Fan: DrawFan(g); break;
                case EquipmentKind.Humidifier: DrawHumidifier(g); break;
                default: DrawDehumidifier(g); break;
            }
        }

        // Outlined body with rounded corners; the rectangle is the outer edge of the outline
        private static void DrawBody(Graphics g, RectangleF outer, float radius)
        {
            const float stroke = 10f;
            RectangleF centre = RectangleF.Inflate(outer, -stroke / 2, -stroke / 2);
            using GraphicsPath path = Theme.RoundedRect(centre, radius - stroke / 2);
            using Brush white = new SolidBrush(Color.White);
            using Pen pen = new Pen(Outline, stroke);
            g.FillPath(white, path);
            g.DrawPath(pen, path);
        }

        private static void FillRounded(Graphics g, Color colour, RectangleF rect, float radius)
        {
            using GraphicsPath path = Theme.RoundedRect(rect, radius);
            using Brush brush = new SolidBrush(colour);
            g.FillPath(brush, path);
        }

        private static void DrawAirConditioner(Graphics g)
        {
            DrawBody(g, RectangleF.FromLTRB(140, 177, 530, 343), 34);

            // Air outlet: navy slot with a teal vent
            FillRounded(g, Navy, RectangleF.FromLTRB(178, 277, 492, 311), 8);
            using (Brush teal = new SolidBrush(Teal))
                g.FillRectangle(teal, RectangleF.FromLTRB(198, 286, 472, 300));

            // Status light
            using (Brush light = new SolidBrush(Theme.Action))
                g.FillEllipse(light, 474.5f, 215.5f, 17, 17);

            // Three airflow arcs with square ends
            using Pen arc = new Pen(Teal, 13f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat };
            foreach (float dx in new[] { 0f, 82f, 163f })
                g.DrawBezier(arc, 251 + dx, 352, 233 + dx, 374, 233 + dx, 397, 251 + dx, 419);
        }

        private static void DrawFan(Graphics g)
        {
            DrawBody(g, RectangleF.FromLTRB(263, 172, 549, 456), 28);

            // Fan housing
            const float cx = 406, cy = 313;
            using (Brush disc = new SolidBrush(Disc))
                g.FillEllipse(disc, cx - 116, cy - 116, 232, 232);
            using (Pen ring = new Pen(Outline, 4.5f))
                g.DrawEllipse(ring, cx - 114, cy - 114, 228, 228);

            // Three swept blades a quarter turn apart, as in the Figma artwork. Each blade's outline
            // is its traced edge: distance from the hub centre every 5 degrees around the blade.
            (float Offset, float Radius)[] profile =
            {
                (-65, 24), (-60, 34), (-55, 44), (-50, 50), (-45, 54), (-40, 58), (-35, 62), (-30, 65),
                (-25, 69), (-20, 74), (-15, 80), (-10, 87), (-5, 93), (0, 95), (5, 83), (10, 56),
                (15, 37), (20, 27), (23, 24)
            };
            using (Brush blade = new SolidBrush(Blade))
            {
                foreach (float tip in new[] { 45f, 135f, 225f })
                {
                    PointF[] edge = profile.Select(p =>
                    {
                        double a = (tip + p.Offset) * Math.PI / 180;
                        return new PointF(cx + p.Radius * (float)Math.Cos(a), cy + p.Radius * (float)Math.Sin(a));
                    }).ToArray();
                    using GraphicsPath path = new GraphicsPath();
                    path.AddCurve(edge, 0.4f);
                    path.AddLine(edge[^1], new PointF(cx, cy));
                    path.CloseFigure();
                    g.FillPath(blade, path);
                }
            }

            // Hub
            using Brush hub = new SolidBrush(Navy);
            g.FillEllipse(hub, cx - 26, cy - 26, 52, 52);
        }

        private static void DrawHumidifier(Graphics g)
        {
            // Rising mist, with rounded ends
            using (Pen mist = new Pen(Water, 13f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                foreach (float dx in new[] { 0f, 79f, 157f })
                    g.DrawBezier(mist, 322 + dx, 12, 283 + dx, 45, 283 + dx, 93, 322 + dx, 126);
            }

            DrawBody(g, RectangleF.FromLTRB(249, 145, 553, 463), 46);

            // Water tank with a wave
            FillRounded(g, Tank, RectangleF.FromLTRB(288, 185, 515, 342), 28);
            using (GraphicsPath wave = new GraphicsPath())
            {
                // Wave crest traced from the artwork every 15 px
                PointF[] crest =
                {
                    new(294, 272), new(311, 264), new(326, 259), new(341, 256), new(356, 256), new(371, 260),
                    new(386, 265), new(401, 274), new(416, 281), new(431, 287), new(446, 290), new(461, 290),
                    new(476, 288), new(491, 283), new(509, 274)
                };
                wave.AddLine(294, 336, 294, 272);
                wave.AddCurve(crest, 0.5f);
                wave.AddLine(509, 274, 509, 336);
                wave.CloseFigure();
                using Brush water = new SolidBrush(Water);
                g.FillPath(water, wave);
            }

            // Power light
            using Brush light = new SolidBrush(Theme.Action);
            g.FillEllipse(light, 377, 372, 48, 48);
        }

        private static void DrawDehumidifier(Graphics g)
        {
            DrawBody(g, RectangleF.FromLTRB(236, 47, 581, 480), 42);

            // Control panel and air grille
            FillRounded(g, Navy, RectangleF.FromLTRB(286, 102, 531, 160), 12);
            using (Brush grille = new SolidBrush(Outline))
            {
                foreach (float y in new[] { 192f, 222f, 252f, 281f })
                    g.FillRectangle(grille, RectangleF.FromLTRB(296, y, 521, y + 15));
            }

            // Water tray with a droplet
            FillRounded(g, Tank, RectangleF.FromLTRB(291, 338, 527, 426), 12);
            using GraphicsPath drop = new GraphicsPath();
            drop.AddBezier(408, 343, 396, 358, 380, 372, 380, 389);
            drop.AddBezier(380, 389, 380, 405, 393, 416, 408, 416);
            drop.AddBezier(408, 416, 423, 416, 436, 405, 436, 389);
            drop.AddBezier(436, 389, 436, 372, 420, 358, 408, 343);
            drop.CloseFigure();
            using Brush teal = new SolidBrush(Teal);
            g.FillPath(teal, drop);
        }
    }
}
