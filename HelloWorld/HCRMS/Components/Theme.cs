using System.Drawing.Drawing2D;

namespace HCRMS
{
    // UI redesign - colours, fonts and shared styling from the HCRMS UI design guide.
    // Every page uses these, so the look stays the same across screens.
    internal static class Theme
    {
        // Colour tokens (design guide section 04)
        public static readonly Color Navy = Color.FromArgb(9, 44, 64);          // Sidebar
        public static readonly Color Secondary = Color.FromArgb(16, 70, 95);    // Secondary actions, sidebar hover
        public static readonly Color Primary = Color.FromArgb(0, 124, 165);     // Primary actions
        public static readonly Color Accent = Color.FromArgb(0, 181, 200);      // Selected indicators, focus
        public static readonly Color Canvas = Color.FromArgb(241, 246, 248);    // Page background
        public static readonly Color Surface = Color.White;                     // Cards and tables
        public static readonly Color Text = Color.FromArgb(16, 43, 57);         // Main text
        public static readonly Color Border = Color.FromArgb(205, 217, 223);    // Dividers and outlines
        public static readonly Color Normal = Color.FromArgb(24, 121, 78);
        public static readonly Color Warning = Color.FromArgb(148, 98, 0);
        public static readonly Color Critical = Color.FromArgb(180, 35, 53);

        // Supporting shades of the tokens above
        public static readonly Color MutedText = Color.FromArgb(91, 107, 117);
        public static readonly Color Hover = Color.FromArgb(230, 242, 246);
        public static readonly Color HeaderRow = Color.FromArgb(247, 250, 251);
        public static readonly Color CriticalTint = Color.FromArgb(251, 234, 236);
        public static readonly Color SidebarText = Color.FromArgb(214, 228, 235);

        // Typography (design guide section 05)
        public const string FontName = "Segoe UI";
        public const string IconFontName = "Segoe MDL2 Assets";

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font(FontName, size, style);
        }

        // Status colour, always shown with a text label as well (IR-02)
        public static Color ForStatus(string status)
        {
            if (status == "Normal")
                return Normal;
            else if (status == "Warning")
                return Warning;
            else if (status == "Critical")
                return Critical;
            else
                return MutedText;
        }

        public static string BadgeText(string status)
        {
            if (status == "Normal")
                return "NORMAL";
            else if (status == "Warning")
                return "WARNING";
            else if (status == "Critical")
                return "CRITICAL";
            else
                return "FAILED";
        }

        // Very light version of a colour, used behind status text
        public static Color Tint(Color colour)
        {
            const double strength = 0.13;
            return Color.FromArgb(
                (int)(colour.R * strength + 255 * (1 - strength)),
                (int)(colour.G * strength + 255 * (1 - strength)),
                (int)(colour.B * strength + 255 * (1 - strength)));
        }

        // Rectangle with rounded corners for cards, pills and badges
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

        // Filled blue button for the main action on a page
        public static void StylePrimary(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Secondary;
            button.BackColor = Primary;
            button.ForeColor = Color.White;
            button.Font = Font(10F, FontStyle.Bold);
            button.Padding = new Padding(14, 6, 14, 6);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
        }

        // White outlined button for other actions
        public static void StyleSecondary(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Border;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.MouseOverBackColor = Hover;
            button.BackColor = Surface;
            button.ForeColor = Text;
            button.Font = Font(10F);
            button.Padding = new Padding(14, 6, 14, 6);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
        }

        // Clean table look: readable headers, light row lines, consistent dates
        public static void StyleGrid(DataGridView grid)
        {
            grid.BackgroundColor = Surface;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Color.FromArgb(230, 237, 240);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 40;
            grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderRow;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = MutedText;
            grid.ColumnHeadersDefaultCellStyle.Font = Font(9.5F, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = HeaderRow;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            grid.DefaultCellStyle.BackColor = Surface;
            grid.DefaultCellStyle.ForeColor = Text;
            grid.DefaultCellStyle.Font = Font(10F);
            grid.DefaultCellStyle.SelectionBackColor = Hover;
            grid.DefaultCellStyle.SelectionForeColor = Text;
            grid.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            grid.RowTemplate.Height = 36;
            grid.RowHeadersVisible = false;
            grid.AllowUserToResizeRows = false;

            // Same date format on every page
            grid.DataBindingComplete += (_, _) =>
            {
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    if (column.ValueType == typeof(DateTime) || column.ValueType == typeof(DateTime?))
                        column.DefaultCellStyle.Format = "yyyy-MM-dd HH:mm:ss";
                }
            };
        }
    }
}
