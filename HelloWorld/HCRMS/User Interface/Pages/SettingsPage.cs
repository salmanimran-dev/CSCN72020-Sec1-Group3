using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using HCRMS.Core;
using HCRMS.Models;

namespace HCRMS
{
    // Tinted number box for a threshold (amber for warning, red for critical)
    internal sealed class LimitInput : Panel
    {
        private readonly Color tint;
        private bool invalid;

        public TextBox Box { get; }

        public LimitInput(Color colour, string accessibleName)
        {
            tint = Theme.Tint(colour, 0.10);
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.Transparent;
            Box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = tint,
                ForeColor = colour,
                Font = Theme.Px(13, FontStyle.Bold),
                AccessibleName = accessibleName
            };
            Controls.Add(Box);
            // Typing replaces the whole value, so a new limit is never joined onto the old one
            Box.Enter += (_, _) => BeginInvoke(new Action(Box.SelectAll));
            Box.GotFocus += (_, _) => Invalidate();
            Box.LostFocus += (_, _) => Invalidate();
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Invalid
        {
            get { return invalid; }
            set { invalid = value; Invalidate(); }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int pad = Theme.Scale(this, 10);
            Box.SetBounds(pad, (Height - Box.Height) / 2, Width - pad * 2, Box.Height);
        }

        protected override void OnClick(EventArgs e)
        {
            Box.Focus();
            Box.SelectAll();
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Scale(this, 6));
            using Brush fill = new SolidBrush(tint);
            e.Graphics.FillPath(fill, path);
            if (invalid || Box.Focused)
            {
                using Pen pen = new Pen(invalid ? Theme.Critical : Theme.Action, 1.5f);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    // Figma "08 General settings" and "Threshold configuration"
    internal sealed class SettingsPage : PageBase
    {
        private readonly SegmentedControl tabs = new SegmentedControl("General", "Threshold configuration");
        private readonly Label heading;
        private readonly Label subtitle;
        private readonly Panel generalTab;
        private readonly Panel thresholdTab;

        // General tab
        private readonly Avatar accountAvatar = new Avatar(40);
        private readonly Label accountRole;
        private readonly Label accessLevel;
        private readonly FlatButton configureThresholds;

        // Threshold tab
        private readonly SelectBox roomSelect = new SelectBox(inline: true);
        private readonly TableLayoutPanel thresholdGrid;
        private readonly List<(Sensor Sensor, LimitInput Warning, LimitInput Critical)> rows = new();
        private readonly FlatButton restore;
        private readonly FlatButton save;
        private readonly Label message;
        private readonly Label accessNote;

        public SettingsPage(AppState state) : base(state)
        {
            SetMinimumContent(1060, 860);

            Control headingBlock = Ui.PageHeading("Settings", "Manage your session, system preferences and authorized configuration.");
            heading = (Label)headingBlock.Controls[0];
            subtitle = (Label)headingBlock.Controls[1];

            tabs.Dock = DockStyle.Top;
            tabs.Height = S(40);
            tabs.TrackColour = Color.FromArgb(0xE8, 0xEE, 0xF2);
            tabs.SegmentWidth = 190;
            tabs.SelectedIndexChanged += (_, _) => ShowTab();

            Panel tabGap = new Panel { Dock = DockStyle.Top, Height = S(20), BackColor = Theme.Canvas };

            // ---------------- General ----------------
            generalTab = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };

            TableLayoutPanel general = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, BackColor = Theme.Canvas };
            general.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            general.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            general.RowStyles.Add(new RowStyle(SizeType.Absolute, S(188) + S(20)));
            general.RowStyles.Add(new RowStyle(SizeType.Absolute, S(214) + S(20)));
            general.RowStyles.Add(new RowStyle(SizeType.Absolute, S(112) + S(16)));
            general.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Account & session
            CardPanel account = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(0, 0, S(10), S(20)) };
            Label accountTitle = Ui.Label("Account & session", Theme.Px(15, FontStyle.Bold), Theme.Text);
            accountRole = Ui.Label("", Theme.Px(15, FontStyle.Bold), Theme.Text);
            Label demo = Ui.Label("Current session · Demo access", Theme.Px(11), Theme.MutedText);
            Label levelCaption = Ui.Label("Access level", Theme.Px(11), Theme.MutedText);
            accessLevel = Ui.Label("", Theme.Px(13, FontStyle.Bold), Theme.Text);
            FlatButton signOut = new FlatButton("Sign out", ButtonKind.Secondary) { Size = new Size(S(116), S(34)) };
            signOut.Click += (_, _) => State.RequestSignOut();
            account.Controls.AddRange(new Control[] { accountTitle, accountAvatar, accountRole, demo, levelCaption, accessLevel, signOut });
            account.Layout += (_, _) =>
            {
                accountTitle.Location = new Point(S(20), S(16));
                accountAvatar.Bounds = new Rectangle(S(20), S(52), S(40), S(40));
                accountRole.Location = new Point(S(72), S(52));
                demo.Location = new Point(S(72), S(76));
                levelCaption.Location = new Point(S(20), S(114));
                accessLevel.Location = new Point(S(20), S(132));
                signOut.Location = new Point(account.Width - S(20) - signOut.Width, account.Height - S(20) - signOut.Height);
            };
            general.Controls.Add(account, 0, 0);

