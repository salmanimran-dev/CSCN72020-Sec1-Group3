using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS
{
    // Figma "05 Alarm history": counts, room / severity / status / date filters,
    // the recorded alarms and the selected alarm with acknowledgement.
    internal sealed class AlarmHistoryPage : PageBase
    {
        private readonly StatTile recordedTile = new StatTile("Recorded alarms");
        private readonly StatTile pendingTile = new StatTile("Unacknowledged");
        private readonly StatTile acknowledgedTile = new StatTile("Acknowledged");
        private readonly SelectBox roomFilter = new SelectBox();
        private readonly SelectBox severityFilter = new SelectBox();
        private readonly SelectBox statusFilter = new SelectBox();
        private readonly SelectBox dateFilter = new SelectBox();
        private readonly DataTable table = new DataTable();
        private readonly Label selectedTitle;
        private readonly Label selectedReading;
        private readonly Label selectedRecorded;
        private readonly FlatButton acknowledge;
        private string lastKey = "";

        public AlarmHistoryPage(AppState state) : base(state)
        {
            SetMinimumContent(1060, 860);

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Theme.Canvas };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(100) + S(20)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(68) + S(20)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(132) + S(20)));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Ui.PageHeading("Alarm history", "Review recorded alarms, severity and staff acknowledgement."), 0, 0);

            // Counts
            TableLayoutPanel stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Theme.Canvas, Margin = new Padding(0, 0, 0, S(20)) };
            StatTile[] tiles = { recordedTile, pendingTile, acknowledgedTile };
            for (int i = 0; i < tiles.Length; i++)
            {
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
                tiles[i].Margin = new Padding(i == 0 ? 0 : S(10), 0, i == 2 ? 0 : S(10), 0);
                stats.Controls.Add(tiles[i], i, 0);
            }
            layout.Controls.Add(stats, 0, 1);

            // Filters
            CardPanel filters = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(0, 0, 0, S(20)) };
            roomFilter.SetItems(new[] { "All rooms" }.Concat(State.Rooms.Select(r => r.RoomID)));
            severityFilter.SetItems(new[] { "All severities", "Critical", "Warning", "Failed" });
            statusFilter.SetItems(new[] { "All statuses", "Pending", "Acknowledged" });
            dateFilter.SetItems(Lookup.DateFilters);
            roomFilter.AccessibleName = "Room filter";
            severityFilter.AccessibleName = "Severity filter";
            statusFilter.AccessibleName = "Acknowledgement filter";
            dateFilter.AccessibleName = "Date filter";
            FlatButton clear = new FlatButton("Clear filters", ButtonKind.Secondary) { Size = new Size(S(120), S(34)) };
            clear.Click += (_, _) =>
            {
                roomFilter.SelectedIndex = severityFilter.SelectedIndex = statusFilter.SelectedIndex = dateFilter.SelectedIndex = 0;
            };
            SelectBox[] boxes = { roomFilter, severityFilter, statusFilter, dateFilter };
            foreach (SelectBox box in boxes)
            {
                box.Size = new Size(S(170), S(34));
                box.SelectedIndexChanged += (_, _) => Reload(force: true);
            }
            filters.Controls.AddRange(boxes);
            filters.Controls.Add(clear);
            filters.Layout += (_, _) =>
            {
                int x = S(20);
                foreach (SelectBox box in boxes)
                {
                    box.Location = new Point(x, (filters.Height - box.Height) / 2);
                    x += box.Width + S(14);
                }
                clear.Location = new Point(filters.Width - S(20) - clear.Width, (filters.Height - clear.Height) / 2);
            };
            layout.Controls.Add(filters, 0, 2);

            // Alarm table
            CardPanel tableCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(S(4), S(8), S(4), S(8)), Margin = new Padding(0, 0, 0, S(20)) };
            table.Dock = DockStyle.Fill;
            table.EmptyText = "No alarms match these filters.";
            table.SetColumns(
                new TableColumn("Time", 1.2f),
                new TableColumn("Room", 0.9f),
                new TableColumn("Sensor", 1.2f),
                new TableColumn("Reading", 1f),
                new TableColumn("Severity", 1f, ColumnKind.Pill),
                new TableColumn("Acknowledgement", 1.4f, ColumnKind.Pill),
                new TableColumn("Action", 0.8f, ColumnKind.Link),
                new TableColumn("", 0.3f, ColumnKind.Chevron));
            table.SelectionChanged += (_, _) => ShowSelected();
            table.LinkClicked += (_, _) => ShowSelected();
            table.RowActivated += (_, _) => ShowSelected();
            tableCard.Controls.Add(table);
            layout.Controls.Add(tableCard, 0, 3);

            // Selected alarm
            CardPanel detail = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(0, 0, 0, S(20)) };
            selectedTitle = Ui.Label("Select an alarm to see its details.", Theme.Px(15, FontStyle.Bold), Theme.Text);
            selectedReading = Ui.Label("", Theme.Px(13), Theme.Critical);
            selectedRecorded = Ui.Label("", Theme.Px(12), Theme.MutedText);
            acknowledge = new FlatButton("Acknowledge alarm", ButtonKind.Primary) { Size = new Size(S(190), S(38)), Enabled = false };
            acknowledge.Click += (_, _) => AcknowledgeSelected();
            detail.Controls.AddRange(new Control[] { selectedTitle, selectedReading, selectedRecorded, acknowledge });
            detail.Layout += (_, _) =>
            {
                selectedTitle.Location = new Point(S(20), S(16));
                selectedReading.Location = new Point(S(20), S(44));
                selectedRecorded.Location = new Point(S(20), S(68));
                acknowledge.Location = new Point(detail.Width - S(20) - acknowledge.Width, S(36));
            };
            layout.Controls.Add(detail, 0, 4);

            Controls.Add(layout);
        }

        public override void OnShown()
        {
            // Opens on the selected room, like the rest of the app
            roomFilter.SelectedIndex = State.RoomIndex + 1;
            Reload(force: true);
        }

        public override void OnDataUpdated() => Reload(force: false);

        public override void OnSessionChanged() => ShowSelected();

        private List<AlarmRecord> LoadAlarms()
        {
            IEnumerable<AlarmRecord> alarms = roomFilter.SelectedIndex <= 0
                ? State.Rooms.SelectMany(r => State.Database.GetAlarms(r.RoomID, 300))
                : State.Database.GetAlarms(State.Rooms[roomFilter.SelectedIndex - 1].RoomID, 300);

            if (dateFilter.SelectedIndex > 0)
                alarms = alarms.Where(a => Lookup.InDateFilter(a.Timestamp, dateFilter.SelectedIndex));

            return alarms.OrderByDescending(a => a.Timestamp).ThenByDescending(a => a.AlarmID).Take(300).ToList();
        }

        private void Reload(bool force)
        {
            List<AlarmRecord> alarms = LoadAlarms();

            // Counts cover the chosen room and dates (before severity and status filters)
            recordedTile.SetValue(alarms.Count, Theme.Text);
            pendingTile.SetValue(alarms.Count(a => !a.Acknowledged), Theme.Critical);
            acknowledgedTile.SetValue(alarms.Count(a => a.Acknowledged), Theme.Action);

            if (severityFilter.SelectedIndex > 0)
                alarms = alarms.Where(a => a.Level == severityFilter.SelectedText).ToList();
            if (statusFilter.SelectedIndex == 1)
                alarms = alarms.Where(a => !a.Acknowledged).ToList();
            else if (statusFilter.SelectedIndex == 2)
                alarms = alarms.Where(a => a.Acknowledged).ToList();

            // Only redraw the table when something changed
            string key = $"{alarms.Count}|{alarms.FirstOrDefault()?.AlarmID}|{alarms.Count(a => a.Acknowledged)}";
            if (!force && key == lastKey)
                return;
            lastKey = key;

            table.SetRows(alarms.Select(a => new TableRow(
                Lookup.When(a.Timestamp),
                a.RoomID,
                Lookup.SensorName(State, a.RoomID, a.DeviceID),
                Lookup.Reading(State, a.RoomID, a.DeviceID, a.Value),
                new TableCell(a.Level, Theme.ForStatus(a.Level)),
                new TableCell(a.Acknowledged ? "Acknowledged" : "Pending", a.Acknowledged ? Theme.Action : Theme.Critical),
                a.Acknowledged ? "Details" : "Review",
                "")
            { Tag = a, Key = a.AlarmID }).ToList());

            ShowSelected();
        }

        private void ShowSelected()
        {
            if (table.SelectedRow?.Tag is not AlarmRecord alarm)
            {
                selectedTitle.Text = "Select an alarm to see its details.";
                selectedReading.Text = "";
                selectedRecorded.Text = "";
                acknowledge.Enabled = false;
                return;
            }

            Sensor? sensor = Lookup.FindSensor(State, alarm.RoomID, alarm.DeviceID);
            string name = Lookup.SensorName(State, alarm.RoomID, alarm.DeviceID);
            string unit = sensor == null ? "" : SensorTile.DisplayUnit(sensor.Unit);
            selectedTitle.Text = $"Selected alarm  •  {alarm.RoomID} / {name}";

            string reading = Lookup.Reading(State, alarm.RoomID, alarm.DeviceID, alarm.Value);
            string limit = sensor == null ? "" :
                alarm.Level == "Warning" ? $"   |   Configured warning limit: {sensor.WarningLimit:0.##} {unit}" :
                alarm.Level == "Critical" ? $"   |   Configured critical limit: {sensor.CriticalLimit:0.##} {unit}" : "";
            selectedReading.Text = $"{alarm.Level} reading: {reading}{limit}";
            selectedReading.ForeColor = Theme.ForStatus(alarm.Level);

            selectedRecorded.Text = $"Recorded at {alarm.Timestamp:yyyy-MM-dd HH:mm:ss}  •  " +
                (alarm.Acknowledged ? $"Acknowledged at {alarm.AcknowledgedAt:yyyy-MM-dd HH:mm:ss}" : "Acknowledgement pending");

            acknowledge.Enabled = !alarm.Acknowledged && State.Can(Permission.AcknowledgeAlarms);
            acknowledge.Text = alarm.Acknowledged ? "Acknowledged" : "Acknowledge alarm";
        }

        // Acknowledges through AlarmManager, which saves the time and logs who did it (FR-07)
        private void AcknowledgeSelected()
        {
            if (table.SelectedRow?.Tag is not AlarmRecord alarm || alarm.Acknowledged)
                return;

            string? error = TryRun(() => State.Monitor.Acknowledge(alarm));
            if (error != null)
                MessageBox.Show(error, "Acknowledge alarm", MessageBoxButtons.OK, MessageBoxIcon.Information);

            Reload(force: true);
        }
    }
}
