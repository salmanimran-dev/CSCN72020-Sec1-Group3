using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HCRMS
{
    // Figma dropdown. Boxed: a canvas-filled rounded box ("All rooms ▾").
    // Inline: bold title text with an arrow ("ICU-01 / Intensive care ▾").
    // Opens a list on click, Enter, Space or Alt+Down; Up / Down change the choice directly.
    internal class SelectBox : Control
    {
        private readonly List<string> items = new List<string>();
        private int selectedIndex = -1;
        private bool hover;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Inline { get; set; }

        public event EventHandler? SelectedIndexChanged;

        public SelectBox(bool inline = false)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            Inline = inline;
            BackColor = Color.Transparent;
            Font = inline ? Theme.Px(16, FontStyle.Bold) : Theme.Px(13);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.ComboBox;
            Size = new Size(170, 36);
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IList<string> Items => items;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                int index = items.Count == 0 ? -1 : Math.Clamp(value, 0, items.Count - 1);
                if (index == selectedIndex)
                    return;
                selectedIndex = index;
                AccessibleName = SelectedText;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SelectedText => selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex] : "";

        public void SetItems(IEnumerable<string> newItems, int select = 0)
        {
            items.Clear();
            items.AddRange(newItems);
            selectedIndex = -1;
            SelectedIndex = select;
        }

        // Width that fits the longest item
        public void FitToItems(int minWidth = 0)
        {
            int widest = items.Count == 0 ? 0 : items.Max(i => TextRenderer.MeasureText(i, Font).Width);
            Width = Math.Max(minWidth, widest + Theme.Scale(this, Inline ? 26 : 44));
        }

        private void OpenList()
        {
            if (!Enabled || items.Count == 0)
                return;

            ContextMenuStrip menu = new ContextMenuStrip
            {
                ShowImageMargin = false,
                ShowCheckMargin = true,
                Font = Theme.Px(13),
                BackColor = Theme.Surface,
                ForeColor = Theme.Text
            };

            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                ToolStripMenuItem item = new ToolStripMenuItem(items[i]) { Checked = i == selectedIndex };
                item.Click += (_, _) => SelectedIndex = index;
                menu.Items.Add(item);
            }

            menu.Closed += (_, _) => BeginInvoke(new Action(menu.Dispose));
            menu.Show(this, new Point(0, Height));
            if (selectedIndex >= 0 && selectedIndex < menu.Items.Count)
                menu.Items[selectedIndex].Select();
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            OpenList();
            base.OnClick(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Enter or Keys.Space || (e.Alt && e.KeyCode == Keys.Down))
            {
                OpenList();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down)
            {
                SelectedIndex = selectedIndex + 1;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                SelectedIndex = selectedIndex - 1;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = Theme.Scale(this, Inline ? 0 : 12);

            if (!Inline)
            {
                using GraphicsPath path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Scale(this, 6));
                using Brush fill = new SolidBrush(hover ? Theme.Hover : Theme.Canvas);
                g.FillPath(fill, path);
                if (Focused && ShowFocusCues)
                {
                    using Pen focus = new Pen(Theme.Action, 1.5f);
                    g.DrawPath(focus, path);
                }
            }
            else if (Focused && ShowFocusCues)
            {
                using Pen focus = new Pen(Theme.Action, 1.5f) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(focus, 0, 0, Width - 1, Height - 1);
            }

            Color ink = Enabled ? Theme.Text : Theme.MutedText;
            Size textSize = TextRenderer.MeasureText(SelectedText, Font);
            TextRenderer.DrawText(g, SelectedText, Font, new Rectangle(pad, 0, Width - pad, Height), ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            // Small arrow: right after the text when inline, at the right edge in a box
            float arrow = Theme.Scale(this, 4);
            float ax = Inline ? Math.Min(pad + textSize.Width + Theme.Scale(this, 6), Width - arrow * 2 - 2) : Width - pad - arrow * 2;
            float ay = Height / 2f - arrow / 2;
            using Brush arrowBrush = new SolidBrush(ink);
            g.FillPolygon(arrowBrush, new[] { new PointF(ax, ay), new PointF(ax + arrow * 2, ay), new PointF(ax + arrow, ay + arrow) });
        }
    }
}