            // System information
            CardPanel system = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(S(10), 0, 0, S(20)) };
            Label systemTitle = Ui.Label("System information", Theme.Px(15, FontStyle.Bold), Theme.Text);
            system.Controls.Add(systemTitle);
            int sensorCount = State.Rooms.Sum(r => r.Sensors.Count);
            (string, string)[] info =
            {
                ("Application", "HCRMS"),
                ("Environment", "Academic simulation"),
                ("Data storage", "Local SQLite database"),
                ("Monitoring scope", $"{State.Rooms.Count} rooms · {sensorCount} sensors"),
                ("Reading source", State.SourceDescription)
            };
            List<(Label Caption, Label Value)> infoRows = new();
            foreach (var (caption, value) in info)
            {
                Label c = Ui.Label(caption, Theme.Px(12), Theme.MutedText);
                Label v = Ui.Label(value, Theme.Px(12, FontStyle.Bold), Theme.Text);
                system.Controls.Add(c);
                system.Controls.Add(v);
                infoRows.Add((c, v));
            }
            system.Layout += (_, _) =>
            {
                systemTitle.Location = new Point(S(20), S(16));
                int y = S(52);
                foreach (var row in infoRows)
                {
                    row.Caption.Location = new Point(S(20), y);
                    row.Value.Location = new Point(S(20) + (system.Width - S(40)) * 2 / 5, y);
                    y += S(26);
                }
            };
            general.Controls.Add(system, 1, 0);

