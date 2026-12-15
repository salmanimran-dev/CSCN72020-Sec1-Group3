using HCRMS.Data;

namespace HCRMS
{
    // Figma "07 Audit logs": Event log and Command log tabs (P31 data), read-only,
    // newest first, searchable and filterable; double-click a row for the full description.
    internal sealed class AuditLogsPage : PageBase
    {
        private const int Limit = 300;

        private readonly SegmentedControl tabs = new SegmentedControl("Event log", "Command log");
        private readonly Label subtitle;
        private readonly StatTile totalTile = new StatTile("Recorded events");
        private readonly StatTile secondTile = new StatTile("Alarm events");
        private readonly StatTile thirdTile = new StatTile("System events");
        private readonly SearchBox search = new SearchBox("Search descriptions…");
        private readonly SelectBox roomFilter = new SelectBox();
        private readonly SelectBox typeFilter = new SelectBox();
        private readonly SelectBox dateFilter = new SelectBox();
        private readonly DataTable table = new DataTable();
        private readonly Label footer;
        private string lastKey = "";

        private bool ShowingCommands => tabs.SelectedIndex == 1;

        public AuditLogsPage(AppState state) : base(state)
        {
            SetMinimumContent(1060, 820);

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Theme.Canvas };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(40) + S(16)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(92) + S(16)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(64) + S(16)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Control heading = Ui.PageHeading("Audit logs", "Audit automated system activity and recorded events.");
            subtitle = (Label)heading.Controls[1];
            layout.Controls.Add(heading, 0, 0);

            // Tabs on a light bar
            tabs.Dock = DockStyle.Fill;
            tabs.Margin = new Padding(0, 0, 0, S(16));
            tabs.TrackColour = Color.FromArgb(0xE8, 0xEE, 0xF2);
            tabs.SegmentWidth = 150;
            tabs.SelectedIndexChanged += (_, _) => SwitchTab();
            layout.Controls.Add(tabs, 0, 1);

            // Counts
            TableLayoutPanel stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Theme.Canvas, Margin = new Padding(0, 0, 0, S(16)) };
            StatTile[] tiles = { totalTile, secondTile, thirdTile };
            for (int i = 0; i < tiles.Length; i++)
            {
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
                tiles[i].Margin = new Padding(i == 0 ? 0 : S(10), 0, i == 2 ? 0 : S(10), 0);
                stats.Controls.Add(tiles[i], i, 0);
            }
            layout.Controls.Add(stats, 0, 2);

