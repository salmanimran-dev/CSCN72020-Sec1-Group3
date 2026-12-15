namespace HCRMS
{
    // Small helpers so every page builds labels and rows the same way
    internal static class Ui
    {
        public static Label Label(string text, Font font, Color colour)
        {
            return new Label
            {
                AutoSize = true,
                Text = text,
                Font = font,
                ForeColor = colour,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                UseMnemonic = false
            };
        }

        // Page heading: large title. The description is kept for screen readers but not shown,
        // so the page starts straight with its content (no small helper text above the boxes)
        public static Control PageHeading(string title, string description)
        {
            FlowLayoutPanel heading = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Canvas,
                Margin = new Padding(0),
                Padding = new Padding(0, 0, 0, Theme.Gap + 4)
            };
            heading.Controls.Add(Label(title, Theme.Px(26, FontStyle.Bold), Theme.Text));
            Label sub = Label(description, Theme.Px(14), Theme.MutedText);
            sub.Margin = new Padding(1, 4, 0, 0);
            sub.Visible = false;
            heading.AccessibleDescription = description;
            heading.Controls.Add(sub);
            return heading;
        }

        // Horizontal row of controls with no background
        public static FlowLayoutPanel Row(Color back, params Control[] controls)
        {
            FlowLayoutPanel row = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                BackColor = back,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            row.Controls.AddRange(controls);
            return row;
        }

        // Footnote under a page ("Equipment actions are logged · Simulated equipment")
        public static Label Footnote(string text)
        {
            Label note = Label(text, Theme.Px(12), Theme.MutedText);
            note.Dock = DockStyle.Top;
            note.Padding = new Padding(0, 12, 0, 0);
            return note;
        }

        public static string Dash(string? text) => string.IsNullOrEmpty(text) ? "—" : text;
    }
}
