using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    public enum ColumnKind
    {
        Text,     // Plain text
        Pill,     // Coloured status pill ("Critical", "Pending", "Success")
        Link,     // Teal action text ("Review", "Details")
        Chevron   // Expand / open indicator
    }

    internal sealed class TableColumn
    {
        public string Header { get; }
        public float Weight { get; }
        public ColumnKind Kind { get; }

        public TableColumn(string header, float weight, ColumnKind kind = ColumnKind.Text)
        {
            Header = header;
            Weight = weight;
            Kind = kind;
        }
    }

    internal sealed class TableCell
    {
        public string Text { get; }
        public Color? Colour { get; }
        public bool Bold { get; }

        // Optional key word inside the text, drawn in bold and in its own colour
        public string? Highlight { get; init; }
        public Color? HighlightColour { get; init; }

        public TableCell(string text, Color? colour = null, bool bold = false)
        {
            Text = text;
            Colour = colour;
            Bold = bold;
        }

        public static implicit operator TableCell(string text) => new TableCell(text);
    }

    internal sealed class TableRow
    {
        public TableCell[] Cells { get; }
        public object? Tag { get; init; }

        // Identifies the row across refreshes, so selection and expansion are kept
        public object? Key { get; init; }

        // Full text shown when the row is expanded (audit logs)
        public string? Detail { get; init; }

        public TableRow(params TableCell[] cells)
        {
            Cells = cells;
        }
    }

    // Read-only table drawn to the Figma style: light header, thin row lines, coloured pills,
    // a highlighted selected row and rows that expand to show their full description.
    // Keyboard: Up / Down select, Enter opens (RowActivated), Space expands.
    internal class DataTable : Control
    {
        private readonly List<TableColumn> columns = new List<TableColumn>();
        private List<TableRow> rows = new List<TableRow>();
        private readonly VScrollBar scrollBar = new VScrollBar { Dock = DockStyle.Right, Visible = false };
        private int selectedIndex = -1;
        private int hoverIndex = -1;
        private object? expandedKey;
        private readonly Font chevronFont = Theme.Px(15);

        public event EventHandler? SelectionChanged;
        public event EventHandler<TableRow>? RowActivated;
        public event EventHandler<(TableRow Row, int Column)>? LinkClicked;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string EmptyText { get; set; } = "No records to show.";
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool UppercaseHeader { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Expandable { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool HeaderBackground { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int RowHeightPx { get; set; } = 40;

        public DataTable()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            Font = Theme.Px(13);
            TabStop = true;
            AccessibleRole = AccessibleRole.Table;
            Controls.Add(scrollBar);
            scrollBar.Scroll += (_, _) => Invalidate();
            scrollBar.ValueChanged += (_, _) => Invalidate();
        }

        public void SetColumns(params TableColumn[] newColumns)
        {
            columns.Clear();
            columns.AddRange(newColumns);
            Invalidate();
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TableRow? SelectedRow => selectedIndex >= 0 && selectedIndex < rows.Count ? rows[selectedIndex] : null;

        public int RowCount => rows.Count;

        // Replaces the rows, keeping the selected and expanded rows if they are still there
        public void SetRows(List<TableRow> newRows)
        {
            object? selectedKey = SelectedRow?.Key;
            rows = newRows;
            selectedIndex = selectedKey == null ? -1 : rows.FindIndex(r => Equals(r.Key, selectedKey));
            if (expandedKey != null && !rows.Any(r => Equals(r.Key, expandedKey)))
                expandedKey = null;
            UpdateScroll();
            Invalidate();
        }

        public void SelectIndex(int index)
        {
            int newIndex = rows.Count == 0 ? -1 : Math.Clamp(index, 0, rows.Count - 1);
            if (newIndex == selectedIndex)
                return;
            selectedIndex = newIndex;
            EnsureVisible(newIndex);
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ClearSelection()
        {
            if (selectedIndex == -1)
                return;
            selectedIndex = -1;
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        // ---- Layout -------------------------------------------------------

        // Draws the text with its key word in bold colour; returns false when there is no key word
        // or the text does not fit, so the caller draws it plainly with an ellipsis
        private bool DrawHighlighted(Graphics g, TableCell cell, Rectangle area, Font bold)
        {
            if (string.IsNullOrEmpty(cell.Highlight))
                return false;
            int at = cell.Text.IndexOf(cell.Highlight, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
                return false;

            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            string before = cell.Text[..at];
            string word = cell.Text.Substring(at, cell.Highlight.Length);
            string after = cell.Text[(at + word.Length)..];
            Font normal = Font;
            int beforeWidth = TextRenderer.MeasureText(g, before, normal, Size.Empty, flags).Width;
            int wordWidth = TextRenderer.MeasureText(g, word, bold, Size.Empty, flags).Width;
            int afterWidth = TextRenderer.MeasureText(g, after, normal, Size.Empty, flags).Width;
            if (beforeWidth + wordWidth + afterWidth > area.Width)
                return false;

            int x = area.Left;
            TextRenderer.DrawText(g, before, normal, new Rectangle(x, area.Top, beforeWidth + 1, area.Height), cell.Colour ?? Theme.Text, flags);
            x += beforeWidth;
            TextRenderer.DrawText(g, word, bold, new Rectangle(x, area.Top, wordWidth + 1, area.Height), cell.HighlightColour ?? Theme.Text, flags);
            x += wordWidth;
            TextRenderer.DrawText(g, after, normal, new Rectangle(x, area.Top, afterWidth + 1, area.Height), cell.Colour ?? Theme.Text, flags);
            return true;
        }

        private int Px(float value) => Theme.Scale(this, value);
        private int HeaderHeight => Px(36);
        private int RowHeight => Px(RowHeightPx);
        private int ContentWidth => Width - (scrollBar.Visible ? scrollBar.Width : 0);

        private bool IsExpanded(TableRow row) => Expandable && row.Key != null && Equals(row.Key, expandedKey);

        private int DetailHeight(TableRow row)
        {
            if (!IsExpanded(row) || string.IsNullOrEmpty(row.Detail))
                return 0;
            using Font font = Theme.Px(13);
            int width = Math.Max(ContentWidth - Px(260), Px(200));
            Size size = TextRenderer.MeasureText(row.Detail, font, new Size(width, 0), TextFormatFlags.WordBreak);
            return size.Height + Px(44);
        }

        private int RowTotalHeight(TableRow row) => RowHeight + DetailHeight(row);

        private int TotalHeight => rows.Sum(RowTotalHeight);

        private void UpdateScroll()
        {
            int visible = Height - HeaderHeight;
            int total = TotalHeight;
            bool needed = total > visible && visible > 0;
            scrollBar.Visible = needed;
            if (needed)
            {
                scrollBar.Minimum = 0;
                scrollBar.LargeChange = Math.Max(visible, 1);
                scrollBar.SmallChange = RowHeight;
                scrollBar.Maximum = total;
                scrollBar.Value = Math.Min(scrollBar.Value, Math.Max(total - visible, 0));
            }
            else
            {
                scrollBar.Value = 0;
            }
        }

        private int[] ColumnEdges()
        {
            int pad = Px(16);
            float total = columns.Sum(c => c.Weight);
            int width = ContentWidth - pad * 2;
            int[] edges = new int[columns.Count + 1];
            edges[0] = pad;
            float x = pad;
            for (int i = 0; i < columns.Count; i++)
            {
                x += width * columns[i].Weight / Math.Max(total, 1);
                edges[i + 1] = (int)x;
            }
            return edges;
        }

        private int RowAt(int y)
        {
            int top = HeaderHeight - scrollBar.Value;
            for (int i = 0; i < rows.Count; i++)
            {
                int height = RowTotalHeight(rows[i]);
                if (y >= top && y < top + height)
                    return i;
                top += height;
            }
            return -1;
        }

        private int ColumnAt(int x)
        {
            int[] edges = ColumnEdges();
            for (int i = 0; i < columns.Count; i++)
            {
                if (x >= edges[i] && x < edges[i + 1])
                    return i;
            }
            return -1;
        }

        private void EnsureVisible(int index)
        {
            if (index < 0 || !scrollBar.Visible)
                return;
            int top = rows.Take(index).Sum(RowTotalHeight);
            int bottom = top + RowTotalHeight(rows[index]);
            int visible = Height - HeaderHeight;
            if (top < scrollBar.Value)
                scrollBar.Value = top;
            else if (bottom > scrollBar.Value + visible)
                scrollBar.Value = Math.Min(bottom - visible, scrollBar.Maximum);
        }

        private void ToggleExpanded(int index)
        {
            if (!Expandable || index < 0)
                return;
            TableRow row = rows[index];
            expandedKey = Equals(expandedKey, row.Key) ? null : row.Key;
            UpdateScroll();
            EnsureVisible(index);
            Invalidate();
        }

        // ---- Input --------------------------------------------------------

        protected override void OnResize(EventArgs e)
        {
            UpdateScroll();
            base.OnResize(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (scrollBar.Visible)
            {
                int max = Math.Max(scrollBar.Maximum - scrollBar.LargeChange, 0);
                scrollBar.Value = Math.Clamp(scrollBar.Value - e.Delta / 120 * RowHeight, 0, max);
            }
            base.OnMouseWheel(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int index = e.Y > HeaderHeight ? RowAt(e.Y) : -1;
            int column = ColumnAt(e.X);
            Cursor = index >= 0 && column >= 0 && columns[column].Kind is ColumnKind.Link or ColumnKind.Chevron
                ? Cursors.Hand : Cursors.Default;
            if (index != hoverIndex)
            {
                hoverIndex = index;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Y <= HeaderHeight)
                return;
            int index = RowAt(e.Y);
            if (index < 0)
                return;

            SelectIndex(index);
            int column = ColumnAt(e.X);
            if (column >= 0 && columns[column].Kind == ColumnKind.Link && !string.IsNullOrEmpty(rows[index].Cells[column].Text))
                LinkClicked?.Invoke(this, (rows[index], column));
            else if (column >= 0 && columns[column].Kind == ColumnKind.Chevron && Expandable)
                ToggleExpanded(index);
            base.OnMouseDown(e);
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            if (selectedIndex >= 0)
            {
                if (Expandable)
                    ToggleExpanded(selectedIndex);
                RowActivated?.Invoke(this, rows[selectedIndex]);
            }
            base.OnDoubleClick(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Down: SelectIndex(selectedIndex + 1); e.Handled = true; break;
                case Keys.Up: SelectIndex(Math.Max(selectedIndex - 1, 0)); e.Handled = true; break;
                case Keys.Space: ToggleExpanded(selectedIndex); e.Handled = true; break;
                case Keys.Enter:
                    if (SelectedRow != null)
                        RowActivated?.Invoke(this, SelectedRow);
                    e.Handled = true;
                    break;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                chevronFont.Dispose();
            base.Dispose(disposing);
        }

        // ---- Painting -----------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int[] edges = ColumnEdges();
            int width = ContentWidth;
            using Pen line = new Pen(Theme.Border);

            // Rows
            g.SetClip(new Rectangle(0, HeaderHeight, width, Height - HeaderHeight));
            int top = HeaderHeight - scrollBar.Value;

            if (rows.Count == 0)
            {
                TextRenderer.DrawText(g, EmptyText, Font, new Rectangle(0, HeaderHeight, width, Px(64)), Theme.MutedText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            for (int i = 0; i < rows.Count; i++)
            {
                TableRow row = rows[i];
                int height = RowTotalHeight(row);
                if (top + height >= HeaderHeight && top <= Height)
                    PaintRow(g, row, i, new Rectangle(0, top, width, height), edges, line);
                top += height;
            }
            g.ResetClip();

            // Header
            Rectangle header = new Rectangle(0, 0, width, HeaderHeight);
            if (HeaderBackground)
            {
                using Brush headerFill = new SolidBrush(Color.FromArgb(0xF7, 0xF9, 0xFB));
                g.FillRectangle(headerFill, header);
            }
            g.DrawLine(line, 0, HeaderHeight - 1, width, HeaderHeight - 1);

            using Font headerFont = Theme.Px(12, FontStyle.Bold);
            for (int c = 0; c < columns.Count; c++)
            {
                string text = UppercaseHeader ? columns[c].Header.ToUpperInvariant() : columns[c].Header;
                TextRenderer.DrawText(g, text, headerFont, new Rectangle(edges[c], 0, edges[c + 1] - edges[c], HeaderHeight),
                    Theme.MutedText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }

            if (Focused && ShowFocusCues)
            {
                using Pen focus = new Pen(Theme.Action, 1.5f) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(focus, 0, 0, width - 1, Height - 1);
            }
        }

        private void PaintRow(Graphics g, TableRow row, int index, Rectangle bounds, int[] edges, Pen line)
        {
            bool selected = index == selectedIndex;
            bool expanded = IsExpanded(row);

            if (selected || expanded)
            {
                using Brush fill = new SolidBrush(Theme.Tint(Theme.Action, 0.07));
                g.FillRectangle(fill, bounds);
            }
            else if (index == hoverIndex)
            {
                using Brush fill = new SolidBrush(Color.FromArgb(0xF7, 0xF9, 0xFB));
                g.FillRectangle(fill, bounds);
            }

            Rectangle line1 = new Rectangle(bounds.Left, bounds.Top, bounds.Width, RowHeight);
            using Font bold = new Font(Font, FontStyle.Bold);
            using Font pillFont = Theme.Px(12, FontStyle.Bold);

            for (int c = 0; c < columns.Count && c < row.Cells.Length; c++)
            {
                TableCell cell = row.Cells[c];
                Rectangle area = new Rectangle(edges[c], line1.Top, edges[c + 1] - edges[c] - Px(6), line1.Height);

                switch (columns[c].Kind)
                {
                    case ColumnKind.Pill when cell.Text.Length > 0:
                        Color colour = cell.Colour ?? Theme.MutedText;
                        Size size = TextRenderer.MeasureText(cell.Text, pillFont);
                        RectangleF pill = new RectangleF(area.Left, area.Top + (area.Height - size.Height - Px(6)) / 2f,
                                                         size.Width + Px(14), size.Height + Px(6));
                        using (GraphicsPath path = Theme.RoundedRect(pill, Px(4)))
                        using (Brush fill = new SolidBrush(Theme.Tint(colour, 0.13)))
                            g.FillPath(fill, path);
                        TextRenderer.DrawText(g, cell.Text, pillFont, Rectangle.Round(pill), colour,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                        break;

                    case ColumnKind.Link:
                        TextRenderer.DrawText(g, cell.Text, bold, area, Theme.Action,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                        break;

                    case ColumnKind.Chevron:
                        string arrow = Expandable ? (expanded ? "⌃" : "⌄") : "›";
                        TextRenderer.DrawText(g, arrow, chevronFont, area, Theme.MutedText,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                        break;

                    default:
                        if (!DrawHighlighted(g, cell, area, bold))
                            TextRenderer.DrawText(g, cell.Text, cell.Bold ? bold : Font, area, cell.Colour ?? Theme.Text,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                        break;
                }
            }

            // Expanded description
            if (expanded && !string.IsNullOrEmpty(row.Detail))
            {
                int detailLeft = edges[Math.Min(5, columns.Count - 1)] > 0 ? edges[Math.Min(5, columns.Count - 1)] : edges[0];
                detailLeft = Math.Min(detailLeft, bounds.Width / 2);
                int y = line1.Bottom + Px(4);
                using Font caption = Theme.Px(11, FontStyle.Bold);
                TextRenderer.DrawText(g, "FULL DESCRIPTION", caption, new Point(detailLeft, y), Theme.MutedText);
                using Font detailFont = Theme.Px(13);
                Rectangle text = new Rectangle(detailLeft, y + Px(18), bounds.Width - detailLeft - Px(40), bounds.Bottom - y - Px(18));
                TextRenderer.DrawText(g, row.Detail, detailFont, text, Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.Left);
            }

            g.DrawLine(line, bounds.Left + Px(12), bounds.Bottom - 1, bounds.Right - Px(12), bounds.Bottom - 1);
        }
    }
}