            // Role permissions
            CardPanel permissions = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(0, 0, 0, S(20)) };
            Label permTitle = Ui.Label("Role permissions", Theme.Px(15, FontStyle.Bold), Theme.Text);
            permissions.Controls.Add(permTitle);
            StaffRole[] roles = { StaffRole.HealthcareAssistant, StaffRole.Nurse, StaffRole.Administrator };
            (string, Permission)[] perms =
            {
                ("View monitoring and history", Permission.ViewMonitoring),
                ("Acknowledge alarms", Permission.AcknowledgeAlarms),
                ("Control room equipment", Permission.ControlEquipment),
                ("Edit sensor thresholds", Permission.EditThresholds)
            };
            List<Label[]> permRows = new();
            Label[] header = new[] { Ui.Label("Permission", Theme.Px(12, FontStyle.Bold), Theme.MutedText) }
                .Concat(roles.Select(r => Ui.Label(UserSession.NameOf(r), Theme.Px(12, FontStyle.Bold), Theme.MutedText))).ToArray();
            permRows.Add(header);
            foreach (var (text, perm) in perms)
            {
                Label[] row = new[] { Ui.Label(text, Theme.Px(13), Theme.Text) }
                    .Concat(roles.Select(r => AccessPolicy.Allows(r, perm)
                        ? Ui.Label("Allowed", Theme.Px(13, FontStyle.Bold), Theme.Action)
                        : Ui.Label("Restricted", Theme.Px(13), Theme.MutedText))).ToArray();
                permRows.Add(row);
            }
            foreach (Label[] row in permRows)
                permissions.Controls.AddRange(row);
            permissions.Layout += (_, _) =>
            {
                permTitle.Location = new Point(S(20), S(16));
                int y = S(52);
                int[] cols = { S(20), S(20) + (permissions.Width - S(40)) * 37 / 100, S(20) + (permissions.Width - S(40)) * 58 / 100, S(20) + (permissions.Width - S(40)) * 79 / 100 };
                foreach (Label[] row in permRows)
                {
                    for (int i = 0; i < row.Length; i++)
                        row[i].Location = new Point(cols[i], y);
                    y += S(26);
                }
            };
            general.Controls.Add(permissions, 0, 1);
            general.SetColumnSpan(permissions, 2);

            // Link to threshold configuration
            CardPanel thresholdsCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(0, 0, 0, S(16)) };
            Label tTitle = Ui.Label("Sensor threshold configuration", Theme.Px(15, FontStyle.Bold), Theme.Text);
            configureThresholds = new FlatButton("Configure thresholds", ButtonKind.Primary) { Size = new Size(S(196), S(36)) };
            configureThresholds.Click += (_, _) => tabs.SelectedIndex = 1;
            thresholdsCard.Controls.AddRange(new Control[] { tTitle, configureThresholds });
            thresholdsCard.Layout += (_, _) =>
            {
                tTitle.Location = new Point(S(20), (thresholdsCard.Height - tTitle.Height) / 2);
                configureThresholds.Location = new Point(thresholdsCard.Width - S(20) - configureThresholds.Width, (thresholdsCard.Height - configureThresholds.Height) / 2);
            };
            general.Controls.Add(thresholdsCard, 0, 2);
            general.SetColumnSpan(thresholdsCard, 2);

            generalTab.Controls.Add(general);

            // ---------------- Threshold configuration ----------------
            thresholdTab = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas, Visible = false };

            CardPanel tableCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(S(20), S(14), S(20), S(14)) };
            roomSelect.SetItems(State.Rooms.Select(AppState.RoomLabel));
            roomSelect.AccessibleName = "Room";
            roomSelect.FitToItems();
            roomSelect.Height = S(34);
            roomSelect.Dock = DockStyle.Top;
            roomSelect.SelectedIndexChanged += (_, _) => { if (thresholdTab.Visible) ShowThresholds(); };

            thresholdGrid = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 4, AutoSize = true, BackColor = Theme.Surface, Padding = new Padding(0, S(10), 0, 0) };
            thresholdGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
            thresholdGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
            thresholdGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
            thresholdGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));

            Panel roomRow = new Panel { Dock = DockStyle.Top, Height = S(36), BackColor = Theme.Surface };
            roomSelect.Dock = DockStyle.None;
            roomSelect.Location = new Point(0, 0);
            roomRow.Controls.Add(roomSelect);

            tableCard.Controls.Add(thresholdGrid);
            tableCard.Controls.Add(roomRow);

            // Validation rules and actions
            CardPanel rules = new CardPanel { Dock = DockStyle.Bottom, Height = S(116), Padding = new Padding(0), Margin = new Padding(0) };
            Label rulesTitle = Ui.Label("Validation rules", Theme.Px(15, FontStyle.Bold), Theme.Text);
            Label rulesText = Ui.Label("Warning must be lower than critical, and both must be inside the allowed range. Invalid values are rejected.",
                Theme.Px(12), Theme.MutedText);
            Label demoLimits = Ui.Label("Demo limits for a simulation; not clinical safety limits.", Theme.Px(12, FontStyle.Bold), Theme.Warning);
            message = Ui.Label("", Theme.Px(12, FontStyle.Bold), Theme.Action);
            accessNote = Ui.Label("", Theme.Px(12, FontStyle.Bold), Theme.MutedText);
            restore = new FlatButton("Restore defaults", ButtonKind.Secondary) { Size = new Size(S(150), S(36)) };
            save = new FlatButton("Save thresholds", ButtonKind.Primary) { Size = new Size(S(150), S(36)) };
            restore.Click += (_, _) => RestoreDefaults();
            save.Click += (_, _) => SaveThresholds();
            rules.Controls.AddRange(new Control[] { rulesTitle, rulesText, demoLimits, message, accessNote, restore, save });
            rules.Layout += (_, _) =>
            {
                rulesTitle.Location = new Point(S(20), S(14));
                rulesText.Location = new Point(S(20), S(40));
                demoLimits.Location = new Point(S(20), S(62));
                message.Location = new Point(S(20), S(86));
                accessNote.Location = new Point(S(20), S(86));
                save.Location = new Point(rules.Width - S(20) - save.Width, S(40));
                restore.Location = new Point(save.Left - S(12) - restore.Width, S(40));
            };

            Panel rulesGap = new Panel { Dock = DockStyle.Bottom, Height = S(20), BackColor = Theme.Canvas };
            thresholdTab.Controls.Add(tableCard);
            thresholdTab.Controls.Add(rulesGap);
            thresholdTab.Controls.Add(rules);

            Controls.Add(generalTab);
            Controls.Add(thresholdTab);
            Controls.Add(tabGap);
            Controls.Add(tabs);
            Controls.Add(headingBlock);

            State.RoomChanged += (_, _) => roomSelect.SelectedIndex = State.RoomIndex;
        }

        public override void OnShown()
        {
            OnSessionChanged();
            ShowTab();
        }

        // Opens the Threshold configuration tab directly (from the account menu or other pages)
        public void ShowThresholdTab() => tabs.SelectedIndex = 1;
        public void ShowGeneralTab() => tabs.SelectedIndex = 0;

        public override void OnSessionChanged()
        {
            UserSession? session = State.Session;
            accountAvatar.Initial = session?.Initial ?? "";
            accountRole.Text = session?.RoleName ?? "";
            accessLevel.Text = session?.AccessLevel ?? "";
            if (thresholdTab.Visible)
                ShowThresholds();
        }

        private void ShowTab()
        {
            bool thresholds = tabs.SelectedIndex == 1;
            generalTab.Visible = !thresholds;
            thresholdTab.Visible = thresholds;
            heading.Text = thresholds ? "Threshold configuration" : "Settings";
            subtitle.Text = thresholds
                ? "Administrator access  •  Configure simulated sensor alarm limits."
                : "Manage your session, system preferences and authorized configuration.";
            if (thresholds)
            {
                roomSelect.SelectedIndex = State.RoomIndex;
                ShowThresholds();
            }
        }

        // One row per sensor: name, allowed range, warning and critical limits
        private void ShowThresholds()
        {
            Room room = State.Rooms[Math.Max(roomSelect.SelectedIndex, 0)];
            bool canEdit = State.Can(Permission.EditThresholds);

            thresholdGrid.SuspendLayout();
            foreach (Control old in thresholdGrid.Controls.Cast<Control>().ToList())
                old.Dispose();
            thresholdGrid.Controls.Clear();
            thresholdGrid.RowStyles.Clear();
            rows.Clear();

            string[] headers = { "Sensor", "Allowed range", "Warning at", "Critical at" };
            for (int i = 0; i < headers.Length; i++)
            {
                Label h = Ui.Label(headers[i], Theme.Px(11, FontStyle.Bold), Theme.MutedText);
                h.Margin = new Padding(0, 0, 0, S(8));
                thresholdGrid.Controls.Add(h, i, 0);
            }

            int r = 1;
            foreach (Sensor sensor in room.Sensors)
            {
                var (min, max) = ScadaMonitor.PhysicalRange(sensor);
                string unit = SensorTile.DisplayUnit(sensor.Unit);
                Label name = Ui.Label(SensorNames.For(sensor), Theme.Px(13, FontStyle.Bold), Theme.Text);
                Label range = Ui.Label($"{min:0.##}–{max:0.##} {unit}", Theme.Px(12), Theme.MutedText);
                name.Anchor = range.Anchor = AnchorStyles.Left;
                name.Margin = range.Margin = new Padding(0, S(8), 0, S(8));

                LimitInput warning = new LimitInput(Theme.Warning, $"{SensorNames.For(sensor)} warning limit");
                LimitInput critical = new LimitInput(Theme.Critical, $"{SensorNames.For(sensor)} critical limit");
                foreach (LimitInput input in new[] { warning, critical })
                {
                    input.Size = new Size(S(120), S(34));
                    input.Margin = new Padding(0, S(3), 0, S(3));
                    input.Box.ReadOnly = !canEdit;
                    input.Box.TabStop = canEdit;
                    input.Box.TextChanged += (_, _) => { input.Invalid = false; message.Text = ""; };
                }
                warning.Box.Text = sensor.WarningLimit.ToString("0.00", CultureInfo.CurrentCulture);
                critical.Box.Text = sensor.CriticalLimit.ToString("0.00", CultureInfo.CurrentCulture);

                thresholdGrid.Controls.Add(name, 0, r);
                thresholdGrid.Controls.Add(range, 1, r);
                thresholdGrid.Controls.Add(warning, 2, r);
                thresholdGrid.Controls.Add(critical, 3, r);
                rows.Add((sensor, warning, critical));
                r++;
            }
            thresholdGrid.ResumeLayout(true);

            save.Enabled = restore.Enabled = canEdit;
            message.Text = "";
            accessNote.Text = canEdit ? "" : "Read only: only administrators can change thresholds.";
        }

        private void RestoreDefaults()
        {
            Room defaults = RoomFactory.CreateDefaultRooms()[Math.Max(roomSelect.SelectedIndex, 0)];
            foreach (var row in rows)
            {
                Sensor original = defaults.Sensors.First(s => s.DeviceID == row.Sensor.DeviceID);
                row.Warning.Box.Text = original.WarningLimit.ToString("0.00", CultureInfo.CurrentCulture);
                row.Critical.Box.Text = original.CriticalLimit.ToString("0.00", CultureInfo.CurrentCulture);
                row.Warning.Invalid = row.Critical.Invalid = false;
            }
            ShowMessage("Default limits restored. Press Save thresholds to apply them.", Theme.Warning);
        }

        // Validates every row first; nothing is saved unless all rows are valid
        private void SaveThresholds()
        {
            Room room = State.Rooms[Math.Max(roomSelect.SelectedIndex, 0)];
            List<(Sensor Sensor, double Warning, double Critical)> changes = new();

            foreach (var row in rows)
            {
                bool warnOk = double.TryParse(row.Warning.Box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double warning);
                bool critOk = double.TryParse(row.Critical.Box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double critical);
                string name = SensorNames.For(row.Sensor);

                // Limits are shown and kept to two decimals
                warning = Math.Round(warning, 2);
                critical = Math.Round(critical, 2);

                if (!warnOk || !critOk)
                {
                    row.Warning.Invalid = !warnOk;
                    row.Critical.Invalid = !critOk;
                    ShowMessage($"{name}: enter numbers for both limits.", Theme.Critical);
                    return;
                }

                string? error = ScadaMonitor.ValidateThreshold(row.Sensor, warning, critical);
                if (error != null)
                {
                    row.Warning.Invalid = row.Critical.Invalid = true;
                    ShowMessage(error, Theme.Critical);
                    return;
                }

                if (warning != row.Sensor.WarningLimit || critical != row.Sensor.CriticalLimit)
                    changes.Add((row.Sensor, warning, critical));
            }

            if (changes.Count == 0)
            {
                ShowMessage("No changes to save.", Theme.MutedText);
                return;
            }

            foreach (var change in changes)
            {
                string? error = TryRun(() => State.Monitor.SetThreshold(room, change.Sensor, change.Warning, change.Critical));
                if (error != null)
                {
                    ShowMessage(error, Theme.Critical);
                    return;
                }
            }

            ShowThresholds();
            ShowMessage($"Saved {changes.Count} threshold change(s) for {room.RoomID}. Changes are recorded in the audit logs.", Theme.Action);
        }

        private void ShowMessage(string text, Color colour)
        {
            message.Text = text;
            message.ForeColor = colour;
            accessNote.Text = "";
        }
    }
}
