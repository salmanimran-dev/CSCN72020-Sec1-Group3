using System.Drawing.Drawing2D;
using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS
{
    // UI redesign - styles the dashboard to the HCRMS UI design guide.
    // The page logic stays in SCADADashboard.cs; this file only builds and styles the look,
    // so monitoring, SQLite logging, acknowledgement and command logging work as before.
    public partial class SCADADashboard
    {
        // Sidebar icons from the Segoe MDL2 Assets font
        private readonly Dictionary<Button, string> navIcons = new Dictionary<Button, string>();
        private Button selectedNav = null!;
        private Button? hoveredNav;

        // Room selector buttons in the page header (replace the dropdown)
        private readonly List<PillButton> roomPills = new List<PillButton>();

        // Dashboard additions
        private SegmentLabel lblRoomStatus = null!;
        private SegmentLabel lblEquipment = null!;
        private Label lblAlertCount = null!;
        private Label lblNoAlerts = null!;
        private Button btnAcknowledgeAll = null!;

        // Sidebar connection status
        private Label lblConnectionDot = null!;
        private Label lblConnection = null!;

        // Pages that wrap the existing tables with a title and a card
        private Panel pnlAlarmPage = null!;
        private Panel pnlEventPage = null!;
        private Panel pnlCommandPage = null!;

        // Alarm History filters: room (-1 = all rooms) and severity
        private int alarmRoomIndex;
        private string alarmLevelFilter = "All";
        private readonly List<PillButton> alarmRoomPills = new List<PillButton>();
        private readonly List<PillButton> alarmLevelPills = new List<PillButton>();

        // Where the readings come from, shown in the status bar
        private string sourceDescription = "";

        // Applies the new look to every page
        private void ApplyRedesign()
        {
            BackColor = Theme.Canvas;
            tlpContent.BackColor = Theme.Canvas;
            pnlPages.BackColor = Theme.Canvas;

            StyleSidebar();
            StyleHeader();
            StyleDashboard();
            StyleAlarmHistoryPage();
            StyleLogPages();
            StyleControlsPage();
            StyleSettingsPage();
            StyleStatusStrip();

            selectedNav = btnNavDashboard;
        }

        // =====================================
        // Sidebar
        // =====================================

        private void StyleSidebar()
        {
            pnlSidebar.BackColor = Theme.Navy;
            pnlSidebar.Width = 240;
            flpNav.BackColor = Theme.Navy;

            lblLogo.Font = Theme.Font(20F, FontStyle.Bold);
            lblLogo.ForeColor = Color.White;
            lblLogo.Margin = new Padding(10, 0, 0, 2);

            Label subtitle = new Label
            {
                AutoSize = true,
                Text = "Hospital Critical Room\nMonitoring System",
                Font = Theme.Font(9.5F),
                ForeColor = Theme.SidebarText,
                Margin = new Padding(12, 0, 0, 24)
            };
            flpNav.Controls.Add(subtitle);
            flpNav.Controls.SetChildIndex(subtitle, 1);

            navIcons[btnNavDashboard] = "";      // Home
            navIcons[btnNavControls] = "";       // Equalizer
            navIcons[btnNavAlarmHistory] = "";   // Ringer
            navIcons[btnNavHistoricalData] = ""; // Area chart
            navIcons[btnNavSettings] = "";       // Settings
            navIcons[btnNavEventLog] = "";       // History
            navIcons[btnNavCommandLog] = "";     // Command prompt

            foreach (Button button in navIcons.Keys)
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.Size = new Size(206, 42);
                button.Margin = new Padding(0, 0, 0, 4);
                button.Cursor = Cursors.Hand;
                button.AccessibleName = button.Text;
                button.Paint += NavButton_Paint;
                button.MouseEnter += (_, _) => { hoveredNav = button; button.Invalidate(); };
                button.MouseLeave += (_, _) => { if (hoveredNav == button) hoveredNav = null; button.Invalidate(); };
                button.GotFocus += (_, _) => button.Invalidate();
                button.LostFocus += (_, _) => button.Invalidate();
            }

            // Connection status at the bottom of the sidebar (design guide section 07)
            FlowLayoutPanel status = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Navy,
                Padding = new Padding(10, 8, 0, 4)
            };

            FlowLayoutPanel line = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                BackColor = Theme.Navy,
                Margin = new Padding(0, 0, 0, 4)
            };
            lblConnectionDot = new Label { AutoSize = true, Text = "●", Font = Theme.Font(9.5F), ForeColor = Theme.Normal, Margin = new Padding(0) };
            lblConnection = new Label { AutoSize = true, Text = "System Status: Connected", Font = Theme.Font(9.5F), ForeColor = Theme.SidebarText, Margin = new Padding(4, 0, 0, 0) };
            line.Controls.Add(lblConnectionDot);
            line.Controls.Add(lblConnection);

            Label version = new Label
            {
                AutoSize = true,
                Text = "HCRMS  •  .NET 10  •  SQLite",
                Font = Theme.Font(8.5F),
                ForeColor = Color.FromArgb(140, 168, 182),
                Margin = new Padding(2, 0, 0, 0)
            };

            status.Controls.Add(line);
            status.Controls.Add(version);
            pnlSidebar.Controls.Add(status);
            flpNav.BringToFront();
        }

        // Draws a sidebar button: icon, text, and the selected or hover state
        private void NavButton_Paint(object? sender, PaintEventArgs e)
        {
            if (sender is not Button button)
                return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Navy);

            bool selected = button == selectedNav;
            bool hover = button == hoveredNav;

            if (selected || hover)
            {
                using GraphicsPath path = Theme.RoundedRect(new RectangleF(0, 0, button.Width - 1, button.Height - 1), 6);
                using Brush fill = new SolidBrush(selected ? Theme.Secondary : Color.FromArgb(13, 57, 79));
                g.FillPath(fill, path);
            }

            // Accent bar on the selected page
            if (selected)
            {
                using GraphicsPath bar = Theme.RoundedRect(new RectangleF(0, 9, 4, button.Height - 18), 2);
                using Brush accent = new SolidBrush(Theme.Accent);
                g.FillPath(accent, bar);
            }

            // Keyboard focus ring (the selected page is shown by the accent bar instead)
            if (button.Focused && !selected)
            {
                using GraphicsPath ring = Theme.RoundedRect(new RectangleF(1, 1, button.Width - 3, button.Height - 3), 6);
                using Pen focus = new Pen(Theme.Accent, 2f);
                g.DrawPath(focus, ring);
            }

            Color text = selected ? Color.White : Theme.SidebarText;

            if (navIcons.TryGetValue(button, out string? icon))
            {
                using Font iconFont = new Font(Theme.IconFontName, 12F);
                TextRenderer.DrawText(g, icon, iconFont, new Rectangle(12, 0, 26, button.Height), text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            using Font font = Theme.Font(10.5F, selected ? FontStyle.Bold : FontStyle.Regular);
            TextRenderer.DrawText(g, button.Text, font, new Rectangle(48, 0, button.Width - 48, button.Height), text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        // Marks the selected sidebar button and redraws them all
        private void SelectNav(Button navButton)
        {
            selectedNav = navButton;
            foreach (Button button in navIcons.Keys)
            {
                button.Invalidate();
            }
        }

        // Shows whether the SQLite database is working, at the bottom of the sidebar
        private void UpdateConnectionStatus(bool connected)
        {
            lblConnectionDot.ForeColor = connected ? Theme.Normal : Theme.Critical;
            lblConnection.Text = connected ? "System Status: Connected" : "System Status: Database unavailable";
        }

        // =====================================
        // Header: room name, room buttons, critical notice
        // =====================================

        private void StyleHeader()
        {
            flpHeader.BackColor = Theme.Canvas;
            flpHeader.Margin = new Padding(0, 0, 0, 14);

            lblRoomName.Font = Theme.Font(22F, FontStyle.Bold);
            lblRoomName.ForeColor = Theme.Text;
            lblRoomName.Margin = new Padding(0, 0, 20, 0);

            // Three room buttons instead of the dropdown (the dropdown still holds the selection)
            cboRoom.Visible = false;

            for (int i = 0; i < monitor.Rooms.Count; i++)
            {
                Room room = monitor.Rooms[i];
                PillButton pill = new PillButton($"{room.RoomID}  ·  {room.RoomType}")
                {
                    BackColor = Theme.Canvas,
                    Margin = new Padding(0, 12, 8, 0)
                };
                int index = i;
                pill.Click += (_, _) => cboRoom.SelectedIndex = index;
                roomPills.Add(pill);
                flpHeader.Controls.Add(pill);
            }

            // Critical notice: visible on every page until the alert is acknowledged
            lblCriticalBanner.BackColor = Theme.CriticalTint;
            lblCriticalBanner.ForeColor = Theme.Critical;
            lblCriticalBanner.Font = Theme.Font(10.5F, FontStyle.Bold);
            lblCriticalBanner.Height = 42;
            lblCriticalBanner.Margin = new Padding(0, 0, 0, 14);
            lblCriticalBanner.Padding = new Padding(16, 0, 0, 0);
            lblCriticalBanner.Paint += (_, e) =>
            {
                using Brush bar = new SolidBrush(Theme.Critical);
                e.Graphics.FillRectangle(bar, 0, 0, 5, lblCriticalBanner.Height);
            };
        }

        // Keeps the room buttons and the Alarm History room filter in step with the selected room
        private void SyncRoomPills(int index)
        {
            for (int i = 0; i < roomPills.Count; i++)
            {
                roomPills[i].Selected = i == index;
            }

            if (alarmRoomIndex >= 0)
            {
                alarmRoomIndex = index;
                SelectAlarmRoomPill();
            }
        }

        // =====================================
        // Dashboard: room status, sensor cards, alerts, equipment summary
        // =====================================

        private void StyleDashboard()
        {
            tlpDashboard.SuspendLayout();
            tlpDashboard.BackColor = Theme.Canvas;
            tlpDashboard.Controls.Clear();
            tlpDashboard.RowStyles.Clear();
            tlpDashboard.RowCount = 3;
            tlpDashboard.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));
            tlpDashboard.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpDashboard.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));

            // Room status line
            CardPanel statusCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 16), Padding = new Padding(16, 0, 16, 0) };
            lblRoomStatus = new SegmentLabel { Dock = DockStyle.Fill };
            statusCard.Controls.Add(lblRoomStatus);

            // Sensor cards: 3 per row, or 2 per row when the window is narrow
            tlpSensors.BackColor = Theme.Canvas;
            tlpSensors.Margin = new Padding(0);
            tlpSensors.Resize += (_, _) => LayoutSensorGrid();

            // Equipment summary under the sensor cards
            CardPanel equipmentCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 16, 0), Padding = new Padding(16, 0, 16, 0) };
            lblEquipment = new SegmentLabel { Dock = DockStyle.Fill };
            equipmentCard.Controls.Add(lblEquipment);

            tlpDashboard.Controls.Add(statusCard, 0, 0);
            tlpDashboard.SetColumnSpan(statusCard, 2);
            tlpDashboard.Controls.Add(tlpSensors, 0, 1);
            Control alertsCard = BuildAlertsCard();
            tlpDashboard.Controls.Add(alertsCard, 1, 1);
            tlpDashboard.SetRowSpan(alertsCard, 2);
            tlpDashboard.Controls.Add(equipmentCard, 0, 2);

            // Alerts column: about a third of the width, but never too narrow for its buttons
            tlpDashboard.ColumnStyles.Clear();
            tlpDashboard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpDashboard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380F));
            tlpDashboard.Resize += (_, _) =>
            {
                float dpi = DeviceDpi / 96f;
                float alertsWidth = Math.Clamp(tlpDashboard.Width * 0.34f, 360 * dpi, 560 * dpi);
                tlpDashboard.ColumnStyles[1].Width = alertsWidth;
            };
            tlpDashboard.ResumeLayout(true);
        }

        // Picks 2, 3 or 4 columns, whichever gives the seven cards the most room
        // for the window's current shape, so they never get cramped
        private void LayoutSensorGrid()
        {
            float dpi = DeviceDpi / 96f;
            int width = tlpSensors.ClientSize.Width;
            int height = tlpSensors.ClientSize.Height;
            if (width <= 0 || height <= 0)
                return;

            int columns = 3;
            double best = 0;
            foreach (int option in new[] { 3, 2, 4 })
            {
                int optionRows = (int)Math.Ceiling(7 / (double)option);
                double fit = Math.Min(width / (double)option / (230 * dpi), height / (double)optionRows / (150 * dpi));
                if (fit > best + 0.02)
                {
                    best = fit;
                    columns = option;
                }
            }

            if (tlpSensors.ColumnCount == columns)
                return;

            int rows = (int)Math.Ceiling(7 / (double)columns);

            tlpSensors.SuspendLayout();
            tlpSensors.ColumnStyles.Clear();
            tlpSensors.RowStyles.Clear();
            tlpSensors.ColumnCount = columns;
            tlpSensors.RowCount = rows;
            for (int i = 0; i < columns; i++)
                tlpSensors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / columns));
            for (int i = 0; i < rows; i++)
                tlpSensors.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / rows));
            tlpSensors.ResumeLayout(true);
        }

        // Active alerts for all rooms, with a count and acknowledge buttons
        private Control BuildAlertsCard()
        {
            CardPanel card = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(16) };

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Theme.Surface
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Title and count
            TableLayoutPanel header = new TableLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 0, 0, 10)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "Active Alerts (All Rooms)",
                Font = Theme.Font(13F, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Theme.Surface,
                Margin = new Padding(0)
            }, 0, 0);
            lblAlertCount = new Label
            {
                AutoSize = true,
                Text = "0 Active",
                Font = Theme.Font(9F, FontStyle.Bold),
                ForeColor = Theme.Primary,
                BackColor = Theme.Hover,
                Padding = new Padding(8, 3, 8, 3),
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0, 2, 0, 0)
            };
            header.Controls.Add(lblAlertCount, 1, 0);

            // The alert list, or a message when there are none
            Panel listArea = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Margin = new Padding(0) };
            tlpAlerts.Controls.Remove(lvAlerts);
            tlpAlerts.Controls.Remove(btnAcknowledge);
            StyleAlertList();
            lblNoAlerts = new Label
            {
                Dock = DockStyle.Fill,
                Text = "No active alerts in any room",
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.Font(10F),
                ForeColor = Theme.MutedText,
                BackColor = Theme.Surface,
                Visible = false
            };
            listArea.Controls.Add(lvAlerts);
            listArea.Controls.Add(lblNoAlerts);

            // Acknowledge buttons
            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 12, 0, 0)
            };

            btnAcknowledgeAll = new Button { AutoSize = true, Text = "Acknowledge All", Margin = new Padding(8, 0, 0, 0) };
            Theme.StyleSecondary(btnAcknowledgeAll);
            btnAcknowledgeAll.Click += btnAcknowledgeAll_Click;

            btnAcknowledge.Text = "Acknowledge Selected";
            btnAcknowledge.Anchor = AnchorStyles.None;
            btnAcknowledge.Margin = new Padding(0);
            Theme.StylePrimary(btnAcknowledge);

            buttons.Controls.Add(btnAcknowledgeAll);
            buttons.Controls.Add(btnAcknowledge);

            layout.Controls.Add(header, 0, 0);
            layout.Controls.Add(listArea, 0, 1);
            layout.Controls.Add(buttons, 0, 2);
            card.Controls.Add(layout);
            return card;
        }

        // Acknowledges every active alert, one by one through the normal acknowledgement (FR-07)
        private void btnAcknowledgeAll_Click(object? sender, EventArgs e)
        {
            List<SensorAlert> alerts = monitor.ActiveAlerts.ToList();
            if (alerts.Count == 0)
                return;

            DialogResult answer = MessageBox.Show(
                $"Acknowledge all {alerts.Count} active alert(s)? Each acknowledgement is saved with its time.",
                "Acknowledge all alerts", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (answer != DialogResult.Yes)
                return;

            foreach (SensorAlert alert in alerts)
            {
                monitor.Acknowledge(alert);
            }

            RefreshDashboard(true);
        }

        // Clean alert rows with a coloured status badge
        private void StyleAlertList()
        {
            lvAlerts.OwnerDraw = true;
            lvAlerts.BorderStyle = BorderStyle.None;
            lvAlerts.Font = Theme.Font(9.75F);
            lvAlerts.ForeColor = Theme.Text;
            lvAlerts.BackColor = Theme.Surface;
            lvAlerts.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lvAlerts.Dock = DockStyle.Fill;

            // A 1-pixel-wide image list is the usual way to make ListView rows taller
            lvAlerts.SmallImageList = new ImageList { ImageSize = new Size(1, 34) };

            colLevel.Text = "Status";
            lvAlerts.DrawColumnHeader += LvAlerts_DrawColumnHeader;
            lvAlerts.DrawItem += (_, e) => e.DrawDefault = false;
            lvAlerts.DrawSubItem += LvAlerts_DrawSubItem;
            lvAlerts.Resize += (_, _) => SizeAlertColumns();
            SizeAlertColumns();
        }

        private void SizeAlertColumns()
        {
            int width = lvAlerts.ClientSize.Width;
            if (width <= 0)
                return;

            ColumnHeader[] columns = { colTime, colRoom, colSensor, colValue, colLevel };
            float[] share = { 0.17f, 0.17f, 0.24f, 0.19f, 0.23f };
            int used = 0;

            for (int i = 0; i < columns.Length - 1; i++)
            {
                columns[i].Width = (int)(width * share[i]);
                used += columns[i].Width;
            }
            columns[^1].Width = Math.Max(width - used - 1, 40);
        }

        private void LvAlerts_DrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (Brush back = new SolidBrush(Theme.HeaderRow))
                e.Graphics.FillRectangle(back, e.Bounds);
            using (Pen line = new Pen(Theme.Border))
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

            using Font font = Theme.Font(9F, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", font,
                new Rectangle(e.Bounds.Left + 6, e.Bounds.Top, e.Bounds.Width - 6, e.Bounds.Height), Theme.MutedText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        private void LvAlerts_DrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
        {
            if (e.Item == null || e.SubItem == null)
                return;

            Graphics g = e.Graphics;
            using (Brush back = new SolidBrush(e.Item.Selected ? Theme.Hover : Theme.Surface))
                g.FillRectangle(back, e.Bounds);
            using (Pen line = new Pen(Color.FromArgb(230, 237, 240)))
                g.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

            // Status column: tinted pill with the status text
            if (e.ColumnIndex == colLevel.Index && e.Item.Tag is SensorAlert alert)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                string text = StatusStyle.For(alert.Level).Label;
                using Font font = Theme.Font(8.25F, FontStyle.Bold);
                Size size = TextRenderer.MeasureText(text, font);
                RectangleF pill = new RectangleF(e.Bounds.Left + 6, e.Bounds.Top + (e.Bounds.Height - size.Height - 6) / 2f,
                                                 size.Width + 12, size.Height + 6);
                using GraphicsPath path = Theme.RoundedRect(pill, pill.Height / 2);
                using Brush fill = new SolidBrush(Theme.Tint(Theme.ForStatus(alert.Level)));
                g.FillPath(fill, path);
                TextRenderer.DrawText(g, text, font, Rectangle.Round(pill), Theme.ForStatus(alert.Level),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            TextRenderer.DrawText(g, e.SubItem.Text, lvAlerts.Font,
                new Rectangle(e.Bounds.Left + 6, e.Bounds.Top, e.Bounds.Width - 8, e.Bounds.Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        // Shows the number of active alerts, or the "no alerts" message
        private void UpdateAlertCount(int count)
        {
            lblAlertCount.Text = $"{count} Active";
            lblAlertCount.ForeColor = count > 0 ? Theme.Critical : Theme.Primary;
            lblAlertCount.BackColor = count > 0 ? Theme.CriticalTint : Theme.Hover;
            lblNoAlerts.Visible = count == 0;
            lvAlerts.Visible = count > 0;
            btnAcknowledgeAll.Enabled = count > 0;
        }

        // "Room Status: NORMAL · 7 of 7 sensors reporting · 0 active alerts in ICU-01"
        private void UpdateRoomStatus(Room room)
        {
            string status = "Normal";
            if (room.Sensors.Any(s => s.Status == "Critical"))
                status = "Critical";
            else if (room.Sensors.Any(s => s.Status == "Failed"))
                status = "Failed";
            else if (room.Sensors.Any(s => s.Status == "Warning"))
                status = "Warning";

            int reporting = room.Sensors.Count(s => s.Status != "Failed");
            int alerts = monitor.ActiveAlerts.Count(a => a.RoomID == room.RoomID);

            lblRoomStatus.SetSegments(
                ("Room Status:  ", Theme.Text, false),
                (StatusStyle.For(status).Label, Theme.ForStatus(status), true),
                ($"   ·   {reporting} of {room.Sensors.Count} sensors reporting   ·   ", Theme.Text, false),
                ($"{alerts} active alert{(alerts == 1 ? "" : "s")} in {room.RoomID}", alerts > 0 ? Theme.Critical : Theme.Text, alerts > 0));
        }

        // "HVAC: ON (22 °C) · Ventilation: ON (60%) · Humidifier: OFF · Dehumidifier: OFF"
        private void UpdateEquipmentSummary(Room room)
        {
            (string, Color, bool) State(bool on, string detail) =>
                (on ? $"ON{detail}" : "OFF", on ? Theme.Normal : Theme.MutedText, true);

            lblEquipment.SetSegments(
                ("HVAC: ", Theme.Text, false),
                State(room.HVAC.IsOn, $" ({room.HVAC.TemperatureSetpoint:0.#} °C)"),
                ("   ·   Ventilation: ", Theme.Text, false),
                State(room.Ventilation.IsOn, $" ({room.Ventilation.FanSpeed}%)"),
                ("   ·   Humidifier: ", Theme.Text, false),
                State(room.Humidifier.IsOn, ""),
                ("   ·   Dehumidifier: ", Theme.Text, false),
                State(room.Dehumidifier.IsOn, ""));
        }

        // =====================================
        // Page layout shared by Alarm History, Event Log and Command Log
        // =====================================

        // Title, subtitle, optional filter card, then the table inside a card
        private Panel BuildPage(string title, string subtitle, Control? filters, Control content)
        {
            Panel page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas, Visible = false };

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Theme.Canvas
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            layout.Controls.Add(PageHeader(title, subtitle), 0, 0);

            if (filters != null)
                layout.Controls.Add(filters, 0, 1);

            CardPanel card = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(8) };
            content.Dock = DockStyle.Fill;
            card.Controls.Add(content);
            layout.Controls.Add(card, 0, 2);

            page.Controls.Add(layout);
            return page;
        }

        private static Control PageHeader(string title, string subtitle)
        {
            FlowLayoutPanel header = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Canvas,
                Margin = new Padding(0, 0, 0, 16)
            };
            header.Controls.Add(new Label { AutoSize = true, Text = title, Font = Theme.Font(20F, FontStyle.Bold), ForeColor = Theme.Text, Margin = new Padding(0) });
            header.Controls.Add(new Label { AutoSize = true, Text = subtitle, Font = Theme.Font(10F), ForeColor = Theme.MutedText, Margin = new Padding(2, 2, 0, 0) });
            return header;
        }

        // A card with rows of pill buttons, used for filters
        private static CardPanel FilterCard(params (string Caption, IEnumerable<string> Names, List<PillButton> Pills, Action<int> Picked)[] rows)
        {
            CardPanel card = new CardPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 16),
                Padding = new Padding(16, 16, 16, 8)
            };

            TableLayoutPanel grid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                ColumnCount = 2,
                RowCount = rows.Length,
                BackColor = Theme.Surface
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            for (int r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                grid.Controls.Add(new Label
                {
                    AutoSize = true,
                    Text = row.Caption.ToUpperInvariant(),
                    Font = Theme.Font(8.25F, FontStyle.Bold),
                    ForeColor = Theme.MutedText,
                    BackColor = Theme.Surface,
                    Margin = new Padding(0, 9, 16, 0)
                }, 0, r);

                FlowLayoutPanel flow = new FlowLayoutPanel
                {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Dock = DockStyle.Fill,
                    WrapContents = false,
                    BackColor = Theme.Surface,
                    Margin = new Padding(0)
                };

                foreach (string name in row.Names)
                {
                    PillButton pill = new PillButton(name);
                    int index = row.Pills.Count;
                    Action<int> picked = row.Picked;
                    pill.Click += (_, _) => picked(index);
                    row.Pills.Add(pill);
                    flow.Controls.Add(pill);
                }

                grid.Controls.Add(flow, 1, r);
            }

            card.Controls.Add(grid);
            return card;
        }

        // =====================================
        // Alarm History page: room and severity filters
        // =====================================

        private void StyleAlarmHistoryPage()
        {
            pnlPages.Controls.Remove(dgvAlarms);
            dgvAlarms.Visible = true;
            Theme.StyleGrid(dgvAlarms);
            dgvAlarms.CellFormatting += DgvAlarms_LevelFormatting;

            string[] levels = { "All", "Warning", "Critical", "Failed" };

            CardPanel filters = FilterCard(
                ("Room", new[] { "All rooms" }.Concat(monitor.Rooms.Select(r => r.RoomID)), alarmRoomPills, index =>
                {
                    alarmRoomIndex = index - 1;
                    SelectAlarmRoomPill();
                    RefreshAlarmHistory(true);
                }),
                ("Severity", levels, alarmLevelPills, index =>
                {
                    alarmLevelFilter = levels[index];
                    for (int i = 0; i < alarmLevelPills.Count; i++)
                        alarmLevelPills[i].Selected = i == index;
                    RefreshAlarmHistory(true);
                }));

            alarmLevelPills[0].Selected = true;
            SelectAlarmRoomPill();

            pnlAlarmPage = BuildPage("Alarm History",
                "Saved warning, critical and failed alerts. Click Acknowledge on a row to acknowledge it.",
                filters, dgvAlarms);
            pnlPages.Controls.Add(pnlAlarmPage);
        }

        private void SelectAlarmRoomPill()
        {
            for (int i = 0; i < alarmRoomPills.Count; i++)
            {
                alarmRoomPills[i].Selected = i == alarmRoomIndex + 1;
            }
        }

        // Colours the Level column; the text label stays as well
        private void DgvAlarms_LevelFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null ||
                dgvAlarms.Columns[e.ColumnIndex].DataPropertyName != nameof(AlarmRecord.Level))
                return;

            string level = Convert.ToString(e.Value) ?? "";
            e.CellStyle.ForeColor = Theme.ForStatus(level);
            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
            e.CellStyle.Font = Theme.Font(10F, FontStyle.Bold);
        }

        // =====================================
        // Event Log and Command Log pages
        // =====================================

        private void StyleLogPages()
        {
            foreach (DataGridView grid in new[] { dgvEvents, dgvCommands })
            {
                pnlPages.Controls.Remove(grid);
                grid.Visible = true;
                Theme.StyleGrid(grid);
                grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                grid.RowTemplate.Height = 34;

                // Give the description most of the width; IDs only need a little
                grid.DataBindingComplete += (_, _) =>
                {
                    foreach (DataGridViewColumn column in grid.Columns)
                    {
                        if (column.DataPropertyName == "Description")
                            column.FillWeight = 320;
                        else if (column.DataPropertyName.EndsWith("ID"))
                            column.FillWeight = 60;
                        else if (column.DataPropertyName == "Timestamp")
                            column.FillWeight = 130;
                        else
                            column.FillWeight = 85;
                    }
                };
            }

            pnlEventPage = BuildPage("Event Log",
                "Automatic system events, newest first. Double-click a row to read the full description.",
                null, dgvEvents);
            pnlCommandPage = BuildPage("Command Log",
                "User actions and their results, newest first. Double-click a row to read the full description.",
                null, dgvCommands);

            pnlPages.Controls.Add(pnlEventPage);
            pnlPages.Controls.Add(pnlCommandPage);
        }

        // =====================================
        // Controls and Settings pages
        // =====================================

        private void StyleControlsPage()
        {
            lblControlsPage.BackColor = Theme.Canvas;
            lblControlsPage.Padding = new Padding(0);
        }

        private void StyleSettingsPage()
        {
            pnlSettings.BackColor = Theme.Canvas;
            pnlSettings.Padding = new Padding(0);
            tlpSettings.BackColor = Theme.Canvas;

            lblSettingsTitle.Font = Theme.Font(20F, FontStyle.Bold);
            lblSettingsTitle.ForeColor = Theme.Text;
            lblSettingsTitle.Margin = new Padding(0);
            lblSettingsNote.Font = Theme.Font(10F);
            lblSettingsNote.ForeColor = Theme.MutedText;
            lblSettingsNote.Margin = new Padding(2, 2, 0, 16);

            // Thresholds table inside a card; the limit columns are the ones to edit
            tlpSettings.Controls.Remove(dgvThresholds);
            Theme.StyleGrid(dgvThresholds);
            colThrWarning.HeaderText = "Warning limit  ✎";
            colThrCritical.HeaderText = "Critical limit  ✎";
            colThrWarning.DefaultCellStyle.BackColor = Color.FromArgb(252, 248, 238);
            colThrCritical.DefaultCellStyle.BackColor = Color.FromArgb(252, 241, 242);
            colThrWarning.DefaultCellStyle.Font = Theme.Font(10F, FontStyle.Bold);
            colThrCritical.DefaultCellStyle.Font = Theme.Font(10F, FontStyle.Bold);

            CardPanel card = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(8) };
            dgvThresholds.Dock = DockStyle.Fill;
            card.Controls.Add(dgvThresholds);
            tlpSettings.Controls.Add(card, 0, 2);

            flpSettingsButtons.BackColor = Theme.Canvas;
            flpSettingsButtons.Margin = new Padding(0, 16, 0, 0);
            btnSaveThresholds.Text = "Save Thresholds";
            Theme.StylePrimary(btnSaveThresholds);
            lblSettingsMessage.Font = Theme.Font(10F, FontStyle.Bold);
            lblSettingsMessage.Margin = new Padding(14, 9, 0, 0);
        }

        // =====================================
        // Status bar
        // =====================================

        private void StyleStatusStrip()
        {
            statusStrip.BackColor = Theme.Surface;
            statusStrip.SizingGrip = false;
            statusStrip.Padding = new Padding(16, 4, 16, 4);
            lblDatabase.Font = Theme.Font(9F);
            lblDatabase.ForeColor = Theme.MutedText;
        }
    }
}
