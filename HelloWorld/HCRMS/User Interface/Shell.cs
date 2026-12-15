using System.ComponentModel;
using System.Drawing.Drawing2D;
using HCRMS.Core;

namespace HCRMS
{
    // =====================================================================
    // Sidebar (Figma: navy, 236 px, HCRMS logo, six pages, session card)
    // =====================================================================

    internal sealed class NavItem : Control
    {
        private bool selected;
        private bool hover;

        public string Key { get; }

        public NavItem(string key, string text)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Key = key;
            Text = text;
            BackColor = Theme.Navy;
            Font = Theme.Px(14);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.Link;
            AccessibleName = text;
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Enter or Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Navy);

            if (selected || hover)
            {
                using GraphicsPath path = Theme.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), Theme.Scale(this, 6));
                using Brush fill = new SolidBrush(selected ? Theme.SidebarSelected : Theme.SidebarHover);
                g.FillPath(fill, path);
            }

            if (Focused && ShowFocusCues)
            {
                using GraphicsPath ring = Theme.RoundedRect(new RectangleF(1, 1, Width - 3, Height - 3), Theme.Scale(this, 6));
                using Pen pen = new Pen(Color.White, 1.5f) { DashStyle = DashStyle.Dot };
                g.DrawPath(pen, ring);
            }

            using Font font = Theme.Px(14, selected ? FontStyle.Bold : FontStyle.Regular);
            TextRenderer.DrawText(g, Text, font, new Rectangle(Theme.Scale(this, 14), 0, Width, Height),
                selected ? Color.White : Theme.SidebarText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    internal sealed class Sidebar : Panel
    {
        private readonly List<NavItem> items = new List<NavItem>();
        private readonly Avatar avatar = new Avatar(28);
        private readonly Label sessionTitle;
        private readonly FlatButton signOut;

        public event EventHandler<string>? PageSelected;
        public event EventHandler? SignOutClicked;

        public Sidebar()
        {
            BackColor = Theme.Navy;
            Dock = DockStyle.Left;
            Width = Theme.Scale(this, 236);
            DoubleBuffered = true;

            // Logo
            Label logo = Ui.Label("HCRMS", Theme.Px(24, FontStyle.Bold), Color.White);
            logo.Location = new Point(S(24), S(36));
            Label tagline = Ui.Label("CLINICAL MONITORING", Theme.Px(10), Theme.SidebarMuted);
            tagline.Location = new Point(S(25), S(70));
            Controls.Add(logo);
            Controls.Add(tagline);

            // Pages (Figma order)
            (string Key, string Text)[] pages =
            {
                ("dashboard", "Dashboard"),
                ("controls", "Controls"),
                ("alarms", "Alarm history"),
                ("history", "Historical data"),
                ("audit", "Audit logs"),
                ("settings", "Settings")
            };

            int y = S(124);
            foreach (var page in pages)
            {
                NavItem item = new NavItem(page.Key, page.Text)
                {
                    Bounds = new Rectangle(S(12), y, Width - S(24), S(42))
                };
                item.Click += (_, _) => PageSelected?.Invoke(this, item.Key);
                items.Add(item);
                Controls.Add(item);
                y += S(52);
            }

            // Session card at the bottom
            CardPanel card = new CardPanel
            {
                Fill = Theme.SidebarCard,
                BorderColour = Theme.SidebarCard,
                BackColor = Theme.Navy,
                Padding = new Padding(0),
                Size = new Size(Width - S(24), S(104)),
                Anchor = AnchorStyles.Left | AnchorStyles.Bottom
            };

            avatar.Location = new Point(S(12), S(12));
            avatar.OnDark = true;
            sessionTitle = Ui.Label("Nurse session", Theme.Px(12, FontStyle.Bold), Color.White);
            sessionTitle.Location = new Point(S(48), S(12));
            Label active = Ui.Label("●", Theme.Px(9), Color.FromArgb(0x34, 0xC3, 0x8F));
            active.Location = new Point(S(48), S(31));
            Label activeText = Ui.Label("Active session", Theme.Px(11), Theme.SidebarMuted);
            activeText.Location = new Point(S(59), S(29));

            signOut = new FlatButton("↪  Sign out", ButtonKind.Dark)
            {
                Bounds = new Rectangle(S(10), S(60), card.Width - S(20), S(32)),
                Font = Theme.Px(12, FontStyle.Bold)
            };
            signOut.Click += (_, _) => SignOutClicked?.Invoke(this, EventArgs.Empty);

            card.Controls.Add(avatar);
            card.Controls.Add(sessionTitle);
            card.Controls.Add(active);
            card.Controls.Add(activeText);
            card.Controls.Add(signOut);
            Controls.Add(card);
            Resize += (_, _) => card.Location = new Point(S(12), Height - card.Height - S(16));
        }

        private int S(float px) => Theme.Scale(this, px);

        public void Select(string key)
        {
            foreach (NavItem item in items)
                item.Selected = item.Key == key;
        }

        public void ShowSession(UserSession? session)
        {
            avatar.Initial = session?.Initial ?? "?";
            sessionTitle.Text = session?.SessionTitle ?? "Signed out";
        }
    }

    // =====================================================================
    // Header bar (Figma: white, "Clinical operations", session chip + menu)
    // =====================================================================

    internal sealed class SessionChip : Control
    {
        private string title = "";
        private string subtitle = "";
        private string initial = "N";
        private bool hover;

        public SessionChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.ButtonMenu;
        }

        public void ShowSession(UserSession? session)
        {
            title = session?.SessionTitle ?? "";
            subtitle = session == null ? "" : $"{session.RoleName} · {session.StaffGroup}";
            if (session?.Role == StaffRole.Administrator)
                subtitle = "Administrator";
            initial = session?.Initial ?? "";
            AccessibleName = $"{title}, account menu";

            // Wide enough for the longest line, so role names are never cut off
            using Font bold = Theme.Px(13, FontStyle.Bold);
            using Font small = Theme.Px(11);
            int textWidth = Math.Max(TextRenderer.MeasureText(title, bold).Width, TextRenderer.MeasureText(subtitle, small).Width);
            Width = Math.Max(Theme.Scale(this, 220), Theme.Scale(this, 6 + 30 + 10 + 36) + textWidth);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Enter or Keys.Space or Keys.Down)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int s(float v) => Theme.Scale(this, v);

            if (hover || (Focused && ShowFocusCues))
            {
                using GraphicsPath path = Theme.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), s(8));
                using Brush fill = new SolidBrush(Theme.Hover);
                g.FillPath(fill, path);
            }

            int avatarSize = s(30);
            int y = (Height - avatarSize) / 2;
            using (Brush tint = new SolidBrush(Theme.ActionTint))
                g.FillEllipse(tint, s(6), y, avatarSize, avatarSize);
            using (Font avatarFont = Theme.Px(13, FontStyle.Bold))
                TextRenderer.DrawText(g, initial, avatarFont, new Rectangle(s(6), y, avatarSize, avatarSize), Theme.Action,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            int textLeft = s(6) + avatarSize + s(10);
            using (Font bold = Theme.Px(13, FontStyle.Bold))
                TextRenderer.DrawText(g, title, bold, new Point(textLeft, Height / 2 - s(17)), Theme.Text);
            using (Font small = Theme.Px(11))
                TextRenderer.DrawText(g, subtitle, small, new Point(textLeft, Height / 2 + s(1)), Theme.MutedText);

            // Chevron
            float cx = Width - s(16);
            float cy = Height / 2f;
            using Pen chevron = new Pen(Theme.MutedText, 1.5f);
            g.DrawLines(chevron, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) });
        }
    }

    internal sealed class HeaderBar : Panel
    {
        private readonly SessionChip chip = new SessionChip();
        private readonly ContextMenuStrip menu;
        private readonly ToolStripLabel menuTitle;
        private readonly ToolStripLabel menuSubtitle;

        public event EventHandler? AccountSettingsClicked;
        public event EventHandler? LockClicked;
        public event EventHandler? SignOutClicked;

        public HeaderBar()
        {
            BackColor = Theme.Surface;
            Dock = DockStyle.Top;
            Height = Theme.Scale(this, 72);
            DoubleBuffered = true;

            Label title = Ui.Label("Clinical operations", Theme.Px(18, FontStyle.Bold), Theme.Text);
            title.Location = new Point(Theme.Scale(this, 36), (Height - title.PreferredHeight) / 2);
            Controls.Add(title);

            chip.Size = new Size(Theme.Scale(this, 220), Theme.Scale(this, 48));
            chip.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            Controls.Add(chip);
            Resize += (_, _) => PlaceChip();
            chip.SizeChanged += (_, _) => PlaceChip();

            // Account menu (Figma "Account menu - expanded")
            menu = new ContextMenuStrip
            {
                ShowImageMargin = false,
                Font = Theme.Px(13),
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Renderer = new ToolStripProfessionalRenderer(new MenuColours()),
                Padding = new Padding(4, 8, 4, 8)
            };
            menuTitle = new ToolStripLabel("") { Font = Theme.Px(13, FontStyle.Bold), ForeColor = Theme.Text, Margin = new Padding(8, 4, 8, 0) };
            menuSubtitle = new ToolStripLabel("") { Font = Theme.Px(11), ForeColor = Theme.MutedText, Margin = new Padding(8, 0, 8, 6) };
            ToolStripMenuItem settings = new ToolStripMenuItem("Account settings");
            ToolStripMenuItem lockItem = new ToolStripMenuItem("Lock session");
            ToolStripMenuItem signOut = new ToolStripMenuItem("Sign out") { ForeColor = Theme.Critical };
            settings.Click += (_, _) => AccountSettingsClicked?.Invoke(this, EventArgs.Empty);
            lockItem.Click += (_, _) => LockClicked?.Invoke(this, EventArgs.Empty);
            signOut.Click += (_, _) => SignOutClicked?.Invoke(this, EventArgs.Empty);
            menu.Items.AddRange(new ToolStripItem[]
            {
                menuTitle, menuSubtitle, new ToolStripSeparator(), settings, lockItem, new ToolStripSeparator(), signOut
            });
            foreach (ToolStripItem item in menu.Items)
            {
                if (item is ToolStripMenuItem menuItem)
                    menuItem.Padding = new Padding(4, 6, 24, 6);
            }

            chip.Click += (_, _) =>
            {
                menu.MinimumSize = new Size(chip.Width + Theme.Scale(this, 40), 0);
                menu.Show(chip, new Point(chip.Width - menu.MinimumSize.Width, chip.Height + Theme.Scale(this, 4)));
            };
        }

        private void PlaceChip()
        {
            chip.Location = new Point(Width - chip.Width - Theme.Scale(this, 28), (Height - chip.Height) / 2);
        }

        public void ShowSession(UserSession? session)
        {
            chip.ShowSession(session);
            menuTitle.Text = session?.SessionTitle ?? "";
            menuSubtitle.Text = session == null ? "" : $"{session.RoleName} · Demo account";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using Pen line = new Pen(Theme.Border);
            e.Graphics.DrawLine(line, 0, Height - 1, Width, Height - 1);
        }

        private sealed class MenuColours : ProfessionalColorTable
        {
            public override Color MenuItemSelected => Theme.Hover;
            public override Color MenuItemBorder => Theme.Hover;
            public override Color MenuBorder => Theme.Border;
            public override Color ToolStripDropDownBackground => Theme.Surface;
            public override Color SeparatorDark => Theme.Border;
            public override Color SeparatorLight => Theme.Surface;
        }
    }

    // =====================================================================
    // Confirmation dialog (Figma "Sign-out confirmation"); also asks before a critical device
    // is turned off (UR-04)
    // =====================================================================

    internal sealed class ConfirmDialog : Form
    {
        private ConfirmDialog(string heading, string message, string note, string confirmText)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Border;
            AutoScaleMode = AutoScaleMode.None;
            int s(float v) => Theme.Scale(this, v);
            ClientSize = new Size(s(380), s(196));
            Padding = new Padding(1);

            Panel body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(s(20)) };

            Label title = Ui.Label(heading, Theme.Px(18, FontStyle.Bold), Theme.Text);
            title.Location = new Point(s(20), s(18));
            Label text = Ui.Label(message, Theme.Px(12), Theme.MutedText);
            text.Location = new Point(s(20), s(52));
            Label hint = Ui.Label(note, Theme.Px(12), Theme.MutedText);
            hint.Location = new Point(s(20), s(98));

            FlatButton cancel = new FlatButton("Cancel", ButtonKind.Secondary)
            {
                Bounds = new Rectangle(s(20), s(136), s(162), s(38)),
                DialogResult = DialogResult.Cancel
            };
            FlatButton confirm = new FlatButton(confirmText, ButtonKind.Danger)
            {
                Bounds = new Rectangle(s(196), s(136), s(162), s(38)),
                DialogResult = DialogResult.OK
            };
            cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
            confirm.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };

            body.Controls.AddRange(new Control[] { title, text, hint, cancel, confirm });
            Controls.Add(body);
            AcceptButton = confirm;
            CancelButton = cancel;
            Shown += (_, _) => cancel.Focus();
        }

        // Dims the window behind the dialog, as in the Figma, and returns true if confirmed.
        // Cancel has the focus, so pressing Enter by accident changes nothing.
        public static bool Ask(Form? owner, string heading, string message, string note, string confirmText)
        {
            if (owner == null)
                return false;

            using Form shade = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                BackColor = Theme.Navy,
                Opacity = 0.45,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Bounds = owner.RectangleToScreen(owner.ClientRectangle)
            };
            shade.Show(owner);
            using ConfirmDialog dialog = new ConfirmDialog(heading, message, note, confirmText);
            bool result = dialog.ShowDialog(shade) == DialogResult.OK;
            shade.Close();
            return result;
        }
    }

    internal static class SignOutDialog
    {
        public static bool Confirm(Form owner) => ConfirmDialog.Ask(owner,
            "Sign out of HCRMS?",
            "Your current session will end. Room monitoring continues\nindependently of your session.",
            "You will return to the secure access screen.",
            "Sign out");
    }

    // =====================================================================
    // Critical alert banner (UR-02): shown at the top of every page while a critical alert
    // is active. It also reports a database problem in plain language (UR-05).
    // =====================================================================

    internal sealed class StatusBanner : Panel
    {
        private readonly Label message;
        private readonly FlatButton review;

        public event EventHandler? ReviewClicked;

        public StatusBanner()
        {
            Dock = DockStyle.Top;
            Height = Theme.Scale(this, 44);
            Visible = false;
            DoubleBuffered = true;

            message = Ui.Label("", Theme.Px(13, FontStyle.Bold), Theme.Critical);
            message.AutoSize = false;
            message.AutoEllipsis = true;
            message.TextAlign = ContentAlignment.MiddleLeft;
            review = new FlatButton("Review alert", ButtonKind.Danger);
            review.FitToText();
            review.Click += (_, _) => ReviewClicked?.Invoke(this, EventArgs.Empty);
            Controls.Add(message);
            Controls.Add(review);

            Layout += (_, _) =>
            {
                int s(float v) => Theme.Scale(this, v);
                review.Height = s(30);
                review.Location = new Point(Width - s(36) - review.Width, (Height - review.Height) / 2);
                int right = review.Visible ? review.Left - s(16) : Width - s(36);
                message.Bounds = new Rectangle(s(36), 0, Math.Max(0, right - s(36)), Height);
            };
        }

        // Shows the newest critical alert, otherwise any database problem, otherwise nothing
        public void ShowStatus(AppState state)
        {
            SensorAlert? newest = state.Monitor.ActiveAlerts
                .Where(a => a.Level == "Critical")
                .OrderByDescending(a => a.Timestamp)
                .FirstOrDefault();

            string text;
            Color colour;
            bool alert = newest != null;
            if (newest != null)
            {
                // The room alarm (P15) sounds until its critical alerts are acknowledged
                string alarm = state.Monitor.Alarms.GetAlarmController(newest.RoomID).IsOn ? "   ·   Room alarm sounding" : "";
                string reading = Lookup.Reading(state, newest.RoomID, newest.DeviceID, newest.Value);
                text = $"⚠   CRITICAL   {newest.RoomID}  ·  {newest.SensorName} {reading} at {newest.Timestamp:HH:mm:ss}{alarm}";
                colour = Theme.Critical;
            }
            else if (state.Database.PendingWriteCount > 0)
            {
                text = $"⚠   Database unavailable – {state.Database.PendingWriteCount} record(s) are kept in memory and will be saved automatically when it is available again.";
                colour = Theme.Warning;
            }
            else if (state.Database.LastError != null)
            {
                text = $"⚠   Database problem: {state.Database.LastError}";
                colour = Theme.Warning;
            }
            else
            {
                Visible = false;
                return;
            }

            if (message.Text != text)
                message.Text = text;
            message.ForeColor = colour;
            BackColor = Theme.Tint(colour, 0.1f);
            if (review.Visible != alert)
                review.Visible = alert;
            Visible = true;
            PerformLayout();
        }
    }
}