            // Filters
            CardPanel filters = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(0, 0, 0, S(16)) };
            search.Size = new Size(S(260), S(34));
            roomFilter.SetItems(new[] { "All rooms" }.Concat(State.Rooms.Select(r => r.RoomID)));
            dateFilter.SetItems(Lookup.DateFilters);
            roomFilter.AccessibleName = "Room filter";
            typeFilter.AccessibleName = "Type filter";
            dateFilter.AccessibleName = "Date filter";
            SelectBox[] boxes = { roomFilter, typeFilter, dateFilter };
            foreach (SelectBox box in boxes)
            {
                box.Size = new Size(S(190), S(34));
                box.SelectedIndexChanged += (_, _) => Reload(force: true);
            }
            search.Input.TextChanged += (_, _) => Reload(force: true);
            filters.Controls.Add(search);
            filters.Controls.AddRange(boxes);
            filters.Layout += (_, _) =>
            {
                int y = (filters.Height - S(34)) / 2;
                search.Location = new Point(S(16), y);
                int x = search.Right + S(14);
                foreach (SelectBox box in boxes)
                {
                    box.Location = new Point(x, y);
                    x += box.Width + S(14);
                }
            };
            layout.Controls.Add(filters, 0, 3);

            // Records
            CardPanel tableCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(S(4), S(14), S(4), S(8)), Margin = new Padding(0, 0, 0, S(10)), MinimumSize = new Size(0, S(240)) };
            Panel tableHeader = new Panel { Dock = DockStyle.Top, Height = S(30), BackColor = Theme.Surface };
            Label latest = Ui.Label("Latest records", Theme.Px(15, FontStyle.Bold), Theme.Text);
            tableHeader.Controls.Add(latest);
            tableHeader.Layout += (_, _) => latest.Location = new Point(S(16), 0);
            table.Dock = DockStyle.Fill;
            table.Expandable = true;
            table.RowHeightPx = 38;
            tableCard.Controls.Add(table);
            tableCard.Controls.Add(tableHeader);
            layout.Controls.Add(tableCard, 0, 4);

            // Record count, read by screen readers only (no footnote under the table)
            footer = Ui.Label("", Theme.Px(12), Theme.MutedText);

            Controls.Add(layout);
            SwitchTab();
        }

        public override void OnShown() => Reload(force: true);

        public override void OnDataUpdated() => Reload(force: false);

        // Shows the Event log or the Command log with its own counts, filters and columns
        private void SwitchTab()
        {
            subtitle.Text = ShowingCommands
                ? "Audit user-issued commands and their execution results."
                : "Audit automated system activity and recorded events.";

            if (ShowingCommands)
            {
                totalTile.Caption = "Recorded commands";
                secondTile.Caption = "Successful";
                thirdTile.Caption = "Failed";
                typeFilter.SetItems(new[] { "All results", "Success", "Failed" });
                table.SetColumns(
                    new TableColumn("ID", 0.5f),
                    new TableColumn("Timestamp", 1.2f),
                    new TableColumn("Room", 0.8f),
                    new TableColumn("Device", 0.9f),
                    new TableColumn("Command type", 1.5f),
                    new TableColumn("Description", 2.4f),
                    new TableColumn("Role", 1f),
                    new TableColumn("Result", 0.9f, ColumnKind.Pill),
                    new TableColumn("", 0.3f, ColumnKind.Chevron));
            }
            else
            {
                totalTile.Caption = "Recorded events";
                secondTile.Caption = "Alarm events";
                thirdTile.Caption = "System events";
                List<string> types = State.Database.GetEvents(Limit).Select(e => e.EventType).Distinct().OrderBy(t => t).ToList();
                typeFilter.SetItems(new[] { "All event types" }.Concat(types));
                table.SetColumns(
                    new TableColumn("ID", 0.5f),
                    new TableColumn("Timestamp", 1.2f),
                    new TableColumn("Room", 0.8f),
                    new TableColumn("Device", 0.9f),
                    new TableColumn("Event type", 1.5f),
                    new TableColumn("Description", 2.8f),
                    new TableColumn("Role", 1f),
                    new TableColumn("", 0.3f, ColumnKind.Chevron));
            }

            typeFilter.FitToItems(S(190));
            Reload(force: true);
        }

        private bool Matches(string? roomId, DateTime time, string description)
        {
            if (roomFilter.SelectedIndex > 0 && roomId != roomFilter.SelectedText)
                return false;
            if (!Lookup.InDateFilter(time, dateFilter.SelectedIndex))
                return false;
            string text = search.Input.Text.Trim();
            return text.Length == 0 || description.Contains(text, StringComparison.OrdinalIgnoreCase);
        }

        private void Reload(bool force)
        {
            if (ShowingCommands)
                ShowCommands(force);
            else
                ShowEvents(force);
        }

        private void ShowEvents(bool force)
        {
            List<EventRecord> all = State.Database.GetEvents(Limit);
            List<EventRecord> shown = all
                .Where(e => Matches(e.RoomID, e.Timestamp, e.Description))
                .Where(e => typeFilter.SelectedIndex <= 0 || e.EventType == typeFilter.SelectedText)
                .ToList();

            totalTile.SetValue(shown.Count, Theme.Text);
            // Alarm events and system events do not overlap: an alarm counts only as an alarm
            int alarms = shown.Count(IsAlarmEvent);
            secondTile.SetValue(alarms, Theme.Text);
            thirdTile.SetValue(shown.Count(e => e.UserRole == "System" && !IsAlarmEvent(e)), Theme.Text);

            string key = $"E|{shown.Count}|{shown.FirstOrDefault()?.EventID}";
            if (!force && key == lastKey)
                return;
            lastKey = key;

            table.SetRows(shown.Select(e => new TableRow(
                new TableCell(e.EventID.ToString(), bold: true),
                e.Timestamp.ToString("MMM d  HH:mm:ss"),
                Ui.Dash(e.RoomID),
                Ui.Dash(e.DeviceID),
                e.EventType,
                Lookup.Described(e.Description),
                e.UserRole,
                "")
            { Key = e.EventID, Detail = e.Description }).ToList());

            footer.Text = $"{shown.Count} records  ·  Read-only audit trail  ·  Up to {Limit} latest records";
        }

        private void ShowCommands(bool force)
        {
            List<CommandRecord> all = State.Database.GetCommands(Limit);
            List<CommandRecord> shown = all
                .Where(c => Matches(c.RoomID, c.Timestamp, c.Description))
                .Where(c => typeFilter.SelectedIndex <= 0 || c.Result == typeFilter.SelectedText)
                .ToList();

            int failed = shown.Count(c => c.Result != "Success");
            totalTile.SetValue(shown.Count, Theme.Text);
            secondTile.SetValue(shown.Count - failed, Theme.Action);
            thirdTile.SetValue(failed, Theme.Critical);

            string key = $"C|{shown.Count}|{shown.FirstOrDefault()?.CommandID}";
            if (!force && key == lastKey)
                return;
            lastKey = key;

            table.SetRows(shown.Select(c => new TableRow(
                new TableCell(c.CommandID.ToString(), bold: true),
                c.Timestamp.ToString("MMM d  HH:mm:ss"),
                Ui.Dash(c.RoomID),
                Ui.Dash(c.DeviceID),
                c.CommandType,
                Lookup.Described(c.Description),
                c.UserRole,
                new TableCell(c.Result, c.Result == "Success" ? Theme.Action : Theme.Critical),
                "")
            { Key = c.CommandID, Detail = c.Description }).ToList());

            footer.Text = $"{shown.Count} records  ·  Read-only audit trail  ·  Up to {Limit} latest records";
        }

        private static bool IsAlarmEvent(EventRecord e)
        {
            return e.EventType.Contains("Alarm", StringComparison.OrdinalIgnoreCase) || e.EventType is "Critical" or "Warning";
        }
    }
}
