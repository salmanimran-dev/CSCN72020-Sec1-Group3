using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Figma redesign - shared colours, fonts and spacing from the HCRMS Figma file
    // (implementation handover, section 3). Every screen uses these so the look stays consistent.
    internal static class Theme
    {
        // Colour tokens from the handover
        public static readonly Color Navy = Color.FromArgb(0x12, 0x28, 0x3D);        // Sidebar
        public static readonly Color Text = Color.FromArgb(0x1B, 0x3A, 0x5C);        // Primary text: clear navy, as requested
        public static readonly Color Canvas = Color.FromArgb(0xF3, 0xF6, 0xF9);      // Page background
        public static readonly Color Surface = Color.White;                         // Cards
        public static readonly Color MutedText = Color.FromArgb(0x4A, 0x5F, 0x74);   // Secondary text, dark enough to read easily
        public static readonly Color Track = Color.FromArgb(0xDC, 0xE4, 0xEA);       // Slider track, off switch
        public static readonly Color Action = Color.FromArgb(0x08, 0x7E, 0x71);      // Teal actions
        public static readonly Color Warning = Color.FromArgb(0xB4, 0x53, 0x09);
        public static readonly Color Critical = Color.FromArgb(0xB4, 0x23, 0x18);

        // Supporting shades of the tokens above
        public static readonly Color Border = Color.FromArgb(0xE3, 0xE9, 0xEE);
        public static readonly Color ActionHover = Color.FromArgb(0x06, 0x6A, 0x5F);
        public static readonly Color ActionTint = Color.FromArgb(0xE3, 0xF3, 0xF0);
        public static readonly Color Hover = Color.FromArgb(0xEE, 0xF3, 0xF6);
        public static readonly Color SidebarSelected = Color.FromArgb(0x29, 0x58, 0x6B);
        public static readonly Color SidebarHover = Color.FromArgb(0x1B, 0x3A, 0x52);
        public static readonly Color SidebarText = Color.FromArgb(0xD9, 0xE2, 0xEA);
        public static readonly Color SidebarMuted = Color.FromArgb(0x8F, 0xA3, 0xB5);
        public static readonly Color SidebarCard = Color.FromArgb(0x1A, 0x34, 0x4B);

        // Older names used by the trend graph
        public static Color Primary => Action;
        public static Color Normal => Action;

        // Spacing (handover: 20 px card padding, 12 px radius, 16-24 px gaps)
        public const int CardPadding = 20;
        public const int CardRadius = 12;
        public const int Gap = 16;

        // Typography: the Figma uses Inter. Windows does not ship it, so Segoe UI is the fallback.
        public const string FontName = "Segoe UI";

        // Figma sizes are pixels; WinForms fonts are points (1 px = 0.75 pt at 100% scaling)
        public static Font Px(float pixels, FontStyle style = FontStyle.Regular)
        {
            return new Font(FontName, pixels * 0.75f, style);
        }

        public static Font Font(float points, FontStyle style = FontStyle.Regular)
        {
            return new Font(FontName, points, style);
        }

        // Status colour; status is always shown as text too, never colour alone (IR-02)
        public static Color ForStatus(string status)
        {
            return status switch
            {
                "Normal" => Action,
                "Warning" => Warning,
                "Critical" => Critical,
                _ => MutedText
            };
        }

        public static string StatusText(string status)
        {
            return status switch
            {
                "Normal" => "NORMAL",
                "Warning" => "WARNING",
                "Critical" => "CRITICAL",
                _ => "FAILED"
            };
        }

        // Very light version of a colour, for pills and highlighted inputs
        public static Color Tint(Color colour, double strength = 0.12)
        {
            return Color.FromArgb(
                (int)(colour.R * strength + 255 * (1 - strength)),
                (int)(colour.G * strength + 255 * (1 - strength)),
                (int)(colour.B * strength + 255 * (1 - strength)));
        }

        // Rectangle with rounded corners
        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            GraphicsPath path = new GraphicsPath();
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // Scales a Figma pixel value for the control's screen (100%, 125%, 150% ...)
        public static int Scale(Control control, float pixels)
        {
            return (int)Math.Round(pixels * control.DeviceDpi / 96f);
        }
    }
}
